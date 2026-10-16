// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/unsaved.js
// 저장하지 않은 입력(설정이 아닌 데이터 편집 — 스펙 2026-10-13 control-panel-ui §5-2, 공통 설계 2026-10-13 user-centered-ui §6-1). 설정 칸은
// dirty.js가 보고 [설정 적용]이 저장하지만, 이 입력은 그 자리의 [저장]이 저장한다 — 기억 탭 '직접 남기는 기억'에 쓰던 글, 기억 목록에서 고치던
// 기억, 캐릭터 탭에 적던 프로필 이름. 탭 모듈이 "지금 저장하지 않은 입력이 무엇인지" 알려 주는 함수를 등록해 두고(register), 이 모듈이 그
// 이름 목록을 모은다.
//   · 쓰는 곳: main.js — 사이드바 탭 점(onChange), 다른 탭으로 갈 때 묻는 창(names(tab)).
//   · 판정은 등록한 함수(순수 읽기 — 화면의 지금 값과 마지막으로 읽거나 저장한 값을 비교)가 하고, 이 모듈은 #content의 입력 이벤트와 1초
//     폴링(dirty.js와 같은 꼴 — [저장]·다시 읽기·[취소]가 글을 바꾸는 경우를 잡는다, 창이 가려져 있으면 쉰다)으로 바뀐 탭 목록을 알린다.
//   · 페이지를 떠나기로 한 뒤에는 release()로 비운다 — 그 뒤로는 저장하지 않은 입력이 없다고 본다.
//   · 탭 모듈을 import하지 않는다(탭이 이 모듈을 import해 등록한다) — dirty.js처럼 어디서든 import할 수 있다.
// EN: Unsaved input that is not a setting (the memory note, a memory being edited, a profile name being typed) — each tab registers
//     a pure check returning the names of its unsaved input; main.js puts a dot on those tabs and asks before leaving such a tab.
//     Rechecks on trusted input/change plus a 1 s poll (paused while the page is hidden). Imports no tab module.
// ──────────────────────────────────────────────────────────────────────────────
// 폴링 주기(ms) — dirty.js와 같다([저장]·다시 읽기처럼 프로그램이 글을 바꾸는 경우를 잡는 안전망)
const POLL_MS = 1000;

const sources = [];        // [{tab, check}] — check() → 그 탭에서 저장하지 않은 입력의 이름(번역된 글) 목록
let tabList = [];          // 지금 저장하지 않은 입력이 있는 탭(정렬) — 바뀔 때만 알린다
let released = false;      // 페이지를 떠나기로 했다(release) — 그 뒤로는 아무것도 없다고 본다
let installed = false;
const listeners = new Set();

/** 탭 하나의 판정을 등록한다 — tab은 사이드바 탭 이름(data-tab), check()는 그 탭에서 저장하지 않은 입력의 이름 목록(번역된 글, 없으면 []).
 *  순수 읽기여야 한다(1초마다 부른다). 탭 모듈이 init에서 한 번 부른다. */
export function register(tab, check) {
  sources.push({ tab, check });
}

/** 지금 저장하지 않은 입력 [{tab, name}] — tab을 주면 그 탭 것만. 판정이 예외를 내면 그 판정은 없다고 본다(콘솔에만 남긴다 — 판정 실패로
 *  탭을 옮기지 못하는 일이 없게). */
export function items(tab = null) {
  if (released) return [];
  const out = [];
  for (const s of sources) {
    if (tab && s.tab !== tab) continue;
    let names = [];
    try { names = s.check() || []; } catch (err) { console.warn("unsaved: 판정 실패", err); }
    for (const name of names) if (name) out.push({ tab: s.tab, name });
  }
  return out;
}

/** 저장하지 않은 입력이 하나라도 있는가. */
export function any() {
  return items().length > 0;
}

/** 저장하지 않은 입력의 이름을 한 줄로("…, …") — 창 글에 넣는다. tab을 주면 그 탭 것만. 없으면 "". */
export function names(tab = null) {
  return items(tab).map((i) => i.name).join(", ");
}

/** 바뀐 탭 목록 구독 — 목록이 달라질 때만 fn(탭 이름 배열). main.js가 사이드바 탭 점을 건다. 해제 API는 없다. */
export function onChange(fn) {
  listeners.add(fn);
}

/** 지금 판정으로 탭 목록을 다시 세고, 달라졌으면 알린다. 입력 이벤트·폴링, 탭의 [저장]·다시 그리기 뒤에 부른다. */
export function recheck() {
  const tabs = [...new Set(items().map((i) => i.tab))].sort();
  if (tabs.join("\n") === tabList.join("\n")) return;
  tabList = tabs;
  listeners.forEach((fn) => fn(tabs.slice()));
}

/** main.js boot에서 한 번(탭 init 뒤) — #content의 trusted input/change와 1초 폴링(가려진 동안은 쉼)으로 판정을 다시 본다. 재호출은 무시. */
export function install() {
  if (installed) return;
  installed = true;
  const content = document.getElementById("content");
  if (content) {
    for (const type of ["input", "change"]) content.addEventListener(type, (e) => { if (e.isTrusted) recheck(); });
  }
  setInterval(() => { if (!document.hidden) recheck(); }, POLL_MS);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) recheck(); });
  recheck();
}

/** 페이지를 떠나기로 했다 — 그 뒤로는 저장하지 않은 입력이 없다고 본다(점도 거둔다). */
export function release() {
  released = true;
  recheck();
}
