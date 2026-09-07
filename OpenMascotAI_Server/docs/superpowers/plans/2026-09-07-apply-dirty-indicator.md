# 설정 적용 버튼 미적용 표시·재시작 확인창 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널의 설정 적용 버튼이 "폼 ≠ 마지막 저장 상태"일 때 강조되고, 서버 실행 중 적용은 확인창을 거치며, 재시작 중·저장 중에는 눌리지 않게 한다.

**Architecture:** 새 모듈 `Ui/web/js/dirty.js`가 전 탭 `collectConfig()`를 합친 정규화 문자열을 기준선으로 들고 trusted input/change + 1초 폴링으로 재판정한다. `main.js`가 수집 함수를 주입하고 버튼 라벨·활성·강조와 확인창·로그를 맡는다. LLM 모델 목록 보류 적용 뒤에만 `model_select.js`가 기준선을 다시 잡는다. 서버 코드는 손대지 않는다.

**Tech Stack:** 바닐라 ES 모듈(브라우저), CSS, pytest 정적 계약 테스트(`tests/test_web_ui_static.py`). Node 없음.

**스펙:** `docs/superpowers/specs/2026-09-07-apply-dirty-indicator-design.md`

**작업 디렉터리:** 모든 경로·명령은 `OpenMascotAI_Server/` 기준. git 루트는 한 단계 위(`OpenMascotAI/`)이지만 `git add`는 이 디렉터리에서 상대 경로로 하면 된다.

**테스트 명령(PowerShell):**
```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
현재 기준선: `23 passed`. 시스템 python에는 pytest가 없으므로 반드시 위 경로를 쓴다.

**커밋 꼬리(모든 커밋 공통):**
```
Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
```

---

## 파일 구조

| 파일 | 역할 | 변경 |
|---|---|---|
| `Ui/web/js/dirty.js` | 기준선·재판정·리스너. 탭을 모른다. | 신규 |
| `Ui/web/js/main.js` | 수집 함수 주입, 버튼 상태 표, 확인창, 저장 로그, beforeunload | 수정 |
| `Ui/web/js/tabs/llm/model_select.js` | 보류 적용 뒤 `dirty.rebase()`; `collect()` 순수화 + `markSaved()` | Task 1 리뷰 반영 + Task 4 |
| `Ui/web/js/tabs/llm.js` | `onSaved` → `modelSelect.markSaved()` | Task 1 리뷰 반영 |
| `Ui/web/css/style.css` | `#apply-btn.dirty` 강조·펄스·reduced-motion | 추가 |
| `tests/test_web_ui_static.py` | 계약 문자열 테스트 4개 + 괄호 균형 목록에 `dirty.js` | 추가 |

---

### Task 1: `dirty.js` 모듈

**Files:**
- Create: `Ui/web/js/dirty.js`
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 추가**

`tests/test_web_ui_static.py` 끝에 덧붙인다:

```python
def test_dirty_module_contract():
    """설정 적용 버튼 미적용 표시 — 스펙 2026-09-07 apply-dirty-indicator §4-1.
    탭 모듈을 import하지 않고(main.js가 수집 함수를 주입), trusted 이벤트 + 폴링으로 재판정."""
    src = _read("dirty.js")
    for needle in ("export function install", "export function rebase", "export function recheck",
                   "export function isDirty", "export function onChange",
                   "e.isTrusted", "setInterval(recheck"):
        assert needle in src, f"{needle} 누락"
    assert 'from "./tabs/' not in src, "dirty.js는 탭 모듈을 import하지 않는다"
```

그리고 `test_js_modules_have_balanced_brackets`의 파일 목록 첫 줄 `("api.js", "main.js", ...`를 `("api.js", "dirty.js", "main.js", ...`로 바꾼다.

- [ ] **Step 2: 실패 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
기대: `FileNotFoundError ... dirty.js`로 2개 실패(`test_dirty_module_contract`, `test_js_modules_have_balanced_brackets`).

- [ ] **Step 3: 모듈 작성**

`Ui/web/js/dirty.js`:

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/dirty.js
// 설정 적용 버튼의 "미적용 변경" 판정 (스펙 2026-09-07 apply-dirty-indicator §3-1·§4-1).
//   · 기준선 = 모든 탭 collectConfig()를 합친 객체의 정규화 문자열(키 재귀 정렬 JSON).
//   · dirty = 지금 폼에서 모은 문자열 !== 기준선.
//   · 재판정: #content의 trusted input/change 즉시 + 1초 폴링. 폴링은 버튼·비동기 작업이
//     폼을 프로그램적으로 바꾸는 경우(컨셉 자동 생성, 참조 음성 찾아보기·전체 초기화,
//     모델 새로고침 뒤 선택 소실)를 탭에 훅을 심지 않고 잡는 안전망이다.
//   · 탭 모듈을 import하지 않는다 — 수집 함수는 main.js가 install()로 넣는다. ws.js처럼
//     어디서든 import할 수 있어야 하기 때문(model_select가 보류 적용 뒤 rebase()를 부른다).
// ──────────────────────────────────────────────────────────────────────────────
const POLL_MS = 1000;

let collectAll = null;      // () => object — main.js가 주입
let baseline = "";          // 마지막 저장(또는 로드) 시점의 정규화 문자열
let dirty = false;
const listeners = new Set();

// 키 순서에 의존하지 않는 직렬화 — 탭마다 반환 키 순서가 다를 수 있고, 배열은 순서가
// 의미(GPU 슬롯)라 그대로 둔다. undefined는 JSON.stringify가 빼먹으므로 null로 맞춘다.
function canonical(v) {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    return "{" + Object.keys(v).sort()
      .map((k) => JSON.stringify(k) + ":" + canonical(v[k])).join(",") + "}";
  }
  return JSON.stringify(v === undefined ? null : v);
}

function snapshot() {
  try { return canonical(collectAll ? collectAll() : {}); }
  catch (_) { return baseline; }   // 탭 DOM이 아직 없는 등 수집 불가 — 판정 보류(clean 취급)
}

function setDirty(next) {
  if (next === dirty) return;
  dirty = next;
  listeners.forEach((fn) => fn(dirty));
}

// main.js가 boot에서 한 번 호출 — 수집 함수 주입, 이벤트·폴링 시작.
export function install(collect) {
  collectAll = collect;
  const content = document.getElementById("content");
  for (const type of ["input", "change"]) {
    content.addEventListener(type, (e) => { if (e.isTrusted) recheck(); });
  }
  setInterval(recheck, POLL_MS);
}

// 지금 폼 상태를 기준선으로 — boot 직후·저장 성공 직후·보류 적용 직후.
export function rebase() {
  baseline = snapshot();
  setDirty(false);
}

export function recheck() {
  setDirty(snapshot() !== baseline);
}

export function isDirty() { return dirty; }

// dirty 값이 바뀔 때만 fn(dirty).
export function onChange(fn) { listeners.add(fn); }
```

- [ ] **Step 4: 통과 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
기대: `24 passed`.

- [ ] **Step 5: 커밋**

```powershell
git add Ui/web/js/dirty.js tests/test_web_ui_static.py
git commit -m @'
feat(web): dirty.js — 설정 폼 미적용 변경 판정 모듈(기준선·trusted 이벤트·1초 폴링)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
'@
```

---

### Task 1 리뷰 반영 (실행 중 추가)

코드 품질 리뷰가 잡은 두 가지를 Task 1 직후에 고쳤다(커밋은 Task 1 뒤, Task 2 앞).

- **`model_select.collect()`가 순수 읽기가 아니었다.** `collect()` 안에서 `last = {...out}`을
  갱신했는데, dirty 폴링이 매초 `collectAll()`을 부르면 `last`가 저장값이 아니라 현재 DOM을
  따라가 "폴더를 옮겼다 돌아올 때 저장된 LoRA 복원"(`renderLoraOptions`의
  `sel.value || last.LORA_PATH`)이 깨진다. → `collect()`에서 갱신 제거,
  `export function markSaved()` 신설, `tabs/llm.js`에 `onSaved(result)`를 추가해 저장 성공
  (`result.ok`)일 때만 `modelSelect.markSaved()`.
- **`dirty.snapshot()`이 예외를 조용히 삼켰다.** 요소 id 하나만 바뀌어도 기능이 소리 없이
  죽는다. → 첫 실패 1회 `console.warn`, 그 뒤엔 기존대로 기준선 반환(clean 취급).
- `install()` 중복 호출·`#content` 부재 가드, 테스트 needle(`Object.keys(v).sort()`,
  `console.warn(`) 추가, `test_model_select_collect_is_pure_and_llm_marks_saved` 신설.

이후 태스크의 테스트 수 기대치는 +1(Task 2 → 26, Task 3 → 27, Task 4 → 28).

---

### Task 2: 버튼 강조 CSS

**Files:**
- Modify: `Ui/web/css/style.css` (`button.danger` 블록 뒤, 약 195행)
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 추가**

`tests/test_web_ui_static.py` 끝에:

```python
def test_apply_button_dirty_css():
    """미적용 강조는 #apply-btn.dirty 하나로 — 펄스는 reduced-motion에서 꺼진다(스펙 §3-2)."""
    src = _read_css("style.css")
    for needle in ("#sidebar #apply-btn.dirty", "@keyframes apply-pulse",
                   "prefers-reduced-motion: reduce"):
        assert needle in src, f"{needle} 누락"
```

- [ ] **Step 2: 실패 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q -k dirty_css
```
기대: `1 failed` (`#sidebar #apply-btn.dirty 누락`).

- [ ] **Step 3: CSS 추가**

`Ui/web/css/style.css`의 `button.danger { ... }` 블록 바로 뒤에:

```css
/* 설정 적용 버튼 — 미적용 변경 강조 (스펙 2026-09-07 apply-dirty-indicator §3-2).
   배경은 accent 그대로, 밝은 테두리 + 느린 펄스만 얹는다. disabled면 main.js가 클래스를 뗀다. */
#sidebar #apply-btn.dirty {
  border-color: #dbe7ff;
  box-shadow: 0 0 0 2px rgba(79, 140, 255, .45);
  animation: apply-pulse 1.6s ease-in-out infinite;
}
@keyframes apply-pulse {
  0%, 100% { box-shadow: 0 0 0 2px rgba(79, 140, 255, .45); }
  50%      { box-shadow: 0 0 0 4px rgba(79, 140, 255, .15); }
}
@media (prefers-reduced-motion: reduce) {
  #sidebar #apply-btn.dirty { animation: none; }
}
```

- [ ] **Step 4: 통과 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
기대: `26 passed`.

- [ ] **Step 5: 커밋**

```powershell
git add Ui/web/css/style.css tests/test_web_ui_static.py
git commit -m @'
feat(web): 설정 적용 버튼 미적용 강조 CSS(#apply-btn.dirty·펄스·reduced-motion)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
'@
```

---

### Task 3: `main.js` 배선 — 버튼 상태·확인창·로그·beforeunload

**Files:**
- Modify: `Ui/web/js/main.js` (전체 교체)
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 추가**

`tests/test_web_ui_static.py` 끝에:

```python
def test_main_wires_dirty_indicator_and_restart_confirm():
    """스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3·§3-4·§4-2."""
    src = _read("main.js")
    assert 'from "./dirty.js"' in src
    # boot 직후 + 저장 성공 직후 두 곳에서 기준선을 다시 잡는다
    assert src.count("dirty.rebase()") >= 2, "boot·저장 성공에서 dirty.rebase()"
    for needle in ("dirty.install(collectAll)", "dirty.onChange(updateApplyButton)",
                   'on("status"', "window.confirm(RESTART_CONFIRM)", "메인 서버를 재시작합니다",
                   "설정 적용 · 변경 있음 (재시작)", "재시작 중…", "저장 중…",
                   'classList.toggle("dirty"', "result.restarted", "다음 서버 시작 시 반영",
                   '"beforeunload"',
                   # 기존 실패 경로 계약은 그대로
                   "설정 저장 실패", "onSaved({ ok: false"):
        assert needle in src, f"{needle} 누락"
```

- [ ] **Step 2: 실패 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q -k main_wires
```
기대: `1 failed` (`from "./dirty.js"` 누락).

- [ ] **Step 3: `main.js` 교체**

`Ui/web/js/main.js` 전체를 다음으로 바꾼다. 탭 전환·프로그램 종료·boot의 기존 동작은 그대로이고, 설정 적용 부분만 재구성한다.

```js
import { api } from "./api.js";
import { connect, on } from "./ws.js";
import * as dirty from "./dirty.js";
import * as monitoring from "./tabs/monitoring.js";
import * as llm from "./tabs/llm.js";
import * as ttsfilter from "./tabs/ttsfilter.js";
import * as asr from "./tabs/asr.js";
import * as library from "./tabs/library.js";
import * as character from "./tabs/character.js";
import * as memory from "./tabs/memory.js";
import * as sql from "./tabs/sql.js";
import * as update from "./tabs/update.js";

const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };

// 모든 탭의 폼 상태를 한 객체로 — 설정 적용(PUT 본문)과 dirty 판정(기준선 비교)이 같은 함수를 쓴다.
function collectAll() {
  const data = {};
  for (const mod of Object.values(tabs)) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  return data;
}

// 탭 전환
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".tab").forEach((t) => t.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
  });
});

// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고,
// 실행 중 적용(= 전 프로세스 재시작)은 확인창을 거친다. clean이어도 버튼은 눌린다 —
// 판정에 구멍이 있어도 적용 자체가 막히면 안 된다.
let running = false;        // WS status.running — 메인 프로세스 생존
let overall = "stopped";    // WS status.overall
let applying = false;       // PUT 진행 중

const RESTART_CONFIRM =
  "설정을 저장하고 메인 서버를 재시작합니다.\n" +
  "진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.\n" +
  "계속할까요?";

function updateApplyButton() {
  const btn = document.getElementById("apply-btn");
  const isDirty = dirty.isDirty();
  let label = "설정 적용";
  let disabled = false;
  if (applying) { label = "저장 중…"; disabled = true; }
  else if (overall === "restarting") { label = "재시작 중…"; disabled = true; }
  else if (isDirty) label = running ? "설정 적용 · 변경 있음 (재시작)" : "설정 적용 · 변경 있음";
  btn.textContent = label;
  btn.disabled = disabled;
  btn.classList.toggle("dirty", isDirty && !disabled);
}
dirty.onChange(updateApplyButton);
on("status", (s) => {
  running = !!s.running;
  overall = s.overall || "stopped";
  updateApplyButton();
});

// PUT /api/config — 저장 결과(warnings 등)는 onSaved를 가진 탭에 넘기고, 거부(400)·실패는
// System 로그에 남긴다. 성공하면 기준선을 다시 잡아 강조를 끈다. 실패면 dirty 유지.
async function applyConfig() {
  let result;
  try {
    result = await api.put("/api/config", collectAll());
  } catch (err) {
    monitoring.appendLog({ channel: "system", css: "log-error",
                           message: `설정 저장 실패: ${err.message}` });
    // 거부 사유(400 detail 포함)를 탭에도 넘긴다 — 어느 행이 막았는지 그 자리에서 보이게
    for (const mod of Object.values(tabs)) {
      if (mod.onSaved) mod.onSaved({ ok: false, warnings: [], error: err.message });
    }
    return;
  }
  dirty.rebase();
  for (const w of (result && result.warnings) || []) {
    monitoring.appendLog({ channel: "system", css: "log-warning", message: `설정 경고: ${w}` });
  }
  monitoring.appendLog({ channel: "system", css: "log-success",
                         message: (result && result.restarted)
                           ? "설정 저장됨 — 메인 서버를 재시작합니다"
                           : "설정 저장됨 — 다음 서버 시작 시 반영됩니다" });
  for (const mod of Object.values(tabs)) {
    if (mod.onSaved) mod.onSaved(result);
  }
}

document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying) return;
  if (running && !window.confirm(RESTART_CONFIRM)) return;
  applying = true;
  updateApplyButton();
  try {
    await applyConfig();
  } finally {
    applying = false;
    updateApplyButton();   // 재시작이 걸렸다면 곧 status(restarting)가 와서 다시 비활성된다
  }
});

// 미적용 변경이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기에서는 안 뜰 수 있다 — 덤이다.
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty()) return;
  e.preventDefault();
  e.returnValue = "";
});

// 프로그램 종료 (기존 ExitButton 동작)
document.getElementById("exit-btn").addEventListener("click", async () => {
  try { await api.post("/api/shutdown"); } catch (_) {}
  document.body.innerHTML = "<p style='margin:2rem'>종료되었습니다. 이 창은 닫아도 됩니다.</p>";
  window.close();   // pywebview에서는 무시될 수 있음 — watch_shutdown이 창을 닫는다
});

async function boot() {
  const state = await api.get("/api/state");
  const config = (await api.get("/api/config")).config;
  for (const mod of Object.values(tabs)) {
    mod.init(state);                       // 탭 DOM 렌더 + WS 핸들러 등록
    if (mod.applyConfig) mod.applyConfig(config);
  }
  // about 탭은 정적 — index에서 직접 렌더
  // 폼 복원이 끝난 지금이 기준선. LLM 모델 목록은 비동기라 model_select가 보류 적용 뒤 다시 잡는다.
  dirty.install(collectAll);
  dirty.rebase();
  connect();
}
boot();
```

- [ ] **Step 4: 통과 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
기대: `27 passed`. (`test_js_modules_have_balanced_brackets`·`test_js_relative_imports_resolve`가 새 main.js도 검사한다.)

- [ ] **Step 5: 커밋**

```powershell
git add Ui/web/js/main.js tests/test_web_ui_static.py
git commit -m @'
feat(web): 설정 적용 버튼 — 미적용 변경 강조·실행 중 재시작 확인창·저장 중/재시작 중 비활성·저장 결과 로그

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
'@
```

---

### Task 4: 모델 목록 보류 적용 뒤 기준선 재설정

**Files:**
- Modify: `Ui/web/js/tabs/llm/model_select.js` (상단 주석 7행, import 10~11행, `refresh()` pending 분기 112~115행)
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 추가**

`tests/test_web_ui_static.py` 끝에:

```python
def test_model_select_rebases_dirty_after_pending_apply():
    """boot 기준선에는 모델 선택이 빠져 있다(목록이 비동기) — 보류 적용 뒤 기준선을 다시 잡지
    않으면 아무것도 안 건드려도 강조가 켜진다(스펙 §3-1 rebase 3, §5)."""
    src = _read("tabs/llm/model_select.js")
    assert 'from "../../dirty.js"' in src
    m = re.search(r"if \(pending\) \{(.*?)\} else \{", src, flags=re.S)
    assert m, "refresh()의 pending 분기를 찾을 수 없음"
    assert "dirty.rebase()" in m.group(1), "pending 적용 분기 안에 dirty.rebase()가 있어야 한다"
```

- [ ] **Step 2: 실패 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q -k rebases
```
기대: `1 failed` (`from "../../dirty.js"` 없음).

- [ ] **Step 3: 수정**

`Ui/web/js/tabs/llm/model_select.js`:

(a) 상단 주석의 이 줄

```js
//   · applyConfig가 목록보다 먼저 오면 보류했다가 목록 도착 후 적용한다(boot 순서: init → applyConfig).
```
을 다음으로 바꾼다:
```js
//   · applyConfig가 목록보다 먼저 오면 보류했다가 목록 도착 후 적용한다(boot 순서: init → applyConfig).
//     적용 뒤 dirty.rebase()로 기준선을 다시 잡는다 — main.js의 boot 기준선에는 모델 선택이
//     빠져 있어, 안 하면 아무것도 안 건드려도 설정 적용 버튼이 강조된다.
```

(b) import 두 줄 뒤에 한 줄 추가:

```js
import { api } from "../../api.js";
import { appendLog } from "../monitoring.js";
import * as dirty from "../../dirty.js";
```

(c) `refresh()`의 pending 분기

```js
  if (pending) {
    const cfg = pending;
    pending = null;
    applySelection(cfg);
  } else {
```
을 다음으로:
```js
  if (pending) {
    const cfg = pending;
    pending = null;
    applySelection(cfg);
    dirty.rebase();
  } else {
```

- [ ] **Step 4: 통과 확인**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest tests/test_web_ui_static.py -q
```
기대: `28 passed`.

- [ ] **Step 5: 커밋**

```powershell
git add Ui/web/js/tabs/llm/model_select.js tests/test_web_ui_static.py
git commit -m @'
fix(web): 모델 목록 보류 적용 뒤 dirty 기준선 재설정 — 로드 직후 오탐 강조 방지

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
'@
```

---

### Task 5: 전체 테스트·브라우저 확인

**Files:** 없음(검증만)

- [ ] **Step 1: 서버 테스트 전체 실행**

```powershell
& "$env:USERPROFILE\.conda\envs\ProjectLucia\python.exe" -m pytest -q
```
기대: 전부 통과(직전 기준 1870 + 5). 실패가 있으면 이 작업과 무관한지 먼저 확인하고, 관련이면 고친 뒤 재실행.

- [ ] **Step 2: 관리 패널을 띄워 체크리스트 확인**

관리 서버를 평소대로 실행(`openmascotai.py`)하고 브라우저 또는 pywebview 창에서 스펙 §6 수동 체크리스트를 순서대로 본다:

1. 패널을 열고 아무것도 안 건드렸을 때 버튼이 강조되지 않는다. LLM 모델 목록이 로드된 뒤(1~2초 뒤)에도 그대로다.
2. LLM 탭 컨텍스트 값을 바꾸면 즉시 강조·"설정 적용 · 변경 있음". 원래 값으로 되돌리면 해제.
3. 서버 정지 상태에서 적용: 확인창 없이 저장. System 로그에 "설정 저장됨 — 다음 서버 시작 시 반영됩니다". 강조 해제.
4. 서버 실행 상태에서 값 변경: 라벨 "설정 적용 · 변경 있음 (재시작)". 적용 클릭 → 확인창. 취소 → 강조 유지. 확인 → "설정 저장됨 — 메인 서버를 재시작합니다", 버튼 "재시작 중…" 비활성, 준비 완료 후 "설정 적용"으로 복귀.
5. 캐릭터 탭 컨셉 생성(서버 정지 상태) 완료 후 1초 안에 강조.
6. TTS 탭 참조 음성 "전체 초기화" 클릭 후 강조(지정 행이 하나라도 있을 때).
7. 참조 음성에 존재하지 않는 경로를 넣고 적용 → 400 → 로그 "설정 저장 실패", 강조 유지, 버튼 재활성.
8. 기억 탭 메모 저장·사실 기억 편집은 강조를 일으키지 않는다.

- [ ] **Step 3: 결과 기록**

확인한 항목과 어긋난 항목을 스펙 문서 끝에 `## 8. 실측 (날짜)` 절로 덧붙이고 커밋:

```powershell
git add docs/superpowers/specs/2026-09-07-apply-dirty-indicator-design.md
git commit -m @'
docs(spec): 설정 적용 미적용 표시 실측 결과

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
'@
```

체크리스트 확인은 사용자가 화면을 봐야 하므로, 에이전트가 실행하는 경우 Step 1까지 마치고 Step 2·3은 사용자에게 넘긴다.
