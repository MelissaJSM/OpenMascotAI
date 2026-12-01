# tests/test_asr_registry.py
# 필수 다운로드 Asr(0.6B) 항목 + 1.7B 선택 항목(Asr17) — 레지스트리·다운로드 배선 커버.
# 파일명/리포 리터럴은 Core/speech/asr.py와 중복이므로 정합 테스트로 단일 출처를 고정한다.
import os

from Core.manager.registry import (
    build_essential_registry,
    build_asr_optional_item,
)


def test_essential_has_asr():
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert "Asr" in items
    it = items["Asr"]
    assert it.kind == "hf_files"
    assert it.source == "ggml-org/Qwen3-ASR-0.6B-GGUF"
    assert it.files == ("Qwen3-ASR-0.6B-Q8_0.gguf",
                        "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert it.save_dir.endswith(os.path.join("Models", "Asr", "0.6b"))


def test_asr_optional_17b():
    it = build_asr_optional_item()
    assert it.key == "Asr17"
    assert it.kind == "hf_files"
    assert it.source == "ggml-org/Qwen3-ASR-1.7B-GGUF"
    assert it.save_dir.endswith(os.path.join("Models", "Asr", "1.7b"))


def test_registry_matches_core_asr_constants():
    """registry의 리터럴이 Core/speech/asr.py(로드 경로의 단일 출처)와 어긋나면 잡는다.

    registry가 Core.speech.asr을 import하면 requests가 관리 UI 기동에 딸려오므로
    (지연 import 원칙) 런타임 참조 대신 여기서 정합을 고정한다."""
    from Core.speech import asr
    essential = {i.key: i for i in build_essential_registry(system="Windows")}["Asr"]
    assert essential.source == asr.ASR_REPOS["0.6b"]
    assert essential.files == asr.model_files("0.6b")
    assert essential.save_dir == asr.model_dir("0.6b")

    opt = build_asr_optional_item()
    assert opt.source == asr.ASR_REPOS["1.7b"]
    assert opt.files == asr.model_files("1.7b")
    assert opt.save_dir == asr.model_dir("1.7b")


def test_asr_enabled_on_all_systems():
    """Asr은 OS 무관 활성 — 일괄 다운로드(essential_keys)에 항상 포함된다."""
    for system in ("Windows", "Linux"):
        item = {i.key: i for i in build_essential_registry(system=system)}["Asr"]
        assert item.enabled and item.disabled_reason == ""


# ── 다운로드 매니저 배선 ──────────────────────────────────────────────────────
class _FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


def _make_manager(tmp_path, monkeypatch):
    import Core.manager.downloads as dl
    lib = tmp_path / "Lib"
    monkeypatch.setattr(dl.server_config, "LIB_DIR", str(lib))
    monkeypatch.setattr(dl.server_config.EMOTION, "LOCATION_EMOTION", str(lib / "Emotion"))
    return dl.DownloadManager(bus=_FakeBus(), save_dir=str(tmp_path / "Models"))


def test_manager_wires_asr_as_hf_files_job(tmp_path, monkeypatch):
    from Core.manager.downloads import HfFilesJob

    mgr = _make_manager(tmp_path, monkeypatch)
    job = mgr.get("Asr")
    assert isinstance(job, HfFilesJob)
    assert job.repo_id == "ggml-org/Qwen3-ASR-0.6B-GGUF"
    assert job.files == ("Qwen3-ASR-0.6B-Q8_0.gguf",
                         "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")


def test_manager_registers_asr17_optional_job(tmp_path, monkeypatch):
    """Asr17은 잡으로만 등록 — /api/downloads/Asr17/start 단건 기동은 되지만
    essential 목록에는 없어 일괄 다운로드에서 제외된다."""
    from Core.manager.downloads import HfFilesJob

    mgr = _make_manager(tmp_path, monkeypatch)
    job = mgr.get("Asr17")
    assert isinstance(job, HfFilesJob)
    assert job.repo_id == "ggml-org/Qwen3-ASR-1.7B-GGUF"
    assert "Asr" in mgr.essential_keys()
    assert "Asr17" not in mgr.essential_keys()


def test_hf_files_job_installed_requires_all_files(tmp_path):
    from Core.manager.download_jobs import HfFilesJob

    job = HfFilesJob(_FakeBus(), "Asr", "ggml-org/Qwen3-ASR-0.6B-GGUF",
                     str(tmp_path), ("a.gguf", "b.gguf"))
    assert job.installed() is False
    (tmp_path / "a.gguf").write_text("x")
    assert job.installed() is False          # 일부만 있으면 미설치
    (tmp_path / "b.gguf").write_text("x")
    assert job.installed() is True


def test_hf_files_job_skips_download_when_installed(tmp_path, monkeypatch):
    import Core.manager.download_jobs as jobs

    bus = _FakeBus()
    job = jobs.HfFilesJob(bus, "Asr", "ggml-org/Qwen3-ASR-0.6B-GGUF",
                          str(tmp_path), ("a.gguf",))
    (tmp_path / "a.gguf").write_text("x")
    monkeypatch.setattr(jobs, "HfApi",
                        lambda: (_ for _ in ()).throw(AssertionError("네트워크 금지")))

    job.run()

    assert bus.events[-2][1]["status_text"] == "상태: 이미 설치됨"
    assert bus.events[-2][1]["done"] is True


def test_hf_files_job_downloads_only_listed_files(tmp_path, monkeypatch):
    """리포 전체(siblings)가 아니라 files에 적힌 파일만, .part→replace로 받는다."""
    import Core.manager.download_jobs as jobs

    class _F:
        def __init__(self, name, size): self.rfilename, self.size = name, size

    class _Info:
        siblings = [_F("a.gguf", 4), _F("extra.txt", 2), _F("b.gguf", 4)]

    class _Api:
        def model_info(self, repo_id, files_metadata, timeout):
            return _Info()

    fetched = []

    class _Resp:
        headers = {"Content-Length": "4"}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield b"data"
        def close(self): pass

    def fake_stream(url):
        fetched.append(url.rsplit("/", 1)[-1])
        return _Resp()

    monkeypatch.setattr(jobs, "HfApi", lambda: _Api())
    monkeypatch.setattr(jobs, "hf_hub_url",
                        lambda repo_id, filename: f"https://example.com/{filename}")
    monkeypatch.setattr(jobs, "http_get_stream", fake_stream)

    bus = _FakeBus()
    job = jobs.HfFilesJob(bus, "Asr", "repo", str(tmp_path / "d"),
                          ("a.gguf", "b.gguf"))
    job.run()

    assert fetched == ["a.gguf", "b.gguf"]   # extra.txt는 받지 않는다
    assert (tmp_path / "d" / "a.gguf").read_text() == "data"
    assert (tmp_path / "d" / "b.gguf").read_text() == "data"
    assert not list((tmp_path / "d").glob("*.part"))
    last = bus.events[-2][1]
    assert last["done"] is True and last["pct"] == 100
    assert last["received"] == 8 and last["total"] == 8


def test_hf_files_job_errors_on_missing_repo_file(tmp_path, monkeypatch):
    """리포에 없는 파일명은 조용히 건너뛰지 않고 에러로 보고한다 — 사람 말 코드 not_found(보고서 D17)."""
    import Core.manager.download_jobs as jobs

    class _Info:
        siblings = []

    class _Api:
        def model_info(self, repo_id, files_metadata, timeout):
            return _Info()

    monkeypatch.setattr(jobs, "HfApi", lambda: _Api())

    bus = _FakeBus()
    job = jobs.HfFilesJob(bus, "Asr", "repo", str(tmp_path), ("a.gguf",))
    job.run()

    assert bus.events[-2][1]["error"] and bus.events[-2][1]["error_code"] == "not_found"


# ── 기동 점검(essential_check) — hf_files 판정 ────────────────────────────────
def test_essential_check_hf_files_states(tmp_path):
    from Core.runtime.essential_check import check_essential_files

    class _It:
        key, kind, enabled = "Asr", "hf_files", True
        save_dir = str(tmp_path)
        files = ("a.gguf", "b.gguf")
        extract_dir, source = "", ""

    def _one():
        results = check_essential_files([_It()], system="Windows")
        assert len(results) == 1
        return results[0]

    assert _one().status == "missing"        # 전무
    (tmp_path / "a.gguf").write_text("x")
    r = _one()
    assert r.status == "damaged" and "b.gguf" in r.detail   # 일부만
    (tmp_path / "b.gguf").write_text("x")
    assert _one().status == "ok"             # 전부


def test_essential_has_speaker_model():
    """화자 인식 모델 — 라이브러리 탭 7번째 행. 파일명은 server_config.SPEAKER.MODEL_FILE 단일 출처."""
    import Core.runtime.server_config as server_config
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert "Speaker" in items
    it = items["Speaker"]
    assert it.kind == "hf_files"
    assert it.source == "csukuangfj/speaker-embedding-models"
    assert it.files == (server_config.SPEAKER.MODEL_FILE,)
    assert it.save_dir == server_config.SPEAKER.LOCATION_SPEAKER


def test_hf_files_job_reports_not_uploaded_when_repo_empty(tmp_path, monkeypatch):
    """리포 ID가 비어 있으면(미업로드 LoRA) 네트워크를 타지 않고 안내만 보고한다 — HfRepoJob과 같은 문구."""
    import Core.manager.download_jobs as jobs

    bus = _FakeBus()
    monkeypatch.setattr(jobs, "HfApi",
                        lambda: (_ for _ in ()).throw(AssertionError("네트워크 금지")))
    job = jobs.HfFilesJob(bus, "Lora_hiyori_Qwen38_27b_q8", "", str(tmp_path / "LLM" / "Qwen38_27b_q8"),
                          ("hiyori-qwen38_27b_q8.lora.gguf",))
    job.run()
    statuses = [p["status_text"] for t, p in bus.events if t == "download_progress"]
    assert jobs.NOT_UPLOADED_TEXT in statuses
    assert not (tmp_path / "LLM" / "Qwen38_27b_q8").exists()      # 안내만 — 폴더도 만들지 않는다
