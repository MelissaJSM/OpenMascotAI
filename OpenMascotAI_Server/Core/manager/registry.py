# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/registry.py
# 모델 다운로드에 필요한 정보(Hugging Face 리포지토리 ID)를 관리하는 레지스트리입니다.
# Gemma4 QAT 단일본(사이즈당 1항목: E2B/E4B/12B/26B-A4B/31B)으로 구성되어 있습니다.
# url_map 값은 GGUF 변환/업로드가 완료되는 대로 채워집니다 (빈 문자열 = 미업로드).
# 필수 파일(llama.cpp Vulkan·CUDA/GptSoVits/감정분석/음성인식/화자인식) 레지스트리도
# 이 파일이 담당합니다.
# llama.cpp는 고정 URL 대신 kind="latest_release"로 표시되며, 실제 최신 릴리즈
# 조회·다운로드는 Core/LlamaCpp/releases.py가 클릭 시점에 수행합니다.
# downloads.DownloadManager가 기동 시 build_*_registry/items로 잡 목록을 만들고, startup_checks가
# build_essential_registry로 필수 파일 점검을 돌리며, routes/system.py가 lora_items_payload로 UI 행을 그린다.
# EN: Static registry of downloadable assets — Gemma4 QAT model repos, essential files (llama.cpp
#     Vulkan/CUDA, GptSoVits, ffmpeg, emotion/ASR/speaker models) and per-character LoRA items.
#     Consumed by DownloadManager (job construction), startup_checks (essential-file check) and routes/system.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import platform
from dataclasses import dataclass
from typing import Dict, List, Optional

import Core.runtime.server_config as server_config
from Core.hardware import nvidia_driver
from Core.runtime.ui_text import ui_fields, ui_text


@dataclass(frozen=True)
class ModelRegistry:
    """LLM 모델 다운로드 목록 — 키 순서(items)와 키→HF 리포 ID(url_map). DownloadManager가 HfRepoJob을 만든다."""
    items: List[str]  # 모델 식별자 목록
    url_map: Dict[str, str]  # 허깅페이스 원본 리포지토리 ID (미업로드 시 빈 문자열)


# Gemma4 QAT 단일본 — 사이즈당 1항목 (양자화 선택·Hiyori/Origin 구분 없음)
_QAT_SIZE_KEYS = [
    "Gemma4_e2b",
    "Gemma4_e4b",
    "Gemma4_12b",
    "Gemma4_26b_a4b",
    "Gemma4_31b",
]

# 사이즈 키 → 표시 라벨 (library.js ROW_TITLES의 "(QAT)" 접미 제외 부분과 같다)
_QAT_SIZE_LABELS = {
    "Gemma4_e2b": "Gemma4 E2B",
    "Gemma4_e4b": "Gemma4 E4B",
    "Gemma4_12b": "Gemma4 12B",
    "Gemma4_26b_a4b": "Gemma4 26B-A4B",
    "Gemma4_31b": "Gemma4 31B",
}


def build_default_registry() -> ModelRegistry:
    """Gemma4 QAT 5종의 기본 모델 레지스트리를 돌려준다 (현재는 리포 ID가 전부 빈 문자열 = 미업로드)."""
    # GGUF 리포지토리 ID는 사용자가 변환/업로드하는 대로 채운다.
    # 지금은 전부 미업로드 상태(빈 문자열)이며, 다운로드 버튼은 값이 채워지기
    # 전까지 클릭 시 안내만 표시한다.
    return ModelRegistry(items=list(_QAT_SIZE_KEYS),
                         url_map={key: "" for key in _QAT_SIZE_KEYS})


# ──────────────────────────────────────────────────────────────────────────────
# 필수 파일 레지스트리 (라이브러리 탭 "필수 파일")
# llama.cpp 바이너리, GptSoVits ONNX, 감정분석 모델처럼 프로그램 구동에
# 반드시 필요한 파일을 관리한다. 다운로드 방식이 항목마다 정해져 있어(고정 소스
# 또는 최신 릴리즈 조회) url_map이 아닌 EssentialItem 목록으로 표현한다.
# ──────────────────────────────────────────────────────────────────────────────
GPTSOVITS_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                 "/releases/download/gptsovits/GptSoVits.zip")
FFMPEG_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
              "/releases/download/ffmpeg/ffmpeg.zip")
EMOTION_REPO = "MelissaJ/koelectra-emotion-7-emotion-base-onnx"

# 화자 인식(내 목소리만 듣기, 2026-09-02) — sherpa-onnx 배포 화자 임베딩 모델 모음.
# 파일명은 server_config.SPEAKER.MODEL_FILE이 단일 출처(로드 경로와 같은 값).
SPEAKER_REPO = "csukuangfj/speaker-embedding-models"

# 음성인식(Qwen3-ASR) 리포/파일명 — Core/speech/asr.py의 ASR_REPOS/_MODEL_FILES와 같은 값
# (2026-08-13 스모크 실측 조합). Core.speech.asr을 import하면 requests가 관리 UI 기동에
# 딸려오므로 여기서는 리터럴로 두고, 정합은 tests/test_asr_registry.py가 고정한다.


@dataclass(frozen=True)
class EssentialItem:
    """필수/선택 다운로드 항목 1건의 정적 기술 — kind가 다운로드 방식을 정하고 DownloadManager가 그에 맞는 잡을 만든다."""
    key: str           # 위젯 접두어 (<key>DownloadButton 등)
    kind: str           # "hf_repo" | "hf_files" | "direct_archive" | "latest_release"
    source: str         # HF 리포 ID 또는 직접 다운로드 URL (latest_release는 빈 문자열)
    save_dir: str       # direct_archive: 아카이브가 놓일 폴더 / hf_repo: 모델 폴더(정보용 —
                        # 실제 경로는 DownloadTask가 키로 server_config 상수를 직접 사용)
    extract_dir: str = ""  # 지정 시 다운로드 후 이 폴더로 해제하고 아카이브 삭제
    enabled: bool = True       # False면 다운로드 불가 — UI는 버튼 비활성 + 사유 표시
    disabled_reason: str = ""  # 비활성 사유 (상태 라벨에 표시) — ui_text(UiText)면 받는 쪽이 번역
    files: tuple = ()   # kind="hf_files": source 리포에서 받을 파일명 목록
    cuda_version: str = ""     # kind="latest_release"의 CUDA 항목: 받을 CUDA 버전 ("12.4"/"13.3")


def build_essential_registry(system: Optional[str] = None, gpus=None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 7종(llama.cpp Vulkan·CUDA, GptSoVits, ffmpeg, 감정, ASR, 화자)을 돌려준다.

    llama.cpp는 kind="latest_release" — 다운로드 클릭 시점에 GitHub 최신 릴리즈를
    조회해 현재 OS의 아카이브를 받는다 (Core/LlamaCpp/releases.py).
    기동 시 binaries.resolve_server_binary()가 Lib/LlamaCpp/ 스캔으로 최고 빌드를
    찾으므로 받은 파일명과 항상 정합한다.
    llama.cpp (CUDA)는 Windows + NVIDIA 감지 + 드라이버 기준 충족(cuda_availability)일 때만
    enabled — 그 외에는 사유와 함께 비활성. gpus는 gpu_info.get_all_vram_info() 결과이며
    None이면 NVIDIA 없음으로 취급한다(호출부가 명시적으로 넘긴다).
    ffmpeg은 윈도우 전용 — 다른 OS는 enabled=False로 내려가 UI에서 비활성 표시된다.
    """
    system = system or platform.system()
    lib = server_config.LIB_DIR
    if system != "Windows":
        cuda_enabled, cuda_reason, cuda_version = False, ui_text("Windows 전용 (리눅스는 CUDA 프리빌드 없음)"), ""
    else:
        avail = nvidia_driver.cuda_availability(gpus or [])
        cuda_enabled, cuda_reason, cuda_version = avail.version is not None, avail.reason, avail.version or ""
    return [
        EssentialItem(
            key="LlamaCpp", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
        ),
        # CUDA 본체는 Vulkan과 같은 Lib/LlamaCpp/ 아래에 나란히 설치된다(백엔드별 하위 폴더).
        EssentialItem(
            key="LlamaCppCuda", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
            enabled=cuda_enabled, disabled_reason=cuda_reason, cuda_version=cuda_version,
        ),
        EssentialItem(
            key="GptSoVits", kind="direct_archive",
            source=GPTSOVITS_URL,
            save_dir=lib,
            extract_dir=os.path.join(lib, "GptSoVits"),
        ),
        EssentialItem(
            key="Ffmpeg", kind="direct_archive",
            source=FFMPEG_URL,
            save_dir=lib,
            extract_dir=os.path.join(lib, "ffmpeg"),
            enabled=(system == "Windows"),
            disabled_reason="" if system == "Windows"
                            else ui_text("윈도우 전용 (리눅스는 시스템 ffmpeg 사용)"),
        ),
        EssentialItem(
            key="Emotion", kind="hf_repo", source=EMOTION_REPO,
            save_dir=server_config.EMOTION.LOCATION_EMOTION,
        ),
        EssentialItem(
            key="Asr", kind="hf_files",
            source="ggml-org/Qwen3-ASR-0.6B-GGUF",
            save_dir=os.path.join(server_config.DOWNLOAD_DIR, "Asr", "0.6b"),
            files=("Qwen3-ASR-0.6B-Q8_0.gguf",
                   "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf"),
        ),
        EssentialItem(
            key="Speaker", kind="hf_files",
            source=SPEAKER_REPO,
            save_dir=server_config.SPEAKER.LOCATION_SPEAKER,
            files=(server_config.SPEAKER.MODEL_FILE,),
        ),
    ]


def build_asr_optional_item() -> EssentialItem:
    """음성인식 1.7B — 필수 아님(음성인식 탭에서 선택 다운로드)."""
    return EssentialItem(
        key="Asr17", kind="hf_files",
        source="ggml-org/Qwen3-ASR-1.7B-GGUF",
        save_dir=os.path.join(server_config.DOWNLOAD_DIR, "Asr", "1.7b"),
        files=("Qwen3-ASR-1.7B-Q8_0.gguf",
               "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf"),
    )


# ──────────────────────────────────────────────────────────────────────────────
# LoRA 등록부 (라이브러리 탭 "LoRA" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5
# 캐릭터당 HF 리포 1개, 그 안에 Gemma4 사이즈별 파일 1개. 저장 위치는 해당 모델 폴더
# (Models/LLM/<사이즈 키>/)라 LLM 탭의 LoRA 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다.
# 리포 ID가 빈 문자열이면 미업로드 — 잡은 안내만 보고한다(HfFilesJob 가드).
# ──────────────────────────────────────────────────────────────────────────────
LORA_CHARACTERS = (("lucia", "루시아"), ("hiyori", "히요리"))   # loc-ignore — 캐릭터 이름(번역 대상 아님, 스펙 §2)
LORA_REPOS = {"lucia": "", "hiyori": ""}   # 업로드 후 "MelissaJ/lucia-gemma4-lora-gguf" 형태로 채운다
LORA_FILENAME_RULE = "{캐릭터}-{모델키 소문자}.lora.gguf"   # loc-ignore — 툴팁은 영어 표기 규칙을 템플릿에 따로 둔다


def lora_filename(character: str, size_key: str) -> str:
    """LoRA GGUF 파일명 규칙 — LORA_FILENAME_RULE의 단일 구현. UI 툴팁이 이 규칙을 안내한다."""
    return f"{character}-{size_key.lower()}.lora.gguf"


def _lora_pairs():
    """LoRA 항목 순서의 단일 출처 — 캐릭터 × 사이즈 (루시아 5 → 히요리 5)."""
    for character, label in LORA_CHARACTERS:
        for size_key in _QAT_SIZE_KEYS:
            yield character, label, size_key


def build_lora_items(download_dir: Optional[str] = None) -> List[EssentialItem]:
    """캐릭터 × 사이즈 순(루시아 5 → 히요리 5)의 선택 다운로드 항목 10개.
    download_dir: 저장 루트(기본 server_config.DOWNLOAD_DIR) — DownloadManager가 자기 save_dir을 넘긴다."""
    base = download_dir or server_config.DOWNLOAD_DIR
    items: List[EssentialItem] = []
    for character, _label, size_key in _lora_pairs():
        items.append(EssentialItem(
            key=f"Lora_{character}_{size_key}", kind="hf_files",
            source=LORA_REPOS[character],
            save_dir=os.path.join(base, "LLM", size_key),
            files=(lora_filename(character, size_key),),
        ))
    return items


def lora_items_payload() -> list:
    """관리 UI(/api/state.lora_items)가 행을 그릴 재료 — 키·제목·툴팁을 서버가 만든다
    (JS에 파일명 규칙을 중복 기재하지 않는다). 순서는 build_lora_items와 같다."""
    out = []
    for (character, label, size_key), item in zip(_lora_pairs(), build_lora_items()):
        repo = item.source or ui_text("(미업로드)")
        out.append({
            "key": item.key,
            **ui_fields("title", "{0} LoRA — {1}", label, _QAT_SIZE_LABELS[size_key]),
            **ui_fields("tooltip", "저장 위치: Models/LLM/{0}/ · 파일명: {1} · 리포: {2} · 규칙: {3}",
                        size_key, item.files[0], repo, ui_text("{캐릭터}-{모델키 소문자}.lora.gguf")),
        })
    return out
