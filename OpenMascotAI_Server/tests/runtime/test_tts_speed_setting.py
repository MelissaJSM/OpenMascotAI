# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_tts_speed_setting.py
# TTS 말 속도 설정(보고서 F24) — server_config.TTS.TTS_SPEED(0.8~1.3, 기본 1.0)의 정규화·스냅샷·DB 왕복, 숫자 검증 표(W2
# NUMBER_RULES)의 범위, 재시작 분류(F17). 후처리 자체는 tests/speech/test_tts_speed.py.
# ──────────────────────────────────────────────────────────────────────────────
import math
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import config_service


@pytest.fixture(autouse=True)
def _restore_globals():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def test_default_speed_is_one():
    assert server_config.TTS_SPEED_DEFAULT == 1.0
    assert (server_config.TTS_SPEED_MIN, server_config.TTS_SPEED_MAX) == (0.8, 1.3)
    server_config._apply({})
    assert server_config.TTS.TTS_SPEED == 1.0
    assert server_config.snapshot()["TTS_SPEED"] == 1.0


@pytest.mark.parametrize("raw, want", [
    (1.2, 1.2), ("1.1", 1.1), (0.8, 0.8), (1.3, 1.3), (1, 1.0),
    (5, 1.3), (0.1, 0.8),                                  # 범위 밖 숫자는 가까운 끝으로(손으로 고친 DB 값)
    ("abc", 1.0), (None, 1.0), (math.nan, 1.0), (math.inf, 1.0), (True, 1.0), ("", 1.0),
])
def test_apply_normalizes_the_speed(raw, want):
    server_config._apply({"TTS_SPEED": raw})
    assert server_config.TTS.TTS_SPEED == pytest.approx(want)
    assert isinstance(server_config.TTS.TTS_SPEED, float)


def test_speed_roundtrips_through_the_db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        cols = {r[1]: r for r in conn.execute("PRAGMA table_info(serverSettings)")}
        assert "tts_speed" in cols and float(cols["tts_speed"][4]) == 1.0      # 스키마 기본값 1.0
        assert conn.execute("SELECT tts_speed FROM serverSettings WHERE id = 1").fetchone()[0] == 1.0
    finally:
        conn.close()
    server_config._apply({**server_config.snapshot(), "TTS_SPEED": 1.15})
    assert DatabaseManager().save_command() is True
    server_config._apply({**server_config.snapshot(), "TTS_SPEED": 1.0})
    assert server_config.reload() is True
    assert server_config.TTS.TTS_SPEED == pytest.approx(1.15)


def test_existing_db_gets_the_column_with_the_default_and_keeps_other_values(tmp_path, monkeypatch):
    """기존 DB(tts_speed 컬럼 없음)에 컬럼이 기본값 1.0으로 붙고, 이미 저장된 다른 값은 그대로다."""
    path = tmp_path / "old.db"
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE serverSettings (id INTEGER PRIMARY KEY, tts_language TEXT DEFAULT 'ko')")
    conn.execute("INSERT INTO serverSettings (id, tts_language) VALUES (1, 'ja')")
    conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", str(path))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    conn = sqlite3.connect(path)
    try:
        assert conn.execute("SELECT tts_language, tts_speed FROM serverSettings WHERE id = 1").fetchone() == ("ja", 1.0)
    finally:
        conn.close()


def test_number_rule_matches_the_allowed_range():
    rule = config_service.NUMBER_RULES["TTS_SPEED"]
    assert (rule.integer, rule.low, rule.high) == (False, 0.8, 1.3)
    errors, _ = config_service.validate_numbers({"TTS_SPEED": 1.5}, {"TTS_SPEED": 1.0})
    assert errors and errors[0]["msg"].startswith("말 속도")
    assert config_service.validate_numbers({"TTS_SPEED": "1.25"}, {"TTS_SPEED": 1.0}) == ([], [])


def test_speed_change_needs_a_restart():
    """메인 서버가 기동 때 읽는 값 — 재시작해야 반영된다(F17 표)."""
    assert config_service.SETTING_APPLY["TTS_SPEED"] == config_service.APPLY_RESTART
