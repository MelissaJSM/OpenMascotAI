// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/provider_mode.js
// 대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' 카드(스펙 2026-10-13 control-panel-ui §2·§4-1) — 모니터링 상태 카드에서 옮겨 온
// [이 컴퓨터 (그래픽카드)]/[외부 서비스 (API)] 토글과 한 줄 설명(대화가 밖으로 나가는지·요금), 저사양·원래대로 묶음(폼 모드가 외부
// 서비스일 때만 보인다, 스펙 4차 §2·§2-4). 고르기만 하면 폼(대화 모델 탭 화면)만 바뀌고(미적용 표시 — 버튼의 "(미적용)"·탭 점), 저장은
// [설정 적용]이 한다 — 그때 바뀌는 결과(대화가 밖으로 나가는지·요금·다시 시작)를 창으로 알린다(main.js modeDialog, 같은 스펙 §5-2).
//   · 두 버튼은 window 이벤트 oma:set-provider-mode를 쏜다 — 화면 전환은 main.js가(llm.setProviderMode), 저장·창은 [설정 적용]이 맡는다.
//   · 강조 = 폼 모드(llm.js setProviderMode가 쏘는 oma:provider-mode-view), 저장 모드(ws "status".provider_mode)와 다르면 "(미적용)".
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다). 바꾸기 전에
//     패널 안 창(dialog.js)으로 무엇이 바뀌는지·되돌리는 길을 묻는다(창 글은 lowVramDialog·restoreDialog).
//     저사양이 바꾼 항목의 직전 값은 브라우저(localStorage oma.lowVramPrev, 막히면 세션 메모리)에 기억했다가 원래대로가 되돌린다.
// 부르는 곳: tabs/llm.js(cardHtml을 탭 맨 위에 넣고 init(state)을 부른다 — applyConfig보다 먼저라 첫 폼 모드 알림을 받는다).
// EN: Top card of the chat-model tab — the this-computer / external-service switch with a one-line explanation (dispatches
//     oma:set-provider-mode for main.js; picking only changes the form, Apply saves it after a dialog about what changes) and the
//     low-VRAM / restore presets.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../../ws.js";
import { confirmDialog } from "../../dialog.js";
import { notify } from "../../notice.js";
import { appendLog } from "../logs.js";
import { t } from "../../i18n.js";

let savedMode = "local";     // 저장된 LLM 프로바이더 모드(status.provider_mode)
let formMode = "local";      // 대화 모델 탭 화면이 보여주는 모드(llm.js setProviderMode → oma:provider-mode-view)
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다

/** 결과 한 줄 — System 로그창에 남기고 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). 기본 보기에는 로그창이
 *  없어(2단계) 정보 줄로만 남기면 버튼이 죽은 것처럼 보인다 — 저사양·원래대로 결과는 성공·경고로 남긴다(홈 단계). */
function report(message, css) {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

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
        <div class="seg" id="llm-mode" role="group" aria-label="${t("어디서 대화를 처리할까요?")}">
          <button id="llm-mode-local" class="active">${t("이 컴퓨터 (그래픽카드)")}</button>
          <button id="llm-mode-api">${t("외부 서비스 (API)")}</button>
        </div>
        <span id="llm-vram-presets" hidden>
          <button id="llm-low-vram" title="${t("목소리와 감정 분석을 CPU로 바꾸고(목소리가 꺼져 있으면 그대로) 음성 인식을 꺼서 그래픽카드 메모리를 비웁니다. [설정 적용]을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="llm-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기). [설정 적용]을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
      <div class="card-note">${t("이 컴퓨터: 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다). 외부 서비스: 그래픽카드 메모리가 부족할 때 OpenAI·Anthropic·Google 같은 서비스를 빌려 씁니다(쓴 만큼 요금).")}</div>
    </div>`;
}

/** 버튼·저사양/원래대로·폼 모드 알림·ws status를 배선하고 첫 화면을 그린다. llm.js init이 탭을 그린 직후 부른다(state = /api/state). */
export function init(state) {
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(화면 전환은 그쪽, 저장과 그 창은 [설정 적용] — 스펙 §5-2).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 판정은 main.js가 한다(폼이 이미 그 모드면 할 일이 없고, 저장된 모드로 되돌리면 미적용 표시가 꺼진다).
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
  document.getElementById("llm-low-vram").addEventListener("click", async () => {
    const probe = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: true, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      report(t("이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)"), "log-warning");
      return;
    }
    if (!(await confirmDialog(lowVramDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    report(t("저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 확인창 → 실제 디스패치 순서이고, 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("llm-vram-restore").addEventListener("click", async () => {
    const saved = readLowVramPrev();
    const values = Object.assign({}, saved || VRAM_RESTORE_DEFAULTS);
    const probe = new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: true, values, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      report(t("이미 원래 설정입니다"), "log-warning");
      return;
    }
    if (!(await confirmDialog(restoreDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    report(t("원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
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

/** [저사양] 창 — 바뀌는 것(목소리·감정 분석은 CPU, 음성 인식은 끔 — 그래픽카드 메모리를 비운다)과 되돌리는 길([설정 적용] 전에는 [원래대로] —
 *  [저사양] 바로 옆에 늘 함께 보인다. 사이드바 [변경 취소]는 적용하지 않은 변경이 생긴 뒤에야 보여 말하지 않는다). 폼만 바꾸므로 빨강이 아니다. */
function lowVramDialog() {
  return {
    title: t("저사양 설정으로 바꿀까요?"),
    items: [t("목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로) — 그래픽카드 메모리를 비웁니다."),
            t("[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다.")],
    confirm: t("저사양으로 바꾸기"),
  };
}

/** [원래대로] 창 — 저사양을 누르기 전 설정으로(기억이 없으면 그래픽카드 기본값) 세 칸을 되돌린다는 것, [설정 적용]을 눌러야 반영된다는 것. */
function restoreDialog() {
  return {
    title: t("저사양 전 설정으로 되돌릴까요?"),
    items: [t("목소리·감정 분석·음성 인식을 [저사양]을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)."),
            t("[설정 적용]을 눌러야 반영됩니다.")],
    confirm: t("원래대로 되돌리기"),
  };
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

// 토글 강조 = 폼 모드 — 모델 ID 없이 처음 API로 바꿔 화면만 API인 동안(보고서 U6)이나 전환 저장이 400(base_url 등)으로 거부된
// 뒤에도 탭은 API 화면이므로 토글도 API로 보여야 혼동이 없다. 저장 모드와 다르면 그 버튼에 "(미적용)"을 붙여 아직 저장 전임을
// 알린다(설정 적용을 누르면 사라진다). 저사양·원래대로 묶음도 같은 기준(폼 모드가 API)으로만 보인다(§2-4).
/** 로컬/API 토글 강조(·aria-pressed)를 폼 모드로 맞추고 저장 모드와 다르면 "(미적용)"을 붙인다. 프리셋 묶음 표시 여부도 여기서. */
function renderModeToggle() {
  const presets = document.getElementById("llm-vram-presets");
  if (presets) presets.hidden = formMode !== "api";
  for (const mode of ["local", "api"]) {
    const btn = document.getElementById(`llm-mode-${mode}`);
    if (!btn) continue;
    const active = formMode === mode;
    const pending = active && formMode !== savedMode;
    btn.classList.toggle("active", active);
    btn.setAttribute("aria-pressed", String(active));    // 색만으로 말하지 않게 — 화면 읽기 프로그램도 고른 쪽을 안다
    btn.classList.toggle("pending", pending);
    btn.dataset.pendingLabel = t(" (미적용)");   // style.css .seg button.pending::after가 attr()로 읽는다
    // 미적용이 아니면 속성을 지운다 — 빈 title("")이 남으면 화면 낭독기가 빈 설명을 읽는다(설명은 카드 아래 한 줄)
    if (pending) btn.title = t("아직 저장되지 않은 선택입니다 — [설정 적용]을 누르면 반영됩니다");
    else btn.removeAttribute("title");
  }
}
