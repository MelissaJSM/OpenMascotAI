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
    loaded = []
    monkeypatch.setattr(app.intent_router, "get_router", lambda: loaded.append(1))
    assert app._warmup_router() is True
    assert loaded == [1]


def test_warmup_router_swallows_load_errors(monkeypatch):
    monkeypatch.setenv("AUTOSEARCH", "on")
    monkeypatch.setattr(app.intent_router, "get_router",
                        lambda: (_ for _ in ()).throw(RuntimeError("no model")))
    assert app._warmup_router() is False
