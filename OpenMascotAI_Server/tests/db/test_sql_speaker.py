# tests/db/test_sql_speaker.py
# speakerProfile 테이블(id=1 단일 행, JSON) — 저장/조회/삭제. DB_PATH는 conftest가 tmp로 격리.
import sqlite3

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


def test_schema_has_speaker_profile_table():
    db = DatabaseManager(); assert db.connect()
    cols = [r[1] for r in db.connection.execute("PRAGMA table_info(speakerProfile)")]
    assert cols == ["id", "profile", "updated_at"]
    assert db.connection.execute("SELECT profile FROM speakerProfile WHERE id=1").fetchone()[0] == "{}"
    db.close()


def test_fetch_empty_then_save_roundtrip():
    db = DatabaseManager()
    assert db.fetch_speaker_profile() == {}
    profile = {"model": "m.onnx", "dim": 2, "embedding": [1.0, 0.0], "samples": [[1.0, 0.0]]}
    assert db.save_speaker_profile(profile) is True
    assert db.fetch_speaker_profile() == profile
    assert db.clear_speaker_profile() is True
    assert db.fetch_speaker_profile() == {}


def test_fetch_tolerates_corrupt_json():
    db = DatabaseManager(); assert db.connect()
    db.connection.execute("UPDATE speakerProfile SET profile='{not json' WHERE id=1"); db.connection.commit(); db.close()
    assert DatabaseManager().fetch_speaker_profile() == {}
