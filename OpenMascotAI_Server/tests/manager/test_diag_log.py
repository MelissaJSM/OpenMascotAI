# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_diag_log.py
# Core/manager/diag_log.py — 선택형 진단 로그 파일(보고서 D18): 켜면 system 채널 로그만 data/logs/server.log에
# 1MB×3 회전으로 남기고(llm 채널 = 대화는 제외), 끄면 바로 떼어 닫는다(재시작 없이). 기본 꺼짐(결정 G9).
# DB_PATH는 tests/conftest.py가 tmp로 격리한다 — 로그 폴더도 tmp에 생긴다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
from logging.handlers import RotatingFileHandler

import pytest

import Core.runtime.server_config as server_config
from Core.manager import diag_log


@pytest.fixture(autouse=True)
def _always_detach():
    yield
    diag_log.apply(False)


def _read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


def test_log_file_sits_in_data_logs():
    assert diag_log.log_path() == os.path.join(os.path.dirname(os.path.abspath(server_config.DB_PATH)),
                                               "logs", "server.log")


def test_enabling_writes_only_the_system_channel_to_a_rotating_file():
    assert diag_log.apply(True) is True
    handler = diag_log.current_handler()
    assert isinstance(handler, RotatingFileHandler)
    assert handler.maxBytes == 1024 * 1024 and handler.backupCount == 3
    logging.getLogger("system.manager.test").warning("시스템 진단 줄")
    logging.getLogger("llm.server_control.process").warning("대화 원문 줄")
    handler.flush()
    text = _read(diag_log.log_path())
    assert "시스템 진단 줄" in text and "대화 원문 줄" not in text


def test_disabling_detaches_without_restart():
    diag_log.apply(True)
    handler = diag_log.current_handler()
    logging.getLogger("system.manager.test").warning("켠 동안의 줄")
    assert diag_log.apply(False) is False
    assert diag_log.current_handler() is None
    assert handler not in logging.getLogger("system").handlers
    logging.getLogger("system.manager.test").warning("끈 뒤의 줄")
    assert "끈 뒤의 줄" not in _read(diag_log.log_path())


def test_apply_is_idempotent():
    diag_log.apply(True)
    diag_log.apply(True)
    ours = [h for h in logging.getLogger("system").handlers if isinstance(h, RotatingFileHandler)]
    assert len(ours) == 1


def test_follows_the_data_folder(tmp_path, monkeypatch):
    diag_log.apply(True)
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "other" / "lucia.db"))
    diag_log.apply(True)
    assert diag_log.current_handler().baseFilename == os.path.abspath(diag_log.log_path())
    assert diag_log.log_path().startswith(str(tmp_path / "other"))


def test_apply_saved_reads_the_preference():
    from Core.runtime import ui_prefs
    assert diag_log.apply_saved() is False and diag_log.current_handler() is None
    ui_prefs.set_diag_log_enabled(True)
    assert diag_log.apply_saved() is True and diag_log.current_handler() is not None
