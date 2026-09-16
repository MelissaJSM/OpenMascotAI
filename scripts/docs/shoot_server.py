# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_server.py
# 서버 관리 UI 스크린샷 자동 촬영 — 사용설명서(docs/manual)용.
#
# 왜 이 구조인가: 저장소 pytest는 conda ProjectLucia 환경에서 도는데 거기에 playwright가
# 없다. 그래서 판정 로직은 모듈 최상위에 순수 함수로 두고, Playwright는 shoot() 안에서만
# 지연 import 한다. 촬영 자체는 `uv run --with playwright python scripts/docs/shoot_server.py`
# 로 돌린다.
#
# 마스킹 원칙: 윈도우 계정명은 어떤 그림에도 남기지 않는다. 덧칠이 아니라 캡처 직전에
# DOM 텍스트를 바꾼 뒤 찍는다 — 빠뜨릴 여지가 없고 그림도 자연스럽다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import os

# 관리 UI 왼쪽 네비게이션 순서 (Ui/web/index.html:19~28의 button.nav-btn[data-tab])
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about",
]

DEFAULT_ACCOUNT = os.environ.get("USERNAME") or os.environ.get("USER") or ""


def replacement_for(lang: str) -> str:
    """그림에 남길 대체 문자열 — 문서 언어를 따른다."""
    return "user" if lang == "en" else "사용자"


def contains_account(text: str, account: str) -> bool:
    """account가 남아 있으면 True. account가 비면 검사할 것이 없으므로 False."""
    if not account:
        return False
    return account in text


# ── 촬영부 ────────────────────────────────────────────────────────────────────
# Playwright는 여기서만 쓴다 — 최상위 import 하면 conda 환경의 pytest가 깨진다.

_MASK_JS = """([account, replacement]) => {
  const swap = (s) => s.split(account).join(replacement);
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const n of nodes) {
    if (n.nodeValue && n.nodeValue.includes(account)) n.nodeValue = swap(n.nodeValue);
  }
  for (const el of document.querySelectorAll('input, textarea')) {
    if (el.value && el.value.includes(account)) el.value = swap(el.value);
    if (el.placeholder && el.placeholder.includes(account)) el.placeholder = swap(el.placeholder);
  }
  for (const el of document.querySelectorAll('[title]')) {
    if (el.title && el.title.includes(account)) el.title = swap(el.title);
  }
}"""

# 화면에 실제로 보이는 문자열을 한 덩어리로 모은다 — page.content()는 input의 value
# 프로퍼티 변경을 반영하지 않아서 그것만으로는 검사가 샌다.
_VISIBLE_JS = """() => {
  const parts = [document.body.innerText];
  for (const el of document.querySelectorAll('input, textarea')) {
    parts.push(el.value || '', el.placeholder || '');
  }
  for (const el of document.querySelectorAll('[title]')) parts.push(el.title || '');
  return parts.join('\\n');
}"""


def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 다시 읽는다. data/ui_prefs.json에 저장된다."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(base_url, wait_until="networkidle")


def read_language(page, base_url: str) -> str:
    return page.request.get(f"{base_url}/api/ui-language").json().get("language", "")


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT) -> list:
    """탭 10종을 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다.

    계정명이 마스킹 뒤에도 남아 있으면 그 탭에서 RuntimeError로 멈춘다 — 신상이 담긴
    그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다.
    """
    from pathlib import Path

    from playwright.sync_api import sync_playwright

    replacement = replacement_for(lang)
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    saved = []

    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page(viewport={"width": 1440, "height": 960}, device_scale_factor=2)
        original = read_language(page, base_url)
        try:
            set_language(page, base_url, lang)
            for tab in TABS:
                page.click(f'button.nav-btn[data-tab="{tab}"]')
                page.wait_for_timeout(700)
                page.evaluate(_MASK_JS, [account, replacement])
                visible = page.evaluate(_VISIBLE_JS)
                if contains_account(visible, account):
                    raise RuntimeError(f"{tab} 탭에 계정명이 남아 있다 — 촬영 중단")
                path = out / f"{tab}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
        finally:
            if original in ("ko", "en"):
                page.request.put(f"{base_url}/api/ui-language", data={"language": original})
            browser.close()
    return saved


def main() -> None:
    import argparse

    parser = argparse.ArgumentParser(description="서버 관리 UI 스크린샷 촬영")
    parser.add_argument("--base-url", default="http://127.0.0.1:3990")
    parser.add_argument("--lang", choices=("ko", "en"), required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
    args = parser.parse_args()

    saved = shoot(args.base_url, args.lang, args.out, args.account)
    for path in saved:
        print(path)


if __name__ == "__main__":
    main()
