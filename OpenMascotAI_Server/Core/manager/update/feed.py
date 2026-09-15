"""GitHub latest 릴리스 조회 — 서버 자산(OpenMascotAI-server-vX.Y.Z.zip, .sha256)만 고른다.
Core/LlamaCpp/releases.py와 같은 방식(urllib, UA 필수, 5초). 피드 URL은 환경변수로 바꿀 수 있다(개발/E2E —
file:// 로컬 JSON). 오버라이드가 없을 때는 https만 허용한다(스펙 §1)."""
import json
import os
import re
import urllib.request
from dataclasses import dataclass

from Core.runtime.ui_text import ui_text

LATEST_API_URL = "https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest"
FEED_ENV = "OPENMASCOTAI_UPDATE_FEED"
_ZIP_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip$", re.IGNORECASE)
_SHA_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip\.sha256$", re.IGNORECASE)


@dataclass(frozen=True)
class ReleaseInfo:
    tag: str
    zip_url: str
    zip_name: str
    zip_size: int
    sha_url: str   # 사이드카 없으면 ""


def feed_url(env=None) -> tuple[str, bool]:
    """(사용할 latest URL, 오버라이드 활성 여부)."""
    env = os.environ if env is None else env
    override = (env.get(FEED_ENV) or "").strip()
    return (override, True) if override else (LATEST_API_URL, False)


def url_allowed(url: str, override_active: bool) -> bool:
    if not url:
        return False
    return True if override_active else url.lower().startswith("https://")


def fetch_latest(url: str, timeout: float = 5.0) -> ReleaseInfo:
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
        raise RuntimeError(ui_text("릴리스 정보가 불완전합니다 (tag={0}, 서버 zip 자산 없음)", repr(tag)))
    return ReleaseInfo(tag=tag, zip_url=zip_url, zip_name=zip_name, zip_size=zip_size, sha_url=sha_url)
