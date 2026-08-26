"""GitHub llama.cpp 최신 빌드 조회 — tag_name(빌드)과 Vulkan 아카이브 자산 URL.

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
"""
import json
import re
import urllib.request
from dataclasses import dataclass
from typing import Optional, Tuple

# 나이틀리는 하루 10건 안팎 — 30건이면 자산 업로드 지연을 감안해도 충분하다.
RELEASES_API_URL = (
    "https://api.github.com/repos/ggml-org/llama.cpp/releases?per_page=30")

# binaries.py의 아카이브 명명 규칙과 같은 접미어 — 함께 갱신할 것
_WIN_ASSET_RE = re.compile(r"bin-win-vulkan-x64\.zip$")
_LINUX_ASSET_RE = re.compile(r"bin-ubuntu-vulkan-x64\.tar\.gz$")
_BUILD_RE = re.compile(r"^b(\d+)$")


@dataclass(frozen=True)
class LatestRelease:
    build: str      # 릴리즈 태그 (예: "b10245")
    win_url: str    # Windows Vulkan zip 다운로드 URL
    linux_url: str  # Ubuntu Vulkan tar.gz 다운로드 URL

    def url_for(self, system: str) -> str:
        if system == "Windows":
            url = self.win_url
        elif system == "Linux":
            url = self.linux_url
        else:
            raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")
        if not url:
            raise RuntimeError(f"이번 릴리즈({self.build})에 {system}용 Vulkan 자산이 없습니다")
        return url


def build_number(build: str) -> Optional[int]:
    """빌드 태그를 숫자로: "b10245" → 10245. 태그 형식이 다르면 None (버전 비교 불가로 취급)."""
    m = _BUILD_RE.match(build)
    return int(m.group(1)) if m else None


def _vulkan_urls(release: dict) -> Tuple[str, str]:
    """릴리즈 하나의 자산 목록에서 (Windows, Linux) Vulkan URL을 뽑는다 (없으면 빈 문자열)."""
    win_url = linux_url = ""
    for asset in release.get("assets") or []:
        name = asset.get("name") or ""
        if _WIN_ASSET_RE.search(name):
            win_url = asset.get("browser_download_url") or ""
        elif _LINUX_ASSET_RE.search(name):
            linux_url = asset.get("browser_download_url") or ""
    return win_url, linux_url


def fetch_latest_release(timeout: float = 5.0) -> LatestRelease:
    """최신 빌드의 태그와 OS별 Vulkan 아카이브 URL을 얻는다.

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
        raise RuntimeError(f"릴리즈 목록 응답이 배열이 아닙니다 ({type(data).__name__})")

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
        win_url, linux_url = _vulkan_urls(release)
        if win_url or linux_url:
            return LatestRelease(build=tag, win_url=win_url, linux_url=linux_url)

    raise RuntimeError(
        f"릴리즈 정보가 불완전합니다 (빌드 태그 {len(candidates)}건, Vulkan 자산 없음)")
