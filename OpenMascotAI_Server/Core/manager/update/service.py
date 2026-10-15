# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/service.py
# 서버 자체 업데이트 상태기계(UpdateService) — phase: idle → downloading → staged → applying / failed.
# 상태에는 세부 단계 stage(phase + checking·verifying)와 웹 문구용 error_code(ERROR_CODES)·error_text(그 쉬운 사유)도 싣는다
# (보고서 U11·N3 — 웹이 예외 원문 대신 사람 말을 쓰고, 취소를 보지 않는 단계에서 [취소]를 끈다).
# 최신 릴리스 페이지(notes_url)도 싣는다 — 웹 '바뀐 점 보기 ↗' 링크(조사 A8 #14).
# 받은 뒤의 검증(verifying)도 단계 사이마다 취소를 본다 — 준비 완료(staged)부터만 취소를 받지 않는다(보고서 D12).
# 다음 기동의 잔재 정리는 결과 표식 없는 적용 저널을 백업에서 되돌린 뒤 지운다(보고서 D10, journal.py).
# 진입점: app.py가 생성해 cleanup_leftovers·on_staged를 배선하고 ctx.update_service로 routes/update.py·system.py에 준다.
# 다운로드는 ArchiveJob(키 ServerUpdate)을 downloads.jobs에 끼워 기존 진행률·취소 경로를 재사용한다.
# EN: UpdateService — checks the feed, drives the download/stage job (an ArchiveJob registered under
#     key "ServerUpdate"), verifies the staged tree (honouring cancel between steps), then hands off to the
#     applier via on_staged. At boot it restores an interrupted apply from the journal before cleaning _update.
#     Created and wired by Core/manager/app.py; exposed to routes through ctx.update_service.
# ──────────────────────────────────────────────────────────────────────────────
"""서버 자체 업데이트 오케스트레이션(스펙 §2·§3).

check(): latest 조회 → SemVer 비교 → status 갱신·update_status 발행.
start_apply(): 다운로드 잡(ArchiveJob, key=ServerUpdate — 기존 진행률/취소 UI 그대로) 준비; 잡 완료 훅에서
  sha256 사이드카 검증 → stage 해제(경로 탈출 거부) → 매니페스트 검증 → on_staged() 콜백(app.py가 Supervisor.stop →
  적용기 기동 → shutdown). 적용기 기동 자체도 여기(launch_applier)에 둔다. 검증 단계 사이마다 취소를 본다.
cleanup_leftovers(): 정상 부팅 시 _update/ 정리(apply.log → update-last.log). 적용기가 _update/apply.lock에
  자기 pid를 남기고 아직 살아 있으면(부팅이 적용기 재기동보다 먼저 겹친 경우) 아무것도 지우지 않는다.
  결과 표식 없는 저널(적용기 창 닫힘·전원 꺼짐)은 백업에서 되돌리고 알린 뒤 지운다 — 되돌리지 못하면 남긴다.

zip 저장 이름은 ArchiveJob이 URL basename으로 정한다(_update/<자산 이름>.zip) — 완료 훅은 전달받은
archive_path만 쓰고, 실패 시 그 파일을 지운다."""
import datetime
import logging
import os
import shutil
import socket
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
import zipfile

import httpx

from Core.manager.download_http import DownloadError
from Core.manager.download_http import error_code_of as download_error_code_of
from Core.manager.download_jobs import ArchiveJob
from Core.manager.update import feed, journal, manifest as mf
from Core.manager.update.applier import LOCK_NAME, lock_pid, pid_alive
from Core.manager.update.semver import SemVer
from Core.runtime.process_utils import pid_started_after
from Core.runtime.ui_text import UiText, exc_tech, exc_text, tech_value, ui_fields, ui_text, ui_value

logger = logging.getLogger("system.manager.update")
# downloads.jobs 키 — 웹 라이브러리 탭 진행률 카드·/api/downloads/{key}/cancel이 이 이름으로 잡을 찾는다.
KEY = "ServerUpdate"
# <root>/_update/ 작업 폴더, 그 안의 stage/ 해제 폴더와 apply.log; update-last.log는 root에 남기는 직전 적용 로그.
UPDATE_DIR, STAGE_DIR, APPLY_LOG, LAST_LOG = "_update", "stage", "apply.log", "update-last.log"
# 적용이 진행 중인 phase — 이 동안에는 새 적용을 받지 않고(start_apply) 확인 단계 표시(checking)도 끼우지 않는다.
BUSY_PHASES = ("downloading", "staged", "applying")
# status.error_code가 가질 수 있는 값 — 코드마다 아래 _FAILURE_TEXT에 쉬운 사유가 있다(웹 업데이트 탭은 코드별 표 없이 그 사유 status.error_text를
# 그린다 — 탭별 기본 화면 5d, 테스트가 대조한다).
# disk_full·permission은 받기·풀기 중의 공간 부족·쓰기 권한 실패(다운로드 잡 코드 그대로, 웹 W2 — S4 후속).
ERROR_CODES = ("no_release", "rate_limited", "network", "disk_full", "permission", "verify_failed", "unknown")
# 확인 실패 코드 → System 로그 한 줄(관리 패널 로그는 번역하지 않는다 — 스펙 2026-09-15 ui-i18n §2). 기동 점검
# (startup_checks)과 [새 버전 확인] 라우트가 같은 문장을 쓴다. 표에 없는 코드는 원문을 괄호로 붙인다.
_CHECK_FAILURE_LOG = {
    "no_release": "아직 받을 수 있는 서버 릴리스가 없습니다",   # loc-ignore — 로그
    "rate_limited": "GitHub 요청 한도를 넘었습니다 — 잠시 뒤(길어도 1시간) 다시 확인하세요",   # loc-ignore — 로그
    "network": "GitHub에 연결하지 못했습니다 — 인터넷 연결을 확인하세요(오프라인으로 쓰는 중이면 무시해도 됩니다)",   # loc-ignore — 로그
}
# 실패 코드 → 기본 화면에 보일 쉬운 사유 한 문장(진행 카드 상태 줄·[지금 업데이트] 거부 알림·상태의 error_text — 스펙
# 2026-10-13 control-panel-ui §4-8·§6-2). 문장 자체가 실패를 말하므로 "실패 —"를 앞에 붙이지 않는다(웹은 업데이트 실패에만
# "업데이트하지 못했습니다."를 앞에 둔다). 고급 전용인 기록·진단 탭은 가는 길('고급 설정 보기'를 켜고)까지 말한다. 예외 원문은
# status.error와 잡의 tech에만 남는다(웹 '▸ 자세히').
_FAILURE_TEXT = {
    "no_release": ui_text("아직 올라온 새 버전이 없습니다"),
    "rate_limited": ui_text("새 버전 확인 요청이 너무 많았습니다 — 잠시 뒤(길어도 1시간) 다시 시도하세요"),
    "network": ui_text("인터넷에 연결하지 못했습니다 — 연결을 확인하세요"),
    "disk_full": ui_text("저장 공간이 부족합니다 — 서버 폴더가 있는 드라이브의 공간을 비운 뒤 다시 시도하세요"),
    "permission": ui_text("서버 폴더에 쓸 권한이 없습니다 — 폴더 권한을 확인하거나 다른 위치에 설치하세요"),
    "verify_failed": ui_text("받은 파일이 올바르지 않습니다 — 다시 시도하세요"),
    "unknown": ui_text("알 수 없는 문제가 생겼습니다 — 잠시 뒤 다시 시도하세요. 계속되면 '고급 설정 보기'를 켜고 "
                       "기록·진단 탭의 서버 기록을 확인하세요"),
}


def failure_text(code) -> UiText:
    """실패 코드 → 쉬운 사유(_FAILURE_TEXT) — 표에 없는 코드는 unknown."""
    return _FAILURE_TEXT.get(code) or _FAILURE_TEXT["unknown"]


# 연결 자체가 안 된 예외 — 피드 조회(urllib)·자산 다운로드(httpx)·소켓. HTTP 상태가 있는 오류(HTTPError·
# HTTPStatusError)는 연결은 된 것이라 _http_status로 먼저 가른다(HTTPError는 URLError의 하위다).
_NETWORK_ERRORS = (urllib.error.URLError, ConnectionError, TimeoutError, socket.gaierror, socket.herror,
                   httpx.TransportError)
# GitHub 호출 한도 초과 — 비인증 API는 시간당 60회까지라 넘으면 403(또는 429)을 돌려준다.
_RATE_LIMIT_STATUSES = (403, 429)
# 다운로드 잡의 실패 코드(download_http.ERROR_CODES) → 업데이트 탭 코드. 목록에 없는 코드는 unknown.
_DOWNLOAD_CODES = {"network": "network", "timeout": "network", "verify_failed": "verify_failed",
                   "not_found": "no_release", "disk_full": "disk_full", "permission": "permission"}
# 준비가 끝나 취소를 더는 받지 않는 phase — 이 뒤로는 서버를 멈추고 적용기로 넘긴다(웹 [취소]도 꺼진다, N3).
_CANCEL_LOCKED_PHASES = ("staged", "applying")


def _http_status(exc: BaseException | None) -> int | None:
    """HTTP 상태가 있는 예외(urllib HTTPError·httpx HTTPStatusError)면 그 상태 코드, 아니면 None."""
    if isinstance(exc, urllib.error.HTTPError):
        return exc.code
    if isinstance(exc, httpx.HTTPStatusError):
        return getattr(exc.response, "status_code", None)
    return None


def error_code_of(exc: BaseException | None) -> str:
    """예외 → 웹 업데이트 탭 문구 코드(ERROR_CODES, 보고서 U11). 원문은 status.error에 따로 남는다.

    no_release: 404(아직 릴리스 없음)·최신 릴리스에 서버 zip 없음 / rate_limited: 403·429(GitHub 호출 한도) /
    network: 연결 자체 실패(시간 초과·주소 해석·연결 끊김) / disk_full·permission: 받기·풀기 중 공간 부족·쓰기 권한 실패 /
    unknown: 나머지(그 밖의 HTTP 상태 포함 — 원문은 툴팁).
    verify_failed(받은 뒤 검증 실패)는 _on_downloaded가 연결·공간·권한이 아닌 실패에 바꿔 붙인다.
    """
    status = _http_status(exc)
    if status is not None:
        if status == 404:
            return "no_release"
        return "rate_limited" if status in _RATE_LIMIT_STATUSES else "unknown"
    if isinstance(exc, DownloadError):           # 다운로드 잡의 사람 말 코드(이어받기 재시도 뒤 끊김 등)
        return _DOWNLOAD_CODES.get(exc.code, "unknown")
    if isinstance(exc, feed.IncompleteRelease):
        return "no_release"
    if isinstance(exc, _NETWORK_ERRORS):
        return "network"
    if isinstance(exc, OSError):                 # 풀기·쓰기 중 공간 부족·권한 — 다운로드 잡과 같은 판정(errno·winerror)
        code = download_error_code_of(exc)
        if code in ("disk_full", "permission"):
            return code
    return "unknown"


def check_failure_text(status: dict) -> str:
    """확인 실패 상태(status.error·error_code) → System 로그에 쓸 사람 말 한 줄. 표에 없는 코드는 원문을 괄호로 붙인다."""
    text = _CHECK_FAILURE_LOG.get(status.get("error_code"))
    return text if text else f"알 수 없는 오류 ({status.get('error') or '?'})"   # loc-ignore — 로그


class _UpdateCancelled(Exception):
    """받은 뒤 검증 단계 사이에서 [취소]를 보았다 — _on_downloaded가 정리하고 idle로 돌린다(보고서 D12)."""


class _UpdateJob(ArchiveJob):
    """서버 업데이트 다운로드 잡 — ArchiveJob과 같고, 실패 예외를 last_exc에 남겨 run_job이 오류 코드를 가른다.

    locked(): 서비스가 꽂는 "이제 취소를 받지 않는가" 판정 — 준비 완료(staged) 뒤에는 [취소]를 무시한다.
    gate: 취소 요청과 서비스의 staged 전환을 한 줄로 세우는 잠금 — 마지막 확인 직후에 든 취소가 묻히지 않게 한다.
    """
    last_exc: BaseException | None = None

    def __init__(self, *args, **kwargs):
        """ArchiveJob과 같은 인자 — 취소 판정 훅(locked)과 전환 잠금(gate)을 더한다."""
        super().__init__(*args, **kwargs)
        self.locked = lambda: False
        self.gate = threading.Lock()

    def _on_error(self, exc: BaseException):
        """실패 예외를 기억한 뒤 ArchiveJob의 정리(깨진 zip 삭제)를 그대로 한다."""
        self.last_exc = exc
        super()._on_error(exc)

    def cancellable(self) -> bool:
        """받는 중·검증 중에는 취소를 받고, 준비 완료(staged)·적용 중에는 받지 않는다."""
        return not self.locked()

    def cancel(self, keep_partial: bool = False):
        """준비 완료 전이면 취소를 요청한다 — staged 뒤에 들어온 요청은 무시한다(gate로 전환과 직렬화)."""
        with self.gate:
            if self.locked():
                return
            super().cancel(keep_partial)


class UpdateService:
    """업데이트 확인·다운로드·스테이징 상태를 쥔 단일 인스턴스(관리 프로세스당 하나).

    status dict가 진실이며 바뀔 때마다 bus에 update_status로 발행한다. check/start_apply/run_job은 스레드에서,
    _on_downloaded는 잡 스레드에서, launch_applier·cleanup_leftovers는 루프 스레드에서 불린다 — 상태 전이는
    start_apply만 _lock으로 보호하고 나머지는 phase 검사로 순서를 지킨다.
    """
    def __init__(self, bus, root: str, downloads, current_version: str, env=None, on_staged=None):
        """bus: 이벤트 버스(update_status 발행), root: 서버 설치 폴더, downloads: 잡 레지스트리(여기에 ArchiveJob 등록).

        env: 피드 URL 오버라이드 조회용(테스트 주입). on_staged: stage 준비 완료 콜백(잡 스레드에서 호출, app.py가 나중에 배선).
        """
        self.bus, self.root, self.downloads = bus, root, downloads
        self.current = current_version
        self.env = os.environ if env is None else env
        self.on_staged = on_staged                    # 호출: stage 준비 완료(잡 스레드에서)
        self._info = None                             # 마지막 check() 결과(새 버전일 때만)
        self._pending = None                          # 진행 중인 적용의 정보 스냅샷 — 이후 check()에 흔들리지 않는다
        self._lock = threading.Lock()
        # stage는 phase를 따르되 두 단계를 더 잘게 싣는다 — checking(확인 중)·verifying(받은 뒤 검증·해제 중).
        # verifying까지는 단계 사이마다 취소를 보고(보고서 D12), 웹은 staged부터 [취소]를 끈다(N3). error_code는 U11 문구 코드,
        # error_text(+_i18n)는 그 코드의 쉬운 사유(failure_text — 웹 업데이트 탭이 그대로 그린다, 스펙 2026-10-13 §4-8).
        # notes_url: 마지막으로 확인한 최신 릴리스의 페이지(https) — 웹 업데이트 탭 '바뀐 점 보기 ↗' 링크(조사 A8 #14).
        self.status = {"current": current_version, "latest": None, "available": False, "checked_at": None,
                       "size_bytes": None, "notes_url": None, "error": None, "error_i18n": None, "error_code": None,
                       "error_text": None, "error_text_i18n": None,
                       "phase": "idle", "stage": "idle", "last_result": self._last_summary()}
        self.job = _UpdateJob(bus, KEY, self.update_dir, url="", url_provider=self._provider,
                              on_complete=self._on_downloaded)
        self.job.locked = lambda: self.status.get("phase") in _CANCEL_LOCKED_PHASES
        downloads.jobs[KEY] = self.job                # /api/state.downloads·download_progress·cancel 경로 공유

    # ── 경로 ────────────────────────────────────────────────────────────────
    # <root>/_update — 다운로드 zip·stage·apply.log·apply.lock이 모이는 작업 폴더.
    @property
    def update_dir(self): return os.path.join(self.root, UPDATE_DIR)
    # <root>/_update/stage — zip을 풀어 검증한 새 버전 트리(적용기가 여기서 root로 복사).
    @property
    def stage_dir(self): return os.path.join(self.update_dir, STAGE_DIR)

    def applier_running(self) -> bool:
        """_update/apply.lock의 pid가 살아 있으면 True — 적용기가 root를 만지는 중이다.
        파일이 없거나 손상됐거나 pid가 죽었으면 False(잔재로 취급). pid가 살아 있어도 그 프로세스가 잠금 파일보다 늦게
        시작했으면(재부팅 뒤 같은 번호를 다른 프로그램이 받음) 적용기가 아니다 — 진입점과 같은 헬퍼(pid_started_after)."""
        pid = lock_pid(self.root)
        if pid is None:
            return False
        try:
            if not pid_alive(pid):
                return False
            since = os.path.getmtime(os.path.join(self.update_dir, LOCK_NAME))
        except Exception:
            return False
        return not pid_started_after(pid, since)

    # ── 확인 ────────────────────────────────────────────────────────────────
    def check(self) -> dict:
        """latest 조회 → 비교. 절대 던지지 않는다 — 실패는 status.error(원문 — exc_tech, HTTP 오류는 상태 번호만)·
        error_code(웹 문구 코드)·error_text(그 쉬운 사유)에 기록.

        적용이 진행 중이 아니면 stage를 checking으로 한 번 알리고 끝나면 idle로 돌아온다(직전 적용 실패 failed도 이
        확인 결과로 덮는다 — 웹이 확인 실패를 "업데이트 실패"로 읽지 않게). 새 버전이면 zip 용량을 싣는다.
        """
        busy = self.status.get("phase") in BUSY_PHASES
        if not busy:
            self._set(stage="checking")
        after = {} if busy else {"phase": "idle"}     # 진행 중이면 phase·stage를 건드리지 않는다
        try:
            url, override = feed.feed_url(self.env)
            if not feed.url_allowed(url, override):
                raise RuntimeError(ui_text("허용되지 않는 피드 URL 스킴"))
            info = feed.fetch_latest(url)
            latest, cur = SemVer.parse(info.tag), SemVer.parse(self.current)
            available = bool(latest and cur and latest > cur)
            self._info = info if available else None
            self._set(latest=info.tag, available=available, size_bytes=(info.zip_size or None) if available else None,
                      notes_url=info.html_url or None, error=None, checked_at=time.time(), **after)
        except Exception as e:
            self._info = None
            # 원문은 exc_tech — HTTP 오류는 상태 번호만(메시지의 서명 붙은 주소가 웹 툴팁에 새지 않게), 우리 문장은 템플릿째
            self._set(available=False, size_bytes=None, notes_url=None, error=exc_tech(e),
                      error_code=error_code_of(e), checked_at=time.time(), **after)
        return self.snapshot()

    # ── 적용 ────────────────────────────────────────────────────────────────
    def start_apply(self) -> tuple[bool, str]:
        """적용 시작 준비 — (성공 여부, 거부 사유). 성공이면 phase=downloading이고 호출자가 run_job을 스레드로 돌린다.

        거부: 이미 진행 중(phase·잡 실행 중), 적용기 실행 중, 지난 적용의 복구가 안 끝남(결과 표식 없는 저널 —
        한 번 더 되돌려 보고 그래도 안 되면 거부해 백업을 지킨다, 보고서 D10), 새 버전 없음(필요하면 check를 한 번 더 한다),
        자산 URL 스킴 불허. 성공 시 _update/를 비우고 _pending에 릴리스 정보를 고정한다.
        """
        with self._lock:
            if self.status["phase"] in BUSY_PHASES or self.job.running:
                return False, ui_text("이미 업데이트를 진행하고 있습니다")
            if self.applier_running():
                return False, ui_text("지난 업데이트를 아직 적용하고 있습니다 — 잠시 뒤 다시 시도하세요")
            if journal.pending(self.update_dir):
                rec = journal.recover(self.root, self.update_dir)
                if rec is not None:
                    self._note_recovery(rec)
                    if rec.failed:
                        return False, ui_text("지난 업데이트를 되돌리지 못한 파일이 있습니다 — 관리 패널을 다시 시작하면 "
                                              "다시 시도합니다(자세한 내용: '고급 설정 보기'를 켜고 기록·진단 탭의 서버 기록)")
            if self._info is None:
                self.check()
            if self._info is None:
                # 확인이 실패했으면 그 오류 코드의 쉬운 사유 한 문장(웹이 "[업데이트] 시작 실패:"를 앞에 붙인다 — 예외 원문은
                # status.error, 웹 툴팁), 아니면 최신 버전이다(409 detail_i18n)
                if self.status.get("error"):
                    return False, failure_text(self.status.get("error_code"))
                return False, ui_text("최신 버전입니다 — 적용할 업데이트가 없습니다")
            url, override = feed.feed_url(self.env)
            for u in (self._info.zip_url, self._info.sha_url):
                if u and not feed.url_allowed(u, override):
                    logger.warning(f"[업데이트] 허용되지 않는 자산 주소라 받지 않습니다: {u}")
                    return False, ui_text("업데이트 파일 주소가 안전하지 않아 받지 않았습니다")
            self._pending = self._info
            shutil.rmtree(self.update_dir, ignore_errors=True)
            os.makedirs(self.update_dir, exist_ok=True)
            self.job.last_exc = None                   # 이번 적용의 실패 예외만 오류 코드에 쓴다
            self._set(phase="downloading", error=None)
            return True, ""

    def run_job(self):
        """라우트가 to_thread로 돌린다 — 훅(_on_downloaded)까지 못 간 실패·취소에서도 phase를 되돌린다.
        (잡 예외 → failed(error_code는 그 예외로), 제공자 실패·취소처럼 error 없이 끝난 경우 → idle)"""
        try:
            self.job.run()
        finally:
            if self.status.get("phase") == "downloading":
                err = self.job.last.get("error")
                code = error_code_of(self.job.last_exc) if err else None
                self._set(phase="failed" if err else "idle", error=err, error_code=code)
            if self.status.get("phase") not in ("staged", "applying"):
                self._pending = None

    def mark_failed(self, reason: str):
        """호출부(app.py)가 적용을 이어갈 수 없을 때 — 예: 이벤트 루프 없음."""
        self._set(phase="failed", error=reason)

    def _provider(self):
        """ArchiveJob이 run() 시점에 부른다 — 저장 이름은 잡이 URL basename으로 정한다."""
        if self._pending is None:
            raise RuntimeError(ui_text("적용할 업데이트 정보가 없습니다"))
        return self._pending.zip_url

    def _check_cancel(self) -> None:
        """검증 단계 사이의 취소 확인 — [취소]가 들어왔으면 _UpdateCancelled로 빠져나간다(보고서 D12)."""
        if self.job.cancelled():
            raise _UpdateCancelled()

    def _discard_download(self, archive_path: str) -> None:
        """받은 zip과 풀어 둔 stage를 지운다 — 검증 실패·취소 정리(없으면 무시)."""
        try:
            if os.path.exists(archive_path):
                os.remove(archive_path)
        except OSError:
            pass
        shutil.rmtree(self.stage_dir, ignore_errors=True)

    def _on_downloaded(self, archive_path):
        """잡 스레드 — sha256 → 해제 → 매니페스트 검증 → on_staged. 시작하면 stage=verifying.

        단계 사이마다 [취소]를 본다(보고서 D12) — 취소면 받은 파일·stage를 지우고 idle로 돌아간다. 마지막 확인과
        staged 전환은 잡의 gate로 취소 요청과 한 줄로 세운다: 그 사이에 든 취소가 묻히지 않고, staged 뒤의 취소는
        _UpdateJob이 받지 않는다(서버를 멈추고 적용기로 넘기는 중이라).
        """
        job, info = self.job, self._pending
        self._set(stage="verifying")
        try:
            self._check_cancel()
            if info and info.sha_url:
                job.report(**ui_fields("status_text", "상태: 받은 파일 확인 중..."))
                expected = self._first_token(self._fetch_text(info.sha_url))
                if not expected or len(expected) != 64:
                    raise RuntimeError(ui_text("sha256 사이드카 형식 오류"))
                self._check_cancel()
                if mf.sha256_file(archive_path) != expected:
                    raise RuntimeError(ui_text("sha256 불일치"))
            self._check_cancel()
            job.report(**ui_fields("status_text", "상태: 압축 푸는 중..."))
            self._extract(archive_path, self.stage_dir)
            self._check_cancel()
            m = mf.load(os.path.join(self.stage_dir, mf.MANIFEST_NAME))
            if not m:
                raise RuntimeError(ui_text("release-manifest.json 없음"))
            m_ver, tag_ver = SemVer.parse(m.get("version")), SemVer.parse(info.tag if info else None)
            if m_ver and tag_ver and m_ver != tag_ver:
                raise RuntimeError(ui_text("매니페스트 버전({0})이 릴리스 태그({1})와 다릅니다", m.get("version"), info.tag))
            errs = mf.verify_stage(self.stage_dir, m)
            if errs:
                # 파일별 사유(manifest.verify_stage)는 경로 진단 원문 — 인자로만 싣는다
                raise RuntimeError(ui_text("매니페스트 검증 실패: {0}", "; ".join(errs[:3])))
            if not os.path.isfile(os.path.join(self.stage_dir, "openmascotai.py")):
                raise RuntimeError(ui_text("zip 루트에 openmascotai.py 없음"))
            try:
                os.remove(archive_path)
            except OSError:
                pass
            with job.gate:
                self._check_cancel()
                self._set(phase="staged")
            job.report(**ui_fields("status_text", "상태: 준비 완료 — 서버를 멈추고 적용합니다"))
            if self.on_staged:
                self.on_staged()
        except _UpdateCancelled:
            logger.info("[업데이트] 받은 뒤 검증 중에 취소됨 — 받은 파일을 지웁니다")
            self._discard_download(archive_path)
            self._set(phase="idle", error=None)
            job.report(done=False, pct=0, received=0, speed_bps=None, eta_s=None,
                       **ui_fields("status_text", "상태: 취소됨"))
        except Exception as e:
            logger.exception("[업데이트] 스테이징 실패")
            self._discard_download(archive_path)
            # 받은 뒤의 실패는 검증 실패(verify_failed)다 — 사이드카를 연결 자체 문제로 못 받은 경우(network)와 풀다가
            # 공간·권한이 모자란 경우(disk_full·permission, S4 후속)만 그 코드로 남긴다.
            # 사이드카 404를 no_release로 읽으면 "받을 수 있는 릴리스가 없다"로 보인다(W1 검토 반영).
            code = error_code_of(e)
            if code not in ("network", "disk_full", "permission"):
                code = "verify_failed"
            self._set(phase="failed", error=exc_tech(e), error_code=code)
            # 진행 카드 상태 줄은 코드별 쉬운 사유 한 문장(failure_text — 그 자체가 실패를 말해 "실패 —"를 붙이지 않는다), 예외
            # 원문은 status.error(웹 툴팁)와 잡의 tech('▸ 자세히') — exc_tech·tech_value는 HTTP 오류를 상태 번호만 싣고 우리 검증
            # 사유(ui_text)는 템플릿째 실어 tech_i18n으로 번역되게 한다(다운로드 잡의 tech와 같은 모양).
            job.report(done=False, error=type(e).__name__, error_code=code, **tech_value(e),
                       **ui_fields("status_text", "상태: {0}", failure_text(code)))

    def launch_applier(self) -> bool:
        """Supervisor.stop 뒤 호출(app.py). 적용기를 분리 프로세스로 띄운다. True면 호출부가 shutdown을 진행한다."""
        py = sys.executable
        script = os.path.join(self.stage_dir, "scripts", "apply_update.py")
        cmd = [py, script, "--root", self.root, "--stage", self.stage_dir, "--pid", str(os.getpid()), "--python", py]
        try:
            # cwd=root — stage 안을 cwd로 잡으면 새 관리 패널이 재기동 뒤 _update를 정리(rmtree)할 때
            # 적용기 프로세스의 cwd가 그 안에 있어 삭제가 실패한다(Windows는 열린 cwd를 못 지운다).
            if os.name == "nt":
                subprocess.Popen(cmd, cwd=self.root, close_fds=True,
                                 creationflags=subprocess.CREATE_NEW_CONSOLE | subprocess.CREATE_NEW_PROCESS_GROUP)
            else:
                out = open(os.path.join(self.update_dir, "applier-console.log"), "ab")
                subprocess.Popen(cmd, cwd=self.root, close_fds=True, start_new_session=True,
                                 stdin=subprocess.DEVNULL, stdout=out, stderr=subprocess.STDOUT)
            self._set(phase="applying")
            logger.warning("[업데이트] 적용기를 띄웠습니다 — 관리 패널을 종료하고 새 버전으로 다시 시작합니다. "
                           "이 창(적용기 콘솔)이 닫힐 때까지 관리 패널을 다시 띄우지 마세요")
            return True
        except Exception as e:
            logger.exception("[업데이트] 적용기 기동 실패")
            self._set(phase="failed", error=ui_text("적용기 기동 실패: {0}", exc_text(e)))
            return False

    # ── 잔재 정리 / 로그 ────────────────────────────────────────────────────
    def cleanup_leftovers(self):
        """부팅 시 app.py가 부른다 — 직전 적용의 apply.log를 update-last.log로 옮기고 _update/를 지운다.

        적용기가 아직 살아 있으면(apply.lock pid 생존) 아무것도 지우지 않는다. 삭제 실패는 다음 부팅에 재시도.
        결과 표식 없이 끊긴 적용(적용기 창 닫힘·전원 꺼짐)은 저널로 백업에서 먼저 되돌리고 알린다(보고서 D10).
        진입점(openmascotai.py)이 패널 import 전에 이미 되돌렸으면(결과 표식 restored) 같은 알림만 남긴다.
        되돌리지 못한 파일이 있으면 _update(백업)를 지우지 않는다 — 다음 기동이 다시 시도한다.
        """
        if not os.path.isdir(self.update_dir):
            return
        if self.applier_running():
            logger.info("[업데이트] 적용기가 아직 실행 중 — 잔재 정리 보류")
            return
        try:
            log = os.path.join(self.update_dir, APPLY_LOG)
            if os.path.isfile(log):
                shutil.copyfile(log, os.path.join(self.root, LAST_LOG))
            rec = journal.recover(self.root, self.update_dir) or self._restored_earlier()
            if rec is not None:
                self._note_recovery(rec)
            # rmtree 전에 갱신 — 실패해도(다음 부팅 재시도) 이번에 옮긴 로그 요약은 이미 반영된 채로 남는다.
            self.status["last_result"] = self._last_summary()
            if rec is not None and rec.failed:
                return                       # 결과 표식 없음 — 백업을 남겨 다음 기동에 다시 되돌린다
            shutil.rmtree(self.update_dir)
        except Exception as e:
            logger.info(f"[업데이트] 잔재 정리 보류(다음 부팅에 재시도): {e}")

    def _restored_earlier(self):
        """진입점이 이미 저널로 되돌린 기록(결과 표식 restored)을 Recovery로 — 없으면 None. 알림을 한 번 남기기 위해서다."""
        res = journal.read_result(self.update_dir)
        if not res or res.get("result") != journal.RESULT_RESTORED:
            return None
        data = journal.read_journal(self.update_dir) or {}
        return journal.Recovery(restored=int(res.get("restored") or 0), removed=int(res.get("removed") or 0),
                                stage=str(data.get("stage") or "unknown"))

    def _note_recovery(self, rec) -> None:
        """중단 복구 결과를 알린다 — 관리 로그(웹 로그창)에 사람 말 한 줄, update-last.log에 기록 한 줄(업데이트 탭 마지막 결과)."""
        stamp = f"{datetime.datetime.now():%H:%M:%S}"
        if rec.failed:
            line = f"[{stamp}] interrupted apply: restore FAILED for {len(rec.failed)} file(s) — backup kept"
            logger.error(f"[업데이트] 지난 업데이트 적용이 중간에 끊겨 이전 버전으로 되돌리려 했지만 "
                         f"{len(rec.failed)}개 파일을 되돌리지 못했습니다 — 백업(_update/backup)을 남겨 두었고 "
                         f"관리 패널을 다시 시작하면 다시 시도합니다: {'; '.join(rec.failed[:3])}")
        else:
            line = (f"[{stamp}] interrupted apply restored from backup "
                    f"({rec.restored} restored, {rec.removed} removed, stage={rec.stage})")
            logger.warning(f"[업데이트] 지난 업데이트 적용이 중간에 끊겨(적용기 창 닫힘·전원 꺼짐 등) 이전 버전 파일로 "
                           f"되돌렸습니다({rec.restored}개 복원·{rec.removed}개 정리). 관리 패널을 닫고 다시 실행한 뒤 "
                           f"업데이트를 다시 시도하세요."
                           + (" 의존성(pip) 설치 도중이었으니, 서버가 안 뜨면 python -m pip install -r "
                              "requirements.txt를 다시 실행하세요." if rec.stage == "pip" else ""))
        try:
            with open(os.path.join(self.root, LAST_LOG), "a", encoding="utf-8") as f:
                f.write(line + "\n")
        except OSError:
            pass
        self.status["last_result"] = self._last_summary()

    def read_last_log(self) -> str:
        """update-last.log의 마지막 20,000자 — 없거나 못 읽으면 ""(웹 업데이트 카드·last_result 요약용)."""
        p = os.path.join(self.root, LAST_LOG)
        try:
            with open(p, encoding="utf-8") as f:
                return f.read()[-20000:]
        except OSError:
            return ""

    def _last_summary(self):
        """직전 적용 결과 요약 {"ok", "line"} — 로그에 "apply ok"가 있으면 성공, 마지막 줄을 함께. 로그 없으면 None."""
        text = self.read_last_log()
        if not text:
            return None
        ok = "apply ok" in text
        return {"ok": ok, "line": (text.strip().splitlines() or [""])[-1]}

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def snapshot(self) -> dict:
        """status의 얕은 복사 — /api/state.update와 /api/update/check 응답."""
        return dict(self.status)

    def _set(self, **fields):
        """status를 갱신하고 update_status를 발행한다. error는 UiText면 평문+error_i18n으로 나눠 저장.

        phase를 바꾸면 stage도 같은 값으로 맞춘다(stage를 따로 주지 않았을 때). error를 주고 error_code를 안 주면
        오류는 unknown, 오류 없음(None)은 None으로 맞춘다 — 예전 코드가 새 상태에 남지 않게. error_code가 정해지면
        error_text(+error_text_i18n)도 그 코드의 쉬운 사유(failure_text)로 맞춘다(오류 없음이면 None).
        """
        if "phase" in fields and "stage" not in fields:
            fields["stage"] = fields["phase"]
        if "error" in fields:     # error_i18n — 웹 update.js tMsg(ui_text면 템플릿, 평문·None이면 None)
            err = fields["error"]
            fields["error_i18n"] = dict(err.i18n) if isinstance(err, UiText) else None
            if isinstance(err, UiText):
                fields["error"] = str.__str__(err)
            if "error_code" not in fields:
                fields["error_code"] = "unknown" if err else None
        if "error_code" in fields:   # error_text — 웹 업데이트 탭이 그리는 쉬운 사유(스펙 2026-10-13 control-panel-ui §4-8)
            code = fields["error_code"]
            fields.update(ui_value("error_text", failure_text(code)) if code
                          else {"error_text": None, "error_text_i18n": None})
        self.status.update(fields)
        self.bus.publish("update_status", dict(self.status))

    @staticmethod
    def _first_token(text: str):
        """sha256 \uc0ac\uc774\ub4dc\uce74("<\ud574\uc2dc>  <\ud30c\uc77c\uba85>" \uaf34)\uc5d0\uc11c \uccab \ud1a0\ud070\uc744 \uc18c\ubb38\uc790\ub85c \u2014 BOM \uc81c\uac70, \ube44\uba74 None."""
        t = (text or "").lstrip("\ufeff").split()
        return t[0].lower() if t else None

    @staticmethod
    def _fetch_text(url: str, timeout: float = 15.0) -> str:
        """\uc0ac\uc774\ub4dc\uce74 \ud14d\uc2a4\ud2b8\ub97c \ubc1b\ub294\ub2e4(\ucd5c\ub300 4KiB, \ube14\ub85c\ud0b9 \u2014 \uc7a1 \uc2a4\ub808\ub4dc\uc5d0\uc11c\ub9cc). \uc2e4\ud328\ub294 \uc608\uc678 \uadf8\ub300\ub85c."""
        req = urllib.request.Request(url, headers={"User-Agent": "OpenMascotAI"})
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return resp.read(4096).decode("utf-8", errors="replace")   # 사이드카는 한 줄 — 상한을 둔다

    @staticmethod
    def _extract(zip_path: str, stage_dir: str):
        """zip을 stage_dir에 푼다(기존 stage는 비운다). 경로 탈출('..'·절대경로·드라이브·realpath 밖)은 RuntimeError."""
        shutil.rmtree(stage_dir, ignore_errors=True)
        os.makedirs(stage_dir, exist_ok=True)
        root = os.path.abspath(stage_dir) + os.sep
        with zipfile.ZipFile(zip_path) as zf:
            for member in zf.infolist():
                name = member.filename.replace("\\", "/")
                if not mf.is_safe_rel(name):
                    raise RuntimeError(ui_text("안전하지 않은 zip 경로: {0}", name))
                dst = os.path.abspath(os.path.join(stage_dir, *name.split("/")))
                if not dst.startswith(root):
                    raise RuntimeError(ui_text("zip 경로 탈출: {0}", name))
                if name.endswith("/"):
                    os.makedirs(dst, exist_ok=True)
                    continue
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with zf.open(member) as src, open(dst, "wb") as out:
                    shutil.copyfileobj(src, out)
