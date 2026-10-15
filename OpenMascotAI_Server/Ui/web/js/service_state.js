// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/service_state.js
// 서비스 상태값(Supervisor 스냅샷의 in/out/llm/tts/asr/audio) → 표시등 색 클래스와 사람 말 낱말(보고서 U4·U15).
// 원래 상태값의 낱말(serviceState)은 '기록·진단' 탭 표시등(tabs/logs/server_state.js)이, 쉬운 상태어 다섯 가지(plainState — 꺼짐·켜는 중·
// 준비됨·문제 있음·사용 안 함, 스펙 2026-10-13 control-panel-ui §3-1)는 홈 상태 카드 부품 줄(tabs/monitoring/status_card.js)과 목소리·듣기
// 탭 '듣기' 카드의 상태 줄(tabs/asr.js)이 쓴다. 두 화면이 같은 상태를 같은 말로 보이게 부품 하나의 판정(partState — 저장된 설정에서 끈 것은
// '사용 안 함', 메인이 내려가 있으면 지난 기동의 '문제 있음'은 꺼짐)도 여기 한 곳에 둔다 — 탭끼리는 import하지 않으므로 gpu_util.js처럼 공용
// 모듈에 둔다. 낱말은 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 모르는 값은 원문 그대로 돌려준다
// (서버가 새 상태를 보내도 빈 칸이 되지 않게). 색 클래스는 style.css의 .st-*와 1:1.
// EN: Maps supervisor service states to lamp colour classes and human words (the logs tab's lamps) and to the five plain words that the
//     home status card's parts row and the speech-recognition status line of the voice & listening tab share (plainState, partState).
// ──────────────────────────────────────────────────────────────────────────────
const READY = { cls: "st-running-ready", word: "실행 중" }; // loc-key
const BOOTING = { cls: "st-running-booting", word: "준비 중" }; // loc-key
const ERROR = { cls: "st-error", word: "오류" }; // loc-key

const STATES = {
  "stopped": { cls: "st-stopped", word: "꺼짐" }, // loc-key
  "disabled": { cls: "st-disabled", word: "사용 안 함" }, // loc-key
  "booting": BOOTING,
  "running(booting)": BOOTING,
  "running(process)": BOOTING,
  "restarting": { cls: "st-restarting", word: "재시작 중" }, // loc-key
  "running": READY,
  "running(ready)": READY,
  "running(idle)": READY,
  "error": ERROR,
  "오류 발생": ERROR, // loc-ignore — 서버 상태값(키)
};

// "클라이언트 연결" 표시등(스냅샷 out) — ready = 캐릭터 앱이 붙어 있음, idle = 서버는 응답하지만 붙은 앱이 없음
const CLIENT_STATES = {
  "running(ready)": { cls: "st-running-ready", word: "연결됨" }, // loc-key
  "running(idle)": { cls: "st-running-idle", word: "없음" }, // loc-key
};

/**
 * 상태값 하나 → {cls, word}(word는 원문 — 쓰는 곳에서 t()). client면 "클라이언트 연결" 표시등 규칙(연결됨/없음)을 먼저 본다.
 * 모르는 값은 꺼짐 색 + 원문, 값이 없으면 꺼짐 색 + "-".
 */
export function serviceState(state, client = false) {
  if (client && CLIENT_STATES[state]) return CLIENT_STATES[state];
  return STATES[state] || { cls: "st-stopped", word: state ? String(state) : "-" };
}

// 홈 부품 줄의 쉬운 상태어(스펙 2026-10-13 control-panel-ui §3-1, 공통 설계 §5-4) — 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함.
// key는 부르는 쪽이 판정에 쓰는 이름(off·starting·ready·problem·disabled), cls는 style.css의 .st-*, word는 원문(쓰는 곳에서 t()).
const PLAIN = {
  off: { key: "off", cls: "st-stopped", word: "꺼짐" }, // loc-key
  starting: { key: "starting", cls: "st-running-booting", word: "켜는 중" }, // loc-key
  ready: { key: "ready", cls: "st-running-ready", word: "준비됨" }, // loc-key
  problem: { key: "problem", cls: "st-error", word: "문제 있음" }, // loc-key
  disabled: { key: "disabled", cls: "st-disabled", word: "사용 안 함" }, // loc-key
};
const PLAIN_OF = {
  "stopped": PLAIN.off,
  "disabled": PLAIN.disabled,
  "booting": PLAIN.starting,
  "running(booting)": PLAIN.starting,
  "running(process)": PLAIN.starting,
  "restarting": PLAIN.starting,
  "running": PLAIN.ready,
  "running(ready)": PLAIN.ready,
  "running(idle)": PLAIN.ready,
  "error": PLAIN.problem,
  "오류 발생": PLAIN.problem, // loc-ignore — 서버 상태값(키)
};

/** 상태값 하나 → 쉬운 상태어 {key, cls, word}(word는 원문 — 쓰는 곳에서 t()). 모르는 값·값 없음은 꺼짐. */
export function plainState(state) {
  return PLAIN_OF[state] || PLAIN.off;
}

/**
 * 부품 하나(llm·tts·asr)의 쉬운 상태어 {key, cls, word}(word는 원문 — 쓰는 곳에서 t()) — 홈 부품 줄(tabs/monitoring/status_card.js)과 목소리·듣기
 * 탭 '듣기' 카드의 상태 줄(tabs/asr.js)이 같이 쓴다. s = 상태 스냅샷(없으면 빈 것으로 본다), opts = {voiceOn, asrOn — 저장된 설정(모르면
 * undefined — 켜져 있는 것으로 본다)}. 저장된 설정에서 끈 목소리(voiceOn === false)·음성 인식(asrOn === false)은 서버가 꺼져 있어도 '사용 안 함'이고,
 * 메인이 내려가 있으면(s.running 거짓) '문제 있음'(지난 기동이 남긴 error)은 꺼짐으로 본다 — 원인은 홈의 '문제' 카드가 말한다.
 */
export function partState(s, id, opts = {}) {
  if ((id === "tts" && opts.voiceOn === false) || (id === "asr" && opts.asrOn === false)) return plainState("disabled");
  const st = plainState(s && s[id]);
  return !(s && s.running) && st.key === "problem" ? plainState("stopped") : st;
}
