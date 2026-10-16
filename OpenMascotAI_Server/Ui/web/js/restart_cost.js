// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/restart_cost.js
// 서버를 다시 시작하면 끊기는 것·걸리는 시간 한 줄(패널 안 창의 본문 목록 — 스펙 2026-09-10 §7-1) — 다시 시작을 묻는 창이 모두 같은 말을 하게
// 한 곳에 둔다(6단계 Task 3·4 검토: 프로필을 불러온 뒤의 창만 걸리는 시간을 말하지 않았다). 외부 서비스로 대화하면 대화 모델을 불러오지 않아
// 몇 초, 이 컴퓨터로 대화하면 대화 모델을 다시 불러오는 데 수십 초. 처리 방식은 부르는 쪽이 넘긴다 — main.js(restartDialog·offerRestartDialog
// — 저장할 폼의 처리 방식, modeDialog — 서버가 켜져 있을 때 바꿀 처리 방식), tabs/character/profiles.js(loadRestartDialog — 상태 프레임의 저장된
// 처리 방식: 프로필은 처리 방식을 바꾸지 않는다).
// 창 글 검사(tests/manager/test_basic_view_copy.py)는 창 글 만들기 함수가 가져다 부르는 이 함수의 글도 본다. i18n.js만 import한다(main.js를
// import하지 않는다 — 탭 모듈이 main.js를 부르면 순환이 생긴다).
// EN: One shared body line for every "restart the server?" dialog — what a restart interrupts and roughly how long it takes
//     (a few seconds with an external service, tens of seconds when the chat model reloads). Callers pass the processing
//     mode ("api" or "local"). Used by main.js (including the mode-switch dialog, with the mode being switched to) and
//     tabs/character/profiles.js; imports only i18n.js (no import cycle).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 다시 시작이 끊는 것·걸리는 시간 한 줄 — mode가 "api"(외부 서비스로 대화)면 대화 모델을 불러오지 않아 몇 초, 아니면 대화 모델을 다시 불러오는
 *  데 수십 초. */
export function restartCostText(mode) {
  return mode === "api"
    ? t("진행 중인 대화·음성이 끊깁니다 — 외부 서비스로 대화하면 대화 모델을 불러오지 않아 몇 초면 끝납니다.")
    : t("진행 중인 대화·음성이 끊기고, 대화 모델을 다시 불러오는 데 수십 초가 걸립니다.");
}
