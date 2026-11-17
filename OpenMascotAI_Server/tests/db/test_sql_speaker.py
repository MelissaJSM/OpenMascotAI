# tests/db/test_sql_speaker.py
# speakerProfile 테이블(id=1 단일 행, JSON) — 저장/조회/삭제. DB_PATH는 conftest가 tmp로 격리.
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


def test_save_speaker_profile_rejects_non_dict():
    """profile이 dict가 아니면 저장 전에 {}로 교체한다 — 호출부 실수로 손상 데이터가
    원본 형태(JSON 배열 등)로 컬럼에 남지 않게 한다(fetch의 isinstance 방어에만 기대지 않는다)."""
    db = DatabaseManager()
    assert db.save_speaker_profile([1, 2]) is True
    db2 = DatabaseManager(); assert db2.connect()
    assert db2.connection.execute(
        "SELECT profile FROM speakerProfile WHERE id=1").fetchone()[0] == "{}"
    db2.close()
    assert db.fetch_speaker_profile() == {}


def test_fetch_marks_a_failed_read_apart_from_an_empty_profile(monkeypatch):
    """미등록·JSON 손상의 {}와 DB를 읽지 못한 {}를 speaker_read_failed로 가린다(점검 2026-11-17 S-10 — speaker_store가
    읽기 실패를 '등록 없음'으로 캐시하지 않는 근거)."""
    db = DatabaseManager()
    assert db.fetch_speaker_profile() == {} and db.speaker_read_failed is False
    assert db.save_speaker_profile({"model": "m.onnx"}) is True
    assert db.fetch_speaker_profile() == {"model": "m.onnx"} and db.speaker_read_failed is False

    broken = DatabaseManager()
    monkeypatch.setattr(DatabaseManager, "connect", lambda self: False)
    assert broken.fetch_speaker_profile() == {} and broken.speaker_read_failed is True
