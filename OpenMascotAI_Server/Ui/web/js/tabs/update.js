// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/update.js
// 업데이트 탭(스펙 2026-10-13 control-panel-ui §4-8) — '서버 업데이트' 카드: 지금 버전 · 최신 버전(확인 결과 한 줄) · [새 버전 확인] ·
// [지금 업데이트](패널 안 확인 창 → 받기 → 받은 파일 확인 → 적용기 → 다시 시작) · '바뀐 점 보기 ↗' · 결과 줄 · 안내 한 줄. '업데이트하는 중' 카드는
// 업데이트하는 동안에만 보인다(진행 막대·받은 양·단계 한 줄·[취소]). 고급(data-level="advanced"): '마지막 적용 기록'(결과 한 줄 + [기록 보기] —
// 적용기 기록 원문).
//   · 상태는 /api/state.update + ws update_status, 진행은 download_progress(key=ServerUpdate)(다운로드 탭과 같은 계약).
//   · 실패 문구는 서버가 정한다 — status.error_text(+_i18n: Core/manager/update/service.py failure_text, error_code마다 쉬운 사유 한 문장).
//     웹은 코드별 문구 표를 두지 않는다(예전 ERROR_TEXT — 서버 문구와 말이 달랐다, 3b 후속). 확인 실패는 '최신 버전' 줄에("아직 올라온 새
//     버전이 없습니다"·"인터넷에 연결하지 못했습니다 — …"), 업데이트 실패(phase failed)는 결과 줄에 "업데이트하지 못했습니다. (사유)" —
//     원문(status.error·잡의 tech)은 '▸ 자세히'에만.
//   · 다시 확인하는 동안(stage checking)은 지난 오류 대신 "확인 중…".
//   · [취소]는 서버가 취소를 보지 않는 단계(stage: staged·applying)에서 끈다(보고서 N3). 받은 뒤의 검증(verifying)은 단계 사이마다 취소를
//     본다(보고서 D12). [취소]로 멈추면 결과 줄에 알린다.
//   · '최신 버전' 줄과 결과 줄은 role="status" — 글이 바뀔 때만 쓴다(화면 낭독기가 같은 글을 또 읽지 않게). 진행 줄(0.5초마다 바뀐다)은 알림
//     영역이 아니다. 사이드바 알림은 쓰지 않는다 — 기록은 System 로그(고급 '기록·진단')에만.
//   · 바쁜 버튼은 js/busy.js setBusy(포커스를 지킨다). 포커스를 든 버튼이 꺼지거나 그 카드가 숨으면 다음 쓸 수 있는 버튼이나 카드 제목으로
//     옮긴다(body로 떨어지지 않게). 사이드바 업데이트 배너가 숨을 때([✕] — 화면 낭독용 이름 "업데이트 알림 닫기")는 지금 탭 버튼으로.
//   · '▸ 자세히'는 같은 원문을 한 번만 보인다(받기 잡의 tech와 status.error가 같을 때가 많다). '바뀐 점 보기 ↗'는 확인 중·확인 실패일 때만
//     숨긴다 — 업데이트가 실패한 뒤에도 확인한 새 버전의 바뀐 점은 볼 수 있다.
//   · 정보 탭의 버전(#about-version — 정적 HTML)도 여기서 채운다(업데이트·정보는 한 묶음 — 스펙 §4-8).
// EN: Update tab — current/latest version (plain check result; the server's error_text, raw error under "Details"), check and
//     update-now (confirm, download, verify, applier, restart), a "What's new" link, a result line and a note; a progress card
//     shown only while updating (bar, amount, stage, Cancel — disabled once the server no longer honours it); an advanced
//     "Last applied update" card. Status lines are live regions written only on change; focus never drops to the page body.
//     main.js calls init(state) only; progress arrives via ws update_status and download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
import { fillMore, moreHtml } from "../details.js";
import * as dirty from "../dirty.js";
import * as unsaved from "../unsaved.js";
import { on } from "../ws.js";
import { appendLog } from "./logs.js";
import { t, tErr, tMsg } from "../i18n.js";

const KEY = "ServerUpdate";
// 적용이 진행 중인 phase(서버 update/service.py BUSY_PHASES와 같은 값) — 이 동안 [지금 업데이트]·[새 버전 확인]을 끄고 진행 카드를 보인다.
const BUSY_PHASES = ["downloading", "staged", "applying"];
// 서버가 이 단계부터는 취소를 받지 않는다(준비 완료 뒤 — 서버를 멈추고 적용기로 넘긴다) — [취소]를 끈다(보고서 N3).
// 검증(verifying) 중에는 서버가 단계 사이마다 취소를 본다(서버 update/service.py, 보고서 D12).
const CANCEL_LOCKED_STAGES = ["staged", "applying"];
// 쉬운 한 줄(원문 키 — 쓰는 곳에서 t()). 관리 패널에 닿지 못했을 때의 줄은 api.js networkError의 공용 한 줄(데이터 탭과 같은 글 — failureOf)
const CHECK_FAILED = "새 버전을 확인하지 못했습니다 — 잠시 뒤 다시 [새 버전 확인]을 눌러 보세요"; // loc-key
const START_FAILED = "업데이트를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const UNKNOWN_FAILURE = "알 수 없는 문제가 생겼습니다 — 잠시 뒤 다시 시도하세요"; // loc-key

let bannerDismissed = false;
let lastStatus = {};          // 마지막 상태(/api/state.update·update_status·[새 버전 확인] 응답)
let lastProgress = {};        // 마지막 download_progress(key=ServerUpdate) — 진행 카드·[취소] 판정
let serverRunning = false;    // ws status.running — 확인 창의 "대화가 끊긴다" 줄
let checkSeq = 0;             // [새 버전 확인] 요청 번호 — 늦게 온 앞 응답이 새 상태를 덮지 않게
let checking = false;         // 이 화면의 [새 버전 확인] 요청이 도는 중
let cancelAsked = false;      // [취소]를 눌렀다 — 업데이트가 멈추면 결과 줄에 알린다
let wasUpdating = false;      // 지난 그리기 때 업데이트 중이었다 — 멈춤(취소)을 한 번만 알린다
let failureShown = false;     // 결과 줄이 업데이트 실패를 보이고 있다 — 실패가 걷히면 지운다

/** System 로그창(고급 '기록·진단')에 한 줄 — 사이드바 알림은 띄우지 않는다(결과 줄이 같은 글을 읽는다). */
function record(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

/** 글이 바뀔 때만 쓴다 — role=status 줄을 같은 글로 다시 쓰면 화면 낭독기가 또 읽는다. */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 결과 줄(#upd-result) — css는 muted·log-success·log-warning·log-error, tech(원문 줄 — 빈 줄과 같은 줄은 한 번만)는 '▸ 자세히'. 글이 바뀌었고
 *  비우는 것이 아니면 System 로그에도 남긴다. 받기 잡의 tech와 status.error는 같은 원문일 때가 많다(업데이트 실패). */
function say(text, css = "muted", tech = []) {
  const line = document.getElementById("upd-result");
  if (!line) return;
  const changed = line.textContent !== text;
  line.className = css;
  setText(line, text);
  const extra = [...new Set(tech.filter((x) => typeof x === "string" && x.trim()))];
  fillMore("upd-result-more", extra);
  if (changed && text && css !== "muted") record(extra.length ? `${text} (${extra.join(" / ")})` : text, css);
}

/** '최신 버전' 줄(#upd-latest) — 글과 '▸ 자세히'(원문). */
function setLatest(text, tech = []) {
  setText(document.getElementById("upd-latest"), text);
  fillMore("upd-latest-more", tech.filter((x) => typeof x === "string" && x.trim()));
}

/** 요청 실패 → [기본 화면 한 줄, '▸ 자세히' 줄 목록] — 서버의 쉬운 사유(409 detail 등)가 있으면 그 글, 관리 패널에 닿지 못했으면 api.js의
 *  공용 한 줄(tErr — 브라우저 원문 err.tech는 '▸ 자세히'), 사유가 없으면 fallback. 원문(요청 줄·상태 번호)은 '▸ 자세히'. */
function failureOf(err, fallback) {
  if (!err) return [fallback, []];
  if (err.network) return [tErr(err), [err.tech || ""]];
  if (err.detail || Array.isArray(err.detailI18n)) return [tErr(err), []];
  return [fallback, [err.message || ""]];
}

/** 버전 표시 문자열 — "v" 접두를 보장한다. 값이 없으면 "—". */
function disp(v) { if (!v) return "—"; return /^v/i.test(v) ? v : `v${v}`; }
/** 바이트 수를 "12.3 MB" 형식으로. null이면 "". */
function humanBytes(n) {
  if (n === null || n === undefined || !Number.isFinite(Number(n))) return "";
  const u = ["B", "KB", "MB", "GB"]; let i = 0; let x = Number(n);
  while (x >= 1024 && i < u.length - 1) { x /= 1024; i++; }
  return `${x.toFixed(i ? 1 : 0)} ${u[i]}`;
}

/** 업데이트하는 중인가 — 적용 단계(BUSY_PHASES)이거나 받기 잡이 도는 중. 진행 카드는 이때만 보인다. */
function updating() {
  return BUSY_PHASES.includes(lastStatus.phase) || Boolean(lastProgress.running);
}

/** 탭 DOM을 조립하고 버튼·상단 배너·ws update_status/download_progress/status/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-update").innerHTML = `
    <div class="card" id="upd-card">
      <h3 id="upd-title">${t("서버 업데이트")}</h3>
      <div class="row"><span>${t("지금 버전")}</span><span class="spacer"></span><b id="upd-current">—</b></div>
      <div class="row"><span>${t("최신 버전")}</span><span class="spacer"></span><span id="upd-latest" role="status">—</span></div>
      ${moreHtml("upd-latest-more")}
      <div class="row">
        <button id="upd-check">${t("새 버전 확인")}</button>
        <button id="upd-apply" class="accent" disabled>${t("지금 업데이트")}</button>
        <a id="upd-notes" target="_blank" rel="noopener" hidden title="${t("새 버전에서 바뀐 점을 브라우저로 엽니다")}">${t("바뀐 점 보기 ↗")}</a>
      </div>
      <div class="row"><span id="upd-result" class="muted" role="status"></span></div>
      ${moreHtml("upd-result-more")}
      <div class="card-note">${t("업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다.")}</div>
    </div>
    <div class="card" id="upd-progress-card" hidden>
      <h3 id="upd-progress-title">${t("업데이트하는 중")}</h3>
      <div class="row"><progress id="upd-bar" class="grow lib-bar" max="100" aria-labelledby="upd-progress-title"></progress></div>
      <div class="row"><span id="upd-status"></span><span class="spacer"></span><span id="upd-pct" class="muted"></span>
        <button id="upd-cancel" disabled>${t("취소")}</button></div>
    </div>
    <div class="card" id="upd-last-card" data-level="advanced">
      <div class="row card-head"><h3>${t("마지막 적용 기록")}</h3><span class="spacer"></span>
        <button id="upd-log-btn" aria-expanded="false" aria-controls="upd-log">${t("기록 보기")}</button></div>
      <div class="row"><span id="upd-last" class="muted">${t("기록 없음")}</span></div>
      <pre id="upd-log" class="log-pane hidden" style="max-height:240px;overflow:auto"></pre>
    </div>`;
  document.getElementById("upd-check").addEventListener("click", onCheck);
  document.getElementById("upd-apply").addEventListener("click", onApply);
  document.getElementById("upd-cancel").addEventListener("click", onCancel);
  document.getElementById("upd-log-btn").addEventListener("click", toggleLog);
  document.getElementById("update-banner-go").addEventListener("click", () => document.querySelector('.nav-btn[data-tab="update"]').click());
  document.getElementById("update-banner-close").addEventListener("click", () => { bannerDismissed = true; renderBanner(); });

  serverRunning = Boolean(state && state.status && state.status.running);
  applyProgress(((state && state.downloads) || {})[KEY]);
  applyStatus((state && state.update) || { current: state && state.version });
  on("update_status", applyStatus);
  on("download_progress", (p) => { if (p && p.key === KEY) applyProgress(p); });
  on("status", (s) => { serverRunning = Boolean(s && s.running); });
  // 브라우저 탭으로 열어 둔 경우: 적용 뒤 새 관리 패널에 ws가 재연결되면 /api/state를 다시 읽어
  // 현재 버전·phase("applying" 고착)·진행 표시를 새 패널 기준으로 맞춘다(pywebview 경로는 창이 새로 뜨므로 무관).
  on("reconnect", async () => {
    try {
      const s = await api.get("/api/state");
      applyProgress(((s && s.downloads) || {})[KEY]);
      applyStatus((s && s.update) || { current: s && s.version });
    } catch (_) { /* 재연결 직후 일시 실패는 다음 이벤트가 덮는다 */ }
  });
}

/** 상태 → '최신 버전' 줄 [글, '▸ 자세히' 줄]. 다시 확인하는 동안은 지난 오류 대신 "확인 중…", 확인 실패면 서버의 쉬운 사유(error_text — 원문
 *  error는 '▸ 자세히'), 업데이트 실패(phase failed)는 결과 줄이 알리므로 여기서는 버전만 말한다. */
function latestText(st) {
  if (st.stage === "checking") return [t("확인 중…"), []];
  if (st.error && st.phase !== "failed") {
    return [st.error_text ? tMsg(st, "error_text") : t(CHECK_FAILED), [tMsg(st, "error")]];
  }
  if (!st.latest) return [t("아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요"), []];
  return [st.available ? t("새 버전({0})이 있습니다", disp(st.latest)) : t("지금 버전이 최신입니다"), []];
}

/** /api/state.update·ws update_status·[새 버전 확인] 응답을 버전·버튼·결과 줄·진행 카드·고급 기록·배너·[취소]·정보 탭 버전에 반영한다. */
function applyStatus(st) {
  lastStatus = st || {};
  setText(document.getElementById("upd-current"), disp(lastStatus.current));
  setText(document.getElementById("about-version"), disp(lastStatus.current));
  if (!checking || lastStatus.stage === "checking") {
    const [text, tech] = latestText(lastStatus);
    setLatest(text, tech);
  }
  renderNotesLink(lastStatus);
  renderResult(lastStatus);
  renderButtons();
  renderProgress();
  renderLast(lastStatus);
  renderBanner();
}

/** 결과 줄 — 업데이트 실패(phase failed)면 "업데이트하지 못했습니다. (서버의 쉬운 사유)"와 '▸ 자세히'(잡의 tech·status.error), 실패가 걷히면
 *  지운다 — 다시 확인하는 동안(stage checking — 서버는 지난 실패를 아직 들고 있다)도 걷힌 것으로 본다. [취소]로 업데이트가 멈추면 한 번
 *  알린다. 상태(update_status)와 진행(download_progress)이 어느 순서로 와도 멈춘 것을 놓치지 않게 둘 다 부른다. */
function renderResult(st) {
  const now = updating();
  if (st.phase === "failed" && st.error && st.stage !== "checking") {
    const reason = st.error_text ? tMsg(st, "error_text") : t(UNKNOWN_FAILURE);
    say(t("업데이트하지 못했습니다. {0}", reason), "log-error", [tMsg(lastProgress, "tech"), tMsg(st, "error")]);
    failureShown = true;
    cancelAsked = false;
  } else if (wasUpdating && !now && cancelAsked) {
    say(t("업데이트를 취소했습니다"), "log-warning");
    cancelAsked = false;
    failureShown = false;
  } else if (failureShown) {
    say("");
    failureShown = false;
  }
  wasUpdating = now;
}

/** 값이 https 주소면 그대로, 아니면 "" — 링크로 열리므로 javascript:·file: 같은 주소는 버린다(서버도 https만 싣는다). */
function httpsUrl(value) {
  if (typeof value !== "string" || !value) return "";
  try {
    return new URL(value).protocol === "https:" ? value : "";
  } catch (_) {
    return "";
  }
}

/** '바뀐 점 보기 ↗' 링크 — 서버가 준 릴리스 페이지(notes_url)가 https 주소일 때만 보인다(조사 A8 #14). 확인 중이거나 확인이 실패했으면
 *  숨긴다 — 업데이트(적용)가 실패한 뒤(phase failed)에는 확인한 새 버전이 그대로라 남긴다. */
function renderNotesLink(st) {
  const a = document.getElementById("upd-notes");
  if (!a) return;
  const url = httpsUrl(st.notes_url);
  const checkFailed = Boolean(st.error) && st.phase !== "failed";
  const ok = Boolean(url) && Boolean(st.latest) && !checkFailed && st.stage !== "checking";
  a.hidden = !ok;
  if (ok) a.href = url;
  else a.removeAttribute("href");
}

/** 포커스를 든 요소가 꺼지거나 숨었으면 다음 쓸 수 있는 버튼([취소]·[새 버전 확인]·[지금 업데이트]) → 보이는 카드 제목으로 옮긴다 —
 *  body로 떨어지지 않게. before는 바꾸기 전의 document.activeElement. */
function keepFocus(before) {
  if (!before || before === document.body) return;
  const lost = before.disabled || !before.checkVisibility() || !document.contains(before);
  if (!lost) return;
  const candidates = ["upd-cancel", "upd-check", "upd-apply"].map((id) => document.getElementById(id));
  const next = candidates.find((b) => b && !b.disabled && b.checkVisibility());
  const title = document.getElementById(updating() ? "upd-progress-title" : "upd-title");
  const target = next || title;
  if (!target) return;
  if (target === title) title.setAttribute("tabindex", "-1");
  target.focus();
}

/** [지금 업데이트]·[새 버전 확인] — 새 버전이 없거나 업데이트하는 중이면 [지금 업데이트]를 끄고, 업데이트하는 중이면 [새 버전 확인]을 끈다. 이 화면이나
 *  다른 창의 확인(stage checking)이 도는 동안 [새 버전 확인]은 바쁨 표시(포커스가 남는다). 꺼진 버튼의 포커스는 keepFocus가 옮긴다. */
function renderButtons() {
  const apply = document.getElementById("upd-apply");
  const check = document.getElementById("upd-check");
  if (!apply || !check) return;
  const before = document.activeElement;
  const busyPhase = BUSY_PHASES.includes(lastStatus.phase);
  apply.disabled = !lastStatus.available || busyPhase;
  check.disabled = busyPhase;
  setBusy(check, checking || lastStatus.stage === "checking");
  keepFocus(before);
}

/** 상단 업데이트 배너 표시 여부 — 새 버전이 있고, 닫지 않았고, 적용 중이 아닐 때만. 배너가 숨을 때 그 안에 포커스가 있었으면([✕]을 눌러
 *  닫았거나 적용이 시작됐다) 지금 탭의 사이드바 버튼으로 옮긴다 — body로 떨어지지 않게. */
function renderBanner() {
  const b = document.getElementById("update-banner");
  const show = Boolean(lastStatus && lastStatus.available) && !bannerDismissed && lastStatus.phase !== "applying";
  const lostFocus = !show && b.contains(document.activeElement);
  b.classList.toggle("hidden", !show);
  if (show) document.getElementById("update-banner-ver").textContent = disp(lastStatus.latest);
  if (lostFocus) {
    const tab = document.querySelector(".nav-btn.active");
    if (tab) tab.focus();
  }
}

/** 진행 카드 — 업데이트하는 동안에만 보이고, [취소]는 받는 중·검증 중일 때만(서버가 취소를 받지 않는 준비 완료·적용 단계에서는 끈다, N3·D12).
 *  카드가 숨거나 [취소]가 꺼질 때 그 안의 포커스는 keepFocus가 옮긴다. */
function renderProgress() {
  const card = document.getElementById("upd-progress-card");
  const cancel = document.getElementById("upd-cancel");
  if (!card || !cancel) return;
  const before = document.activeElement;
  card.hidden = !updating();
  const locked = CANCEL_LOCKED_STAGES.includes(lastStatus.stage);
  cancel.disabled = !lastProgress.running || locked;
  keepFocus(before);
}

/** 진행 한 줄 — "42% · 12.3 MB / 80.0 MB · 2.1 MB/s"(전체 크기를 모르면 받은 양만, 속도는 알 때만). */
function amountText(p) {
  const total = Number(p.total) || 0;
  const got = humanBytes(p.received);
  const parts = [];
  if (total > 0) parts.push(`${Math.max(0, Math.min(100, Number(p.pct) || 0))}%`, `${got} / ${humanBytes(total)}`);
  else if (Number(p.received) > 0) parts.push(t("{0} 받음", got));
  const speed = humanBytes(p.speed_bps);
  if (p.speed_bps && speed) parts.push(`${speed}/s`);
  return parts.join(" · ");
}

/** 서버 상태 줄(status_text — "상태: 받는 중…")에서 "상태: "를 뗀 단계 한 줄. 없으면 "". */
function stageText(p) {
  if (!p || !p.status_text) return "";
  const text = tMsg(p, "status_text");
  const head = t("상태: {0}", "");
  return head && text.startsWith(head) ? text.slice(head.length) : text;
}

/** download_progress(key=ServerUpdate) 페이로드를 진행 막대·받은 양·단계 줄·[취소]에 반영한다. 전체 크기를 모르면 흐르는 막대(값 없음). */
function applyProgress(p) {
  lastProgress = p || {};
  const bar = document.getElementById("upd-bar");
  if (Number(lastProgress.total) > 0) bar.value = Math.max(0, Math.min(100, Number(lastProgress.pct) || 0));
  else bar.removeAttribute("value");
  setText(document.getElementById("upd-pct"), amountText(lastProgress));
  setText(document.getElementById("upd-status"), stageText(lastProgress));
  renderResult(lastStatus);
  renderProgress();
}

/** [새 버전 확인] — POST /api/update/check 결과를 applyStatus로 반영한다. 요청 자체가 실패해도 "확인 중…"에 머물지 않는다(쉬운 줄 + '▸ 자세히').
 *  바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다. 지난 결과 줄은 거둔다. */
async function onCheck() {
  const btn = document.getElementById("upd-check");
  if (isBusy(btn) || btn.disabled) return;
  const seq = ++checkSeq;
  checking = true;
  setBusy(btn, true);
  say("");
  setLatest(t("확인 중…"));
  try {
    const st = await api.post("/api/update/check");
    if (seq !== checkSeq) return;
    checking = false;
    applyStatus(st);
  } catch (e) {
    if (seq !== checkSeq) return;
    checking = false;
    const [plain, tech] = failureOf(e, t(CHECK_FAILED));
    setLatest(plain, tech);
    record(t("[업데이트] 확인 실패: {0}", tErr(e)), "log-error");
  } finally {
    if (seq === checkSeq) {
      checking = false;
      renderButtons();
    }
  }
}

/** [지금 업데이트] 창 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경·저장하지 않은 입력(이름까지 —
 *  계획 7), 받는 동안 멈추는 길('업데이트하는 중' 카드 — 그 카드와 [취소]는 받기가 시작돼야 화면에 나오므로 대괄호 없이 카드 이름만). 적용하지
 *  않은 설정 변경이나 저장하지 않은 입력이 사라지면 빨강(첫 포커스는 [취소] — 버리는 일이 든 창), 아니면 파랑. */
function applyDialog() {
  const s = lastStatus || {};
  const inputs = unsaved.names();
  return {
    title: t("지금 업데이트할까요?"),
    items: [t("새 버전: {0}", disp(s.latest) + (s.size_bytes ? ` (${humanBytes(s.size_bytes)})` : "")),
            t("받은 뒤 서버를 멈추고 새 버전을 적용한 다음 관리 패널을 다시 시작합니다."),
            serverRunning && t("진행 중인 대화·음성은 끊깁니다."),
            dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."),
            inputs && t("저장하지 않은 입력({0})도 사라집니다 — 남기려면 먼저 저장하세요.", inputs),
            t("받는 동안에는 '업데이트하는 중' 카드에서 멈출 수 있습니다.")],
    confirm: t("지금 업데이트"),
    danger: dirty.isDirty() || Boolean(inputs),
  };
}

/** [지금 업데이트] — 창으로 물은 뒤 POST /api/update/apply(받기 시작). 이후 진행은 ws가 잇는다(보고서 U11). 거절(409)은 서버의 쉬운 사유.
 *  창이 열린 동안 업데이트 상태가 바뀌었으면(ws update_status) 시작하지 않고 결과 줄에 할 일 한 줄 — 다른 창이 업데이트를 시작했으면
 *  '업데이트하는 중' 카드를 보라고, 새 버전이 없어져 [지금 업데이트]가 꺼졌으면 '최신 버전' 줄을 보라고, 창이 보인 새 버전과 지금 새 버전이
 *  다르면(그사이 다시 확인함 — 서버는 그때 아는 버전을 받는다: 묻지 않은 버전이다) 새 버전을 확인하고 다시 누르라고. */
async function onApply() {
  const btn = document.getElementById("upd-apply");
  if (isBusy(btn) || btn.disabled) return;
  const asked = lastStatus.latest;                   // 창이 보인 새 버전 — 답을 받은 뒤 지금 새 버전과 견준다
  if (!(await confirmDialog(applyDialog()))) return;
  // 창이 열린 동안 업데이트 상태가 바뀌었으면(ws update_status) 시작하지 않는다 — 이미 업데이트하는 중·새 버전이 없어짐(버튼이 꺼짐)·
  // 창이 보인 것과 다른 새 버전(서버는 지금 아는 버전을 받는다)
  if (updating()) {
    say(t("묻는 사이 업데이트가 이미 시작됐습니다 — '업데이트하는 중' 카드에서 진행을 확인하세요"), "log-warning");
    return;
  }
  if (isBusy(btn) || btn.disabled) {
    say(t("묻는 사이 업데이트 상태가 바뀌어 시작하지 않았습니다 — '최신 버전' 줄을 확인하세요"), "log-warning");
    return;
  }
  if (lastStatus.latest !== asked) {
    say(t("묻는 사이 새 버전이 {0}(으)로 바뀌어 업데이트하지 않았습니다 — '최신 버전' 줄을 확인한 뒤 [지금 업데이트]를 다시 누르세요",
          disp(lastStatus.latest)), "log-warning");
    return;
  }
  setBusy(btn, true);
  try {
    await api.post("/api/update/apply");
    say(t("업데이트를 시작했습니다 — 새 버전을 받은 뒤 서버를 멈추고 적용합니다. 다 되면 관리 패널이 다시 시작됩니다"), "log-success");
  } catch (e) {
    const [plain, tech] = failureOf(e, t(START_FAILED));
    say(plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
    renderButtons();
  }
}

/** [취소] — 받는 중·검증 중인 업데이트를 멈춘다(POST /api/downloads/ServerUpdate/cancel). 멈추면 결과 줄이 알린다(renderResult). */
async function onCancel() {
  const btn = document.getElementById("upd-cancel");
  if (isBusy(btn) || btn.disabled) return;
  setBusy(btn, true);
  cancelAsked = true;
  try {
    await api.post(`/api/downloads/${KEY}/cancel`);
  } catch (e) {
    cancelAsked = false;
    const [plain, tech] = failureOf(e, t("취소하지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    say(plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
    renderProgress();
  }
}

/** 고급 '마지막 적용 기록' 한 줄 — 직전 적용 결과(성공·실패)와 적용기 기록의 마지막 줄(원문). */
function renderLast(st) {
  const last = st.last_result;
  setText(document.getElementById("upd-last"), last ? `${last.ok ? t("성공") : t("실패")} — ${last.line}` : t("기록 없음"));
}

/** [기록 보기] — 마지막 적용 기록 원문(GET /api/update/last-log)을 펼치거나 접는다(aria-expanded). 읽지 못하면 그 자리에 한 줄. */
async function toggleLog() {
  const btn = document.getElementById("upd-log-btn");
  const pre = document.getElementById("upd-log");
  if (!pre.classList.contains("hidden")) {
    pre.classList.add("hidden");
    btn.setAttribute("aria-expanded", "false");
    return;
  }
  try {
    pre.textContent = (await api.get("/api/update/last-log")).text || t("(기록 없음)");
  } catch (e) {
    pre.textContent = t("기록을 불러오지 못했습니다 — 잠시 뒤 다시 [기록 보기]를 눌러 보세요");
    record(t("[업데이트] 로그 조회 실패: {0}", tErr(e)), "log-error");
  }
  pre.classList.remove("hidden");
  btn.setAttribute("aria-expanded", "true");
}
