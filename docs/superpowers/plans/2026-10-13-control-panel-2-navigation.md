# 관리 패널 사용자 중심 UI 2단계 — 탭 구성(사이드바 묶음·새 탭 '기기 연결'·'기록·진단'·탭 합치기) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 사이드바를 스펙의 탭 구성(홈 · [캐릭터] 캐릭터·기억 · [대화] 대화 모델·목소리·듣기 · [관리] 다운로드·기기 연결·데이터·업데이트·정보 · [고급] 기록·진단)으로 바꾸고, 지금 있는 기능을 동작 그대로 새 자리로 옮긴다. 탭 안 화면(쉬운 이름·기본/고급 표시)·홈 다시 짜기·저장 방식은 바꾸지 않는다(3~7단계).

**Architecture:** 기존 탭 id(`monitoring`·`llm`·`ttsfilter`·`library`·`character`·`memory`·`sql`·`update`·`about`)는 그대로 두고 사이드바 순서·이름·묶음 머리글(`.nav-cap`)만 바꾼다. 새 탭 모듈 둘을 만든다 — `js/tabs/logs.js`('기록·진단', 사이드바 버튼에 `data-level="advanced"`라 '고급 설정 보기'를 켰을 때만 보인다)가 로그 두 창·`appendLog`·진단 로그 파일·GPU/API 사용량·웹 검색 시험을 맡고, `js/tabs/devices.js`('기기 연결')가 다른 기기 접속 카드(`js/tabs/devices/remote.js`로 옮김)와 그 설정 키 계약·연결된 기기 목록을 맡는다. 로컬/API 전환·저사양은 `js/tabs/llm/provider_mode.js`, 웹 검색 사용은 `js/tabs/llm/web_search.js`로 대화 모델 탭에 들어가고(이벤트·저장 흐름은 그대로), 음성 인식(`js/tabs/asr.js`)은 '목소리·듣기' 탭 안 자기 자리(`#asr-root`)에 그린다. `main.js`는 모듈 이름 → 사이드바 탭 표(`NAV_OF = { asr: "ttsfilter" }`)로 탭 점·막힌 칸 옮기기·초기화 실패 카드를 찾는다. 탭 모듈은 여전히 `main.js`를 import하지 않고, 모니터링이 `logs.js`를 import하므로 '기록·진단' 탭의 진단 버튼은 window 이벤트로 모니터링에 넘긴다. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §2·§4-1·§4-4·§4-9·§12-2.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 — 파일을 글로 읽는다), Python(`scripts/docs`·`scripts/i18n`), playwright(`uv run --with playwright`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **1단계 계획(`docs/superpowers/plans/2026-10-13-control-panel-1-foundation.md`)이 끝난 뒤에 시작한다** — `js/levels.js`·`js/view.js`·사이드바 `#view-btn`·CSS `body:not(.show-advanced) [data-level="advanced"] { display: none !important; }`·`main.js`의 `oma:view-changed` 처리·주소창 `?view=`/`?lang=`·`scripts/ui/collect_panel.py`가 있어야 한다. Task 1~3은 이미 들어갔다 — Task 1 = 5ef10ca6, 그 뒤 이름 import 검사 테스트(`test_js_named_imports_resolve_to_exports`, aec843cd — 이후 웹 계약 테스트 수는 이 계획 처음 판보다 1 많다), Task 2 = 34423e98 + 검토 보강 ec937854('기록·진단'을 열 때 로그창을 맨 아래로·테스트 단언 보강·CSS 주석), Task 3 = 0765dc8c + 검토 보강 cc437e95·bbc548ef(알림 글 풍선 `syncHint`·보기 전환에 따라가기, 촬영은 `js/view.js` `setAdvanced`로 고급 보기를 켜고 지정 창인지 확인, 테스트 단언·설명). 검토 보강은 Task 2·3 본문에 넣어 두었다 — 1단계 끝 03a03fe2에 이름 import 검사 테스트를 더하고 Task 1~3을 적용하면 bbc548ef와 바이트까지 같다. Task 4부터의 '바꾸기 전' 글은 bbc548ef를 `git archive`로 꺼낸 복사본에 Task 4부터 차례로 적용하며, 각 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다 — Task마다 웹 계약 테스트·번역 게이트가 통과하고, 관리 서버를 띄워 브라우저로 모든 탭이 오류 없이 열리는 것까지 확인했다. 찾을 수 없으면 짐작해 고치지 말고 멈춰서 보고한다(bbc548ef 뒤에 그 파일이 바뀌었을 수 있다).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다.
- 웹 계약 테스트는 `OpenMascotAI_Server` 폴더에서 `$PY -m pytest tests/manager/test_web_ui_static.py -q`, 스크립트 테스트는 저장소 루트에서 `$PY -m pytest scripts/i18n -q`·`$PY -m pytest scripts/docs -q`.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 상수로 두는 문구는 `// loc-key`를 단다. `index.html`의 한국어 글·`title`은 번역 표(`Ui/web/i18n/en.json`)에 영어가 있어야 한다. 한국어 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞추고(`sync` → 채움 파일 → `fill web` → `missing web`이 `[]`) 저장소 루트에서 `$PY -m pytest scripts/i18n -q`가 `44 passed`여야 한다. 문구를 옮기기만 하는 Task는 표가 바뀌지 않는다(그래도 게이트는 돌린다).
- 한국어가 든 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로 고치고 heredoc을 쓰지 않는다. 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않고, 이미 `\u0001`이 든 줄(`js/tabs/monitoring.js`의 `renderClients` 안 `const sig = …` 줄, `js/i18n.js`의 `keyOf`)은 old_string에 넣지 않는다(아래 앵커는 모두 그 줄을 피한다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- 웹 JS는 Node 없이 정적 계약 테스트(`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`)로만 지킨다. 새 모듈은 그 파일의 괄호 균형 목록(`test_js_modules_have_balanced_brackets`)에 넣는다 — 각 Task에 그 Edit가 있다. 상대 import 경로는 `test_js_relative_imports_resolve`가 실제 파일과 대조한다. 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 볼 수 있다 — `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 탭 id 정책: 기존 `data-tab`·`#tab-<id>`는 그대로, 새 탭은 `devices`·`logs`, `asr`는 사이드바에서 없앤다. 옮기는 칸의 DOM id는 다른 코드·CSS·테스트가 쓰므로 그대로 둔다(`mon-sys-*`·`mon-llm-*`·`log-system`·`log-llm`·`mon-diag-log*`·`mon-gpu-*`·`mon-usage*`·`mon-allow-remote`·`mon-*-host`·`mon-token-*`). 이름을 바꾸는 것은 대화 모델 탭으로 가는 전환 칸(`mon-mode-*` → `llm-mode-*`, `mon-vram-presets`·`mon-low-vram`·`mon-vram-restore` → `llm-…`)과 '기록·진단'으로 가는 웹 검색 시험(`tf-rag-*` → `logs-rag-*`)뿐이다(쓰는 곳을 모두 같은 Task에서 고친다).
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task의 파일만 적는다.
- 커밋 메시지 끝에 `Co-Authored-By:` 한 줄 — 아래 예시의 모델 이름(`Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/index.html` | 사이드바 순서·이름·묶음 머리글(`.nav-cap`), `#tab-devices`·`#tab-logs` 구역, 목소리·듣기 구역 안 `#ttsfilter-root`·`#asr-root`, `asr` 버튼·구역 삭제 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | `.nav-cap`, 저사양 묶음 id 변경(`#llm-vram-presets`) |
| `OpenMascotAI_Server/Ui/web/js/clipboard.js` (새) | 클립보드 도우미 `copyText` — 로그창 복사·진단 정보 복사가 함께 쓴다 |
| `OpenMascotAI_Server/Ui/web/js/client_list.js` (새) | 접속 기기 표시 규칙(이름·종류·접속 시간) — 홈 "접속:" 줄과 기기 연결 탭이 함께 쓴다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs.js` (새) | '기록·진단' 탭 — 로그 두 창·`appendLog`·진단 버튼(이벤트)·웹 검색 시험 |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js` (새) | [진단 로그 파일] 칸(바로 저장) — `monitoring/panel_prefs.js`에서 옮김 |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js` (새) | GPU 사용량·API 사용량 카드 — `monitoring.js`에서 옮김 |
| `OpenMascotAI_Server/Ui/web/js/tabs/devices.js` (새) | '기기 연결' 탭 — 다른 기기 접속 카드 계약 + 연결된 기기 목록 |
| `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` (옮김) | `js/tabs/monitoring/remote.js`를 `git mv` — 내용은 머리 주석만 바뀐다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` (새) | 대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' — 로컬/API 토글·저사양·원래대로 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js` (새) | 대화 모델 탭 '대화 기능' 카드 — 웹 검색 사용(`CHAT_WEB_TOOLS`) |
| `OpenMascotAI_Server/Ui/web/js/main.js` | 탭 등록부(`logs` 맨 앞·`devices`), `report`·저장 결과가 `logs.appendLog`, 숨은 탭은 열지 않음, `NAV_OF`, 사이드바 문맥 번역 |
| `OpenMascotAI_Server/Ui/web/js/notice.js` | 결과 알림 글 클릭 → '기록·진단'(보일 때만, 아니면 모니터링) |
| `OpenMascotAI_Server/Ui/web/js/docs.js` | `PAGES`에 `devices`·`logs`(→ `server/monitoring`), `asr` 삭제 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` | 로그·GPU·API 사용량·다른 기기 접속·로컬/API 전환·저사양을 내보내고, 진단 버튼 이벤트를 받는다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` | 자동 시작 두 칸만 남긴다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js` | `openBundlePreview({ button })` — 누른 버튼을 잠근다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | 맨 위 카드·'대화 기능' 카드를 넣고 `CHAT_WEB_TOOLS`를 싣는다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`·`llm/gpu.js` | 옮긴 [로컬]/[API]를 가리키는 안내 문구 |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` | 웹 검색 카드·RAG 테스트를 내보내고 `#ttsfilter-root`에 그린다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/asr.js` | `#asr-root`(목소리·듣기 탭 안)에 그린다 |
| `appendLog`를 쓰는 탭 모듈 12개 | import를 `monitoring.js` → `logs.js`로 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 8개 + 옮긴 구조에 맞춘 기존 테스트 |
| `scripts/docs/shoot_server.py`·`scripts/docs/test_shoot_server.py` | 촬영 탭 목록을 사이드바와 맞추고, 고급 전용 탭은 그 장면에서만 보이게 |

---

### Task 1: 공용 도우미 두 개 — `clipboard.js`·`client_list.js`

로그창 [복사](2단계에서 '기록·진단' 탭으로 감)와 [진단 정보 복사](모니터링에 남음)가 같은 클립보드 도우미를 쓰고, 홈의 "접속:" 줄과 새 '기기 연결' 탭이 같은 기기 표시 규칙을 쓰게 된다. 탭 모듈끼리 서로 import하지 않도록 둘 다 탭 밖 공용 모듈로 뺀다. 화면은 바뀌지 않는다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/clipboard.js`
- Create: `OpenMascotAI_Server/Ui/web/js/client_list.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (import 두 줄, 접속 기기 표시 함수 셋·`copyText` 삭제)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_shared_clipboard_and_client_list_helpers():
    """관리 패널 2단계(스펙 2026-10-13 control-panel-ui §12-2) 준비 — 로그창 [복사]·[진단 정보 복사]가 함께 쓰는 클립보드 도우미와
    접속한 기기 표시 규칙(이름·종류·접속 시간)을 탭 밖 공용 모듈로 뺀다. 탭 모듈을 import하지 않아 어느 탭이든 쓸 수 있다."""
    clip = _read("clipboard.js")
    assert "export async function copyText(" in clip and 't("클립보드에 넣지 못했습니다")' in clip
    cl = _read("client_list.js")
    for fn in ("export function connectedAgoText(", "export function clientKindLabel(", "export function clientDisplayName("):
        assert fn in cl, f"client_list.js: {fn} 누락"
    for rel in ("clipboard.js", "client_list.js"):
        assert 'from "./tabs/' not in _read(rel), f"{rel}는 탭 모듈을 import하지 않는다"
    mon = _read("tabs/monitoring.js")
    assert 'from "../client_list.js"' in mon
    for gone in ("async function copyText(", "function connectedAgoText(", "function clientKindLabel(",
                 "function clientDisplayName("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 공용 모듈로 옮겼다"
```

같은 파일의 기존 테스트 둘을 새 자리에 맞춘다. `test_monitoring_lists_connected_clients_under_the_lamps`:

바꾸기 전:
```python
    assert 't("이 컴퓨터")' in _fn_body(mon, "function clientDisplayName(")
    assert 't("글래스")' in _fn_body(mon, "function clientKindLabel(")
    ago = _fn_body(mon, "function connectedAgoText(")
    assert 't("방금 접속")' in ago and 't("{0}분 전 접속"' in ago and 't("{0}시간 전 접속"' in ago and 't("{0}일 전 접속"' in ago
    assert "clientsSig" in rc and "replaceChildren" in rc                     # 서명이 같으면 다시 안 그린다(풍선 유지)
    for fn in ("function renderClients(", "function clientDisplayName("):
        assert "client_id" not in _fn_body(mon, fn)                             # 기기 고유 식별자는 절대 그리지 않는다
```
바꾼 뒤:
```python
    cl = _read("client_list.js")                                               # 표시 규칙은 기기 연결 탭과 함께 쓴다(2단계)
    assert 't("이 컴퓨터")' in _fn_body(cl, "export function clientDisplayName(")
    assert 't("글래스")' in _fn_body(cl, "export function clientKindLabel(")
    ago = _fn_body(cl, "export function connectedAgoText(")
    assert 't("방금 접속")' in ago and 't("{0}분 전 접속"' in ago and 't("{0}시간 전 접속"' in ago and 't("{0}일 전 접속"' in ago
    assert "clientsSig" in rc and "replaceChildren" in rc                     # 서명이 같으면 다시 안 그린다(풍선 유지)
    assert "client_id" not in rc                                               # 기기 고유 식별자는 절대 그리지 않는다
    assert "client_id" not in _fn_body(cl, "export function clientDisplayName(")
```

`test_log_tools_and_diagnostics_copy_without_secrets`:

바꾸기 전:
```python
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'id="mon-diag-copy"', "navigator.clipboard.writeText", 'document.execCommand("copy")'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```
바꾼 뒤:
```python
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'id="mon-diag-copy"', 'from "../clipboard.js"'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    clip = _read("clipboard.js")                                                # 클립보드 도우미는 공용 모듈(2단계)
    assert "navigator.clipboard.writeText" in clip and 'document.execCommand("copy")' in clip
```

괄호 균형 목록에 새 모듈 둘을 넣는다.

바꾸기 전:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js", "view.js",
```
바꾼 뒤:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js", "view.js",
                "clipboard.js", "client_list.js",
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k "shared_clipboard or connected_clients or diagnostics_copy or balanced"`
Expected: FAIL — `4 failed`: 새 테스트·괄호 균형·접속 기기 테스트는 `FileNotFoundError`(`clipboard.js`·`client_list.js` 없음), 로그 도구 테스트는 `AssertionError`(`monitoring.js`에 `from "../clipboard.js"` 없음)

- [ ] **Step 3: `clipboard.js` 작성**

`OpenMascotAI_Server/Ui/web/js/clipboard.js`를 아래 내용으로 만든다(Write 도구). 본문은 `monitoring.js`의 `copyText`를 그대로 옮긴 것이다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/clipboard.js
// 클립보드에 글 넣기 — navigator.clipboard가 막혀 있으면(pywebview 일부·보안 문맥이 아닌 창) 숨긴 textarea + execCommand("copy")로.
// 부르는 곳: tabs/monitoring.js([진단 정보 복사]), tabs/logs.js(로그창 [복사] — 2단계). 탭 모듈을 import하지 않는다.
// EN: Copies text to the clipboard with an execCommand fallback. Shared by "copy diagnostics" and the log panes' copy buttons.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 클립보드에 글을 넣는다 — navigator.clipboard가 막혀 있으면 숨긴 textarea + execCommand로. 둘 다 실패하면 던진다. */
export async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return;
  } catch (_) { /* 아래 대체 경로 */ }
  const ta = document.createElement("textarea");
  ta.value = text;
  ta.style.position = "fixed";
  ta.style.opacity = "0";
  document.body.appendChild(ta);
  ta.select();
  const ok = document.execCommand("copy");
  ta.remove();
  if (!ok) throw new Error(t("클립보드에 넣지 못했습니다"));
}
```

- [ ] **Step 4: `client_list.js` 작성**

`OpenMascotAI_Server/Ui/web/js/client_list.js`를 아래 내용으로 만든다(Write 도구). 세 함수는 `monitoring.js`에서 그대로 옮기고 `export`만 붙였다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_list.js
// 접속한 기기 표시 규칙(스펙 2026-10-13 connected-clients-list) — GET /api/server/runtime의 client_list 항목
// {name, kind, host, local, age_sec}를 사람 말로 바꾼다. 기기가 보낸 이름은 사용자 데이터라 부르는 쪽이 textContent·title로만 넣는다.
// 부르는 곳: tabs/monitoring.js(상태 카드 "접속:" 줄), tabs/devices.js('연결된 기기' 카드 — 2단계). 탭 모듈을 import하지 않는다.
// EN: Display rules for connected clients (name, kind, "connected … ago") shared by the monitoring "Connected:" line and the
//     devices tab. Callers must insert device names as text only.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 접속 시간 문구 — age_sec(초)를 방금/N분 전/N시간 전/N일 전으로. */
export function connectedAgoText(sec) {
  const s = Math.max(0, Number(sec) || 0);
  if (s < 60) return t("방금 접속");
  if (s < 3600) return t("{0}분 전 접속", Math.floor(s / 60));
  if (s < 86400) return t("{0}시간 전 접속", Math.floor(s / 3600));
  return t("{0}일 전 접속", Math.floor(s / 86400));
}

/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 글래스, 그 밖은 알 수 없는 기기. */
export function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("글래스");
  return t("알 수 없는 기기");
}

/** 표시 이름 — 기기가 보낸 이름, 없으면 글래스는 "글래스"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(부르는 쪽이 정규화). */
export function clientDisplayName(c) {
  let name = (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("글래스") : (c.host || t("알 수 없는 기기"));
  if (c.local) name += ` (${t("이 컴퓨터")})`;
  return name;
}
```

- [ ] **Step 5: `monitoring.js`가 공용 모듈을 쓰게 하기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`에 Edit 세 번.

(1) import — 

바꾸기 전:
```js
import { on } from "../ws.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../gpu_util.js";
```
바꾼 뒤:
```js
import { on } from "../ws.js";
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { copyText } from "../clipboard.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../gpu_util.js";
```

(2) 접속 기기 표시 함수 셋을 지운다(`renderClients`는 그대로 둔다) —

바꾸기 전:
```js
// ── 접속 기기 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────────
/** 접속 시간 문구 — age_sec(초)를 방금/N분 전/N시간 전/N일 전으로. */
function connectedAgoText(sec) {
  const s = Math.max(0, Number(sec) || 0);
  if (s < 60) return t("방금 접속");
  if (s < 3600) return t("{0}분 전 접속", Math.floor(s / 60));
  if (s < 86400) return t("{0}시간 전 접속", Math.floor(s / 3600));
  return t("{0}일 전 접속", Math.floor(s / 86400));
}

/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 글래스, 그 밖은 알 수 없는 기기. */
function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("글래스");
  return t("알 수 없는 기기");
}

/** 표시 이름 — 기기가 보낸 이름, 없으면 글래스는 "글래스"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(renderClients가 정규화). */
function clientDisplayName(c) {
  let name = (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("글래스") : (c.host || t("알 수 없는 기기"));
  if (c.local) name += ` (${t("이 컴퓨터")})`;
  return name;
}
```
바꾼 뒤:
```js
// ── 접속 기기 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────────
// 이름·종류·접속 시간 문구는 client_list.js(기기 연결 탭과 같은 규칙)
```

(3) `copyText`를 지운다(`copyPane`·`copyDiagnostics`는 import한 것을 쓴다) —

바꾸기 전:
```js
/** 클립보드에 글을 넣는다 — navigator.clipboard가 막혀 있으면 숨긴 textarea + execCommand로. 둘 다 실패하면 던진다. */
async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return;
  } catch (_) { /* 아래 대체 경로 */ }
  const ta = document.createElement("textarea");
  ta.value = text;
  ta.style.position = "fixed";
  ta.style.opacity = "0";
  document.body.appendChild(ta);
  ta.select();
  const ok = document.execCommand("copy");
  ta.remove();
  if (!ok) throw new Error(t("클립보드에 넣지 못했습니다"));
}

/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
```
바꾼 뒤:
```js
/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
```

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `103 passed`(1단계 끝 102 + 새 1)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`(문구는 옮기기만 했다 — 표 변경 없음)

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/clipboard.js OpenMascotAI_Server/Ui/web/js/client_list.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "refactor(web): 클립보드 도우미·접속 기기 표시 규칙을 공용 모듈로(clipboard.js·client_list.js) — 2단계 탭 이동 준비

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: '기록·진단' 탭 — 로그 두 창·진단 로그 파일·`appendLog` 이사

고급 전용 탭 `logs`를 만들고(사이드바 버튼과 '고급' 묶음 이름에 `data-level="advanced"`), 모니터링의 System 로그·LLM 로그 카드와 그 도구(진단 로그 파일·경고·오류만·복사·비우기)를 옮긴다. `appendLog`는 `logs.js`가 내보내고 `main.js`와 탭 모듈 12개가 그것을 import한다. `logs`는 탭 등록부 맨 앞이라 다른 탭이 안내를 남기기 전에 로그창이 생긴다. 숨은 탭(`display: none`)에서는 로그창이 꼬리를 따라가지 못하므로 '기록·진단'을 열 때(`oma:tab-shown`) 두 창을 맨 아래로 내린다. WS 로그 구독(`on("log")`·`on("reconnect")`)의 주인은 `logs.js` 하나이고, `logs.js`·`logs/diag_log.js`는 모니터링을, 탭 모듈은 `main.js`를 import하지 않는다(테스트가 지킨다). 버튼이 숨은 탭(고급 끔)은 `showTab`이 열지 않고 `false`를 돌려준다 — `showTab`을 거치는 새로 읽은 뒤 복귀(`boot`)·적용을 막은 칸으로 옮기기(`blockedByInvalidFields`, 이때는 칸도 펼치지 않는다)가 숨은 탭을 가리켜도 지금 탭에 머문다. 줄 문구·DOM id는 그대로다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/logs.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js`
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (사이드바 '고급' 묶음·`logs` 버튼, `#tab-logs`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.nav-cap`, '경고·오류만' 규칙 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import·등록부·`appendLog` 네 곳·`showTab`·`blockedByInvalidFields`)
- Modify: `OpenMascotAI_Server/Ui/web/js/docs.js` (`PAGES.logs`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (로그 카드·배선·함수 삭제, `appendLog` import)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` (진단 로그 파일 부분 삭제)
- Modify: `appendLog`를 쓰는 탭 모듈 12개(import 줄과 log() 래퍼 설명)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_logs_tab_owns_the_log_panes():
    """'기록·진단' 탭(스펙 2026-10-13 control-panel-ui §2·§4-9) — 고급 전용(사이드바 버튼·'고급' 묶음 이름에 data-level="advanced"),
    System·LLM 로그 두 창과 [진단 로그 파일]을 모니터링에서 옮겨 온다. appendLog는 logs.js가 내보내고 다른 탭·main.js는 그것을
    import한다. 다른 탭이 안내를 남기기 전에 창이 있도록 탭 등록부 맨 앞이고, 숨은 탭(고급 끔)은 showTab이 열지 않는다."""
    html = _index_html()
    assert '<button class="nav-btn" data-tab="logs" data-level="advanced">' in html
    cap = '<div class="nav-cap" data-level="advanced">'
    assert cap in html and html.index(cap) < html.index('data-tab="logs"'), "'고급' 묶음 이름이 탭 버튼 바로 위"
    assert '<section id="tab-logs" class="tab"></section>' in html
    assert re.search(r"\.nav-cap\s*\{", _read_css("style.css")), "묶음 이름 모양(.nav-cap)"
    logs = _read("tabs/logs.js")
    for needle in ('getElementById("tab-logs")', "export function appendLog(", 'on("log", appendLog)',
                   'on("reconnect", clearLogPanes)', "diagLog.toggleHtml()", "diagLog.init({ report })", "MAX_LOG_LINES",
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert '"oma:tab-shown"' in logs, "'기록·진단'을 열 때 두 창을 맨 아래로 — 숨은 탭(display:none)에서는 꼬리를 따라가지 못한다"
    diag = _read("tabs/logs/diag_log.js")
    for needle in ('"/api/diagnostics/log-file"', 'id="mon-diag-log"', "export function toggleHtml(", "export function init("):
        assert needle in diag, f"diag_log.js: {needle} 누락"
    mon = _read("tabs/monitoring.js")
    for gone in ("export function appendLog(", 'id="log-system"', 'id="log-llm"', "diagLogToggleHtml", "function copyPane("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기록·진단 탭으로 옮겼다"
    assert 'import { appendLog } from "./logs.js";' in mon
    for sub in ('on("log", appendLog)', 'on("reconnect", clearLogPanes)'):
        assert sub not in mon, f"monitoring.js에 {sub} 잔존 — WS 로그창 주인은 logs.js 하나(두 곳이 구독하면 줄이 두 번 붙는다)"
    main = _read("main.js")
    assert 'import * as logs from "./tabs/logs.js";' in main and "monitoring.appendLog" not in main
    assert main.count("logs.appendLog(") == 4, "report·설정 경고·저장 결과·적용 막힘"
    assert re.search(r"const tabs = \{ logs, ", main), "로그창이 먼저 생기게 탭 등록부 맨 앞"
    show = _fn_body(main, "function showTab(")
    assert "btn.getClientRects().length === 0" in show and "return false;" in show and "return true;" in show, \
        "숨은 고급 탭은 열지 않고, 열었는지를 돌려준다"
    assert show.index("getClientRects") < show.index('classList.remove("active")'), "숨김 판정이 DOM을 바꾸기 전 — 숨은 탭이면 아무것도 건드리지 않는다"
    blocked = _fn_body(main, "function blockedByInvalidFields(")
    assert "if (showTab(" in blocked and "&& problems[0].reveal) problems[0].reveal();" in blocked, "막힌 칸이 숨은 탭이면 펼치지 않는다"
    boot = main[main.index("async function boot()"):]
    assert boot.index("await view.load()") < boot.index("if (back && back.tab) showTab(back.tab);"), \
        "새로 읽은 뒤 복귀도 showTab(숨은 탭 막음)을 거치고, '고급 설정 보기'를 읽은 뒤라 숨김 판정이 맞다"
    for root, _dirs, names in os.walk(os.path.join(WEB, "tabs")):
        for n in names:
            if n.endswith(".js"):
                src = _read(os.path.relpath(os.path.join(root, n), WEB))
                assert not re.search(r'import \{ appendLog \} from "\.\.?/monitoring\.js"', src), f"{n}: appendLog는 logs.js에서"
                specs = re.findall(r'from\s+"([^"]+)"', src)
                assert not [s for s in specs if s.rsplit("/", 1)[-1] == "main.js"], f"{n}: 탭 모듈은 main.js를 import하지 않는다(의존은 한 방향)"
    for rel, src in (("tabs/logs.js", logs), ("tabs/logs/diag_log.js", diag)):
        specs = re.findall(r'from\s+"([^"]+)"', src)
        assert not [s for s in specs if "monitoring" in s], f"{rel}: monitoring을 import하지 않는다(monitoring.js가 logs.js를 import한다 — 순환 금지)"
    assert _docs_pages()["logs"] == "server/monitoring"
```

같은 파일의 기존 테스트를 옮긴 자리에 맞춘다. `test_tab_log_wrappers_notify_but_server_log_stream_does_not` — 설명 한 줄과 본문:

바꾸기 전:
```python
    """U1: 각 탭의 log() 래퍼가 알림으로 분기한다. 서버 WS 로그 핸들러(monitoring appendLog)는 알림을 띄우지 않는다."""
```
바꾼 뒤:
```python
    """U1: 각 탭의 log() 래퍼가 알림으로 분기한다. 서버 WS 로그 핸들러(logs.js appendLog — 2단계)는 알림을 띄우지 않는다."""
```

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    assert "notify(" not in _fn_body(mon, "export function appendLog("), "서버 로그 줄마다 알림이 뜨면 안 된다"
    assert 'on("log", appendLog)' in mon
```
바꾼 뒤:
```python
    logs = _read("tabs/logs.js")
    assert "notify(" not in _fn_body(logs, "export function appendLog("), "서버 로그 줄마다 알림이 뜨면 안 된다"
    assert 'on("log", appendLog)' in logs
```

`test_naming_is_unified`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    assert mon.count('t("비우기")') == 2 and 't("삭제", { ctx: "로그창" })' not in mon
```
바꾼 뒤:
```python
    logs = _read("tabs/logs.js")                                               # 로그창 [비우기]는 '기록·진단' 탭(2단계)
    assert logs.count('t("비우기")') == 2 and 't("삭제", { ctx: "로그창" })' not in logs
```

`test_log_tools_and_diagnostics_copy_without_secrets`(Task 1에서 고친 줄):

바꾸기 전:
```python
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'id="mon-diag-copy"', 'from "../clipboard.js"'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```
바꾼 뒤:
```python
    logs = _read("tabs/logs.js")                                               # 로그창 도구는 '기록·진단' 탭(2단계)
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert 'id="mon-diag-copy"' in mon and 'from "../clipboard.js"' in mon
```

`test_low_vram_restore_contracts` — 원래대로 핸들러를 자르는 끝 표지(로그창 배선이 빠진다):

바꾸기 전:
```python
    handler = mon[start:mon.index('getElementById("mon-sys-clear")', start)]
```
바꾼 뒤:
```python
    handler = mon[start:mon.index('getElementById("mon-diag-copy")', start)]
```

`test_w3_autostart_and_diagnostic_log_toggles_save_right_away` 전체:

바꾸기 전:
```python
def test_w3_autostart_and_diagnostic_log_toggles_save_right_away():
    """F11·D18: 모니터링 탭 — [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면 관리 패널 실행](등록 명령이 지금과 다르면
    다시 등록 안내 — 옮긴 설치·업데이트 전의 python.exe 등록)과 System 로그 카드의 [진단 로그 파일]은 [설정 적용]을 거치지 않고
    바로 저장하고, 실패하면 체크를 되돌린다."""
    prefs = _read("tabs/monitoring/panel_prefs.js")
    for needle in ('"/api/autostart"', 'id="mon-autostart-server"', 'id="mon-autostart-login"', 'id="mon-autostart-stale"',
                   "login_stale", "login_supported", '"/api/diagnostics/log-file"', 'id="mon-diag-log"'):
        assert needle in prefs, f"panel_prefs.js: {needle} 누락"
    stale = prefs[prefs.index('id="mon-autostart-stale"'):].split("</span>", 1)[0]
    assert "옮겼거나" in stale and "업데이트" in stale, "안내는 폴더 이동만이 아니라 업데이트(예전 python.exe 등록)도 말한다"
    for fn in ("async function saveAutostart(", "async function saveDiagLog("):
        body = _fn_body(prefs, fn)
        assert "catch" in body and ".checked = !" in body, f"{fn}: 저장 실패하면 체크를 되돌린다"
    mon = _read("tabs/monitoring.js")
    for needle in ("panelPrefs.autostartRowHtml()", "panelPrefs.diagLogToggleHtml()", "panelPrefs.init("):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```
바꾼 뒤:
```python
def test_w3_autostart_and_diagnostic_log_toggles_save_right_away():
    """F11·D18: 모니터링 탭 — [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면 관리 패널 실행](등록 명령이 지금과 다르면
    다시 등록 안내 — 옮긴 설치·업데이트 전의 python.exe 등록)과 '기록·진단' 탭 System 로그 카드의 [진단 로그 파일](2단계에서
    logs/diag_log.js로 옮김)은 [설정 적용]을 거치지 않고 바로 저장하고, 실패하면 체크를 되돌린다."""
    prefs = _read("tabs/monitoring/panel_prefs.js")
    for needle in ('"/api/autostart"', 'id="mon-autostart-server"', 'id="mon-autostart-login"', 'id="mon-autostart-stale"',
                   "login_stale", "login_supported"):
        assert needle in prefs, f"panel_prefs.js: {needle} 누락"
    stale = prefs[prefs.index('id="mon-autostart-stale"'):].split("</span>", 1)[0]
    assert "옮겼거나" in stale and "업데이트" in stale, "안내는 폴더 이동만이 아니라 업데이트(예전 python.exe 등록)도 말한다"
    assert "mon-diag-log" not in prefs, "진단 로그 파일은 logs/diag_log.js로 옮겼다"
    diag = _read("tabs/logs/diag_log.js")
    for needle in ('"/api/diagnostics/log-file"', 'id="mon-diag-log"'):
        assert needle in diag, f"diag_log.js: {needle} 누락"
    for src, fn in ((prefs, "async function saveAutostart("), (diag, "async function saveDiagLog(")):
        body = _fn_body(src, fn)
        assert "catch" in body and ".checked = !" in body, f"{fn}: 저장 실패하면 체크를 되돌린다"
    mon = _read("tabs/monitoring.js")
    for needle in ("panelPrefs.autostartRowHtml()", "panelPrefs.init("):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    logs = _read("tabs/logs.js")
    for needle in ("diagLog.toggleHtml()", "diagLog.init("):
        assert needle in logs, f"logs.js: {needle} 누락"
```

`test_s10_diag_log_tooltip_matches_the_rotation`:

바꾸기 전:
```python
    prefs = _read("tabs/monitoring/panel_prefs.js")
    assert "1MB씩 세 개까지" not in prefs
    assert prefs.count("1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다") == 2, "칸 HTML과 상태 갱신 두 곳"
```
바꾼 뒤:
```python
    diag = _read("tabs/logs/diag_log.js")                                      # 2단계에서 '기록·진단' 탭으로 옮겼다
    assert "1MB씩 세 개까지" not in diag
    assert diag.count("1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다") == 2, "칸 HTML과 상태 갱신 두 곳"
```

괄호 균형 목록 끝에 새 모듈 둘:

바꾸기 전:
```python
                "tabs/ttsfilter/util.js", "tabs/ttsfilter/preview.js", "tabs/update.js"):
```
바꾼 뒤:
```python
                "tabs/ttsfilter/util.js", "tabs/ttsfilter/preview.js", "tabs/update.js",
                "tabs/logs.js", "tabs/logs/diag_log.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: FAIL — `7 failed`(새 테스트·괄호 균형·고친 기존 테스트 다섯) — `FileNotFoundError`(`tabs/logs.js`·`tabs/logs/diag_log.js` 없음) 또는 `AssertionError`(`data-tab="logs"` 없음)

- [ ] **Step 3: `logs/diag_log.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js`를 아래 내용으로 만든다(Write 도구). 아래 세 함수는 `monitoring/panel_prefs.js`의 것을 그대로 옮겼다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/diag_log.js
// '기록·진단' 탭 System 로그 머리의 [진단 로그 파일](보고서 D18, 결정 G9 — 기본 꺼짐) — [설정 적용]을 거치지 않고 누르는 즉시
// 저장한다(GET/PUT /api/diagnostics/log-file, 서버 재시작 없음). 켜면 System 로그를 data/logs/server.log에도 남긴다(대화 모델
// 로그는 빼지만 대화 조각이 섞일 수 있다). 회전은 Core/manager/diag_log와 같다 — 파일 하나 1MB, 이전 파일은 server.log.1~3(BACKUP_COUNT).
// 저장이 실패하면 체크를 되돌리고 사유를 알린다. 모니터링 탭(monitoring/panel_prefs.js)에서 옮겨 왔다(2단계).
// 부르는 곳: tabs/logs.js(toggleHtml을 System 로그 카드 머리에 넣고 init을 부른다).
// EN: "Diagnostic log file" toggle on the System log card — saves on click (no Apply, no restart); a failed save reverts it.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { t, tErr } from "../../i18n.js";

let report = () => {};          // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다

/** System 로그 카드 머리의 [진단 로그 파일] 칸. 고정 문구뿐(파일 경로는 init 뒤 title로). */
export function toggleHtml() {
  return `<label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>`;
}

/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-diag-log").addEventListener("change", (e) => saveDiagLog(e.target));
  loadDiagLog();
}

/** GET/PUT /api/diagnostics/log-file 응답을 칸에 그린다 — 켰는데 파일을 열지 못했으면(active=false) 경고를 붙인다. */
function renderDiagLog(s) {
  const box = document.getElementById("mon-diag-log");
  const label = document.getElementById("mon-diag-log-label");
  if (!box || !label || !s) return;
  box.checked = Boolean(s.enabled);
  label.classList.toggle("log-warning", Boolean(s.enabled && !s.active));
  const base = t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.");
  label.title = s.enabled && !s.active ? t("켜 두었지만 로그 파일을 열지 못했습니다 — {0}", s.path || "") : `${base}\n${s.path || ""}`;
}

/** 진단 로그 파일 설정을 읽는다. 실패하면 칸을 끈다(곁가지). */
async function loadDiagLog() {
  try {
    renderDiagLog(await api.get("/api/diagnostics/log-file"));
  } catch (_) {
    document.getElementById("mon-diag-log").disabled = true;
  }
}

/** [진단 로그 파일] 체크를 바로 저장한다 — 실패하면 되돌린다. 켜면 무엇이 남는지(대화 조각 가능성) 결과 줄에 함께 알린다. */
async function saveDiagLog(box) {
  box.disabled = true;
  const on = box.checked;
  try {
    const s = await api.put("/api/diagnostics/log-file", { enabled: on });
    renderDiagLog(s);
    if (on && !s.active) report(t("진단 로그 파일을 켰지만 파일을 열지 못했습니다 — {0}", s.path || ""), "log-warning");
    else report(on ? t("진단 로그 파일을 켰습니다 — System 로그가 data/logs/server.log에도 남습니다")
                   : t("진단 로그 파일을 껐습니다"), "log-success");
  } catch (err) {
    box.checked = !on;
    report(t("진단 로그 파일 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    box.disabled = false;
  }
}
```

- [ ] **Step 4: `logs.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/logs.js`를 아래 내용으로 만든다(Write 도구). 카드 HTML·배선·`clearPane`·`clearLogPanes`·`copyPane`·`appendLog`는 `monitoring.js`의 것을 그대로 옮겼다(진단 로그 파일 칸만 `diagLog.toggleHtml()`).

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs.js
// '기록·진단' 탭(고급 전용 — 사이드바 버튼·묶음 이름에 data-level="advanced", 스펙 2026-10-13 control-panel-ui §2·§4-9).
// 모니터링 탭에서 옮겨 온 System 로그·LLM 로그 두 창(경고·오류만·복사·비우기·세로 크기 조절)과 System 로그 머리의
// [진단 로그 파일](바로 저장, logs/diag_log.js). 줄은 ws "log"가 채우고(재연결이면 먼저 비운다 — 서버가 재생 버퍼를 다시 보낸다),
// 다른 탭과 main.js는 appendLog를 import해 System 로그창에 안내를 남긴다. main.js 탭 등록부 맨 앞이라 다른 탭이 그리기 전에
// 창이 생긴다. 설정 키는 없다(main.js는 init만 부른다).
// EN: "Logs & diagnostics" tab (advanced only) — the System / LLM log panes (problems-only filter, copy, clear, resizable)
//     and the diagnostic-log-file toggle, moved from the monitoring tab. Other modules import appendLog; main.js boots this
//     module first so the panes exist before anyone logs.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../ws.js";
import { copyText } from "../clipboard.js";
import { notify } from "../notice.js";
import * as diagLog from "./logs/diag_log.js";
import { t, tErr } from "../i18n.js";

const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 로그 도구·진단 로그 파일·ws log/reconnect를 배선한다. main.js가 부팅 때 맨 먼저 한 번 부른다. */
export function init() {
  document.getElementById("tab-logs").innerHTML = `
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
        ${diagLog.toggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>`;

  document.getElementById("mon-sys-clear").addEventListener("click", () => clearPane("log-system"));
  document.getElementById("mon-llm-clear").addEventListener("click", () => clearPane("log-llm"));
  // 로그창 도구(보고서 U19) — 경고·오류만(정보 줄 숨김, 지우지 않는다)·복사(보이는 줄만)
  document.getElementById("mon-sys-problems").addEventListener("change", (e) => {
    const pane = document.getElementById("log-system");
    pane.classList.toggle("only-problems", e.target.checked);
    pane.scrollTop = pane.scrollHeight;
  });
  document.getElementById("mon-sys-copy").addEventListener("click", () => copyPane("log-system"));
  document.getElementById("mon-llm-copy").addEventListener("click", () => copyPane("log-llm"));
  diagLog.init({ report });          // 진단 로그 파일(바로 저장)

  on("log", appendLog);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);

  // 숨은 탭에서는 스크롤 값이 0이라 꼬리를 따라가지 못한다 — '기록·진단'을 열 때 두 창을 맨 아래로(main.js showTab이 쏜다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "logs") return;
    for (const id of ["log-system", "log-llm"]) {
      const pane = document.getElementById(id);
      if (pane) pane.scrollTop = pane.scrollHeight;
    }
  });
}

/** 로그창 하나를 비운다. */
function clearPane(id) {
  const pane = document.getElementById(id);
  if (pane) pane.innerHTML = "";
}

/** System·LLM 로그창을 모두 비운다(재연결 시 재생 버퍼 중복 방지). */
function clearLogPanes() {
  clearPane("log-system");
  clearPane("log-llm");
}

/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
async function copyPane(id) {
  const pane = document.getElementById(id);
  if (!pane) return;
  const lines = Array.from(pane.children).filter((div) => div.offsetParent !== null || !pane.classList.contains("only-problems"))
    .map((div) => div.textContent);
  if (!lines.length) { report(t("복사할 로그가 없습니다"), "log-warning"); return; }
  try {
    await copyText(lines.join("\n"));
    report(t("로그 {0}줄을 복사했습니다", lines.length), "log-success");
  } catch (err) {
    report(t("로그를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
```

- [ ] **Step 5: 사이드바·구역·CSS·설명서 링크**

`OpenMascotAI_Server/Ui/web/index.html` — 사이드바 탭 목록 끝(`About Me` 다음)에 '고급' 묶음 이름과 `logs` 버튼:

바꾸기 전:
```html
    <button class="nav-btn" data-tab="about">About Me</button>
    <div class="nav-spacer"></div>
```
바꾼 뒤:
```html
    <button class="nav-btn" data-tab="about">About Me</button>
    <!-- 고급 전용 묶음 — '고급 설정 보기'를 켰을 때만 보인다(data-level="advanced" — js/view.js·style.css, 스펙 2026-10-13 control-panel-ui §2) -->
    <div class="nav-cap" data-level="advanced">고급</div>
    <button class="nav-btn" data-tab="logs" data-level="advanced">기록·진단</button>
    <div class="nav-spacer"></div>
```

같은 파일 — 구역:

바꾸기 전:
```html
    <section id="tab-update" class="tab"></section>
```
바꾼 뒤:
```html
    <section id="tab-update" class="tab"></section>
    <section id="tab-logs" class="tab"></section>
```

`OpenMascotAI_Server/Ui/web/css/style.css` — 사이드바 간격 줄 뒤에 묶음 이름 모양:

바꾸기 전:
```css
.nav-spacer { flex: 1 1 auto; min-height: 12px; }
```
바꾼 뒤:
```css
.nav-spacer { flex: 1 1 auto; min-height: 12px; }

/* 사이드바 묶음 이름(스펙 2026-10-13 control-panel-ui §2 — 캐릭터·대화·관리·고급) — 누를 수 없는 작은 머리글.
   '고급' 묶음은 data-level="advanced"라 '고급 설정 보기'를 켰을 때만 보인다 */
.nav-cap {
  margin: 10px 12px 0;
  color: var(--muted);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: .3px;
}
```

같은 파일 — 로그창 '경고·오류만' 규칙 주석이 가리키는 모듈:

바꾸기 전:
```css
/* "경고·오류만"(monitoring.js) — 정보·성공 줄을 숨긴다(지우지 않으므로 끄면 그대로 돌아온다) */
```
바꾼 뒤:
```css
/* "경고·오류만"(tabs/logs.js) — 정보·성공 줄을 숨긴다(지우지 않으므로 끄면 그대로 돌아온다) */
```

`OpenMascotAI_Server/Ui/web/js/docs.js` — 설명서 링크(덩어리 3 전까지는 모니터링 페이지):

바꾸기 전:
```js
  update: "server/maintenance",
};
```
바꾼 뒤:
```js
  update: "server/maintenance",
  // 새 탭은 설명서를 정리하는 덩어리 3 전까지 지금 있는 모니터링 페이지로 잇는다(스펙 2026-10-13 control-panel-ui §2)
  logs: "server/monitoring",
};
```

- [ ] **Step 6: `main.js` — 등록부·`appendLog`·숨은 탭**

`OpenMascotAI_Server/Ui/web/js/main.js`에 Edit 여덟 번.

(1) import —

바꾸기 전:
```js
import { reloadPage, reloadState } from "./reload.js";
import * as monitoring from "./tabs/monitoring.js";
```
바꾼 뒤:
```js
import { reloadPage, reloadState } from "./reload.js";
import * as logs from "./tabs/logs.js";
import * as monitoring from "./tabs/monitoring.js";
```

(2) 등록부 —

바꾸기 전:
```js
// 순서가 곧 부팅 순서. about 탭은 정적 HTML이라 여기 없다.
const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };
```
바꾼 뒤:
```js
// 순서가 곧 부팅 순서. about 탭은 정적 HTML이라 여기 없다. 기록·진단(logs)이 맨 앞 — 다른 탭이 안내를 남기기 전에 로그창을 만든다.
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };
```

(3) `report` —

바꾸기 전:
```js
function report(message, css = "log-info") {
  monitoring.appendLog({ channel: "system", css, message });
```
바꾼 뒤:
```js
function report(message, css = "log-info") {
  logs.appendLog({ channel: "system", css, message });
```

(4) 설정 경고 줄 —

바꾸기 전:
```js
    monitoring.appendLog({ channel: "system", css: "log-warning", message: line });
```
바꾼 뒤:
```js
    logs.appendLog({ channel: "system", css: "log-warning", message: line });
```

(5) 저장 결과 줄 —

바꾸기 전:
```js
  monitoring.appendLog({ channel: "system", css: "log-success", message: saved });
```
바꾼 뒤:
```js
  logs.appendLog({ channel: "system", css: "log-success", message: saved });
```

(6) 적용 막힘 줄 —

바꾸기 전:
```js
      monitoring.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });
```
바꾼 뒤:
```js
      logs.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });
```

(7) `showTab` — 버튼이 숨은 탭은 열지 않고, 열었는지를 돌려준다(함수 전체) —

바꾸기 전:
```js
/** 사이드바 탭 name을 보이고 oma:tab-shown을 쏜다 — 버튼 클릭·새로 읽은 뒤 복귀·첫 API 전환 안내가 부른다. */
function showTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  const section = document.getElementById(`tab-${name}`);
  if (!btn || !section) return;
  document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
  document.querySelectorAll(".tab").forEach((el) => el.classList.remove("active"));
  btn.classList.add("active");
  section.classList.add("active");
  // 탭이 보이게 됐다 — 주기 조회를 하는 탭(모니터링 API 사용량 카드)이 타이머를 기다리지 않고 바로 새로고침한다
  window.dispatchEvent(new CustomEvent("oma:tab-shown", { detail: { tab: name } }));
}
```
바꾼 뒤:
```js
/**
 * 사이드바 탭 name을 보이고 oma:tab-shown을 쏜다 — 버튼 클릭·새로 읽은 뒤 복귀(boot의 reloadState)·첫 API 전환 안내·적용을 막은
 * 칸으로 옮기기(blockedByInvalidFields)·부팅 실패 카드·'고급 설정 보기'를 끈 뒤 첫 탭으로가 부른다. 열었으면 true.
 * 버튼이 숨은 탭(고급 전용인데 '고급 설정 보기'가 꺼짐 — 스펙 2026-10-13 control-panel-ui §7)은 열지 않고 지금 탭에 머문다(false) —
 * 새로 읽은 뒤 복귀나 막힌 칸이 숨은 탭을 가리켜도 숨은 탭이 열리지 않는다.
 */
function showTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  const section = document.getElementById(`tab-${name}`);
  if (!btn || !section || btn.getClientRects().length === 0) return false;
  document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
  document.querySelectorAll(".tab").forEach((el) => el.classList.remove("active"));
  btn.classList.add("active");
  section.classList.add("active");
  // 탭이 보이게 됐다 — 주기 조회를 하는 탭(API 사용량 카드 등)이 타이머를 기다리지 않고 바로 새로고침한다
  window.dispatchEvent(new CustomEvent("oma:tab-shown", { detail: { tab: name } }));
  return true;
}
```

(8) 적용을 막은 칸으로 옮기기 — 숨은 탭이면 열리지 않으니 칸을 펼치지 않는다 —

바꾸기 전:
```js
    showTab(name);
    if (problems[0].reveal) problems[0].reveal();
```
바꾼 뒤:
```js
    // 숨은 탭(고급 끔)은 showTab이 열지 않는다 — 그때는 칸을 펼치지 않고 아래 로그·알림의 사유만 남긴다
    // (고급 칸으로 바로 가기는 탭별 기본 화면 단계에서 — 스펙 2026-10-13 user-centered-ui §4-4)
    if (showTab(name) && problems[0].reveal) problems[0].reveal();
```

새로 읽은 뒤 복귀(`boot`의 `if (back && back.tab) showTab(back.tab);`)는 고칠 것이 없다 — `showTab`을 거치므로 숨은 탭이면 지금 탭(index.html의 첫 활성 탭 홈)에 머문다. 부팅에서 `view.load()`가 `<body>.show-advanced`를 먼저 맞추므로 숨김 판정은 그 뒤 화면 기준이다.

- [ ] **Step 7: `monitoring.js`에서 로그 부분 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`에 Edit 열 번((1)·(8)은 두 번씩).

(1) 머리 주석의 `appendLog` 두 줄(한국어·영어) —

바꾸기 전:
```js
// main.js가 init(state)·applyConfig·collectConfig·validateConfig·onSaved(result)를 부르고(설정 키는 다른 기기 접속 몫뿐)
// 다른 탭은 appendLog를 import해 System 로그창에 안내를 남긴다.
```
바꾼 뒤:
```js
// main.js가 init(state)·applyConfig·collectConfig·validateConfig·onSaved(result)를 부른다(설정 키는 다른 기기 접속 몫뿐).
// System/LLM 로그창과 appendLog는 '기록·진단' 탭(tabs/logs.js)으로 옮겼다(2단계) — 이 탭의 안내 줄도 그 appendLog로 남긴다.
```

바꾸기 전:
```js
//     main.js calls init(state), applyConfig/collectConfig/validateConfig (remote-access keys) and onSaved(result);
//     other tabs import appendLog.
```
바꾼 뒤:
```js
//     main.js calls init(state), applyConfig/collectConfig/validateConfig (remote-access keys) and onSaved(result);
//     the log panes and appendLog now live in tabs/logs.js.
```

(2) import —

바꾸기 전:
```js
import { serviceState } from "../service_state.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
```
바꾼 뒤:
```js
import { serviceState } from "../service_state.js";
import { appendLog } from "./logs.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
```

(3) 줄 수 상한 상수 —

바꾸기 전:
```js
// 저장 모드와 다르면 "(미적용)"을 붙여 아직 저장 전임을 알린다.
const MAX_LOG_LINES = 2000;
```
바꾼 뒤:
```js
// 저장 모드와 다르면 "(미적용)"을 붙여 아직 저장 전임을 알린다.
```

(4) 탭 HTML의 로그 카드 둘 —

바꾸기 전:
```js
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
        ${panelPrefs.diagLogToggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
```
바꾼 뒤:
```js
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
```

(5) 로그창 도구 배선과 진단 로그 파일 설명 —

바꾸기 전:
```js
  document.getElementById("mon-sys-clear").addEventListener("click", () => clearPane("log-system"));
  document.getElementById("mon-llm-clear").addEventListener("click", () => clearPane("log-llm"));
  // 로그창 도구(보고서 U19) — 경고·오류만(정보 줄 숨김, 지우지 않는다)·복사(보이는 줄만)
  document.getElementById("mon-sys-problems").addEventListener("change", (e) => {
    const pane = document.getElementById("log-system");
    pane.classList.toggle("only-problems", e.target.checked);
    pane.scrollTop = pane.scrollHeight;
  });
  document.getElementById("mon-sys-copy").addEventListener("click", () => copyPane("log-system"));
  document.getElementById("mon-llm-copy").addEventListener("click", () => copyPane("log-llm"));
  document.getElementById("mon-diag-copy").addEventListener("click", copyDiagnostics);
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  panelPrefs.init({ report });       // 자동 시작 두 칸·진단 로그 파일(바로 저장)
```
바꾼 뒤:
```js
  document.getElementById("mon-diag-copy").addEventListener("click", copyDiagnostics);
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
```

(6) ws 구독 — 로그창은 `logs.js`가 채우고 비운다 —

바꾸기 전:
```js
  on("status", applyStatus);
  on("log", appendLog);
  on("log", trackDiagnosis);         // [진단] 줄을 따로 모은다(고정 표시·진단 정보) — appendLog는 그대로 로그창만 채운다
  on("gpu", onGpuTick);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);
  on("reconnect", resetDiagnosis);   // [진단] 줄도 재생분으로 다시 모인다
```
바꾼 뒤:
```js
  on("status", applyStatus);
  on("log", trackDiagnosis);         // [진단] 줄을 따로 모은다(고정 표시·진단 정보) — 로그창은 logs.js appendLog가 채운다
  on("gpu", onGpuTick);
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
```

(7) `clearPane`·`clearLogPanes` —

바꾸기 전:
```js
/** 로그창 하나를 비운다. */
function clearPane(id) {
  const pane = document.getElementById(id);
  if (pane) pane.innerHTML = "";
}

/** System·LLM 로그창을 모두 비운다(재연결 시 재생 버퍼 중복 방지). */
function clearLogPanes() {
  clearPane("log-system");
  clearPane("log-llm");
}

// 서버 제어 REST 호출 — 실패를 콘솔에만 남기지 않고 System 로그창에 붉은 줄로 보고한다
```
바꾼 뒤:
```js
// 서버 제어 REST 호출 — 실패를 콘솔에만 남기지 않고 System 로그창에 붉은 줄로 보고한다
```

(8) `copyPane`과 파일 끝의 `appendLog` —

바꾸기 전:
```js
/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
async function copyPane(id) {
  const pane = document.getElementById(id);
  if (!pane) return;
  const lines = Array.from(pane.children).filter((div) => div.offsetParent !== null || !pane.classList.contains("only-problems"))
    .map((div) => div.textContent);
  if (!lines.length) { report(t("복사할 로그가 없습니다"), "log-warning"); return; }
  try {
    await copyText(lines.join("\n"));
    report(t("로그 {0}줄을 복사했습니다", lines.length), "log-success");
  } catch (err) {
    report(t("로그를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음). */
```
바꾼 뒤:
```js
/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음). */
```

바꾸기 전:
```js
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
```
바꾼 뒤:
```js
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}
```

- [ ] **Step 8: `panel_prefs.js`에서 진단 로그 파일 부분 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js`에 Edit 세 번.

(1) 머리 주석 —

바꾸기 전:
```js
// 모니터링 탭의 관리 패널 설정 두 묶음 — [설정 적용]을 거치지 않고 누르는 즉시 저장한다(서버 재시작 없음, data/ui_prefs.json).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): 상태 카드 아래 줄의 [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
//     관리 패널 실행] — GET/PUT /api/autostart. 로그인 시 실행은 Windows 시작 프로그램(HKCU Run)에 지금 명령으로 등록한다 —
//     등록된 명령이 지금과 다르면(설치 폴더를 옮김·업데이트 전의 python.exe 등록, 묶음 S11) 안내 줄과 [다시 등록]을 보인다.
//     Windows가 아니면 그 칸을 끈다.
//   · 진단 로그 파일(보고서 D18, 결정 G9 — 기본 꺼짐): System 로그 카드 머리의 [진단 로그 파일] — GET/PUT
//     /api/diagnostics/log-file. 켜면 System 로그를 data/logs/server.log에도 남긴다(대화 모델 로그는 빼지만 대화 조각이 섞일 수 있다).
//     회전은 Core/manager/diag_log와 같다 — 1MB가 차면 새 파일, 이전 파일은 server.log.1~3(BACKUP_COUNT)까지.
//   저장이 실패하면 체크를 되돌리고 사유를 알린다. 결과 한 줄은 init이 받은 report(System 로그 + 사이드바 알림)로.
// 부르는 곳: tabs/monitoring.js(autostartRowHtml·diagLogToggleHtml을 카드에 넣고 init을 부른다).
// EN: Panel preferences on the monitoring tab that save on click (no Apply, no restart) — start the server with the panel and
//     launch the panel at Windows sign-in (re-register hint when the registered command differs - moved install or an
//     entry from before an update), plus the diagnostic log file toggle.
//     A failed save reverts the checkbox.
```
바꾼 뒤:
```js
// 모니터링 탭의 자동 시작 두 칸 — [설정 적용]을 거치지 않고 누르는 즉시 저장한다(서버 재시작 없음, data/ui_prefs.json).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): 상태 카드 아래 줄의 [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
//     관리 패널 실행] — GET/PUT /api/autostart. 로그인 시 실행은 Windows 시작 프로그램(HKCU Run)에 지금 명령으로 등록한다 —
//     등록된 명령이 지금과 다르면(설치 폴더를 옮김·업데이트 전의 python.exe 등록, 묶음 S11) 안내 줄과 [다시 등록]을 보인다.
//     Windows가 아니면 그 칸을 끈다.
//   · System 로그 카드 머리의 [진단 로그 파일]은 로그창과 함께 '기록·진단' 탭(tabs/logs/diag_log.js)으로 옮겼다(2단계).
//   저장이 실패하면 체크를 되돌리고 사유를 알린다. 결과 한 줄은 init이 받은 report(System 로그 + 사이드바 알림)로.
// 부르는 곳: tabs/monitoring.js(autostartRowHtml을 카드에 넣고 init을 부른다).
// EN: Auto-start preferences on the monitoring tab that save on click (no Apply, no restart) — start the server with the panel
//     and launch the panel at Windows sign-in (re-register hint when the registered command differs - moved install or an
//     entry from before an update). A failed save reverts the checkbox. The diagnostic log file toggle moved to
//     tabs/logs/diag_log.js.
```

(2) 진단 로그 파일 칸 HTML과 `init`의 두 줄 —

바꾸기 전:
```js
/** System 로그 카드 머리의 [진단 로그 파일] 칸. 고정 문구뿐(파일 경로는 init 뒤 title로). */
export function diagLogToggleHtml() {
  return `<label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>`;
}

/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-autostart-server").addEventListener("change", (e) => saveAutostart("server", e.target));
  document.getElementById("mon-autostart-login").addEventListener("change", (e) => saveAutostart("login", e.target));
  document.getElementById("mon-autostart-reregister").addEventListener("click", reregister);
  document.getElementById("mon-diag-log").addEventListener("change", (e) => saveDiagLog(e.target));
  loadAutostart();
  loadDiagLog();
}
```
바꾼 뒤:
```js
/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-autostart-server").addEventListener("change", (e) => saveAutostart("server", e.target));
  document.getElementById("mon-autostart-login").addEventListener("change", (e) => saveAutostart("login", e.target));
  document.getElementById("mon-autostart-reregister").addEventListener("click", reregister);
  loadAutostart();
}
```

(3) 파일 끝의 진단 로그 파일 구역(`logs/diag_log.js`로 옮겼다) —

바꾸기 전:
```js
    button.disabled = false;
  }
}

// ── 진단 로그 파일(D18) ────────────────────────────────────────────────────────
/** GET/PUT /api/diagnostics/log-file 응답을 칸에 그린다 — 켰는데 파일을 열지 못했으면(active=false) 경고를 붙인다. */
function renderDiagLog(s) {
  const box = document.getElementById("mon-diag-log");
  const label = document.getElementById("mon-diag-log-label");
  if (!box || !label || !s) return;
  box.checked = Boolean(s.enabled);
  label.classList.toggle("log-warning", Boolean(s.enabled && !s.active));
  const base = t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.");
  label.title = s.enabled && !s.active ? t("켜 두었지만 로그 파일을 열지 못했습니다 — {0}", s.path || "") : `${base}\n${s.path || ""}`;
}

/** 진단 로그 파일 설정을 읽는다. 실패하면 칸을 끈다(곁가지). */
async function loadDiagLog() {
  try {
    renderDiagLog(await api.get("/api/diagnostics/log-file"));
  } catch (_) {
    document.getElementById("mon-diag-log").disabled = true;
  }
}

/** [진단 로그 파일] 체크를 바로 저장한다 — 실패하면 되돌린다. 켜면 무엇이 남는지(대화 조각 가능성) 결과 줄에 함께 알린다. */
async function saveDiagLog(box) {
  box.disabled = true;
  const on = box.checked;
  try {
    const s = await api.put("/api/diagnostics/log-file", { enabled: on });
    renderDiagLog(s);
    if (on && !s.active) report(t("진단 로그 파일을 켰지만 파일을 열지 못했습니다 — {0}", s.path || ""), "log-warning");
    else report(on ? t("진단 로그 파일을 켰습니다 — System 로그가 data/logs/server.log에도 남습니다")
                   : t("진단 로그 파일을 껐습니다"), "log-success");
  } catch (err) {
    box.checked = !on;
    report(t("진단 로그 파일 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    box.disabled = false;
  }
}
```
바꾼 뒤:
```js
    button.disabled = false;
  }
}
```

- [ ] **Step 9: `appendLog`를 쓰는 탭 모듈 12개**

아래 표의 줄을 하나씩 Edit로 바꾼다(줄마다 그 파일에 한 번만 나온다). import 줄은 `monitoring.js` → `logs.js`, log() 래퍼 설명은 로그창이 옮긴 곳에 맞춘다.

| 파일 | 바꾸기 전 | 바꾼 뒤 |
|---|---|---|
| `OpenMascotAI_Server/Ui/web/js/tabs/update.js` | `import { appendLog } from "./monitoring.js";` | `import { appendLog } from "./logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/update.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` | `/** 모니터링 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/library.js` | `import { appendLog } from "./monitoring.js";` | `import { appendLog } from "./logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/library.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` | `// 사용자에게 보여야 하는 안내는 콘솔이 아니라 모니터링 탭의 System 로그창에 남긴다` | `// 사용자에게 보여야 하는 안내는 콘솔이 아니라 기록·진단 탭의 System 로그창에 남긴다` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` | `import { appendLog } from "./monitoring.js";` | `import { appendLog } from "./logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` | `/** 모니터링 System 로그창과 탭 로그 영역 양쪽에 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창과 이 탭 로그 영역 양쪽에 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | `import { appendLog } from "./monitoring.js";` | `import { appendLog } from "./logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | `// 사용자 안내는 모니터링 탭의 System 로그창에 남긴다 (llm/gpu.js의 log와 같은 래퍼)` | `// 사용자 안내는 기록·진단 탭의 System 로그창에 남긴다 (llm/gpu.js의 log와 같은 래퍼)` |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` | `//   · 결과는 탭 내 로그 영역과 모니터링 로그 양쪽에 남긴다` | `//   · 결과는 탭 내 로그 영역과 System 로그(기록·진단 탭) 양쪽에 남긴다` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` | `import { appendLog } from "./monitoring.js";` | `import { appendLog } from "./logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` | `//   · 결과는 SQL 탭 로그 영역(#sql-clear-log)과 모니터링 System 로그 양쪽에 남긴다` | `//   · 결과는 SQL 탭 로그 영역(#sql-clear-log)과 System 로그(기록·진단 탭) 양쪽에 남긴다` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` | `import { appendLog } from "../monitoring.js";` | `import { appendLog } from "../logs.js";` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` | `/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` | `/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */` |

`monitoring.js`에서 `appendLog`를 import하는 곳이 하나라도 남으면 Step 1의 새 테스트(`test_logs_tab_owns_the_log_panes`)가 그 파일 이름으로 실패한다.

- [ ] **Step 10: 번역 표에 새 문구 영어 넣기**

새 한국어 문구는 `index.html`의 `고급`(묶음 이름)·`기록·진단`(탭 이름) 둘이다. 나머지는 옮기기만 했다.

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_phase2_task2.json`을 Write 도구로 만든다.

```json
{
  "고급": "Advanced",
  "기록·진단": "Logs & diagnostics"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 11: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `105 passed`(1단계 끝 102 + Task 1의 1 + Task 1 뒤에 더한 이름 import 검사 `test_js_named_imports_resolve_to_exports` 1 + 이 Task 1)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`

- [ ] **Step 12: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/docs.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js OpenMascotAI_Server/Ui/web/js/tabs/update.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/sql.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): '기록·진단' 탭(고급 전용) — System·LLM 로그 두 창·진단 로그 파일·appendLog를 모니터링에서 옮김, 사이드바 '고급' 묶음

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 결과 알림·설명서 촬영이 '기록·진단'을 따르게

사이드바 결과 알림의 글을 누르면 지금은 모니터링 탭(로그가 있던 곳)으로 간다. 로그가 '기록·진단' 탭으로 갔으니 그 탭이 보일 때('고급 설정 보기' 켬)는 그 탭으로, 숨어 있으면 지금처럼 모니터링 탭으로 간다. 설명서 촬영 스크립트(`scripts/docs/shoot_server.py`)는 탭 목록을 사이드바와 맞추고(테스트가 `index.html`과 대조), 주소창 `?view=simple`로 기본 화면을 고정한 채 고급 전용 탭만 그 장면에서 '고급 설정 보기'를 잠깐 켜서(`js/view.js` `setAdvanced` — 지정 창이라 저장되지 않는다) 찍는다. 알림 글의 풍선은 '기록·진단'이 보일 때만 이동 안내를 달고, 숨었으면 `title`을 지워 `#result-notice`의 전체 문구 풍선이 보이게 한다(빈 `title`은 부모 풍선을 막는다) — 알림이 떠 있는 채로 보기를 전환해도 따라간다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/notice.js`
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (결과 알림 주석 한 줄)
- Modify: `scripts/docs/shoot_server.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(새 테스트, 예전 알림 테스트 설명 한 줄), `scripts/docs/test_shoot_server.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_result_notice_opens_the_logs_tab_when_shown():
    """결과 알림 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 — 고급 전용 탭이라 버튼이 보일 때만, 숨어 있으면 모니터링 탭(2단계)."""
    notice = _read("notice.js")
    btn = _fn_body(notice, "function logsButton(")
    assert 'nav-btn[data-tab="logs"]' in btn and "getClientRects().length > 0" in btn
    wire = _fn_body(notice, "function wire(")
    assert "logsButton() ||" in wire and 'nav-btn[data-tab="monitoring"]' in wire
    assert 't("눌러서 기록·진단 탭의 로그로 이동")' in notice and "모니터링 탭의 로그" not in notice
    # 글 풍선: 숨었을 땐 빈 title("")이 아니라 속성을 지운다("" 은 #result-notice의 전체 문구 풍선을 막는다) — 보기 전환에도 따라간다
    assert 'removeAttribute("title")' in notice and '"oma:view-changed"' in notice
    notify = _fn_body(notice, "export function notify(")
    assert "syncHint(p)" in notify and "p.text.title" not in notify, "알림을 띄울 때 글 풍선은 syncHint 하나로 맞춘다"
    assert "syncHint(" in wire, "알림이 떠 있는 채로 '고급 설정 보기'를 전환해도 풍선이 맞는다(oma:view-changed)"
```

같은 파일 — 예전 알림 테스트의 설명 한 줄:

바꾸기 전:
```python
    """U1: 사이드바 [설정 적용] 위 한 줄 알림 — 성공·경고는 잠시 뒤 사라지고 실패는 닫을 때까지 남는다. 누르면 모니터링 탭."""
```
바꾼 뒤:
```python
    """U1: 사이드바 [설정 적용] 위 한 줄 알림 — 성공·경고는 잠시 뒤 사라지고 실패는 닫을 때까지 남는다. 누르면 기록·진단이 보이면 그 탭, 아니면 모니터링."""
```

`scripts/docs/test_shoot_server.py`의 머리(import)와 탭 목록 테스트를 바꾼다(Edit 두 번).

바꾸기 전:
```python
import shoot_server as s
```
바꾼 뒤:
```python
import re
from pathlib import Path

import shoot_server as s

# 관리 패널 사이드바(촬영 순서의 기준) — 저장소 루트 기준 경로
INDEX_HTML = Path(__file__).resolve().parents[2] / "OpenMascotAI_Server" / "Ui" / "web" / "index.html"
```

바꾸기 전:
```python
def test_tabs_match_admin_ui():
    assert s.TABS == [
        "monitoring", "llm", "ttsfilter", "asr", "library",
        "character", "memory", "sql", "update", "about",
    ]
```
바꾼 뒤:
```python
def test_tabs_follow_the_sidebar():
    # 촬영 순서 = 관리 패널 사이드바 순서(index.html의 button.nav-btn[data-tab]) — 탭을 옮기거나 더하면 함께 고친다.
    html = INDEX_HTML.read_text(encoding="utf-8")
    assert s.TABS == re.findall(r'class="nav-btn[^"]*" data-tab="([a-z0-9_]+)"', html)


def test_advanced_tabs_are_the_hidden_sidebar_tabs():
    # 고급 전용 탭 = 사이드바에서 data-level="advanced"인 버튼 — 그 탭만 찍는 동안 '고급 설정 보기'를 켠다(view.js setAdvanced, 저장 안 함).
    html = INDEX_HTML.read_text(encoding="utf-8")
    advanced = set(re.findall(r'class="nav-btn[^"]*" data-tab="([a-z0-9_]+)" data-level="advanced"', html))
    assert advanced and s.ADVANCED_TABS == advanced and advanced <= set(s.TABS), \
        f"index.html의 고급 전용 탭 {sorted(advanced)} vs ADVANCED_TABS {sorted(s.ADVANCED_TABS)} — 같아야 하고 모두 TABS 안에 있어야 한다"


def test_shot_url_pins_the_simple_view():
    # 주소창 ?view=simple — 그 창에서만 기본 화면(저장 안 함, js/view.js). 끝 빗금은 있어도 없어도 같다.
    assert s.shot_url("http://127.0.0.1:3990/") == "http://127.0.0.1:3990/?view=simple"
    assert s.shot_url("http://127.0.0.1:3990") == "http://127.0.0.1:3990/?view=simple"
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k result_notice_opens`
Expected: FAIL — `ValueError: substring not found`(`function logsButton(` 없음)

Run(저장소 루트): `$PY -m pytest scripts/docs -q`
Expected: FAIL — `test_tabs_follow_the_sidebar`(TABS에 `logs` 없음), `test_advanced_tabs_are_the_hidden_sidebar_tabs`·`test_shot_url_pins_the_simple_view`(`AttributeError`)

- [ ] **Step 3: `notice.js`**

`OpenMascotAI_Server/Ui/web/js/notice.js`에 Edit 세 번.

(1) 머리 주석 —

바꾸기 전:
```js
// 사이드바 결과 알림(보고서 U1) — [설정 적용] 바로 위 한 줄(index.html #result-notice). 작업 결과가 모니터링 탭 로그에만
// 남아 다른 탭에서는 거부·실패가 보이지 않던 문제를 메운다. 성공 초록·경고 노랑·실패 빨강이고, 성공·경고는 잠시 뒤
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 모니터링 탭으로 간다(로그에 자세한 줄).
// 부르는 곳: 각 탭의 log() 래퍼·main.js(설정 적용 결과·새로 읽은 뒤 안내). 서버 WS 로그는 여기로 오지 않는다 —
// 서버 경고마다 알림이 뜨지 않게(모니터링 appendLog는 그대로 로그창만 채운다). 탭 모듈을 import하지 않는다.
// EN: Sidebar result notice above the Apply button — success/warning fade after a few seconds, failures stay until
//     dismissed; clicking the text opens the monitoring tab. Called from each tab's log() wrapper and main.js only
//     (never from the server log stream). Imports no tab module, so any module may import it.
```
바꾼 뒤:
```js
// 사이드바 결과 알림(보고서 U1) — [설정 적용] 바로 위 한 줄(index.html #result-notice). 작업 결과가 로그창에만
// 남아 다른 탭에서는 거부·실패가 보이지 않던 문제를 메운다. 성공 초록·경고 노랑·실패 빨강이고, 성공·경고는 잠시 뒤
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 간다 —
// 고급 전용 탭이라 '고급 설정 보기'가 꺼져 버튼이 숨어 있으면 모니터링 탭으로(스펙 2026-10-13 control-panel-ui §2).
// 부르는 곳: 각 탭의 log() 래퍼·main.js(설정 적용 결과·새로 읽은 뒤 안내). 서버 WS 로그는 여기로 오지 않는다 —
// 서버 경고마다 알림이 뜨지 않게(logs.js appendLog는 그대로 로그창만 채운다). 탭 모듈을 import하지 않는다.
// EN: Sidebar result notice above the Apply button — success/warning fade after a few seconds, failures stay until
//     dismissed; clicking the text opens the logs tab (the monitoring tab while that advanced-only tab is hidden).
//     Called from each tab's log() wrapper and main.js only (never from the server log stream). Imports no tab module.
```

(2) '기록·진단' 버튼 찾기·글 풍선(`syncHint` — 숨었으면 `title`을 지워 `#result-notice`의 전체 문구 풍선이 보이게)·글 클릭 배선(보기 전환 `oma:view-changed`에도 풍선을 다시 맞춘다) —

바꾸기 전:
```js
/** 글 클릭 → 모니터링 탭(자세한 줄은 System 로그에), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다. */
function wire(p) {
  if (wired) return;
  wired = true;
  p.text.addEventListener("click", () => {
    const btn = document.querySelector('.nav-btn[data-tab="monitoring"]');
    if (btn) btn.click();
  });
  p.close.addEventListener("click", dismiss);
}
```
바꾼 뒤:
```js
/** '기록·진단' 탭 버튼 — 지금 보이면('고급 설정 보기' 켬) 그 버튼, 숨었거나 없으면 null. */
function logsButton() {
  const btn = document.querySelector('.nav-btn[data-tab="logs"]');
  // main.js showTab과 같은 판정(getClientRects) — notice.js는 main.js를 import하지 않는 말단 모듈
  return btn && btn.getClientRects().length > 0 ? btn : null;
}

/** 결과 알림 글의 풍선 — '기록·진단'이 보일 때만 "눌러서 … 이동", 아니면 속성을 지워 #result-notice의 전체 문구 풍선이 보이게("" 은 부모 풍선을 막는다). */
function syncHint(p) {
  if (logsButton()) p.text.title = t("눌러서 기록·진단 탭의 로그로 이동");
  else p.text.removeAttribute("title");
}

/**
 * 글 클릭 → '기록·진단' 탭(자세한 줄은 System 로그에 — 숨어 있으면 모니터링 탭), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다.
 * '고급 설정 보기'를 켜고 끌 때(window의 oma:view-changed, view.js)는 풍선을 다시 맞춘다 — 알림이 떠 있는 채로 전환해도 낡은 풍선이 남지 않게.
 */
function wire(p) {
  if (wired) return;
  wired = true;
  p.text.addEventListener("click", () => {
    const btn = logsButton() || document.querySelector('.nav-btn[data-tab="monitoring"]');
    if (btn) btn.click();
  });
  p.close.addEventListener("click", dismiss);
  window.addEventListener("oma:view-changed", () => {
    const now = parts();            // 매번 다시 찾는다 — 처음 배선한 요소가 사라졌어도 죽지 않게
    if (now && now.text) syncHint(now);
  });
}
```

(3) 풍선 도움말 — 알림을 띄울 때마다 `syncHint`로 맞춘다 —

바꾸기 전:
```js
  p.text.title = t("눌러서 모니터링 탭의 로그로 이동");
```
바꾼 뒤:
```js
  syncHint(p);                        // 글 풍선 — '기록·진단'이 보일 때만 이동 안내, 숨었으면 속성을 지워 아래 전체 문구 풍선이 보이게
```

`OpenMascotAI_Server/Ui/web/index.html`의 결과 알림 주석 —

바꾸기 전:
```html
      <!-- 결과 알림(js/notice.js, 보고서 U1) — 성공 초록·경고 노랑·실패 빨강. 글을 누르면 모니터링 탭, ✕로 닫는다 -->
```
바꾼 뒤:
```html
      <!-- 결과 알림(js/notice.js, 보고서 U1) — 성공 초록·경고 노랑·실패 빨강. 글을 누르면 기록·진단 탭(숨어 있으면 모니터링 탭), ✕로 닫는다 -->
```

- [ ] **Step 4: 촬영 스크립트**

`scripts/docs/shoot_server.py`에 Edit 다섯 번.

(1) 탭 목록·고급 전용 탭 —

바꾸기 전:
```python
# 관리 UI 왼쪽 네비게이션 순서 (Ui/web/index.html:19~28의 button.nav-btn[data-tab])
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about",
]
```
바꾼 뒤:
```python
# 관리 UI 왼쪽 네비게이션 순서(Ui/web/index.html의 button.nav-btn[data-tab] — test_shoot_server가 대조한다)
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about", "logs",
]

# 고급 전용 탭(사이드바 버튼에 data-level="advanced") — '고급 설정 보기'가 꺼진 기본 화면에서는 버튼이 숨어 누를 수 없다.
# 그 탭을 찍는 동안만 '고급 설정 보기'를 켠다(_SHOW_ADVANCED_JS — js/view.js를 ?view= 지정 창에서 불러 스위치 표시까지 켜지고, 저장하지 않는다).
ADVANCED_TABS = {"logs"}
```

(2) 고급 항목 보이기 스크립트 — 관리 패널의 `js/view.js` `setAdvanced`를 그대로 불러 사이드바 스위치도 켜진 모습으로 찍는다. `?view=simple|advanced` 지정 창에서만(그 창에서는 view.js가 저장하지 않는다 — 아니면 던져서 촬영을 멈춘다) —

바꾸기 전:
```python
  document.head.appendChild(style);
}"""
```
바꾼 뒤:
```python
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
```

(3) 촬영 주소 — 주소창 `?view=simple`로 기본 화면 고정 —

바꾸기 전:
```python
def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 다시 읽는다. data/ui_prefs.json에 저장된다."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(base_url, wait_until="networkidle")
```
바꾼 뒤:
```python
def shot_url(base_url: str) -> str:
    """촬영 주소 — 주소창 ?view=simple로 이 창에서만 기본 화면(고급 항목 숨김)을 고정한다. 저장되지 않는다(js/view.js)."""
    return base_url.rstrip("/") + "/?view=simple"


def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 기본 화면 주소로 다시 읽는다. 언어는 data/ui_prefs.json에 저장된다(촬영 뒤 되돌린다)."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(shot_url(base_url), wait_until="networkidle")
```

(4) `shoot()` 설명 첫 줄 —

바꾸기 전:
```python
    """탭 10종을 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다.
```
바꾼 뒤:
```python
    """사이드바 탭(TABS)을 모두 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다. 고급 전용 탭은 그 장면에서만 보인다.
```

(5) 탭 순회 — 고급 전용 탭은 누르기 전에 보이게, 찍은 뒤 다시 숨긴다 —

바꾸기 전:
```python
            for tab in TABS:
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
```
바꾼 뒤:
```python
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
```

- [ ] **Step 5: 번역 표**

새 문구는 `눌러서 기록·진단 탭의 로그로 이동` 하나, 없어지는 문구는 `눌러서 모니터링 탭의 로그로 이동` 하나다(`sync`가 지운다).

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task3.json`을 Write 도구로 만든다.

```json
{
  "눌러서 기록·진단 탭의 로그로 이동": "Click to open the log in the Logs & diagnostics tab"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `106 passed`

Run(저장소 루트): `$PY -m pytest scripts/docs scripts/i18n -q`
Expected: PASS — `68 passed`(scripts/docs 24 — 탭 목록 테스트 1개가 3개로 + scripts/i18n 44)

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/notice.js OpenMascotAI_Server/Ui/web/index.html scripts/docs/shoot_server.py scripts/docs/test_shoot_server.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 결과 알림·설명서 촬영이 '기록·진단' 탭을 따른다 — 알림 클릭은 보일 때만 그 탭, 촬영은 ?view=simple + 고급 탭만 그 장면에서 보이기

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: '기록·진단' 탭 나머지 — 진단 버튼·GPU/API 사용량·웹 검색 시험

모니터링의 GPU 사용량·API 사용량 카드를 새 하위 모듈 `logs/usage.js`로 옮기고(코드 그대로, DOM id 그대로), 목소리 탭(`ttsfilter.js`)의 RAG 테스트를 '웹 검색 시험' 카드로 옮긴다(버튼 이름 'RAG 테스트'와 결과 문구는 그대로 — 문구 다시 쓰기는 7단계). [진단 정보 복사]·[진단 묶음 저장]은 홈(모니터링 상태 카드)에도 남기고 '기록·진단' 탭에도 둔다. 진단 줄·준비 점검을 모으는 코드는 모니터링에 있고 모니터링이 `logs.js`를 import하므로, '기록·진단'의 두 버튼은 window 이벤트(`oma:diag-copy`·`oma:diag-bundle`, `detail.button` = 누른 버튼)로 모니터링에 넘긴다(순환 import 금지). 홈 버튼의 클릭 처리는 이벤트 객체가 `copyDiagnostics`의 인자로 들어가지 않게 화살표 함수로 감싼다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/logs.js` (전체 다시 쓰기 — Write)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (GPU·API 사용량 삭제, 진단 이벤트 받기)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js` (`opts.button`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` (RAG 테스트 삭제)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js`·`OpenMascotAI_Server/Ui/web/js/gpu_util.js`·`OpenMascotAI_Server/Ui/web/css/style.css` (주석)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_logs_tab_has_diagnostics_usage_and_web_search_test():
    """'기록·진단' 탭 나머지(스펙 2026-10-13 control-panel-ui §4-9) — [진단 정보 복사]·[진단 묶음 저장](홈의 같은 버튼과 같은 동작 —
    window 이벤트로 모니터링에 넘긴다, 누른 버튼을 잠근다), GPU·API 사용량 카드(logs/usage.js), 웹 검색 시험(목소리 탭의 RAG 테스트)."""
    logs = _read("tabs/logs.js")
    for needle in ('id="logs-diag-copy"', 'id="logs-diag-bundle"', '"oma:diag-copy"', '"oma:diag-bundle"', "detail: { button }",
                   "usage.gpuCardHtml()", "usage.apiCardHtml()", "usage.init(state)", 'id="logs-rag-test"',
                   '"/api/rag/test"', 't("웹 검색 시험")'):
        assert needle in logs, f"logs.js: {needle} 누락"
    usage = _read("tabs/logs/usage.js")
    for needle in ('id="mon-gpu-body"', 'id="mon-usage" hidden', 'on("gpu", onGpuTick)', 'on("status", applyStatus)',
                   "export function gpuCardHtml(", "export function apiCardHtml(", "export function init("):
        assert needle in usage, f"logs/usage.js: {needle} 누락"
    mon = _read("tabs/monitoring.js")
    for needle in ('window.addEventListener("oma:diag-copy"', 'window.addEventListener("oma:diag-bundle"',
                   "copyDiagnostics(e.detail && e.detail.button)", "() => copyDiagnostics()",
                   "async function copyDiagnostics(button)"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    for gone in ('id="mon-gpu-body"', 'id="mon-usage"', "function refreshUsage(", "function onGpuTick(", "usageVisible"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기록·진단 탭으로 옮겼다"
    assert "opts.button ||" in _fn_body(_read("tabs/monitoring/diag_bundle.js"), "export async function openBundlePreview(")
    tf = _read("tabs/ttsfilter.js")
    assert "/api/rag/test" not in tf and "tf-rag" not in tf and "onRagTest" not in tf
```

같은 파일의 기존 테스트 다섯을 새 자리에 맞춘다. `test_phase3_usage_ui_contracts`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    for needle in ("mon-usage", "/api/usage", "mon-usage-guard", "data-range", 'provider_mode === "api"',
                   "usageSeq",                                        # 늦게 온 응답이 다른 범위의 표를 덮지 않게
                   "if (!usageVisible && apiMode) refreshUsage()",    # 보이게 되는 전이에서 즉시 1회
                   "if (usageVisible) refreshUsage()",                # 30초 타이머는 보일 때만
                   "PURPOSE_LABELS", "mon-usage-scroll"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    # 탭 표시 시 즉시 1회(§2-4) — main.js가 쏘고 monitoring.js가 받는다
    assert "oma:tab-shown" in _read("main.js") and "oma:tab-shown" in mon
    # 모델명·프리셋은 서버 값 — refreshUsage 본문에서 innerHTML 금지
    start = mon.index("async function refreshUsage()")
    end = mon.index("\nfunction ", start + 1)
    assert "innerHTML" not in mon[start:end], "refreshUsage: innerHTML 금지"
```
바꾼 뒤:
```python
    usage = _read("tabs/logs/usage.js")                                        # 2단계에서 '기록·진단' 탭으로 옮겼다
    for needle in ("mon-usage", "/api/usage", "mon-usage-guard", "data-range", 'provider_mode === "api"',
                   "usageSeq",                                        # 늦게 온 응답이 다른 범위의 표를 덮지 않게
                   "if (!usageVisible && apiMode) refreshUsage()",    # 보이게 되는 전이에서 즉시 1회
                   "if (usageVisible) refreshUsage()",                # 30초 타이머는 보일 때만
                   "PURPOSE_LABELS", "mon-usage-scroll"):
        assert needle in usage, f"logs/usage.js: {needle} 누락"
    # 탭 표시 시 즉시 1회(§2-4) — main.js가 쏘고 logs/usage.js가 받는다('기록·진단' 탭을 열 때)
    assert "oma:tab-shown" in _read("main.js") and "oma:tab-shown" in usage and 'e.detail.tab === "logs"' in usage
    # 모델명·프리셋은 서버 값 — refreshUsage 본문에서 innerHTML 금지
    start = usage.index("async function refreshUsage()")
    end = usage.index("\nfunction ", start + 1)
    assert "innerHTML" not in usage[start:end], "refreshUsage: innerHTML 금지"
```

`test_gpu_selection_slots_follow_actual_gpu_count`:

바꾸기 전:
```python
    # 모니터링 탭도 같은 서명 규칙을 쓴다
    mon = _read("tabs/monitoring.js")
    assert "listSignature(" in mon
```
바꾼 뒤:
```python
    # GPU 사용량 카드('기록·진단' 탭 — 2단계에서 모니터링에서 옮김)도 같은 서명 규칙을 쓴다
    assert "listSignature(" in _read("tabs/logs/usage.js")
```

`test_boot_failure_ws_banner_and_hidden_polling`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    timer = mon[mon.index("usageTimer = setInterval("):]
    timer = timer[:timer.index("USAGE_REFRESH_MS")]
    assert "document.hidden" in timer and "refreshUsage()" in timer, "가려진 동안 사용량 폴링은 건너뛴다"
    assert '"visibilitychange"' in mon
```
바꾼 뒤:
```python
    usage = _read("tabs/logs/usage.js")                                        # API 사용량 카드는 '기록·진단' 탭(2단계)
    timer = usage[usage.index("usageTimer = setInterval("):]
    timer = timer[:timer.index("USAGE_REFRESH_MS")]
    assert "document.hidden" in timer and "refreshUsage()" in timer, "가려진 동안 사용량 폴링은 건너뛴다"
    assert '"visibilitychange"' in usage
```

`test_accessibility_labels_keyboard_escape_and_contrast`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    rows = _fn_body(mon, "function renderUsageRows(")
```
바꾼 뒤:
```python
    rows = _fn_body(_read("tabs/logs/usage.js"), "function renderUsageRows(")
```

`test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis` — 두 군데:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    tick = _fn_body(mon, "function onGpuTick(")
```
바꾼 뒤:
```python
    mon = _read("tabs/monitoring.js")
    usage = _read("tabs/logs/usage.js")                                        # GPU·API 사용량 카드는 '기록·진단' 탭(2단계)
    tick = _fn_body(usage, "function onGpuTick(")
```

바꾸기 전:
```python
    assert "cache_write_tokens" in _fn_body(mon, "function usageRow(") and 't("캐시 쓰기")' in mon
```
바꾼 뒤:
```python
    assert "cache_write_tokens" in _fn_body(usage, "function usageRow(") and 't("캐시 쓰기")' in usage
```

괄호 균형 목록:

바꾸기 전:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js"):
```
바꾼 뒤:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: FAIL — `7 failed`(새 테스트·괄호 균형·고친 기존 테스트 다섯) — `FileNotFoundError`(`tabs/logs/usage.js` 없음)와 새 테스트의 `AssertionError`(`id="logs-diag-copy"` 누락)

- [ ] **Step 3: `logs/usage.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js`를 아래 내용으로 만든다(Write 도구). 카드 HTML과 `gpuSig`부터 `guardText`까지는 `monitoring.js`의 것을 그대로 옮겼고, `init`·`applyStatus`는 모니터링의 해당 부분(범위 토글·30초 타이머·탭 표시·status의 API 사용량 처리)을 모은 것이다. `guardText`의 `"⏸️ 관찰 정지 — {0}"`는 번역 키라 글자(일시정지 기호 + 이모지 표시 선택자) 그대로 옮긴다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/usage.js
// '기록·진단' 탭의 사용량 카드 두 장 — 모니터링 탭에서 옮겨 왔다(2단계, 스펙 2026-10-13 control-panel-ui §4-9, 동작 그대로).
//   · GPU 사용량 — 실제로 있는 GPU만 한 줄씩(이름·부하 %·사용량·막대). ws "gpu"(1초)와 /api/state 스냅샷으로 그리고, 목록 구성이
//     바뀐 틱에만 행을 다시 만든다(gpu_util.listSignature — 선택 슬롯 세 탭과 같은 규칙).
//   · API 사용량(3차 스펙 §2-2) — 저장 모드가 API일 때만 보인다(ws "status".provider_mode). GET /api/usage?range=today|month를
//     30초마다(창이 가려져 있으면 쉰다)·보이게 되는 순간·이 탭을 열 때·범위 토글에 다시 읽고, 늦게 온 옛 응답은 버린다.
// 모델명·프리셋·GPU 이름은 서버·드라이버 값이라 createElement/textContent로만 넣는다(HTML 주입 차단).
// 부르는 곳: tabs/logs.js(gpuCardHtml·apiCardHtml을 탭에 넣고 init(state)을 부른다).
// EN: Usage cards on the logs tab — per-GPU load/memory bars and the API token/cost table (API mode only), moved from the
//     monitoring tab unchanged.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../../gpu_util.js";
import { t, tErr, tMsg } from "../../i18n.js";

// API 사용량 카드(3차 스펙 §2-2) — API 모드에서만 보인다. 30초 주기 + 보이게 되는 순간 + 범위 토글에 새로고침.
let usageRange = "today";
let usageTimer = null;
let usageVisible = false;
let usageSeq = 0;            // 응답 순번 — 타이머 응답이 토글 뒤에 늦게 와서 다른 범위의 표를 덮지 않게 한다
const USAGE_REFRESH_MS = 30_000;

/** GPU 사용량 카드 HTML(행은 onGpuTick이 채운다). */
export function gpuCardHtml() {
  return `
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
      <div id="mon-gpu-body"></div>
    </div>`;
}

/** API 사용량 카드 HTML — 처음엔 숨김(저장 모드가 API일 때만 applyStatus가 보인다). */
export function apiCardHtml() {
  return `
    <div class="card" id="mon-usage" hidden>
      <div class="row card-head"><h3>${t("API 사용량")}</h3>
        <div class="seg" id="mon-usage-range">
          <button data-range="today" class="active">${t("오늘")}</button>
          <button data-range="month">${t("이달")}</button>
        </div>
      </div>
      <div class="mon-usage-scroll">
        <table id="mon-usage-table">
          <thead><tr><th>${t("모델")}</th><th>${t("입력")}</th><th>${t("출력")}</th><th>${t("캐시 읽기")}</th><th>${t("캐시 쓰기")}</th><th>${t("호출")}</th><th>${t("추정")}</th></tr></thead>
          <tbody id="mon-usage-body"></tbody>
        </table>
      </div>
      <div id="mon-usage-guard" class="muted"></div>
    </div>`;
}

/** 범위 토글·주기 조회·탭 표시·ws status/gpu를 배선하고 첫 화면을 그린다. logs.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
    btn.addEventListener("click", () => {
      usageRange = btn.dataset.range === "month" ? "month" : "today";
      for (const b of document.querySelectorAll("#mon-usage-range button")) {
        b.classList.toggle("active", b === btn);
      }
      refreshUsage();
    });
  }
  if (usageTimer === null) {
    // 창이 가려져 있으면(document.hidden) 쉬고, 다시 보이면 바로 1회(보고서 U16)
    usageTimer = setInterval(() => { if (document.hidden) return; if (usageVisible) refreshUsage(); }, USAGE_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (!document.hidden && usageVisible) refreshUsage(); });
  }
  // 탭 표시 시 즉시 1회(스펙 §2-4) — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "logs" && usageVisible) refreshUsage();
  });
  on("status", applyStatus);
  on("gpu", onGpuTick);
  applyStatus(state && state.status);
  onGpuTick(state && state.gpu);     // 첫 ws 틱(1초)까지 빈 카드로 두지 않는다
}

/** ws "status" — API 사용량 카드는 저장 모드가 API일 때만. 방금 보이게 됐으면 30초를 기다리지 않고 바로 채운다. */
function applyStatus(s) {
  const apiMode = Boolean(s) && s.provider_mode === "api";
  const usageCard = document.getElementById("mon-usage");
  if (usageCard) usageCard.hidden = !apiMode;
  if (!usageVisible && apiMode) refreshUsage();
  usageVisible = apiMode;
}

// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다(선택 슬롯 세 탭도 2026-09-11부터 같은 방식).
// 표기 규칙(usageText)·목록 서명(listSignature)은 gpu_util이 소유한다.
let gpuSig = "";     // 지금 그려진 GPU 구성의 서명 — 바뀔 때만 행을 다시 만든다

// ws "gpu" 이벤트(1초 주기) + init의 state.gpu
/** ws "gpu" 핸들러(1초) — 구성 서명이 바뀌면 행을 다시 짓고, 평소엔 막대·문구만 갱신한다. */
function onGpuTick(payload) {
  const body = document.getElementById("mon-gpu-body");
  if (!body) return;
  const list = (payload && payload.list) || [];
  const error = tMsg(payload, "error") || "";      // Vulkan 조회 실패 사유(error_i18n)

  // 1초마다 DOM을 통째로 새로 만들면 progress가 매 틱 깜빡인다 — 구성이 바뀐
  // 틱에서만 행을 다시 짓고, 평소에는 막대 값과 문구만 갱신한다.
  const sig = list.length ? listSignature(list) : `none:${error}`;
  if (sig !== gpuSig) {
    gpuSig = sig;
    buildGpuRows(body, list, error);
  }

  list.forEach((info, i) => {
    const bar = document.getElementById(`mon-gpu-bar-${i}`);
    const pct = document.getElementById(`mon-gpu-pct-${i}`);
    if (!bar || !pct) return;
    const value = usagePercent(info);
    bar.value = value === null ? 0 : value;    // 사용량 미지원이면 빈 막대
    pct.textContent = usageText(info);
    // 부하(보고서 U20) — gpu_load(0~100), 측정할 수 없는 GPU·플랫폼은 null이라 "—"
    const load = document.getElementById(`mon-gpu-load-${i}`);
    if (load) {
      const v = info.gpu_load;
      load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
    }
  });
}

// GPU 이름/오류 문구는 드라이버가 주는 값이라 textContent로만 넣는다(HTML 주입 차단).
/** GPU 사용량 카드의 행(이름·비율·progress)을 새로 만든다. 목록이 비면 사유 문구만. */
function buildGpuRows(body, list, error) {
  body.replaceChildren();
  if (!list.length) {
    // GPU가 없는 것과 Vulkan 조회가 실패한 것을 사유로 구분해 보여준다
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패");
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";

    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.textContent = gpuLabel(info);         // 이름 (용량MB) + 내장 그래픽이면 "(내장)"
    const load = document.createElement("span");
    load.className = "muted";
    load.id = `mon-gpu-load-${i}`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, load, pct);

    const bar = document.createElement("progress");
    bar.id = `mon-gpu-bar-${i}`;
    bar.max = 100;
    bar.value = 0;

    row.append(head, bar);
    body.appendChild(row);
  });
}

// ── API 사용량 카드 ─────────────────────────────────────────────────────────
// GET /api/usage?range=today|month — (프리셋, 모델, 용도)별 행을 모델 행(합계) 아래 용도별 행(접힘)으로 그린다.
// 모델명·프리셋은 서버 값이라 전부 createElement/textContent로만 넣는다(HTML 주입 차단).
// 사유·용도 라벨은 원문(모듈 최상위 상수는 표 로드 전에 평가된다) — 쓰는 곳에서 t()
const GUARD_REASONS = { hourly_limit: "시간당 호출 상한", daily_budget: "오늘 토큰 예산 소진" }; // loc-key
// 용도(Core/llm/providers/base.py PURPOSE_*) 한글 라벨 — 모르는 값은 원문
const PURPOSE_LABELS = {
  chat: "채팅", jarvis: "자비스", observe: "관찰", observe_speak: "관찰 발화", observe_lookup: "관찰 lookup", // loc-key
  notification: "알림", memory: "기억 추출", // loc-key
};

/** 정수를 천 단위 구분 문자열로. */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
/** 추정 금액을 달러 소수 4자리로. null이면 단가 미설정 문구. */
function fmtUsd(v) { return (v === null || v === undefined) ? t("단가 미설정") : `$${Number(v).toFixed(4)}`; }

/** td(또는 tag) 요소 하나를 textContent로 만든다. */
function cell(text, tag = "td") {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}

/** 사용량 표의 행(tr) — 라벨·입력·출력·캐시 읽기·캐시 쓰기·호출·추정. 캐시 쓰기는 추정 금액에 들어가는 몫이라 따로 보인다(S2 후속). */
function usageRow(cls, label, sums, usd) {
  const tr = document.createElement("tr");
  tr.className = cls;
  tr.append(cell(label), cell(fmtInt(sums.prompt_tokens)), cell(fmtInt(sums.completion_tokens)),
            cell(fmtInt(sums.cache_read_tokens)), cell(fmtInt(sums.cache_write_tokens)), cell(fmtInt(sums.calls)),
            cell(fmtUsd(usd)));
  return tr;
}

// 여러 행의 토큰·호출 합계 + 추정 금액 합(하나라도 null이면 null — 부분 합은 과소 추정이라 보이지 않는다)
/** 여러 행의 토큰·호출 합계와 추정 금액 합(하나라도 null이면 null). */
function sumRows(rows) {
  const sums = { prompt_tokens: 0, completion_tokens: 0, cache_read_tokens: 0, cache_write_tokens: 0, calls: 0 };
  let usd = 0;
  for (const r of rows) {
    for (const k of Object.keys(sums)) sums[k] += Number(r[k] || 0);
    if (usd !== null) usd = (r.estimated_usd === null || r.estimated_usd === undefined) ? null : usd + Number(r.estimated_usd);
  }
  return { sums, usd };
}

/** GET /api/usage?range=today|month로 사용량 표와 관찰 가드 문구를 갱신한다. 늦게 온 옛 응답은 버린다. */
async function refreshUsage() {
  const body = document.getElementById("mon-usage-body");
  const guard = document.getElementById("mon-usage-guard");
  if (!body || !guard) return;
  const seq = ++usageSeq;
  let data;
  try {
    data = await api.get(`/api/usage?range=${usageRange}`);
  } catch (err) {
    if (seq !== usageSeq) return;
    guard.textContent = t("사용량 조회 실패: {0}", tErr(err));
    return;
  }
  if (seq !== usageSeq) return;    // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  renderUsageRows(body, data.rows || [], data.totals || {}, data.cost || {});
  guard.textContent = guardText(data.observe_guard);
}

/** (프리셋, 모델)별 합계 행 + 접힌 용도별 행 + 총합 행을 tbody에 그린다. */
function renderUsageRows(body, rows, totals, cost) {
  body.replaceChildren();
  if (!rows.length) {
    const tr = document.createElement("tr");
    const td = cell(t("기록 없음"));
    td.colSpan = 7;
    td.className = "muted";
    tr.appendChild(td);
    body.appendChild(tr);
    return;
  }
  // (preset, model)로 묶는다 — 서버가 preset, model, purpose 순으로 정렬해 주므로 순서는 그대로
  const groups = new Map();
  for (const r of rows) {
    const key = `${r.preset}/${r.model}`;
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(r);
  }
  for (const [, group] of groups) {
    const { sums, usd } = sumRows(group);
    const modelRow = usageRow("mon-usage-model", `${group[0].model} (${group[0].preset})`, sums, usd);
    modelRow.style.cursor = "pointer";
    modelRow.title = t("클릭하면 용도별로 펼칩니다");
    // 키보드로도 펼친다(보고서 U14) — Tab으로 와서 Enter·Space
    modelRow.tabIndex = 0;
    modelRow.setAttribute("role", "button");
    modelRow.setAttribute("aria-expanded", "false");
    const detail = group.map((r) => {
      const tr = usageRow("mon-usage-purpose", PURPOSE_LABELS[r.purpose] ? t(PURPOSE_LABELS[r.purpose]) : r.purpose, r, r.estimated_usd);
      tr.hidden = true;
      return tr;
    });
    /** 용도별 행을 펼치거나 접는다. */
    const toggle = () => {
      for (const tr of detail) tr.hidden = !tr.hidden;
      modelRow.setAttribute("aria-expanded", String(!detail[0].hidden));
    };
    modelRow.addEventListener("click", toggle);
    modelRow.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") { e.preventDefault(); toggle(); }
    });
    body.append(modelRow, ...detail);
  }
  body.appendChild(usageRow("mon-usage-total", t("총합"), totals, cost.estimated_usd));
}

// observe_guard: null = 메인 서버 꺼짐·/hb/state 미응답(기동 중)·로컬 모드, paused면 사유, 아니면 시간당·오늘 사용량
/** observe_guard 객체를 한 줄 문구로 — 없음 / 정지(사유) / 정상(시간당·오늘 사용량). */
function guardText(g) {
  if (!g) return t("관찰 가드: 서버 꺼짐 또는 준비 중");
  if (g.paused) return t("⏸️ 관찰 정지 — {0}", GUARD_REASONS[g.reason] ? t(GUARD_REASONS[g.reason]) : (g.reason || ""));
  const limit = g.limit_per_hour ? String(g.limit_per_hour) : "∞";
  const budget = g.budget ? fmtInt(g.budget) : "∞";
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}
```

- [ ] **Step 4: `logs.js`를 다시 쓴다**

`OpenMascotAI_Server/Ui/web/js/tabs/logs.js`를 아래 내용으로 바꾼다(Write 도구, 덮어쓰기). Task 2의 로그 두 창 부분(탭을 열 때 맨 아래로 내리는 `oma:tab-shown` 처리 포함)은 그대로이고, 위에 진단 카드·아래에 사용량 카드 둘과 웹 검색 시험 카드가 붙는다. `onRagTest`는 `ttsfilter.js`의 것을 id만 `logs-rag-*`로 바꿔 옮겼다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs.js
// '기록·진단' 탭(고급 전용 — 사이드바 버튼·묶음 이름에 data-level="advanced", 스펙 2026-10-13 control-panel-ui §2·§4-9).
// 위에서부터 진단([진단 정보 복사]·[진단 묶음 저장]) · System 로그 · LLM 로그 · GPU 사용량 · API 사용량(API 모드에서만) · 웹 검색
// 시험 — 모두 다른 탭에서 옮겨 왔다(2단계, 동작 그대로).
//   · 로그 두 창(경고·오류만·복사·비우기·세로 크기 조절)과 System 로그 머리의 [진단 로그 파일](바로 저장, logs/diag_log.js).
//     줄은 ws "log"가 채우고(재연결이면 먼저 비운다 — 서버가 재생 버퍼를 다시 보낸다), 다른 탭과 main.js는 appendLog를 import해
//     System 로그창에 안내를 남긴다. main.js 탭 등록부 맨 앞이라 다른 탭이 그리기 전에 창이 생긴다.
//   · 진단 두 버튼 — 홈(모니터링) 상태 카드의 같은 버튼과 같은 동작이다. 진단 줄·준비 점검을 모으는 쪽이 모니터링이고 모니터링이
//     이 모듈을 import하므로, 반대로 부르지 않고 window 이벤트(oma:diag-copy·oma:diag-bundle, detail.button = 누른 버튼)로 넘긴다.
//   · GPU·API 사용량 카드 — logs/usage.js.
//   · 웹 검색 시험(버튼 이름은 아직 'RAG 테스트') — POST /api/rag/test로 ddgs 검색 1회(목소리 탭에서 옮김).
// 설정 키는 없다(main.js는 init만 부른다).
// EN: "Logs & diagnostics" tab (advanced only) — diagnostics buttons (handled by the monitoring module through window events),
//     the System / LLM log panes with the diagnostic-log-file toggle, GPU / API usage cards and the web-search test, all moved
//     from other tabs without behaviour changes. Other modules import appendLog; main.js boots this module first.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { copyText } from "../clipboard.js";
import { notify } from "../notice.js";
import * as diagLog from "./logs/diag_log.js";
import * as usage from "./logs/usage.js";
import { t, tErr, tMsg } from "../i18n.js";

const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 진단 버튼·로그 도구·사용량 카드·웹 검색 시험·ws log/reconnect를 배선한다. main.js가 부팅 때 맨 먼저 부른다. */
export function init(state) {
  document.getElementById("tab-logs").innerHTML = `
    <div class="card" id="logs-diag">
      <div class="row"><h3>${t("진단")}</h3><span class="spacer"></span>
        <button id="logs-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="logs-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
        ${diagLog.toggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>
    ${usage.gpuCardHtml()}
    ${usage.apiCardHtml()}
    <div class="card" id="logs-rag">
      <h3>${t("웹 검색 시험")}</h3>
      <div class="row">
        <button id="logs-rag-test">${t("RAG 테스트")}</button>
        <span id="logs-rag-result" class="muted">${t("결과 : (버튼을 누르면 ddgs 웹 검색을 1회 실행합니다)")}</span>
      </div>
    </div>`;

  // 진단 두 버튼 → 모니터링(window 이벤트, 순환 import 금지) — 누른 버튼을 실어 보내 그 버튼을 잠근다
  for (const [id, type] of [["logs-diag-copy", "oma:diag-copy"], ["logs-diag-bundle", "oma:diag-bundle"]]) {
    const button = document.getElementById(id);
    button.addEventListener("click", () => window.dispatchEvent(new CustomEvent(type, { detail: { button } })));
  }
  document.getElementById("mon-sys-clear").addEventListener("click", () => clearPane("log-system"));
  document.getElementById("mon-llm-clear").addEventListener("click", () => clearPane("log-llm"));
  // 로그창 도구(보고서 U19) — 경고·오류만(정보 줄 숨김, 지우지 않는다)·복사(보이는 줄만)
  document.getElementById("mon-sys-problems").addEventListener("change", (e) => {
    const pane = document.getElementById("log-system");
    pane.classList.toggle("only-problems", e.target.checked);
    pane.scrollTop = pane.scrollHeight;
  });
  document.getElementById("mon-sys-copy").addEventListener("click", () => copyPane("log-system"));
  document.getElementById("mon-llm-copy").addEventListener("click", () => copyPane("log-llm"));
  diagLog.init({ report });          // 진단 로그 파일(바로 저장)
  usage.init(state);                 // GPU·API 사용량 카드(ws gpu·status, 30초 주기)
  document.getElementById("logs-rag-test").addEventListener("click", onRagTest);

  on("log", appendLog);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);

  // 숨은 탭에서는 스크롤 값이 0이라 꼬리를 따라가지 못한다 — '기록·진단'을 열 때 두 창을 맨 아래로(main.js showTab이 쏜다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "logs") return;
    for (const id of ["log-system", "log-llm"]) {
      const pane = document.getElementById(id);
      if (pane) pane.scrollTop = pane.scrollHeight;
    }
  });
}

/** 로그창 하나를 비운다. */
function clearPane(id) {
  const pane = document.getElementById(id);
  if (pane) pane.innerHTML = "";
}

/** System·LLM 로그창을 모두 비운다(재연결 시 재생 버퍼 중복 방지). */
function clearLogPanes() {
  clearPane("log-system");
  clearPane("log-llm");
}

/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
async function copyPane(id) {
  const pane = document.getElementById(id);
  if (!pane) return;
  const lines = Array.from(pane.children).filter((div) => div.offsetParent !== null || !pane.classList.contains("only-problems"))
    .map((div) => div.textContent);
  if (!lines.length) { report(t("복사할 로그가 없습니다"), "log-warning"); return; }
  try {
    await copyText(lines.join("\n"));
    report(t("로그 {0}줄을 복사했습니다", lines.length), "log-success");
  } catch (err) {
    report(t("로그를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

// ── 웹 검색 시험(스펙 §4-9 — 버튼 이름은 아직 'RAG 테스트') ───────────────────────
// ddgs 웹 검색 1회를 실제로 실행해 검색 차단 환경(방화벽·네트워크)을 진단한다.
// 첫 실행은 ddgs 지연 import 때문에 몇 초 걸릴 수 있다 (서버가 20초 타임아웃 보유).
/** [RAG 테스트] — POST /api/rag/test로 ddgs 검색 1회를 실행해 결과를 표시한다. */
async function onRagTest() {
  const button = document.getElementById("logs-rag-test");
  const result = document.getElementById("logs-rag-result");
  button.disabled = true;
  result.textContent = t("결과 : 검색 중... (첫 실행은 몇 초 걸립니다)");
  result.className = "muted";
  try {
    const out = await api.post("/api/rag/test");
    if (out && out.ok) {
      result.textContent =
        t("결과 : OK — {0}건, {1}ms (첫 결과: {2})", out.count ?? "", out.elapsed_ms ?? "", out.first_title ?? "");
      result.className = "log-success";
    } else {
      result.textContent = t("결과 : FAIL — {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류"));
      result.className = "log-error";
    }
  } catch (err) {
    result.textContent = t("결과 : FAIL — {0}", tErr(err));
    result.className = "log-error";
  } finally {
    button.disabled = false;
  }
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
```

- [ ] **Step 5: `monitoring.js`에서 GPU·API 사용량 빼기, 진단 이벤트 받기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`에 Edit 열한 번((9)는 두 번).

(1) import — GPU 표기 도우미는 진단 정보 글의 `gpuLabel`만 남는다 —

바꾸기 전:
```js
import { gpuLabel, listSignature, usagePercent, usageText } from "../gpu_util.js";
```
바꾼 뒤:
```js
import { gpuLabel } from "../gpu_util.js";
```

(2) API 사용량 상태 변수 —

바꾸기 전:
```js
// API 사용량 카드(3차 스펙 §2-2) — API 모드에서만 보인다. 30초 주기 + 보이게 되는 순간 + 범위 토글에 새로고침.
let usageRange = "today";
let usageTimer = null;
let usageVisible = false;
let usageSeq = 0;            // 응답 순번 — 타이머 응답이 토글 뒤에 늦게 와서 다른 범위의 표를 덮지 않게 한다
const USAGE_REFRESH_MS = 30_000;

// ── 시작하기 카드(보고서 U8) ──────────────────────────────────────────────────
```
바꾼 뒤:
```js
// ── 시작하기 카드(보고서 U8) ──────────────────────────────────────────────────
```

(3) 탭 HTML의 GPU·API 사용량 카드 —

바꾸기 전:
```js
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
      <div id="mon-gpu-body"></div>
    </div>
    <div class="card" id="mon-usage" hidden>
      <div class="row card-head"><h3>${t("API 사용량")}</h3>
        <div class="seg" id="mon-usage-range">
          <button data-range="today" class="active">${t("오늘")}</button>
          <button data-range="month">${t("이달")}</button>
        </div>
      </div>
      <div class="mon-usage-scroll">
        <table id="mon-usage-table">
          <thead><tr><th>${t("모델")}</th><th>${t("입력")}</th><th>${t("출력")}</th><th>${t("캐시 읽기")}</th><th>${t("캐시 쓰기")}</th><th>${t("호출")}</th><th>${t("추정")}</th></tr></thead>
          <tbody id="mon-usage-body"></tbody>
        </table>
      </div>
      <div id="mon-usage-guard" class="muted"></div>
    </div>
    ${remote.cardHtml()}`;
```
바꾼 뒤:
```js
    ${remote.cardHtml()}`;
```

(4) 범위 토글·30초 타이머·탭 표시 —

바꾸기 전:
```js
  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
    btn.addEventListener("click", () => {
      usageRange = btn.dataset.range === "month" ? "month" : "today";
      for (const b of document.querySelectorAll("#mon-usage-range button")) {
        b.classList.toggle("active", b === btn);
      }
      refreshUsage();
    });
  }
  if (usageTimer === null) {
    // 창이 가려져 있으면(document.hidden) 쉬고, 다시 보이면 바로 1회(보고서 U16)
    usageTimer = setInterval(() => { if (document.hidden) return; if (usageVisible) refreshUsage(); }, USAGE_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (!document.hidden && usageVisible) refreshUsage(); });
  }
  // 탭 표시 시 즉시 1회(스펙 §2-4) — main.js가 탭 전환마다 쏜다. 실행 정보·준비 점검도 이때 다시 읽는다
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "monitoring") return;
    if (usageVisible) refreshUsage();
    refreshRuntime();
    scheduleSetupCheck();
  });
```
바꾼 뒤:
```js
  // 탭 표시 시 실행 정보·준비 점검을 바로 다시 읽는다 — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "monitoring") return;
    refreshRuntime();
    scheduleSetupCheck();
  });
```

(5) 진단 버튼 — 홈 버튼은 인자 없이, '기록·진단' 탭 버튼은 window 이벤트로 —

바꾸기 전:
```js
  document.getElementById("mon-diag-copy").addEventListener("click", copyDiagnostics);
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
```
바꾼 뒤:
```js
  document.getElementById("mon-diag-copy").addEventListener("click", () => copyDiagnostics());
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  // '기록·진단' 탭의 같은 두 버튼(tabs/logs.js)은 window 이벤트로 이리로 온다 — 누른 버튼(detail.button)을 잠근다.
  // logs.js는 이 모듈이 import하는 쪽이라 거꾸로 부르지 않는다(순환 import 금지)
  window.addEventListener("oma:diag-copy", (e) => copyDiagnostics(e.detail && e.detail.button));
  window.addEventListener("oma:diag-bundle", (e) => diagBundle.openBundlePreview({ report, button: e.detail && e.detail.button }));
```

(6) ws `gpu` 구독 —

바꾸기 전:
```js
  on("gpu", onGpuTick);
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
```
바꾼 뒤:
```js
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
```

(7) 첫 GPU 그리기 —

바꾸기 전:
```js
  applyStatus(state.status);
  onGpuTick(state.gpu);              // 첫 ws 틱(1초)까지 빈 카드로 두지 않는다
```
바꾼 뒤:
```js
  applyStatus(state.status);
```

(8) `copyDiagnostics` — 누른 버튼을 받는다 —

바꾸기 전:
```js
/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음). */
async function copyDiagnostics() {
  const btn = document.getElementById("mon-diag-copy");
```
바꾼 뒤:
```js
/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음).
 *  button — 누른 버튼(복사하는 동안 잠근다). 없으면 상태 카드의 버튼('기록·진단' 탭의 버튼은 oma:diag-copy로 온다). */
async function copyDiagnostics(button) {
  const btn = button || document.getElementById("mon-diag-copy");
```

(9) `applyStatus`의 API 사용량 처리와 설명 —

바꾸기 전:
```js
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·모드 토글·API 사용량 카드 표시·LLM 백엔드 라벨을 갱신한다. */
```
바꾼 뒤:
```js
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·모드 토글·LLM 백엔드 라벨을 갱신한다. */
```

바꾸기 전:
```js
  renderModeToggle();

  // API 사용량 카드 — 저장 모드가 API일 때만. 방금 보이게 됐으면 30초를 기다리지 않고 바로 채운다.
  const apiMode = s.provider_mode === "api";
  const usageCard = document.getElementById("mon-usage");
  if (usageCard) usageCard.hidden = !apiMode;
  if (!usageVisible && apiMode) refreshUsage();
  usageVisible = apiMode;

  const lb = document.getElementById("st-llm-backend");
```
바꾼 뒤:
```js
  renderModeToggle();

  const lb = document.getElementById("st-llm-backend");
```

(10) 파일 끝의 GPU 사용량·API 사용량 구역 — `logs/usage.js`로 옮겼다. 실행 정보 줄이 쓰는 `fmtInt` 한 줄만 남긴다 —

바꾸기 전:
```js
// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다(선택 슬롯 세 탭도 2026-09-11부터 같은 방식).
// 표기 규칙(usageText)·목록 서명(listSignature)은 gpu_util이 소유한다.
let gpuSig = "";     // 지금 그려진 GPU 구성의 서명 — 바뀔 때만 행을 다시 만든다

// ws "gpu" 이벤트(1초 주기) + init의 state.gpu
/** ws "gpu" 핸들러(1초) — 구성 서명이 바뀌면 행을 다시 짓고, 평소엔 막대·문구만 갱신한다. */
function onGpuTick(payload) {
  const body = document.getElementById("mon-gpu-body");
  if (!body) return;
  const list = (payload && payload.list) || [];
  const error = tMsg(payload, "error") || "";      // Vulkan 조회 실패 사유(error_i18n)

  // 1초마다 DOM을 통째로 새로 만들면 progress가 매 틱 깜빡인다 — 구성이 바뀐
  // 틱에서만 행을 다시 짓고, 평소에는 막대 값과 문구만 갱신한다.
  const sig = list.length ? listSignature(list) : `none:${error}`;
  if (sig !== gpuSig) {
    gpuSig = sig;
    buildGpuRows(body, list, error);
  }

  list.forEach((info, i) => {
    const bar = document.getElementById(`mon-gpu-bar-${i}`);
    const pct = document.getElementById(`mon-gpu-pct-${i}`);
    if (!bar || !pct) return;
    const value = usagePercent(info);
    bar.value = value === null ? 0 : value;    // 사용량 미지원이면 빈 막대
    pct.textContent = usageText(info);
    // 부하(보고서 U20) — gpu_load(0~100), 측정할 수 없는 GPU·플랫폼은 null이라 "—"
    const load = document.getElementById(`mon-gpu-load-${i}`);
    if (load) {
      const v = info.gpu_load;
      load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
    }
  });
}

// GPU 이름/오류 문구는 드라이버가 주는 값이라 textContent로만 넣는다(HTML 주입 차단).
/** GPU 사용량 카드의 행(이름·비율·progress)을 새로 만든다. 목록이 비면 사유 문구만. */
function buildGpuRows(body, list, error) {
  body.replaceChildren();
  if (!list.length) {
    // GPU가 없는 것과 Vulkan 조회가 실패한 것을 사유로 구분해 보여준다
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패");
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";

    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.textContent = gpuLabel(info);         // 이름 (용량MB) + 내장 그래픽이면 "(내장)"
    const load = document.createElement("span");
    load.className = "muted";
    load.id = `mon-gpu-load-${i}`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, load, pct);

    const bar = document.createElement("progress");
    bar.id = `mon-gpu-bar-${i}`;
    bar.max = 100;
    bar.value = 0;

    row.append(head, bar);
    body.appendChild(row);
  });
}

// ── API 사용량 카드 ─────────────────────────────────────────────────────────
// GET /api/usage?range=today|month — (프리셋, 모델, 용도)별 행을 모델 행(합계) 아래 용도별 행(접힘)으로 그린다.
// 모델명·프리셋은 서버 값이라 전부 createElement/textContent로만 넣는다(HTML 주입 차단).
// 사유·용도 라벨은 원문(모듈 최상위 상수는 표 로드 전에 평가된다) — 쓰는 곳에서 t()
const GUARD_REASONS = { hourly_limit: "시간당 호출 상한", daily_budget: "오늘 토큰 예산 소진" }; // loc-key
// 용도(Core/llm/providers/base.py PURPOSE_*) 한글 라벨 — 모르는 값은 원문
const PURPOSE_LABELS = {
  chat: "채팅", jarvis: "자비스", observe: "관찰", observe_speak: "관찰 발화", observe_lookup: "관찰 lookup", // loc-key
  notification: "알림", memory: "기억 추출", // loc-key
};

/** 정수를 천 단위 구분 문자열로. */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
/** 추정 금액을 달러 소수 4자리로. null이면 단가 미설정 문구. */
function fmtUsd(v) { return (v === null || v === undefined) ? t("단가 미설정") : `$${Number(v).toFixed(4)}`; }

/** td(또는 tag) 요소 하나를 textContent로 만든다. */
function cell(text, tag = "td") {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}

/** 사용량 표의 행(tr) — 라벨·입력·출력·캐시 읽기·캐시 쓰기·호출·추정. 캐시 쓰기는 추정 금액에 들어가는 몫이라 따로 보인다(S2 후속). */
function usageRow(cls, label, sums, usd) {
  const tr = document.createElement("tr");
  tr.className = cls;
  tr.append(cell(label), cell(fmtInt(sums.prompt_tokens)), cell(fmtInt(sums.completion_tokens)),
            cell(fmtInt(sums.cache_read_tokens)), cell(fmtInt(sums.cache_write_tokens)), cell(fmtInt(sums.calls)),
            cell(fmtUsd(usd)));
  return tr;
}

// 여러 행의 토큰·호출 합계 + 추정 금액 합(하나라도 null이면 null — 부분 합은 과소 추정이라 보이지 않는다)
/** 여러 행의 토큰·호출 합계와 추정 금액 합(하나라도 null이면 null). */
function sumRows(rows) {
  const sums = { prompt_tokens: 0, completion_tokens: 0, cache_read_tokens: 0, cache_write_tokens: 0, calls: 0 };
  let usd = 0;
  for (const r of rows) {
    for (const k of Object.keys(sums)) sums[k] += Number(r[k] || 0);
    if (usd !== null) usd = (r.estimated_usd === null || r.estimated_usd === undefined) ? null : usd + Number(r.estimated_usd);
  }
  return { sums, usd };
}

/** GET /api/usage?range=today|month로 사용량 표와 관찰 가드 문구를 갱신한다. 늦게 온 옛 응답은 버린다. */
async function refreshUsage() {
  const body = document.getElementById("mon-usage-body");
  const guard = document.getElementById("mon-usage-guard");
  if (!body || !guard) return;
  const seq = ++usageSeq;
  let data;
  try {
    data = await api.get(`/api/usage?range=${usageRange}`);
  } catch (err) {
    if (seq !== usageSeq) return;
    guard.textContent = t("사용량 조회 실패: {0}", tErr(err));
    return;
  }
  if (seq !== usageSeq) return;    // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  renderUsageRows(body, data.rows || [], data.totals || {}, data.cost || {});
  guard.textContent = guardText(data.observe_guard);
}

/** (프리셋, 모델)별 합계 행 + 접힌 용도별 행 + 총합 행을 tbody에 그린다. */
function renderUsageRows(body, rows, totals, cost) {
  body.replaceChildren();
  if (!rows.length) {
    const tr = document.createElement("tr");
    const td = cell(t("기록 없음"));
    td.colSpan = 7;
    td.className = "muted";
    tr.appendChild(td);
    body.appendChild(tr);
    return;
  }
  // (preset, model)로 묶는다 — 서버가 preset, model, purpose 순으로 정렬해 주므로 순서는 그대로
  const groups = new Map();
  for (const r of rows) {
    const key = `${r.preset}/${r.model}`;
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(r);
  }
  for (const [, group] of groups) {
    const { sums, usd } = sumRows(group);
    const modelRow = usageRow("mon-usage-model", `${group[0].model} (${group[0].preset})`, sums, usd);
    modelRow.style.cursor = "pointer";
    modelRow.title = t("클릭하면 용도별로 펼칩니다");
    // 키보드로도 펼친다(보고서 U14) — Tab으로 와서 Enter·Space
    modelRow.tabIndex = 0;
    modelRow.setAttribute("role", "button");
    modelRow.setAttribute("aria-expanded", "false");
    const detail = group.map((r) => {
      const tr = usageRow("mon-usage-purpose", PURPOSE_LABELS[r.purpose] ? t(PURPOSE_LABELS[r.purpose]) : r.purpose, r, r.estimated_usd);
      tr.hidden = true;
      return tr;
    });
    /** 용도별 행을 펼치거나 접는다. */
    const toggle = () => {
      for (const tr of detail) tr.hidden = !tr.hidden;
      modelRow.setAttribute("aria-expanded", String(!detail[0].hidden));
    };
    modelRow.addEventListener("click", toggle);
    modelRow.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") { e.preventDefault(); toggle(); }
    });
    body.append(modelRow, ...detail);
  }
  body.appendChild(usageRow("mon-usage-total", t("총합"), totals, cost.estimated_usd));
}

// observe_guard: null = 메인 서버 꺼짐·/hb/state 미응답(기동 중)·로컬 모드, paused면 사유, 아니면 시간당·오늘 사용량
/** observe_guard 객체를 한 줄 문구로 — 없음 / 정지(사유) / 정상(시간당·오늘 사용량). */
function guardText(g) {
  if (!g) return t("관찰 가드: 서버 꺼짐 또는 준비 중");
  if (g.paused) return t("⏸️ 관찰 정지 — {0}", GUARD_REASONS[g.reason] ? t(GUARD_REASONS[g.reason]) : (g.reason || ""));
  const limit = g.limit_per_hour ? String(g.limit_per_hour) : "∞";
  const budget = g.budget ? fmtInt(g.budget) : "∞";
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}
```
바꾼 뒤:
```js
// ── 숫자 표기 ─────────────────────────────────────────────────────────────────
/** 정수를 천 단위 구분 문자열로(실행 정보 줄의 컨텍스트 토큰 수). */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
```

> 이 구간(약 195줄)은 모니터링 파일의 끝까지다. Edit의 old_string이 너무 길면 파일을 Read로 열어 `// ── GPU 사용량 카드` 줄부터 파일 끝까지를 그대로 복사해 쓴다. `guardText`의 `"⏸️ 관찰 정지 — {0}"`는 일시정지 기호 뒤에 이모지 표시 선택자(U+FE0F)가 붙어 있다 — 복사하면서 빠지면 Edit가 앵커를 못 찾는다.

- [ ] **Step 6: `diag_bundle.js` — 누른 버튼을 잠근다**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js`에 Edit 두 번.

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring.js([진단 묶음 저장] 버튼 → openBundlePreview).
```
바꾼 뒤:
```js
// 부르는 곳: tabs/monitoring.js([진단 묶음 저장] 버튼 → openBundlePreview — '기록·진단' 탭의 같은 버튼은 window 이벤트로 모니터링을 거친다).
```

바꾸기 전:
```js
 * opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). 미리보기를 못 받으면 사유만 알린다.
 */
export async function openBundlePreview(opts = {}) {
  const report = typeof opts.report === "function" ? opts.report : () => {};
  const button = document.getElementById("mon-diag-bundle");
```
바꾼 뒤:
```js
 * opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). opts.button — 누른 버튼(미리보기를 받는 동안 잠근다,
 * 없으면 모니터링 상태 카드의 버튼). 미리보기를 못 받으면 사유만 알린다.
 */
export async function openBundlePreview(opts = {}) {
  const report = typeof opts.report === "function" ? opts.report : () => {};
  const button = opts.button || document.getElementById("mon-diag-bundle");
```

- [ ] **Step 7: `ttsfilter.js`에서 RAG 테스트 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js`에 Edit 일곱 번((1)·(2)는 두 번씩).

(1) 머리 주석 —

바꾸기 전:
```js
//   · RAG 테스트 → POST /api/rag/test — ddgs 웹 검색 1회 실행 (검색 차단 진단,
//     2026-08-07 SQL 탭에서 이사 — 기능 진단이라 이 탭이 소속에 맞다)
```
바꾼 뒤:
```js
//   · RAG 테스트(웹 검색 시험)는 '기록·진단' 탭(tabs/logs.js)으로 옮겼다(2단계, 스펙 2026-10-13 control-panel-ui §4-9)
```

바꾸기 전:
```js
// EN: TTS/filter tab — TTS mode/language, reference voices (with preview), speaking speed, emotion-filter GPU, web search
//     toggle and RAG test; aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js.
```
바꾼 뒤:
```js
// EN: TTS/filter tab — TTS mode/language, reference voices (with preview), speaking speed, emotion-filter GPU and the web
//     search toggle; aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js (RAG test → tabs/logs.js).
```

(2) import — `api`·`tErr`·`tMsg`는 RAG 테스트만 썼다 —

바꾸기 전:
```js
import { api } from "../api.js";
import { on } from "../ws.js";
```
바꾼 뒤:
```js
import { on } from "../ws.js";
```

바꾸기 전:
```js
import { t, tErr, tMsg } from "../i18n.js";
```
바꾼 뒤:
```js
import { t } from "../i18n.js";
```

(3) 웹 검색 카드의 RAG 테스트 줄 —

바꾸기 전:
```js
      </div>
      <div class="row">
        <button id="tf-rag-test">${t("RAG 테스트")}</button>
        <span id="tf-rag-result" class="muted">${t("결과 : (버튼을 누르면 ddgs 웹 검색을 1회 실행합니다)")}</span>
      </div>
    </div>`;
```
바꾼 뒤:
```js
      </div>
    </div>`;
```

(4) 배선 —

바꾸기 전:
```js
  radios("tf-filter-use").forEach((r) => r.addEventListener("change", syncFilterGpuSlots));
  document.getElementById("tf-rag-test").addEventListener("click", onRagTest);
```
바꾼 뒤:
```js
  radios("tf-filter-use").forEach((r) => r.addEventListener("change", syncFilterGpuSlots));
```

(5) `onRagTest` 구역 —

바꾸기 전:
```js
// ── RAG 진단 ─────────────────────────────────────────────────────────────────
// ddgs 웹 검색 1회를 실제로 실행해 검색 차단 환경(방화벽·네트워크)을 진단한다.
// 첫 실행은 ddgs 지연 import 때문에 몇 초 걸릴 수 있다 (서버가 20초 타임아웃 보유).
/** [RAG 테스트] — POST /api/rag/test로 ddgs 검색 1회를 실행해 결과를 표시한다. */
async function onRagTest() {
  const button = document.getElementById("tf-rag-test");
  const result = document.getElementById("tf-rag-result");
  button.disabled = true;
  result.textContent = t("결과 : 검색 중... (첫 실행은 몇 초 걸립니다)");
  result.className = "muted";
  try {
    const out = await api.post("/api/rag/test");
    if (out && out.ok) {
      result.textContent =
        t("결과 : OK — {0}건, {1}ms (첫 결과: {2})", out.count ?? "", out.elapsed_ms ?? "", out.first_title ?? "");
      result.className = "log-success";
    } else {
      result.textContent = t("결과 : FAIL — {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류"));
      result.className = "log-error";
    }
  } catch (err) {
    result.textContent = t("결과 : FAIL — {0}", tErr(err));
    result.className = "log-error";
  } finally {
    button.disabled = false;
  }
}

// ── TTS 종속 위젯 활성화 (_update_tts_ui_state 줄 204~221) ───────────────────
```
바꾼 뒤:
```js
// ── TTS 종속 위젯 활성화 (_update_tts_ui_state 줄 204~221) ───────────────────
```

- [ ] **Step 8: 다른 파일의 주석 맞추기**

`OpenMascotAI_Server/Ui/web/js/tabs/llm.js` —

바꾸기 전:
```js
// 3차 사용량 카드(monitoring.js refreshUsage)와 같은 패턴 — 늦게 온 옛 응답이 새 줄을 덮지 않게 한다.
```
바꾼 뒤:
```js
// 3차 사용량 카드(logs/usage.js refreshUsage)와 같은 패턴 — 늦게 온 옛 응답이 새 줄을 덮지 않게 한다.
```

`OpenMascotAI_Server/Ui/web/js/gpu_util.js` — 두 줄 —

바꾸기 전:
```js
// GPU 사용량 표기 공통 규칙 — LLM 탭 · TTS/필터 탭 · 모니터링 탭이 같은 문구를 쓴다.
```
바꾼 뒤:
```js
// GPU 사용량 표기 공통 규칙 — LLM 탭 · TTS/필터 탭 · 기록·진단 탭이 같은 문구를 쓴다.
```

바꾸기 전:
```js
// 호출처: tabs/llm/gpu.js · tabs/ttsfilter/aux_gpu.js · tabs/asr.js(선택 슬롯) · tabs/monitoring.js(GPU 카드).
```
바꾼 뒤:
```js
// 호출처: tabs/llm/gpu.js · tabs/ttsfilter/aux_gpu.js · tabs/asr.js(선택 슬롯) · tabs/logs/usage.js(GPU 카드) · tabs/monitoring.js(진단 정보).
```

`OpenMascotAI_Server/Ui/web/css/style.css` — 두 줄 —

바꾸기 전:
```css
/* ── GPU 사용량 행 (모니터링 탭) ──────────────────────────────────────── */
```
바꾼 뒤:
```css
/* ── GPU 사용량 행 ('기록·진단' 탭 — tabs/logs/usage.js) ──────────────────────── */
```

바꾸기 전:
```css
/* API 사용량 카드(모니터링, API 모드에서만) — 모델 행 클릭으로 용도별 행이 펼쳐진다 */
```
바꾼 뒤:
```css
/* API 사용량 카드('기록·진단' 탭 — tabs/logs/usage.js, API 모드에서만) — 모델 행 클릭으로 용도별 행이 펼쳐진다 */
```

- [ ] **Step 9: 번역 표**

새 문구는 `진단`(카드 제목)·`웹 검색 시험`(카드 제목) 둘이다.

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task4.json`을 Write 도구로 만든다.

```json
{
  "진단": "Diagnostics",
  "웹 검색 시험": "Web search test"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 10: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `107 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`

- [ ] **Step 11: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/gpu_util.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): '기록·진단' 탭에 진단 버튼·GPU/API 사용량·웹 검색 시험 — 모니터링·목소리 탭에서 옮김(진단 버튼은 window 이벤트로 홈과 공유)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 새 탭 '기기 연결' — 다른 기기 접속 카드 이사 + 연결된 기기 목록

`js/tabs/monitoring/remote.js`를 `js/tabs/devices/remote.js`로 옮기고(`git mv`, 내용은 머리 주석만 바뀐다 — 상대 import 깊이가 같다), 새 탭 모듈 `js/tabs/devices.js`가 그 카드를 그리고 모듈 계약(`applyConfig`·`collectConfig`·`validateConfig`·`onSaved` — 설정 키 `ALLOW_REMOTE`·`MAIN_SERVER_HOST`·`AUDIO_SERVER_HOST`)을 넘긴다. 같은 탭에 '연결된 기기' 카드를 더한다 — 홈 "접속:" 줄과 같은 `/api/server/runtime`의 `client_list`를, 이 탭이 보이는 동안 5초마다·탭을 열 때 읽는다(표시 규칙은 Task 1의 `client_list.js`). 기기 이름은 사용자 데이터라 `textContent`로만 넣고 `data-user-text`를 붙인다(1단계 수집기가 기본 화면 글 검사에서 뺀다 — 스펙 §9-1). 홈의 "접속:" 한 줄은 3단계(홈 다시 짜기)까지 그대로 둔다. 사이드바 버튼은 지금 목록의 '라이브러리' 다음에 넣는다(순서·이름은 Task 9).

**Files:**
- Move: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js` → `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` (머리 주석)
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/devices.js`
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (`devices` 버튼·`#tab-devices`)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import·등록부)
- Modify: `OpenMascotAI_Server/Ui/web/js/docs.js` (`PAGES.devices`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (다른 기기 접속 카드·모듈 계약 삭제)
- Modify: `scripts/docs/shoot_server.py` (`TABS`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_devices_tab_owns_remote_access_and_lists_clients():
    """'기기 연결' 탭(스펙 2026-10-13 control-panel-ui §2·§4-4) — 모니터링의 "다른 기기에서 접속" 카드(devices/remote.js)와 모듈 계약
    (설정 키 ALLOW_REMOTE·두 바인드 주소)을 옮기고, '연결된 기기' 카드는 /api/server/runtime의 client_list를 이 탭이 보이는 동안
    다시 읽는다. 기기 이름은 textContent로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1)."""
    html = _index_html()
    assert '<button class="nav-btn" data-tab="devices">' in html and '<section id="tab-devices" class="tab"></section>' in html
    dev = _read("tabs/devices.js")
    for needle in ('getElementById("tab-devices")', 'from "./devices/remote.js"', '"/api/server/runtime"', "client_list",
                   'e.detail.tab === "devices"', "document.hidden", "dataset.userText", 't("연결된 기기 없음")',
                   'from "../client_list.js"', "export function onSaved("):
        assert needle in dev, f"devices.js: {needle} 누락"
    rc = _fn_body(dev, "function renderClients(")
    assert "innerHTML" not in rc and "textContent" in rc and "client_id" not in rc
    assert not os.path.exists(os.path.join(WEB, "tabs", "monitoring", "remote.js")), "remote.js는 tabs/devices/로 옮겼다"
    mon = _read("tabs/monitoring.js")
    for gone in ("remote.cardHtml", "remote.init(", 'from "./monitoring/remote.js"', "export function collectConfig(",
                 "export function applyConfig(", "export function validateConfig("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기기 연결 탭으로 옮겼다"
    main = _read("main.js")
    assert 'import * as devices from "./tabs/devices.js";' in main and re.search(r"const tabs = \{[^}]*\bdevices\b", main)
    assert _docs_pages()["devices"] == "server/monitoring"
```

다른 기기 접속 카드를 읽는 기존 테스트 셋의 경로와 계약 위치를 바꾼다. `test_w3_remote_access_card_toggle_addresses_and_token` — 두 군데:

바꾸기 전:
```python
    remote = _read("tabs/monitoring/remote.js")
    for needle in ('id="mon-allow-remote"', 'id: "mon-main-host"', 'id: "mon-audio-host"', 't("다른 기기에서 접속 허용")',
```
바꾼 뒤:
```python
    remote = _read("tabs/devices/remote.js")                                   # 2단계에서 '기기 연결' 탭으로 옮겼다
    for needle in ('id="mon-allow-remote"', 'id: "mon-main-host"', 'id: "mon-audio-host"', 't("다른 기기에서 접속 허용")',
```

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    for needle in ("remote.cardHtml()", "remote.init(", "export function collectConfig()", "export function applyConfig(",
                   "export function validateConfig()", "remote.collect()", "remote.validate()", "remote.applyConfig(data)"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```
바꾼 뒤:
```python
    dev = _read("tabs/devices.js")                                             # 모듈 계약은 '기기 연결' 탭이 넘긴다(2단계)
    for needle in ("remote.cardHtml()", "remote.init(", "export function collectConfig()", "export function applyConfig(",
                   "export function validateConfig()", "remote.collect()", "remote.validate()", "remote.applyConfig(data)",
                   "remote.onSaved(result)"):
        assert needle in dev, f"devices.js: {needle} 누락"
```

`test_w3_remote_loopback_rule_matches_the_server`:

바꾸기 전:
```python
    remote = _read("tabs/monitoring/remote.js")
    body = _fn_body(remote, "export function isLoopback(")
```
바꾼 뒤:
```python
    remote = _read("tabs/devices/remote.js")
    body = _fn_body(remote, "export function isLoopback(")
```

`test_firewall_guide_link_wiring`:

바꾸기 전:
```python
    remote = _read(os.path.join("tabs", "monitoring", "remote.js"))
```
바꾼 뒤:
```python
    remote = _read(os.path.join("tabs", "devices", "remote.js"))
```

괄호 균형 목록 — 옮긴 파일과 새 모듈:

바꾸기 전:
```python
                "tabs/memory.js", "tabs/monitoring.js", "tabs/monitoring/remote.js", "tabs/monitoring/panel_prefs.js",
```
바꾼 뒤:
```python
                "tabs/memory.js", "tabs/monitoring.js", "tabs/devices/remote.js", "tabs/monitoring/panel_prefs.js",
```

바꾸기 전:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js"):
```
바꾼 뒤:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js", "tabs/devices.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: FAIL — `5 failed`(새 테스트·괄호 균형·다른 기기 접속 테스트 셋) — `FileNotFoundError`(`tabs/devices/remote.js`·`tabs/devices.js` 없음)와 새 테스트의 `AssertionError`(`data-tab="devices"` 없음)

- [ ] **Step 3: `remote.js` 옮기기**

Run(저장소 루트, Bash): `mkdir -p OpenMascotAI_Server/Ui/web/js/tabs/devices && git mv OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js`
(PowerShell이면 `New-Item -ItemType Directory -Force OpenMascotAI_Server/Ui/web/js/tabs/devices; git mv OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js`)
Expected: 출력 없음. `git status`에 `renamed: …/monitoring/remote.js -> …/devices/remote.js`


옮긴 `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js`의 머리 주석에 Edit 세 번(코드는 그대로 — `../../api.js` 같은 상대 import는 깊이가 같아 그대로 맞다).

바꾸기 전:
```js
// Ui/web/js/tabs/monitoring/remote.js
// 모니터링 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4) — 설명서 server/monitoring.md "다른 기기에서 접속" 절의 화면.
```
바꾼 뒤:
```js
// Ui/web/js/tabs/devices/remote.js
// '기기 연결' 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4 — 관리 패널 2단계에서 모니터링 탭에서 옮김) — 설명서
// server/monitoring.md "다른 기기에서 접속" 절의 화면.
```

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring.js(cardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig를 이리로 넘긴다).
```
바꾼 뒤:
```js
// 부르는 곳: tabs/devices.js(cardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig/onSaved를 이리로 넘긴다).
```

바꾸기 전:
```js
// ── 모듈 계약(tabs/monitoring.js가 그대로 넘긴다) ──────────────────────────────────
```
바꾼 뒤:
```js
// ── 모듈 계약(tabs/devices.js가 그대로 넘긴다) ─────────────────────────────────────
```

- [ ] **Step 4: `devices.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/devices.js`를 아래 내용으로 만든다(Write 도구). 모듈 계약 네 함수는 `monitoring.js`의 것을 그대로 옮겼다. 목록 서명은 `JSON.stringify`로 만든다(새 코드에 `\u` 이스케이프를 쓰지 않는다).

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/devices.js
// '기기 연결' 탭(스펙 2026-10-13 control-panel-ui §2·§4-4) — 모니터링 탭에서 옮겨 온 "다른 기기에서 접속" 카드(devices/remote.js —
// 허용 토글·두 바인드 주소는 [설정 적용], 접속 토큰은 바로)와 '연결된 기기' 카드(GET /api/server/runtime의 client_list — 이 탭이
// 보이는 동안 5초마다, 탭을 열 때 바로 읽는다. 홈의 "접속:" 줄과 같은 자료·같은 표시 규칙 client_list.js).
// 기기 이름은 기기가 보낸 글이라 textContent·title로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1).
// main.js가 init·applyConfig·collectConfig·validateConfig·onSaved를 부른다(설정 키는 다른 기기 접속 몫 — ALLOW_REMOTE·두 주소).
// EN: "Connected devices" tab — the remote-access card (moved from monitoring; Apply-saved toggle and addresses, instant
//     access token) and the list of connected devices from /api/server/runtime, refreshed while the tab is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import * as remote from "./devices/remote.js";
import { t } from "../i18n.js";

const REFRESH_MS = 5000;          // 이 탭이 보이는 동안 연결된 기기 목록을 다시 읽는 주기(모니터링 실행 정보와 같다)
let refreshTimer = null;
let refreshSeq = 0;               // 응답 순번 — 늦게 온 옛 응답이 새 목록을 덮지 않게
let listSig = "";                 // 지금 그려진 목록의 서명 — 같으면 DOM을 건드리지 않는다(떠 있는 풍선을 지우지 않게)

/** 결과 한 줄(System 로그 + 사이드바 알림) — 다른 기기 접속 카드가 접속 토큰 결과를 알릴 때 쓴다(보고서 U1). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 다른 기기 접속 카드·연결된 기기 목록 갱신을 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init() {
  document.getElementById("tab-devices").innerHTML = `
    ${remote.cardHtml()}
    <div class="card" id="dev-clients-card">
      <h3>${t("연결된 기기")}</h3>
      <div id="dev-clients"></div>
    </div>`;
  remote.init({ report });           // 토글·주소는 [설정 적용], 접속 토큰은 바로
  renderClients([]);
  // 탭을 열면 바로 한 번, 보이는 동안은 5초마다(창이 가려져 있으면 쉰다) — main.js가 탭 전환마다 oma:tab-shown을 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "devices") refreshClients();
  });
  if (refreshTimer === null) {
    refreshTimer = setInterval(() => { if (!document.hidden && devicesShown()) refreshClients(); }, REFRESH_MS);
  }
}

/** '기기 연결' 탭이 지금 보이는가(사이드바 활성 탭). */
function devicesShown() {
  const section = document.getElementById("tab-devices");
  return Boolean(section && section.classList.contains("active"));
}

/** GET /api/server/runtime의 client_list로 목록을 다시 그린다. 서버가 꺼져 있으면 빈 목록. 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). */
async function refreshClients() {
  const seq = ++refreshSeq;
  let data;
  try {
    data = await api.get("/api/server/runtime");
  } catch (_) {
    return;
  }
  if (seq !== refreshSeq) return;
  renderClients(data && data.running && Array.isArray(data.client_list) ? data.client_list : []);
}

/** 연결된 기기 줄들 — 이름(사용자 데이터)·종류·접속 시각, 주소는 줄의 풍선 도움말. 비면 "연결된 기기 없음". 서명이 같으면 다시 만들지 않는다. */
function renderClients(list) {
  const box = document.getElementById("dev-clients");
  if (!box) return;
  const items = list.map((raw) => {
    const c = raw && typeof raw === "object" ? raw : {};
    return { name: clientDisplayName(c), kind: clientKindLabel(c.kind), host: c.host || "-", ago: connectedAgoText(c.age_sec) };
  });
  const sig = JSON.stringify(items);
  if (sig === listSig) return;
  listSig = sig;
  box.replaceChildren();
  if (!items.length) {
    const empty = document.createElement("div");
    empty.className = "muted";
    empty.textContent = t("연결된 기기 없음");
    box.append(empty);
    return;
  }
  for (const it of items) {
    const row = document.createElement("div");
    row.className = "row dev-client";
    row.title = `${it.kind} · ${it.host} · ${it.ago}`;
    const name = document.createElement("span");
    name.className = "grow";
    name.dataset.userText = "";        // 기기가 보낸 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = it.name;
    const kind = document.createElement("span");
    kind.className = "muted";
    kind.textContent = it.kind;
    const ago = document.createElement("span");
    ago.className = "muted";
    ago.textContent = it.ago;
    row.append(name, kind, ago);
    box.append(row);
  }
}

// ── 모듈 계약(main.js) — 다른 기기 접속 카드(devices/remote.js)로 넘긴다 ──────────────
/** 설정 로드 값 중 이 탭 몫(다른 기기 접속 허용·두 바인드 주소·접속 토큰 상태)을 카드에 반영한다(있는 키만). */
export function applyConfig(data) {
  remote.applyConfig(data);
}

/** 이 탭의 저장 키(ALLOW_REMOTE·MAIN_SERVER_HOST·AUDIO_SERVER_HOST). 접속 토큰은 싣지 않는다. 순수 읽기. */
export function collectConfig() {
  return remote.collect();
}

/** 적용 전 검사(바꾼 바인드 주소가 주소 모양인가). 문제면 [{message, reveal}]. */
export function validateConfig() {
  return remote.validate();
}

/** 저장 결과 — 저장한 바인드 주소를 다른 기기 접속 카드의 새 기준으로 삼는다(바꾼 값만 검사하는 규칙). */
export function onSaved(result) {
  remote.onSaved(result);
}
```

- [ ] **Step 5: `monitoring.js`에서 다른 기기 접속 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`에 Edit 다섯 번.

(1) 머리 주석 두 줄 —

바꾸기 전:
```js
// 맨 아래 "다른 기기에서 접속" 카드(허용 토글·주소는 [설정 적용], 접속 토큰은 바로 — monitoring/remote.js, 보안 S2 2단계).
// main.js가 init(state)·applyConfig·collectConfig·validateConfig·onSaved(result)를 부른다(설정 키는 다른 기기 접속 몫뿐).
```
바꾼 뒤:
```js
// "다른 기기에서 접속" 카드와 그 설정 키는 '기기 연결' 탭(tabs/devices.js)으로 옮겼다(2단계).
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음).
```

(2) import —

바꾸기 전:
```js
import * as panelPrefs from "./monitoring/panel_prefs.js";
import * as remote from "./monitoring/remote.js";
```
바꾼 뒤:
```js
import * as panelPrefs from "./monitoring/panel_prefs.js";
```

(3) 탭 HTML 끝의 카드 —

바꾸기 전:
```js
      <div id="mon-diag-lines"></div>
    </div>
    ${remote.cardHtml()}`;
```
바꾼 뒤:
```js
      <div id="mon-diag-lines"></div>
    </div>`;
```

(4) 배선 —

바꾸기 전:
```js
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
  remote.init({ report });           // 다른 기기에서 접속 — 토글·주소는 [설정 적용], 접속 토큰은 바로
```
바꾼 뒤:
```js
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
```

(5) 모듈 계약 —

바꾸기 전:
```js
/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비가 바뀌었을 수 있어 시작하기 카드를 다시 점검하고,
 * 저장한 바인드 주소를 다른 기기 접속 카드의 새 기준으로 삼는다. */
export function onSaved(result) {
  if (result && result.ok) scheduleSetupCheck();
  remote.onSaved(result);
}

/** 모듈 계약 — 설정 로드 값 중 이 탭 몫(다른 기기 접속 허용·두 바인드 주소·접속 토큰 상태)을 카드에 반영한다(있는 키만). */
export function applyConfig(data) {
  remote.applyConfig(data);
}

/** 모듈 계약 — 이 탭의 저장 키(ALLOW_REMOTE·MAIN_SERVER_HOST·AUDIO_SERVER_HOST). 접속 토큰은 싣지 않는다. 순수 읽기. */
export function collectConfig() {
  return remote.collect();
}

/** 모듈 계약 — 적용 전 검사(바꾼 바인드 주소가 주소 모양인가). 문제면 [{message, reveal}]. */
export function validateConfig() {
  return remote.validate();
}
```
바꾼 뒤:
```js
/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비가 바뀌었을 수 있어 시작하기 카드를 다시 점검한다.
 * 이 탭에는 설정 키가 없다(다른 기기 접속 카드와 그 키는 '기기 연결' 탭 — tabs/devices.js). */
export function onSaved(result) {
  if (result && result.ok) scheduleSetupCheck();
}
```

- [ ] **Step 6: 사이드바·구역·등록부·설명서 링크·촬영 목록**

`OpenMascotAI_Server/Ui/web/index.html` 두 군데 —

바꾸기 전:
```html
    <button class="nav-btn" data-tab="library">라이브러리</button>
```
바꾼 뒤:
```html
    <button class="nav-btn" data-tab="library">라이브러리</button>
    <button class="nav-btn" data-tab="devices">기기 연결</button>
```

바꾸기 전:
```html
    <section id="tab-library" class="tab"></section>
```
바꾼 뒤:
```html
    <section id="tab-library" class="tab"></section>
    <section id="tab-devices" class="tab"></section>
```

`OpenMascotAI_Server/Ui/web/js/main.js` 두 군데 —

바꾸기 전:
```js
import * as library from "./tabs/library.js";
```
바꾼 뒤:
```js
import * as library from "./tabs/library.js";
import * as devices from "./tabs/devices.js";
```

바꾸기 전:
```js
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };
```
바꾼 뒤:
```js
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, devices, character, memory, sql, update };
```

`OpenMascotAI_Server/Ui/web/js/docs.js` —

바꾸기 전:
```js
  library: "server/library",
```
바꾼 뒤:
```js
  library: "server/library",
  devices: "server/monitoring",
```

`scripts/docs/shoot_server.py` —

바꾸기 전:
```python
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about", "logs",
```
바꾼 뒤:
```python
    "monitoring", "llm", "ttsfilter", "asr", "library", "devices",
    "character", "memory", "sql", "update", "about", "logs",
```

- [ ] **Step 7: 번역 표**

새 문구는 `기기 연결`(탭 이름)·`연결된 기기`(카드 제목)·`연결된 기기 없음`(빈 목록) 셋이다.

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task5.json`을 Write 도구로 만든다.

```json
{
  "기기 연결": "Connected devices",
  "연결된 기기": "Currently connected",
  "연결된 기기 없음": "No devices connected"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `108 passed`

Run(저장소 루트): `$PY -m pytest scripts/docs scripts/i18n -q`
Expected: PASS — `68 passed`

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/devices.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/docs.js scripts/docs/shoot_server.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 새 탭 '기기 연결' — 다른 기기에서 접속 카드(devices/remote.js) 이사 + 연결된 기기 목록

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

(`git mv`로 옮긴 원래 경로의 삭제는 이미 스테이징돼 있다 — `git status`에 `renamed`로 보인다.)

---

### Task 6: 대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' — 로컬/API 전환·저사양 이사

모니터링 상태 카드의 로컬/API 토글과 저사양·원래대로 묶음을 새 하위 모듈 `js/tabs/llm/provider_mode.js`로 옮겨 대화 모델(LLM) 탭 맨 위 카드로 그린다(로컬·API 두 화면 위라 어느 모드든 보인다). 동작은 그대로다 — 버튼은 같은 `oma:set-provider-mode` 이벤트를 쏘고(확인창·화면 전환·저장·재시작은 `main.js`), 강조는 폼 모드(`oma:provider-mode-view`), 저장 모드와 다르면 "(미적용)", 저사양·원래대로는 폼이 API일 때만 보이고 세 탭 폼만 바꾼다(저장 방식 바꾸기는 5단계). 칸 id는 탭에 맞춰 `llm-…`로 바꾸고 CSS·테스트를 함께 고친다. 옮긴 버튼을 가리키던 안내 두 줄("모니터링 탭에서 [로컬]", "모니터링 탭의 [API]")은 "이 탭 맨 위"로 고친다. 모니터링 머리 주석은 이 Task에서 2단계 끝 모습으로 다시 쓴다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (import·맨 위 카드·init·주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (토글·저사양 삭제, 머리 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`·`OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` (안내 문구)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`#llm-vram-presets`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_llm_tab_top_card_chooses_where_conversations_run():
    """대화 모델 탭 맨 위 '어디서 대화를 처리할까요?'(스펙 2026-10-13 control-panel-ui §2·§4-1) — 모니터링 상태 카드의 로컬/API 토글과
    저사양·원래대로를 옮겨 온다. 동작은 그대로 — 누르면 oma:set-provider-mode(main.js가 확인·저장), 강조는 폼 모드, 저장 모드와
    다르면 "(미적용)". 2단계는 자리만 옮긴다(고르기만 하고 [설정 적용]으로 저장하는 방식은 같은 스펙 §5-2, 5단계)."""
    pm = _read("tabs/llm/provider_mode.js")
    for needle in ('t("어디서 대화를 처리할까요?")', 'id="llm-mode-local"', 'id="llm-mode-api"', '"oma:set-provider-mode"',
                   '"oma:provider-mode-view"', 'on("status", applyStatus)', 't(" (미적용)")', "export function cardHtml(",
                   "export function init(", 'from "../logs.js"'):
        assert needle in pm, f"provider_mode.js: {needle} 누락"
    llm = _read("tabs/llm.js")
    assert 'import * as modeCard from "./llm/provider_mode.js";' in llm and "modeCard.init(state)" in llm
    top = llm[llm.index('document.getElementById("tab-llm").innerHTML'):]
    assert top.index("modeCard.cardHtml()") < top.index('<div id="llm-local-view">'), "로컬·API 두 화면 위(어느 모드든 보인다)"
    assert llm.index('document.getElementById("tab-llm").innerHTML') < llm.index("modeCard.init(state)") < llm.index("modelSelect.wire()"), \
        "카드 배선은 탭 DOM을 그린 뒤(먼저 부르면 getElementById가 null — 탭이 죽는다)"
    mon = _read("tabs/monitoring.js")
    for gone in ("mon-mode", "mon-vram-presets", "mon-low-vram", "oma:set-provider-mode", "LOW_VRAM_PREV_KEY", "formMode"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 대화 모델 탭으로 옮겼다"
    css = _read_css("style.css")
    assert "#llm-vram-presets:not([hidden])" in css and "#mon-vram-presets" not in css
    assert "모니터링 탭에서 [로컬]" not in _read("tabs/llm/api_view.js")
    assert "모니터링 탭의 [API]" not in _read("tabs/llm/gpu.js")
```

저사양·원래대로를 읽는 기존 테스트 둘을 옮긴 모듈과 새 id에 맞춘다. `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    assert 'id="mon-low-vram"' in mon and '"oma:apply-low-vram-preset"' in mon
    assert "이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)" in mon
    assert "TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로)" in mon
    assert 'title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다.' in mon
    # 버튼 핸들러 본문만 잘라 본다 — 핸들러 등록부터 바로 다음 등록(mon-vram-restore, §2-4)까지
    start = mon.index('getElementById("mon-low-vram")')
    handler = mon[start:mon.index('getElementById("mon-vram-restore")', start)]
```
바꾼 뒤:
```python
    pm = _read("tabs/llm/provider_mode.js")                                    # 2단계에서 대화 모델 탭 맨 위 카드로 옮겼다
    assert 'id="llm-low-vram"' in pm and '"oma:apply-low-vram-preset"' in pm
    assert "이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)" in pm
    assert "TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로)" in pm
    assert 'title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다.' in pm
    # 버튼 핸들러 본문만 잘라 본다 — 핸들러 등록부터 바로 다음 등록(llm-vram-restore, §2-4)까지
    start = pm.index('getElementById("llm-low-vram")')
    handler = pm[start:pm.index('getElementById("llm-vram-restore")', start)]
```

`test_low_vram_restore_contracts` — 읽는 파일(변수 이름 `mon`은 그대로 두고 `provider_mode.js`를 읽는다)과 id 여섯 줄:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    tf = _read("tabs/ttsfilter.js")
```
바꾼 뒤:
```python
    mon = _read("tabs/llm/provider_mode.js")                                   # 2단계에서 대화 모델 탭 맨 위 카드로 옮겼다
    tf = _read("tabs/ttsfilter.js")
```

바꾸기 전:
```python
    assert '<span id="mon-vram-presets" hidden>' in mon
    assert 'id="mon-low-vram"' in mon and 'id="mon-vram-restore"' in mon
    span_start = mon.index('<span id="mon-vram-presets"')
    span = mon[span_start:mon.index("</span>", span_start)]
    assert 'id="mon-low-vram"' in span and 'id="mon-vram-restore"' in span, "두 버튼은 묶음 안에서 hidden을 함께 받는다"
```
바꾼 뒤:
```python
    assert '<span id="llm-vram-presets" hidden>' in mon
    assert 'id="llm-low-vram"' in mon and 'id="llm-vram-restore"' in mon
    span_start = mon.index('<span id="llm-vram-presets"')
    span = mon[span_start:mon.index("</span>", span_start)]
    assert 'id="llm-low-vram"' in span and 'id="llm-vram-restore"' in span, "두 버튼은 묶음 안에서 hidden을 함께 받는다"
```

바꾸기 전:
```python
    assert 'getElementById("mon-vram-presets")' in render and 'formMode !== "api"' in render
```
바꾼 뒤:
```python
    assert 'getElementById("llm-vram-presets")' in render and 'formMode !== "api"' in render
```

바꾸기 전:
```python
    start = mon.index('getElementById("mon-vram-restore")')
    handler = mon[start:mon.index('getElementById("mon-diag-copy")', start)]
```
바꾼 뒤:
```python
    start = mon.index('getElementById("llm-vram-restore")')
    handler = mon[start:mon.index('"oma:provider-mode-view"', start)]
```

괄호 균형 목록:

바꾸기 전:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js", "tabs/devices.js"):
```
바꾼 뒤:
```python
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js", "tabs/devices.js",
                "tabs/llm/provider_mode.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: FAIL — `4 failed`(새 테스트·괄호 균형·저사양 테스트 둘) — `FileNotFoundError`(`tabs/llm/provider_mode.js` 없음)

- [ ] **Step 3: `llm/provider_mode.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`를 아래 내용으로 만든다(Write 도구). 상태 변수·저사양 직전 값 기억(`LOW_VRAM_PREV_KEY`~`clearLowVramPrev`)·버튼 처리·`renderModeToggle`은 `monitoring.js`의 것을 id만 `llm-…`로 바꿔 옮겼고, `applyStatus`는 모니터링 `applyStatus`의 모드 부분이다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/provider_mode.js
// 대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' 카드(스펙 2026-10-13 control-panel-ui §2·§4-1) — 모니터링 상태 카드에서 옮겨 온
// 로컬/API 토글과 저사양·원래대로 묶음(폼 모드가 API일 때만 보인다, 스펙 4차 §2·§2-4). 2단계는 자리만 옮기고 동작은 그대로다
// (고르기만 하고 [설정 적용]으로 저장하는 방식은 같은 스펙 §5-2, 5단계).
//   · [로컬]/[API]는 window 이벤트 oma:set-provider-mode를 쏜다 — 확인창·화면 전환·저장·재시작은 main.js가 맡는다.
//   · 강조 = 폼 모드(llm.js setProviderMode가 쏘는 oma:provider-mode-view), 저장 모드(ws "status".provider_mode)와 다르면 "(미적용)".
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다).
//     저사양이 바꾼 항목의 직전 값은 브라우저(localStorage oma.lowVramPrev, 막히면 세션 메모리)에 기억했다가 원래대로가 되돌린다.
// 부르는 곳: tabs/llm.js(cardHtml을 탭 맨 위에 넣고 init(state)을 부른다 — applyConfig보다 먼저라 첫 폼 모드 알림을 받는다).
// EN: Top card of the chat-model tab — the local/API switch (dispatches oma:set-provider-mode for main.js) and the low-VRAM /
//     restore presets, moved from the monitoring status card without behaviour changes.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../../ws.js";
import { appendLog } from "../logs.js";
import { t } from "../../i18n.js";

let savedMode = "local";     // 저장된 LLM 프로바이더 모드(status.provider_mode)
let formMode = "local";      // 대화 모델 탭 화면이 보여주는 모드(llm.js setProviderMode → oma:provider-mode-view)
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다
// 토글 강조는 폼 모드를 따른다 — 모델 ID 없이 처음 API로 바꿔 화면만 API인 동안(보고서 U6)이나 전환 저장이
// 400(base_url 등)으로 거부된 뒤에도 탭은 API 화면이므로 토글도 API로 보여야 혼동이 없다.
// 저장 모드와 다르면 "(미적용)"을 붙여 아직 저장 전임을 알린다.

// 저사양 직전 값(스펙 4차 §2-4) — 저사양이 실제로 바꾼 항목의 바꾸기 전 값을 브라우저에 기억해 두고
// "원래대로"가 되돌린다. 기억이 없으면 GPU 기본값. localStorage는 pywebview·프라이빗 모드에서 막힐 수 있어
// 모든 접근을 try/catch로 감싼다(실패해도 버튼 동작 자체는 막지 않는다).
const LOW_VRAM_PREV_KEY = "oma.lowVramPrev";
const VRAM_RESTORE_DEFAULTS = { TTS_MODE: 1, FILTER_USE_GPU: true, ASR_ENABLED: true };
// localStorage가 막힌 환경(pywebview 일부·프라이빗 모드)용 세션 메모리 미러 — 저장이 실패해도 이 세션 안에서는
// 기억이 유지된다. 읽기는 localStorage 값 || memPrev, 삭제는 둘 다.
let memPrev = null;

// 알려진 3키만 골라 형을 검사한다(TTS_MODE ∈ {0,1,2}, 나머지는 boolean). 유효 키가 하나도 없으면 null —
// 깨진 저장값(손으로 고친 JSON·옛 형식)이 되돌리기 값으로 새지 않게 하고, null이면 GPU 기본값으로 폴백한다.
/** 저사양 직전 값 객체를 알려진 3키·형 검사로 정화한다. 유효 키가 없으면 null. */
function sanitizeLowVramPrev(obj) {
  if (!obj || typeof obj !== "object" || Array.isArray(obj)) return null;
  const out = {};
  if (obj.TTS_MODE === 0 || obj.TTS_MODE === 1 || obj.TTS_MODE === 2) out.TTS_MODE = obj.TTS_MODE;
  if (typeof obj.FILTER_USE_GPU === "boolean") out.FILTER_USE_GPU = obj.FILTER_USE_GPU;
  if (typeof obj.ASR_ENABLED === "boolean") out.ASR_ENABLED = obj.ASR_ENABLED;
  return Object.keys(out).length ? out : null;
}

/** 기억된 저사양 직전 값 — localStorage 우선, 막혀 있으면 세션 메모리(memPrev). */
function readLowVramPrev() {
  let fromStorage = null;
  try {
    const raw = window.localStorage.getItem(LOW_VRAM_PREV_KEY);
    if (raw) fromStorage = sanitizeLowVramPrev(JSON.parse(raw));
  } catch (_) {
    fromStorage = null;
  }
  return fromStorage || memPrev;
}

// 이미 저장된 키는 덮지 않는다 — 저사양을 두 번 눌러도 최초 원값이 남아야 한다. 정화를 거친 값만 저장한다.
/** 새 직전 값을 기존 기억에 합쳐 저장한다(이미 있는 키는 유지). */
function mergeLowVramPrev(prev) {
  const merged = sanitizeLowVramPrev(Object.assign({}, sanitizeLowVramPrev(prev) || {}, readLowVramPrev() || {}));
  if (!merged) return;
  memPrev = merged;
  try {
    window.localStorage.setItem(LOW_VRAM_PREV_KEY, JSON.stringify(merged));
  } catch (_) { /* 저장 불가 환경 — memPrev만으로 이 세션 안에서 기억한다 */ }
}

/** 저사양 직전 값 기억을 localStorage·메모리 양쪽에서 지운다. */
function clearLowVramPrev() {
  memPrev = null;
  try { window.localStorage.removeItem(LOW_VRAM_PREV_KEY); } catch (_) { /* 무시 */ }
}

/** 카드 HTML — 고정 문구뿐. llm.js가 탭 맨 위(로컬·API 두 화면 위)에 넣는다. */
export function cardHtml() {
  return `
    <div class="card" id="llm-mode-card">
      <div class="row"><h3>${t("어디서 대화를 처리할까요?")}</h3>
        <div class="seg" id="llm-mode" title="${t("로컬: 이 PC의 llama-server. API: 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)")}">
          <button id="llm-mode-local" class="active">${t("로컬")}</button>
          <button id="llm-mode-api">API</button>
        </div>
        <span id="llm-vram-presets" hidden>
          <button id="llm-low-vram" title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="llm-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 설정 적용을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
    </div>`;
}

/** 버튼·저사양/원래대로·폼 모드 알림·ws status를 배선하고 첫 화면을 그린다. llm.js init이 탭을 그린 직후 부른다(state = /api/state). */
export function init(state) {
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(확인창·저장·재시작은 그쪽).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 저장 모드와 탭 화면이 어긋난 상태(모델 ID 없이 처음 API로 바꿔
  // 화면만 API인 동안 등, 보고서 U6)에서 저장 모드 버튼을 눌러 화면만 되돌리는 경로가 필요하다. 판정은 main.js가 한다.
  for (const mode of ["local", "api"]) {
    document.getElementById(`llm-mode-${mode}`).addEventListener("click", () => {
      window.dispatchEvent(new CustomEvent("oma:set-provider-mode", { detail: { mode } }));
    });
  }
  // 저사양 프리셋(스펙 4차 §2) — 보조 모델만 CPU/끄기로. 폼만 바꾸고 저장·재시작은 기존 "설정 적용"에 맡긴다.
  // 탭끼리는 import하지 않으므로 window 이벤트로 넘기고, 동기 디스패치라 detail.changed를 핸들러가 채운다.
  // dryRun으로 먼저 "바뀔 게 있나"를 세어 이미 저사양이면 확인창 없이 로그만 남긴다. llm.js도 같은 이벤트를
  // 구독해(dryRun이 아니면) 예상 VRAM을 다시 조회한다 — 이름·detail 계약을 바꾸면 그쪽도 함께 봐야 한다.
  // TTS는 GPU일 때만 CPU로 바꾸고 꺼짐은 그대로 둔다(ttsfilter.js가 판정) — 문구도 그 취지.
  // 실제 디스패치의 detail.prev에 각 탭이 "바꾸기 직전 값"을 넣어 주면(§2-4) localStorage에 합쳐 둔다.
  document.getElementById("llm-low-vram").addEventListener("click", () => {
    const probe = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: true, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)") });
      return;
    }
    if (!window.confirm(t("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    appendLog({ channel: "system", css: "log-info", message: t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다") });
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 확인창 → 실제 디스패치 순서이고, 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("llm-vram-restore").addEventListener("click", () => {
    const saved = readLowVramPrev();
    const values = Object.assign({}, saved || VRAM_RESTORE_DEFAULTS);
    const probe = new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: true, values, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 원래 설정입니다") });
      return;
    }
    if (!window.confirm(t("TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    appendLog({ channel: "system", css: "log-info", message: t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다") });
    clearLowVramPrev();
  });
  window.addEventListener("oma:provider-mode-view", (e) => {
    formMode = e.detail.mode === "api" ? "api" : "local";
    formModeKnown = true;
    renderModeToggle();
  });
  on("status", applyStatus);
  applyStatus((state && state.status) || {});   // 첫 WS 프레임 전에도 "(미적용)" 판정이 맞도록 스냅샷으로 시드
}

/** ws "status" — 저장 모드를 받아 토글 강조·"(미적용)"·저사양 묶음을 다시 그린다. */
function applyStatus(s) {
  // 프로바이더 모드 토글 — 저장 모드는 status에서, 강조는 폼 모드에서(renderModeToggle)
  savedMode = s && s.provider_mode === "api" ? "api" : "local";
  // 첫 프레임 시드(§2-4): 폼 모드 알림(oma:provider-mode-view)이 아직 오지 않았으면 저장 모드를 폼 모드로 본다
  // (알림이 오면 그쪽이 이긴다 — 이후 status 프레임은 덮지 않는다).
  if (!formModeKnown) formMode = savedMode;
  renderModeToggle();
}

// 토글 강조 = 폼 모드. 저장 모드와 다르면 그 버튼에 "(미적용)"을 붙인다(설정 적용을 누르면 사라진다).
// 저사양·원래대로 묶음도 같은 기준(폼 모드가 API)으로만 보인다(§2-4).
/** 로컬/API 토글 강조를 폼 모드로 맞추고 저장 모드와 다르면 "(미적용)"을 붙인다. 프리셋 묶음 표시 여부도 여기서. */
function renderModeToggle() {
  const presets = document.getElementById("llm-vram-presets");
  if (presets) presets.hidden = formMode !== "api";
  for (const mode of ["local", "api"]) {
    const btn = document.getElementById(`llm-mode-${mode}`);
    if (!btn) continue;
    const active = formMode === mode;
    btn.classList.toggle("active", active);
    btn.classList.toggle("pending", active && formMode !== savedMode);
    btn.dataset.pendingLabel = t(" (미적용)");   // style.css .seg button.pending::after가 attr()로 읽는다
    btn.title = (active && formMode !== savedMode)
      ? t("아직 저장되지 않은 선택입니다 — 설정 적용을 누르면 반영됩니다") : "";
  }
}
```

- [ ] **Step 4: `llm.js`에 맨 위 카드 넣기**

`OpenMascotAI_Server/Ui/web/js/tabs/llm.js`에 Edit 여섯 번.

(1) 머리 주석 —

바꾸기 전:
```js
//     화면 전환(setProviderMode)은 모니터링 토글·설정 로드가 부르고, 저장은 main.js의 적용 흐름.
```
바꾼 뒤:
```js
//     화면 전환(setProviderMode)은 맨 위 '어디서 대화를 처리할까요?' 카드(llm/provider_mode.js — 2단계에서 모니터링에서 옮김)의
//     전환 요청(main.js)·설정 로드가 부르고, 저장은 main.js의 적용 흐름. 그 카드에 저사양·원래대로 묶음도 있다(폼이 API일 때).
```

(2) import —

바꾸기 전:
```js
import * as apiView from "./llm/api_view.js";
```
바꾼 뒤:
```js
import * as apiView from "./llm/api_view.js";
import * as modeCard from "./llm/provider_mode.js";
```

(3) 탭 HTML 맨 위 —

바꾸기 전:
```js
    <input type="hidden" id="llm-provider-mode" value="local">
    <div id="llm-local-view">
```
바꾼 뒤:
```js
    <input type="hidden" id="llm-provider-mode" value="local">
    ${modeCard.cardHtml()}
    <div id="llm-local-view">
```

(4) 배선 — `applyConfig`(폼 모드 알림)보다 먼저 —

바꾸기 전:
```js
  modelSelect.wire();
  apiView.wire();                        // 비동기 — 프리셋 목록이 오면 보류한 프리셋을 적용한다
```
바꾼 뒤:
```js
  modeCard.init(state);                  // 맨 위 카드 — [로컬]/[API]는 main.js에 전환 요청, 저사양·원래대로는 폼만 바꾼다
  modelSelect.wire();
  apiView.wire();                        // 비동기 — 프리셋 목록이 오면 보류한 프리셋을 적용한다
```

(5)·(6) 프로바이더 모드 주석 두 곳 —

바꾸기 전:
```js
// 모니터링 토글·설정 로드가 부른다 — 화면만 바꾼다(저장은 main.js의 적용 흐름).
```
바꾼 뒤:
```js
// 맨 위 카드의 전환 요청(main.js)·설정 로드가 부른다 — 화면만 바꾼다(저장은 main.js의 적용 흐름).
```

바꾸기 전:
```js
  // 다른 탭(모니터링 토글·TTS 탭 안내)이 "폼에서 고른 모드"를 따라가도록 알린다 — 첫 API 전환이 화면만 바꿨거나
```
바꾼 뒤:
```js
  // 맨 위 카드(llm/provider_mode.js)·TTS 탭 안내가 "폼에서 고른 모드"를 따라가도록 알린다 — 첫 API 전환이 화면만 바꿨거나
```

- [ ] **Step 5: `monitoring.js`에서 토글·저사양 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`에 Edit 여덟 번((6)은 두 번).

(1) 머리 주석 전체(2단계 끝 모습) —

바꾸기 전:
```js
// 모니터링 탭 — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁)·로컬/API 모드 토글·저사양/원래대로 프리셋,
// System/LLM 로그창(복사·경고·오류만·세로 크기 조절), GPU 사용량 카드(부하 %), API 사용량 카드(API 모드에서만).
// 그 위로 상황별 카드 셋 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8),
// 최근 진단(로그의 [진단] 원인·해결 두 줄과 포트 충돌 고정 — U20·S4a 후속). 상태 카드 아래 줄은 실행 정보(클라이언트 연결 수·
// 올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 스펙 2026-10-13)과
// [진단 정보 복사](버전·OS·GPU·서비스·[진단]·포트 충돌·DB 요약, 비밀값·대화 원문 없음, 경로 속 사용자 폴더 이름은 <사용자>로 가림 — U19).
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다.
// W3(서버 기능 화면): [진단 정보 복사] 옆 [진단 묶음 저장](미리보기 창 → zip, monitoring/diag_bundle.js — 보고서 F12),
// 상태 카드 아래 줄의 자동 시작 두 칸과 System 로그 머리의 [진단 로그 파일](바로 저장, monitoring/panel_prefs.js — F11·D18),
// "다른 기기에서 접속" 카드와 그 설정 키는 '기기 연결' 탭(tabs/devices.js)으로 옮겼다(2단계).
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음).
// System/LLM 로그창과 appendLog는 '기록·진단' 탭(tabs/logs.js)으로 옮겼다(2단계) — 이 탭의 안내 줄도 그 appendLog로 남긴다.
// EN: Monitoring tab — server start/stop/restart, status lamps, local/API mode toggle, low-VRAM presets, System/LLM log
//     panes (copy, problems-only filter, resizable), GPU usage (with load %), API usage. Above them: the DB-failure card,
//     the first-run "getting started" checklist (asks before [Start] when something is missing), pinned recent
//     diagnosis lines and port conflicts; runtime info (clients/model/context) and the "Connected:" device line,
//     "copy diagnostics" and "save diagnostics bundle" under the lamps, the auto-start toggles,
//     the diagnostic-log-file toggle and the "other devices" card.
//     main.js calls init(state), applyConfig/collectConfig/validateConfig (remote-access keys) and onSaved(result);
//     the log panes and appendLog now live in tabs/logs.js.
```
바꾼 뒤:
```js
// 모니터링 탭 — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁).
// 그 위로 상황별 카드 셋 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8),
// 최근 진단(로그의 [진단] 원인·해결 두 줄과 포트 충돌 고정 — U20·S4a 후속). 상태 카드 아래 줄은 실행 정보(클라이언트 연결 수·
// 올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 스펙 2026-10-13,
// 표시 규칙은 client_list.js)과 [진단 정보 복사](버전·OS·GPU·서비스·[진단]·포트 충돌·DB 요약, 비밀값·대화 원문 없음, 경로 속
// 사용자 폴더 이름은 <사용자>로 가림 — U19)·[진단 묶음 저장](미리보기 창 → zip, monitoring/diag_bundle.js — F12), 자동 시작 두 칸
// (바로 저장, monitoring/panel_prefs.js — F11). [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다.
// 관리 패널 2단계(스펙 2026-10-13 control-panel-ui §2)에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량은 '기록·진단'
// (tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다.
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에 남긴다.
// EN: Monitoring tab — server start/stop/restart and status lamps, the DB-failure card, the first-run "getting started"
//     checklist (asks before [Start] when something is missing), pinned recent diagnosis lines and port conflicts, runtime
//     info and the "Connected:" device line, "copy diagnostics" / "save diagnostics bundle" (also requested from the logs tab
//     through window events) and the auto-start toggles. Logs, GPU/API usage, remote access and the local/API switch moved
//     to their own tabs in phase 2. main.js calls init(state) and onSaved(result).
```

(2) 모드 상태 변수와 저사양 직전 값 기억 —

바꾸기 전:
```js
let running = false;
let savedMode = "local";     // 저장된 LLM 프로바이더 모드(status.provider_mode)
let formMode = "local";      // LLM 탭 화면이 보여주는 모드(llm.js setProviderMode → oma:provider-mode-view)
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다
// 토글 강조는 폼 모드를 따른다 — 모델 ID 없이 처음 API로 바꿔 화면만 API인 동안(보고서 U6)이나 전환 저장이
// 400(base_url 등)으로 거부된 뒤에도 LLM 탭은 API 화면이므로 토글도 API로 보여야 탭 사이에 혼동이 없다.
// 저장 모드와 다르면 "(미적용)"을 붙여 아직 저장 전임을 알린다.

// 저사양 직전 값(스펙 4차 §2-4) — 저사양이 실제로 바꾼 항목의 바꾸기 전 값을 브라우저에 기억해 두고
// "원래대로"가 되돌린다. 기억이 없으면 GPU 기본값. localStorage는 pywebview·프라이빗 모드에서 막힐 수 있어
// 모든 접근을 try/catch로 감싼다(실패해도 버튼 동작 자체는 막지 않는다).
const LOW_VRAM_PREV_KEY = "oma.lowVramPrev";
const VRAM_RESTORE_DEFAULTS = { TTS_MODE: 1, FILTER_USE_GPU: true, ASR_ENABLED: true };
// localStorage가 막힌 환경(pywebview 일부·프라이빗 모드)용 세션 메모리 미러 — 저장이 실패해도 이 세션 안에서는
// 기억이 유지된다. 읽기는 localStorage 값 || memPrev, 삭제는 둘 다.
let memPrev = null;

// 알려진 3키만 골라 형을 검사한다(TTS_MODE ∈ {0,1,2}, 나머지는 boolean). 유효 키가 하나도 없으면 null —
// 깨진 저장값(손으로 고친 JSON·옛 형식)이 되돌리기 값으로 새지 않게 하고, null이면 GPU 기본값으로 폴백한다.
/** 저사양 직전 값 객체를 알려진 3키·형 검사로 정화한다. 유효 키가 없으면 null. */
function sanitizeLowVramPrev(obj) {
  if (!obj || typeof obj !== "object" || Array.isArray(obj)) return null;
  const out = {};
  if (obj.TTS_MODE === 0 || obj.TTS_MODE === 1 || obj.TTS_MODE === 2) out.TTS_MODE = obj.TTS_MODE;
  if (typeof obj.FILTER_USE_GPU === "boolean") out.FILTER_USE_GPU = obj.FILTER_USE_GPU;
  if (typeof obj.ASR_ENABLED === "boolean") out.ASR_ENABLED = obj.ASR_ENABLED;
  return Object.keys(out).length ? out : null;
}

/** 기억된 저사양 직전 값 — localStorage 우선, 막혀 있으면 세션 메모리(memPrev). */
function readLowVramPrev() {
  let fromStorage = null;
  try {
    const raw = window.localStorage.getItem(LOW_VRAM_PREV_KEY);
    if (raw) fromStorage = sanitizeLowVramPrev(JSON.parse(raw));
  } catch (_) {
    fromStorage = null;
  }
  return fromStorage || memPrev;
}

// 이미 저장된 키는 덮지 않는다 — 저사양을 두 번 눌러도 최초 원값이 남아야 한다. 정화를 거친 값만 저장한다.
/** 새 직전 값을 기존 기억에 합쳐 저장한다(이미 있는 키는 유지). */
function mergeLowVramPrev(prev) {
  const merged = sanitizeLowVramPrev(Object.assign({}, sanitizeLowVramPrev(prev) || {}, readLowVramPrev() || {}));
  if (!merged) return;
  memPrev = merged;
  try {
    window.localStorage.setItem(LOW_VRAM_PREV_KEY, JSON.stringify(merged));
  } catch (_) { /* 저장 불가 환경 — memPrev만으로 이 세션 안에서 기억한다 */ }
}

/** 저사양 직전 값 기억을 localStorage·메모리 양쪽에서 지운다. */
function clearLowVramPrev() {
  memPrev = null;
  try { window.localStorage.removeItem(LOW_VRAM_PREV_KEY); } catch (_) { /* 무시 */ }
}
```
바꾼 뒤:
```js
let running = false;
```

(3) 상태 카드 첫 줄의 토글·저사양 묶음 —

바꾸기 전:
```js
        <button id="mon-restart" disabled>${t("재시작")}</button>
        <div class="seg" id="mon-mode" title="${t("로컬: 이 PC의 llama-server. API: 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)")}">
          <button id="mon-mode-local" class="active">${t("로컬")}</button>
          <button id="mon-mode-api">API</button>
        </div>
        <span id="mon-vram-presets" hidden>
          <button id="mon-low-vram" title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="mon-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 설정 적용을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
```
바꾼 뒤:
```js
        <button id="mon-restart" disabled>${t("재시작")}</button>
      </div>
```

(4) 토글·저사양·원래대로 배선 —

바꾸기 전:
```js
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(확인창·저장·재시작은 그쪽).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 저장 모드와 LLM 탭 화면이 어긋난 상태(모델 ID 없이 처음 API로 바꿔
  // 화면만 API인 동안 등, 보고서 U6)에서 저장 모드 버튼을 눌러 화면만 되돌리는 경로가 필요하다. 판정은 main.js가 한다.
  for (const mode of ["local", "api"]) {
    document.getElementById(`mon-mode-${mode}`).addEventListener("click", () => {
      window.dispatchEvent(new CustomEvent("oma:set-provider-mode", { detail: { mode } }));
    });
  }
  // 저사양 프리셋(스펙 4차 §2) — 보조 모델만 CPU/끄기로. 폼만 바꾸고 저장·재시작은 기존 "설정 적용"에 맡긴다.
  // 탭끼리는 import하지 않으므로 window 이벤트로 넘기고, 동기 디스패치라 detail.changed를 핸들러가 채운다.
  // dryRun으로 먼저 "바뀔 게 있나"를 세어 이미 저사양이면 확인창 없이 로그만 남긴다. llm.js도 같은 이벤트를
  // 구독해(dryRun이 아니면) 예상 VRAM을 다시 조회한다 — 이름·detail 계약을 바꾸면 그쪽도 함께 봐야 한다.
  // TTS는 GPU일 때만 CPU로 바꾸고 꺼짐은 그대로 둔다(ttsfilter.js가 판정) — 문구도 그 취지.
  // 실제 디스패치의 detail.prev에 각 탭이 "바꾸기 직전 값"을 넣어 주면(§2-4) localStorage에 합쳐 둔다.
  document.getElementById("mon-low-vram").addEventListener("click", () => {
    const probe = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: true, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)") });
      return;
    }
    if (!window.confirm(t("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    appendLog({ channel: "system", css: "log-info", message: t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다") });
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 확인창 → 실제 디스패치 순서이고, 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("mon-vram-restore").addEventListener("click", () => {
    const saved = readLowVramPrev();
    const values = Object.assign({}, saved || VRAM_RESTORE_DEFAULTS);
    const probe = new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: true, values, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 원래 설정입니다") });
      return;
    }
    if (!window.confirm(t("TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    appendLog({ channel: "system", css: "log-info", message: t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다") });
    clearLowVramPrev();
  });
  document.getElementById("mon-diag-copy").addEventListener("click", () => copyDiagnostics());
```
바꾼 뒤:
```js
  document.getElementById("mon-diag-copy").addEventListener("click", () => copyDiagnostics());
```

(5) 폼 모드 알림 구독 —

바꾸기 전:
```js
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));
  window.addEventListener("oma:provider-mode-view", (e) => {
    formMode = e.detail.mode === "api" ? "api" : "local";
    formModeKnown = true;
    renderModeToggle();
  });
```
바꾼 뒤:
```js
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));
```

(6) `applyStatus`의 모드 부분과 설명 —

바꾸기 전:
```js
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·모드 토글·LLM 백엔드 라벨을 갱신한다. */
```
바꾼 뒤:
```js
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·LLM 백엔드 라벨을 갱신한다. */
```

바꾸기 전:
```js
  // 탭끼리는 서로 import하지 않으므로 각 파일이 자기 목록을 갖는다).
  // 프로바이더 모드 토글 — 저장 모드는 status에서, 강조는 폼 모드에서(renderModeToggle)
  savedMode = s.provider_mode === "api" ? "api" : "local";
  // 첫 프레임 시드(§2-4): 모니터링 탭이 LLM 탭보다 먼저 init되어 oma:provider-mode-view가 아직 오지 않았다.
  // 그 전까지는 저장 모드를 폼 모드로 본다(이벤트가 오면 그쪽이 이긴다 — 이후 status 프레임은 덮지 않는다).
  if (!formModeKnown) formMode = savedMode;
  renderModeToggle();

  const lb = document.getElementById("st-llm-backend");
```
바꾼 뒤:
```js
  // 탭끼리는 서로 import하지 않으므로 각 파일이 자기 목록을 갖는다).
  const lb = document.getElementById("st-llm-backend");
```

(7) `renderModeToggle` —

바꾸기 전:
```js
// 토글 강조 = 폼 모드. 저장 모드와 다르면 그 버튼에 "(미적용)"을 붙인다(설정 적용을 누르면 사라진다).
// 저사양·원래대로 묶음도 같은 기준(폼 모드가 API)으로만 보인다(§2-4).
/** 로컬/API 토글 강조를 폼 모드로 맞추고 저장 모드와 다르면 "(미적용)"을 붙인다. 프리셋 묶음 표시 여부도 여기서. */
function renderModeToggle() {
  const presets = document.getElementById("mon-vram-presets");
  if (presets) presets.hidden = formMode !== "api";
  for (const mode of ["local", "api"]) {
    const btn = document.getElementById(`mon-mode-${mode}`);
    if (!btn) continue;
    const active = formMode === mode;
    btn.classList.toggle("active", active);
    btn.classList.toggle("pending", active && formMode !== savedMode);
    btn.dataset.pendingLabel = t(" (미적용)");   // style.css .seg button.pending::after가 attr()로 읽는다
    btn.title = (active && formMode !== savedMode)
      ? t("아직 저장되지 않은 선택입니다 — 설정 적용을 누르면 반영됩니다") : "";
  }
}

// ── 숫자 표기 ─────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```js
// ── 숫자 표기 ─────────────────────────────────────────────────────────────────
```

- [ ] **Step 6: 옮긴 버튼을 가리키는 안내 두 줄·CSS·`main.js` 주석**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` —

바꾸기 전:
```js
      <div class="muted">${t("그만두려면 모니터링 탭에서 [로컬]을 누르세요.")}</div>
```
바꾼 뒤:
```js
      <div class="muted">${t("그만두려면 이 탭 맨 위에서 [로컬]을 누르세요.")}</div>
```

`OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` —

바꾸기 전:
```js
    ? t("내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 모니터링 탭의 [API]로 외부 서비스를 쓰는 API 모드를 권합니다.")
```
바꾼 뒤:
```js
    ? t("내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위의 [API]로 외부 서비스를 쓰는 API 모드를 권합니다.")
```

`OpenMascotAI_Server/Ui/web/css/style.css` — 두 군데 —

바꾸기 전:
```css
/* ── 탭: 모니터링 — 모드 토글·저사양 묶음·API 사용량 카드(tabs/monitoring.js) ── */
/* LLM 프로바이더 모드 세그먼트 토글(모니터링 상단) */
```
바꾼 뒤:
```css
/* ── 세그먼트 토글·저사양 묶음·API 사용량 카드(tabs/llm/provider_mode.js·tabs/logs/usage.js) ── */
/* 세그먼트 토글 — 대화 모델 탭 맨 위 [로컬]/[API], API 사용량 카드의 [오늘]/[이달] */
```

바꾸기 전:
```css
/* 저사양·원래대로 묶음(모니터링, API 모드에서만 보인다) — 묶음 안 버튼 간격은 .row의 gap과 같게 */
#mon-vram-presets:not([hidden]) { display: inline-flex; align-items: center; gap: var(--gap); }
```
바꾼 뒤:
```css
/* 저사양·원래대로 묶음(대화 모델 탭 맨 위, 폼이 API 모드일 때만 보인다) — 묶음 안 버튼 간격은 .row의 gap과 같게 */
#llm-vram-presets:not([hidden]) { display: inline-flex; align-items: center; gap: var(--gap); }
```

`OpenMascotAI_Server/Ui/web/js/main.js` — 주석 세 곳 —

바꾸기 전:
```js
//     restart confirm), per-tab dirty dots and "discard changes", the local↔API provider-mode request from the
//     monitoring tab, the language toggle, the "show advanced settings" switch (view.js), Exit (with a confirm when
```
바꾼 뒤:
```js
//     restart confirm), per-tab dirty dots and "discard changes", the local↔API provider-mode request from the
//     chat-model tab's top card, the language toggle, the "show advanced settings" switch (view.js), Exit (with a confirm when
```

바꾸기 전:
```js
// 로컬↔API 전환 확인창(모니터링 토글) — 무엇이 바뀌고 무엇이 그대로인지·비용·재시작 여부를 한 번에.
```
바꾼 뒤:
```js
// 로컬↔API 전환 확인창(대화 모델 탭 맨 위 카드) — 무엇이 바뀌고 무엇이 그대로인지·비용·재시작 여부를 한 번에.
```

바꾸기 전:
```js
// 모니터링 탭 토글(tabs/monitoring.js)이 보내는 전환 요청 — 확인 → LLM 탭 화면 전환 → 평소의 적용 흐름
// (collectAll()에 새 모드가 실려 다른 탭의 미적용 변경과 함께 저장·재시작된다). 토글 강조는 저장이 끝나
// status.provider_mode가 바뀌면 모니터링 탭이 옮긴다.
```
바꾼 뒤:
```js
// 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)가 보내는 전환 요청 — 확인 → LLM 탭 화면 전환 → 평소의 적용 흐름
// (collectAll()에 새 모드가 실려 다른 탭의 미적용 변경과 함께 저장·재시작된다). "(미적용)" 표시는 저장이 끝나
// status.provider_mode가 바뀌면 그 카드가 거둔다.
```

- [ ] **Step 7: 번역 표**

새 문구는 `어디서 대화를 처리할까요?`와 고친 안내 두 줄, 없어지는 문구는 고치기 전 안내 두 줄이다(`sync`가 지운다).

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task6.json`을 Write 도구로 만든다.

```json
{
  "어디서 대화를 처리할까요?": "Where should conversations be processed?",
  "그만두려면 이 탭 맨 위에서 [로컬]을 누르세요.": "To cancel, press [Local] at the top of this tab.",
  "내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위의 [API]로 외부 서비스를 쓰는 API 모드를 권합니다.": "Only integrated graphics found - the chat model may be slow or run out of memory. API mode, which uses an outside service ([API] at the top of this tab), is recommended."
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `109 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' — 로컬/API 전환·저사양을 모니터링에서 옮김(이벤트·저장 흐름 그대로)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: 웹 검색 사용 → 대화 모델 탭 '대화 기능' 카드

목소리 탭(`ttsfilter.js`)의 '웹 검색' 카드에 남은 [웹 검색 사용] 예/아니오(`CHAT_WEB_TOOLS`)를 새 하위 모듈 `js/tabs/llm/web_search.js`의 '대화 기능' 카드로 옮긴다. 카드는 대화 모델 탭의 로컬·API 두 화면 아래에 하나만 둔다(어느 모드든 보인다). 저장 키는 `llm.js`의 `collectConfig`/`applyConfig`가 싣는다 — 한 키를 두 탭이 함께 내지 않게 `ttsfilter.js`에서는 지운다. 칸 문구(웹 검색 사용·예·아니오·설명 한 줄)는 그대로, 라디오 이름만 `tf-web` → `llm-web`. 라디오 HTML·읽기·쓰기는 기억 탭처럼 `ttsfilter/util.js`의 공용 함수를 쓴다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (import·카드·applyConfig·collectConfig·머리 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` (웹 검색 카드·키 삭제, 주석)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`의 `test_ttsfilter_tab_wires_web_search_toggle`을 새 자리의 계약으로 바꾼다(Edit 도구).

바꾸기 전:
```python
def test_ttsfilter_tab_wires_web_search_toggle():
    """'웹 검색 사용' 토글 — CHAT_WEB_TOOLS 키를 applyConfig/collectConfig 양쪽에 배선."""
    js = _read("tabs/ttsfilter.js")
    assert js.count("CHAT_WEB_TOOLS") >= 2 and 'radioHtml("tf-web"' in js
    assert "감정분석·검색분류" not in js
```
바꾼 뒤:
```python
def test_llm_tab_owns_the_web_search_toggle():
    """'웹 검색 사용' 토글(CHAT_WEB_TOOLS)은 대화 모델 탭 '대화 기능' 카드(스펙 2026-10-13 control-panel-ui §4-1, llm/web_search.js) —
    llm.js가 applyConfig/collectConfig 양쪽에 배선하고, 카드는 로컬·API 두 화면 아래 하나(어느 모드든 보인다). 한 키를 두 탭이 내지
    않게 목소리 탭(ttsfilter.js)에는 남지 않는다. 바늘은 주석을 뺀 코드에서 찾는다(주석만 남은 배선을 통과시키지 않게)."""
    def code(rel):
        return re.sub(r"(?m)(^|\s)//[^\n]*", r"\1", _read(rel))

    ws = code("tabs/llm/web_search.js")
    assert 't("대화 기능")' in ws
    assert ws.count('"llm-web"') == 4, "라디오 이름: radioHtml 둘 + setRadio + getRadio가 같아야"
    assert re.search(r'radioHtml\("llm-web", .*?"yes", true\)', ws) and re.search(r'radioHtml\("llm-web", .*?"no", false\)', ws), \
        "기본값은 '예'(서버 기본 켬)"
    apply_ = _fn_body(ws, "export function apply(")
    assert 'setRadio("llm-web", truthy(data.CHAT_WEB_TOOLS))' in apply_ and "!== undefined" in apply_ and "!== null" in apply_
    assert 'CHAT_WEB_TOOLS: getRadio("llm-web")' in _fn_body(ws, "export function collect(")
    llm = code("tabs/llm.js")
    assert 'import * as webSearch from "./llm/web_search.js";' in llm
    assert re.search(r"^\s*webSearch\.apply\(data\);", _fn_body(llm, "export function applyConfig("), re.M)
    assert "...webSearch.collect()" in _fn_body(llm, "export function collectConfig(")
    top = llm[llm.index('document.getElementById("tab-llm").innerHTML'):llm.index("modeCard.init(state)")]
    assert top.count("webSearch.cardHtml()") == 1, "카드는 하나"
    assert top.index('<div id="llm-api-view"') < top.index("webSearch.cardHtml()"), "두 화면 아래(로컬·API 어느 모드든 보인다)"
    tf = code("tabs/ttsfilter.js")
    assert "CHAT_WEB_TOOLS" not in tf and "tf-web" not in tf
    assert "감정분석·검색분류" not in tf
```

괄호 균형 목록:

바꾸기 전:
```python
                "tabs/llm/provider_mode.js"):
```
바꾼 뒤:
```python
                "tabs/llm/provider_mode.js", "tabs/llm/web_search.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k "web_search_toggle or balanced"`
Expected: FAIL — `2 failed` — `FileNotFoundError`(`tabs/llm/web_search.js` 없음)

- [ ] **Step 3: `llm/web_search.js` 작성**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js`를 아래 내용으로 만든다(Write 도구). 칸 HTML은 `ttsfilter.js` 웹 검색 카드의 것을 그대로 옮기고 라디오 이름만 바꿨다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/web_search.js
// 대화 모델 탭 '대화 기능' 카드(스펙 2026-10-13 control-panel-ui §4-1) — 웹 검색 사용(CHAT_WEB_TOOLS, 기본 예): 일반 채팅에서
// 모델이 web_search/read_webpage 도구를 스스로 부를지. 아니오면 도구 없는 순수 대화(자비스 모드는 항상 사용).
// 2단계에서 목소리 탭(ttsfilter.js)에서 옮겼다 — 저장 키는 llm.js의 collectConfig/applyConfig가 이 모듈로 싣는다.
// 웹 검색 시험(RAG 테스트)은 '기록·진단' 탭(tabs/logs.js)에 있다. 라디오 HTML·읽기·쓰기는 ttsfilter/util.js(기억 탭도 쓴다).
// 부르는 곳: tabs/llm.js(cardHtml을 로컬·API 두 화면 아래에 넣고 apply·collect를 부른다).
// EN: "Chat features" card on the chat-model tab — the web-search toggle (CHAT_WEB_TOOLS), saved through llm.js.
// ──────────────────────────────────────────────────────────────────────────────
import { getRadio, radioHtml, setRadio, truthy } from "../ttsfilter/util.js";
import { t } from "../../i18n.js";

/** 카드 HTML — 고정 문구뿐. llm.js가 로컬·API 두 화면 아래에 넣는다(어느 모드든 보인다). */
export function cardHtml() {
  return `
    <div class="card" id="llm-chat-features">
      <h3>${t("대화 기능")}</h3>
      <div class="row">
        <fieldset><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("llm-web", t("예"), "yes", true)}
          ${radioHtml("llm-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("일반 채팅에서 모델이 필요할 때 스스로 웹을 검색합니다(자비스 모드는 항상 사용). 아니오면 검색 없이 대화만 합니다.")}</span>
      </div>
    </div>`;
}

/** 설정 로드 값 → 라디오(CHAT_WEB_TOOLS가 실제 값으로 있을 때만 — 없는 키는 화면 값을 보존한다). */
export function apply(data) {
  if (data && data.CHAT_WEB_TOOLS !== undefined && data.CHAT_WEB_TOOLS !== null) setRadio("llm-web", truthy(data.CHAT_WEB_TOOLS));
}

/** 저장 본문 몫 {CHAT_WEB_TOOLS}. 순수 읽기(dirty 폴링이 매초 부른다). */
export function collect() {
  return { CHAT_WEB_TOOLS: getRadio("llm-web") };
}
```

- [ ] **Step 4: `llm.js`에 카드와 저장 키 넣기**

`OpenMascotAI_Server/Ui/web/js/tabs/llm.js`에 Edit 다섯 번.

(1) 머리 주석 첫 줄 —

바꾸기 전:
```js
// LLM 탭 — 모델 지정(모델·LoRA 드롭다운, MTP·SWA 라디오), 파라미터, 샘플링, GPU 슬롯 5개.
```
바꾼 뒤:
```js
// LLM 탭 — 모델 지정(모델·LoRA 드롭다운, MTP·SWA 라디오), 파라미터, 샘플링, GPU 슬롯 5개, 맨 아래 '대화 기능'(웹 검색 사용 —
// llm/web_search.js, 2단계에서 목소리 탭에서 옮김 — 로컬·API 두 화면 아래에 하나).
```

(2) import —

바꾸기 전:
```js
import * as modeCard from "./llm/provider_mode.js";
```
바꾼 뒤:
```js
import * as modeCard from "./llm/provider_mode.js";
import * as webSearch from "./llm/web_search.js";
```

(3) 탭 HTML 끝 — 두 화면 아래 —

바꾸기 전:
```js
    <div id="llm-api-view" hidden>${apiView.html()}</div>`;
```
바꾼 뒤:
```js
    <div id="llm-api-view" hidden>${apiView.html()}</div>
    ${webSearch.cardHtml()}`;
```

(4) `applyConfig` —

바꾸기 전:
```js
  if (has("LLM_PROVIDER_MODE")) setProviderMode(data.LLM_PROVIDER_MODE);
  apiView.apply(data);
```
바꾼 뒤:
```js
  if (has("LLM_PROVIDER_MODE")) setProviderMode(data.LLM_PROVIDER_MODE);
  apiView.apply(data);
  webSearch.apply(data);             // 대화 기능 — 웹 검색 사용(CHAT_WEB_TOOLS)
```

(5) `collectConfig` —

바꾸기 전:
```js
    LLM_PROVIDER_MODE: mode,
    ...apiView.collect(),
```
바꾼 뒤:
```js
    LLM_PROVIDER_MODE: mode,
    ...apiView.collect(),
    ...webSearch.collect(),
```

- [ ] **Step 5: `ttsfilter.js`에서 웹 검색 빼기**

`OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js`에 Edit 일곱 번((1)은 세 번, (3)은 두 번).

(1) 머리 주석 —

바꾸기 전:
```js
// TTS/필터 탭 — TTS 모드·언어·웹 검색 사용(장기기억 토글은 기억 탭으로 이동 2026-09-03), TTS/필터 보조 GPU 슬롯 5개.
```
바꾼 뒤:
```js
// TTS/필터 탭 — TTS 모드·언어(장기기억 토글은 기억 탭으로 이동 2026-09-03, 웹 검색 사용은 대화 모델 탭으로 이동 2단계),
// TTS/필터 보조 GPU 슬롯 5개.
```

바꾸기 전:
```js
//   · 웹 검색 사용(CHAT_WEB_TOOLS, 기본 네) — 일반 채팅에서 모델이 web_search/read_webpage 도구를
//     스스로 부를지. 아니오면 도구 없는 순수 대화. (검색분류 ONNX 라우터는 2026-09-02 퇴역)
```
바꾼 뒤:
```js
//   · 웹 검색 사용 칸은 대화 모델 탭 '대화 기능' 카드(tabs/llm/web_search.js)로 옮겼다(2단계 — 저장 키도 그쪽이 낸다)
```

바꾸기 전:
```js
// EN: TTS/filter tab — TTS mode/language, reference voices (with preview), speaking speed, emotion-filter GPU and the web
//     search toggle; aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js (RAG test → tabs/logs.js).
```
바꾼 뒤:
```js
// EN: TTS/filter tab — TTS mode/language, reference voices (with preview), speaking speed and emotion-filter GPU; aux GPU
//     slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js (web search → tabs/llm/web_search.js,
//     RAG test → tabs/logs.js).
```

(2) 웹 검색 카드 —

바꾸기 전:
```js
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_FILTER)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("웹 검색")}</h3>
      <div class="row">
        <fieldset><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("tf-web", t("예"), "yes", true)}
          ${radioHtml("tf-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("일반 채팅에서 모델이 필요할 때 스스로 웹을 검색합니다(자비스 모드는 항상 사용). 아니오면 검색 없이 대화만 합니다.")}</span>
      </div>
    </div>`;
```
바꾼 뒤:
```js
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_FILTER)}
        </fieldset>
      </div>
    </div>`;
```

(3) `applyConfig` —

바꾸기 전:
```js
/** 모듈 계약 — TTS·필터·웹 검색·참조 음성 저장 키를 폼에 반영한다(있는 키만). */
```
바꾼 뒤:
```js
/** 모듈 계약 — TTS·필터·참조 음성 저장 키를 폼에 반영한다(있는 키만). */
```

바꾸기 전:
```js
  if (has("TTS_LANGUAGE")) setSelect("tf-language", data.TTS_LANGUAGE);
  if (has("CHAT_WEB_TOOLS")) setRadio("tf-web", truthy(data.CHAT_WEB_TOOLS));
```
바꾼 뒤:
```js
  if (has("TTS_LANGUAGE")) setSelect("tf-language", data.TTS_LANGUAGE);
```

(4) `collectConfig` —

바꾸기 전:
```js
/** 모듈 계약 — 이 탭의 저장 키 8개를 모은다. 순수 읽기. */
export function collectConfig() {
  return {
    TTS_LANGUAGE: document.getElementById("tf-language").value,
    CHAT_WEB_TOOLS: getRadio("tf-web"),
```
바꾼 뒤:
```js
/** 모듈 계약 — 이 탭의 저장 키 7개를 모은다. 순수 읽기. */
export function collectConfig() {
  return {
    TTS_LANGUAGE: document.getElementById("tf-language").value,
```

- [ ] **Step 6: 번역 표**

새 문구는 `대화 기능` 하나, 없어지는 문구는 목소리 탭 카드 제목 `웹 검색` 하나다(`sync`가 지운다).

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task7.json`을 Write 도구로 만든다.

```json
{
  "대화 기능": "Chat features"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `109 passed`(테스트 하나를 바꿔 썼다 — 개수는 그대로)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 웹 검색 사용을 대화 모델 탭 '대화 기능' 카드로(llm/web_search.js) — 저장 키 CHAT_WEB_TOOLS는 llm.js가 싣는다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: 음성 인식을 '목소리·듣기' 탭 안으로 — 음성인식 탭 없애기

음성인식 탭 버튼과 `#tab-asr` 구역을 없애고, `ttsfilter` 구역 안에 두 자리(`#ttsfilter-root` — 목소리·감정 분석, `#asr-root` — 음성 인식)를 둔다. 두 모듈은 따로인 채 각자 자리에 그린다(탭 등록 순서에 기대지 않는다). `main.js`에는 모듈 이름 → 사이드바 탭 표 `NAV_OF = { asr: "ttsfilter" }`를 두고, 탭 점(바뀐 탭 표시)·적용을 막은 칸으로 옮기기·초기화 실패 보고가 그 표로 탭을 찾는다. 초기화 실패 카드는 모듈에 자기 자리(`#<이름>-root`)가 있으면 거기에, 없으면 탭 구역 맨 위에 붙는다(음성 인식만 실패하면 목소리 칸은 그대로 쓰인다). 설명서 링크(`PAGES.asr`)와 촬영 목록에서도 `asr`를 뺀다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (`asr` 버튼·구역 삭제, `ttsfilter` 구역 안 두 자리)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js`·`OpenMascotAI_Server/Ui/web/js/tabs/asr.js` (그릴 자리)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (`NAV_OF`·`navOf`, 탭 점·막힌 칸·실패 카드·실패 보고)
- Modify: `OpenMascotAI_Server/Ui/web/js/docs.js` (`PAGES.asr` 삭제)
- Modify: `scripts/docs/shoot_server.py` (`TABS`)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_asr_draws_inside_the_voice_tab():
    """음성 인식은 '목소리·듣기'(ttsfilter) 탭 안 자기 자리(#asr-root)에 그린다(스펙 2026-10-13 control-panel-ui §2) — 사이드바·구역에서
    음성인식 탭이 없어지고, main.js가 모듈 → 탭 표(NAV_OF)로 탭 점·막힌 칸 옮기기·초기화 실패 카드 자리를 찾는다."""
    html = _index_html()
    assert 'data-tab="asr"' not in html and 'id="tab-asr"' not in html
    assert re.search(r'<section id="tab-ttsfilter" class="tab">\s*<div id="ttsfilter-root"></div>\s*<div id="asr-root"></div>\s*</section>',
                     html), "목소리·듣기 구역 = 자리 둘(목소리 → 음성 인식 순서)"
    tf, asr = _read("tabs/ttsfilter.js"), _read("tabs/asr.js")
    assert 'getElementById("ttsfilter-root").innerHTML' in tf and 'getElementById("tab-ttsfilter")' not in tf
    assert 'getElementById("asr-root").innerHTML' in asr and 'getElementById("tab-asr")' not in asr
    main = _read("main.js")
    assert re.search(r'const NAV_OF = \{[^}]*\basr:\s*"ttsfilter"', main)
    assert "return NAV_OF[name] || name;" in _fn_body(main, "function navOf(")
    reg = re.search(r"const tabs = \{([^}]*)\};", main).group(1)
    assert re.search(r"\bttsfilter\b", reg) and re.search(r"\basr\b", reg), "음성 인식 모듈은 등록부에 남는다(사이드바엔 없어도 목소리 탭 안에 그린다)"
    assert "names.map(navOf)" in _fn_body(main, "function renderDirtyTabs(")
    assert "showTab(navOf(name))" in _fn_body(main, "function blockedByInvalidFields(")
    assert ("getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`)"
            in _fn_body(main, "function showTabFailure("))
    assert "tabLabel(navOf(name))" in main[main.index("async function boot()"):]
    assert "asr" not in _docs_pages()
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k asr_draws_inside`
Expected: FAIL — `AssertionError`(`data-tab="asr"`가 아직 있다)

- [ ] **Step 3: 사이드바·구역**

`OpenMascotAI_Server/Ui/web/index.html` 두 군데 —

바꾸기 전:
```html
    <button class="nav-btn" data-tab="ttsfilter">음성·감정·검색</button>
    <button class="nav-btn" data-tab="asr">음성인식</button>
```
바꾼 뒤:
```html
    <button class="nav-btn" data-tab="ttsfilter">음성·감정·검색</button>
```

바꾸기 전:
```html
    <section id="tab-ttsfilter" class="tab"></section>
    <section id="tab-asr" class="tab"></section>
```
바꾼 뒤:
```html
    <!-- 목소리·감정 분석(js/tabs/ttsfilter.js)과 음성 인식(js/tabs/asr.js)이 한 탭 안 각자 자리에 그린다(스펙 2026-10-13 control-panel-ui §2) -->
    <section id="tab-ttsfilter" class="tab"><div id="ttsfilter-root"></div><div id="asr-root"></div></section>
```

- [ ] **Step 4: 두 모듈이 그릴 자리**

`OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` —

바꾸기 전:
```js
  document.getElementById("tab-ttsfilter").innerHTML = `
```
바꾼 뒤:
```js
  document.getElementById("ttsfilter-root").innerHTML = `
```

`OpenMascotAI_Server/Ui/web/js/tabs/asr.js` — 머리 주석 첫 줄과 그릴 자리 —

바꾸기 전:
```js
// 음성인식 탭 — Qwen3-ASR 온오프·모델 선택·보조 GPU 슬롯 + 1.7B 선택 다운로드.
```
바꾼 뒤:
```js
// 음성인식 — Qwen3-ASR 온오프·모델 선택·보조 GPU 슬롯 + 1.7B 선택 다운로드. 2단계부터 따로인 탭이 아니라 목소리 탭(ttsfilter) 안
// 자기 자리(index.html #asr-root, 목소리 카드들 아래)에 그린다 — main.js NAV_OF가 탭 점·막힌 칸 옮기기를 그 탭으로 잇는다.
```

바꾸기 전:
```js
  document.getElementById("tab-asr").innerHTML = `
```
바꾼 뒤:
```js
  document.getElementById("asr-root").innerHTML = `
```

- [ ] **Step 5: `main.js` — 모듈 → 탭 표**

`OpenMascotAI_Server/Ui/web/js/main.js`에 Edit 다섯 번.

(1) 등록부 아래에 표와 도우미 —

바꾸기 전:
```js
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, devices, character, memory, sql, update };
```
바꾼 뒤:
```js
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, devices, character, memory, sql, update };

// 모듈 이름 → 그 화면이 있는 사이드바 탭(data-tab). 표에 없으면 같은 이름 — 음성 인식(asr)은 목소리 탭(ttsfilter) 안에 그린다
// (스펙 2026-10-13 control-panel-ui §2). 탭 점(바뀐 탭)·적용을 막은 칸으로 옮기기·초기화 실패 보고가 이 표로 탭을 찾는다.
const NAV_OF = { asr: "ttsfilter" };

/** 모듈 이름 → 사이드바 탭 이름(NAV_OF, 없으면 그대로). */
function navOf(name) {
  return NAV_OF[name] || name;
}
```

(2) 바뀐 탭 점 —

바꾸기 전:
```js
function renderDirtyTabs(names) {
  const changed = new Set(names);
```
바꾼 뒤:
```js
function renderDirtyTabs(names) {
  const changed = new Set(names.map(navOf));     // 모듈 이름 → 사이드바 탭(음성 인식이 바뀌면 목소리 탭에 점)
```

(3) 적용을 막은 칸으로 옮기기 —

바꾸기 전:
```js
    if (showTab(name) && problems[0].reveal) problems[0].reveal();
```
바꾼 뒤:
```js
    if (showTab(navOf(name)) && problems[0].reveal) problems[0].reveal();
```

(4) 초기화 실패 카드 자리 —

바꾸기 전:
```js
/** 탭 하나의 초기화 실패 — 그 탭에만 사유와 [다시 시도]를 보이고 나머지 탭은 계속 쓴다(그 탭은 저장에서 빠진다). */
function showTabFailure(name, err) {
  const section = document.getElementById(`tab-${name}`);
```
바꾼 뒤:
```js
/** 탭 하나의 초기화 실패 — 그 탭에만 사유와 [다시 시도]를 보이고 나머지 탭은 계속 쓴다(그 탭은 저장에서 빠진다).
 *  다른 탭 안 자기 자리(#<이름>-root — 목소리 탭의 ttsfilter-root·asr-root)가 있으면 거기에, 없으면 탭 구역 맨 위에. */
function showTabFailure(name, err) {
  const section = document.getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`);
```

(5) 초기화 실패 보고의 탭 이름 —

바꾸기 전:
```js
    report(t("{0} 탭 초기화 실패로 이 탭의 설정은 저장에서 제외됩니다(저장된 값은 그대로 둡니다)", tabLabel(name)), "log-error");
```
바꾼 뒤:
```js
    report(t("{0} 탭 초기화 실패로 이 탭의 설정은 저장에서 제외됩니다(저장된 값은 그대로 둡니다)", tabLabel(navOf(name))), "log-error");
```

- [ ] **Step 6: 설명서 링크·촬영 목록**

`OpenMascotAI_Server/Ui/web/js/docs.js` —

바꾸기 전:
```js
  ttsfilter: "server/tts-filter-rag",
  asr: "server/asr",
```
바꾼 뒤:
```js
  ttsfilter: "server/tts-filter-rag",
```

`scripts/docs/shoot_server.py` —

바꾸기 전:
```python
    "monitoring", "llm", "ttsfilter", "asr", "library", "devices",
```
바꾼 뒤:
```python
    "monitoring", "llm", "ttsfilter", "library", "devices",
```

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `110 passed`

Run(저장소 루트): `$PY -m pytest scripts/docs scripts/i18n -q`
Expected: PASS — `68 passed`(새 한국어 문구 없음 — 사이드바의 `음성인식`은 모니터링 표시등 이름으로 여전히 쓰여 번역 표에서 빠지지 않는다)

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/tabs/asr.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/docs.js scripts/docs/shoot_server.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 음성 인식을 목소리 탭 안 자기 자리(#asr-root)로 — 음성인식 탭 없앰, main.js 모듈→탭 표(NAV_OF)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 9: 사이드바 순서·묶음 이름·새 탭 이름

사이드바를 스펙 순서로 다시 놓고 묶음 이름(누를 수 없는 `.nav-cap`)과 새 이름을 단다 — 홈 · [캐릭터] 캐릭터·기억 · [대화] 대화 모델·목소리·듣기 · [관리] 다운로드·기기 연결·데이터·업데이트·정보 · [고급] 기록·진단. 탭 id(`data-tab`)는 그대로다. 영어 이름은 Home · Character · Memory · Chat model · Voice & listening · Downloads · Connected devices · Data · Updates · About · Logs & diagnostics, 묶음은 Character · Chat · Manage · Advanced. 정적 HTML 번역(`i18n.js` `localizeDom`)에는 문맥이 없어서, 같은 한국어가 다른 곳에서 다른 영어로 쓰이는 둘(탭 '다운로드' ↔ 버튼 [다운로드] = Download, 묶음 '대화' ↔ 대화 내보내기 칸의 '대화' = Conversation)은 `main.js`의 `localizeSidebar()`가 번역 표를 올린 직후 문맥(`ctx`)을 붙여 다시 쓴다. '업데이트'는 웹 번역 표에서 사이드바 탭에만 쓰여 표의 영어를 Updates로 바꾼다.

탭 11개·묶음 이름 4개가 되면 기본 창(1280×860 — 화면 높이 약 820px)에서 '고급 설정 보기'를 켰을 때 사이드바가 넘쳐, 아래 묶음(`#sidebar-foot`, sticky)이 마지막 탭들을 가린다(결과 알림이 뜨면 더). 탭 버튼·묶음 이름의 세로 여백을 줄이고(버튼 높이 37 → 29px, 글자 13px 그대로), 로고·업데이트 배너·탭 목록을 `#nav-list` 하나로 묶어 그 목록만 스크롤되게 한다 — 아래 묶음은 늘 다 보이고 탭을 가리지 않는다. 여백만 줄여서는 2줄 알림이 뜬 상태가 들어가지 않는다(Step 3의 측정값).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (사이드바 순서·이름·묶음, 로고·탭 목록을 `#nav-list`로 묶기, `.nav-spacer` 삭제, 주석 두 줄)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`#nav-list` — 탭 목록만 스크롤, 탭 버튼·묶음 이름 세로 여백)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (`localizeSidebar`, 부팅)
- Modify: `scripts/docs/shoot_server.py` (`TABS` 순서)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_sidebar_groups_and_names_follow_the_spec():
    """사이드바(스펙 2026-10-13 control-panel-ui §2) — 홈 · [캐릭터] 캐릭터·기억 · [대화] 대화 모델·목소리·듣기 ·
    [관리] 다운로드·기기 연결·데이터·업데이트·정보 · [고급] 기록·진단. 묶음 이름은 누를 수 없는 머리글(.nav-cap)이고 탭 id는 그대로다.
    탭 '다운로드'·묶음 '대화'는 다른 곳의 같은 말과 영어가 달라 main.js가 번역 표를 올린 직후 문맥 번역으로 다시 쓴다."""
    html = _index_html()
    nav = html[html.index('<nav id="sidebar">'):html.index('<div id="sidebar-foot">')]
    items = re.findall(r'<(?:button class="nav-btn[^"]*" data-tab="([a-z0-9_]+)"[^>]*|div class="nav-cap"[^>]*)>([^<]+)<', nav)
    assert items == [
        ("monitoring", "홈"), ("", "캐릭터"), ("character", "캐릭터"), ("memory", "기억"),
        ("", "대화"), ("llm", "대화 모델"), ("ttsfilter", "목소리·듣기"),
        ("", "관리"), ("library", "다운로드"), ("devices", "기기 연결"), ("sql", "데이터"), ("update", "업데이트"),
        ("about", "정보"), ("", "고급"), ("logs", "기록·진단"),
    ]
    assert "About Me" not in nav and '<div class="nav-cap" id="nav-cap-chat">대화</div>' in nav
    # 기본 창(1280×860)에서 아래 묶음이 탭을 가리지 않게 — 로고·탭 목록은 #nav-list 하나 안에 있고 그 목록만 스크롤된다
    lst = html[html.index('<div id="nav-list">'):html.index('<div id="sidebar-foot">')]
    assert 'id="logo"' in lst and 'data-tab="monitoring"' in lst and 'data-tab="logs"' in lst and "nav-spacer" not in html
    css = _read_css("style.css")

    def rule(selector):
        return re.search(re.escape(selector) + r"\s*\{([^}]*)\}", css).group(1)

    assert "overflow-y: auto" in rule("#nav-list") and "min-height: 0" in rule("#nav-list") and ".nav-spacer" not in css
    pad = re.search(r"padding:\s*(\d+)px", rule(".nav-btn"))
    assert pad and int(pad.group(1)) >= 5 and "font-size: 13px" in rule(".nav-btn"), "탭 버튼은 글자 13px·높이 28px 이상(위아래 여백 5px 이상)"
    main = _read("main.js")
    body = _fn_body(main, "function localizeSidebar(")
    for needle in ('t("다운로드", { ctx: "사이드바 탭" })', 't("대화", { ctx: "사이드바 묶음" })', '"#nav-cap-chat"',
                   '.nav-btn[data-tab="library"]', "textContent"):
        assert needle in body, f"localizeSidebar: {needle} 누락"
    boot = main[main.index("async function boot()"):]
    assert boot.index("await loadI18n()") < boot.index("localizeSidebar()") < boot.index("mod.init(state)")
```

`test_naming_is_unified`의 목소리 탭 이름 줄:

바꾸기 전:
```python
    assert 'data-tab="ttsfilter">음성·감정·검색</button>' in html and "TTS/필터/RAG" not in html
```
바꾼 뒤:
```python
    assert 'data-tab="ttsfilter">목소리·듣기</button>' in html and "TTS/필터/RAG" not in html   # 2단계 이름(스펙 §2)
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k "sidebar_groups or naming_is_unified"`
Expected: FAIL — 두 테스트 모두 `AssertionError`(지금 사이드바는 `모니터링`부터 시작한다)

- [ ] **Step 3: 사이드바**

`OpenMascotAI_Server/Ui/web/index.html` 세 군데.

(1) 사이드바 주석 —

바꾸기 전:
```html
  <!-- ── 사이드바: 로고·업데이트 배너(tabs/update.js)·탭 버튼(data-tab = section id 접미)·고급 설정 보기(view.js)·언어/적용/종료(main.js) ── -->
```
바꾼 뒤:
```html
  <!-- ── 사이드바: 로고·업데이트 배너(tabs/update.js)·묶음 이름(.nav-cap)·탭 버튼(data-tab = section id 접미)·고급 설정 보기(view.js)·언어/적용/종료(main.js) ── -->
```

(2) 탭 목록 — 로고·업데이트 배너·탭 버튼을 `#nav-list`로 묶고(이 목록만 스크롤된다), 순서·이름·묶음을 바꾸고, 빈 간격 `.nav-spacer`는 지운다(남는 높이는 `#nav-list`가 채운다) —

바꾸기 전:
```html
  <nav id="sidebar">
    <img id="logo" src="img/openmascotai_mark.png" alt="OpenMascotAI">
    <div id="update-banner" class="hidden">
      <span>새 버전 <b id="update-banner-ver"></b></span>
      <button id="update-banner-go" class="accent">업데이트 탭</button>
      <button id="update-banner-close" title="이번 세션 동안 숨김">✕</button>
    </div>
    <button class="nav-btn active" data-tab="monitoring">모니터링</button>
    <button class="nav-btn" data-tab="llm">LLM</button>
    <button class="nav-btn" data-tab="ttsfilter">음성·감정·검색</button>
    <button class="nav-btn" data-tab="library">라이브러리</button>
    <button class="nav-btn" data-tab="devices">기기 연결</button>
    <button class="nav-btn" data-tab="character">캐릭터</button>
    <button class="nav-btn" data-tab="memory">기억</button>
    <button class="nav-btn" data-tab="sql">DB</button>
    <button class="nav-btn" data-tab="update">업데이트</button>
    <button class="nav-btn" data-tab="about">About Me</button>
    <!-- 고급 전용 묶음 — '고급 설정 보기'를 켰을 때만 보인다(data-level="advanced" — js/view.js·style.css, 스펙 2026-10-13 control-panel-ui §2) -->
    <div class="nav-cap" data-level="advanced">고급</div>
    <button class="nav-btn" data-tab="logs" data-level="advanced">기록·진단</button>
    <div class="nav-spacer"></div>
```
바꾼 뒤:
```html
  <nav id="sidebar">
    <!-- 위쪽(로고·업데이트 배너·탭 목록)만 스크롤된다 — 아래 묶음(#sidebar-foot)은 늘 다 보이고 탭 버튼을 가리지 않는다(style.css #nav-list) -->
    <div id="nav-list">
      <img id="logo" src="img/openmascotai_mark.png" alt="OpenMascotAI">
      <div id="update-banner" class="hidden">
        <span>새 버전 <b id="update-banner-ver"></b></span>
        <button id="update-banner-go" class="accent">업데이트 탭</button>
        <button id="update-banner-close" title="이번 세션 동안 숨김">✕</button>
      </div>
      <!-- 탭 구성(스펙 2026-10-13 control-panel-ui §2) — 묶음 이름(.nav-cap)은 누를 수 없는 머리글이다. 탭 id(data-tab)는 예전 그대로:
           홈=monitoring, 대화 모델=llm, 목소리·듣기=ttsfilter(음성 인식 포함), 다운로드=library, 데이터=sql, 정보=about -->
      <button class="nav-btn active" data-tab="monitoring">홈</button>
      <div class="nav-cap">캐릭터</div>
      <button class="nav-btn" data-tab="character">캐릭터</button>
      <button class="nav-btn" data-tab="memory">기억</button>
      <div class="nav-cap" id="nav-cap-chat">대화</div>
      <button class="nav-btn" data-tab="llm">대화 모델</button>
      <button class="nav-btn" data-tab="ttsfilter">목소리·듣기</button>
      <div class="nav-cap">관리</div>
      <button class="nav-btn" data-tab="library">다운로드</button>
      <button class="nav-btn" data-tab="devices">기기 연결</button>
      <button class="nav-btn" data-tab="sql">데이터</button>
      <button class="nav-btn" data-tab="update">업데이트</button>
      <button class="nav-btn" data-tab="about">정보</button>
      <!-- 고급 전용 묶음 — '고급 설정 보기'를 켰을 때만 보인다(data-level="advanced" — js/view.js·style.css, 스펙 2026-10-13 control-panel-ui §2) -->
      <div class="nav-cap" data-level="advanced">고급</div>
      <button class="nav-btn" data-tab="logs" data-level="advanced">기록·진단</button>
    </div>
```

(3) 정보 탭 구역 주석 —

바꾸기 전:
```html
    <!-- ── 탭: About Me(정적) ── -->
```
바꾼 뒤:
```html
    <!-- ── 탭: 정보(About — 정적) ── -->
```

`OpenMascotAI_Server/Ui/web/css/style.css` 두 군데 — 탭 목록만 스크롤, 탭 버튼·묶음 이름 세로 여백.

측정(Chromium, 화면 1280×820 = 기본 창 1280×860의 안쪽, '고급 설정 보기' 켬 — 계획 검증 때 ec937854 복사본에 Task 3~9를 적용해 쟀다. '가림'은 '기록·진단' 버튼 아래 끝이 아래 묶음 위 끝보다 내려간 길이):

| 상태 | 고치기 전(사이드바 전체가 스크롤, 아래 묶음 sticky) | 고친 뒤 |
|---|---|---|
| 알림 없음 | ko 141px·en 159px 넘침 — 가림 121·139px | 넘침 없음, 탭 목록도 스크롤 없음(ko 21.8px·en 3.8px 남음) |
| 실패 알림 2줄 | ko 199px·en 217px 넘침 — 가림 179·197px | 사이드바는 넘치지 않고 아래 묶음(ko 296px·en 314px)이 다 보인다. 탭 목록만 ko 40px·en 58px 스크롤 |
| 실패 알림 2줄 + [변경 취소] | ko 242px·en 260px 넘침 | 탭 목록만 ko 83px·en 101px 스크롤 |

탭 버튼 37 → 29px(글자 13px 그대로), 묶음 이름 16.5 → 14.3px(위 여백 10 → 6px), 탭 사이 4 → 2px. 여백만 줄이고 목록을 따로 스크롤시키지 않으면 2줄 알림에서 ko 52px·en 70px가 여전히 넘치고(버튼을 27px까지 줄여도 30·48px), 그만큼 아래 묶음이 탭을 가린다 — 그래서 탭 목록만 스크롤되게 한다. '고급 설정 보기'를 끄면(탭 10개·묶음 이름 3개) 2줄 알림까지 ko는 다 들어가고 en은 목록이 5px 스크롤된다.

(4) 빈 간격 규칙 자리에 `#nav-list`, 묶음 이름 여백 —

바꾸기 전:
```css
.nav-spacer { flex: 1 1 auto; min-height: 12px; }

/* 사이드바 묶음 이름(스펙 2026-10-13 control-panel-ui §2 — 캐릭터·대화·관리·고급) — 누를 수 없는 작은 머리글.
   '고급' 묶음은 data-level="advanced"라 '고급 설정 보기'를 켰을 때만 보인다 */
.nav-cap {
  margin: 10px 12px 0;
  color: var(--muted);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: .3px;
}
```
바꾼 뒤:
```css
/* 사이드바 위쪽(로고·업데이트 배너·탭 목록) — 이 목록만 스크롤된다. 탭 11개·묶음 이름 4개('고급 설정 보기' 켬)에 결과 알림까지
   뜨면 기본 창(1280×860)에서도 넘치는데, 사이드바 전체가 스크롤되면 아래 묶음(#sidebar-foot, sticky)이 마지막 탭들을 가렸다.
   목록을 따로 스크롤시키면 아래 묶음은 늘 다 보이고 탭 버튼을 가리지 않는다. 좌우를 사이드바 끝까지 넓혀 스크롤 막대가 가장자리에 붙는다 */
#nav-list {
  flex: 1 1 auto;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
  margin: 0 -10px;
  padding: 0 10px;
  overflow-y: auto;
}
#nav-list > * { flex-shrink: 0; }

/* 사이드바 묶음 이름(스펙 2026-10-13 control-panel-ui §2 — 캐릭터·대화·관리·고급) — 누를 수 없는 작은 머리글.
   '고급' 묶음은 data-level="advanced"라 '고급 설정 보기'를 켰을 때만 보인다 */
.nav-cap {
  margin: 6px 12px 0;
  color: var(--muted);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: .3px;
  line-height: 1.3;
}
```

(5) 탭 버튼 높이 —

바꾸기 전:
```css
  padding: 9px 12px;
```
바꾼 뒤:
```css
  padding: 5px 12px;               /* 높이 29px(글자 13px) — 누르기 쉬운 28px 이상을 지키면서 탭 11개·묶음 이름 4개가 기본 창에 들어가게 */
```

- [ ] **Step 4: `main.js` — 문맥 번역**

`OpenMascotAI_Server/Ui/web/js/main.js`에 Edit 세 번.

(1) `navOf` 아래에 `localizeSidebar` —

바꾸기 전:
```js
/** 모듈 이름 → 사이드바 탭 이름(NAV_OF, 없으면 그대로). */
function navOf(name) {
  return NAV_OF[name] || name;
}
```
바꾼 뒤:
```js
/** 모듈 이름 → 사이드바 탭 이름(NAV_OF, 없으면 그대로). */
function navOf(name) {
  return NAV_OF[name] || name;
}

// 사이드바 이름 중 같은 한국어가 다른 곳에서 다른 영어로 쓰이는 것(탭 '다운로드' ↔ 버튼 [다운로드], 묶음 '대화' ↔ 대화 내보내기 칸의
// '대화')은 정적 HTML 번역(i18n.js localizeDom — 문맥 없음)으로 갈라지지 않는다 — 번역 표를 올린 직후 문맥(ctx)을 붙여 다시 쓴다.
// 한국어 화면에서는 같은 글이 다시 들어갈 뿐이다.
/** 사이드바 탭 '다운로드'와 묶음 '대화'를 문맥 번역으로 바꾼다. 부팅 때 loadI18n 바로 뒤에 한 번. */
function localizeSidebar() {
  const labels = [
    ['.nav-btn[data-tab="library"]', t("다운로드", { ctx: "사이드바 탭" })],
    ["#nav-cap-chat", t("대화", { ctx: "사이드바 묶음" })],
  ];
  for (const [selector, label] of labels) {
    const el = document.querySelector(selector);
    if (el) el.textContent = label;
  }
}
```

(2) 부팅 —

바꾸기 전:
```js
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
```
바꾼 뒤:
```js
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  localizeSidebar();           // 사이드바 '다운로드'·묶음 '대화'는 문맥 번역(정적 HTML 번역에는 문맥이 없다)
```

(3) `boot()` 설명의 부팅 순서 —

바꾸기 전:
```js
 * 부팅 순서 — i18n 표 → 설명서 링크 → '고급 설정 보기'(view.load) → /api/state·/api/config → 탭 init/applyConfig →
```
바꾼 뒤:
```js
 * 부팅 순서 — i18n 표 → 사이드바 문맥 번역 → 설명서 링크 → '고급 설정 보기'(view.load) → /api/state·/api/config → 탭 init/applyConfig →
```

- [ ] **Step 5: 촬영 순서**

`scripts/docs/shoot_server.py` —

바꾸기 전:
```python
    "monitoring", "llm", "ttsfilter", "library", "devices",
    "character", "memory", "sql", "update", "about", "logs",
```
바꾼 뒤:
```python
    "monitoring", "character", "memory", "llm", "ttsfilter",
    "library", "devices", "sql", "update", "about", "logs",
```

- [ ] **Step 6: 번역 표**

새 문구는 `홈`·`목소리·듣기`·`데이터`·`정보`·`관리`(정적 HTML)와 문맥 붙은 `다운로드`(사이드바 탭)·`대화`(사이드바 묶음)이고, `업데이트`는 영어를 Updates로 바꾼다. 쓰이지 않게 되는 `모니터링`·`라이브러리`·`음성·감정·검색`은 `sync`가 지운다. 문맥이 있는 항목이 섞여 채움 파일은 목록 형식(`[{ko, ctx, en}]`)으로 쓴다.

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

스크래치 폴더에 `fill_phase2_task9.json`을 Write 도구로 만든다.

```json
[
  {"ko": "홈", "ctx": "", "en": "Home"},
  {"ko": "목소리·듣기", "ctx": "", "en": "Voice & listening"},
  {"ko": "데이터", "ctx": "", "en": "Data"},
  {"ko": "정보", "ctx": "", "en": "About"},
  {"ko": "관리", "ctx": "", "en": "Manage"},
  {"ko": "업데이트", "ctx": "", "en": "Updates"},
  {"ko": "다운로드", "ctx": "사이드바 탭", "en": "Downloads"},
  {"ko": "대화", "ctx": "사이드바 묶음", "en": "Chat"}
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Expected: `web: 8개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `111 passed`

Run(저장소 루트): `$PY -m pytest scripts/docs scripts/i18n -q`
Expected: PASS — `68 passed`

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/main.js scripts/docs/shoot_server.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 사이드바 묶음·새 탭 이름(홈·대화 모델·목소리·듣기·다운로드·데이터·정보) — 스펙 2026-10-13 control-panel-ui §2, 다운로드·대화는 문맥 번역, 탭 목록만 스크롤(기본 창에서 아래 묶음이 탭을 가리지 않게)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 10: 전체 확인과 기준치 측정

**Files:** (코드 변경 없음 — 결과는 보고만, 수집 결과 파일은 커밋하지 않는다)

- [ ] **Step 1: 웹 계약 테스트**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — `111 passed`(1단계 끝 102 + Task 1 뒤에 더한 이름 import 검사 1(aec843cd) + 이 단계 새 테스트 8)

- [ ] **Step 2: 서버 테스트 전체**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest -q -p no:cacheprovider`
Expected: PASS — 실패 0(실제 서버가 3545·3982에 떠 있으면 `test_supervisor` 2건이 포트 때문에 실패할 수 있다 — 그때는 서버를 끄고 다시 돌린다). PC 멈춤 이력이 있으니 다른 무거운 작업과 겹쳐 돌리지 않는다.

- [ ] **Step 3: 스크립트 게이트**

Run(저장소 루트): `$PY -m pytest scripts/ui scripts/docs scripts/i18n -q`
Expected: PASS — `159 passed, 1 skipped`(scripts/ui 91 + scripts/docs 24 + scripts/i18n 44. 건너뜀 1은 conda 환경에 playwright가 없어 `scripts/ui/test_collect_panel.py`의 실제 브라우저 테스트가 빠진 것)

- [ ] **Step 4: 관리 서버를 새 코드로 띄우고 손으로 확인**

관리 서버가 3990에 떠 있으면 먼저 끈다(조정자가 촬영용으로 띄워 둔 `scripts/docs/run_manager.py`일 수 있다 — 그 프로세스만 끈다). 그다음 백그라운드로 띄운다.

Run(저장소 루트, 백그라운드): `$PY scripts/docs/run_manager.py --port 3990`

브라우저(개발자 도구 콘솔을 열어 둔다)로 확인한다. [설정 적용]은 누르지 않는다 — 바꿔 본 칸은 마지막에 [변경 취소]로 버린다.
- `http://127.0.0.1:3990/?view=simple` — 사이드바가 홈 · 캐릭터(묶음) 캐릭터·기억 · 대화(묶음) 대화 모델·목소리·듣기 · 관리(묶음) 다운로드·기기 연결·데이터·업데이트·정보 순서이고 '고급'·'기록·진단'은 보이지 않는다. 탭을 하나씩 눌러 모두 열리고, "이 탭을 불러오지 못했습니다" 카드와 콘솔의 빨간 오류가 없다.
- 홈: 상태 표시등·시작하기·최근 진단·"접속:" 줄·[진단 정보 복사]·[진단 묶음 저장]·자동 시작 두 칸은 그대로 있고, 로그 두 창·GPU/API 사용량·다른 기기 접속·로컬/API 토글은 없다.
- 대화 모델: 맨 위 '어디서 대화를 처리할까요?'에 [로컬]/[API]. API 모델 ID가 비어 있으면 [API]가 저장 없이 API 화면과 "(미적용)"을 보이고 저사양·원래대로가 나타난다 — [로컬]로 되돌린다. 맨 아래 '대화 기능'에 웹 검색 사용.
- 목소리·듣기: 목소리·감정 분석 카드 아래에 음성인식 카드 둘. '음성인식 사용'을 바꾸면 사이드바 '목소리·듣기'에 점이 붙는다.
- 기기 연결: '다른 기기에서 접속' 카드(방화벽 여는 방법 ↗·접속 토큰)와 '연결된 기기'(캐릭터 앱이 붙어 있으면 이름·종류·접속 시각, 없으면 "연결된 기기 없음").
- `http://127.0.0.1:3990/?view=advanced` — '고급'·'기록·진단'이 보이고, 그 탭에 진단·System 로그·LLM 로그·GPU 사용량·(API 모드면) API 사용량·웹 검색 시험이 있다. [진단 정보 복사]를 누르면 System 로그에 "진단 정보를 복사했습니다" 줄, [진단 묶음 저장]은 미리보기 창(Esc로 닫는다 — 저장하지 않는다). 결과 알림 글을 누르면 '기록·진단'으로 간다.
- `http://127.0.0.1:3990/?view=advanced&lang=en` — 사이드바가 Home · Character(묶음) Character · Memory · Chat(묶음) Chat model · Voice & listening · Manage(묶음) Downloads · Connected devices · Data · Updates · About · Advanced(묶음) Logs & diagnostics 순서이고, 아래 스위치 이름은 Show advanced(1단계).
- 창 크기 1280×860(기본)·`?view=advanced`: 사이드바 아래 묶음(설명서 링크~[프로그램 종료])이 늘 다 보이고 탭 버튼을 가리지 않는다. 범위 밖 숫자를 넣고 [설정 적용]을 눌러 빨간 알림을 띄워도(저장되지 않는다) 아래 묶음은 그대로이고 탭 목록만 스크롤된다.
- 바꿔 본 칸이 있으면 [변경 취소]로 버린다. `curl -s http://127.0.0.1:3990/api/ui-view`는 여전히 처음 값(주소창 `?view=`는 저장하지 않는다).

- [ ] **Step 5: 기준치 측정(정보용)**

Run(저장소 루트):
`uv run --quiet --with playwright python scripts/ui/collect_panel.py --out .superpowers/ui-audit/baseline-phase2.json`
(uv는 `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv` — PATH에 없으면 이 경로로)

Expected: 종료 코드 1(위반 있음 — 탭 안 문구는 4·7단계에서 바뀐다). 종료 코드 2(`수집 실패 (…)` 한 줄)는 검사를 못 한 것이다 — 3990 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더 돌리고, 그래도 2면 멈추고 그 줄을 보고한다. 1이면 마지막 줄 `검사 N개 · 위반 M건`과, 위반을 `where`·규칙별로 센 표를 보고에 적는다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/baseline-phase2.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); print(collections.Counter(v.where for v in vs).most_common()); print(collections.Counter(v.rule_id for v in vs).most_common(15))"`

참고 — 1단계 끝 실측(`.superpowers/ui-audit/baseline-phase1.json`, 이 PC의 실제 설정·모델): `검사 722개 · 위반 267건`. 계획을 검증할 때 모델·설정이 없는 빈 데이터로 같은 수집기를 돌린 값은 1단계 끝(03a03fe2 복사본) `검사 754개 · 위반 285건` → 이 단계 뒤(ec937854 복사본에 Task 3~9) `검사 710개 · 위반 227건`이었다 — `sidebar` 8건(About Me·LLM·DB 등) → 0건, `tab/monitoring` 90건 → 27건(로그·GPU·API 사용량이 고급 탭으로), `tab/devices` 19건이 새로 생기고, `tab/asr` 8건은 목소리 탭으로 합쳐지되 웹 검색 시험이 고급 탭으로 빠져 `tab/ttsfilter`는 23건 → 25건. 실제 값은 GPU·모델·설정에 따라 다르다 — `baseline-phase1.json`과 이 파일의 `where`별 수를 나란히 적는다. 모인 `where`에 `tab/devices`가 있고 `tab/asr`·`tab/logs`는 없어야 한다(묶음 이름 `.nav-cap`은 탭으로 세지 않고 사이드바 글로만 모인다 — 수집기는 `#sidebar .nav-btn`만 탭으로 돈다).

- [ ] **Step 6: 관리 서버 끄기**

Step 4에서 띄운 관리 서버를 끈다. 창 없이 띄운 `run_manager.py`는 `/api/shutdown`에 `{"ok":true}`로 답하고도 프로세스가 남는다 — 그 프로세스를 직접 끈다. PowerShell:
`Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*run_manager.py*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }`
그 뒤 3990 포트가 비었는지 확인한다(`Get-NetTCPConnection -LocalPort 3990 -State Listen` 결과 없음).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- 탭 id는 그대로 두고(`monitoring`=홈, `llm`=대화 모델, `ttsfilter`=목소리·듣기, `library`=다운로드, `sql`=데이터, `about`=정보) 새 탭만 `devices`·`logs`. 옮기는 칸의 DOM id도 그대로이고, 대화 모델 탭으로 가는 전환 칸(`llm-mode-*`·`llm-vram-presets`·`llm-low-vram`·`llm-vram-restore`)과 웹 검색 시험(`logs-rag-*`)·웹 검색 라디오(`llm-web`)만 이름을 바꿨다.
- `appendLog`는 `logs.js`로 옮기고 import하던 12곳·`main.js`를 모두 고쳤다(다시 내보내기 없음). `logs`는 탭 등록부 맨 앞(로그창이 먼저 생긴다).
- 진단 두 버튼은 홈에도 남기고 '기록·진단'에도 둔다. 진단 줄·준비 점검을 모으는 코드는 모니터링에 두고, '기록·진단' 버튼은 window 이벤트(`oma:diag-copy`·`oma:diag-bundle`, 누른 버튼을 `detail.button`)로 넘긴다(모니터링이 `logs.js`를 import하므로 거꾸로 import하면 순환).
- 공용 도우미 둘을 새로 뒀다 — `js/clipboard.js`(로그창 복사·진단 정보 복사), `js/client_list.js`(홈 "접속:" 줄·기기 연결 목록).
- `remote.js`는 `git mv`로 `js/tabs/devices/remote.js`. 진단 로그 파일 칸은 `panel_prefs.js`에서 `js/tabs/logs/diag_log.js`로 떼어 냈다(자동 시작 두 칸은 홈에 남는다). GPU·API 사용량은 `js/tabs/logs/usage.js`.
- '연결된 기기' 카드는 이름·종류·접속 시각(주소는 줄 풍선), 기기 이름에 `data-user-text`. 홈 "접속:" 줄과 같은 `/api/server/runtime`을 이 탭이 보일 때만 5초마다 읽는다.
- 로컬/API 카드는 대화 모델 탭 맨 위 하나(두 화면 위), '대화 기능' 카드는 두 화면 아래 하나. 카드 제목은 스펙 이름('어디서 대화를 처리할까요?'·'대화 기능'·'웹 검색 시험'·'연결된 기기'), 칸 문구와 버튼 이름('로컬'·'API'·'RAG 테스트' 등)은 4단계까지 그대로.
- 음성 인식은 목소리 탭 구역 안 정적 자리 둘(`#ttsfilter-root`·`#asr-root`)에 그린다(등록 순서에 기대지 않는다). `main.js`의 `NAV_OF = { asr: "ttsfilter" }`가 탭 점·막힌 칸 옮기기·초기화 실패 보고를, 실패 카드는 `#<이름>-root`가 있으면 그 자리를 쓴다.
- 버튼이 숨은 탭(고급 끔)은 `showTab`이 열지 않고 `false`를 돌려준다 — `showTab`을 거치는 길(새로 읽은 뒤 복귀·적용을 막은 칸으로 옮기기·첫 API 전환 안내·부팅 실패 카드)은 모두 숨은 탭을 열지 않는다. 새로 읽은 뒤 복귀가 `logs`를 가리키면 홈에 머물고, 적용을 막은 칸이 숨은 탭에 있으면 탭을 옮기지도 칸을 펼치지도 않고 사유만 로그·알림에 남긴다(이 단계에서는 숨은 탭에 `validateConfig`가 없어 대비용이다). 결과 알림 글은 '기록·진단'이 보일 때만 그 탭으로, 아니면 예전처럼 모니터링으로 간다. 글 풍선도 같은 판정이다 — 보일 때만 이동 안내, 숨었으면 `title`을 지워 `#result-notice`의 전체 문구 풍선이 보이고, 알림이 떠 있는 채로 보기를 전환해도(`oma:view-changed`) 따라간다.
- 설명서 링크: `devices`·`logs` → `server/monitoring`(덩어리 3 전까지), `asr` 삭제(목소리 탭은 `server/tts-filter-rag`).
- 사이드바: 로고·업데이트 배너·탭 목록을 `#nav-list` 하나로 묶어 그 목록만 스크롤된다(아래 묶음은 늘 보이고 탭을 가리지 않는다). 탭 버튼 29px(글자 13px)·묶음 이름 위 여백 6px·탭 사이 2px. 여백만 줄여서는 기본 창(1280×860)에 2줄 알림까지 들어가지 않아(Task 9의 측정값) 스크롤을 택했다 — 로고를 64px로 줄이고 아래 묶음 줄 간격(설명서 링크·스위치·언어 토글의 아래 여백 8 → 2px)까지 좁히면 2줄 알림도 들어가지만(ko 24px·en 6px 남음) 디자인 결정이라 하지 않았다.
- 촬영 스크립트: 탭 목록을 `index.html`과 대조하는 테스트로 바꾸고, 주소창 `?view=simple`로 찍되 고급 전용 탭(`ADVANCED_TABS`)만 그 장면에서 `js/view.js` `setAdvanced`로 '고급 설정 보기'를 켰다 끈다(사이드바 스위치도 켜진 모습으로 찍힌다 — `?view=simple|advanced` 지정 창이라 저장되지 않고, 지정 창이 아니면 던져서 촬영을 멈춘다).
- 영어 이름: 정적 HTML 번역에 문맥이 없어 '다운로드'(버튼 Download와 충돌)·묶음 '대화'(대화 내보내기 칸 Conversation과 충돌)는 `main.js` `localizeSidebar()`가 문맥 번역으로 다시 쓰고, '업데이트'는 웹 표에서 사이드바에만 쓰여 표의 영어를 Updates로 바꿨다. 카드 제목 영어: Diagnostics · Web search test · Currently connected · Where should conversations be processed? · Chat features.

## 실행 뒤 덧붙임(검토 보강·마무리 정리, 2026-10-14)

계획대로 Task 1~9를 커밋한 뒤 검토에서 나온 것을 따로 커밋했다(계획 본문의 Task 2·3·6·7·8 테스트 블록은 그 결과에 맞춰 고쳐 두었다).
- 웹 정적 테스트에 '이름 import가 실제 export인지' 가드(aec843cd) — 위 수치는 이 테스트를 포함한 값.
- 마무리 정리 65ee5637·f20d0f3d·9b822d14: 탭 목록 스크롤 안에서 지금 탭을 늘 보이게(showTab의 scrollIntoView + #nav-list·업데이트 배너
  ResizeObserver), 포커스 테두리 안쪽, #nav-list 최소 높이 120px, localizeSidebar는 번역이 있을 때만 덮어씀, API 사용량은 '기록·진단'이
  보일 때만 조회, 진단 버튼이 처리되지 않으면 오류 알림(detail.handled), 로그 구독을 usage.init보다 먼저, 기기 목록 첫 응답 전 '없음'
  안 보임·창이 다시 보이면 바로 새로 읽기, 로컬/API 토글 접근성(aria-pressed·role="group"), 웹 검색 라디오는 VRAM 예상 다시 조회 안 함.
- 영어 이름 변경: 탭 '기기 연결' = Devices, 카드 '연결된 기기' = Connected devices(위 본문의 "Connected devices"·"Currently connected"는 계획 당시 이름).

## 이 단계가 하지 않는 것(다음 단계)

- 홈 다시 짜기(상태 카드·처음 설정·문제 카드·켜는 방법) — 3단계. 그때까지 홈(모니터링)에 표시등 6개·시작하기 카드·최근 진단·"접속:" 줄·진단 두 버튼·자동 시작 두 칸이 그대로 있다.
- 탭 안 기본 화면(쉬운 이름·`data-level="advanced"`·`data-user-text` 붙이기, '서버 기록'·'대화 모델 기록' 같은 카드 이름, 버튼 이름) — 4단계. 저장 방식(로컬/API는 고르기만 하고 [설정 적용]) — 5단계, 패널 안 확인 창 — 6단계, 서버 문구 — 7단계.
- 알고 두는 낡은 표현(그 단계들에서 고친다): 문구 속 예전 탭 이름 — 홈 시작하기 카드의 [라이브러리 탭]·[LLM 탭]·"라이브러리 탭의 [전부 다운로드]", 홈 DB 카드의 [DB 탭으로], `main.js`의 "LLM 탭에서 …"·"모니터링 탭에서 [재시작]하면 반영됩니다", `character/profiles.js`의 "모니터링 탭에서 [재시작]하면 …", `library.js`의 "LLM 탭의 LoRA 드롭다운", `llm.js`의 "라이브러리 탭에서 llama.cpp (CUDA)를 받으세요", `llm/model_select.js`의 "(… 라이브러리 탭에서 다운로드)", 그리고 서버(Core)가 보내는 문구의 탭 이름. 손대지 않은 파일의 주석(`service_state.js`·`ttsfilter.js`·`asr.js`의 저사양 설명 등)에도 "모니터링 탭"이 남는다.
- 저사양·원래대로의 "이미 저사양 설정입니다" 같은 안내는 예전처럼 System 로그에만 남는다(사이드바 알림 없음) — 로그가 고급 탭으로 가서 기본 화면에서는 보이지 않는다. 4·5단계에서 그 카드 안에 결과를 보이도록 고친다.
- 오류에서 고급 항목으로 바로 가기(user-centered-ui §4-4 — '고급 설정 보기'를 켜고 그 칸으로). 적용을 막은 칸이 숨은 고급 칸이나 고급 전용 탭에 있으면 `view.setAdvanced(true)` 뒤 보여 주자는 1단계 검토 의견도, 탭 안에 고급 칸(`data-level="advanced"`)이 처음 생기는 4단계에서 함께 다룬다 — 이 단계의 `blockedByInvalidFields`는 숨은 탭이면 머물고 사유만 남긴다.
