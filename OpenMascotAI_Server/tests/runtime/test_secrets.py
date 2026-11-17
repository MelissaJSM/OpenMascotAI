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


# ── 접속 토큰(보안 S2 2단계) — 메인·음성 파일 서버의 선택형 접속 토큰도 API 키와 같은 파일·같은 암호화 ──

def test_access_token_roundtrip_hint_and_delete(store):
    assert sec.get_access_token() is None and sec.access_token_hint() == ""
    sec.set_access_token("Tok_abcdefghijklmnop1234")
    assert sec.get_access_token() == "Tok_abcdefghijklmnop1234"
    assert sec.access_token_hint() == "••••1234"
    sec.delete_access_token()
    assert sec.get_access_token() is None and sec.access_token_hint() == ""


def test_access_token_lives_beside_api_keys_without_touching_them(store):
    sec.set_api_key("openai", "sk-keep")
    sec.set_access_token("Tok_abcdefghijklmnop1234")
    sec.delete_access_token()
    assert sec.get_api_key("openai") == "sk-keep"
    sec.set_access_token("Tok_abcdefghijklmnop5678")
    sec.delete_api_key("openai")
    assert sec.get_access_token() == "Tok_abcdefghijklmnop5678"


def test_access_token_file_never_contains_plaintext_on_windows(store):
    if sys.platform != "win32":
        pytest.skip("DPAPI는 Windows 전용")
    sec.set_access_token("Tok-plaintext-should-not-appear")
    assert "Tok-plaintext-should-not-appear" not in store.read_text(encoding="utf-8")


def test_access_token_rejects_empty_whitespace_and_control_chars(store):
    for bad in ("", "   ", "tok en", "tok\nen", "tok\x7f"):
        with pytest.raises(ValueError):
            sec.set_access_token(bad)
    assert sec.get_access_token() is None


def test_access_token_is_decrypted_once_until_the_file_changes(store, monkeypatch):
    """요청마다 부르는 접속 검사가 매번 복호화하지 않게 — 파일이 그대로면 한 번 푼 값을 쓴다, 바뀌면 다시 푼다."""
    sec.set_access_token("Tok_abcdefghijklmnop1234")
    calls = []
    real = sec._decode
    monkeypatch.setattr(sec, "_decode", lambda entry: calls.append(1) or real(entry))
    assert sec.get_access_token() == "Tok_abcdefghijklmnop1234"
    assert sec.get_access_token() == "Tok_abcdefghijklmnop1234"
    assert len(calls) == 1
    data = json.loads(store.read_text(encoding="utf-8"))
    data["access_token"] = sec._encode("Tok_changed_elsewhere_9999")
    store.write_text(json.dumps(data), encoding="utf-8")
    os.utime(store, (os.path.getmtime(store) + 5, os.path.getmtime(store) + 5))
    assert sec.get_access_token() == "Tok_changed_elsewhere_9999"
    assert len(calls) == 2


def test_access_token_unreadable_entry_is_on_but_unreadable(store):
    """복호화할 수 없는 항목(다른 계정에서 만든 파일 등)은 '꺼짐'이 아니라 읽을 수 없는 토큰 — 평문은 None, 예외 없음.
    접속 검사가 이것을 꺼짐으로 보고 문을 여는 일이 없게 켜짐 여부를 따로 준다."""
    store.write_text(json.dumps({"version": 1, "api_keys": {}, "access_token": {"scheme": "zzz", "data": "x"}}),
                     encoding="utf-8")
    sec.reset_cache()
    assert sec.get_access_token() is None
    assert sec.access_token_status() == (True, None)
    sec.delete_access_token()
    assert sec.access_token_status() == (False, None)


# ── 읽기 실패는 캐시하지 않는다(점검 2026-11-17 S-11) ──────────────────────────────────────

def _fail_open_once(monkeypatch, store):
    """secrets.json을 여는 첫 시도만 실패하게 한다(다른 프로세스가 파일을 바꾸는 순간의 잠김) — 실패 횟수 목록을 돌려준다."""
    import builtins
    real_open, failures = builtins.open, []

    def flaky(path, *args, **kwargs):
        if str(path) == str(store) and not failures:
            failures.append(1)
            raise PermissionError(13, "Permission denied", str(path))
        return real_open(path, *args, **kwargs)

    monkeypatch.setattr(builtins, "open", flaky)
    return failures


def test_a_failed_read_is_not_cached_and_the_next_call_reads_again(store, monkeypatch):
    """읽기에 한 번 실패해도 '키 없음'으로 굳지 않는다 — 예전에는 빈 내용을 파일 시각과 함께 캐시해 파일이 다시 바뀔 때까지
    저장된 키가 없는 것으로 보였다."""
    sec.set_api_key("openai", "sk-kept")
    sec.reset_cache()                                  # 새로 뜬 프로세스처럼
    failures = _fail_open_once(monkeypatch, store)
    assert sec.get_api_key("openai") is None           # 이번만 읽지 못했다
    assert failures == [1]
    assert sec.get_api_key("openai") == "sk-kept"      # 파일은 그대로인데 다음 호출이 다시 읽는다


def test_a_failed_read_never_reports_the_access_token_as_off(store, monkeypatch):
    """파일은 있는데 읽지 못하면 접속 토큰은 '꺼짐'이 아니라 '읽을 수 없음'(True, None) — 접속 검사(access_guard.check)가 그
    한 번에 다른 기기를 통과시키지 않는다. 기억해 두지도 않아 다음 요청은 저장된 토큰으로 돌아온다."""
    sec.set_access_token("Tok_abcdefghijklmnop1234")
    sec.reset_cache()
    _fail_open_once(monkeypatch, store)
    assert sec.access_token_status() == (True, None)
    assert sec.access_token_status() == (True, "Tok_abcdefghijklmnop1234")


def test_a_damaged_file_keeps_other_devices_out_until_the_token_is_rewritten(store):
    """손상된 파일(토큰이 있었는지 알 수 없다)도 '꺼짐'으로 열지 않는다 — 관리 패널에서 접속 코드를 끄거나 새로 만들면 파일이
    새로 쓰이고 그때부터 그 값대로다. 파일이 아예 없으면 지금처럼 꺼짐."""
    assert sec.access_token_status() == (False, None)              # 파일 없음 = 꺼짐
    store.write_text("{not json", encoding="utf-8")
    sec.reset_cache()
    assert sec.access_token_status() == (True, None)
    assert sec.access_token_status() == (True, None)               # 다시 물어도 같다(캐시된 '꺼짐'이 없다)
    sec.delete_access_token()                                      # [끄기] — 파일을 새로 쓴다
    assert sec.access_token_status() == (False, None)
    store.write_text("{not json", encoding="utf-8")
    sec.reset_cache()
    sec.set_access_token("Tok_abcdefghijklmnop5678")               # [새로 만들기]
    assert sec.access_token_status() == (True, "Tok_abcdefghijklmnop5678")


def test_saving_while_the_file_cannot_be_opened_does_not_wipe_the_other_entries(store, monkeypatch):
    """파일은 있는데 지금 열 수 없을 때(다른 프로그램이 잡고 있음) 저장하면 예외로 멈춘다 — 빈 것으로 보고 새로 쓰면 읽지 못한
    접속 토큰·다른 서비스의 키가 지워져 접속 토큰이 말없이 꺼진다. 다시 누르면(이제 열린다) 다른 항목을 지킨 채 저장된다.
    내용이 깨진 파일은 지금처럼 새로 쓴다(test_corrupt_file_returns_none_and_does_not_raise)."""
    sec.set_access_token("Tok_abcdefghijklmnop1234")
    sec.set_api_key("openai", "sk-kept")
    sec.reset_cache()
    _fail_open_once(monkeypatch, store)
    with pytest.raises(PermissionError):
        sec.set_api_key("gemini", "AIza-new")
    assert sec.access_token_status() == (True, "Tok_abcdefghijklmnop1234")      # 파일은 그대로다
    sec.set_api_key("gemini", "AIza-new")                                         # 다시 누름
    assert sec.get_api_key("openai") == "sk-kept" and sec.get_api_key("gemini") == "AIza-new"
    assert sec.get_access_token() == "Tok_abcdefghijklmnop1234"
