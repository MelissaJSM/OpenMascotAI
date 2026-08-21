# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_jobs.py
# 다운로드 잡 클래스 + HTTP 헬퍼 (Core/manager/downloads.py에서 분리).
# 잡은 워커 스레드에서 동기로 돌고, 진행 상황은 이벤트 버스로만 보고한다.
# 위젯 호출(lbl_status.setText 등)은 report(status_text=...)로, QTimer 속도 계산은
# progress()의 시간 스로틀로 치환했을 뿐 다운로드 규율(크기 일치 스킵, .part→replace,
# 손상본 삭제, tmp 원자 해제, BadZipFile 삭제, 취소 시 잔여 정리)은 원본 그대로다.
#
# download_progress 이벤트 payload (모든 잡이 같은 키 집합을 발행한다):
#   key, running, done, error, pct, received, total, speed_bps, eta_s,
#   status_text, disabled
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import shutil
import threading
import time
import zipfile

import httpx

import Core.runtime.server_config as server_config
from Core.LlamaCpp import binaries

logger = logging.getLogger("system.manager.download_jobs")

REQUEST_TIMEOUT = httpx.Timeout(30.0, connect=10.0)   # Ui/utils.REQUEST_TIMEOUT과 동일 취지
# huggingface_hub은 내부적으로 requests를 쓰므로 (connect, read) 튜플을 그대로 넘긴다.
HF_API_TIMEOUT = (10, 30)
REPORT_INTERVAL = 0.5                                  # 진행 보고 최소 간격 (초)
CHUNK_SIZE = 32768                                     # 32KB — 원본과 동일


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
            headers = {"Content-Length": str(size or 0)}

            def raise_for_status(self):
                pass

            def iter_content(self, chunk_size):
                while True:
                    chunk = resp.read(chunk_size)
                    if not chunk:
                        return
                    yield chunk

            def close(self):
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
        headers = resp.headers

        def raise_for_status(self):
            resp.raise_for_status()

        def iter_content(self, chunk_size):
            return resp.iter_bytes(chunk_size)

        def close(self):
            resp.close()
            client.close()

    return _Wrap()


def _close_quietly(response) -> None:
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


# ──────────────────────────────────────────────────────────────────────────────
# 공통 잡 골격
# ──────────────────────────────────────────────────────────────────────────────
class BaseJob:
    def __init__(self, bus, key: str):
        self.bus = bus
        self.key = key
        self._cancel = threading.Event()
        self._start_lock = threading.Lock()   # 기동 핸드셰이크(check-and-set) 직렬화
        self.running = False
        self.disabled = False          # 이 OS에서 받을 수 없는 항목 (원본의 버튼 비활성)
        self.last: dict = {"key": key, "running": False, "done": False, "error": None,
                           "pct": 0, "received": 0, "total": 0, "speed_bps": None,
                           "eta_s": None, "status_text": "상태: 대기", "disabled": False}
        # 속도 계산용 — _last_t가 None이면 아직 기준 시각을 안 잡은 상태
        self._last_t = None
        self._last_bytes = 0

    def cancel(self):
        self._cancel.set()

    def cancelled(self) -> bool:
        return self._cancel.is_set()

    def report(self, **fields):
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
        들어온 cancel()이 곧바로 지워져 유실된다.
        """
        with self._start_lock:
            if self.running or self.disabled:
                return
            self._cancel.clear()
            self.running = True

        self._last_t = None
        self._last_bytes = 0
        self.report(running=True, done=False, error=None, pct=0,
                    received=0, total=0, speed_bps=None, eta_s=None)
        try:
            self._run()
        except InterruptedError:
            self._on_cancelled()
        except Exception as e:
            logger.exception(f"[다운로드] '{self.key}' 실패")
            self._on_error(e)
            self.report(error=type(e).__name__, status_text=f"상태: 에러 ({type(e).__name__})")
        finally:
            self.running = False
            self.report(running=False)

    def _run(self):  # 서브클래스 구현
        raise NotImplementedError

    def _on_error(self, exc: BaseException):
        """실패 시 잔여 정리 훅 (보고 직전 호출)."""

    def _on_cancelled(self):  # 서브클래스에서 잔여 정리 후 보고
        self.report(status_text="상태: 취소됨", pct=0, received=0,
                    speed_bps=None, eta_s=None)


# ──────────────────────────────────────────────────────────────────────────────
# 허깅페이스 리포 다운로드 (Ui/download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class HfRepoJob(BaseJob):
    """허깅페이스 리포 전체 다운로드."""

    def __init__(self, bus, key: str, repo_id: str, save_dir: str):
        super().__init__(bus, key)
        self.repo_id = repo_id
        # 저장 경로 규칙: Ui/download_task.py 줄 27~38 그대로
        # - Emotion/Router: 서버 로드 경로 상수를 그대로 저장 경로로 사용해 정합 보장
        # - LLM 계열: <save_dir>/LLM/<key>
        if "Emotion" in key:
            self.save_dir = server_config.EMOTION.LOCATION_EMOTION
        elif "Router" in key:
            self.save_dir = server_config.FILTER.LOCATION_ROUTER
        elif "Gemma" in key or "Phi4" in key:
            self.save_dir = os.path.join(save_dir, "LLM", key)
        else:
            self.save_dir = os.path.join(save_dir, key)

    def _run(self):
        if not self.repo_id:
            self.report(status_text="상태: 미업로드 (아직 다운로드할 수 없습니다)")
            return
        self.report(status_text="상태: 파일 목록 조회 중...")

        # 1. 파일 목록 및 전체 크기 조회
        api = HfApi()
        model_info = api.model_info(repo_id=self.repo_id, files_metadata=True,
                                    timeout=HF_API_TIMEOUT)
        siblings = model_info.siblings

        total = sum((f.size if f.size is not None else 0) for f in siblings)
        received = 0

        os.makedirs(self.save_dir, exist_ok=True)

        # 2. 각 파일 순차 다운로드
        for i, file_info in enumerate(siblings):
            if self.cancelled():
                raise InterruptedError("사용자에 의해 취소됨")

            filename = file_info.rfilename
            self.report(total=total,
                        status_text=f"상태: [{i + 1}/{len(siblings)}] "
                                    f"{os.path.basename(filename)}")

            file_url = hf_hub_url(repo_id=self.repo_id, filename=filename)
            local_path = os.path.join(self.save_dir, filename)
            os.makedirs(os.path.dirname(local_path), exist_ok=True)

            # 이미 다운로드된 파일 스킵 (크기 비교로 무결성 검증 역할)
            if os.path.exists(local_path) and file_info.size is not None:
                if os.path.getsize(local_path) == file_info.size:
                    received += file_info.size
                    self.progress(received, total)
                    continue

            # HTTP 스트리밍 다운로드 진행.
            # 취소·예외 경로에서도 반드시 닫히도록 try/finally로 감싼다.
            response = http_get_stream(file_url)
            try:
                response.raise_for_status()

                with open(local_path, "wb") as f:
                    for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                        if self.cancelled():
                            raise InterruptedError("사용자에 의해 취소됨")
                        if chunk:
                            f.write(chunk)
                            received += len(chunk)
                            self.progress(received, total)
            finally:
                _close_quietly(response)

        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, status_text="상태: 다운로드 완료!")

    def _on_cancelled(self):
        # 취소 시 폴더 삭제 (Ui/download_task.py 줄 158~176)
        try:
            if os.path.exists(self.save_dir):
                shutil.rmtree(self.save_dir)
            self.report(status_text="상태: 취소됨 및 잔여 파일 삭제 완료",
                        pct=0, received=0, speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(status_text=f"상태: 취소됨 (삭제 실패: {e})",
                        pct=0, received=0, speed_bps=None, eta_s=None)


# ──────────────────────────────────────────────────────────────────────────────
# 허깅페이스 리포 지정 파일 다운로드 (kind="hf_files" — 현재 Asr/Asr17)
# ──────────────────────────────────────────────────────────────────────────────
class HfFilesJob(BaseJob):
    """허깅페이스 리포에서 지정 파일 목록(files)만 다운로드.

    진행률·취소·크기 일치 스킵 규율은 HfRepoJob과 같되, 리포 전체(siblings)가
    아니라 생성 시 받은 files만 받고 save_dir도 호출자 지정 경로를 그대로 쓴다.
    .part→replace로 받으므로 "모든 파일 존재 = 설치 완료"(installed) 판정이 성립한다.
    """

    def __init__(self, bus, key: str, repo_id: str, save_dir: str, files: tuple):
        super().__init__(bus, key)
        self.repo_id = repo_id
        self.save_dir = save_dir
        self.files = tuple(files)

    def installed(self) -> bool:
        """files 전부가 save_dir에 있으면 설치 완료 (.part→replace 덕에 존재=완성본)."""
        return all(os.path.isfile(os.path.join(self.save_dir, f))
                   for f in self.files)

    def _run(self):
        if self.installed():
            self.report(done=True, pct=100, status_text="상태: 이미 설치됨")
            return
        self.report(status_text="상태: 파일 목록 조회 중...")

        # 파일 크기 조회 — 전체 진행률(total) 계산과 완료 파일 스킵 판정에 쓴다
        api = HfApi()
        model_info = api.model_info(repo_id=self.repo_id, files_metadata=True,
                                    timeout=HF_API_TIMEOUT)
        by_name = {f.rfilename: f for f in model_info.siblings}
        missing = [name for name in self.files if name not in by_name]
        if missing:
            # 조용히 건너뛰면 "완료!"가 거짓말이 된다 — 에러로 보고한다
            raise RuntimeError(f"리포에 없는 파일: {', '.join(missing)}")
        targets = [by_name[name] for name in self.files]

        total = sum((f.size if f.size is not None else 0) for f in targets)
        received = 0
        os.makedirs(self.save_dir, exist_ok=True)

        for i, file_info in enumerate(targets):
            if self.cancelled():
                raise InterruptedError("사용자에 의해 취소됨")

            filename = file_info.rfilename
            self.report(total=total,
                        status_text=f"상태: [{i + 1}/{len(targets)}] {filename}")
            local_path = os.path.join(self.save_dir, filename)

            # 이미 다운로드된 파일 스킵 (크기 비교로 무결성 검증 역할)
            if os.path.exists(local_path) and file_info.size is not None:
                if os.path.getsize(local_path) == file_info.size:
                    received += file_info.size
                    self.progress(received, total)
                    continue

            file_url = hf_hub_url(repo_id=self.repo_id, filename=filename)
            part_path = local_path + ".part"
            response = http_get_stream(file_url)
            try:
                response.raise_for_status()
                with open(part_path, "wb") as f:
                    for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                        if self.cancelled():
                            raise InterruptedError("사용자에 의해 취소됨")
                        if chunk:
                            f.write(chunk)
                            received += len(chunk)
                            self.progress(received, total)
                os.replace(part_path, local_path)
            finally:
                _close_quietly(response)

        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, status_text="상태: 다운로드 완료!")

    def _on_cancelled(self):
        # 잔여 .part만 지운다 — 완성 파일은 재실행 시 크기 비교로 스킵된다
        try:
            for name in self.files:
                part = os.path.join(self.save_dir, name) + ".part"
                if os.path.exists(part):
                    os.remove(part)
            self.report(status_text="상태: 취소됨", pct=0, received=0,
                        speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(status_text=f"상태: 취소됨 (삭제 실패: {e})", pct=0, received=0,
                        speed_bps=None, eta_s=None)


# ──────────────────────────────────────────────────────────────────────────────
# 직접 URL 아카이브 다운로드 (Ui/archive_download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class ArchiveJob(BaseJob):
    """직접 URL 아카이브 다운로드 + 선택적 해제."""

    def __init__(self, bus, key: str, save_dir: str, extract_dir: str = "",
                 url: str = "", url_provider=None, on_complete=None, already_installed=None,
                 installed_text: str = "상태: 이미 설치됨"):
        super().__init__(bus, key)
        if not url and url_provider is None:
            raise ValueError("url 또는 url_provider 중 하나는 필요합니다")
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
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1] if url else ""
        self.archive_path = os.path.join(save_dir, self.filename) if self.filename else ""
        self._part_path = ""

    def _run(self):
        if self.url_provider is not None:
            self.report(status_text="상태: 최신 버전 확인 중...")
            try:
                self.url = self.url_provider()
                if not isinstance(self.url, str) or not self.url:
                    raise RuntimeError("최신 릴리즈 URL을 얻지 못했습니다")
            except Exception as e:
                logger.warning(f"[다운로드] 최신 버전 확인 실패: {type(e).__name__}: {e}")
                # RuntimeError는 우리 코드의 진단 메시지(자산 없음 등) — 그대로 노출.
                # 그 외(네트워크 계열)는 일반 안내로 뭉뚱그린다.
                reason = (str(e) or type(e).__name__) if isinstance(e, RuntimeError) \
                    else "네트워크를 확인하세요"
                self.report(status_text=f"상태: 최신 버전 확인 실패 — {reason}")
                return
            self.filename = self.url.rsplit("/", 1)[-1]
            self.archive_path = os.path.join(self.save_dir, self.filename)

        if self.already_installed is not None and self.already_installed():
            self.report(done=True, pct=100, status_text=self.installed_text)
            return

        self._download()

    # ──────────────────────────────────────────────────────────────
    # 내부 구현
    # ──────────────────────────────────────────────────────────────
    def _download(self):
        self.report(status_text="상태: 연결 중...")

        self._part_path = self.archive_path + ".part"

        # 본문 수신 구간만 try/finally로 감싸 정상·예외·취소 전 경로에서 연결을 닫는다.
        # 아카이브는 대용량이라 여기서 새는 연결이 가장 비싸다.
        response = http_get_stream(self.url)
        try:
            already_downloaded, total = self._receive(response)
        finally:
            _close_quietly(response)

        if already_downloaded and not self.extract_dir:
            self.report(done=True, pct=100, received=total, total=total,
                        speed_bps=None, eta_s=None, status_text="상태: 이미 다운로드됨")
            self._notify_complete()
            return

        if self.extract_dir:
            self._extract_and_cleanup()

        self.report(done=True, pct=100, speed_bps=None, eta_s=None,
                    status_text="상태: 다운로드 완료!")
        self._notify_complete()

    def _receive(self, response) -> tuple[bool, int]:
        """응답 본문을 .part로 받아 아카이브 이름으로 바꾼다.

        이미 완전한 아카이브(크기 일치 + 열림)가 있으면 수신을 생략하고 True를 돌려준다.
        해제형(extract_dir 지정)은 이전 실행에서 해제만 실패했을 수 있으므로
        호출자가 여기서 끝내지 않고 해제 단계로 이어간다.
        """
        response.raise_for_status()
        total = int(response.headers.get("Content-Length", 0))

        already_downloaded = (
            os.path.isfile(self.archive_path) and total > 0
            and os.path.getsize(self.archive_path) == total
        )
        if already_downloaded and not binaries.archive_readable(self.archive_path):
            # 크기만 같은 손상본(디스크 오류 등) — 지우고 새로 받는다
            os.remove(self.archive_path)
            already_downloaded = False

        if already_downloaded:
            self.report(pct=100, received=total, total=total,
                        speed_bps=None, eta_s=None)
            return True, total

        os.makedirs(self.save_dir, exist_ok=True)
        received = 0
        self.report(total=total, status_text="상태: 다운로드 중...")

        with open(self._part_path, "wb") as f:
            for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                if self.cancelled():
                    raise InterruptedError("사용자에 의해 취소됨")
                if chunk:
                    f.write(chunk)
                    received += len(chunk)
                    self.progress(received, total)

        os.replace(self._part_path, self.archive_path)
        return False, total

    def _on_error(self, exc: BaseException):
        # 깨진 zip은 재시도가 항상 전진하도록 여기서 지운다 — 안 지우면 크기가
        # 그대로 일치해 다음 run()도 재다운로드 없이 같은 BadZipFile을 반복한다.
        if isinstance(exc, zipfile.BadZipFile) and self.archive_path \
                and os.path.exists(self.archive_path):
            os.remove(self.archive_path)

    def _on_cancelled(self):
        # .part/아카이브 삭제 (Ui/archive_download_task.py 줄 198~208)
        try:
            for path in (self._part_path, self.archive_path):
                if path and os.path.exists(path):
                    os.remove(path)
            self.report(status_text="상태: 취소됨", pct=0, received=0,
                        speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(status_text=f"상태: 취소됨 (삭제 실패: {e})", pct=0, received=0,
                        speed_bps=None, eta_s=None)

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

        해제 도중 실패하면 tmp만 남고 기존 extract_dir은 건드리지 않는다 —
        리포 추적 파일이 있는 폴더(GptSoVits)도 해제 성공 전엔 보존된다.
        (zipfile.extract는 절대경로/..(상위 이동) 성분을 자체 정규화한다.)
        """
        tmp_dir = self.extract_dir + ".tmp"
        if os.path.isdir(tmp_dir):
            shutil.rmtree(tmp_dir)

        os.makedirs(tmp_dir, exist_ok=True)
        with zipfile.ZipFile(self.archive_path) as zf:
            members = zf.infolist()
            for i, member in enumerate(members):
                zf.extract(member, tmp_dir)
                if i % 20 == 0:
                    self.report(status_text=f"상태: 해제 중... ({i + 1}/{len(members)})")

        if os.path.isdir(self.extract_dir):
            shutil.rmtree(self.extract_dir)
        os.rename(tmp_dir, self.extract_dir)
        os.remove(self.archive_path)
