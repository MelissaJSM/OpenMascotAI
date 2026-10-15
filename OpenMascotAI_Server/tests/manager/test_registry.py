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
    from Core.manager.registry import build_default_registry, build_essential_registry
    reg = build_default_registry()
    assert len(reg.items) == 5 and all(k.startswith("Gemma4_") for k in reg.items)
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == \
        ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]


def test_frontend_row_keys_match_registry():
    """프런트가 하드코딩한 행 키가 백엔드 레지스트리와 순서까지 같아야 한다.

    어긋나면 존재하지 않는 키로 /api/download를 호출해 404가 나거나(추가 누락),
    받을 수 있는 파일이 화면에 아예 없다(삭제 누락). 파이썬 쪽만 고치고 JS를
    잊는 실수를 여기서 잡는다."""
    from Core.manager.registry import build_default_registry, build_essential_registry

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()

    # ffmpeg은 리눅스에서 enabled=False로 내려갈 뿐 행 자체는 항상 그려진다 —
    # 프런트 목록과 비교할 기준은 OS와 무관한 전체 항목이다.
    assert _js_string_array(source, "ESSENTIAL_KEYS") == \
        [i.key for i in build_essential_registry(system="Windows")]
    assert _js_string_array(source, "ESSENTIAL_KEYS") == \
        [i.key for i in build_essential_registry(system="Linux")]
    assert _js_string_array(source, "QAT_KEYS") == list(build_default_registry().items)


def test_speaker_label_and_web_row():
    """essential_check._LABELS와 다운로드 탭 표(catalog.js ORIGINAL_NAMES — '▸ 자세히'의 원래 이름)에 Speaker 줄이 빠짐없이 반영됐는지 확인.

    원래 이름 키가 빠지면 그 줄의 '▸ 자세히'가 비는 조용한 실패라 ESSENTIAL_KEYS+QAT_KEYS 전체와 키 집합까지 맞춰 본다(줄 이름은
    js/essentials.js·catalog.js MODELS — 웹 계약 테스트가 본다)."""
    from Core.runtime.essential_check import _LABELS

    assert _LABELS["Speaker"] == "화자 인식 모델"

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    with open(CATALOG_JS, encoding="utf-8") as f:
        catalog = f.read()

    essential_keys = _js_string_array(source, "ESSENTIAL_KEYS")
    qat_keys = _js_string_array(source, "QAT_KEYS")
    m = re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", catalog, re.S)
    assert m, "catalog.js에서 ORIGINAL_NAMES 선언을 찾지 못했습니다"
    assert set(re.findall(r'(\w+):\s*"', m.group(1))) == set(essential_keys + qat_keys)

    speaker = re.search(r'Speaker:\s*"([^"]+)"', m.group(1))
    assert speaker and speaker.group(1) == "3D-Speaker CAM++"


def test_qat_size_labels_match_library_row_titles():
    """대화 모델 줄 이름(catalog.js MODELS — "(QAT)" 없이)은 서버 라벨(_QAT_SIZE_LABELS)과 같고, '▸ 자세히'의 원래 이름(ORIGINAL_NAMES)만
    '(QAT)'를 붙인다(스펙 2026-10-13 control-panel-ui §4-3). JS 쪽 이름만 고치면 캐릭터 말투 줄("… 용")과 어긋난다."""
    from Core.manager.registry import _QAT_SIZE_LABELS

    with open(CATALOG_JS, encoding="utf-8") as f:
        source = f.read()
    names = dict(re.findall(r'\{ key: "(\w+)", name: "([^"]+)"', source))
    m = re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", source, re.S)
    assert names and m, "catalog.js에서 MODELS·ORIGINAL_NAMES 선언을 찾지 못했습니다"
    originals = dict(re.findall(r'(\w+):\s*"([^"]+)"', m.group(1)))
    for key, label in _QAT_SIZE_LABELS.items():
        assert names[key] == label and originals[key] == f"{label} (QAT)", key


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
LORA_NAMES_ALL_SIZES = ["lucia-gemma4_e2b.lora.gguf", "lucia-gemma4_e4b.lora.gguf", "lucia-gemma4_12b.lora.gguf",
                        "lucia-gemma4_26b_a4b.lora.gguf", "lucia-gemma4_31b.lora.gguf", "README.md"]


def test_pick_lora_file_prefers_exact_registered_name():
    from Core.manager.registry import pick_lora_file
    assert pick_lora_file(LORA_NAMES_ALL_SIZES, "lucia", "Gemma4_31b") == "lucia-gemma4_31b.lora.gguf"
    assert pick_lora_file(LORA_NAMES_ALL_SIZES, "lucia", "Gemma4_26b_a4b") == "lucia-gemma4_26b_a4b.lora.gguf"
    assert pick_lora_file(LORA_NAMES_ALL_SIZES, "lucia", "Gemma4_e2b") == "lucia-gemma4_e2b.lora.gguf"


def test_pick_lora_file_accepts_the_about_repo_name():
    """관리 패널 About이 가리키는 공개 리포의 파일 이름(lucia_gemma4_31B_qat_gguf.lora.gguf)도 31B 항목으로 받는다."""
    from Core.manager.registry import pick_lora_file
    names = [".gitattributes", "lucia_gemma4_31B_qat_gguf.lora.gguf"]
    assert pick_lora_file(names, "lucia", "Gemma4_31b") == "lucia_gemma4_31B_qat_gguf.lora.gguf"


def test_pick_lora_file_picks_size_among_differently_named_files():
    from Core.manager.registry import pick_lora_file
    names = ["Lucia_Gemma4-E2B.lora.gguf", "Lucia_Gemma4-12B.lora.gguf", "Lucia_Gemma4-31B-QAT.lora.gguf"]
    assert pick_lora_file(names, "lucia", "Gemma4_12b") == "Lucia_Gemma4-12B.lora.gguf"
    assert pick_lora_file(names, "lucia", "Gemma4_31b") == "Lucia_Gemma4-31B-QAT.lora.gguf"
    assert pick_lora_file(names, "lucia", "Gemma4_e4b") is None      # 그 크기 파일이 없다


def test_pick_lora_file_unique_file_unless_it_names_another_size():
    """크기 표기가 없는 LoRA 하나뿐이면 — 그 리포를 쓰는 행이 하나뿐일 때만 그것(크기별 리포). 파일 이름이 다른 크기를
    가리키거나 여러 크기 행이 같은 리포를 쓰면 고르지 않는다(크기가 다른 LoRA를 받지 않게)."""
    from Core.manager.registry import pick_lora_file
    assert pick_lora_file(["lucia_adapter.lora.gguf"], "lucia", "Gemma4_12b", shared_rows=1) == "lucia_adapter.lora.gguf"
    assert pick_lora_file(["lucia_adapter.lora.gguf"], "lucia", "Gemma4_12b", shared_rows=5) is None
    assert pick_lora_file(["lucia_gemma4_31B_qat_gguf.lora.gguf"], "lucia", "Gemma4_e2b", shared_rows=1) is None
    assert pick_lora_file(["config.json", "model.gguf"], "lucia", "Gemma4_31b") is None


def test_pick_lora_file_requires_the_character_in_the_name():
    """후보는 등록 이름의 캐릭터(예: lucia)가 파일 이름에 든 것만 — 같은 크기라도 다른 캐릭터 LoRA를 고르지 않는다."""
    from Core.manager.registry import pick_lora_file
    assert pick_lora_file(["hiyori_gemma4_12b.lora.gguf"], "lucia", "Gemma4_12b") is None
    assert pick_lora_file(["hiyori_gemma4_12b.lora.gguf", "Lucia-Gemma4-12B.lora.gguf"], "lucia", "Gemma4_12b") \
        == "Lucia-Gemma4-12B.lora.gguf"
    assert pick_lora_file(["adapter.lora.gguf"], "lucia", "Gemma4_12b", shared_rows=1) is None


def test_lora_items_carry_pick_rule_and_stay_unavailable_until_repo_set(tmp_path):
    from Core.manager.downloads import DownloadManager
    from Core.manager.registry import build_lora_items

    items = {i.key: i for i in build_lora_items(str(tmp_path))}
    assert items["Lora_lucia_Gemma4_31b"].lora_of == ("lucia", "Gemma4_31b")

    class _Bus:
        def publish(self, *a): pass

    snap = DownloadManager(bus=_Bus(), save_dir=str(tmp_path)).snapshot()
    assert snap["Lora_lucia_Gemma4_31b"]["available"] is False       # 리포 ID가 비었다 — 웹은 "준비 중"
    assert snap["Gemma4_31b"]["available"] is False
    assert snap["Emotion"]["available"] is True and snap["GptSoVits"]["available"] is True
