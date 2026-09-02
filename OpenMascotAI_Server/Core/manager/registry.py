# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/registry.py
# 모델 다운로드에 필요한 정보(Hugging Face 리포지토리 ID)를 관리하는 레지스트리입니다.
# Gemma4 QAT 단일본(사이즈당 1항목: E2B/E4B/12B/26B-A4B/31B)으로 구성되어 있습니다.
# url_map 값은 GGUF 변환/업로드가 완료되는 대로 채워집니다 (빈 문자열 = 미업로드).
# 필수 파일(llama.cpp/GptSoVits/감정분석/검색분류/음성인식/화자인식) 레지스트리도 이 파일이 담당합니다.
# llama.cpp는 고정 URL 대신 kind="latest_release"로 표시되며, 실제 최신 릴리즈
# 조회·다운로드는 Core/LlamaCpp/releases.py가 클릭 시점에 수행합니다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import platform
from dataclasses import dataclass
from typing import Dict, List, Optional

import Core.runtime.server_config as server_config


@dataclass(frozen=True)
class ModelRegistry:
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


def build_default_registry() -> ModelRegistry:
    # GGUF 리포지토리 ID는 사용자가 변환/업로드하는 대로 채운다.
    # 지금은 전부 미업로드 상태(빈 문자열)이며, 다운로드 버튼은 값이 채워지기
    # 전까지 클릭 시 안내만 표시한다.
    return ModelRegistry(items=list(_QAT_SIZE_KEYS),
                         url_map={key: "" for key in _QAT_SIZE_KEYS})


# ──────────────────────────────────────────────────────────────────────────────
# 필수 파일 레지스트리 (라이브러리 탭 "필수 파일")
# llama.cpp 바이너리, GptSoVits ONNX, 감정분석/검색분류 모델처럼 프로그램 구동에
# 반드시 필요한 파일을 관리한다. 다운로드 방식이 항목마다 정해져 있어(고정 소스
# 또는 최신 릴리즈 조회) url_map이 아닌 EssentialItem 목록으로 표현한다.
# ──────────────────────────────────────────────────────────────────────────────
GPTSOVITS_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                 "/releases/download/gptsovits/GptSoVits.zip")
FFMPEG_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
              "/releases/download/ffmpeg/ffmpeg.zip")
EMOTION_REPO = "MelissaJ/koelectra-emotion-7-emotion-base-onnx"
ROUTER_REPO = "MelissaJ/koelectra-search-7-base-onnx"

# 화자 인식(내 목소리만 듣기, 2026-09-02) — sherpa-onnx 배포 화자 임베딩 모델 모음.
# 파일명은 server_config.SPEAKER.MODEL_FILE이 단일 출처(로드 경로와 같은 값).
SPEAKER_REPO = "csukuangfj/speaker-embedding-models"

# 음성인식(Qwen3-ASR) 리포/파일명 — Core/ai/asr.py의 ASR_REPOS/_MODEL_FILES와 같은 값
# (2026-08-13 스모크 실측 조합). Core.ai.asr을 import하면 requests가 관리 UI 기동에
# 딸려오므로 여기서는 리터럴로 두고, 정합은 tests/test_asr_registry.py가 고정한다.


@dataclass(frozen=True)
class EssentialItem:
    key: str            # 위젯 접두어 (<key>DownloadButton 등)
    kind: str           # "hf_repo" | "hf_files" | "direct_archive" | "latest_release"
    source: str         # HF 리포 ID 또는 직접 다운로드 URL (latest_release는 빈 문자열)
    save_dir: str       # direct_archive: 아카이브가 놓일 폴더 / hf_repo: 모델 폴더(정보용 —
                        # 실제 경로는 DownloadTask가 키로 server_config 상수를 직접 사용)
    extract_dir: str = ""  # 지정 시 다운로드 후 이 폴더로 해제하고 아카이브 삭제
    enabled: bool = True       # False면 다운로드 불가 — UI는 버튼 비활성 + 사유 표시
    disabled_reason: str = ""  # 비활성 사유 (상태 라벨에 표시)
    files: tuple = ()   # kind="hf_files": source 리포에서 받을 파일명 목록


def build_essential_registry(system: Optional[str] = None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 7종을 돌려준다.

    llama.cpp는 kind="latest_release" — 다운로드 클릭 시점에 GitHub 최신 릴리즈를
    조회해 현재 OS의 Vulkan 아카이브를 받는다 (Core/LlamaCpp/releases.py).
    기동 시 binaries.resolve_server_binary()가 Lib/LlamaCpp/ 스캔으로 최고 빌드를
    찾으므로 받은 파일명과 항상 정합한다.
    ffmpeg은 윈도우 전용 — 다른 OS는 enabled=False로 내려가 UI에서 비활성 표시된다.
    """
    system = system or platform.system()
    lib = server_config.LIB_DIR
    return [
        EssentialItem(
            key="LlamaCpp", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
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
                            else "윈도우 전용 (리눅스는 시스템 ffmpeg 사용)",
        ),
        EssentialItem(
            key="Emotion", kind="hf_repo", source=EMOTION_REPO,
            save_dir=server_config.EMOTION.LOCATION_EMOTION,
        ),
        EssentialItem(
            key="Router", kind="hf_repo", source=ROUTER_REPO,
            save_dir=server_config.FILTER.LOCATION_ROUTER,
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
