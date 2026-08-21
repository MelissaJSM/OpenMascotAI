import Core.ai.intent_router as intent_router
import Core.runtime.server_config as server_config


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
        {"label": "news", "score": 0.95},
        {"label": "chat", "score": 0.17},
    ])
    result = router.route("오늘 무슨 사건 터졌어?")
    assert result["label"] == "news"
    assert result["rule"] == "model"
    assert result["confidence"] == 0.95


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
        def __init__(self, model_dir, use_gpu=False, pinned_so=None):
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


def test_get_router_uses_filter_gpu_index_for_pinning(monkeypatch, tmp_path):
    """FILTER_USE_GPU=True면 FILTER_GPU_INDEX로 pinned SessionOptions를 만들어
    라우터의 분류기에 넘겨야 한다."""
    captured = {}

    class SpyRouter:
        def __init__(self, model_dir, use_gpu=False, pinned_so=None):
            captured.update(use_gpu=use_gpu, pinned_so=pinned_so)

    model_dir = tmp_path / "Search"
    model_dir.mkdir()
    monkeypatch.setattr(intent_router, "_router", None)
    monkeypatch.setattr(intent_router, "_load_failed", False)
    monkeypatch.setattr(intent_router, "IntentRouter", SpyRouter)
    monkeypatch.setattr(server_config.FILTER, "LOCATION_ROUTER", str(model_dir))
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(server_config.FILTER, "FILTER_GPU_INDEX", 2, raising=False)
    monkeypatch.setattr(intent_router.onnx_device, "pinned_options_for_gpu_index",
                        lambda idx: f"SO-{idx}")

    router = intent_router.get_router()

    assert router is not None
    assert captured["use_gpu"] is True
    assert captured["pinned_so"] == "SO-2"


def test_route_low_confidence_search_falls_back_to_chat(monkeypatch):
    """검색 라벨이라도 신뢰도가 임계값 미만이면 chat — 오탐(0.50·0.68 실측)을 거른다."""
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.75)
    router = _bare_router([{"label": "books", "score": 0.50}, {"label": "chat", "score": 0.30}])
    result = router.route("사람 중.")
    assert result == {"label": "chat", "confidence": 0.5, "rule": "low_confidence"}


def test_route_high_confidence_search_passes(monkeypatch):
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.75)
    router = _bare_router([{"label": "news", "score": 0.91}])
    assert router.route("오늘 무슨 사건 터졌어?")["label"] == "news"


def test_route_chat_label_ignores_threshold(monkeypatch):
    """chat 라벨은 점수가 낮아도 그대로 chat (임계값은 검색 라벨에만 적용)."""
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.99)
    router = _bare_router([{"label": "chat", "score": 0.40}])
    assert router.route("심심해") == {"label": "chat", "confidence": 0.4, "rule": "model"}


def test_min_confidence_env_override(monkeypatch):
    import importlib
    monkeypatch.setenv("RAG_MIN_CONFIDENCE", "0.66")
    mod = importlib.reload(intent_router)
    try:
        assert mod.RAG_MIN_CONFIDENCE == 0.66
    finally:
        monkeypatch.delenv("RAG_MIN_CONFIDENCE")
        importlib.reload(intent_router)


def test_min_confidence_env_invalid_falls_back_and_clamps(monkeypatch):
    import importlib
    monkeypatch.setenv("RAG_MIN_CONFIDENCE", "abc")
    try:
        assert importlib.reload(intent_router).RAG_MIN_CONFIDENCE == intent_router._DEFAULT_MIN_CONFIDENCE
        monkeypatch.setenv("RAG_MIN_CONFIDENCE", "1.7")
        assert importlib.reload(intent_router).RAG_MIN_CONFIDENCE == 1.0
    finally:
        monkeypatch.delenv("RAG_MIN_CONFIDENCE")
        importlib.reload(intent_router)
