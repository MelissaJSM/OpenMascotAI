# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_jobs.py — 버스 보고형 다운로드 잡 커버.
# 위젯 없이 잡을 직접 run()해 이벤트 페이로드로 결과를 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import io
import os
import zipfile

import httpx
import pytest

import Core.manager.download_http as dh
import Core.manager.download_jobs as dl
from Core.manager.download_jobs import ArchiveJob, BaseJob, HfRepoJob


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


# ──────────────────────────────────────────────────────────────────────────────
# 공용 더블
# ──────────────────────────────────────────────────────────────────────────────
def _zip_bytes(entries: dict) -> bytes:
    """{경로: 내용}으로 인메모리 zip을 만든다."""
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        for name, content in entries.items():
            zf.writestr(name, content)
    return buf.getvalue()


class _Resp:
    """Content-Length 헤더와 청크 스트리밍을 흉내내는 가짜 응답."""

    def __init__(self, data: bytes, on_first_chunk=None):
        self._data = data
        self._hook = on_first_chunk
        self.headers = {"Content-Length": str(len(data))}
        self.closed = False

    def raise_for_status(self): pass

    def iter_content(self, chunk_size):
        for i in range(0, len(self._data), chunk_size):
            if i == 0 and self._hook:
                self._hook()
            yield self._data[i:i + chunk_size]

    def close(self): self.closed = True


def _patch_lib_dirs(tmp_path, monkeypatch):
    """레지스트리가 읽는 로드 경로 상수를 tmp로 돌린다."""
    lib = tmp_path / "Lib"
    monkeypatch.setattr(dl.server_config, "LIB_DIR", str(lib))
    monkeypatch.setattr(dl.server_config.EMOTION, "LOCATION_EMOTION", str(lib / "Emotion"))
    return lib


def _fake_hf(monkeypatch, files: dict, resp_factory=None):
    """{파일명: 크기}로 가짜 리포를 배선한다. resp_factory 미지정 시 크기만큼 'x'를 준다."""
    class Sibling:
        def __init__(self, name, size): self.rfilename, self.size = name, size

    class Info:
        siblings = [Sibling(n, s) for n, s in files.items()]

    class Api:
        def model_info(self, repo_id, files_metadata, timeout): return Info()

    monkeypatch.setattr(dl, "HfApi", lambda: Api())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: f"http://x/{filename}")
    if resp_factory is not None:
        monkeypatch.setattr(dl, "http_get_stream", resp_factory)


# ──────────────────────────────────────────────────────────────────────────────
# 공통 골격 (http_get_stream / BaseJob)
# ──────────────────────────────────────────────────────────────────────────────
def test_http_get_stream_closes_client_when_send_fails(monkeypatch):
    """send()가 던지면 Client가 열린 채 새지 않는다."""
    closed = []

    class FakeClient:
        def __init__(self, **kwargs): pass
        def build_request(self, method, url): return object()
        def send(self, request, stream): raise httpx.ConnectError("boom")
        def close(self): closed.append(True)

    monkeypatch.setattr(dh.httpx, "Client", FakeClient)

    with pytest.raises(httpx.ConnectError):
        dl.http_get_stream("http://x/a.bin")

    assert closed == [True]


def test_http_get_stream_passes_finite_timeout(monkeypatch):
    """무한 대기 회귀 가드 — 죽은 서버를 만나면 잡이 영원히 멈추지 않도록
    REQUEST_TIMEOUT(connect 10s / read 30s)을 반드시 실어 보낸다."""
    seen = {}

    class FakeClient:
        def __init__(self, **kwargs): seen.update(kwargs)
        def build_request(self, method, url): return object()
        def send(self, request, stream): return _Resp(b"x")
        def close(self): pass

    monkeypatch.setattr(dh.httpx, "Client", FakeClient)
    dl.http_get_stream("http://x/a.bin")

    assert seen["timeout"] is dh.REQUEST_TIMEOUT
    assert dh.REQUEST_TIMEOUT.connect == 10.0 and dh.REQUEST_TIMEOUT.read == 30.0
    assert seen["follow_redirects"] is True


def test_job_clears_stale_cancel_and_ignores_reentrant_run():
    """직전 실행의 잔여 취소는 기동 시 지워지고, 재진입 run()은 조용히 무시된다."""
    class Job(BaseJob):
        def __init__(self, *args):
            super().__init__(*args)
            self.seen = []
        def _run(self):
            self.seen.append(self.cancelled())
            self.run()                     # 재진입 — 무시되어야 한다

    job = Job(FakeBus(), "K")
    job.cancel()                           # 이전 실행에서 남은 취소
    job.run()

    assert job.seen == [False]             # 본문 1회 실행 + 잔여 취소 해제됨


def test_progress_throttle_updates_pct_without_publishing():
    """스로틀 구간에서도 last는 최신 진행률을 들고 있어야 한다 (발행만 생략)."""
    bus = FakeBus()
    job = BaseJob(bus, "K")

    job.progress(0, 100)       # 첫 호출 — 기준 시각만 잡는다
    job.progress(50, 100)      # REPORT_INTERVAL 이내 — 발행 생략

    assert bus.events == []
    assert job.last["pct"] == 50
    assert job.last["received"] == 50 and job.last["total"] == 100


def test_hf_job_reports_missing_repo_id():
    bus = FakeBus()
    job = HfRepoJob(bus=bus, key="Gemma4_e2b", repo_id="", save_dir="X:/nope")
    job.run()
    last = bus.events[-1][1]
    assert last["running"] is False and "미업로드" in last["status_text"]


def test_hf_job_downloads_files(tmp_path, monkeypatch):
    bus = FakeBus()

    class FakeSibling:
        def __init__(self, name, size): self.rfilename, self.size = name, size
    class FakeInfo:
        siblings = [FakeSibling("a.bin", 3), FakeSibling("sub/b.bin", 3)]
    class FakeApi:
        def model_info(self, repo_id, files_metadata, timeout): return FakeInfo()

    monkeypatch.setattr(dl, "HfApi", lambda: FakeApi())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: f"http://x/{filename}")

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield b"abc"
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    job = HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert (tmp_path / "Custom" / "a.bin").read_bytes() == b"abc"
    assert (tmp_path / "Custom" / "sub" / "b.bin").read_bytes() == b"abc"
    last = bus.events[-1][1]
    assert last["done"] is True and last["pct"] == 100


def test_hf_job_cancel_removes_folder(tmp_path, monkeypatch):
    bus = FakeBus()

    class FakeSibling:
        def __init__(self): self.rfilename, self.size = "a.bin", 10
    class FakeInfo: siblings = [FakeSibling()]
    class FakeApi:
        def model_info(self, repo_id, files_metadata, timeout): return FakeInfo()
    monkeypatch.setattr(dl, "HfApi", lambda: FakeApi())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: "http://x/a.bin")

    job = HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path))

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size):
            job.cancel()          # 첫 청크 직후 취소
            yield b"ab"
            yield b"cd"
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    job.run()
    assert not (tmp_path / "Custom").exists()          # 잔여 폴더 삭제
    assert "취소" in bus.events[-1][1]["status_text"]


def _patch_hf_two_files(monkeypatch, resp_factory):
    """파일 2개짜리 가짜 HF 리포와 응답 팩토리를 배선한다."""
    class FakeSibling:
        def __init__(self, name): self.rfilename, self.size = name, 3
    class FakeInfo:
        siblings = [FakeSibling("a.bin"), FakeSibling("b.bin")]
    class FakeApi:
        def model_info(self, repo_id, files_metadata, timeout): return FakeInfo()
    monkeypatch.setattr(dl, "HfApi", lambda: FakeApi())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: f"http://x/{filename}")
    monkeypatch.setattr(dl, "http_get_stream", lambda url: resp_factory())


def test_hf_job_closes_response_per_file(tmp_path, monkeypatch):
    """close()가 있는 응답이면 파일마다 닫는다 — httpx 스트림 연결 누수 방지."""
    closed = []

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield b"abc"
        def close(self): closed.append(True)

    _patch_hf_two_files(monkeypatch, FakeResp)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()

    assert len(closed) == 2          # 파일 2개 → close 2회


def test_hf_job_closes_response_on_cancel(tmp_path, monkeypatch):
    """취소(InterruptedError)로 루프를 빠져나가도 응답은 닫힌다."""
    closed = []
    holder = {}

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size):
            holder["job"].cancel()
            yield b"abc"
        def close(self): closed.append(True)

    _patch_hf_two_files(monkeypatch, FakeResp)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    holder["job"] = job
    job.run()

    assert closed == [True]          # 첫 파일에서 취소 — 그 응답도 닫혀야 한다


def test_archive_job_downloads_and_extracts(tmp_path, monkeypatch):
    import io, zipfile
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("inner/file.txt", "hello")
    payload = buf.getvalue()

    closed = []

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield payload
        def close(self): closed.append(True)
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"))
    job.run()
    assert (tmp_path / "out" / "inner" / "file.txt").read_text() == "hello"
    assert not (tmp_path / "pkg.zip").exists()         # 해제 후 아카이브 삭제
    assert bus.events[-1][1]["done"] is True
    assert closed                                      # 연결 반환 — httpx 스트림 누수 방지


def test_archive_job_retries_locked_rename_after_extract(tmp_path, monkeypatch):
    """해제 뒤 extract_dir 교체가 잠깐 잠겨도(WinError 5 — 방금 푼 파일을 백신이 검사 중) 재시도로 끝까지 설치한다(보고서 D3)."""
    from Core.runtime import fs_retry
    payload = _zip_bytes({"inner/file.txt": "hello"})
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(payload))
    real_rename = os.rename
    locked = []

    def rename_locked_once(src, dst):
        if not locked:
            locked.append(src)
            raise PermissionError(13, "액세스가 거부되었습니다", src)
        real_rename(src, dst)

    monkeypatch.setattr(os, "rename", rename_locked_once)
    monkeypatch.setattr(fs_retry.time, "sleep", lambda s: None)

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"))
    job.run()

    assert locked, "교체 이름 바꾸기가 불리지 않았다"
    assert (tmp_path / "out" / "inner" / "file.txt").read_text() == "hello"
    assert not (tmp_path / "out.tmp").exists()
    assert bus.events[-1][1]["done"] is True


def test_archive_job_retries_locked_zip_removal_after_swap(tmp_path, monkeypatch):
    """교체가 끝난 뒤 zip 삭제가 잠깐 잠겨도(백신이 방금 받은 zip을 검사 중) 재시도한다 — 설치는 끝났는데 실패로
    표시되던 경우(S1 검토 후속, 보고서 D3와 같은 잠금)."""
    from Core.runtime import fs_retry
    payload = _zip_bytes({"inner/file.txt": "hello"})
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(payload))
    real_remove = os.remove
    locked = []

    def remove_locked_once(path):
        if path.endswith("pkg.zip") and not locked:
            locked.append(path)
            raise PermissionError(13, "다른 프로세스가 파일을 사용 중입니다", path)
        real_remove(path)

    monkeypatch.setattr(os, "remove", remove_locked_once)
    monkeypatch.setattr(fs_retry.time, "sleep", lambda s: None)

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"))
    job.run()

    assert locked, "zip 삭제가 불리지 않았다"
    assert not (tmp_path / "pkg.zip").exists()
    assert (tmp_path / "out" / "inner" / "file.txt").read_text() == "hello"
    assert bus.events[-1][1]["done"] is True and not bus.events[-1][1].get("error")


def test_archive_job_closes_response_on_cancel(tmp_path, monkeypatch):
    """청크 수신 중 취소돼도 응답은 닫힌다 (아카이브는 대용량 — 누수 영향이 크다)."""
    closed = []
    holder = {}
    payload = b"x" * 100_000

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size):
            holder["job"].cancel()
            for i in range(0, len(payload), chunk_size):
                yield payload[i:i + chunk_size]
        def close(self): closed.append(True)
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path))
    holder["job"] = job
    job.run()

    assert closed
    assert "취소" in bus.events[-1][1]["status_text"]
    assert not (tmp_path / "pkg.zip.part").exists()    # 잔여 .part 정리


def test_archive_job_skips_when_already_installed(tmp_path):
    """설치 판정 훅이 True면 다운로드 없이 '이미 설치됨' 처리."""
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"),
                     already_installed=lambda: True)
    job.run()
    assert "이미 설치" in bus.events[-1][1]["status_text"]


def test_archive_job_populated_dir_without_marker_redownloads(tmp_path, monkeypatch):
    """폴더에 파일이 있어도 판정 훅이 False면 다시 받는다 (파일 몇 개만 남은 폴더를 설치로 오판하지 않게)."""
    import io, zipfile
    (tmp_path / "out").mkdir()
    (tmp_path / "out" / "api_v2.py").write_text("leftover")  # 키 파일만 남은 시나리오(수동 복사·옛 잔재)

    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("GPT_SoVITS/text/korean.py", "g2p")
    payload = buf.getvalue()

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield payload
        def close(self): pass
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"),
                     already_installed=lambda: False)
    job.run()
    assert (tmp_path / "out" / "GPT_SoVITS" / "text" / "korean.py").exists()
    assert bus.events[-1][1]["done"] is True


# ──────────────────────────────────────────────────────────────────────────────
# 진행 보고 (progress / 최종 보고)
# ──────────────────────────────────────────────────────────────────────────────
def test_progress_publishes_after_report_interval_with_speed_and_eta(monkeypatch):
    """스로틀 경계를 넘을 때만 발행하고, 그 발행에 속도/ETA가 실린다."""
    clock = {"t": 1000.0}
    monkeypatch.setattr(dl.time, "monotonic", lambda: clock["t"])
    bus = FakeBus()
    job = BaseJob(bus, "K")

    job.progress(0, 1000)          # 첫 호출 — 기준 시각만 잡는다
    clock["t"] += 0.2
    job.progress(200, 1000)        # 아직 스로틀 구간
    assert bus.events == []

    clock["t"] += 0.4              # 기준 시각 대비 0.6초 — 발행
    job.progress(600, 1000)

    assert len(bus.events) == 1
    payload = bus.events[-1][1]
    assert payload["pct"] == 60
    assert payload["speed_bps"] == pytest.approx(1000.0)   # 600B / 0.6s
    assert payload["eta_s"] == pytest.approx(0.4)          # 남은 400B / 1000Bps


def test_final_report_carries_latest_received_after_throttle(tmp_path, monkeypatch):
    """마지막 청크들이 스로틀로 안 실렸어도 완료 보고는 최신 수신량을 싣는다."""
    _fake_hf(monkeypatch, {"a.bin": 3, "b.bin": 3}, lambda url: _Resp(b"abc"))
    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    last = bus.events[-1][1]
    assert last["received"] == 6 and last["total"] == 6 and last["pct"] == 100
    assert last["done"] is True and last["speed_bps"] is None and last["eta_s"] is None


# ──────────────────────────────────────────────────────────────────────────────
# 에러 경로
# ──────────────────────────────────────────────────────────────────────────────
def test_hf_job_reports_error_when_raise_for_status_fails(tmp_path, monkeypatch):
    class Resp:
        def raise_for_status(self):
            raise httpx.HTTPStatusError("404", request=None, response=None)
        def iter_content(self, chunk_size): yield b""

    _fake_hf(monkeypatch, {"a.bin": 3}, lambda url: Resp())
    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    last = bus.events[-1][1]
    assert last["error"] == "HTTPStatusError"
    assert "에러" in last["status_text"] and last["done"] is False


def test_archive_job_reports_error_on_network_failure(tmp_path, monkeypatch):
    def boom(url):
        raise ConnectionError("no network")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path)).run()

    last = bus.events[-1][1]
    assert last["error"] == "ConnectionError" and "에러" in last["status_text"]


def test_status_text_i18n_template_then_reset_by_fixed_report(tmp_path, monkeypatch):
    """값이 끼는 상태 문구는 status_text_i18n 템플릿을 싣고, 이어진 고정 문구 보고가 그것을 None으로 되돌린다
    (report가 self.last에 병합하므로 옛 템플릿이 남으면 받는 쪽이 이전 문구로 번역한다 — 계획 Task 22)."""
    def boom(url):
        raise ConnectionError("no network")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path),
                     already_installed=lambda: False)
    assert job.last["status_text_i18n"] is None          # 초기 "상태: 대기"
    job.run()
    last = bus.events[-1][1]
    assert last["status_text_i18n"] == {"tpl": "상태: 에러 ({0})", "args": ["ConnectionError"]}

    job.already_installed = lambda: True
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 이미 설치됨" and last["status_text_i18n"] is None


def test_latest_release_failure_nests_reason_template(tmp_path):
    """최신 버전 확인 실패 사유(ui_text RuntimeError)는 status_text_i18n args에 중첩 템플릿으로 실린다."""
    from Core.runtime.ui_text import ui_text

    def provider():
        raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b1", "CUDA 13.3"))
    bus = FakeBus()
    ArchiveJob(bus=bus, key="L", save_dir=str(tmp_path), url_provider=provider).run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 최신 버전 확인 실패 — 이번 릴리즈(b1)에 CUDA 13.3 자산이 없습니다"
    assert last["status_text_i18n"] == {"tpl": "상태: 최신 버전 확인 실패 — {0}",
                                        "args": [{"tpl": "이번 릴리즈({0})에 {1} 자산이 없습니다",
                                                  "args": ["b1", "CUDA 13.3"]}]}
    job = ArchiveJob(bus=FakeBus(), key="N", save_dir=str(tmp_path),
                     url_provider=lambda: (_ for _ in ()).throw(OSError("dns")))
    job.run()
    assert job.last["status_text_i18n"] == {"tpl": "상태: 최신 버전 확인 실패 — {0}",
                                            "args": [{"tpl": "네트워크를 확인하세요", "args": []}]}


def test_archive_job_midstream_error_leaves_retryable_state(tmp_path, monkeypatch):
    """전송 도중 끊겨도 재시도가 정상 완료된다 (.part는 wb 오픈으로 truncate)."""
    data = b"x" * 100_000

    class Exploding(_Resp):
        def iter_content(self, chunk_size):
            yield self._data[:chunk_size]
            raise ConnectionResetError("connection lost")

    responses = [Exploding(data), _Resp(data)]
    monkeypatch.setattr(dl, "http_get_stream", lambda url: responses.pop(0))
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path))

    job.run()
    assert "에러" in bus.events[-1][1]["status_text"]

    job.run()
    assert open(job.archive_path, "rb").read() == data
    assert bus.events[-1][1]["done"] is True


# ──────────────────────────────────────────────────────────────────────────────
# 저장 경로 라우팅 (Ui/download_task.py 줄 27~38 규칙)
# ──────────────────────────────────────────────────────────────────────────────
def test_hf_save_dir_routing(tmp_path, monkeypatch):
    """Emotion은 서버 로드 경로 상수를 그대로 써야 한다 — 별도 조립하면
    다운로드는 되는데 로드는 안 되는 잠복 결함이 생긴다."""
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    models = str(tmp_path / "Models")

    def save_dir_of(key):
        return HfRepoJob(FakeBus(), key, "org/x", models).save_dir

    assert save_dir_of("Emotion") == str(lib / "Emotion")
    assert save_dir_of("Gemma4_31b") == os.path.join(models, "LLM", "Gemma4_31b")
    assert save_dir_of("Phi4_mini") == os.path.join(models, "LLM", "Phi4_mini")
    assert save_dir_of("SomeTTSKey") == os.path.join(models, "SomeTTSKey")


def test_hf_job_skips_file_when_size_matches(tmp_path, monkeypatch):
    """크기가 일치하는 기존 파일은 다시 받지 않는다 (내용 보존으로 확인)."""
    def never(url):
        raise AssertionError("크기가 맞으면 네트워크에 접근하면 안 된다")
    _fake_hf(monkeypatch, {"a.bin": 3}, never)
    target = tmp_path / "Custom" / "a.bin"
    target.parent.mkdir(parents=True)
    target.write_bytes(b"old")          # 크기 3 일치, 내용 다름

    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    assert target.read_bytes() == b"old"
    assert bus.events[-1][1]["done"] is True


def test_hf_job_reports_already_installed_when_every_file_matches(tmp_path, monkeypatch):
    """리포 파일이 전부 크기 일치로 건너뛰어지면 '다운로드 완료'가 아니라 '이미 설치됨'.

    감정분석 모델이 이미 있는데도 클릭할 때마다 '다운로드 완료!'로
    보고되던 문제 — 받은 게 없으면 완료라고 말하면 안 된다.
    """
    def never(url):
        raise AssertionError("크기가 맞으면 네트워크에 접근하면 안 된다")
    _fake_hf(monkeypatch, {"model.onnx": 4, "config.json": 2}, never)
    d = tmp_path / "Custom"
    d.mkdir()
    (d / "model.onnx").write_bytes(b"onnx")
    (d / "config.json").write_bytes(b"{}")

    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    final = [p for t, p in bus.events if p.get("done")][-1]
    assert "이미 설치됨" in final["status_text"]
    assert "다운로드 완료" not in final["status_text"]
    assert final["pct"] == 100 and final["received"] == 6 and final["total"] == 6


def test_hf_job_reports_download_complete_when_any_file_fetched(tmp_path, monkeypatch):
    """일부만 건너뛰고 하나라도 실제로 받았으면 '다운로드 완료!'."""
    _fake_hf(monkeypatch, {"model.onnx": 4, "config.json": 2},
             lambda url: _Resp(b"{}"))
    d = tmp_path / "Custom"
    d.mkdir()
    (d / "model.onnx").write_bytes(b"onnx")      # 일치 → 스킵, config.json은 없음 → 수신

    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    final = [p for t, p in bus.events if p.get("done")][-1]
    assert "다운로드 완료" in final["status_text"]
    assert (d / "config.json").read_bytes() == b"{}"


# ──────────────────────────────────────────────────────────────────────────────
# 아카이브 규율 (Ui/archive_download_task.py 포팅분)
# ──────────────────────────────────────────────────────────────────────────────
def test_archive_paths_derived_from_url_basename(tmp_path):
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="https://x/dl/some-archive.zip")
    assert job.filename == "some-archive.zip"
    assert job.archive_path == os.path.join(str(tmp_path), "some-archive.zip")


def test_archive_job_removes_part_file_on_success(tmp_path, monkeypatch):
    data = b"x" * 100_000
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(data))
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")

    job.run()

    assert open(job.archive_path, "rb").read() == data
    assert not os.path.exists(job.archive_path + ".part")


def test_archive_job_skips_body_when_size_matches(tmp_path, monkeypatch):
    """크기가 일치하고 열리는 아카이브가 있으면 본문을 다시 받지 않고 연결을 닫는다."""
    existing = _zip_bytes({"data.txt": "y"})
    fresh = _zip_bytes({"data.txt": "z"})       # 같은 구조 — 크기 동일, 내용 다름
    assert len(existing) == len(fresh)
    (tmp_path / "a.zip").write_bytes(existing)
    resp = _Resp(fresh)
    monkeypatch.setattr(dl, "http_get_stream", lambda url: resp)

    bus = FakeBus()
    ArchiveJob(bus, "G", str(tmp_path), url="http://x/a.zip").run()

    assert (tmp_path / "a.zip").read_bytes() == existing
    assert resp.closed
    assert "이미" in bus.events[-1][1]["status_text"]


def test_archive_job_redownloads_corrupt_size_matched_archive(tmp_path, monkeypatch):
    """크기만 같은 손상본은 archive_readable로 걸러져 한 번의 run 안에서 복구된다."""
    good = _zip_bytes({"api_v2.py": "tts"})
    (tmp_path / "GptSoVits.zip").write_bytes(b"c" * len(good))
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(good))
    extract_dir = str(tmp_path / "GptSoVits")

    bus = FakeBus()
    ArchiveJob(bus, "G", str(tmp_path), extract_dir,
               url="http://x/GptSoVits.zip").run()

    assert os.path.isfile(os.path.join(extract_dir, "api_v2.py"))
    assert bus.events[-1][1]["done"] is True


def test_archive_job_extracts_when_size_matches_but_extract_dir_empty(tmp_path, monkeypatch):
    """이전 실행에서 해제만 실패해 완전한 zip이 남은 경우, 재다운로드 없이 해제를 잇는다."""
    data = _zip_bytes({"api_v2.py": "tts"})
    (tmp_path / "GptSoVits.zip").write_bytes(data)
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(data))
    extract_dir = str(tmp_path / "GptSoVits")

    bus = FakeBus()
    job = ArchiveJob(bus, "G", str(tmp_path), extract_dir, url="http://x/GptSoVits.zip")
    job.run()

    assert os.path.isfile(os.path.join(extract_dir, "api_v2.py"))   # 해제 수행됨
    assert not os.path.exists(job.archive_path)                     # zip 삭제됨
    assert bus.events[-1][1]["done"] is True


def test_archive_job_extract_is_atomic_and_cleans_tmp(tmp_path, monkeypatch):
    data = _zip_bytes({"api_v2.py": "tts", "GPT_SoVITS/model.onnx": "onnx"})
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(data))
    extract_dir = str(tmp_path / "GptSoVits")

    job = ArchiveJob(FakeBus(), "G", str(tmp_path), extract_dir, url="http://x/GptSoVits.zip")
    job.run()

    assert os.path.isfile(os.path.join(extract_dir, "api_v2.py"))
    assert os.path.isfile(os.path.join(extract_dir, "GPT_SoVITS", "model.onnx"))
    assert not os.path.exists(job.archive_path)
    assert not os.path.exists(extract_dir + ".tmp")      # 임시 폴더 정리됨


def test_extract_failure_preserves_existing_dir(tmp_path, monkeypatch):
    """해제 도중 실패해도 기존 extract_dir(이미 설치된 파일 포함)은 보존된다."""
    import io, zipfile as zfmod
    out = tmp_path / "out"
    out.mkdir()
    (out / "api_v2.py").write_text("tracked")   # 기존 설치 파일

    buf = io.BytesIO()
    with zfmod.ZipFile(buf, "w") as zf:
        zf.writestr("GPT_SoVITS/text/korean.py", "g2p")
    payload = buf.getvalue()

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield payload
        def close(self): pass
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    def boom(self, member, path):
        raise OSError("디스크 부족 시뮬레이션")
    monkeypatch.setattr(dl.zipfile.ZipFile, "extract", boom)

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(out),
                     already_installed=lambda: False)
    job.run()

    assert (out / "api_v2.py").read_text() == "tracked"   # 원본 보존
    assert bus.events[-1][1]["error"] == "OSError"


def test_archive_job_corrupt_zip_leaves_no_partial_extract_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(b"not a zip at all"))
    extract_dir = str(tmp_path / "GptSoVits")

    bus = FakeBus()
    job = ArchiveJob(bus, "G", str(tmp_path), extract_dir, url="http://x/GptSoVits.zip")
    job.run()

    assert bus.events[-1][1]["error"] == "BadZipFile"
    assert not os.path.exists(extract_dir)          # 원자성: tmp에서만 실패
    assert not os.path.exists(job.archive_path)     # 재시도가 전진하도록 삭제


def test_archive_job_empty_zip_extracts_without_crash(tmp_path, monkeypatch):
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(_zip_bytes({})))
    extract_dir = str(tmp_path / "GptSoVits")

    bus = FakeBus()
    ArchiveJob(bus, "G", str(tmp_path), extract_dir, url="http://x/GptSoVits.zip").run()

    assert os.path.isdir(extract_dir)
    assert bus.events[-1][1]["done"] is True


def test_archive_job_installed_extract_dir_skips_network(tmp_path, monkeypatch):
    """already_installed 훅이 True면 extract_dir 내용과 무관하게 네트워크를 건너뛴다.

    (예전엔 extract_dir가 비어있지 않다는 것만으로 설치됨으로 봤지만, 그 일반
    판정은 GptSoVits 폴더에 파일 몇 개만 남은 경우 오탐이 나 제거되었다 — 이제는 훅으로만 판정한다.)
    """
    extract_dir = tmp_path / "GptSoVits"
    extract_dir.mkdir()
    (extract_dir / "api_v2.py").write_text("installed")

    def never(url):
        raise AssertionError("설치된 상태에서는 네트워크에 접근하면 안 된다")
    monkeypatch.setattr(dl, "http_get_stream", never)

    bus = FakeBus()
    ArchiveJob(bus, "G", str(tmp_path), str(extract_dir),
               url="http://x/GptSoVits.zip", already_installed=lambda: True).run()

    assert "이미 설치됨" in bus.events[-1][1]["status_text"]


# ──────────────────────────────────────────────────────────────────────────────
# http_get_stream — file:// 지원 (개발/E2E 피드: OPENMASCOTAI_UPDATE_FEED=file://…)
# ──────────────────────────────────────────────────────────────────────────────
def test_http_get_stream_file_uri_reads_local_file(tmp_path):
    payload = b"0123456789abcdef"  # 16바이트
    p = tmp_path / "asset.bin"
    p.write_bytes(payload)

    resp = dl.http_get_stream(p.as_uri())
    try:
        resp.raise_for_status()  # no-op, 예외 없어야 함
        assert resp.headers["Content-Length"] == str(len(payload))
        chunks = b"".join(resp.iter_content(4))
        assert chunks == payload
    finally:
        resp.close()


def test_http_get_stream_file_uri_missing_file_raises(tmp_path):
    missing = tmp_path / "nope.bin"
    with pytest.raises(Exception):
        dl.http_get_stream(missing.as_uri())
