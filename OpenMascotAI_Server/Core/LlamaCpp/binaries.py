# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/binaries.py
# Lib/LlamaCpp/ 스캔 → 아카이브 해제(원자적) → 구버전 정리 → llama-server 경로(ServerBinary).
# 호출처: backend_select.decide가 resolve_server_binary를 주입받아 기동 경로에서 부르고,
# manager/downloads.py가 다운로드 직후 install_from_archive·표시용 find_installed_exe를 부른다.
# EN: Finds, extracts and cleans up the prebuilt llama.cpp builds under Lib/LlamaCpp/ and returns the
#     llama-server path plus launch env. Extraction is atomic (tmp dir → rename); old builds are removed only
#     after a valid newer one exists. Used by backend_select.decide (launch) and the manager's download flow.
# ──────────────────────────────────────────────────────────────────────────────
"""OS·백엔드별 프리빌드 llama.cpp(Vulkan/CUDA) 아카이브를 해제하고 llama-server 경로를 제공한다.

빌드 버전은 고정 핀이 아니라 Lib/LlamaCpp/ 스캔으로 정한다 — 아카이브
(llama-b<빌드>-bin-win-vulkan-x64.zip / llama-b<빌드>-bin-ubuntu-vulkan-x64.tar.gz /
llama-b<빌드>-bin-win-cuda-<버전>-x64.zip)와 해제 폴더(bin/win-vulkan-b<빌드>,
bin/win-cuda-13.3-b<빌드> 등) 중 가장 높은 빌드를 사용한다. 파일명·폴더명 규칙은
backends.Backend가 소유하고, 이 모듈은 백엔드를 인자로 받아 그 규칙대로 동작한다 —
Vulkan과 CUDA 설치본은 서로 다른 폴더로 공존하며 구버전 정리도 백엔드별로 이뤄진다.
CUDA는 본체 zip과 런타임 zip(cudart-llama-bin-win-cuda-<버전>-x64.zip)을 같은 폴더로
합쳐야 완전한 설치이며(cudart64_*.dll 마커), cudart zip은 빌드가 올라가도 재사용하므로
정리 대상에서 제외한다.
아카이브는 라이브러리 탭 "필수 파일"이 GitHub 최신 릴리즈에서 받아 즉시 해제하며
(해제 성공 시 원본 삭제), 수동으로 받아 Lib/LlamaCpp/에 두면 기동 시 해제된다.
resolve 성공 시마다 구버전 아카이브·해제 폴더를 자동 정리한다.
"""
import glob
import gzip
import logging
import os
import platform
import shutil
import stat
import tarfile
import zipfile
import zlib
from dataclasses import dataclass, field
from typing import Dict, Optional

from Core.LlamaCpp import backends, releases
from Core.LlamaCpp.backends import Backend
from Core.runtime import fs_retry
from Core.runtime.ui_text import ui_text

logger = logging.getLogger("system.llamacpp")

# ── 설치 빌드 스캔 (스캔 기반 동적 버전 관리) ─────────────────────────
_EXE_NAMES = {"Windows": "llama-server.exe", "Linux": "llama-server"}


def _require_supported(backend: Backend, system: str) -> None:
    """OS가 Windows/Linux가 아니거나 그 OS에 이 백엔드 프리빌드가 없으면 RuntimeError(ui_text)."""
    if system not in _EXE_NAMES:
        raise RuntimeError(ui_text("지원하지 않는 OS: {0} (Windows/Linux만 지원합니다)", system))
    if not backend.supported(system):
        raise RuntimeError(ui_text("{0}에는 {1} 프리빌드가 없습니다", system, backend.label))


def archive_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    """빌드 태그로 OS별 아카이브 파일명을 조립한다 (기본 Vulkan — 안내 문구용)."""
    return backend.archive_name(build, system)


def bin_dir_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    """빌드 태그로 OS별 해제 폴더명을 조립한다 (기본 Vulkan)."""
    return backend.bin_dir_name(build, system)


@dataclass(frozen=True)
class InstalledBuild:
    """스캔이 찾은 최고 빌드 — 아카이브와 완전 해제본 중 있는 쪽의 경로를 담는다(find_installed/find_installed_exe)."""
    build: str         # 예: "b10245"
    archive_path: str  # 아카이브 절대경로 ("" = 없음)
    exe_path: str      # 스캔 결과 기록용 ("" = 미해제 또는 동반 마커(cudart DLL) 없음)


def find_installed(base_dir: str, system: str, backend: Backend) -> Optional[InstalledBuild]:
    """base_dir을 스캔해 해당 백엔드의 설치된(아카이브 또는 완전 해제본) 최고 빌드를 찾는다.

    실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다 — 아카이브가 있으면
    resolve_server_binary()가 처음부터 다시 해제해 복구한다. 동반 마커(cudart DLL)가
    필요한 백엔드는 마커까지 있어야 완전 해제본이다.
    """
    _require_supported(backend, system)

    builds: Dict[str, Dict[str, str]] = {}
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = backend.archive_res[system].match(name)
            if m and os.path.isfile(os.path.join(base_dir, name)):
                builds.setdefault(m.group(1), {})["archive"] = os.path.join(base_dir, name)

    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = backend.bin_dir_res[system].match(name)
            if not m:
                continue
            exe = os.path.join(bin_root, name, _EXE_NAMES[system])
            if os.path.isfile(exe) and _companion_marker_present(os.path.join(bin_root, name),
                                                                 backend):
                builds.setdefault(m.group(1), {})["exe"] = exe

    if not builds:
        return None
    best = max(builds, key=lambda b: releases.build_number(b) or 0)
    return InstalledBuild(
        build=best,
        archive_path=builds[best].get("archive", ""),
        exe_path=builds[best].get("exe", ""),
    )


def find_installed_exe(base_dir: str, system: str,
                       backend: Backend) -> Optional[InstalledBuild]:
    """완전 해제본(실행 파일 + 동반 마커)이 있는 최고 빌드 — 표시용. 아카이브만 있는 빌드는 무시한다.

    (find_installed는 설치/정리 판정용이라 아카이브만 있는 신버전도 최고 빌드로 본다.
    그래서 새 아카이브를 받아둔 상태에서 그것만 물어보면 멀쩡히 동작하는 구버전
    설치본이 "미설치"로 보인다 — 라이브러리 탭 제목·상태 표시는 이 함수를 쓴다.)
    """
    _require_supported(backend, system)

    builds: Dict[str, str] = {}
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = backend.bin_dir_res[system].match(name)
            if not m:
                continue
            bin_dir = os.path.join(bin_root, name)
            exe = os.path.join(bin_dir, _EXE_NAMES[system])
            if os.path.isfile(exe) and _companion_marker_present(bin_dir, backend):
                builds[m.group(1)] = exe

    if not builds:
        return None
    best = max(builds, key=lambda b: releases.build_number(b) or 0)
    return InstalledBuild(build=best, archive_path="", exe_path=builds[best])


def _companion_marker_present(bin_dir: str, backend: Backend) -> bool:
    """동반 아카이브가 필요한 백엔드에서 런타임 DLL(cudart64_*.dll)이 합쳐졌는지 본다."""
    if not backend.companion_marker_glob:
        return True
    return bool(glob.glob(os.path.join(glob.escape(bin_dir), backend.companion_marker_glob)))


def find_companion_archive(base_dir: str, backend: Backend) -> str:
    """동반 아카이브(cudart zip) 경로. 백엔드에 동반 규칙이 없거나 파일이 없으면 ""."""
    if backend.companion_re is None or not os.path.isdir(base_dir):
        return ""
    for name in sorted(os.listdir(base_dir)):
        path = os.path.join(base_dir, name)
        if backend.companion_re.match(name) and os.path.isfile(path):
            return path
    return ""


def cleanup_old_builds(base_dir: str, keep_build: str, backend: Backend) -> None:
    """같은 백엔드의 keep_build 외 빌드 아카이브(.part 포함)와 해제 폴더를 지운다
    (.tmp 잔재는 빌드와 무관하게 항상 정리).

    다른 백엔드의 설치본과 동반 아카이브(cudart)는 건드리지 않는다 — cudart zip은
    빌드가 올라가도 그대로 재사용한다.
    삭제 실패(구버전 llama-server가 아직 떠 있는 등)는 항목 단위로 건너뛰고
    경고만 남긴다 — 다음 resolve_server_binary()가 재시도한다.
    keep_build가 빌드 태그 형식이 아니면(빈 문자열 등) 전체 삭제 사고를 막기 위해
    아무것도 지우지 않고 반환한다.
    """
    if releases.build_number(keep_build) is None:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 빌드 태그 형식이 아님: {keep_build!r}")
        return

    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = backend.any_archive_re.match(name)
            if m and m.group(1) != keep_build:
                _remove_quietly(os.path.join(base_dir, name))
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = backend.any_bin_dir_re.match(name)
            if m and (name.endswith(".tmp") or m.group(1) != keep_build):
                _remove_quietly(os.path.join(bin_root, name))


def archive_readable(path: str) -> bool:
    """아카이브 구조만 빠르게 검사한다 (전체 CRC 검증 아님).

    zip은 파일 끝의 central directory를 읽으므로 절단(truncation)도 걸러내지만,
    tar.gz는 첫 멤버 헤더만 읽으므로 뒷부분 절단은 통과한다 — 다운로더가
    .part→rename 규율로 절단 파일을 최종 이름에 남기지 않으므로 수용한다.
    """
    try:
        if path.endswith(".zip"):
            with zipfile.ZipFile(path) as zf:
                zf.namelist()
        else:
            with tarfile.open(path, "r:gz") as tf:
                tf.next()
        return True
    except Exception:
        return False


def _remove_quietly(path: str, action: str = "구버전 정리") -> None:   # loc-ignore — 로그 문구
    """파일 또는 폴더를 지우고 info 로그를 남긴다. 실패(잠김 등)는 경고만 남기고 예외를 내지 않는다."""
    try:
        if os.path.isdir(path):
            shutil.rmtree(path)
        else:
            os.remove(path)
        logger.info(f"[llama.cpp] {action}: {os.path.basename(path)} 삭제")
    except OSError as e:
        logger.warning(f"[llama.cpp] {action} 실패: {path} ({e})")


@dataclass
class ServerBinary:
    """기동에 필요한 llama-server 위치와 환경 — resolve_server_binary/install_from_archive의 결과.
    supervisor_launch가 exe_path로 실행하고 env는 apply_backend_env가 기동 env 앞에 붙인다."""
    exe_path: str   # llama-server 실행 파일 절대경로
    bin_dir: str    # 해제된 바이너리 폴더 (리눅스에서는 작업 디렉터리 겸 LD_LIBRARY_PATH)
    env: Dict[str, str] = field(default_factory=dict)  # 기동 시 추가할 환경변수
    backend: Optional[Backend] = None   # 이 바이너리의 백엔드 (resolve/install이 채운다)


def install_from_archive(base_dir: str, archive_path: str,
                         system: Optional[str] = None, *,
                         backend: Backend, companion_path: str = "") -> ServerBinary:
    """아카이브를 해제·검증하고, 성공 시 원본 아카이브 삭제 + 구버전 정리한다.

    다운로드 완료 직후(즉시 설치)와 기동 시 해제 폴백(resolve_server_binary)이
    공유하는 단일 설치 경로. 실패(손상·llama-server 없음·런타임 DLL 없음) 시
    아카이브는 남긴다 — "유효한 신버전 확보 후에만 삭제" 불변식.
    archive_path가 최고 빌드가 아니면 설치만 하고 구버전 정리는 생략한다.
    companion_path는 CUDA 런타임 아카이브(cudart zip)로, 본체와 같은 폴더에 합쳐
    해제하며 다음 빌드에도 재사용하므로 삭제하지 않는다. 이미 완전한 해제본이 있으면
    해제를 건너뛰므로 companion_path 없이 다시 불러도 성공한다(멱등).
    """
    system = system or platform.system()
    _require_supported(backend, system)
    _require_archive(archive_path)

    m = backend.archive_res[system].match(os.path.basename(archive_path))
    if not m:
        raise RuntimeError(ui_text(
            "llama.cpp 아카이브 파일명 형식이 아닙니다: {0}\n"
            "(예: {1} — b10245는 예시 빌드)",
            os.path.basename(archive_path), backend.archive_name('b10245', system)))
    build = m.group(1)

    bin_dir = os.path.join(base_dir, "bin", backend.bin_dir_name(build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not (os.path.isfile(exe) and _companion_marker_present(bin_dir, backend)):
        # 실제로 해제해야 할 때만 동반 아카이브를 요구한다 — 이미 완전한 설치본이면
        # cudart 없이 다시 불려도 아래 정리 경로로 그대로 통과해야 한다(멱등).
        if backend.companion_re is not None and not companion_path:
            raise FileNotFoundError(ui_text(
                "{0} 런타임 아카이브(cudart)가 없습니다 — "
                "라이브러리 탭 → 필수 파일에서 llama.cpp ({0})를 다시 다운로드하세요.", backend.label))
        if companion_path:
            _require_archive(companion_path)

        # 손상 예외가 본체·cudart 중 어느 파일에서 났는지 지목하기 위한 추적값
        failing = {"path": archive_path}
        try:
            if system == "Windows":
                def _extract_all(tmp_dir: str) -> None:
                    """본체 zip을 풀고, 있으면 cudart zip을 같은 임시 폴더에 덧풀어 합친다."""
                    _extract_zip(archive_path, tmp_dir)
                    if companion_path:
                        failing["path"] = companion_path
                        _extract_zip(companion_path, tmp_dir)
                _atomic_extract(bin_dir, _extract_all)
            else:
                def _extract_and_chmod(tmp_dir: str) -> None:
                    """tar.gz를 최상위 폴더 없이 풀고 실행 비트를 준다(리눅스)."""
                    _extract_tar_stripped(archive_path, tmp_dir)
                    _make_executable(tmp_dir)
                _atomic_extract(bin_dir, _extract_and_chmod)
        except (zipfile.BadZipFile, tarfile.TarError, EOFError,
                gzip.BadGzipFile, zlib.error) as e:
            # 손상 아카이브 — 재다운로드를 안내한다. 두 아카이브 모두 남긴다.
            # (경로탈출 RuntimeError는 이 튜플에 없으므로 그대로 전파된다.)
            if failing["path"] == companion_path:
                raise RuntimeError(ui_text(
                    "{0} 런타임 아카이브(cudart)가 손상된 것 같습니다: {1}\n"
                    "이 파일을 지우고 라이브러리 탭에서 llama.cpp ({0})를 다시 다운로드하세요. ({2})",
                    backend.label, companion_path, e)
                ) from e
            raise RuntimeError(ui_text(
                "llama.cpp 아카이브({0}, {1})가 손상된 것 같습니다: {2}\n"
                "필수 파일 탭에서 다시 다운로드하세요. ({3})",
                build, backend.label, archive_path, e)
            ) from e

        if not os.path.isfile(exe):
            # 열리긴 했지만 llama-server가 없는 아카이브 — 여기서 멈춰야
            # 아래 삭제·정리가 정상 구버전을 건드리지 않는다.
            raise RuntimeError(ui_text(
                "llama.cpp 아카이브({0})에 llama-server가 없습니다: {1}\n"
                "필수 파일 탭에서 다시 다운로드하세요.", build, archive_path))
        if not _companion_marker_present(bin_dir, backend):
            raise RuntimeError(ui_text(
                "{0} 런타임 DLL({1})이 없습니다: {2}\n"
                "라이브러리 탭에서 llama.cpp ({0})를 다시 다운로드하세요.",
                backend.label, backend.companion_marker_glob, companion_path))

    # 검증 통과 — 본체 아카이브는 더 필요 없다 (설치 판정·기동 모두 해제본 기준).
    # cudart는 다음 빌드 설치에 다시 쓰이므로 남긴다.
    _remove_quietly(archive_path, action="원본 아카이브 정리")   # loc-ignore — 로그 문구

    # 구버전 정리는 이 빌드가 실제 최고 빌드일 때만 — 호출자가 실수로 구버전
    # 아카이브를 넘겨도 더 새 설치본을 지우지 않는다.
    newest = find_installed(base_dir, system, backend)
    if newest is None or newest.build == build:
        cleanup_old_builds(base_dir, build, backend)
    else:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 설치 빌드({build})보다 "
                       f"높은 빌드({newest.build})가 존재합니다")

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env, backend=backend)


def resolve_server_binary(base_dir: str, system: Optional[str] = None, *,
                          backend: Backend) -> ServerBinary:
    """설치된 최고 빌드의 llama-server를 준비한다. 필요 시 아카이브를 해제한다(멱등).

    Args:
        base_dir: 아카이브가 놓인 폴더 (= Lib/LlamaCpp).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
        backend: 준비할 백엔드(Vulkan/CUDA). 백엔드별 폴더로 공존한다.
    """
    system = system or platform.system()
    _require_supported(backend, system)

    installed = find_installed(base_dir, system, backend)
    if installed is None:
        # ui_text — 기동 결정 사유(backend_select)를 거쳐 웹 화면(컨셉 생성 등)에 번역돼 보인다
        raise FileNotFoundError(ui_text(
            "llama.cpp {0} 프리빌드가 없습니다: {1}\n"
            "라이브러리 탭 → 필수 파일에서 llama.cpp ({0})을 다운로드하거나, "
            "https://github.com/ggml-org/llama.cpp/releases 의 "
            "{2} 형식(b10245는 예시 빌드) 아카이브를 Lib/LlamaCpp/ 에 두세요.",
            backend.label, base_dir, backend.archive_name('b10245', system)))

    bin_dir = os.path.join(base_dir, "bin", backend.bin_dir_name(installed.build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not installed.exe_path:
        # 완전한 해제본이 없으면(부분 해제·cudart 미병합 포함) 아카이브에서 설치한다
        # (수동 배치 지원 폴백 — 정상 경로에서는 다운로드 완료 시 이미 해제되어 오지 않는다).
        _require_archive(installed.archive_path)
        return install_from_archive(base_dir, installed.archive_path, system,
                                    backend=backend,
                                    companion_path=find_companion_archive(base_dir, backend))

    # 해제본이 정본이므로 같은 빌드의 잔존 아카이브(이전 삭제 실패분)도 회수한다
    if installed.archive_path:
        _remove_quietly(installed.archive_path, action="원본 아카이브 정리")   # loc-ignore — 로그 문구

    # 해제 여부와 무관하게 매번 정리 — 이전에 잠김으로 건너뛴 잔재도 여기서 재시도된다.
    # 위에서 완전한 해제본을 확인한 뒤에만 도달하므로, 구버전은 항상 유효한 신버전이
    # 확보된 다음에만 지워진다.
    cleanup_old_builds(base_dir, installed.build, backend)

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env, backend=backend)


def _require_archive(archive: str) -> None:
    """아카이브 경로가 비었거나 파일이 없으면 FileNotFoundError(ui_text — 재다운로드 안내)."""
    if not archive or not os.path.isfile(archive):
        raise FileNotFoundError(ui_text(
            "llama.cpp 프리빌드 아카이브가 없습니다: {0}\n"
            "라이브러리 탭 → 필수 파일에서 다시 다운로드하세요.",
            archive or ui_text("(미발견)")))


def _atomic_extract(bin_dir: str, extract_fn) -> None:
    """extract_fn(tmp_dir)로 임시 폴더에 전부 해제한 뒤에만 bin_dir로 원자적 rename한다.

    해제 도중 죽더라도 tmp 폴더만 지저분해질 뿐 bin_dir은 손대지 않으므로,
    "llama-server 실행 파일 존재 = 완전한 설치"가 항상 보장된다.
    폴더 정리·교체는 방금 푼 exe를 백신이 잠깐 잡아도 되게 fs_retry로 재시도한다(보고서 D3).
    """
    tmp_dir = bin_dir + ".tmp"
    if os.path.isdir(tmp_dir):
        fs_retry.rmtree(tmp_dir)
    if os.path.isdir(bin_dir):
        fs_retry.rmtree(bin_dir)  # 실행 파일 없는 부분 해제 잔재 제거
    extract_fn(tmp_dir)
    fs_retry.rename(tmp_dir, bin_dir)


def _extract_zip(archive: str, dest: str) -> None:
    """윈도우 zip은 루트가 평평하므로 그대로 해제한다."""
    os.makedirs(dest, exist_ok=True)
    with zipfile.ZipFile(archive) as zf:
        zf.extractall(dest)


def _extract_tar_stripped(archive: str, dest: str) -> None:
    """우분투 tar.gz는 최상위 llama-<빌드>/ 폴더를 벗겨내고(dest 바로 아래로) 해제한다.

    tarfile.extract()는 아카이브에 기록된 권한 비트로 자체 os.chmod를 호출하는데,
    보관된 권한이 실행 비트를 담고 있지 않을 수 있어 이후 _make_executable()의
    효과를 예측하기 어렵게 만든다. 파일 내용만 직접 옮겨 쓰고 실행 권한 부여는
    _make_executable()에 전담시킨다.

    실제 우분투 아카이브에는 SONAME 심링크(libllama.so -> libllama.so.0 -> ...)가
    다수 들어있다. 동적 로더가 심링크 이름 자체를 찾으므로 심링크 멤버를 건너뛰면
    .so 로딩이 깨진다 — tf.extractfile()로 링크 대상을 실파일로 물질화해 유지한다.
    """
    os.makedirs(dest, exist_ok=True)
    with tarfile.open(archive, "r:gz") as tf:
        for member in tf.getmembers():
            parts = member.name.split("/", 1)
            if len(parts) < 2 or not parts[1]:
                continue  # 최상위 폴더 엔트리 자체는 건너뛴다
            rel_name = parts[1]
            if ".." in rel_name.split("/"):
                raise RuntimeError(ui_text("아카이브에 비정상 경로가 있습니다: {0}", member.name))
            target = os.path.join(dest, *rel_name.split("/"))
            if member.isdir():
                os.makedirs(target, exist_ok=True)
                continue
            os.makedirs(os.path.dirname(target), exist_ok=True)
            try:
                src = tf.extractfile(member)
            except KeyError as exc:
                raise RuntimeError(ui_text("아카이브 링크를 해석할 수 없습니다: {0}", member.name)) from exc
            if src is None:
                continue  # fifo/디바이스 등 실질 데이터가 없는 멤버는 건너뛴다
            with src, open(target, "wb") as out:
                shutil.copyfileobj(src, out)


def _make_executable(bin_dir: str) -> None:
    """해제된 모든 파일(중첩 폴더 포함)에 실행 권한을 부여한다 (llama-server 및 .so 로더 대비)."""
    exec_bits = stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH
    for root, _dirs, files in os.walk(bin_dir):
        for name in files:
            path = os.path.join(root, name)
            os.chmod(path, os.stat(path).st_mode | exec_bits)
