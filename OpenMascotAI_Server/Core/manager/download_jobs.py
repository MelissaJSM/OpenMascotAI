# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_jobs.py
# 다운로드 잡 클래스 + HTTP 헬퍼 (Core/manager/downloads.py에서 분리, HTTP 헬퍼는 download_http.py).
# 잡은 워커 스레드에서 동기로 돌고, 진행 상황은 이벤트 버스로만 보고한다.
# 위젯 호출(lbl_status.setText 등)은 report(status_text=...)로, QTimer 속도 계산은
# progress()의 시간 스로틀로 치환했다. 다운로드 규율:
#   · 모든 파일은 <이름>.part에 받고 검증이 끝난 뒤에만 최종 이름으로 바꾼다(보고서 D2 — 끊긴 파일이 완성본처럼 보이지 않게).
#   · .part가 있으면 Range로 이어받고(서버가 206이 아니면 처음부터), 연결·시간 초과·끊김은 2회 자동 재시도한다(D17).
#   · 받기 전에 필요 용량과 드라이브 여유를 비교하고, 실패는 사람 말 + error_code로 보고한다(D17).
#   · 허깅페이스 파일은 메타데이터 해시(LFS sha256 / git blob sha1), 고정 URL 자산은 등록부 sha256과 대조한다(보안 S12).
#   · 사용자 [취소]는 이번 실행이 만들거나 이어받던 .part만 지우고, 오류·패널 종료로 끊긴 것은 남겨 이어받는다.
#   · 크기 일치(+해시) 스킵, 손상본 삭제, tmp 원자 해제, BadZipFile 삭제는 예전 그대로.
#   · 이미 있는 파일의 해시 확인 결과는 크기·수정 시각과 함께 기억한다(verify_cache — 저장 폴더 옆 작은 파일) — 수십 GB
#     모델을 [다운로드]마다 처음부터 다시 해시하지 않는다. 내용이 바뀌면(수정 시각) 다시 잰다.
# 진입점: downloads.py의 DownloadManager가 항목별 잡을 만들어 run()을 워커 스레드에서 돌리고,
# update/service.py(서버 자체 업데이트)가 ArchiveJob을 직접 끼워 넣는다.
# EN: Download job classes (HF repo / HF file list / direct-URL archive / llama.cpp CUDA pair).
#     Each job runs synchronously on a worker thread and reports progress only through the event bus
#     ("download_progress"). Files land in .part, resume with Range, retry transient network errors twice,
#     check free space first, verify hashes (HF metadata / pinned sha256) and only then take the final name.
#     Created by downloads.DownloadManager; ArchiveJob is reused by update/service.py.
#
# download_progress 이벤트 payload (모든 잡이 같은 키 집합을 발행한다):
#   key, running, done, error, error_code, tech, tech_i18n, pct, received, total, speed_bps, eta_s,
#   status_text, status_text_i18n, disabled, available, installed, size_bytes
# tech(+tech_i18n)는 지금 상태 줄의 원문 — 웹 '▸ 자세히'(스펙 2026-10-13 control-panel-ui §6-2). 실패면 사유(예외 이름·
# HTTP 상태·우리 설명 — failure_tech), 여러 파일을 받거나 확인하는 중이면 그 파일 이름. 우리 설명은 ui_text 템플릿이라
# tech_i18n으로 번역된다. status_text를 바꾸는 보고가 tech를 주지 않으면 지우고(report), 다음 실행도 지운다.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib
import logging
import os
import threading
import time
import zipfile
from dataclasses import dataclass

import Core.runtime.server_config as server_config
from Core.LlamaCpp import binaries
from Core.manager import verify_cache
from Core.runtime import essential_check, fs_retry
from Core.runtime.ui_text import exc_tech, ui_fields, ui_str, ui_text, ui_value
# HTTP 헬퍼는 download_http.py에 있지만 여기 모듈 전역으로 다시 바인딩한다 — 잡 클래스가
# bare 이름으로 호출하고, 테스트가 이 모듈의 이름(jobs.http_get_stream·free_bytes 등)을 monkeypatch한다.
from Core.manager.download_http import (
    HF_API_TIMEOUT, DownloadError, HfApi, IncompleteDownload, close_quietly, error_code_of, free_bytes,
    hf_hub_url, http_get_stream, human_bytes, is_retryable,
)

logger = logging.getLogger("system.manager.download_jobs")

REPORT_INTERVAL = 0.5                                  # 진행 보고 최소 간격 (초)
CHUNK_SIZE = 32768                                     # 32KB — 원본과 동일
HASH_CHUNK = 1 << 20                                   # 해시 계산 읽기 단위(1MiB) — 청크마다 취소를 본다
MAX_RETRIES = 2                                        # 네트워크 오류 자동 재시도 횟수(보고서 D17)
RETRY_BACKOFF_S = 2.0                                  # 첫 재시도 전 대기(초) — 다음은 두 배(지수 백오프)
DISK_MARGIN = 32 * 1024 ** 2                           # 여유 공간 판정에 더하는 여유분 — 파일 시스템 오버헤드
NOT_UPLOADED_TEXT = ui_str("상태: 준비 중 — 아직 받을 수 있는 파일이 올라오지 않았습니다")   # 리포 ID 미채움 항목 공통 안내(웹 library.js와 같은 원문)
_CANCELLED = "사용자에 의해 취소됨"   # loc-ignore — 내부 신호(InterruptedError 메시지, _on_cancelled가 보고)

# 실패 코드 → 상태 줄(고정 문구). 앞 넷은 웹 library.js DOWNLOAD_ERROR_TEXT와 같은 원문이다(번역 키를 함께 쓴다).
# 알 수 없는 오류(unknown)는 _UNKNOWN_STATUS — 예외 이름은 기본 화면 문구에 넣지 않고 run()이 tech로 싣는다(스펙 §6-2).
_ERROR_STATUS = {
    "network": ui_str("상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"),
    "timeout": ui_str("상태: 시간 초과 — 잠시 뒤 다시 시도하세요"),
    "disk_full": ui_str("상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요"),
    "permission": ui_str("상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요"),
    "not_found": ui_str("상태: 받을 파일을 찾지 못했습니다 — 잠시 뒤 다시 시도하거나 서버를 업데이트하세요"),
    "verify_failed": ui_str("상태: 받은 파일이 올바르지 않습니다 — 다시 시도하세요"),
}
_UNKNOWN_STATUS = ui_str("상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요")


def error_status(code: str, exc: BaseException) -> dict:
    """실패 → 상태 줄 dict(status_text·status_text_i18n). DownloadError가 든 상태(숫자를 넣은 공간 부족 등)가 있으면
    그것, 없으면 코드별 고정 문구, 알 수 없는 오류는 _UNKNOWN_STATUS — 문의할 때 단서인 사유 원문은 run()이 tech로 싣는다."""
    if isinstance(exc, DownloadError) and exc.status:
        return dict(exc.status)
    return {"status_text": _ERROR_STATUS.get(code) or _UNKNOWN_STATUS, "status_text_i18n": None}


def failure_reason(exc: BaseException) -> str:
    """실패 사유 원문(로그와 잡의 tech) — DownloadError는 코드와 설명(우리 설명은 ui_text 템플릿째 남아 tech_i18n으로
    번역된다), 나머지는 ui_text.exc_tech(HTTP 상태 오류는 상태 번호만 — 메시지에 서명 붙은 CDN 주소가 들어 있다, 그 밖은
    예외 이름과 메시지 — 우리 RuntimeError 진단은 템플릿째, 남의 예외 메시지는 원문 그대로 인자로)."""
    if isinstance(exc, DownloadError):
        return ui_text("{0}: {1}", exc.code, exc.detail) if exc.detail else exc.code
    return exc_tech(exc)


def failure_tech(exc: BaseException) -> dict:
    """실패 → {"tech", "tech_i18n"}(ui_value) — 웹 '▸ 자세히'에 보일 사유 원문(스펙 2026-10-13 control-panel-ui §6-2).
    잡은 report(**failure_tech(e))로 싣고, downloads.py(llama.cpp 즉시 해제 실패)도 같은 모양으로 쓴다."""
    return ui_value("tech", failure_reason(exc))


# ──────────────────────────────────────────────────────────────────────────────
# 해시·파일 헬퍼
# ──────────────────────────────────────────────────────────────────────────────
def hf_digest(file_info):
    """허깅페이스 파일 메타데이터 → 대조할 해시 (종류, 소문자 16진) 또는 None(크기만 본다).

    LFS 파일은 lfs.sha256(내용의 sha256), LFS가 아닌 작은 파일은 blob_id(git 오브젝트 해시 = sha1("blob <크기>\\0" + 내용)).
    LFS 파일의 blob_id는 포인터 파일의 해시라 쓰지 않는다. 메타데이터를 못 얻은 항목은 예전처럼 크기만 비교한다(보안 S12).
    """
    lfs = getattr(file_info, "lfs", None)
    if lfs:
        sha = getattr(lfs, "sha256", None) or (lfs.get("sha256") if isinstance(lfs, dict) else None)
        return ("sha256", str(sha).lower()) if sha else None
    blob = getattr(file_info, "blob_id", None)
    if blob and getattr(file_info, "size", None) is not None:
        return ("git-sha1", str(blob).lower())
    return None


def _new_hasher(digest, size):
    """digest(종류, 값)에 맞는 hashlib 객체 — git-sha1은 git 오브젝트 머리("blob <크기>\\0")를 먼저 넣는다. digest가 없으면 None."""
    if digest is None:
        return None
    if digest[0] == "sha256":
        return hashlib.sha256()
    if digest[0] == "git-sha1" and size is not None:
        h = hashlib.sha1()
        h.update(b"blob %d\x00" % size)
        return h
    return None


def _file_size(path: str) -> int:
    """파일 크기(바이트) — 없거나 못 읽으면 0."""
    try:
        return os.path.getsize(path) if os.path.isfile(path) else 0
    except OSError:
        return 0


def _sum_sizes(paths) -> int:
    """있는 파일들의 크기 합(바이트)."""
    return sum(_file_size(p) for p in paths)


def _remove_file(path: str) -> None:
    """파일을 조용히 지운다 — 없으면 무시."""
    if path and os.path.exists(path):
        os.remove(path)


def _range_start(headers) -> int | None:
    """206 응답의 Content-Range("bytes 시작-끝/전체")에서 시작 위치. 없거나 형식이 다르면 None."""
    value = str((headers or {}).get("Content-Range") or "")
    if not value.lower().startswith("bytes "):
        return None
    try:
        return int(value[6:].split("-", 1)[0])
    except ValueError:
        return None


def _expected_total(headers, offset: int) -> int | None:
    """응답 헤더로 본 파일 전체 크기 — Content-Range의 전체 크기, 없으면 Content-Length + offset(이어받은 위치). 모르면 None."""
    value = str((headers or {}).get("Content-Range") or "")
    if "/" in value:
        try:
            return int(value.rsplit("/", 1)[1])
        except ValueError:
            pass
    try:
        length = int((headers or {}).get("Content-Length") or 0)
    except (TypeError, ValueError):
        length = 0
    return length + offset if length > 0 else None


class _StalePart(Exception):
    """이어받으려던 .part가 이 파일의 조각이 아니다(검증 실패·416) — 조각을 지웠으니 처음부터 다시 받는다."""


@dataclass
class _Fetched:
    """_fetch 결과 — size: 이 파일의 바이트 수, reused: 이미 있던 완성본을 쓰기로 해 받지 않았다."""
    size: int
    reused: bool = False


# ──────────────────────────────────────────────────────────────────────────────
# 공통 잡 골격
# ──────────────────────────────────────────────────────────────────────────────
class BaseJob:
    """모든 다운로드 잡의 공통 골격 — 취소 플래그·진행 보고 스로틀·기동 핸드셰이크·예외 격리 + 이어받기·재시도·검증(_fetch).

    서브클래스는 _run()만 구현하고, 필요하면 _on_error/_cleanup_cancelled로 잔여 정리를 얹는다.
    스레드: run()은 워커 스레드에서, cancel()은 아무 스레드(루프 포함)에서 불러도 된다.
    """

    def __init__(self, bus, key: str):
        """이벤트 버스와 항목 키(download_progress payload의 key)를 받아 초기 상태(last)를 만든다."""
        self.bus = bus
        self.key = key
        self._cancel = threading.Event()
        self._start_lock = threading.Lock()   # 기동 핸드셰이크(check-and-set) 직렬화
        self._keep_partial = False     # 패널 종료 취소(cancel_all)면 True — .part를 남겨 다음 실행이 이어받는다
        self._parts: set[str] = set()  # 이번 실행이 만들거나 이어받은 .part — 사용자 취소 때만 지운다(D2)
        self._made_dirs: list[str] = []   # 이번 실행이 새로 만든 폴더 — 사용자 취소 뒤 비어 있으면 치운다
        self._made_files: set[str] = set()   # 이번 실행이 최종 이름으로 만든 파일(받은 아카이브) — 취소 정리 대상 판정
        self._known_size = None        # 이 항목의 다운로드 크기(알게 되면) — 상태 size_bytes(R3·웹 U5)
        self.running = False
        self.disabled = False          # 이 OS에서 받을 수 없는 항목 (원본의 버튼 비활성)
        # error_code: 실패 사유 코드(download_http.ERROR_CODES, 웹 문구 표). tech·tech_i18n: 지금 상태 줄의 원문(실패 사유·
        # 받는 파일 이름 — 웹 '▸ 자세히'). available: 받을 곳이 정해졌는가(리포 ID가 빈 미업로드 항목은 False).
        # installed·size_bytes: 설치 여부·용량(모르면 None) — DownloadManager.snapshot이 채운다.
        self.last: dict = {"key": key, "running": False, "done": False, "error": None, "error_code": None,
                           "tech": None, "tech_i18n": None, "pct": 0, "received": 0, "total": 0, "speed_bps": None,
                           "eta_s": None, **ui_fields("status_text", "상태: 대기"), "disabled": False,
                           "available": True, "installed": None, "size_bytes": None}
        # 속도 계산용 — _last_t가 None이면 아직 기준 시각을 안 잡은 상태
        self._last_t = None
        self._last_bytes = 0

    def cancel(self, keep_partial: bool = False):
        """취소를 요청한다 — 잡 스레드가 다음 청크/파일 경계에서 InterruptedError로 빠져나온다.

        keep_partial=True(패널 종료)면 받다 만 .part를 지우지 않아 다음 실행이 이어받는다(보고서 D17).
        사용자 [취소](기본)는 이번 실행이 만들거나 이어받던 .part를 지운다(D2).
        """
        self._keep_partial = bool(keep_partial)
        self._cancel.set()

    def cancelled(self) -> bool:
        """취소가 요청됐으면 True (잡 루프가 청크마다 확인)."""
        return self._cancel.is_set()

    def keeps_partial(self) -> bool:
        """마지막 취소 요청이 패널 종료(받다 만 조각을 남김)였는가."""
        return self._keep_partial

    def cancellable(self) -> bool:
        """지금 취소를 받는가 — 기본은 늘 True. 끝 단계에서 취소를 보지 않는 잡(준비가 끝난 서버 업데이트)이 바꾼다."""
        return True

    def report(self, **fields):
        """진행 상태(last)를 fields로 갱신하고 download_progress 이벤트로 전체 스냅샷을 발행한다.

        tech(+tech_i18n)는 그 상태 줄의 원문이다 — status_text를 바꾸는 보고가 tech를 주지 않으면 지운다(새 상태 줄 밑에
        옛 원문이 남지 않게). 진행률만 바꾸는 보고는 그대로 두고, 평문 tech(tech_i18n 없이)는 옛 템플릿을 물려받지 않는다.
        """
        # status_text는 **ui_fields("status_text", …)로 status_text_i18n과 함께 준다 — 병합 상태에 옛 템플릿이 남지 않게
        if "tech" in fields:
            fields.setdefault("tech_i18n", None)
        elif "status_text" in fields:
            fields.update(tech=None, tech_i18n=None)
        self.last.update(fields)
        self.bus.publish("download_progress", dict(self.last))

    def progress(self, received: int, total: int):
        """청크마다 호출 — REPORT_INTERVAL보다 잦은 보고는 버린다(속도/ETA 계산 겸용).

        발행을 생략하는 구간에서도 last는 최신 진행률로 갱신한다 — 그래야
        스로틀 도중 찍히는 스냅샷이나 종료 보고가 뒤처진 값을 싣지 않는다.
        """
        now = time.monotonic()
        if self._last_t is None:
            self._last_t = now
        pct = int(received / total * 100) if total > 0 else 0

        dt = now - self._last_t
        if dt < REPORT_INTERVAL:
            self.last.update(received=received, total=total, pct=pct)
            return

        speed = max(0, (received - self._last_bytes) / dt)
        eta = ((total - received) / speed
               if total > 0 and speed > 0 and total > received else None)
        self._last_t, self._last_bytes = now, received
        self.report(received=received, total=total, pct=pct,
                    speed_bps=speed, eta_s=eta)

    def run(self):
        """스레드 진입점 — 시작/종료 보고와 예외 격리.

        기동 핸드셰이크는 락으로 묶어 두 스레드가 같은 잡을 동시에 시작하지 못하게 한다.
        취소 플래그는 running=True보다 먼저 지운다 — 순서가 반대면 running을 보고
        들어온 cancel()이 곧바로 지워져 유실된다. 실패는 사람 말 상태 줄 + error_code(웹 문구 표)로 보고하고,
        error에는 예외 이름, tech·tech_i18n에는 사유 원문(failure_tech — HTTP 상태는 번호만)을 남긴다(로그·'▸ 자세히'·문의용).
        끝나면 설치 여부·용량을 다시 본다(웹 U5).
        """
        with self._start_lock:
            if self.running or self.disabled:
                return
            self._cancel.clear()
            self._keep_partial = False
            self.running = True

        self._parts, self._made_dirs, self._made_files = set(), [], set()
        self._last_t = None
        self._last_bytes = 0
        self.report(running=True, done=False, error=None, error_code=None, tech=None, tech_i18n=None, pct=0,
                    received=0, total=0, speed_bps=None, eta_s=None)
        try:
            self._run()
        except InterruptedError:
            self._on_cancelled()
        except Exception as e:
            code = error_code_of(e)
            if code == "unknown":
                logger.exception(f"[다운로드] '{self.key}' 실패")
            else:
                logger.warning(f"[다운로드] '{self.key}' 실패 ({code}) — {failure_reason(e)}")
            self._on_error(e)
            self.report(error=type(e).__name__, error_code=code, **failure_tech(e), **error_status(code, e))
        finally:
            self.running = False
            self.report(running=False, **self._safe_install_state())

    def _run(self):  # 서브클래스 구현
        """실제 다운로드 본문 — 서브클래스가 구현한다. 취소는 InterruptedError로 알린다."""
        raise NotImplementedError

    def _on_error(self, exc: BaseException):
        """실패 시 잔여 정리 훅 (보고 직전 호출). 받다 만 .part는 남긴다 — 다시 시도가 이어받는다(D17)."""

    def _on_cancelled(self):
        """취소 완료 보고 — 사용자 취소면 _cleanup_cancelled로 이번 실행의 조각을 치우고, 패널 종료면 남겨 둔다."""
        try:
            if not self._keep_partial:
                self._cleanup_cancelled()
            self.report(**self._cancelled_status(), pct=0, received=0, speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 — 받던 파일 일부를 지우지 못했습니다"),
                        **failure_tech(e), pct=0, received=0, speed_bps=None, eta_s=None)

    def _cleanup_cancelled(self):
        """사용자 취소 정리 — 이번 실행이 만들거나 이어받던 .part를 지우고, 이번 실행이 만든 폴더가 비었으면 안쪽부터 치운다.

        설치된 파일·사용자가 넣어 둔 파일·다른 잡의 조각은 건드리지 않는다(보고서 D2).
        """
        for part in sorted(self._parts):
            _remove_file(part)
        for folder in sorted(set(self._made_dirs), key=len, reverse=True):
            try:
                if os.path.isdir(folder) and not os.listdir(folder):
                    os.rmdir(folder)
            except OSError:
                pass

    def _cancelled_status(self) -> dict:
        """취소 뒤 상태 줄 — 잡별로 바꿀 수 있다."""
        return ui_fields("status_text", "상태: 취소됨")

    # ── 설치 여부·용량(R3·웹 U5) ──────────────────────────────────────────────
    def install_state(self) -> dict:
        """{"installed": bool|None, "size_bytes": int|None} 중 아는 것 — 기본은 모른다({}). 파일 시스템을 만지므로 스레드에서."""
        return {}

    def _safe_install_state(self) -> dict:
        """install_state를 부르되 실패하면 {} — 상태 보고를 깨뜨리지 않는다."""
        try:
            return self.install_state()
        except Exception:
            logger.debug(f"[다운로드] '{self.key}' 설치 판정 실패 — 건너뜀", exc_info=True)
            return {}

    def refresh_install_state(self) -> None:
        """쉬는 잡의 last에 설치 여부·용량을 다시 싣는다(발행은 하지 않는다 — /api/state 스냅샷용). 실행 중이면 건너뛴다."""
        if self.running:
            return
        state = self._safe_install_state()
        if state:
            self.last.update(state)

    # ── 이어받기·재시도·검증 ──────────────────────────────────────────────────
    def _makedirs(self, path: str) -> None:
        """폴더를 만들고, 이번 실행이 새로 만든 폴더를 기록한다 — 사용자 취소 뒤 비면 치운다(_cleanup_cancelled)."""
        missing = []
        p = os.path.abspath(path)
        while not os.path.exists(p):
            missing.append(p)
            parent = os.path.dirname(p)
            if parent == p:
                break
            p = parent
        os.makedirs(path, exist_ok=True)
        self._made_dirs.extend(missing)

    def _with_retries(self, fn):
        """fn()을 부르고, 잠깐의 연결 문제(download_http.is_retryable)면 MAX_RETRIES번까지 지수 백오프로 다시 부른다.

        대기는 취소 신호로 깨고, 취소가 걸려 있으면 다시 시도하지 않고 취소로 끝낸다. 그 밖의 실패는 그대로 올린다.
        """
        attempt = 0
        while True:
            try:
                return fn()
            except InterruptedError:
                raise
            except Exception as e:
                if not is_retryable(e) or attempt >= MAX_RETRIES:
                    raise
                if self.cancelled():
                    raise InterruptedError(_CANCELLED) from e
                attempt += 1
                delay = RETRY_BACKOFF_S * (2 ** (attempt - 1))
                logger.warning(f"[다운로드] '{self.key}' 연결 문제({failure_reason(e)}) — "
                               f"{delay:g}초 뒤 다시 시도 ({attempt}/{MAX_RETRIES})")
                self.report(**ui_fields("status_text", "상태: 연결이 끊겨 다시 시도하는 중... ({0}/{1})",
                                        attempt, MAX_RETRIES), **failure_tech(e))
                if self._cancel.wait(delay):
                    raise InterruptedError(_CANCELLED) from e

    def _fetch(self, url: str, part_path: str, *, size=None, digest=None, base: int = 0, total: int = 0,
               reuse=None, start_status=None) -> _Fetched:
        """url을 part_path로 받는다 — 이어받기(Range)·네트워크 오류 재시도·여유 공간 확인·크기·해시 검증까지.

        끝나면 part_path는 검증을 마친 완성본이다(호출자가 최종 이름으로 바꾼다). 남은 조각이 이 파일의 것이 아니면
        (검증 실패·416) 조각을 버리고 같은 실행 안에서 한 번 처음부터 다시 받는다.
        size: 알려진 전체 크기(HF 메타데이터·고정 등록부) — 없으면 응답 헤더로 정한다. digest: (종류, 값) 또는 None.
        base·total: 진행률 기준(여러 파일을 차례로 받는 잡의 앞 파일 누계와 전체 합 — 0이면 이 파일 크기).
        reuse(expected): 응답 크기를 알았을 때 이미 있는 완성본을 쓸지 묻는 훅(True면 받지 않는다).
        start_status: 받기 시작할 때 실을 상태 줄 dict(없으면 지금 상태 줄 유지).
        """
        restarted = False
        while True:
            try:
                return self._with_retries(
                    lambda: self._fetch_once(url, part_path, size, digest, base, total, reuse, start_status))
            except _StalePart as e:
                if restarted:
                    detail = ui_text("{0}: 다시 받아도 맞지 않음", os.path.basename(part_path))
                    raise DownloadError("verify_failed", detail) from e
                restarted = True
                logger.info(f"[다운로드] '{self.key}' 남은 조각이 맞지 않아 처음부터 다시 받습니다 "
                            f"({os.path.basename(part_path)})")

    def _fetch_once(self, url, part_path, size, digest, base, total, reuse, start_status) -> _Fetched:
        """_fetch의 한 시도 — 남은 조각 크기로 Range를 정하고, 응답 상태(206·200·416)에 따라 덧붙이거나 처음부터 쓴다."""
        existing = _file_size(part_path)
        if size is not None and existing > size:
            _remove_file(part_path)          # 기대보다 큰 조각 — 다른 파일의 것
            existing = 0
        self._parts.add(part_path)
        if size is not None and size > 0 and existing == size:
            # 앞선 실행이 끝까지 받아 둔 조각 — 네트워크 없이 검증만 한다
            self._verify_file(part_path, size, digest, resumed=True)
            self.progress(base + size, total or size)
            return _Fetched(size)

        # Range는 파일 바이트 기준이어야 한다 — 압축 전송(Accept-Encoding)이면 위치가 어긋나므로 이어받을 때는 끈다.
        response = (http_get_stream(url, headers={"Range": f"bytes={existing}-", "Accept-Encoding": "identity"})
                    if existing else http_get_stream(url))
        try:
            status = getattr(response, "status_code", 200)
            if existing and status == 416:
                _remove_file(part_path)      # 서버가 범위를 거부 — 조각이 이 파일 것이 아니다
                raise _StalePart("range not satisfiable")
            response.raise_for_status()
            headers = getattr(response, "headers", None) or {}
            if status == 206 and _range_start(headers) != existing:
                # 요청한 위치가 아닌 곳부터의 조각 — 그 본문으로는 이어 붙이지도, 처음부터 쓰지도 못한다.
                # 조각을 버리고 Range 없이 처음부터 다시 받는다(_fetch가 한 번 다시 시도한다).
                _remove_file(part_path)
                raise _StalePart("unexpected Content-Range start")
            resumed = bool(existing) and status == 206
            if existing and not resumed:
                logger.info(f"[다운로드] '{self.key}' 서버가 이어받기를 받지 않아 처음부터 받습니다")
                existing = 0
            expected = size if size is not None else _expected_total(headers, existing)
            if reuse is not None and not existing and reuse(expected):
                return _Fetched(expected or 0, reused=True)
            self._ensure_space(part_path, (expected - existing) if expected else None)
            hasher = _new_hasher(digest, expected)
            if hasher is not None and resumed:
                self._hash_into(hasher, part_path)
            if resumed:
                logger.info(f"[다운로드] '{self.key}' {os.path.basename(part_path)} 이어받기 — "
                            f"{human_bytes(existing)}부터")
                self._last_t, self._last_bytes = None, base + existing
            self.report(total=total or expected or 0, **(start_status or {}))
            got = existing
            with open(part_path, "ab" if resumed else "wb") as f:
                for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                    if self.cancelled():
                        raise InterruptedError(_CANCELLED)
                    if chunk:
                        f.write(chunk)
                        got += len(chunk)
                        if hasher is not None:
                            hasher.update(chunk)
                        self.progress(base + got, total or expected or 0)
        finally:
            close_quietly(response)

        # 실패 설명은 ui_text 템플릿 — 로그와 잡의 tech('▸ 자세히', tech_i18n으로 번역)에 실린다
        name = os.path.basename(part_path)
        if expected is not None and got < expected:
            raise IncompleteDownload(ui_text("{0}: {1}/{2} 바이트에서 끊김", name, got, expected))
        if expected is not None and got > expected:
            _remove_file(part_path)
            raise DownloadError("verify_failed", ui_text("{0}: 기대보다 큼 ({1}/{2})", name, got, expected))
        if hasher is not None and hasher.hexdigest() != digest[1]:
            _remove_file(part_path)          # 손상 조각은 이어받지 않게 지운다
            if resumed:
                raise _StalePart("hash mismatch after resume")
            raise DownloadError("verify_failed", ui_text("{0}: 해시 불일치", name))
        return _Fetched(got)

    def _verify_file(self, path: str, size: int, digest, resumed: bool) -> None:
        """다 받은 파일의 크기·해시를 대조한다. 다르면 파일을 지우고 이어받던 조각이면 _StalePart, 아니면 verify_failed."""
        ok = _file_size(path) == size and (digest is None or self._file_digest(path, digest, size) == digest[1])
        if ok:
            return
        _remove_file(path)
        if resumed:
            raise _StalePart("verification failed")
        raise DownloadError("verify_failed", ui_text("{0}: 크기·해시 불일치", os.path.basename(path)))

    def _hash_into(self, hasher, path: str) -> None:
        """파일 내용을 hasher에 넣는다 — HASH_CHUNK마다 취소를 본다(수 GB 파일 검사가 취소를 막지 않게)."""
        with open(path, "rb") as f:
            while True:
                if self.cancelled():
                    raise InterruptedError(_CANCELLED)
                block = f.read(HASH_CHUNK)
                if not block:
                    return
                hasher.update(block)

    def _file_digest(self, path: str, digest, size) -> str | None:
        """파일의 해시(digest와 같은 종류) 16진 문자열 — 종류를 모르면 None."""
        hasher = _new_hasher(digest, size)
        if hasher is None:
            return None
        self._hash_into(hasher, path)
        return hasher.hexdigest()

    def _verify_folder(self, path: str) -> str:
        """해시 확인 기억을 둘 폴더 — 잡의 저장 폴더(없으면 파일이 있는 폴더). data/ 밖, 모델 옆."""
        return getattr(self, "save_dir", "") or os.path.dirname(path)

    def _cached_digest(self, path: str, digest, size, status: dict | None = None) -> str | None:
        """이미 있는 파일의 해시 — 크기·수정 시각이 그대로면 기억한 값(verify_cache)을 쓰고, 아니면 계산해 기억한다.
        수십 GB 모델을 [다운로드]마다 처음부터 다시 해시하던 문제(31B GGUF 수십 초 "확인 중"). status는 실제로 계산할 때만
        띄울 상태 줄. digest 종류를 모르면 None."""
        folder = self._verify_folder(path)
        got = verify_cache.lookup(folder, path, digest[0])
        if got is not None:
            return got
        if status:
            self.report(**status)
        got = self._file_digest(path, digest, size)
        if got is not None:
            verify_cache.remember(folder, path, digest[0], got)
        return got

    def _ensure_space(self, path: str, need) -> None:
        """need 바이트를 path가 놓일 드라이브에 쓸 수 있는지 본다 — 모자라면 받기 전에 disk_full로 멈춘다(D17 ③).

        need를 모르거나(None·0) 여유를 못 재면 검사하지 않는다.
        """
        if not need or need <= 0:
            return
        free = free_bytes(path)
        if free is None or need + DISK_MARGIN <= free:
            return
        raise DownloadError("disk_full", ui_text("필요 {0} 바이트, 남은 {1} 바이트", need, free),
                            status=ui_fields("status_text", "상태: 저장 공간 부족 — {0} 필요, {1} 남음",
                                             human_bytes(need), human_bytes(free)))

    # ── 허깅페이스 공용 ───────────────────────────────────────────────────────
    def _list_repo(self, repo_id: str) -> list:
        """리포 파일 목록(크기·blob_id·lfs 메타데이터 포함) — 연결 문제는 _with_retries로 다시 묻는다."""
        api = HfApi()
        info = self._with_retries(lambda: api.model_info(repo_id=repo_id, files_metadata=True,
                                                         timeout=HF_API_TIMEOUT))
        return list(info.siblings)

    def _verified_installed(self, entries: list) -> set:
        """이미 설치된 파일(크기 일치 + 메타데이터 해시가 있으면 해시 일치)의 entries 색인 집합.

        크기만 같은 손상 파일은 해시로 걸러 다시 받는다(보안 S12). 메타데이터 해시가 없으면 예전처럼 크기만 본다.
        entries: [(허깅페이스 파일 정보, 저장 경로)].
        """
        done = set()
        for i, (info, local_path) in enumerate(entries):
            if self.cancelled():
                raise InterruptedError(_CANCELLED)
            size = getattr(info, "size", None)
            if size is None or not os.path.isfile(local_path) or _file_size(local_path) != size:
                continue
            digest = hf_digest(info)
            if digest is not None:
                # 파일 이름(.gguf 등)은 기본 화면 상태 줄이 아니라 tech('▸ 자세히')로 싣는다(스펙 2026-10-13 §6-2)
                checking = {**ui_fields("status_text", "상태: 확인 중 ({0}/{1}번째 파일)", i + 1, len(entries)),
                            **ui_value("tech", os.path.basename(local_path))}
                if self._cached_digest(local_path, digest, size, status=checking) != digest[1]:
                    logger.warning(f"[다운로드] '{self.key}' {os.path.basename(local_path)}: "
                                   f"크기는 같지만 내용이 달라 다시 받습니다")
                    continue
            done.add(i)
        return done

    def _fetch_entries(self, repo_id: str, entries: list, installed: set, total: int) -> tuple[int, int]:
        """entries를 차례로 받는다(installed 색인은 건너뜀) — 시작 전에 남은 용량 전체를 한 번에 확인한다.

        파일마다 .part에 받아 검증한 뒤 최종 이름으로 바꾼다(보고서 D2). (받은 바이트 누계, 실제로 받은 파일 수)를 돌려준다.
        """
        pending = [entries[i] for i in range(len(entries)) if i not in installed]
        need = sum(max(0, (getattr(info, "size", None) or 0) - _file_size(path + ".part"))
                   for info, path in pending)
        self._ensure_space(pending[0][1] if pending else "", need)
        received = fetched = 0
        for i, (info, local_path) in enumerate(entries):
            if self.cancelled():
                raise InterruptedError(_CANCELLED)
            size = getattr(info, "size", None)
            if i in installed:
                received += size or 0
                self.progress(received, total)
                continue
            self.report(total=total, **ui_fields("status_text", "상태: 받는 중 ({0}/{1}번째 파일)", i + 1, len(entries)),
                        **ui_value("tech", os.path.basename(local_path)))
            self._makedirs(os.path.dirname(local_path))
            part_path = local_path + ".part"
            digest = hf_digest(info)
            got = self._fetch(hf_hub_url(repo_id=repo_id, filename=info.rfilename), part_path,
                              size=size, digest=digest, base=received, total=total).size
            fs_retry.replace(part_path, local_path)
            self._parts.discard(part_path)
            if digest is not None:          # 받으며 검증을 마쳤다 — 다음 확인은 다시 해시하지 않는다
                verify_cache.remember(self._verify_folder(local_path), local_path, digest[0], digest[1])
            received += got
            fetched += 1
        return received, fetched


# ──────────────────────────────────────────────────────────────────────────────
# 허깅페이스 리포 다운로드 (Ui/download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class HfRepoJob(BaseJob):
    """허깅페이스 리포 전체 다운로드."""

    def __init__(self, bus, key: str, repo_id: str, save_dir: str):
        """repo_id(빈 문자열이면 미업로드 항목)와 저장 루트를 받아 키 종류별 저장 경로를 정한다."""
        super().__init__(bus, key)
        self.repo_id = repo_id
        self.last["available"] = bool(repo_id)
        # 저장 경로 규칙: Ui/download_task.py 줄 27~38 그대로
        # - Emotion: 서버 로드 경로 상수를 그대로 저장 경로로 사용해 정합 보장
        # - LLM 계열: <save_dir>/LLM/<key>
        if "Emotion" in key:
            self.save_dir = server_config.EMOTION.LOCATION_EMOTION
        elif "Gemma" in key or "Phi4" in key:
            self.save_dir = os.path.join(save_dir, "LLM", key)
        else:
            self.save_dir = os.path.join(save_dir, key)

    def _run(self):
        """리포 파일 목록을 조회한 뒤 파일별로 순차 다운로드한다(크기·해시가 맞는 파일은 건너뜀).

        전부 건너뛰었으면 "이미 설치됨", 하나라도 받았으면 "다운로드 완료!"로 보고한다.
        """
        if not self.repo_id:
            self.report(status_text=NOT_UPLOADED_TEXT, status_text_i18n=None)
            return
        self.report(**ui_fields("status_text", "상태: 파일 목록 조회 중..."))
        siblings = self._list_repo(self.repo_id)
        total = sum((f.size if f.size is not None else 0) for f in siblings)
        self._known_size = total or None
        self._makedirs(self.save_dir)

        entries = [(f, os.path.join(self.save_dir, f.rfilename)) for f in siblings]
        installed = self._verified_installed(entries)
        received, fetched = self._fetch_entries(self.repo_id, entries, installed, total)

        # 전부 크기(+해시) 일치로 건너뛰었으면 받은 게 없다 — "다운로드 완료!"라고 하면
        # 이미 있는 모델(감정분석)을 클릭할 때마다 새로 받은 것처럼 보인다.
        status = (ui_fields("status_text", "상태: 다운로드 완료!") if fetched
                  else ui_fields("status_text", "상태: 이미 설치됨"))
        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, **status)

    def _cancelled_status(self) -> dict:
        """사용자 취소면 조각을 지웠다고 알린다(패널 종료로 남긴 경우는 "취소됨")."""
        if self._keep_partial:
            return ui_fields("status_text", "상태: 취소됨")
        return ui_fields("status_text", "상태: 취소됨 및 잔여 파일 삭제 완료")

    def installed(self):
        """설치 여부 — 감정 모델은 필요 파일 3종(essential_check), 대화 모델(Gemma·Phi4)은 코어 GGUF·mmproj가 갖춰진
        폴더(autoselect, LLM 탭과 같은 판정). 그 밖의 키는 모른다(None). 파일은 다 받은 뒤에만 최종 이름이 되므로 존재 = 완성본."""
        if "Emotion" in self.key:
            return essential_check.emotion_model_installed(self.save_dir)
        if "Gemma" in self.key or "Phi4" in self.key:
            from Core.LlamaCpp.autoselect import describe_model_folder
            return describe_model_folder(self.save_dir)["status"] == "ok"
        return None

    def _local_size(self):
        """설치된 파일 크기 합 — 감정 모델은 필요 파일 3종, 대화 모델은 코어·mmproj·MTP GGUF(같은 폴더의 LoRA는 뺀다)."""
        if "Emotion" in self.key:
            from Core.emotion.onnx_classifier import REQUIRED_FILES
            paths = [os.path.join(self.save_dir, f) for f in REQUIRED_FILES]
        else:
            from Core.LlamaCpp.autoselect import resolve_model_folder
            picked = resolve_model_folder(self.save_dir)
            paths = [p for p in (picked["model_file"], picked["mmproj"], picked["mtp"]) if p]
        return _sum_sizes(paths) or None

    def install_state(self) -> dict:
        """설치 여부와 용량(목록을 조회한 적이 있으면 리포 전체 크기, 아니면 설치된 파일 크기)."""
        inst = self.installed()
        size = self._known_size
        if size is None and inst:
            size = self._local_size()
        return {"installed": inst, "size_bytes": size}


# ──────────────────────────────────────────────────────────────────────────────
# 허깅페이스 리포 지정 파일 다운로드 (kind="hf_files" — Asr/Asr17/Speaker/LoRA)
# ──────────────────────────────────────────────────────────────────────────────
class HfFilesJob(BaseJob):
    """허깅페이스 리포에서 지정 파일 목록(files)만 다운로드.

    진행률·취소·크기(+해시) 일치 스킵 규율은 HfRepoJob과 같되, 리포 전체(siblings)가
    아니라 생성 시 받은 files만 받고 save_dir도 호출자 지정 경로를 그대로 쓴다.
    .part→replace로 받으므로 "모든 파일 존재 = 설치 완료"(installed) 판정이 성립한다.
    resolver가 있으면 저장 이름(files)과 리포 파일 이름이 달라도 된다 — 리포에서 고른 파일을 저장 이름으로 둔다
    (LoRA: 리포 안 *.lora.gguf 중 등록 이름에 가장 가까운 것, 등록부 R3).
    """

    def __init__(self, bus, key: str, repo_id: str, save_dir: str, files: tuple, resolver=None):
        """받을 파일의 저장 이름 목록(files)과 저장 폴더를 보관한다. resolver(리포 이름 목록, 저장 이름) → 리포 파일 이름|None."""
        super().__init__(bus, key)
        self.repo_id = repo_id
        self.save_dir = save_dir
        self.files = tuple(files)
        self.resolver = resolver
        self.last["available"] = bool(repo_id)

    def installed(self) -> bool:
        """files 전부가 save_dir에 있으면 설치 완료 (.part→replace 덕에 존재=완성본)."""
        return all(os.path.isfile(os.path.join(self.save_dir, f))
                   for f in self.files)

    def install_state(self) -> dict:
        """설치 여부와 용량(설치됐으면 그 파일 크기 합, 아니면 목록을 조회한 적이 있을 때 받을 크기)."""
        inst = self.installed()
        size = (_sum_sizes(os.path.join(self.save_dir, f) for f in self.files) or None) if inst else self._known_size
        return {"installed": inst, "size_bytes": size}

    def _remote_name(self, names: list, local: str):
        """저장 이름 local에 해당하는 리포 파일 이름 — resolver가 있으면 그것에 묻고, 없으면 같은 이름이 있을 때만."""
        if self.resolver is not None:
            return self.resolver(names, local)
        return local if local in names else None

    def _run(self):
        """설치 완료·미업로드를 먼저 가려낸 뒤 files를 .part→검증→replace로 순차 다운로드한다.

        리포에 없는 파일이 하나라도 있으면 not_found로 실패시킨다(조용히 건너뛰지 않음).
        """
        if self.installed():
            self.report(done=True, pct=100, **ui_fields("status_text", "상태: 이미 설치됨"))
            return
        if not self.repo_id:
            # 미업로드 항목(예: 아직 HF에 올리지 않은 LoRA) — HfRepoJob과 같은 안내, 네트워크·폴더 생성 없음
            self.report(status_text=NOT_UPLOADED_TEXT, status_text_i18n=None)
            return
        self.report(**ui_fields("status_text", "상태: 파일 목록 조회 중..."))

        # 파일 크기·해시 조회 — 전체 진행률(total) 계산과 완료 파일 스킵·검증에 쓴다
        by_name = {f.rfilename: f for f in self._list_repo(self.repo_id)}
        targets, missing = [], []
        for local in self.files:
            remote = self._remote_name(list(by_name), local)
            if remote is None or remote not in by_name:
                missing.append(local)
            else:
                targets.append((by_name[remote], local))
        if missing:
            # 조용히 건너뛰면 "완료!"가 거짓말이 된다 — not_found로 보고한다(상태 줄은 사람 말, 이름은 로그·tech)
            raise DownloadError("not_found", ui_text("리포에 없는 파일: {0}", ", ".join(missing)))

        total = sum((info.size if info.size is not None else 0) for info, _ in targets)
        self._known_size = total or None
        self._makedirs(self.save_dir)
        entries = [(info, os.path.join(self.save_dir, local)) for info, local in targets]
        installed = self._verified_installed(entries)
        received, _fetched = self._fetch_entries(self.repo_id, entries, installed, total)

        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, **ui_fields("status_text", "상태: 다운로드 완료!"))


# ──────────────────────────────────────────────────────────────────────────────
# 직접 URL 아카이브 다운로드 (Ui/archive_download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class ArchiveJob(BaseJob):
    """직접 URL 아카이브 다운로드 + 선택적 해제."""

    def __init__(self, bus, key: str, save_dir: str, extract_dir: str = "",
                 url: str = "", url_provider=None, on_complete=None, already_installed=None,
                 installed_text: str = ui_str("상태: 이미 설치됨"), sha256: str = "", size=None,
                 installed_check=None):
        """URL(고정) 또는 url_provider(run 시점 확정) 중 하나로 대상을 정하고 후처리 훅을 보관한다.

        extract_dir: 비어 있지 않으면 받은 zip을 그 폴더로 원자 해제하고 zip을 지운다.
        on_complete: 성공 시 (archive_path) 콜백. already_installed: URL 확정 후 호출해 True면 다운로드 생략.
        sha256·size: 고정 URL 자산의 등록부 값(보안 S12) — 받은 뒤 대조해 다르면 설치하지 않는다(verify_failed).
        installed_check: 상태 installed 판정(네트워크 없이) — 없으면 URL과 무관한 already_installed를 쓴다.
        """
        super().__init__(bus, key)
        if not url and url_provider is None:
            raise ValueError("url 또는 url_provider 중 하나는 필요합니다")   # loc-ignore — 호출 계약 위반(개발자용)
        self.url = url
        self.url_provider = url_provider    # run() 시점에 호출해 URL 확정 (최신 릴리즈용)
        self.on_complete = on_complete      # 다운로드 성공 시 (archive_path) 콜백
        # URL 확정 후 호출 — True면 다운로드 없이 "이미 설치됨" 처리
        # (즉시 해제형은 아카이브가 설치 후 삭제되어 크기 비교로 스킵할 수 없다)
        self.already_installed = already_installed
        # already_installed가 True일 때 보고할 문구 — "(최신 버전)"은 빌드 비교로
        # 실제 최신임을 확인하는 latest_release(llama.cpp)만 정당화된다. 단순 존재
        # 판정인 GptSoVits/Ffmpeg는 기본 문구("상태: 이미 설치됨")를 쓴다.
        self.installed_text = installed_text
        self.sha256 = (sha256 or "").lower()
        self.size = size or None
        self._known_size = self.size
        # 최신 릴리즈형(url_provider)의 already_installed는 확정된 빌드와 비교하므로 네트워크 없이는 못 쓴다
        self.installed_check = installed_check or (already_installed if url_provider is None else None)
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1] if url else ""
        self.archive_path = os.path.join(save_dir, self.filename) if self.filename else ""
        self._part_path = ""

    def install_state(self) -> dict:
        """설치 여부(installed_check가 있을 때)와 용량(등록부 크기 또는 받아 본 크기)."""
        inst = bool(self.installed_check()) if self.installed_check is not None else None
        return {"installed": inst, "size_bytes": self._known_size}

    def _run(self):
        """URL 확정(url_provider) → already_installed 판정 → _download 순으로 진행한다.

        최신 버전 확인 실패는 예외가 아니라 상태 문구로만 알리고 조용히 끝난다.
        """
        if self.url_provider is not None:
            self.report(**ui_fields("status_text", "상태: 최신 버전 확인 중..."))
            try:
                self.url = self.url_provider()
                if not isinstance(self.url, str) or not self.url:
                    raise RuntimeError(ui_text("최신 릴리즈 URL을 얻지 못했습니다"))
            except Exception as e:
                logger.warning(f"[다운로드] 최신 버전 확인 실패: {type(e).__name__}: {e}")
                # RuntimeError는 우리 코드의 진단 메시지(릴리스에 자산 없음 등) — 지금 받을 수 있는 버전이 없다는 뜻이다. 그 외
                # (네트워크 계열)는 연결 문제다. 사유 원문은 기본 화면 문구에 넣지 않고 tech로 싣는다(스펙 2026-10-13
                # control-panel-ui §6-2) — 우리 진단은 템플릿째(tech_i18n) 실려 받는 쪽이 번역한다.
                status = (ui_fields("status_text", "상태: 지금 받을 수 있는 버전을 찾지 못했습니다 — 잠시 뒤 다시 시도하세요")
                          if isinstance(e, RuntimeError)
                          else ui_fields("status_text", "상태: 받을 버전을 확인하지 못했습니다 — 인터넷 연결을 확인하세요"))
                self.report(**failure_tech(e), **status)
                return
            self.filename = self.url.rsplit("/", 1)[-1]
            self.archive_path = os.path.join(self.save_dir, self.filename)

        if self.already_installed is not None and self.already_installed():
            self.report(done=True, pct=100, status_text=self.installed_text, status_text_i18n=None)
            return

        self._download()

    # ──────────────────────────────────────────────────────────────
    # 내부 구현
    # ──────────────────────────────────────────────────────────────
    def _download(self):
        """아카이브를 받고(또는 완성본 재사용) 필요하면 해제한 뒤 완료 보고·on_complete 호출까지 맡는다."""
        self.report(**ui_fields("status_text", "상태: 연결 중..."))
        already_downloaded, total = self._receive(self.url, self.archive_path, sha256=self.sha256, size=self.size)

        if already_downloaded and not self.extract_dir:
            self.report(done=True, pct=100, received=total, total=total,
                        speed_bps=None, eta_s=None, **ui_fields("status_text", "상태: 이미 다운로드됨"))
            self._notify_complete()
            return

        if self.extract_dir:
            self._extract_and_cleanup()

        self.report(done=True, pct=100, speed_bps=None, eta_s=None,
                    **ui_fields("status_text", "상태: 다운로드 완료!"))
        self._notify_complete()

    def _receive(self, url: str, archive_path: str, sha256: str = "", size=None) -> tuple[bool, int]:
        """url의 아카이브를 archive_path + '.part'로 받아(이어받기·재시도·공간 확인·검증) archive_path로 바꾼다.

        이미 완전한 아카이브가 있으면 받지 않고 True를 돌려준다 — 고정 등록부 항목(sha256)은 네트워크 없이 해시로,
        그 밖의 항목은 예전처럼 서버 크기(Content-Length)와 비교한 뒤 열리는지(archive_readable)로 판정한다.
        해제형(extract_dir 지정)은 이전 실행에서 해제만 실패했을 수 있으므로 호출자가 해제 단계로 이어간다.
        여러 파일을 순차로 받는 잡(CudaReleaseJob)이 같은 규율을 재사용하도록 대상 경로를 인자로 받는다.
        """
        part_path = archive_path + ".part"
        self._part_path = part_path       # 취소 정리가 지금 받는 조각을 지우도록
        digest = ("sha256", sha256) if sha256 else None

        if digest is not None and size and os.path.isfile(archive_path):
            self.report(**ui_fields("status_text", "상태: 받은 파일 확인 중..."))
            if (_file_size(archive_path) == size and binaries.archive_readable(archive_path)
                    and self._cached_digest(archive_path, digest, size) == sha256):
                self.report(pct=100, received=size, total=size, speed_bps=None, eta_s=None)
                return True, size
            logger.warning(f"[다운로드] '{self.key}' 받아 둔 {os.path.basename(archive_path)}이(가) "
                           f"등록된 해시와 달라 다시 받습니다")
            _remove_file(archive_path)

        def reuse(expected):
            """크기가 서버와 같고 열리는 아카이브면 재사용한다 — 크기만 같은 손상본(디스크 오류 등)은 지우고 새로 받는다."""
            if not (expected and os.path.isfile(archive_path) and _file_size(archive_path) == expected):
                return False
            if binaries.archive_readable(archive_path):
                return True
            os.remove(archive_path)
            return False

        self._makedirs(self.save_dir)
        fetched = self._fetch(url, part_path, size=size, digest=digest,
                              reuse=None if digest is not None else reuse,
                              start_status=ui_fields("status_text", "상태: 다운로드 중..."))
        if fetched.reused:
            self.report(pct=100, received=fetched.size, total=fetched.size, speed_bps=None, eta_s=None)
            return True, fetched.size
        self._known_size = fetched.size or self._known_size
        fs_retry.replace(part_path, archive_path)
        self._parts.discard(part_path)
        self._made_files.add(archive_path)
        if digest is not None:              # 받으며 검증을 마쳤다 — 해제가 실패해 다시 돌아도 해시를 다시 재지 않는다
            verify_cache.remember(self._verify_folder(archive_path), archive_path, digest[0], digest[1])
        return False, fetched.size

    def _on_error(self, exc: BaseException):
        """실패 정리 — BadZipFile이면 크기만 맞는 손상 아카이브를 지워 재시도가 새로 받게 한다."""
        # 깨진 zip은 재시도가 항상 전진하도록 여기서 지운다 — 안 지우면 크기가
        # 그대로 일치해 다음 run()도 재다운로드 없이 같은 BadZipFile을 반복한다.
        if isinstance(exc, zipfile.BadZipFile) and self.archive_path \
                and os.path.exists(self.archive_path):
            os.remove(self.archive_path)

    def _cancel_targets(self) -> tuple:
        """취소 시 지울 경로 — 받던 조각과, 이번 실행이 만든 아카이브뿐이다.

        이미 받아 둔 완성본(예: 해제만 실패해 남은 GptSoVits.zip)은 "받은 파일 확인 중"에 취소해도 지우지 않는다 —
        다음 실행이 해시로 다시 확인하고 그대로 쓴다. 완료된 파일을 더 보존해야 하는 잡은 좁힐 수 있다.
        """
        made = (self.archive_path,) if self.archive_path and self.archive_path in self._made_files else ()
        return (self._part_path,) + made

    def _cleanup_cancelled(self):
        """사용자 취소 정리 — _cancel_targets()(.part·받던 아카이브)와 이번 실행의 조각·빈 폴더를 지운다."""
        # .part/아카이브 삭제 (Ui/archive_download_task.py 줄 198~208)
        for path in self._cancel_targets():
            _remove_file(path)
        super()._cleanup_cancelled()

    def _notify_complete(self):
        """성공 시 후처리 훅 — 훅 실패가 다운로드 성공 표시를 망치지 않게 격리한다.

        해제형(extract_dir)에서 호출될 경우 아카이브는 이미 삭제된 뒤라
        archive_path가 실존하지 않는 경로일 수 있다.
        """
        if self.on_complete is None:
            return
        try:
            self.on_complete(self.archive_path)
        except Exception:
            logger.exception("[다운로드] 완료 후처리(on_complete) 실패")

    def _extract_and_cleanup(self):
        """binaries.py의 원자적 해제 패턴: tmp에 전부 푼 뒤에만 교체하고 zip을 지운다.

        풀기 전에 압축을 푼 크기만큼 공간이 있는지 본다 — 모자라면 zip은 남겨 두고(다시 받지 않게) disk_full로 멈춘다.
        해제 도중 실패하면 tmp만 남고 기존 extract_dir은 건드리지 않는다 —
        이미 설치된 폴더(GptSoVits 등)도 해제 성공 전엔 보존된다.
        (zipfile.extract는 절대경로/..(상위 이동) 성분을 자체 정규화한다.)
        교체(rmtree·rename)와 받은 zip 삭제는 백신이 방금 푼 파일·zip을 잠깐 잡아도 되게 fs_retry로 재시도한다
        (보고서 D3 — zip 삭제가 잠겨 설치는 끝났는데 실패로 표시되던 경우 포함).
        푸는 동안에도 파일마다 취소를 본다(점검 2026-11-17 S-17 — 수천 개 파일을 푸는 몇 분 동안 [취소]가 무시됐다) —
        취소면 반쯤 푼 tmp를 치우고 InterruptedError로 빠진다. 교체(rmtree·rename) 단계에 들어선 뒤에는 보지 않는다.
        """
        tmp_dir = self.extract_dir + ".tmp"
        with zipfile.ZipFile(self.archive_path) as zf:
            members = zf.infolist()
            self._ensure_space(self.extract_dir, sum(m.file_size for m in members))
            if os.path.isdir(tmp_dir):
                fs_retry.rmtree(tmp_dir)
            os.makedirs(tmp_dir, exist_ok=True)
            for i, member in enumerate(members):
                if self.cancelled():
                    break
                zf.extract(member, tmp_dir)
                if i % 20 == 0:
                    self.report(**ui_fields("status_text", "상태: 압축 푸는 중... ({0}/{1})", i + 1, len(members)))

        if self.cancelled():
            # zip을 닫은 뒤 치운다 — 사용자 취소·패널 종료 모두 반쯤 푼 폴더는 쓸 데가 없다(다음 실행이 처음부터 푼다)
            if os.path.isdir(tmp_dir):
                fs_retry.rmtree(tmp_dir)
            raise InterruptedError(_CANCELLED)

        if os.path.isdir(self.extract_dir):
            fs_retry.rmtree(self.extract_dir)
        fs_retry.rename(tmp_dir, self.extract_dir)
        fs_retry.remove(self.archive_path)


# ──────────────────────────────────────────────────────────────────────────────
# llama.cpp CUDA 프리빌드 (본체 + cudart 두 아카이브)
# ──────────────────────────────────────────────────────────────────────────────
class CudaReleaseJob(ArchiveJob):
    """llama.cpp CUDA 프리빌드: 본체 zip → cudart zip 순으로 받고, 둘 다 갖춰지면 on_complete(body, cudart).

    cudart(약 391MB, 빌드 번호 없음)는 save_dir에 보관해 다음 빌드에서 재사용한다 —
    이미 있고 열리면 다시 받지 않는다. 진행률은 파일별(본체 → cudart)로 0~100%가 두 번 흐른다.
    """

    def __init__(self, bus, key: str, save_dir: str, *, url_provider, cudart_url_provider,
                 on_complete, already_installed, installed_check=None):
        """본체 URL 제공자와 cudart URL 제공자(같은 릴리즈 기준)를 받아 해제 없는 ArchiveJob으로 구성한다."""
        # extract_dir="" — 해제는 부모의 zip 해제가 아니라 두 아카이브를 합치는
        # on_complete(binaries.install_from_archive)가 맡는다.
        super().__init__(bus, key, save_dir, extract_dir="", url="",
                         url_provider=url_provider,
                         on_complete=on_complete, already_installed=already_installed,
                         installed_text=ui_str("상태: 이미 설치됨 (최신 버전)"),
                         installed_check=installed_check)
        self.cudart_url_provider = cudart_url_provider   # url_provider 뒤에 호출 (같은 릴리즈)
        self.cudart_path = ""
        self._cudart_phase = False      # True면 본체는 완료본 — 취소 정리에서 제외한다

    @staticmethod
    def _ready(path: str) -> bool:
        """최종 이름으로 놓인 열리는 아카이브 = 완성본 (.part→replace 규율 + zip 절단 검사)."""
        return bool(path) and os.path.isfile(path) and binaries.archive_readable(path)

    def _download(self):
        """본체 zip → cudart zip 순으로 받는다(각각 완성본이 있으면 생략). 둘 다 갖춰지면 완료 훅."""
        self.report(**ui_fields("status_text", "상태: 연결 중..."))
        self._cudart_phase = False
        # 완성본이 이미 있으면 건너뛴다 — 이전 실행에서 본체는 다 받고 설치만
        # 실패한 경우 250MB를 다시 받지 않는다.
        if not self._ready(self.archive_path):
            self._receive(self.url, self.archive_path)

        cudart_url = self.cudart_url_provider()
        self.cudart_path = os.path.join(self.save_dir, cudart_url.rsplit("/", 1)[-1])
        if not self._ready(self.cudart_path):
            self._cudart_phase = True
            self._last_t, self._last_bytes = None, 0       # 속도 계산을 두 번째 파일 기준으로
            self.report(**ui_fields("status_text", "상태: NVIDIA 전용 추가 파일 받는 중..."),
                        pct=0, received=0, total=0, speed_bps=None, eta_s=None)
            self._receive(cudart_url, self.cudart_path)

        self.report(done=True, pct=100, speed_bps=None, eta_s=None,
                    **ui_fields("status_text", "상태: 다운로드 완료!"))
        self._notify_complete()

    def _cancel_targets(self) -> tuple:
        """cudart 단계 취소면 완료된 본체 zip은 보존한다 — 재시도는 cudart만 다시 받는다.

        본체는 이미 .part→replace를 마친 완료본이라 다음 실행의 크기 비교에서
        그대로 재사용된다. 부모처럼 함께 지우면 재시도가 수백 MB를 다시 받는다.
        본체 수신 중 취소는 부모와 같다 — 받던 조각(과 이번 실행이 만든 아카이브)만 치운다.
        """
        if self._cudart_phase:
            return (self._part_path,)
        return super()._cancel_targets()

    def _on_error(self, exc: BaseException):
        """깨진 zip 삭제를 파일별로 판정한다 — 실제 손상된 쪽만 지운다.

        부모는 archive_path를 무조건 지우므로, cudart만 깨진 경우 멀쩡한 본체까지
        날아가 재시도가 수백 MB를 다시 받게 된다.
        """
        if not isinstance(exc, zipfile.BadZipFile):
            return
        for path in (self.archive_path, self.cudart_path):
            if path and os.path.isfile(path) and not binaries.archive_readable(path):
                os.remove(path)

    def _notify_complete(self):
        """완료 훅에 두 아카이브(본체, cudart)를 함께 넘긴다 — 설치는 둘을 합쳐야 한다."""
        if self.on_complete is None:
            return
        try:
            self.on_complete(self.archive_path, self.cudart_path)
        except Exception:
            logger.exception("[다운로드] 완료 후처리(on_complete) 실패")
