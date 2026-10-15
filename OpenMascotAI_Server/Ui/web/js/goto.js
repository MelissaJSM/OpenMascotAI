// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/goto.js
// 다른 탭으로 바로 가기(스펙 2026-10-13 control-panel-ui §3-2·§3-3, 공통 설계 2026-10-13 user-centered-ui §4-4) — 탭 모듈은 main.js를
// import하지 않으므로 window 이벤트 oma:go-tab {tab, key, advanced, handled}을 쏘고 main.js가 연다(showTab). 고급 전용 탭(사이드바
// 버튼이 data-level="advanced" — 지금은 '기록·진단')이나 고급 설정 칸(levels.js — 진단 action.key)을 가리키면 advanced = true라
// main.js가 '고급 설정 보기'를 먼저 켠다(꺼져 있을 때만 — 바로 저장된다). 그래서 버튼 이름도 그렇게 말한다(goLabel).
// 탭이 열리면 key가 있을 때 그 칸까지 옮긴다(revealSetting — levels.js settingAttrs가 단 data-setting 표시로 칸을 찾아 화면 가운데로,
// 잠깐 강조, 칸의 입력 요소에 초점). key가 없거나 칸을 못 찾으면 그 탭의 첫 제목에 초점을 준다(tabindex="-1" — 키보드·화면 낭독기
// 사용자가 body에 떨어지지 않게, 홈 단계 품질 검토).
// 부르는 곳: tabs/monitoring.js(DB 카드·상태 카드 대화 모델 이유 줄의 [대화 모델로 가기]), tabs/monitoring/setup_card.js
// ('처음 설정'), tabs/monitoring/problem_card.js('문제' 카드), tabs/monitoring/status_card.js(그 이유 줄 버튼 이름 — goLabel),
// tabs/monitoring/resources.js(요금 줄의 단가 안내 — needsAdvanced). 탭 모듈을 import하지 않는다.
// EN: Jump to another tab from a tab module — dispatches oma:go-tab for main.js, which turns "Show advanced" on first when the
//     target tab or setting is advanced; then scrolls to the setting's field (data-setting marker), flashes it and focuses its
//     first control, or focuses the tab's first heading. Also names the jump button ("Go to …", plus a note when it turns
//     "Show advanced" on).
// ──────────────────────────────────────────────────────────────────────────────
import { levelOf } from "./levels.js";
import { isAdvanced } from "./view.js";
import { t } from "./i18n.js";

// 사이드바 탭 id → 바로 가기 버튼 이름(원문 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()).
// 진단 바로 가기 대상 탭(Core/runtime/failure_diagnosis.ACTION_TABS)과 같은 목록이다 — 웹 계약 테스트가 대조한다.
const GO_LABELS = {
  monitoring: "홈으로 가기", // loc-key
  character: "캐릭터로 가기", // loc-key
  memory: "기억으로 가기", // loc-key
  llm: "대화 모델로 가기", // loc-key
  ttsfilter: "목소리·듣기로 가기", // loc-key
  library: "다운로드로 가기", // loc-key
  devices: "기기 연결로 가기", // loc-key
  sql: "데이터로 가기", // loc-key
  update: "업데이트로 가기", // loc-key
  about: "정보로 가기", // loc-key
  logs: "기록·진단으로 가기", // loc-key
};

// 칸에서 초점을 받을 요소 — 꺼진 것(부모 fieldset이 꺼져도 :disabled)은 건너뛴다
const FOCUSABLE = 'input:not(:disabled):not([type="hidden"]), select:not(:disabled), textarea:not(:disabled), button:not(:disabled)';
const FLASH_MS = 2400;                 // 옮겨 온 칸의 강조(.setting-flash)를 두는 시간
const flashTimers = new WeakMap();     // 칸 → 강조를 거둘 타이머(같은 칸으로 다시 오면 새로 잰다)

/** 사이드바 탭 id 모양인가(서버가 준 action.target을 선택자에 넣기 전에 본다). */
function validTab(tab) {
  return typeof tab === "string" && /^[a-z0-9_]+$/.test(tab);
}

/** 설정 키 모양인가(서버가 준 action.key를 선택자에 넣기 전에 본다). */
function validKey(key) {
  return typeof key === "string" && /^[A-Z][A-Z0-9_]*$/.test(key);
}

/** 요소에 화면을 굴리지 않고 초점을 준다 — 원래 초점을 받지 못하는 요소면 tabindex="-1"을 단다. */
function focusQuietly(el) {
  if (!el.matches(FOCUSABLE) && !el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
  el.focus({ preventScroll: true });
}

/** 옮겨 온 칸을 잠깐 강조한다(.setting-flash — style.css). */
function flash(el) {
  clearTimeout(flashTimers.get(el));
  el.classList.add("setting-flash");
  flashTimers.set(el, setTimeout(() => el.classList.remove("setting-flash"), FLASH_MS));
}

/**
 * tab 구역 안에서 설정 키 key의 칸(levels.js settingAttrs 표시 data-setting)으로 옮긴다 — 접힌 <details>는 열고, 화면 가운데로 굴려
 * 잠깐 강조한 뒤 칸의 첫 입력 요소(없으면 칸 자체)에 초점을 준다. 같은 키의 칸이 여럿이면(이 컴퓨터·외부 서비스 화면) 지금 보이는 첫
 * 칸. 옮겼으면 true. '고급 설정 보기'는 main.js(oma:go-tab)가 먼저 켠다 — 꺼진 채 부르면 고급 칸은 보이지 않아 false.
 */
export function revealSetting(tab, key) {
  if (!validTab(tab) || !validKey(key)) return false;
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return false;
  for (const el of section.querySelectorAll(`[data-setting~="${key}"]`)) {
    for (let d = el.closest("details"); d; d = d.parentElement && d.parentElement.closest("details")) d.open = true;
    if (!el.getClientRects().length) continue;      // 지금 화면이 아닌 쪽(숨은 화면·꺼진 고급) — 다음 후보
    el.scrollIntoView({ block: "center" });
    flash(el);
    focusQuietly(el.matches(FOCUSABLE) ? el : (el.querySelector(FOCUSABLE) || el));
    return true;
  }
  return false;
}

/** 탭으로 옮긴 뒤의 초점 — 그 탭의 보이는 첫 제목(없으면 탭 구역)에 tabindex="-1"로 주고 탭 맨 위를 보인다. */
function focusTab(tab) {
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return;
  const heading = Array.from(section.querySelectorAll("h2, h3")).find((h) => h.getClientRects().length > 0);
  focusQuietly(heading || section);
  section.scrollIntoView({ block: "start" });
}

/** tab(사이드바 data-tab)·key(설정 키, 없으면 "")로 가려면 '고급 설정 보기'가 켜져 있어야 하는가 — 고급 칸이거나 고급 전용 탭. */
export function needsAdvanced(tab, key = "") {
  if (key && levelOf(key) === "advanced") return true;
  if (!validTab(tab)) return false;
  const btn = document.querySelector(`.nav-btn[data-tab="${tab}"]`);
  return Boolean(btn && btn.dataset.level === "advanced");
}

/** 바로 가기 버튼 이름 — "대화 모델로 가기", 고급을 켜야 하는데 꺼져 있으면 "'고급 설정 보기'를 켜고 대화 모델로 가기". */
export function goLabel(tab, key = "") {
  const base = Object.prototype.hasOwnProperty.call(GO_LABELS, tab) ? t(GO_LABELS[tab]) : t("바로 가기");
  return needsAdvanced(tab, key) && !isAdvanced() ? t("'고급 설정 보기'를 켜고 {0}", base) : base;
}

/** tab으로 옮겨 달라고 main.js에 요청한다(oma:go-tab — 고급이 필요하면 '고급 설정 보기'도 켠다). 열렸으면 key의 칸까지 옮기고, 키가
 *  없거나 칸을 못 찾으면 그 탭의 첫 제목에 초점을 준다. 열었으면 true — main.js가 detail.handled를 채운다(이벤트는 동기로 돈다). */
export function goTab(tab, key = "") {
  if (!validTab(tab)) return false;
  const detail = { tab, key, advanced: needsAdvanced(tab, key), handled: false };
  window.dispatchEvent(new CustomEvent("oma:go-tab", { detail }));
  if (detail.handled && !(key && revealSetting(tab, key))) focusTab(tab);
  return detail.handled;
}
