# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_http.py
# 다운로드 HTTP 헬퍼 — httpx 스트리밍 GET(requests 유사 래퍼, file:// 지원)·huggingface_hub 지연 import 래퍼·응답 닫기.
# download_jobs.py가 이 이름들을 자기 모듈 전역으로 다시 바인딩해 잡 클래스가 워커 스레드에서 동기로 쓴다.
# 테스트는 이 모듈의 전역 이름(HfApi/hf_hub_url/http_get_stream)을 monkeypatch하므로 이름을 바꾸지 않는다.
# EN: HTTP helpers for downloads — a streaming GET wrapper over httpx that mimics the requests
#     interface (plus file:// for local feeds), lazy huggingface_hub wrappers, and a quiet close().
#     Re-exported into download_jobs.py and called synchronously by the job classes; tests monkeypatch these names.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os

import httpx

logger = logging.getLogger("system.manager.download_http")

REQUEST_TIMEOUT = httpx.Timeout(30.0, connect=10.0)   # Ui/utils.REQUEST_TIMEOUT과 동일 취지
# huggingface_hub은 내부적으로 requests를 쓰므로 (connect, read) 튜플을 그대로 넘긴다.
HF_API_TIMEOUT = (10, 30)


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


def http_get_stream(url: str):
    """스트리밍 GET — 테스트에서 monkeypatch하는 단일 지점.

    httpx 응답을 requests 유사 인터페이스(iter_content/raise_for_status)로 감싼다.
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
            """file:// 응답의 requests 유사 래퍼 — 로컬 파일이라 상태 코드 검사는 항상 통과한다."""
            headers = {"Content-Length": str(size or 0)}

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
        resp = client.send(client.build_request("GET", url), stream=True)
    except BaseException:
        # 연결 실패 시 _Wrap을 못 받으므로 호출자가 닫을 방법이 없다 — 여기서 닫는다.
        client.close()
        raise

    class _Wrap:
        """httpx 스트리밍 응답의 requests 유사 래퍼. close()가 Client까지 닫으므로 호출자는 반드시 닫아야 한다."""
        headers = resp.headers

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
