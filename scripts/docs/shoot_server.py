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

# 관리 UI 왼쪽 네비게이션 순서(Ui/web/index.html의 button.nav-btn[data-tab] — test_shoot_server가 대조한다)
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library", "devices",
    "character", "memory", "sql", "update", "about", "logs",
]

# 고급 전용 탭(사이드바 버튼에 data-level="advanced") — '고급 설정 보기'가 꺼진 기본 화면에서는 버튼이 숨어 누를 수 없다.
# 그 탭을 찍는 동안만 '고급 설정 보기'를 켠다(_SHOW_ADVANCED_JS — js/view.js를 ?view= 지정 창에서 불러 스위치 표시까지 켜지고, 저장하지 않는다).
ADVANCED_TABS = {"logs"}

DEFAULT_ACCOUNT = os.environ.get("USERNAME") or os.environ.get("USER") or ""

# 탭 기본 화면만으로는 안 보이는 장면 — 하위 탭·모드 전환 뒤에 한 장 더 찍는다.
#   name: 저장 파일 이름 / tab: 먼저 누를 탭 / click: 누를 셀렉터 / js: 실행할 스크립트
# LLM 탭의 API 화면은 저장 없이 폼만 바꾼다(llm.setProviderMode) — 설정 적용을 누르지 않으니
# 사용자 설정은 그대로다. 촬영 뒤 로컬로 되돌린다.
EXTRA_SHOTS = [
    {"name": "library-qat", "tab": "library", "click": "#lib-subtab-qat"},
    {"name": "library-lora", "tab": "library", "click": "#lib-subtab-lora"},
    {"name": "llm-api", "tab": "llm",
     # 저장된 키의 끝 4자리 힌트(••••xxxx)도 그림에 남기지 않는다 — 문서 언어와 무관한 기호로 바꾼다.
     "js": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('api');"
           " const h = document.getElementById('api-key-hint');"
           " if (h && h.textContent) h.textContent = h.textContent.replace(/[A-Za-z0-9]{4}\\s*$/, '••••'); }",
     "undo": "async () => { const m = await import('/js/tabs/llm.js'); m.setProviderMode('local'); }"},
]


def replacement_for(lang: str) -> str:
    """그림에 남길 대체 문자열 — 문서 언어를 따른다."""
    return "user" if lang == "en" else "사용자"


def contains_account(text: str, account: str) -> bool:
    """account가 남아 있으면 True. account가 비면 검사할 것이 없으므로 False."""
    if not account:
        return False
    return account in text


# 생년월일 대체값. 사용자 이름은 **가리지 않는다** — 이 프로젝트의 사용자 이름은 공개 개발자명이라
# 신상 노출이 아니고, 가리면 클라이언트 로그 스크린샷(캐릭터가 이름을 부른다)과 어긋난다.
# 계정명·생년월일만 가린다(사용자 결정 2026-09-16).
SAMPLE_BIRTH = "1990-01-01"


def build_terms(lang: str, account: str, user_birth: str) -> list:
    """페이지 전역에서 바꿀 (원본, 대체) 쌍. 빈 값과 너무 짧은 값은 제외한다.

    긴 문자열부터 바꿔야 짧은 문자열이 긴 문자열의 일부를 먼저 깨뜨리지 않는다.
    """
    terms = []
    if account:
        terms.append((account, replacement_for(lang)))
    if user_birth and len(user_birth) >= 4:
        terms.append((user_birth, SAMPLE_BIRTH))
    terms.sort(key=lambda pair: len(pair[0]), reverse=True)
    return terms


def leftover_terms(text: str, terms: list) -> list:
    """치환 뒤에도 원본이 남아 있는 항목. 비어 있으면 통과."""
    return [src for src, _ in terms if src and src in text]


# ── 촬영부 ────────────────────────────────────────────────────────────────────
# Playwright는 여기서만 쓴다 — 최상위 import 하면 conda 환경의 pytest가 깨진다.

_MASK_JS = """(terms) => {
  const swapAll = (s) => {
    for (const [src, dst] of terms) if (s.includes(src)) s = s.split(src).join(dst);
    return s;
  };
  const hits = (s) => terms.some(([src]) => s.includes(src));
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const n of nodes) {
    if (n.nodeValue && hits(n.nodeValue)) n.nodeValue = swapAll(n.nodeValue);
  }
  for (const el of document.querySelectorAll('input, textarea')) {
    if (el.value && hits(el.value)) el.value = swapAll(el.value);
    if (el.placeholder && hits(el.placeholder)) el.placeholder = swapAll(el.placeholder);
  }
  for (const el of document.querySelectorAll('[title]')) {
    if (el.title && hits(el.title)) el.title = swapAll(el.title);
  }
}"""

# 캐릭터 탭에 들어 있는 실제 사용자 정보를 읽어 온다 — 이 값들을 페이지 전역 치환 대상으로 삼는다.
_READ_USER_JS = """() => ({
  name: document.getElementById('ch-user-name')?.value || '',
  birth: document.getElementById('ch-user-birth')?.value || '',
})"""

# 기억 목록의 '내용' 칸은 사용자의 실제 일정·취향이라 이름만 바꿔서는 부족하다 — 예시 문장으로 갈아 끼운다.
# 표 구조: # · 분류 · 내용 · 상태 · 출처 · 갱신 · 작업 (memory.js:232)
_MEMORY_SAMPLE_JS = """(samples) => {
  const rows = document.querySelectorAll('#mem-grid tbody tr');
  let i = 0;
  for (const tr of rows) {
    const cell = tr.cells && tr.cells.length >= 3 ? tr.cells[2] : null;
    if (!cell || cell.colSpan > 1) continue;
    if (cell.querySelector('input, textarea')) continue;   // 편집 중인 행은 건드리지 않는다
    cell.textContent = samples[i % samples.length];
    i += 1;
  }
  return i;
}"""

# 마스킹이 입력값을 바꾸면 dirty 판정(dirty.js는 폼을 모아 기준선과 비교한다)이 걸려
# 설정 적용 버튼에 "변경 있음" 배지가 붙는다. 설명서에서는 그 배지가 늘 있는 것처럼 보이면
# 안 되므로 CSS로 감춘다 — 재렌더에도 살아남는다. rebase()는 모듈 내부라 부를 수 없다.
_HIDE_DIRTY_CSS = """() => {
  const style = document.createElement('style');
  style.textContent = '#sidebar #apply-btn small { display: none !important; }';
  document.head.appendChild(style);
}"""

# 고급 전용 탭을 찍는 동안만 '고급 설정 보기'를 켜고 끈다(ADVANCED_TABS) — 관리 패널이 쓰는 js/view.js의 setAdvanced를 그대로 불러
# <body>.show-advanced뿐 아니라 사이드바 스위치(#view-btn)도 켜진 모습으로 찍힌다. set_language가 연 ?view= 지정 창에서는 view.js가
# 저장하지 않으므로 사용자 설정은 그대로다 — 지정 창이 아니면 저장될 테니 던져서 촬영을 멈춘다. 끄면 oma:view-changed로 main.js가
# 고급 전용 탭을 보던 화면을 모니터링으로 옮긴다(다음 장면이 탭 버튼을 누르므로 상관없다).
_SHOW_ADVANCED_JS = """async (on) => {
  if (!['simple', 'advanced'].includes(new URLSearchParams(location.search).get('view'))) throw new Error('not a ?view= pinned window - would be saved');
  const v = await import('/js/view.js');
  await v.setAdvanced(on);
}"""

MEMORY_SAMPLES = {
    "ko": [
        "사용자가 기르는 고양이 이름은 복실이다.",
        "사용자는 다음 달 3일에 이사할 예정이다.",
        "사용자는 매운 음식을 좋아하지 않는다.",
    ],
    "en": [
        "The user's cat is named Mochi.",
        "The user is moving house on the 3rd of next month.",
        "The user does not like spicy food.",
    ],
}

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


def shot_url(base_url: str) -> str:
    """촬영 주소 — 주소창 ?view=simple로 이 창에서만 기본 화면(고급 항목 숨김)을 고정한다. 저장되지 않는다(js/view.js)."""
    return base_url.rstrip("/") + "/?view=simple"


def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 기본 화면 주소로 다시 읽는다. 언어는 data/ui_prefs.json에 저장된다(촬영 뒤 되돌린다)."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(shot_url(base_url), wait_until="networkidle")


def read_language(page, base_url: str) -> str:
    return page.request.get(f"{base_url}/api/ui-language").json().get("language", "")


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT) -> list:
    """사이드바 탭(TABS)을 모두 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다. 고급 전용 탭은 그 장면에서만 보인다.

    계정명이 마스킹 뒤에도 남아 있으면 그 탭에서 RuntimeError로 멈춘다 — 신상이 담긴
    그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다.
    """
    from pathlib import Path

    from playwright.sync_api import sync_playwright

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    saved = []
    samples = MEMORY_SAMPLES.get(lang, MEMORY_SAMPLES["ko"])

    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page(viewport={"width": 1440, "height": 960}, device_scale_factor=2)
        original = read_language(page, base_url)
        try:
            set_language(page, base_url, lang)
            page.evaluate(_HIDE_DIRTY_CSS)
            # 캐릭터 탭을 먼저 들러 실제 사용자 정보를 읽는다 — 이 값이 전역 치환 대상이 된다.
            page.click('button.nav-btn[data-tab="character"]')
            page.wait_for_timeout(700)
            user = page.evaluate(_READ_USER_JS)
            terms = build_terms(lang, account, user.get("birth", ""))
            print(f"[마스킹] 치환 항목 {len(terms)}개: {[src for src, _ in terms]}")

            for tab in TABS:
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, True)
                page.click(f'button.nav-btn[data-tab="{tab}"]')
                page.wait_for_timeout(700)
                if tab == "memory":
                    replaced = page.evaluate(_MEMORY_SAMPLE_JS, samples)
                    print(f"[마스킹] 기억 목록 {replaced}행을 예시 문장으로 교체")
                page.evaluate(_MASK_JS, terms)
                visible = page.evaluate(_VISIBLE_JS)
                left = leftover_terms(visible, terms)
                if left:
                    raise RuntimeError(f"{tab} 탭에 개인정보가 남아 있다 {left} — 촬영 중단")
                path = out / f"{tab}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if tab in ADVANCED_TABS:
                    page.evaluate(_SHOW_ADVANCED_JS, False)

            for shot in EXTRA_SHOTS:
                page.click(f'button.nav-btn[data-tab="{shot["tab"]}"]')
                page.wait_for_timeout(500)
                if shot.get("click"):
                    page.click(shot["click"])
                if shot.get("js"):
                    page.evaluate(shot["js"])
                page.wait_for_timeout(700)
                page.evaluate(_MASK_JS, terms)
                left = leftover_terms(page.evaluate(_VISIBLE_JS), terms)
                if left:
                    raise RuntimeError(f"{shot['name']} 장면에 개인정보가 남아 있다 {left} — 촬영 중단")
                path = out / f"{shot['name']}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
                if shot.get("undo"):
                    page.evaluate(shot["undo"])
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
