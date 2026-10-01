# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_profiles.py
# 캐릭터 프로필 표(보고서 F16 1단계) — characterProfiles 스키마(새 테이블·이름 유일 인덱스)와 CharacterProfilesMixin의
# 목록·조회·저장(새로·덮어쓰기·이미 있음·가득 참)·삭제. 실DB(tmp 파일)로 왕복한다. 기존 행은 건드리지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.db.sql_profiles import PROFILE_FIELDS
from Core.db.sql_schema import EXPECTED_SCHEMA


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _fields(**over):
    base = {"character_name": "루시아", "character_concept": "밝은 비서 캐릭터", "character_profile": '{"traits": "밝음"}',
            "user_name": "멜리사", "tts_ref_audio": '{"happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "ko"}}',
            "llm_lora_path": "C:/m/lucia.lora.gguf"}
    base.update(over)
    return base


def test_schema_declares_the_profile_table_with_a_unique_name(db):
    cols = EXPECTED_SCHEMA["characterProfiles"]["columns"]
    assert {"id", "name", "saved_at", *PROFILE_FIELDS} <= set(cols)
    assert db.connect() is True
    db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        conn.execute("INSERT INTO characterProfiles (name) VALUES ('a')")
        with pytest.raises(sqlite3.IntegrityError):
            conn.execute("INSERT INTO characterProfiles (name) VALUES ('a')")
    finally:
        conn.close()


def test_existing_db_gets_the_table_without_touching_other_rows(tmp_path, monkeypatch):
    path = tmp_path / "old.db"
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, user TEXT NOT NULL, assistant TEXT NOT NULL)")
    conn.execute("INSERT INTO logs (user, assistant) VALUES ('안녕', '반가워')")
    conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", str(path))
    db = DatabaseManager()
    assert db.list_character_profiles() == []
    conn = sqlite3.connect(path)
    try:
        assert conn.execute("SELECT user, assistant FROM logs").fetchall() == [("안녕", "반가워")]
    finally:
        conn.close()


def test_save_list_get_roundtrip(db):
    assert db.save_character_profile("루시아", _fields(), overwrite=False) == "created"
    assert db.save_character_profile("히요리", _fields(character_name="히요리"), overwrite=False) == "created"
    names = [p["name"] for p in db.list_character_profiles()]
    assert names == ["루시아", "히요리"]
    ok, row = db.get_character_profile("루시아")
    assert ok is True and row["character_concept"] == "밝은 비서 캐릭터" and row["llm_lora_path"] == "C:/m/lucia.lora.gguf"
    assert row["saved_at"] and len(row["saved_at"]) == 19
    assert db.get_character_profile("없음") == (True, None)


def test_same_name_needs_overwrite(db):
    db.save_character_profile("루시아", _fields(), overwrite=False)
    assert db.save_character_profile("루시아", _fields(character_concept="바뀜"), overwrite=False) == "exists"
    assert db.get_character_profile("루시아")[1]["character_concept"] == "밝은 비서 캐릭터"     # 그대로
    assert db.save_character_profile("루시아", _fields(character_concept="바뀜"), overwrite=True) == "updated"
    assert db.get_character_profile("루시아")[1]["character_concept"] == "바뀜"
    assert len(db.list_character_profiles()) == 1


def test_profile_count_is_capped(db, monkeypatch):
    from Core.db import sql_profiles
    monkeypatch.setattr(sql_profiles, "PROFILES_MAX", 2)
    assert db.save_character_profile("a", _fields(), overwrite=False) == "created"
    assert db.save_character_profile("b", _fields(), overwrite=False) == "created"
    assert db.save_character_profile("c", _fields(), overwrite=False) == "full"
    assert db.save_character_profile("a", _fields(user_name="x"), overwrite=True) == "updated"     # 덮어쓰기는 된다


def test_delete(db):
    db.save_character_profile("루시아", _fields(), overwrite=False)
    assert db.delete_character_profile("루시아") is True
    assert db.delete_character_profile("루시아") is False
    assert db.list_character_profiles() == []


def test_failures_are_reported_not_raised(db, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "_cursor", lambda self: None)
    assert db.list_character_profiles() is None
    assert db.get_character_profile("x") == (False, None)
    assert db.save_character_profile("x", _fields(), overwrite=False) is None
    assert db.delete_character_profile("x") is None
