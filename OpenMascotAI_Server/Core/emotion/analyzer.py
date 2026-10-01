# -*- coding: utf-8 -*-
# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion/analyzer.py
# KoELECTRA ONNX 기반 감정 분석 모듈 (7클래스: 기쁨/분노/상처/불안/당황/슬픔/중립).
# 모델은 고정 경로(server_config.EMOTION.LOCATION_EMOTION = Lib/Emotion)의
# ONNX 산출물(model.onnx + tokenizer.json + config.json)에서 로드한다.
# GPU 사용 여부는 필터 탭 공통 설정(server_config.FILTER.FILTER_USE_GPU)을 따르며,
# WebGPU EP 실패 시 CPU로 자동 폴백한다 (Core/emotion/onnx_classifier.py 공용 로직).
# 지정 GPU는 FILTER_GPU_INDEX(Vulkan gpu_id) — onnx_device가 세션을 고정한다.
# 진입점: server/app.py(기동 워밍업)·handlers/chat·chat_support·segment_stream·observe/handler·notification·
# jarvis/turn이 analyze_emotion을 부른다. 로드 실패·추론 실패는 항상 "neutral"로 폴백해 파이프라인을 세우지 않는다.
# EN: KoELECTRA ONNX emotion analyzer (7 classes → neutral/happy/sad/angry/surprise). Lazily loads one
#     process-wide classifier under a lock; analyze_emotion is called by chat, segment-stream, observe,
#     notification and Jarvis handlers and always falls back to "neutral" instead of raising.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import threading
from typing import Dict, List, Union

import Core.runtime.server_config as server_config
from Core.emotion import onnx_device
from Core.emotion.onnx_classifier import OnnxTextClassifier

logger = logging.getLogger("system.emotion_analyzer")

# ──────────────────────────────────────────────────────────────────────────────
# 전역 상태
# ──────────────────────────────────────────────────────────────────────────────
_classifier: "OnnxTextClassifier | None" = None      # 프로세스당 하나 — load_emotion_model이 채운다
model_lock = threading.Lock()                          # 로드 직렬화(동시 첫 호출이 모델을 두 번 올리지 않게)
# 이 프로세스에서 로드가 한 번 실패하면 True — 매 호출마다 디스크를 두드리지
# 않도록 즉시 폴백한다. 설정 저장 시 서버가 재시작되므로 재시도는 그때 일어난다.
_load_failed = False

# 감정 라벨 매핑 (한국어 -> 영어) — TTS 참조 오디오 선택 등에 사용
EMOTION_MAP_KO_EN = {
    "중립": "neutral",
    "보통": "neutral",  # 구(6클래스+임계값) 모델 호환
    "기쁨": "happy",
    "슬픔": "sad",
    "상처": "sad",
    "분노": "angry",
    # 불안은 맞는 참조 음성이 없다 — 예전엔 angry로 보내 설명 문장("센 불로 빠르게 끓여요!" 불안 0.896)이 화난 목소리로
    # 턴 전체에 퍼졌다. 중립이 가장 덜 어긋난다(보고서 D16, 56문장 프로브 비교 — 결정 G12: 모델 재학습 없음).
    "불안": "neutral",
    "당황": "surprise",
}

# 낮은 신뢰도 규칙(보고서 D16) — 부정 라벨의 최고 확률이 이 값 미만이면 모델이 헷갈린 것으로 보고 neutral로 낸다.
# 첫 문장 감정이 턴 전체의 목소리 톤을 정하므로 확신 없는 부정 감정은 내지 않는다(실측 당황 0.46·0.47 → 설명·위로 문장).
# 0.7 이상으로 올리면 v2 프로브의 분노 문장(0.696~0.79)까지 중립이 된다 — 0.5는 "절반도 확신하지 못함"이다.
# 불안은 목록에 없다 — 매핑이 이미 neutral이라 신뢰도와 관계없이 중립이다(EMOTION_MAP_KO_EN).
LOW_CONFIDENCE_LABELS = ("분노", "상처", "슬픔", "당황")
LOW_CONFIDENCE_THRESHOLD = 0.5


# 구 이름 스트립 완화(2026-08-27, 반나절 수명)는 모델 v2 배포로 제거 — v1은 호명이
# 문장을 중립으로 포화시켜 이름을 지웠지만, 스타일 증강으로 재학습한 v2는 호명을
# 감정 문맥으로 활용하므로 지우면 오히려 판정이 나빠진다(실측: "루시아님이 보고
# 싶어서 눈물이 났어요" 스트립 시 중립, 원문 그대로면 상처→sad).


def load_emotion_model():
    """고정 경로의 감정 분석 ONNX 모델을 로드한다 (프로세스당 1회, 락 보호).

    스레드: 어디서든 호출 가능. 이미 로드됐거나 이전에 실패했으면 즉시 반환(재시도는 서버 재시작 때).
    경로 없음·로드 예외는 _load_failed만 세우고 예외를 내지 않는다 — analyze_emotion이 neutral로 폴백한다.
    """
    global _classifier, _load_failed

    if _classifier is not None:
        return

    with model_lock:
        if _classifier is not None or _load_failed:
            return

        model_dir = server_config.EMOTION.LOCATION_EMOTION
        if not model_dir or not os.path.isdir(model_dir):
            logger.warning(
                f"⚠️ 감정 분석 모델 경로 없음: '{model_dir}' — 감정은 neutral로 폴백합니다."
            )
            _load_failed = True
            return

        use_gpu = bool(server_config.FILTER.FILTER_USE_GPU)
        pinned = onnx_device.pinned_options_for_gpu_index(
            getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1)) if use_gpu else None
        logger.info(f"🔹 감정 분석 모델 로드 시작 (경로: {model_dir}, GPU: {use_gpu})")
        try:
            _classifier = OnnxTextClassifier(model_dir, use_gpu=use_gpu,
                                             max_length=128, pinned_so=pinned)
            logger.info("✅ 감정 분석 모델 로드 완료!")
        except Exception as e:
            _classifier = None
            _load_failed = True
            logger.error(f"❌ 감정 분석 모델 로드 실패: {e} — 감정은 neutral로 폴백합니다.")


def analyze_emotion(
    text: str,
    return_all_scores: bool = False,
    top_k: int = None,
) -> Union[str, List[Dict]]:
    """입력 텍스트의 감정을 분석한다. 판정은 argmax — 단, 부정 라벨의 최고 확률이 LOW_CONFIDENCE_THRESHOLD 미만이면
    neutral(보고서 D16). 점수 모드(return_all_scores·top_k)는 분류기 결과를 그대로 돌려준다.

    첫 호출이면 모델을 지연 로드한다. 모델이 없거나 추론이 실패해도 예외 없이 폴백한다
    (기본 모드는 "neutral", 점수 모드는 빈 리스트). 스레드: 어디서든 호출 가능(ORT 세션은 동시 run 허용).

    Returns:
        - 기본: 판정 감정의 영어 라벨 (str)
        - return_all_scores: 전체 감정 점수 내림차순 리스트
        - top_k: 상위 k개 점수 리스트
    """
    if _classifier is None:
        load_emotion_model()

    # 로드 실패/미설정 시 폴백 — 채팅 파이프라인은 계속 동작해야 한다
    if _classifier is None:
        return [] if (return_all_scores or top_k is not None) else "neutral"

    try:
        scores = _classifier.predict(text)  # 확률 내림차순 [{"label","score"}, ...]
    except Exception as e:
        # 추론 실패(EP 크래시 등)에도 채팅 파이프라인은 계속 동작해야 한다
        logger.error(f"❌ 감정 분석 추론 실패: {e} — neutral로 폴백")
        return [] if (return_all_scores or top_k is not None) else "neutral"

    if return_all_scores:
        return scores
    if top_k is not None:
        return scores[:top_k]

    top = scores[0]
    logger.info(f"입력: '{text}' -> 예측: {top['label']} (신뢰도: {top['score']:.4f})")
    if top["label"] in LOW_CONFIDENCE_LABELS and top["score"] < LOW_CONFIDENCE_THRESHOLD:
        return "neutral"
    return EMOTION_MAP_KO_EN.get(top["label"], "neutral")


# ──────────────────────────────────────────────────────────────────────────────
# 테스트 코드 (직접 실행 시 — 실제 ONNX 모델 필요)
# ──────────────────────────────────────────────────────────────────────────────
if __name__ == "__main__":
    logging.basicConfig(level=logging.INFO)
    load_emotion_model()
    for t in [
        "오늘 날씨가 정말 좋네요! 기분이 상쾌해요.",
        "안녕하세요? 반갑습니다.",
        "너무 슬픈 영화를 봐서 눈물이 났어요.",
        "이게 뭐하는 짓이야! 화가 난다!",
        "내일 발표인데 너무 떨리고 걱정돼.",
    ]:
        print(f"'{t}' -> {analyze_emotion(t)}")
