// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/server_state.js
// '기록·진단' 탭 맨 위 '서버 상태' 카드(스펙 2026-10-13 control-panel-ui §4-9) — 홈에서 옮겨 온 표시등 6개(수신·클라이언트 연결·LLM·
// TTS·음성인식·오디오 — 이름 ■ 낱말, 설명은 풍선, 보고서 U4)와 실행 중인 대화 엔진 라벨(실행 백엔드, 스펙 2026-09-07 §5-3), 실행 정보
// 줄(올라간 모델·컨텍스트 토큰). 홈 상태 카드는 같은 상태를 쉬운 상태어(부품 줄 — service_state.plainState)로 보이고, 이 카드는 원래
// 상태값의 낱말(serviceState)이다. ws "status"로 표시등을, GET /api/server/runtime(이 탭이 보이는 동안 5초마다·탭을 열 때·상태가
// 바뀔 때)으로 연결 수·실행 정보를 그린다. 문구는 고정 목록(LAMPS)과 서버 값(textContent)뿐.
// 부르는 곳: tabs/logs.js(cardHtml을 탭 맨 위에 넣고 init(state)을 부른다).
// EN: "Server state" card on the logs tab — the six raw status lamps with their words, the running chat-engine backend label
//     and the runtime line (loaded model, context tokens), moved from the home tab; refreshed while this tab is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { serviceState } from "../../service_state.js";
import { t, tMsg } from "../../i18n.js";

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
const RUNTIME_REFRESH_MS = 5000;  // 이 탭이 보이는 동안 실행 정보(연결 수·모델·컨텍스트) 조회 주기
let runtimeSeq = 0;               // 응답 순번 — 늦게 온 옛 응답은 버린다
let runtimeTimer = null;
let lastPhase = "";               // 직전 status의 "overall|in" — 바뀌면 실행 정보를 다시 읽는다

/** 표시등 하나의 HTML — 라벨 ■ 낱말(초기값 꺼짐). LLM은 옆에 실행 백엔드 라벨, 클라이언트 연결은 연결 수 자리를 둔다.
 * 문구는 고정 목록(LAMPS)뿐. */
function lampHtml(l) {
  return `<span class="lamp" id="lamp-${l.key}">${t(l.label)} <b id="st-${l.key}" class="st-stopped">■</b> ` +
    `<span id="st-${l.key}-word" class="lamp-word">${t(serviceState("stopped").word)}</span>` +
    (l.key === "llm" ? ` <span id="st-llm-backend" class="muted"></span>` : "") +
    (l.key === "out" ? ` <span id="st-out-count" class="lamp-word" title="${t("메인 서버에 붙어 있는 캐릭터 앱 수")}"></span>` : "") +
    `</span>`;
}

/** 카드 HTML — 표시등 6개와 실행 정보 줄. */
export function cardHtml() {
  return `
    <div class="card" id="logs-server-state">
      <h3>${t("서버 상태")}</h3>
      <div class="row mon-lamps">${LAMPS.map(lampHtml).join("")}</div>
      <div class="row"><span id="logs-runtime" class="muted mon-runtime"></span></div>
    </div>`;
}

/** ws status·탭 표시·주기 조회를 배선하고 부팅 스냅샷으로 첫 화면을 그린다. logs.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  // 탭을 열 때 바로 한 번, 보이는 동안은 5초마다(창이 가려져 있으면 쉰다) — main.js가 탭 전환마다 oma:tab-shown을 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "logs") refreshRuntime();
  });
  if (runtimeTimer === null) {
    runtimeTimer = setInterval(() => { if (logsShown()) refreshRuntime(); }, RUNTIME_REFRESH_MS);
  }
  on("status", applyStatus);
  applyStatus((state && state.status) || {});
}

/** '기록·진단' 탭이 지금 보이는가 — 탭 구역이 활성이고 창이 가려지지 않았다(logs/usage.js와 같은 판정). */
function logsShown() {
  const section = document.getElementById("tab-logs");
  return Boolean(section && section.classList.contains("active")) && !document.hidden;
}

/** ws "status" — 표시등(색·낱말·풍선)과 실행 백엔드 라벨. 상태가 바뀌었고 이 탭이 보이면 실행 정보를 바로 다시 읽는다. */
function applyStatus(s) {
  if (!s) return;
  const phase = `${s.overall}|${s.in}`;
  if (phase !== lastPhase) {
    lastPhase = phase;
    if (logsShown()) refreshRuntime();
  }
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

// GET /api/server/runtime — {running, clients, client_list, model, context, mode, port_conflicts}. 늦게 온 옛 응답은 버린다.
/** 실행 정보를 다시 읽어 연결 수·실행 정보 줄을 그린다. 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). */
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

/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")과 클라이언트 연결 수. 서버가 꺼져 있으면 비운다. 서버 값은 textContent로만. */
function renderRuntime(d) {
  const line = document.getElementById("logs-runtime");
  const count = document.getElementById("st-out-count");
  const up = Boolean(d && d.running);
  if (line) {
    const parts = [];
    if (up && d.model) parts.push(t("모델: {0}", d.model));
    if (up && d.context) parts.push(t("컨텍스트 {0} 토큰", fmtInt(d.context)));
    line.textContent = parts.join(" · ");
  }
  if (count) count.textContent = up && d.clients !== null && d.clients !== undefined ? `(${d.clients})` : "";
}

/** 정수를 천 단위 구분 문자열로(실행 정보 줄의 컨텍스트 토큰 수). */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
