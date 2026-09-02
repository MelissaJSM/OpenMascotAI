# tests/server/test_speaker_store.py
import pytest

import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.server import speaker_store


@pytest.fixture(autouse=True)
def _fresh():
    speaker_store.invalidate()
    yield
    speaker_store.invalidate()


def _profile(model=None):
    return {"model": model or server_config.SPEAKER.MODEL_FILE, "dim": 2,
            "embedding": [1.0, 0.0], "samples": [[1.0, 0.0]]}


def test_get_empty_and_status_not_enrolled(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: False)
    assert speaker_store.get() == {}
    assert speaker_store.status() == {"speaker_enrolled": False, "speaker_stale": False, "speaker_ready": False}


def test_save_then_get_uses_cache_and_db(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    assert speaker_store.save(_profile()) is True
    assert speaker_store.get()["embedding"] == [1.0, 0.0]
    speaker_store.invalidate()                      # DB에서 다시 읽어도 같아야 한다
    assert speaker_store.get()["embedding"] == [1.0, 0.0]
    assert speaker_store.status() == {"speaker_enrolled": True, "speaker_stale": False, "speaker_ready": True}


def test_stale_when_model_changed(monkeypatch):
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    speaker_store.save(_profile(model="old.onnx"))
    assert speaker_store.status() == {"speaker_enrolled": False, "speaker_stale": True, "speaker_ready": True}
    assert speaker_store.active_profile() is None   # stale은 판정에 쓰지 않는다


def test_clear():
    speaker_store.save(_profile())
    assert speaker_store.clear() is True
    assert speaker_store.get() == {}
