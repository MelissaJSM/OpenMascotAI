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


def _make_db_file():
    """기존 설치 흉내 — DB 파일만 만든다(스키마는 판정에 쓰이지 않는다)."""
    os.makedirs(os.path.dirname(server_config.DB_PATH), exist_ok=True)
    with open(server_config.DB_PATH, "wb"):
        pass


def test_effective_language_empty_on_first_install():
    # DB도 prefs도 없다 = 진짜 첫 설치 → 브라우저 언어가 정한다(스펙 §9).
    assert not os.path.exists(server_config.DB_PATH)
    assert ui_prefs.effective_language() == ""


def test_effective_language_korean_when_db_exists_without_prefs():
    _make_db_file()
    assert ui_prefs.get_language() == ""        # 저장값은 그대로 미정
    assert ui_prefs.effective_language() == "ko"


def test_effective_language_explicit_choice_wins():
    _make_db_file()
    ui_prefs.set_language("en")
    assert ui_prefs.effective_language() == "en"


def test_corrupt_or_unknown_file_reads_empty():
    os.makedirs(os.path.dirname(ui_prefs.prefs_path()), exist_ok=True)
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        f.write("{not json")
    assert ui_prefs.get_language() == ""
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        f.write('{"language": "ja"}')
    assert ui_prefs.get_language() == ""


# ── 관리 설정(같은 파일): DB 자동 백업(보고서 D19/F4)·진단 로그 파일(D18) ─────────────────
def test_auto_backup_defaults_on_with_seven_kept():
    """결정 G9 — DB 자동 백업은 기본 켜짐·7개 보관(파일이 없어도)."""
    assert ui_prefs.auto_backup_settings() == {"enabled": True, "keep": 7}


def test_auto_backup_settings_roundtrip_and_validation():
    assert ui_prefs.set_auto_backup(enabled=False) == {"enabled": False, "keep": 7}
    assert ui_prefs.set_auto_backup(keep=3) == {"enabled": False, "keep": 3}
    for bad in ({"keep": 0}, {"keep": ui_prefs.AUTO_BACKUP_KEEP_MAX + 1}, {"keep": "5"}, {"keep": True},
                {"enabled": "yes"}, {"enabled": 1}):
        with pytest.raises(ValueError):
            ui_prefs.set_auto_backup(**bad)
    assert ui_prefs.auto_backup_settings() == {"enabled": False, "keep": 3}


def test_auto_backup_ignores_broken_saved_values():
    os.makedirs(os.path.dirname(ui_prefs.prefs_path()), exist_ok=True)
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        json.dump({"auto_backup_enabled": "no", "auto_backup_keep": -4}, f)
    assert ui_prefs.auto_backup_settings() == {"enabled": True, "keep": 7}


def test_diag_log_defaults_off_and_roundtrips():
    """결정 G9 — 진단 로그 파일은 기본 꺼짐(system 채널에도 대화 조각이 섞인다)."""
    assert ui_prefs.diag_log_enabled() is False
    ui_prefs.set_diag_log_enabled(True)
    assert ui_prefs.diag_log_enabled() is True
    with pytest.raises(ValueError):
        ui_prefs.set_diag_log_enabled("on")


def test_each_setting_keeps_the_others():
    """한 파일에 여러 설정 — 언어를 저장해도 백업·로그 설정이 지워지지 않고, 그 반대도 마찬가지."""
    ui_prefs.set_auto_backup(enabled=False, keep=4)
    ui_prefs.set_diag_log_enabled(True)
    ui_prefs.set_language("en")
    assert ui_prefs.auto_backup_settings() == {"enabled": False, "keep": 4}
    assert ui_prefs.diag_log_enabled() is True and ui_prefs.get_language() == "en"
    ui_prefs.set_auto_backup(enabled=True)
    assert ui_prefs.get_language() == "en"


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) ─────────────────────
def test_show_advanced_defaults_off_and_roundtrips():
    assert ui_prefs.show_advanced() is False
    ui_prefs.set_show_advanced(True)
    assert ui_prefs.show_advanced() is True
    ui_prefs.set_show_advanced(False)
    assert ui_prefs.show_advanced() is False


@pytest.mark.parametrize("value", [1, "true", None])
def test_set_show_advanced_rejects_non_bool(value):
    with pytest.raises(ValueError):
        ui_prefs.set_show_advanced(value)
    assert not os.path.exists(ui_prefs.prefs_path())
    assert ui_prefs.show_advanced() is False


def test_show_advanced_keeps_other_prefs():
    ui_prefs.set_language("en")
    ui_prefs.set_show_advanced(True)
    with open(ui_prefs.prefs_path(), encoding="utf-8") as f:
        assert json.load(f) == {"language": "en", "show_advanced": True}


@pytest.mark.parametrize("stored", [1, "true", None, [], {}])
def test_show_advanced_reads_only_literal_true(stored):
    os.makedirs(os.path.dirname(ui_prefs.prefs_path()), exist_ok=True)
    with open(ui_prefs.prefs_path(), "w", encoding="utf-8") as f:
        json.dump({"show_advanced": stored}, f)
    assert ui_prefs.show_advanced() is False
