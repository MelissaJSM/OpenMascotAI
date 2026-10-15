// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/usage_summary.js
// 외부 서비스(API) 사용량 조회·요약 공용(스펙 2026-10-13 control-panel-ui §3-1·§4-9) — GET /api/usage?range=today|month.
// '기록·진단' 탭 API 사용량 표(tabs/logs/usage.js)와 홈 상태 카드의 "오늘 약 $… · 이번 달 약 $…" 한 줄(tabs/monitoring/resources.js)이
// 같은 조회를 쓴다. 금액은 서버가 단가로 추정한 값(cost.estimated_usd) — 단가가 없으면 null이라 부르는 쪽이 호출 횟수를 보인다.
// 탭 모듈을 import하지 않는다.
// EN: Shared API-usage fetch and summary (estimated USD or call counts) for the logs tab's usage table and the home's cost line.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t } from "./i18n.js";

/** GET /api/usage — range는 "today" 또는 "month"(그 밖이면 today). Promise<응답 JSON>(실패는 api.js 오류를 그대로 던진다). */
export function fetchUsage(range) {
  return api.get(`/api/usage?range=${range === "month" ? "month" : "today"}`);
}

/**
 * 응답 하나의 요약 — {usd: 추정 금액(달러, 모르면 null), calls: 호출 수}. 서버는 기록이 없으면 금액을 null로 주므로, 입력·출력 단가가
 * 둘 다 있고 호출이 0번이면 0달러로 본다(단가가 없으면 null 그대로 — 부르는 쪽이 호출 횟수를 보인다). 금액이 숫자가 아니면
 * (NaN·무한대·글자) 모르는 값이라 null이다. 호출 수가 숫자가 아니면 0으로 본다(서버는 정수만 보내지만 "NaN회"가 보이지 않게).
 */
export function costSummary(data) {
  const totals = (data && data.totals) || {};
  const cost = (data && data.cost) || {};
  let calls = Number(totals.calls || 0);
  if (!Number.isFinite(calls)) calls = 0;                     // 글자·NaN·무한대 — 호출 수를 모르면 0
  const priced = Number(cost.input_per_m) > 0 && Number(cost.output_per_m) > 0;
  let usd = cost.estimated_usd === null || cost.estimated_usd === undefined ? null : Number(cost.estimated_usd);
  if (usd !== null && !Number.isFinite(usd)) usd = null;      // NaN·무한대는 금액을 모르는 것
  if (usd === null && priced && calls === 0) usd = 0;
  return { usd, calls };
}

/**
 * 금액 한 칸 — 0이면 "$0", 1센트 미만이면 "$0.01 미만", 그 밖은 "약 $1.23"(번역됨, 추정이라 '약'을 붙인다). 금액을 모르면(null·undefined)
 * 또는 숫자가 아니면(NaN·무한대) 줄표 "—" — 모르는 값이 "$0.01 미만"이나 "약 $NaN"으로 보이지 않게(번역하지 않는 기호).
 */
export function usdText(usd) {
  if (usd === null || usd === undefined || !Number.isFinite(usd)) return "—";
  if (usd === 0) return "$0";
  if (usd < 0.01) return t("$0.01 미만");
  return t("약 {0}", `$${usd.toFixed(2)}`);
}
