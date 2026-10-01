# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/feed.py
# 최신 릴리스 피드 조회 — URL 결정(환경변수 오버라이드)·스킴 허용 판정·GitHub latest JSON에서 서버 zip/sha256 자산 추출.
# 릴리스 페이지 주소(html_url)도 싣는다 — 웹 업데이트 탭의 "변경 내용 보기" 링크(조사 A8 #14). https 주소만 받는다.
# UpdateService.check와 start_apply가 부른다(네트워크 호출은 fetch_latest 하나, 호출자가 스레드에서 돌린다).
# EN: Resolves the release feed URL (env override for dev/E2E), enforces https unless overridden, and
#     parses the GitHub "latest release" JSON into ReleaseInfo (incl. the https release-notes page). Called by UpdateService.
# ──────────────────────────────────────────────────────────────────────────────
"""GitHub latest 릴리스 조회 — 서버 자산(OpenMascotAI-server-vX.Y.Z.zip, .sha256)만 고른다.
Core/LlamaCpp/releases.py와 같은 방식(urllib, UA 필수, 5초). 피드 URL은 환경변수로 바꿀 수 있다(개발/E2E —
file:// 로컬 JSON). 오버라이드가 없을 때는 https만 허용한다(스펙 §1)."""
import json
import os
import re
import urllib.request
from dataclasses import dataclass

from Core.runtime.ui_text import ui_text

# 기본 피드 — GitHub REST "latest release"(프리릴리스·드래프트 제외).
LATEST_API_URL = "https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest"
# 이 환경변수가 있으면 피드 URL을 통째로 바꾼다(file:// 허용) — 개발·E2E 전용.
FEED_ENV = "OPENMASCOTAI_UPDATE_FEED"
# 자산 이름 판별 — 서버 zip과 그 sha256 사이드카. 클라이언트 zip 등 다른 자산은 무시한다.
_ZIP_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip$", re.IGNORECASE)
_SHA_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip\.sha256$", re.IGNORECASE)


class IncompleteRelease(RuntimeError):
    """최신 릴리스에 태그나 서버 zip 자산이 없다 — 클라이언트만 올린 릴리스 등. 업데이트 서비스가 no_release로 알린다(U11)."""


@dataclass(frozen=True)
class ReleaseInfo:
    """latest 응답에서 뽑은 서버 자산 정보 — tag(릴리스 태그), zip_url/zip_name/zip_size, sha_url(사이드카),
    html_url(릴리스 페이지 — 변경 내용 보기 링크)."""
    tag: str
    zip_url: str
    zip_name: str
    zip_size: int
    sha_url: str   # 사이드카 없으면 ""
    html_url: str = ""   # https 릴리스 페이지, 없거나 https가 아니면 ""


def _notes_url(value) -> str:
    """릴리스 페이지 주소 — https 문자열만 받는다(링크로 열리므로 javascript:·file: 등은 버린다). 아니면 ""."""
    url = value.strip() if isinstance(value, str) else ""
    return url if url.lower().startswith("https://") else ""


def feed_url(env=None) -> tuple[str, bool]:
    """(사용할 latest URL, 오버라이드 활성 여부)."""
    env = os.environ if env is None else env
    override = (env.get(FEED_ENV) or "").strip()
    return (override, True) if override else (LATEST_API_URL, False)


def url_allowed(url: str, override_active: bool) -> bool:
    """피드·자산 URL 허용 여부 — 오버라이드 중이면 무엇이든(file:// 포함), 아니면 https만. 빈 URL은 거부."""
    if not url:
        return False
    return True if override_active else url.lower().startswith("https://")


def fetch_latest(url: str, timeout: float = 5.0) -> ReleaseInfo:
    """latest JSON을 받아 ReleaseInfo로 만든다(블로킹 — 호출자가 스레드에서 돌린다).

    zip·sha256는 각각 첫 번째로 매칭된 자산만 쓴다. 태그가 없거나 서버 zip이 없으면 IncompleteRelease(ui_text).
    네트워크·JSON 오류는 그대로 올린다(UpdateService.check가 status.error·error_code로 바꾼다).
    """
    req = urllib.request.Request(url, headers={
        "Accept": "application/vnd.github+json",
        "User-Agent": "OpenMascotAI",
    })
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.load(resp)
    if not isinstance(data, dict):
        raise RuntimeError(ui_text("릴리스 응답이 객체가 아닙니다(latest 엔드포인트인지 확인)"))
    tag = data.get("tag_name") or ""
    zip_url = zip_name = sha_url = ""
    zip_size = 0
    for asset in data.get("assets") or []:
        name = asset.get("name") or ""
        dl = asset.get("browser_download_url") or ""
        if _SHA_RE.match(name):
            if not sha_url and dl:
                sha_url = dl
        elif _ZIP_RE.match(name) and not zip_url and dl:
            zip_url, zip_name = dl, name
            try:
                zip_size = int(asset.get("size") or 0)
            except (TypeError, ValueError):
                zip_size = 0
    if not tag or not zip_url:
        raise IncompleteRelease(ui_text("릴리스 정보가 불완전합니다 (tag={0}, 서버 zip 자산 없음)", repr(tag)))
    return ReleaseInfo(tag=tag, zip_url=zip_url, zip_name=zip_name, zip_size=zip_size, sha_url=sha_url,
                       html_url=_notes_url(data.get("html_url")))
