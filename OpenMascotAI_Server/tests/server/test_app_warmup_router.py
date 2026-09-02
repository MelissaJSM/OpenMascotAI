# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_app_warmup_router.py
# 기동 워밍업의 KoELECTRA 라우터 로드가 AUTOSEARCH(기본 off)를 따르는지.
# off면 Lib/Search 모델이 없어도 기동에 영향이 없어야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import Core.server.app as app


def test_warmup_router_skipped_when_autosearch_off(monkeypatch):
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    monkeypatch.setattr(app.intent_router, "get_router",
                        lambda: (_ for _ in ()).throw(AssertionError("라우터를 로드하면 안 된다")))
    assert app._warmup_router() is False


def test_warmup_router_loaded_when_autosearch_on(monkeypatch):
    monkeypatch.setenv("AUTOSEARCH", "on")
    router_instance = object()
    calls = []
    monkeypatch.setattr(app.intent_router, "get_router", lambda: (calls.append(1), router_instance)[1])
    assert app._warmup_router() is True
    assert calls == [1]


def test_warmup_router_false_when_autosearch_on_but_model_missing(monkeypatch):
    """AUTOSEARCH=on인데 get_router()가 None을 돌려주면(모델 폴더 없음) False — 예외를 던지지 않는다."""
    monkeypatch.setenv("AUTOSEARCH", "on")
    monkeypatch.setattr(app.intent_router, "get_router", lambda: None)
    assert app._warmup_router() is False


def test_warmup_router_swallows_load_errors(monkeypatch):
    monkeypatch.setenv("AUTOSEARCH", "on")
    monkeypatch.setattr(app.intent_router, "get_router",
                        lambda: (_ for _ in ()).throw(RuntimeError("no model")))
    assert app._warmup_router() is False
