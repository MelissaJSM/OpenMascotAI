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

/** 요소에 화면을 굴리지 않고 초점을 준다 — 원래 초점을 받지 못하는 요소면 tabindex="-1"을 단다. 초점이 실제로 갔으면 true — 꺼진
 *  fieldset은 tabindex를 달아도 초점을 받지 않을 수 있다(HTML 표준은 받지 않는다고 본다, 크로뮴은 받는다 — 5a Task 3 품질 검토). */
function focusQuietly(el) {
  if (!el.matches(FOCUSABLE) && !el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
  el.focus({ preventScroll: true });
  return document.activeElement === el;
}

/** 옮겨 온 칸을 잠깐 강조한다(.setting-flash — style.css). */
function flash(el) {
  clearTimeout(flashTimers.get(el));
  el.classList.add("setting-flash");
  flashTimers.set(el, setTimeout(() => el.classList.remove("setting-flash"), FLASH_MS));
}

/** 입력 요소가 꺼져 칸 묶음(div) 자체가 초점을 받을 때 바로 아래 이름표(label)로 이름을 붙인다 — role=group·aria-labelledby(홈
 *  '처음 설정' 카드 틀과 같은 꼴), 화면 낭독기가 "다중 GPU 분할 방식, 그룹"으로 읽는다. fieldset은 legend가 이름이라 건너뛴다.
 *  이름은 바로 가기로 온 그 한 번만 — 초점이 떠나면(blur, 한 번) 단 role·aria-labelledby를 거둔다(tabindex는 둔다). 입력 요소가 다시
 *  켜진 뒤에도 묶음에 이름이 남으면 그 안의 칸으로 들어갈 때 이름을 두 번 읽는다(5a Task 3 재검토). 이름을 달았으면 거두는 함수
 *  (초점이 가지 않았을 때 부르는 쪽이 바로 부른다 — 떠나는 blur가 오지 않는다), 아니면 null. */
function nameFromLabel(el) {
  const label = el.querySelector(":scope > label[for]");
  if (!label || el.matches("fieldset") || el.hasAttribute("aria-labelledby")) return null;
  const id = label.id || `${label.htmlFor}-label`;
  if (!label.id && document.getElementById(id)) return null;   // 같은 id가 이미 있다 — 이름을 엉뚱한 곳에 묶지 않는다
  label.id = id;
  const addedRole = !el.hasAttribute("role");
  if (addedRole) el.setAttribute("role", "group");
  el.setAttribute("aria-labelledby", id);
  /** 단 이름을 거둔다 — 원래 있던 role은 두고, tabindex(focusQuietly가 단 것)도 둔다. */
  const unname = () => {
    el.removeEventListener("blur", unname);
    if (addedRole) el.removeAttribute("role");
    el.removeAttribute("aria-labelledby");
  };
  el.addEventListener("blur", unname, { once: true });
  return unname;
}

/**
 * tab 구역 안에서 설정 키 key의 칸(levels.js settingAttrs 표시 data-setting)으로 옮긴다 — 같은 키의 칸이 여럿이면(이 컴퓨터·외부
 * 서비스 화면) 지금 보이는 첫 칸. 그 칸을 감싼 접힌 <details>만 열고(숨은 화면의 접기는 열지 않는다), 화면 가운데로 굴려 잠깐 강조한
 * 뒤 칸의 첫 입력 요소(없으면 칸 자체)에 초점을 준다. 칸 묶음이 보이는 높이보다 크면(그래픽카드가 여러 장) 묶음 대신 초점 받는 요소를
 * 화면 안으로 굴린다. 초점이 가지 않으면(꺼진 fieldset 등) 그 칸이 든 카드의 제목에 준다. 옮겼으면 true. '고급 설정 보기'는
 * main.js(oma:go-tab)가 먼저 켠다 — 꺼진 채 부르면 고급 칸은 보이지 않아 false.
 */
export function revealSetting(tab, key) {
  if (!validTab(tab) || !validKey(key)) return false;
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return false;
  for (const el of section.querySelectorAll(`[data-setting~="${key}"]`)) {
    const folds = [];                                  // el을 감싼 접기 — 안쪽부터(el 자신이 접기면 그것부터)
    for (let d = el.closest("details"); d; d = d.parentElement && d.parentElement.closest("details")) folds.push(d);
    // 지금 화면이 아닌 쪽(숨은 화면·꺼진 고급)은 접기를 열지 않고 다음 후보로 — 접기 안이면 가장 바깥 접기가 보이는지로 본다
    if (!(folds.length ? folds[folds.length - 1] : el).getClientRects().length) continue;
    const opened = folds.filter((d) => !d.open);
    for (const d of opened) d.open = true;
    if (!el.getClientRects().length) {                 // 접기를 열어도 숨어 있다 — 연 접기를 되돌리고 다음 후보
      for (const d of opened) d.open = false;
      continue;
    }
    const target = el.matches(FOCUSABLE) ? el : (el.querySelector(FOCUSABLE) || el);
    // 초점은 화면을 굴리지 않고 주므로 초점 받을 요소가 화면 안에 있어야 한다 — 칸 묶음이 보이는 높이보다 크면 묶음 가운데 대신
    // 그 요소를(그 요소가 묶음 자체면 맨 위를) 맞춘다
    const room = Math.min(section.clientHeight, window.innerHeight);   // 보이는 높이(탭 구역이 스크롤 상자)
    if (el.getBoundingClientRect().height <= room) el.scrollIntoView({ block: "center" });
    else target.scrollIntoView({ block: target === el ? "start" : "center" });
    flash(el);
    const unname = target === el ? nameFromLabel(el) : null;
    if (focusQuietly(target)) return true;
    if (unname) unname();                              // 초점이 가지 않았다 — 단 이름을 바로 거둔다
    // 초점이 가지 않았다(꺼진 fieldset — 브라우저마다 다르다) — 화면은 칸에 둔 채 그 칸이 든 카드의 제목에 준다
    const card = el.closest(".card");
    const heading = card && Array.from(card.querySelectorAll("h2, h3")).find((h) => h.getClientRects().length > 0);
    return Boolean(heading) && focusQuietly(heading);
  }
  return false;
}

/** 탭으로 옮긴 뒤의 초점 — 그 탭의 보이는 첫 제목(없으면 탭 구역)에 tabindex="-1"로 주고 탭 맨 위를 보인다. 탭 구역 자체가 스크롤
 *  상자라(.tab.active overflow-y: auto — scrollIntoView는 바깥 상자만 굴린다) 구역을 맨 위로 올린다 — 앞서 굴려 둔 탭으로(같은 탭으로
 *  다시) 와도 제목이 화면 밖에 남지 않게(5a Task 3 품질 검토). */
function focusTab(tab) {
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return;
  const heading = Array.from(section.querySelectorAll("h2, h3")).find((h) => h.getClientRects().length > 0);
  section.scrollTop = 0;
  section.scrollIntoView({ block: "start" });
  focusQuietly(heading || section);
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
