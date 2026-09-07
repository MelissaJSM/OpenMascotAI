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
let warned = false;         // 수집 실패는 한 번만 콘솔에 남긴다 — 매초 폴링이라 도배 방지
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
  catch (err) {                 // 탭 DOM이 아직 없는 등 수집 불가 — 판정 보류(clean 취급)
    if (!warned) { warned = true; console.warn("dirty: 설정 수집 실패 — 판정 보류", err); }
    return baseline;
  }
}

function setDirty(next) {
  if (next === dirty) return;
  dirty = next;
  listeners.forEach((fn) => fn(dirty));
}

// main.js가 boot에서 한 번 호출 — 수집 함수 주입, 이벤트·폴링 시작.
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
