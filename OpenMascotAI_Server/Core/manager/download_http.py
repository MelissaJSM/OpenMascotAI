# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_http.py
# 다운로드 HTTP 헬퍼 — httpx 스트리밍 GET(requests 유사 래퍼, Range 이어받기 헤더·상태 코드, file:// 지원)·
# huggingface_hub 지연 import 래퍼·응답 닫기·실패 분류(웹 문구 코드·재시도 여부)·남은 디스크 공간.
# download_jobs.py가 이 이름들을 자기 모듈 전역으로 다시 바인딩해 잡 클래스가 워커 스레드에서 동기로 쓴다.
# 테스트는 이 모듈의 전역 이름(HfApi/hf_hub_url/http_get_stream)을 monkeypatch하므로 이름을 바꾸지 않는다.
# 실패 코드(ERROR_CODES)는 웹 library.js DOWNLOAD_ERROR_TEXT와 같은 이름이다(보고서 D17·U12).
# EN: HTTP helpers for downloads — a streaming GET wrapper over httpx that mimics the requests
#     interface (Range header for resume, status_code, plus file:// for local feeds), lazy huggingface_hub
#     wrappers, a quiet close(), failure classification into web-facing codes / retryability, and free-space lookup.
#     Re-exported into download_jobs.py and called synchronously by the job classes; tests monkeypatch these names.
# ──────────────────────────────────────────────────────────────────────────────
import errno
import logging
import os
import shutil
import zipfile

import httpx

logger = logging.getLogger("system.manager.download_http")

REQUEST_TIMEOUT = httpx.Timeout(30.0, connect=10.0)   # Ui/utils.REQUEST_TIMEOUT과 동일 취지
# huggingface_hub은 내부적으로 requests를 쓰므로 (connect, read) 튜플을 그대로 넘긴다.
HF_API_TIMEOUT = (10, 30)

# 다운로드 실패 코드 — 상태 dict의 error_code. 앞 넷은 웹 library.js DOWNLOAD_ERROR_TEXT가 문구를 갖고,
# 나머지는 서버가 보내는 사람 말 상태 줄(status_text)을 그대로 쓴다. 이름을 바꾸면 웹도 함께 바꾼다.
ERROR_CODES = ("network", "timeout", "disk_full", "permission", "not_found", "verify_failed", "unknown")
# 받을 파일에 닿지 못한 HTTP 상태 — 비공개·이동·삭제(허깅페이스는 없는 리포에 401을 준다).
_NOT_FOUND_STATUSES = (401, 403, 404, 410)
# huggingface_hub의 "리포·파일 없음" 예외 이름 — 그 패키지를 import하지 않고 이름으로 가른다(기동 속도).
_NOT_FOUND_EXC_NAMES = frozenset({"RepositoryNotFoundError", "RevisionNotFoundError", "EntryNotFoundError",
                                  "RemoteEntryNotFoundError", "GatedRepoError"})
# Windows 디스크 꽉 참 오류 번호 — ERROR_HANDLE_DISK_FULL(39)·ERROR_DISK_FULL(112).
_WIN_DISK_FULL = (39, 112)


class DownloadError(Exception):
    """사람 말 오류 코드(code, ERROR_CODES)를 든 다운로드 실패 — 잡이 상태 dict의 error_code·status_text로 옮긴다.

    detail: 원문 설명 — 로그와 잡의 tech(웹 '▸ 자세히')에 실린다. 우리 문장은 ui_text로 만들어 tech_i18n으로 번역되게
    한다(download_jobs.failure_tech). status: 상태 줄에 쓸 ui_fields("status_text", …) dict — 없으면 잡이 코드별 기본
    문구를 쓴다(공간 부족처럼 숫자를 넣어 알릴 때만 준다).
    """

    def __init__(self, code: str, detail: str = "", status: dict | None = None):
        """code는 ERROR_CODES 중 하나, detail은 원문 설명(ui_text — 로그·tech), status는 선택 상태 줄 dict."""
        super().__init__(detail or code)
        self.code = code
        self.detail = detail
        self.status = status


class IncompleteDownload(DownloadError):
    """응답 본문이 기대 크기보다 일찍 끝났다 — 연결 끊김과 같게 보고(network), 이어받기로 다시 시도한다."""

    def __init__(self, detail: str = ""):
        """detail은 원문 설명(받은 크기·기대 크기 — ui_text, 로그·tech)."""
        super().__init__("network", detail)


def _http_status(exc: BaseException):
    """HTTP 상태가 붙은 예외(httpx.HTTPStatusError·huggingface_hub HfHubHTTPError)면 그 상태 코드, 아니면 None."""
    code = getattr(getattr(exc, "response", None), "status_code", None)
    return code if isinstance(code, int) else None


def error_code_of(exc: BaseException) -> str:
    """다운로드 예외 → 웹 문구 코드(ERROR_CODES).

    순서가 계약이다: 우리 예외(코드 그대로) → 깨진 zip(검증 실패) → 리포·파일 없음 → HTTP 상태(401·403·404·410은
    not_found, 나머지는 unknown) → 시간 초과 → 연결 문제 → 디스크 공간·권한(OSError의 errno·winerror) → unknown.
    시간 초과·연결 오류는 OSError의 하위라 디스크 판정보다 먼저 본다.
    """
    if isinstance(exc, DownloadError):
        return exc.code
    if isinstance(exc, zipfile.BadZipFile):
        return "verify_failed"
    if any(cls.__name__ in _NOT_FOUND_EXC_NAMES for cls in type(exc).__mro__):
        return "not_found"
    status = _http_status(exc) if isinstance(exc, httpx.HTTPError) else None
    if status is not None:
        return "not_found" if status in _NOT_FOUND_STATUSES else "unknown"
    if isinstance(exc, (httpx.TimeoutException, TimeoutError)):
        return "timeout"
    if isinstance(exc, (httpx.TransportError, ConnectionError)):
        return "network"
    if isinstance(exc, OSError):
        if exc.errno == errno.ENOSPC or getattr(exc, "winerror", None) in _WIN_DISK_FULL:
            return "disk_full"
        if isinstance(exc, PermissionError) or exc.errno in (errno.EACCES, errno.EPERM):
            return "permission"
    return "unknown"


def is_retryable(exc: BaseException) -> bool:
    """잠깐 기다렸다 다시 시도할 만한 실패인가 — 연결 실패·읽기/연결 시간 초과·연결 끊김(본문이 덜 옴 포함)만.

    HTTP 상태 오류(404 등)·디스크·권한·검증 실패는 다시 해도 같은 결과라 바로 보고한다.
    """
    if isinstance(exc, IncompleteDownload):
        return True
    if isinstance(exc, DownloadError):
        return False
    if isinstance(exc, httpx.HTTPError) and _http_status(exc) is not None:
        return False
    return isinstance(exc, (httpx.TimeoutException, httpx.NetworkError, httpx.RemoteProtocolError,
                            ConnectionError, TimeoutError))


def free_bytes(path: str):
    """path가 놓일 드라이브의 남은 바이트 — 아직 없는 폴더면 가장 가까운 상위 폴더로 잰다. 못 재면 None(검사 생략)."""
    p = os.path.abspath(path)
    while not os.path.isdir(p):
        parent = os.path.dirname(p)
        if parent == p:
            return None
        p = parent
    try:
        return shutil.disk_usage(p).free
    except OSError:
        return None


_BYTE_UNITS = ("B", "KB", "MB", "GB", "TB", "PB")


def human_bytes(n) -> str:
    """바이트 수를 "12.34 MB" 형식으로 — 웹 library.js humanBytes와 같은 단위·자릿수. None이면 "-"."""
    if n is None:
        return "-"
    size, i = float(n), 0
    while size >= 1024 and i < len(_BYTE_UNITS) - 1:
        size /= 1024
        i += 1
    return f"{size:.2f} {_BYTE_UNITS[i]}"


# huggingface_hub은 import에 ~80ms가 들어 관리 UI 기동을 늦춘다. 첫 사용 시점이
# 다운로드 잡 실행(사용자 조작 이후)이므로 지연 import 래퍼로 감싼다.
# 이름·호출 형태는 원본과 동일하게 유지한다 — 테스트가 이 모듈 전역
# (HfApi/hf_hub_url)을 monkeypatch하므로 이름을 없애면 패치가 깨진다.
def HfApi():
    """huggingface_hub.HfApi 인스턴스 생성 (지연 import)."""
    from huggingface_hub import HfApi as _HfApi
    return _HfApi()


def hf_hub_url(repo_id: str, filename: str) -> str:
    """huggingface_hub.hf_hub_url 위임 (지연 import)."""
    from huggingface_hub import hf_hub_url as _hf_hub_url
    return _hf_hub_url(repo_id=repo_id, filename=filename)


def http_get_stream(url: str, headers: dict | None = None):
    """스트리밍 GET — 테스트에서 monkeypatch하는 단일 지점.

    httpx 응답을 requests 유사 인터페이스(iter_content/raise_for_status)로 감싸고 status_code·headers를 보인다.
    headers: 이어받기용 {"Range": "bytes=N-"} 등 — 줄 때만 요청에 싣는다(없으면 예전과 같은 요청).
    file://는 Range를 모르므로 headers를 무시하고 전체를 200으로 준다(받는 쪽이 처음부터 쓴다).
    """
    if url.lower().startswith("file://"):
        # 개발/E2E 피드(OPENMASCOTAI_UPDATE_FEED=file://…)의 로컬 자산 — httpx는 file 스킴을 지원하지 않는다.
        import urllib.request
        resp = urllib.request.urlopen(url)          # 없는 파일이면 URLError → 호출자가 예외로 받는다
        size = None
        try:
            size = int(resp.headers.get("Content-Length") or 0) or None
        except (TypeError, ValueError):
            size = None
        if size is None:
            from urllib.parse import urlparse
            size = os.path.getsize(urllib.request.url2pathname(urlparse(url).path))

        class _FileWrap:
            """file:// 응답의 requests 유사 래퍼 — 로컬 파일이라 상태 코드 검사는 항상 통과한다(늘 200)."""
            headers = {"Content-Length": str(size or 0)}
            status_code = 200

            # 로컬 파일에는 HTTP 상태가 없다 — 열기 실패는 urlopen 시점에 이미 예외로 났다.
            def raise_for_status(self):
                pass

            def iter_content(self, chunk_size):
                """chunk_size 바이트씩 읽어 내는 제너레이터 — EOF에서 끝난다."""
                while True:
                    chunk = resp.read(chunk_size)
                    if not chunk:
                        return
                    yield chunk

            def close(self):
                """열어 둔 로컬 파일 핸들을 닫는다."""
                resp.close()

        return _FileWrap()

    client = httpx.Client(timeout=REQUEST_TIMEOUT, follow_redirects=True)
    try:
        request = (client.build_request("GET", url, headers=headers) if headers
                   else client.build_request("GET", url))
        resp = client.send(request, stream=True)
    except BaseException:
        # 연결 실패 시 _Wrap을 못 받으므로 호출자가 닫을 방법이 없다 — 여기서 닫는다.
        client.close()
        raise

    class _Wrap:
        """httpx 스트리밍 응답의 requests 유사 래퍼. close()가 Client까지 닫으므로 호출자는 반드시 닫아야 한다."""
        headers = resp.headers
        # 이어받기 판정(206·416)에 쓴다 — 상태 코드가 없는 대역(테스트)은 200으로 본다.
        status_code = getattr(resp, "status_code", 200)

        def raise_for_status(self):
            """4xx/5xx면 httpx.HTTPStatusError를 던진다."""
            resp.raise_for_status()

        def iter_content(self, chunk_size):
            """본문을 chunk_size 바이트 단위로 스트리밍한다."""
            return resp.iter_bytes(chunk_size)

        def close(self):
            """응답과 이 호출 전용 Client를 함께 닫는다 — 둘 다 멱등."""
            resp.close()
            client.close()

    return _Wrap()


def close_quietly(response) -> None:
    """응답에 close가 있으면 닫는다 — httpx는 호출마다 새 Client를 만들므로
    명시적으로 닫지 않으면 연결이 반환되지 않는다.

    close가 없는 응답(테스트 더블 등)은 그냥 넘어가고, 닫기 실패는 삼킨다 —
    finally에서 부르므로 여기서 예외가 나면 원래 예외(취소 포함)를 가린다.
    httpx의 close는 멱등이라 중복 호출도 안전하다.
    """
    close_fn = getattr(response, "close", None)
    if close_fn is None:
        return
    try:
        close_fn()
    except Exception:
        logger.debug("[다운로드] 응답 close 실패 — 무시", exc_info=True)
