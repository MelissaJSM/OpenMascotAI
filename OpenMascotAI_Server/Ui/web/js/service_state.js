// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/service_state.js
// 서비스 상태값(Supervisor 스냅샷의 in/out/llm/tts/asr/audio) → 표시등 색 클래스와 사람 말 낱말(보고서 U4·U15).
// 원래 상태값의 낱말(serviceState)은 '기록·진단' 탭 표시등(tabs/logs/server_state.js)이, 쉬운 상태어 다섯 가지(plainState — 꺼짐·켜는 중·
// 준비됨·문제 있음·사용 안 함, 스펙 2026-10-13 control-panel-ui §3-1)는 홈 상태 카드 부품 줄(tabs/monitoring/status_card.js)과 목소리·듣기
// 탭 '듣기' 카드의 상태 줄(tabs/asr.js)이 쓴다. 두 화면이 같은 상태를 같은 말로 보이게 부품 하나의 판정(partState — 저장된 설정에서 끈 것은
// '사용 안 함', 메인이 내려가 있으면 지난 기동의 '문제 있음'은 꺼짐)도 여기 한 곳에 둔다 — 탭끼리는 import하지 않으므로 gpu_util.js처럼 공용
// 모듈에 둔다. 낱말은 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 모르는 값은 원문 그대로 돌려준다
// (서버가 새 상태를 보내도 빈 칸이 되지 않게). 색 클래스는 style.css의 .st-*와 1:1.
// '서버가 켜져 있는가'의 판정(launching·serverBusy·cleanStop — 감독자 스냅샷의 overall·메인 생존·보조 서버 램프로 본다)도 여기 한 곳이다:
// 홈 상태 카드의 주 버튼(tabs/monitoring/status_card.js active)과 캐릭터 탭 [컨셉 만들기]의 막힘(tabs/character.js)이 같은 말을 쓴다.
// 홈에 [다시 시작]이 보이는가(restartShown)도 여기 — 홈 버튼과 [설정 적용] 풍선(main.js)이 같은 판정을 쓴다.
// EN: Maps supervisor service states to lamp colour classes and human words (the logs tab's lamps) and to the five plain words that the
//     home status card's parts row and the speech-recognition status line of the voice & listening tab share (plainState, partState).
//     The "is the server on?" rule (launching, serverBusy, cleanStop) lives here too: the home card's main button and the character
//     tab's [Create concept] gate share it. restartShown (is Home's [Restart] visible?) is shared by Home and the Apply tooltip.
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

// ── 서버가 켜져 있는가(공용 판정) ────────────────────────────────────────────────
// 감독자(Core/manager/supervisor*.py)가 상태 스냅샷에 싣는 값 — overall: stopped · running(process)(메인을 띄우기 직전부터) · running(booting) ·
// restarting · 오류 발생, running: 메인 프로세스 생존, 보조 서버 램프(llm·tts·asr): stopped · disabled · booting · running · error.
// tests/manager/test_web_ui_static.py가 감독자 소스에서 이 낱말들을 대조한다 — 감독자가 새 낱말을 내면 그 테스트가 이 판정을 다시 보게 한다.
const FAILED = "오류 발생"; // loc-ignore — 서버 상태값(overall) 비교

/** 메인 프로세스가 뜨기 전의 기동 단계인가 — 오류 표시(error_hint)·진단 없이 [다시 시도]가 막 시작했거나(overall은 아직 "오류 발생"),
 *  메인 직전(overall "running(process)")이거나, 자식 하나라도 booting이다. 이때 running(메인 생존)은 아직 거짓이다. 진단이 있으면
 *  기동이 아니다 — 메인이 죽은 직후에도 overall은 "running(process)"로 남아 있다. */
export function launching(s) {
  return !s.running && !s.error_hint && !s.diagnosis &&
    (s.overall === FAILED || s.overall === "running(process)" || [s.llm, s.tts, s.asr].includes("booting"));
}

/** 깨끗이 멈췄는가 — 메인도 부품(대화 모델·목소리·음성 인식)도 모두 꺼짐(사용자 정지·다시 시작의 정지 단계). 메인만 스스로 끝나
 *  자식이 남은 "stopped"는 아니다. */
export function cleanStop(s) {
  return !s.running && s.overall === "stopped" && [s.llm, s.tts, s.asr].every((v) => v === "stopped" || v === "disabled");
}

/**
 * 서버가 켜져 있거나 켜지는 중인가 — 메인이 살아 있거나, 다시 시작 중이거나, 메인이 뜨기 전 기동 단계(launching)이거나, (helpers가 참이면 —
 * 기본) 메인 없이 보조 서버(llm·tts·asr)가 하나라도 뜨는 중(booting)이거나 떠 있다(running…). 홈 상태 카드 주 버튼이 [중지]인 때(status_card.js의
 * active — 홈은 메인 없이 남은 보조 서버를 예전처럼 꺼짐으로 두므로 helpers: false)와 캐릭터 탭 [컨셉 만들기]를 막는 때(기본값)가 같은 판정이다.
 * 컨셉 만들기는 로컬 모드에서 감독자의 프로세스(메인·llm·tts·asr)가 하나라도 떠 있으면 서버가 거절한다(Core/manager/concept_gen.py generate).
 * 오류 램프(error)는 세지 않는다 — 램프만으로는 프로세스가 아직 떠 있는지 모른다(오류 정리 중에는 error 램프 뒤에 프로세스가 남아 있다).
 * 그 틈은 서버의 409 거절(code "server_running")이 메우고, 거절은 깨끗이 멈춘 프레임(cleanStop)이 올 때까지 둔다(tabs/character.js).
 */
export function serverBusy(s, { helpers = true } = {}) {
  const st = s || {};
  if (Boolean(st.running) || st.overall === "restarting" || launching(st)) return true;
  return helpers && [st.llm, st.tts, st.asr].some((v) => v === "booting" || String(v || "").startsWith("running"));
}

/**
 * 홈 상태 카드에 [다시 시작]이 보이는가 — 메인이 살아 있고(running) overall이 "running(process)"·"running(ready)"이며(다시 시작하는 중·
 * 오류 발생이 아니다) 켜지 못함·멈춤 표시(error_hint — 메인이 아직 살아 있는 오류 정리 중)가 없을 때(예전 버튼 사양 표와 같은 조건). 진단만
 * 있는 '켜지 못함'은 메인이 내려간 뒤라 running에서 이미 빠진다. 홈 버튼(tabs/monitoring/status_card.js renderButtons)과 [설정 적용] 풍선이 그
 * 버튼을 가리킬지(main.js updateApplyButton)가 같은 판정이다(7단계 최종 검토 — 풍선이 오류 표시를 보지 않아 숨은 버튼을 가리켰다).
 */
export function restartShown(s) {
  const st = s || {};
  return Boolean(st.running) && !st.error_hint && (st.overall === "running(process)" || st.overall === "running(ready)");
}
