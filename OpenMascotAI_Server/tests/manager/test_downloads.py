# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/downloads.py — 다운로드 매니저·설치 판정·latest_release 배선 커버.
# 잡 클래스 자체의 동작은 tests/manager/test_download_jobs.py에서 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import io
import json
import os
import zipfile

import pytest

import Core.manager.download_jobs as jobs
import Core.manager.downloads as dl
from Core.manager.downloads import ArchiveJob, DownloadManager, HfRepoJob
from Core.manager.registry import EssentialItem
from llamacpp.llama_release_fixture import ASSETS_13_4, asset_url, release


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


def _make_manager(tmp_path, monkeypatch, bus=None, gpus=None):
    _patch_lib_dirs(tmp_path, monkeypatch)
    return DownloadManager(bus=bus or FakeBus(), save_dir=str(tmp_path / "Models"),
                           gpus=gpus)


def _fake_latest(build="b10300", win_url=None):
    return dl.releases.LatestRelease(
        build=build,
        win_url=win_url or f"https://example.com/llama-{build}-bin-win-vulkan-x64.zip",
        linux_url=f"https://example.com/llama-{build}-bin-ubuntu-vulkan-x64.tar.gz",
        cuda_urls={"13.3": f"https://example.com/llama-{build}-bin-win-cuda-13.3-x64.zip"},
        cudart_urls={"13.3": "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip"})


def test_hf_job_passes_finite_api_timeout(tmp_path, monkeypatch):
    """허깅페이스 목록 조회도 타임아웃 없이 걸면 안 된다 — HF_API_TIMEOUT 그대로."""
    seen = {}

    class Info:
        siblings = []

    class Api:
        def model_info(self, repo_id, files_metadata, timeout):
            seen["timeout"] = timeout
            return Info()

    monkeypatch.setattr(jobs, "HfApi", lambda: Api())
    mgr = _make_manager(tmp_path, monkeypatch)
    mgr.get("Emotion").run()

    assert seen["timeout"] is jobs.HF_API_TIMEOUT
    assert jobs.HF_API_TIMEOUT == (10, 30)


def test_archive_installed_check_factory(tmp_path):
    """direct_archive 항목별 설치 판정: GptSoVits/Ffmpeg만 훅이 생기고 판정이 맞다."""
    class _It:
        def __init__(self, key, extract_dir):
            self.key = key
            self.extract_dir = extract_dir

    gpt_dir = tmp_path / "GptSoVits"
    check = dl._archive_installed_check(_It("GptSoVits", str(gpt_dir)))
    assert check is not None and check() is False
    (gpt_dir / "GPT_SoVITS" / "text").mkdir(parents=True)
    (gpt_dir / "api_v2.py").write_text("tts")
    assert check() is True

    ff_dir = tmp_path / "ffmpeg"
    check = dl._archive_installed_check(_It("Ffmpeg", str(ff_dir)))
    assert check is not None and check() is False
    ff_dir.mkdir()
    (ff_dir / "ffmpeg.exe").write_text("exe")
    assert check() is True

    assert dl._archive_installed_check(_It("Unknown", str(tmp_path))) is None


def test_manager_builds_jobs_and_snapshot(tmp_path):
    bus = FakeBus()
    mgr = DownloadManager(bus=bus, save_dir=str(tmp_path))
    snap = mgr.snapshot()
    # 필수 7 + 선택(Asr17) 1 + Qwen3.8 27B 8 + LoRA 8(히요리 × Qwen 크기 8) = 24키가 스냅샷에 존재(2026-12-02 — 1·2·3·5비트 추가)
    assert len(snap) == 24 and "LlamaCpp" in snap
    assert "Asr" in snap and "Asr17" in snap
    from Core.manager.registry import QWEN38_KEYS
    assert set(QWEN38_KEYS) <= set(snap)
    assert {f"Lora_hiyori_{k}" for k in QWEN38_KEYS} <= set(snap)


def test_manager_wires_qwen38_items_into_flat_model_folders(tmp_path):
    """Qwen3.8 27B 여덟 줄은 hf_files 잡 — 저장 위치는 크기마다 따로인 모델 폴더(본체는 폴더당 하나), 일괄(essentials)에는 들지 않고, 리포가
    정해져 있어 처음부터 받을 수 있다(available)."""
    from Core.manager.downloads import HfFilesJob
    from Core.manager.registry import QWEN38_KEYS
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    jobs = {k: mgr.get(k) for k in QWEN38_KEYS}
    for key, job in jobs.items():
        assert isinstance(job, HfFilesJob) and job.repo_id == "unsloth/Qwen3.8-27B-GGUF"
        assert job.save_dir == os.path.join(str(tmp_path), "LLM", key)
        assert job.last["available"] is True
        assert all("/" not in name for name in job.files)                 # 하위 폴더 없이 평평하게
        assert job.files[-2:] == ("mmproj-F16.gguf", "mtp-Qwen3.8-27B-Q4_0.gguf")
    assert {k: jobs[k].files[0] for k in QWEN38_KEYS if k != "Qwen38_27b_bf16"} == {
        "Qwen38_27b_q1": "Qwen3.8-27B-UD-IQ1_M.gguf", "Qwen38_27b_q2": "Qwen3.8-27B-UD-Q2_K_XL.gguf",
        "Qwen38_27b_q3": "Qwen3.8-27B-UD-Q3_K_XL.gguf", "Qwen38_27b_q4": "Qwen3.8-27B-UD-Q4_K_XL.gguf",
        "Qwen38_27b_q5": "Qwen3.8-27B-UD-Q5_K_XL.gguf", "Qwen38_27b_q6": "Qwen3.8-27B-UD-Q6_K_XL.gguf",
        "Qwen38_27b_q8": "Qwen3.8-27B-UD-Q8_K_L.gguf"}
    assert jobs["Qwen38_27b_bf16"].files[:2] == ("Qwen3.8-27B-BF16-00001-of-00002.gguf", "Qwen3.8-27B-BF16-00002-of-00002.gguf")
    assert not [k for k in mgr.essential_keys() if k.startswith("Qwen38_")]


def _fake_qwen_repo(monkeypatch, names):
    """Qwen3.8 리포 흉내 — names의 파일(크기 4)만 있다. 받은 경로(hf_hub_url filename)를 돌려준다."""
    class Sibling:
        def __init__(self, name): self.rfilename, self.size = name, 4

    class Info:
        siblings = [Sibling(n) for n in names]

    class Api:
        def model_info(self, repo_id, files_metadata, timeout): return Info()

    asked = []
    monkeypatch.setattr(jobs, "HfApi", lambda: Api())
    monkeypatch.setattr(jobs, "hf_hub_url", lambda repo_id, filename: asked.append(filename) or f"http://x/{filename}")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url, headers=None: _Resp(b"gguf"))
    return asked


_QWEN_REPO_FILES = [
    ".gitattributes", "README.md", "Qwen3.8-27B-UD-Q4_K_XL.gguf", "Qwen3.8-27B-UD-Q6_K_XL.gguf", "Qwen3.8-27B-UD-Q8_K_L.gguf",
    "BF16/Qwen3.8-27B-BF16-00001-of-00002.gguf", "BF16/Qwen3.8-27B-BF16-00002-of-00002.gguf",
    "mmproj-BF16.gguf", "mmproj-F16.gguf", "MTP/mtp-Qwen3.8-27B-Q4_0.gguf",
]


def test_qwen38_job_takes_subfolder_files_into_one_flat_folder(tmp_path, monkeypatch):
    """16비트 줄 — 리포의 BF16/·MTP/ 하위 폴더에서 받아 모델 폴더 바로 아래에 둔다. 받은 폴더는 대화 모델 탭 목록에서 고를 수 있어야 한다
    (본체 = 첫 조각, mmproj·MTP 자동 배정 — autoselect)."""
    from Core.LlamaCpp.autoselect import describe_model_folder
    asked = _fake_qwen_repo(monkeypatch, _QWEN_REPO_FILES)
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    job = mgr.get("Qwen38_27b_bf16")
    job.run()

    assert asked == ["BF16/Qwen3.8-27B-BF16-00001-of-00002.gguf", "BF16/Qwen3.8-27B-BF16-00002-of-00002.gguf",
                     "mmproj-F16.gguf", "MTP/mtp-Qwen3.8-27B-Q4_0.gguf"]
    folder = os.path.join(str(tmp_path), "LLM", "Qwen38_27b_bf16")
    assert sorted(os.listdir(folder)) == sorted(job.files)
    assert job.last["done"] is True and job.last["installed"] is True and job.last["size_bytes"] == 16
    picked = describe_model_folder(folder)
    assert picked["status"] == "ok" and picked["model_file"] == "Qwen3.8-27B-BF16-00001-of-00002.gguf"
    assert os.path.basename(picked["mmproj"]) == "mmproj-F16.gguf"
    assert os.path.basename(picked["mtp"]) == "mtp-Qwen3.8-27B-Q4_0.gguf" and picked["loras"] == []


def test_qwen38_job_without_a_listed_file_is_not_found(tmp_path, monkeypatch):
    """리포에서 고른 경로가 사라졌으면(파일 이름·폴더가 바뀜) 아무것도 받지 않고 not_found — 본체만 받고 '완료'라 하지 않는다."""
    asked = _fake_qwen_repo(monkeypatch, [n for n in _QWEN_REPO_FILES if not n.startswith("MTP/")])
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    job = mgr.get("Qwen38_27b_q4")
    job.run()
    assert job.last["error_code"] == "not_found" and asked == []
    assert not os.path.exists(os.path.join(str(tmp_path), "LLM", "Qwen38_27b_q4", "Qwen3.8-27B-UD-Q4_K_XL.gguf"))


def test_manager_wires_lora_items_as_hf_files_jobs_into_model_folders(tmp_path):
    """LoRA 잡은 hf_files이고 저장 위치가 해당 모델 폴더 — LLM 탭 LoRA 드롭다운이 그 폴더만 보기 때문."""
    from Core.manager.downloads import HfFilesJob
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    job = mgr.get("Lora_hiyori_Qwen38_27b_q8")
    assert isinstance(job, HfFilesJob)
    assert job.save_dir == os.path.join(str(tmp_path), "LLM", "Qwen38_27b_q8")
    assert job.files == ("hiyori-qwen38_27b_q8.lora.gguf",)
    assert not [k for k in mgr.essential_keys() if k.startswith("Lora_")]   # 일괄(essentials)에서 제외


def _fake_lora_repo(monkeypatch, names, asked=None):
    """캐릭터 LoRA 리포 흉내 — names의 파일(크기 4)만 있다. 받은 리포 경로는 asked에 쌓는다."""
    class Sibling:
        def __init__(self, name): self.rfilename, self.size = name, 4

    class Info:
        siblings = [Sibling(n) for n in names]

    class Api:
        def model_info(self, repo_id, files_metadata, timeout): return Info()

    record = asked if asked is not None else []
    monkeypatch.setattr(jobs, "HfApi", lambda: Api())
    monkeypatch.setattr(jobs, "hf_hub_url", lambda repo_id, filename: record.append(filename) or f"http://x/{filename}")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url, headers=None: _Resp(b"lora"))


def test_lora_job_downloads_repo_file_under_registered_name(tmp_path, monkeypatch):
    """리포 ID만 채우면 받을 수 있어야 한다 — 리포 파일 이름이 등록 규칙과 달라도 이 캐릭터의 Qwen용 *.lora.gguf를 골라 등록 이름으로
    둔다. 한 파일을 크기마다 따로인 줄이 각자 자기 모델 폴더에 받는다(LoRA는 같은 모델이면 크기와 상관없이 맞는다)."""
    import Core.manager.registry as registry
    assert registry.LORA_REPOS["hiyori"] == "MelissaJ/hiyori_qwen38_27b_gguf-GGUF"
    asked = []
    _fake_lora_repo(monkeypatch, [".gitattributes", "hiyori_qwen38_27b_gguf.lora.gguf"], asked)
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    for key, size_key in (("Lora_hiyori_Qwen38_27b_q8", "Qwen38_27b_q8"), ("Lora_hiyori_Qwen38_27b_q4", "Qwen38_27b_q4")):
        job = mgr.get(key)
        job.run()
        saved = os.path.join(str(tmp_path), "LLM", size_key, f"hiyori-{size_key.lower()}.lora.gguf")
        assert open(saved, "rb").read() == b"lora" and job.last["done"] is True
        assert job.last["installed"] is True and job.last["size_bytes"] == 4
    assert asked == ["hiyori_qwen38_27b_gguf.lora.gguf"] * 2


def test_lora_job_never_takes_another_characters_lora(tmp_path, monkeypatch):
    """리포에 다른 캐릭터의 LoRA만 있으면 받지 않는다(not_found) — 말투가 다른 캐릭터로 바뀌지 않게."""
    _fake_lora_repo(monkeypatch, ["lucia_qwen38_27b_gguf.lora.gguf"])
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url, headers=None: pytest.fail("고를 파일이 없으면 받지 않는다"))
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    job = mgr.get("Lora_hiyori_Qwen38_27b_q8")
    job.run()
    assert job.last["error_code"] == "not_found"
    assert not os.path.exists(os.path.join(str(tmp_path), "LLM", "Qwen38_27b_q8", "hiyori-qwen38_27b_q8.lora.gguf"))


def test_snapshot_refresh_reports_installed_and_size(tmp_path, monkeypatch):
    """/api/state용 스냅샷은 쉬는 잡의 설치 여부·용량을 파일 시스템으로 다시 본다(R3·웹 U5)."""
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path / "Models"))
    snap = mgr.snapshot(refresh=True)
    assert snap["GptSoVits"]["installed"] is False and snap["GptSoVits"]["size_bytes"] == 722334988
    assert snap["Emotion"]["installed"] is False and snap["LlamaCpp"]["installed"] is False
    assert all(isinstance(p["installed"], bool) for p in snap.values() if not p["disabled"])

    gpt = lib / "GptSoVits"
    (gpt / "GPT_SoVITS" / "text").mkdir(parents=True)
    (gpt / "api_v2.py").write_text("tts")
    emo = lib / "Emotion"
    emo.mkdir(parents=True)
    for name, data in (("model.onnx", b"m" * 10), ("tokenizer.json", b"t" * 3), ("config.json", b"c")):
        (emo / name).write_bytes(data)
    model_dir = tmp_path / "Models" / "LLM" / "Qwen38_27b_q8"
    model_dir.mkdir(parents=True)
    (model_dir / "Qwen3.8-27B-UD-Q8_K_L.gguf").write_bytes(b"g" * 7)
    (model_dir / "mmproj-F16.gguf").write_bytes(b"p" * 2)
    (model_dir / "mtp-Qwen3.8-27B-Q4_0.gguf").write_bytes(b"m" * 1)
    (model_dir / "hiyori-qwen38_27b_q8.lora.gguf").write_bytes(b"l" * 100)   # LoRA는 모델 용량에 넣지 않는다

    snap = mgr.snapshot(refresh=True)
    assert snap["GptSoVits"]["installed"] is True
    assert snap["Emotion"]["installed"] is True and snap["Emotion"]["size_bytes"] == 14
    assert snap["Qwen38_27b_q8"]["installed"] is True and snap["Qwen38_27b_q8"]["size_bytes"] == 10
    assert snap["Lora_hiyori_Qwen38_27b_q8"]["installed"] is True
    assert mgr.snapshot()["Qwen38_27b_q8"]["installed"] is True       # 다시 보지 않아도 마지막 값은 남는다


def test_hf_repo_job_cancel_never_touches_files_it_did_not_create(tmp_path):
    """모델(HfRepoJob) 취소는 이번 실행이 만든 .part만 지운다 — 설치본·LoRA·다른 잡의 조각은 그대로다(보고서 D2).

    예전엔 LoRA 완성본만 남기고 폴더를 비웠다 — 받은 적 없는 이번 실행에서 취소하면 아무것도 지우지 않는다."""
    job = HfRepoJob(FakeBus(), "Custom_model", "org/x", str(tmp_path))
    os.makedirs(job.save_dir, exist_ok=True)
    names = ["core.gguf", "mmproj.gguf", "hiyori-qwen38_27b_q8.lora.gguf", "other-model.lora.gguf.part"]
    for name in names:
        with open(os.path.join(job.save_dir, name), "w") as f:
            f.write("x")

    job._on_cancelled()

    assert sorted(os.listdir(job.save_dir)) == sorted(names)


def test_snapshot_payloads_share_one_key_set(tmp_path):
    """행마다 필드가 다르면 프런트가 .get 방어를 강요당한다 — 키 집합을 균질하게 유지.
    error_code(D17)·available·installed·size_bytes(R3, 웹 W2 U5)·tech·tech_i18n(상태 줄의 원문, 스펙 2026-10-13 §6-2)도
    모든 행에 같이 실린다."""
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    key_sets = {frozenset(payload) for payload in mgr.snapshot().values()}

    assert len(key_sets) == 1
    assert {"key", "running", "done", "error", "error_code", "tech", "tech_i18n", "pct", "received", "total",
            "speed_bps", "eta_s", "status_text", "status_text_i18n", "disabled",
            "available", "installed", "size_bytes"} == set(next(iter(key_sets)))


# ──────────────────────────────────────────────────────────────────────────────
# llama.cpp latest_release 배선
# ──────────────────────────────────────────────────────────────────────────────
def _llama_job(tmp_path, monkeypatch, bus=None, latest=None):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    monkeypatch.setattr(dl.releases, "fetch_latest_release",
                        lambda timeout=5.0: latest or _fake_latest())
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    return mgr, mgr.get("LlamaCpp")


def test_latest_release_job_is_wired_with_provider_and_hooks(tmp_path, monkeypatch):
    _, job = _llama_job(tmp_path, monkeypatch)
    assert isinstance(job, ArchiveJob)
    assert job.url == "" and job.extract_dir == ""
    assert job.url_provider is not None and job.on_complete is not None
    assert job.already_installed is not None
    assert job.save_dir == str(tmp_path / "Lib" / "LlamaCpp")


def test_latest_release_job_resolves_url_per_os(tmp_path, monkeypatch):
    _, job = _llama_job(tmp_path, monkeypatch)
    assert job.url_provider() == "https://example.com/llama-b10300-bin-win-vulkan-x64.zip"
    monkeypatch.setattr(dl.platform, "system", lambda: "Linux")
    assert job.url_provider().endswith("llama-b10300-bin-ubuntu-vulkan-x64.tar.gz")


def test_latest_release_fetch_failure_reports_status(tmp_path, monkeypatch):
    def boom(timeout=5.0):
        raise OSError("offline")
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    monkeypatch.setattr(dl.releases, "fetch_latest_release", boom)
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: pytest.fail("조회 실패 시 다운로드하면 안 됨"))

    mgr.get("LlamaCpp").run()

    assert "받을 버전을 확인하지 못했습니다" in bus.events[-1][1]["status_text"]


def test_latest_release_installs_immediately_and_cleans_old(tmp_path, monkeypatch):
    """다운로드 완료 즉시 해제 + 원본 삭제 + 구버전 정리 + 설치 빌드 표시."""
    bus = FakeBus()
    mgr, job = _llama_job(tmp_path, monkeypatch, bus)
    save_dir = job.save_dir
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: _Resp(_zip_bytes({"llama-server.exe": "new exe"})))

    job.run()

    exe = os.path.join(save_dir, "bin", "win-vulkan-b10300", "llama-server.exe")
    assert os.path.isfile(exe)                      # 즉시 해제됨
    assert not os.path.exists(old)                  # 구버전 정리
    assert not os.path.exists(
        os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip"))   # 원본 삭제
    assert "설치 완료" in bus.events[-1][1]["status_text"]
    assert mgr.llama_installed_build() == "b10300"


def test_latest_release_holds_install_when_build_not_recognized(tmp_path, monkeypatch):
    """받은 파일이 스캔에 안 잡히면(자산 접두어 변경 등) 구버전을 지우지 않는다."""
    bus = FakeBus()
    renamed = "https://example.com/renamed-b10300-bin-win-vulkan-x64.zip"
    _, job = _llama_job(tmp_path, monkeypatch, bus,
                        latest=_fake_latest(win_url=renamed))
    save_dir = job.save_dir
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: _Resp(_zip_bytes({"llama-server.exe": "new exe"})))

    job.run()

    assert os.path.exists(old)                                  # 구버전 보존
    assert not os.path.isdir(os.path.join(save_dir, "bin"))     # 해제도 하지 않는다
    last = bus.events[-1][1]
    assert "설치를 미뤘습니다" in last["status_text"] and "'자세히'" in last["status_text"]
    assert last["tech"].startswith("expected build 'b10300', found ") and last["tech_i18n"] is None   # 미룬 까닭 원문


def test_latest_release_holds_install_when_archive_corrupt(tmp_path, monkeypatch):
    """빌드명은 맞지만 열리지 않는 다운로드는 설치를 보류하고 구버전을 지키다.

    (Ui/download_controller.py 시절 test_on_complete_skips_cleanup_when_archive_corrupt
     이식 — archive_readable 가드가 유일하게 뮤테이션에서 살아남던 지점이다.)"""
    bus = FakeBus()
    _, job = _llama_job(tmp_path, monkeypatch, bus)
    save_dir = job.save_dir
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    # 파일명은 최신 빌드지만 내용이 zip이 아니다 → find_installed는 인식하되
    # archive_readable이 False라 설치 단계로 넘어가면 안 된다.
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(b"not a zip"))

    job.run()

    corrupt = os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip")
    assert os.path.exists(corrupt)                              # 받은 파일은 남는다
    assert os.path.exists(old)                                  # 구버전 보존
    assert not os.path.isdir(os.path.join(save_dir, "bin"))     # 해제도 하지 않는다
    last = bus.events[-1][1]
    assert "설치를 미뤘습니다" in last["status_text"]
    assert last["tech"] == "expected build 'b10300', found 'b10300'; unreadable: llama-b10300-bin-win-vulkan-x64.zip"


def test_latest_release_keeps_archive_when_install_fails(tmp_path, monkeypatch):
    """가드는 통과했지만 해제가 실패하면 아카이브를 남기고 재시도 안내를 띄운다."""
    bus = FakeBus()
    _, job = _llama_job(tmp_path, monkeypatch, bus)
    save_dir = job.save_dir
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    # 열리지만 llama-server가 없는 zip → install_from_archive 실패
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: _Resp(_zip_bytes({"README.md": "no server"})))

    job.run()

    assert os.path.exists(
        os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip"))   # 아카이브 보존
    assert os.path.exists(old)                                           # 구버전 보존
    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 압축을 풀지 못했습니다 — 서버를 켤 때 다시 시도합니다"
    assert last["tech_i18n"]["tpl"] == "{0}: {1}" and isinstance(last["tech_i18n"]["args"][1], dict)   # 우리 진단 — 번역됨
    # 풀지 못했으면 완료가 아니다 — 줄은 '실패', 일괄 받기 요약도 "모두 완료"가 아니다(점검 2026-11-17 S-4)
    from Core.manager.routes.downloads import batch_outcome
    assert last["done"] is False and last["error"] == "RuntimeError" and last["running"] is False
    assert batch_outcome(job) == "unknown"


def _bad_crc_zip() -> bytes:
    """목록은 열리지만(archive_readable 통과) 내용이 깨진 zip — 풀 때 CRC 불일치로 드러난다."""
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_STORED) as zf:
        zf.writestr("llama-server.exe", "server-binary-bytes")
    return buf.getvalue().replace(b"server-binary-bytes", b"server-BROKEN-bytes", 1)


def test_latest_release_corrupt_archive_is_removed_and_retry_downloads_again(tmp_path, monkeypatch):
    """받다가 내용이 깨진 아카이브(크기 같음·목록은 열림)는 풀기 실패 뒤 지운다 — 실패로 보이고, [다시 시도]가 그 파일을
    다시 쓰지 않고 새로 받아 설치한다(점검 2026-11-17 S-4 — 예전엔 같은 파일을 다시 써서 같은 실패가 되풀이됐고 줄은 완료로 보였다)."""
    from Core.manager.routes.downloads import batch_outcome
    bus = FakeBus()
    mgr, job = _llama_job(tmp_path, monkeypatch, bus)
    good = _zip_bytes({"llama-server.exe": "server-binary-bytes"})
    served = [_bad_crc_zip(), good]
    hits = []

    def fake(url):
        hits.append(url)
        return _Resp(served[len(hits) - 1])
    monkeypatch.setattr(jobs, "http_get_stream", fake)

    job.run()

    archive = os.path.join(job.save_dir, "llama-b10300-bin-win-vulkan-x64.zip")
    last = bus.events[-1][1]
    assert not os.path.exists(archive)                                    # 손상본은 지웠다
    assert last["done"] is False and last["error_code"] == "verify_failed"
    assert last["status_text"] == "상태: 받은 파일이 올바르지 않습니다 — 다시 시도하세요"
    assert batch_outcome(job) == "verify_failed"

    job.run()                                                             # [다시 시도]

    assert len(hits) == 2                                                 # 새로 받았다
    assert mgr.llama_installed_build() == "b10300"
    last = bus.events[-1][1]
    assert last["done"] is True and last["error"] is None and batch_outcome(job) is None


def test_latest_release_deferred_install_is_not_reported_as_done(tmp_path, monkeypatch):
    """설치를 미룬 실행(받은 파일이 열리지 않음)도 완료가 아니다 — 실패로 보이고 일괄 받기 요약에 잡힌다(점검 S-4)."""
    from Core.manager.routes.downloads import batch_outcome
    bus = FakeBus()
    _, job = _llama_job(tmp_path, monkeypatch, bus)
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(b"not a zip"))

    job.run()

    last = bus.events[-1][1]
    assert "설치를 미뤘습니다" in last["status_text"]
    assert last["done"] is False and last["error_code"] == "verify_failed"
    assert batch_outcome(job) == "verify_failed"


def test_latest_release_skips_download_when_build_installed(tmp_path, monkeypatch):
    """확정된 최신 빌드가 이미 해제되어 있으면 재다운로드하지 않는다 (수백 MB 절약)."""
    bus = FakeBus()
    _, job = _llama_job(tmp_path, monkeypatch, bus)
    exe = os.path.join(job.save_dir, "bin", "win-vulkan-b10300", "llama-server.exe")
    os.makedirs(os.path.dirname(exe))
    with open(exe, "w", encoding="utf-8") as f:
        f.write("exe")
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: pytest.fail("재다운로드가 일어나면 안 됨"))

    job.run()

    assert bus.events[-1][1]["status_text"] == "상태: 이미 설치됨 (최신 버전)"


def test_unextracted_archive_of_same_build_does_not_skip(tmp_path, monkeypatch):
    """빌드는 같아도 해제되지 않은 아카이브만 있으면 설치 완료가 아니다
    (already_installed의 exe_path 조건을 직접 검증)."""
    bus = FakeBus()
    _, job = _llama_job(tmp_path, monkeypatch, bus)
    os.makedirs(job.save_dir, exist_ok=True)
    with zipfile.ZipFile(
            os.path.join(job.save_dir, "llama-b10300-bin-win-vulkan-x64.zip"), "w") as zf:
        zf.writestr("llama-server.exe", "exe")
    called = []

    def fake_stream(url):
        called.append(url)
        return _Resp(_zip_bytes({"llama-server.exe": "exe"}))
    monkeypatch.setattr(jobs, "http_get_stream", fake_stream)

    job.run()

    assert called                                    # 스킵 없이 다운로드 진행
    assert "이미 설치됨" not in bus.events[-1][1]["status_text"]


def test_llama_installed_build_is_none_when_archive_only(tmp_path, monkeypatch):
    """아카이브만 있는 상태(미해제)는 설치됨이 아니다."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    save_dir = lib / "LlamaCpp"
    save_dir.mkdir(parents=True)
    with zipfile.ZipFile(save_dir / "llama-b10245-bin-win-vulkan-x64.zip", "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path / "Models"))

    assert mgr.llama_installed_build() is None
    assert mgr.llama_installed_builds()["vulkan"] is None


def test_llama_installed_build_reports_older_install_under_pending_archive(tmp_path, monkeypatch):
    """신버전 아카이브를 받아둔 상태여도 표시는 실제로 쓸 수 있는 구버전 해제본이다.

    (find_installed는 아카이브만 있는 신버전을 최고 빌드로 보므로, 표시용 조회가
    find_installed_exe를 안 쓰면 멀쩡한 설치가 "미설치"로 사라진다.)
    """
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    save_dir = lib / "LlamaCpp"
    (save_dir / "bin" / "win-vulkan-b10100").mkdir(parents=True)
    (save_dir / "bin" / "win-vulkan-b10100" / "llama-server.exe").write_text("exe")
    with zipfile.ZipFile(save_dir / "llama-b10300-bin-win-vulkan-x64.zip", "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path / "Models"))

    assert mgr.llama_installed_build() == "b10100"
    assert mgr.llama_installed_builds()["vulkan"] == "b10100"


def test_llama_installed_builds_cuda_reports_older_install_under_pending_archive(tmp_path, monkeypatch):
    """CUDA 행도 같다 — 신 아카이브 대기 중에도 설치된 구버전 CUDA를 보고한다."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    save_dir = lib / "LlamaCpp"
    installed = save_dir / "bin" / "win-cuda-13.3-b10100"
    installed.mkdir(parents=True)
    (installed / "llama-server.exe").write_text("exe")
    (installed / "cudart64_13.dll").write_text("rt")
    with zipfile.ZipFile(save_dir / "llama-b10300-bin-win-cuda-13.3-x64.zip", "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path / "Models"))

    builds = mgr.llama_installed_builds()
    assert builds["cuda"] == "b10100" and builds["cuda_version"] == "13.3"


# ──────────────────────────────────────────────────────────────────────────────
# 매니저 배선
# ──────────────────────────────────────────────────────────────────────────────
def test_manager_maps_kinds_to_job_classes(tmp_path, monkeypatch):
    mgr = _make_manager(tmp_path, monkeypatch)
    assert isinstance(mgr.get("LlamaCpp"), ArchiveJob)
    assert isinstance(mgr.get("GptSoVits"), ArchiveJob)
    assert isinstance(mgr.get("Emotion"), HfRepoJob)
    assert mgr.get("Router") is None          # 검색분류 라우터 퇴역(2026-09-02)
    assert mgr.get("Emotion").repo_id == "MelissaJ/koelectra-emotion-7-emotion-base-onnx"
    assert mgr.get("GptSoVits").extract_dir == str(tmp_path / "Lib" / "GptSoVits")


def test_manager_wires_installed_check_for_direct_archives(tmp_path, monkeypatch):
    """direct_archive 잡에 설치 판정 훅이 실제로 걸려야 한다 (배선 누락 가드)."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path / "Models"))

    gpt = mgr.get("GptSoVits")
    assert gpt.already_installed is not None and gpt.already_installed() is False
    (lib / "GptSoVits" / "GPT_SoVITS" / "text").mkdir(parents=True)
    (lib / "GptSoVits" / "api_v2.py").write_text("tts")
    assert gpt.already_installed() is True

    ff = mgr.get("Ffmpeg")
    assert ff.already_installed is not None and ff.already_installed() is False
    (lib / "ffmpeg").mkdir(parents=True)
    (lib / "ffmpeg" / "ffmpeg.exe").write_text("exe")
    assert ff.already_installed() is True


def test_every_enabled_direct_archive_gets_installed_check():
    """새 direct_archive 키가 훅 없이 추가되면 여기서 잡힌다."""
    from Core.manager.registry import build_essential_registry
    for item in build_essential_registry(system="Windows"):
        if item.kind == "direct_archive" and item.enabled:
            assert dl._archive_installed_check(item) is not None, item.key


def test_direct_archive_installed_text_omits_version_claim(tmp_path, monkeypatch):
    """존재 판정뿐인 해제형은 '(최신 버전)'을 주장하면 안 된다."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    lib = _patch_lib_dirs(tmp_path, monkeypatch)
    (lib / "GptSoVits" / "GPT_SoVITS" / "text").mkdir(parents=True)
    (lib / "GptSoVits" / "api_v2.py").write_text("tts")
    bus = FakeBus()
    mgr = DownloadManager(bus=bus, save_dir=str(tmp_path / "Models"))
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: pytest.fail("설치된 상태에서 다운로드하면 안 됨"))

    mgr.get("GptSoVits").run()

    assert bus.events[-1][1]["status_text"] == "상태: 이미 설치됨"


def test_manager_skips_unknown_kind(tmp_path, monkeypatch):
    """미지의 kind는 조용히 HF로 오분류되지 않고 건너뛴다."""
    monkeypatch.setattr(dl, "build_essential_registry",
                        lambda *a, **k: [EssentialItem(key="Mystery", kind="mystery",
                                                       source="x", save_dir=str(tmp_path))])
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))

    assert "Mystery" not in mgr.jobs


def test_disabled_job_is_noop_and_excluded_from_batch(tmp_path, monkeypatch):
    """비활성 항목(리눅스의 ffmpeg)은 기동 불가 + 사유 표시 + 일괄 목록 제외."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Linux")
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    job = mgr.get("Ffmpeg")

    assert job.disabled is True and job.last["disabled"] is True
    assert "윈도우 전용" in job.last["status_text"]

    job.run()

    assert bus.events == []                          # 이벤트조차 내지 않는다
    assert "Ffmpeg" not in mgr.essential_keys()      # 일괄 다운로드 자동 제외


def test_cancel_all_targets_running_jobs_only(tmp_path, monkeypatch):
    """유휴 잡에 취소를 걸면 상태 라벨만 오염된다 — running인 잡만 건드린다."""
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    mgr.get("GptSoVits").running = True

    mgr.cancel_all()

    assert mgr.get("GptSoVits").cancelled() is True
    assert mgr.get("Emotion").cancelled() is False
    assert mgr.get("Qwen38_27b_q8").cancelled() is False
    # 패널 종료 취소는 받다 만 .part를 남긴다 — 다음 실행이 이어받는다(보고서 D17)
    assert mgr.get("GptSoVits").keeps_partial() is True


def test_user_cancel_discards_partial(tmp_path, monkeypatch):
    """[취소] 버튼(사용자 취소)은 받던 조각을 지우는 쪽이다(D2와 일관) — 패널 종료와 구분한다."""
    mgr = _make_manager(tmp_path, monkeypatch, FakeBus())
    job = mgr.get("GptSoVits")
    job.running = True
    mgr.cancel("GptSoVits")
    assert job.cancelled() is True and job.keeps_partial() is False


def test_manager_cancel_respects_jobs_that_refuse(tmp_path, monkeypatch):
    """취소를 더는 받지 않는 잡(예: 준비가 끝난 서버 업데이트)은 "취소 중…"을 보고하지도, 플래그를 세우지도 않는다."""
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    job = mgr.get("GptSoVits")
    job.running = True
    job.cancellable = lambda: False
    mgr.cancel("GptSoVits")
    assert job.cancelled() is False and bus.events == []


def test_cancel_ignores_idle_job(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)

    mgr.cancel("Emotion")

    assert bus.events == []                          # 유휴 잡은 보고도 하지 않는다
    assert mgr.get("Emotion").cancelled() is False


def test_manager_cancel_marks_running_job(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr = _make_manager(tmp_path, monkeypatch, bus)
    job = mgr.get("GptSoVits")
    job.running = True

    mgr.cancel("GptSoVits")

    assert job.cancelled() is True
    assert "취소 중" in bus.events[-1][1]["status_text"]


# ──────────────────────────────────────────────────────────────────────────────
# llama.cpp (CUDA) 잡 (스펙 2026-09-07 §3-5)
# ──────────────────────────────────────────────────────────────────────────────
NV_GPU = {"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
          "gpu_driver_raw": (581 << 22), "gpu_uuid": "u"}


def _cuda_job(tmp_path, monkeypatch, bus=None, latest=None):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    monkeypatch.setattr(dl.releases, "fetch_latest_release",
                        lambda timeout=5.0: latest or _fake_latest())
    mgr = _make_manager(tmp_path, monkeypatch, bus, gpus=[NV_GPU])
    return mgr, mgr.get("LlamaCppCuda")


def _cuda_body(exe="cuda exe"):
    return _zip_bytes({"llama-server.exe": exe, "ggml-cuda.dll": "dll"})


def _cudart():
    return _zip_bytes({"cudart64_13.dll": "rt", "cublas64_13.dll": "blas"})


def _serve(monkeypatch, table: dict, hits: list):
    def fake(url):
        hits.append(url)
        return _Resp(table[url])
    monkeypatch.setattr(jobs, "http_get_stream", fake)


def test_cuda_job_is_disabled_without_nvidia(tmp_path, monkeypatch):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    mgr = _make_manager(tmp_path, monkeypatch, gpus=[])
    job = mgr.get("LlamaCppCuda")
    assert job.disabled and "NVIDIA GPU 없음" in job.last["status_text"]
    assert "LlamaCppCuda" not in mgr.essential_keys()


def test_llama_update_nvidia_row_needs_nvidia_files_in_the_release(tmp_path, monkeypatch):
    """다운로드 탭 NVIDIA 줄의 '새 버전 있음'(llama_update_payload cuda)은 기동 점검이 찾은 릴리스에 이 PC의 CUDA 줄 본체와 cudart가 다 있을
    때만 — 다운로드 잡이 클릭 때 고르는 규칙(cuda_version_for)과 같다. 업로드가 덜 끝난 나이틀리(NVIDIA 파일 없음·본체만 있음)에서는 꺼 둔다
    ([업데이트]가 '받을 수 있는 버전을 찾지 못했습니다'로 끝나지 않게). 이 PC가 NVIDIA 줄을 받지 않으면(그래픽카드 없음) 늘 False."""
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    mgr = _make_manager(tmp_path, monkeypatch, gpus=[NV_GPU])
    builds = {"vulkan": "b10000", "cuda": "b10000", "cuda_version": "13.3"}
    assert mgr.llama_update_payload(builds) == {"checked": False, "latest": None, "vulkan": False, "cuda": False}
    mgr.remember_llama_latest(_fake_latest("b10300"))                               # 13.3 본체·cudart 둘 다 있다
    assert mgr.llama_update_payload(builds) == {"checked": True, "latest": "b10300", "vulkan": True, "cuda": True}
    mgr.remember_llama_latest(dl.releases.LatestRelease(build="b10400", win_url="w", linux_url="l"))   # NVIDIA 파일이 아직 없다
    assert mgr.llama_update_payload(builds) == {"checked": True, "latest": "b10400", "vulkan": True, "cuda": False}
    body_only = dl.releases.LatestRelease(build="b10500", win_url="w", linux_url="l", cuda_urls={"13.4": "body"})
    mgr.remember_llama_latest(body_only)                                           # 본체만 있고 cudart가 없다
    assert mgr.llama_update_payload(builds)["cuda"] is False
    mgr.remember_llama_latest(None)                                                # 조회 실패 — 점검은 끝났다
    assert mgr.llama_update_payload(builds) == {"checked": True, "latest": None, "vulkan": False, "cuda": False}
    plain = _make_manager(tmp_path / "plain", monkeypatch, gpus=[])
    plain.remember_llama_latest(_fake_latest("b10300"))
    assert plain.llama_update_payload(builds) == {"checked": True, "latest": "b10300", "vulkan": True, "cuda": False}


def test_cuda_job_downloads_body_then_cudart_and_installs(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr, job = _cuda_job(tmp_path, monkeypatch, bus)
    assert isinstance(job, jobs.CudaReleaseJob)
    hits = []
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, hits)

    job.run()

    assert [h.rsplit("/", 1)[-1] for h in hits] == [
        "llama-b10300-bin-win-cuda-13.3-x64.zip", "cudart-llama-bin-win-cuda-13.3-x64.zip"]
    bin_dir = os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300")
    assert os.path.isfile(os.path.join(bin_dir, "llama-server.exe"))
    assert os.path.isfile(os.path.join(bin_dir, "cudart64_13.dll"))
    assert not os.path.exists(os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip"))
    assert os.path.isfile(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip"))
    assert "설치 완료" in bus.events[-1][1]["status_text"]
    builds = mgr.llama_installed_builds()
    assert builds["cuda"] == "b10300" and builds["cuda_version"] == "13.3"
    assert builds["vulkan"] is None


def _real_latest(monkeypatch, tag, names):
    """실제 자산 이름 목록(llama_release_fixture)을 실제 파서(releases.fetch_latest_release)로 읽은 결과."""
    payload = json.dumps([release(tag, names)]).encode("utf-8")

    class _Body(io.BytesIO):
        def __enter__(self): return self
        def __exit__(self, *args): return False

    monkeypatch.setattr("urllib.request.urlopen", lambda req, timeout=None: _Body(payload))
    return dl.releases.fetch_latest_release()


def _complete_cuda_install(save_dir, folder):
    """exe + cudart DLL까지 갖춘 CUDA 해제본 폴더를 만든다(개발 PC의 win-cuda-13.3-b10903 모양)."""
    d = os.path.join(save_dir, "bin", folder)
    os.makedirs(d)
    for name in ("llama-server.exe", "cudart64_13.dll"):
        with open(os.path.join(d, name), "w") as f:
            f.write("old")
    return d


def test_cuda_job_takes_13_4_from_real_release_and_replaces_13_3(tmp_path, monkeypatch):
    """실제 b11312 자산(Windows x64 CUDA는 12.4·13.4뿐)에서 13 줄은 13.4를 받는다 — 예전 13.3 고정은 여기서
    "자산이 없습니다"로 끝났다. 기존 13.3 설치본·13.3 cudart는 유효한 13.4 설치가 끝난 뒤 정리된다(계획 S5)."""
    bus = FakeBus()
    latest = _real_latest(monkeypatch, "b11312", ASSETS_13_4)
    mgr, job = _cuda_job(tmp_path, monkeypatch, bus, latest=latest)
    old = _complete_cuda_install(job.save_dir, "win-cuda-13.3-b10903")
    old_rt = os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip")
    with open(old_rt, "wb") as f:
        f.write(_cudart())
    assert mgr.llama_installed_builds()["cuda_version"] == "13.3"     # 받기 전: 기존 설치본 그대로 인식
    hits = []
    _serve(monkeypatch, {
        asset_url("b11312", "llama-b11312-bin-win-cuda-13.4-x64.zip"): _cuda_body(),
        asset_url("b11312", "cudart-llama-bin-win-cuda-13.4-x64.zip"): _cudart(),
    }, hits)

    job.run()

    assert [h.rsplit("/", 1)[-1] for h in hits] == [
        "llama-b11312-bin-win-cuda-13.4-x64.zip", "cudart-llama-bin-win-cuda-13.4-x64.zip"]
    assert "설치 완료" in bus.events[-1][1]["status_text"]
    assert os.path.isfile(os.path.join(job.save_dir, "bin", "win-cuda-13.4-b11312", "cudart64_13.dll"))
    assert not os.path.exists(old) and not os.path.exists(old_rt)
    assert os.path.isfile(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.4-x64.zip"))
    builds = mgr.llama_installed_builds()
    assert builds["cuda"] == "b11312" and builds["cuda_version"] == "13.4"


def test_cuda_job_skips_when_latest_13_4_build_installed(tmp_path, monkeypatch):
    bus = FakeBus()
    latest = _real_latest(monkeypatch, "b11312", ASSETS_13_4)
    _, job = _cuda_job(tmp_path, monkeypatch, bus, latest=latest)
    _complete_cuda_install(job.save_dir, "win-cuda-13.4-b11312")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: pytest.fail("설치됐으면 받지 않는다"))
    job.run()
    assert "이미 설치됨" in bus.events[-1][1]["status_text"]


def test_cuda_job_same_build_other_minor_is_not_installed(tmp_path, monkeypatch):
    """'이미 설치됨'은 빌드와 소수 버전이 모두 같을 때만 — 같은 빌드의 13.3이 있어도 릴리스의 13.4를 받는다."""
    latest = _real_latest(monkeypatch, "b11312", ASSETS_13_4)
    mgr, job = _cuda_job(tmp_path, monkeypatch, latest=latest)
    _complete_cuda_install(job.save_dir, "win-cuda-13.3-b11312")
    _serve(monkeypatch, {
        asset_url("b11312", "llama-b11312-bin-win-cuda-13.4-x64.zip"): _cuda_body(),
        asset_url("b11312", "cudart-llama-bin-win-cuda-13.4-x64.zip"): _cudart(),
    }, [])
    job.run()
    assert os.listdir(os.path.join(job.save_dir, "bin")) == ["win-cuda-13.4-b11312"]
    assert mgr.llama_installed_builds()["cuda_version"] == "13.4"


def test_cuda_job_missing_cudart_asset_fails_before_download(tmp_path, monkeypatch):
    """cudart 자산이 아직 안 올라온 나이틀리 — 본체 250MB를 받기 전에 멈춘다."""
    no_cudart = dl.releases.LatestRelease(
        build="b10300",
        win_url="https://example.com/llama-b10300-bin-win-vulkan-x64.zip",
        linux_url="https://example.com/llama-b10300-bin-ubuntu-vulkan-x64.tar.gz",
        cuda_urls={"13.3": "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip"},
        cudart_urls={})
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus, latest=no_cudart)
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: pytest.fail("cudart이 없으면 본체도 받지 않는다"))

    job.run()

    last = bus.events[-1][1]
    assert "받을 수 있는 버전을 찾지 못했습니다" in last["status_text"] and "cudart" in last["tech"]
    assert last["tech_i18n"]["args"][1]["tpl"] == "이번 릴리즈({0})에 CUDA {1} cudart 자산이 없습니다"   # 번역되는 원문


def test_cuda_job_holds_install_when_cudart_corrupt(tmp_path, monkeypatch):
    """CUDA도 받은 두 아카이브가 다 열려야 설치한다 — 미룬 까닭(열리지 않는 아카이브 이름)은 tech('▸ 자세히')로."""
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus)
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": b"not a zip",
    }, [])

    job.run()

    last = bus.events[-1][1]
    assert "설치를 미뤘습니다" in last["status_text"] and not os.path.isdir(os.path.join(job.save_dir, "bin"))
    assert last["tech"] == ("expected build 'b10300 13.3', found 'b10300 13.3'; "
                            "unreadable: cudart-llama-bin-win-cuda-13.3-x64.zip")


def test_cuda_job_unpack_failure_keeps_the_reason_in_tech(tmp_path, monkeypatch):
    """두 아카이브가 열려도 풀기에 실패하면(본체에 llama-server 없음) 서버를 켤 때 다시 시도한다고 알리고 사유 원문은 tech로."""
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus)
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _zip_bytes({"README.md": "no server"}),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, [])

    job.run()

    last = bus.events[-1][1]
    assert last["status_text"] == "상태: 압축을 풀지 못했습니다 — 서버를 켤 때 다시 시도합니다"
    assert last["tech_i18n"]["tpl"] == "{0}: {1}" and isinstance(last["tech_i18n"]["args"][1], dict)


def test_cuda_job_reuses_existing_cudart(tmp_path, monkeypatch):
    mgr, job = _cuda_job(tmp_path, monkeypatch)
    os.makedirs(job.save_dir, exist_ok=True)
    with open(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip"), "wb") as f:
        f.write(_cudart())
    hits = []
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
    }, hits)

    job.run()

    assert len(hits) == 1                      # cudart는 다시 받지 않는다
    assert os.path.isfile(os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300", "cudart64_13.dll"))


def test_cuda_job_redownloads_corrupt_cudart(tmp_path, monkeypatch):
    """보관 중인 cudart가 깨져 있으면(크기만 같은 손상본) 다시 받아 설치한다."""
    _, job = _cuda_job(tmp_path, monkeypatch)
    os.makedirs(job.save_dir, exist_ok=True)
    good = _cudart()
    with open(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip"), "wb") as f:
        f.write(b"\0" * len(good))
    hits = []
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": good,
    }, hits)

    job.run()

    assert len(hits) == 2                      # 손상본은 재사용하지 않는다
    assert os.path.isfile(
        os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300", "cudart64_13.dll"))


def test_cuda_job_reuses_downloaded_body_after_failed_install(tmp_path, monkeypatch):
    """이전 실행에서 본체는 다 받고 설치만 실패한 경우 — 본체를 다시 받지 않는다."""
    _, job = _cuda_job(tmp_path, monkeypatch)
    os.makedirs(job.save_dir, exist_ok=True)
    with open(os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip"), "wb") as f:
        f.write(_cuda_body())
    hits = []
    _serve(monkeypatch, {
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, hits)

    job.run()

    assert [h.rsplit("/", 1)[-1] for h in hits] == [
        "cudart-llama-bin-win-cuda-13.3-x64.zip"]
    assert os.path.isfile(
        os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300", "llama-server.exe"))


def test_cuda_job_progress_resets_between_files(tmp_path, monkeypatch):
    """두 파일을 이어 받으므로 파일 경계에서 진행률·속도 기준을 0으로 되돌린다."""
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus)
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, [])

    job.run()

    payloads = [p for _, p in bus.events]
    i = next(i for i, p in enumerate(payloads) if "추가 파일" in p["status_text"])
    assert any(p["total"] == len(_cuda_body()) for p in payloads[:i])   # 본체 단계는 본체 크기
    reset = payloads[i]
    assert (reset["total"], reset["received"], reset["pct"]) == (0, 0, 0)
    assert reset["speed_bps"] is None and reset["eta_s"] is None
    assert any(p["total"] == len(_cudart()) for p in payloads[i:])      # 이어서 cudart 크기


def test_cuda_job_skips_when_build_installed(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr, job = _cuda_job(tmp_path, monkeypatch, bus)
    d = os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300")
    os.makedirs(d)
    for name in ("llama-server.exe", "cudart64_13.dll"):
        with open(os.path.join(d, name), "w") as f:
            f.write("x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: pytest.fail("설치됐으면 받지 않는다"))
    job.run()
    assert "이미 설치됨" in bus.events[-1][1]["status_text"]


def test_cuda_job_does_not_touch_vulkan_install(tmp_path, monkeypatch):
    mgr, job = _cuda_job(tmp_path, monkeypatch)
    vk = os.path.join(job.save_dir, "bin", "win-vulkan-b10100")
    os.makedirs(vk)
    with open(os.path.join(vk, "llama-server.exe"), "w") as f:
        f.write("vk")
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, [])
    job.run()
    assert os.path.isfile(os.path.join(vk, "llama-server.exe"))
    assert mgr.llama_installed_builds() == {"vulkan": "b10100", "cuda": "b10300", "cuda_version": "13.3"}


def test_cuda_job_cancel_during_cudart_cleans_part(tmp_path, monkeypatch):
    """cudart 수신 중 취소 — 조각(.part)·반쪽 cudart는 치우되 완료된 본체는 남긴다."""
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus)

    def fake(url):
        if "cudart" in url:
            return _Resp(_cudart(), on_first_chunk=job.cancel)
        return _Resp(_cuda_body())
    monkeypatch.setattr(jobs, "http_get_stream", fake)

    job.run()

    assert "취소됨" in bus.events[-1][1]["status_text"]
    leftovers = [n for n in os.listdir(job.save_dir) if n.startswith("cudart")]
    assert leftovers == []
    # 본체는 이미 완료본 — 지우면 재시도가 수백 MB를 다시 받는다
    assert os.path.isfile(
        os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip"))
    assert not os.path.isdir(os.path.join(job.save_dir, "bin"))   # 설치도 하지 않는다


def test_cuda_job_cancel_during_body_removes_body_part(tmp_path, monkeypatch):
    """본체 수신 중 취소 — 완료본이 아니므로 조각도 본체도 남기지 않는다."""
    bus = FakeBus()
    _, job = _cuda_job(tmp_path, monkeypatch, bus)
    monkeypatch.setattr(jobs, "http_get_stream",
                        lambda url: _Resp(_cuda_body(), on_first_chunk=job.cancel))

    job.run()

    assert "취소됨" in bus.events[-1][1]["status_text"]
    body = os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip")
    assert not os.path.exists(body) and not os.path.exists(body + ".part")


def test_cuda_job_corrupt_cudart_is_removed_for_retry(tmp_path, monkeypatch):
    """cudart만 깨졌으면 그것만 지운다 — 멀쩡한 본체(수백 MB)를 다시 받게 하면 안 된다."""
    _, job = _cuda_job(tmp_path, monkeypatch)
    os.makedirs(job.save_dir, exist_ok=True)
    job.archive_path = os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip")
    with open(job.archive_path, "wb") as f:
        f.write(_cuda_body())
    job.cudart_path = os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip")
    with open(job.cudart_path, "wb") as f:
        f.write(b"not a zip")

    job._on_error(zipfile.BadZipFile("깨진 zip"))

    assert os.path.isfile(job.archive_path)          # 멀쩡한 본체는 남는다
    assert not os.path.exists(job.cudart_path)       # 손상본만 삭제


def test_essential_keys_include_cuda_when_enabled(tmp_path, monkeypatch):
    mgr, _ = _cuda_job(tmp_path, monkeypatch)
    assert mgr.essential_keys()[:2] == ["LlamaCpp", "LlamaCppCuda"]


def test_cuda_item_payload_reports_registry_item(tmp_path, monkeypatch):
    """/api/state.cuda_item은 기동 시 확정한 필수 항목 그대로다 (스펙 2026-09-07 §5-3).
    version은 받을 줄의 표시("13.x") — 라이브러리 탭 제목 "llama.cpp (CUDA 13.x) — 선택 · …"에 그대로 들어간다."""
    mgr, _ = _cuda_job(tmp_path, monkeypatch)
    assert mgr.cuda_item_payload() == {"enabled": True, "reason": "", "reason_i18n": None, "version": "13.x"}


def test_cuda_item_payload_reports_disabled_reason_without_nvidia(tmp_path, monkeypatch):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    mgr = _make_manager(tmp_path, monkeypatch, gpus=[])
    assert mgr.cuda_item_payload() == {"enabled": False, "reason": "NVIDIA GPU 없음",
                                       "reason_i18n": {"tpl": "NVIDIA GPU 없음", "args": []}, "version": ""}
