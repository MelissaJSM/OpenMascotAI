// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring.js
// 모니터링 탭 — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁)·로컬/API 모드 토글·저사양/원래대로 프리셋,
// System/LLM 로그창(복사·경고·오류만·세로 크기 조절), GPU 사용량 카드(부하 %), API 사용량 카드(API 모드에서만).
// 그 위로 상황별 카드 셋 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8),
// 최근 진단(로그의 [진단] 원인·해결 두 줄과 포트 충돌 고정 — U20·S4a 후속). 상태 카드 아래 줄은 실행 정보(클라이언트 연결 수·
// 올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 스펙 2026-10-13)과
// [진단 정보 복사](버전·OS·GPU·서비스·[진단]·포트 충돌·DB 요약, 비밀값·대화 원문 없음, 경로 속 사용자 폴더 이름은 <사용자>로 가림 — U19).
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다.
// W3(서버 기능 화면): [진단 정보 복사] 옆 [진단 묶음 저장](미리보기 창 → zip, monitoring/diag_bundle.js — 보고서 F12),
// 상태 카드 아래 줄의 자동 시작 두 칸과 System 로그 머리의 [진단 로그 파일](바로 저장, monitoring/panel_prefs.js — F11·D18),
// 맨 아래 "다른 기기에서 접속" 카드(허용 토글·주소는 [설정 적용], 접속 토큰은 바로 — monitoring/remote.js, 보안 S2 2단계).
// main.js가 init(state)·applyConfig·collectConfig·validateConfig·onSaved(result)를 부르고(설정 키는 다른 기기 접속 몫뿐)
// 다른 탭은 appendLog를 import해 System 로그창에 안내를 남긴다.
// EN: Monitoring tab — server start/stop/restart, status lamps, local/API mode toggle, low-VRAM presets, System/LLM log
//     panes (copy, problems-only filter, resizable), GPU usage (with load %), API usage. Above them: the DB-failure card,
//     the first-run "getting started" checklist (asks before [Start] when something is missing), pinned recent
//     diagnosis lines and port conflicts; runtime info (clients/model/context) and the "Connected:" device line,
//     "copy diagnostics" and "save diagnostics bundle" under the lamps, the auto-start toggles,
//     the diagnostic-log-file toggle and the "other devices" card.
//     main.js calls init(state), applyConfig/collectConfig/validateConfig (remote-access keys) and onSaved(result);
//     other tabs import appendLog.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../gpu_util.js";
import { notify } from "../notice.js";
import { maskUserPaths } from "../redact.js";
import { serviceState } from "../service_state.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
import * as panelPrefs from "./monitoring/panel_prefs.js";
import * as remote from "./monitoring/remote.js";
import { language, t, tErr, tMsg } from "../i18n.js";

// 상태 표시등(보고서 U4) — 서버 스냅샷 키·라벨·설명. 색만으로 말하지 않게 옆에 낱말(실행 중·준비 중·꺼짐·오류 등)을
// 붙이고 설명은 툴팁으로. "out"은 캐릭터 앱이 메인 서버에 붙어 있는지라 "클라이언트 연결"(연결됨/없음)로 부른다.
// 라벨·설명은 원문 — 그릴 때 t()
const LAMPS = [
  { key: "in", label: "수신", desc: "메인 서버 — 캐릭터 앱의 요청을 받습니다" }, // loc-key
  { key: "out", label: "클라이언트 연결", desc: "캐릭터 앱이 메인 서버에 연결돼 있는지" }, // loc-key
  { key: "llm", label: "LLM", desc: "대화 모델(이 PC의 llama-server 또는 외부 API)" }, // loc-key
  { key: "tts", label: "TTS", desc: "음성 합성" }, // loc-key
  { key: "asr", label: "음성인식", desc: "음성인식 (Qwen3-ASR)" }, // loc-key
  { key: "audio", label: "오디오", desc: "음성 파일 서버 — 합성한 소리를 캐릭터 앱에 보냅니다" }, // loc-key
];
// overall → 버튼 사양 (ServerStatusView.update_controls mapping 그대로). 라벨은 원문 — 그릴 때 t(spec.label)
const BTN_MAP = {
  "stopped":            { label: "시작",      startEnabled: true,  restartEnabled: false }, // loc-key
  "running(process)":   { label: "중지",      startEnabled: true,  restartEnabled: true }, // loc-key
  "running(booting)":   { label: "중지",      startEnabled: true,  restartEnabled: false }, // loc-key
  "running(ready)":     { label: "중지",      startEnabled: true,  restartEnabled: true }, // loc-key
  "restarting":         { label: "재시작중…", startEnabled: false, restartEnabled: false }, // loc-key
  "오류 발생":          { label: "시작",      startEnabled: true,  restartEnabled: false }, // loc-ignore — 서버 상태값 키(라벨 "시작"은 위 줄의 키)
};

let running = false;
let savedMode = "local";     // 저장된 LLM 프로바이더 모드(status.provider_mode)
let formMode = "local";      // LLM 탭 화면이 보여주는 모드(llm.js setProviderMode → oma:provider-mode-view)
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다
// 토글 강조는 폼 모드를 따른다 — 모델 ID 없이 처음 API로 바꿔 화면만 API인 동안(보고서 U6)이나 전환 저장이
// 400(base_url 등)으로 거부된 뒤에도 LLM 탭은 API 화면이므로 토글도 API로 보여야 탭 사이에 혼동이 없다.
// 저장 모드와 다르면 "(미적용)"을 붙여 아직 저장 전임을 알린다.
const MAX_LOG_LINES = 2000;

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

// API 사용량 카드(3차 스펙 §2-2) — API 모드에서만 보인다. 30초 주기 + 보이게 되는 순간 + 범위 토글에 새로고침.
let usageRange = "today";
let usageTimer = null;
let usageVisible = false;
let usageSeq = 0;            // 응답 순번 — 타이머 응답이 토글 뒤에 늦게 와서 다른 범위의 표를 덮지 않게 한다
const USAGE_REFRESH_MS = 30_000;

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

// ── 실행 정보·최근 진단(보고서 U19·U20) ──────────────────────────────────────
const RUNTIME_REFRESH_MS = 5000;  // 모니터링 탭이 보이는 동안 실행 정보(클라이언트 수·모델·포트 충돌) 조회 주기
const DIAG_KEEP = 12;             // 진단 정보에 실을 최근 [진단] 줄 수
let runtimeSeq = 0;
let runtimeTimer = null;
let portConflicts = [];           // /api/state·/api/server/runtime의 port_conflicts
let diagLines = [];               // 최근 [진단] 줄(System 로그, 최신이 끝) — 진단 정보 복사용
let diagPinned = { cause: "", fix: "", time: "" };   // 고정해 보일 마지막 원인·해결 두 줄
let diagDismissedSig = "";        // [✕]로 닫은 내용의 서명 — 새 진단이 오면 다시 보인다
let lastOverall = "";             // 직전 status의 "overall|in" — 바뀔 때만 실행 정보를 다시 읽는다

/** 표시등 하나의 HTML — 라벨 ■ 낱말(초기값 꺼짐). LLM은 옆에 실행 백엔드 라벨, 클라이언트 연결은 연결 수 자리를 둔다.
 * 문구는 고정 목록(LAMPS)뿐. */
function lampHtml(l) {
  return `<span class="lamp" id="lamp-${l.key}">${t(l.label)} <b id="st-${l.key}" class="st-stopped">■</b> ` +
    `<span id="st-${l.key}-word" class="lamp-word">${t(serviceState("stopped").word)}</span>` +
    (l.key === "llm" ? ` <span id="st-llm-backend" class="muted"></span>` : "") +
    (l.key === "out" ? ` <span id="st-out-count" class="lamp-word" title="${t("메인 서버에 붙어 있는 캐릭터 앱 수")}"></span>` : "") +
    `</span>`;
}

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

/** 탭 DOM을 조립하고 버튼·모드 토글·프리셋 이벤트·ws status/log/gpu/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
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
    <div class="card">
      <div class="row">
        <button id="mon-startstop">${t("시작")}</button>
        <button id="mon-restart" disabled>${t("재시작")}</button>
        <div class="seg" id="mon-mode" title="${t("로컬: 이 PC의 llama-server. API: 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)")}">
          <button id="mon-mode-local" class="active">${t("로컬")}</button>
          <button id="mon-mode-api">API</button>
        </div>
        <span id="mon-vram-presets" hidden>
          <button id="mon-low-vram" title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="mon-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 설정 적용을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
      <div class="row mon-lamps">${LAMPS.map(lampHtml).join("")}</div>
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span><span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="muted mon-runtime"
        title="${t("메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>
      ${panelPrefs.autostartRowHtml()}
    </div>
    <div class="card" id="mon-diag" hidden>
      <div class="row card-head"><h3>${t("최근 진단")}</h3><span id="mon-diag-time" class="muted"></span><span class="spacer"></span>
        <button id="mon-diag-close" title="${t("새 진단이 나올 때까지 숨깁니다")}" aria-label="${t("새 진단이 나올 때까지 숨깁니다")}">✕</button></div>
      <div id="mon-diag-lines"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
        ${panelPrefs.diagLogToggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
      <div id="mon-gpu-body"></div>
    </div>
    <div class="card" id="mon-usage" hidden>
      <div class="row card-head"><h3>${t("API 사용량")}</h3>
        <div class="seg" id="mon-usage-range">
          <button data-range="today" class="active">${t("오늘")}</button>
          <button data-range="month">${t("이달")}</button>
        </div>
      </div>
      <div class="mon-usage-scroll">
        <table id="mon-usage-table">
          <thead><tr><th>${t("모델")}</th><th>${t("입력")}</th><th>${t("출력")}</th><th>${t("캐시 읽기")}</th><th>${t("캐시 쓰기")}</th><th>${t("호출")}</th><th>${t("추정")}</th></tr></thead>
          <tbody id="mon-usage-body"></tbody>
        </table>
      </div>
      <div id="mon-usage-guard" class="muted"></div>
    </div>
    ${remote.cardHtml()}`;

  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
    btn.addEventListener("click", () => {
      usageRange = btn.dataset.range === "month" ? "month" : "today";
      for (const b of document.querySelectorAll("#mon-usage-range button")) {
        b.classList.toggle("active", b === btn);
      }
      refreshUsage();
    });
  }
  if (usageTimer === null) {
    // 창이 가려져 있으면(document.hidden) 쉬고, 다시 보이면 바로 1회(보고서 U16)
    usageTimer = setInterval(() => { if (document.hidden) return; if (usageVisible) refreshUsage(); }, USAGE_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (!document.hidden && usageVisible) refreshUsage(); });
  }
  // 탭 표시 시 즉시 1회(스펙 §2-4) — main.js가 탭 전환마다 쏜다. 실행 정보·준비 점검도 이때 다시 읽는다
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "monitoring") return;
    if (usageVisible) refreshUsage();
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
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(확인창·저장·재시작은 그쪽).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 저장 모드와 LLM 탭 화면이 어긋난 상태(모델 ID 없이 처음 API로 바꿔
  // 화면만 API인 동안 등, 보고서 U6)에서 저장 모드 버튼을 눌러 화면만 되돌리는 경로가 필요하다. 판정은 main.js가 한다.
  for (const mode of ["local", "api"]) {
    document.getElementById(`mon-mode-${mode}`).addEventListener("click", () => {
      window.dispatchEvent(new CustomEvent("oma:set-provider-mode", { detail: { mode } }));
    });
  }
  // 저사양 프리셋(스펙 4차 §2) — 보조 모델만 CPU/끄기로. 폼만 바꾸고 저장·재시작은 기존 "설정 적용"에 맡긴다.
  // 탭끼리는 import하지 않으므로 window 이벤트로 넘기고, 동기 디스패치라 detail.changed를 핸들러가 채운다.
  // dryRun으로 먼저 "바뀔 게 있나"를 세어 이미 저사양이면 확인창 없이 로그만 남긴다. llm.js도 같은 이벤트를
  // 구독해(dryRun이 아니면) 예상 VRAM을 다시 조회한다 — 이름·detail 계약을 바꾸면 그쪽도 함께 봐야 한다.
  // TTS는 GPU일 때만 CPU로 바꾸고 꺼짐은 그대로 둔다(ttsfilter.js가 판정) — 문구도 그 취지.
  // 실제 디스패치의 detail.prev에 각 탭이 "바꾸기 직전 값"을 넣어 주면(§2-4) localStorage에 합쳐 둔다.
  document.getElementById("mon-low-vram").addEventListener("click", () => {
    const probe = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: true, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)") });
      return;
    }
    if (!window.confirm(t("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    appendLog({ channel: "system", css: "log-info", message: t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다") });
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 확인창 → 실제 디스패치 순서이고, 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("mon-vram-restore").addEventListener("click", () => {
    const saved = readLowVramPrev();
    const values = Object.assign({}, saved || VRAM_RESTORE_DEFAULTS);
    const probe = new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: true, values, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: t("이미 원래 설정입니다") });
      return;
    }
    if (!window.confirm(t("TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    appendLog({ channel: "system", css: "log-info", message: t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다") });
    clearLowVramPrev();
  });
  document.getElementById("mon-sys-clear").addEventListener("click", () => clearPane("log-system"));
  document.getElementById("mon-llm-clear").addEventListener("click", () => clearPane("log-llm"));
  // 로그창 도구(보고서 U19) — 경고·오류만(정보 줄 숨김, 지우지 않는다)·복사(보이는 줄만)
  document.getElementById("mon-sys-problems").addEventListener("change", (e) => {
    const pane = document.getElementById("log-system");
    pane.classList.toggle("only-problems", e.target.checked);
    pane.scrollTop = pane.scrollHeight;
  });
  document.getElementById("mon-sys-copy").addEventListener("click", () => copyPane("log-system"));
  document.getElementById("mon-llm-copy").addEventListener("click", () => copyPane("log-llm"));
  document.getElementById("mon-diag-copy").addEventListener("click", copyDiagnostics);
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  panelPrefs.init({ report });       // 자동 시작 두 칸·진단 로그 파일(바로 저장)
  remote.init({ report });           // 다른 기기에서 접속 — 토글·주소는 [설정 적용], 접속 토큰은 바로
  document.getElementById("mon-diag-close").addEventListener("click", () => {
    diagDismissedSig = diagSignature();
    renderDiagnosis();
  });
  wireSetupCard();
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));
  window.addEventListener("oma:provider-mode-view", (e) => {
    formMode = e.detail.mode === "api" ? "api" : "local";
    formModeKnown = true;
    renderModeToggle();
  });

  on("status", applyStatus);
  on("log", appendLog);
  on("log", trackDiagnosis);         // [진단] 줄을 따로 모은다(고정 표시·진단 정보) — appendLog는 그대로 로그창만 채운다
  on("gpu", onGpuTick);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);
  on("reconnect", resetDiagnosis);   // [진단] 줄도 재생분으로 다시 모인다
  // 다운로드가 끝나면 필수 파일·모델 준비가 바뀌었을 수 있다 — 시작하기 카드를 다시 점검한다
  on("download_progress", (p) => { if (p && !p.running && (p.done || p.error)) scheduleSetupCheck(); });

  // DB 열기 실패(조사 A2 #16) — 사유(서버 문구)는 textContent로만
  const dbError = state && state.db_error ? tMsg(state, "db_error") : "";
  document.getElementById("mon-db-error").hidden = !dbError;
  document.getElementById("mon-db-error-reason").textContent = dbError ? t("사유: {0}", dbError) : "";

  setupStarted = Boolean(state && state.status && state.status.running);
  setupDismissed = readSetupClosed();
  portConflicts = (state && Array.isArray(state.port_conflicts)) ? state.port_conflicts : [];
  applyStatus(state.status);
  onGpuTick(state.gpu);              // 첫 ws 틱(1초)까지 빈 카드로 두지 않는다
  renderDiagnosis();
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

/** 사이드바 탭 name으로 옮긴다(탭 버튼 클릭과 같다 — 탭 모듈끼리는 import하지 않는다). */
function goTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  if (btn) btn.click();
}

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비가 바뀌었을 수 있어 시작하기 카드를 다시 점검하고,
 * 저장한 바인드 주소를 다른 기기 접속 카드의 새 기준으로 삼는다. */
export function onSaved(result) {
  if (result && result.ok) scheduleSetupCheck();
  remote.onSaved(result);
}

/** 모듈 계약 — 설정 로드 값 중 이 탭 몫(다른 기기 접속 허용·두 바인드 주소·접속 토큰 상태)을 카드에 반영한다(있는 키만). */
export function applyConfig(data) {
  remote.applyConfig(data);
}

/** 모듈 계약 — 이 탭의 저장 키(ALLOW_REMOTE·MAIN_SERVER_HOST·AUDIO_SERVER_HOST). 접속 토큰은 싣지 않는다. 순수 읽기. */
export function collectConfig() {
  return remote.collect();
}

/** 모듈 계약 — 적용 전 검사(바꾼 바인드 주소가 주소 모양인가). 문제면 [{message, reveal}]. */
export function validateConfig() {
  return remote.validate();
}

/** 로그창 하나를 비운다. */
function clearPane(id) {
  const pane = document.getElementById(id);
  if (pane) pane.innerHTML = "";
}

/** System·LLM 로그창을 모두 비운다(재연결 시 재생 버퍼 중복 방지). */
function clearLogPanes() {
  clearPane("log-system");
  clearPane("log-llm");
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
/** 실행 정보를 다시 읽어 상태 카드 아래 줄·클라이언트 수·포트 충돌을 갱신한다. 실패는 조용히 넘긴다(곁가지). */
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

/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")·클라이언트 연결 수·"접속:" 기기 줄·포트 충돌을 그린다. 서버가 꺼져 있으면 줄을 비운다. */
function renderRuntime(d) {
  const line = document.getElementById("mon-runtime");
  const count = document.getElementById("st-out-count");
  const up = Boolean(d && d.running);
  if (line) {
    const parts = [];
    if (up && d.model) parts.push(t("모델: {0}", d.model));
    if (up && d.context) parts.push(t("컨텍스트 {0} 토큰", fmtInt(d.context)));
    line.textContent = parts.join(" · ");
  }
  if (count) count.textContent = up && d.clients !== null && d.clients !== undefined ? `(${d.clients})` : "";
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  portConflicts = (d && Array.isArray(d.port_conflicts)) ? d.port_conflicts : [];
  renderDiagnosis();
}

// ── 접속 기기 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────────
/** 접속 시간 문구 — age_sec(초)를 방금/N분 전/N시간 전/N일 전으로. */
function connectedAgoText(sec) {
  const s = Math.max(0, Number(sec) || 0);
  if (s < 60) return t("방금 접속");
  if (s < 3600) return t("{0}분 전 접속", Math.floor(s / 60));
  if (s < 86400) return t("{0}시간 전 접속", Math.floor(s / 3600));
  return t("{0}일 전 접속", Math.floor(s / 86400));
}

/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 글래스, 그 밖은 알 수 없는 기기. */
function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("글래스");
  return t("알 수 없는 기기");
}

/** 표시 이름 — 기기가 보낸 이름, 없으면 글래스는 "글래스"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(renderClients가 정규화). */
function clientDisplayName(c) {
  let name = (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("글래스") : (c.host || t("알 수 없는 기기"));
  if (c.local) name += ` (${t("이 컴퓨터")})`;
  return name;
}

let clientsSig = "";   // 지금 그려진 "접속:" 줄의 서명 — 같으면 DOM을 건드리지 않는다(5초 갱신이 떠 있는 풍선을 지우지 않게, gpuSig와 같은 방식)

/** "접속: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만 넣는다(LAN 기기 이름이 HTML로 해석되지 않게). 비면 행을 숨긴다.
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
  el.append(document.createTextNode(t("접속:") + " "));
  items.forEach((it, i) => {
    if (i > 0) el.append(document.createTextNode(" · "));
    const item = document.createElement("span");
    item.className = "mon-client";
    item.textContent = it.name;
    item.setAttribute("title", it.title);
    el.append(item);
  });
  row.hidden = false;
}

// ── 최근 진단(보고서 U20)·진단 정보 복사(U19) ────────────────────────────────
// 서버 로그의 "[진단] 원인:"·"[진단] 해결:" 줄을 모아 마지막 원인·해결 두 줄을 고정해 보인다(근거 줄은 진단 정보에만).
/** ws "log" 두 번째 핸들러 — System 채널의 [진단] 줄을 모은다. 로그창 표시는 appendLog가 따로 한다. */
function trackDiagnosis(p) {
  if (!p || p.channel === "llm" || typeof p.message !== "string" || !p.message.includes("[진단]")) return; // loc-ignore — 서버 로그 원문 비교
  diagLines.push(p.message);
  if (diagLines.length > DIAG_KEEP) diagLines.splice(0, diagLines.length - DIAG_KEEP);
  const time = (p.message.match(/^\[(\d{2}:\d{2}:\d{2})\]/) || [])[1] || "";
  if (p.message.includes("[진단] 원인")) diagPinned = { cause: p.message, fix: "", time }; // loc-ignore — 서버 로그 원문 비교
  else if (p.message.includes("[진단] 해결") && diagPinned.cause) diagPinned.fix = p.message; // loc-ignore — 서버 로그 원문 비교
  renderDiagnosis();
}

/** 재연결 — 서버가 로그를 다시 보내므로 모은 [진단] 줄을 비운다(같은 줄이 두 번 쌓이지 않게). */
function resetDiagnosis() {
  diagLines = [];
  diagPinned = { cause: "", fix: "", time: "" };
  renderDiagnosis();
}

/** 지금 보일 진단 내용의 서명 — [✕]로 닫은 것과 같으면 숨긴다(새 진단·새 포트 충돌이 오면 다시 보인다). */
function diagSignature() {
  return [diagPinned.cause, diagPinned.fix, ...portConflicts.map((c) => c.text)].filter(Boolean).join("\n");
}

/** 최근 진단 카드 — 원인·해결 두 줄과 포트 충돌(남의 프로그램 이름·PID)을 textContent로 그린다. 없거나 닫았으면 숨긴다. */
function renderDiagnosis() {
  const card = document.getElementById("mon-diag");
  const box = document.getElementById("mon-diag-lines");
  if (!card || !box) return;
  const sig = diagSignature();
  card.hidden = !sig || sig === diagDismissedSig;
  if (card.hidden) return;
  box.replaceChildren();
  for (const text of [diagPinned.cause, diagPinned.fix]) {
    if (!text) continue;
    const div = document.createElement("div");
    div.className = "diag-line";
    // "[시각][로거][레벨] " 머리는 떼고 "[진단] …"부터 보인다(시각은 카드 제목 옆). 원문 전체는 툴팁·진단 정보에
    const at = text.indexOf("[진단]"); // loc-ignore — 서버 로그 원문 비교
    div.textContent = at > 0 ? text.slice(at) : text;
    div.title = text;
    box.appendChild(div);
  }
  for (const c of portConflicts) {
    const div = document.createElement("div");
    div.className = "diag-line diag-port";
    div.textContent = tMsg(c, "text");
    box.appendChild(div);
  }
  document.getElementById("mon-diag-time").textContent = diagPinned.time;
}

/** 클립보드에 글을 넣는다 — navigator.clipboard가 막혀 있으면 숨긴 textarea + execCommand로. 둘 다 실패하면 던진다. */
async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return;
  } catch (_) { /* 아래 대체 경로 */ }
  const ta = document.createElement("textarea");
  ta.value = text;
  ta.style.position = "fixed";
  ta.style.opacity = "0";
  document.body.appendChild(ta);
  ta.select();
  const ok = document.execCommand("copy");
  ta.remove();
  if (!ok) throw new Error(t("클립보드에 넣지 못했습니다"));
}

/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
async function copyPane(id) {
  const pane = document.getElementById(id);
  if (!pane) return;
  const lines = Array.from(pane.children).filter((div) => div.offsetParent !== null || !pane.classList.contains("only-problems"))
    .map((div) => div.textContent);
  if (!lines.length) { report(t("복사할 로그가 없습니다"), "log-warning"); return; }
  try {
    await copyText(lines.join("\n"));
    report(t("로그 {0}줄을 복사했습니다", lines.length), "log-success");
  } catch (err) {
    report(t("로그를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음). */
async function copyDiagnostics() {
  const btn = document.getElementById("mon-diag-copy");
  btn.disabled = true;
  try {
    const [state, setup, runtime] = await Promise.all([
      api.get("/api/state"),
      api.get("/api/setup-check").catch(() => null),
      api.get("/api/server/runtime").catch(() => null),
    ]);
    await copyText(diagnosticsText(state, setup, runtime));
    report(t("진단 정보를 복사했습니다 — 문의할 때 붙여 넣으세요(API 키·대화 내용은 들어 있지 않습니다)"), "log-success");
  } catch (err) {
    report(t("진단 정보를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    btn.disabled = false;
  }
}

/**
 * 진단 정보 글 — 버전·OS·서버/서비스 상태·백엔드·실행 정보·llama.cpp 빌드·GPU·필수 파일·대화 모델·DB·포트 충돌·업데이트·
 * 최근 [진단] 줄. 상태 API 값만 쓴다 — API 키(상태에 없다)·대화 원문(LLM 로그)은 넣지 않는다. 경로 속 사용자 폴더 이름
 * (C:\Users\이름·/home/이름 — [진단] 줄의 모델 경로·예외 근거에 실린다)은 redact.maskUserPaths로 가린다(W2 검토 후속).
 */
function diagnosticsText(state, setup, runtime) {
  const s = (state && state.status) || {};
  const b = s.llm_backend || {};
  const builds = (state && state.llama_installed_builds) || {};
  const gpus = ((state && state.gpu && state.gpu.list) || []).map((g) => {
    const load = g.gpu_load === null || g.gpu_load === undefined ? "—" : `${Math.round(g.gpu_load)}%`;
    const used = g.gpu_used === null || g.gpu_used === undefined ? "?" : `${g.gpu_used}MB`;
    return t("{0} — 사용 {1} · 부하 {2}", gpuLabel(g), used, load);
  });
  const conflicts = ((state && state.port_conflicts) || []).map((c) => tMsg(c, "text"));
  const upd = (state && state.update) || {};
  const lines = [
    t("[OpenMascotAI 진단 정보] {0}", new Date().toLocaleString()),
    t("버전: {0} · OS: {1} · CPU 코어: {2} · 패널 언어: {3}", (state && state.version) || "?", (state && state.platform) || "?",
      (state && state.cpu_count) || "?", language()),
    t("서버: {0} · 모드: {1}", s.overall || "?", s.provider_mode || "?"),
    t("서비스: {0}", LAMPS.map((l) => `${l.key}=${s[l.key] || "-"}`).join(", ")),
    t("LLM 백엔드: {0}", b.active ? `${tMsg(b, "label")}${b.reason ? ` (${tMsg(b, "reason")})` : ""}` : "-"),
    runtime && runtime.running
      ? t("실행 정보: 클라이언트 {0} · 모델 {1} · 컨텍스트 {2}", runtime.clients ?? "?", runtime.model || "-", runtime.context ?? "-")
      : t("실행 정보: 서버 꺼짐"),
    t("llama.cpp: Vulkan {0} · CUDA {1}", builds.vulkan || "-",
      builds.cuda ? `${builds.cuda_version || ""} ${builds.cuda}`.trim() : "-"),
    t("GPU: {0}", gpus.length ? gpus.join(" | ") : (tMsg(state && state.gpu, "error") || "-")),
  ];
  if (setup) {
    const ess = setup.essentials || {};
    lines.push(t("필수 파일: {0}/{1}{2}", ess.ok ?? "?", ess.total ?? "?",
                 (ess.missing || []).length ? " — " + t("빠진 것: {0}", essentialNames(ess.missing)) : ""));
    const m = setup.model || {};
    lines.push(t("대화 모델({0}): {1}", m.mode || "?", m.ok ? (m.name || "-") : tMsg(m, "problem")));
  }
  lines.push(t("DB: {0}", state && state.db_error ? tMsg(state, "db_error") : t("정상")));
  lines.push(t("포트 충돌: {0}", conflicts.length ? conflicts.join(" / ") : t("없음")));
  lines.push(t("업데이트: 현재 {0} · 최신 {1}", upd.current || "?", upd.latest || "-"));
  lines.push(t("최근 [진단] 줄:"));
  if (diagLines.length) lines.push(...diagLines.map((line) => "  " + line));
  else lines.push("  " + t("(없음)"));
  return maskUserPaths(lines.join("\n"), t("<사용자>"));
}

/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·모드 토글·API 사용량 카드 표시·LLM 백엔드 라벨을 갱신한다. */
function applyStatus(s) {
  running = s.running;
  // 상태가 바뀌면 실행 정보(클라이언트 수·모델·포트 충돌)를 곧바로 다시 읽는다. 메인 서버가 준비(수신 running(ready))까지
  // 간 세션은 시작하기 카드를 끝낸다(다시 꺼도 이번 세션에는 띄우지 않는다)
  const phase = `${s.overall}|${s.in}`;
  if (phase !== lastOverall) {
    lastOverall = phase;
    refreshRuntime();
  }
  if (s.in === "running(ready)") setupStarted = true;
  renderSetup();
  const spec = BTN_MAP[s.overall] || BTN_MAP["stopped"];
  const btn = document.getElementById("mon-startstop");
  btn.textContent = t(spec.label);
  btn.disabled = !spec.startEnabled;
  document.getElementById("mon-restart").disabled = !spec.restartEnabled;
  for (const lamp of LAMPS) {
    const b = document.getElementById(`st-${lamp.key}`);
    if (!b) continue;
    // error_hint면 정지 전이라도 수신·클라이언트 연결을 오류로 (mark_error_hint 재현)
    const raw = (s.error_hint && (lamp.key === "in" || lamp.key === "out")) ? "error" : s[lamp.key];
    const info = serviceState(raw, lamp.key === "out");
    const word = t(info.word);
    b.className = info.cls;
    const wordEl = document.getElementById(`st-${lamp.key}-word`);
    if (wordEl) wordEl.textContent = word;
    const box = document.getElementById(`lamp-${lamp.key}`);
    if (box) box.title = `${t(lamp.desc)} — ${word}`;
  }

  // 실행 중인 LLM 백엔드 라벨 (스펙 2026-09-07 §5-3).
  // 여기는 한 줄짜리 상태 표시라 사용자가 할 일이 있는 사유만 붙인다 — 폴백은 CUDA로
  // 뜨려다 실패했다는 뜻이라 알려야 하고, 나머지(설정·자동·CUDA 미설치·이 OS는 Vulkan만
  // 지원·선택 GPU 없음)는 정상 동작의 설명일 뿐이라 "CUDA를 깔라"는 재촉으로 읽힌다.
  // LLM 탭에도 같은 취지의 억제 규칙이 있다 (Ui/web/js/tabs/llm.js applyBackendStatus —
  // 탭끼리는 서로 import하지 않으므로 각 파일이 자기 목록을 갖는다).
  // 프로바이더 모드 토글 — 저장 모드는 status에서, 강조는 폼 모드에서(renderModeToggle)
  savedMode = s.provider_mode === "api" ? "api" : "local";
  // 첫 프레임 시드(§2-4): 모니터링 탭이 LLM 탭보다 먼저 init되어 oma:provider-mode-view가 아직 오지 않았다.
  // 그 전까지는 저장 모드를 폼 모드로 본다(이벤트가 오면 그쪽이 이긴다 — 이후 status 프레임은 덮지 않는다).
  if (!formModeKnown) formMode = savedMode;
  renderModeToggle();

  // API 사용량 카드 — 저장 모드가 API일 때만. 방금 보이게 됐으면 30초를 기다리지 않고 바로 채운다.
  const apiMode = s.provider_mode === "api";
  const usageCard = document.getElementById("mon-usage");
  if (usageCard) usageCard.hidden = !apiMode;
  if (!usageVisible && apiMode) refreshUsage();
  usageVisible = apiMode;

  const lb = document.getElementById("st-llm-backend");
  if (!lb) return;
  const b = s.llm_backend;
  // API 모드는 error여도 라벨을 보인다 — 사유(키 없음·인증 실패·도달 불가)가 곧 힌트다
  if (b && b.active === "api") {
    lb.textContent = tMsg(b, "label") + (b.reason && s.llm === "error" ? ` · ${tMsg(b, "reason")}` : "");
    return;
  }
  const showReason = Boolean(b && b.reason && b.reason.startsWith("CUDA 실패로 폴백")); // loc-ignore — 서버 원문 비교
  lb.textContent = (b && b.active && s.llm !== "stopped" && s.llm !== "error")
    ? `${tMsg(b, "label")}${showReason ? " · " + tMsg(b, "reason") : ""}`
    : "";
}

// 토글 강조 = 폼 모드. 저장 모드와 다르면 그 버튼에 "(미적용)"을 붙인다(설정 적용을 누르면 사라진다).
// 저사양·원래대로 묶음도 같은 기준(폼 모드가 API)으로만 보인다(§2-4).
/** 로컬/API 토글 강조를 폼 모드로 맞추고 저장 모드와 다르면 "(미적용)"을 붙인다. 프리셋 묶음 표시 여부도 여기서. */
function renderModeToggle() {
  const presets = document.getElementById("mon-vram-presets");
  if (presets) presets.hidden = formMode !== "api";
  for (const mode of ["local", "api"]) {
    const btn = document.getElementById(`mon-mode-${mode}`);
    if (!btn) continue;
    const active = formMode === mode;
    btn.classList.toggle("active", active);
    btn.classList.toggle("pending", active && formMode !== savedMode);
    btn.dataset.pendingLabel = t(" (미적용)");   // style.css .seg button.pending::after가 attr()로 읽는다
    btn.title = (active && formMode !== savedMode)
      ? t("아직 저장되지 않은 선택입니다 — 설정 적용을 누르면 반영됩니다") : "";
  }
}

// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다(선택 슬롯 세 탭도 2026-09-11부터 같은 방식).
// 표기 규칙(usageText)·목록 서명(listSignature)은 gpu_util이 소유한다.
let gpuSig = "";     // 지금 그려진 GPU 구성의 서명 — 바뀔 때만 행을 다시 만든다

// ws "gpu" 이벤트(1초 주기) + init의 state.gpu
/** ws "gpu" 핸들러(1초) — 구성 서명이 바뀌면 행을 다시 짓고, 평소엔 막대·문구만 갱신한다. */
function onGpuTick(payload) {
  const body = document.getElementById("mon-gpu-body");
  if (!body) return;
  const list = (payload && payload.list) || [];
  const error = tMsg(payload, "error") || "";      // Vulkan 조회 실패 사유(error_i18n)

  // 1초마다 DOM을 통째로 새로 만들면 progress가 매 틱 깜빡인다 — 구성이 바뀐
  // 틱에서만 행을 다시 짓고, 평소에는 막대 값과 문구만 갱신한다.
  const sig = list.length ? listSignature(list) : `none:${error}`;
  if (sig !== gpuSig) {
    gpuSig = sig;
    buildGpuRows(body, list, error);
  }

  list.forEach((info, i) => {
    const bar = document.getElementById(`mon-gpu-bar-${i}`);
    const pct = document.getElementById(`mon-gpu-pct-${i}`);
    if (!bar || !pct) return;
    const value = usagePercent(info);
    bar.value = value === null ? 0 : value;    // 사용량 미지원이면 빈 막대
    pct.textContent = usageText(info);
    // 부하(보고서 U20) — gpu_load(0~100), 측정할 수 없는 GPU·플랫폼은 null이라 "—"
    const load = document.getElementById(`mon-gpu-load-${i}`);
    if (load) {
      const v = info.gpu_load;
      load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
    }
  });
}

// GPU 이름/오류 문구는 드라이버가 주는 값이라 textContent로만 넣는다(HTML 주입 차단).
/** GPU 사용량 카드의 행(이름·비율·progress)을 새로 만든다. 목록이 비면 사유 문구만. */
function buildGpuRows(body, list, error) {
  body.replaceChildren();
  if (!list.length) {
    // GPU가 없는 것과 Vulkan 조회가 실패한 것을 사유로 구분해 보여준다
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패");
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";

    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.textContent = gpuLabel(info);         // 이름 (용량MB) + 내장 그래픽이면 "(내장)"
    const load = document.createElement("span");
    load.className = "muted";
    load.id = `mon-gpu-load-${i}`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, load, pct);

    const bar = document.createElement("progress");
    bar.id = `mon-gpu-bar-${i}`;
    bar.max = 100;
    bar.value = 0;

    row.append(head, bar);
    body.appendChild(row);
  });
}

// ── API 사용량 카드 ─────────────────────────────────────────────────────────
// GET /api/usage?range=today|month — (프리셋, 모델, 용도)별 행을 모델 행(합계) 아래 용도별 행(접힘)으로 그린다.
// 모델명·프리셋은 서버 값이라 전부 createElement/textContent로만 넣는다(HTML 주입 차단).
// 사유·용도 라벨은 원문(모듈 최상위 상수는 표 로드 전에 평가된다) — 쓰는 곳에서 t()
const GUARD_REASONS = { hourly_limit: "시간당 호출 상한", daily_budget: "오늘 토큰 예산 소진" }; // loc-key
// 용도(Core/llm/providers/base.py PURPOSE_*) 한글 라벨 — 모르는 값은 원문
const PURPOSE_LABELS = {
  chat: "채팅", jarvis: "자비스", observe: "관찰", observe_speak: "관찰 발화", observe_lookup: "관찰 lookup", // loc-key
  notification: "알림", memory: "기억 추출", // loc-key
};

/** 정수를 천 단위 구분 문자열로. */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
/** 추정 금액을 달러 소수 4자리로. null이면 단가 미설정 문구. */
function fmtUsd(v) { return (v === null || v === undefined) ? t("단가 미설정") : `$${Number(v).toFixed(4)}`; }

/** td(또는 tag) 요소 하나를 textContent로 만든다. */
function cell(text, tag = "td") {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}

/** 사용량 표의 행(tr) — 라벨·입력·출력·캐시 읽기·캐시 쓰기·호출·추정. 캐시 쓰기는 추정 금액에 들어가는 몫이라 따로 보인다(S2 후속). */
function usageRow(cls, label, sums, usd) {
  const tr = document.createElement("tr");
  tr.className = cls;
  tr.append(cell(label), cell(fmtInt(sums.prompt_tokens)), cell(fmtInt(sums.completion_tokens)),
            cell(fmtInt(sums.cache_read_tokens)), cell(fmtInt(sums.cache_write_tokens)), cell(fmtInt(sums.calls)),
            cell(fmtUsd(usd)));
  return tr;
}

// 여러 행의 토큰·호출 합계 + 추정 금액 합(하나라도 null이면 null — 부분 합은 과소 추정이라 보이지 않는다)
/** 여러 행의 토큰·호출 합계와 추정 금액 합(하나라도 null이면 null). */
function sumRows(rows) {
  const sums = { prompt_tokens: 0, completion_tokens: 0, cache_read_tokens: 0, cache_write_tokens: 0, calls: 0 };
  let usd = 0;
  for (const r of rows) {
    for (const k of Object.keys(sums)) sums[k] += Number(r[k] || 0);
    if (usd !== null) usd = (r.estimated_usd === null || r.estimated_usd === undefined) ? null : usd + Number(r.estimated_usd);
  }
  return { sums, usd };
}

/** GET /api/usage?range=today|month로 사용량 표와 관찰 가드 문구를 갱신한다. 늦게 온 옛 응답은 버린다. */
async function refreshUsage() {
  const body = document.getElementById("mon-usage-body");
  const guard = document.getElementById("mon-usage-guard");
  if (!body || !guard) return;
  const seq = ++usageSeq;
  let data;
  try {
    data = await api.get(`/api/usage?range=${usageRange}`);
  } catch (err) {
    if (seq !== usageSeq) return;
    guard.textContent = t("사용량 조회 실패: {0}", tErr(err));
    return;
  }
  if (seq !== usageSeq) return;    // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  renderUsageRows(body, data.rows || [], data.totals || {}, data.cost || {});
  guard.textContent = guardText(data.observe_guard);
}

/** (프리셋, 모델)별 합계 행 + 접힌 용도별 행 + 총합 행을 tbody에 그린다. */
function renderUsageRows(body, rows, totals, cost) {
  body.replaceChildren();
  if (!rows.length) {
    const tr = document.createElement("tr");
    const td = cell(t("기록 없음"));
    td.colSpan = 7;
    td.className = "muted";
    tr.appendChild(td);
    body.appendChild(tr);
    return;
  }
  // (preset, model)로 묶는다 — 서버가 preset, model, purpose 순으로 정렬해 주므로 순서는 그대로
  const groups = new Map();
  for (const r of rows) {
    const key = `${r.preset}/${r.model}`;
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(r);
  }
  for (const [, group] of groups) {
    const { sums, usd } = sumRows(group);
    const modelRow = usageRow("mon-usage-model", `${group[0].model} (${group[0].preset})`, sums, usd);
    modelRow.style.cursor = "pointer";
    modelRow.title = t("클릭하면 용도별로 펼칩니다");
    // 키보드로도 펼친다(보고서 U14) — Tab으로 와서 Enter·Space
    modelRow.tabIndex = 0;
    modelRow.setAttribute("role", "button");
    modelRow.setAttribute("aria-expanded", "false");
    const detail = group.map((r) => {
      const tr = usageRow("mon-usage-purpose", PURPOSE_LABELS[r.purpose] ? t(PURPOSE_LABELS[r.purpose]) : r.purpose, r, r.estimated_usd);
      tr.hidden = true;
      return tr;
    });
    /** 용도별 행을 펼치거나 접는다. */
    const toggle = () => {
      for (const tr of detail) tr.hidden = !tr.hidden;
      modelRow.setAttribute("aria-expanded", String(!detail[0].hidden));
    };
    modelRow.addEventListener("click", toggle);
    modelRow.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") { e.preventDefault(); toggle(); }
    });
    body.append(modelRow, ...detail);
  }
  body.appendChild(usageRow("mon-usage-total", t("총합"), totals, cost.estimated_usd));
}

// observe_guard: null = 메인 서버 꺼짐·/hb/state 미응답(기동 중)·로컬 모드, paused면 사유, 아니면 시간당·오늘 사용량
/** observe_guard 객체를 한 줄 문구로 — 없음 / 정지(사유) / 정상(시간당·오늘 사용량). */
function guardText(g) {
  if (!g) return t("관찰 가드: 서버 꺼짐 또는 준비 중");
  if (g.paused) return t("⏸️ 관찰 정지 — {0}", GUARD_REASONS[g.reason] ? t(GUARD_REASONS[g.reason]) : (g.reason || ""));
  const limit = g.limit_per_hour ? String(g.limit_per_hour) : "∞";
  const budget = g.budget ? fmtInt(g.budget) : "∞";
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
