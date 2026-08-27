# -*- coding: utf-8 -*-
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/emotion_analyzer.py
# KoELECTRA ONNX 기반 감정 분석 모듈 (7클래스: 기쁨/분노/상처/불안/당황/슬픔/중립).
# 모델은 고정 경로(server_config.EMOTION.LOCATION_EMOTION = Lib/Emotion)의
# ONNX 산출물(model.onnx + tokenizer.json + config.json)에서 로드한다.
# GPU 사용 여부는 필터 탭 공통 설정(server_config.FILTER.FILTER_USE_GPU)을 따르며,
# WebGPU EP 실패 시 CPU로 자동 폴백한다 (Core/ai/onnx_classifier.py 공용 로직).
# 지정 GPU는 FILTER_GPU_INDEX(Vulkan gpu_id) — onnx_device가 세션을 고정한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import threading
from typing import Dict, List, Union

import Core.runtime.server_config as server_config
from Core.ai import onnx_device
from Core.ai.onnx_classifier import OnnxTextClassifier

logger = logging.getLogger("system.emotion_analyzer")

# ──────────────────────────────────────────────────────────────────────────────
# 전역 상태
# ──────────────────────────────────────────────────────────────────────────────
_classifier: "OnnxTextClassifier | None" = None
model_lock = threading.Lock()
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
    "불안": "angry",
    "당황": "surprise",
}


# 이름 뒤에 붙는 호칭·조사 — 이름 직후에만 매칭되므로 일반 단어를 침식하지 않는다.
# 다지선다는 최장 우선(이랑 < 이) — 짧은 것이 먼저면 긴 조사가 반쯤 남는다(리뷰 반영).
_NAME_SUFFIX = r"(?:님|씨|야|아)?(?:이랑|한테|에게|께서|은|는|이|가|을|를|도|만|의|와|과|랑)?"


def _strip_known_names(text: str) -> str:
    """캐릭터·유저 이름(+호칭·조사)을 분석 입력에서 지운다 — 중립 포화 완화(2026-08-27).

    이 감정 모델은 중립 클래스를 챗봇 일상 질문·뉴스 제목으로 학습해서, 등록된
    이름이 호명으로 등장하면 문장 전체가 중립 로짓 ~11로 포화된다(실측). 서버가
    아는 두 이름만 지워도 상당수가 정상 판정으로 복귀한다. 근본 해결은 재학습.
    이름이 일반 단어와 겹치는 경우(예: '하나')의 침식은 한국어 특성상 정규식으로
    막을 수 없어 수용한다 — 완화 입력에서 단어 하나를 잃는 정도라 무해.
    """
    names = [str(n or "").strip() for n in
             (server_config.LLM.LLM_CHARACTER_NAME, server_config.LLM.LLM_USER_NAME)]
    # 긴 이름 먼저 — 한 이름이 다른 이름의 부분 문자열일 때(예: '리사'/'멜리사')
    # 짧은 쪽을 먼저 지우면 긴 이름이 반쯤 남는다(리뷰 반영).
    for name in sorted((n for n in names if n), key=len, reverse=True):
        text = re.sub(re.escape(name) + _NAME_SUFFIX, " ", text)
    return re.sub(r"\s{2,}", " ", text).strip()


def load_emotion_model():
    """고정 경로의 감정 분석 ONNX 모델을 로드한다 (프로세스당 1회, 락 보호)."""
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
    """입력 텍스트의 감정을 분석한다. 판정은 순수 argmax.

    Returns:
        - 기본: 최고 확률 감정의 영어 라벨 (str)
        - return_all_scores: 전체 감정 점수 내림차순 리스트
        - top_k: 상위 k개 점수 리스트
    """
    if _classifier is None:
        load_emotion_model()

    # 로드 실패/미설정 시 폴백 — 채팅 파이프라인은 계속 동작해야 한다
    if _classifier is None:
        return [] if (return_all_scores or top_k is not None) else "neutral"

    text = _strip_known_names(text)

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
