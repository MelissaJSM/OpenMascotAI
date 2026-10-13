// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/usage.js
// '기록·진단' 탭의 사용량 카드 두 장 — 모니터링 탭에서 옮겨 왔다(2단계, 스펙 2026-10-13 control-panel-ui §4-9, 동작 그대로 —
// API 사용량 주기 조회만 이 탭이 보일 때로 좁혔다).
//   · GPU 사용량 — 실제로 있는 GPU만 한 줄씩(이름·부하 %·사용량·막대). ws "gpu"(1초)와 /api/state 스냅샷으로 그리고, 목록 구성이
//     바뀐 틱에만 행을 다시 만든다(gpu_util.listSignature — 선택 슬롯 세 탭과 같은 규칙).
//   · API 사용량(3차 스펙 §2-2) — 저장 모드가 API일 때만 보인다(ws "status".provider_mode). GET /api/usage?range=today|month를
//     이 탭이 보이는 동안(창이 가려지면 쉰다 — logsShown) 30초마다·API 모드가 된 순간·이 탭을 열 때·범위 토글에 다시 읽고,
//     늦게 온 옛 응답은 버린다. 다른 탭을 보는 동안은 조회하지 않는다(탭을 열 때 바로 새로 읽는다).
// 모델명·프리셋·GPU 이름은 서버·드라이버 값이라 createElement/textContent로만 넣는다(HTML 주입 차단).
// 부르는 곳: tabs/logs.js(gpuCardHtml·apiCardHtml을 탭에 넣고 init(state)을 부른다).
// EN: Usage cards on the logs tab — per-GPU load/memory bars and the API token/cost table (API mode only), moved from the
//     monitoring tab. The API usage table is polled only while this tab is visible (and re-read when it is opened).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../../gpu_util.js";
import { t, tErr, tMsg } from "../../i18n.js";

// API 사용량 카드(3차 스펙 §2-2) — API 모드에서만 보인다. 이 탭이 보이는 동안 30초 주기 + API 모드가 된 순간 + 탭을 열 때 +
// 범위 토글에 새로고침.
let usageRange = "today";
let usageTimer = null;
let apiMode = false;         // 저장 모드가 API인가(ws "status".provider_mode) — 카드가 보이는 조건
let usageSeq = 0;            // 응답 순번 — 타이머 응답이 토글 뒤에 늦게 와서 다른 범위의 표를 덮지 않게 한다
const USAGE_REFRESH_MS = 30_000;

/** GPU 사용량 카드 HTML(행은 onGpuTick이 채운다). */
export function gpuCardHtml() {
  return `
    <div class="card">
      <h3>${t("GPU 사용량")}</h3>
      <div id="mon-gpu-body"></div>
    </div>`;
}

/** API 사용량 카드 HTML — 처음엔 숨김(저장 모드가 API일 때만 applyStatus가 보인다). */
export function apiCardHtml() {
  return `
    <div class="card" id="mon-usage" hidden>
      <div class="row card-head"><h3>${t("API 사용량")}</h3>
        <div class="seg" id="mon-usage-range">
          <button data-range="today" class="active">${t("오늘")}</button>
          <button data-range="month">${t("이달")}</button>
        </div>
      </div>
      <div class="mon-usage-scroll">
        <table id="mon-usage-table">
          <thead><tr><th>${t("모델")}</th><th>${t("입력")}</th><th>${t("출력")}</th><th>${t("캐시 읽기")}</th><th>${t("캐시 쓰기")}</th><th>${t("호출")}</th><th>${t("추정")}</th></tr></thead>
          <tbody id="mon-usage-body"></tbody>
        </table>
      </div>
      <div id="mon-usage-guard" class="muted"></div>
    </div>`;
}

/** 범위 토글·주기 조회·탭 표시·ws status/gpu를 배선하고 첫 화면을 그린다. logs.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
    btn.addEventListener("click", () => {
      usageRange = btn.dataset.range === "month" ? "month" : "today";
      for (const b of document.querySelectorAll("#mon-usage-range button")) {
        b.classList.toggle("active", b === btn);
      }
      refreshUsage();
    });
  }
  if (usageTimer === null) {
    // 이 탭이 보일 때만 — 다른 탭을 보거나 창이 가려져 있으면(document.hidden, 보고서 U16) 쉬고, 창이 다시 보이면 바로 1회
    usageTimer = setInterval(() => { if (apiMode && logsShown()) refreshUsage(); }, USAGE_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (apiMode && logsShown()) refreshUsage(); });
  }
  // 탭 표시 시 즉시 1회(스펙 §2-4) — main.js가 탭 전환마다 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "logs" && apiMode) refreshUsage();
  });
  on("status", applyStatus);
  on("gpu", onGpuTick);
  applyStatus(state && state.status);
  onGpuTick(state && state.gpu);     // 첫 ws 틱(1초)까지 빈 카드로 두지 않는다
}

/** '기록·진단' 탭이 지금 보이는가 — 탭 구역(#tab-logs)이 활성이고 창이 가려지지 않았다(monitoring.js monitoringShown과 같은 판정 + document.hidden). */
function logsShown() {
  const section = document.getElementById("tab-logs");
  return Boolean(section && section.classList.contains("active")) && !document.hidden;
}

/** ws "status" — API 사용량 카드는 저장 모드가 API일 때만. 방금 API 모드가 됐고 이 탭이 보이면 30초를 기다리지 않고 바로 채운다
 *  (안 보이면 탭을 열 때 oma:tab-shown이 읽는다). */
function applyStatus(s) {
  const nowApi = Boolean(s) && s.provider_mode === "api";
  const usageCard = document.getElementById("mon-usage");
  if (usageCard) usageCard.hidden = !nowApi;
  if (!apiMode && nowApi && logsShown()) refreshUsage();
  apiMode = nowApi;
}

// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다(선택 슬롯 세 탭도 2026-09-11부터 같은 방식).
// 표기 규칙(usageText)·목록 서명(listSignature)은 gpu_util이 소유한다.
let gpuSig = "";     // 지금 그려진 GPU 구성의 서명 — 바뀔 때만 행을 다시 만든다

// ws "gpu" 이벤트(1초 주기) + init의 state.gpu
/** ws "gpu" 핸들러(1초) — 구성 서명이 바뀌면 행을 다시 짓고, 평소엔 막대·문구만 갱신한다. */
function onGpuTick(payload) {
  const body = document.getElementById("mon-gpu-body");
  if (!body) return;
  const list = (payload && payload.list) || [];
  const error = tMsg(payload, "error") || "";      // Vulkan 조회 실패 사유(error_i18n)

  // 1초마다 DOM을 통째로 새로 만들면 progress가 매 틱 깜빡인다 — 구성이 바뀐
  // 틱에서만 행을 다시 짓고, 평소에는 막대 값과 문구만 갱신한다.
  const sig = list.length ? listSignature(list) : `none:${error}`;
  if (sig !== gpuSig) {
    gpuSig = sig;
    buildGpuRows(body, list, error);
  }

  list.forEach((info, i) => {
    const bar = document.getElementById(`mon-gpu-bar-${i}`);
    const pct = document.getElementById(`mon-gpu-pct-${i}`);
    if (!bar || !pct) return;
    const value = usagePercent(info);
    bar.value = value === null ? 0 : value;    // 사용량 미지원이면 빈 막대
    pct.textContent = usageText(info);
    // 부하(보고서 U20) — gpu_load(0~100), 측정할 수 없는 GPU·플랫폼은 null이라 "—"
    const load = document.getElementById(`mon-gpu-load-${i}`);
    if (load) {
      const v = info.gpu_load;
      load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
    }
  });
}

// GPU 이름/오류 문구는 드라이버가 주는 값이라 textContent로만 넣는다(HTML 주입 차단).
/** GPU 사용량 카드의 행(이름·비율·progress)을 새로 만든다. 목록이 비면 사유 문구만. */
function buildGpuRows(body, list, error) {
  body.replaceChildren();
  if (!list.length) {
    // GPU가 없는 것과 Vulkan 조회가 실패한 것을 사유로 구분해 보여준다
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패");
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";

    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.textContent = gpuLabel(info);         // 이름 (용량MB) + 내장 그래픽이면 "(내장)"
    const load = document.createElement("span");
    load.className = "muted";
    load.id = `mon-gpu-load-${i}`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, load, pct);

    const bar = document.createElement("progress");
    bar.id = `mon-gpu-bar-${i}`;
    bar.max = 100;
    bar.value = 0;

    row.append(head, bar);
    body.appendChild(row);
  });
}

// ── API 사용량 카드 ─────────────────────────────────────────────────────────
// GET /api/usage?range=today|month — (프리셋, 모델, 용도)별 행을 모델 행(합계) 아래 용도별 행(접힘)으로 그린다.
// 모델명·프리셋은 서버 값이라 전부 createElement/textContent로만 넣는다(HTML 주입 차단).
// 사유·용도 라벨은 원문(모듈 최상위 상수는 표 로드 전에 평가된다) — 쓰는 곳에서 t()
const GUARD_REASONS = { hourly_limit: "시간당 호출 상한", daily_budget: "오늘 토큰 예산 소진" }; // loc-key
// 용도(Core/llm/providers/base.py PURPOSE_*) 한글 라벨 — 모르는 값은 원문
const PURPOSE_LABELS = {
  chat: "채팅", jarvis: "자비스", observe: "관찰", observe_speak: "관찰 발화", observe_lookup: "관찰 lookup", // loc-key
  notification: "알림", memory: "기억 추출", // loc-key
};

/** 정수를 천 단위 구분 문자열로. */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
/** 추정 금액을 달러 소수 4자리로. null이면 단가 미설정 문구. */
function fmtUsd(v) { return (v === null || v === undefined) ? t("단가 미설정") : `$${Number(v).toFixed(4)}`; }

/** td(또는 tag) 요소 하나를 textContent로 만든다. */
function cell(text, tag = "td") {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}

/** 사용량 표의 행(tr) — 라벨·입력·출력·캐시 읽기·캐시 쓰기·호출·추정. 캐시 쓰기는 추정 금액에 들어가는 몫이라 따로 보인다(S2 후속). */
function usageRow(cls, label, sums, usd) {
  const tr = document.createElement("tr");
  tr.className = cls;
  tr.append(cell(label), cell(fmtInt(sums.prompt_tokens)), cell(fmtInt(sums.completion_tokens)),
            cell(fmtInt(sums.cache_read_tokens)), cell(fmtInt(sums.cache_write_tokens)), cell(fmtInt(sums.calls)),
            cell(fmtUsd(usd)));
  return tr;
}

// 여러 행의 토큰·호출 합계 + 추정 금액 합(하나라도 null이면 null — 부분 합은 과소 추정이라 보이지 않는다)
/** 여러 행의 토큰·호출 합계와 추정 금액 합(하나라도 null이면 null). */
function sumRows(rows) {
  const sums = { prompt_tokens: 0, completion_tokens: 0, cache_read_tokens: 0, cache_write_tokens: 0, calls: 0 };
  let usd = 0;
  for (const r of rows) {
    for (const k of Object.keys(sums)) sums[k] += Number(r[k] || 0);
    if (usd !== null) usd = (r.estimated_usd === null || r.estimated_usd === undefined) ? null : usd + Number(r.estimated_usd);
  }
  return { sums, usd };
}

/** GET /api/usage?range=today|month로 사용량 표와 관찰 가드 문구를 갱신한다. 늦게 온 옛 응답은 버린다. */
async function refreshUsage() {
  const body = document.getElementById("mon-usage-body");
  const guard = document.getElementById("mon-usage-guard");
  if (!body || !guard) return;
  const seq = ++usageSeq;
  let data;
  try {
    data = await api.get(`/api/usage?range=${usageRange}`);
  } catch (err) {
    if (seq !== usageSeq) return;
    guard.textContent = t("사용량 조회 실패: {0}", tErr(err));
    return;
  }
  if (seq !== usageSeq) return;    // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  renderUsageRows(body, data.rows || [], data.totals || {}, data.cost || {});
  guard.textContent = guardText(data.observe_guard);
}

/** (프리셋, 모델)별 합계 행 + 접힌 용도별 행 + 총합 행을 tbody에 그린다. */
function renderUsageRows(body, rows, totals, cost) {
  body.replaceChildren();
  if (!rows.length) {
    const tr = document.createElement("tr");
    const td = cell(t("기록 없음"));
    td.colSpan = 7;
    td.className = "muted";
    tr.appendChild(td);
    body.appendChild(tr);
    return;
  }
  // (preset, model)로 묶는다 — 서버가 preset, model, purpose 순으로 정렬해 주므로 순서는 그대로
  const groups = new Map();
  for (const r of rows) {
    const key = `${r.preset}/${r.model}`;
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(r);
  }
  for (const [, group] of groups) {
    const { sums, usd } = sumRows(group);
    const modelRow = usageRow("mon-usage-model", `${group[0].model} (${group[0].preset})`, sums, usd);
    modelRow.style.cursor = "pointer";
    modelRow.title = t("클릭하면 용도별로 펼칩니다");
    // 키보드로도 펼친다(보고서 U14) — Tab으로 와서 Enter·Space
    modelRow.tabIndex = 0;
    modelRow.setAttribute("role", "button");
    modelRow.setAttribute("aria-expanded", "false");
    const detail = group.map((r) => {
      const tr = usageRow("mon-usage-purpose", PURPOSE_LABELS[r.purpose] ? t(PURPOSE_LABELS[r.purpose]) : r.purpose, r, r.estimated_usd);
      tr.hidden = true;
      return tr;
    });
    /** 용도별 행을 펼치거나 접는다. */
    const toggle = () => {
      for (const tr of detail) tr.hidden = !tr.hidden;
      modelRow.setAttribute("aria-expanded", String(!detail[0].hidden));
    };
    modelRow.addEventListener("click", toggle);
    modelRow.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") { e.preventDefault(); toggle(); }
    });
    body.append(modelRow, ...detail);
  }
  body.appendChild(usageRow("mon-usage-total", t("총합"), totals, cost.estimated_usd));
}

// observe_guard: null = 메인 서버 꺼짐·/hb/state 미응답(기동 중)·로컬 모드, paused면 사유, 아니면 시간당·오늘 사용량
/** observe_guard 객체를 한 줄 문구로 — 없음 / 정지(사유) / 정상(시간당·오늘 사용량). */
function guardText(g) {
  if (!g) return t("관찰 가드: 서버 꺼짐 또는 준비 중");
  if (g.paused) return t("⏸️ 관찰 정지 — {0}", GUARD_REASONS[g.reason] ? t(GUARD_REASONS[g.reason]) : (g.reason || ""));
  const limit = g.limit_per_hour ? String(g.limit_per_hour) : "∞";
  const budget = g.budget ? fmtInt(g.budget) : "∞";
  return t("관찰 정상 · 최근 1시간 {0}/{1}회 · 오늘 {2}/{3} 토큰", g.calls_last_hour || 0, limit, fmtInt(g.used_today), budget);
}
