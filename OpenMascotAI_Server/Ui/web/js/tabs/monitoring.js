// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring.js
// 모니터링 탭 — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁)·로컬/API 모드 토글·저사양/원래대로 프리셋,
// System/LLM 로그창, GPU 사용량 카드, API 사용량 카드(API 모드에서만). main.js가 init(state)를 부르고
// 다른 탭은 appendLog를 import해 System 로그창에 안내를 남긴다.
// EN: Monitoring tab — server start/stop/restart, status lamps (label, colour square, state word, tooltip), local/API
//     mode toggle, low-VRAM presets, System/LLM log panes, GPU usage card and the API usage card.
//     main.js calls init(state); other tabs import appendLog.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { listSignature, usagePercent, usageText } from "../gpu_util.js";
import { serviceState } from "../service_state.js";
import { t, tErr, tMsg } from "../i18n.js";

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

/** 표시등 하나의 HTML — 라벨 ■ 낱말(초기값 꺼짐). LLM은 옆에 실행 백엔드 라벨 자리를 둔다. 문구는 고정 목록(LAMPS)뿐. */
function lampHtml(l) {
  return `<span class="lamp" id="lamp-${l.key}">${t(l.label)} <b id="st-${l.key}" class="st-stopped">■</b> ` +
    `<span id="st-${l.key}-word" class="lamp-word">${t(serviceState("stopped").word)}</span>` +
    (l.key === "llm" ? ` <span id="st-llm-backend" class="muted"></span>` : "") + `</span>`;
}

/** 탭 DOM을 조립하고 버튼·모드 토글·프리셋 이벤트·ws status/log/gpu/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  const el = document.getElementById("tab-monitoring");
  el.innerHTML = `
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
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><button id="mon-llm-clear">${t("비우기")}</button></div>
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
          <thead><tr><th>${t("모델")}</th><th>${t("입력")}</th><th>${t("출력")}</th><th>${t("캐시")}</th><th>${t("호출")}</th><th>${t("추정")}</th></tr></thead>
          <tbody id="mon-usage-body"></tbody>
        </table>
      </div>
      <div id="mon-usage-guard" class="muted"></div>
    </div>`;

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
  // 탭 표시 시 즉시 1회(스펙 §2-4) — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "monitoring" && usageVisible) refreshUsage();
  });

  document.getElementById("mon-startstop").addEventListener("click", () =>
    callServerApi(running ? "/api/server/stop" : "/api/server/start",
                  running ? t("서버 중지") : t("서버 시작")));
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
  window.addEventListener("oma:provider-mode-view", (e) => {
    formMode = e.detail.mode === "api" ? "api" : "local";
    formModeKnown = true;
    renderModeToggle();
  });

  on("status", applyStatus);
  on("log", appendLog);
  on("gpu", onGpuTick);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);
  applyStatus(state.status);
  onGpuTick(state.gpu);              // 첫 ws 틱(1초)까지 빈 카드로 두지 않는다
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
    appendLog({ channel: "system", css: "log-error", message: t("[{0} 실패] {1}", label, tErr(err)) });
  }
}

/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·모드 토글·API 사용량 카드 표시·LLM 백엔드 라벨을 갱신한다. */
function applyStatus(s) {
  running = s.running;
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
    name.textContent = `${info.gpu_name} (${info.gpu_total}MB)`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, pct);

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

/** 사용량 표의 행(tr) — 라벨·입력·출력·캐시·호출·추정. */
function usageRow(cls, label, sums, usd) {
  const tr = document.createElement("tr");
  tr.className = cls;
  tr.append(cell(label), cell(fmtInt(sums.prompt_tokens)), cell(fmtInt(sums.completion_tokens)),
            cell(fmtInt(sums.cache_read_tokens)), cell(fmtInt(sums.calls)), cell(fmtUsd(usd)));
  return tr;
}

// 여러 행의 토큰·호출 합계 + 추정 금액 합(하나라도 null이면 null — 부분 합은 과소 추정이라 보이지 않는다)
/** 여러 행의 토큰·호출 합계와 추정 금액 합(하나라도 null이면 null). */
function sumRows(rows) {
  const sums = { prompt_tokens: 0, completion_tokens: 0, cache_read_tokens: 0, calls: 0 };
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
    td.colSpan = 6;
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
    const detail = group.map((r) => {
      const tr = usageRow("mon-usage-purpose", PURPOSE_LABELS[r.purpose] ? t(PURPOSE_LABELS[r.purpose]) : r.purpose, r, r.estimated_usd);
      tr.hidden = true;
      return tr;
    });
    modelRow.addEventListener("click", () => { for (const tr of detail) tr.hidden = !tr.hidden; });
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
