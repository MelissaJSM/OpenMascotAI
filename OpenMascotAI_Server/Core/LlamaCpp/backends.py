# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/backends.py
# 프리빌드 백엔드(Vulkan / CUDA 12.4·13.3)의 파일명·폴더명 규칙을 담은 Backend 값 객체와 팩토리.
# 호출처: binaries.py(스캔·해제·정리)·backend_select.py(결정)·releases.py(url_for)·manager/downloads.py·
# runtime/essential_check.py(LLAMA_PART_RE).
# EN: Value object + factories describing each prebuilt backend (Vulkan, CUDA 12.4/13.3): archive and
#     extracted-folder naming per OS, cleanup regexes and the cudart companion rule. Consumed by binaries,
#     backend_select, releases, the manager's download flow and essential_check.
# ──────────────────────────────────────────────────────────────────────────────
"""llama.cpp 프리빌드 백엔드 정의 — Vulkan / CUDA(12.4·13.3).

릴리즈 자산 파일명·해제 폴더 접두어·동반 아카이브(cudart) 규칙을 한 곳에 둔다.
binaries.py(설치 스캔·해제·정리)·essential_check.py(잔재 탐지)가 이 정의를 쓴다.
releases.py는 자산 접미어 규칙을 따로 둔다(의도적 — 접두어 변경 내성). 파일명
규칙이 바뀌면 두 곳을 함께 고칠 것. Ubuntu에는 CUDA 프리빌드가 없으므로
cuda(...)는 Linux를 지원하지 않는다(supported("Linux") == False).
"""
import re
from dataclasses import dataclass
from typing import Dict, Optional, Pattern

# llama.cpp 릴리즈가 배포하는 Windows CUDA 빌드 버전 (2026-09-07 b10830 기준).
# 순서 = 낮은 버전 → 높은 버전. 설치 탐색은 reversed()로 높은 버전부터 본다.
CUDA_VERSIONS = ("12.4", "13.3")

# 받다 만 llama.cpp 아카이브(.part) 잔재 — 백엔드·OS 무관 (essential_check가 쓴다)
LLAMA_PART_RE = re.compile(
    r"^(?:llama-b\d+-bin-(?:win-vulkan|ubuntu-vulkan|win-cuda-\d+\.\d+)-x64\.(?:zip|tar\.gz)"
    r"|cudart-llama-bin-win-cuda-\d+\.\d+-x64\.zip)\.part\Z")


@dataclass(frozen=True)
class Backend:
    """한 프리빌드 백엔드의 명명 규칙 묶음. 인스턴스는 vulkan()/cuda(version)로만 만들고 VULKAN은 싱글턴이다.
    같은 name("cuda")이라도 cuda_version이 다르면 다른 폴더·다른 아카이브다."""
    name: str                              # "vulkan" | "cuda"
    label: str                             # "Vulkan" | "CUDA 12.4" | "CUDA 13.3"
    cuda_version: str                      # "" | "12.4" | "13.3"
    archive_res: Dict[str, Pattern]        # OS → 아카이브 파일명 정규식 (group 1 = 빌드 태그)
    archive_templates: Dict[str, str]      # OS → 파일명 템플릿 ("{build}" 치환)
    bin_dir_res: Dict[str, Pattern]        # OS → 해제 폴더명 정규식 (group 1 = 빌드 태그)
    dir_prefixes: Dict[str, str]           # OS → 해제 폴더 접두어
    any_archive_re: Pattern                # 이 백엔드의 모든 OS 아카이브(+.part) — 정리용
    any_bin_dir_re: Pattern                # 이 백엔드의 모든 OS 해제 폴더(+.tmp) — 정리용
    companion_re: Optional[Pattern]        # 동반 아카이브(cudart) 파일명 정규식, 없으면 None
    companion_marker_glob: str             # 설치 완료 판정에 추가로 필요한 파일 glob ("" = 없음)

    def supported(self, system: str) -> bool:
        """이 백엔드의 프리빌드가 있는 OS인지(platform.system() 문자열: "Windows"/"Linux")."""
        return system in self.archive_res

    def _require_supported(self, system: str) -> None:
        """지원하지 않는 OS면 ValueError — 아래 이름 조립 메서드의 공통 가드."""
        if not self.supported(system):
            raise ValueError(f"{self.label}은 {system}을 지원하지 않습니다")

    def archive_name(self, build: str, system: str) -> str:
        """빌드 태그(예: "b10245")로 그 OS의 아카이브 파일명을 만든다(안내 문구·다운로드 저장명)."""
        self._require_supported(system)
        return self.archive_templates[system].format(build=build)

    def bin_dir_name(self, build: str, system: str) -> str:
        """빌드 태그로 Lib/LlamaCpp/bin/ 아래 해제 폴더명(예: "win-cuda-13.3-b10245")을 만든다."""
        self._require_supported(system)
        return f"{self.dir_prefixes[system]}-{build}"


def vulkan() -> Backend:
    """Vulkan 백엔드 정의(Windows zip / Ubuntu tar.gz, 동반 아카이브 없음). 보통은 VULKAN 싱글턴을 쓴다."""
    return Backend(
        name="vulkan", label="Vulkan", cuda_version="",
        archive_res={
            "Windows": re.compile(r"^llama-(b\d+)-bin-win-vulkan-x64\.zip\Z"),
            "Linux": re.compile(r"^llama-(b\d+)-bin-ubuntu-vulkan-x64\.tar\.gz\Z"),
        },
        archive_templates={
            "Windows": "llama-{build}-bin-win-vulkan-x64.zip",
            "Linux": "llama-{build}-bin-ubuntu-vulkan-x64.tar.gz",
        },
        bin_dir_res={
            "Windows": re.compile(r"^win-vulkan-(b\d+)\Z"),
            "Linux": re.compile(r"^ubuntu-vulkan-(b\d+)\Z"),
        },
        dir_prefixes={"Windows": "win-vulkan", "Linux": "ubuntu-vulkan"},
        any_archive_re=re.compile(
            r"^llama-(b\d+)-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(r"^(?:win|ubuntu)-vulkan-(b\d+)(?:\.tmp)?\Z"),
        companion_re=None, companion_marker_glob="",
    )


def cuda(version: str) -> Backend:
    """CUDA 백엔드 정의(Windows 전용). 본체 zip 외에 cudart zip을 합쳐야 하며 cudart64_*.dll이 완료 마커다.
    CUDA_VERSIONS에 없는 버전은 ValueError."""
    if version not in CUDA_VERSIONS:
        raise ValueError(f"지원하지 않는 CUDA 버전: {version!r} (허용: {', '.join(CUDA_VERSIONS)})")
    v = re.escape(version)
    return Backend(
        name="cuda", label=f"CUDA {version}", cuda_version=version,
        archive_res={"Windows": re.compile(rf"^llama-(b\d+)-bin-win-cuda-{v}-x64\.zip\Z")},
        archive_templates={"Windows": f"llama-{{build}}-bin-win-cuda-{version}-x64.zip"},
        bin_dir_res={"Windows": re.compile(rf"^win-cuda-{v}-(b\d+)\Z")},
        dir_prefixes={"Windows": f"win-cuda-{version}"},
        any_archive_re=re.compile(rf"^llama-(b\d+)-bin-win-cuda-{v}-x64\.zip(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(rf"^win-cuda-{v}-(b\d+)(?:\.tmp)?\Z"),
        companion_re=re.compile(rf"^cudart-llama-bin-win-cuda-{v}-x64\.zip\Z"),
        companion_marker_glob="cudart64_*.dll",
    )


# Vulkan 싱글턴 — 비교(decision.backend is VULKAN 등)와 기본 인자에 쓴다. CUDA는 버전별이라 싱글턴이 없다.
VULKAN = vulkan()


def from_name(name: str, cuda_version: str = "") -> Backend:
    """설정 문자열 → Backend. "vulkan"은 싱글턴, "cuda"는 버전 필수."""
    if name == "vulkan":
        return VULKAN
    if name == "cuda":
        return cuda(cuda_version)
    raise ValueError(f"알 수 없는 백엔드: {name!r}")


def cuda_backends(system: str = "Windows"):
    """이 OS에서 쓸 수 있는 CUDA 백엔드 — 높은 버전 우선 (설치 탐색·다운로드 판정이 공유)."""
    return tuple(b for b in (cuda(v) for v in reversed(CUDA_VERSIONS)) if b.supported(system))


def newest_cuda() -> Backend:
    """릴리즈가 배포하는 가장 높은 CUDA 버전의 백엔드."""
    return cuda(CUDA_VERSIONS[-1])
