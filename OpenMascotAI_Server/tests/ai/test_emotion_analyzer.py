import os

import pytest

import Core.ai.emotion_analyzer as ea
import Core.runtime.server_config as server_config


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
        def __init__(self, model_dir, use_gpu=False, max_length=128, pinned_so=None):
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


def test_load_uses_filter_gpu_index_for_pinning(monkeypatch):
    """FILTER_USE_GPU=True면 FILTER_GPU_INDEX로 pinned SessionOptions를 만들어
    분류기에 넘겨야 한다."""
    captured = {}

    class FakeClf:
        def __init__(self, model_dir, use_gpu=False, max_length=128, pinned_so=None):
            captured.update(use_gpu=use_gpu, pinned_so=pinned_so)

    monkeypatch.setattr(ea, "OnnxTextClassifier", FakeClf)
    monkeypatch.setattr(ea, "_classifier", None)
    monkeypatch.setattr(ea, "_load_failed", False)
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(server_config.FILTER, "FILTER_GPU_INDEX", 2, raising=False)
    monkeypatch.setattr(ea.onnx_device, "pinned_options_for_gpu_index",
                        lambda idx: f"SO-{idx}")
    monkeypatch.setattr(os.path, "isdir", lambda p: True)

    ea.load_emotion_model()

    assert captured["use_gpu"] is True
    assert captured["pinned_so"] == "SO-2"


def test_analyze_emotion_strips_known_names(monkeypatch):
    """중립 포화 완화(2026-08-27) — 캐릭터·유저 이름(+호칭·조사)은 분석 입력에서 제거된다.
    학습 데이터 도메인 충돌로 이름 호명이 문장 전체를 중립 1.0으로 뒤집는 실측 때문."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    captured = {}

    class _Fake:
        def predict(self, text):
            captured["text"] = text
            return [{"label": "분노", "score": 0.9}, {"label": "중립", "score": 0.1}]

    monkeypatch.setattr(ea, "_classifier", _Fake())
    out = ea.analyze_emotion("멜리사님는 화나게 하고, 루시아가 화났어요!")
    assert out == "angry"
    assert "멜리사" not in captured["text"] and "루시아" not in captured["text"]
    assert "님" not in captured["text"]          # 이름에 붙은 호칭까지 제거
    assert "화나게 하고" in captured["text"]     # 본문은 보존


def test_analyze_emotion_keeps_text_when_names_unset(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    captured = {}

    class _Fake:
        def predict(self, text):
            captured["text"] = text
            return [{"label": "기쁨", "score": 0.9}]

    monkeypatch.setattr(ea, "_classifier", _Fake())
    ea.analyze_emotion("오늘 정말 즐거웠어요!")
    assert captured["text"] == "오늘 정말 즐거웠어요!"


def test_strip_known_names_pure_cases(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    s = ea._strip_known_names
    assert s("멜리사님는 나한테 일만 시키지!") == "나한테 일만 시키지!"
    assert s("루시아님이 보고 싶어요") == "보고 싶어요"
    assert s("멜리사! 정말 화가 난다!") == "! 정말 화가 난다!" or s("멜리사! 정말 화가 난다!") == "정말 화가 난다!"
    assert s("이름 없는 문장") == "이름 없는 문장"


def test_analyze_emotion_survives_predict_exception(monkeypatch):
    """추론 시점 예외(EP 크래시 등)에도 채팅 파이프라인이 죽지 않고 neutral 폴백."""
    class BrokenClassifier:
        def predict(self, text):
            raise RuntimeError("EP crashed")

    monkeypatch.setattr(ea, "_classifier", BrokenClassifier())
    monkeypatch.setattr(ea, "_load_failed", False)

    assert ea.analyze_emotion("문장") == "neutral"
    assert ea.analyze_emotion("문장", return_all_scores=True) == []
    assert ea.analyze_emotion("문장", top_k=2) == []
