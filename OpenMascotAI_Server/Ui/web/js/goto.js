// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/goto.js
// 다른 탭으로 바로 가기(스펙 2026-10-13 control-panel-ui §3-2·§3-3, 공통 설계 2026-10-13 user-centered-ui §4-4) — 탭 모듈은 main.js를
// import하지 않으므로 window 이벤트 oma:go-tab {tab, key, advanced, handled}을 쏘고 main.js가 연다(showTab). 고급 전용 탭(사이드바
// 버튼이 data-level="advanced" — 지금은 '기록·진단')이나 고급 설정 칸(levels.js — 진단 action.key)을 가리키면 advanced = true라
// main.js가 '고급 설정 보기'를 먼저 켠다(꺼져 있을 때만 — 바로 저장된다). 그래서 버튼 이름도 그렇게 말한다(goLabel).
// 칸(key)까지 옮기는 것은 탭에 고급 칸 표시(data-level)가 생기는 탭별 기본 화면 단계에서 한다 — 지금은 그 탭까지.
// 부르는 곳: tabs/monitoring.js(DB 카드·상태 카드 대화 모델 이유 줄의 [대화 모델로 가기]), tabs/monitoring/setup_card.js
// ('처음 설정'), tabs/monitoring/problem_card.js('문제' 카드), tabs/monitoring/status_card.js(그 이유 줄 버튼 이름 — goLabel),
// tabs/monitoring/resources.js(요금 줄의 단가 안내 — needsAdvanced). 탭 모듈을 import하지 않는다.
// EN: Jump to another tab from a tab module — dispatches oma:go-tab for main.js, which turns "Show advanced" on first when the
//     target tab or setting is advanced; also names the jump button ("Go to …", plus a note when it turns "Show advanced" on).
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

/** 사이드바 탭 id 모양인가(서버가 준 action.target을 선택자에 넣기 전에 본다). */
function validTab(tab) {
  return typeof tab === "string" && /^[a-z0-9_]+$/.test(tab);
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

/** tab으로 옮겨 달라고 main.js에 요청한다(oma:go-tab). 열었으면 true — main.js가 detail.handled를 채운다. */
export function goTab(tab, key = "") {
  if (!validTab(tab)) return false;
  const detail = { tab, key, advanced: needsAdvanced(tab, key), handled: false };
  window.dispatchEvent(new CustomEvent("oma:go-tab", { detail }));
  return detail.handled;
}
