# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_jobs.py
# 다운로드 잡 클래스 + HTTP 헬퍼 (Core/manager/downloads.py에서 분리, HTTP 헬퍼는 download_http.py).
# 잡은 워커 스레드에서 동기로 돌고, 진행 상황은 이벤트 버스로만 보고한다.
# 위젯 호출(lbl_status.setText 등)은 report(status_text=...)로, QTimer 속도 계산은
# progress()의 시간 스로틀로 치환했을 뿐 다운로드 규율(크기 일치 스킵, .part→replace,
# 손상본 삭제, tmp 원자 해제, BadZipFile 삭제, 취소 시 잔여 정리)은 원본 그대로다.
# 진입점: downloads.py의 DownloadManager가 항목별 잡을 만들어 run()을 워커 스레드에서 돌리고,
# update/service.py(서버 자체 업데이트)가 ArchiveJob을 직접 끼워 넣는다.
# EN: Download job classes (HF repo / HF file list / direct-URL archive / llama.cpp CUDA pair).
#     Each job runs synchronously on a worker thread and reports progress only through the event bus
#     ("download_progress"). Created by downloads.DownloadManager; ArchiveJob is reused by update/service.py.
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

import Core.runtime.server_config as server_config
from Core.LlamaCpp import binaries
from Core.runtime import fs_retry
from Core.runtime.ui_text import exc_text, ui_fields, ui_str, ui_text
# HTTP 헬퍼는 download_http.py에 있지만 여기 모듈 전역으로 다시 바인딩한다 — 잡 클래스가
# bare 이름으로 호출하고, 테스트가 이 모듈의 이름(jobs.http_get_stream 등)을 monkeypatch한다.
from Core.manager.download_http import (
    HF_API_TIMEOUT, HfApi, hf_hub_url, http_get_stream, close_quietly,
)

logger = logging.getLogger("system.manager.download_jobs")

REPORT_INTERVAL = 0.5                                  # 진행 보고 최소 간격 (초)
CHUNK_SIZE = 32768                                     # 32KB — 원본과 동일
NOT_UPLOADED_TEXT = ui_str("상태: 미업로드 (아직 다운로드할 수 없습니다)")   # 리포 ID 미채움 항목 공통 안내


# ──────────────────────────────────────────────────────────────────────────────
# 공통 잡 골격
# ──────────────────────────────────────────────────────────────────────────────
class BaseJob:
    """모든 다운로드 잡의 공통 골격 — 취소 플래그·진행 보고 스로틀·기동 핸드셰이크·예외 격리.

    서브클래스는 _run()만 구현하고, 필요하면 _on_error/_on_cancelled로 잔여 정리를 얹는다.
    스레드: run()은 워커 스레드에서, cancel()은 아무 스레드(루프 포함)에서 불러도 된다.
    """

    def __init__(self, bus, key: str):
        """이벤트 버스와 항목 키(download_progress payload의 key)를 받아 초기 상태(last)를 만든다."""
        self.bus = bus
        self.key = key
        self._cancel = threading.Event()
        self._start_lock = threading.Lock()   # 기동 핸드셰이크(check-and-set) 직렬화
        self.running = False
        self.disabled = False          # 이 OS에서 받을 수 없는 항목 (원본의 버튼 비활성)
        self.last: dict = {"key": key, "running": False, "done": False, "error": None,
                           "pct": 0, "received": 0, "total": 0, "speed_bps": None,
                           "eta_s": None, **ui_fields("status_text", "상태: 대기"), "disabled": False}
        # 속도 계산용 — _last_t가 None이면 아직 기준 시각을 안 잡은 상태
        self._last_t = None
        self._last_bytes = 0

    def cancel(self):
        """취소를 요청한다 — 잡 스레드가 다음 청크/파일 경계에서 InterruptedError로 빠져나온다."""
        self._cancel.set()

    def cancelled(self) -> bool:
        """취소가 요청됐으면 True (잡 루프가 청크마다 확인)."""
        return self._cancel.is_set()

    def report(self, **fields):
        """진행 상태(last)를 fields로 갱신하고 download_progress 이벤트로 전체 스냅샷을 발행한다."""
        # status_text는 **ui_fields("status_text", …)로 status_text_i18n과 함께 준다 — 병합 상태에 옛 템플릿이 남지 않게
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
            self.report(error=type(e).__name__, **ui_fields("status_text", "상태: 에러 ({0})", type(e).__name__))
        finally:
            self.running = False
            self.report(running=False)

    def _run(self):  # 서브클래스 구현
        """실제 다운로드 본문 — 서브클래스가 구현한다. 취소는 InterruptedError로 알린다."""
        raise NotImplementedError

    def _on_error(self, exc: BaseException):
        """실패 시 잔여 정리 훅 (보고 직전 호출)."""

    def _on_cancelled(self):  # 서브클래스에서 잔여 정리 후 보고
        """취소 완료 보고 훅 — 기본 구현은 "취소됨" 상태만 발행한다(잔여 정리는 서브클래스 몫)."""
        self.report(**ui_fields("status_text", "상태: 취소됨"), pct=0, received=0,
                    speed_bps=None, eta_s=None)


# ──────────────────────────────────────────────────────────────────────────────
# 허깅페이스 리포 다운로드 (Ui/download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class HfRepoJob(BaseJob):
    """허깅페이스 리포 전체 다운로드."""

    def __init__(self, bus, key: str, repo_id: str, save_dir: str):
        """repo_id(빈 문자열이면 미업로드 항목)와 저장 루트를 받아 키 종류별 저장 경로를 정한다."""
        super().__init__(bus, key)
        self.repo_id = repo_id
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
        """리포 파일 목록을 조회한 뒤 파일별로 순차 다운로드한다(크기 일치 파일은 건너뜀).

        전부 건너뛰었으면 "이미 설치됨", 하나라도 받았으면 "다운로드 완료!"로 보고한다.
        """
        if not self.repo_id:
            self.report(status_text=NOT_UPLOADED_TEXT, status_text_i18n=None)
            return
        self.report(**ui_fields("status_text", "상태: 파일 목록 조회 중..."))

        # 1. 파일 목록 및 전체 크기 조회
        api = HfApi()
        model_info = api.model_info(repo_id=self.repo_id, files_metadata=True,
                                    timeout=HF_API_TIMEOUT)
        siblings = model_info.siblings

        total = sum((f.size if f.size is not None else 0) for f in siblings)
        received = 0
        fetched = 0        # 실제로 네트워크에서 받은 파일 수 — 완료 문구 분기용

        os.makedirs(self.save_dir, exist_ok=True)

        # 2. 각 파일 순차 다운로드
        for i, file_info in enumerate(siblings):
            if self.cancelled():
                raise InterruptedError("사용자에 의해 취소됨")   # loc-ignore — 내부 신호(_on_cancelled가 보고)

            filename = file_info.rfilename
            self.report(total=total,
                        **ui_fields("status_text", "상태: [{0}/{1}] {2}",
                                    i + 1, len(siblings), os.path.basename(filename)))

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
            fetched += 1
            response = http_get_stream(file_url)
            try:
                response.raise_for_status()

                with open(local_path, "wb") as f:
                    for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                        if self.cancelled():
                            raise InterruptedError("사용자에 의해 취소됨")   # loc-ignore — 내부 신호(_on_cancelled가 보고)
                        if chunk:
                            f.write(chunk)
                            received += len(chunk)
                            self.progress(received, total)
            finally:
                close_quietly(response)

        # 전부 크기 일치로 건너뛰었으면 받은 게 없다 — "다운로드 완료!"라고 하면
        # 이미 있는 모델(감정분석)을 클릭할 때마다 새로 받은 것처럼 보인다.
        # 리포 파일 크기와 대조해 확인한 결과이므로 "이미 설치됨"으로 보고한다.
        status = (ui_fields("status_text", "상태: 다운로드 완료!") if fetched
                  else ui_fields("status_text", "상태: 이미 설치됨"))
        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, **status)

    def _on_cancelled(self):
        """취소 시 받던 폴더를 통째로 지운다(같은 폴더의 완성 LoRA .gguf만 남김)."""
        # 취소 시 폴더 삭제 (Ui/download_task.py 줄 158~176)
        # 같은 폴더에 놓이는 LoRA(Lora_* 잡의 산물)는 이 잡이 받은 게 아니므로 남긴다.
        try:
            if os.path.exists(self.save_dir):
                for name in os.listdir(self.save_dir):
                    low = name.lower()
                    if "lora" in low and low.endswith(".gguf"):   # 완성본만 — .part는 이 잡 것처럼 치운다
                        continue
                    entry = os.path.join(self.save_dir, name)
                    if os.path.isdir(entry):
                        shutil.rmtree(entry)
                    else:
                        os.remove(entry)
                if not os.listdir(self.save_dir):
                    # LoRA가 남지 않았으면 기존과 동일하게 폴더 자체도 정리한다.
                    os.rmdir(self.save_dir)
            self.report(**ui_fields("status_text", "상태: 취소됨 및 잔여 파일 삭제 완료"),
                        pct=0, received=0, speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 (삭제 실패: {0})", e),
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
        """받을 파일 이름 목록(files, 리포 내 상대 경로)과 저장 폴더를 그대로 보관한다."""
        super().__init__(bus, key)
        self.repo_id = repo_id
        self.save_dir = save_dir
        self.files = tuple(files)

    def installed(self) -> bool:
        """files 전부가 save_dir에 있으면 설치 완료 (.part→replace 덕에 존재=완성본)."""
        return all(os.path.isfile(os.path.join(self.save_dir, f))
                   for f in self.files)

    def _run(self):
        """설치 완료·미업로드를 먼저 가려낸 뒤 files를 .part→replace로 순차 다운로드한다.

        리포에 없는 파일이 하나라도 있으면 RuntimeError로 실패시킨다(조용히 건너뛰지 않음).
        """
        if self.installed():
            self.report(done=True, pct=100, **ui_fields("status_text", "상태: 이미 설치됨"))
            return
        if not self.repo_id:
            # 미업로드 항목(예: 아직 HF에 올리지 않은 LoRA) — HfRepoJob과 같은 안내, 네트워크·폴더 생성 없음
            self.report(status_text=NOT_UPLOADED_TEXT, status_text_i18n=None)
            return
        self.report(**ui_fields("status_text", "상태: 파일 목록 조회 중..."))

        # 파일 크기 조회 — 전체 진행률(total) 계산과 완료 파일 스킵 판정에 쓴다
        api = HfApi()
        model_info = api.model_info(repo_id=self.repo_id, files_metadata=True,
                                    timeout=HF_API_TIMEOUT)
        by_name = {f.rfilename: f for f in model_info.siblings}
        missing = [name for name in self.files if name not in by_name]
        if missing:
            # 조용히 건너뛰면 "완료!"가 거짓말이 된다 — 에러로 보고한다
            raise RuntimeError(f"리포에 없는 파일: {', '.join(missing)}")   # loc-ignore — 상태 줄엔 예외 이름만, 메시지는 로그
        targets = [by_name[name] for name in self.files]

        total = sum((f.size if f.size is not None else 0) for f in targets)
        received = 0
        os.makedirs(self.save_dir, exist_ok=True)

        for i, file_info in enumerate(targets):
            if self.cancelled():
                raise InterruptedError("사용자에 의해 취소됨")   # loc-ignore — 내부 신호(_on_cancelled가 보고)

            filename = file_info.rfilename
            self.report(total=total,
                        **ui_fields("status_text", "상태: [{0}/{1}] {2}", i + 1, len(targets), filename))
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
                            raise InterruptedError("사용자에 의해 취소됨")   # loc-ignore — 내부 신호(_on_cancelled가 보고)
                        if chunk:
                            f.write(chunk)
                            received += len(chunk)
                            self.progress(received, total)
                os.replace(part_path, local_path)
            finally:
                close_quietly(response)

        self.report(done=True, pct=100, received=received, total=total,
                    speed_bps=None, eta_s=None, **ui_fields("status_text", "상태: 다운로드 완료!"))

    def _on_cancelled(self):
        """취소 시 받다 만 .part 조각만 지우고 완성 파일은 보존한다."""
        # 잔여 .part만 지운다 — 완성 파일은 재실행 시 크기 비교로 스킵된다
        try:
            for name in self.files:
                part = os.path.join(self.save_dir, name) + ".part"
                if os.path.exists(part):
                    os.remove(part)
            self.report(**ui_fields("status_text", "상태: 취소됨"), pct=0, received=0,
                        speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 (삭제 실패: {0})", e), pct=0, received=0,
                        speed_bps=None, eta_s=None)


# ──────────────────────────────────────────────────────────────────────────────
# 직접 URL 아카이브 다운로드 (Ui/archive_download_task.py 포팅)
# ──────────────────────────────────────────────────────────────────────────────
class ArchiveJob(BaseJob):
    """직접 URL 아카이브 다운로드 + 선택적 해제."""

    def __init__(self, bus, key: str, save_dir: str, extract_dir: str = "",
                 url: str = "", url_provider=None, on_complete=None, already_installed=None,
                 installed_text: str = ui_str("상태: 이미 설치됨")):
        """URL(고정) 또는 url_provider(run 시점 확정) 중 하나로 대상을 정하고 후처리 훅을 보관한다.

        extract_dir: 비어 있지 않으면 받은 zip을 그 폴더로 원자 해제하고 zip을 지운다.
        on_complete: 성공 시 (archive_path) 콜백. already_installed: URL 확정 후 호출해 True면 다운로드 생략.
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
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1] if url else ""
        self.archive_path = os.path.join(save_dir, self.filename) if self.filename else ""
        self._part_path = ""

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
                # RuntimeError는 우리 코드의 진단 메시지(자산 없음 등) — 그대로 노출.
                # 그 외(네트워크 계열)는 일반 안내로 뭉뚱그린다.
                reason = exc_text(e) if isinstance(e, RuntimeError) else ui_text("네트워크를 확인하세요")
                self.report(**ui_fields("status_text", "상태: 최신 버전 확인 실패 — {0}", reason))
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

        # 본문 수신 구간만 try/finally로 감싸 정상·예외·취소 전 경로에서 연결을 닫는다.
        # 아카이브는 대용량이라 여기서 새는 연결이 가장 비싸다.
        response = http_get_stream(self.url)
        try:
            already_downloaded, total = self._receive(response, self.archive_path)
        finally:
            close_quietly(response)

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

    def _receive(self, response, archive_path: str) -> tuple[bool, int]:
        """응답 본문을 archive_path + '.part'로 받아 archive_path로 바꾼다.

        이미 완전한 아카이브(크기 일치 + 열림)가 있으면 수신을 생략하고 True를 돌려준다.
        해제형(extract_dir 지정)은 이전 실행에서 해제만 실패했을 수 있으므로
        호출자가 여기서 끝내지 않고 해제 단계로 이어간다.
        여러 파일을 순차로 받는 잡(CudaReleaseJob)이 같은 규율을 재사용하도록
        대상 경로를 인자로 받는다.
        """
        response.raise_for_status()
        total = int(response.headers.get("Content-Length", 0))
        part_path = archive_path + ".part"
        self._part_path = part_path       # 취소 정리가 지금 받는 조각을 지우도록

        already_downloaded = (
            os.path.isfile(archive_path) and total > 0
            and os.path.getsize(archive_path) == total
        )
        if already_downloaded and not binaries.archive_readable(archive_path):
            # 크기만 같은 손상본(디스크 오류 등) — 지우고 새로 받는다
            os.remove(archive_path)
            already_downloaded = False

        if already_downloaded:
            self.report(pct=100, received=total, total=total,
                        speed_bps=None, eta_s=None)
            return True, total

        os.makedirs(self.save_dir, exist_ok=True)
        received = 0
        self.report(total=total, **ui_fields("status_text", "상태: 다운로드 중..."))

        with open(part_path, "wb") as f:
            for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                if self.cancelled():
                    raise InterruptedError("사용자에 의해 취소됨")   # loc-ignore — 내부 신호(_on_cancelled가 보고)
                if chunk:
                    f.write(chunk)
                    received += len(chunk)
                    self.progress(received, total)

        os.replace(part_path, archive_path)
        return False, total

    def _on_error(self, exc: BaseException):
        """실패 정리 — BadZipFile이면 크기만 맞는 손상 아카이브를 지워 재시도가 새로 받게 한다."""
        # 깨진 zip은 재시도가 항상 전진하도록 여기서 지운다 — 안 지우면 크기가
        # 그대로 일치해 다음 run()도 재다운로드 없이 같은 BadZipFile을 반복한다.
        if isinstance(exc, zipfile.BadZipFile) and self.archive_path \
                and os.path.exists(self.archive_path):
            os.remove(self.archive_path)

    def _cancel_targets(self) -> tuple:
        """취소 시 지울 경로 — 이미 완료된 파일을 보존해야 하는 잡은 좁힐 수 있다."""
        return (self._part_path, self.archive_path)

    def _on_cancelled(self):
        """취소 시 _cancel_targets()가 돌려준 경로(.part·아카이브)를 지우고 보고한다."""
        # .part/아카이브 삭제 (Ui/archive_download_task.py 줄 198~208)
        try:
            for path in self._cancel_targets():
                if path and os.path.exists(path):
                    os.remove(path)
            self.report(**ui_fields("status_text", "상태: 취소됨"), pct=0, received=0,
                        speed_bps=None, eta_s=None)
        except Exception as e:
            self.report(**ui_fields("status_text", "상태: 취소됨 (삭제 실패: {0})", e), pct=0, received=0,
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
        이미 설치된 폴더(GptSoVits 등)도 해제 성공 전엔 보존된다.
        (zipfile.extract는 절대경로/..(상위 이동) 성분을 자체 정규화한다.)
        교체(rmtree·rename)와 받은 zip 삭제는 백신이 방금 푼 파일·zip을 잠깐 잡아도 되게 fs_retry로 재시도한다
        (보고서 D3 — zip 삭제가 잠겨 설치는 끝났는데 실패로 표시되던 경우 포함).
        """
        tmp_dir = self.extract_dir + ".tmp"
        if os.path.isdir(tmp_dir):
            fs_retry.rmtree(tmp_dir)

        os.makedirs(tmp_dir, exist_ok=True)
        with zipfile.ZipFile(self.archive_path) as zf:
            members = zf.infolist()
            for i, member in enumerate(members):
                zf.extract(member, tmp_dir)
                if i % 20 == 0:
                    self.report(**ui_fields("status_text", "상태: 해제 중... ({0}/{1})", i + 1, len(members)))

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
                 on_complete, already_installed):
        """본체 URL 제공자와 cudart URL 제공자(같은 릴리즈 기준)를 받아 해제 없는 ArchiveJob으로 구성한다."""
        # extract_dir="" — 해제는 부모의 zip 해제가 아니라 두 아카이브를 합치는
        # on_complete(binaries.install_from_archive)가 맡는다.
        super().__init__(bus, key, save_dir, extract_dir="", url="",
                         url_provider=url_provider,
                         on_complete=on_complete, already_installed=already_installed,
                         installed_text=ui_str("상태: 이미 설치됨 (최신 버전)"))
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
            response = http_get_stream(self.url)
            try:
                self._receive(response, self.archive_path)
            finally:
                close_quietly(response)

        cudart_url = self.cudart_url_provider()
        self.cudart_path = os.path.join(self.save_dir, cudart_url.rsplit("/", 1)[-1])
        if not self._ready(self.cudart_path):
            self._cudart_phase = True
            self._last_t, self._last_bytes = None, 0       # 속도 계산을 두 번째 파일 기준으로
            self.report(**ui_fields("status_text", "상태: CUDA 런타임(cudart) 다운로드 중..."),
                        pct=0, received=0, total=0, speed_bps=None, eta_s=None)
            response = http_get_stream(cudart_url)
            try:
                self._receive(response, self.cudart_path)
            finally:
                close_quietly(response)

        self.report(done=True, pct=100, speed_bps=None, eta_s=None,
                    **ui_fields("status_text", "상태: 다운로드 완료!"))
        self._notify_complete()

    def _cancel_targets(self) -> tuple:
        """cudart 단계 취소면 완료된 본체 zip은 보존한다 — 재시도는 cudart만 다시 받는다.

        본체는 이미 .part→replace를 마친 완료본이라 다음 실행의 크기 비교에서
        그대로 재사용된다. 부모처럼 함께 지우면 재시도가 수백 MB를 다시 받는다.
        본체 수신 중 취소는 완료본이 없으므로 부모와 같이 조각·본체를 모두 치운다.
        """
        if self._cudart_phase:
            return (self._part_path,)
        return (self._part_path, self.archive_path)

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
