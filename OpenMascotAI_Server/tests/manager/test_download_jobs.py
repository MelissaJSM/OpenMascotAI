# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/download_jobs.py — 버스 보고형 다운로드 잡 커버.
# 위젯 없이 잡을 직접 run()해 이벤트 페이로드로 결과를 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import errno
import hashlib
import io
import os
import zipfile

import httpx
import pytest

import Core.manager.download_http as dh
import Core.manager.download_jobs as dl
from Core.manager.download_jobs import ArchiveJob, BaseJob, HfRepoJob
from Core.runtime.ui_text import ui_fields, ui_text, ui_value


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


@pytest.fixture(autouse=True)
def _no_retry_wait(monkeypatch):
    """네트워크 오류 재시도(보고서 D17)의 백오프 대기를 0으로 — 재시도 횟수·순서만 본다."""
    monkeypatch.setattr(dl, "RETRY_BACKOFF_S", 0)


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
    """Content-Length 헤더와 청크 스트리밍을 흉내내는 가짜 응답. status·content_range로 206 이어받기 응답도 흉내낸다."""

    def __init__(self, data: bytes, on_first_chunk=None, status=None, content_range=None):
        self._data = data
        self._hook = on_first_chunk
        self.headers = {"Content-Length": str(len(data))}
        if content_range:
            self.headers["Content-Range"] = content_range
        if status is not None:
            self.status_code = status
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


class _RangeServer:
    """Range 요청을 흉내 내는 가짜 서버 — http_get_stream(url, headers=None) 자리에 들어간다.

    files: {URL 끝 이름: 내용}. honor_range=False면 Range를 무시하고 200 전체를 준다.
    drops: 앞에서부터 이 횟수만큼의 요청은 drop_after 바이트만 보내고 ConnectionResetError로 끊긴다.
    calls: 받은 (이름, Range 헤더 또는 None) 목록."""

    def __init__(self, files: dict, honor_range=True, drops=0, drop_after=dl.CHUNK_SIZE, on_chunk=None):
        self.files, self.honor_range = files, honor_range
        self.drops, self.drop_after, self.on_chunk = drops, drop_after, on_chunk
        self.calls = []

    def __call__(self, url, headers=None):
        name = url.rsplit("/", 1)[-1]
        data = self.files[name]
        rng = (headers or {}).get("Range")
        self.calls.append((name, rng))
        start, status, crange = 0, 200, None
        if rng and self.honor_range:
            start = int(rng.split("=", 1)[1].split("-", 1)[0])
            if start >= len(data):
                return _Resp(b"", status=416)
            status, crange = 206, f"bytes {start}-{len(data) - 1}/{len(data)}"
        body = data[start:]
        if self.drops > 0:
            self.drops -= 1
            return _DroppingResp(body, self.drop_after, status, crange)
        resp = _Resp(body, status=status, content_range=crange)
        if self.on_chunk:
            resp._hook = self.on_chunk
        return resp


class _DroppingResp(_Resp):
    """drop_after 바이트를 보낸 뒤 연결이 끊기는 응답."""

    def __init__(self, data, drop_after, status, crange):
        super().__init__(data, status=status, content_range=crange)
        self._drop_after = drop_after

    def iter_content(self, chunk_size):
        yield self._data[:self._drop_after]
        raise ConnectionResetError("connection lost")


def _sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _git_blob_sha1(data: bytes) -> str:
    """허깅페이스 비LFS 파일의 blob_id(= git 오브젝트 해시)."""
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def _fake_hf_meta(monkeypatch, files: dict, server):
    """{파일명: (크기, lfs sha256 또는 None, blob_id 또는 None)} 메타데이터를 가진 가짜 리포와 서버를 배선한다."""
    class Lfs(dict):
        def __init__(self, sha):
            super().__init__(sha256=sha)
            self.sha256 = sha

    class Sibling:
        def __init__(self, name, size, sha, blob):
            self.rfilename, self.size = name, size
            self.lfs = Lfs(sha) if sha else None
            self.blob_id = blob

    class Info:
        siblings = [Sibling(n, *meta) for n, meta in files.items()]

    class Api:
        def model_info(self, repo_id, files_metadata, timeout): return Info()

    monkeypatch.setattr(dl, "HfApi", lambda: Api())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: f"http://x/{filename}")
    monkeypatch.setattr(dl, "http_get_stream", server)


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


def test_http_get_stream_sends_range_header_and_exposes_status(monkeypatch):
    """이어받기 요청은 Range 헤더를 실어 보내고, 래퍼가 상태 코드(206)를 그대로 보인다(D17)."""
    built = {}

    class FakeHttpxResp:
        status_code = 206
        headers = {"Content-Range": "bytes 10-19/20"}
        def raise_for_status(self): pass
        def iter_bytes(self, n): yield b"x"
        def close(self): pass

    class FakeClient:
        def __init__(self, **kwargs): pass
        def build_request(self, method, url, headers=None):
            built["headers"] = headers
            return object()
        def send(self, request, stream): return FakeHttpxResp()
        def close(self): pass

    monkeypatch.setattr(dh.httpx, "Client", FakeClient)
    resp = dl.http_get_stream("http://x/a.bin", headers={"Range": "bytes=10-"})
    assert built["headers"] == {"Range": "bytes=10-"}
    assert resp.status_code == 206 and resp.headers["Content-Range"] == "bytes 10-19/20"


def test_http_get_stream_file_uri_ignores_range_and_reports_200(tmp_path):
    """file://(개발 피드)는 Range를 모른다 — 전체를 200으로 주고 받는 쪽이 처음부터 쓴다."""
    p = tmp_path / "asset.bin"
    p.write_bytes(b"0123456789")
    resp = dl.http_get_stream(p.as_uri(), headers={"Range": "bytes=5-"})
    try:
        assert resp.status_code == 200 and b"".join(resp.iter_content(4)) == b"0123456789"
    finally:
        resp.close()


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
    assert last["running"] is False and "준비 중" in last["status_text"]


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


def test_hf_job_cancel_removes_folder_it_created(tmp_path, monkeypatch):
    """이번 실행이 처음 만든 폴더는 취소 뒤 .part를 지우고 비면 함께 치운다(LLM 탭 목록에 빈 모델 폴더가 남지 않게)."""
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
    assert not (tmp_path / "Custom").exists()          # 이번 실행이 만든 빈 폴더만 정리
    assert "취소" in bus.events[-1][1]["status_text"]


def test_hf_job_cancel_keeps_installed_and_foreign_files(tmp_path, monkeypatch):
    """취소는 이번 실행이 만든 .part만 지운다 — 이미 설치된 파일·사용자 파일·다른 잡의 조각은 그대로(보고서 D2).

    예전엔 LoRA gguf만 남기고 폴더 안을 전부 지워, 설치된 모델을 다시 받다 취소하면 멀쩡한 파일까지 사라졌다."""
    folder = tmp_path / "Custom"
    folder.mkdir()
    (folder / "a.bin").write_bytes(b"abc")                    # 크기 일치 → 설치본(건너뜀)
    (folder / "user-notes.txt").write_text("mine")            # 사용자가 넣어 둔 파일
    (folder / "other.lora.gguf.part").write_bytes(b"zz")     # 다른 잡(LoRA)이 받다 만 조각
    holder = {}
    server = _RangeServer({"b.bin": b"0123456789"}, on_chunk=lambda: holder["job"].cancel())
    _fake_hf(monkeypatch, {"a.bin": 3, "b.bin": 10}, server)

    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    holder["job"] = job
    job.run()

    assert sorted(os.listdir(folder)) == ["a.bin", "other.lora.gguf.part", "user-notes.txt"]
    assert (folder / "a.bin").read_bytes() == b"abc"
    assert "취소" in job.last["status_text"] and not job.last["error"]


def test_hf_job_writes_part_then_replaces(tmp_path, monkeypatch):
    """받는 동안은 .part에만 쓰고 최종 이름은 끝난 뒤에 생긴다 — 끊긴 파일이 완성본처럼 보이지 않는다(D2)."""
    seen = {}
    target = tmp_path / "Custom" / "a.bin"

    def peek():
        seen["final_during"] = target.exists()
        seen["part_during"] = (tmp_path / "Custom" / "a.bin.part").exists()

    _fake_hf(monkeypatch, {"a.bin": 3}, _RangeServer({"a.bin": b"abc"}, on_chunk=peek))
    HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()

    assert seen == {"final_during": False, "part_during": True}
    assert target.read_bytes() == b"abc" and not (tmp_path / "Custom" / "a.bin.part").exists()


def test_shutdown_cancel_keeps_part_and_next_run_resumes(tmp_path, monkeypatch):
    """패널 종료로 끊긴 다운로드(cancel_all — keep_partial)는 .part를 남기고, 다음 실행이 Range로 이어받는다(D17)."""
    data = bytes(range(256)) * 400                      # 102,400바이트 — 여러 청크
    holder = {"n": 0}

    def stop_on_second_chunk():
        holder["job"].cancel(keep_partial=True)

    server = _RangeServer({"a.bin": data})
    _fake_hf(monkeypatch, {"a.bin": len(data)}, server)

    class FirstResp(_Resp):
        """첫 청크를 쓴 뒤 패널 종료 취소가 들어온다."""
        def iter_content(self, chunk_size):
            yield self._data[:chunk_size]
            stop_on_second_chunk()
            yield self._data[chunk_size:2 * chunk_size]

    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: FirstResp(data))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    holder["job"] = job
    job.run()
    part = tmp_path / "Custom" / "a.bin.part"
    assert part.exists() and part.stat().st_size == dl.CHUNK_SIZE   # 남긴 조각 = 받은 만큼

    monkeypatch.setattr(dl, "http_get_stream", server)
    job.run()
    assert (tmp_path / "Custom" / "a.bin").read_bytes() == data
    assert server.calls == [("a.bin", f"bytes={dl.CHUNK_SIZE}-")]   # 처음부터가 아니라 이어서
    assert job.last["done"] is True and not part.exists()


def test_error_keeps_part_and_retry_resumes(tmp_path, monkeypatch):
    """재시도까지 다 실패해 오류로 끝나도 .part는 남는다 — [다시 시도]는 받은 데서부터 이어받는다(D17)."""
    data = b"x" * (3 * dl.CHUNK_SIZE)
    server = _RangeServer({"a.bin": data}, drops=3)     # 첫 시도 + 재시도 2회 모두 첫 청크 뒤 끊김
    _fake_hf(monkeypatch, {"a.bin": len(data)}, server)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()

    assert job.last["error"] and job.last["error_code"] == "network"
    assert len(server.calls) == 3                       # 자동 재시도 2회
    part = tmp_path / "Custom" / "a.bin.part"
    assert part.stat().st_size == 3 * dl.CHUNK_SIZE      # 시도마다 이어받아 쌓였다

    job.run()                                           # 끊김 없이 — 남은 게 없으니 검증만 하고 끝난다
    assert (tmp_path / "Custom" / "a.bin").read_bytes() == data and not part.exists()
    assert job.last["done"] is True and job.last["error"] is None and job.last["error_code"] is None


def test_midstream_drop_resumes_within_the_same_run(tmp_path, monkeypatch):
    """받는 도중 연결이 한 번 끊겨도 같은 실행 안에서 Range로 이어받아 끝낸다(D17 ② — 사람이 다시 누를 필요 없음)."""
    data = bytes(range(256)) * 300
    server = _RangeServer({"pkg.zip": data}, drops=1)
    monkeypatch.setattr(dl, "http_get_stream", server)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/pkg.zip")
    job.run()

    assert open(job.archive_path, "rb").read() == data
    assert server.calls == [("pkg.zip", None), ("pkg.zip", f"bytes={dl.CHUNK_SIZE}-")]
    assert job.last["done"] is True and not os.path.exists(job.archive_path + ".part")


def test_206_from_another_offset_is_refetched_without_range(tmp_path, monkeypatch):
    """206인데 Content-Range 시작이 요청한 위치와 다르면 그 본문을 쓰지 않고 Range 없이 처음부터 다시 받는다."""
    data = b"0123456789" * 1000
    (tmp_path / "pkg.zip.part").write_bytes(data[:500])
    calls = []

    def server(url, headers=None):
        rng = (headers or {}).get("Range")
        calls.append(rng)
        if rng:                               # 엉뚱한 위치(100)부터의 206
            return _Resp(data[100:], status=206, content_range=f"bytes 100-{len(data) - 1}/{len(data)}")
        return _Resp(data, status=200)

    monkeypatch.setattr(dl, "http_get_stream", server)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/pkg.zip")
    job.run()
    assert calls == ["bytes=500-", None]
    assert open(job.archive_path, "rb").read() == data and job.last["done"] is True


def test_cancel_while_checking_a_kept_archive_never_deletes_it(tmp_path, monkeypatch):
    """이미 받아 둔 고정 해시 zip(GptSoVits 722MB 같은)을 "받은 파일 확인 중"에 [취소]해도 그 zip은 지우지 않는다 —
    취소가 지우는 것은 이번 실행이 만든 조각·아카이브뿐이다."""
    payload = _zip_bytes({"api_v2.py": "tts"})
    (tmp_path / "GptSoVits.zip").write_bytes(payload)
    holder = {}

    def readable_then_user_cancels(path):
        holder["job"].cancel()
        return True

    def never(url, headers=None):
        raise AssertionError("완성본 확인 중에는 받지 않는다")

    monkeypatch.setattr(dl.binaries, "archive_readable", readable_then_user_cancels)
    monkeypatch.setattr(dl, "http_get_stream", never)
    job = ArchiveJob(FakeBus(), "GptSoVits", str(tmp_path), extract_dir=str(tmp_path / "out"),
                     url="http://x/GptSoVits.zip", already_installed=lambda: False,
                     sha256=_sha256(payload), size=len(payload))
    holder["job"] = job
    job.run()
    assert "취소" in job.last["status_text"] and not job.last["error"]
    assert (tmp_path / "GptSoVits.zip").read_bytes() == payload


def test_resume_restarts_when_server_ignores_range(tmp_path, monkeypatch):
    """서버가 Range를 무시하고 200 전체를 주면 남은 조각에 덧붙이지 않고 처음부터 쓴다."""
    data = b"0123456789" * 1000
    (tmp_path / "pkg.zip.part").write_bytes(data[:500])
    server = _RangeServer({"pkg.zip": data}, honor_range=False)
    monkeypatch.setattr(dl, "http_get_stream", server)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/pkg.zip")
    job.run()

    assert server.calls == [("pkg.zip", "bytes=500-")]
    assert open(job.archive_path, "rb").read() == data


def test_network_error_is_retried_twice_then_reported_plainly(tmp_path, monkeypatch):
    """연결 오류는 2회 자동 재시도한 뒤 사람 말(error_code network)로 끝난다 — 상태 줄에 예외 이름을 쓰지 않는다."""
    calls = []

    def boom(url, headers=None):
        calls.append(url)
        raise httpx.ConnectError("no route")

    monkeypatch.setattr(dl, "http_get_stream", boom)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    job.run()

    assert len(calls) == 3
    assert job.last["error"] == "ConnectError" and job.last["error_code"] == "network"
    assert job.last["status_text"] == "상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"
    assert "ConnectError" not in job.last["status_text"]


def test_read_timeout_is_coded_timeout(tmp_path, monkeypatch):
    def slow(url, headers=None):
        raise httpx.ReadTimeout("read timed out")
    monkeypatch.setattr(dl, "http_get_stream", slow)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    job.run()
    assert job.last["error_code"] == "timeout" and "시간 초과" in job.last["status_text"]


def test_retry_wait_stops_on_user_cancel(tmp_path, monkeypatch):
    """재시도 대기 중에 취소하면 기다리지 않고 바로 취소로 끝난다(대기는 취소 신호로 깬다)."""
    monkeypatch.setattr(dl, "RETRY_BACKOFF_S", 30)
    holder = {}

    def boom(url, headers=None):
        holder["job"].cancel()                  # 첫 실패 직후 사용자가 [취소]
        raise httpx.ConnectError("down")

    monkeypatch.setattr(dl, "http_get_stream", boom)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    holder["job"] = job
    job.run()
    assert "취소" in job.last["status_text"] and not job.last["error"]


def test_http_404_is_not_found_and_not_retried(tmp_path, monkeypatch):
    calls = []

    class NotFound(_Resp):
        def raise_for_status(self):
            req = httpx.Request("GET", "http://x/a.zip")
            raise httpx.HTTPStatusError("404", request=req, response=httpx.Response(404, request=req))

    def get(url, headers=None):
        calls.append(url)
        return NotFound(b"")

    monkeypatch.setattr(dl, "http_get_stream", get)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    job.run()
    assert len(calls) == 1 and job.last["error_code"] == "not_found"


@pytest.mark.parametrize("exc, code", [
    (OSError(errno.ENOSPC, "No space left on device"), "disk_full"),
    (PermissionError(errno.EACCES, "Access is denied"), "permission"),
    (httpx.ConnectTimeout("t"), "timeout"),
    (TimeoutError("t"), "timeout"),
    (httpx.RemoteProtocolError("peer closed"), "network"),
    (ConnectionResetError("reset"), "network"),
    (zipfile.BadZipFile("bad"), "verify_failed"),
    (ValueError("odd"), "unknown"),
    (dh.DownloadError("not_found", "x"), "not_found"),
])
def test_error_code_of_maps_exceptions_to_web_codes(exc, code):
    """코드 이름은 웹 library.js DOWNLOAD_ERROR_TEXT와 같다(network·timeout·disk_full·permission) + not_found·verify_failed·unknown."""
    assert dh.error_code_of(exc) == code
    assert code in dh.ERROR_CODES


def test_windows_disk_full_winerror_is_disk_full():
    """errno 없이 winerror만 있는 경우(ERROR_DISK_FULL 112·ERROR_HANDLE_DISK_FULL 39)도 공간 부족이다."""
    for code in (112, 39):
        err = OSError(None, "디스크 공간 부족")
        err.winerror = code
        assert dh.error_code_of(err) == "disk_full"


def test_disk_space_preflight_refuses_to_start(tmp_path, monkeypatch):
    """필요 용량(메타데이터 크기)이 여유 공간보다 크면 받기 시작하지 않고 사유를 남긴다(D17 ③)."""
    def never(url, headers=None):
        raise AssertionError("공간이 모자라면 요청하지 않는다")
    _fake_hf(monkeypatch, {"model.gguf": 5 * 1024 ** 3}, never)
    monkeypatch.setattr(dl, "free_bytes", lambda path: 1024 ** 3)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()

    assert job.last["error_code"] == "disk_full"
    assert job.last["status_text_i18n"]["tpl"] == "상태: 저장 공간 부족 — {0} 필요, {1} 남음"
    assert not (tmp_path / "Custom" / "model.gguf.part").exists()


def test_archive_disk_space_checked_from_content_length(tmp_path, monkeypatch):
    """크기를 미리 모르는 아카이브는 응답의 Content-Length로 쓰기 전에 공간을 본다."""
    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: _Resp(b"z" * 5000))
    monkeypatch.setattr(dl, "free_bytes", lambda path: 100)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    job.run()
    assert job.last["error_code"] == "disk_full" and not os.path.exists(job.archive_path + ".part")


def test_extract_checks_free_space_for_uncompressed_size(tmp_path, monkeypatch):
    """받은 zip을 풀기 전에 압축을 푼 크기만큼 공간을 본다 — 모자라면 zip은 남겨 두고(다시 받지 않게) 기존 설치는 그대로."""
    payload = _zip_bytes({"big.bin": b"0" * 200_000})
    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: _Resp(payload))
    sizes = iter([10 ** 12, 1000])                 # 받을 때는 충분, 풀 때는 부족
    monkeypatch.setattr(dl, "free_bytes", lambda path: next(sizes))
    out = tmp_path / "out"
    out.mkdir()
    (out / "keep.txt").write_text("installed")
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), extract_dir=str(out), url="http://x/pkg.zip",
                     already_installed=lambda: False)
    job.run()

    assert job.last["error_code"] == "disk_full"
    assert (out / "keep.txt").read_text() == "installed" and os.path.isfile(job.archive_path)


def test_error_code_cleared_when_next_run_starts(tmp_path, monkeypatch):
    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: (_ for _ in ()).throw(ValueError("x")))
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/a.zip")
    job.run()
    assert job.last["error_code"] == "unknown"
    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: _Resp(b"ok"))
    job.run()
    assert job.last["error"] is None and job.last["error_code"] is None and job.last["done"] is True


# ── 받은 파일 무결성(보안 S12) ─────────────────────────────────────────────────
def test_hf_lfs_sha256_is_verified(tmp_path, monkeypatch):
    """LFS 파일은 메타데이터 sha256과 대조한다 — 맞으면 설치, 다르면 설치하지 않고 verify_failed."""
    good = b"model-bytes" * 100
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, _RangeServer({"m.onnx": good}))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert (tmp_path / "Custom" / "m.onnx").read_bytes() == good and job.last["done"] is True

    bad_dir = tmp_path / "bad"
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(b"other" * 220), "ptr")},
                  _RangeServer({"m.onnx": good}))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(bad_dir))
    job.run()
    assert job.last["error_code"] == "verify_failed"
    assert not (bad_dir / "Custom" / "m.onnx").exists()
    assert not (bad_dir / "Custom" / "m.onnx.part").exists()    # 손상 조각은 이어받지 않게 지운다


def test_hf_small_file_checked_against_git_blob_id(tmp_path, monkeypatch):
    """LFS가 아닌 작은 파일(config.json 등)은 blob_id(git 해시)로 대조한다."""
    cfg = b'{"labels": 7}'
    _fake_hf_meta(monkeypatch, {"config.json": (len(cfg), None, _git_blob_sha1(cfg))},
                  _RangeServer({"config.json": cfg}))
    HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()
    assert (tmp_path / "Custom" / "config.json").read_bytes() == cfg

    other = tmp_path / "o"
    _fake_hf_meta(monkeypatch, {"config.json": (len(cfg), None, _git_blob_sha1(b'{"labels": 8}'))},
                  _RangeServer({"config.json": cfg}))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(other))
    job.run()
    assert job.last["error_code"] == "verify_failed" and not (other / "Custom" / "config.json").exists()


def test_hf_same_size_but_corrupt_installed_file_is_redownloaded(tmp_path, monkeypatch):
    """크기만 같은 손상 파일은 해시로 걸러 다시 받는다 — 예전엔 크기만 비교해 '이미 설치됨'이었다(S12)."""
    good = b"g" * 4096
    folder = tmp_path / "Custom"
    folder.mkdir()
    (folder / "m.onnx").write_bytes(b"c" * 4096)
    server = _RangeServer({"m.onnx": good})
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, server)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert server.calls == [("m.onnx", None)]
    assert (folder / "m.onnx").read_bytes() == good and "다운로드 완료" in job.last["status_text"]


def test_hf_verified_installed_file_is_not_fetched(tmp_path, monkeypatch):
    good = b"g" * 4096
    folder = tmp_path / "Custom"
    folder.mkdir()
    (folder / "m.onnx").write_bytes(good)

    def never(url, headers=None):
        raise AssertionError("해시까지 맞으면 받지 않는다")

    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, never)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert "이미 설치됨" in job.last["status_text"]


# ── 설치된 파일의 해시 확인 기억(31B GGUF를 버튼마다 수십 초 다시 해시하던 문제) ─────────────────────
def _never(url, headers=None):
    raise AssertionError("해시까지 맞으면 받지 않는다")


def _count_hashing(monkeypatch):
    """BaseJob._file_digest 호출(실제 해시 계산) 경로 목록."""
    from Core.manager.download_jobs import BaseJob
    hashed = []
    real = BaseJob._file_digest
    monkeypatch.setattr(BaseJob, "_file_digest", lambda self, p, d, s: hashed.append(os.path.basename(p)) or real(self, p, d, s))
    return hashed


def test_installed_hash_is_not_recomputed_while_size_and_mtime_hold(tmp_path, monkeypatch):
    from Core.manager import verify_cache
    verify_cache.reset_for_tests()
    good = b"g" * 4096
    folder = tmp_path / "Custom"
    folder.mkdir()
    (folder / "m.onnx").write_bytes(good)
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, _never)
    hashed = _count_hashing(monkeypatch)
    for _ in range(2):
        job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
        job.run()
        assert "이미 설치됨" in job.last["status_text"]
    assert hashed == ["m.onnx"]                         # 두 번째 확인은 기억한 결과로(크기·수정 시각 그대로)
    verify_cache.reset_for_tests()                      # 패널을 다시 띄워도 — 모델 옆 작은 파일에서 읽는다
    HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()
    assert hashed == ["m.onnx"]
    assert (folder / verify_cache.CACHE_NAME).is_file()
    assert not os.path.exists(os.path.join(os.path.dirname(dl.server_config.DB_PATH), verify_cache.CACHE_NAME))


def test_changed_file_is_hashed_again_and_corruption_still_caught(tmp_path, monkeypatch):
    """크기가 같아도 내용이 바뀌면(수정 시각이 다르면) 다시 계산한다 — 손상본은 여전히 다시 받는다(보안 S12 유지)."""
    from Core.manager import verify_cache
    verify_cache.reset_for_tests()
    good = b"g" * 4096
    folder = tmp_path / "Custom"
    folder.mkdir()
    target = folder / "m.onnx"
    target.write_bytes(good)
    server = _RangeServer({"m.onnx": good})
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, server)
    HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()
    target.write_bytes(b"c" * 4096)                     # 같은 크기 손상
    st = target.stat()
    os.utime(target, ns=(st.st_atime_ns, st.st_mtime_ns + 5_000_000_000))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert server.calls == [("m.onnx", None)] and target.read_bytes() == good


def test_downloaded_and_verified_file_is_remembered(tmp_path, monkeypatch):
    """받으면서 검증을 마친 파일은 그 결과를 기억한다 — 바로 다음 [다운로드]가 다시 해시하지 않는다."""
    from Core.manager import verify_cache
    verify_cache.reset_for_tests()
    good = b"model-bytes" * 100
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, _RangeServer({"m.onnx": good}))
    HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()
    hashed = _count_hashing(monkeypatch)
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(good), "ptr")}, _never)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert hashed == [] and "이미 설치됨" in job.last["status_text"]


def test_pinned_archive_already_received_is_not_rehashed(tmp_path, monkeypatch):
    """고정 등록부 아카이브(sha256)가 받아 둔 채 남아 있으면 해시로 확인하는데, 그 결과도 기억한다."""
    from Core.manager import verify_cache
    verify_cache.reset_for_tests()
    data = _zip_bytes({"a.txt": "x"})
    (tmp_path / "pkg.zip").write_bytes(data)
    monkeypatch.setattr(dl, "http_get_stream", _never)
    hashed = _count_hashing(monkeypatch)
    for _ in range(2):
        job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/pkg.zip", sha256=_sha256(data), size=len(data))
        job.run()
        assert job.last["done"] is True
    assert hashed == ["pkg.zip"]


def test_stale_part_failing_verification_restarts_once(tmp_path, monkeypatch):
    """이어받은 조각이 다른 내용이라 검증이 실패하면 조각을 버리고 같은 실행 안에서 처음부터 한 번 더 받는다."""
    data = b"N" * 5000
    (tmp_path / "pkg.zip.part").write_bytes(b"O" * 2000)        # 예전 파일의 조각
    server = _RangeServer({"pkg.zip": data})
    monkeypatch.setattr(dl, "http_get_stream", server)
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), url="http://x/pkg.zip",
                     sha256=_sha256(data), size=len(data))
    job.run()
    assert server.calls == [("pkg.zip", "bytes=2000-"), ("pkg.zip", None)]
    assert open(job.archive_path, "rb").read() == data and job.last["done"] is True


def test_pinned_archive_hash_mismatch_is_not_installed(tmp_path, monkeypatch):
    """고정 URL 자산(GptSoVits·ffmpeg)은 등록부의 sha256과 다르면 풀지 않는다 — 기존 설치는 그대로(S12)."""
    payload = _zip_bytes({"api_v2.py": "tampered"})
    monkeypatch.setattr(dl, "http_get_stream", _RangeServer({"GptSoVits.zip": payload}))
    out = tmp_path / "GptSoVits"
    out.mkdir()
    (out / "api_v2.py").write_text("installed")
    job = ArchiveJob(FakeBus(), "GptSoVits", str(tmp_path), extract_dir=str(out),
                     url="http://x/GptSoVits.zip", already_installed=lambda: False,
                     sha256=_sha256(b"expected-release"), size=len(payload))
    job.run()

    assert job.last["error_code"] == "verify_failed"
    assert (out / "api_v2.py").read_text() == "installed"
    assert not os.path.exists(job.archive_path) and not os.path.exists(job.archive_path + ".part")


def test_pinned_archive_reuses_verified_archive_without_network(tmp_path, monkeypatch):
    payload = _zip_bytes({"api_v2.py": "tts"})
    (tmp_path / "GptSoVits.zip").write_bytes(payload)

    def never(url, headers=None):
        raise AssertionError("해시가 맞는 완성본이 있으면 받지 않는다")

    monkeypatch.setattr(dl, "http_get_stream", never)
    out = tmp_path / "GptSoVits"
    job = ArchiveJob(FakeBus(), "GptSoVits", str(tmp_path), extract_dir=str(out),
                     url="http://x/GptSoVits.zip", already_installed=lambda: False,
                     sha256=_sha256(payload), size=len(payload))
    job.run()
    assert (out / "api_v2.py").read_text() == "tts" and job.last["done"] is True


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
    assert last["status_text"] == "상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요" and last["done"] is False
    assert last["tech"] == "HTTPStatusError: 404"             # 사유 원문은 '▸ 자세히'로(스펙 2026-10-13 §6-2)


def test_archive_job_reports_error_on_network_failure(tmp_path, monkeypatch):
    """연결 실패는 예외 이름이 아니라 사람 말 + 코드(network)로 보고한다 — error에는 예외 이름이 그대로 남는다(로그·툴팁용)."""
    def boom(url):
        raise ConnectionError("no network")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path)).run()

    last = bus.events[-1][1]
    assert last["error"] == "ConnectionError" and last["error_code"] == "network"
    assert last["status_text"] == "상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"


def test_unknown_failure_keeps_the_reason_in_tech_and_the_next_run_clears_it(tmp_path, monkeypatch):
    """알 수 없는 오류의 상태 줄은 쉬운 말(예외 이름 없음)이고 사유 원문은 tech로 싣는다(웹 '▸ 자세히', 스펙 2026-10-13
    control-panel-ui §6-2). 다음 실행이 tech를 지우고, 고정 문구 보고는 status_text_i18n을 None으로 둔다(report가 self.last에
    병합하므로 옛 값이 남으면 받는 쪽이 이전 문구를 보인다 — 계획 Task 22)."""
    def boom(url):
        raise ValueError("odd payload")
    monkeypatch.setattr(dl, "http_get_stream", boom)
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path),
                     already_installed=lambda: False)
    assert job.last["status_text_i18n"] is None and job.last["tech"] is None     # 초기 "상태: 대기"
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 받지 못했습니다 — 잠시 뒤 다시 시도하세요" and last["status_text_i18n"] is None
    assert last["error_code"] == "unknown" and last["tech"] == "ValueError: odd payload"
    assert last["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["ValueError", "odd payload"]}   # 남의 메시지는 원문 그대로 인자로

    job.already_installed = lambda: True
    job.run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 이미 설치됨" and last["status_text_i18n"] is None
    assert last["tech"] is None and last["tech_i18n"] is None


def test_latest_release_failure_says_what_happened_and_keeps_the_reason_in_tech(tmp_path):
    """최신 버전 확인 실패 — 우리 진단(RuntimeError: 릴리스에 자산 없음 등)은 "지금 받을 수 있는 버전이 없다", 그 밖
    (네트워크)은 "확인하지 못했다 — 인터넷 연결"로 가른다. 사유 원문(CUDA 줄 이름 등)은 기본 화면 문구가 아니라 tech에
    싣는다 — 우리 진단은 템플릿째(tech_i18n) 실려 받는 쪽이 번역하고, 남의 예외 메시지(OSError)는 원문 그대로 인자로 간다."""
    def provider():
        raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", "b1", "CUDA 13.3"))
    bus = FakeBus()
    ArchiveJob(bus=bus, key="L", save_dir=str(tmp_path), url_provider=provider).run()
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 지금 받을 수 있는 버전을 찾지 못했습니다 — 잠시 뒤 다시 시도하세요"
    assert last["status_text_i18n"] is None
    assert last["tech_i18n"] == {"tpl": "{0}: {1}", "args": [
        "RuntimeError", {"tpl": "이번 릴리즈({0})에 {1} 자산이 없습니다", "args": ["b1", "CUDA 13.3"]}]}
    job = ArchiveJob(bus=FakeBus(), key="N", save_dir=str(tmp_path),
                     url_provider=lambda: (_ for _ in ()).throw(OSError("dns")))
    job.run()
    assert job.last["status_text"] == "상태: 받을 버전을 확인하지 못했습니다 — 인터넷 연결을 확인하세요"
    assert job.last["tech"] == "OSError: dns"
    assert job.last["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["OSError", "dns"]}


def test_status_line_change_clears_the_previous_tech():
    """tech(+tech_i18n)는 그 상태 줄의 원문 — tech 없이 상태 줄만 바꾸면 지우고, 진행률만 바꾸면 그대로 둔다. 평문 tech는
    앞선 보고의 템플릿을 물려받지 않는다(병합 상태 last에 옛 tech_i18n이 남지 않게)."""
    job = BaseJob(FakeBus(), "K")
    job.report(**ui_fields("status_text", "상태: 연결 중..."), **ui_value("tech", ui_text("{0}: 해시 불일치", "a.bin")))
    assert job.last["tech"] == "a.bin: 해시 불일치" and job.last["tech_i18n"]["tpl"] == "{0}: 해시 불일치"
    job.report(pct=50)
    assert job.last["tech"] == "a.bin: 해시 불일치"
    job.report(tech="HTTP 404")
    assert job.last["tech"] == "HTTP 404" and job.last["tech_i18n"] is None
    job.report(**ui_fields("status_text", "상태: 다운로드 완료!"))
    assert job.last["tech"] is None and job.last["tech_i18n"] is None


def test_our_failure_details_reach_tech_as_templates(tmp_path, monkeypatch):
    """받기 실패의 우리 설명(DownloadError — 해시 불일치·공간 부족)은 ui_text 템플릿이라 tech_i18n으로 번역된다."""
    good = b"model-bytes" * 100
    _fake_hf_meta(monkeypatch, {"m.onnx": (len(good), _sha256(b"other" * 220), "ptr")},
                  _RangeServer({"m.onnx": good}))
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert job.last["tech"] == "verify_failed: m.onnx.part: 해시 불일치"
    assert job.last["tech_i18n"] == {"tpl": "{0}: {1}", "args": [
        "verify_failed", {"tpl": "{0}: 해시 불일치", "args": ["m.onnx.part"]}]}

    _fake_hf(monkeypatch, {"model.gguf": 5 * 1024 ** 3}, _never)
    monkeypatch.setattr(dl, "free_bytes", lambda path: 1024 ** 3)
    job = HfRepoJob(bus=FakeBus(), key="Custom", repo_id="me/repo", save_dir=str(tmp_path / "full"))
    job.run()
    assert job.last["tech_i18n"]["args"][1] == {"tpl": "필요 {0} 바이트, 남은 {1} 바이트",
                                                "args": [str(5 * 1024 ** 3), str(1024 ** 3)]}


def test_file_status_lines_count_files_and_keep_the_name_in_tech(tmp_path, monkeypatch):
    """여러 파일을 받거나 확인하는 상태 줄은 'n번째 파일'만 말하고, 파일 이름(.gguf 등)은 tech('▸ 자세히')로 싣는다.
    끝난 상태 줄에는 옛 파일 이름이 남지 않는다."""
    bus = FakeBus()
    _fake_hf(monkeypatch, {"a.gguf": 3, "b.gguf": 3}, lambda url, headers=None: _Resp(b"abc"))
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path)).run()
    lines = [(p["status_text"], p["tech"]) for _, p in bus.events]
    assert ("상태: 받는 중 (1/2번째 파일)", "a.gguf") in lines and ("상태: 받는 중 (2/2번째 파일)", "b.gguf") in lines
    assert not any("gguf" in text for text, _ in lines)
    assert lines[-1] == ("상태: 다운로드 완료!", None)

    good = b"g" * 64
    (tmp_path / "kept" / "Custom").mkdir(parents=True)
    (tmp_path / "kept" / "Custom" / "m.gguf").write_bytes(good)
    _fake_hf_meta(monkeypatch, {"m.gguf": (len(good), _sha256(good), "ptr")}, _never)
    bus = FakeBus()
    HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path / "kept")).run()
    assert ("상태: 확인 중 (1/1번째 파일)", "m.gguf") in [(p["status_text"], p["tech"]) for _, p in bus.events]


def test_archive_job_midstream_error_leaves_retryable_state(tmp_path, monkeypatch):
    """서버가 Range를 받지 않는 상태에서 끊겨도(재시도가 200 전체를 준다) 조각에 덧붙이지 않고 처음부터 써서 끝낸다."""
    data = b"x" * 100_000

    class Exploding(_Resp):
        def iter_content(self, chunk_size):
            yield self._data[:chunk_size]
            raise ConnectionResetError("connection lost")

    responses = [Exploding(data), _Resp(data)]
    monkeypatch.setattr(dl, "http_get_stream", lambda url, headers=None: responses.pop(0))
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="G", url="http://x/a.zip", save_dir=str(tmp_path))

    job.run()
    assert open(job.archive_path, "rb").read() == data
    assert bus.events[-1][1]["done"] is True and responses == []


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


def test_archive_job_cancel_during_extract_stops_and_cleans_tmp(tmp_path, monkeypatch):
    """압축을 푸는 동안의 [취소]도 받는다(점검 2026-11-17 S-17) — 파일 사이에서 멈추고, 반쯤 푼 임시 폴더를 치우고,
    이미 설치돼 있던 폴더는 그대로 둔다. 예전엔 끝까지 풀고 '다운로드 완료'로 끝났다."""
    data = _zip_bytes({f"f{i}.txt": "x" for i in range(5)})
    monkeypatch.setattr(dl, "http_get_stream", lambda url: _Resp(data))
    out = tmp_path / "GptSoVits"
    out.mkdir()
    (out / "old.txt").write_text("installed")
    job = ArchiveJob(FakeBus(), "G", str(tmp_path), str(out), url="http://x/GptSoVits.zip")
    real_extract = dl.zipfile.ZipFile.extract
    extracted = []

    def extract_then_cancel(self, member, path):
        extracted.append(member.filename)
        if len(extracted) == 2:
            job.cancel()                     # 두 번째 파일을 푸는 중에 사용자가 [취소]
        return real_extract(self, member, path)
    monkeypatch.setattr(dl.zipfile.ZipFile, "extract", extract_then_cancel)

    job.run()

    assert len(extracted) == 2                             # 남은 파일은 풀지 않았다
    assert job.last["status_text"] == "상태: 취소됨" and job.last["done"] is False
    assert not os.path.exists(str(out) + ".tmp")           # 반쯤 푼 임시 폴더 정리
    assert (out / "old.txt").read_text() == "installed"    # 기존 설치본 보존
    assert not os.path.exists(job.archive_path)            # 이번 실행이 받은 아카이브는 취소 규칙대로 지운다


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
