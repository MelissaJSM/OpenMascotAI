# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/diag_log.py
# 선택형 진단 로그 파일(보고서 D18) — 관리 설정 "진단 로그 파일 남기기"를 켜면 system 채널 로그(관리 패널 자신 + 자식
# 프로세스 출력 중 LLM 표식이 없는 줄)를 data/logs/server.log에 남긴다 — 1MB가 차면 새 파일, 이전 파일은 server.log.1~3까지(지금 파일 포함
# 최대 네 개). llm 채널(대화 원문)은 제외한다.
# 기본 꺼짐(결정 G9 — system 채널에도 TTS 요청 문장 같은 대화 조각이 섞인다). 켜고 끄기는 재시작 없이 바로 반영된다.
# 부르는 곳: Core/manager/app.py(기동 때 저장값 적용 — apply_saved)·routes/maintenance.py(설정 읽기·쓰기).
# 메모리 로그(event_bus 재생 500건)는 그대로 — 이 파일은 패널이 닫혀도 남는 제보용 기록이다.
# EN: Optional diagnostic log file — when enabled (off by default) a RotatingFileHandler (1 MB, current + 3 backups) on the "system"
#     logger writes data/logs/server.log; the "llm" channel (conversation text) is never written. Toggling takes
#     effect immediately. Applied at panel start from ui_prefs and switched by routes/maintenance.py.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import threading
from logging.handlers import RotatingFileHandler

import Core.runtime.server_config as server_config
from Core.runtime import ui_prefs

logger = logging.getLogger("system.manager.diag_log")

LOG_SUBDIR, LOG_NAME = "logs", "server.log"   # data/logs/server.log
MAX_BYTES = 1024 * 1024                        # 파일 하나 1MB
BACKUP_COUNT = 3                               # server.log.1~3까지 보관
CHANNEL = "system"                             # 이 로거(와 그 하위)만 남긴다 — llm 채널은 대화라 제외
_FORMAT = logging.Formatter("[%(asctime)s][%(name)s][%(levelname)s] %(message)s", "%Y-%m-%d %H:%M:%S")
_lock = threading.Lock()
_handler: RotatingFileHandler | None = None


def log_path() -> str:
    """진단 로그 파일 경로 — DB 파일과 같은 data/ 폴더의 logs/server.log(테스트의 DB_PATH 교체를 따라간다)."""
    return os.path.join(os.path.dirname(os.path.abspath(server_config.DB_PATH)), LOG_SUBDIR, LOG_NAME)


def current_handler():
    """지금 붙어 있는 파일 핸들러(없으면 None)."""
    return _handler


def _detach_locked(channel: logging.Logger) -> None:
    """붙어 있던 핸들러를 떼고 닫는다(_lock 보유 상태에서)."""
    global _handler
    if _handler is not None:
        channel.removeHandler(_handler)
        try:
            _handler.close()
        except Exception:
            pass
        _handler = None


def apply(enabled: bool) -> bool:
    """켜면 system 로거에 회전 파일 핸들러를 붙이고, 끄면 떼어 닫는다 — 지금 파일에 쓰는 중이면 True.

    이미 같은 파일로 붙어 있으면 아무것도 하지 않는다. 폴더를 못 만들거나 파일을 못 열면 경고만 남기고 False.
    """
    global _handler
    channel = logging.getLogger(CHANNEL)
    with _lock:
        if not enabled:
            _detach_locked(channel)
            return False
        path = log_path()
        if (_handler is not None and _handler in channel.handlers
                and _handler.baseFilename == os.path.abspath(path)):
            return True
        _detach_locked(channel)
        try:
            os.makedirs(os.path.dirname(path), exist_ok=True)
            handler = RotatingFileHandler(path, maxBytes=MAX_BYTES, backupCount=BACKUP_COUNT,
                                          encoding="utf-8", delay=True)
        except OSError as e:
            logger.warning(f"[진단 로그] 로그 파일을 열지 못했습니다 — 파일 기록 없이 계속합니다: {e}")
            return False
        handler.setLevel(logging.INFO)
        handler.setFormatter(_FORMAT)
        channel.addHandler(handler)
        _handler = handler
    logger.info(f"[진단 로그] 파일 기록 켜짐 — {path}")
    return True


def apply_saved() -> bool:
    """ui_prefs.json에 저장된 켜기 여부를 적용한다(관리 패널 기동 때) — 지금 파일에 쓰는 중이면 True."""
    return apply(ui_prefs.diag_log_enabled())
