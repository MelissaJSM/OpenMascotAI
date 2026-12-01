# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/registry.py
# 모델 다운로드에 필요한 정보(Hugging Face 리포지토리 ID·파일)를 관리하는 레지스트리입니다.
# 대화 모델은 Qwen3.8 27B 하나(unsloth GGUF 리포 — 4비트·6비트·8비트·16비트, 본체·mmproj·MTP를 골라 받음)입니다(2026-12-01).
# 필수 파일(llama.cpp Vulkan·CUDA/GptSoVits/감정분석/음성인식/화자인식)과 캐릭터 말투(LoRA) 레지스트리도
# 이 파일이 담당합니다.
# llama.cpp는 고정 URL 대신 kind="latest_release"로 표시되며, 실제 최신 릴리즈
# 조회·다운로드는 Core/LlamaCpp/releases.py가 클릭 시점에 수행합니다.
# downloads.DownloadManager가 기동 시 build_*_registry/items로 잡 목록을 만들고, startup_checks가
# build_essential_registry로 필수 파일 점검을 돌리며, routes/system.py가 lora_items_payload로 UI 행을 그린다.
# 고정 URL 자산(GptSoVits·ffmpeg)은 sha256·크기를 여기 고정해 받은 뒤 대조한다(보안 S12).
# EN: Static registry of downloadable assets — the Qwen3.8 27B sizes (core + mmproj + MTP picked from one unsloth repo),
#     essential files (llama.cpp Vulkan/CUDA, GptSoVits, ffmpeg, emotion/ASR/speaker models) and the character-style LoRA
#     rows (Hiyori × Qwen size). Fixed-URL archives carry a pinned sha256/size; LoRA rows pick the character's Qwen
#     *.lora.gguf in its repo.
#     Consumed by DownloadManager (job construction), startup_checks (essential-file check) and routes/system.py.
# ──────────────────────────────────────────────────────────────────────────────
import difflib
import os
import platform
import posixpath
import re
from dataclasses import dataclass
from typing import List, Optional

import Core.runtime.server_config as server_config
from Core.hardware import nvidia_driver
from Core.runtime.ui_text import ui_fields, ui_text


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
    remote_files: tuple = ()   # kind="hf_files": files와 같은 순서의 리포 안 경로(하위 폴더 포함) — 비면 files와 같은 이름을 찾는다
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
# Qwen3.8 27B (다운로드 탭 "Qwen3.8 27B" 하위 탭, 2026-12-01)
# 한 리포(unsloth GGUF)에서 크기마다 본체 + 그림을 보는 파일(mmproj, 필수) + 답을 빨리 뽑는 파일(MTP draft, 선택)을 골라 받는다.
# 리포 안에서는 MTP/·BF16/ 하위 폴더에 있지만 저장은 모델 폴더(Models/LLM/<키>/) 바로 아래 평평하게 둔다 — autoselect가 폴더 바로
# 안의 *.gguf만 보고, 본체는 폴더당 하나여야 하므로 크기마다 폴더를 따로 쓴다(키 = 폴더 이름).
# 고른 파일(2026-12-01 리포 기준, 크기는 소수점 둘째 자리 GB). 1·2·3·5비트는 2026-12-02 사용자 요청("넣을 수 있는 건 넣어 두자")으로 더했다:
#   · 1비트  UD-IQ1_M   6.73 — 리포의 1비트 둘(IQ1_S 6.19·IQ1_M) 가운데 큰 쪽. 12GB 카드용이지만 답의 품질이 크게 떨어진다
#   · 2비트  UD-Q2_K_XL 9.95 — UD 2비트 가운데 가장 큰 파일(16GB 카드 한 장)
#   · 3비트  UD-Q3_K_XL 13.15 — UD 3비트 가운데 가장 큰 파일(20GB 카드 한 장)
#   · 4비트  UD-Q4_K_XL 17.66 — Unsloth 동적 양자화(UD)의 4비트 가운데 가장 큰 파일(24GB 카드 한 장에 대화 길이 몫을 남기는 크기)
#   · 5비트  UD-Q5_K_XL 20.98 — UD 5비트 가운데 가장 큰 파일(24GB와 32GB 사이)
#   · 6비트  UD-Q6_K_XL 25.30 — 4비트와 같은 기준(UD 6비트 가운데 가장 큰 파일, 32GB 카드 한 장에 맞춘 크기)
#   · 8비트  UD-Q8_K_L  28.05 — 개발 실측 조건(2026-11-17 점검·루시아 LoRA)과 같은 파일
#   · 16비트 BF16 두 조각 49.99 + 4.67 — 리포에 F16 본체는 없고 BF16만 있다. 첫 조각이 본체로 잡히고 llama-server가 같은 폴더의
#     나머지 조각을 읽는다(그래픽카드 메모리 예상도 조각을 모두 더한다 — hardware/vram_estimate).
#   · mmproj-F16 0.93 — 리포에는 BF16·F16 두 가지가 있다. F16은 모든 백엔드(Vulkan·CUDA·CPU)가 받는 형식이라 모든 크기가 이것.
#   · MTP/mtp-Qwen3.8-27B-Q4_0 1.37 — 리포에 하나뿐이다. 본체 양자화와 상관없이 같은 모델이면 짝이 맞는다.
# 이 MTP 파일은 대화 모델 탭의 'MTP' 칸에 잡히지만 켜고 끄기(MTP_ENABLED)는 사용자 몫이다(기본 꺼짐).
# ──────────────────────────────────────────────────────────────────────────────
QWEN38_REPO = "unsloth/Qwen3.8-27B-GGUF"
_QWEN38_MMPROJ = "mmproj-F16.gguf"
_QWEN38_MTP = "MTP/mtp-Qwen3.8-27B-Q4_0.gguf"
# 다운로드 키(= Models/LLM 아래 폴더 이름) → 리포 안 본체 경로(조각이면 순서대로 전부). 순서가 다운로드 탭 줄 순서다(작은 것 → 큰 것)
_QWEN38_CORES = {
    "Qwen38_27b_q1": ("Qwen3.8-27B-UD-IQ1_M.gguf",),
    "Qwen38_27b_q2": ("Qwen3.8-27B-UD-Q2_K_XL.gguf",),
    "Qwen38_27b_q3": ("Qwen3.8-27B-UD-Q3_K_XL.gguf",),
    "Qwen38_27b_q4": ("Qwen3.8-27B-UD-Q4_K_XL.gguf",),
    "Qwen38_27b_q5": ("Qwen3.8-27B-UD-Q5_K_XL.gguf",),
    "Qwen38_27b_q6": ("Qwen3.8-27B-UD-Q6_K_XL.gguf",),
    "Qwen38_27b_q8": ("Qwen3.8-27B-UD-Q8_K_L.gguf",),
    "Qwen38_27b_bf16": ("BF16/Qwen3.8-27B-BF16-00001-of-00002.gguf",
                        "BF16/Qwen3.8-27B-BF16-00002-of-00002.gguf"),
}
QWEN38_KEYS = tuple(_QWEN38_CORES)
# 크기 키 → 쉬운 이름(웹 catalog.js QWEN_MODELS의 name과 같다 — 캐릭터 말투 줄 제목 "{캐릭터} LoRA — {이 이름}"에 쓴다)
_QWEN38_LABELS = {
    "Qwen38_27b_q1": ui_text("Qwen3.8 27B 1비트"),
    "Qwen38_27b_q2": ui_text("Qwen3.8 27B 2비트"),
    "Qwen38_27b_q3": ui_text("Qwen3.8 27B 3비트"),
    "Qwen38_27b_q4": ui_text("Qwen3.8 27B 4비트"),
    "Qwen38_27b_q5": ui_text("Qwen3.8 27B 5비트"),
    "Qwen38_27b_q6": ui_text("Qwen3.8 27B 6비트"),
    "Qwen38_27b_q8": ui_text("Qwen3.8 27B 8비트"),
    "Qwen38_27b_bf16": ui_text("Qwen3.8 27B 16비트 (원본)"),
}


def build_qwen38_items(download_dir: Optional[str] = None) -> List[EssentialItem]:
    """Qwen3.8 27B 여덟 크기(1·2·3·4·5·6·8·16비트, 작은 것부터)의 선택 다운로드 항목 — 각각 본체·mmproj·MTP를 Models/LLM/<키>/에 평평하게 받는다.
    download_dir: 저장 루트(기본 server_config.DOWNLOAD_DIR) — DownloadManager가 자기 save_dir을 넘긴다."""
    base = download_dir or server_config.DOWNLOAD_DIR
    items: List[EssentialItem] = []
    for key, cores in _QWEN38_CORES.items():
        remote = cores + (_QWEN38_MMPROJ, _QWEN38_MTP)
        items.append(EssentialItem(
            key=key, kind="hf_files", source=QWEN38_REPO,
            save_dir=os.path.join(base, "LLM", key),
            files=tuple(posixpath.basename(path) for path in remote),
            remote_files=remote,
        ))
    return items


# ──────────────────────────────────────────────────────────────────────────────
# LoRA 등록부 (다운로드 탭 "캐릭터 말투(LoRA)" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5, 2026-12-01 Qwen3.8 27B로 바꿈
# 줄은 캐릭터(히요리 — 2026-12-01 사용자 결정으로 히요리만) × Qwen3.8 27B 크기(1·2·3·4·5·6·8·16비트). LoRA는 본체를 얼마나 줄였든 같은
# 모델이면 맞으므로 캐릭터 리포의 Qwen용 파일
# 하나를 모든 크기 줄이 함께 받는다 — 저장 위치가 그 크기의 모델 폴더(Models/LLM/<크기 키>/)라 대화 모델 탭의 캐릭터 말투(LoRA)
# 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다. 쓰는 크기의 줄만 받으면 된다.
# 리포 ID가 빈 문자열이면 미업로드 — 잡은 안내만 보고하고 상태 available=False(웹은 "준비 중").
# 리포 안의 파일 이름은 규칙과 달라도 된다 — pick_lora_file이 이 캐릭터의 Qwen용 *.lora.gguf를 골라 저장은 규칙 이름(lora_filename)으로
# 한다(히요리 리포의 파일은 hiyori_qwen38_27b_gguf.lora.gguf — 2026-12-01 확인).
# ──────────────────────────────────────────────────────────────────────────────
LORA_CHARACTERS = (("hiyori", "히요리"),)   # loc-ignore — 캐릭터 이름(번역 대상 아님, 스펙 §2)
LORA_REPOS = {"hiyori": "MelissaJ/hiyori_qwen38_27b_gguf-GGUF"}   # 빈 문자열이면 미업로드(웹은 "준비 중")
LORA_FILENAME_RULE = "{캐릭터}-{모델키 소문자}.lora.gguf"   # loc-ignore — 툴팁은 영어 표기 규칙을 템플릿에 따로 둔다
_LORA_SUFFIX = ".lora.gguf"
_LORA_MODEL_TOKEN = "qwen"                 # 이 모델용 LoRA 표지(비교용 이름 안) — 있으면 그 파일을 고른다


def lora_filename(character: str, size_key: str) -> str:
    """LoRA GGUF 파일명 규칙 — LORA_FILENAME_RULE의 단일 구현. UI 툴팁이 이 규칙을 안내한다."""
    return f"{character}-{size_key.lower()}.lora.gguf"


def _lora_norm(name: str) -> str:
    """비교용 이름 — 소문자, .lora.gguf 접미 제거, 영숫자만(구분자 -·_·. 차이를 없앤다)."""
    low = name.lower()
    if low.endswith(_LORA_SUFFIX):
        low = low[:-len(_LORA_SUFFIX)]
    return re.sub(r"[^0-9a-z]", "", low)


def pick_lora_file(names, character: str, size_key: str):
    """리포 파일 이름 목록에서 이 캐릭터의 Qwen3.8 27B용 LoRA(*.lora.gguf)를 고른다 — 없으면 None(받지 않는다).

    1) 등록 이름(lora_filename — 이 크기 줄의 이름)과 같으면(대소문자 무시) 그것. 그 밖의 후보는 파일 이름에 캐릭터(예: hiyori)가 든
    것만이다 — 다른 캐릭터 LoRA를 고르지 않는다. 2) 후보 중 모델 표지(qwen)가 든 것 — 여럿이면 등록 이름과 가장 비슷한 것.
    3) 표지가 없는 후보가 하나뿐이면 그것. 크기는 가리지 않는다 — 한 파일을 모든 크기 줄이 함께 쓴다.
    """
    loras = [n for n in names if n.lower().endswith(_LORA_SUFFIX)]
    want = lora_filename(character, size_key)
    for name in loras:
        if name.lower() == want.lower():
            return name
    mine = [n for n in loras if _lora_norm(character) in _lora_norm(n)]
    marked = [n for n in mine if _LORA_MODEL_TOKEN in _lora_norm(n)]
    if marked:
        return max(marked, key=lambda n: difflib.SequenceMatcher(None, _lora_norm(n), _lora_norm(want)).ratio())
    if len(mine) == 1:
        return mine[0]
    return None


def _lora_pairs():
    """LoRA 항목 순서의 단일 출처 — 캐릭터 × Qwen3.8 27B 크기 (히요리 4)."""
    for character, label in LORA_CHARACTERS:
        for size_key in QWEN38_KEYS:
            yield character, label, size_key


def build_lora_items(download_dir: Optional[str] = None) -> List[EssentialItem]:
    """캐릭터 × 크기 순(히요리 4)의 선택 다운로드 항목 4개.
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
    model(짝이 되는 대화 모델의 다운로드 키 — Qwen38_27b_q8 등)도 읽기 전용 — 다운로드 탭이 캐릭터별로 묶은 줄에 그 모델의 쉬운 이름을
    붙인다(웹 tabs/library/catalog.js, 같은 스펙 §4-3)."""
    out = []
    for (character, label, size_key), item in zip(_lora_pairs(), build_lora_items()):
        repo = item.source or ui_text("(미업로드)")
        out.append({
            "key": item.key,
            **ui_fields("title", "{0} LoRA — {1}", label, _QWEN38_LABELS[size_key]),
            **ui_fields("tooltip", "저장 위치: Models/LLM/{0}/ · 파일명: {1} · 리포: {2} · 규칙: {3}",
                        size_key, item.files[0], repo, ui_text("{캐릭터}-{모델키 소문자}.lora.gguf")),
            "character": label,
            "file": item.files[0],
            "model": size_key,
        })
    return out
