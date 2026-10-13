# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/collect_panel.py
# 관리 패널 기본 화면 글 모으기 — 사용자 중심 UI 덩어리 1 검증(스펙 2026-10-13 control-panel-ui §9-1).
# 관리 서버(scripts/docs/run_manager.py)를 playwright 창으로 ?view=simple&lang=ko|en 주소로 열고, 사이드바와 보이는 탭마다
# 화면에 보이는 글·입력칸 안내 글·고른 선택지를 모아 check_simple_view.py 형식([{"lang", "where", "text"}])으로 저장한 뒤
# 검사한다. 사용자 데이터는 바꾸지 않는다 — [설정 적용]을 누르지 않고, 주소창 옵션은 저장되지 않는다. '▸ 자세히'(data-detail)·
# 사용자 데이터 칸(data-user-text)·글 상자 내용·펼치지 않은 선택지는 모으지 않는다.
# 판정 로직은 순수 함수로 두고 playwright는 collect() 안에서만 지연 import 한다(conda 환경의 pytest에는 playwright가 없다).
#
#   uv run --with playwright python scripts/ui/collect_panel.py --out collected.json   # 모은 뒤 검사(위반 있으면 1)
#   python scripts/ui/check_simple_view.py collected.json                             # 모은 파일만 다시 검사
# EN: Collects the control panel's simple-view text (sidebar + every visible tab, ko/en) with playwright into the
#     check_simple_view.py input format without touching user data, then runs the checker.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
from pathlib import Path
from urllib.parse import urlencode

LANGS = ("ko", "en")
VIEWS = ("simple", "advanced")

# 화면에 보이는 글을 모으는 스크립트(인자: CSS 선택자). 숨은 요소(display:none·접힌 details 안 — 렌더 상자가 없다)와
# 사용자 데이터(data-user-text)·'▸ 자세히'(data-detail)·글 상자·선택지 목록(select·textarea 안 글)은 뺀다.
# 입력칸 안내 글(placeholder)과 고른 선택지 하나는 넣는다.
VISIBLE_TEXTS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return [];
  const SKIP = '[data-user-text], [data-detail], script, style, template, textarea, select';
  const QUIET = '[data-user-text], [data-detail]';
  const shown = (el) => {
    const s = getComputedStyle(el);
    return s.display !== 'none' && s.visibility !== 'hidden' && el.getClientRects().length > 0;
  };
  const out = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const el = node.parentElement;
    const text = (node.nodeValue || '').trim();
    if (!text || !el || el.closest(SKIP) || !shown(el)) continue;
    out.push(text);
  }
  for (const el of root.querySelectorAll('input[placeholder], textarea[placeholder]')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    if (el.placeholder.trim()) out.push(el.placeholder.trim());
  }
  for (const el of root.querySelectorAll('select')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    const opt = el.options[el.selectedIndex];
    if (opt && opt.text.trim()) out.push(opt.text.trim());
  }
  return out;
}"""

# 지금 보이는 사이드바 탭 이름 — 고급 전용 탭은 기본 화면에서 숨어 있어 빠진다.
VISIBLE_TABS_JS = """() => Array.from(document.querySelectorAll('#sidebar .nav-btn'))
  .filter((b) => getComputedStyle(b).display !== 'none' && b.getClientRects().length > 0)
  .map((b) => b.dataset.tab)"""


def page_url(base_url: str, lang: str, view: str = "simple") -> str:
    """검사할 관리 패널 주소 — 그 창에서만 쓰는 보기·언어 옵션을 붙인다(저장되지 않는다)."""
    if lang not in LANGS:
        raise ValueError(f"lang must be one of {LANGS}: {lang!r}")
    if view not in VIEWS:
        raise ValueError(f"view must be one of {VIEWS}: {view!r}")
    return base_url.rstrip("/") + "/?" + urlencode({"view": view, "lang": lang})


def to_items(where: str, lang: str, texts) -> list:
    """모은 글 목록 → 검사기 입력 항목. 같은 자리의 같은 글은 한 번만(처음 순서 유지), 빈 글은 뺀다."""
    seen = set()
    items = []
    for text in texts:
        text = (text or "").strip()
        if not text or text in seen:
            continue
        seen.add(text)
        items.append({"lang": lang, "where": where, "text": text})
    return items


def collect(base_url: str, langs=LANGS, wait_ms: int = 700) -> list:
    """playwright로 기본 화면을 돌며 글을 모은다 — 언어마다 사이드바 한 번 + 보이는 탭마다. 사용자 데이터는 바꾸지 않는다."""
    from playwright.sync_api import sync_playwright

    items = []
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page(viewport={"width": 1440, "height": 960})
            for lang in langs:
                page.goto(page_url(base_url, lang), wait_until="networkidle")
                page.wait_for_selector("#sidebar .nav-btn.active")
                page.wait_for_timeout(wait_ms)
                items += to_items("sidebar", lang, page.evaluate(VISIBLE_TEXTS_JS, "#sidebar"))
                for tab in page.evaluate(VISIBLE_TABS_JS):
                    page.click(f'#sidebar .nav-btn[data-tab="{tab}"]')
                    page.wait_for_timeout(wait_ms)
                    items += to_items(f"tab/{tab}", lang, page.evaluate(VISIBLE_TEXTS_JS, f"#tab-{tab}"))
        finally:
            browser.close()
    return items


def main(argv=None) -> int:
    """명령줄 — 모아서 저장하고(--no-check가 아니면) 검사한다. 검사기의 종료 코드(0/1/2)를 그대로 돌려준다."""
    parser = argparse.ArgumentParser(description="관리 패널 기본 화면 글 모으기 + 금지어 검사 — 스펙 2026-10-13 control-panel-ui §9-1")
    parser.add_argument("--base-url", default="http://127.0.0.1:3990", help="관리 서버 주소(scripts/docs/run_manager.py)")
    parser.add_argument("--lang", choices=LANGS, action="append", help="모을 언어(여러 번 줄 수 있다, 기본 ko·en 둘 다)")
    parser.add_argument("--out", required=True, help="모은 글을 저장할 JSON 파일")
    parser.add_argument("--no-check", action="store_true", help="모으기만 하고 검사는 하지 않는다")
    args = parser.parse_args(argv)
    items = collect(args.base_url, tuple(args.lang or LANGS))
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"모은 글 {len(items)}개 → {out}")
    if args.no_check:
        return 0
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    return check_simple_view.main([str(out)])


if __name__ == "__main__":
    raise SystemExit(main())
