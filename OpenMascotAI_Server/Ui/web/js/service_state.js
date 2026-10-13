// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/service_state.js
// 서비스 상태값(Supervisor 스냅샷의 in/out/llm/tts/asr/audio) → 표시등 색 클래스와 사람 말 낱말(보고서 U4·U15).
// 홈(모니터링) 탭 표시등과 목소리·듣기 탭 음성 인식 구역(tabs/asr.js)의 상태 줄이 함께 쓴다 — 탭끼리는 import하지 않으므로
// gpu_util.js처럼 공용 모듈에 둔다.
// 낱말은 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 모르는 값은 원문 그대로 돌려준다
// (서버가 새 상태를 보내도 빈 칸이 되지 않게). 색 클래스는 style.css의 .st-*와 1:1.
// EN: Maps supervisor service states to lamp colour classes and human words; shared by the home (monitoring) lamps and the
//     speech-recognition part of the voice & listening tab.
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
