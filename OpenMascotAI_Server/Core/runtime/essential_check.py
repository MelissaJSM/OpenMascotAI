# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/essential_check.py
# 기동 시 필수 파일(llama.cpp Vulkan/GptSoVits/ffmpeg/감정분석/음성인식/화자인식) 설치 상태 점검.
# llama.cpp (CUDA)는 선택 항목이라 미설치도 'skipped'로 보고해 기동을 막지 않는다.
# 키 파일 존재만 검사한다 (네트워크·전체 CRC 없음 — 수십 ms).
# llama.cpp는 설치 빌드를 스캔으로 판정한다(고정 버전 상수 없음).
# EssentialItem은 덕 타이핑으로 받는다 (Core→Ui 역방향 의존 금지).
# 부르는 곳: Core/manager/startup_checks.py(관리 서버 기동 시 check_essential_files)·
# Core/manager/downloads.py(gptsovits_installed/ffmpeg_installed로 설치 완료 판정 재사용)·
# Core/manager/download_jobs.py(emotion_model_installed — 라이브러리 탭 installed 표시).
# EN: Startup check of required runtime files (llama.cpp, GptSoVits, ffmpeg, emotion/ASR/speaker models)
#     by key-file presence only. Called from manager/startup_checks.py; downloads.py and download_jobs.py reuse the
#     *_installed() predicates. CUDA llama.cpp is optional and reports "skipped" when absent.
# ──────────────────────────────────────────────────────────────────────────────
import os
import platform
import shutil
from dataclasses import dataclass
from typing import List, Optional

from Core.LlamaCpp import backends, binaries

# 로그 표시용 한국어 이름
_LABELS = {
    "LlamaCpp": "llama.cpp (Vulkan)",
    "LlamaCppCuda": "llama.cpp (CUDA)",   # 줄이 있으면 "(CUDA 13.x)", 설치본이 있으면 그 실제 버전 "(CUDA 13.3)"으로 바뀐다
    "GptSoVits": "GptSoVits (TTS)",
    "Ffmpeg": "FFmpeg",
    "Emotion": "감정분석 모델",
    "Asr": "음성인식 모델 (0.6B)",
    "Speaker": "화자 인식 모델",
}

# 해제형 항목의 설치 판정 키 파일 (GptSoVits는 _check_gptsovits 전용 판정)
_KEY_FILES = {
    "Ffmpeg": "ffmpeg.exe",
}

# GptSoVits 설치 판정 프로브 — gptsovits_installed()와 _check_gptsovits()가 같은 상수를 쓴다
_GPTSOVITS_KEY_FILE = "api_v2.py"
_GPTSOVITS_ZIP_MARKER = ("GPT_SoVITS", "text")   # 다운로드 zip에서만 오는 디렉터리

# 받다 만 llama.cpp 아카이브(.part) 잔재 — 백엔드·OS 무관 (backends.LLAMA_PART_RE 단일 출처)
_LLAMA_PART_RE = backends.LLAMA_PART_RE
_PART_SUFFIX = ".part"


@dataclass(frozen=True)
class CheckResult:
    """필수 파일 항목 하나의 점검 결과 — startup_checks가 로그·상태 페이로드로 옮긴다."""
    key: str      # 항목 키
    label: str    # 로그 표시용 이름
    status: str   # "ok" | "missing" | "damaged" | "skipped"
    detail: str = ""  # 상세 사유/안내


def gptsovits_installed(extract_dir: str) -> bool:
    """GptSoVits 설치 완료 판정 — downloads.py가 재사용한다.

    Lib/는 git 추적 밖이라 새 클론에는 이 폴더가 없고, GptSoVits.zip이 코드(api_v2.py 등)까지 전부 공급한다.
    키 파일(api_v2.py)만으로는 설치로 보지 않고 zip 해제본의 GPT_SoVITS/text/까지 있어야 설치로 본다 —
    파일 몇 개만 남은 폴더(수동 복사 등)를 설치로 오판하지 않게.
    """
    return (os.path.isfile(os.path.join(extract_dir, _GPTSOVITS_KEY_FILE))
            and os.path.isdir(os.path.join(extract_dir, *_GPTSOVITS_ZIP_MARKER)))


def ffmpeg_installed(extract_dir: str) -> bool:
    """FFmpeg(윈도우) 설치 완료 판정 — downloads.py가 재사용한다."""
    return os.path.isfile(os.path.join(extract_dir, _KEY_FILES["Ffmpeg"]))


def emotion_model_installed(model_dir: str) -> bool:
    """감정분석 모델 설치 완료 판정(필요 파일 3종 전부) — 라이브러리 탭 installed(download_jobs.HfRepoJob)가 재사용한다.

    다운로드는 파일마다 .part에 받아 다 받은 뒤에만 최종 이름으로 바꾸므로(보고서 D2) 존재 = 완성본이다.
    """
    # 지연 import — onnx_classifier는 numpy/tokenizers를 끌고 온다(_check_model_dir와 같은 이유)
    from Core.emotion.onnx_classifier import REQUIRED_FILES
    return all(os.path.isfile(os.path.join(model_dir, f)) for f in REQUIRED_FILES)


def check_essential_files(items, system: Optional[str] = None) -> List[CheckResult]:
    """필수 파일 항목들의 설치 상태를 파일시스템만으로 판정한다.

    Args:
        items: EssentialItem 목록 (key/save_dir/extract_dir/source/enabled 사용).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
    """
    system = system or platform.system()
    results = []
    for item in items:
        label = _LABELS.get(item.key, item.key)
        try:
            results.append(_check_item(item, label, system))
        except Exception as e:
            # 한 항목의 어떤 실패도 나머지 항목 점검을 접게 두지 않는다
            # (OSError뿐 아니라 잘못된 항목 값에서 오는 ValueError 등도 포함).
            results.append(CheckResult(item.key, label, "damaged", f"검사 중 오류: {e}"))
    return results


# ──────────────────────────────────────────────────────────────
# 항목별 판정
# ──────────────────────────────────────────────────────────────
def _check_item(item, label: str, system: str) -> CheckResult:
    """항목 키·종류(kind)에 따라 알맞은 _check_* 판정기로 분기한다.

    순서가 계약이다: CUDA(선택 항목) → 비활성 항목(skipped) → LlamaCpp(Vulkan) → GptSoVits →
    해제형(_KEY_FILES) → hf_files(Asr·Speaker) → HF 모델 폴더(감정분석). 예외는 호출자
    check_essential_files가 "damaged"로 감싼다.
    """
    # CUDA는 선택 항목 — 라벨에 줄("CUDA 13.x", 설치본이 있으면 _check_llamacpp가 실제 소수 버전으로)을
    # 실어주고, 활성이어도 미설치는 기동을 막지 않는다. (비활성 사유는 아래 공통 분기가 detail로 알린다.)
    if item.key == "LlamaCppCuda":
        version = getattr(item, "cuda_version", "") or ""     # 줄("13") — 옛 소수 버전 값("13.3")도 같은 줄로 읽는다
        line = backends.cuda(backends.cuda_line_of(version)) if version else None
        if line is not None:
            label = f"llama.cpp ({line.label})"
        if getattr(item, "enabled", True):
            if line is None:
                # 활성인데 버전이 없다 = 레지스트리 계약 위반 — 점검을 터뜨리지 않고 알린다
                return CheckResult(item.key, label, "skipped", "CUDA 버전 미정")
            return _check_llamacpp(item, label, system, line, optional=True)

    if not getattr(item, "enabled", True):
        # ffmpeg만 대체 수단(시스템 ffmpeg)이 있다 — 있으면 알릴 것이 없고, 없으면 설치를 안내한다
        if item.key == "Ffmpeg":
            return CheckResult(item.key, label, "skipped",
                               "" if shutil.which("ffmpeg") else
                               "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요")
        return CheckResult(item.key, label, "skipped",
                           getattr(item, "disabled_reason", "") or "")

    if item.key == "LlamaCpp":
        return _check_llamacpp(item, label, system, backends.VULKAN)
    if item.key == "GptSoVits":
        return _check_gptsovits(item, label)
    if item.key in _KEY_FILES:
        return _check_extracted_dir(item, label, _KEY_FILES[item.key])
    if getattr(item, "kind", "") == "hf_files":
        return _check_hf_files(item, label)
    return _check_model_dir(item, label)


def _check_llamacpp(item, label: str, system: str, backend, optional: bool = False) -> CheckResult:
    """스캔으로 찾은 최고 빌드 기준: 해제된 llama-server 또는 열리는 아카이브면 정상.

    (다운로드 시 즉시 해제되며, 수동 배치 아카이브는 기동 시 resolve_server_binary()가 해제한다.)
    optional=True(CUDA)는 미설치를 'skipped'(선택 항목)로 보고해 기동을 막지 않는다.
    CUDA는 줄 전체에서 찾으므로, 찾은 설치본의 실제 소수 버전으로 라벨을 바꾼다("llama.cpp (CUDA 13.3)").
    판정은 기동과 같은 binaries.effective_installed를 쓴다 — 새 소수 버전 본체만 받고 cudart가 없으면
    기동이 쓰는 옛 설치본을 보고하고 cudart 대기를 덧붙인다(그 본체를 설치본으로 치지 않는다).
    """
    check_system = system if system == "Windows" else "Linux"  # Windows 외는 Linux 규칙
    if not backend.supported(check_system):
        # 우분투 CUDA 빌드는 릴리스에 있다 — 이 프로그램이 그 OS에서 이 백엔드를 쓰지 않을 뿐이다(backends.supported)
        return CheckResult(item.key, label, "skipped",
                           f"{check_system}에서는 {backend.label} 빌드를 쓰지 않습니다")
    state = binaries.effective_installed(item.save_dir, check_system, backend)
    installed = state.installed
    if installed is not None and installed.cuda_version:
        label = f"llama.cpp (CUDA {installed.cuda_version})"
    # Vulkan·CUDA가 같은 폴더를 쓰므로 잔재는 백엔드별로 본다 — 한쪽의 중단된
    # 다운로드가 다른 쪽을 "손상"으로 몰면 안 된다.
    residue = ("이전 다운로드가 중단된 흔적(.part)이 있습니다."
               if _llama_part_exists(item.save_dir, backend) else "")

    if installed is None:
        if state.pending is not None:
            # 본체만 있고 cudart가 없다 — 기동도 미설치로 본다(선택 항목이면 skipped로 안내만)
            detail = " — ".join(x for x in (state.pending_note, residue) if x)
            return CheckResult(item.key, label, "skipped" if optional else "missing", detail)
        if residue:
            return CheckResult(item.key, label, "damaged", "받다 만 파일(.part)만 있습니다")
        if optional:
            return CheckResult(item.key, label, "skipped",
                               "선택 항목 — 미설치 (NVIDIA면 다운로드 탭에서 받을 수 있습니다)")
        return CheckResult(item.key, label, "missing")

    detail = " — ".join(x for x in (f"설치 빌드: {installed.build}", state.pending_note, residue) if x)
    if installed.exe_path:
        return CheckResult(item.key, label, "ok", detail)
    if binaries.archive_readable(installed.archive_path):
        return CheckResult(item.key, label, "ok", detail)
    return CheckResult(item.key, label, "damaged",
                       f"아카이브가 열리지 않습니다 (설치 빌드: {installed.build})")


def _check_extracted_dir(item, label: str, key_file: str) -> CheckResult:
    """해제형(현재 Ffmpeg): 해제 폴더의 키 파일 존재로 판정한다."""
    part = os.path.join(item.save_dir, item.source.rsplit("/", 1)[-1] + ".part")
    residue = _residue_note(part_path=part, tmp_dir=item.extract_dir + ".tmp")

    if not os.path.isdir(item.extract_dir) or not os.listdir(item.extract_dir):
        return CheckResult(item.key, label, "missing", residue)
    if not os.path.isfile(os.path.join(item.extract_dir, key_file)):
        return CheckResult(item.key, label, "damaged", f"{key_file} 없음")
    return CheckResult(item.key, label, "ok", residue)


def _check_gptsovits(item, label: str) -> CheckResult:
    """GptSoVits: 키 파일만으로는 설치로 보지 않는다 — zip 해제본의 GPT_SoVITS/text/까지 본다 (gptsovits_installed 참고)."""
    part = os.path.join(item.save_dir, item.source.rsplit("/", 1)[-1] + ".part")
    residue = _residue_note(part_path=part, tmp_dir=item.extract_dir + ".tmp")

    if not os.path.isdir(item.extract_dir) or not os.listdir(item.extract_dir):
        return CheckResult(item.key, label, "missing", residue)
    if not os.path.isdir(os.path.join(item.extract_dir, *_GPTSOVITS_ZIP_MARKER)):
        # Lib/는 git 밖이라 폴더가 있는데 zip 해제본 표식이 없으면 파일 몇 개만 남은 상태(수동 복사·옛 잔재)다
        note = "다운로드 산출물 없음 (일부 파일만 남아 있음) — 다운로드 탭 → 필수 파일에서 받으세요"
        return CheckResult(item.key, label, "missing",
                           " ".join(x for x in (note, residue) if x))
    if not os.path.isfile(os.path.join(item.extract_dir, _GPTSOVITS_KEY_FILE)):
        return CheckResult(item.key, label, "damaged", f"{_GPTSOVITS_KEY_FILE} 없음")
    return CheckResult(item.key, label, "ok", residue)


def _check_hf_files(item, label: str) -> CheckResult:
    """지정 파일 목록형(hf_files, 현재 Asr·Speaker): files 전부 있어야 정상.

    다운로드(HfFilesJob)가 .part→replace로 받으므로 존재하는 파일은 완성본으로
    본다 — 전무면 missing, 일부만 있으면 damaged(누락 파일명 안내)."""
    missing = [f for f in item.files
               if not os.path.isfile(os.path.join(item.save_dir, f))]
    if len(missing) == len(item.files):
        return CheckResult(item.key, label, "missing")
    if missing:
        return CheckResult(item.key, label, "damaged",
                           f"필요 파일 누락: {', '.join(missing)}")
    return CheckResult(item.key, label, "ok")


def _check_model_dir(item, label: str) -> CheckResult:
    """HF 모델 폴더(감정분석): 필요 파일 3종 전부 있어야 정상."""
    # 지연 import — onnx_classifier는 numpy/tokenizers를 끌고 와 관리 UI 기동을
    # ~65ms 늦춘다. 여기서는 파일명 상수만 필요하므로 사용 시점에 가져온다.
    from Core.emotion.onnx_classifier import REQUIRED_FILES

    if not os.path.isdir(item.save_dir) or not os.listdir(item.save_dir):
        return CheckResult(item.key, label, "missing")
    missing = [f for f in REQUIRED_FILES
               if not os.path.isfile(os.path.join(item.save_dir, f))]
    if missing:
        return CheckResult(item.key, label, "damaged", f"필요 파일 누락: {', '.join(missing)}")
    return CheckResult(item.key, label, "ok")


# ──────────────────────────────────────────────────────────────
# 헬퍼
# ──────────────────────────────────────────────────────────────
def _llama_part_exists(save_dir: str, backend=None) -> bool:
    """llama.cpp 저장 폴더에 받다 만 아카이브(.part)가 남아있는지 확인한다.

    backend를 주면 그 백엔드의 본체(any_archive_re는 .part 접미를 이미 받는다)와
    동반 아카이브(cudart)만 센다 — Vulkan·CUDA가 같은 폴더를 공유하기 때문이다.
    backend가 None이면 백엔드 무관으로 본다.
    """
    if not os.path.isdir(save_dir):
        return False
    return any(_matches_part(name, backend) for name in os.listdir(save_dir))


def _matches_part(name: str, backend) -> bool:
    """파일명이 이 백엔드의 받다 만 아카이브인지 (backend=None이면 백엔드 무관)."""
    if backend is None:
        return bool(_LLAMA_PART_RE.match(name))
    if backend.any_archive_re.match(name) and name.endswith(_PART_SUFFIX):
        return True
    if backend.companion_re is None or not name.endswith(_PART_SUFFIX):
        return False
    return bool(backend.companion_re.match(name[:-len(_PART_SUFFIX)]))


def _residue_note(part_path: str = "", tmp_dir: str = "") -> str:
    """받다 만 파일/해제 임시 폴더 잔재가 있으면 안내 문구를 만든다."""
    if (part_path and os.path.exists(part_path)) or (tmp_dir and os.path.isdir(tmp_dir)):
        return "이전 다운로드/해제가 중단된 흔적(.part/.tmp)이 있습니다."
    return ""
