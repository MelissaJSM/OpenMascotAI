// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/problem_card.js
// 홈 '문제' 카드(스펙 2026-10-13 control-panel-ui §3-3·§6-1) — 감독자 상태 스냅샷의 구조화된 진단(status.diagnosis — code·summary·
// advice·detail(각 _i18n)·evidence·action·seq)이 있을 때만 상태 카드 바로 아래에 뜬다. 원인(summary)·해결(advice)은 쉬운 말(tMsg),
// 바로 가기는 action — 탭이면 js/goto.js(고급 전용 탭·고급 칸이면 '고급 설정 보기'를 먼저 켠다 — 버튼 이름이 그렇게 말한다),
// 설명서면 새 창 링크(docs.docUrl). [진단 정보 복사]·[진단 묶음 저장](id mon-diag-copy·mon-diag-bundle — 배선은 tabs/monitoring.js)·
// [닫기], 맨 아래 '▸ 자세히'(detail·근거 원문 — js/details.js). [닫기]는 그 진단의 보고 번호(seq)를 이 창 메모리에만 기억한다 —
// 번호가 다른 새 진단이 오면 다시 뜨고, 새로 읽어도 다시 뜬다(관리 패널을 다시 켜면 번호가 1부터라 저장하지 않는다 — 3a 마무리).
// 진단은 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다). 카드 틀은 늘 DOM에 있고(hidden) 서버 문구는 textContent로만 넣는다.
// 부르는 곳: tabs/monitoring.js(cardHtml을 상태 카드 바로 아래에 넣고 init을 부른 뒤, 상태가 올 때마다 render). [닫기] 뒤에 할 일은
// onDismiss로 받고(상태 카드 큰 문장을 다시 그리고 포커스를 옮긴다), 카드가 지금 보이는지는 shown(상태 카드 큰 문장의 "아래 안내" 꼬리).
// EN: Home "Problem" card — renders status.diagnosis: plain cause/fix, a jump button from action (tab via goto.js, or a manual
//     link), the diagnostics copy/bundle buttons, a dismiss remembered in memory by seq and a Details fold (detail, evidence).
//     onDismiss(fn) runs after [Close]; shown() tells the status card whether the card is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { docUrl } from "../../docs.js";
import { fillMore, moreHtml } from "../../details.js";
import { goLabel, goTab } from "../../goto.js";
import { language, t, tMsg } from "../../i18n.js";

let current = null;        // 지금 받은 진단(status.diagnosis) — 없으면 null
let dismissedSeq = null;   // [닫기]로 닫은 진단의 보고 번호(이 창 메모리에만)
let dismissHandler = null; // [닫기]로 카드를 숨긴 뒤 부를 함수(onDismiss — tabs/monitoring.js)

/** 카드 HTML — 처음엔 숨김. 고정 문구뿐(서버 문구는 paint가 textContent로 넣는다). */
export function cardHtml() {
  return `
    <div class="card problem-card" id="mon-problem" hidden>
      <div class="row card-head"><h3>${t("문제가 생겼습니다")}</h3><span class="spacer"></span>
        <button id="mon-problem-close" title="${t("새 문제가 생길 때까지 이 안내를 숨깁니다")}">${t("닫기")}</button></div>
      <p class="problem-cause" id="mon-problem-cause"></p>
      <p class="problem-fix" id="mon-problem-fix"></p>
      <div class="row">
        <button id="mon-problem-go" class="accent" hidden></button>
        <a id="mon-problem-doc" class="docs-inline" target="_blank" rel="noopener" hidden>${t("설명서 보기 ↗")}</a>
        <span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·그래픽카드·서버 상태·지금 문제·데이터 상태)을 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button>
      </div>
      ${moreHtml("mon-problem-more")}
    </div>`;
}

/** [닫기]·바로 가기를 배선한다(진단 두 버튼은 tabs/monitoring.js가 배선한다). 부팅 때 한 번. */
export function init() {
  document.getElementById("mon-problem-close").addEventListener("click", () => {
    if (current) dismissedSeq = current.seq;
    paint();
    if (dismissHandler) dismissHandler();
  });
  document.getElementById("mon-problem-go").addEventListener("click", () => {
    const a = actionOf(current);
    if (a && a.kind === "tab") goTab(a.target, a.key || "");
  });
  // '고급 설정 보기'를 켜고 끄면 바로 가기 이름("'고급 설정 보기'를 켜고 …")이 달라진다
  window.addEventListener("oma:view-changed", paint);
}

/** [닫기]로 카드를 숨긴 뒤 부를 함수를 받는다 — tabs/monitoring.js가 상태 카드의 큰 문장을 다시 그리고 포커스를 상태 카드로 옮긴다
 *  (init을 부르는 줄과 따로 둔다). */
export function onDismiss(fn) {
  dismissHandler = typeof fn === "function" ? fn : null;
}

/** 카드가 지금 보이는가(그려진 대로) — 상태 카드 큰 문장의 "아래 안내" 꼬리(status_card.js — tabs/monitoring.js가 넘긴다). */
export function shown() {
  const card = document.getElementById("mon-problem");
  return Boolean(card) && !card.hidden;
}

/** 상태 스냅샷의 진단을 받아 다시 그린다(없으면 숨긴다) — 부팅 스냅샷·ws "status"마다. */
export function render(diagnosis) {
  current = diagnosis && typeof diagnosis === "object" ? diagnosis : null;
  paint();
}

/** 진단의 바로 가기 — {kind: "tab", target, key} 또는 {kind: "doc", page}. 모양이 아니면 null. */
function actionOf(d) {
  const a = d && d.action;
  if (!a || typeof a !== "object") return null;
  if (a.kind === "tab" && typeof a.target === "string" && a.target) return a;
  if (a.kind === "doc" && typeof a.page === "string" && a.page) return a;
  return null;
}

/** 카드를 지금 진단으로 그린다 — 진단이 없거나 [닫기]로 닫은 그 진단(같은 보고 번호)이면 숨긴다. */
function paint() {
  const card = document.getElementById("mon-problem");
  if (!card) return;
  const d = current;
  card.hidden = !d || d.seq === dismissedSeq;
  if (card.hidden) return;
  document.getElementById("mon-problem-cause").textContent = tMsg(d, "summary");
  document.getElementById("mon-problem-fix").textContent = tMsg(d, "advice");
  const a = actionOf(d);
  const go = document.getElementById("mon-problem-go");
  go.hidden = !(a && a.kind === "tab");
  if (!go.hidden) go.textContent = goLabel(a.target, a.key || "");
  const doc = document.getElementById("mon-problem-doc");
  doc.hidden = !(a && a.kind === "doc");
  if (!doc.hidden) doc.href = docUrl(a.page, language());
  fillMore("mon-problem-more", [tMsg(d, "detail")], Array.isArray(d.evidence) ? d.evidence.map(String) : []);
}
