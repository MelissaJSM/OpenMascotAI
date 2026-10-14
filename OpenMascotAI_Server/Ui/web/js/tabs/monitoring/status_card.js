// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/status_card.js
// 홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨 초록·켜는 중 노랑·꺼짐 회색·켜지 못함 빨강·
// 켜졌지만 일부 문제 빨강), 주 버튼(mon-startstop — [시작]/[중지]/[다시 시도](켜지 못한 뒤)/다시 시작하는 중…)과 켜져 있을 때만
// [다시 시작](mon-restart), 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱 — 상태어는 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함,
// service_state.plainState. 저장된 설정에서 끈 목소리·음성 인식은 서버가 꺼져 있어도 '사용 안 함'). '수신'·'오디오'는 부품 줄에
// 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는 '기록·진단' 탭(tabs/logs/server_state.js).
// 그리기만 한다 — 버튼 배선·서버 호출·준비 점검은 tabs/monitoring.js. 문구는 고정 목록뿐이고 textContent로 넣는다.
// EN: Home status card — one headline with a coloured dot, the primary start/stop/retry button, restart while running and the
//     plain-word parts row (chat model, voice, speech recognition, character apps). Rendering only; monitoring.js wires actions.
// ──────────────────────────────────────────────────────────────────────────────
import { plainState } from "../../service_state.js";
import { t } from "../../i18n.js";

// 부품 줄 — 상태 스냅샷 키(캐릭터 앱은 "out"과 연결 수)·이름(원문, 그릴 때 t())
const PARTS = [
  { id: "llm", name: "대화 모델" }, // loc-key
  { id: "tts", name: "목소리" }, // loc-key
  { id: "asr", name: "음성 인식" }, // loc-key
  { id: "apps", name: "캐릭터 앱" }, // loc-key
];
const FAILED = "오류 발생"; // loc-ignore — 서버 상태값(overall) 비교

/** 부품 하나의 HTML — 이름 ● 상태어(처음엔 꺼짐). 고정 문구뿐. */
function partHtml(p) {
  return `<span class="part" id="mon-part-${p.id}">${t(p.name)} <b class="st-stopped" id="mon-part-${p.id}-dot" aria-hidden="true">●</b> ` +
    `<span class="part-word" id="mon-part-${p.id}-word">${t("꺼짐")}</span></span>`;
}

/** 카드 HTML — extra는 부품 줄 아래에 붙일 HTML(부르는 쪽의 고정 틀). 고정 문구뿐. */
export function cardHtml(extra = "") {
  return `
    <div class="card status-card" id="mon-status">
      <div class="row">
        <span class="status-dot dot-stopped" id="mon-status-dot" aria-hidden="true"></span>
        <span class="status-line" id="mon-status-line" role="status">${t("서버가 꺼져 있습니다")}</span>
        <span class="spacer"></span>
        <button id="mon-restart" hidden>${t("다시 시작")}</button>
        <button id="mon-startstop" class="accent">${t("시작")}</button>
      </div>
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>${extra}
    </div>`;
}

/**
 * 상태 카드를 다시 그린다. s = 상태 스냅샷(ws "status"·부팅 /api/state.status), opts = {voiceOn, asrOn — 저장된 설정(모르면 undefined —
 * 켜져 있는 것으로 본다), clients — 실행 정보의 캐릭터 앱 연결 수(모르면 null)}.
 */
export function render(s, opts = {}) {
  const st = s || {};
  const head = headline(st, opts);
  const dot = document.getElementById("mon-status-dot");
  const line = document.getElementById("mon-status-line");
  if (dot) dot.className = `status-dot dot-${head.kind}`;
  if (line) line.textContent = head.text;
  renderButtons(st, head.kind);
  for (const p of PARTS) {
    const view = partView(st, p.id, opts);
    const mark = document.getElementById(`mon-part-${p.id}-dot`);
    const word = document.getElementById(`mon-part-${p.id}-word`);
    if (mark) mark.className = view.cls;
    if (word) word.textContent = view.text;
  }
}

/** 큰 문장과 점 색 — {kind: ready | starting | stopped | failed | problem, text(번역됨)}. */
function headline(s, opts) {
  if (s.error_hint || s.overall === FAILED) {
    return { kind: "failed", text: s.diagnosis ? t("서버를 켜지 못했습니다 — 아래 안내를 확인하세요")
      : t("서버를 켜지 못했습니다 — [다시 시도]를 눌러 보세요") };
  }
  if (s.overall === "restarting") return { kind: "starting", text: t("다시 시작하는 중… 잠시 기다려 주세요") };
  if (!s.running) return { kind: "stopped", text: t("서버가 꺼져 있습니다") };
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

/** 주 버튼(시작·중지·다시 시도·다시 시작하는 중…)과 [다시 시작](켜져 있고 서버가 응답할 때만 — 예전 버튼 사양 표와 같은 조건). */
function renderButtons(s, kind) {
  const main = document.getElementById("mon-startstop");
  const restart = document.getElementById("mon-restart");
  if (!main || !restart) return;
  const restarting = s.overall === "restarting";
  if (restarting) main.textContent = t("다시 시작하는 중…");
  else if (s.running) main.textContent = t("중지");
  else main.textContent = kind === "failed" ? t("다시 시도") : t("시작");
  main.disabled = restarting;
  main.classList.toggle("accent", !s.running && !restarting);   // 켜기·다시 시도는 파란 주 버튼, 중지는 보통 버튼
  restart.hidden = !(s.running && !restarting && (s.overall === "running(process)" || s.overall === "running(ready)"));
}

/** 부품 하나의 모양 — {key(plainState의 key, 캐릭터 앱이 연결 없음이면 "idle"), cls(색 — style.css .st-*), text(번역된 상태어)}. */
function partView(s, id, opts) {
  if ((id === "tts" && opts.voiceOn === false) || (id === "asr" && opts.asrOn === false)) return viewOf(plainState("disabled"));
  if (id !== "apps") return viewOf(plainState(s[id]));
  const st = plainState(s.out);
  if (!s.running || st.key !== "ready") return viewOf(st);
  if (s.out !== "running(ready)") return { key: "idle", cls: "st-running-idle", text: t("연결 없음") };
  const n = Number.isInteger(opts.clients) ? opts.clients : null;
  return { key: "ready", cls: "st-running-ready", text: n === null ? t("연결됨") : t("{0}대 연결됨", n) };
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
