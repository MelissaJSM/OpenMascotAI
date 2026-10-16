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
# 고정 URL 자산(GptSoVits·ffmpeg)은 sha256·크기를 여기 고정해 받은 뒤 대조한다(보안 S12).
# EN: Static registry of downloadable assets — Gemma4 QAT model repos, essential files (llama.cpp
#     Vulkan/CUDA, GptSoVits, ffmpeg, emotion/ASR/speaker models) and per-character LoRA items.
#     Fixed-URL archives carry a pinned sha256/size; LoRA items pick the closest *.lora.gguf in their repo.
#     Consumed by DownloadManager (job construction), startup_checks (essential-file check) and routes/system.py.
# ──────────────────────────────────────────────────────────────────────────────
import difflib
import os
import platform
import re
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
# 필수 파일 레지스트리 (다운로드 탭 "필수 파일")
# llama.cpp 바이너리, GptSoVits ONNX, 감정분석 모델처럼 프로그램 구동에
# 반드시 필요한 파일을 관리한다. 다운로드 방식이 항목마다 정해져 있어(고정 소스
# 또는 최신 릴리즈 조회) url_map이 아닌 EssentialItem 목록으로 표현한다.
# ──────────────────────────────────────────────────────────────────────────────
GPTSOVITS_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                 "/releases/download/gptsovits/GptSoVits.zip")
FFMPEG_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
              "/releases/download/ffmpeg/ffmpeg.zip")
# 고정 URL 자산의 무결성 기준(보안 S12) — 받은 zip의 sha256·크기가 이 값과 다르면 풀지 않는다(verify_failed).
# 2026-10-01 위 두 주소(로그인 없이 받아짐, 저장소 이름 그대로)에서 받아 계산한 값이며 GitHub 릴리스 API의 digest와 같다.
# ※ GptSoVits.zip(또는 ffmpeg.zip)을 다시 올리면 같은 릴리스에서 이 해시·크기도 반드시 함께 갱신한다 —
#   갱신하지 않으면 새 설치에서 TTS 엔진을 받을 수 없다(검증 실패).
GPTSOVITS_SHA256 = "008e7782bc795a6c33c77f004438c5cd88ed5c1c3e66c177a0bd822fc5a2cea9"
GPTSOVITS_SIZE = 722334988
FFMPEG_SHA256 = "345548ad90d27c0d3d20abbcaa29543fd4a098604866582b77643db868a1fe41"
FFMPEG_SIZE = 93678074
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
    files: tuple = ()   # kind="hf_files": 저장 이름 목록(보통 source 리포의 파일 이름 그대로)
    cuda_version: str = ""     # kind="latest_release"의 CUDA 항목: 받을 CUDA 줄 ("12"/"13") — 소수 버전은 클릭 때 릴리스 자산에서 가장 높은 것
    sha256: str = ""    # kind="direct_archive": 받은 파일이 맞아야 할 sha256(보안 S12) — 빈 값이면 대조 안 함
    size: int = 0       # 위 sha256과 짝인 파일 크기(바이트) — 공간 확인·상태 size_bytes에도 쓴다
    lora_of: tuple = ()        # LoRA 항목: (캐릭터, 사이즈 키) — 리포의 *.lora.gguf 중 가장 가까운 것을 고른다(R3)


def build_essential_registry(system: Optional[str] = None, gpus=None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 7종(llama.cpp Vulkan·CUDA, GptSoVits, ffmpeg, 감정, ASR, 화자)을 돌려준다.

    llama.cpp는 kind="latest_release" — 다운로드 클릭 시점에 GitHub 최신 릴리즈를
    조회해 현재 OS의 아카이브를 받는다 (Core/LlamaCpp/releases.py).
    기동 시 binaries.resolve_server_binary()가 Lib/LlamaCpp/ 스캔으로 최고 빌드를
    찾으므로 받은 파일명과 항상 정합한다.
    llama.cpp (CUDA)는 Windows + NVIDIA 감지 + 드라이버 기준 충족(cuda_availability)일 때만
    enabled — 그 외에는 사유와 함께 비활성. 드라이버가 정하는 것은 줄(12/13)이고, 그 줄의
    실제 소수 버전(13.4 등)은 다운로드 잡이 릴리스 자산에서 고른다. gpus는 gpu_info.get_all_vram_info() 결과이며
    None이면 NVIDIA 없음으로 취급한다(호출부가 명시적으로 넘긴다).
    ffmpeg은 윈도우 전용 — 다른 OS는 enabled=False로 내려가 UI에서 비활성 표시된다.
    """
    system = system or platform.system()
    lib = server_config.LIB_DIR
    if system != "Windows":
        # llama.cpp 릴리스에는 우분투 CUDA 빌드도 있지만 이 프로그램은 CUDA를 Windows에서만 받는다(backends.cuda는 Linux 미지원,
        # 묶음 S10 — 사유는 "없다"가 아니라 "Windows 전용"). 리눅스는 Vulkan 빌드로 돈다.
        cuda_enabled, cuda_reason, cuda_version = False, ui_text("Windows 전용 (리눅스는 Vulkan 사용)"), ""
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
            sha256=GPTSOVITS_SHA256, size=GPTSOVITS_SIZE,
        ),
        EssentialItem(
            key="Ffmpeg", kind="direct_archive",
            source=FFMPEG_URL,
            save_dir=lib,
            extract_dir=os.path.join(lib, "ffmpeg"),
            enabled=(system == "Windows"),
            disabled_reason="" if system == "Windows"
                            else ui_text("윈도우 전용 (리눅스는 시스템 ffmpeg 사용)"),
            sha256=FFMPEG_SHA256, size=FFMPEG_SIZE,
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
    """음성 인식 1.7B — 필수 아님(목소리·듣기 탭 고급 '음성 인식 세부'의 [정확한 모델 받기]로 따로 받는다)."""
    return EssentialItem(
        key="Asr17", kind="hf_files",
        source="ggml-org/Qwen3-ASR-1.7B-GGUF",
        save_dir=os.path.join(server_config.DOWNLOAD_DIR, "Asr", "1.7b"),
        files=("Qwen3-ASR-1.7B-Q8_0.gguf",
               "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf"),
    )


# ──────────────────────────────────────────────────────────────────────────────
# LoRA 등록부 (다운로드 탭 "캐릭터 말투(LoRA)" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5
# 캐릭터당 HF 리포 1개, 그 안에 Gemma4 사이즈별 파일 1개. 저장 위치는 해당 모델 폴더
# (Models/LLM/<사이즈 키>/)라 대화 모델 탭의 캐릭터 말투(LoRA) 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다.
# 리포 ID가 빈 문자열이면 미업로드 — 잡은 안내만 보고하고 상태 available=False(웹은 "준비 중").
# 리포 안의 파일 이름은 규칙과 달라도 된다 — pick_lora_file이 *.lora.gguf 중 가장 가까운 것을 골라
# 저장은 규칙 이름(lora_filename)으로 한다(R3: About이 가리키는 리포의 파일은 lucia_gemma4_31B_qat_gguf.lora.gguf).
# ──────────────────────────────────────────────────────────────────────────────
LORA_CHARACTERS = (("lucia", "루시아"), ("hiyori", "히요리"))   # loc-ignore — 캐릭터 이름(번역 대상 아님, 스펙 §2)
LORA_REPOS = {"lucia": "", "hiyori": ""}   # 업로드 후 "MelissaJ/lucia-gemma4-lora-gguf" 형태로 채운다
LORA_FILENAME_RULE = "{캐릭터}-{모델키 소문자}.lora.gguf"   # loc-ignore — 툴팁은 영어 표기 규칙을 템플릿에 따로 둔다
_LORA_SUFFIX = ".lora.gguf"
# 사이즈 키 → 파일 이름 안의 크기 표기(영숫자만 남긴 소문자) — 다른 크기 파일을 고르지 않게 가른다.
_LORA_SIZE_TOKENS = {
    "Gemma4_e2b": "e2b",
    "Gemma4_e4b": "e4b",
    "Gemma4_12b": "12b",
    "Gemma4_26b_a4b": "26ba4b",
    "Gemma4_31b": "31b",
}


def lora_filename(character: str, size_key: str) -> str:
    """LoRA GGUF 파일명 규칙 — LORA_FILENAME_RULE의 단일 구현. UI 툴팁이 이 규칙을 안내한다."""
    return f"{character}-{size_key.lower()}.lora.gguf"


def _lora_norm(name: str) -> str:
    """비교용 이름 — 소문자, .lora.gguf 접미 제거, 영숫자만(구분자 -·_·. 차이를 없앤다)."""
    low = name.lower()
    if low.endswith(_LORA_SUFFIX):
        low = low[:-len(_LORA_SUFFIX)]
    return re.sub(r"[^0-9a-z]", "", low)


def pick_lora_file(names, character: str, size_key: str, shared_rows: int = 1):
    """리포 파일 이름 목록에서 이 캐릭터·크기의 LoRA(*.lora.gguf)를 고른다 — 없으면 None(받지 않는다).

    1) 등록 이름(lora_filename)과 같으면(대소문자 무시) 그것. 그 밖의 후보는 파일 이름에 캐릭터(예: lucia)가 든 것만이다 —
    같은 크기라도 다른 캐릭터 LoRA를 고르지 않는다. 2) 후보 중 이 크기 표기(_LORA_SIZE_TOKENS)가 든 것 — 여럿이면 등록
    이름과 가장 비슷한 것. 3) 크기 표기가 하나도 없는 후보가 리포에 하나뿐이면 그것 — 단 그 리포를 쓰는 행이 이것 하나일
    때만(shared_rows == 1, 크기별 리포). 여러 크기 행이 같은 리포를 쓰면 모든 행이 같은 파일을 받게 되므로 고르지 않는다.
    """
    loras = [n for n in names if n.lower().endswith(_LORA_SUFFIX)]
    want = lora_filename(character, size_key)
    for name in loras:
        if name.lower() == want.lower():
            return name
    mine = [n for n in loras if _lora_norm(character) in _lora_norm(n)]
    token = _LORA_SIZE_TOKENS.get(size_key, _lora_norm(size_key))
    sized = [n for n in mine if token in _lora_norm(n)]
    if len(sized) == 1:
        return sized[0]
    if sized:
        return max(sized, key=lambda n: difflib.SequenceMatcher(None, _lora_norm(n), _lora_norm(want)).ratio())
    unsized = [n for n in mine if not any(t in _lora_norm(n) for t in _LORA_SIZE_TOKENS.values())]
    if shared_rows == 1 and len(loras) == 1 and unsized == loras:
        return unsized[0]
    return None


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
            lora_of=(character, size_key),
        ))
    return items


def lora_items_payload() -> list:
    """관리 UI(/api/state.lora_items)가 행을 그릴 재료 — 키·제목·툴팁을 서버가 만든다
    (JS에 파일명 규칙을 중복 기재하지 않는다). 순서는 build_lora_items와 같다.
    character(캐릭터 이름 — 번역하지 않는 값)·file(받으면 저장되는 규칙 이름)은 읽기 전용 덧붙임 — 대화 모델 탭의 캐릭터 말투(LoRA)
    드롭다운과 홈 정보 줄이 받은 파일을 캐릭터 이름으로 보인다(웹 js/lora_names.js, 스펙 2026-10-13 control-panel-ui §4-1·§8).
    model(짝이 되는 대화 모델의 다운로드 키 — Gemma4_31b 등)도 읽기 전용 — 다운로드 탭이 캐릭터별로 묶은 줄에 그 모델의 쉬운 이름을
    붙인다(웹 tabs/library/catalog.js, 같은 스펙 §4-3)."""
    out = []
    for (character, label, size_key), item in zip(_lora_pairs(), build_lora_items()):
        repo = item.source or ui_text("(미업로드)")
        out.append({
            "key": item.key,
            **ui_fields("title", "{0} LoRA — {1}", label, _QAT_SIZE_LABELS[size_key]),
            **ui_fields("tooltip", "저장 위치: Models/LLM/{0}/ · 파일명: {1} · 리포: {2} · 규칙: {3}",
                        size_key, item.files[0], repo, ui_text("{캐릭터}-{모델키 소문자}.lora.gguf")),
            "character": label,
            "file": item.files[0],
            "model": size_key,
        })
    return out
