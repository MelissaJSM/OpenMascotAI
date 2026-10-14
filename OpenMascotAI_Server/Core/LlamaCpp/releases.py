# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/releases.py
# GitHub 릴리즈 목록에서 최신 나이틀리(bNNNNN) 빌드와 OS·백엔드별 아카이브 URL을 고른다.
# 호출처: manager/startup_checks.py(기동 시 최신 빌드 확인 스레드)·manager/downloads.py(필수 파일 다운로드).
# binaries.build_number는 여기 것을 스캔 정렬에 쓴다.
# EN: Looks up the newest llama.cpp nightly build on GitHub and its Vulkan/CUDA/cudart asset URLs, matching
#     assets by suffix so upstream prefix changes are harmless. CUDA minor versions are not pinned:
#     cuda_version_for() picks the highest minor of a major line (12.x / 13.x) that ships both the body and cudart.
#     Called from the manager's startup check and download flow; build_number() is also used by binaries.py.
# ──────────────────────────────────────────────────────────────────────────────
"""GitHub llama.cpp 최신 빌드 조회 — tag_name(빌드)과 Vulkan·CUDA 아카이브 자산 URL.

2026-08-25부터 업스트림이 시맨틱 버전 정식판(v0.3.0)을 내면서 나이틀리
bNNNNN 릴리즈가 전부 prerelease로 바뀌었다. GitHub의 /releases/latest는
prerelease를 건너뛰므로 이제 바이너리가 없는 정식판(자산은 nightly-tag.txt
하나뿐)을 돌려준다 — 그래서 목록 API를 받아 bNNNNN 태그 중 번호가 가장 큰
릴리즈를 직접 고른다. prerelease 여부는 보지 않는다(나이틀리가 정상 대상).

파일명을 직접 조립하지 않고 자산 목록에서 뒷부분 패턴으로 매칭한다
(llama.cpp가 파일명 접두어를 바꿔도 안전). 네트워크·파싱 실패는 예외로
올린다 — 호출자(기동 확인 스레드·다운로드 클릭)는 둘 다 실패 허용이다.
HTTP는 표준 라이브러리 urllib을 쓴다 — 4xx/5xx가 자동으로 예외가 되고,
단건 GET이라 requests 세션이 불필요하다(코드베이스 다른 곳은 requests 사용).

CUDA는 소수 버전을 고정하지 않는다 — 업스트림이 13.3을 13.4로 바꾸자(b10977, 2026-09-15)
13.3 고정 코드는 자산을 못 찾았다. cuda_version_for(줄)가 이번 릴리즈 자산에서 그 줄의
가장 높은 소수 버전(본체·cudart가 모두 있는 것)을 고른다. Windows x64만 본다(arm64·우분투 제외).
"""
import json
import re
import urllib.request
from dataclasses import dataclass, field
from typing import Dict, Optional, Tuple

from Core.LlamaCpp import backends
from Core.runtime.ui_text import ui_text

# 나이틀리는 하루 10건 안팎 — 30건이면 자산 업로드 지연을 감안해도 충분하다.
RELEASES_API_URL = (
    "https://api.github.com/repos/ggml-org/llama.cpp/releases?per_page=30")

# backends.py의 아카이브 명명 규칙과 같은 접미어 — 함께 갱신할 것
_WIN_ASSET_RE = re.compile(r"bin-win-vulkan-x64\.zip$")
_LINUX_ASSET_RE = re.compile(r"bin-ubuntu-vulkan-x64\.tar\.gz$")
_WIN_CUDA_ASSET_RE = re.compile(r"bin-win-cuda-(\d+\.\d+)-x64\.zip$")
_CUDART_ASSET_RE = re.compile(r"^cudart-llama-bin-win-cuda-(\d+\.\d+)-x64\.zip$")
_BUILD_RE = re.compile(r"^b(\d+)$")


@dataclass(frozen=True)
class LatestRelease:
    """fetch_latest_release 결과 — 빌드 태그와 자산 URL. 없는 자산은 빈 문자열/빈 dict이며 url_for가 예외로 바꾼다."""
    build: str      # 릴리즈 태그 (예: "b10245")
    win_url: str    # Windows Vulkan zip 다운로드 URL
    linux_url: str  # Ubuntu Vulkan tar.gz 다운로드 URL
    cuda_urls: Dict[str, str] = field(default_factory=dict)    # {"12.4": url, "13.4": url} Windows x64 CUDA 본체
    cudart_urls: Dict[str, str] = field(default_factory=dict)  # {"12.4": url, "13.4": url} CUDA 런타임 DLL

    def url_for(self, system: str, backend: Optional[backends.Backend] = None) -> str:
        """OS·백엔드별 본체 아카이브 URL. backend 미지정은 Vulkan(기존 호출 호환).
        CUDA 줄 대표(cuda("13"))면 cuda_version_for로 그 줄의 가장 높은 소수 버전을 쓴다."""
        backend = backend or backends.VULKAN
        if backend.name == "cuda":
            if system != "Windows":
                raise RuntimeError(ui_text("{0}에서는 CUDA 빌드를 받지 않습니다 (Windows 전용)", system))
            version = backend.cuda_version or self.cuda_version_for(backend.cuda_line)
            url = self.cuda_urls.get(version, "")
            if not url:
                raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다", self.build, backend.label))
            return url
        if system == "Windows":
            url = self.win_url
        elif system == "Linux":
            url = self.linux_url
        else:
            raise RuntimeError(ui_text("지원하지 않는 OS: {0} (Windows/Linux만 지원합니다)", system))
        if not url:
            raise RuntimeError(ui_text("이번 릴리즈({0})에 {1}용 Vulkan 자산이 없습니다", self.build, system))
        return url

    def cudart_url_for(self, cuda_version: str) -> str:
        """CUDA 런타임 DLL 아카이브(cudart zip) URL. 이번 릴리즈에 없으면 RuntimeError(ui_text)."""
        url = self.cudart_urls.get(cuda_version, "")
        if not url:
            raise RuntimeError(ui_text("이번 릴리즈({0})에 CUDA {1} cudart 자산이 없습니다", self.build, cuda_version))
        return url

    def cuda_version_for(self, line: str) -> str:
        """이번 릴리즈에서 CUDA 줄("13")의 가장 높은 소수 버전 — 본체와 cudart가 모두 올라온 것만 고른다.

        소수 자리는 숫자로 비교한다(13.10 > 13.4). 그 줄의 본체가 하나도 없으면 줄 라벨("CUDA 13.x")로,
        본체는 있는데 cudart가 하나도 없으면(업로드가 덜 끝난 나이틀리) cudart_url_for와 같은 문구로
        RuntimeError(ui_text)를 낸다 — 다운로드 잡은 "지금 받을 수 있는 버전을 찾지 못했습니다"로 알리고 이 문구는 tech로 싣는다.
        """
        versions = sorted((v for v in self.cuda_urls if v.split(".")[0] == line),
                          key=backends.cuda_version_key, reverse=True)
        if not versions:
            raise RuntimeError(ui_text("이번 릴리즈({0})에 {1} 자산이 없습니다",
                                       self.build, backends.cuda(line).label))
        for version in versions:
            if self.cudart_urls.get(version):
                return version
        raise RuntimeError(ui_text("이번 릴리즈({0})에 CUDA {1} cudart 자산이 없습니다", self.build, versions[0]))


def build_number(build: str) -> Optional[int]:
    """빌드 태그를 숫자로: "b10245" → 10245. 태그 형식이 다르면 None (버전 비교 불가로 취급)."""
    m = _BUILD_RE.match(build)
    return int(m.group(1)) if m else None


def _asset_urls(release: dict) -> Tuple[str, str, Dict[str, str], Dict[str, str]]:
    """릴리즈 하나의 자산 목록에서 (Windows Vulkan, Linux Vulkan, CUDA 본체{버전:url}, cudart{버전:url})."""
    win_url = linux_url = ""
    cuda_urls: Dict[str, str] = {}
    cudart_urls: Dict[str, str] = {}
    # cudart 판정이 CUDA 본체 판정보다 앞서야 한다 — cudart 파일명도 본체 접미어
    # (bin-win-cuda-<버전>-x64.zip)에 매치되므로 순서를 바꾸면 본체로 오분류된다.
    for asset in release.get("assets") or []:
        name = asset.get("name") or ""
        url = asset.get("browser_download_url") or ""
        if _WIN_ASSET_RE.search(name):
            win_url = url
        elif _LINUX_ASSET_RE.search(name):
            linux_url = url
        elif m := _CUDART_ASSET_RE.match(name):
            cudart_urls[m.group(1)] = url
        elif m := _WIN_CUDA_ASSET_RE.search(name):
            cuda_urls[m.group(1)] = url
    return win_url, linux_url, cuda_urls, cudart_urls


def fetch_latest_release(timeout: float = 5.0) -> LatestRelease:
    """최신 빌드의 태그와 OS별 Vulkan·CUDA 아카이브 URL을 얻는다.

    빌드 번호 내림차순으로 훑으며 Vulkan 자산이 붙은 첫 릴리즈를 쓴다 —
    방금 만들어진 나이틀리는 자산이 순차 업로드되어 아직 비어 있을 수 있고,
    그때 확인 전체가 실패하는 대신 직전 빌드로 물러난다.
    """
    req = urllib.request.Request(RELEASES_API_URL, headers={
        "Accept": "application/vnd.github+json",
        "User-Agent": "OpenMascotAI",  # GitHub API는 User-Agent 없으면 403
    })
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.load(resp)

    if not isinstance(data, list):
        raise RuntimeError(ui_text("릴리즈 목록 응답이 배열이 아닙니다 ({0})", type(data).__name__))

    candidates = []
    for release in data:
        if not isinstance(release, dict) or release.get("draft"):
            continue
        tag = release.get("tag_name") or ""
        number = build_number(tag)
        if number is not None:
            candidates.append((number, tag, release))
    candidates.sort(key=lambda c: c[0], reverse=True)

    for _, tag, release in candidates:
        win_url, linux_url, cuda_urls, cudart_urls = _asset_urls(release)
        if win_url or linux_url:
            return LatestRelease(build=tag, win_url=win_url, linux_url=linux_url,
                                 cuda_urls=cuda_urls, cudart_urls=cudart_urls)

    raise RuntimeError(
        ui_text("릴리즈 정보가 불완전합니다 (빌드 태그 {0}건, Vulkan 자산 없음)", len(candidates)))
