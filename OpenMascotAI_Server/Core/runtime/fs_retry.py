# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/fs_retry.py
# 파일 교체(이름 바꾸기·덮어쓰기·폴더 삭제)를 잠금 오류일 때만 짧게 다시 시도하는 헬퍼.
# 윈도우에서는 방금 푼 파일을 백신·색인기가 잠깐 열고 있으면 폴더 이름 바꾸기가 WinError 5(액세스 거부)나
# 32(다른 프로세스가 사용 중)로 실패한다 — 잠금은 대개 곧 풀리므로 0.2·0.5·1.0·2.0초 간격으로 다시 해 본다(보고서 D3).
# 부르는 곳: Core/manager/download_jobs.py(압축 해제 뒤 extract_dir 교체·받은 zip 삭제)·Core/LlamaCpp/binaries.py(_atomic_extract).
# EN: Retry helpers for filesystem swaps (rename / replace / rmtree / remove) that fail transiently on Windows while an
#     antivirus or indexer briefly holds a freshly extracted file (WinError 5/32). Only PermissionError and
#     OSError winerror 5·32 are retried with a short backoff; any other error propagates at once, and the
#     last error propagates when every attempt fails. Used by download_jobs.py and LlamaCpp/binaries.py.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import shutil
import time

logger = logging.getLogger("system.fs_retry")

# 실패한 시도 뒤 기다릴 시간(초) — 차례로 쓰므로 최대 5번 시도, 대기 합 3.7초.
BACKOFF_S = (0.2, 0.5, 1.0, 2.0)

# 다시 시도할 윈도우 오류 번호 — 5 ERROR_ACCESS_DENIED, 32 ERROR_SHARING_VIOLATION.
_RETRY_WINERRORS = frozenset({5, 32})


def _is_lock_error(exc: BaseException) -> bool:
    """잠깐 뒤 풀릴 수 있는 잠금 오류인지 — PermissionError이거나 winerror가 5·32인 OSError."""
    if isinstance(exc, PermissionError):
        return True
    return isinstance(exc, OSError) and getattr(exc, "winerror", None) in _RETRY_WINERRORS


def retry_fs(fn, *args, **kwargs):
    """fn(*args, **kwargs)를 부르고 반환값을 돌려준다 — 잠금 오류면 BACKOFF_S 간격으로 다시 부른다.

    잠금 오류가 아닌 예외는 바로 올리고, 끝까지 잠겨 있으면 마지막 예외를 올린다.
    """
    for delay in (*BACKOFF_S, None):
        try:
            return fn(*args, **kwargs)
        except OSError as e:
            if delay is None or not _is_lock_error(e):
                raise
            logger.info(f"[파일] {getattr(fn, '__name__', fn)} 잠김 — {delay}초 뒤 다시 시도합니다 ({e})")   # loc-ignore — 로그
            time.sleep(delay)


def rename(src: str, dst: str) -> None:
    """os.rename + 잠금 오류 재시도."""
    retry_fs(os.rename, src, dst)


def replace(src: str, dst: str) -> None:
    """os.replace + 잠금 오류 재시도."""
    retry_fs(os.replace, src, dst)


def rmtree(path: str) -> None:
    """shutil.rmtree + 잠금 오류 재시도 — 다시 시도할 때는 앞 시도가 지우고 남은 것만 지운다."""
    retry_fs(shutil.rmtree, path)


def remove(path: str) -> None:
    """os.remove + 잠금 오류 재시도 — 교체가 끝난 뒤 받은 zip을 지울 때 백신이 그 zip을 검사 중이어도
    설치가 실패로 표시되지 않게 한다(S1 검토 후속)."""
    retry_fs(os.remove, path)
