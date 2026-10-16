// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/status_card.js
// 홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨 초록·켜는 중 노랑·꺼짐 회색·켜지 못함 빨강·
// 켜졌지만 일부 문제 빨강), 주 버튼(mon-startstop — [시작]/[중지]/[다시 시도](켜지 못한 뒤)/다시 시작하는 중…)과 켜져 있을 때만
// [다시 시작](mon-restart), 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱 — 상태어는 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함,
// service_state.plainState·partState — 목소리·듣기 탭 '듣기' 카드의 상태 줄과 같은 판정. 저장된 설정에서 끈 목소리·음성 인식은 서버가
// 꺼져 있어도 '사용 안 함'). '수신'·'오디오'는 부품 줄에 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는
// '기록·진단' 탭(tabs/logs/server_state.js).
// 부품 줄 바로 아래 대화 모델 이유 줄(외부 서비스 모드 — 아래), 그 아래 정보 줄 — "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) ·
// 처리: 이 컴퓨터 / 외부 서비스 xAI (Grok)"(renderInfo — 이름은 사용자 데이터라 data-user-text 칸이고, 보이는 칸이 바뀔 때만 다시 그린다 —
// 5초 실행 정보 갱신마다 줄을 갈아 끼우면 끌어 잡은 글자 선택과 화면 낭독기 위치가 풀린다). 그 아래는 부르는 쪽이 넣는 줄(연결된
// 캐릭터 앱·자원 줄 — tabs/monitoring.js·resources.js).
// 켜는 중은 메인 프로세스가 뜨기 전부터다(launching) — 감독자는 기동 단계에서 llm·tts·asr을 booting으로, 메인 직전 overall을
// "running(process)"로 내지만 running(메인 생존)은 첫 폴링 틱까지 거짓이고, [다시 시도]는 먼저 오류 표시(error_hint)·진단만 지운다
// (overall은 아직 "오류 발생"). 그동안 주 버튼은 [중지]다 — 잠그지 않는다(정지 요청은 기동이 끝나기를 기다렸다가 멈춘다, active).
// 켜지 못함·멈춤은 error_hint, 또는 메인이 내려간 뒤의 진단으로 본다 — 메인이 죽으면 감독자는 진단을 먼저 내보낸다(running 거짓·
// error_hint 아직 없음·overall은 "running(process)" 그대로). 이 창에서 준비됨까지 본 서버면 "문제로 멈췄습니다"(wasReady, 메모리에만 —
// 기동이 시작되거나 깨끗이 멈추면 지운다), 꼬리는 '문제' 카드가 보일 때만 "아래 안내", 아니면 메인이 내려간 뒤의 [다시 시도]. 메인이
// 아직 살아 있는 오류 정리 중에는 주 버튼을 잠그고 [다시 시작]을 숨긴다([중지]는 진단까지 지운다) — 잠금은 정리가 시작된 뒤 15초까지만
// (CLEANUP_LOCK_MS — 메인이 강제 종료에도 살아남아 running이 계속 참이면 그 뒤로는 [중지]를 다시 누를 수 있다, 막다른 상태 방지).
// 잠기거나 숨는 버튼이 포커스를 들고 있으면 먼저 카드 틀로 옮긴다(꺼지거나 숨은 버튼에서는 포커스가 body로 떨어진다). 메인이 내려가
// 있으면 부품의 '문제 있음'(지난 기동의 흔적)은 꺼짐으로 그린다 — 원인은 '문제' 카드가 말한다. 외부 서비스 모드에서 대화 모델이
// '문제 있음'이면 서버 이유 템플릿으로 고른 이 카드의 쉬운 문장 한 줄과 [대화 모델로 가기], 서버 원문은 '▸ 자세히'(js/details.js —
// data-detail)에(키 미설정은 원문이 같은 말이라 '▸ 자세히'를 두지 않는다).
// 카드 틀은 role=group·aria-labelledby(큰 문장) — '문제' 카드를 닫으면 포커스를 받는다(tabindex=-1).
// 그리기만 한다 — 버튼 배선·서버 호출·준비 점검은 tabs/monitoring.js. 문구는 고정 목록뿐이고 textContent로 넣는다.
// '서버가 켜져 있는가'(주 버튼 active — 켜는 중 launching·깨끗한 정지 cleanStop)는 공용 service_state.js의 판정이다 — 캐릭터 탭 [컨셉 만들기]의
// 막힘(serverBusy)과 같은 규칙이고, 홈은 거기서 메인 없이 남은 보조 서버만 세지 않는다(helpers: false — 그 상태의 홈은 예전처럼 꺼짐).
// [다시 시작]이 보이는가도 공용 판정(restartShown)이다 — [설정 적용] 풍선(main.js)이 이 버튼을 가리킬지 같은 판정으로 정한다.
// EN: Home status card — one headline with a coloured dot, the primary start/stop/retry button, restart while running and the
//     plain-word parts row (chat model, voice, speech recognition, character apps). Rendering only; monitoring.js wires actions.
//     "Starting" begins before the main process exists (launching, stop stays available); a failed start or a crash is keyed on
//     error_hint or a diagnosis once the main process is gone ("stopped because of a problem" once this window saw it ready); the
//     crash clean-up locks the main button for at most 15 s; a focused button that gets locked or hidden hands focus to the card
//     first; an API-mode chat-model problem shows this card's plain sentence picked by the server's reason template (raw reason
//     in a Details fold, none for a missing key). Whether the server is on (the main button's active, launching, cleanStop) is the
//     shared rule in service_state.js, the same one the character tab's [Create concept] gate uses (Home leaves out helper servers
//     that outlive the main process, as before).
// ──────────────────────────────────────────────────────────────────────────────
import { cleanStop, launching, partState, plainState, restartShown, serverBusy } from "../../service_state.js";
import { fillMore, moreHtml } from "../../details.js";
import { goLabel } from "../../goto.js";
import { t, tMsg } from "../../i18n.js";

// 부품 줄 — 상태 스냅샷 키(캐릭터 앱은 "out"과 연결 수)·이름(원문, 그릴 때 t())
const PARTS = [
  { id: "llm", name: "대화 모델" }, // loc-key
  { id: "tts", name: "목소리" }, // loc-key
  { id: "asr", name: "음성 인식" }, // loc-key
  { id: "apps", name: "캐릭터 앱" }, // loc-key
];
// 외부 서비스 모드 대화 모델 문제 이유 템플릿(llm_backend.reason_i18n.tpl — 고르는 데만 쓰고 화면에 그대로 쓰지 않는다). 만드는 곳:
// Core/manager/supervisor_launch.py _start_llm_api(키 미설정), Core/llm/providers의 health(openai_compat·anthropic_native — 키 미설정·
// 거부·주소 없음). 그 밖(연결 실패·HTTP 오류 번호·예외 원문)은 템플릿이 없거나 원문이라 "연결하지 못했습니다"로 본다. 서버 원문이
// 바뀌면 카드가 말없이 "연결하지 못했습니다"로 떨어지므로 tests/manager/test_web_ui_static.py가 그 서버 파일들에 아직 있는지 대조한다.
const REASON_KEY_MISSING = "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"; // loc-ignore — 서버 이유 템플릿 비교
const REASON_KEY_REJECTED = "API 키 거부(HTTP {0})"; // loc-ignore — 서버 이유 템플릿 비교
const REASON_NO_ADDRESS = "base_url 없음 — 사용자 정의 프리셋은 주소가 필요합니다"; // loc-ignore — 서버 이유 템플릿 비교
// 오류 정리 중(켜지 못함·멈춤인데 메인이 아직 살아 있다) 주 버튼을 잠가 두는 최대 시간 — 감독자는 보통 몇 초 안에 모두 내린다. 메인이
// 강제 종료에도 살아남아 running이 계속 참이면 이 뒤로는 [중지]를 다시 누를 수 있다(영영 잠긴 막다른 상태가 되지 않게)
const CLEANUP_LOCK_MS = 15_000;
let wasReady = false;      // 이 창에서 준비됨까지 본 서버인가(메모리에만) — 그 뒤의 오류는 "문제로 멈췄습니다". 기동이 시작되거나 깨끗이 멈추면 지운다
let cleanupSince = 0;      // 오류 정리가 시작된 시각(Date.now() — 그 상태를 처음 그린 때), 정리 중이 아니면 0
let problemShown = null;   // '문제' 카드가 지금 보이는가(init이 받는다 — 없으면 진단이 있는지로 본다)
let shownReasonDetail = "";   // 이유 줄 '▸ 자세히'에 지금 들어 있는 서버 원문 — 같으면 다시 채우지 않는다(펼친 글·선택이 5초마다 지워지지 않게)
let infoSig = "";             // 지금 그려진 정보 줄의 서명(보이는 칸 목록) — 같으면 다시 그리지 않는다(renderInfo — 글자 선택·화면 낭독기 위치가 5초마다 풀리지 않게)

/** 부품 하나의 HTML — 이름 ● 상태어(처음엔 꺼짐). 고정 문구뿐. */
function partHtml(p) {
  return `<span class="part" id="mon-part-${p.id}">${t(p.name)} <b class="st-stopped" id="mon-part-${p.id}-dot" aria-hidden="true">●</b> ` +
    `<span class="part-word" id="mon-part-${p.id}-word">${t("꺼짐")}</span></span>`;
}

/** 대화 모델 문제 이유 줄(처음엔 숨김) — 쉬운 문장은 render가 textContent로 넣고, 서버 원문은 '▸ 자세히'(fillMore), [대화 모델로 가기]는
 *  tabs/monitoring.js가 배선한다. 고정 문구뿐. */
function reasonRowHtml() {
  return `
      <div class="llm-reason" id="mon-llm-reason" hidden>
        <div class="row"><span id="mon-llm-reason-text"></span><button id="mon-llm-reason-go">${goLabel("llm")}</button></div>
        ${moreHtml("mon-llm-reason-more")}
      </div>`;
}

/** 카드 HTML — 부품 줄 바로 아래 대화 모델 이유 줄, 그 아래 정보 줄, rows는 그 아래에 붙일 HTML(부르는 쪽의 고정 틀). 고정 문구뿐.
 *  카드 틀은 role=group(이름표 = 큰 문장)·tabindex="-1" — '문제' 카드를 닫으면 포커스를 받는다(focusCard). */
export function cardHtml(rows = "") {
  return `
    <div class="card status-card" id="mon-status" tabindex="-1" role="group" aria-labelledby="mon-status-line">
      <div class="row">
        <span class="status-dot dot-stopped" id="mon-status-dot" aria-hidden="true"></span>
        <span class="status-line" id="mon-status-line" role="status">${t("서버가 꺼져 있습니다")}</span>
        <span class="spacer"></span>
        <button id="mon-restart" hidden>${t("다시 시작")}</button>
        <button id="mon-startstop" class="accent">${t("시작")}</button>
      </div>
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>${reasonRowHtml()}
      <div class="info-row" id="mon-info"></div>${rows}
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
  // 준비됨까지 봤다 — 외부 서비스 모드는 대화 모델 키가 없어도 서버가 응답하면(수신 준비됨) 그 '문제' 상태가 곧 켜진 상태다
  if (head.kind === "ready" || (head.kind === "problem" && apiMode(st) && st.in === "running(ready)")) wasReady = true;
  // 기동·다시 시도가 시작됐거나(launching) 깨끗이 멈췄다(부품이 모두 꺼짐 — 사용자 정지·다시 시작의 정지 단계) — 다음 실패는 "켜지
  // 못했습니다". 메인만 사라진 "stopped"(자식은 아직 실행 중 — 감독자가 진단을 내기 전에 폴러가 먼저 본 충돌)에서는 지우지 않는다
  else if (launching(st) || cleanStop(st)) wasReady = false;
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

/** 상태 카드 틀로 포커스를 옮긴다 — '문제' 카드를 닫은 뒤(tabs/monitoring.js), '처음 설정'이 닫히거나 그 ⑤ [시작]이 꺼질 때
 *  (setup_card.js — focusStatus로 받는다), 이 카드의 버튼이 잠기거나 숨을 때(renderButtons). 주 버튼이 아니다(누르고 있던 Enter가 그
 *  버튼을 누른다), role=status 큰 문장도 아니다(카드 틀은 role=group — 이름표가 큰 문장이라 화면 낭독기가 지금 상태를 읽는다). */
export function focusCard() {
  const card = document.getElementById("mon-status");
  if (card) card.focus();
}

/** 켜져 있거나 켜는 중인가(메인 생존·다시 시작·메인이 뜨기 전 기동 단계) — 주 버튼이 [중지]이고, tabs/monitoring.js의 [시작]/[중지]를
 *  가른다. 공용 판정 service_state.serverBusy에서 메인 없이 남은 보조 서버만 뺀다(helpers: false) — 그 상태의 홈은 예전처럼 꺼짐·[시작]이다
 *  (캐릭터 탭 [컨셉 만들기]는 그 서버도 막는다). 기동 단계(launching)·깨끗한 정지(cleanStop)도 공용 모듈의 판정이다. */
export function active(s) {
  return serverBusy(s, { helpers: false });
}

/** 외부 서비스 모드 스냅샷인가(llm_backend.active "api"). */
function apiMode(s) {
  return Boolean(s.llm_backend && s.llm_backend.active === "api");
}

/** 큰 문장과 점 색 — {kind: ready | starting | stopped | failed | problem, text(번역됨)}. 켜지 못함·멈춤은 error_hint, 또는 메인이
 *  내려간 뒤의 진단으로 본다 — overall "오류 발생"은 [다시 시도] 직후에도 남아 있다(그때는 켜는 중 — launching). */
function headline(s, opts) {
  if (s.error_hint || (s.diagnosis && !s.running)) return { kind: "failed", text: failedText(s) };
  if (s.overall === "restarting") return { kind: "starting", text: t("다시 시작하는 중… 잠시 기다려 주세요") };
  if (!s.running) {
    // 다시 시작의 정지 단계(감독자 _restart_locked → _stop_locked)는 사용자 정지와 같은 평범한 "stopped"를 내서 0.4초쯤 "꺼져 있습니다"가
    // 보인다 — 스냅샷만으로는 가를 수 없어 고치려면 서버가 그동안 overall을 "restarting"으로 둬야 한다(여기서는 고치지 않는다)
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

/** 주 버튼(시작·중지·다시 시도·다시 시작하는 중…)과 [다시 시작](켜져 있고 서버가 응답할 때만 — 예전 버튼 사양 표와 같은 조건,
 *  공용 service_state.restartShown: [설정 적용] 풍선이 이 버튼을 가리킬지도 같은 판정이다).
 *  켜는 중(메인이 뜨기 전 포함)은 [중지]이고 잠그지 않는다. 잠그는 것은 다시 시작하는 동안과 오류 정리 중(켜지 못함·멈춤인데 메인이
 *  아직 살아 있다 — 감독자가 곧 모두 내린다. 그때 [중지]를 누르면 사용자 정지가 되어 진단까지 지운다 — 정리가 시작된 뒤 15초까지만,
 *  cleanupLocked)뿐이고, 그때 [다시 시작]도 숨긴다. 잠기거나 숨는 버튼이 포커스를 들고 있으면(키보드로 [다시 시작]·[중지]를 누른 뒤)
 *  바꾸기 전에 카드 틀로 옮긴다 — 꺼지거나 숨은 버튼에서는 포커스가 body로 떨어진다('처음 설정'이 저절로 접힐 때와 같은 안전장치). */
function renderButtons(s, kind) {
  const main = document.getElementById("mon-startstop");
  const restart = document.getElementById("mon-restart");
  if (!main || !restart) return;
  const restarting = s.overall === "restarting";
  const cleanup = cleanupLocked(kind === "failed" && Boolean(s.running));
  const on = active(s);
  let label;
  if (restarting) label = t("다시 시작하는 중…");
  else if (on) label = t("중지");
  else label = kind === "failed" ? t("다시 시도") : t("시작");
  const lock = restarting || cleanup;
  const hideRestart = !restartShown(s);     // 켜지 못함·멈춤(kind "failed")이면 숨는다 — 메인이 살아 있으면 그 표시는 error_hint다
  if ((lock && document.activeElement === main) || (hideRestart && document.activeElement === restart)) focusCard();
  setText(main, label);
  main.disabled = lock;
  main.classList.toggle("accent", !on);   // 켜기·다시 시도는 파란 주 버튼, 중지는 보통 버튼
  restart.hidden = hideRestart;
}

/** 오류 정리 잠금 — failedRunning(켜지 못함·멈춤인데 메인이 아직 살아 있다)을 처음 그린 시각을 기억하고 그 뒤 CLEANUP_LOCK_MS 동안만
 *  참이다. 정리 상태를 벗어나면 시각을 지운다. render는 상태가 올 때와 홈이 보이는 동안 5초 실행 정보 갱신마다 불리므로 시각 비교로
 *  충분하다 — 한도가 지난 뒤의 첫 다시 그리기에서 [중지]가 풀린다. */
function cleanupLocked(failedRunning) {
  if (!failedRunning) {
    cleanupSince = 0;
    return false;
  }
  if (!cleanupSince) cleanupSince = Date.now();
  return Date.now() - cleanupSince < CLEANUP_LOCK_MS;
}

/** 부품 하나의 모양 — {key(plainState의 key, 캐릭터 앱이 연결 없음이면 "idle"), cls(색 — style.css .st-*), text(번역된 상태어)}.
 *  대화 모델·목소리·음성 인식은 공용 service_state.partState가 판정한다(저장된 설정에서 끈 것은 '사용 안 함', 메인이 내려가 있으면
 *  '문제 있음'(지난 기동이 남긴 error)은 꺼짐 — 원인은 '문제' 카드가 말한다). 목소리·듣기 탭 '듣기' 카드의 상태 줄이 같은 함수를 쓴다. */
function partView(s, id, opts) {
  if (id === "apps") return appsView(s, opts);
  return viewOf(partState(s, id, opts));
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

/** 대화 모델 문제 이유 줄 — 외부 서비스 모드에서 대화 모델이 '문제 있음'이고 서버가 이유(reason)를 줬을 때만 보인다. 보이는 줄은 쉬운
 *  문장(reasonSentence)이고, 서버 원문(번역된 reason — HTTP 번호·예외 원문일 수 있다)은 '▸ 자세히'에만 넣는다(쉬운 문장과 같으면 뺀다).
 *  키 미설정은 원문("API 키가 저장돼 있지 않습니다 — 관리 패널의 …")이 쉬운 문장과 같은 말이라 더할 것이 없어 '▸ 자세히'를 두지 않는다 — 키 거부(HTTP 번호)·주소
 *  없음·연결 실패 원문은 그대로 둔다. 로컬 모드의 reason(설정·자동 같은 백엔드 결정 사유)은 문제의 이유가 아니라 쓰지 않는다. 서버 문구는
 *  textContent로만. */
function renderReason(s, opts) {
  const row = document.getElementById("mon-llm-reason");
  if (!row) return;
  const b = s.llm_backend;
  const show = apiMode(s) && Boolean(b.reason) && partView(s, "llm", opts).key === "problem";
  const sentence = show ? reasonSentence(b) : "";
  const raw = show ? tMsg(b, "reason") : "";
  setText(document.getElementById("mon-llm-reason-text"), sentence);
  const detail = raw === sentence || (show && reasonTemplate(b) === REASON_KEY_MISSING) ? "" : raw;
  if (detail !== shownReasonDetail) {
    shownReasonDetail = detail;
    fillMore("mon-llm-reason-more", detail ? [detail] : []);
  }
  row.hidden = !show;
}

/** 서버 이유 템플릿(reason_i18n.tpl — 번역 전 원문 틀, 없으면 원문 reason). 쉬운 문장을 고르고 '▸ 자세히'를 둘지 정하는 데만 쓴다. */
function reasonTemplate(b) {
  return (b.reason_i18n && b.reason_i18n.tpl) || b.reason;
}

/** 이유 → 이 카드의 쉬운 문장(번역됨) — 서버 이유 템플릿(reasonTemplate)으로 고른다. 넷 다 같은 꼴(무엇이 문제인지 — 어디서 무엇을
 *  할지)이고 서버 문구는 그대로 쓰지 않는다(원문은 '▸ 자세히' — 키 미설정은 빼고). 키 미설정·키 거부·주소 없음 말고는(연결 실패·
 *  HTTP 오류·예외 원문) 연결하지 못했다는 문장. */
function reasonSentence(b) {
  const tpl = reasonTemplate(b);
  if (tpl === REASON_KEY_MISSING) return t("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요");
  if (tpl === REASON_KEY_REJECTED) return t("API 키가 거부됐습니다 — 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요");
  if (tpl === REASON_NO_ADDRESS) return t("서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣고 [설정 적용]을 누르세요");
  return t("외부 서비스에 연결하지 못했습니다 — 인터넷 연결과 대화 모델 탭의 설정을 확인하세요");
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
 * xAI (Grok)" — 말투 칸 없음, 서비스 이름이 이미 괄호를 가질 수 있어 바깥 괄호는 두지 않는다). info = {mode: "local" | "api",
 * model: 이름(null = 고르지 않음, undefined = 아직 모름 — 칸을 빼고 그린다), lora: 이름("" = 없음, null·undefined = 모름 — 칸을 뺀다),
 * service: 서비스 이름 또는 null}. 폴더·파일 이름은 사용자 데이터라 data-user-text 칸에 textContent로만 넣는다(기본 화면 글 검사에서
 * 뺀다 — 스펙 §9-1). 보이는 칸 목록의 서명이 직전과 같고 줄에 이미 내용이 있으면 다시 그리지 않는다 — 부르는 쪽(renderStatus)은 5초
 * 실행 정보 갱신·상태 틀·저장된 설정 다시 읽기마다 부르는데, 그때마다 줄을 갈아 끼우면 끌어 잡은 글자 선택과 화면 낭독기 위치가
 * 풀린다(tabs/monitoring.js의 clientsSig와 같은 방식).
 */
export function renderInfo(info) {
  const el = document.getElementById("mon-info");
  if (!el) return;
  const api = info.mode === "api";
  const items = [];   // 보일 칸 [이름표, 값, 사용자 데이터인가] — 그릴 내용이자 서명
  if (info.model !== undefined) {
    if (info.model) items.push([t("대화 모델:"), info.model, true]);
    else items.push([t("대화 모델:"), t("고르지 않음"), false]);
  }
  if (!api && info.lora !== null && info.lora !== undefined) {
    if (info.lora) items.push([t("캐릭터 말투(LoRA):"), info.lora, true]);
    // 정보 줄의 값 — 영어는 줄 가운데라 소문자("… (LoRA): none (original style)"). 같은 원문을 쓰는 대화 모델 탭 드롭다운 항목
    // (llm/model_select.js NONE_TEXT — 영어 "None (original style)")과 따로 옮긴다
    else items.push([t("캐릭터 말투(LoRA):"), t("없음 (원래 말투)", { ctx: "홈 정보 줄" }), false]);
  }
  items.push([t("처리:"), api ? (info.service ? t("외부 서비스 {0}", info.service) : t("외부 서비스")) : t("이 컴퓨터"), false]);
  const sig = JSON.stringify(items);
  if (sig === infoSig && el.firstChild) return;
  infoSig = sig;
  el.replaceChildren();
  for (const [label, value, userText] of items) addItem(el, label, value, userText);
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
