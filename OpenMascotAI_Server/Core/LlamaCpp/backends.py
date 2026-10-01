# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/backends.py
# 프리빌드 백엔드(Vulkan / CUDA 12·13 줄)의 파일명·폴더명 규칙을 담은 Backend 값 객체와 팩토리.
# CUDA는 줄(major)로 다룬다 — 업스트림이 소수 버전을 올려도(13.3 → 13.4) 설치본 탐색·정리는 줄 전체를 보고,
# 파일·폴더 이름과 라벨만 실제 소수 버전("CUDA 13.4")을 쓴다.
# 호출처: binaries.py(스캔·해제·정리)·backend_select.py(결정)·releases.py(url_for)·manager/downloads.py·
# manager/startup_checks.py·runtime/essential_check.py(LLAMA_PART_RE·잔재 판정).
# EN: Value object + factories describing each prebuilt backend (Vulkan, CUDA lines 12/13): archive and
#     extracted-folder naming per OS, cleanup regexes and the cudart companion rule. CUDA is handled per major
#     line: scanning/cleanup regexes match any minor version of the line and report it (match_variant), while
#     names and labels use the exact minor version. Consumed by binaries, backend_select, releases, the
#     manager's download flow, startup checks and essential_check.
# ──────────────────────────────────────────────────────────────────────────────
"""llama.cpp 프리빌드 백엔드 정의 — Vulkan / CUDA(12·13 줄).

릴리즈 자산 파일명·해제 폴더 접두어·동반 아카이브(cudart) 규칙을 한 곳에 둔다.
binaries.py(설치 스캔·해제·정리)·essential_check.py(잔재 탐지)가 이 정의를 쓴다.
releases.py는 자산 접미어 규칙을 따로 둔다(의도적 — 접두어 변경 내성). 파일명
규칙이 바뀌면 두 곳을 함께 고칠 것. Ubuntu용 CUDA 프리빌드는 지원 범위 밖이라
cuda(...)는 Linux를 지원하지 않는다(supported("Linux") == False).

CUDA 백엔드는 두 가지로 만든다. cuda("13.4")는 정확한 소수 버전(파일·폴더 이름, 라벨
"CUDA 13.4"), cuda("13")은 줄 대표(소수 버전 미정, 라벨 "CUDA 13.x")다. 둘 다 탐색·정리
정규식은 줄 전체(win-cuda-13.<n>-…)를 잡고, 그 소수 버전을 그룹 "ver"로, 빌드 태그를
그룹 "build"로 돌려준다(match_variant). 해제 폴더명은 정확한 버전으로만 만든다.
"""
import re
from dataclasses import dataclass
from typing import Dict, Optional, Pattern, Tuple

# llama.cpp 릴리즈가 배포하는 Windows CUDA 빌드의 줄(major). 순서 = 낮은 줄 → 높은 줄.
# 줄 안의 소수 버전은 고정하지 않는다 — 실측(GitHub API, 2026-10-01): 13 줄은 b10976까지 13.3,
# b10977(2026-09-15)부터 13.4이고 12 줄은 12.4다. 다운로드는 릴리스 자산에서 줄의 가장 높은 소수
# 버전을 고르고(releases.LatestRelease.cuda_version_for), 설치 탐색은 reversed()로 높은 줄부터 본다.
CUDA_LINES = ("12", "13")

# CUDA 버전 문자열 — "13.4"(정확한 소수 버전) 또는 "13"(줄)
_CUDA_VERSION_RE = re.compile(r"^(\d+)(?:\.(\d+))?\Z")

# 받다 만 llama.cpp 아카이브(.part) 잔재 — 백엔드·OS 무관 (essential_check가 쓴다)
LLAMA_PART_RE = re.compile(
    r"^(?:llama-b\d+-bin-(?:win-vulkan|ubuntu-vulkan|win-cuda-\d+\.\d+)-x64\.(?:zip|tar\.gz)"
    r"|cudart-llama-bin-win-cuda-\d+\.\d+-x64\.zip)\.part\Z")


def _parse_cuda(version: str) -> Tuple[str, str]:
    """CUDA 버전·줄 문자열 → (줄, 정확한 소수 버전 — 줄만 주면 ""). 형식이 다르거나 모르는 줄이면 ValueError."""
    m = _CUDA_VERSION_RE.match(str(version or "").strip())
    if not m or m.group(1) not in CUDA_LINES:
        raise ValueError(f"지원하지 않는 CUDA 버전: {version!r} (줄: {', '.join(CUDA_LINES)})")
    line = m.group(1)
    return line, (f"{line}.{m.group(2)}" if m.group(2) is not None else "")


def cuda_line_of(version: str) -> str:
    """CUDA 소수 버전("13.4"·"13.3") 또는 줄("13") → 줄("13"). 저장값이 소수 버전이어도 같은 줄로 읽는다."""
    return _parse_cuda(version)[0]


def cuda_line_text(version: str) -> str:
    """줄 표시 — "13"·"13.3" → "13.x". 소수 버전이 아직 정해지지 않은 자리(줄 대표 라벨·라이브러리 탭 제목)에 쓴다."""
    return f"{cuda_line_of(version)}.x"


def cuda_version_key(version: str) -> Tuple[int, ...]:
    """소수 버전 비교 키 — "13.10" > "13.4"처럼 숫자로 비교한다. 빈 문자열(Vulkan·줄 대표)은 ()."""
    return tuple(int(part) for part in version.split(".")) if version else ()


def match_variant(pattern: Pattern, name: str) -> Optional[Tuple[str, str]]:
    """이름이 pattern에 맞으면 (빌드 태그, CUDA 소수 버전)을, 아니면 None을 돌려준다.

    그룹이 없는 쪽은 "" — Vulkan 이름에는 버전이, cudart 이름에는 빌드 태그가 없다.
    """
    m = pattern.match(name)
    if m is None:
        return None
    groups = m.groupdict()
    return groups.get("build") or "", groups.get("ver") or ""


@dataclass(frozen=True)
class Backend:
    """한 프리빌드 백엔드의 명명 규칙 묶음. 인스턴스는 vulkan()/cuda(version)로만 만들고 VULKAN은 싱글턴이다.
    CUDA는 cuda_line이 같으면 탐색·정리 정규식이 같다(소수 버전 무관) — cuda_version이 다르면 다른 폴더·다른
    아카이브이고, cuda_version이 빈 줄 대표는 탐색에만 쓴다(이름 조립은 with_version으로 정확한 버전을 얻어서)."""
    name: str                              # "vulkan" | "cuda"
    label: str                             # "Vulkan" | "CUDA 13.4"(정확한 버전) | "CUDA 13.x"(줄 대표)
    cuda_version: str                      # "" (Vulkan·줄 대표) | "12.4" | "13.4" …
    cuda_line: str                         # "" (Vulkan) | "12" | "13"
    archive_res: Dict[str, Pattern]        # OS → 아카이브 파일명 정규식 (그룹 build, CUDA는 줄 전체 + 그룹 ver)
    archive_templates: Dict[str, str]      # OS → 파일명 템플릿 ("{build}" 치환, 줄 대표는 "13.x" 예시 — 안내 문구용)
    bin_dir_res: Dict[str, Pattern]        # OS → 해제 폴더명 정규식 (그룹 build, CUDA는 줄 전체 + 그룹 ver)
    dir_prefixes: Dict[str, str]           # OS → 해제 폴더 접두어 (줄 대표는 비어 있다 — 폴더명을 만들 수 없다)
    any_archive_re: Pattern                # 이 백엔드(CUDA는 줄)의 모든 OS 아카이브(+.part) — 정리용
    any_bin_dir_re: Pattern                # 이 백엔드(CUDA는 줄)의 모든 OS 해제 폴더(+.tmp) — 정리용
    companion_re: Optional[Pattern]        # 동반 아카이브(cudart) 파일명 정규식(줄 전체, 그룹 ver), 없으면 None
    companion_marker_glob: str             # 설치 완료 판정에 추가로 필요한 파일 glob ("" = 없음)

    def supported(self, system: str) -> bool:
        """이 프로그램이 그 OS에서 이 백엔드를 받아 쓰는지(platform.system() 문자열: "Windows"/"Linux") — 프리빌드가 있는지가
        아니다. llama.cpp 릴리스에는 우분투 CUDA 빌드도 있지만 이 프로그램은 받지 않으므로 CUDA는 Linux에서 False다."""
        return system in self.archive_res

    def _require_supported(self, system: str) -> None:
        """지원하지 않는 OS면 ValueError — 아래 이름 조립 메서드의 공통 가드."""
        if not self.supported(system):
            raise ValueError(f"{self.label}은 {system}을 지원하지 않습니다")

    def archive_name(self, build: str, system: str) -> str:
        """빌드 태그(예: "b10245")로 그 OS의 아카이브 파일명을 만든다(안내 문구·다운로드 저장명).
        줄 대표는 "…-cuda-13.x-x64.zip" 꼴의 예시 이름이다 — 안내 문구에만 쓴다."""
        self._require_supported(system)
        return self.archive_templates[system].format(build=build)

    def bin_dir_name(self, build: str, system: str) -> str:
        """빌드 태그로 Lib/LlamaCpp/bin/ 아래 해제 폴더명(예: "win-cuda-13.4-b10245")을 만든다.
        줄 대표는 소수 버전이 없어 ValueError — 정확한 버전(with_version)으로만 폴더를 만든다."""
        self._require_supported(system)
        if system not in self.dir_prefixes:
            raise ValueError(f"{self.label}은 소수 버전이 정해지지 않아 해제 폴더명을 만들 수 없습니다")
        return f"{self.dir_prefixes[system]}-{build}"

    def with_version(self, version: str) -> "Backend":
        """탐색이 찾은 소수 버전(InstalledBuild.cuda_version 등)의 정확한 백엔드를 돌려준다.

        Vulkan은 버전 없이 자기 자신이다. CUDA는 같은 줄의 소수 버전("13.4")만 받는다 —
        다른 줄·줄 문자열·빈 값은 ValueError(줄을 넘어가는 설치·정리를 막는다).
        """
        if self.name != "cuda":
            if version:
                raise ValueError(f"{self.label}에는 CUDA 버전이 없습니다: {version!r}")
            return self
        line, exact = _parse_cuda(version)
        if not exact or line != self.cuda_line:
            raise ValueError(f"{self.label}과 다른 CUDA 버전입니다: {version!r}")
        return self if exact == self.cuda_version else cuda(exact)


def vulkan() -> Backend:
    """Vulkan 백엔드 정의(Windows zip / Ubuntu tar.gz, 동반 아카이브 없음). 보통은 VULKAN 싱글턴을 쓴다."""
    return Backend(
        name="vulkan", label="Vulkan", cuda_version="", cuda_line="",
        archive_res={
            "Windows": re.compile(r"^llama-(?P<build>b\d+)-bin-win-vulkan-x64\.zip\Z"),
            "Linux": re.compile(r"^llama-(?P<build>b\d+)-bin-ubuntu-vulkan-x64\.tar\.gz\Z"),
        },
        archive_templates={
            "Windows": "llama-{build}-bin-win-vulkan-x64.zip",
            "Linux": "llama-{build}-bin-ubuntu-vulkan-x64.tar.gz",
        },
        bin_dir_res={
            "Windows": re.compile(r"^win-vulkan-(?P<build>b\d+)\Z"),
            "Linux": re.compile(r"^ubuntu-vulkan-(?P<build>b\d+)\Z"),
        },
        dir_prefixes={"Windows": "win-vulkan", "Linux": "ubuntu-vulkan"},
        any_archive_re=re.compile(
            r"^llama-(?P<build>b\d+)-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(r"^(?:win|ubuntu)-vulkan-(?P<build>b\d+)(?:\.tmp)?\Z"),
        companion_re=None, companion_marker_glob="",
    )


def cuda(version: str) -> Backend:
    """CUDA 백엔드 정의(Windows 전용). 본체 zip 외에 cudart zip을 합쳐야 하며 cudart64_*.dll이 완료 마커다.

    version이 소수 버전("13.4")이면 그 버전의 정확한 백엔드, 줄("13")이면 줄 대표(cuda_version "",
    라벨 "CUDA 13.x")다. 탐색·정리 정규식은 어느 쪽이든 줄 전체를 잡는다. 모르는 줄·형식은 ValueError.
    """
    line, exact = _parse_cuda(version)
    ver = re.escape(line) + r"\.\d+"                       # 줄 안의 모든 소수 버전 (13.3·13.4·13.10 …)
    shown = exact or cuda_line_text(line)                  # 이름·라벨에 쓰는 버전 (줄 대표는 "13.x")
    return Backend(
        name="cuda", label=f"CUDA {shown}", cuda_version=exact, cuda_line=line,
        archive_res={"Windows": re.compile(rf"^llama-(?P<build>b\d+)-bin-win-cuda-(?P<ver>{ver})-x64\.zip\Z")},
        archive_templates={"Windows": f"llama-{{build}}-bin-win-cuda-{shown}-x64.zip"},
        bin_dir_res={"Windows": re.compile(rf"^win-cuda-(?P<ver>{ver})-(?P<build>b\d+)\Z")},
        dir_prefixes={"Windows": f"win-cuda-{exact}"} if exact else {},
        any_archive_re=re.compile(
            rf"^llama-(?P<build>b\d+)-bin-win-cuda-(?P<ver>{ver})-x64\.zip(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(rf"^win-cuda-(?P<ver>{ver})-(?P<build>b\d+)(?:\.tmp)?\Z"),
        companion_re=re.compile(rf"^cudart-llama-bin-win-cuda-(?P<ver>{ver})-x64\.zip\Z"),
        companion_marker_glob="cudart64_*.dll",
    )


# Vulkan 싱글턴 — 비교(decision.backend is VULKAN 등)와 기본 인자에 쓴다. CUDA는 버전별이라 싱글턴이 없다.
VULKAN = vulkan()


def from_name(name: str, cuda_version: str = "") -> Backend:
    """설정 문자열 → Backend. "vulkan"은 싱글턴, "cuda"는 소수 버전 또는 줄이 필수."""
    if name == "vulkan":
        return VULKAN
    if name == "cuda":
        return cuda(cuda_version)
    raise ValueError(f"알 수 없는 백엔드: {name!r}")


def cuda_backends(system: str = "Windows"):
    """이 OS에서 쓸 수 있는 CUDA 줄 대표 — 높은 줄 우선 (설치 탐색·기동 결정·표시가 공유).
    소수 버전은 정하지 않는다 — 탐색 결과(InstalledBuild.cuda_version)나 릴리스 자산이 정한다."""
    return tuple(b for b in (cuda(line) for line in reversed(CUDA_LINES)) if b.supported(system))


def newest_cuda() -> Backend:
    """가장 높은 CUDA 줄의 대표(라벨 "CUDA 13.x") — 설치본이 없을 때 결정·안내에 쓴다."""
    return cuda(CUDA_LINES[-1])
