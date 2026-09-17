# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion/onnx_classifier.py
# ONNX 텍스트 분류 공용 모듈.
# model.onnx + tokenizer.json + config.json 폴더 하나로 시퀀스 분류를 수행한다.
# 감정분석(emotion_analyzer)이 사용한다 (검색분류 라우터도 썼으나 2026-09-02 퇴역).
# GPU는 WebGPU EP(전 벤더 호환)를 시도하고 실패하면 CPU로 자동 폴백한다.
# 특정 GPU 지정은 onnx_device가 만든 SessionOptions(pinned_so)로 받는다.
# 진입점: Core/emotion/analyzer.py load_emotion_model()이 OnnxTextClassifier를 만들고, runtime/essential_check가
# REQUIRED_FILES로 모델 폴더를 검사한다.
# EN: Generic ONNX sequence-classifier (model.onnx + tokenizer.json + config.json) with WebGPU-then-CPU
#     session fallback. Instantiated by Core/emotion/analyzer.py; REQUIRED_FILES is also used by essential_check.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os

import numpy as np
from tokenizers import Tokenizer

logger = logging.getLogger("system.onnx_classifier")

# 모델 폴더에 반드시 있어야 하는 파일 — 생성자와 essential_check가 같은 목록으로 검사한다
REQUIRED_FILES = ("model.onnx", "tokenizer.json", "config.json")


def softmax(logits: np.ndarray) -> np.ndarray:
    """수치 안정 softmax (1차원 logits 전용)."""
    shifted = logits - np.max(logits)
    exp = np.exp(shifted)
    return exp / exp.sum()


def create_session(model_path: str, use_gpu: bool, pinned_so=None):
    """ONNX Runtime 세션을 만든다.

    use_gpu=True이고 pinned_so(onnx_device가 만든 장치 고정 SessionOptions)가
    있으면 그 장치로 먼저 시도한다. 실패 시 기본 WebGPU EP → CPU 순으로
    폴백한다 (앱은 중단되지 않는다).
    """
    import onnxruntime as ort  # 지연 임포트 — 테스트에서 대역 주입이 쉽도록

    if use_gpu:
        if pinned_so is not None:
            try:
                return ort.InferenceSession(model_path, sess_options=pinned_so)
            except Exception as e:
                logger.warning(f"⚠️ 지정 GPU 세션 생성 실패 — 기본 GPU로 폴백합니다: {e}")
        try:
            return ort.InferenceSession(
                model_path,
                providers=["WebGpuExecutionProvider", "CPUExecutionProvider"],
            )
        except Exception as e:
            logger.warning(f"⚠️ WebGPU EP 세션 생성 실패 — CPU로 폴백합니다: {e}")
    return ort.InferenceSession(model_path, providers=["CPUExecutionProvider"])


class OnnxTextClassifier:
    """KoElectra 계열 ONNX 시퀀스 분류기.

    사용법:
        clf = OnnxTextClassifier("Lib/Emotion", use_gpu=False)
        scores = clf.predict("오늘 기분 좋아!")  # [{"label": "기쁨", "score": 0.9}, ...]
    """

    def __init__(self, model_dir: str, use_gpu: bool = False, max_length: int = 128,
                 pinned_so=None):
        """모델 폴더를 검사하고 config(id2label)·토크나이저·ORT 세션을 한 번에 올린다.

        model_dir: model.onnx/tokenizer.json/config.json이 있는 폴더. 빠진 파일이 있으면 FileNotFoundError.
        max_length: 토크나이저 절단 길이(토큰) — 모델 학습 길이와 맞춘다.
        pinned_so: onnx_device가 만든 GPU 고정 SessionOptions(없으면 기본 WebGPU→CPU 폴백).
        세션 생성 실패는 create_session이 CPU까지 폴백하므로 여기서는 잡지 않는다.
        """
        missing = [f for f in REQUIRED_FILES
                   if not os.path.isfile(os.path.join(model_dir, f))]
        if missing:
            raise FileNotFoundError(
                f"모델 폴더에 필수 파일이 없습니다: {model_dir} ({', '.join(missing)})"
            )

        with open(os.path.join(model_dir, "config.json"), "r", encoding="utf-8") as f:
            config = json.load(f)
        self.id2label = {int(k): v for k, v in (config.get("id2label") or {}).items()}

        self.tokenizer = Tokenizer.from_file(os.path.join(model_dir, "tokenizer.json"))
        self.tokenizer.enable_truncation(max_length)

        self.session = create_session(os.path.join(model_dir, "model.onnx"), use_gpu,
                                       pinned_so=pinned_so)
        self._input_names = {i.name for i in self.session.get_inputs()}

    def predict(self, text: str) -> list:
        """전체 라벨의 확률을 내림차순으로 반환한다: [{"label": str, "score": float}, ...]"""
        enc = self.tokenizer.encode(text)
        candidates = {
            "input_ids": enc.ids,
            "attention_mask": enc.attention_mask,
            "token_type_ids": enc.type_ids,
        }
        # 모델이 실제로 받는 입력만 골라 넣는다 (내보내기 방식에 따라 입력 구성이 다를 수 있음)
        feeds = {
            name: np.asarray([values], dtype=np.int64)
            for name, values in candidates.items()
            if name in self._input_names
        }
        logits = np.asarray(self.session.run(None, feeds)[0])[0]
        probs = softmax(logits.astype(np.float64))
        results = [
            {"label": self.id2label.get(i, f"LABEL_{i}"), "score": float(p)}
            for i, p in enumerate(probs)
        ]
        results.sort(key=lambda x: x["score"], reverse=True)
        return results
