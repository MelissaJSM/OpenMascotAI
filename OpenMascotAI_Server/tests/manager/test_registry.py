# tests/manager/test_registry.py
# 레지스트리(Core.manager.registry)와 그 키를 하드코딩한 프런트(Ui/web/js/tabs/library.js — 줄 키, tabs/library/catalog.js — 줄 이름·
# 원래 이름 표)의 정합을 함께 본다 — 구 tests/test_ui_layout.py의 "탭 행 == 레지스트리 항목" 검증 대체.
import os
import re

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LIBRARY_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library.js")
CATALOG_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library", "catalog.js")


def _js_string_array(source: str, name: str) -> list[str]:
    """library.js의 `const NAME = ["a", "b"];`에서 문자열 목록을 뽑는다."""
    m = re.search(rf"const\s+{name}\s*=\s*\[(.*?)\]\s*;", source, re.S)
    assert m, f"library.js에서 {name} 선언을 찾지 못했습니다"
    return re.findall(r'"([^"]+)"', m.group(1))


def test_registry_importable_from_core():
    from Core.manager.registry import QWEN38_KEYS, build_essential_registry
    assert len(QWEN38_KEYS) == 8 and all(k.startswith("Qwen38_") for k in QWEN38_KEYS)
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == \
        ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]


def test_frontend_row_keys_match_registry():
    """프런트가 하드코딩한 행 키가 백엔드 레지스트리와 순서까지 같아야 한다.

    어긋나면 존재하지 않는 키로 /api/download를 호출해 404가 나거나(추가 누락),
    받을 수 있는 파일이 화면에 아예 없다(삭제 누락). 파이썬 쪽만 고치고 JS를
    잊는 실수를 여기서 잡는다."""
    from Core.manager.registry import QWEN38_KEYS, build_essential_registry, build_qwen38_items

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()

    # ffmpeg은 리눅스에서 enabled=False로 내려갈 뿐 행 자체는 항상 그려진다 —
    # 프런트 목록과 비교할 기준은 OS와 무관한 전체 항목이다.
    assert _js_string_array(source, "ESSENTIAL_KEYS") == \
        [i.key for i in build_essential_registry(system="Windows")]
    assert _js_string_array(source, "ESSENTIAL_KEYS") == \
        [i.key for i in build_essential_registry(system="Linux")]
    assert _js_string_array(source, "QWEN_KEYS") == [i.key for i in build_qwen38_items()] == list(QWEN38_KEYS)
    # 2026-12-01: 옛 '대화 모델' 하위 탭(qat)을 뺐다 — 대화 모델은 'Qwen3.8 27B' 하위 탭 하나
    assert _js_string_array(source, "SUBTABS") == ["essential", "qwen", "lora"]
    for needle in ('id="lib-subtab-qwen"', 'id="lib-view-qwen"', 'id="lib-pc-mem"'):
        assert needle in source, f"{needle} 누락"
    for gone in ("QAT_KEYS", "lib-subtab-qat", "lib-view-qat"):
        assert gone not in source, f"{gone} 남음"


def test_qwen38_items_take_core_mmproj_and_mtp_flat():
    """Qwen3.8 27B 항목(1·2·3·4·5·6·8·16비트) — 크기마다 본체(16비트는 두 조각) + mmproj-F16 + MTP를 리포 경로에서 골라 같은 이름으로 평평하게 둔다.
    폴더 바로 안의 이름만 보는 autoselect가 셋을 가를 수 있어야 한다(본체 이름에 mmproj·mtp·lora가 없다)."""
    import posixpath
    from Core.manager.registry import QWEN38_REPO, build_qwen38_items

    items = {i.key: i for i in build_qwen38_items(download_dir="D")}
    assert list(items) == ["Qwen38_27b_q1", "Qwen38_27b_q2", "Qwen38_27b_q3", "Qwen38_27b_q4", "Qwen38_27b_q5",
                           "Qwen38_27b_q6", "Qwen38_27b_q8", "Qwen38_27b_bf16"]
    for key, item in items.items():
        assert item.kind == "hf_files" and item.source == QWEN38_REPO and item.enabled
        assert item.save_dir == os.path.join("D", "LLM", key)
        assert len(item.files) == len(item.remote_files)
        assert item.files == tuple(posixpath.basename(p) for p in item.remote_files)
        assert item.remote_files[-2:] == ("mmproj-F16.gguf", "MTP/mtp-Qwen3.8-27B-Q4_0.gguf")
        for core in item.files[:-2]:
            low = core.lower()
            assert low.endswith(".gguf") and not any(word in low for word in ("mmproj", "mtp", "lora")), core
    assert items["Qwen38_27b_q1"].remote_files[0] == "Qwen3.8-27B-UD-IQ1_M.gguf"
    assert items["Qwen38_27b_q2"].remote_files[0] == "Qwen3.8-27B-UD-Q2_K_XL.gguf"
    assert items["Qwen38_27b_q3"].remote_files[0] == "Qwen3.8-27B-UD-Q3_K_XL.gguf"
    assert items["Qwen38_27b_q4"].remote_files[0] == "Qwen3.8-27B-UD-Q4_K_XL.gguf"
    assert items["Qwen38_27b_q5"].remote_files[0] == "Qwen3.8-27B-UD-Q5_K_XL.gguf"
    assert items["Qwen38_27b_q6"].remote_files[0] == "Qwen3.8-27B-UD-Q6_K_XL.gguf"
    assert items["Qwen38_27b_q8"].remote_files[0] == "Qwen3.8-27B-UD-Q8_K_L.gguf"
    assert items["Qwen38_27b_bf16"].remote_files[:2] == ("BF16/Qwen3.8-27B-BF16-00001-of-00002.gguf",
                                                         "BF16/Qwen3.8-27B-BF16-00002-of-00002.gguf")


def test_qwen38_web_rows_match_registry():
    """다운로드 탭 Qwen3.8 27B 줄(catalog.js QWEN_MODELS)은 등록부 키와 순서까지 같고, 줄 이름은 서버 라벨(_QWEN38_LABELS — 캐릭터 말투
    줄 제목)과 같으며, '▸ 자세히'의 원래 이름은 받는 본체 파일 이름과 맞는다. 홈 '처음 설정'(monitoring.js)이 이 줄들을 대화 모델로
    세는 접두사도 모든 키를 덮는다."""
    from Core.manager.registry import _QWEN38_LABELS, QWEN38_KEYS, build_qwen38_items

    with open(CATALOG_JS, encoding="utf-8") as f:
        catalog = f.read()
    m = re.search(r"export const QWEN_MODELS = \[(.*?)\n\];", catalog, re.S)
    assert m, "catalog.js에서 QWEN_MODELS 선언을 찾지 못했습니다"
    assert re.findall(r'key: "(\w+)"', m.group(1)) == list(QWEN38_KEYS)
    assert len(re.findall(r'fit: "', m.group(1))) == len(QWEN38_KEYS)
    names = dict(re.findall(r'\{ key: "(\w+)", name: "([^"]+)"', m.group(1)))
    assert {k: str(v) for k, v in _QWEN38_LABELS.items()} == names
    originals = dict(re.findall(r'(\w+):\s*"([^"]+)"',
                                re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", catalog, re.S).group(1)))
    for item in build_qwen38_items():
        core = os.path.splitext(item.files[0])[0]
        core = re.sub(r"-00001-of-\d{5}$", "", core)          # 16비트는 조각 번호를 뺀 이름
        assert originals[item.key].startswith(core + " ("), (item.key, originals[item.key])

    monitoring = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "monitoring.js")
    with open(monitoring, encoding="utf-8") as f:
        prefixes = re.findall(r'const \w+_DOWNLOAD_PREFIX = "(\w+)";', f.read())
    assert all(any(k.startswith(p) for p in prefixes) for k in QWEN38_KEYS), prefixes


def test_speaker_label_and_web_row():
    """essential_check._LABELS와 다운로드 탭 표(catalog.js ORIGINAL_NAMES — '▸ 자세히'의 원래 이름)에 Speaker 줄이 빠짐없이 반영됐는지 확인.

    원래 이름 키가 빠지면 그 줄의 '▸ 자세히'가 비는 조용한 실패라 ESSENTIAL_KEYS+QWEN_KEYS 전체와 키 집합까지 맞춰 본다(줄 이름은
    js/essentials.js·catalog.js QWEN_MODELS — 웹 계약 테스트가 본다)."""
    from Core.runtime.essential_check import _LABELS

    assert _LABELS["Speaker"] == "화자 인식 모델"

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    with open(CATALOG_JS, encoding="utf-8") as f:
        catalog = f.read()

    essential_keys = _js_string_array(source, "ESSENTIAL_KEYS")
    qwen_keys = _js_string_array(source, "QWEN_KEYS")
    m = re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", catalog, re.S)
    assert m, "catalog.js에서 ORIGINAL_NAMES 선언을 찾지 못했습니다"
    assert set(re.findall(r'(\w+):\s*"', m.group(1))) == set(essential_keys + qwen_keys)

    speaker = re.search(r'Speaker:\s*"([^"]+)"', m.group(1))
    assert speaker and speaker.group(1) == "3D-Speaker CAM++"


def test_lora_rows_come_from_state_not_hardcoded_keys():
    """LoRA 행은 /api/state.lora_items(서버 등록부)로 그린다 — JS에 Lora_ 키·파일명 규칙을 박지 않는다."""
    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    assert "Lora_" not in source, "LoRA 키를 JS에 박지 말 것 — lora_items로 그린다"
    assert "lora_items" in source
    for needle in ('id="lib-subtab-lora"', 'id="lib-view-lora"', '"lora"]', "LORA_KEY_RE"):
        assert needle in source, f"{needle} 누락"


# ── llama.cpp CUDA 항목 (스펙 2026-09-07 §3-5) ────────────────────────────────
def _nv(major):
    return {"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
            "gpu_driver_raw": (major << 22), "gpu_uuid": "u"}


def test_cuda_item_enabled_only_on_windows_with_supported_driver():
    from Core.manager.registry import build_essential_registry
    win = {i.key: i for i in build_essential_registry(system="Windows", gpus=[_nv(581)])}
    item = win["LlamaCppCuda"]
    # 받을 것은 CUDA 줄("13") — 소수 버전(13.4 등)은 클릭 때 릴리스 자산에서 가장 높은 것을 고른다(계획 S5)
    assert item.enabled and item.kind == "latest_release" and item.cuda_version == "13"
    assert item.save_dir == win["LlamaCpp"].save_dir

    older = {i.key: i for i in build_essential_registry(system="Windows", gpus=[_nv(560)])}["LlamaCppCuda"]
    assert older.enabled and older.cuda_version == "12"          # 580.88 미만은 12 줄

    old = {i.key: i for i in build_essential_registry(system="Windows", gpus=[_nv(500)])}["LlamaCppCuda"]
    assert not old.enabled and old.disabled_reason == "NVIDIA 드라이버 528.33 이상 필요 (현재 500.00)"

    amd = {i.key: i for i in build_essential_registry(system="Windows", gpus=[{"gpu_vendor_id": 0x1002}])}["LlamaCppCuda"]
    assert not amd.enabled and amd.disabled_reason == "NVIDIA GPU 없음"

    linux = {i.key: i for i in build_essential_registry(system="Linux", gpus=[_nv(581)])}["LlamaCppCuda"]
    assert not linux.enabled and "Windows 전용" in linux.disabled_reason

    none = {i.key: i for i in build_essential_registry(system="Windows")}["LlamaCppCuda"]
    assert not none.enabled          # gpus 미지정 = NVIDIA 없음으로 취급


def test_cuda_item_follows_vulkan_item_in_order():
    from Core.manager.registry import build_essential_registry
    keys = [i.key for i in build_essential_registry(system="Windows", gpus=[_nv(581)])]
    assert keys[:2] == ["LlamaCpp", "LlamaCppCuda"]


# ── 고정 URL 자산 무결성(보안 S12) ─────────────────────────────────────────────
def test_fixed_url_assets_pin_sha256_and_size():
    """GptSoVits.zip·ffmpeg.zip은 등록부에 sha256·크기를 고정한다 — 2026-10-01 공개 자산에서 계산한 값(GitHub API digest와 일치)."""
    from Core.manager.registry import build_essential_registry
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    gpt, ff = items["GptSoVits"], items["Ffmpeg"]
    assert gpt.sha256 == "008e7782bc795a6c33c77f004438c5cd88ed5c1c3e66c177a0bd822fc5a2cea9" and gpt.size == 722334988
    assert ff.sha256 == "345548ad90d27c0d3d20abbcaa29543fd4a098604866582b77643db868a1fe41" and ff.size == 93678074
    for item in items.values():
        assert item.sha256 == "" or len(item.sha256) == 64
    # llama.cpp는 나이틀리 추종이라 고정 대상이 아니다(구조 검사 유지)
    assert items["LlamaCpp"].sha256 == "" and items["LlamaCppCuda"].sha256 == ""


def test_downloads_wire_pinned_hash_into_archive_jobs(tmp_path):
    from Core.manager.downloads import DownloadManager

    class _Bus:
        def publish(self, *a): pass

    mgr = DownloadManager(bus=_Bus(), save_dir=str(tmp_path))
    gpt = mgr.get("GptSoVits")
    assert gpt.sha256.startswith("008e7782") and gpt.size == 722334988
    assert mgr.get("LlamaCpp").sha256 == ""


# ── LoRA 파일 고르기(R3) ───────────────────────────────────────────────────────
# ── 캐릭터 말투(LoRA) 고르기 — Qwen3.8 27B 크기 줄 모두가 캐릭터의 Qwen용 파일 하나를 함께 받는다(2026-12-01) ──────────────
def test_pick_lora_file_prefers_exact_registered_name():
    from Core.manager.registry import pick_lora_file
    names = ["hiyori-qwen38_27b_q4.lora.gguf", "hiyori-qwen38_27b_q8.lora.gguf", "README.md"]
    assert pick_lora_file(names, "hiyori", "Qwen38_27b_q8") == "hiyori-qwen38_27b_q8.lora.gguf"
    assert pick_lora_file(names, "hiyori", "Qwen38_27b_q4") == "hiyori-qwen38_27b_q4.lora.gguf"


def test_pick_lora_file_takes_one_qwen_file_for_every_size():
    """히요리 리포의 파일(hiyori_qwen38_27b_gguf.lora.gguf)처럼 크기 표기가 없는 Qwen용 파일 하나를 모든 크기 줄이 모두 받는다 —
    LoRA는 본체를 얼마나 줄였든 같은 모델이면 맞는다."""
    from Core.manager.registry import QWEN38_KEYS, pick_lora_file
    names = [".gitattributes", "hiyori_qwen38_27b_gguf.lora.gguf"]
    assert all(pick_lora_file(names, "hiyori", key) == "hiyori_qwen38_27b_gguf.lora.gguf" for key in QWEN38_KEYS)


def test_pick_lora_file_prefers_the_qwen_marked_file():
    """같은 캐릭터의 LoRA가 여럿이면 이름에 qwen이 든 것을 고른다."""
    from Core.manager.registry import pick_lora_file
    both = ["hiyori_old_31B.lora.gguf", "Hiyori-Qwen3.8-27B.lora.gguf"]
    assert pick_lora_file(both, "hiyori", "Qwen38_27b_q6") == "Hiyori-Qwen3.8-27B.lora.gguf"


def test_pick_lora_file_unique_unmarked_file_is_taken():
    """모델 표지가 없는 이 캐릭터의 LoRA가 하나뿐이면(캐릭터별 Qwen 리포) 그것. 둘 이상이면 어느 것인지 몰라 고르지 않는다."""
    from Core.manager.registry import pick_lora_file
    assert pick_lora_file(["hiyori_adapter.lora.gguf"], "hiyori", "Qwen38_27b_q8") == "hiyori_adapter.lora.gguf"
    assert pick_lora_file(["hiyori_a.lora.gguf", "hiyori_b.lora.gguf"], "hiyori", "Qwen38_27b_q8") is None
    assert pick_lora_file(["config.json", "model.gguf"], "hiyori", "Qwen38_27b_q8") is None


def test_pick_lora_file_requires_the_character_in_the_name():
    """후보는 등록 이름의 캐릭터(예: hiyori)가 파일 이름에 든 것만 — 다른 캐릭터 LoRA를 고르지 않는다."""
    from Core.manager.registry import pick_lora_file
    assert pick_lora_file(["lucia_qwen38_27b.lora.gguf"], "hiyori", "Qwen38_27b_q8") is None
    found = pick_lora_file(["lucia_qwen38_27b.lora.gguf", "Hiyori-Qwen38-27B.lora.gguf"], "hiyori", "Qwen38_27b_q8")
    assert found == "Hiyori-Qwen38-27B.lora.gguf"
    assert pick_lora_file(["adapter.lora.gguf"], "hiyori", "Qwen38_27b_q8") is None


def test_lora_items_are_hiyori_only_and_available(tmp_path):
    """캐릭터 말투 줄은 히요리 하나(2026-12-01 사용자 결정) — 리포가 정해져 있어 처음부터 받을 수 있다."""
    from Core.manager.downloads import DownloadManager
    from Core.manager.registry import LORA_CHARACTERS, LORA_REPOS, build_lora_items

    assert LORA_CHARACTERS == (("hiyori", "히요리"),)
    assert LORA_REPOS == {"hiyori": "MelissaJ/hiyori_qwen38_27b_gguf-GGUF"}
    items = {i.key: i for i in build_lora_items(str(tmp_path))}
    assert items["Lora_hiyori_Qwen38_27b_q8"].lora_of == ("hiyori", "Qwen38_27b_q8")

    class _Bus:
        def publish(self, *a): pass

    snap = DownloadManager(bus=_Bus(), save_dir=str(tmp_path)).snapshot()
    assert snap["Lora_hiyori_Qwen38_27b_q8"]["available"] is True
    assert snap["Qwen38_27b_q8"]["available"] is True                 # 대화 모델도 리포가 정해져 있다
    assert not [key for key in snap if key.startswith("Lora_lucia_")]
    assert snap["Emotion"]["available"] is True and snap["GptSoVits"]["available"] is True
