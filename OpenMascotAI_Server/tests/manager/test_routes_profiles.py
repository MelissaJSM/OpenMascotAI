# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_routes_profiles.py
# 캐릭터 프로필 API(보고서 F16 1단계) — 목록·저장(현재 설정을 이름으로, 같은 이름은 overwrite 확인)·불러오기(설정에 덮기 →
# restart_required, 자동 재시작 없음)·삭제. 참조 음성은 경로·설정만 저장(파일 복사 없음), 없는 LoRA·참조 음성 파일은 경고와
# 함께 건너뛴다. 실DB(tmp)와 실 server_config를 쓰고 끝나면 전역을 되돌린다. 화면은 웹 W3 몫.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import sqlite3
import wave
from types import SimpleNamespace

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.manager.routes import character
from Core.runtime import secrets


@pytest.fixture(autouse=True)
def _restore_globals():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


class _Procs:
    """supervisor.procs 대역 — 어느 프로세스든 state["alive"]를 생존 여부로 본다."""

    def __init__(self, state):
        self.state = state

    def __getitem__(self, name):
        return SimpleNamespace(alive=self.state["alive"])


@pytest.fixture
def state():
    """메인 서버 생존 여부와 재시작 호출 기록 — 불러오기는 재시작을 스스로 걸지 않는다."""
    return {"alive": False, "restarts": 0}


@pytest.fixture
def client(state):
    async def restart(*a, **kw):
        state["restarts"] += 1

    def fire(coro, what):
        state["restarts"] += 1
        coro.close()

    sup = SimpleNamespace(procs=_Procs(state), restart=restart, launch_settings=lambda: state.get("launched"))
    ctx = SimpleNamespace(supervisor=sup, bus=None, fire=fire)
    app = FastAPI()
    app.include_router(character.build_router(ctx))
    return TestClient(app)


def _wav(path, seconds=4.0, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


def _set(**values):
    server_config._apply({**server_config.snapshot(), **values})


def _lucia(tmp_path):
    lora = tmp_path / "lucia.lora.gguf"
    lora.write_bytes(b"gguf")
    happy = _wav(tmp_path / "happy.wav")
    _set(CHARACTER_NAME="루시아", CHARACTER_CONCEPT="밝고 다정한 비서. " * 20, USER_NAME="멜리사",
         CHARACTER_PROFILE={"traits": "밝음", "speech": "존댓말"}, LORA_PATH=str(lora),
         TTS_REF_AUDIO_OVERRIDES={"happy": {"path": happy, "text": "안녕하세요", "lang": "ko"}})
    return str(lora), happy


def _hiyori():
    _set(CHARACTER_NAME="히요리", CHARACTER_CONCEPT="조용한 학생.", USER_NAME="선배",
         CHARACTER_PROFILE={"traits": "수줍음"}, LORA_PATH="", TTS_REF_AUDIO_OVERRIDES={})


def test_list_starts_empty(client):
    body = client.get("/api/character-profiles").json()
    assert body == {"profiles": [], "max": 50}


def test_save_current_settings_under_a_name(client, tmp_path):
    lora, happy = _lucia(tmp_path)
    r = client.post("/api/character-profiles", json={"name": "  루시아  "})
    assert r.status_code == 200
    body = r.json()
    assert body["ok"] is True and body["created"] is True
    p = body["profile"]
    assert p["name"] == "루시아" and p["character_name"] == "루시아" and p["user_name"] == "멜리사"
    assert p["concept_chars"] == len("밝고 다정한 비서. " * 20) and p["concept_preview"].endswith("…")
    assert len(p["concept_preview"]) <= 81
    assert p["ref_audio"] == ["happy"] and p["lora_path"] == lora and p["current"] is True and p["saved_at"]
    listed = client.get("/api/character-profiles").json()["profiles"]
    assert [x["name"] for x in listed] == ["루시아"]


def test_reference_audio_is_saved_as_path_only(client, tmp_path):
    _lucia(tmp_path)
    before = set(os.listdir(tmp_path))
    client.post("/api/character-profiles", json={"name": "루시아"})
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        raw = conn.execute("SELECT tts_ref_audio FROM characterProfiles WHERE name = '루시아'").fetchone()[0]
    finally:
        conn.close()
    assert json.loads(raw)["happy"]["path"] == str(tmp_path / "happy.wav")
    assert set(os.listdir(tmp_path)) - before <= {os.path.basename(server_config.DB_PATH),
                                                   os.path.basename(server_config.DB_PATH) + "-wal",
                                                   os.path.basename(server_config.DB_PATH) + "-shm"}


def test_profile_never_contains_secrets(client, tmp_path):
    secrets.set_api_key("openai", "sk-test-SECRET-1234567890")
    secrets.set_access_token("Tok_abcdefghijklmnop1234")
    _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        row = " ".join(str(v) for v in conn.execute("SELECT * FROM characterProfiles").fetchone())
    finally:
        conn.close()
    assert "SECRET" not in row and "Tok_abcdefghijklmnop1234" not in row
    assert "SECRET" not in client.get("/api/character-profiles").text


def test_same_name_asks_for_overwrite(client, tmp_path):
    _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    _set(CHARACTER_CONCEPT="고친 컨셉")
    r = client.post("/api/character-profiles", json={"name": "루시아"})
    assert r.status_code == 409
    body = r.json()
    assert body["code"] == "exists" and body["detail"] and body["detail_i18n"][0]["tpl"]
    assert client.get("/api/character-profiles").json()["profiles"][0]["concept_chars"] > len("고친 컨셉")
    r = client.post("/api/character-profiles", json={"name": "루시아", "overwrite": True})
    assert r.status_code == 200 and r.json()["created"] is False
    assert client.get("/api/character-profiles").json()["profiles"][0]["concept_preview"] == "고친 컨셉"


@pytest.mark.parametrize("bad", [None, "", "   ", 12, "가" * 41, "줄\n바꿈", "탭\t이름"])
def test_bad_names_are_rejected(client, bad):
    r = client.post("/api/character-profiles", json={"name": bad})
    assert r.status_code == 400 and r.json()["detail_i18n"]
    assert client.get("/api/character-profiles").json()["profiles"] == []


def test_overwrite_must_be_a_boolean(client):
    r = client.post("/api/character-profiles", json={"name": "a", "overwrite": "yes"})
    assert r.status_code == 400


def test_profile_count_limit_is_reported(client, monkeypatch):
    from Core.db import sql_profiles
    monkeypatch.setattr(sql_profiles, "PROFILES_MAX", 1)
    client.post("/api/character-profiles", json={"name": "a"})
    r = client.post("/api/character-profiles", json={"name": "b"})
    assert r.status_code == 409 and r.json()["code"] == "full"


def test_load_overwrites_settings_and_reports_restart(client, state, tmp_path):
    lora, happy = _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    _hiyori()
    state["alive"] = True
    r = client.post("/api/character-profiles/load", json={"name": "루시아"})
    assert r.status_code == 200
    body = r.json()
    assert body["ok"] is True and body["db_saved"] is True and body["running"] is True
    assert body["restart_required"] is True
    assert body["restart_keys"] == ["CHARACTER_CONCEPT", "CHARACTER_NAME", "LORA_PATH", "TTS_REF_AUDIO_OVERRIDES",
                                    "USER_NAME"]
    assert "CHARACTER_PROFILE" in body["changed_keys"] and "CHARACTER_PROFILE" not in body["restart_keys"]
    assert body["warnings"] == [] and body["warnings_i18n"] == []
    snap = server_config.snapshot()
    assert snap["CHARACTER_NAME"] == "루시아" and snap["USER_NAME"] == "멜리사" and snap["LORA_PATH"] == lora
    assert snap["CHARACTER_PROFILE"] == {"traits": "밝음", "speech": "존댓말"}
    assert snap["TTS_REF_AUDIO_OVERRIDES"] == {"happy": {"path": happy, "text": "안녕하세요", "lang": "ko"}}
    assert state["restarts"] == 0                    # 재시작은 사용자가 고른다(W3 [지금 재시작])
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        assert conn.execute("SELECT character_name, user_name FROM serverSettings WHERE id = 1").fetchone() == (
            "루시아", "멜리사")
    finally:
        conn.close()


def test_load_compares_with_the_settings_the_running_server_started_with(client, state, tmp_path):
    """실행 중이면 재시작 필요 여부는 떠 있는 서버의 기동 설정과 비교한다(검토 S8 #5) — 다른 프로필을 불러 재시작을 미룬 뒤
    떠 있는 서버와 같은 프로필로 되돌리면 재시작할 것이 없다."""
    _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    _hiyori()
    client.post("/api/character-profiles", json={"name": "히요리"})
    state["alive"], state["launched"] = True, server_config.snapshot()      # 히요리로 떠 있다
    first = client.post("/api/character-profiles/load", json={"name": "루시아"}).json()
    assert first["restart_required"] is True and "CHARACTER_CONCEPT" in first["restart_keys"]
    back = client.post("/api/character-profiles/load", json={"name": "히요리"}).json()
    assert back["changed_keys"] and back["restart_required"] is False and back["restart_keys"] == []


def test_loading_the_current_profile_changes_nothing(client, tmp_path):
    _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    body = client.post("/api/character-profiles/load", json={"name": "루시아"}).json()
    assert body["changed_keys"] == [] and body["restart_required"] is False and body["restart_keys"] == []


def test_load_skips_missing_lora_and_reference_audio_with_warnings(client, tmp_path, monkeypatch):
    from Core.manager import profile_service
    logged = []
    monkeypatch.setattr(profile_service.logger, "warning", lambda msg, *a, **k: logged.append(msg))
    lora, happy = _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    os.remove(lora)
    os.remove(happy)
    _hiyori()
    keep_lora = tmp_path / "hiyori.lora.gguf"
    keep_lora.write_bytes(b"gguf")
    _set(LORA_PATH=str(keep_lora))
    body = client.post("/api/character-profiles/load", json={"name": "루시아"}).json()
    snap = server_config.snapshot()
    assert snap["LORA_PATH"] == str(keep_lora)                     # 없는 LoRA 파일로 바꾸지 않는다
    assert snap["TTS_REF_AUDIO_OVERRIDES"] == {}                   # 쓸 수 없는 감정은 기본 목소리
    assert snap["CHARACTER_NAME"] == "루시아"                       # 나머지는 그대로 불러온다
    tpls = [m["tpl"] for m in body["warnings_i18n"]]
    assert "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}" in tpls   # 용어 사전(탭별 기본 화면 5c)
    assert "{0} (이 감정은 기본 목소리로 둡니다)" in tpls
    ref_warn = next(w for w in body["warnings"] if "목소리 파일" in w)
    assert ref_warn.startswith("'기쁨' 목소리 파일: ") and str(tmp_path) not in ref_warn, "감정 이름과 파일 이름만(전체 경로 없이 — 계획 7)"
    # 없는 말투 경고(기본 화면 — 사이드바 알림)에는 확장자를 뺀 파일 이름만, 전체 경로는 System 로그에(5c Task 3 품질 검토)
    lora_meta = next(m for m in body["warnings_i18n"] if m["tpl"].startswith("캐릭터 말투(LoRA) 파일이 없어"))
    assert lora_meta["args"] == ["lucia"]
    lora_warn = body["warnings"][body["warnings_i18n"].index(lora_meta)]
    assert lora_warn.endswith("— lucia") and str(tmp_path) not in lora_warn, "알림에 전체 경로를 내지 않는다"
    assert any(lora in m for m in logged), "전체 경로는 System 로그에 남긴다"


@pytest.mark.parametrize("path, label", [
    ("C:\\Models\\LLM\\Qwen38_27b_q4\\hiyori-qwen38_27b_q4.lora.gguf", "hiyori-qwen38_27b_q4"),
    ("D:/loras/example-style.LORA.GGUF", "example-style"),
    ("/home/me/style.gguf", "style"),
    ("adapter.bin", "adapter"),
    ("plain-name", "plain-name"),
    ("", ""),
])
def test_lora_file_label_is_the_file_name_without_the_extension(path, label):
    """불러오기 경고에 보일 말투 이름 — 폴더를 떼고(/·\\ 둘 다) 확장자(.lora.gguf, 아니면 마지막 확장자)를 뺀 파일 이름(웹 lora_names.js가 직접
    넣은 파일에 쓰는 이름과 같은 꼴)."""
    from Core.manager import profile_service
    assert profile_service.lora_file_label(path) == label


def test_load_unknown_profile_is_404(client):
    r = client.post("/api/character-profiles/load", json={"name": "없는 프로필"})
    assert r.status_code == 404 and r.json()["code"] == "not_found"


def test_delete(client, tmp_path):
    _lucia(tmp_path)
    client.post("/api/character-profiles", json={"name": "루시아"})
    r = client.delete("/api/character-profiles", params={"name": "루시아"})
    assert r.status_code == 200 and r.json() == {"ok": True}
    assert client.get("/api/character-profiles").json()["profiles"] == []
    r = client.delete("/api/character-profiles", params={"name": "루시아"})
    assert r.status_code == 404 and r.json()["code"] == "not_found"


def test_db_failure_is_a_503(client, monkeypatch):
    from Core.db.sql import DatabaseManager
    monkeypatch.setattr(DatabaseManager, "_cursor", lambda self: None)
    assert client.get("/api/character-profiles").status_code == 503
    assert client.post("/api/character-profiles", json={"name": "a"}).status_code == 503
    assert client.post("/api/character-profiles/load", json={"name": "a"}).status_code == 503
    r = client.delete("/api/character-profiles", params={"name": "a"})
    assert r.status_code == 503 and r.json()["code"] == "db_error"
