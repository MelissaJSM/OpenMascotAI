// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/dirty.js
// 설정 적용 버튼의 "미적용 변경" 판정 (스펙 2026-09-07 apply-dirty-indicator §3-1·§4-1).
//   · 기준선 = 모든 탭 collectConfig()를 합친 객체의 정규화 문자열(키 재귀 정렬 JSON).
//   · dirty = 지금 폼에서 모은 문자열 !== 기준선.
//   · 재판정: #content의 trusted input/change 즉시 + 1초 폴링. 폴링은 버튼·비동기 작업이
//     폼을 프로그램적으로 바꾸는 경우(컨셉 자동 생성, 참조 음성 찾아보기·전체 초기화,
//     모델 새로고침 뒤 선택 소실)를 탭에 훅을 심지 않고 잡는 안전망이다.
//     창이 가려져 있으면(document.hidden) 폴링은 쉬고, 다시 보이는 순간 바로 한 번 본다(보고서 U16).
//   · 탭별 판정(보고서 U18) — main.js가 trackTabs()로 탭별 수집 함수를 넣으면 탭마다 기준선을 따로 두고,
//     기준선과 다른 탭 이름 목록을 onTabsChange 구독자(탭 버튼 점·적용 버튼 툴팁)에 알린다. 전체 판정 규칙은 그대로다.
//   · 키별 판정(보고서 F17) — 같은 수집 결과를 키마다 기준선과 비교해 바뀐 설정 키 목록(changedKeys)을 두고, 목록이 바뀌면
//     onKeysChange 구독자에 알린다. main.js가 [설정 적용] 둘째 줄의 "재시작 / 재시작 없음"을, 캐릭터 탭이 프로필 저장 전
//     미적용 안내를 이것으로 가린다. 수집은 판정마다 한 번이다(전체 문자열은 키별 문자열을 이어 만든다).
//   · 저장된 상태에 없는 키(install의 neverSaved — API 키 칸 API_KEY: 칸에 글이 있을 때만 생기고 저장되면 칸이 빈다, 스펙 2026-10-13
//     control-panel-ui §5-2)는 기준선(전체·키별·탭별)에 넣지 않는다 — 칸에 글이 있으면 늘 미적용이다.
//   · 저장이 끝난 뒤의 기준선은 보낸 폼(capture — 저장할 때 잡아 둔 것)이다: rebase(보낸 것) — 저장하는 동안 고친 칸(두 번째로 넣은 키 등)은
//     기준선에 섞이지 않아 미적용(탭 점·[설정 적용])으로 남는다(계획 7 검토 — 예전에는 저장 뒤 폼을 다시 읽어 그 편집을 저장된 것처럼 삼켰다).
//     rebase는 기준선을 잡은 뒤 다시 판정한다(recheck) — 기준선과 다른 폼은 그대로 미적용이다.
//   · 페이지를 떠나기로 했으면(새로 읽기·프로그램 종료) release()로 판정을 끈다 — 그 뒤로는 바뀐 것이 없다고 본다(떠날 때 경고를 내지
//     않는다, unsaved.js release와 같다).
//   · 탭 모듈을 import하지 않는다 — 수집 함수는 main.js가 install()로 넣는다. ws.js처럼
//     어디서든 import할 수 있어야 하기 때문(model_select가 보류 적용 뒤 rebase()를 부른다).
// EN: "Unapplied changes" detector for the Apply button — canonical JSON of every tab's collectConfig()
//     vs. a baseline taken at boot / after a successful save. Rechecks on trusted input/change events
//     plus a 1 s poll that pauses while the page is hidden. main.js injects the collector via install()
//     (plus the keys that are never part of the saved state, e.g. the typed API key) and per-tab collectors
//     via trackTabs(); after a save main.js rebases onto the snapshot it sent (capture()), so edits made
//     while the save was in flight stay dirty; release() turns the detector off when the page is being left.
//     Tabs call rebase()/recheck(). changedKeys()/onKeysChange() expose which setting keys differ from the baseline.
// ──────────────────────────────────────────────────────────────────────────────
// 폴링 주기(ms) — 프로그램적 폼 변경을 잡는 안전망이라 1초면 충분하고, 그보다 잦으면 매초 수집 비용만 는다.
const POLL_MS = 1000;

let collectAll = null;      // () => object — main.js가 주입
let neverSaved = new Set(); // 저장된 상태에 없는 키(API 키 칸 — install이 받는다). 기준선에 넣지 않는다
let baseline = "";          // 마지막 저장(또는 로드) 시점의 정규화 문자열
let dirty = false;
let released = false;       // 페이지를 떠나기로 했다(release) — 그 뒤로는 바뀐 것이 없다고 본다
let warned = false;         // 수집 실패는 한 번만 콘솔에 남긴다 — 매초 폴링이라 도배 방지
const listeners = new Set();

let collectTabs = null;     // () => {탭 이름: object} — main.js가 trackTabs()로 주입(없으면 탭별 판정을 하지 않는다)
let tabBaseline = {};       // 탭 이름 → 마지막 저장(또는 로드) 시점의 정규화 문자열
let dirtyTabList = [];      // 지금 기준선과 다른 탭 이름(정렬) — 바뀔 때만 구독자에게 알린다
const tabListeners = new Set();

let keyBaseline = {};       // 설정 키 → 마지막 저장(또는 로드) 시점의 정규화 문자열(보고서 F17)
let dirtyKeyList = [];      // 지금 기준선과 다른 설정 키(정렬) — 바뀔 때만 구독자에게 알린다
const keyListeners = new Set();

// 키 순서에 의존하지 않는 직렬화 — 탭마다 반환 키 순서가 다를 수 있고, 배열은 순서가
// 의미(GPU 슬롯)라 그대로 둔다. undefined는 JSON.stringify가 빼먹으므로 null로 맞춘다.
/** 값 v를 키 정렬 JSON 문자열로 — 기준선·현재 폼 비교에 쓰는 정규화 직렬화(재귀). */
function canonical(v) {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    return "{" + Object.keys(v).sort()
      .map((k) => JSON.stringify(k) + ":" + canonical(v[k])).join(",") + "}";
  }
  return JSON.stringify(v === undefined ? null : v);
}

/** 수집 실패를 콘솔에 한 번만 남긴다(매초 폴링이라 도배 방지). */
function warnOnce(err) {
  if (!warned) { warned = true; console.warn("dirty: 설정 수집 실패 — 판정 보류", err); }
}

/** 기준선에 넣을 꼴 — 저장된 상태에 없는 키(neverSaved)를 뺀 얕은 사본. */
function savedPart(obj) {
  const out = { ...obj };
  for (const k of neverSaved) delete out[k];
  return out;
}

/** 설정 객체 하나 → {full: 전체 정규화 문자열, keys: {설정 키: 정규화 문자열}}. full은 canonical(전체)와 같은 글을 키별 결과로 이어 만든다
 *  (직렬화 한 번). */
function measureOf(obj) {
  const keys = {};
  for (const k of Object.keys(obj)) keys[k] = canonical(obj[k]);
  const full = "{" + Object.keys(keys).sort().map((k) => JSON.stringify(k) + ":" + keys[k]).join(",") + "}";
  return { full, keys };
}

/** 지금 폼을 한 번 모은 설정 객체 — 수집이 예외를 내면 null(경고는 1회). 부르는 쪽이 판정을 보류한다(clean 취급). */
function collectNow() {
  try { return collectAll ? collectAll() : {}; }
  catch (err) {                 // 탭 DOM이 아직 없는 등 수집 불가 — 판정 보류(clean 취급)
    warnOnce(err);
    return null;
  }
}

/** 지금 폼의 {full, keys} — 수집이 예외를 내면 null. */
function measure() {
  const obj = collectNow();
  return obj ? measureOf(obj) : null;
}

/** 키별 기준선과 값이 다른 설정 키(정렬) — 한쪽에만 있는 키도 바뀐 것으로 본다. */
function diffKeys(keys) {
  const all = new Set([...Object.keys(keys), ...Object.keys(keyBaseline)]);
  return [...all].filter((k) => keys[k] !== keyBaseline[k]).sort();
}

/** 바뀐 키 목록을 갱신하고, 목록이 실제로 달라졌을 때만 onKeysChange 리스너에 알린다. */
function setDirtyKeys(names) {
  if (names.join("\n") === dirtyKeyList.join("\n")) return;
  dirtyKeyList = names;
  keyListeners.forEach((fn) => fn(names.slice()));
}

/** 탭별 설정 객체 {탭: 그 탭 collectConfig()} — 탭별 판정을 켜지 않았으면 {}, 수집이 예외를 내면 null(경고는 1회). */
function collectTabsNow() {
  if (!collectTabs) return {};
  try { return collectTabs(); }
  catch (err) {
    warnOnce(err);
    return null;
  }
}

/** 탭별 설정 객체 → {탭: 정규화 문자열}. forBaseline이면 저장된 상태에 없는 키(neverSaved)를 뺀다. */
function tabStrings(tabs, forBaseline = false) {
  const out = {};
  for (const [name, obj] of Object.entries(tabs)) out[name] = canonical(forBaseline ? savedPart(obj) : obj);
  return out;
}

/** 탭별 정규화 문자열 {탭: 문자열}(지금 폼). 수집이 예외를 내면 탭 기준선을 돌려줘 모든 탭을 clean으로 본다. */
function tabSnapshot() {
  const tabs = collectTabsNow();
  return tabs ? tabStrings(tabs) : tabBaseline;
}

/** dirty 상태를 바꾸고, 실제로 바뀐 경우에만 onChange 리스너에 알린다. */
function setDirty(next) {
  if (next === dirty) return;
  dirty = next;
  listeners.forEach((fn) => fn(dirty));
}

/** 바뀐 탭 목록을 갱신하고, 목록이 실제로 달라졌을 때만 onTabsChange 리스너에 알린다. */
function setDirtyTabs(names) {
  if (names.join("\n") === dirtyTabList.join("\n")) return;
  dirtyTabList = names;
  tabListeners.forEach((fn) => fn(names.slice()));
}

/** 탭별로 기준선과 비교해 바뀐 탭 목록을 갱신한다(탭별 판정을 켜지 않았으면 빈 목록 그대로). */
function recheckTabs() {
  const now = tabSnapshot();
  setDirtyTabs(Object.keys(now).filter((name) => now[name] !== tabBaseline[name]).sort());
}

/** 1초 폴링 한 번 — 창이 가려져 있으면 건너뛴다(다시 보이면 visibilitychange가 곧바로 본다). */
function pollTick() {
  if (!document.hidden) recheck();
}

// main.js가 boot에서 한 번 호출 — 수집 함수 주입, 이벤트·폴링 시작.
/**
 * 판정기를 켠다. collect: 모든 탭의 폼을 한 객체로 모으는 함수(main.js collectAll). keys: 저장된 상태에 없는 설정 키(API 키 칸 "API_KEY" —
 * 칸에 글이 있을 때만 생기고 저장되면 칸이 빈다) — 기준선에 넣지 않아 칸에 글이 있는 동안은 늘 미적용이다.
 * #content에 trusted input/change 리스너를 달고 POLL_MS 폴링(가려진 동안은 쉼)을 시작한다. 재호출은 무시(멱등).
 */
export function install(collect, keys = []) {
  if (collectAll) return;     // 두 번 부르면 리스너·인터벌이 중복된다
  collectAll = collect;
  neverSaved = new Set(keys);
  const content = document.getElementById("content");
  if (!content) return;
  for (const type of ["input", "change"]) {
    content.addEventListener(type, (e) => { if (e.isTrusted) recheck(); });
  }
  setInterval(pollTick, POLL_MS);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) recheck(); });
}

/** 탭별 판정을 켠다(보고서 U18). collect: {탭 이름: 그 탭 collectConfig()}를 돌려주는 함수(main.js collectByTab). */
export function trackTabs(collect) {
  collectTabs = collect;
  const tabs = collectTabsNow();
  tabBaseline = tabs ? tabStrings(tabs, true) : {};
  setDirtyTabs([]);
}

/**
 * 저장할 폼을 한 번 모은다 — {config: 모든 탭을 합친 설정(PUT 본문), tabs: {탭: 그 탭의 설정}}. 수집이 예외를 내면 그대로 올린다(main.js가
 * 저장을 그만두고 알린다). 저장이 끝나면 main.js가 rebase(이 값)로 그때의 폼을 기준선으로 삼는다 — 저장하는 동안 고친 칸은 미적용으로 남는다.
 */
export function capture() {
  return { config: collectAll ? collectAll() : {}, tabs: collectTabs ? collectTabs() : {} };
}

// 기준선 다시 잡기 — boot 직후·저장 성공 직후(보낸 폼)·보류 적용 직후.
/**
 * 새 기준선을 잡고 다시 판정한다. sent(capture()가 돌려준 값)를 주면 그 폼을, 없으면 지금 폼을 기준선으로 삼는다 — 저장된 상태에 없는 키
 * (neverSaved)는 빼고. 그다음 recheck() — 기준선과 다른 폼(저장하는 동안 고친 칸, 키 칸에 남은 글)은 그대로 미적용이다.
 * main.js(boot·저장 성공)·llm/model_select·llm/api_view(목록이 늦게 와 표기만 바뀐 때)가 부른다. 수집이 실패하면 그 기준선은 그대로 둔다.
 */
export function rebase(sent = null) {
  const config = sent ? sent.config : collectNow();
  if (config) {
    const m = measureOf(savedPart(config));
    baseline = m.full;
    keyBaseline = m.keys;
  }
  const tabs = sent ? sent.tabs : collectTabsNow();
  if (tabs) tabBaseline = tabStrings(tabs, true);
  recheck();
}

/** 페이지를 떠나기로 했다(새로 읽기 — reload.js reloadPage, [프로그램 종료]) — 판정을 끄고 바뀐 것이 없다고 본다(떠날 때 경고를 내지 않고,
 *  관리 서버에 알린 값도 지운다 — main.js reportDirty). 그 뒤의 판정(폴링·입력)은 아무것도 하지 않는다. */
export function release() {
  released = true;
  setDirty(false);
  setDirtyKeys([]);
  setDirtyTabs([]);
}

/** 지금 폼과 기준선을 비교해 dirty·바뀐 키·바뀐 탭 목록을 갱신한다. 입력 이벤트·폴링·프로그램적 폼 변경 직후에 부른다. */
export function recheck() {
  if (released) return;         // 떠나기로 했다 — 바뀐 것이 없다고 본 채로 둔다
  const m = measure();
  if (m) {
    setDirty(m.full !== baseline);
    setDirtyKeys(diffKeys(m.keys));
  } else {                      // 수집 불가 — 판정 보류(clean 취급)
    setDirty(false);
    setDirtyKeys([]);
  }
  recheckTabs();
}

/** 마지막 판정 결과 — 미적용 변경이 있으면 true. 재수집하지 않는다. */
export function isDirty() { return dirty; }

/** 마지막 판정에서 기준선과 다른 설정 키 목록(정렬 사본, 보고서 F17). 재수집하지 않는다. */
export function changedKeys() { return dirtyKeyList.slice(); }

// dirty 값이 바뀔 때만 fn(dirty).
/** dirty 전환 구독 — main.js가 설정 적용 버튼 강조 갱신(updateApplyButton)·관리 서버 보고를 건다. 해제 API는 없다. */
export function onChange(fn) { listeners.add(fn); }

/** 바뀐 탭 목록 구독 — 목록이 달라질 때만 fn(이름 배열). main.js가 탭 버튼 점·적용 버튼 툴팁을 건다. */
export function onTabsChange(fn) { tabListeners.add(fn); }

/** 바뀐 설정 키 목록 구독 — 목록이 달라질 때만 fn(키 배열). main.js가 [설정 적용] 둘째 줄(재시작 / 재시작 없음)을 건다. */
export function onKeysChange(fn) { keyListeners.add(fn); }
