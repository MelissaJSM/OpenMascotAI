"""OS별 프리빌드 llama.cpp(Vulkan) 아카이브를 해제하고 llama-server 경로를 제공한다.

빌드 버전은 고정 핀이 아니라 Lib/LlamaCpp/ 스캔으로 정한다 — 아카이브
(llama-b<빌드>-bin-win-vulkan-x64.zip / llama-b<빌드>-bin-ubuntu-vulkan-x64.tar.gz)와
해제 폴더(bin/win-vulkan-b<빌드> 등) 중 가장 높은 빌드를 사용한다.
아카이브는 라이브러리 탭 "필수 파일"이 GitHub 최신 릴리즈에서 받아 즉시 해제하며
(해제 성공 시 원본 삭제), 수동으로 받아 Lib/LlamaCpp/에 두면 기동 시 해제된다.
resolve 성공 시마다 구버전 아카이브·해제 폴더를 자동 정리한다.
"""
import gzip
import logging
import os
import platform
import re
import shutil
import stat
import tarfile
import zipfile
import zlib
from dataclasses import dataclass, field
from typing import Dict, Optional

from Core.LlamaCpp import releases

logger = logging.getLogger("system.llamacpp")

# ── 설치 빌드 스캔 (스캔 기반 동적 버전 관리) ─────────────────────────
# 경로 끝 \Z 고정 — $는 문자열 끝 개행 앞에서도 매치되어 "이름\n"류 꼬리 매치를
# 허용해버릴 수 있다. 삭제 대상 판정에 쓰이므로 엄격하게 문자열 끝만 매치한다.
_EXE_NAMES = {"Windows": "llama-server.exe", "Linux": "llama-server"}
_ARCHIVE_RES = {
    "Windows": re.compile(r"^llama-(b\d+)-bin-win-vulkan-x64\.zip\Z"),
    "Linux": re.compile(r"^llama-(b\d+)-bin-ubuntu-vulkan-x64\.tar\.gz\Z"),
}
_BIN_DIR_RES = {
    "Windows": re.compile(r"^win-vulkan-(b\d+)\Z"),
    "Linux": re.compile(r"^ubuntu-vulkan-(b\d+)\Z"),
}


def archive_name(build: str, system: str) -> str:
    """빌드 태그로 OS별 아카이브 파일명을 조립한다."""
    return (f"llama-{build}-bin-win-vulkan-x64.zip" if system == "Windows"
            else f"llama-{build}-bin-ubuntu-vulkan-x64.tar.gz")


def bin_dir_name(build: str, system: str) -> str:
    """빌드 태그로 OS별 해제 폴더명을 조립한다."""
    return f"win-vulkan-{build}" if system == "Windows" else f"ubuntu-vulkan-{build}"


@dataclass(frozen=True)
class InstalledBuild:
    build: str         # 예: "b10245"
    archive_path: str  # 아카이브 절대경로 ("" = 없음)
    exe_path: str      # 스캔 결과 기록용 ("" = 미해제). resolve는 경로를 재조립해 재확인한다.


def find_installed(base_dir: str, system: str) -> Optional[InstalledBuild]:
    """base_dir을 스캔해 설치된(아카이브 또는 완전 해제본) 최고 빌드를 찾는다.

    실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다 — 아카이브가 있으면
    resolve_server_binary()가 처음부터 다시 해제해 복구한다.
    """
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")

    builds: Dict[str, Dict[str, str]] = {}
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = _ARCHIVE_RES[system].match(name)
            if m and os.path.isfile(os.path.join(base_dir, name)):
                builds.setdefault(m.group(1), {})["archive"] = os.path.join(base_dir, name)

    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = _BIN_DIR_RES[system].match(name)
            if not m:
                continue
            exe = os.path.join(bin_root, name, _EXE_NAMES[system])
            if os.path.isfile(exe):
                builds.setdefault(m.group(1), {})["exe"] = exe

    if not builds:
        return None
    best = max(builds, key=lambda b: releases.build_number(b) or 0)
    return InstalledBuild(
        build=best,
        archive_path=builds[best].get("archive", ""),
        exe_path=builds[best].get("exe", ""),
    )


# 정리 대상 매칭 — OS 무관하게 양쪽 패턴 모두, .part/.tmp 잔재 포함
_ANY_ARCHIVE_RE = re.compile(
    r"^llama-(b\d+)-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)(?:\.part)?\Z")
_ANY_BIN_DIR_RE = re.compile(r"^(?:win|ubuntu)-vulkan-(b\d+)(?:\.tmp)?\Z")


def cleanup_old_builds(base_dir: str, keep_build: str) -> None:
    """keep_build 외의 빌드 아카이브(.part 포함)와 해제 폴더를 지운다
    (.tmp 잔재는 빌드와 무관하게 항상 정리).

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
            m = _ANY_ARCHIVE_RE.match(name)
            if m and m.group(1) != keep_build:
                _remove_quietly(os.path.join(base_dir, name))
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = _ANY_BIN_DIR_RE.match(name)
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


def _remove_quietly(path: str, action: str = "구버전 정리") -> None:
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
    exe_path: str   # llama-server 실행 파일 절대경로
    bin_dir: str    # 해제된 바이너리 폴더 (리눅스에서는 작업 디렉터리 겸 LD_LIBRARY_PATH)
    env: Dict[str, str] = field(default_factory=dict)  # 기동 시 추가할 환경변수


def install_from_archive(base_dir: str, archive_path: str,
                         system: Optional[str] = None) -> ServerBinary:
    """아카이브를 해제·검증하고, 성공 시 원본 아카이브 삭제 + 구버전 정리한다.

    다운로드 완료 직후(즉시 설치)와 기동 시 해제 폴백(resolve_server_binary)이
    공유하는 단일 설치 경로. 실패(손상·llama-server 없음) 시 아카이브는 남긴다 —
    "유효한 신버전 확보 후에만 삭제" 불변식.
    archive_path가 최고 빌드가 아니면 설치만 하고 구버전 정리는 생략한다.
    """
    system = system or platform.system()
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")
    _require_archive(archive_path)

    m = _ARCHIVE_RES[system].match(os.path.basename(archive_path))
    if not m:
        raise RuntimeError(
            f"llama.cpp 아카이브 파일명 형식이 아닙니다: {os.path.basename(archive_path)}\n"
            f"(예: {archive_name('b10245', system)} — b10245는 예시 빌드)")
    build = m.group(1)

    bin_dir = os.path.join(base_dir, "bin", bin_dir_name(build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not os.path.isfile(exe):
        try:
            if system == "Windows":
                _atomic_extract(bin_dir, lambda tmp_dir: _extract_zip(archive_path, tmp_dir))
            else:
                def _extract_and_chmod(tmp_dir: str) -> None:
                    _extract_tar_stripped(archive_path, tmp_dir)
                    _make_executable(tmp_dir)
                _atomic_extract(bin_dir, _extract_and_chmod)
        except (zipfile.BadZipFile, tarfile.TarError, EOFError,
                gzip.BadGzipFile, zlib.error) as e:
            # 손상 아카이브 — 재다운로드를 안내한다.
            # (경로탈출 RuntimeError는 이 튜플에 없으므로 그대로 전파된다.)
            raise RuntimeError(
                f"llama.cpp 아카이브({build})가 손상된 것 같습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요. ({e})"
            ) from e

        if not os.path.isfile(exe):
            # 열리긴 했지만 llama-server가 없는 아카이브 — 여기서 멈춰야
            # 아래 삭제·정리가 정상 구버전을 건드리지 않는다.
            raise RuntimeError(
                f"llama.cpp 아카이브({build})에 llama-server가 없습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요.")

    # 검증 통과 — 원본 아카이브는 더 필요 없다 (설치 판정·기동 모두 해제본 기준).
    _remove_quietly(archive_path, action="원본 아카이브 정리")

    # 구버전 정리는 이 빌드가 실제 최고 빌드일 때만 — 호출자가 실수로 구버전
    # 아카이브를 넘겨도 더 새 설치본을 지우지 않는다.
    newest = find_installed(base_dir, system)
    if newest is None or newest.build == build:
        cleanup_old_builds(base_dir, build)
    else:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 설치 빌드({build})보다 "
                       f"높은 빌드({newest.build})가 존재합니다")

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env)


def resolve_server_binary(base_dir: str, system: Optional[str] = None) -> ServerBinary:
    """설치된 최고 빌드의 llama-server를 준비한다. 필요 시 아카이브를 해제한다(멱등).

    Args:
        base_dir: 아카이브가 놓인 폴더 (= Lib/LlamaCpp).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
    """
    system = system or platform.system()
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")

    installed = find_installed(base_dir, system)
    if installed is None:
        raise FileNotFoundError(
            f"llama.cpp 프리빌드가 없습니다: {base_dir}\n"
            f"라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하거나, "
            f"https://github.com/ggml-org/llama.cpp/releases 의 "
            f"{archive_name('b10245', system)} 형식(b10245는 예시 빌드) 아카이브를 "
            f"Lib/LlamaCpp/ 에 두세요."
        )

    bin_dir = os.path.join(base_dir, "bin", bin_dir_name(installed.build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not os.path.isfile(exe):
        # 해제본이 없으면 아카이브에서 설치한다 (수동 배치 지원 폴백 —
        # 정상 경로에서는 다운로드 완료 시 이미 해제되어 여기 오지 않는다).
        _require_archive(installed.archive_path)
        return install_from_archive(base_dir, installed.archive_path, system)

    # 해제본이 정본이므로 같은 빌드의 잔존 아카이브(이전 삭제 실패분)도 회수한다
    if installed.archive_path:
        _remove_quietly(installed.archive_path, action="원본 아카이브 정리")

    # 해제 여부와 무관하게 매번 정리 — 이전에 잠김으로 건너뛴 잔재도 여기서 재시도된다.
    # 위에서 exe 존재를 확인한 뒤에만 도달하므로, 구버전은 항상 유효한 신버전이
    # 확보된 다음에만 지워진다.
    cleanup_old_builds(base_dir, installed.build)

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env)


def _require_archive(archive: str) -> None:
    if not archive or not os.path.isfile(archive):
        raise FileNotFoundError(
            f"llama.cpp 프리빌드 아카이브가 없습니다: {archive or '(미발견)'}\n"
            f"라이브러리 탭 → 필수 파일에서 다시 다운로드하세요."
        )


def _atomic_extract(bin_dir: str, extract_fn) -> None:
    """extract_fn(tmp_dir)로 임시 폴더에 전부 해제한 뒤에만 bin_dir로 원자적 rename한다.

    해제 도중 죽더라도 tmp 폴더만 지저분해질 뿐 bin_dir은 손대지 않으므로,
    "llama-server 실행 파일 존재 = 완전한 설치"가 항상 보장된다.
    """
    tmp_dir = bin_dir + ".tmp"
    if os.path.isdir(tmp_dir):
        shutil.rmtree(tmp_dir)
    if os.path.isdir(bin_dir):
        shutil.rmtree(bin_dir)  # 실행 파일 없는 부분 해제 잔재 제거
    extract_fn(tmp_dir)
    os.rename(tmp_dir, bin_dir)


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
                raise RuntimeError(f"아카이브에 비정상 경로가 있습니다: {member.name}")
            target = os.path.join(dest, *rel_name.split("/"))
            if member.isdir():
                os.makedirs(target, exist_ok=True)
                continue
            os.makedirs(os.path.dirname(target), exist_ok=True)
            try:
                src = tf.extractfile(member)
            except KeyError as exc:
                raise RuntimeError(f"아카이브 링크를 해석할 수 없습니다: {member.name}") from exc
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
