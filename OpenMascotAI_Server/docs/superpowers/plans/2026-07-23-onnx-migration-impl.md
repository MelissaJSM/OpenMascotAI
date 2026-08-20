# ONNX 전환 정합화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 감정분석/검색분류를 torch → onnxruntime+tokenizers로 교체하고, ONNX TTS 서버가 무시하는 설정(ckpt/pth UI 포함)을 UI/SQL/config에서 전면 제거한다.

**Architecture:** 공용 `Core/onnx_classifier.py`(EP 자동선택 + KoElectra ONNX 분류)를 신설하고 `emotion_analyzer`/`intent_router`는 공개 API를 유지한 얇은 래퍼로 재작성. 모델 경로는 `Models/Emotion/Emotion`, `Models/Search/Search` 고정. `server_config.TTS`는 3필드(TTS_ENABLE/TTS_LANGUAGE/TEXT_SPLIT_METHOD)로 축소.

**Tech Stack:** onnxruntime-webgpu(WebGPU EP→CPU 폴백), tokenizers, numpy, PyQt5, MySQL.

**스펙:** `docs/superpowers/specs/2026-07-23-onnx-migration-design.md`

**공통 주의사항:**
- 이 폴더는 자체 git 리포가 아니다 — 홈 디렉터리가 리포 루트다. `git add`는 반드시 현재 작업 디렉터리 기준 **상대 경로**로만 한다. 커밋이 1~2분 걸릴 수 있다(리포가 큼) — 타임아웃 300000ms 이상 권장.
- 테스트 실행: 프로젝트 루트(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest tests/ -v` (GptSoVits 하위 테스트는 대상 아님 — `tests/` 폴더만).
- 최종 목표: **torch 미설치 환경에서도 전체 테스트 통과** (지금 개발 venv에는 torch가 있어도 무방하나, 새/수정 테스트는 torch를 import하지 않아야 한다).

---

### Task 0: 의존성 설치 + 베이스라인 확인

**Files:** 없음 (환경 준비)

- [ ] **Step 1: 현재 테스트가 전부 통과하는지 베이스라인 확인**

Run: `python -m pytest tests/ -q`
Expected: 전체 PASS (212개 내외). 실패가 있으면 그 목록을 기록만 하고 진행 (이번 공사로 인한 회귀와 구분하기 위함).

- [ ] **Step 2: ONNX 의존성 설치**

```bash
pip install "onnxruntime-webgpu>=1.27.0"
python -c "import onnxruntime; print(onnxruntime.get_available_providers())"
```

Expected: `['WebGpuExecutionProvider', 'CPUExecutionProvider']` (GPU 가용 시). `onnxruntime-webgpu` 설치 실패 시 `pip install onnxruntime`으로 대체하고 계속 진행 (코드가 EP 자동 선택).

- [ ] **Step 3: tokenizers 가용 확인 및 버전 기록**

```bash
python -c "import tokenizers; print(tokenizers.__version__)"
```

버전을 기록해둔다 (Task 10에서 requirements.txt에 핀 고정).

---

### Task 1: Core/onnx_classifier.py 신설 (공용 ONNX 텍스트 분류기)

**Files:**
- Create: `Core/onnx_classifier.py`
- Test: `tests/test_onnx_classifier.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_onnx_classifier.py` 전체 내용:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_onnx_classifier.py
# 공용 ONNX 텍스트 분류기 단위 테스트 — onnxruntime/실모델 없이 대역으로 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sys
from types import SimpleNamespace

import numpy as np
import pytest

import Core.onnx_classifier as oc


ID2LABEL_7 = {
    "0": "기쁨", "1": "분노", "2": "상처", "3": "불안",
    "4": "당황", "5": "슬픔", "6": "중립",
}


def _make_model_dir(tmp_path, id2label=None):
    """필수 3파일을 갖춘 가짜 모델 폴더를 만든다."""
    (tmp_path / "model.onnx").write_bytes(b"fake")
    (tmp_path / "tokenizer.json").write_text("{}", encoding="utf-8")
    (tmp_path / "config.json").write_text(
        json.dumps({"id2label": id2label or ID2LABEL_7}), encoding="utf-8"
    )
    return str(tmp_path)


class FakeTokenizer:
    """tokenizers.Tokenizer 대역."""
    def __init__(self):
        self.truncation_len = None

    @classmethod
    def from_file(cls, path):
        return cls()

    def enable_truncation(self, max_length):
        self.truncation_len = max_length

    def encode(self, text):
        return SimpleNamespace(
            ids=[2, 100, 200, 3],
            attention_mask=[1, 1, 1, 1],
            type_ids=[0, 0, 0, 0],
        )


class FakeSession:
    """onnxruntime.InferenceSession 대역 — 지정 logits를 돌려주고 feeds를 기록."""
    def __init__(self, logits, input_names=("input_ids", "attention_mask", "token_type_ids")):
        self._logits = logits
        self._input_names = input_names
        self.last_feeds = None

    def get_inputs(self):
        return [SimpleNamespace(name=n) for n in self._input_names]

    def run(self, output_names, feeds):
        self.last_feeds = feeds
        return [np.asarray([self._logits], dtype=np.float32)]


@pytest.fixture
def patched(monkeypatch):
    """Tokenizer/세션 생성을 대역으로 바꾼 OnnxTextClassifier 팩토리."""
    def _make(tmp_path, logits, input_names=("input_ids", "attention_mask", "token_type_ids"),
              use_gpu=False, max_length=128):
        session = FakeSession(logits, input_names)
        monkeypatch.setattr(oc, "Tokenizer", FakeTokenizer)
        monkeypatch.setattr(oc, "create_session", lambda path, gpu: session)
        clf = oc.OnnxTextClassifier(_make_model_dir(tmp_path), use_gpu=use_gpu, max_length=max_length)
        return clf, session
    return _make


def test_predict_returns_labels_sorted_by_score_desc(patched, tmp_path):
    clf, _ = patched(tmp_path, [0.0, 0.0, 0.0, 0.0, 0.0, 3.0, 5.0])
    scores = clf.predict("문장")
    assert scores[0]["label"] == "중립"
    assert scores[1]["label"] == "슬픔"
    assert len(scores) == 7
    assert abs(sum(s["score"] for s in scores) - 1.0) < 1e-6  # softmax 확률


def test_predict_feeds_only_session_input_names(patched, tmp_path):
    """모델이 token_type_ids를 안 받으면 feed에서도 빠져야 한다."""
    clf, session = patched(tmp_path, [1.0] * 7, input_names=("input_ids", "attention_mask"))
    clf.predict("문장")
    assert set(session.last_feeds.keys()) == {"input_ids", "attention_mask"}
    assert session.last_feeds["input_ids"].dtype == np.int64
    assert session.last_feeds["input_ids"].shape == (1, 4)


def test_truncation_uses_max_length(patched, tmp_path):
    clf, _ = patched(tmp_path, [1.0] * 7, max_length=64)
    assert clf.tokenizer.truncation_len == 64


def test_missing_required_file_raises(tmp_path, monkeypatch):
    """model.onnx/tokenizer.json/config.json 중 하나라도 없으면 로드 실패 (부분 로드 없음)."""
    monkeypatch.setattr(oc, "Tokenizer", FakeTokenizer)
    monkeypatch.setattr(oc, "create_session", lambda path, gpu: FakeSession([1.0]))
    (tmp_path / "model.onnx").write_bytes(b"fake")
    (tmp_path / "config.json").write_text("{}", encoding="utf-8")
    # tokenizer.json 없음
    with pytest.raises(FileNotFoundError):
        oc.OnnxTextClassifier(str(tmp_path))


def test_create_session_falls_back_to_cpu_when_webgpu_fails(monkeypatch):
    """use_gpu=True에서 WebGPU EP 생성 예외 시 CPU 단독으로 재시도해야 한다."""
    calls = []

    class FakeOrt:
        @staticmethod
        def InferenceSession(path, providers=None):
            calls.append(providers)
            if "WebGpuExecutionProvider" in (providers or []):
                raise RuntimeError("WebGPU unavailable")
            return "cpu-session"

    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)
    session = oc.create_session("model.onnx", use_gpu=True)
    assert session == "cpu-session"
    assert calls[0] == ["WebGpuExecutionProvider", "CPUExecutionProvider"]
    assert calls[1] == ["CPUExecutionProvider"]


def test_create_session_cpu_only_when_gpu_off(monkeypatch):
    calls = []

    class FakeOrt:
        @staticmethod
        def InferenceSession(path, providers=None):
            calls.append(providers)
            return "cpu-session"

    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)
    assert oc.create_session("model.onnx", use_gpu=False) == "cpu-session"
    assert calls == [["CPUExecutionProvider"]]


def test_softmax_is_numerically_stable():
    probs = oc.softmax(np.asarray([1000.0, 1000.0]))
    assert np.allclose(probs, [0.5, 0.5])
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_onnx_classifier.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.onnx_classifier'`

- [ ] **Step 3: 구현**

`Core/onnx_classifier.py` 전체 내용:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/onnx_classifier.py
# ONNX 텍스트 분류 공용 모듈.
# model.onnx + tokenizer.json + config.json 폴더 하나로 시퀀스 분류를 수행한다.
# 감정분석(emotion_analyzer)과 검색분류(intent_router)가 같이 사용한다.
# GPU는 WebGPU EP(전 벤더 호환)를 시도하고 실패하면 CPU로 자동 폴백한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os

import numpy as np
from tokenizers import Tokenizer

logger = logging.getLogger("system.onnx_classifier")

REQUIRED_FILES = ("model.onnx", "tokenizer.json", "config.json")


def softmax(logits: np.ndarray) -> np.ndarray:
    """수치 안정 softmax (1차원 logits 전용)."""
    shifted = logits - np.max(logits)
    exp = np.exp(shifted)
    return exp / exp.sum()


def create_session(model_path: str, use_gpu: bool):
    """ONNX Runtime 세션을 만든다.

    use_gpu=True면 WebGPU EP를 먼저 시도하고, 세션 생성이 실패하면
    경고 로그 1회 후 CPU 단독으로 재시도한다 (앱은 중단되지 않는다).
    """
    import onnxruntime as ort  # 지연 임포트 — 테스트에서 대역 주입이 쉽도록

    if use_gpu:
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
        clf = OnnxTextClassifier("Models/Emotion/Emotion", use_gpu=False)
        scores = clf.predict("오늘 기분 좋아!")  # [{"label": "기쁨", "score": 0.9}, ...]
    """

    def __init__(self, model_dir: str, use_gpu: bool = False, max_length: int = 128):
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

        self.session = create_session(os.path.join(model_dir, "model.onnx"), use_gpu)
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
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_onnx_classifier.py -v`
Expected: 7 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/onnx_classifier.py tests/test_onnx_classifier.py
git commit -m "feat: ONNX 텍스트 분류 공용 모듈 신설 (WebGPU EP 폴백 포함)"
```

---

### Task 2: emotion_analyzer를 ONNX 래퍼로 재작성

**Files:**
- Modify: `Core/emotion_analyzer.py` (전면 재작성)
- Test: `tests/test_emotion_analyzer.py` (전면 재작성)

- [ ] **Step 1: 테스트 재작성 (torch 미사용)**

`tests/test_emotion_analyzer.py` 전체 내용:

```python
import pytest

import Core.emotion_analyzer as ea
import Core.server_config as server_config


ID2LABEL_7 = {0: "기쁨", 1: "분노", 2: "상처", 3: "불안", 4: "당황", 5: "슬픔", 6: "중립"}


class FakeClassifier:
    """OnnxTextClassifier 대역 — 지정한 점수 목록을 그대로 돌려준다."""
    def __init__(self, scores):
        self._scores = scores

    def predict(self, text):
        return self._scores


@pytest.fixture
def loaded_fake_classifier(monkeypatch):
    def _install(scores):
        monkeypatch.setattr(ea, "_classifier", FakeClassifier(scores))
        monkeypatch.setattr(ea, "_load_failed", False)
    return _install


def test_analyze_emotion_uses_pure_argmax(loaded_fake_classifier):
    """스펙: 임계값 없이 최고 확률 라벨을 그대로 쓴다."""
    loaded_fake_classifier([
        {"label": "기쁨", "score": 0.3},
        {"label": "중립", "score": 0.2},
        {"label": "슬픔", "score": 0.1},
    ])
    assert ea.analyze_emotion("오늘 합격했어!") == "happy"


def test_analyze_emotion_maps_neutral_label(loaded_fake_classifier):
    loaded_fake_classifier([{"label": "중립", "score": 0.9}])
    assert ea.analyze_emotion("안녕하세요") == "neutral"


def test_analyze_emotion_maps_unknown_label_to_neutral(loaded_fake_classifier):
    """매핑에 없는 라벨(모델 교체 등)은 neutral로 안전 폴백."""
    loaded_fake_classifier([{"label": "LABEL_9", "score": 0.9}])
    assert ea.analyze_emotion("문장") == "neutral"


def test_analyze_emotion_threshold_parameter_removed():
    import inspect
    params = inspect.signature(ea.analyze_emotion).parameters
    assert "neutral_threshold" not in params


def test_analyze_emotion_falls_back_to_neutral_when_model_missing(monkeypatch, tmp_path):
    """모델 폴더가 없으면 로드 시도 후 neutral 폴백 + 실패 래치."""
    monkeypatch.setattr(ea, "_classifier", None)
    monkeypatch.setattr(ea, "_load_failed", False)
    monkeypatch.setattr(server_config.EMOTION, "LOCATION_EMOTION", str(tmp_path / "없는폴더"))

    assert ea.analyze_emotion("아무 문장") == "neutral"
    assert ea._load_failed is True  # 다음 호출부터는 즉시 폴백


def test_analyze_emotion_return_all_scores(loaded_fake_classifier):
    scores_in = [
        {"label": "중립", "score": 0.5},
        {"label": "슬픔", "score": 0.3},
        {"label": "기쁨", "score": 0.2},
    ]
    loaded_fake_classifier(scores_in)
    scores = ea.analyze_emotion("문장", return_all_scores=True)
    assert scores == scores_in  # 분류기 반환(내림차순)을 그대로 전달


def test_analyze_emotion_top_k(loaded_fake_classifier):
    loaded_fake_classifier([
        {"label": "중립", "score": 0.5},
        {"label": "슬픔", "score": 0.3},
        {"label": "기쁨", "score": 0.2},
    ])
    top2 = ea.analyze_emotion("문장", top_k=2)
    assert [s["label"] for s in top2] == ["중립", "슬픔"]


def test_fallback_returns_empty_list_for_score_queries(monkeypatch):
    monkeypatch.setattr(ea, "_classifier", None)
    monkeypatch.setattr(ea, "_load_failed", True)
    assert ea.analyze_emotion("문장", return_all_scores=True) == []
    assert ea.analyze_emotion("문장", top_k=3) == []


def test_load_uses_fixed_model_dir_and_filter_gpu_flag(monkeypatch, tmp_path):
    """load_emotion_model은 EMOTION.LOCATION_EMOTION 경로와 FILTER_USE_GPU 플래그로
    OnnxTextClassifier를 생성해야 한다."""
    captured = {}

    class SpyClassifier:
        def __init__(self, model_dir, use_gpu=False, max_length=128):
            captured.update(model_dir=model_dir, use_gpu=use_gpu, max_length=max_length)

    model_dir = tmp_path / "Emotion"
    model_dir.mkdir()
    monkeypatch.setattr(ea, "_classifier", None)
    monkeypatch.setattr(ea, "_load_failed", False)
    monkeypatch.setattr(ea, "OnnxTextClassifier", SpyClassifier)
    monkeypatch.setattr(server_config.EMOTION, "LOCATION_EMOTION", str(model_dir))
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)

    ea.load_emotion_model()

    assert captured["model_dir"] == str(model_dir)
    assert captured["use_gpu"] is True
    assert captured["max_length"] == 128
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_emotion_analyzer.py -v`
Expected: FAIL (`_classifier` 속성 없음 등)

- [ ] **Step 3: 모듈 재작성**

`Core/emotion_analyzer.py` 전체 내용:

```python
# -*- coding: utf-8 -*-
# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion_analyzer.py
# KoELECTRA ONNX 기반 감정 분석 모듈 (7클래스: 기쁨/분노/상처/불안/당황/슬픔/중립).
# 모델은 고정 경로(server_config.EMOTION.LOCATION_EMOTION = Models/Emotion/Emotion)의
# ONNX 산출물(model.onnx + tokenizer.json + config.json)에서 로드한다.
# GPU 사용 여부는 필터 탭 공통 설정(server_config.FILTER.FILTER_USE_GPU)을 따르며,
# WebGPU EP 실패 시 CPU로 자동 폴백한다 (Core/onnx_classifier.py 공용 로직).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import threading
from typing import Dict, List, Union

import Core.server_config as server_config
from Core.onnx_classifier import OnnxTextClassifier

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
        logger.info(f"🔹 감정 분석 모델 로드 시작 (경로: {model_dir}, GPU: {use_gpu})")
        try:
            _classifier = OnnxTextClassifier(model_dir, use_gpu=use_gpu, max_length=128)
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

    scores = _classifier.predict(text)  # 확률 내림차순 [{"label","score"}, ...]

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
```

주의: 기존 `resolve_filter_device()`와 `emotion_model`/`emotion_tokenizer` 전역, `max_length` 파라미터는 삭제된다. `resolve_filter_device`를 import하는 곳은 `Core/intent_router.py`뿐이며 Task 3에서 함께 제거된다. `analyze_emotion(text)` 형태로만 호출하는 `Core/server/handlers.py`는 수정 불필요.

- [ ] **Step 4: 통과 확인 (intent_router 테스트는 아직 깨져 있어도 무방)**

Run: `python -m pytest tests/test_emotion_analyzer.py -v`
Expected: 10 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/emotion_analyzer.py tests/test_emotion_analyzer.py
git commit -m "feat: 감정분석을 torch에서 ONNX Runtime으로 교체"
```

---

### Task 3: intent_router를 ONNX 래퍼로 재작성

**Files:**
- Modify: `Core/intent_router.py` (전면 재작성)
- Test: `tests/test_intent_router.py` (전면 재작성)

- [ ] **Step 1: 테스트 재작성 (torch 미사용)**

`tests/test_intent_router.py` 전체 내용:

```python
import Core.intent_router as intent_router
import Core.server_config as server_config


class FakeClassifier:
    def __init__(self, scores):
        self._scores = scores
        self.calls = []

    def predict(self, text):
        self.calls.append(text)
        return self._scores


def _bare_router(scores):
    """__init__(실제 모델 로드)을 우회하고 추론 경로만 검증하기 위한 인스턴스."""
    router = object.__new__(intent_router.IntentRouter)
    router.clf = FakeClassifier(scores)
    return router


def test_route_noise_guard_returns_chat_without_model_call():
    """완성형 한글/영숫자가 전혀 없으면 모델을 태우지 않고 chat으로 폴백한다."""
    router = _bare_router([{"label": "text", "score": 1.0}])
    result = router.route("ㅋㅋㅋ!!! ...")
    assert result == {"label": "chat", "confidence": 1.0, "rule": "noise_guard"}
    assert router.clf.calls == []  # 모델 호출 없음


def test_route_returns_top1_label():
    router = _bare_router([
        {"label": "news", "score": 0.83},
        {"label": "chat", "score": 0.17},
    ])
    result = router.route("오늘 무슨 사건 터졌어?")
    assert result["label"] == "news"
    assert result["rule"] == "model"
    assert result["confidence"] == 0.83


def test_classify_falls_back_to_chat_when_router_unavailable(monkeypatch, tmp_path):
    """라우터 로드 실패 시 모든 입력을 chat으로 처리해 검색을 생략한다."""
    monkeypatch.setattr(intent_router, "_router", None)
    monkeypatch.setattr(intent_router, "_load_failed", False)
    monkeypatch.setattr(server_config.FILTER, "LOCATION_ROUTER", str(tmp_path / "없는폴더"))

    result = intent_router.classify("지금 환율 얼마야")

    assert result["label"] == "chat"
    assert result["rule"] == "router_unavailable"
    assert intent_router._load_failed is True  # 이후 호출은 즉시 폴백


def test_classify_uses_loaded_router(monkeypatch):
    router = _bare_router([{"label": "text", "score": 0.99}])
    monkeypatch.setattr(intent_router, "_router", router)
    assert intent_router.classify("서울 벚꽃 개화 시기")["label"] == "text"


def test_classify_survives_route_exception(monkeypatch):
    class BrokenRouter:
        def route(self, text):
            raise RuntimeError("EP crashed")

    monkeypatch.setattr(intent_router, "_router", BrokenRouter())

    result = intent_router.classify("검색해줘")
    assert result["label"] == "chat"
    assert result["rule"] == "route_error"


def test_get_router_uses_fixed_dir_and_gpu_flag(monkeypatch, tmp_path):
    """get_router는 FILTER.LOCATION_ROUTER 경로와 FILTER_USE_GPU로 로드해야 한다."""
    captured = {}

    class SpyRouter:
        def __init__(self, model_dir, use_gpu=False):
            captured.update(model_dir=model_dir, use_gpu=use_gpu)

    model_dir = tmp_path / "Search"
    model_dir.mkdir()
    monkeypatch.setattr(intent_router, "_router", None)
    monkeypatch.setattr(intent_router, "_load_failed", False)
    monkeypatch.setattr(intent_router, "IntentRouter", SpyRouter)
    monkeypatch.setattr(server_config.FILTER, "LOCATION_ROUTER", str(model_dir))
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", False)

    router = intent_router.get_router()

    assert router is not None
    assert captured["model_dir"] == str(model_dir)
    assert captured["use_gpu"] is False
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_intent_router.py -v`
Expected: FAIL

- [ ] **Step 3: 모듈 재작성**

`Core/intent_router.py` 전체 내용:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/intent_router.py
# KoELECTRA ONNX 기반 검색분류(IntentRouter) 모듈.
# 사용자 발화를 text/images/videos/news/books/extract/chat 으로 분류한다.
# 라우팅은 모델 단독 판정 — 키워드 1차 필터는 존재하지 않는다.
# 모델은 고정 경로(server_config.FILTER.LOCATION_ROUTER = Models/Search/Search)에서
# 로드하며, GPU 사용 여부는 필터 탭 공통 설정(FILTER_USE_GPU)을 따른다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import threading

import Core.server_config as server_config
from Core.onnx_classifier import OnnxTextClassifier

logger = logging.getLogger("llm.intent_router")

# 의미 없는 문자(노이즈) 필터링용 정규식
_CORE = re.compile(r"[가-힣a-zA-Z0-9]")


class IntentRouter:
    def __init__(self, model_dir: str, use_gpu: bool = False):
        """프로세스 시작 시 1회만 호출하여 모델을 메모리에 로드한다."""
        self.clf = OnnxTextClassifier(model_dir, use_gpu=use_gpu, max_length=64)
        self.route("워밍업")  # 첫 호출 지연(EP 초기화/셰이더 컴파일) 방지

    def route(self, text: str) -> dict:
        """사용자 발화를 입력받아 라우팅 결과를 반환한다."""
        # 완성형 한글/영숫자가 하나도 없으면 노이즈 가드 작동 -> chat으로 폴백
        if not _CORE.search(text.strip()):
            return {"label": "chat", "confidence": 1.0, "rule": "noise_guard"}

        top = self.clf.predict(text)[0]
        return {
            "label": top["label"],
            "confidence": round(float(top["score"]), 4),
            "rule": "model",
        }


# ──────────────────────────────────────────────────────────────────────────────
# 프로세스 싱글턴 — 메인 서버(Core.server.app) 프로세스에서 1회만 로드한다
# ──────────────────────────────────────────────────────────────────────────────
_router: "IntentRouter | None" = None
_router_lock = threading.Lock()
# 로드가 한 번 실패하면 True — 매 턴 디스크를 두드리지 않도록 즉시 폴백한다.
# 설정 저장 시 서버가 재시작되므로 재시도는 그때 일어난다.
_load_failed = False


def get_router() -> "IntentRouter | None":
    """라우터 싱글턴을 돌려준다. 모델 폴더 없음/로드 실패면 None."""
    global _router, _load_failed
    if _router is not None:
        return _router

    with _router_lock:
        if _router is not None or _load_failed:
            return _router

        model_dir = server_config.FILTER.LOCATION_ROUTER
        if not model_dir or not os.path.isdir(model_dir):
            logger.warning(
                f"⚠️ 검색분류 모델 경로 없음: '{model_dir}' — 모든 입력을 chat으로 처리합니다."
            )
            _load_failed = True
            return None

        use_gpu = bool(server_config.FILTER.FILTER_USE_GPU)
        try:
            logger.info(f"🔹 검색분류 모델 로드 시작 (경로: {model_dir}, GPU: {use_gpu})")
            _router = IntentRouter(model_dir, use_gpu=use_gpu)
            logger.info("✅ 검색분류 모델 로드 완료")
        except Exception as e:
            _load_failed = True
            logger.error(f"❌ 검색분류 모델 로드 실패: {e} — 모든 입력을 chat으로 처리합니다.")
        return _router


def classify(text: str) -> dict:
    """발화를 분류한다. 라우터 사용 불가 시 chat 폴백 — 채팅은 계속 동작해야 한다."""
    router = get_router()
    if router is None:
        return {"label": "chat", "confidence": 1.0, "rule": "router_unavailable"}
    try:
        return router.route(text)
    except Exception as e:
        logger.error(f"❌ 검색분류 추론 실패: {e} — chat으로 폴백")
        return {"label": "chat", "confidence": 1.0, "rule": "route_error"}
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_intent_router.py tests/test_emotion_analyzer.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/intent_router.py tests/test_intent_router.py
git commit -m "feat: 검색분류를 torch에서 ONNX Runtime으로 교체"
```

---

### Task 4: tts_client 페이로드 축소

**Files:**
- Modify: `Core/tts_client.py:113-133` (payload 부분)
- Test: `tests/test_tts_client.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_tts_client.py` 전체 내용:

```python
import Core.tts_client as tts_client
from Core.server_config import TTS


def test_payload_contains_only_supported_fields(monkeypatch):
    """ONNX TTS 서버가 무시하는 샘플링/배치 파라미터는 더 이상 보내지 않는다."""
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    def fake_post(url, json=None, timeout=None):
        captured["url"] = url
        captured["payload"] = json
        return FakeResponse()

    monkeypatch.setattr(tts_client.requests, "post", fake_post)
    monkeypatch.setattr(TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(TTS, "TEXT_SPLIT_METHOD", "cut5")

    result = tts_client.text_to_speech("안녕하세요", "happy")

    assert result == b"RIFFfake"
    payload = captured["payload"]
    assert set(payload.keys()) == {
        "text", "text_lang", "ref_audio_path", "prompt_text", "prompt_lang",
        "text_split_method", "streaming_mode", "media_type",
    }
    assert payload["text_lang"] == "ko"
    assert payload["text_split_method"] == "cut5"
    assert payload["media_type"] == "wav"


def test_unknown_emotion_falls_back_to_neutral_reference(monkeypatch):
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    monkeypatch.setattr(
        tts_client.requests, "post",
        lambda url, json=None, timeout=None: captured.update(payload=json) or FakeResponse(),
    )

    tts_client.text_to_speech("문장", "모르는감정")
    assert "neutral.wav" in captured["payload"]["ref_audio_path"]
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_tts_client.py -v`
Expected: FAIL (payload에 batch_size 등 추가 키 존재)

- [ ] **Step 3: payload 축소**

`Core/tts_client.py`의 payload 구성부(113-133행)를 다음으로 교체:

```python
    # 요청 페이로드 구성 — ONNX TTS 서버가 존중하는 파라미터만 보낸다.
    # (샘플링·배치 파라미터는 변환 시 그래프에 고정되어 서버가 무시한다)
    payload = {
        "text": text,
        "text_lang": TTS.TTS_LANGUAGE,
        "ref_audio_path": ref_path,
        "prompt_text": prompt_text,
        "prompt_lang": prompt_lang,
        "text_split_method": TTS.TEXT_SPLIT_METHOD,
        "streaming_mode": False,
        "media_type": "wav",
    }
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_tts_client.py -v`
Expected: 2 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/tts_client.py tests/test_tts_client.py
git commit -m "refactor: TTS 페이로드에서 ONNX 서버가 무시하는 파라미터 제거"
```

---

### Task 5: server_control에서 TTS GPU 환경변수 제거

**Files:**
- Modify: `Ui/server_control.py:218-219`

- [ ] **Step 1: 코드 제거**

`Ui/server_control.py` 218-219행에서 TTS용 CUDA 주입을 삭제한다:

```python
        # 삭제할 코드:
        if hasattr(server_config.TTS, "GPU_TTS"):
            env_tts.insert("CUDA_VISIBLE_DEVICES", str(server_config.TTS.GPU_TTS))
```

삭제 후 `env_tts = QProcessEnvironment(env)`(213행)는 그대로 둔다 — TTS 프로세스는 여전히 공통 환경(DB/PATH)을 물려받아야 한다. ONNX 서버는 WebGPU/CPU를 스스로 선택하므로 CUDA_VISIBLE_DEVICES가 필요 없다.

- [ ] **Step 2: 테스트 확인**

Run: `python -m pytest tests/test_server_control.py -v`
Expected: 전부 PASS (기존 테스트는 GPU_TTS를 참조하지 않음)

- [ ] **Step 3: 커밋**

```bash
git add Ui/server_control.py
git commit -m "refactor: ONNX TTS 서버는 EP 자동선택이므로 CUDA_VISIBLE_DEVICES 주입 제거"
```

---

### Task 6: SQL 레이어 정리 (스키마 축소 + 마이그레이션 문서)

**Files:**
- Modify: `Core/sql_schema.py` (EXPECTED_SCHEMA, INSERT_DEFAULT_SERVER_SETTINGS_SQL)
- Modify: `Core/sql.py` (fetch_tts_settings, fetch_filter_settings, insert_default_server_settings, save_command)
- Modify: `tests/test_sql_filter.py`, `tests/test_sql_register.py`
- Rewrite: `docs/sql/server_settings_schema.sql`
- Create: `docs/sql/2026-07-23-onnx-migration-drop-columns.sql`

**제거 컬럼 15개:** `gpu_tts`, `tts_batch_size`, `tts_parallel_infer`, `tts_split_bucket`, `tts_seed`, `tts_top_k`, `tts_top_p`, `tts_temperature`, `tts_repetition_penalty`, `tts_speed_factor`, `gpu_filter`, `emotion_location`, `emotion_model_file`, `router_location`, `router_model_file`
**변경:** `tts_language` 기본값 `'auto'` → `'ko'`

- [ ] **Step 1: 테스트 갱신 (실패 상태로 만들기)**

`tests/test_sql_filter.py`에서:
- `FILTER_COLUMNS`를 `("filter_use_gpu",)`로 교체.
- `test_fetch_filter_settings_selects_all_filter_columns`에 제거 컬럼 부재 검증 추가:

```python
FILTER_COLUMNS = ("filter_use_gpu",)
REMOVED_FILTER_COLUMNS = (
    "emotion_location", "emotion_model_file",
    "router_location", "router_model_file", "gpu_filter",
)


def test_fetch_filter_settings_selects_all_filter_columns(monkeypatch):
    cursor = FakeCursor(row={c: "" for c in FILTER_COLUMNS})
    db = _make_db(monkeypatch, cursor)

    result = db.fetch_filter_settings()

    assert result is not None
    query = cursor.queries[0]
    for col in FILTER_COLUMNS:
        assert col in query, f"fetch_filter_settings가 {col} 컬럼을 조회하지 않습니다"
    for col in REMOVED_FILTER_COLUMNS:
        assert col not in query, f"제거된 컬럼 {col}이 여전히 조회됩니다"
```

- `test_save_command_includes_filter_columns`는 그대로 두되 FILTER_COLUMNS 축소로 자동 반영됨. 파일 끝에 제거 컬럼 회귀 테스트 추가:

```python
def test_save_command_excludes_removed_columns(monkeypatch):
    """ONNX 전환으로 제거된 컬럼이 UPSERT에 남아있으면 안 된다."""
    captured = {}

    class CapturingCursor(FakeCursor):
        def execute(self, query, params=None):
            captured["query"] = query
            captured["params"] = params

    db = _make_db(monkeypatch, CapturingCursor())
    assert db.save_command() is True
    removed = REMOVED_FILTER_COLUMNS + (
        "gpu_tts", "tts_batch_size", "tts_parallel_infer", "tts_split_bucket",
        "tts_seed", "tts_top_k", "tts_top_p", "tts_temperature",
        "tts_repetition_penalty", "tts_speed_factor",
    )
    for col in removed:
        assert col not in captured["query"], f"제거된 컬럼 {col}이 UPSERT에 남아있습니다"
```

`tests/test_sql_register.py`의 `test_expected_schema_covers_all_code_columns`에서 `required` 집합을 새 스키마로 교체 (제거 15개를 빼고 나머지 유지):

```python
    required = {
        "id", "memory_summary_enable", "character_concept", "character_name",
        "command_feedback", "command_search", "llm_location", "llm_model_file",
        "context_length", "tts_enable", "cpu_threads",
        "llm_cache_quant", "llm_tensor_parallel", "llm_gpu_index", "llm_gpu_split",
        "llm_mmproj_path", "llm_lora_path", "llm_stock_mode",
        "llm_gpu_layers", "llm_temperature", "llm_top_k", "llm_top_p", "llm_min_p",
        "llm_repetition_penalty", "llm_presence_penalty", "llm_frequency_penalty",
        "tts_text_split_method", "tts_language",
        "filter_use_gpu",
    }
    assert required <= expected, f"누락: {required - expected}"
    # ONNX 전환으로 제거된 컬럼이 신규 DB에 다시 생기지 않아야 한다
    removed = {
        "gpu_tts", "tts_batch_size", "tts_parallel_infer", "tts_split_bucket",
        "tts_seed", "tts_top_k", "tts_top_p", "tts_temperature",
        "tts_repetition_penalty", "tts_speed_factor", "gpu_filter",
        "emotion_location", "emotion_model_file", "router_location", "router_model_file",
    }
    assert not (removed & expected), f"제거 대상 컬럼이 스키마에 남아있음: {removed & expected}"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_sql_filter.py tests/test_sql_register.py -v`
Expected: 새 검증들 FAIL

- [ ] **Step 3: Core/sql_schema.py 갱신**

`EXPECTED_SCHEMA["serverSettings"]["columns"]`에서 제거 15개 컬럼 항목을 삭제하고 `"tts_language": "VARCHAR(10) DEFAULT 'ko'"`로 변경.

`INSERT_DEFAULT_SERVER_SETTINGS_SQL`을 다음으로 교체:

```python
# 주의: 플레이스홀더 순서는 Core/sql.py::insert_default_server_settings의 values 튜플과 반드시 일치해야 한다.
INSERT_DEFAULT_SERVER_SETTINGS_SQL = """ \
      INSERT INTO serverSettings \
      (id, memory_summary_enable, character_concept, command_feedback, command_search, character_name, \
       llm_location, llm_model_file, llm_mmproj_path, llm_lora_path, llm_stock_mode, \
       context_length, tts_enable, cpu_threads, \
       llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, llm_gpu_layers, \
       llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
       llm_frequency_penalty, \
       tts_text_split_method, tts_language, filter_use_gpu) \
      VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
              %s, %s, %s, %s, %s, \
              %s, %s, %s, %s, %s, %s, %s, \
              %s, %s, %s); \
"""
```

- [ ] **Step 4: Core/sql.py 갱신**

`fetch_tts_settings`의 SELECT를:

```sql
SELECT tts_enable, tts_text_split_method, tts_language FROM serverSettings LIMIT 1;
```

`fetch_filter_settings`의 SELECT를:

```sql
SELECT filter_use_gpu FROM serverSettings LIMIT 1;
```

`insert_default_server_settings`의 values 튜플을 새 INSERT 컬럼 순서에 맞춰 교체:

```python
                values = (
                    1 if server_config.LLM.MEMORY_SUMMARY_ENABLE else 0,
                    "", "", "", "",
                    server_config.LLM.LOCATION,
                    server_config.LLM.LOCATION_MODEL,
                    server_config.LLM.MMPROJ_PATH,
                    server_config.LLM.LORA_PATH,
                    1 if server_config.LLM.STOCK_MODE else 0,
                    server_config.LLM.CONTEXT,
                    1 if server_config.TTS.TTS_ENABLE else 0,
                    server_config.LLM.CPU_THREADS,
                    server_config.LLM.CACHE_QUANT,
                    1 if server_config.LLM.TENSOR_PARALLEL else 0,
                    server_config.LLM.GPU_INDEX,
                    server_config.LLM.GPU_SPLIT,
                    server_config.LLM.GPU_LAYERS,
                    server_config.LLM.TEMPERATURE,
                    server_config.LLM.TOP_K,
                    server_config.LLM.TOP_P,
                    server_config.LLM.MIN_P,
                    server_config.LLM.REPETITION_PENALTY,
                    server_config.LLM.PRESENCE_PENALTY,
                    server_config.LLM.FREQUENCY_PENALTY,
                    server_config.TTS.TEXT_SPLIT_METHOD,
                    server_config.TTS.TTS_LANGUAGE,
                    1 if server_config.FILTER.FILTER_USE_GPU else 0,
                )
```

`save_command`의 SQL과 values를 다음으로 교체 (컬럼 29개 + id):

```python
        sql = """ \
              INSERT INTO serverSettings \
              (id, memory_summary_enable, character_concept, character_name, command_feedback, command_search, \
               llm_location, llm_model_file, llm_mmproj_path, llm_lora_path, llm_stock_mode, \
               context_length, tts_enable, cpu_threads, \
               llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, llm_gpu_layers, \
               llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
               llm_frequency_penalty, \
               tts_text_split_method, tts_language, filter_use_gpu) \
              VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s) ON DUPLICATE KEY \
              UPDATE \
                  memory_summary_enable = VALUES(memory_summary_enable), \
                  character_concept = VALUES(character_concept), \
                  character_name = VALUES(character_name), \
                  command_feedback = VALUES(command_feedback), \
                  command_search = VALUES(command_search), \
                  llm_location = VALUES(llm_location), \
                  llm_model_file = VALUES(llm_model_file), \
                  llm_mmproj_path = VALUES(llm_mmproj_path), \
                  llm_lora_path = VALUES(llm_lora_path), \
                  llm_stock_mode = VALUES(llm_stock_mode), \
                  context_length = VALUES(context_length), \
                  tts_enable = VALUES(tts_enable), \
                  cpu_threads = VALUES(cpu_threads), \
                  llm_cache_quant = VALUES(llm_cache_quant), \
                  llm_tensor_parallel = VALUES(llm_tensor_parallel), \
                  llm_gpu_index = VALUES(llm_gpu_index), \
                  llm_gpu_split = VALUES(llm_gpu_split), \
                  llm_gpu_layers = VALUES(llm_gpu_layers), \
                  llm_temperature = VALUES(llm_temperature), \
                  llm_top_k = VALUES(llm_top_k), \
                  llm_top_p = VALUES(llm_top_p), \
                  llm_min_p = VALUES(llm_min_p), \
                  llm_repetition_penalty = VALUES(llm_repetition_penalty), \
                  llm_presence_penalty = VALUES(llm_presence_penalty), \
                  llm_frequency_penalty = VALUES(llm_frequency_penalty), \
                  tts_text_split_method = VALUES(tts_text_split_method), \
                  tts_language = VALUES(tts_language), \
                  filter_use_gpu = VALUES(filter_use_gpu); \
        """
        values = (
            1 if server_config.LLM.MEMORY_SUMMARY_ENABLE else 0,
            server_config.LLM.LLM_CHAT_FORMAT,
            server_config.LLM.LLM_CHARACTER_NAME,
            server_config.LLM.LLM_FEEDBACK_FORMAT,
            server_config.LLM.LLM_RAG_SEARCH_FORMAT,
            server_config.LLM.LOCATION,
            server_config.LLM.LOCATION_MODEL,
            server_config.LLM.MMPROJ_PATH,
            server_config.LLM.LORA_PATH,
            1 if server_config.LLM.STOCK_MODE else 0,
            server_config.LLM.CONTEXT,
            1 if server_config.TTS.TTS_ENABLE else 0,
            server_config.LLM.CPU_THREADS,
            server_config.LLM.CACHE_QUANT,
            1 if server_config.LLM.TENSOR_PARALLEL else 0,
            server_config.LLM.GPU_INDEX,
            server_config.LLM.GPU_SPLIT,
            server_config.LLM.GPU_LAYERS,
            server_config.LLM.TEMPERATURE,
            server_config.LLM.TOP_K,
            server_config.LLM.TOP_P,
            server_config.LLM.MIN_P,
            server_config.LLM.REPETITION_PENALTY,
            server_config.LLM.PRESENCE_PENALTY,
            server_config.LLM.FREQUENCY_PENALTY,
            server_config.TTS.TEXT_SPLIT_METHOD,
            server_config.TTS.TTS_LANGUAGE,
            1 if server_config.FILTER.FILTER_USE_GPU else 0,
        )
```

또한 `Core/sql.py` 파일 상단 주석(8-9행)의 `server_settings_schema.sql (필터 탭: emotion/router/GPU 컬럼 6개)` 설명을 새 현실에 맞게 갱신한다 (예: "serverSettings 전체 스키마").

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/test_sql_filter.py tests/test_sql_register.py -v`
Expected: 전부 PASS

- [ ] **Step 6: 마이그레이션 SQL 신규 작성**

`docs/sql/2026-07-23-onnx-migration-drop-columns.sql` 전체 내용:

```sql
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/2026-07-23-onnx-migration-drop-columns.sql
-- ONNX 전환(2026-07-23)으로 쓰임이 없어진 serverSettings 컬럼 정리.
-- 서버 코드는 런타임 DDL을 실행하지 않으므로 관리자가 직접 실행한다:
--   mysql -u <user> -p <database> < 2026-07-23-onnx-migration-drop-columns.sql
-- 주의: 실행하지 않아도 서버 동작에는 무해하다 (코드가 해당 컬럼을 더 이상
-- 읽거나 쓰지 않음). 이미 지운 컬럼이 있으면 해당 문장만 오류가 나며 무시해도 된다.
-- ──────────────────────────────────────────────────────────────────────────────

-- TTS 샘플링/배치 옵션 (ONNX 그래프에 고정되어 서버가 무시)
ALTER TABLE serverSettings DROP COLUMN tts_batch_size;
ALTER TABLE serverSettings DROP COLUMN tts_parallel_infer;
ALTER TABLE serverSettings DROP COLUMN tts_split_bucket;
ALTER TABLE serverSettings DROP COLUMN tts_seed;
ALTER TABLE serverSettings DROP COLUMN tts_top_k;
ALTER TABLE serverSettings DROP COLUMN tts_top_p;
ALTER TABLE serverSettings DROP COLUMN tts_temperature;
ALTER TABLE serverSettings DROP COLUMN tts_repetition_penalty;
ALTER TABLE serverSettings DROP COLUMN tts_speed_factor;

-- GPU 인덱스 (ONNX Runtime EP 자동 선택으로 대체)
ALTER TABLE serverSettings DROP COLUMN gpu_tts;
ALTER TABLE serverSettings DROP COLUMN gpu_filter;

-- 감정/검색 모델 경로 (Models/Emotion/Emotion, Models/Search/Search 고정 경로로 대체)
ALTER TABLE serverSettings DROP COLUMN emotion_location;
ALTER TABLE serverSettings DROP COLUMN emotion_model_file;
ALTER TABLE serverSettings DROP COLUMN router_location;
ALTER TABLE serverSettings DROP COLUMN router_model_file;

-- TTS 언어 기본값 변경 (auto는 한자 구간이 zh로 감지되어 zero-BERT 품질 저하 가능)
ALTER TABLE serverSettings ALTER COLUMN tts_language SET DEFAULT 'ko';
-- (선택) 기존 auto 설정을 권장값으로 갱신하려면 아래 주석을 해제하고 실행:
-- UPDATE serverSettings SET tts_language = 'ko' WHERE tts_language = 'auto';
```

- [ ] **Step 7: docs/sql/server_settings_schema.sql 재작성**

전체 내용을 새 스키마 기준으로 교체:

```sql
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/server_settings_schema.sql
-- serverSettings 컬럼 보강용 SQL (구버전 DB 업그레이드).
-- 신규 DB는 UI의 'SQL 테이블 등록' 버튼(Core/sql_schema.py::register_schema)으로
-- 전체 스키마가 생성되므로 이 파일이 필요 없다.
-- 보안 결정(2026-07-17): 서버 코드는 런타임에 DDL(ALTER TABLE)을 실행하지 않으므로,
-- 사용 중인 MySQL에서 이 파일을 한 번 직접 실행해야 한다.
-- 이미 컬럼이 있으면 해당 문장만 "Duplicate column name" 오류가 나며, 무시해도 된다.
-- ONNX 전환(2026-07-23) 이후 구컬럼 정리는 2026-07-23-onnx-migration-drop-columns.sql 참고.
-- ──────────────────────────────────────────────────────────────────────────────

-- 필터 공용 디바이스 설정: GPU 사용 여부 (0=CPU 모드, 1=WebGPU 시도 후 CPU 폴백)
ALTER TABLE serverSettings ADD COLUMN filter_use_gpu TINYINT(1) DEFAULT 0;
```

- [ ] **Step 8: 커밋**

```bash
git add Core/sql_schema.py Core/sql.py tests/test_sql_filter.py tests/test_sql_register.py docs/sql/server_settings_schema.sql docs/sql/2026-07-23-onnx-migration-drop-columns.sql
git commit -m "feat: serverSettings에서 ONNX 전환으로 불필요해진 15개 컬럼 제거 + 마이그레이션 SQL"
```

---

### Task 7: server_config 정리 (TTS 3필드 + 고정 모델 경로)

**Files:**
- Modify: `Core/server_config.py`
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 테스트 갱신**

`tests/test_server_config.py`에서 `test_filter_settings_defaults`와 `test_filter_settings_loaded_from_config`를 다음으로 교체:

```python
def test_filter_settings_defaults(restore_config_after):
    """필터 설정: 모델 경로는 Models/ 하위 고정, GPU는 기본 CPU 모드."""
    server_config._apply({})
    assert server_config.FILTER.LOCATION_ROUTER == os.path.join(
        server_config.DOWNLOAD_DIR, "Search", "Search")
    assert server_config.EMOTION.LOCATION_EMOTION == os.path.join(
        server_config.DOWNLOAD_DIR, "Emotion", "Emotion")
    assert server_config.FILTER.FILTER_USE_GPU is False


def test_filter_gpu_flag_loaded_from_config(restore_config_after):
    server_config._apply({"FILTER_USE_GPU": True})
    assert server_config.FILTER.FILTER_USE_GPU is True


def test_filter_model_paths_are_fixed(restore_config_after):
    """구버전 config.json에 경로 키가 남아 있어도 고정 경로가 유지되어야 한다."""
    server_config._apply({
        "LOCATION_ROUTER": "D:/legacy/router", "ROUTER_NAME": "m.safetensors",
        "LOCATION_EMOTION": "D:/legacy/emotion", "EMOTION_NAME": "e.safetensors",
        "GPU_FILTER": 3,
    })
    assert "legacy" not in server_config.FILTER.LOCATION_ROUTER
    assert "legacy" not in server_config.EMOTION.LOCATION_EMOTION
    assert not hasattr(server_config.FILTER, "GPU_FILTER")
    assert not hasattr(server_config.FILTER, "ROUTER_NAME")
    assert not hasattr(server_config.EMOTION, "EMOTION_NAME")


def test_tts_settings_reduced_to_three_fields(restore_config_after):
    """TTS 설정은 활성화/언어/문장분할 3개만 남는다. 언어 기본값은 ko."""
    server_config._apply({})
    assert server_config.TTS.TTS_ENABLE is False
    assert server_config.TTS.TTS_LANGUAGE == "ko"
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut5"
    for removed in ("LOCATION_GPT", "GPT_NAME", "LOCATION_CKPT", "CKPT_NAME",
                    "BATCH_SIZE", "PARALLEL_INFER", "SPLIT_BUCKET", "SEED",
                    "TOP_K", "TOP_P", "TEMPERATURE", "REPETITION_PENALTY",
                    "SPEED_FACTOR", "GPU_TTS"):
        assert not hasattr(server_config.TTS, removed), f"{removed}가 아직 남아있습니다"


def test_tts_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "TTS_ENABLE": True, "TTS_LANGUAGE": "ja", "TEXT_SPLIT_METHOD": "cut3",
    })
    assert server_config.TTS.TTS_ENABLE is True
    assert server_config.TTS.TTS_LANGUAGE == "ja"
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut3"
```

파일 상단에 `import os` 추가.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 새 테스트들 FAIL

- [ ] **Step 3: server_config.py 수정**

`class TTS`를 다음으로 교체:

```python
class TTS:
    """TTS (Text-to-Speech) 관련 설정.

    모델(Lucia e20)은 Core/GptSoVits의 ONNX 파일에 내장되어 있어 경로 설정이 없다.
    샘플링 파라미터도 변환 시 그래프에 고정되어 서버가 무시하므로 두지 않는다.
    """
    TTS_ENABLE: bool = False        # TTS 서버 기동 여부
    TTS_LANGUAGE: str = "ko"        # auto는 한자 구간 zh 감지 시 품질 저하 가능 → ko 권장
    TEXT_SPLIT_METHOD: str = "cut5" # 문장 분할 방식 (ONNX 서버도 존중)
```

`class EMOTION`/`class FILTER`를 다음으로 교체:

```python
class EMOTION:
    """감정 분석 모델 설정 — ONNX 산출물 고정 경로 (Models/Emotion/Emotion)"""
    LOCATION_EMOTION: str = os.path.join(DOWNLOAD_DIR, "Emotion", "Emotion")

class FILTER:
    """필터(감정분석 + 검색분류 라우터) 공통 설정.
    두 모델은 같이 on/off 되고 같은 방식(WebGPU EP→CPU 폴백)으로 구동된다."""
    LOCATION_ROUTER: str = os.path.join(DOWNLOAD_DIR, "Search", "Search")  # 고정 경로
    FILTER_USE_GPU: bool = False  # False면 CPU 모드
```

`_apply()`에서:
- TTS 블록(180-197행)을 다음 3줄로 교체:

```python
    # TTS
    TTS.TEXT_SPLIT_METHOD = data.get("TEXT_SPLIT_METHOD", "cut5")
    TTS.TTS_LANGUAGE = data.get("TTS_LANGUAGE", "ko")
    TTS.TTS_ENABLE = data.get("TTS_ENABLE", False)
```

- EMOTION 블록(163-165행) 삭제 (고정 경로는 클래스 정의에서 이미 설정됨).
- FILTER 블록(167-171행)을 다음 1줄로 교체:

```python
    # FILTER (감정분석/검색분류 공통 GPU on/off — 경로는 고정)
    FILTER.FILTER_USE_GPU = bool(data.get("FILTER_USE_GPU", False))
```

- [ ] **Step 4: 통과 확인 + 전체 회귀 확인**

Run: `python -m pytest tests/ -q`
Expected: UI 관련 테스트(test_ui_controllers의 필터 경로 테스트 등)만 실패할 수 있음 — 그 실패 목록을 기록하고, Task 8~9에서 해소한다. Core 테스트(test_server_config, test_sql_*, test_emotion_*, test_intent_* 등)는 전부 PASS여야 한다.

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "refactor: server_config TTS 3필드 축소 + 감정/검색 모델 경로 고정"
```

---

### Task 8: untitled.ui 정리 (TTS 탭 + 필터 탭)

**Files:**
- Modify: `Ui/untitled.ui`

XML `<item>` 블록 단위로 제거한다. 각 위젯의 **바깥 `<item>` 태그까지 포함**해서 지워야 레이아웃이 깨지지 않는다. 제거 후 반드시 로드 검증(Step 4)을 통과할 것.

- [ ] **Step 1: TTS 탭 — ckpt/pth 모델 그룹 제거**

`tab_27`(TTS 탭)에서 `LLMFindGroupBox_5` 그룹박스(타이틀 "TTS 모델", 약 2557-2815행)를 감싸는 `<item>` 블록째 삭제. 하위의 `LLMFindGroupBox_3`(TTS(.ckpt)), `LLMFindGroupBox_4`(TTS(.pth)), `TTSGPTFindButton`, `TTSGPTLocationTextBrowser`, `TTSGPTModelTextBrowser`, `TTSCKPTFindButton`, `TTSCKPTLocationTextBrowser`, `TTSCKPTModelTextBrowser`, `LLMLocationGroupBox_3`, `LLMLocationGroupBox_4`가 함께 사라진다.

- [ ] **Step 2: TTS 탭 — GPU 선택 그룹과 고급 페이지 옵션 제거**

`page_3`(TTS 일반 페이지)에서:
- `GPUGroupBox_3` 그룹박스(약 3033행~, 하위 `TTSGpuGroupBox`, `TTSGpuImage0~4`, `TTSGpuLabel0~4`, `TTSradioButton0~4`, `TTSPercentLabel0~4` 포함)를 `<item>` 블록째 삭제.

`page_4`(TTS 고급 페이지)의 `LLMOutputInGroupBox_5`("처리 방식" 그리드)에서 다음 `<item>` 블록들을 삭제 (**`TextSplitMethodLabel`/`TextSplitMethodComboBox`가 있는 row 0은 유지**):
- `BatchSizeLabel`, `BatchSizeSpinBox`
- `ParallelInferLabel`, `ParallelInferWidget`(Yes/No 라디오 포함)
- `SplitBucketLabel`, `MipMapWidget_4`(SplitBucket Yes/No 라디오 컨테이너)
- `SeedLabel`, `SeedSpinBox`

`page_4`에서 `LLMOutputInGroupBox_7`(샘플링 그룹: `TopKLabel/TopKSpinBox`, `TopPLabel/TopPSpinBox`, `TemperatureLabel/TemperatureSpinBox`, `RepetitionPenaltyLabel/RepetitionPenaltySpinBox`, `SpeedFactorLabel/SpeedFactorSpinBox`)를 `<item>` 블록째 삭제.

- [ ] **Step 3: 필터 탭 — 모델 경로 그룹 + GPU 인덱스 그룹 제거**

`FilterTab`에서:
- `FilterModelGroupBox`(하위 `LLMFindGroupBox_2`/`EmotionFindButton`/`EmotionLocationTextBrowser`/`EmotionModelTextBrowser`/`LLMLocationGroupBox_2`, `RouterFindGroupBox`/`RouterFindButton`/`RouterLocationTextBrowser`/`RouterModelTextBrowser`/`RouterLocationGroupBox` 포함)를 `<item>` 블록째 삭제.
- `FilterGPUGroupBox`(하위 `FilterGpuImage0~4`, `FilterGpuLabel0~4`, `FilterradioButton0~4`, `FilterPercentLabel0~4` 포함)를 `<item>` 블록째 삭제.
- `FilterGpuEnableGroup`(GPU 사용 예/아니오 라디오)은 **유지**.

- [ ] **Step 4: UI 로드 검증**

Run:
```bash
python -c "import sys; from PyQt5.QtWidgets import QApplication; from PyQt5 import uic; app = QApplication(sys.argv); w = uic.loadUi('Ui/untitled.ui'); assert not hasattr(w, 'TTSGPTFindButton'); assert not hasattr(w, 'FilterradioButton0'); assert not hasattr(w, 'TopKSpinBox'); assert hasattr(w, 'TextSplitMethodComboBox'); assert hasattr(w, 'FilterGpuEnableYes'); assert hasattr(w, 'LanguageComboBox'); print('UI OK')"
```
Expected: `UI OK` (XML 파싱 오류 시 삭제 범위의 여닫는 태그 짝을 재확인)

- [ ] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "ui: TTS ckpt/pth·무시 옵션·GPU 선택, 필터 모델 경로·GPU 인덱스 위젯 제거"
```

---

### Task 9: gpu_panel 정리 (TTS/필터 GPU 슬롯 로직 제거)

**Files:**
- Modify: `Ui/gpu_panel.py`
- Modify: `Ui/config_binding.py:341` (collect_gpu_settings 호출부 — Task 10에서 마무리하므로 여기서는 gpu_panel만)
- Test: `tests/test_ui_controllers.py` (GpuPanel 관련 부분)

- [ ] **Step 1: gpu_panel.py 수정**

- `update_gpu_info()`: `first_valid_tts_gpu_radio_set` 변수, `_setup_tts_gpu_widget`/`_setup_filter_gpu_widget` 호출(2·3번 블록), 루프 끝의 `if gpu_exists and not first_valid_tts_gpu_radio_set:` 블록 삭제. 실패 안내 라벨 루프의 `("GpuLabel0", "TTSGpuLabel0", "FilterGpuLabel0")`를 `("GpuLabel0",)`로 축소.
- `_setup_tts_gpu_widget`, `_setup_filter_gpu_widget`, `_setup_radio_gpu_widget` 메서드 삭제.
- `update_gpu_usage()`: TTS/필터 라벨 갱신 블록(2·3번) 삭제, 루프 주석 갱신.
- `collect_gpu_settings()`: `tts_gpu_val`/`filter_gpu_val` 수집 로직 삭제, 반환을 `(gpu_index_str, gpu_split_str, gpu_list)` 3-튜플로 변경. docstring도 갱신.
- 파일 상단 주석의 "LLM/TTS/필터 탭의 GPU 슬롯"을 "LLM 탭의 GPU 슬롯"으로 갱신.

- [ ] **Step 2: test_ui_controllers.py의 GpuPanel 관련 갱신**

- `update_gpu_info`를 부분 실행하는 가짜 self(`_setup_tts_gpu_widget=...`, `_setup_filter_gpu_widget=...` 람다 주입부)에서 해당 두 키 제거, `TTSGpuLabel0=QLabel()` 위젯 제거 (약 306-312행 및 유사 픽스처 전부 — 파일 내 `_setup_tts_gpu_widget` 검색으로 전수 확인).
- collect_gpu_settings 반환값을 검증하는 테스트가 있으면 3-튜플로 갱신 (파일 내 `collect_gpu_settings` 검색).

- [ ] **Step 3: 테스트 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v -k "gpu or Gpu"`
Expected: GpuPanel 관련 테스트 PASS (필터 UI 테스트는 Task 10에서 처리)

- [ ] **Step 4: 커밋**

```bash
git add Ui/gpu_panel.py tests/test_ui_controllers.py
git commit -m "refactor: gpu_panel에서 TTS/필터 GPU 슬롯 로직 제거 (LLM 전용화)"
```

---

### Task 10: config_binding 정리

**Files:**
- Modify: `Ui/config_binding.py`
- Test: `tests/test_ui_controllers.py` (필터 `_apply_filter_ui` 테스트 재작성)

- [ ] **Step 1: 테스트 갱신**

`tests/test_ui_controllers.py`의 "필터 탭 (_apply_filter_ui) 테스트" 섹션을 다음으로 교체 (경로/라디오 인덱스 관련 테스트 삭제):

```python
# ──────────────────────────────────────────────────────────────────────────────
# 필터 탭 (_apply_filter_ui) 테스트 — 남은 항목은 GPU 사용 on/off뿐
# ──────────────────────────────────────────────────────────────────────────────

def _fake_controller_with_filter_widgets(qapp):
    """_apply_filter_ui가 필요로 하는 필터 탭 위젯만 갖춘 가짜 self를 만든다.
    .ui 기본값을 재현: FilterGpuEnableNo가 체크된 상태(=CPU 모드)로 시작한다."""
    parent = QWidget()  # autoExclusive 동작을 위해 두 라디오를 같은 부모에 둔다
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    no.setChecked(True)
    w = SimpleNamespace(FilterGpuEnableYes=yes, FilterGpuEnableNo=no)
    fake_self = SimpleNamespace(w=w)
    return fake_self, parent


def test_apply_filter_ui_enables_gpu_from_db_row(qapp):
    """DB 컬럼(filter_use_gpu=1)로 GPU 모드가 켜져야 한다."""
    fake_self, _keep = _fake_controller_with_filter_widgets(qapp)
    ConfigBinder._apply_filter_ui(fake_self, {"filter_use_gpu": 1})
    assert fake_self.w.FilterGpuEnableYes.isChecked()


def test_apply_filter_ui_applies_json_key(qapp):
    """config.json 키(FILTER_USE_GPU)도 동일하게 반영되어야 한다."""
    fake_self, _keep = _fake_controller_with_filter_widgets(qapp)
    ConfigBinder._apply_filter_ui(fake_self, {"FILTER_USE_GPU": True})
    assert fake_self.w.FilterGpuEnableYes.isChecked()


def test_apply_filter_ui_keeps_state_when_key_missing(qapp):
    """키가 없으면 기존 라디오 상태를 건드리지 않아야 한다."""
    fake_self, _keep = _fake_controller_with_filter_widgets(qapp)
    ConfigBinder._apply_filter_ui(fake_self, {})
    assert fake_self.w.FilterGpuEnableNo.isChecked()
```

(기존 `test_apply_filter_ui_syncs_gpu_state_even_without_key`, `..._applies_db_model_paths`, `..._applies_json_keys`, `..._preserves_paths_when_keys_missing`, `..._selects_saved_gpu_radio`는 삭제. `monkeypatch`로 `set_widget_text`를 가로채던 부분도 불필요.)

- [ ] **Step 2: config_binding.py 수정**

- `__init__`: `sync_filter_ui` 파라미터와 `self._sync_filter_ui` 삭제 (`sync_tts_ui`는 유지 — TTS enable 종속 위젯이 아직 있음).
- `_apply_basic_config`: TTSGPT*/TTSCKPT* 4줄(90-93행) 삭제.
- `_apply_gpu_config`: "TTS GPU 선택" 블록(109-117행) 삭제.
- `_apply_llm_tts_ui`의 "TTS 설정" 부분을 다음으로 교체:

```python
        # TTS 설정 (활성화/언어/문장분할만 — 나머지는 ONNX 서버가 무시하므로 제거됨)
        set_combo("TextSplitMethodComboBox", data.get("TEXT_SPLIT_METHOD", data.get("tts_text_split_method", "cut5")))
        set_combo("LanguageComboBox", data.get("TTS_LANGUAGE", data.get("tts_language")))
        set_radio(("MemorySummaryButtonYes", "MemorySummaryNo"),
                  data.get("MEMORY_SUMMARY_ENABLE", data.get("memory_summary_enable")))
        set_radio(("TTSEnableButtonYes", "TTSEnableNo"), data.get("TTS_ENABLE", data.get("tts_enable")))
```

(BatchSize/ParallelInfer/SplitBucket/Seed/TopK/TopP/Temperature/RepetitionPenalty/SpeedFactor 줄 삭제. `self._sync_tts_ui()` 호출은 유지.)
- `_apply_filter_ui` 전체를 다음으로 교체:

```python
    def _apply_filter_ui(self, data: dict):
        """필터 탭(GPU 사용 on/off) 설정을 UI에 반영 (JSON/DB 공용).
        모델 경로는 Models/ 하위 고정이라 UI 반영 대상이 아니다.
        키 자체가 없으면(None) 기존 라디오 상태를 건드리지 않는다."""
        use_gpu = data.get("FILTER_USE_GPU", data.get("filter_use_gpu"))
        if use_gpu is not None:
            yes = getattr(self.w, "FilterGpuEnableYes", None)
            no = getattr(self.w, "FilterGpuEnableNo", None)
            if bool(int(use_gpu)) and yes:
                yes.setChecked(True)
            elif not bool(int(use_gpu)) and no:
                no.setChecked(True)
```

- `save_config`:
  - `collect_gpu_settings()` 호출을 3-튜플 언패킹으로 변경: `gpu_index_str, gpu_split_str, gpu_list = self.gpu.collect_gpu_settings()`
  - data 딕셔너리에서 다음 키 삭제: `GPU_TTS`, `LOCATION_GPT`, `GPT_NAME`, `LOCATION_CKPT`, `CKPT_NAME`, `BATCH_SIZE`, `PARALLEL_INFER`, `SPLIT_BUCKET`, `SEED`, `TOP_K`, `TOP_P`, `TEMPERATURE`, `REPETITION_PENALTY`, `SPEED_FACTOR`, `LOCATION_EMOTION`, `EMOTION_NAME`, `LOCATION_ROUTER`, `ROUTER_NAME`, `GPU_FILTER`
  - `TEXT_SPLIT_METHOD`, `TTS_LANGUAGE`, `TTS_ENABLE`, `FILTER_USE_GPU`는 유지.

- [ ] **Step 3: 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v`
Expected: 전부 PASS (system_controller 참조 오류가 나면 Task 11 선반영 대상인지 확인)

- [ ] **Step 4: 커밋**

```bash
git add Ui/config_binding.py tests/test_ui_controllers.py
git commit -m "refactor: config_binding에서 제거된 TTS/필터 설정 바인딩 정리"
```

---

### Task 11: system_controller 정리

**Files:**
- Modify: `Ui/system_controller.py`

- [ ] **Step 1: 수정**

- 상수: `MODEL_EMOTION`, `MODEL_TTS_GPT`, `MODEL_TTS_CKPT`, `MODEL_ROUTER` 삭제 (`MODEL_LLM = 0`만 유지).
- `__init__`의 `ConfigBinder(...)` 생성에서 `sync_filter_ui=...` 인자 삭제.
- `_connect_buttons()`: `EmotionFindButton`/`RouterFindButton`/`TTSGPTFindButton`/`TTSCKPTFindButton` 연결 4블록 삭제. `FilterGpuEnableYes.toggled` 연결 블록 삭제.
- `on_filter_gpu_enable_toggled()`, `_update_filter_gpu_ui_state()` 메서드 삭제.
- `_update_tts_ui_state()`의 widgets 리스트에서 `"LLMFindGroupBox_5"`, `"GPUGroupBox_3"` 제거 (남는 것: `LoadCommandButtonTTS`, `groupBox_60`, `TTSAdvancedButton`).
- `on_model_find_button()`: `MODEL_EMOTION`/`MODEL_ROUTER`/`MODEL_TTS_GPT`/`MODEL_TTS_CKPT` 분기 삭제 (MODEL_LLM 분기만 남음).

- [ ] **Step 2: 확인**

Run: `python -m pytest tests/test_ui_controllers.py tests/test_ui_layout.py tests/test_sql_register.py -v`
Expected: 전부 PASS. `grep -n "MODEL_EMOTION\|MODEL_ROUTER\|MODEL_TTS" `로 잔존 참조가 없는지 확인 (tests 포함).

- [ ] **Step 3: 커밋**

```bash
git add Ui/system_controller.py
git commit -m "refactor: system_controller에서 감정/검색/TTS 모델 찾기 핸들러 제거"
```

---

### Task 12: model_registrys에서 TTS1 제거

**Files:**
- Modify: `Ui/model_registrys.py`
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 테스트 갱신**

`tests/test_model_registrys.py`에서:
- 21행 예외 목록을 `("Emotion", "Router")`로 축소.
- TTS1 관련 assert가 있으면 다음으로 교체/추가:

```python
def test_tts1_removed_from_registry():
    """TTS 모델은 Core/GptSoVits에 내장 — 다운로드 레지스트리에서 제거됨.
    (추후 통합 원클릭 다운로드로 이관 예정)"""
    registry = build_default_registry()
    assert "TTS1" not in registry.items
    assert "TTS1" not in registry.url_map
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_model_registrys.py -v`
Expected: 새 테스트 FAIL

- [ ] **Step 3: 구현**

`Ui/model_registrys.py`의 `build_default_registry()`에서:
- `items += ["TTS1", "Emotion", "Router"]` → `items += ["Emotion", "Router"]`
- `url_map["TTS1"] = "LuciaValentine/TTS1-hiyori-Model"` 줄과 관련 주석 삭제. 주석을 "TTS는 Core/GptSoVits ONNX에 내장되어 다운로드 대상이 아니다"로 갱신.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_model_registrys.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/model_registrys.py tests/test_model_registrys.py
git commit -m "refactor: 다운로드 레지스트리에서 TTS1 제거 (ONNX 내장으로 대체)"
```

---

### Task 13: requirements.txt 갱신 + torch-free GGUF 토크나이저 검증

**Files:**
- Modify: `requirements.txt`

- [ ] **Step 1: torch-free 검증 (스펙의 검증 게이트)**

스크래치패드에 임시 venv를 만들어 torch 없이 GGUF 내장 토크나이저 로드를 확인한다:

```bash
python -m venv "$SCRATCHPAD/venv_notorch"
"$SCRATCHPAD/venv_notorch/Scripts/pip" install "transformers==5.12.1" gguf numpy sentencepiece protobuf
"$SCRATCHPAD/venv_notorch/Scripts/python" -c "import transformers; assert not transformers.is_torch_available(); from transformers import AutoTokenizer; t = AutoTokenizer.from_pretrained(r'Models/LLM/lucia_gemma4_31B_qat_gguf-GGUF', gguf_file='gemma-4-31B_q4_0-it.gguf', fix_mistral_regex=True); print('OK', type(t).__name__, t.encode('안녕하세요')[:5])"
```

Expected: `OK ...` 출력.
**실패 시 (torch import 오류 등): 여기서 멈추고 사용자에게 보고한다** — 스펙 6장 검증 게이트. 대체 경로(gguf 패키지로 토크나이저 직접 추출)는 별도 결정 후 진행.

- [ ] **Step 2: requirements.txt 수정**

- `torch==2.11.0` 줄 삭제.
- 상단 주의 주석에서 torch CUDA 안내 삭제, ONNX 안내로 교체.
- "LLM / 모델" 섹션 아래에 추가:

```
# ONNX 추론 (감정분석/검색분류 KoElectra — 전 GPU 벤더 호환)
# GPU 가속: onnxruntime-webgpu / CPU 전용 환경은 'pip install onnxruntime'으로 대체 가능
onnxruntime-webgpu>=1.27.0
tokenizers==<Task 0에서 기록한 버전>
numpy
```

(`tokenizers`는 transformers 전이 의존성이지만 `Core/onnx_classifier.py`가 직접 import하므로 명시 고정한다.)

- [ ] **Step 3: 설치 검증**

```bash
pip install -r requirements.txt --dry-run
```
Expected: 해석 오류 없음.

- [ ] **Step 4: 커밋**

```bash
git add requirements.txt
git commit -m "build: torch 제거, onnxruntime-webgpu/tokenizers 추가 (전 GPU 벤더 호환)"
```

---

### Task 14: 실모델 스모크 + 전체 검증

**Files:** 없음 (검증)

- [ ] **Step 1: 실제 ONNX 모델 로드 스모크 (개발 머신, 실모델 2종)**

```bash
python -c "
import Core.server_config as sc
from Core.onnx_classifier import OnnxTextClassifier
for name, path in [('Emotion', sc.EMOTION.LOCATION_EMOTION), ('Search', sc.FILTER.LOCATION_ROUTER)]:
    clf = OnnxTextClassifier(path, use_gpu=False)
    top = clf.predict('오늘 정말 기분이 좋아!')[0]
    print(f'{name}: {top[\"label\"]} ({top[\"score\"]:.3f})')
"
```

Expected: Emotion은 감정 라벨(기쁨 등), Search는 라우팅 라벨(chat 등)이 출력. 오류 시 입력명/토크나이저 문제를 진단하고 onnx_classifier를 보정한다.

- [ ] **Step 2: 전체 테스트**

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS (Task 0 베이스라인에서 이미 실패하던 항목 제외)

- [ ] **Step 3: torch 미의존 정적 확인**

```bash
grep -rn "import torch\|from torch\|from transformers import AutoModel" Core/ Ui/ tests/ --include="*.py" | grep -v GptSoVits | grep -v LlamaCpp
```
Expected: 검색 결과 없음 (llm_handler의 `from transformers import AutoTokenizer`는 허용 — AutoModel이 아님).

- [ ] **Step 4: 미결 사항 기록 및 최종 커밋**

수동 미결 항목 (사용자 안내용, 세션 요약에 포함):
1. MySQL에서 `docs/sql/2026-07-23-onnx-migration-drop-columns.sql` 1회 실행 (선택 — 미실행이어도 무해)
2. GUI 기동 후 TTS/필터 탭 육안 확인 + 서버 시작 → 실발화 1회 스모크
3. 운영 venv에서 `pip uninstall torch` (requirements에서 빠졌을 뿐 기존 설치는 남아있음)

```bash
git add -A -- .
git status --short   # 의도한 파일만 남았는지 확인 후
git commit -m "chore: ONNX 전환 정합화 마무리"
```

(변경 없으면 커밋 생략.)

---

## 자체 검토 결과

- **스펙 커버리지:** 스펙 3.1~3.5(Task 1-5, 7), 4.1~4.3(Task 8-12), 5장(Task 6), 6장(Task 13), 7장(폴백 의미론 — Task 2·3 테스트), 8장(Task 14) — 전 항목 태스크 매핑 확인.
- **타입 일관성:** `OnnxTextClassifier(model_dir, use_gpu, max_length)` 시그니처와 `predict() -> [{"label","score"}]` 반환 형식이 Task 1~3에서 동일. `collect_gpu_settings()` 3-튜플 변경은 Task 9(정의)와 Task 10(호출부)에서 일치.
- **순서 안전성:** sql.py가 server_config.TTS 구필드를 참조하는 동안(Task 6 이전) server_config를 축소하지 않도록 Task 6 → Task 7 순서 고정. tts_client(Task 4)와 server_control(Task 5)도 Task 7 이전에 구필드 참조를 제거한다.
