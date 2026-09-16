# ──────────────────────────────────────────────────────────────────────────────
# tests/test_onnx_classifier.py
# 공용 ONNX 텍스트 분류기 단위 테스트 — onnxruntime/실모델 없이 대역으로 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sys
from types import SimpleNamespace

import numpy as np
import pytest

import Core.emotion.onnx_classifier as oc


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
        monkeypatch.setattr(oc, "create_session", lambda path, gpu, pinned_so=None: session)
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
    monkeypatch.setattr(oc, "create_session", lambda path, gpu, pinned_so=None: FakeSession([1.0]))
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


def test_create_session_uses_pinned_session_options(monkeypatch):
    """pinned_so가 있으면 sess_options 경로로 세션을 만든다 (providers 미지정)."""
    calls = []

    class FakeOrt:
        class InferenceSession:
            def __new__(cls, path, sess_options=None, providers=None):
                calls.append({"sess_options": sess_options, "providers": providers})
                return "pinned-session"
    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)

    session = oc.create_session("model.onnx", use_gpu=True, pinned_so="SO")

    assert session == "pinned-session"
    assert calls[0]["sess_options"] == "SO"
    assert calls[0]["providers"] is None


def test_create_session_pinned_failure_falls_back_to_default_gpu(monkeypatch):
    """지정 GPU 세션 실패 → 기본 WebGPU → (실패 시) CPU 폴백 체인 유지."""
    calls = []

    class FakeOrt:
        class InferenceSession:
            def __new__(cls, path, sess_options=None, providers=None):
                calls.append({"sess_options": sess_options, "providers": providers})
                if sess_options is not None:
                    raise RuntimeError("pinned device lost")
                return "fallback-session"
    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)

    session = oc.create_session("model.onnx", use_gpu=True, pinned_so="SO")

    assert session == "fallback-session"
    assert calls[1]["providers"] == ["WebGpuExecutionProvider", "CPUExecutionProvider"]


def test_softmax_is_numerically_stable():
    probs = oc.softmax(np.asarray([1000.0, 1000.0]))
    assert np.allclose(probs, [0.5, 0.5])
