# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/binaries.py
# Lib/LlamaCpp/ 스캔 → 아카이브 해제(원자적) → 구버전 정리 → llama-server 경로(ServerBinary).
# 호출처: backend_select.decide가 resolve_server_binary를 주입받아 기동 경로에서 부르고,
# manager/downloads.py가 다운로드 직후 install_from_archive·표시용 find_installed_exe를 부른다.
# EN: Finds, extracts and cleans up the prebuilt llama.cpp builds under Lib/LlamaCpp/ and returns the
#     llama-server path plus launch env. Extraction is atomic (tmp dir → rename); old builds are removed only
#     after a valid newer one exists. CUDA installs are scanned per major line (12.x / 13.x) regardless of the
#     minor version, and the found minor version names the folder and label. Used by backend_select.decide
#     (launch) and the manager's download flow.
# ──────────────────────────────────────────────────────────────────────────────
"""OS·백엔드별 프리빌드 llama.cpp(Vulkan/CUDA) 아카이브를 해제하고 llama-server 경로를 제공한다.

빌드 버전은 고정 핀이 아니라 Lib/LlamaCpp/ 스캔으로 정한다 — 아카이브
(llama-b<빌드>-bin-win-vulkan-x64.zip / llama-b<빌드>-bin-ubuntu-vulkan-x64.tar.gz /
llama-b<빌드>-bin-win-cuda-<버전>-x64.zip)와 해제 폴더(bin/win-vulkan-b<빌드>,
bin/win-cuda-13.4-b<빌드> 등) 중 가장 높은 빌드를 사용한다. 파일명·폴더명 규칙은
backends.Backend가 소유하고, 이 모듈은 백엔드를 인자로 받아 그 규칙대로 동작한다 —
Vulkan과 CUDA 설치본은 서로 다른 폴더로 공존하며 구버전 정리도 백엔드별로 이뤄진다.
CUDA는 줄(12.x·13.x) 단위로 본다 — win-cuda-13.3-b10903과 win-cuda-13.4-b11312는 같은
줄의 옛·새 설치본이고(빌드 번호 → 소수 버전 순으로 높은 것), 결과의 백엔드·라벨은 찾은
소수 버전("CUDA 13.3")을 쓴다. 새 소수 버전이 유효하게 설치되면 옛 소수 버전 폴더도 구버전으로 정리된다.
CUDA는 본체 zip과 런타임 zip(cudart-llama-bin-win-cuda-<버전>-x64.zip)을 같은 폴더로
합쳐야 완전한 설치이며(cudart64_*.dll 마커), cudart zip은 같은 소수 버전이면 빌드가
올라가도 재사용하므로 남긴다(새 소수 버전 설치 뒤의 낮은 버전 cudart만 정리한다).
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
from typing import Dict, Optional, Tuple

from Core.LlamaCpp import backends, releases
from Core.LlamaCpp.backends import Backend
from Core.runtime import fs_retry
from Core.runtime.ui_text import ui_text

logger = logging.getLogger("system.llamacpp")

# ── 설치 빌드 스캔 (스캔 기반 동적 버전 관리) ─────────────────────────
_EXE_NAMES = {"Windows": "llama-server.exe", "Linux": "llama-server"}


def _require_supported(backend: Backend, system: str) -> None:
    """OS가 Windows/Linux가 아니거나 이 프로그램이 그 OS에서 이 백엔드를 쓰지 않으면(리눅스 CUDA) RuntimeError(ui_text).
    llama.cpp 릴리스에는 우분투 CUDA 빌드도 있다 — 사유는 "없다"가 아니라 "쓰지 않는다"(묶음 S10)."""
    if system not in _EXE_NAMES:
        raise RuntimeError(ui_text("지원하지 않는 OS: {0} (Windows/Linux만 지원합니다)", system))
    if not backend.supported(system):
        raise RuntimeError(ui_text("{0}에서는 {1} 빌드를 쓰지 않습니다", system, backend.label))


def archive_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    """빌드 태그로 OS별 아카이브 파일명을 조립한다 (기본 Vulkan — 안내 문구용)."""
    return backend.archive_name(build, system)


def bin_dir_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    """빌드 태그로 OS별 해제 폴더명을 조립한다 (기본 Vulkan)."""
    return backend.bin_dir_name(build, system)


@dataclass(frozen=True)
class InstalledBuild:
    """스캔이 찾은 최고 빌드 — 아카이브와 완전 해제본 중 있는 쪽의 경로를 담는다(find_installed/find_installed_exe).
    CUDA는 줄 안에서 빌드 번호, 같으면 소수 버전이 가장 높은 것이며 cuda_version이 그 실제 소수 버전이다."""
    build: str         # 예: "b10245"
    archive_path: str  # 아카이브 절대경로 ("" = 없음)
    exe_path: str      # 스캔 결과 기록용 ("" = 미해제 또는 동반 마커(cudart DLL) 없음)
    cuda_version: str = ""   # 찾은 빌드의 CUDA 소수 버전 (예: "13.3") — Vulkan은 ""


def _variant_key(variant: Tuple[str, str]) -> Tuple[int, Tuple[int, ...]]:
    """(빌드 태그, CUDA 소수 버전) 정렬 키 — 빌드 번호가 먼저, 빌드가 같으면 높은 소수 버전."""
    build, version = variant
    return releases.build_number(build) or 0, backends.cuda_version_key(version)


def _scan_bin_dirs(base_dir: str, system: str, backend: Backend) -> Dict[Tuple[str, str], str]:
    """bin/ 아래 이 백엔드(CUDA는 줄 전체)의 완전 해제본(실행 파일 + 동반 마커) — {(빌드, 소수 버전): exe 경로}."""
    found: Dict[Tuple[str, str], str] = {}
    bin_root = os.path.join(base_dir, "bin")
    if not os.path.isdir(bin_root):
        return found
    for name in os.listdir(bin_root):
        variant = backends.match_variant(backend.bin_dir_res[system], name)
        if variant is None:
            continue
        bin_dir = os.path.join(bin_root, name)
        exe = os.path.join(bin_dir, _EXE_NAMES[system])
        if os.path.isfile(exe) and _companion_marker_present(bin_dir, backend):
            found[variant] = exe
    return found


def find_installed(base_dir: str, system: str, backend: Backend) -> Optional[InstalledBuild]:
    """base_dir을 스캔해 해당 백엔드의 설치된(아카이브 또는 완전 해제본) 최고 빌드를 찾는다.

    실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다 — 아카이브가 있으면
    resolve_server_binary()가 처음부터 다시 해제해 복구한다. 동반 마커(cudart DLL)가
    필요한 백엔드는 마커까지 있어야 완전 해제본이다. CUDA는 소수 버전과 무관하게
    같은 줄을 모두 보고(13.3 설치본은 13.4 백엔드로 물어도 찾는다) 찾은 버전을 cuda_version에 싣는다.
    """
    _require_supported(backend, system)

    variants: Dict[Tuple[str, str], Dict[str, str]] = {}
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            variant = backends.match_variant(backend.archive_res[system], name)
            if variant and os.path.isfile(os.path.join(base_dir, name)):
                variants.setdefault(variant, {})["archive"] = os.path.join(base_dir, name)
    for variant, exe in _scan_bin_dirs(base_dir, system, backend).items():
        variants.setdefault(variant, {})["exe"] = exe

    if not variants:
        return None
    best = max(variants, key=_variant_key)
    return InstalledBuild(
        build=best[0],
        archive_path=variants[best].get("archive", ""),
        exe_path=variants[best].get("exe", ""),
        cuda_version=best[1],
    )


def find_installed_exe(base_dir: str, system: str,
                       backend: Backend) -> Optional[InstalledBuild]:
    """완전 해제본(실행 파일 + 동반 마커)이 있는 최고 빌드 — 표시용. 아카이브만 있는 빌드는 무시한다.

    (find_installed는 설치/정리 판정용이라 아카이브만 있는 신버전도 최고 빌드로 본다.
    그래서 새 아카이브를 받아둔 상태에서 그것만 물어보면 멀쩡히 동작하는 구버전
    설치본이 "미설치"로 보인다 — 라이브러리 탭 제목·상태 표시는 이 함수를 쓴다.)
    CUDA는 줄 전체에서 찾고 실제 소수 버전을 cuda_version에 싣는다.
    """
    _require_supported(backend, system)

    builds = _scan_bin_dirs(base_dir, system, backend)
    if not builds:
        return None
    best = max(builds, key=_variant_key)
    return InstalledBuild(build=best[0], archive_path="", exe_path=builds[best], cuda_version=best[1])


def _companion_marker_present(bin_dir: str, backend: Backend) -> bool:
    """동반 아카이브가 필요한 백엔드에서 런타임 DLL(cudart64_*.dll)이 합쳐졌는지 본다."""
    if not backend.companion_marker_glob:
        return True
    return bool(glob.glob(os.path.join(glob.escape(bin_dir), backend.companion_marker_glob)))


def find_companion_archive(base_dir: str, backend: Backend) -> str:
    """동반 아카이브(cudart zip) 경로 — 백엔드의 소수 버전과 같은 것만 고른다(13.4 본체에 13.3 cudart를 섞지 않는다).
    동반 규칙이 없거나, 줄 대표(소수 버전 미정)이거나, 파일이 없으면 ""."""
    if backend.companion_re is None or not backend.cuda_version or not os.path.isdir(base_dir):
        return ""
    for name in sorted(os.listdir(base_dir)):
        path = os.path.join(base_dir, name)
        variant = backends.match_variant(backend.companion_re, name)
        if variant and variant[1] == backend.cuda_version and os.path.isfile(path):
            return path
    return ""


def _older_companion(name: str, backend: Backend) -> bool:
    """name이 같은 줄에서 backend보다 낮은 소수 버전의 cudart zip(받다 만 .part 포함)인지.

    새 소수 버전이 유효하게 설치된 뒤에는 다시 쓰이지 않는다(약 400MB). 같은 버전은 다음 빌드에
    재사용하고, 높은 버전은 받는 중인 다음 설치용일 수 있어 둘 다 남긴다.
    """
    if backend.companion_re is None or not backend.cuda_version:
        return False
    plain = name[:-len(".part")] if name.endswith(".part") else name
    variant = backends.match_variant(backend.companion_re, plain)
    return (variant is not None
            and backends.cuda_version_key(variant[1]) < backends.cuda_version_key(backend.cuda_version))


def cleanup_old_builds(base_dir: str, keep_build: str, backend: Backend) -> None:
    """같은 백엔드(CUDA는 같은 줄)에서 남길 빌드 외의 아카이브(.part 포함)와 해제 폴더를 지운다
    (.tmp 잔재는 빌드와 무관하게 항상 정리).

    남길 것은 keep_build이고, 정확한 CUDA 백엔드면 그 소수 버전의 keep_build만이다 — 같은 줄의
    다른 소수 버전(13.4 설치 뒤의 13.3 폴더)도 구버전으로 지운다. 줄 대표(소수 버전 미정)면
    keep_build의 모든 소수 버전을 남긴다. 다른 백엔드·다른 줄의 설치본은 건드리지 않는다.
    동반 아카이브(cudart)는 같은 소수 버전이면 빌드가 올라가도 재사용하므로 남기고,
    keep보다 낮은 소수 버전 cudart만 지운다(_older_companion).
    삭제 실패(구버전 llama-server가 아직 떠 있는 등)는 항목 단위로 건너뛰고
    경고만 남긴다 — 다음 resolve_server_binary()가 재시도한다.
    단, 다음 다운로드가 이어받을 받다 만 .part는 남긴다 — 남길 빌드보다 새 빌드(정확한 CUDA 백엔드면 목표와 같거나 높은
    소수 버전), 또는 같은 빌드의 더 높은 소수 버전. 기동 때마다 이 정리가 도는데, 받는 도중 끊긴 새 빌드 조각을 지우면 다음
    다운로드가 처음부터 받는다(보고서 D17, S5 후속). 목표보다 낮은 소수 버전 조각은 다운로더가 받지 않으므로(줄의 최고 소수
    버전만 받는다) 새 빌드라도 지운다.
    keep_build가 빌드 태그 형식이 아니면(빈 문자열 등) 전체 삭제 사고를 막기 위해
    아무것도 지우지 않고 반환한다.
    """
    keep_number = releases.build_number(keep_build)
    if keep_number is None:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 빌드 태그 형식이 아님: {keep_build!r}")
        return

    def _stale(variant: Tuple[str, str]) -> bool:
        """남길 (빌드, 소수 버전)이 아니면 True — 소수 버전은 정확한 백엔드일 때만 따진다."""
        build, version = variant
        return build != keep_build or bool(backend.cuda_version and version != backend.cuda_version)

    def _newer_partial(name: str, variant: Tuple[str, str]) -> bool:
        """name이 다음 다운로드가 이어받을 받다 만 .part인가 — 남길 빌드보다 새 빌드(정확한 CUDA 백엔드면 목표와 같거나
        높은 소수 버전), 또는 같은 빌드의 더 높은 소수 버전. Vulkan·줄 대표(소수 버전 미정)는 빌드만 본다."""
        if not name.endswith(".part"):
            return False
        number = releases.build_number(variant[0])
        if number is None or number < keep_number:
            return False
        version, target = variant[1], backend.cuda_version
        if not (version and target):
            return number > keep_number
        key, target_key = backends.cuda_version_key(version), backends.cuda_version_key(target)
        return key > target_key or (number > keep_number and key == target_key)

    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            variant = backends.match_variant(backend.any_archive_re, name)
            stale = variant is not None and _stale(variant) and not _newer_partial(name, variant)
            if stale or _older_companion(name, backend):
                _remove_quietly(os.path.join(base_dir, name))
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            variant = backends.match_variant(backend.any_bin_dir_re, name)
            if variant is not None and (name.endswith(".tmp") or _stale(variant)):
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


class CorruptArchiveError(RuntimeError):
    """풀다가 손상이 드러난 아카이브(점검 2026-11-17 S-4) — install_from_archive가 그 파일을 지운 뒤 던진다.
    메시지는 예전과 같은 ui_text 안내, path는 손상된 파일(본체 또는 cudart)."""

    def __init__(self, message, path: str):
        """message는 화면·로그에 보일 안내(ui_text), path는 손상된 아카이브 경로."""
        super().__init__(message)
        self.path = path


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
    공유하는 단일 설치 경로. 실패(llama-server 없음·런타임 DLL 없음·잠김) 시
    아카이브는 남긴다 — "유효한 신버전 확보 후에만 삭제" 불변식. 단, 풀다가 손상이 드러난
    아카이브(본체든 cudart든 그 파일 하나)는 지우고 CorruptArchiveError를 던진다 — 남겨 두면 크기가 같고
    목록은 열려서 다시 받기가 그 파일을 그대로 다시 쓰고, 기동도 매번 같은 손상에서 멈춘다(점검 2026-11-17 S-4).
    옛 설치본은 이때도 건드리지 않는다.
    archive_path가 최고 빌드가 아니면 설치만 하고 구버전 정리는 생략한다.
    companion_path는 CUDA 런타임 아카이브(cudart zip)로, 본체와 같은 폴더에 합쳐
    해제하며 다음 빌드에도 재사용하므로 삭제하지 않는다. 이미 완전한 해제본이 있으면
    해제를 건너뛰므로 companion_path 없이 다시 불러도 성공한다(멱등).
    CUDA는 backend가 줄 대표여도 되고, 해제 폴더·라벨·결과 백엔드는 파일명의 소수 버전을 따른다
    (llama-b11312-bin-win-cuda-13.4-x64.zip → bin/win-cuda-13.4-b11312, "CUDA 13.4").
    """
    system = system or platform.system()
    _require_supported(backend, system)
    _require_archive(archive_path)

    variant = backends.match_variant(backend.archive_res[system], os.path.basename(archive_path))
    if variant is None:
        raise RuntimeError(ui_text(
            "llama.cpp 아카이브 파일명 형식이 아닙니다: {0}\n"
            "(예: {1} — b10245는 예시 빌드)",
            os.path.basename(archive_path), backend.archive_name('b10245', system)))
    build, version = variant
    backend = backend.with_version(version)

    bin_dir = os.path.join(base_dir, "bin", backend.bin_dir_name(build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not (os.path.isfile(exe) and _companion_marker_present(bin_dir, backend)):
        # 실제로 해제해야 할 때만 동반 아카이브를 요구한다 — 이미 완전한 설치본이면
        # cudart 없이 다시 불려도 아래 정리 경로로 그대로 통과해야 한다(멱등).
        if backend.companion_re is not None and not companion_path:
            raise FileNotFoundError(ui_text(
                "{0} 런타임 아카이브(cudart)가 없습니다 — "
                "다운로드 탭 → 필수 파일에서 llama.cpp ({0})를 다시 받으세요.", backend.label))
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
            # 손상 아카이브 — 손상된 그 파일만 지우고 재다운로드를 안내한다(멀쩡한 쪽과 옛 설치본은 남긴다).
            # 남겨 두면 다시 받기가 크기만 보고 같은 파일을 다시 써서 같은 실패가 되풀이된다(점검 S-4).
            # (경로탈출 RuntimeError는 이 튜플에 없으므로 그대로 전파된다.)
            _remove_quietly(failing["path"], action="손상 아카이브 정리")   # loc-ignore — 로그 문구
            if failing["path"] == companion_path:
                raise CorruptArchiveError(ui_text(
                    "{0} 런타임 아카이브(cudart)가 손상된 것 같습니다: {1}\n"
                    "이 파일을 지우고 다운로드 탭에서 llama.cpp ({0})를 다시 받으세요. ({2})",
                    backend.label, companion_path, e), companion_path
                ) from e
            raise CorruptArchiveError(ui_text(
                "llama.cpp 아카이브({0}, {1})가 손상된 것 같습니다: {2}\n"
                "다운로드 탭 → 필수 파일에서 다시 받으세요. ({3})",
                build, backend.label, archive_path, e), archive_path
            ) from e

        if not os.path.isfile(exe):
            # 열리긴 했지만 llama-server가 없는 아카이브 — 여기서 멈춰야
            # 아래 삭제·정리가 정상 구버전을 건드리지 않는다.
            raise RuntimeError(ui_text(
                "llama.cpp 아카이브({0})에 llama-server가 없습니다: {1}\n"
                "다운로드 탭 → 필수 파일에서 다시 받으세요.", build, archive_path))
        if not _companion_marker_present(bin_dir, backend):
            raise RuntimeError(ui_text(
                "{0} 런타임 DLL({1})이 없습니다: {2}\n"
                "다운로드 탭에서 llama.cpp ({0})를 다시 받으세요.",
                backend.label, backend.companion_marker_glob, companion_path))

    # 검증 통과 — 본체 아카이브는 더 필요 없다 (설치 판정·기동 모두 해제본 기준).
    # cudart는 다음 빌드 설치에 다시 쓰이므로 남긴다.
    _remove_quietly(archive_path, action="원본 아카이브 정리")   # loc-ignore — 로그 문구

    # 구버전 정리는 이 빌드가 실제 최고 빌드일 때만 — 호출자가 실수로 구버전
    # 아카이브를 넘겨도 더 새 설치본을 지우지 않는다(CUDA는 같은 줄의 높은 소수 버전 포함).
    newest = find_installed(base_dir, system, backend)
    if newest is None or (newest.build, newest.cuda_version) == (build, version):
        cleanup_old_builds(base_dir, build, backend)
    else:
        newer = backend.with_version(newest.cuda_version)
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 설치 빌드({backend.label} {build})보다 "
                       f"높은 빌드({newer.label} {newest.build})가 존재합니다")

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env, backend=backend)


def resolve_server_binary(base_dir: str, system: Optional[str] = None, *,
                          backend: Backend) -> ServerBinary:
    """설치된 최고 빌드의 llama-server를 준비한다. 필요 시 아카이브를 해제한다(멱등).

    Args:
        base_dir: 아카이브가 놓인 폴더 (= Lib/LlamaCpp).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
        backend: 준비할 백엔드(Vulkan/CUDA). 백엔드별 폴더로 공존한다. CUDA는 줄 대표(cuda("13"))로
            주면 소수 버전과 무관하게 그 줄의 최고 빌드를 쓰고, 결과의 backend는 찾은 소수 버전이다.
    """
    system = system or platform.system()
    _require_supported(backend, system)

    state = effective_installed(base_dir, system, backend)
    if state.pending is not None and state.installed is not None:
        # 새 소수 버전 본체가 cudart를 기다리는 중 — 같은 줄의 완전한 설치본으로 기동하고 아무것도 지우지 않는다
        # (받아 둔 본체는 다시 받기로 cudart까지 갖춰지면 설치되고, 옛 설치본은 그때 정리된다).
        current = backend.with_version(state.installed.cuda_version)
        logger.warning(f"[llama.cpp] {state.pending_note} · 설치된 {current.label} "
                       f"{state.installed.build}로 기동합니다")
        return _server_binary(os.path.dirname(state.installed.exe_path), system, current)

    installed = state.installed or state.pending      # pending뿐이면 아래 해제가 cudart 누락을 알린다
    if installed is None:
        # ui_text — 기동 결정 사유(backend_select)를 거쳐 웹 화면(컨셉 생성 등)에 번역돼 보인다
        raise FileNotFoundError(ui_text(
            "llama.cpp {0} 프리빌드가 없습니다: {1}\n"
            "다운로드 탭 → 필수 파일에서 llama.cpp ({0})을 받거나, "
            "https://github.com/ggml-org/llama.cpp/releases 의 "
            "{2} 형식(b10245는 예시 빌드) 아카이브를 Lib/LlamaCpp/ 에 두세요.",
            backend.label, base_dir, backend.archive_name('b10245', system)))
    found = backend.with_version(installed.cuda_version)     # 찾은 소수 버전의 정확한 백엔드 (Vulkan은 그대로)

    if not installed.exe_path:
        # 완전한 해제본이 없으면(부분 해제·cudart 미병합 포함) 아카이브에서 설치한다
        # (수동 배치 지원 폴백 — 정상 경로에서는 다운로드 완료 시 이미 해제되어 오지 않는다).
        _require_archive(installed.archive_path)
        return install_from_archive(base_dir, installed.archive_path, system,
                                    backend=found, companion_path=find_companion_archive(base_dir, found))

    # 해제본이 정본이므로 같은 빌드의 잔존 아카이브(이전 삭제 실패분)도 회수한다
    if installed.archive_path:
        _remove_quietly(installed.archive_path, action="원본 아카이브 정리")   # loc-ignore — 로그 문구

    # 해제 여부와 무관하게 매번 정리 — 이전에 잠김으로 건너뛴 잔재도 여기서 재시도된다.
    # 위에서 완전한 해제본을 확인한 뒤에만 도달하므로, 구버전은 항상 유효한 신버전이
    # 확보된 다음에만 지워진다.
    cleanup_old_builds(base_dir, installed.build, found)
    return _server_binary(os.path.dirname(installed.exe_path), system, found)


@dataclass(frozen=True)
class EffectiveInstall:
    """effective_installed 결과 — 기동(resolve_server_binary)이 실제로 쓸 빌드와, cudart를 기다리며 보류된 더 새 본체."""
    installed: Optional[InstalledBuild]   # 기동에 쓸 빌드(완전 해제본, 또는 cudart까지 있어 풀 수 있는 아카이브) — 없으면 None
    pending: Optional[InstalledBuild]     # 같은 소수 버전 cudart가 없어 보류된 더 새 본체(아카이브) — 없으면 None
    pending_label: str = ""               # 보류 본체의 백엔드 라벨("CUDA 13.4")

    @property
    def pending_note(self) -> str:
        """보류 본체 안내 — 기동 로그·업데이트 확인·필수 파일 점검이 같은 문구를 쓴다(로그 전용). 보류가 없으면 ""."""
        if self.pending is None:
            return ""
        return (f"{self.pending.build}({self.pending_label}) 본체만 받음, cudart 대기 — "   # loc-ignore — 로그 문구
                f"다운로드 탭에서 다시 받으세요")


def effective_installed(base_dir: str, system: str, backend: Backend) -> EffectiveInstall:
    """기동(resolve_server_binary)이 쓸 빌드를 해제·정리 없이 판정한다 — 기동·업데이트 확인·필수 파일 점검이 함께 쓴다.

    최고 빌드(find_installed)가 아카이브뿐이고 그 소수 버전의 동반 아카이브(cudart)가 없으면 — 새 소수 버전 본체만
    받고 cudart 단계에서 취소·패널 종료한 상태 — 그 본체를 pending으로 돌리고, 같은 줄의 완전한 설치본
    (find_installed_exe, 예: 13.3)을 installed로 둔다. 기댈 설치본이 없으면 installed는 None이다(기동도 cudart
    누락으로 미설치 처리한다). 그 밖에는 installed가 find_installed 결과 그대로다(아카이브만 있어도 기동 때 풀린다).
    """
    newest = find_installed(base_dir, system, backend)
    if newest is None or newest.exe_path:
        return EffectiveInstall(newest, None)
    exact = backend.with_version(newest.cuda_version)
    if exact.companion_re is None or find_companion_archive(base_dir, exact):
        return EffectiveInstall(newest, None)
    return EffectiveInstall(find_installed_exe(base_dir, system, backend), newest, exact.label)


def _server_binary(bin_dir: str, system: str, backend: Backend) -> ServerBinary:
    """해제 폴더의 llama-server로 ServerBinary를 만든다 — 리눅스는 그 폴더를 LD_LIBRARY_PATH로 준다."""
    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=os.path.join(bin_dir, _EXE_NAMES[system]), bin_dir=bin_dir,
                        env=env, backend=backend)


def _require_archive(archive: str) -> None:
    """아카이브 경로가 비었거나 파일이 없으면 FileNotFoundError(ui_text — 재다운로드 안내)."""
    if not archive or not os.path.isfile(archive):
        raise FileNotFoundError(ui_text(
            "llama.cpp 프리빌드 아카이브가 없습니다: {0}\n"
            "다운로드 탭 → 필수 파일에서 다시 받으세요.",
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
