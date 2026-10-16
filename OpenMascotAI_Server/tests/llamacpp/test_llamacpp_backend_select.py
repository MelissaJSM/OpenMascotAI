# Core/LlamaCpp/backend_select.py 커버: 백엔드 결정 표, 가시성 env, 폴백, decide 조립.
import os

import pytest

from Core.runtime.ui_text import UiText

from Core.LlamaCpp import backend_select as bs
from Core.LlamaCpp.backends import VULKAN, cuda
from Core.LlamaCpp.binaries import ServerBinary

CUDA = cuda("13.3")
VK_BIN = ServerBinary("v/llama-server.exe", "v", {}, VULKAN)
CU_BIN = ServerBinary("c/llama-server.exe", "c", {}, CUDA)


def _nv(i, uuid="aaaaaaaa-0000-0000-0000-00000000000%d"):
    return {"gpu_id": i, "gpu_name": f"RTX{i}", "gpu_vendor_id": 0x10DE, "gpu_uuid": uuid % i}


def _nv_no_uuid(i):
    gpu = _nv(i)
    gpu["gpu_uuid"] = None
    return gpu


def _amd(i):
    return {"gpu_id": i, "gpu_name": f"RX{i}", "gpu_vendor_id": 0x1002, "gpu_uuid": None}


BOTH = {"vulkan": VK_BIN, "cuda": CU_BIN}
VK_ONLY = {"vulkan": VK_BIN, "cuda": None}
CU_ONLY = {"vulkan": None, "cuda": CU_BIN}


@pytest.mark.parametrize("setting,gpus,installed,system,backend,fallback,error_part", [
    ("auto", [_nv(0)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _nv(1)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _amd(1)], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv_no_uuid(0)], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], VK_ONLY, "Windows", "vulkan", False, ""),
    ("auto", [], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], BOTH, "Linux", "vulkan", False, ""),
    ("vulkan", [_nv(0)], BOTH, "Windows", "vulkan", False, ""),
    ("cuda", [_nv(0)], BOTH, "Windows", "cuda", False, ""),
    ("cuda", [_nv(0)], VK_ONLY, "Windows", "cuda", False, "CUDA 바이너리가 설치되지 않았습니다"),
    ("cuda", [_nv(0), _amd(1)], BOTH, "Windows", "cuda", False, "NVIDIA GPU만"),
    ("cuda", [_nv_no_uuid(0)], BOTH, "Windows", "cuda", False, "UUID가 있어야"),
    ("cuda", [_nv(0)], BOTH, "Linux", "vulkan", False, ""),
    ("auto", [_amd(0)], CU_ONLY, "Windows", "vulkan", False, "Vulkan"),
    ("weird", [_nv(0)], BOTH, "Windows", "cuda", True, ""),
])
def test_select_backend_table(setting, gpus, installed, system, backend, fallback, error_part):
    d = bs.select_backend(setting, gpus, installed, system)
    assert d.backend.name == backend
    assert d.fallback_allowed is fallback
    if error_part:
        assert error_part in d.error
    else:
        assert d.error == "" and d.binary is installed[backend]


def test_select_backend_reasons():
    assert bs.select_backend("auto", [_nv(0)], BOTH, "Windows").reason == "자동"
    assert bs.select_backend("vulkan", [_nv(0)], BOTH, "Windows").reason == "설정"
    assert bs.select_backend("auto", [_nv(0)], BOTH, "Linux").reason == "이 OS는 Vulkan만 지원"
    assert bs.select_backend("auto", [_nv(0)], VK_ONLY, "Windows").reason == "CUDA 미설치"
    assert bs.select_backend("auto", [_nv(0), _amd(1)], BOTH, "Windows").reason == "비NVIDIA GPU 포함"
    assert bs.select_backend("auto", [_nv_no_uuid(0)], BOTH, "Windows").reason == "GPU UUID 없음"
    assert bs.select_backend("auto", [], BOTH, "Windows").reason == "선택 GPU 없음"


def test_select_backend_mixed_error_lists_gpu_names():
    d = bs.select_backend("cuda", [_nv(0), _amd(1)], BOTH, "Windows")
    assert "RX1" in d.error


def test_select_backend_uuid_error_lists_only_offending_gpu():
    d = bs.select_backend("cuda", [_nv(0), _nv_no_uuid(1)], BOTH, "Windows")
    assert "RTX1" in d.error and "RTX0" not in d.error


def test_select_backend_vulkan_missing_includes_resolver_error():
    d = bs.select_backend("auto", [_amd(0)], CU_ONLY, "Windows", errors={"vulkan": "아카이브 없음 X"})
    assert "아카이브 없음 X" in d.error


def test_select_backend_cuda_error_only_annotates_missing_reason():
    """CUDA 준비 실패 사유는 "CUDA 미설치"에만 붙는다 — 다른 경로의 사유를 어지럽히지 않는다."""
    noisy = {"cuda": "RuntimeError: 손상된 아카이브"}
    assert bs.select_backend("vulkan", [_nv(0)], BOTH, "Windows", errors=noisy).reason == "설정"
    assert bs.select_backend("auto", [_amd(0)], BOTH, "Windows",
                             errors=noisy).reason == "비NVIDIA GPU 포함"
    missing = bs.select_backend("auto", [_nv(0)], VK_ONLY, "Windows", errors=noisy)
    assert missing.reason == "CUDA 미설치 (RuntimeError: 손상된 아카이브)"


def test_select_backend_error_detail_is_first_line_and_capped():
    long_reason = "가" * 200 + "\n둘째 줄"
    d = bs.select_backend("cuda", [_nv(0)], VK_ONLY, "Windows", errors={"cuda": long_reason})
    assert "둘째 줄" not in d.error and "가" * 120 in d.error and "가" * 121 not in d.error


def test_decision_carries_vulkan_binary_for_fallback():
    d = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    assert d.vulkan_binary is VK_BIN and d.label == "CUDA 13.3"


def test_decision_carries_resolved_gpus():
    """분할 모드 판정이 CSV를 다시 파싱하지 않도록 결정이 선택 GPU를 들고 있는다."""
    gpus = [_nv(0), _nv(1)]
    d = bs.select_backend("auto", gpus, BOTH, "Windows")
    assert len(d.gpus) == 2 and d.gpus[0]["gpu_id"] == 0
    assert bs.fallback_to_vulkan(d, "x").gpus == d.gpus


def test_visibility_keys_cover_both_backends():
    assert set(bs.VISIBILITY_KEYS) == {"GGML_VK_VISIBLE_DEVICES", "CUDA_VISIBLE_DEVICES"}


def test_visibility_env_vulkan_and_cuda():
    all_gpus = [_nv(0), _nv(1), _amd(2)]
    vk = bs.select_backend("vulkan", all_gpus[:2], BOTH, "Windows")
    assert bs.visibility_env(vk, "0,1", all_gpus) == {"GGML_VK_VISIBLE_DEVICES": "0,1"}
    assert bs.visibility_env(vk, "", all_gpus) == {}
    cu = bs.select_backend("cuda", all_gpus[:2], BOTH, "Windows")
    assert bs.visibility_env(cu, "1,0", all_gpus) == {
        "CUDA_VISIBLE_DEVICES": "GPU-aaaaaaaa-0000-0000-0000-000000000001,GPU-aaaaaaaa-0000-0000-0000-000000000000"}
    with pytest.raises(ValueError):
        bs.visibility_env(cu, "2", all_gpus)      # UUID 없는 장치
    # 해석되는 장치가 없으면 제한하지 않는다 (빈 CUDA_VISIBLE_DEVICES = 장치 없음이라 기동 실패)
    assert bs.visibility_env(cu, "9", all_gpus) == {}


def test_visibility_env_deduplicates_repeated_index():
    all_gpus = [_nv(0), _nv(1)]
    cu = bs.select_backend("cuda", all_gpus[:1], BOTH, "Windows")
    assert bs.visibility_env(cu, "0,0", all_gpus) == {
        "CUDA_VISIBLE_DEVICES": "GPU-aaaaaaaa-0000-0000-0000-000000000000"}


def test_fallback_to_vulkan():
    cu = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    fb = bs.fallback_to_vulkan(cu, "cudart64_13.dll not found")
    assert fb.backend is VULKAN and fb.binary is VK_BIN and fb.fallback_allowed is False
    assert fb.reason == "CUDA 실패로 폴백: cudart64_13.dll not found" and fb.error == ""
    fb2 = bs.fallback_to_vulkan(bs.select_backend("cuda", [_nv(0)], CU_ONLY, "Windows"), "x")
    assert "Vulkan" in fb2.error


def test_reasons_and_errors_carry_templates():
    """사유·오류는 UiText — 상태 스냅샷 reason_i18n·컨셉 생성 detail로 웹이 번역한다(값 비교는 원문 그대로)."""
    cu = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    fb = bs.fallback_to_vulkan(cu, "cudart64_13.dll not found")
    assert isinstance(fb.reason, UiText)
    assert fb.reason.i18n == {"tpl": "CUDA 실패로 폴백: {0}", "args": ["cudart64_13.dll not found"]}
    vk = bs.select_backend("auto", [_nv(0)], VK_ONLY, "Windows", errors={"cuda": "RuntimeError: broken"})
    assert vk.reason == "CUDA 미설치 (RuntimeError: broken)" and vk.reason.i18n["tpl"] == "CUDA 미설치 ({0})"
    none = bs.select_backend("vulkan", [], {"vulkan": None, "cuda": None}, "Windows")
    # 받으라는 줄은 다운로드 탭에 보이는 이름 그대로(계획 8 — 원래 이름 llama.cpp (Vulkan)은 그 줄의 '▸ 자세히'에만)
    assert none.error.i18n["args"][0] == {"tpl": "다운로드 탭 → 필수 파일에서 '대화 엔진 (모든 그래픽카드)'을 받으세요",
                                          "args": []}


def test_selected_gpus_filters_by_index_csv():
    gpus = [_nv(0), _nv(1), _amd(2)]
    assert [g["gpu_id"] for g in bs.selected_gpus("2,0", gpus)] == [2, 0]
    assert bs.selected_gpus("", gpus) == []
    assert bs.selected_gpus("7", gpus) == []
    assert [g["gpu_id"] for g in bs.selected_gpus("0,0,1", gpus)] == [0, 1]


def test_decide_resolves_both_backends_and_prefers_newest_cuda_line(tmp_path):
    """CUDA는 높은 줄(13)부터 resolve한다 — 13 줄이 없으면 12 줄. 라벨은 resolve가 찾은 실제 소수 버전이다."""
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.label)
        if backend.name == "cuda" and backend.cuda_line == "13":
            raise FileNotFoundError("없음")
        found = backend.with_version("12.4") if backend.name == "cuda" else backend
        return ServerBinary(f"{backend.name}.exe", str(tmp_path), {}, found)

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend.name == "cuda" and d.backend.cuda_version == "12.4" and d.label == "CUDA 12.4"
    assert d.vulkan_binary is not None and d.vulkan_binary.backend is VULKAN
    assert calls == ["Vulkan", "CUDA 13.x", "CUDA 12.x"]


def test_decide_keeps_using_existing_13_3_install_with_real_resolver(tmp_path):
    """개발 PC 모양(bin/win-cuda-13.3-b10903, 13.4가 나오기 전 설치본) — 실제 resolve로 그대로 쓰고 라벨은 CUDA 13.3."""
    from Core.LlamaCpp.binaries import resolve_server_binary

    for name, files in (("win-vulkan-b10903", ("llama-server.exe",)),
                        ("win-cuda-13.3-b10903", ("llama-server.exe", "cudart64_13.dll"))):
        folder = tmp_path / "bin" / name
        folder.mkdir(parents=True)
        for file in files:
            (folder / file).write_text("x")

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=resolve_server_binary)

    assert d.error == "" and d.fallback_allowed and d.label == "CUDA 13.3"
    assert d.binary.exe_path == str(tmp_path / "bin" / "win-cuda-13.3-b10903" / "llama-server.exe")
    assert (tmp_path / "bin" / "win-cuda-13.3-b10903").is_dir()


def test_forced_cuda_without_install_names_the_line():
    """CUDA 강제인데 설치본이 없으면 소수 버전을 모르므로 줄 라벨("CUDA 13.x")로 결정한다(기동 불가 오류)."""
    d = bs.select_backend("cuda", [_nv(0)], VK_ONLY, "Windows")
    assert d.backend.cuda_line == "13" and d.label == "CUDA 13.x" and d.error


def test_decide_on_linux_never_touches_cuda(tmp_path):
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Linux", "cuda", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and calls == ["vulkan"]


def test_decide_with_vulkan_setting_never_touches_cuda(tmp_path):
    """resolve는 아카이브 해제·구버전 정리를 하므로, 사용자가 끈 백엔드는 건드리지 않는다."""
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "vulkan", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and calls == ["vulkan"]


def test_decide_on_unsupported_os_reports_error_without_resolving(tmp_path):
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Darwin", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert calls == [] and "지원하지 않는 OS: Darwin" in d.error


def test_decide_reports_vulkan_resolver_error(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        raise FileNotFoundError(f"{backend.label} 프리빌드가 없습니다")

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.error and "Vulkan 프리빌드가 없습니다" in d.error


def test_decide_missing_llamacpp_error_keeps_binaries_template(tmp_path):
    """llama.cpp 미설치(실제 resolve_server_binary) — 오류에 binaries.py 안내문 템플릿이 중첩으로 남아 웹이 번역한다."""
    from Core.LlamaCpp.binaries import resolve_server_binary

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=resolve_server_binary)
    assert isinstance(d.error, UiText) and d.error.i18n["tpl"] == "Vulkan 바이너리 준비 실패 — {0}"
    reason = d.error.i18n["args"][0]
    assert reason["tpl"] == "{0}: {1}" and reason["args"][0] == "FileNotFoundError"
    inner = reason["args"][1]
    assert inner["tpl"].startswith("llama.cpp {0} 프리빌드가 없습니다: {1}\n")
    assert inner["args"][:2] == ["Vulkan", str(tmp_path)]
    assert str(d.error).startswith(f"Vulkan 바이너리 준비 실패 — FileNotFoundError: llama.cpp Vulkan 프리빌드가 없습니다: {tmp_path}")


def test_decide_damaged_cuda_is_recorded_but_does_not_block_vulkan(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        if backend.name == "cuda":
            raise RuntimeError("손상된 아카이브")
        return ServerBinary("v.exe", str(tmp_path), {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and d.error == "" and "손상된 아카이브" in d.reason


# ── apply_backend_env: 기동 env 조립 (LLM·ASR·컨셉 생성 공용) ─────────────────
def test_apply_backend_env_replaces_stale_key_and_prepends_binary_env():
    """가시성 키는 갈아끼우고, 바이너리 env는 기존 값 앞에 os.pathsep으로 붙인다."""
    base = {"PATH": "P", "CUDA_VISIBLE_DEVICES": "GPU-stale", "LD_LIBRARY_PATH": "/old"}
    decision = bs.BackendDecision(VULKAN, VK_BIN, "설정")
    server_bin = ServerBinary("v/llama-server.exe", "v", {"LD_LIBRARY_PATH": "/new"}, VULKAN)

    env = bs.apply_backend_env(base, decision, "0,1", [_nv(0), _nv(1)], server_bin)

    assert env["GGML_VK_VISIBLE_DEVICES"] == "0,1"
    assert "CUDA_VISIBLE_DEVICES" not in env
    assert env["LD_LIBRARY_PATH"] == "/new" + os.pathsep + "/old"
    assert env["PATH"] == "P"
    assert base["CUDA_VISIBLE_DEVICES"] == "GPU-stale", "원본 env가 변경되었습니다"


def test_apply_backend_env_cuda_uses_uuid_and_drops_vulkan_key():
    base = {"GGML_VK_VISIBLE_DEVICES": "0"}
    decision = bs.BackendDecision(CUDA, CU_BIN, "자동", True)

    env = bs.apply_backend_env(base, decision, "0", [_nv(0)], CU_BIN)

    assert env["CUDA_VISIBLE_DEVICES"] == "GPU-" + _nv(0)["gpu_uuid"]
    assert "GGML_VK_VISIBLE_DEVICES" not in env


def test_apply_backend_env_propagates_value_error():
    """UUID 없는 GPU를 CUDA로 지정하면 ValueError를 그대로 올린다 — 정책은 호출자 몫."""
    decision = bs.BackendDecision(CUDA, CU_BIN, "설정")
    with pytest.raises(ValueError):
        bs.apply_backend_env({}, decision, "0", [_nv_no_uuid(0)], CU_BIN)


def test_apply_backend_env_empty_csv_leaves_no_visibility_key():
    decision = bs.BackendDecision(CUDA, CU_BIN, "자동", True)
    env = bs.apply_backend_env({"A": "1"}, decision, "", [_nv(0)], CU_BIN)
    assert not [k for k in env if k in bs.VISIBILITY_KEYS]
    assert env["A"] == "1"
