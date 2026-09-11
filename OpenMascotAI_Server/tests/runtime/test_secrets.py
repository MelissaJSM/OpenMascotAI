# tests/runtime/test_secrets.py
"""API 키 저장(스펙 §3-2) — 프리셋별 저장·조회·삭제, 마스킹, 손상 파일, 리눅스 권한, 파일 캐시."""
import json
import os
import sys

import pytest

from Core.runtime import secrets as sec


@pytest.fixture
def store(tmp_path, monkeypatch):
    path = tmp_path / "secrets.json"
    monkeypatch.setattr(sec, "SECRETS_PATH", str(path))
    sec.reset_cache()
    return path


def test_roundtrip_per_preset(store):
    sec.set_api_key("openai", "sk-abc123")
    sec.set_api_key("gemini", "AIza-xyz")
    assert sec.get_api_key("openai") == "sk-abc123"
    assert sec.get_api_key("gemini") == "AIza-xyz"
    assert sec.get_api_key("openrouter") is None


def test_file_never_contains_plaintext_on_windows(store):
    if sys.platform != "win32":
        pytest.skip("DPAPI는 Windows 전용")
    sec.set_api_key("openai", "sk-plaintext-should-not-appear")
    raw = store.read_text(encoding="utf-8")
    assert "sk-plaintext-should-not-appear" not in raw
    assert json.loads(raw)["api_keys"]["openai"]["scheme"] == "dpapi"


def test_delete_and_missing_file(store):
    assert sec.get_api_key("openai") is None          # 파일 없음
    sec.set_api_key("openai", "k")
    sec.delete_api_key("openai")
    assert sec.get_api_key("openai") is None
    assert json.loads(store.read_text(encoding="utf-8"))["api_keys"] == {}


def test_corrupt_file_returns_none_and_does_not_raise(store):
    store.write_text("{not json", encoding="utf-8")
    sec.reset_cache()
    assert sec.get_api_key("openai") is None
    sec.set_api_key("openai", "k2")                   # 손상 파일은 덮어쓴다
    assert sec.get_api_key("openai") == "k2"


def test_mask():
    assert sec.mask("sk-abcdefgh") == "••••efgh"
    assert sec.mask("abc") == "••••"
    assert sec.mask("") == ""
    assert sec.mask(None) == ""


def test_reload_when_file_changes_on_disk(store):
    sec.set_api_key("openai", "first")
    assert sec.get_api_key("openai") == "first"
    # 다른 프로세스(관리 서버)가 파일을 바꾼 상황 — mtime이 달라지면 다시 읽는다
    data = json.loads(store.read_text(encoding="utf-8"))
    data["api_keys"]["openai"] = sec._encode("second")
    store.write_text(json.dumps(data), encoding="utf-8")
    os.utime(store, (os.path.getmtime(store) + 5, os.path.getmtime(store) + 5))
    assert sec.get_api_key("openai") == "second"


@pytest.mark.skipif(sys.platform == "win32", reason="POSIX 권한")
def test_posix_file_mode_600(store):
    sec.set_api_key("openai", "k")
    assert oct(os.stat(store).st_mode & 0o777) == "0o600"


def test_save_failure_does_not_poison_cache(store, monkeypatch):
    sec.set_api_key("a", "old")

    def boom(*args, **kwargs):
        raise PermissionError("파일이 다른 프로세스에 점유됨")

    monkeypatch.setattr(sec.os, "replace", boom)
    with pytest.raises(PermissionError):
        sec.set_api_key("a", "new")

    assert sec.get_api_key("a") == "old"
    assert not os.path.exists(str(store) + ".tmp")


def test_rejects_key_with_whitespace_or_control_chars(store):
    """개행이 든 키는 requests가 InvalidHeader로 헤더 값(=키)을 오류 메시지에 되비춘다 — 저장 단계에서 막는다."""
    for bad in ("sk-a\nb", "sk-a b", "sk-a\tb", "sk-a\x7fb", "sk-\x01b"):
        with pytest.raises(ValueError):
            sec.set_api_key("openai", bad)
    assert sec.get_api_key("openai") is None
    assert not store.exists()
