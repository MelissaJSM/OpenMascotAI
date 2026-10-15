// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/resources.js
// 홈 상태 카드 아래쪽 자원 줄(스펙 2026-10-13 control-panel-ui §3-1) — 그래픽카드 메모리(카드마다 이름·"사용 5.2 / 24.0GB"·막대 — 공용
// gpu_meter.js, 부하·사용률·MB는 '기록·진단' 탭 카드. 내장 그래픽은 이름 뒤 "(내장)", 조회가 실패했으면 "읽지 못했습니다 — 그래픽
// 드라이버를 확인하세요")와, 외부 서비스(API) 모드일 때 "외부 서비스 요금: 오늘 약 $… · 이번 달 약 $…"(입력·출력 단가가 없으면 호출
// 횟수 — 공용 usage_summary.js). 요금 줄 풍선은 금액이면 '추정 금액' 안내, 호출 횟수면 단가를 넣는 길(단가 칸은 고급 칸이라 고급이
// 꺼져 있으면 "'고급 설정 보기'를 켜고"부터 — 켜고 끌 때마다 풍선만 다시 정한다), 읽지 못하면 풍선 없이 줄에 다음 할 일(잠시 뒤 다시
// 읽는다). 요금은 홈이 보이는 동안(창이 가려지면 쉰다) 30초마다·API 모드가 된 순간·홈을 열 때 읽고, 늦게 온 옛 응답은 버린다.
// 그래픽카드 이름은 드라이버 값이라 data-user-text 칸에 textContent로만 넣는다.
// 부르는 곳: tabs/monitoring.js(html()을 상태 카드에 넣고 init(state)을 부른다).
// EN: The home status card's resource lines — graphics memory per card (shared gpu_meter.js) and, in API mode, today's and this
//     month's estimated cost (or call counts) from the shared usage fetch, polled while the home tab is visible. The call-count
//     tooltip says how to reach the (advanced) price fields, and is redone when "Show advanced" is toggled.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../../ws.js";
import { needsAdvanced } from "../../goto.js";
import { createGpuMeter } from "../../gpu_meter.js";
import { costSummary, fetchUsage, usdText } from "../../usage_summary.js";
import { isAdvanced } from "../../view.js";
import { t } from "../../i18n.js";

const COST_REFRESH_MS = 30_000;   // 홈이 보이고 API 모드일 때 요금을 다시 읽는 주기('기록·진단' 사용량 표와 같다)
let apiMode = false;              // 저장 모드가 API인가(ws "status".provider_mode) — 요금 줄이 보이는 조건
let costTimer = null;
let costSeq = 0;                  // 응답 순번 — 늦게 온 옛 응답이 새 줄을 덮지 않게
let lastCost = null;              // 마지막으로 읽은 [오늘, 이번 달] 요약(costSummary) — 읽지 못했으면 null. '고급 설정 보기'를 켜고 끌 때 풍선을 다시 정한다
let meter = null;                 // 그래픽카드 메모리 줄(init이 만든다 — '기록·진단' 카드와 따로)

/** 자원 줄 HTML — 그래픽카드 메모리 머리글·줄 자리와 요금 줄(처음엔 숨김). 고정 문구뿐. */
export function html() {
  return `
      <div class="res" id="mon-res">
        <div class="res-title muted">${t("그래픽카드 메모리")}</div>
        <div id="mon-gpu-mem"></div>
        <div class="row" id="mon-api-cost-row" hidden><span id="mon-api-cost"></span></div>
      </div>`;
}

/** 그래픽카드 줄·요금 조회를 배선하고 부팅 스냅샷으로 첫 화면을 그린다. monitoring.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  meter = createGpuMeter(document.getElementById("mon-gpu-mem"), {
    idPrefix: "mon-gpu-mem", text: memoryText, userText: true,
    label: gpuName,
    // error = 조회 실패 사유(없으면 정말 없음) — 실패면 다음 할 일까지(막다른 글이 아니게)
    empty: (error) => (error ? t("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요") : t("그래픽카드를 찾지 못했습니다")),
  });
  on("gpu", (payload) => meter(payload));   // 1초마다 — 구성이 바뀐 틱에만 줄을 다시 만든다
  meter(state && state.gpu);                // 첫 ws 틱(1초)까지 빈 줄로 두지 않는다
  // 홈을 열 때 바로 한 번, 보이는 동안 30초마다(창이 가려져 있으면 쉬고, 다시 보이면 바로 한 번) — 다른 탭을 보는 동안은 읽지 않는다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "monitoring" && apiMode) refreshCost();
  });
  window.addEventListener("oma:view-changed", repaintCostHint);   // 단가 안내가 "'고급 설정 보기'를 켜고"를 말할지가 바뀐다
  if (costTimer === null) {
    costTimer = setInterval(() => { if (apiMode && homeShown()) refreshCost(); }, COST_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (apiMode && homeShown()) refreshCost(); });
  }
  on("status", applyStatus);
  applyStatus(state && state.status);
}

/** 홈이 지금 보이는가 — 탭 구역이 활성이고 창이 가려지지 않았다. */
function homeShown() {
  const section = document.getElementById("tab-monitoring");
  return Boolean(section && section.classList.contains("active")) && !document.hidden;
}

/** ws "status" — 요금 줄은 저장 모드가 API일 때만. 방금 API 모드가 됐고 홈이 보이면 30초를 기다리지 않고 바로 읽는다. */
function applyStatus(s) {
  const nowApi = Boolean(s) && s.provider_mode === "api";
  const row = document.getElementById("mon-api-cost-row");
  if (row) row.hidden = !nowApi;
  if (!apiMode && nowApi && homeShown()) refreshCost();
  apiMode = nowApi;
}

/** 메가바이트 → 기가바이트 글(소수 한 자리). */
function gb(mb) {
  return (Number(mb || 0) / 1024).toFixed(1);
}

/** 그래픽카드 한 줄 오른쪽 글 — "사용 5.2 / 24.0GB", 사용량을 잴 수 없는 카드는 "24.0GB · 사용량을 알 수 없음". */
function memoryText(info) {
  if (info.gpu_used === null || info.gpu_used === undefined) return t("{0}GB · 사용량을 알 수 없음", gb(info.gpu_total));
  return t("사용 {0} / {1}GB", gb(info.gpu_used), gb(info.gpu_total));
}

/** 그래픽카드 이름 칸 — 드라이버가 준 이름, 내장 그래픽이면 뒤에 "(내장)"(gpu_util.gpuLabel과 같은 판정 — info.integrated). 용량은
 *  오른쪽 글에 있어 붙이지 않는다. */
function gpuName(info) {
  return String(info.gpu_name || "") + (info.integrated ? " " + t("(내장)") : "");
}

/** 오늘·이번 달 사용량을 읽어 요금 줄과 풍선을 그린다. 실패하면 풍선 없이 한 줄 안내(잠시 뒤 — 다음 주기나 홈을 다시 열 때 — 다시 읽는다). */
async function refreshCost() {
  const el = document.getElementById("mon-api-cost");
  if (!el) return;
  const seq = ++costSeq;
  let today;
  let month;
  try {
    [today, month] = await Promise.all([fetchUsage("today"), fetchUsage("month")]);
  } catch (_) {
    if (seq === costSeq) {
      lastCost = null;
      el.textContent = t("외부 서비스 사용량을 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다");
      el.removeAttribute("title");
    }
    return;
  }
  if (seq !== costSeq) return;
  lastCost = [costSummary(today), costSummary(month)];
  const view = costView(lastCost[0], lastCost[1]);
  el.textContent = view.text;
  el.title = view.hint;
}

/** '고급 설정 보기'를 켜고 끌 때(oma:view-changed) 요금 줄 풍선만 다시 정한다 — 줄 글은 그대로 둔다(끌어 잡은 글자 선택 유지).
 *  아직 읽지 않았거나 읽지 못했으면(풍선 없음) 그대로. */
function repaintCostHint() {
  const el = document.getElementById("mon-api-cost");
  if (el && lastCost) el.title = costView(lastCost[0], lastCost[1]).hint;
}

/**
 * 요금 한 줄과 풍선 — 둘 다 금액을 알면 "오늘 약 $… · 이번 달 약 $…"(usdText가 '약'을 붙인다)와 '추정 금액' 안내, 아니면 호출 횟수와
 * 금액을 보는 길(대화 모델 탭에서 단가 입력) — 추정 금액 안내는 금액이 보일 때만 맞는 말이다. 단가 칸(API_PRICE_*)은 고급 칸이라
 * '고급 설정 보기'가 꺼져 있으면 그것부터 켜라고 한다(goto.js needsAdvanced — 바로 가기 버튼 이름과 같은 판정).
 */
function costView(a, b) {
  if (a.usd !== null && b.usd !== null) {
    return {
      text: t("외부 서비스 요금: 오늘 {0} · 이번 달 {1}", usdText(a.usd), usdText(b.usd)),
      hint: t("단가로 계산한 추정 금액입니다 — 실제 청구는 서비스 사이트에서 확인하세요"),
    };
  }
  return {
    text: t("외부 서비스 사용: 오늘 {0}회 · 이번 달 {1}회", a.calls.toLocaleString(), b.calls.toLocaleString()),
    hint: needsAdvanced("llm", "API_PRICE_INPUT") && !isAdvanced()
      ? t("금액을 보려면 '고급 설정 보기'를 켜고 대화 모델 탭에서 단가를 넣으세요")
      : t("금액을 보려면 대화 모델 탭에서 단가를 넣으세요"),
  };
}
