// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring.js
// 홈(사이드바 data-tab="monitoring") — 위에서부터 DB 열기 실패 카드(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check —
// 보고서 U8), 상태 카드(monitoring/status_card.js — 큰 문장·점 색·[시작]/[중지]/[다시 시도]·[다시 시작]·부품 줄, 스펙 2026-10-13
// control-panel-ui §3-1 — 정보 줄 "대화 모델 · 캐릭터 말투(LoRA) · 처리"), 그 안 "연결된 캐릭터 앱:" 줄(기기 이름·종류·주소·접속 시간 —
// 표시 규칙은 client_list.js)과 자원 줄(그래픽카드 메모리·외부 서비스 요금 — monitoring/resources.js), '문제' 카드
// (monitoring/problem_card.js — 상태 스냅샷의 구조화된 진단 status.diagnosis, §3-3 — [진단 정보 복사](monitoring/diag_copy.js — U19)·
// [진단 묶음 저장](monitoring/diag_bundle.js — F12)), '켜는 방법' 카드(자동 시작 두 칸 — 바로 저장, monitoring/panel_prefs.js — F11).
// 실행 정보(GET /api/server/runtime — 연결 수·접속 기기)는 홈이 보이는 동안 몇 초마다 읽는다. 저장된 설정은 읽기만 한다(applyConfig —
// 목소리·음성 인식을 끈 설정이면 부품 줄에 '사용 안 함', 정보 줄의 캐릭터 말투·외부 서비스 이름 — [설정 적용] 뒤 GET /api/config로
// 다시 읽는다). 외부 서비스 이름표는 GET /api/llm/presets를 외부 서비스 모드일 때 한 번 읽는다.
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다. 다른 탭으로 가는 버튼은 goto.js(main.js가 연다).
// 관리 패널 2단계·홈 단계에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량·표시등 6개·실행 백엔드·실행 정보 줄은
// '기록·진단'(tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다
// (받았다는 표시 detail.handled를 남긴다 — 없으면 logs.js가 알린다).
// main.js가 init(state)·applyConfig(config)·onSaved(result)를 부른다(저장할 설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에.
// EN: Home tab (data-tab "monitoring") — the DB-failure card, the first-run "getting started" checklist (asks before [Start] when
//     something is missing), the status card (headline, start/stop/retry/restart, plain-word parts row, connected devices),
//     the "Problem" card for status.diagnosis with "copy diagnostics" / "save diagnostics bundle" (also requested from the logs
//     tab through window events) and the "How it starts" auto-start card. Reads (never saves) the saved settings it needs.
//     main.js calls init(state), applyConfig(config) and onSaved(result).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { goTab } from "../goto.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
import * as diagCopy from "./monitoring/diag_copy.js";
import * as panelPrefs from "./monitoring/panel_prefs.js";
import * as problemCard from "./monitoring/problem_card.js";
import * as resources from "./monitoring/resources.js";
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

// ── 시작하기 카드(보고서 U8) ──────────────────────────────────────────────────
// 필수 파일 키 → 표시 이름(라이브러리 탭 행 제목과 같은 원문 — 같은 번역을 쓴다). 그릴 때 t()
const ESSENTIAL_LABELS = {
  LlamaCpp: "llama.cpp (Vulkan)", LlamaCppCuda: "llama.cpp (CUDA)",
  GptSoVits: "GptSoVits (TTS 구동/모델)", // loc-key
  Ffmpeg: "FFmpeg (윈도우 전용 · 오디오 처리)", // loc-key
  Emotion: "감정분석 모델", // loc-key
  Asr: "음성인식 모델 (Qwen3-ASR 0.6B)", // loc-key
  Speaker: "화자 인식 모델 (내 목소리만 듣기)", // loc-key
};
// 카드를 닫았다는 기억(브라우저마다) — 막힌 환경(pywebview 일부·프라이빗)이면 이 세션 동안만 닫힌다
const SETUP_CLOSED_KEY = "oma.setupCardClosed";
const SETUP_REFRESH_DEBOUNCE_MS = 500;
let setupData = null;            // 마지막 GET /api/setup-check 응답
let setupTimer = null;           // 디바운스 타이머
let setupSeq = 0;                // 응답 순번 — 늦게 온 옛 응답이 새 결과를 덮지 않게
let setupDismissed = false;      // [✕]로 닫음(기억 포함)
let setupStarted = false;        // 이번 세션에 서버가 준비(running(ready))까지 갔거나 처음부터 실행 중이었다 — 카드는 할 일을 다 했다
let setupIncompleteSeen = false; // 이번 세션에 준비가 덜 된 것을 본 적이 있다 — 다 마치면 ④(시작)만 남은 카드를 계속 보인다

// ── 실행 정보(보고서 U20) ─────────────────────────────────────────────────────
const RUNTIME_REFRESH_MS = 5000;  // 홈이 보이는 동안 실행 정보(클라이언트 수·모델) 조회 주기
let runtimeSeq = 0;
let runtimeTimer = null;
let lastOverall = "";             // 직전 status의 "overall|in|out" — 바뀔 때만 실행 정보를 다시 읽는다(첫 앱이 붙을 때도)

/**
 * 시작하기 카드 한 단계 행 HTML — 표시(번호/✓)·이름·상태 글·이동 버튼(data-go = 사이드바 탭, 없으면 [시작]).
 * name·goLabel은 이미 번역된 고정 문구(서버 문자열은 넣지 않는다 — 상태 글은 textContent로 따로 채운다).
 */
function stepHtml(id, mark, name, go, goLabel) {
  return `<div class="row setup-step" id="mon-step-${id}"><span class="step-mark" data-mark="${mark}">${mark}</span>` +
    `<span class="step-name">${name}</span><span class="step-text" id="mon-step-${id}-text"></span>` +
    (go ? `<button data-go="${go}">${goLabel}</button>` : `<button id="mon-setup-start" class="accent">${t("시작")}</button>`) +
    `</div>`;
}

/** 탭 DOM을 조립하고 버튼·진단 이벤트·ws status/log([진단] 줄)/reconnect/download_progress를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  const el = document.getElementById("tab-monitoring");
  el.innerHTML = `
    <div class="card boot-error" id="mon-db-error" hidden>
      <h3>${t("데이터베이스를 열지 못했습니다")}</h3>
      <p class="muted" id="mon-db-error-reason"></p>
      <p class="muted">${t("DB 탭의 [DB 가져오기(복원)]로 백업 파일을 고르면 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.")}</p>
      <button id="mon-db-error-go" class="accent">${t("DB 탭으로")}</button>
    </div>
    <div class="card notice" id="mon-setup" hidden>
      <div class="row card-head"><h3>${t("시작하기")}</h3><span class="spacer"></span>
        <button id="mon-setup-close" title="${t("이 안내를 닫습니다")}" aria-label="${t("이 안내를 닫습니다")}">✕</button></div>
      <div class="muted">${t("처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마친 뒤 [시작]을 누르세요.")}</div>
      ${stepHtml("files", "①", t("필수 파일"), "library", t("라이브러리 탭"))}
      ${stepHtml("model", "②", t("대화 모델"), "llm", t("LLM 탭"))}
      ${stepHtml("character", "③", t("캐릭터"), "character", t("캐릭터 탭"))}
      ${stepHtml("start", "④", t("시작"), "", "")}
    </div>
    ${statusCard.cardHtml(clientsRowHtml() + resources.html())}
    ${problemCard.cardHtml()}
    ${panelPrefs.cardHtml()}`;

  // 탭 표시 시 실행 정보·준비 점검을 바로 다시 읽는다 — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "monitoring") return;
    refreshRuntime();
    scheduleSetupCheck();
  });

  // [시작]은 준비 점검으로 빠진 것이 있으면 먼저 묻는다(보고서 U8). [중지]는 그대로.
  document.getElementById("mon-startstop").addEventListener("click", () => {
    if (running) callServerApi("/api/server/stop", t("서버 중지"));
    else startServer();
  });
  document.getElementById("mon-restart").addEventListener("click", () =>
    callServerApi("/api/server/restart", t("서버 재시작")));
  // 상태 카드의 대화 모델 문제 이유 줄(외부 서비스 모드 — 키 없음 등) 옆 [대화 모델로 가기]
  document.getElementById("mon-llm-reason-go").addEventListener("click", () => goTab("llm"));
  // '문제' 카드의 두 버튼 — [진단 정보 복사](monitoring/diag_copy.js)·[진단 묶음 저장](보고서 F12 — 먼저 미리보기 창, 저장은 그 창의 [저장])
  document.getElementById("mon-diag-copy").addEventListener("click", () => diagCopy.copyDiagnostics());
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  // '기록·진단' 탭의 같은 두 버튼(tabs/logs.js)은 window 이벤트로 이리로 온다 — 누른 버튼(detail.button)을 잠근다.
  // logs.js는 이 모듈이 import하는 쪽이라 거꾸로 부르지 않는다(순환 import 금지). 받았다는 표시(detail.handled)를 남긴다 —
  // 이 탭이 부팅에 실패해 리스너가 없으면 logs.js가 그 표시가 없는 것을 보고 알린다
  window.addEventListener("oma:diag-copy", (e) => {
    if (e.detail) e.detail.handled = true;
    diagCopy.copyDiagnostics(e.detail && e.detail.button);
  });
  window.addEventListener("oma:diag-bundle", (e) => {
    if (e.detail) e.detail.handled = true;
    diagBundle.openBundlePreview({ report, button: e.detail && e.detail.button });
  });
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
  problemCard.init();                // '문제' 카드 — 바로 가기·[닫기](진단의 보고 번호를 메모리에만)
  resources.init(state);             // 그래픽카드 메모리·외부 서비스 요금(ws gpu·status, 요금은 홈이 보이는 동안 30초 주기)
  // [닫기] 뒤 — 큰 문장의 "아래 안내" 꼬리를 거두고 포커스를 상태 카드 틀로(주 버튼이 아니다 — 누르고 있던 Enter가 그 버튼을 누른다)
  problemCard.onDismiss(() => { renderStatus(); statusCard.focusCard(); });
  statusCard.init({ problemShown: problemCard.shown });   // 큰 문장의 "아래 안내" 꼬리는 '문제' 카드가 보일 때만
  diagCopy.init({ report });         // [진단] 줄 모으기(진단 정보 복사 글) — 로그창은 logs.js appendLog가 채운다
  wireSetupCard();
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
  // 다운로드가 끝나면 필수 파일·모델 준비가 바뀌었을 수 있다 — 시작하기 카드를 다시 점검한다
  on("download_progress", (p) => { if (p && !p.running && (p.done || p.error)) scheduleSetupCheck(); });

  // DB 열기 실패(조사 A2 #16) — 사유(서버 문구)는 textContent로만
  const dbError = state && state.db_error ? tMsg(state, "db_error") : "";
  document.getElementById("mon-db-error").hidden = !dbError;
  document.getElementById("mon-db-error-reason").textContent = dbError ? t("사유: {0}", dbError) : "";

  setupStarted = Boolean(state && state.status && state.status.running);
  setupDismissed = readSetupClosed();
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

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비와 홈이 쓰는 저장값(목소리·음성 인식 사용 등)이 바뀌었을 수
 * 있어 시작하기 카드를 다시 점검하고 저장된 설정을 다시 읽는다. 이 탭에는 저장할 설정 키가 없다(collectConfig 없음). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  scheduleSetupCheck();
  refreshConfig();
}

// 서버 제어 REST 호출 — 실패를 콘솔에만 남기지 않고 System 로그창에 붉은 줄로 보고한다
// (진단 도구가 이미 켜져 있으니 관리 서버 자체의 요청 실패도 같은 창에서 보여야 한다).
/** 서버 제어 REST(POST)를 부르고 실패를 System 로그창에 붉은 줄로 남긴다. */
async function callServerApi(path, label) {
  try {
    await api.post(path);
  } catch (err) {
    report(t("[{0} 실패] {1}", label, tErr(err)), "log-error");
  }
}

// ── 시작하기 카드·시작 전 점검(보고서 U8) ───────────────────────────────────
// GET /api/setup-check — {essentials: {ok, total, missing[키]}, model: {ok, mode, name, problem(_i18n)},
// character: {ok, name, concept}, ready}. 저장된 설정 기준이다(미적용 폼 변경은 [설정 적용] 뒤에 반영된다).
/** 카드를 닫았다는 기억을 읽는다(막힌 환경이면 false). */
function readSetupClosed() {
  try { return window.localStorage.getItem(SETUP_CLOSED_KEY) === "1"; } catch (_) { return false; }
}

/** 카드를 닫았다는 기억을 남긴다(막힌 환경이면 이 세션만). */
function writeSetupClosed() {
  try { window.localStorage.setItem(SETUP_CLOSED_KEY, "1"); } catch (_) { /* 이 세션 동안만 닫힌다 */ }
}

/** 시작하기 카드의 이동 버튼(data-go)·[시작]·[✕]를 배선한다. */
function wireSetupCard() {
  const card = document.getElementById("mon-setup");
  card.addEventListener("click", (e) => {
    const go = e.target && e.target.closest && e.target.closest("button[data-go]");
    if (go) goTab(go.dataset.go);
  });
  document.getElementById("mon-setup-start").addEventListener("click", () => { if (!running) startServer(); });
  document.getElementById("mon-setup-close").addEventListener("click", () => {
    setupDismissed = true;
    writeSetupClosed();
    renderSetup();
  });
}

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

/** 필수 파일 키 목록을 표시 이름으로 이은 글(번역). */
function essentialNames(keys) {
  return (keys || []).map((k) => (ESSENTIAL_LABELS[k] ? t(ESSENTIAL_LABELS[k]) : k)).join(", ");
}

/** 점검 결과 → 단계별 {done, text}. 문구는 번역된 사람 말(서버 사유는 tMsg). */
function setupSteps(d) {
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const model = d.model || {};
  const ch = d.character || {};
  const filesDone = !(ess.missing || []).length;
  let modelText;
  if (model.ok) modelText = model.mode === "api" ? t("API 모델 {0} — 준비됨", model.name || "") : t("{0} — 준비됨", model.name || "");
  else if (model.mode === "api") modelText = t("{0} — LLM 탭에서 서비스·키·모델 ID를 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  else modelText = t("{0} — 라이브러리 탭 Gemma4_QAT에서 모델을 받은 뒤 LLM 탭에서 고르고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  const chText = ch.ok ? t("이름과 컨셉이 정해져 있습니다")
    : t("캐릭터 탭에서 이름과 컨셉을 정하고 [설정 적용]을 누르세요(서버를 켜기 전에 하는 편이 편합니다)");
  // API 모드는 그 모드에 필요한 것(감정분석 + 켠 기능의 엔진)만 센다(서버 readiness.required_essentials) — [전부 다운로드]는
  // 쓰지 않는 엔진까지 받으므로 빠진 항목만 받으라고 한다
  let filesText;
  if (model.mode === "api") {
    filesText = filesDone ? t("{0}/{1} 준비됨 (API 모드에 필요한 것만)", ess.ok, ess.total)
      : t("{0}/{1} 준비됨 — 빠진 것: {2}. 라이브러리 탭에서 그 항목만 받으세요 (API 모드에 필요한 것만)",
          ess.ok, ess.total, essentialNames(ess.missing));
  } else {
    filesText = filesDone ? t("{0}/{1} 준비됨", ess.ok, ess.total)
      : t("{0}/{1} 준비됨 — 빠진 것: {2}. 라이브러리 탭의 [전부 다운로드]로 받으세요", ess.ok, ess.total, essentialNames(ess.missing));
  }
  return {
    files: { done: filesDone, text: filesText },
    model: { done: Boolean(model.ok), text: modelText },
    character: { done: Boolean(ch.ok), text: chText },
    start: { done: false, text: d.ready ? t("준비가 끝났습니다 — [시작]을 누르세요. 모델을 올리는 데 수십 초 걸릴 수 있습니다")
      : t("①·② 준비가 끝나면 시작할 수 있습니다") },
  };
}

/** 시작하기 카드를 그린다 — 닫았거나 이번 세션에 서버를 이미 띄웠으면 숨긴다. 준비가 처음부터 끝나 있던 경우도 숨긴다. */
function renderSetup() {
  const card = document.getElementById("mon-setup");
  if (!card) return;
  const d = setupData;
  const complete = Boolean(d && d.ready && d.character && d.character.ok);
  if (d && !complete) setupIncompleteSeen = true;
  card.hidden = !d || setupDismissed || setupStarted || (complete && !setupIncompleteSeen);
  if (card.hidden) return;
  const steps = setupSteps(d);
  for (const [id, step] of Object.entries(steps)) {
    const row = document.getElementById(`mon-step-${id}`);
    const text = document.getElementById(`mon-step-${id}-text`);
    if (!row || !text) continue;
    row.classList.toggle("done", step.done);
    const mark = row.querySelector(".step-mark");
    if (mark) mark.textContent = step.done ? "✓" : mark.dataset.mark;
    text.textContent = step.text;
  }
  const start = document.getElementById("mon-setup-start");
  if (start) start.disabled = running;
}

/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 목록을 보여 묻는다. 캐릭터만 빠졌으면 묻지 않는다
 * (서버는 뜬다 — 카드가 따로 권한다). 점검 요청이 실패하면 묻지 않고 시작한다(점검이 시작을 막지 않게). */
async function startServer() {
  const d = await refreshSetup();
  if (d && !d.ready) {
    const ess = d.essentials || { ok: 0, total: 0, missing: [] };
    const lines = [t("아직 준비되지 않은 것이 있습니다 — 이대로 시작하면 실패할 수 있습니다.")];
    if ((ess.missing || []).length) {
      lines.push(t("· 필수 파일 {0}/{1} — 빠진 것: {2} (라이브러리 탭)", ess.ok, ess.total, essentialNames(ess.missing)));
    }
    if (d.model && !d.model.ok) lines.push(t("· 대화 모델: {0}", tMsg(d.model, "problem")));
    if (d.character && !d.character.ok) lines.push(t("· 캐릭터 이름·컨셉이 비어 있습니다 (캐릭터 탭)"));
    lines.push(t("그래도 시작할까요?"));
    if (!window.confirm(lines.join("\n"))) return;
  }
  callServerApi("/api/server/start", t("서버 시작"));
}

// ── 실행 정보(보고서 U20) ─────────────────────────────────────────────────────
// GET /api/server/runtime — {running, clients, client_list, model, context, mode, port_conflicts}. 늦게 온 옛 응답은 버린다.
/** 실행 정보를 다시 읽어 캐릭터 앱 연결 수·"접속:" 줄을 갱신한다. 실패는 조용히 넘긴다(곁가지). */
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

/** 실행 정보 — 캐릭터 앱 연결 수(부품 줄)와 "접속:" 기기 줄을 그린다. 서버가 꺼져 있으면 비운다(올라간 모델·컨텍스트 줄은 '기록·진단' 탭). */
function renderRuntime(d) {
  const up = Boolean(d && d.running);
  lastClients = up && Number.isInteger(d.clients) ? d.clients : null;
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  renderStatus();
}

// ── 접속 기기 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────────
// 이름·종류·접속 시간 문구는 client_list.js(기기 연결 탭과 같은 규칙)

/** "연결된 캐릭터 앱:" 줄 자리(처음엔 숨김) — 상태 카드(status_card.js)가 정보 줄 아래에 넣는다. 고정 문구뿐. */
function clientsRowHtml() {
  return `
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="mon-runtime"
        title="${t("서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름(없으면 주소)입니다. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>`;
}

let clientsSig = "";   // 지금 그려진 "접속:" 줄의 서명 — 같으면 DOM을 건드리지 않는다(5초 갱신이 떠 있는 풍선을 지우지 않게, gpu_meter.js와 같은 방식)

/** "연결된 캐릭터 앱: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만, data-user-text 칸에 넣는다(LAN 기기 이름이 HTML로
 * 해석되지 않게, 기본 화면 글 검사에서 빠지게 — 스펙 §9-1). 비면 행을 숨긴다.
 * 그릴 내용의 서명이 직전과 같으면 다시 만들지 않는다 — 5초 갱신마다 span을 갈아 끼우면 마우스를 올려 둔 풍선이 꺼진다. */
function renderClients(list) {
  const row = document.getElementById("mon-clients-row");
  const el = document.getElementById("mon-clients");
  if (!row || !el) return;
  const items = list.map((raw) => {
    const c = raw && typeof raw === "object" ? raw : {};
    return { name: clientDisplayName(c), title: `${clientKindLabel(c.kind)} · ${c.host || "-"} · ${connectedAgoText(c.age_sec)}` };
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

/** ws "status" 핸들러 — 상태 카드(큰 문장·버튼·부품 줄)·'문제' 카드·시작하기 카드를 다시 그린다. */
function applyStatus(s) {
  // 켜는 중(메인이 뜨기 전 — running은 첫 폴링 틱까지 거짓)도 [중지] — 정지 요청은 기동이 끝나기를 기다렸다가 멈춘다
  running = statusCard.active(s);
  lastStatus = s;
  problemCard.render(s.diagnosis);   // 구조화된 진단 — 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다)
  // 상태가 바뀌면 실행 정보(연결 수·접속 기기)를 곧바로 다시 읽는다 — 클라이언트 연결(out)도 본다(첫 앱이 붙으면 수를 다시 읽는다).
  // 메인 서버가 준비(수신 running(ready))까지 간 세션은 시작하기 카드를 끝낸다(다시 꺼도 이번 세션에는 띄우지 않는다)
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

/** 캐릭터 말투(LoRA) 파일 경로 → 표시 이름(파일 이름에서 .lora.gguf·.gguf를 뺀다). 비면 ""(없음). 다운로드 목록의 캐릭터 이름으로
 *  바꿔 보이는 것은 대화 모델 탭 단계(스펙 §4-1)에서 함께 한다. */
function loraName(path) {
  const file = String(path || "").split("\\").join("/").split("/").pop() || "";
  return file.replace(/\.lora\.gguf$/i, "").replace(/\.gguf$/i, "");
}

// ── 저장된 설정(읽기만 한다) ─────────────────────────────────────────────────
// 이 탭은 설정을 저장하지 않는다(collectConfig 없음) — 부팅 때 main.js가 applyConfig로 저장값을 주고, [설정 적용]이 성공하면 onSaved가
// GET /api/config로 다시 읽는다(미적용 폼 변경은 들어가지 않는다 — 부품 줄은 서버가 실제로 쓰는 저장값을 따른다).
/** 모듈 계약 — 부팅 때 저장된 설정(main.js). 홈이 쓰는 값을 기억하고 상태 카드를 다시 그린다. */
export function applyConfig(config) {
  rememberConfig(config);
  renderStatus();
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
  if (has("LORA_PATH")) savedCfg.lora = loraName(c.LORA_PATH);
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
}
