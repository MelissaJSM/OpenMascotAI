"""Core.runtime.ui_prefs — 관리 패널 UI 언어 파일(스펙 2026-09-15 ui-i18n §5-4, 계획 스펙 대비 조정 1).
DB_PATH는 tests/conftest.py가 tmp로 격리하므로 prefs 파일도 tmp에 생긴다."""
import json
import os

import pytest

import Core.runtime.server_config as server_config
from Core.runtime import ui_prefs


def test_prefs_file_sits_next_to_db():
    assert os.path.dirname(ui_prefs.prefs_path()) == os.path.dirname(server_config.DB_PATH)


def test_language_defaults_empty_then_roundtrips():
    assert ui_prefs.get_language() == ""
    ui_prefs.set_language("en")
    assert ui_prefs.get_language() == "en"
    with open(ui_prefs.prefs_path(), encoding="utf-8") as f:
        assert json.load(f) == {"language": "en"}


def test_set_language_rejects_unknown():
    with pytest.raises(ValueError):
        ui_prefs.set_language("ja")


def test_corrupt_or_unknown_file_reads_empty():
    os.makedirs(os.path.dirname(ui_prefs.prefs_path()), exist_ok=True)
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        f.write("{not json")
    assert ui_prefs.get_language() == ""
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        f.write('{"language": "ja"}')
    assert ui_prefs.get_language() == ""
