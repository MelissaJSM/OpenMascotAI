# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/collect_panel.py
# 관리 패널 기본 화면 글 모으기 — 사용자 중심 UI 덩어리 1 검증(스펙 2026-10-13 control-panel-ui §9-1).
# 관리 서버(scripts/docs/run_manager.py)를 playwright 창으로 ?view=simple&lang=ko|en 주소로 열고, 사이드바와 보이는 탭마다
# 화면에 보이는 글·입력칸 안내 글·고른 선택지를 모아 check_simple_view.py 형식([{"lang", "where", "text"}])으로 저장한 뒤
# 검사한다. 사용자 데이터는 바꾸지 않는다 — [설정 적용]을 누르지 않고, 주소창 옵션은 저장되지 않는다. '▸ 자세히'(data-detail)·
# 사용자 데이터 칸(data-user-text)·글 상자 내용·펼치지 않은 선택지·접힌 <details> 안·숨은 요소(checkVisibility로 가른다)는
# 모으지 않는다. 마우스를 올려야 보이는 풍선 도움말(title)도 모으지 않는다 — 사람이 검토한다(스펙 §9-1).
# 판정 로직은 순수 함수로 두고 playwright는 collect() 안에서만 지연 import 한다(conda 환경의 pytest에는 playwright가 없다).
# 종료 코드 — 0: 통과 · 1: 금지어 위반 · 2: 검사를 못 했다(수집 실패·시간 초과·한 자리에서 0개 수집·검사 파일 오류).
#
# 모은 글에는 로그 줄 같은 사용자 데이터가 섞일 수 있어 git 추적에서 빠진 .superpowers/ 아래에 저장한다.
#   uv run --with playwright python scripts/ui/collect_panel.py --out .superpowers/ui-audit/collected.json   # 모은 뒤 검사
#   python scripts/ui/check_simple_view.py .superpowers/ui-audit/collected.json                             # 모은 파일만 다시 검사
# EN: Collects the control panel's simple-view text (sidebar + every visible tab, ko/en) with playwright into the
#     check_simple_view.py input format without touching user data, then runs the checker. Exit codes: 0 pass,
#     1 banned-term violations, 2 could not check (collection failed, timed out, or gathered nothing at a spot).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
from pathlib import Path
from urllib.parse import urlencode

LANGS = ("ko", "en")
VIEWS = ("simple", "advanced")

# 화면에 보이는 글을 모으는 스크립트(인자: CSS 선택자). 숨은 요소(display:none·visibility:hidden·opacity 0·접힌 details 안)는
# checkVisibility()로 가려 뺀다 — getClientRects()는 접힌 details 안 글에도 영역이 있다고 답해 숨김 판정에 못 쓴다.
# 사용자 데이터(data-user-text)·'▸ 자세히'(data-detail)·글 상자·선택지 목록(select·textarea 안 글)도 뺀다.
# 입력칸 안내 글(placeholder)과 고른 선택지 하나는 넣고, 글 안의 연속 공백·줄바꿈은 한 칸으로 접는다.
# 마우스를 올려야 보이는 풍선 도움말(title)은 모으지 않는다 — 사람이 검토한다(스펙 §9-1).
# 아래는 파이썬 일반(raw 아닌) 문자열이다 — 공백 정규식의 역슬래시는 소스에 두 개를 써야 실행되는 JS에 하나로 들어간다.
VISIBLE_TEXTS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return [];
  const SKIP = '[data-user-text], [data-detail], script, style, template, textarea, select';
  const QUIET = '[data-user-text], [data-detail]';
  const shown = (el) => el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true });
  const out = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const el = node.parentElement;
    const text = (node.nodeValue || '').replace(/\\s+/g, ' ').trim();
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


class CollectError(RuntimeError):
    """수집 자체를 믿을 수 없을 때 — 검사 결과(1)와 섞이지 않게 종료 코드 2로 끝낸다."""


def _gathered(where: str, lang: str, texts) -> list:
    """to_items + 한 자리에서 한 글자도 못 모았으면 실패(선택자가 빗나갔거나 탭이 열리지 않은 것 — 조용한 통과 방지)."""
    items = to_items(where, lang, texts)
    if not items:
        raise CollectError(f"[{lang}] {where}: 모은 글이 0개 — 선택자가 빗나갔거나 탭이 열리지 않았습니다")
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
                # 탭 구역은 부팅이 끝나야 채워진다 — 비어 있는 구역이 하나도 없을 때까지 기다린다(About만 정적)
                page.wait_for_function("() => document.querySelectorAll('#content > section.tab:empty').length === 0")
                page.wait_for_timeout(wait_ms)
                items += _gathered("sidebar", lang, page.evaluate(VISIBLE_TEXTS_JS, "#sidebar"))
                tabs = page.evaluate(VISIBLE_TABS_JS)
                if not tabs:
                    raise CollectError(f"[{lang}] 보이는 사이드바 탭이 0개")
                for tab in tabs:
                    page.click(f'#sidebar .nav-btn[data-tab="{tab}"]')
                    page.wait_for_timeout(wait_ms)
                    items += _gathered(f"tab/{tab}", lang, page.evaluate(VISIBLE_TEXTS_JS, f"#tab-{tab}"))
        finally:
            browser.close()
    return items


def main(argv=None) -> int:
    """명령줄 — 모아서 저장하고(--no-check가 아니면) 검사한다. 검사기의 종료 코드(0/1/2)를 그대로 돌려주고, 수집 자체가 실패하면 저장 없이 2."""
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    check_simple_view._utf8_stdout()      # 윈도우 콘솔(cp949)에서 --help·한국어 출력이 멈추지 않게 — parse_args보다 먼저
    parser = argparse.ArgumentParser(description="관리 패널 기본 화면 글 모으기 + 금지어 검사 — 스펙 2026-10-13 control-panel-ui §9-1")
    parser.add_argument("--base-url", default="http://127.0.0.1:3990", help="관리 서버 주소 — 따로 띄운 scripts/docs/run_manager.py(쓰고 있는 관리 패널과 다른 포트 권장)")
    parser.add_argument("--lang", choices=LANGS, action="append", help="모을 언어(여러 번 줄 수 있다, 기본 ko·en 둘 다)")
    parser.add_argument("--out", required=True, help="모은 글을 저장할 JSON 파일")
    parser.add_argument("--no-check", action="store_true", help="모으기만 하고 검사는 하지 않는다")
    args = parser.parse_args(argv)
    try:
        items = collect(args.base_url, tuple(args.lang or LANGS))
    except Exception as e:  # noqa: BLE001 — playwright 오류·시간 초과·수집 가드 모두 '검사 못 함'
        print(f"수집 실패 ({type(e).__name__}): {(str(e).splitlines() or [''])[0]}")
        return 2
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"모은 글 {len(items)}개 → {out}")
    if args.no_check:
        return 0
    return check_simple_view.main([str(out)])


if __name__ == "__main__":
    raise SystemExit(main())
