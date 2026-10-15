import os
import re

import Core.runtime.server_config as server_config
from Core.manager.registry import (
    build_default_registry, build_essential_registry, build_lora_items,
    lora_filename, lora_items_payload, LORA_CHARACTERS, LORA_FILENAME_RULE,
)

# Legacy exllamav3 bpw naming looked like "..._2_0", "..._4_0", "..._6_0", "..._8_0"
# (a single digit, then "_0"). GGUF quant names like "Q8_0" also contain the
# substring "_0" but are not legacy naming, so match on the bpw-specific shape
# (digit immediately preceded by "_", followed by "_0") instead of a bare "_0" check.
_LEGACY_BPW_PATTERN = re.compile(r"_\d_0(_|$)")


def test_every_item_has_a_url_map_entry():
    registry = build_default_registry()
    for key in registry.items:
        assert key in registry.url_map, f"{key} missing from url_map"


def test_no_legacy_exllama_bpw_naming():
    registry = build_default_registry()
    for key in registry.items:
        assert not _LEGACY_BPW_PATTERN.search(key) or key == "Emotion", \
            f"{key} still uses bpw-style naming"


_QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"]


def test_registry_is_exactly_the_five_qat_sizes():
    """다운로드 탭 축소: Gemma4 QAT 단일본 5종만 남긴다 (양자화 조합·Origin 제거)."""
    registry = build_default_registry()
    assert registry.items == _QAT_KEYS


def test_qat_urls_start_empty_so_buttons_stay_disabled():
    """리포 ID 미업로드 상태 — 클릭 시 '미업로드' 안내만 나와야 한다."""
    registry = build_default_registry()
    assert all(registry.url_map[k] == "" for k in registry.items)


def test_tts1_removed_from_registry():
    """TTS 모델은 Lib/GptSoVits ONNX에 내장 — 다운로드 레지스트리에서 제거됨.
    (추후 통합 원클릭 다운로드로 이관 예정)"""
    registry = build_default_registry()
    assert "TTS1" not in registry.items
    assert "TTS1" not in registry.url_map


def test_emotion_moved_out_of_model_registry():
    """Emotion은 필수 파일 레지스트리로 이관 — LLM 레지스트리에서 제거됨(이중 바인딩 방지).
    Router(검색분류)는 2026-09-02 퇴역 — 어느 레지스트리에도 없어야 한다."""
    registry = build_default_registry()
    assert "Emotion" not in registry.items
    assert "Router" not in registry.items


def test_essential_registry_has_seven_items_in_order():
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == \
        ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]


def test_ffmpeg_item_is_windows_only():
    """ffmpeg은 윈도우에서만 다운로드 가능 — 다른 OS에서는 비활성(사유 표시)."""
    win = {i.key: i for i in build_essential_registry(system="Windows")}["Ffmpeg"]
    assert win.enabled
    assert win.kind == "direct_archive"
    assert win.source == ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                          "/releases/download/ffmpeg/ffmpeg.zip")
    assert win.save_dir == server_config.LIB_DIR              # zip은 Lib/ffmpeg.zip
    assert win.extract_dir == os.path.join(server_config.LIB_DIR, "ffmpeg")

    linux = {i.key: i for i in build_essential_registry(system="Linux")}["Ffmpeg"]
    assert not linux.enabled
    assert "윈도우 전용" in linux.disabled_reason


def test_non_ffmpeg_items_are_always_enabled():
    """Ffmpeg(윈도우 전용)·LlamaCppCuda(NVIDIA 전용)만 조건부 — 나머지는 항상 받을 수 있다."""
    for system in ("Windows", "Linux"):
        for item in build_essential_registry(system=system):
            if item.key not in ("Ffmpeg", "LlamaCppCuda"):
                assert item.enabled, f"{item.key} ({system})"


def test_llamacpp_item_is_latest_release_kind():
    """llama.cpp는 클릭 시점에 GitHub 최신 릴리즈를 조회해 받는다 — 고정 URL 없음."""
    for system in ("Windows", "Linux"):
        item = next(i for i in build_essential_registry(system=system) if i.key == "LlamaCpp")
        assert item.kind == "latest_release"
        assert item.source == ""
        assert item.save_dir == os.path.join(server_config.LIB_DIR, "LlamaCpp")
        assert item.extract_dir == ""  # 해제는 기동 시 binaries.py 담당


def test_gptsovits_item_downloads_zip_and_extracts_to_lib():
    item = next(i for i in build_essential_registry(system="Windows") if i.key == "GptSoVits")
    assert item.kind == "direct_archive"
    assert item.source == ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                           "/releases/download/gptsovits/GptSoVits.zip")
    assert item.save_dir == server_config.LIB_DIR          # zip은 Lib/GptSoVits.zip
    assert item.extract_dir == os.path.join(server_config.LIB_DIR, "GptSoVits")


def test_every_real_item_kind_is_known():
    """실 레지스트리의 kind가 컨트롤러가 아는 종류를 벗어나면 조용한 오분류/스킵이 된다."""
    for system in ("Windows", "Linux"):
        kinds = {i.kind for i in build_essential_registry(system=system)}
        assert kinds <= {"hf_repo", "hf_files", "direct_archive", "latest_release"}


def test_real_registry_passes_essential_check():
    """실 레지스트리가 기동 점검을 예외 없이 완주한다 — 레지스트리·점검 간 계약 고정.

    (과거 binaries 상수 제거 때 이 계약이 깨진 채 4커밋을 통과한 전례가 있다.)"""
    from Core.runtime.essential_check import check_essential_files
    results = check_essential_files(build_essential_registry(system="Windows"),
                                    system="Windows")
    assert len(results) == 7


def test_hf_items_use_server_load_paths():
    """Emotion 저장 경로는 서버 로드 경로 상수와 항상 정합해야 한다.
    검색분류 라우터(Router, Lib/Search)는 2026-09-02 퇴역 — 등록부에 다시 생기면 실패한다."""
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert items["Emotion"].kind == "hf_repo"
    assert items["Emotion"].source == "MelissaJ/koelectra-emotion-7-emotion-base-onnx"
    assert items["Emotion"].save_dir == server_config.EMOTION.LOCATION_EMOTION
    assert "Router" not in items


# ── LoRA 등록부 (스펙 2026-09-02 llm-model-dropdown §5) ────────────────────

def test_lora_items_cover_characters_times_sizes_in_order():
    items = build_lora_items()
    sizes = build_default_registry().items
    assert [c for c, _ in LORA_CHARACTERS] == ["lucia", "hiyori"]
    assert len(items) == 10
    assert [i.key for i in items][:5] == [f"Lora_lucia_{s}" for s in sizes]
    assert [i.key for i in items][5:] == [f"Lora_hiyori_{s}" for s in sizes]
    for item in items:
        _, character, size_key = item.key.split("_", 2)
        assert item.kind == "hf_files"
        assert item.files == (lora_filename(character, size_key),)
        # 저장 위치 = 해당 모델 폴더 — LLM 탭 LoRA 드롭다운이 그 폴더만 보기 때문
        assert item.save_dir == os.path.join(server_config.DOWNLOAD_DIR, "LLM", size_key)


def test_lora_items_take_explicit_download_dir():
    """DownloadManager는 자기 save_dir을 넘긴다 — 전역 DOWNLOAD_DIR 대신 그 루트 아래 LLM/<사이즈>."""
    items = build_lora_items("X:/Models")
    assert items[0].save_dir == os.path.join("X:/Models", "LLM", "Gemma4_e2b")


def test_lora_filename_rule_is_character_dash_lowercase_size():
    assert lora_filename("lucia", "Gemma4_31b") == "lucia-gemma4_31b.lora.gguf"
    assert lora_filename("hiyori", "Gemma4_26b_a4b") == "hiyori-gemma4_26b_a4b.lora.gguf"
    assert LORA_FILENAME_RULE == "{캐릭터}-{모델키 소문자}.lora.gguf"


def test_lora_items_are_not_in_essential_registry():
    """필수 파일 일괄 다운로드에 딸려가면 안 된다 — 선택 항목(Asr17과 같은 부류)."""
    keys = {i.key for i in build_essential_registry(system="Windows")}
    assert not any(k.startswith("Lora_") for k in keys)


def test_lora_items_payload_has_title_and_tooltip_from_rule():
    payload = lora_items_payload()
    assert [p["key"] for p in payload][0] == "Lora_lucia_Gemma4_e2b"
    last = payload[-1]
    assert last["key"] == "Lora_hiyori_Gemma4_31b"
    assert last["title"] == "히요리 LoRA — Gemma4 31B"
    assert "Models/LLM/Gemma4_31b/" in last["tooltip"]
    assert "hiyori-gemma4_31b.lora.gguf" in last["tooltip"]
    assert "(미업로드)" in last["tooltip"]            # LORA_REPOS가 비어 있는 동안
    assert "{캐릭터}-{모델키 소문자}.lora.gguf" in last["tooltip"]
    assert set(payload[0]) == {"key", "title", "title_i18n", "tooltip", "tooltip_i18n", "character", "file", "model"}
    # 짝이 되는 대화 모델의 다운로드 키 — 다운로드 탭이 캐릭터별로 묶은 줄에 그 모델의 쉬운 이름을 붙인다(스펙 2026-10-13 control-panel-ui §4-3)
    assert [p["model"] for p in payload[:5]] == _QAT_KEYS and [p["model"] for p in payload[5:]] == _QAT_KEYS
    # 받은 파일을 캐릭터 이름으로 보이는 재료(웹 js/lora_names.js — 스펙 2026-10-13 control-panel-ui §4-1·§8): 규칙 이름과 캐릭터 이름
    assert (payload[0]["character"], payload[0]["file"]) == ("루시아", "lucia-gemma4_e2b.lora.gguf")
    assert (last["character"], last["file"]) == ("히요리", "hiyori-gemma4_31b.lora.gguf")
    assert all(p["file"] == lora_filename(p["key"].split("_", 2)[1], p["key"].split("_", 2)[2]) for p in payload)
    # 번역 템플릿 — 캐릭터 이름·모델 라벨·파일명은 값(번역 안 함), 미업로드·규칙 표기는 중첩 템플릿(웹 tMsg)
    assert last["title_i18n"] == {"tpl": "{0} LoRA — {1}", "args": ["히요리", "Gemma4 31B"]}
    assert last["tooltip_i18n"]["args"][2] == {"tpl": "(미업로드)", "args": []}
    assert last["tooltip_i18n"]["args"][3] == {"tpl": "{캐릭터}-{모델키 소문자}.lora.gguf", "args": []}
