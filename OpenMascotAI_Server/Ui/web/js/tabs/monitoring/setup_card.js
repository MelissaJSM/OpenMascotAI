// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/setup_card.js
// 홈 '처음 설정' 카드(스펙 2026-10-13 control-panel-ui §3-2) — 여섯 단계, 단계마다 상태 글 칩(완료 · 할 차례 · 대기 · 선택)과 바로 가기(goto.js):
//   ① 필요한 파일 받기(N/M) → 다운로드   ② 대화 모델 고르기 → 대화 모델(받을 수 있는 대화 모델이 있으면 "다운로드 탭에서 받은 뒤 고르세요",
//   없으면 "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다 [방법 보기 ↗]", 판정 원문 model.tech는 '▸ 자세히')   ③ 캐릭터 정하기 →
//   캐릭터   ④ 목소리 켜기 → 목소리·듣기(선택 단계 — 켜면 완료)   ⑤ 서버 시작(①·②가 끝나면 누를 수 있다)   ⑥ 캐릭터 앱 켜기 → 기기 연결(안내만 —
//   캐릭터 앱을 대신 실행하지 않는다, 공통 설계 결정 2. 하나라도 연결되면 완료).
// 구조: 카드 틀은 role=group·tabindex=-1·aria-labelledby=제목(키보드로 닫거나 다시 연 뒤 포커스를 받는다), 단계는 <ol>/<li>(role=list·
// listitem — list-style: none에서도 목록으로 읽히게). 번호 ①~⑥은 끝까지 보이고, 상태는 색이 아니라 글 칩으로 말한다(화면 낭독기).
// 보이는 규칙: ①~③ 중 빠진 것을 본 적이 있으면(이 창 세션 동안 기억 — sessionStorage라 새로 읽거나 언어를 바꿔도 이어진다, 막힌 환경이면
// 이 페이지 동안만) ④를 뺀 다섯 단계를 다 마칠 때까지 홈 맨 위에 남는다 — 다 마치면 저절로 접히고(숨김) 그 기억도 지운다. [닫기]는 이 창
// 세션 동안만 닫는다(같은 방식으로 기억). 접히거나 닫혀 있으면 홈 맨 아래 "처음 설정 다시 보기"가 다시 연다(다시 연 카드는 다 마쳐도
// [닫기] 전까지 남는다). 예전의 영구 숨김(localStorage oma.setupCardClosed)은 읽지 않고 지운다.
// 포커스: [닫기]를 누르면 부르는 쪽이 준 focusStatus()로 상태 카드 틀에(카드가 포커스를 든 채 숨으면 paint가 옮긴다 — 저절로 접힐
// 때도 같다), 다시 열면 카드 틀에 둔다 — 누른 버튼이 숨으면 포커스가 body로 떨어져 키보드 사용자가 맨 위부터 다시 탭해야 한다.
// ⑤ [시작]이 포커스를 든 채 꺼져도(서버가 켜지는 순간) 먼저 상태 카드 틀로 옮긴다.
// 다시 그리기: render는 5초 실행 정보 갱신·상태 틀·설정 다시 읽기마다 불린다 — 안 바뀐 단계와 '▸ 자세히'는 건드리지 않는다(끌어 잡은 글자
// 선택·펼침·화면 낭독기 위치가 풀리지 않게 — status_card.js의 shownReasonDetail·renderInfo와 같은 방식).
// 그리기·배선만 한다 — 준비 점검(GET /api/setup-check)·서버 상태·연결 기기·저장된 설정은 tabs/monitoring.js가 render(view)로 준다.
// 서버 문구(대화 모델 문제·판정 원문)는 tMsg, 사용자 데이터(모델 이름)는 data-user-text 칸에 textContent로만.
// EN: Home "First-time setup" card — six steps in an <ol>, each with a text status chip (done / up next / waiting / optional) and a jump
//     button; shows itself while steps 1–3 were seen incomplete (remembered for the window session), folds away when everything is
//     done, [Close] hides it for this browser session and the "Show first-time setup again" link at the bottom reopens it. Focus moves to
//     the status card after [Close] (and when step 5's focused [Start] gets disabled) and to the card after reopening; unchanged steps
//     and the Details fold are not redrawn on the 5-second refreshes, so a text selection survives.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { pageUrl } from "../../docs.js";
import { essentialNames } from "../../essentials.js";
import { goLabel, goTab } from "../../goto.js";
import { language, t, tMsg } from "../../i18n.js";

// 단계 — id·번호 표시·이름(화살표 함수 — 그릴 때 t()를 불러 번역 표가 올라온 뒤에 평가된다)·바로 가기 탭(goto.js — 비면 [시작] 버튼)·선택
// 단계(다 마쳤는지에 세지 않는다)
const STEPS = [
  { id: "files", mark: "①", name: () => t("필요한 파일 받기"), go: "library" },
  { id: "model", mark: "②", name: () => t("대화 모델 고르기"), go: "llm" },
  { id: "character", mark: "③", name: () => t("캐릭터 정하기"), go: "character" },
  { id: "voice", mark: "④", name: () => t("목소리 켜기"), go: "ttsfilter", optional: true },
  // 문맥을 붙인 원문 — 예전에 같은 원문 "서버 시작"을 쓰던 서버 시작 실패 알림(영어 "Start server")과 따로 옮겼다. 그 알림은 이제
  // 한 문장("서버를 켜지 못했습니다: {0}" — tabs/monitoring.js)이라 이 단계 이름만 남았다
  { id: "start", mark: "⑤", name: () => t("서버 시작", { ctx: "처음 설정 단계" }), go: "" },
  { id: "apps", mark: "⑥", name: () => t("캐릭터 앱 켜기"), go: "devices" },
];
const CLOSED_KEY = "oma.setupClosed";          // [닫기] — 이 창 세션 동안만(sessionStorage)
const SEEN_KEY = "oma.setupSeen";              // ①~③ 중 빠진 것을 본 적이 있다 — 이 창 세션 동안(sessionStorage), 다 마치면 지운다
const OLD_CLOSED_KEY = "oma.setupCardClosed";  // 예전 영구 숨김(localStorage) — 읽지 않고 지운다(스펙 §3-2)
const here = { [CLOSED_KEY]: false, [SEEN_KEY]: false };   // sessionStorage가 막힌 환경에서도 이 페이지 동안은 기억하게
let reopened = false;         // "처음 설정 다시 보기"로 열었다 — 다 마쳐도 [닫기] 전까지 보인다
let onStart = () => {};       // ⑤ [시작] — tabs/monitoring.js가 준다(준비 점검 확인 창을 거치는 시작)
let focusStatus = () => {};   // 카드가 닫히면 포커스를 둘 곳 — tabs/monitoring.js가 준다(상태 카드 틀)
let last = null;              // 마지막 render(view) — [닫기]·다시 보기 뒤 다시 그린다
const stepSigs = new Map();   // 단계 id → 지금 그려진 내용의 서명 — 같으면 다시 그리지 않는다(글자 선택·화면 낭독기 위치 유지)
let shownTech = "";           // ②의 '▸ 자세히'에 지금 들어 있는 판정 원문 — 같으면 다시 채우지 않는다(펼침·글자 선택 유지)

/** 단계 한 칸 HTML — 번호·이름·상태 글 칩·안내 글·바로 가기(또는 [시작]). ②는 모델 안내 줄·'▸ 자세히'를 더 둔다. 고정 문구뿐. */
function stepHtml(s) {
  const btn = s.go ? `<button data-go="${s.go}">${goLabel(s.go)}</button>`
    : `<button id="mon-setup-start" class="accent">${t("시작")}</button>`;
  return `<li class="setup-step" id="mon-step-${s.id}" role="listitem">` +
    `<div class="row setup-step-head"><span class="step-mark">${s.mark}</span>` +
    `<span class="step-name">${s.name()}</span><span class="step-state" id="mon-step-${s.id}-state"></span>` +
    `<span class="step-text" id="mon-step-${s.id}-text"></span>${btn}</div>` +
    (s.id === "model" ? modelExtraHtml() : "") +
    `</li>`;
}

/** ②의 덧붙임 — 받을 수 있는 대화 모델이 아직 없을 때의 안내와 방법 보기 링크(처음엔 숨김), 판정 원문을 담을 '▸ 자세히'. */
function modelExtraHtml() {
  return `<div class="step-extra" id="mon-step-model-hint" hidden>` +
    `<span class="muted">${t("직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span> ` +
    `<a class="docs-inline" id="mon-step-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>` +
    moreHtml("mon-step-model-more");
}

/** 카드 HTML — 처음엔 숨김(render가 보이는 규칙대로 연다). 카드 틀은 role=group(이름표 = 제목)·tabindex="-1" — 키보드로 닫거나 다시 연 뒤
 *  포커스를 받는다. 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card notice setup-card" id="mon-setup" role="group" aria-labelledby="mon-setup-title" tabindex="-1" hidden>
      <div class="row card-head"><h3 id="mon-setup-title">${t("처음 설정")}</h3><span class="spacer"></span>
        <button id="mon-setup-close" title="${t("이 안내를 닫습니다 — 홈 맨 아래 '처음 설정 다시 보기'로 다시 열 수 있습니다")}">${t("닫기")}</button></div>
      <div class="muted">${t("처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마치세요.")}</div>
      <ol class="setup-steps" role="list">${STEPS.map(stepHtml).join("")}</ol>
    </div>`;
}

/** 홈 맨 아래 "처음 설정 다시 보기" 자리 — 카드가 접히거나 닫혀 있을 때만 보인다. 고정 문구뿐. */
export function reopenHtml() {
  return `
    <div class="setup-reopen" id="mon-setup-reopen" hidden>
      <button type="button" class="link-btn" id="mon-setup-reopen-btn">${t("처음 설정 다시 보기")}</button>
    </div>`;
}

/** 버튼을 배선한다. opts.onStart() — ⑤ [시작](tabs/monitoring.js의 시작 — 준비 점검 확인 창 포함), opts.focusStatus() — 카드가 포커스를
 *  든 채 숨거나([닫기]·저절로 접힘) ⑤ [시작]이 포커스를 든 채 꺼질 때 포커스를 둘 상태 카드 틀(status_card.js focusCard). 부팅 때 한 번. */
export function init(opts = {}) {
  if (typeof opts.onStart === "function") onStart = opts.onStart;
  if (typeof opts.focusStatus === "function") focusStatus = opts.focusStatus;
  try { window.localStorage.removeItem(OLD_CLOSED_KEY); } catch (_) { /* 막힌 환경 — 읽지 않으니 남아도 상관없다 */ }
  const card = document.getElementById("mon-setup");
  card.addEventListener("click", (e) => {
    const go = e.target && e.target.closest && e.target.closest("button[data-go]");
    if (go) goTab(go.dataset.go, go.dataset.key || "");   // ③은 비어 있는 칸으로(paintStep이 단 data-key)
  });
  document.getElementById("mon-setup-start").addEventListener("click", () => onStart());
  // 누른 [닫기]가 카드와 함께 숨는다 — 포커스는 paint가 상태 카드 틀로 옮긴다([닫기]는 카드 안이라 숨기기 전에 포커스를 든 것으로 본다)
  document.getElementById("mon-setup-close").addEventListener("click", () => {
    reopened = false;
    setFlag(CLOSED_KEY, true);
    paint();
  });
  document.getElementById("mon-setup-reopen-btn").addEventListener("click", () => {
    reopened = true;
    setFlag(CLOSED_KEY, false);
    paint();
    if (!card.hidden) {
      card.scrollIntoView({ block: "nearest" });
      card.focus({ preventScroll: true });   // 누른 링크가 숨는다 — 포커스를 다시 연 카드 틀로(이름표 = 제목)
    }
  });
  const doc = document.getElementById("mon-step-model-doc");
  if (doc) doc.href = pageUrl("llm", language());   // 설명서 '대화 모델' 쪽 — 모델 폴더에 직접 넣는 법과 외부 서비스 안내
}

/** 이 창 세션 동안 기억하는 표시가 켜져 있는가 — 이 페이지에서 켰거나 sessionStorage에 있다(막힌 환경이면 앞쪽만). */
function flagOn(key) {
  if (here[key]) return true;
  try { return window.sessionStorage.getItem(key) === "1"; } catch (_) { return false; }
}

/** 표시를 켜거나 지운다 — 이 창 세션 동안만 기억한다(막힌 환경이면 이 페이지 동안만). */
function setFlag(key, on) {
  here[key] = on;
  try {
    if (on) window.sessionStorage.setItem(key, "1");
    else window.sessionStorage.removeItem(key);
  } catch (_) { /* 막힌 환경 — here로만 */ }
}

/** [닫기]로 닫혀 있는가 — 이 페이지에서 닫았거나 이 창 세션에서 닫았다(sessionStorage). */
function isClosed() {
  return flagOn(CLOSED_KEY);
}

/**
 * 카드를 다시 그린다. view = {setup: GET /api/setup-check 응답(없으면 null — 아무것도 보이지 않는다), voiceOn: 저장된 목소리 사용(모르면
 * undefined), started: 이번 세션에 서버가 준비까지 갔다(또는 처음부터 켜져 있었다), running: 메인 서버가 살아 있다, appsSeen: 이번
 * 세션에 캐릭터 앱이 하나라도 연결됐다, modelsAvailable: 다운로드 탭에 받을 수 있는 대화 모델이 있다(모르면 null)}.
 */
export function render(view) {
  last = view;
  paint();
}

/** 보이는 규칙대로 카드·"다시 보기" 줄을 보이거나 숨기고, 보이면 안 바뀐 것은 건드리지 않고 바뀐 단계만 그린다. */
function paint() {
  const card = document.getElementById("mon-setup");
  const reopen = document.getElementById("mon-setup-reopen");
  if (!card || !reopen) return;
  const v = last;
  if (!v || !v.setup) {
    card.hidden = true;
    reopen.hidden = true;
    return;
  }
  const steps = computeSteps(v);
  const incomplete = !(steps.files.done && steps.model.done && steps.character.done);
  const allDone = STEPS.every((s) => s.optional || steps[s.id].done);
  let seen = flagOn(SEEN_KEY);
  if (incomplete && !seen) {                  // 빠진 것을 처음 봤다 — 그 뒤로는 다 마칠 때까지(새로 읽어도) 보인다
    seen = true;
    setFlag(SEEN_KEY, true);
  } else if (allDone && seen) {               // 다 마쳤다 — 접히고, 이 창 세션에서는 더 이어 보이지 않는다
    seen = false;
    setFlag(SEEN_KEY, false);
  }
  const hadFocus = card.contains(document.activeElement);   // 숨기기 전에 본다 — 숨으면 포커스가 body로 떨어진다
  card.hidden = isClosed() || !(reopened || (seen && !allDone));
  reopen.hidden = !card.hidden;
  if (card.hidden) {
    if (hadFocus) focusStatus();              // 포커스를 든 채 숨었다([닫기]·저절로 접힘) — 상태 카드 틀로
    return;
  }
  let current = null;                        // 할 차례 = 순서대로 처음 덜 된 단계(선택 단계는 세지 않는다)
  for (const s of STEPS) {
    const step = steps[s.id];
    if (!current && !s.optional && !step.done) current = s.id;
    // 칩 글 — '완료'·'선택'은 다른 곳의 같은 원문(영어 Done·Select)과 따로 옮긴다(영어 칩은 모두 소문자: done·optional·up next·waiting)
    const state = step.done ? t("완료", { ctx: "처음 설정 단계" }) : s.optional ? t("선택", { ctx: "처음 설정 단계" })
      : current === s.id ? t("할 차례") : t("대기");
    paintStep(s, step, state, current === s.id);
  }
  paintModelExtra(v, steps.model);
  paintStart(v, steps);
}

/** 점검 결과·상태 → 단계별 {done, text, name?(사용자 데이터 — 모델 이름), key?(바로 가기가 갈 설정 칸 — ③의 빈 칸)}. 문구는 번역된 쉬운
 *  말(서버 사유는 tMsg). */
function computeSteps(v) {
  const d = v.setup;
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const missing = ess.missing || [];
  const model = d.model || {};
  const ch = d.character || {};
  const api = model.mode === "api";
  // 외부 서비스 모드는 그 모드에 필요한 것(감정 분석 + 켠 기능의 엔진)만 센다(서버 readiness.required_essentials) — [전부 받기]는
  // 쓰지 않는 엔진까지 받으므로 빠진 항목만 받으라고 한다. 버튼 이름은 다운로드 탭의 그 버튼 글(tabs/library.js #lib-download-all) 그대로
  let filesText;
  if (api) {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭에서 그 항목만 받으세요 (외부 서비스에 필요한 것만)", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음 (외부 서비스에 필요한 것만)", ess.ok, ess.total);
  } else {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 받기]로 받으세요", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음", ess.ok, ess.total);
  }
  // 이 컴퓨터 모드에서 아무것도 안 골랐고(name 없음) 받을 수 있는 모델이 있으면(또는 아직 모르면) 다운로드 탭에서 받는 것부터 안내한다 —
  // 받을 수 있는 모델이 없으면 그 말 대신 아래 '직접 구한 모델…' 안내(paintModelExtra)가 길을 말한다
  let modelText;
  if (model.ok) modelText = api ? t("준비됨 (외부 서비스)") : t("준비됨");
  else if (api) modelText = t("{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  else if (!model.name && v.modelsAvailable !== false) modelText = t("다운로드 탭에서 대화 모델을 받은 뒤 대화 모델 탭에서 고르고 [설정 적용]을 누르세요");
  else modelText = t("{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", tMsg(model, "problem"));
  let startText;
  if (v.started) startText = t("이번에 서버를 켰습니다");
  else if (d.ready) startText = t("준비가 끝났습니다 — [시작]을 누르세요. 대화 모델을 불러오는 데 수십 초 걸릴 수 있습니다");
  else startText = t("①·②를 마치면 시작할 수 있습니다");
  // ③은 준비 점검(readiness — 이름과 컨셉이 둘 다 있어야 완료)과 같은 두 칸을 캐릭터 탭의 칸 이름 그대로 말한다 — '성격·특성'은 컨셉을
  // 만드는 재료일 뿐이고 대화는 '캐릭터 컨셉' 글을 쓴다(스펙 §4-5). 점검이 두 칸을 따로 알려 주므로(character.name·concept) 하나만
  // 비었으면 그 칸만 말한다. [설정 적용]은 사이드바 왼쪽 아래의 그 버튼
  let characterText;
  if (ch.ok) characterText = t("이름과 컨셉이 정해져 있습니다");
  else if (ch.name === true) characterText = t("캐릭터 탭에서 캐릭터 컨셉을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)");
  else if (ch.concept === true) characterText = t("캐릭터 탭에서 캐릭터 이름을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)");
  else characterText = t("캐릭터 탭에서 캐릭터 이름과 캐릭터 컨셉을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)");
  return {
    files: { done: !missing.length, text: filesText },
    model: { done: Boolean(model.ok), text: modelText, name: model.ok ? (model.name || "") : "" },
    character: { done: Boolean(ch.ok), text: characterText,
                 key: ch.ok ? "" : ch.name === true ? "CHARACTER_CONCEPT" : "CHARACTER_NAME" },
    voice: { done: v.voiceOn === true, text: v.voiceOn === true ? t("켜져 있습니다")
      : t("켜면 캐릭터가 소리 내어 말합니다 — 목소리·듣기 탭에서 켜고 [설정 적용]을 누르세요") },
    start: { done: Boolean(v.started), text: startText },
    apps: { done: Boolean(v.appsSeen), text: v.appsSeen ? t("캐릭터 앱이 연결됐습니다")
      : t("이 컴퓨터: OpenMascotAI를 실행하세요 · 다른 컴퓨터: 기기 연결 탭에서 접속을 허용하세요") },
  };
}

/** 단계 한 칸 — 상태 칩·안내 글(모델 이름은 data-user-text 칸에). 지금 그려진 것과 서명(끝냄·할 차례·칩·모델 이름·글)이 같으면 건드리지
 *  않는다 — render는 5초 실행 정보 갱신·상태 틀·설정 다시 읽기마다 불리고, 그때마다 글 칸을 갈아 끼우면 끌어 잡은 글자 선택과 화면 낭독기
 *  위치가 풀린다. 번호(①~⑥)는 고정 — 끝낸 단계도 번호를 바꾸지 않는다(상태는 글 칩이 말한다). */
function paintStep(s, step, state, current) {
  const row = document.getElementById(`mon-step-${s.id}`);
  const text = document.getElementById(`mon-step-${s.id}-text`);
  const chip = document.getElementById(`mon-step-${s.id}-state`);
  if (!row || !text || !chip) return;
  const sig = JSON.stringify([step.done, current, state, step.name || "", step.text, step.key || ""]);
  if (stepSigs.get(s.id) === sig) return;
  stepSigs.set(s.id, sig);
  // 바로 가기가 갈 칸 — ③은 비어 있는 칸(캐릭터 이름이나 컨셉, goto.js revealSetting)으로 간다(예전에는 탭 맨 위로만 — 관리 패널 5c 후속, 계획 8)
  const go = row.querySelector("button[data-go]");
  if (go) go.dataset.key = step.key || "";
  row.classList.toggle("done", step.done);
  row.classList.toggle("current", current);
  chip.textContent = state;
  text.replaceChildren();
  if (step.name) {
    const name = document.createElement("span");
    name.dataset.userText = "";
    name.textContent = step.name;
    text.append(name, document.createTextNode(" — "));
  }
  text.append(document.createTextNode(step.text));
}

/** ②의 덧붙임 — 이 컴퓨터 모드에서 아직 못 골랐고 받을 수 있는 대화 모델이 없으면 방법 안내, 판정 원문(model.tech)은 '▸ 자세히'. 원문은
 *  바뀔 때만 다시 채운다(펼쳐 둔 상자·끌어 잡은 글자 선택이 5초마다 지워지지 않게). */
function paintModelExtra(v, step) {
  const model = (v.setup && v.setup.model) || {};
  const hint = document.getElementById("mon-step-model-hint");
  if (hint) hint.hidden = step.done || model.mode === "api" || v.modelsAvailable !== false;
  const tech = step.done ? "" : tMsg(model, "tech");
  if (tech !== shownTech) {
    shownTech = tech;
    fillMore("mon-step-model-more", tech ? [tech] : []);
  }
}

/** ⑤ [시작] — ①·②가 끝났고 서버가 꺼져 있을 때만 누를 수 있다(스펙 §3-2). 키보드로 누른 [시작]이 포커스를 든 채 꺼지면(서버가
 *  켜지는 순간) 포커스가 body로 떨어진다 — 끄기 전에 상태 카드 틀로 옮긴다(숨을 때의 paint 안전장치와 같은 꼴). */
function paintStart(v, steps) {
  const btn = document.getElementById("mon-setup-start");
  if (!btn) return;
  const off = !(steps.files.done && steps.model.done) || Boolean(v.running);
  if (off && document.activeElement === btn) focusStatus();
  btn.disabled = off;
}
