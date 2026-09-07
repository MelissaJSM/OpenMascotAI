# tests/manager/test_registry.py
# 레지스트리(Core.manager.registry)와 그 키를 하드코딩한 프런트(Ui/web/js/tabs/library.js)의
# 정합을 함께 본다 — 구 tests/test_ui_layout.py의 "탭 행 == 레지스트리 항목" 검증 대체.
import os
import re

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LIBRARY_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library.js")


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
    """essential_check._LABELS와 library.js ROW_TITLES에 Speaker 행이 빠짐없이 반영됐는지 확인.

    ROW_TITLES 키 누락은 화면에 "undefined"가 찍히는 조용한 실패라 (제목이 동적인
    LlamaCpp·LlamaCppCuda를 뺀) ESSENTIAL_KEYS+QAT_KEYS 전체와 키 집합까지 맞춰본다."""
    from Core.runtime.essential_check import _LABELS

    assert _LABELS["Speaker"] == "화자 인식 모델"

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()

    essential_keys = _js_string_array(source, "ESSENTIAL_KEYS")
    qat_keys = _js_string_array(source, "QAT_KEYS")
    expected_row_title_keys = set(essential_keys + qat_keys) - {"LlamaCpp", "LlamaCppCuda"}

    m = re.search(r"const\s+ROW_TITLES\s*=\s*\{(.*?)\n\};", source, re.S)
    assert m, "library.js에서 ROW_TITLES 선언을 찾지 못했습니다"
    row_title_keys = set(re.findall(r'(\w+):\s*"', m.group(1)))

    assert row_title_keys == expected_row_title_keys

    speaker_title = re.search(r'Speaker:\s*"([^"]+)"', m.group(1))
    assert speaker_title and speaker_title.group(1) == "화자 인식 모델 (내 목소리만 듣기)"


def test_qat_size_labels_match_library_row_titles():
    """LoRA 행 제목(_QAT_SIZE_LABELS)과 QAT 행 제목(ROW_TITLES)은 '(QAT)' 접미만 달라야 한다 —
    JS 쪽 라벨만 고치면 LoRA 행이 옛 이름을 달고 나온다."""
    from Core.manager.registry import _QAT_SIZE_LABELS

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    m = re.search(r"const\s+ROW_TITLES\s*=\s*\{(.*?)\n\};", source, re.S)
    assert m, "library.js에서 ROW_TITLES 선언을 찾지 못했습니다"
    titles = dict(re.findall(r'(\w+):\s*"([^"]+)"', m.group(1)))
    for key, label in _QAT_SIZE_LABELS.items():
        assert titles[key] == f"{label} (QAT)", key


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
    assert item.enabled and item.kind == "latest_release" and item.cuda_version == "13.3"
    assert item.save_dir == win["LlamaCpp"].save_dir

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
