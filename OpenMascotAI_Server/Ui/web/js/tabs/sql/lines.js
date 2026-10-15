// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/lines.js
// 데이터 탭 카드의 결과 줄 공용(탭별 기본 화면 5d — 스펙 2026-10-13 control-panel-ui §4-7; 기억 탭 tabs/memory.js의 say·loadFailedSay와 같은
// 규칙). 카드마다 결과 줄 하나(#<id>-status, role="status")와 '▸ 자세히'(#<id>-more — details.js, 서버 사유 원문·예외 글은 여기에만).
//   · say: 같은 글이면 다시 쓰지 않는다(화면 낭독기가 또 읽지 않게). 비우는 것이 아니면 같은 줄(+ '▸ 자세히' 글)을 System 로그(고급 '기록·진단')에도
//     남긴다 — 사이드바 알림은 쓰지 않는다(같은 결과를 두 곳에서 두 번 읽지 않게). { log: false }는 로그에 남기지 않는다(새로 읽은 뒤 다시
//     보이는 줄·막힌 버튼의 까닭처럼 이미 남긴 것).
//   · loadFailedSay·loadOk: 불러오기 실패 줄은 다음에 잘 읽히면 지우고, 그사이 동작 결과가 덮었으면(say) 그대로 둔다(say가 그 표시를 먼저
//     거두고, loadFailedSay는 say 뒤에 표시를 단다 — 기억 탭 5c 마무리와 같은 순서).
//   · failure: 요청 실패 → [기본 화면 한 줄, '▸ 자세히' 줄 목록]. 서버가 준 쉬운 사유(detail·detail_i18n)가 있으면 그 글, 관리 패널에 닿지
//     못했으면(err.network) 쉬운 한 줄(api.js의 원문은 '▸ 자세히'), 사유 없는 응답(본문 없는 500, download.js의 "HTTP 500" 대체 글)이면
//     fallback — 요청 줄·상태 번호·tech는 '▸ 자세히'.
// 부르는 곳: tabs/sql.js('백업'·'초기화'·'데이터 파일' 카드), tabs/sql/auto_backup.js, tabs/sql/chat_export.js, tabs/sql/browser.js.
// 다른 탭 모듈은 import하지 않는다(로그 창 tabs/logs.js의 appendLog만).
// EN: Shared result line for the Data tab's cards — one role="status" line per card plus a "Details" fold for raw server text.
//     A line is rewritten only when its text changes and is mirrored to the System log (never to the sidebar notice);
//     load-failure lines clear themselves on the next good load unless an action result replaced them. failure() turns a
//     request error into a plain line and detail lines.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMsg } from "../../i18n.js";

// 관리 패널(이 화면을 띄운 프로그램)에 닿지 못했을 때의 쉬운 한 줄 — 원문 키(쓰는 곳에서 t()). api.js의 사유 원문은 '▸ 자세히'로 간다
const NETWORK_TEXT = "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요"; // loc-key

const loadFailed = new Set();     // 불러오기 실패를 보이고 있는 결과 줄 id — 다음에 잘 읽히면 그 줄만 지운다(loadOk)

/** 결과 줄과 '▸ 자세히' 상자 HTML — id는 카드 이름(예: "sql-backup" → #sql-backup-status·#sql-backup-more). 고정 문구뿐. */
export function lineHtml(id) {
  return `<div class="row"><span id="${id}-status" class="muted" role="status"></span></div>${moreHtml(`${id}-more`)}`;
}

/** 결과 줄 — css는 muted(지움·진행)·log-success·log-warning·log-error, tech(원문 줄 목록 — 빈 줄은 뺀다)는 '▸ 자세히'에. 새 글은 그 줄의
 *  '불러오기 실패' 표시를 거둔다 — 다음 불러오기 성공(loadOk)이 방금 쓴 동작 결과를 지우지 않게. opts.log가 거짓이면 System 로그에 남기지 않는다. */
export function say(id, text, css = "muted", tech = [], { log = true } = {}) {
  loadFailed.delete(id);
  const line = document.getElementById(`${id}-status`);
  if (line) {
    line.className = css;
    if (line.textContent !== text) line.textContent = text;
  }
  const extra = tech.filter((x) => typeof x === "string" && x.trim());
  fillMore(`${id}-more`, extra);
  if (log && text && css !== "muted") {
    appendLog({ channel: "system", css, message: extra.length ? `${text} (${extra.join(" / ")})` : text });
  }
}

/** 불러오기 실패 — 결과 줄에 쉬운 한 줄과 '▸ 자세히'. 다음에 잘 읽히면(loadOk) 이 줄만 지운다. 표시는 say 뒤에 단다(say가 그 표시를 거둔다). */
export function loadFailedSay(id, text, tech = []) {
  say(id, text, "log-error", tech);
  loadFailed.add(id);
}

/** 불러오기 성공 — 그 결과 줄이 불러오기 실패를 보이고 있었으면 지운다(동작 결과 줄은 그대로). */
export function loadOk(id) {
  if (loadFailed.delete(id)) say(id, "");
}

/** 요청 실패(api.js·download.js가 던진 Error 또는 fetch의 TypeError) → [기본 화면 한 줄, '▸ 자세히' 줄 목록]. 서버의 쉬운 사유가 있으면
 *  그 글이 한 줄이고, 관리 패널에 닿지 못했으면 NETWORK_TEXT, 사유가 없으면 fallback. 원문(tech·요청 줄·상태 번호)은 '▸ 자세히'. */
export function failure(err, fallback) {
  if (!err) return [fallback, []];
  if (err.network) return [t(NETWORK_TEXT), [tErr(err)]];
  const tech = [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")];
  const detail = typeof err.detail === "string" ? err.detail : "";
  if (Array.isArray(err.detailI18n) || (detail && !/^HTTP \d{3}$/.test(detail))) return [tErr(err), tech];
  return [fallback, [...tech, err.message || ""]];
}
