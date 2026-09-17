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
// EN: "Unapplied changes" detector for the Apply button — canonical JSON of every tab's collectConfig()
//     vs. a baseline taken at boot / after a successful save. Rechecks on trusted input/change events
//     plus a 1 s poll. main.js injects the collector via install(); tabs call rebase()/recheck().
// ──────────────────────────────────────────────────────────────────────────────
// 폴링 주기(ms) — 프로그램적 폼 변경을 잡는 안전망이라 1초면 충분하고, 그보다 잦으면 매초 수집 비용만 는다.
const POLL_MS = 1000;

let collectAll = null;      // () => object — main.js가 주입
let baseline = "";          // 마지막 저장(또는 로드) 시점의 정규화 문자열
let dirty = false;
let warned = false;         // 수집 실패는 한 번만 콘솔에 남긴다 — 매초 폴링이라 도배 방지
const listeners = new Set();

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

/** 지금 폼을 수집해 정규화 문자열로. 수집이 예외를 내면 기준선을 돌려줘 clean으로 판정되게 한다(경고는 1회). */
function snapshot() {
  try { return canonical(collectAll ? collectAll() : {}); }
  catch (err) {                 // 탭 DOM이 아직 없는 등 수집 불가 — 판정 보류(clean 취급)
    if (!warned) { warned = true; console.warn("dirty: 설정 수집 실패 — 판정 보류", err); }
    return baseline;
  }
}

/** dirty 상태를 바꾸고, 실제로 바뀐 경우에만 onChange 리스너에 알린다. */
function setDirty(next) {
  if (next === dirty) return;
  dirty = next;
  listeners.forEach((fn) => fn(dirty));
}

// main.js가 boot에서 한 번 호출 — 수집 함수 주입, 이벤트·폴링 시작.
/**
 * 판정기를 켠다. collect: 모든 탭의 폼을 한 객체로 모으는 함수(main.js collectAll).
 * #content에 trusted input/change 리스너를 달고 POLL_MS 폴링을 시작한다. 재호출은 무시(멱등).
 */
export function install(collect) {
  if (collectAll) return;     // 두 번 부르면 리스너·인터벌이 중복된다
  collectAll = collect;
  const content = document.getElementById("content");
  if (!content) return;
  for (const type of ["input", "change"]) {
    content.addEventListener(type, (e) => { if (e.isTrusted) recheck(); });
  }
  setInterval(recheck, POLL_MS);
}

// 지금 폼 상태를 기준선으로 — boot 직후·저장 성공 직후·보류 적용 직후.
/** 현재 폼을 새 기준선으로 삼고 dirty를 끈다. main.js(boot·저장 성공·언어 전환·종료)와 llm/model_select가 부른다. */
export function rebase() {
  baseline = snapshot();
  setDirty(false);
}

/** 지금 폼과 기준선을 비교해 dirty를 갱신한다. 입력 이벤트·폴링·프로그램적 폼 변경 직후에 부른다. */
export function recheck() {
  setDirty(snapshot() !== baseline);
}

/** 마지막 판정 결과 — 미적용 변경이 있으면 true. 재수집하지 않는다. */
export function isDirty() { return dirty; }

// dirty 값이 바뀔 때만 fn(dirty).
/** dirty 전환 구독 — main.js가 설정 적용 버튼 강조 갱신(updateApplyButton)을 건다. 해제 API는 없다. */
export function onChange(fn) { listeners.add(fn); }
