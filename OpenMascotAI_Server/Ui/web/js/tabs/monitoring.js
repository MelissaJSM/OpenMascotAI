// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring.js
// 홈(사이드바 data-tab="monitoring") — 위에서부터 DB 열기 실패 카드(복원 안내), '처음 설정'(여섯 단계 — monitoring/setup_card.js,
// GET /api/setup-check, 스펙 2026-10-13 control-panel-ui §3-2 — 맨 아래 "처음 설정 다시 보기"가 다시 연다), 상태 카드
// (monitoring/status_card.js — 큰 문장·점 색·[시작]/[중지]/[다시 시도]·[다시 시작]·부품 줄, 스펙 2026-10-13
// control-panel-ui §3-1 — 정보 줄 "대화 모델 · 캐릭터 말투(LoRA) · 처리"), 그 안 "연결된 캐릭터 앱:" 줄(기기 이름·종류·주소·접속 시간 —
// 표시 규칙은 client_list.js)과 자원 줄(그래픽카드 메모리·외부 서비스 요금 — monitoring/resources.js), '문제' 카드
// (monitoring/problem_card.js — 상태 스냅샷의 구조화된 진단 status.diagnosis, §3-3 — [진단 정보 복사](monitoring/diag_copy.js — U19)·
// [진단 묶음 저장](monitoring/diag_bundle.js — F12)), '자동 시작' 카드(예전 '켜는 방법' — 두 칸, 바로 저장, monitoring/panel_prefs.js — F11).
// 실행 정보(GET /api/server/runtime — 연결 수·접속 기기)는 홈이 보이는 동안 몇 초마다 읽는다. 저장된 설정은 읽기만 한다(applyConfig —
// 목소리·음성 인식을 끈 설정이면 부품 줄에 '사용 안 함', 정보 줄의 캐릭터 말투·외부 서비스 이름 — [설정 적용] 뒤 GET /api/config로
// 다시 읽는다). 외부 서비스 이름표는 GET /api/llm/presets를 외부 서비스 모드일 때 한 번 읽는다.
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다. 다른 탭으로 가는 버튼은 goto.js(main.js가 연다).
// 관리 패널 2단계·홈 단계에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량·표시등 6개·실행 백엔드·실행 정보 줄은
// '기록·진단'(tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다
// (받았다는 표시 detail.handled를 남긴다 — 없으면 logs.js가 알린다).
// main.js가 init(state)·applyConfig(config)·onSaved(result)를 부른다(저장할 설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에.
// EN: Home tab (data-tab "monitoring") — the DB-failure card, the six-step "First-time setup" card ([Start] asks first when
//     something is missing), the status card (headline, start/stop/retry/restart, plain-word parts row, the info row — chat
//     model, character style, where it runs — then the "Connected character apps:" line and the resource lines: graphics
//     memory per card and, in API mode, the external-service cost), the "Problem" card for status.diagnosis with "copy
//     diagnostics" / "save diagnostics bundle" (also requested from the logs tab through window events) and the "How it
//     starts" auto-start card. Reads (never saves) the saved settings it needs.
//     main.js calls init(state), applyConfig(config) and onSaved(result).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { on } from "../ws.js";
import { confirmDialog } from "../dialog.js";
import { clientDisplayName, clientTooltip } from "../client_list.js";
import { fillMore, moreHtml } from "../details.js";
import { essentialNames } from "../essentials.js";
import { goLabel, goTab } from "../goto.js";
import { loraLabel } from "../lora_names.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
import * as diagCopy from "./monitoring/diag_copy.js";
import * as panelPrefs from "./monitoring/panel_prefs.js";
import * as problemCard from "./monitoring/problem_card.js";
import * as resources from "./monitoring/resources.js";
import * as setupCard from "./monitoring/setup_card.js";
import * as statusCard from "./monitoring/status_card.js";
import { t, tErr, tMsg } from "../i18n.js";

let running = false;             // 켜져 있거나 켜는 중인가(statusCard.active — 메인 생존·다시 시작·메인이 뜨기 전 기동) — [시작]/[중지]를 가른다
let lastStatus = null;           // 마지막 상태 스냅샷 — 저장된 설정·연결 수가 바뀌면 상태 카드를 다시 그린다
let lastClients = null;          // 실행 정보의 캐릭터 앱 연결 수(모르면 null) — 부품 줄 '캐릭터 앱'
// 저장된 설정 중 홈이 쓰는 값(applyConfig·저장 뒤 GET /api/config) — voiceOn·asrOn은 모르면 undefined(켜져 있는 것으로 본다),
// lora는 캐릭터 말투(LoRA) 표시 이름("" = 없음, null = 모름), preset은 외부 서비스 키("" = 모름)
const savedCfg = { voiceOn: undefined, asrOn: undefined, lora: null, preset: "" };
let presetLabels = null;         // 외부 서비스 키 → 이름(원문, GET /api/llm/presets) — 외부 서비스 모드일 때 처음 한 번 읽는다
let presetsLoading = false;
// [다시 시작]을 누른 뒤 '다시 시작하는 중' 상태 프레임을 기다리는 동안의 바쁨(holdRestart) — 그 사이 또 누르면 다시 시작이 두 번 돈다
const RESTART_HOLD_MS = 5000;
let restartHold = null;          // 그 기다림의 타이머(없으면 null)

// ── '처음 설정'(스펙 2026-10-13 control-panel-ui §3-2 — 그리기는 monitoring/setup_card.js) ──────────────────────
const SETUP_REFRESH_DEBOUNCE_MS = 500;
let setupData = null;            // 마지막 GET /api/setup-check 응답
let setupTimer = null;           // 디바운스 타이머
let setupSeq = 0;                // 응답 순번 — 늦게 온 옛 응답이 새 결과를 덮지 않게
let setupStarted = false;        // 이번 세션에 서버가 준비(running(ready))까지 갔거나 처음부터 실행 중이었다 — ⑤ 서버 시작 ✓
let starting = false;            // [시작] 전 점검·창·시작 요청이 도는 중(startServer) — 점검 응답 전에 두 번 눌러도 창이 두 번 줄을 서지 않게
let appsSeen = false;            // 이번 세션에 캐릭터 앱이 하나라도 연결됐다 — ⑥ 캐릭터 앱 켜기 ✓
// 다운로드 탭 대화 모델 줄('Qwen3.8 27B' 하위 탭)의 키 — 서버 등록부(Core/manager/registry.py build_qwen38_items)의 키는 모두 이 접두사다
// (tests/manager/test_registry.py가 고정한다 — 캐릭터 말투(LoRA) 줄은 "Lora_"로 시작해 섞이지 않는다). 받을 곳이 정해진 것
// (available)이 하나도 없으면 ②에 "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다" 안내를 보인다.
const MODEL_DOWNLOAD_PREFIX = "Qwen38_";
const modelAvailability = new Map();   // 대화 모델 다운로드 키 → available(/api/state.downloads·ws download_progress)
const modelInstalled = new Map();      // 대화 모델 다운로드 키 → installed(받아 두었는가 — 서버가 아는 줄만)

// ── 실행 정보(보고서 U20) ─────────────────────────────────────────────────────
const RUNTIME_REFRESH_MS = 5000;  // 홈이 보이는 동안 실행 정보(클라이언트 수·모델) 조회 주기
let runtimeSeq = 0;
let runtimeTimer = null;
let lastOverall = "";             // 직전 status의 "overall|in|out" — 바뀔 때만 실행 정보를 다시 읽는다(첫 앱이 붙을 때도)

/** 탭 DOM을 조립하고 버튼·진단 이벤트·ws status/log([진단] 줄)/reconnect/download_progress를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  const el = document.getElementById("tab-monitoring");
  el.innerHTML = `
    <div class="card boot-error" id="mon-db-error" hidden>
      <h3>${t("데이터 파일에 문제가 있습니다")}</h3>
      <p class="muted" id="mon-db-error-reason"></p>
      <p class="muted">${t("백업 파일이 있으면 데이터 탭에서 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.")}</p>
      <button id="mon-db-error-go" class="accent">${goLabel("sql")}</button>
      ${moreHtml("mon-db-error-more")}
    </div>
    ${setupCard.cardHtml()}
    ${statusCard.cardHtml(clientsRowHtml() + resources.html())}
    ${problemCard.cardHtml()}
    ${panelPrefs.cardHtml()}
    ${setupCard.reopenHtml()}`;

  // 탭 표시 시 실행 정보·준비 점검을 바로 다시 읽는다 — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "monitoring") return;
    refreshRuntime();
    scheduleSetupCheck();
  });

  // [시작]은 준비 점검으로 빠진 것이 있으면 먼저 묻는다(보고서 U8). [중지]는 그대로.
  document.getElementById("mon-startstop").addEventListener("click", () => {
    if (running) callServerApi("/api/server/stop", STOP_FAILED);
    else startServer();
  });
  const restartBtn = document.getElementById("mon-restart");
  restartBtn.addEventListener("click", async () => {
    if (isBusy(restartBtn)) return;
    holdRestart(true);
    if (!(await callServerApi("/api/server/restart", RESTART_FAILED))) holdRestart(false);
  });
  // 상태 카드의 대화 모델 문제 이유 줄(외부 서비스 모드 — 키 없음 등) 옆 [대화 모델로 가기]
  document.getElementById("mon-llm-reason-go").addEventListener("click", () => goTab("llm"));
  // '문제' 카드의 두 버튼 — [진단 정보 복사](monitoring/diag_copy.js)·[진단 묶음 저장](보고서 F12 — 먼저 미리보기 창, 저장은 그 창의 [저장])
  document.getElementById("mon-diag-copy").addEventListener("click", () => diagCopy.copyDiagnostics());
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report, log: logOnly }));
  // '기록·진단' 탭의 같은 두 버튼(tabs/logs.js)은 window 이벤트로 이리로 온다 — 누른 버튼(detail.button)을 잠근다.
  // logs.js는 이 모듈이 import하는 쪽이라 거꾸로 부르지 않는다(순환 import 금지). 받았다는 표시(detail.handled)를 남긴다 —
  // 이 탭이 부팅에 실패해 리스너가 없으면 logs.js가 그 표시가 없는 것을 보고 알린다
  window.addEventListener("oma:diag-copy", (e) => {
    if (e.detail) e.detail.handled = true;
    diagCopy.copyDiagnostics(e.detail && e.detail.button);
  });
  window.addEventListener("oma:diag-bundle", (e) => {
    if (e.detail) e.detail.handled = true;
    diagBundle.openBundlePreview({ report, log: logOnly, button: e.detail && e.detail.button });
  });
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
  problemCard.init();                // '문제' 카드 — 바로 가기·[닫기](진단의 보고 번호를 메모리에만)
  resources.init(state);             // 그래픽카드 메모리·외부 서비스 요금(ws gpu·status, 요금은 홈이 보이는 동안 30초 주기)
  // [닫기] 뒤 — 큰 문장의 "아래 안내" 꼬리를 거두고 포커스를 상태 카드 틀로(주 버튼이 아니다 — 누르고 있던 Enter가 그 버튼을 누른다)
  problemCard.onDismiss(() => { renderStatus(); statusCard.focusCard(); });
  statusCard.init({ problemShown: problemCard.shown });   // 큰 문장의 "아래 안내" 꼬리는 '문제' 카드가 보일 때만
  diagCopy.init({ report });         // [진단] 줄 모으기(진단 정보 복사 글) — 로그창은 logs.js appendLog가 채운다
  // '처음 설정' ⑤ [시작]은 [시작] 버튼과 같은 점검을 거친다. 카드가 포커스를 든 채 숨거나([닫기]·저절로 접힘) ⑤ [시작]이 포커스를 든 채
  // 꺼지면(서버가 켜지는 순간) 포커스는 상태 카드 틀로(body로 떨어지지 않게)
  setupCard.init({ onStart: () => { if (!running) startServer(); }, focusStatus: statusCard.focusCard });
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
  // 다운로드가 끝나면 필수 파일·모델 준비가 바뀌었을 수 있다 — '처음 설정'을 다시 점검한다. 대화 모델 줄은 받을 수 있는지도 기억한다
  on("download_progress", (p) => {
    trackModelDownload(p);
    if (p && !p.running && (p.done || p.error)) scheduleSetupCheck();
  });
  for (const p of Object.values((state && state.downloads) || {})) trackModelDownload(p);

  // DB 열기 실패(조사 A2 #16) — 사유(서버의 쉬운 문구)는 textContent로만, 원문(db_error_tech — 예외·경로)은 '▸ 자세히'(3b)
  const dbError = state && state.db_error ? tMsg(state, "db_error") : "";
  document.getElementById("mon-db-error").hidden = !dbError;
  document.getElementById("mon-db-error-reason").textContent = dbError ? t("사유: {0}", dbError) : "";
  fillMore("mon-db-error-more", dbError ? [tMsg(state, "db_error_tech")] : []);

  setupStarted = Boolean(state && state.status && state.status.running);
  applyStatus(state.status);
  scheduleSetupCheck();
  if (runtimeTimer === null) {
    // 모니터링 탭이 보이고 창이 가려지지 않았을 때만 — 가벼운 조회(GPU·디스크를 만지지 않는다). 첫 조회는 위 applyStatus가 했다
    runtimeTimer = setInterval(() => { if (!document.hidden && monitoringShown()) refreshRuntime(); }, RUNTIME_REFRESH_MS);
  }
}

/** 모니터링 탭이 지금 보이는가(사이드바 활성 탭). */
function monitoringShown() {
  const section = document.getElementById("tab-monitoring");
  return Boolean(section && section.classList.contains("active"));
}

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). tech(원문)가
 *  있으면 로그 줄 끝에만 붙인다 — 알림은 쉬운 한 줄(기본 화면에 기술 원문을 내지 않는다, main.js report와 같다). */
function report(message, css = "log-info", tech = "") {
  appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });
  notify(message, css);
}

/** System 로그창에만 한 줄(사이드바 알림 없이) — 진단 묶음 미리보기 창이 떠 있는 동안의 [저장] 실패(창 안 알림 줄이 알린다 — 그동안 사이드바
 *  알림은 inert라 화면 낭독기가 읽지 못하고, 보이는 두 곳에 겹쳐 뜨지 않게). */
function logOnly(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비와 홈이 쓰는 저장값(목소리·음성 인식 사용 등)이 바뀌었을 수
 * 있어 '처음 설정'을 다시 점검하고 저장된 설정을 다시 읽는다. 이 탭에는 저장할 설정 키가 없다(collectConfig 없음). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  scheduleSetupCheck();
  refreshConfig();
}

// 서버 제어 REST 호출 — 실패를 콘솔에만 남기지 않고 System 로그창에 붉은 줄로 보고한다
// (진단 도구가 이미 켜져 있으니 관리 서버 자체의 요청 실패도 같은 창에서 보여야 한다). 사이드바 알림에도 보이므로 쉬운 문장 하나로
// 쓴다(대괄호는 버튼 이름에만 — 예전 "[서버 재시작 실패] …"). 원문 키(쓰는 곳에서 t()), {0}은 사유(tErr) — 다시 시작 문장은 main.js
// offerRestart(저장 뒤 재시작 확인)와 같다.
const START_FAILED = "서버를 켜지 못했습니다: {0}"; // loc-key
const STOP_FAILED = "서버를 멈추지 못했습니다: {0}"; // loc-key
const RESTART_FAILED = "서버를 다시 시작하지 못했습니다: {0}"; // loc-key

/** 서버 제어 REST(POST)를 부르고 실패를 System 로그창·사이드바 알림에 한 문장으로 남긴다 — failed는 위 원문 키({0} = 사유). */
async function callServerApi(path, failed) {
  try {
    await api.post(path);
    return true;
  } catch (err) {
    report(t(failed, tErr(err)), "log-error");
    return false;
  }
}

/** [다시 시작]을 누른 뒤 잠그기 — 서버는 다시 시작을 백그라운드로 받아 응답이 바로 오고 '다시 시작하는 중' 상태 프레임은 조금 뒤에 온다. 그 틈에
 *  또 누르면 다시 시작이 두 번 돌았다(관리 패널 6단계 후속, 계획 8). 바쁨 표시(busy.js — 누름은 무시하고 포커스는 버튼에 남는다)로 그 프레임이
 *  오거나(applyStatus — 그때 버튼은 숨는다) RESTART_HOLD_MS가 지날 때까지 둔다. 요청이 실패하면 바로 푼다. */
function holdRestart(on) {
  clearTimeout(restartHold);
  restartHold = on ? setTimeout(() => holdRestart(false), RESTART_HOLD_MS) : null;
  const btn = document.getElementById("mon-restart");
  if (btn) setBusy(btn, on);
}

// ── '처음 설정'·시작 전 점검(보고서 U8, 스펙 §3-2) ─────────────────────────────
// GET /api/setup-check — {essentials: {ok, total, missing[키]}, model: {ok, mode, name, problem(_i18n), tech(_i18n)},
// character: {ok, name, concept}, ready}. 저장된 설정 기준이다(미적용 폼 변경은 [설정 적용] 뒤에 반영된다).
/** 준비 점검을 0.5초 디바운스로 예약한다(다운로드 완료·설정 저장·탭 표시가 몰려도 한 번만 읽는다). */
function scheduleSetupCheck() {
  clearTimeout(setupTimer);
  setupTimer = setTimeout(() => { refreshSetup(); }, SETUP_REFRESH_DEBOUNCE_MS);
}

/** GET /api/setup-check을 읽어 카드를 다시 그리고 응답을 돌려준다. 실패하면 null(카드는 그대로 — 점검은 곁가지). */
async function refreshSetup() {
  const seq = ++setupSeq;
  let data;
  try {
    data = await api.get("/api/setup-check");
  } catch (_) {
    return null;
  }
  if (seq !== setupSeq) return data;     // 더 새 조회가 나갔다 — 화면은 그쪽이 그린다
  setupData = data;
  renderSetup();
  renderStatus();                        // 정보 줄의 대화 모델 이름은 준비 점검에서 온다
  return data;
}

/** '처음 설정' 카드를 지금 점검 결과·상태로 다시 그린다(setup_card.js — 보이는 규칙도 그쪽). */
function renderSetup() {
  setupCard.render({ setup: setupData, voiceOn: savedCfg.voiceOn, asrOn: savedCfg.asrOn, started: setupStarted, running, appsSeen,
                     modelsAvailable: modelsAvailable(), modelsInstalled: modelsInstalled() });
}

/** 다운로드 줄 상태(/api/state.downloads 한 항목·ws download_progress)에서 대화 모델 줄이 받을 수 있는지와 받아 두었는지(installed —
 *  서버가 아는 때만 참·거짓, 모르면 그 키는 그대로 둔다)를 기억한다. */
function trackModelDownload(p) {
  if (!p || typeof p.key !== "string" || !p.key.startsWith(MODEL_DOWNLOAD_PREFIX)) return;
  if (typeof p.installed === "boolean") modelInstalled.set(p.key, p.installed);
  if (p.available === undefined) return;
  modelAvailability.set(p.key, p.available !== false);
}

/** 다운로드 탭의 대화 모델 가운데 받아 둔 것이 있는가 — 하나라도 받았으면 true, 아는 줄이 모두 안 받았으면 false, 아는 줄이 없으면 null.
 *  '처음 설정' ②가 받은 모델이 없을 때 다운로드 탭으로 바로 보내는 데 쓴다(점검 PU-01). 모델 폴더에 직접 넣은 모델은 여기서 모른다. */
function modelsInstalled() {
  if (!modelInstalled.size) return null;
  return [...modelInstalled.values()].some(Boolean);
}

/** 다운로드 탭에 받을 수 있는 대화 모델이 있는가 — 모르면 null. */
function modelsAvailable() {
  if (!modelAvailability.size) return null;
  return [...modelAvailability.values()].some(Boolean);
}

/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 창으로 묻는다. 캐릭터만 빠졌으면 묻지 않는다
 * (서버는 뜬다 — 카드가 따로 권한다). 점검 요청이 실패하면 묻지 않고 시작한다(점검이 시작을 막지 않게). 점검·창·시작 요청이 도는 동안
 * 다시 불리면(점검 응답 전에 [시작]을 두 번 누름 — '처음 설정' ⑤ [시작]도 여기로 온다) 무시한다 — 같은 창이 두 번 줄을 서지 않게. */
async function startServer() {
  if (starting) return;
  starting = true;
  try {
    const d = await refreshSetup();
    if (d && !d.ready) {
      if (!(await confirmDialog(startDialog(d)))) return;
      // 창이 열린 동안 서버가 켜졌으면(다른 창·'처음 설정' ⑤) 다시 켜지 않는다 — 상태 카드가 켜는 중·준비됨을 보인다
      if (running) return;
    }
    await callServerApi("/api/server/start", START_FAILED);
  } finally {
    starting = false;
  }
}

/** [시작] 전 점검 창의 대화 모델 줄 — 무엇이 문제인지와 고치는 곳('처음 설정' ②와 같은 문장 — 외부 서비스면 서비스·키·모델, 이 컴퓨터면
 *  모델 고르기). 문제 문장이 이미 '대화 모델'을 말하므로 앞에 이름표를 달지 않는다. */
function modelProblemLine(model) {
  return model.mode === "api"
    ? t("{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"))
    : t("{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", tMsg(model, "problem"));
}

/** [시작] 전 점검 창 — 준비되지 않은 것(필요한 파일·대화 모델·캐릭터)과 이대로 시작하면 켜지지 못할 수 있다는 것. d = GET /api/setup-check.
 *  캐릭터 점검은 이름과 컨셉이 둘 다 있어야 통과한다(readiness) — 점검이 두 칸을 따로 알려 주므로(character.name·concept) 비어 있는 쪽만
 *  말한다(처음 설정 ③과 같은 규칙). */
function startDialog(d) {
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const ch = d.character;
  return {
    title: t("준비되지 않은 채로 서버를 시작할까요?"),
    items: [
      (ess.missing || []).length && t("필요한 파일 {0}/{1} — 빠진 것: {2}(다운로드 탭에서 받습니다)", ess.ok, ess.total, essentialNames(ess.missing)),
      d.model && !d.model.ok && modelProblemLine(d.model),
      ch && !ch.ok && (ch.name === true ? t("캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : ch.concept === true ? t("캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : t("캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")),
      t("이대로 시작하면 서버가 켜지지 못할 수 있습니다 — 그러면 홈에 까닭과 할 일이 나옵니다."),
    ],
    confirm: t("그래도 시작"),
  };
}

// ── 실행 정보(보고서 U20) ─────────────────────────────────────────────────────
// GET /api/server/runtime — {running, clients, client_list, model, context, mode, port_conflicts}. 늦게 온 옛 응답은 버린다.
/** 실행 정보를 다시 읽어 캐릭터 앱 연결 수·"연결된 캐릭터 앱:" 줄을 갱신한다. 실패는 조용히 넘긴다(곁가지). */
async function refreshRuntime() {
  const seq = ++runtimeSeq;
  let data;
  try {
    data = await api.get("/api/server/runtime");
  } catch (_) {
    return;
  }
  if (seq !== runtimeSeq) return;
  renderRuntime(data);
}

/** 실행 정보 — 캐릭터 앱 연결 수(부품 줄)와 "연결된 캐릭터 앱:" 줄을 그린다. 서버가 꺼져 있으면 비운다(올라간 모델·컨텍스트 줄은 '기록·진단' 탭). */
function renderRuntime(d) {
  const up = Boolean(d && d.running);
  lastClients = up && Number.isInteger(d.clients) ? d.clients : null;
  const list = up && Array.isArray(d.client_list) ? d.client_list : [];
  if ((lastClients || 0) > 0 || list.length) appsSeen = true;   // '처음 설정' ⑥ — 이번 세션에 한 번이라도 연결됐다
  renderClients(list);
  renderStatus();
  renderSetup();
}

// ── "연결된 캐릭터 앱:" 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────
// 이름·종류·접속 시간 문구는 client_list.js(기기 연결 탭과 같은 규칙)

/** "연결된 캐릭터 앱:" 줄 자리(처음엔 숨김) — 상태 카드(status_card.js)가 정보 줄 아래에 넣는다. 고정 문구뿐. */
function clientsRowHtml() {
  return `
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="mon-runtime"
        title="${t("서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름이고, 보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다. 이름에 마우스를 올리면 종류·접속 시간(다른 기기면 주소도)이 보입니다.")}"></span></div>`;
}

let clientsSig = "";   // 지금 그려진 "연결된 캐릭터 앱:" 줄의 서명 — 같으면 DOM을 건드리지 않는다(5초 갱신이 떠 있는 풍선을 지우지 않게, gpu_meter.js와 같은 방식)

/** "연결된 캐릭터 앱: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만, data-user-text 칸에 넣는다(LAN 기기 이름이 HTML로
 * 해석되지 않게, 기본 화면 글 검사에서 빠지게 — 스펙 §9-1). 비면 행을 숨긴다.
 * 그릴 내용의 서명이 직전과 같으면 다시 만들지 않는다 — 5초 갱신마다 span을 갈아 끼우면 마우스를 올려 둔 풍선이 꺼진다. */
function renderClients(list) {
  const row = document.getElementById("mon-clients-row");
  const el = document.getElementById("mon-clients");
  if (!row || !el) return;
  const items = list.map((raw) => {
    const c = raw && typeof raw === "object" ? raw : {};
    return { name: clientDisplayName(c), title: clientTooltip(c) };   // 이 컴퓨터에서 붙은 기기는 풍선에 주소 없이(client_list.js)
  });
  const sig = items.map((it) => `${it.name}\u0001${it.title}`).join("\u0002");
  if (sig === clientsSig) return;
  clientsSig = sig;
  el.replaceChildren();
  if (!items.length) { row.hidden = true; return; }
  const head = document.createElement("span");
  head.className = "muted";
  head.textContent = t("연결된 캐릭터 앱:") + " ";
  el.append(head);
  items.forEach((it, i) => {
    if (i > 0) el.append(document.createTextNode(" · "));
    const item = document.createElement("span");
    item.className = "mon-client";
    item.dataset.userText = "";
    item.textContent = it.name;
    item.setAttribute("title", it.title);
    el.append(item);
  });
  row.hidden = false;
}

/** ws "status" 핸들러 — 상태 카드(큰 문장·버튼·부품 줄)·'문제' 카드·'처음 설정'을 다시 그린다. */
function applyStatus(s) {
  if (restartHold && s && s.overall === "restarting") holdRestart(false);   // 누른 [다시 시작]이 받아들여졌다 — 이제 상태가 말한다
  // 켜는 중(메인이 뜨기 전 — running은 첫 폴링 틱까지 거짓)도 [중지] — 정지 요청은 기동이 끝나기를 기다렸다가 멈춘다
  running = statusCard.active(s);
  lastStatus = s;
  problemCard.render(s.diagnosis);   // 구조화된 진단 — 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다)
  // 상태가 바뀌면 실행 정보(연결 수·연결된 캐릭터 앱)를 곧바로 다시 읽는다 — 캐릭터 앱 연결(out)도 본다(첫 앱이 붙으면 수를 다시 읽는다).
  // 메인 서버가 준비(수신 running(ready))까지 간 세션은 '처음 설정' ⑤ 서버 시작을 마친다(다시 꺼도 이번 세션에는 마친 채로 둔다)
  const phase = `${s.overall}|${s.in}|${s.out}`;
  if (phase !== lastOverall) {
    lastOverall = phase;
    refreshRuntime();
  }
  if (s.in === "running(ready)") setupStarted = true;
  renderSetup();
  renderStatus();
}

/** 상태 카드를 마지막 상태·저장된 설정·연결 수·준비 점검으로 다시 그린다(status_card.js — 큰 문장·부품 줄·정보 줄). */
function renderStatus() {
  statusCard.render(lastStatus, { voiceOn: savedCfg.voiceOn, asrOn: savedCfg.asrOn, clients: lastClients });
  statusCard.renderInfo(infoView());
}

/** 정보 줄 값 — 처리 방식(준비 점검의 mode, 아직 없으면 저장 모드)·대화 모델 이름(준비 점검 — 아직 없으면 undefined)·
 *  캐릭터 말투(LoRA) 이름·외부 서비스 이름(저장된 설정 + 이름표). 외부 서비스 모드인데 이름표가 없으면 읽기 시작한다. */
function infoView() {
  const m = (setupData && setupData.model) || {};
  const mode = m.mode || ((lastStatus && lastStatus.provider_mode) === "api" ? "api" : "local");
  if (mode === "api" && !presetLabels) loadPresets();
  const preset = savedCfg.preset;
  const service = preset ? t((presetLabels && presetLabels[preset]) || preset) : null;
  return { mode, model: setupData ? (m.name || null) : undefined, lora: savedCfg.lora, service };
}

/** 외부 서비스 이름표(GET /api/llm/presets)를 한 번 읽는다 — 실패하면 빈 표(서비스 키를 그대로 보인다, 다시 읽지 않는다). */
async function loadPresets() {
  if (presetLabels || presetsLoading) return;
  presetsLoading = true;
  const labels = {};
  try {
    const out = await api.get("/api/llm/presets");
    for (const p of (out && Array.isArray(out.presets)) ? out.presets : []) {
      if (p && typeof p.key === "string") labels[p.key] = String(p.label || p.key);
    }
  } catch (_) { /* 빈 표 — 서비스 키를 그대로 보인다 */ }
  presetLabels = labels;
  presetsLoading = false;
  renderStatus();
}

// ── 저장된 설정(읽기만 한다) ─────────────────────────────────────────────────
// 이 탭은 설정을 저장하지 않는다(collectConfig 없음) — 부팅 때 main.js가 applyConfig로 저장값을 주고, [설정 적용]이 성공하면 onSaved가
// GET /api/config로 다시 읽는다(미적용 폼 변경은 들어가지 않는다 — 부품 줄은 서버가 실제로 쓰는 저장값을 따른다).
/** 모듈 계약 — 부팅 때 저장된 설정(main.js). 홈이 쓰는 값을 기억하고 상태 카드를 다시 그린다. */
export function applyConfig(config) {
  rememberConfig(config);
  renderStatus();
  renderSetup();
}

/** 켜고 끄는 설정값 — true·1·"1"·"true"면 켬. */
function flag(v) {
  return v === true || v === 1 || v === "1" || String(v).toLowerCase() === "true";
}

/** 설정 객체에서 홈이 쓰는 값을 기억한다 — 키가 없으면(옛 서버) 그 값은 그대로 둔다. */
function rememberConfig(c) {
  if (!c || typeof c !== "object") return;
  const has = (k) => Object.prototype.hasOwnProperty.call(c, k);
  if (has("TTS_MODE")) savedCfg.voiceOn = Number(c.TTS_MODE) !== 0;
  if (has("ASR_ENABLED")) savedCfg.asrOn = flag(c.ASR_ENABLED);
  if (has("LORA_PATH")) savedCfg.lora = loraLabel(c.LORA_PATH);   // 받은 것은 캐릭터 이름, 직접 넣은 것은 확장자를 뺀 이름
  if (has("API_PRESET")) savedCfg.preset = String(c.API_PRESET || "");
}

/** [설정 적용] 뒤 저장된 설정을 다시 읽어 상태 카드를 다시 그린다. 실패는 조용히 넘긴다(다음 저장·새로 읽기 때 맞춰진다). */
async function refreshConfig() {
  let cfg;
  try {
    cfg = await api.get("/api/config");
  } catch (_) {
    return;
  }
  rememberConfig(cfg && cfg.config);
  renderStatus();
  renderSetup();
}
