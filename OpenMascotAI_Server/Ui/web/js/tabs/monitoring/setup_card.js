// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/setup_card.js
// 홈 '처음 설정' 카드(스펙 2026-10-13 control-panel-ui §3-2) — 여섯 단계, 단계마다 상태(✓ · 할 차례 · 대기 · 선택)와 바로 가기(goto.js):
//   ① 필요한 파일 받기(N/M) → 다운로드   ② 대화 모델 고르기 → 대화 모델(받을 수 있는 대화 모델이 아직 없으면 "직접 구한 모델을 넣거나
//   외부 서비스를 쓸 수 있습니다 [방법 보기 ↗]", 판정 원문 model.tech는 '▸ 자세히')   ③ 캐릭터 정하기 → 캐릭터   ④ 목소리 켜기(선택) →
//   목소리·듣기(목소리를 켜면 ✓)   ⑤ 서버 시작(①·②가 끝나면 누를 수 있다)   ⑥ 캐릭터 앱 켜기 → 기기 연결(안내만 — 캐릭터 앱을
//   대신 실행하지 않는다, 공통 설계 결정 2. 하나라도 연결되면 ✓).
// 보이는 규칙: ①~③ 중 빠진 것이 있으면 홈 맨 위에 뜨고, 그렇게 뜬 뒤에는 ④를 뺀 다섯 단계를 다 마칠 때까지 남는다 — 다 마치면 저절로
// 접힌다(숨김). [닫기]는 이 창 세션 동안만 닫는다(sessionStorage — 새로 읽어도 유지, 막힌 환경이면 이 페이지 동안만). 접히거나 닫혀
// 있으면 홈 맨 아래 "처음 설정 다시 보기"가 다시 연다(다시 연 카드는 다 마쳐도 [닫기] 전까지 남는다). 예전의 영구 숨김
// (localStorage oma.setupCardClosed)은 읽지 않고 지운다.
// 그리기·배선만 한다 — 준비 점검(GET /api/setup-check)·서버 상태·연결 기기·저장된 설정은 tabs/monitoring.js가 render(view)로 준다.
// 서버 문구(대화 모델 문제·판정 원문)는 tMsg, 사용자 데이터(모델 이름)는 data-user-text 칸에 textContent로만.
// EN: Home "First-time setup" card — six steps with done / up next / waiting / optional states and jump buttons; shows itself
//     while steps 1–3 are incomplete, folds away when everything is done, [Close] hides it for this browser session and the
//     "Show first-time setup again" link at the bottom reopens it.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { pageUrl } from "../../docs.js";
import { essentialNames } from "../../essentials.js";
import { goLabel, goTab } from "../../goto.js";
import { language, t, tMsg } from "../../i18n.js";

// 단계 — id·표시(번호)·이름(원문 — 그릴 때 t())·바로 가기 탭(goto.js — 비면 [시작] 버튼)·선택 단계(다 마쳤는지에 세지 않는다)
const STEPS = [
  { id: "files", mark: "①", name: "필요한 파일 받기", go: "library" }, // loc-key
  { id: "model", mark: "②", name: "대화 모델 고르기", go: "llm" }, // loc-key
  { id: "character", mark: "③", name: "캐릭터 정하기", go: "character" }, // loc-key
  { id: "voice", mark: "④", name: "목소리 켜기 (선택)", go: "ttsfilter", optional: true }, // loc-key
  { id: "start", mark: "⑤", name: "서버 시작", go: "" }, // loc-key
  { id: "apps", mark: "⑥", name: "캐릭터 앱 켜기", go: "devices" }, // loc-key
];
const CLOSED_KEY = "oma.setupClosed";          // [닫기] — 이 창 세션 동안만(sessionStorage)
const OLD_CLOSED_KEY = "oma.setupCardClosed";  // 예전 영구 숨김(localStorage) — 읽지 않고 지운다(스펙 §3-2)
let closedHere = false;       // 이 페이지에서 [닫기]를 눌렀다 — sessionStorage가 막힌 환경에서도 이 페이지 동안은 닫혀 있게
let reopened = false;         // "처음 설정 다시 보기"로 열었다 — 다 마쳐도 [닫기] 전까지 보인다
let incompleteSeen = false;   // 이 페이지에서 ①~③ 중 빠진 것을 본 적이 있다 — 그 뒤로는 다 마칠 때까지 보인다
let onStart = () => {};       // ⑤ [시작] — tabs/monitoring.js가 준다(준비 점검 확인 창을 거치는 시작)
let last = null;              // 마지막 render(view) — [닫기]·다시 보기 뒤 다시 그린다

/** 단계 한 줄 HTML — 표시(번호/✓)·이름·상태 칩·안내 글·바로 가기(또는 [시작]). ②는 모델 안내 줄·'▸ 자세히'를 더 둔다. 고정 문구뿐. */
function stepHtml(s) {
  const btn = s.go ? `<button data-go="${s.go}">${goLabel(s.go)}</button>`
    : `<button id="mon-setup-start" class="accent">${t("시작")}</button>`;
  return `<div class="setup-step" id="mon-step-${s.id}">` +
    `<div class="row setup-step-head"><span class="step-mark" data-mark="${s.mark}">${s.mark}</span>` +
    `<span class="step-name">${t(s.name)}</span><span class="step-state" id="mon-step-${s.id}-state"></span>` +
    `<span class="step-text" id="mon-step-${s.id}-text"></span>${btn}</div>` +
    (s.id === "model" ? modelExtraHtml() : "") +
    `</div>`;
}

/** ②의 덧붙임 — 받을 수 있는 대화 모델이 아직 없을 때의 안내와 방법 보기 링크(처음엔 숨김), 판정 원문을 담을 '▸ 자세히'. */
function modelExtraHtml() {
  return `<div class="step-extra" id="mon-step-model-hint" hidden>` +
    `<span class="muted">${t("직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span> ` +
    `<a class="docs-inline" id="mon-step-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>` +
    moreHtml("mon-step-model-more");
}

/** 카드 HTML — 처음엔 숨김(render가 보이는 규칙대로 연다). 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card notice" id="mon-setup" hidden>
      <div class="row card-head"><h3>${t("처음 설정")}</h3><span class="spacer"></span>
        <button id="mon-setup-close" title="${t("이 안내를 닫습니다 — 홈 맨 아래 '처음 설정 다시 보기'로 다시 열 수 있습니다")}">${t("닫기")}</button></div>
      <div class="muted">${t("처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마치세요.")}</div>
      ${STEPS.map(stepHtml).join("")}
    </div>`;
}

/** 홈 맨 아래 "처음 설정 다시 보기" 자리 — 카드가 접히거나 닫혀 있을 때만 보인다. 고정 문구뿐. */
export function reopenHtml() {
  return `
    <div class="setup-reopen" id="mon-setup-reopen" hidden>
      <button type="button" class="link-btn" id="mon-setup-reopen-btn">${t("처음 설정 다시 보기")}</button>
    </div>`;
}

/** 버튼을 배선한다. opts.onStart() — ⑤ [시작](tabs/monitoring.js의 시작 — 준비 점검 확인 창 포함). 부팅 때 한 번. */
export function init(opts = {}) {
  if (typeof opts.onStart === "function") onStart = opts.onStart;
  try { window.localStorage.removeItem(OLD_CLOSED_KEY); } catch (_) { /* 막힌 환경 — 읽지 않으니 남아도 상관없다 */ }
  document.getElementById("mon-setup").addEventListener("click", (e) => {
    const go = e.target && e.target.closest && e.target.closest("button[data-go]");
    if (go) goTab(go.dataset.go);
  });
  document.getElementById("mon-setup-start").addEventListener("click", () => onStart());
  document.getElementById("mon-setup-close").addEventListener("click", () => {
    reopened = false;
    setClosed(true);
    paint();
  });
  document.getElementById("mon-setup-reopen-btn").addEventListener("click", () => {
    reopened = true;
    setClosed(false);
    paint();
    const card = document.getElementById("mon-setup");
    if (card && !card.hidden) card.scrollIntoView({ block: "nearest" });
  });
  const doc = document.getElementById("mon-step-model-doc");
  if (doc) doc.href = pageUrl("llm", language());   // 설명서 '대화 모델' 쪽 — 모델 폴더에 직접 넣는 법과 외부 서비스 안내
}

/** [닫기]로 닫혀 있는가 — 이 페이지에서 닫았거나 이 창 세션에서 닫았다(sessionStorage). */
function isClosed() {
  if (closedHere) return true;
  try { return window.sessionStorage.getItem(CLOSED_KEY) === "1"; } catch (_) { return false; }
}

/** [닫기]·다시 보기 — 이 창 세션 동안만 기억한다(막힌 환경이면 이 페이지 동안만). */
function setClosed(on) {
  closedHere = on;
  try {
    if (on) window.sessionStorage.setItem(CLOSED_KEY, "1");
    else window.sessionStorage.removeItem(CLOSED_KEY);
  } catch (_) { /* 막힌 환경 — closedHere로만 */ }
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

/** 보이는 규칙대로 카드·"다시 보기" 줄을 보이거나 숨기고, 보이면 단계마다 그린다. */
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
  if (!(steps.files.done && steps.model.done && steps.character.done)) incompleteSeen = true;
  const allDone = STEPS.every((s) => s.optional || steps[s.id].done);
  card.hidden = isClosed() || !(reopened || (incompleteSeen && !allDone));
  reopen.hidden = !card.hidden;
  if (card.hidden) return;
  let current = null;                        // 할 차례 = 순서대로 처음 덜 된 단계(선택 단계는 세지 않는다)
  for (const s of STEPS) {
    const step = steps[s.id];
    if (!current && !s.optional && !step.done) current = s.id;
    const state = step.done ? "" : s.optional ? t("선택", { ctx: "처음 설정 단계" })
      : current === s.id ? t("할 차례") : t("대기");
    paintStep(s, step, state, current === s.id);
  }
  paintModelExtra(v, steps.model);
  paintStart(v, steps);
}

/** 점검 결과·상태 → 단계별 {done, text, name?(사용자 데이터 — 모델 이름)}. 문구는 번역된 쉬운 말(서버 사유는 tMsg). */
function computeSteps(v) {
  const d = v.setup;
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const missing = ess.missing || [];
  const model = d.model || {};
  const ch = d.character || {};
  const api = model.mode === "api";
  // 외부 서비스 모드는 그 모드에 필요한 것(감정 분석 + 켠 기능의 엔진)만 센다(서버 readiness.required_essentials) — [전부 다운로드]는
  // 쓰지 않는 엔진까지 받으므로 빠진 항목만 받으라고 한다
  let filesText;
  if (api) {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭에서 그 항목만 받으세요 (외부 서비스에 필요한 것만)", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음 (외부 서비스에 필요한 것만)", ess.ok, ess.total);
  } else {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 다운로드]로 받으세요", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음", ess.ok, ess.total);
  }
  let modelText;
  if (model.ok) modelText = api ? t("준비됨 (외부 서비스)") : t("준비됨");
  else if (api) modelText = t("{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  else modelText = t("{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", tMsg(model, "problem"));
  let startText;
  if (v.started) startText = t("서버가 켜졌습니다");
  else if (d.ready) startText = t("준비가 끝났습니다 — [시작]을 누르세요. 대화 모델을 불러오는 데 수십 초 걸릴 수 있습니다");
  else startText = t("①·②를 마치면 시작할 수 있습니다");
  return {
    files: { done: !missing.length, text: filesText },
    model: { done: Boolean(model.ok), text: modelText, name: model.ok ? (model.name || "") : "" },
    character: { done: Boolean(ch.ok), text: ch.ok ? t("이름과 성격이 정해져 있습니다")
      : t("캐릭터 탭에서 이름과 성격을 정하고 [설정 적용]을 누르세요(서버를 켜기 전에 하는 편이 편합니다)") },
    voice: { done: v.voiceOn === true, text: v.voiceOn === true ? t("켜져 있습니다")
      : t("켜면 캐릭터가 소리 내어 말합니다 — 목소리·듣기 탭에서 켜고 [설정 적용]을 누르세요") },
    start: { done: Boolean(v.started), text: startText },
    apps: { done: Boolean(v.appsSeen), text: v.appsSeen ? t("캐릭터 앱이 연결됐습니다")
      : t("이 컴퓨터: OpenMascotAI를 실행하세요 · 다른 컴퓨터: [기기 연결]에서 접속을 허용하세요") },
  };
}

/** 단계 한 줄 — 표시(✓/번호)·상태 칩·안내 글(모델 이름은 data-user-text 칸에). */
function paintStep(s, step, state, current) {
  const row = document.getElementById(`mon-step-${s.id}`);
  const text = document.getElementById(`mon-step-${s.id}-text`);
  const chip = document.getElementById(`mon-step-${s.id}-state`);
  if (!row || !text || !chip) return;
  row.classList.toggle("done", step.done);
  row.classList.toggle("current", current);
  const mark = row.querySelector(".step-mark");
  if (mark) mark.textContent = step.done ? "✓" : mark.dataset.mark;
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

/** ②의 덧붙임 — 이 컴퓨터 모드에서 아직 못 골랐고 받을 수 있는 대화 모델이 없으면 방법 안내, 판정 원문(model.tech)은 '▸ 자세히'. */
function paintModelExtra(v, step) {
  const model = (v.setup && v.setup.model) || {};
  const hint = document.getElementById("mon-step-model-hint");
  if (hint) hint.hidden = step.done || model.mode === "api" || v.modelsAvailable !== false;
  fillMore("mon-step-model-more", step.done ? [] : [tMsg(model, "tech")]);
}

/** ⑤ [시작] — ①·②가 끝났고 서버가 꺼져 있을 때만 누를 수 있다(스펙 §3-2). */
function paintStart(v, steps) {
  const btn = document.getElementById("mon-setup-start");
  if (btn) btn.disabled = !(steps.files.done && steps.model.done) || Boolean(v.running);
}
