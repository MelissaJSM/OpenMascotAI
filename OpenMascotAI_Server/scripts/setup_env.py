# ──────────────────────────────────────────────────────────────────────────────
# scripts/setup_env.py
# 크로스플랫폼(윈도우/우분투) 환경 세팅 본체.
# 런처(setup.bat/setup.sh)가 만든 venv의 python으로 실행된다.
# 표준 라이브러리만 사용한다 (pip 패키지 설치 전에 실행되므로).
# 시스템 의존성(Vulkan/ffmpeg 등)은 점검+안내만 한다 — 설치하지 않는다.
# (DB는 SQLite 내장(2026-08-06 전환) — 별도 서버 점검이 필요 없다)
# ──────────────────────────────────────────────────────────────────────────────
import ctypes.util
import glob
import importlib.util
import os
import platform
import shutil
import subprocess
import sys
import sysconfig
from dataclasses import dataclass

OK, WARN, INFO, FAIL = "ok", "warn", "info", "fail"

# 윈도우 콘솔(cp949) 호환을 위해 이모지 대신 ASCII 태그를 쓴다
_TAGS = {OK: "[OK]   ", WARN: "[주의] ", INFO: "[안내] ", FAIL: "[오류] "}

PY_MIN, PY_MAX = (3, 11), (3, 13)


@dataclass(frozen=True)
class CheckItem:
    name: str         # 항목 이름
    status: str       # OK/WARN/INFO/FAIL
    advice: str = ""  # 미비 시 해결 방법


# ──────────────────────────────────────────────────────────────
# 개별 점검 — 외부 상태는 파라미터로 주입 가능하게 (테스트용)
# ──────────────────────────────────────────────────────────────
def check_python(version_info=None) -> CheckItem:
    vi = tuple(version_info or sys.version_info[:2])
    if PY_MIN <= vi <= PY_MAX:
        return CheckItem("Python 버전", OK)
    return CheckItem(
        "Python 버전", FAIL,
        f"현재 {vi[0]}.{vi[1]} — 3.11~3.13이 필요합니다 (3.13 권장). "
        "venv/ 폴더를 지우고 지원 버전으로 setup을 다시 실행하세요.")


def check_vulkan(system=None, present=None) -> CheckItem:
    system = system or platform.system()
    if present is None:
        if system == "Windows":
            dll = os.path.join(os.environ.get("SystemRoot", r"C:\Windows"),
                               "System32", "vulkan-1.dll")
            present = os.path.isfile(dll)
        else:
            present = ctypes.util.find_library("vulkan") is not None
    if present:
        return CheckItem("Vulkan 로더", OK)
    advice = ("GPU 공식 드라이버(Vulkan 포함)를 설치하세요 "
              "(인텔/AMD/엔비디아). [필수]"
              if system == "Windows"
              else "sudo apt install libvulkan1 을 설치하고 GPU 드라이버를 확인하세요. [필수]")
    return CheckItem("Vulkan 로더", WARN, advice)


def check_ffmpeg_linux(which=shutil.which) -> CheckItem:
    if which("ffmpeg"):
        return CheckItem("ffmpeg", OK)
    return CheckItem("ffmpeg", WARN, "sudo apt install ffmpeg 로 설치하세요. [필수]")


_WEBKIT_PKGS = ("python3-gi", "gir1.2-webkit2-4.1")


def check_webkit_linux(call=subprocess.call, which=shutil.which) -> CheckItem:
    """pywebview 네이티브 창용 GTK/WebKit 패키지 — 없어도 브라우저 폴백이라 [선택]."""
    if which("dpkg") is None:
        return CheckItem("pywebview 네이티브 창", INFO,
                         "dpkg 없음 — 데비안 계열이 아니므로 확인을 생략합니다. [안내]")
    missing = [p for p in _WEBKIT_PKGS
               if call(["dpkg", "-s", p], stdout=subprocess.DEVNULL,
                       stderr=subprocess.DEVNULL) != 0]
    if not missing:
        return CheckItem("pywebview 네이티브 창", OK)
    return CheckItem(
        "pywebview 네이티브 창", WARN,
        f"sudo apt install {' '.join(missing)} — 미설치여도 기본 브라우저로 "
        "폴백됩니다. [선택]")


# 리눅스에서 프리빌드 휠이 없어 pip이 소스에서 컴파일하는 TTS 의존성의 모듈명
_TTS_COMPILED_MODULES = ("mecab", "jieba_fast")  # python-mecab-ko / jieba_fast


def check_build_tools_linux(system=None, header_present=None, which=shutil.which,
                            find_spec=None, version_info=None):
    """TTS 의존성 C 확장 컴파일용 빌드 도구 점검 — 리눅스 전용, pip 설치 전 게이트.

    python-mecab-ko·jieba_fast는 리눅스 프리빌드 휠이 없어 소스 컴파일이
    필요한데, Python.h(python3.X-dev)나 g++가 없으면 설치가 한참 진행된 뒤에야
    실패한다. 설치 시작 전에 확인해 즉시 안내한다. 윈도우는 프리빌드 휠을
    쓰므로 None을 돌려주고 점검을 생략한다.
    """
    system = system or platform.system()
    if system == "Windows":
        return None
    name = "빌드 도구 (python3-dev)"
    find_spec = find_spec or importlib.util.find_spec
    # 이미 venv에 설치돼 있으면 컴파일할 일이 없다 (재실행 시 불필요한 차단 방지)
    if all(find_spec(m) is not None for m in _TTS_COMPILED_MODULES):
        return CheckItem(name, OK)
    if header_present is None:
        header_present = os.path.isfile(
            os.path.join(sysconfig.get_paths()["include"], "Python.h"))
    vi = tuple(version_info or sys.version_info[:2])
    pkgs = []
    if which("g++") is None:
        pkgs.append("build-essential")
    if not header_present:
        pkgs.append(f"python{vi[0]}.{vi[1]}-dev")
    if not pkgs:
        return CheckItem(name, OK)
    return CheckItem(
        name, FAIL,
        f"sudo apt install {' '.join(pkgs)} — TTS 의존성"
        "(python-mecab-ko, jieba_fast)의 C 확장 컴파일에 필요합니다. [필수]")


_MODEL_FILES = ("model.onnx", "tokenizer.json", "config.json")
_ESSENTIAL_ADVICE = "관리 UI의 라이브러리 → 필수 파일 탭에서 일괄 다운로드하세요. [안내]"


def check_essentials(root, system=None):
    """관리 UI(필수 파일 탭) 다운로드 대상 — 키 파일 존재만 본다 (설치는 UI 담당).

    주의: Core/runtime/essential_check.py에 더 정밀한 판정(손상 감지 등)이 있지만
    그쪽은 Core 의존성(numpy 등)이 필요하다. 이 스크립트는 pip 설치 전에도
    돌아야 하므로 표준 라이브러리만으로 존재 여부만 얕게 본다 — 의도된 중복.
    """
    system = system or platform.system()
    lib = os.path.join(root, "Lib")
    items = []

    if system == "Windows":
        llama_bin = os.path.join(lib, "LlamaCpp", "bin", "win-vulkan-*", "llama-server.exe")
        llama_archive = os.path.join(lib, "LlamaCpp", "llama-b*-bin-win-vulkan-x64.zip")
    else:
        llama_bin = os.path.join(lib, "LlamaCpp", "bin", "ubuntu-vulkan-*", "llama-server")
        llama_archive = os.path.join(lib, "LlamaCpp", "llama-b*-bin-ubuntu-vulkan-x64.tar.gz")
    llama_ok = bool(glob.glob(llama_bin) or glob.glob(llama_archive))
    items.append(CheckItem("llama.cpp (Vulkan)", OK if llama_ok else INFO,
                           "" if llama_ok else _ESSENTIAL_ADVICE))

    # api_v2.py 등 일부 파일은 리포에 추적되므로 그것만으로는 설치로 볼 수 없다.
    # 다운로드 zip에서만 오는 산출물(GPT_SoVITS/text/)까지 함께 확인한다.
    tts_ok = (os.path.isfile(os.path.join(lib, "GptSoVits", "api_v2.py"))
              and os.path.isdir(os.path.join(lib, "GptSoVits", "GPT_SoVITS", "text")))
    items.append(CheckItem("GptSoVits (TTS)", OK if tts_ok else INFO,
                           "" if tts_ok else _ESSENTIAL_ADVICE))

    if system == "Windows":  # 리눅스는 시스템 ffmpeg 사용 (check_ffmpeg_linux)
        ff_ok = os.path.isfile(os.path.join(lib, "ffmpeg", "ffmpeg.exe"))
        items.append(CheckItem("FFmpeg (윈도우)", OK if ff_ok else INFO,
                               "" if ff_ok else _ESSENTIAL_ADVICE))

    for key, label in (("Emotion", "감정분석 모델"), ("Search", "검색분류 모델")):
        ok = all(os.path.isfile(os.path.join(lib, key, f)) for f in _MODEL_FILES)
        items.append(CheckItem(label, OK if ok else INFO,
                               "" if ok else _ESSENTIAL_ADVICE))
    return items


def run_checks(root, system=None, vulkan=None,
               ffmpeg=None, webkit=None, essentials=None):
    """OS에 맞는 점검 목록을 조립한다 (개별 점검은 테스트용으로 주입 가능)."""
    system = system or platform.system()
    items = [(vulkan or check_vulkan)(system)]
    if system != "Windows":
        items.append((ffmpeg or check_ffmpeg_linux)())
        items.append((webkit or check_webkit_linux)())
    items.extend((essentials or check_essentials)(root, system))
    return items


# ──────────────────────────────────────────────────────────────
# pip 설치 단계
# ──────────────────────────────────────────────────────────────
def install_stages(python_exe, root):
    """(단계명, 명령, 치명 여부) 목록. pip 업그레이드는 실패해도 계속 진행한다."""
    return [
        ("pip 업그레이드",
         [python_exe, "-m", "pip", "install", "--upgrade", "pip"], False),
        ("requirements.txt 설치",
         [python_exe, "-m", "pip", "install", "-r",
          os.path.join(root, "requirements.txt")], True),
        ("TTS 의존성(requirements_onnx.txt) 설치",
         [python_exe, "-m", "pip", "install", "-r",
          os.path.join(root, "Lib", "GptSoVits", "requirements_onnx.txt")], True),
    ]


def run_install(python_exe, root, call=subprocess.call):
    """설치 단계를 순서대로 실행한다. 치명 단계가 실패하면 그 이름을 돌려준다 (성공 시 None).

    pip 출력은 콘솔에 그대로 흐르게 둔다 — 실패 시 오류가 이미 화면에 보인다.
    """
    for name, cmd, fatal in install_stages(python_exe, root):
        req = cmd[cmd.index("-r") + 1] if "-r" in cmd else None
        if req and not os.path.isfile(req):
            print(f"\n[오류] {name}: 목록 파일이 없습니다 — {req}")
            print("       git checkout 으로 해당 파일을 복원하거나 리포를 다시 받으세요.")
            return name
        print(f"\n=== {name} ===", flush=True)
        if call(cmd) != 0:
            if fatal:
                return name
            print(f"[주의] {name} 실패 — 계속 진행합니다.")
    return None


# 영어 g2p(g2p_en)가 첫 사용 시 받는 NLTK 데이터 — 미리 받아 첫 TTS 기동 지연 방지.
# (NLTK 3.9+는 _eng 접미사 이름을 쓰므로 둘 다 시도한다)
_NLTK_CODE = (
    "import nltk\n"
    "for pkg in ('averaged_perceptron_tagger',"
    " 'averaged_perceptron_tagger_eng', 'cmudict'):\n"
    "    try:\n"
    "        nltk.download(pkg, quiet=True)\n"
    "    except Exception:\n"
    "        pass\n"
)


def prefetch_nltk(python_exe, call=subprocess.call):
    """실패해도 경고만 — TTS 첫 기동 시 자동 다운로드로 복구된다."""
    print("\n=== NLTK 데이터 프리페치 (영어 g2p) ===", flush=True)
    try:
        if call([python_exe, "-c", _NLTK_CODE], timeout=300) != 0:
            raise RuntimeError("nltk download 실패")
    except Exception:
        print("[주의] NLTK 데이터 프리페치 실패 — TTS 첫 실행 시 자동 다운로드됩니다.")


# ──────────────────────────────────────────────────────────────
# 요약 출력
# ──────────────────────────────────────────────────────────────
def summary_lines(items):
    lines = ["", "── 환경 점검 요약 " + "─" * 40]
    for it in items:
        line = _TAGS[it.status] + it.name
        if it.advice:
            line += " — " + it.advice
        lines.append(line)
    lines.append("─" * 56)
    if any(it.status == WARN for it in items):
        lines.append("[주의] 항목을 해결한 뒤 setup을 다시 실행하면 재점검됩니다.")
    elif any(it.status == INFO for it in items):
        lines.append("pip 의존성 설치 완료! [안내] 항목은 관리 UI(openmascotai.py)의 "
                     "라이브러리 → 필수 파일 탭에서 받으세요.")
    else:
        lines.append("환경 세팅 완료! venv의 python으로 openmascotai.py 를 실행하세요.")
    return lines


def main() -> int:
    # cp949 콘솔/리다이렉트에서 유니코드 문구(— 등)로 죽지 않게 방어
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass

    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

    py_item = check_python()
    if py_item.status == FAIL:
        print(_TAGS[FAIL] + py_item.name + " — " + py_item.advice)
        return 1

    if sys.prefix == sys.base_prefix:
        print(_TAGS[FAIL] + "venv 밖 실행 — setup.bat(윈도우) 또는 "
              "bash setup.sh(우분투)로 실행하세요 (시스템 python 오염 방지).")
        return 1

    # 리눅스: TTS 의존성 컴파일용 빌드 도구를 설치 시작 전에 게이트
    if platform.system() != "Windows":
        bt_item = check_build_tools_linux()
        if bt_item is not None and bt_item.status == FAIL:
            print(_TAGS[FAIL] + bt_item.name + " — " + bt_item.advice)
            return 1

    failed = run_install(sys.executable, root)
    if failed is not None:
        print(f"\n[오류] '{failed}' 단계에서 실패했습니다. "
              "위 pip 오류를 해결한 뒤 setup을 다시 실행하세요 "
              "(이미 끝난 단계는 빠르게 지나갑니다).")
        return 1

    prefetch_nltk(sys.executable)
    for line in summary_lines(run_checks(root)):
        print(line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
