# 관리 웹 UI 탭별 설명서 링크 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 웹 UI 사이드바에 "이 탭 설명서 ↗" 링크 하나를 두고, 활성 탭에 맞는 깃북 페이지(한/영)를 새 브라우저 탭으로 연다. About 탭의 기존 "사용설명서" 링크도 영어일 때 `/en`을 붙인다.

**Architecture:** 새 모듈 `Ui/web/js/docs.js`가 탭→페이지 매핑 상수(`PAGES`)와 URL 함수(`siteUrl`/`pageUrl`), 그리고 DOM 배선(`install`)을 갖는다. `main.js`는 부팅 끝에 `install()`을 한 번 부르고, `docs.js`는 `oma:tab-shown` 이벤트를 구독해 href를 갱신한다. 탭 모듈 9개는 손대지 않는다. 검증은 `tests/manager/test_web_ui_static.py`의 정적 계약 테스트(pytest)와 i18n 게이트로 한다.

**Tech Stack:** 바닐라 ES 모듈(빌드 없음), FastAPI 정적 서빙(변경 없음), pytest(정적 문자열 계약), `scripts/i18n/i18n_scan.py`.

**스펙:** `docs/superpowers/specs/2026-09-22-web-manual-links-design.md`

**작업 규칙(전 태스크 공통):**
- 저장소 루트는 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`. 서버 pytest는 `OpenMascotAI_Server` 안에서 `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest …`로 돌린다(`pytest.ini`: testpaths=tests, pythonpath=.). i18n 게이트는 저장소 루트에서 같은 파이썬으로.
- 웹 JS 규칙: `t()` 인자는 문자열 리터럴만, 모듈 최상위 상수에서 `t()` 금지, 서버·파일에서 온 문자열은 `innerHTML` 금지(이 작업은 문구를 JS에서 만들지 않으므로 `t()`를 쓰지 않는다).
- 파일 인코딩 UTF-8·LF 유지. 한글이 든 파일은 heredoc이 아니라 Write/Edit 도구로 쓴다(이스케이프 풀림 사고 이력).
- 커밋은 태스크마다. 메시지 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`.

---

## 파일 구조

| 파일 | 역할 | 변경 |
|---|---|---|
| `OpenMascotAI_Server/Ui/web/js/docs.js` | 탭→깃북 페이지 매핑·URL 계산·링크 배선 | 신규 |
| `OpenMascotAI_Server/Ui/web/index.html` | 사이드바에 `#docs-link`, About 링크에 `id="about-manual-link"` | 수정 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | `.docs-link` 스타일 | 수정 |
| `OpenMascotAI_Server/Ui/web/js/main.js` | `docs.js` import + 부팅 끝 `install()` | 수정 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 2건 번역 | 수정(도구로) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 계약 테스트 3건 + 괄호 균형 목록 | 수정 |

---

### Task 1: docs.js 계약 테스트(실패) 작성

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` (파일 끝에 추가, 그리고 `test_js_modules_have_balanced_brackets`의 목록)

- [ ] **Step 1: 파일 끝에 계약 테스트 3건 추가**

`tests/manager/test_web_ui_static.py` 맨 끝에 붙인다.

```python
# ── 탭별 설명서 링크 (스펙 2026-09-22 web-manual-links) ──────────────────────
MANUAL = os.path.join(os.path.dirname(__file__), "..", "..", "..", "docs", "manual")
CLIENT_GUIDE_SOURCE = os.path.join(os.path.dirname(__file__), "..", "..", "..", "OpenMascotAI_Client",
                                   "Assets", "Scripts", "OpenMascotAI", "Layout", "GuideSource.cs")


def _docs_pages():
    """docs.js의 PAGES 상수 → {data-tab: 'server/…'}."""
    src = _read("docs.js")
    m = re.search(r"export const PAGES = \{([\s\S]*?)\n\};", src)
    assert m, "docs.js에 PAGES 상수가 없다"
    pages = dict(re.findall(r'\b([a-z]+):\s*"([a-z/-]+)"', m.group(1)))
    assert pages, "PAGES에서 항목을 읽지 못했다"
    return pages


def test_docs_pages_cover_every_sidebar_tab_except_about():
    """사이드바 data-tab 집합 − {about} == PAGES 키 집합 — 탭이 늘면 매핑을 강제한다."""
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    tabs = set(re.findall(r'class="nav-btn[^"]*" data-tab="([a-z]+)"', html))
    assert "about" in tabs
    assert set(_docs_pages()) == tabs - {"about"}


def test_docs_pages_point_to_existing_manual_files():
    """매핑 값은 docs/manual/{ko,en}/<page>.md 로 실제 존재해야 한다(깃북 경로 = 파일 경로)."""
    for tab, page in _docs_pages().items():
        for lang in ("ko", "en"):
            path = os.path.join(MANUAL, lang, *page.split("/")) + ".md"
            assert os.path.isfile(path), f"{tab}: {lang}/{page}.md 없음"


def test_docs_link_wiring():
    """index.html 링크 요소·main.js 배선·사이트 주소가 클라이언트 GuideSource와 같은지."""
    src = _read("docs.js")
    for needle in ('const SITE = "https://melissa-industry.gitbook.io/openmascotai"',
                   "export function siteUrl", "export function pageUrl", "export function install",
                   '"oma:tab-shown"', '"docs-link"', '"about-manual-link"'):
        assert needle in src, f"{needle} 누락"
    assert "t(" not in re.sub(r"//[^\n]*", "", src), "docs.js는 문구를 만들지 않는다(t() 금지)"
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    for needle in ('id="docs-link"', 'id="about-manual-link"', 'target="_blank" rel="noopener"'):
        assert needle in html, f"{needle} 누락"
    main = _read("main.js")
    assert 'from "./docs.js"' in main and "docs.install()" in main
    with open(CLIENT_GUIDE_SOURCE, encoding="utf-8") as f:
        cs = f.read()
    m = re.search(r'SiteBase = "([^"]+)"', cs)
    assert m and m.group(1) == "https://melissa-industry.gitbook.io/openmascotai"
```

- [ ] **Step 2: 괄호 균형 가드 목록에 `docs.js` 추가**

`test_js_modules_have_balanced_brackets`의 `for rel in (…)` 튜플에서 `"api.js", "dirty.js", "main.js",` 뒤에 `"docs.js",`를 넣는다.

```python
    for rel in ("api.js", "dirty.js", "docs.js", "main.js", "tabs/character.js", "tabs/library.js", "tabs/llm.js",
```

- [ ] **Step 3: 실패 확인**

Run (in `OpenMascotAI_Server`):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/manager/test_web_ui_static.py -q -k "docs"
```
Expected: 3건 FAIL — `FileNotFoundError: … docs.js` (아직 없음). `test_js_modules_have_balanced_brackets`도 같은 이유로 FAIL.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "test(web): 탭별 설명서 링크 계약 테스트(실패 상태)"
```

---

### Task 2: docs.js 작성

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/docs.js`

- [ ] **Step 1: 모듈 작성**

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/docs.js
// 탭별 설명서 링크(스펙 2026-09-22 web-manual-links) — 사이드바 #docs-link의 href를 활성 탭에 맞는
// 깃북 페이지(한/영)로 맞추고, About 탭의 #about-manual-link도 현재 언어의 사이트로 채운다.
// 문구는 index.html의 정적 텍스트(localizeDom이 번역)라 여기서는 만들지 않는다. 탭 모듈을 import하지 않는다.
// EN: Per-tab manual link — keeps the sidebar #docs-link pointing at the GitBook page (ko/en) for the
//     active tab and fixes the About tab's manual link for the current language. No text is built here.
// ──────────────────────────────────────────────────────────────────────────────
import { language } from "./i18n.js";

// 깃북 사이트 — 클라이언트 GuideSource.SiteBase와 같은 값(테스트가 대조한다). 영어판은 /en.
const SITE = "https://melissa-industry.gitbook.io/openmascotai";

// 사이드바 data-tab → 깃북 페이지(파일 경로, 확장자 없음). 깃북이 실제 슬러그로 307 리다이렉트한다.
// about은 없다(About 탭에는 자체 링크가 있다). 탭이 늘면 test_docs_pages_cover_every_sidebar_tab_except_about이 잡는다.
export const PAGES = {
  monitoring: "server/monitoring",
  llm: "server/llm",
  ttsfilter: "server/tts-filter-rag",
  asr: "server/asr",
  library: "server/library",
  character: "server/character",
  memory: "server/memory",
  sql: "server/maintenance",
  update: "server/maintenance",
};

/** 현재 언어의 깃북 사이트 루트. "en"이면 /en, 그 외는 한국어. */
export function siteUrl(lang) {
  return lang === "en" ? SITE + "/en" : SITE;
}

/** 탭의 깃북 페이지 URL. 매핑이 없으면 null. */
export function pageUrl(tab, lang) {
  const page = PAGES[tab];
  return page ? siteUrl(lang) + "/" + page : null;
}

/** #docs-link를 탭에 맞춘다 — 매핑이 없으면 숨긴다. */
function applyTab(tab) {
  const a = document.getElementById("docs-link");
  if (!a) return;
  const url = pageUrl(tab, language());
  a.classList.toggle("hidden", !url);
  if (url) a.href = url;
}

/** 지금 활성인 사이드바 탭 이름(부팅 직후는 index.html의 .active 버튼). */
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
  return btn ? btn.dataset.tab : "";
}

/** 부팅 끝에 한 번 — 현재 탭으로 맞추고 탭 전환 이벤트를 구독한다. About 링크도 언어에 맞춘다. */
export function install() {
  const about = document.getElementById("about-manual-link");
  if (about) about.href = siteUrl(language());
  applyTab(activeTab());
  window.addEventListener("oma:tab-shown", (e) => applyTab(e.detail && e.detail.tab));
}
```

- [ ] **Step 2: 테스트 재실행**

Run (in `OpenMascotAI_Server`):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/manager/test_web_ui_static.py -q -k "docs or balanced"
```
Expected: `test_docs_pages_cover_every_sidebar_tab_except_about` PASS, `test_docs_pages_point_to_existing_manual_files` PASS, `test_js_modules_have_balanced_brackets` PASS, `test_docs_link_wiring` **FAIL**(index.html·main.js 배선 아직 없음: `id="docs-link" 누락`).

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/docs.js
git commit -m "feat(web): docs.js — 탭별 깃북 페이지 매핑·URL·링크 배선"
```

---

### Task 3: index.html·CSS·main.js 배선

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (사이드바 `.nav-spacer` 앞, About "사용설명서" 링크)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.lang-toggle` 블록 앞)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, `boot()` 끝)

- [ ] **Step 1: index.html 사이드바에 링크 추가**

`<button class="nav-btn" data-tab="about">About Me</button>` 줄과 `<div class="nav-spacer"></div>` 줄 사이에 넣는다.

```html
    <!-- 탭별 설명서 링크 — href는 js/docs.js가 활성 탭·언어에 맞춰 채운다(About 탭에서는 숨김) -->
    <a id="docs-link" class="docs-link hidden" href="https://melissa-industry.gitbook.io/openmascotai"
       target="_blank" rel="noopener" title="현재 탭의 설명서를 새 창에서 엽니다">이 탭 설명서 ↗</a>
```

- [ ] **Step 2: About 탭 "사용설명서" 링크에 id 부여**

기존
```html
          <a href="https://melissa-industry.gitbook.io/openmascotai" target="_blank" rel="noopener"
             style="font-size:18px;font-weight:600">사용설명서</a>
```
를
```html
          <a id="about-manual-link" href="https://melissa-industry.gitbook.io/openmascotai" target="_blank" rel="noopener"
             style="font-size:18px;font-weight:600">사용설명서</a>
```
로. 정적 href는 한국어 사이트 그대로 둔다(JS 실패 시 폴백).

- [ ] **Step 3: CSS 추가**

`style.css`의 `.lang-toggle {` 블록 바로 앞에 넣는다.

```css
/* 탭별 설명서 링크(사이드바) — 언어 토글과 같은 톤의 작은 링크. hidden은 About 탭. */
.docs-link {
  display: block;
  margin-bottom: 8px;
  padding: 7px 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  color: var(--muted);
  font-size: 12px;
  text-decoration: none;
}
.docs-link:hover { background: var(--panel-hi); color: var(--text); }
```

- [ ] **Step 4: main.js 배선**

import 묶음의 `import * as dirty from "./dirty.js";` 아래에:
```js
import * as docs from "./docs.js";
```
`boot()` 맨 앞, `await loadI18n();` 바로 다음(설정 조회보다 먼저 — 조회가 실패해도 링크는 산다):
```js
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
```

- [ ] **Step 5: 테스트 전체 실행**

Run (in `OpenMascotAI_Server`):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/manager/test_web_ui_static.py -q
```
Expected: 전부 PASS(기존 + 신규 3).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/main.js
git commit -m "feat(web): 사이드바 '이 탭 설명서' 링크·About 설명서 링크 언어 분기"
```

---

### Task 4: i18n 번역·게이트

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구로)

- [ ] **Step 1: 새 키 동기화 + 누락 확인**

Run (저장소 루트):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe scripts/i18n/i18n_scan.py sync
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe scripts/i18n/i18n_scan.py missing web
```
Expected: `missing web` 출력에 두 키 — `"이 탭 설명서 ↗"`, `"현재 탭의 설명서를 새 창에서 엽니다"`. (다른 키가 섞여 나오면 그것도 채운다.)

- [ ] **Step 2: 번역 파일 작성 후 채우기**

Write 도구로 스크래치패드에 `web_docs_i18n.json`을 만든다(heredoc 금지):
```json
{
  "이 탭 설명서 ↗": "Open manual for this tab ↗",
  "현재 탭의 설명서를 새 창에서 엽니다": "Opens the manual page for the current tab in a new window"
}
```
Run (저장소 루트):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe scripts/i18n/i18n_scan.py fill web <스크래치패드>/web_docs_i18n.json
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe scripts/i18n/i18n_scan.py report
```
Expected: `report`가 `OK`(pending 0).

- [ ] **Step 3: i18n 게이트**

Run (저장소 루트):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest scripts/i18n -q
```
Expected: `44 passed`.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "i18n(web): 탭별 설명서 링크 문구 영어 번역"
```

---

### Task 5: 서버 전체 테스트·브라우저 스모크

**Files:** 없음(검증만)

- [ ] **Step 1: 서버 pytest 전체**

Run (in `OpenMascotAI_Server`):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest -q -p no:cacheprovider
```
Expected: 전부 PASS(기준선 2498 + 3). `test_supervisor` 2건은 main에서 이미 실패 중이면 그대로 보고(메모리 `tts-warmup-background-2026-09-09`).

- [ ] **Step 2: 관리 서버 띄워 정적 확인**

Run (in `OpenMascotAI_Server`, 백그라운드):
```
C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe scripts/docs/run_manager.py --port 3990
```
그 뒤 curl로:
```
curl -s http://127.0.0.1:3990/js/docs.js | head -5
curl -s http://127.0.0.1:3990/ | grep -c 'id="docs-link"'
```
Expected: docs.js가 200으로 서빙되고 index에 링크가 1개.

- [ ] **Step 3: 브라우저 스모크(playwright, uv+chromium-1208 경로 — 메모리 `gpu-slots-dynamic-2026-09-11`)**

스크래치패드에 `smoke_docs_link.py`를 Write로 만들어 실행한다:
```python
from playwright.sync_api import sync_playwright

TABS = ["monitoring", "llm", "ttsfilter", "asr", "library", "character", "memory", "sql", "update", "about"]
with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_page()
    pg.goto("http://127.0.0.1:3990/")
    pg.wait_for_selector("#tab-monitoring .card")
    for tab in TABS:
        pg.click(f'.nav-btn[data-tab="{tab}"]')
        a = pg.locator("#docs-link")
        hidden = a.evaluate("e => e.classList.contains('hidden')")
        print(tab, "hidden" if hidden else a.get_attribute("href"))
    print("about-manual:", pg.locator("#about-manual-link").get_attribute("href"))
    b.close()
```
Expected 출력(한국어 UI 기준):
```
monitoring https://melissa-industry.gitbook.io/openmascotai/server/monitoring
llm https://melissa-industry.gitbook.io/openmascotai/server/llm
ttsfilter https://melissa-industry.gitbook.io/openmascotai/server/tts-filter-rag
asr https://melissa-industry.gitbook.io/openmascotai/server/asr
library https://melissa-industry.gitbook.io/openmascotai/server/library
character https://melissa-industry.gitbook.io/openmascotai/server/character
memory https://melissa-industry.gitbook.io/openmascotai/server/memory
sql https://melissa-industry.gitbook.io/openmascotai/server/maintenance
update https://melissa-industry.gitbook.io/openmascotai/server/maintenance
about hidden
about-manual: https://melissa-industry.gitbook.io/openmascotai
```
영어 확인: `PUT /api/ui-language {"language":"en"}` 뒤 새로고침하면 전부 `/openmascotai/en/server/…`, About 링크 `/openmascotai/en`. 확인 후 `ko`로 되돌린다(ui_prefs.json이 바뀌므로).

- [ ] **Step 4: 관리 서버 종료, 스펙 상태 갱신, 커밋**

스펙 `docs/superpowers/specs/2026-09-22-web-manual-links-design.md`의 "상태" 줄을 `구현 완료(날짜) — pytest N·i18n 44·스모크 OK, 사용자 브라우저 실측 대기`로 바꾼다.

```bash
git add docs/superpowers/specs/2026-09-22-web-manual-links-design.md
git commit -m "docs(spec): 웹 설명서 링크 구현 완료 상태 기록"
```

---

## 자기 점검

- 스펙 §2 URL 규칙 → Task 2 `siteUrl`/`pageUrl`. §3 매핑·내보내기 → Task 2. §4 위치·모양 → Task 3. §5 i18n → Task 4. §6 About 링크 → Task 2 `install` + Task 3 Step 2. §7 검증 → Task 1(계약)·Task 4(게이트)·Task 5(스모크). §8 범위 밖은 어느 태스크도 건드리지 않는다.
- 이름 일치: `PAGES`·`siteUrl`·`pageUrl`·`install`·`docs-link`·`about-manual-link`·`oma:tab-shown`이 Task 1 테스트와 Task 2·3 코드에서 같다.
- `test_docs_link_wiring`의 `'target="_blank" rel="noopener"'`는 About의 기존 링크에도 있으므로 새 링크가 그 형식을 따르는지는 `id="docs-link"` 줄의 형식을 사람이 본다(계약 테스트는 존재만 본다).
