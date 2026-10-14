// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/status_card.js
// 홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨 초록·켜는 중 노랑·꺼짐 회색·켜지 못함 빨강·
// 켜졌지만 일부 문제 빨강), 주 버튼(mon-startstop — [시작]/[중지]/[다시 시도](켜지 못한 뒤)/다시 시작하는 중…)과 켜져 있을 때만
// [다시 시작](mon-restart), 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱 — 상태어는 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함,
// service_state.plainState. 저장된 설정에서 끈 목소리·음성 인식은 서버가 꺼져 있어도 '사용 안 함'). '수신'·'오디오'는 부품 줄에
// 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는 '기록·진단' 탭(tabs/logs/server_state.js).
// 부품 줄 아래 정보 줄 — "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) · 처리: 이 컴퓨터 / 외부 서비스(이름)"(renderInfo — 이름은
// 사용자 데이터라 data-user-text 칸). 그 아래는 부르는 쪽이 넣는 줄(연결된 캐릭터 앱·자원 줄 — tabs/monitoring.js·resources.js).
// 켜는 중은 메인 프로세스가 뜨기 전부터다(launching) — 감독자는 기동 단계에서 llm·tts·asr을 booting으로, 메인 직전 overall을
// "running(process)"로 내지만 running(메인 생존)은 첫 폴링 틱까지 거짓이고, [다시 시도]는 먼저 오류 표시(error_hint)만 지운다(overall은
// 아직 "오류 발생"). 그동안 주 버튼은 [중지]다 — 잠그지 않는다(정지 요청은 기동이 끝나기를 기다렸다가 멈춘다, active). 켜지 못함은
// error_hint만 본다 — 이 창에서 준비됨까지 본 서버면 "문제로 멈췄습니다"(wasReady, 메모리에만), 꼬리는 '문제' 카드가 보일 때만 "아래
// 안내", 아니면 메인이 내려간 뒤의 [다시 시도]. 메인이 내려가 있으면 부품의 '문제 있음'(지난 기동의 흔적)은 꺼짐으로 그린다 — 원인은
// '문제' 카드가 말한다. 외부 서비스 모드에서 대화 모델이 '문제 있음'이면 서버가 준 이유 한 줄과 [대화 모델로 가기]를 부품 줄 아래에.
// 그리기만 한다 — 버튼 배선·서버 호출·준비 점검은 tabs/monitoring.js. 문구는 고정 목록뿐이고 textContent로 넣는다.
// EN: Home status card — one headline with a coloured dot, the primary start/stop/retry button, restart while running and the
//     plain-word parts row (chat model, voice, speech recognition, character apps). Rendering only; monitoring.js wires actions.
//     "Starting" begins before the main process exists (launching, stop stays available); a failed start or a crash is keyed on
//     error_hint only ("stopped because of a problem" once this window saw it ready); an API-mode chat-model problem shows the
//     server's reason with a jump to the chat-model tab.
// ──────────────────────────────────────────────────────────────────────────────
import { plainState } from "../../service_state.js";
import { goLabel } from "../../goto.js";
import { t, tMsg } from "../../i18n.js";

// 부품 줄 — 상태 스냅샷 키(캐릭터 앱은 "out"과 연결 수)·이름(원문, 그릴 때 t())
const PARTS = [
  { id: "llm", name: "대화 모델" }, // loc-key
  { id: "tts", name: "목소리" }, // loc-key
  { id: "asr", name: "음성 인식" }, // loc-key
  { id: "apps", name: "캐릭터 앱" }, // loc-key
];
const FAILED = "오류 발생"; // loc-ignore — 서버 상태값(overall) 비교
let wasReady = false;      // 이 창에서 준비됨까지 본 서버인가(메모리에만) — 그 뒤의 오류는 "문제로 멈췄습니다". 꺼지거나 다시 켜기 시작하면 지운다
let problemShown = null;   // '문제' 카드가 지금 보이는가(init이 받는다 — 없으면 진단이 있는지로 본다)

/** 부품 하나의 HTML — 이름 ● 상태어(처음엔 꺼짐). 고정 문구뿐. */
function partHtml(p) {
  return `<span class="part" id="mon-part-${p.id}">${t(p.name)} <b class="st-stopped" id="mon-part-${p.id}-dot" aria-hidden="true">●</b> ` +
    `<span class="part-word" id="mon-part-${p.id}-word">${t("꺼짐")}</span></span>`;
}

/** 대화 모델 문제 이유 줄(처음엔 숨김) — 이유 글(서버 문구)은 render가 textContent로 넣고, [대화 모델로 가기]는 tabs/monitoring.js가
 *  배선한다. 고정 문구뿐. */
function reasonRowHtml() {
  return `
      <div class="row llm-reason" id="mon-llm-reason" hidden><span id="mon-llm-reason-text"></span>` +
    `<button id="mon-llm-reason-go">${goLabel("llm")}</button></div>`;
}

/** 카드 HTML — rows는 부품 줄(과 대화 모델 이유 줄) 아래에 붙일 HTML(부르는 쪽의 고정 틀). 고정 문구뿐. 카드 틀은 tabindex="-1" —
 *  '문제' 카드를 닫으면 포커스를 받는다(focusCard). */
export function cardHtml(rows = "") {
  const extra = reasonRowHtml() + rows;
  return `
    <div class="card status-card" id="mon-status" tabindex="-1">
      <div class="row">
        <span class="status-dot dot-stopped" id="mon-status-dot" aria-hidden="true"></span>
        <span class="status-line" id="mon-status-line" role="status">${t("서버가 꺼져 있습니다")}</span>
        <span class="spacer"></span>
        <button id="mon-restart" hidden>${t("다시 시작")}</button>
        <button id="mon-startstop" class="accent">${t("시작")}</button>
      </div>
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>
      <div class="info-row" id="mon-info"></div>${extra}
    </div>`;
}

/** 부르는 쪽 도우미를 받는다 — opts.problemShown() = '문제' 카드가 지금 보이는가(큰 문장의 "아래 안내" 꼬리). 부팅 때 한 번. */
export function init(opts = {}) {
  if (typeof opts.problemShown === "function") problemShown = opts.problemShown;
}

/**
 * 상태 카드를 다시 그린다. s = 상태 스냅샷(ws "status"·부팅 /api/state.status), opts = {voiceOn, asrOn — 저장된 설정(모르면 undefined —
 * 켜져 있는 것으로 본다), clients — 실행 정보의 캐릭터 앱 연결 수(모르면 null)}. 글은 바뀔 때만 쓴다 — 큰 문장은 role=status라 같은 글을
 * 다시 쓰면(실행 정보 5초 갱신마다 다시 그린다) 화면 낭독기가 또 읽는다.
 */
export function render(s, opts = {}) {
  const st = s || {};
  const head = headline(st, opts);
  if (head.kind === "ready") wasReady = true;
  else if (!st.running && head.kind !== "failed") wasReady = false;   // 꺼졌거나 메인이 뜨기 전(기동·다시 시도·다시 시작) — 다음 실패는 "켜지 못했습니다"
  const dot = document.getElementById("mon-status-dot");
  if (dot) dot.className = `status-dot dot-${head.kind}`;
  setText(document.getElementById("mon-status-line"), head.text);
  renderButtons(st, head.kind);
  for (const p of PARTS) {
    const view = partView(st, p.id, opts);
    const mark = document.getElementById(`mon-part-${p.id}-dot`);
    if (mark) mark.className = view.cls;
    setText(document.getElementById(`mon-part-${p.id}-word`), view.text);
  }
  renderReason(st, opts);
}

/** 상태 카드 틀로 포커스를 옮긴다('문제' 카드를 닫은 뒤 — tabs/monitoring.js). 주 버튼이 아니다(누르고 있던 Enter가 그 버튼을 누른다),
 *  role=status 큰 문장도 아니다. */
export function focusCard() {
  const card = document.getElementById("mon-status");
  if (card) card.focus();
}

/** 켜져 있거나 켜는 중인가(메인 생존·다시 시작·메인이 뜨기 전 기동 단계) — 주 버튼이 [중지]이고, tabs/monitoring.js의 [시작]/[중지]를
 *  가른다. */
export function active(s) {
  const st = s || {};
  return Boolean(st.running) || st.overall === "restarting" || launching(st);
}

/** 메인 프로세스가 뜨기 전의 기동 단계인가 — 오류 표시(error_hint) 없이 [다시 시도]가 막 시작했거나(overall은 아직 "오류 발생"), 메인
 *  직전(overall "running(process)")이거나, 자식 하나라도 booting이다. 이때 running(메인 생존)은 아직 거짓이다. */
function launching(s) {
  return !s.running && !s.error_hint &&
    (s.overall === FAILED || s.overall === "running(process)" || [s.llm, s.tts, s.asr].includes("booting"));
}

/** 큰 문장과 점 색 — {kind: ready | starting | stopped | failed | problem, text(번역됨)}. 켜지 못함은 error_hint만 본다 — overall
 *  "오류 발생"은 [다시 시도] 직후에도 남아 있다(그때는 켜는 중 — launching). */
function headline(s, opts) {
  if (s.error_hint) return { kind: "failed", text: failedText(s) };
  if (s.overall === "restarting") return { kind: "starting", text: t("다시 시작하는 중… 잠시 기다려 주세요") };
  if (!s.running) {
    return launching(s) ? { kind: "starting", text: t("켜는 중… 서버를 준비하고 있습니다") }
      : { kind: "stopped", text: t("서버가 꺼져 있습니다") };
  }
  // 켜져 있다 — '수신'·'오디오'는 부품 줄에 없으니 문제면 큰 문장이 알린다(스펙 §2 표)
  if (isProblem(s.in) || isProblem(s.audio)) {
    return { kind: "problem", text: t("켜졌지만 서버 일부가 동작하지 않습니다 — [다시 시작]을 눌러 보세요") };
  }
  if (PARTS.some((p) => partView(s, p.id, opts).key === "problem")) {
    return { kind: "problem", text: t("켜졌지만 일부가 동작하지 않습니다 — 아래에서 '문제 있음'을 확인하세요") };
  }
  if (s.in !== "running(ready)") return { kind: "starting", text: t("켜는 중… 서버를 준비하고 있습니다") };
  if (isStarting(s.llm)) return { kind: "starting", text: t("켜는 중… 대화 모델을 불러오고 있습니다 (보통 수십 초)") };
  if (opts.voiceOn !== false && isStarting(s.tts)) return { kind: "starting", text: t("켜는 중… 목소리를 준비하고 있습니다") };
  if (opts.asrOn !== false && isStarting(s.asr)) return { kind: "starting", text: t("켜는 중… 음성 인식을 준비하고 있습니다") };
  return { kind: "ready", text: t("준비됐습니다 — 캐릭터와 대화할 수 있습니다") };
}

/** 켜지 못함·멈춤의 큰 문장 — 이 창에서 준비됨까지 본 서버면 "문제로 멈췄습니다". 꼬리는 '문제' 카드가 보이면 "아래 안내", 아니면
 *  [다시 시도]가 있을 때(메인이 내려간 뒤)만 그 버튼을 가리킨다 — 오류 정리 중(아직 running)에는 꼬리 없이. */
function failedText(s) {
  const card = problemShown ? problemShown() : Boolean(s.diagnosis);
  if (wasReady) {
    if (card) return t("서버가 문제로 멈췄습니다 — 아래 안내를 확인하세요");
    return s.running ? t("서버가 문제로 멈췄습니다") : t("서버가 문제로 멈췄습니다 — [다시 시도]를 눌러 보세요");
  }
  if (card) return t("서버를 켜지 못했습니다 — 아래 안내를 확인하세요");
  return s.running ? t("서버를 켜지 못했습니다") : t("서버를 켜지 못했습니다 — [다시 시도]를 눌러 보세요");
}

/** 주 버튼(시작·중지·다시 시도·다시 시작하는 중…)과 [다시 시작](켜져 있고 서버가 응답할 때만 — 예전 버튼 사양 표와 같은 조건).
 *  켜는 중(메인이 뜨기 전 포함)은 [중지]이고 잠그지 않는다 — 잠그는 것은 다시 시작하는 동안뿐. */
function renderButtons(s, kind) {
  const main = document.getElementById("mon-startstop");
  const restart = document.getElementById("mon-restart");
  if (!main || !restart) return;
  const restarting = s.overall === "restarting";
  const on = active(s);
  let label;
  if (restarting) label = t("다시 시작하는 중…");
  else if (on) label = t("중지");
  else label = kind === "failed" ? t("다시 시도") : t("시작");
  setText(main, label);
  main.disabled = restarting;
  main.classList.toggle("accent", !on);   // 켜기·다시 시도는 파란 주 버튼, 중지는 보통 버튼
  restart.hidden = !(s.running && !restarting && (s.overall === "running(process)" || s.overall === "running(ready)"));
}

/** 부품 하나의 모양 — {key(plainState의 key, 캐릭터 앱이 연결 없음이면 "idle"), cls(색 — style.css .st-*), text(번역된 상태어)}.
 *  메인이 내려가 있으면 '문제 있음'(지난 기동이 남긴 error)은 꺼짐으로 그린다 — 원인은 '문제' 카드가 말한다. */
function partView(s, id, opts) {
  if ((id === "tts" && opts.voiceOn === false) || (id === "asr" && opts.asrOn === false)) return viewOf(plainState("disabled"));
  if (id === "apps") return appsView(s, opts);
  const st = plainState(s[id]);
  return viewOf(!s.running && st.key === "problem" ? plainState("stopped") : st);
}

/** 부품 '캐릭터 앱' — 메인이 없으면 꺼짐(남은 out 값은 지난 상태), 붙은 앱이 없으면 "연결 없음", 있으면 "N대 연결됨"(수를 모르거나 아직
 *  0으로 읽혔으면 — 첫 앱이 막 붙은 때 — "연결됨"). */
function appsView(s, opts) {
  if (!s.running) return viewOf(plainState("stopped"));
  const st = plainState(s.out);
  if (st.key !== "ready") return viewOf(st);
  if (s.out !== "running(ready)") return { key: "idle", cls: "st-running-idle", text: t("연결 없음") };
  const n = Number.isInteger(opts.clients) && opts.clients > 0 ? opts.clients : null;
  return { key: "ready", cls: "st-running-ready", text: n === null ? t("연결됨") : t("{0}대 연결됨", n) };
}

/** 대화 모델 문제 이유 줄 — 외부 서비스 모드(llm_backend.active "api")에서 대화 모델이 '문제 있음'이고 서버가 이유(키 없음·인증 실패·
 *  연결 안 됨 — reason, tMsg)를 줬을 때만 보인다. 로컬 모드의 reason(설정·자동 같은 백엔드 결정 사유)은 문제의 이유가 아니라 쓰지 않는다.
 *  서버 문구는 textContent로만. */
function renderReason(s, opts) {
  const row = document.getElementById("mon-llm-reason");
  if (!row) return;
  const b = s.llm_backend;
  const show = Boolean(b && b.active === "api" && b.reason) && partView(s, "llm", opts).key === "problem";
  setText(document.getElementById("mon-llm-reason-text"), show ? tMsg(b, "reason") : "");
  row.hidden = !show;
}

/** plainState 결과 → 그릴 모양(상태어 번역). */
function viewOf(st) {
  return { key: st.key, cls: st.cls, text: t(st.word) };
}

/** 상태값이 '문제 있음'인가. */
function isProblem(v) {
  return plainState(v).key === "problem";
}

/** 상태값이 '켜는 중'인가. */
function isStarting(v) {
  return plainState(v).key === "starting";
}

/** 글이 바뀔 때만 쓴다 — 같은 글을 다시 쓰지 않는다(role=status 큰 문장은 다시 쓰면 화면 낭독기가 또 읽는다). */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/**
 * 정보 줄 — "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) · 처리: 이 컴퓨터"(외부 서비스면 "대화 모델: (모델) · 처리: 외부 서비스
 * (서비스 이름)" — 말투 칸 없음). info = {mode: "local" | "api", model: 이름(null = 고르지 않음, undefined = 아직 모름 — 칸을 빼고 그린다),
 * lora: 이름("" = 없음, null·undefined = 모름 — 칸을 뺀다), service: 서비스 이름 또는 null}. 폴더·파일 이름은 사용자 데이터라
 * data-user-text 칸에 textContent로만 넣는다(기본 화면 글 검사에서 뺀다 — 스펙 §9-1).
 */
export function renderInfo(info) {
  const el = document.getElementById("mon-info");
  if (!el) return;
  el.replaceChildren();
  const api = info.mode === "api";
  if (info.model !== undefined) {
    if (info.model) addItem(el, t("대화 모델:"), info.model, true);
    else addItem(el, t("대화 모델:"), t("고르지 않음"));
  }
  if (!api && info.lora !== null && info.lora !== undefined) {
    if (info.lora) addItem(el, t("캐릭터 말투(LoRA):"), info.lora, true);
    else addItem(el, t("캐릭터 말투(LoRA):"), t("없음 (원래 말투)"));
  }
  addItem(el, t("처리:"), api ? (info.service ? t("외부 서비스 ({0})", info.service) : t("외부 서비스")) : t("이 컴퓨터"));
}

/** 정보 줄 항목 하나 — 이름표(흐리게) + 값. userText면 값 칸에 data-user-text(폴더·파일 이름 — 기본 화면 글 검사에서 뺀다). */
function addItem(el, label, value, userText = false) {
  if (el.childNodes.length) el.append(document.createTextNode(" · "));
  const name = document.createElement("span");
  name.className = "muted";
  name.textContent = `${label} `;
  const val = document.createElement("span");
  if (userText) val.dataset.userText = "";
  val.textContent = value;
  el.append(name, val);
}
