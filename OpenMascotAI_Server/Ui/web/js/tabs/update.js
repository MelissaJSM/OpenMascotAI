// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/update.js
// 업데이트 탭 — 현재/최신 버전, [최신 버전 확인], [지금 업데이트](다운로드→검증→적용기 기동→재시작), 마지막 적용 결과.
// 상태는 /api/state.update + ws update_status, 진행률은 download_progress(key=ServerUpdate)(라이브러리 탭과 같은 계약).
// EN: Update tab — current/latest version, check and update-now (download, verify, applier, restart), last result.
//     main.js calls init(state) only; progress arrives via ws update_status and download_progress(key=ServerUpdate).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { appendLog } from "./monitoring.js";
import { t, tErr, tMsg } from "../i18n.js";

const KEY = "ServerUpdate";
let bannerDismissed = false;
let lastStatus = null;

/** 모니터링 탭 System 로그창에 한 줄 남긴다. */
function log(message, css = "log-info") { appendLog({ channel: "system", css, message }); }
/** 버전 표시 문자열 — "v" 접두를 보장한다. 값이 없으면 "—". */
function disp(v) { if (!v) return "—"; return /^v/i.test(v) ? v : `v${v}`; }
/** 바이트 수를 "12.3 MB" 형식으로. null이면 "-". */
function humanBytes(n) {
  if (n === null || n === undefined) return "-";
  const u = ["B", "KB", "MB", "GB"]; let i = 0; let x = Number(n);
  while (x >= 1024 && i < u.length - 1) { x /= 1024; i++; }
  return `${x.toFixed(i ? 1 : 0)} ${u[i]}`;
}

/** 탭 DOM을 조립하고 버튼·상단 배너·ws update_status/download_progress/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-update").innerHTML = `
    <div class="card">
      <div class="row card-head"><h3>${t("서버 업데이트")}</h3></div>
      <div class="row"><span>${t("현재 버전")}</span><span class="spacer"></span><b id="upd-current">—</b></div>
      <div class="row"><span>${t("최신 버전")}</span><span class="spacer"></span><span id="upd-latest">—</span>
        <button id="upd-check">${t("최신 버전 확인")}</button></div>
      <div class="row"><span class="muted" id="upd-hint">${t("GitHub Release에서 서버 zip을 내려받아 적용하고 관리 패널을 다시 시작합니다. 적용 중에는 서버가 잠시 멈춥니다.")}</span></div>
      <div class="row"><span class="spacer"></span><button id="upd-apply" class="accent" disabled>${t("지금 업데이트")}</button></div>
    </div>
    <div class="card" id="upd-progress-card">
      <div class="row"><progress id="upd-bar" max="100" value="0" class="grow"></progress></div>
      <div class="row"><span id="upd-pct" class="muted">${t("진행률: {0}%", 0)}</span><span id="upd-speed" class="muted">${t("속도: {0}", "-")}</span></div>
      <div class="row"><span id="upd-status">${t("상태: 대기")}</span><span class="spacer"></span><button id="upd-cancel" disabled>${t("취소")}</button></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("마지막 적용")}</h3><button id="upd-log-btn">${t("로그 보기")}</button></div>
      <div class="row"><span id="upd-last" class="muted">${t("기록 없음")}</span></div>
      <pre id="upd-log" class="log-pane hidden" style="max-height:240px;overflow:auto"></pre>
    </div>`;
  document.getElementById("upd-check").addEventListener("click", onCheck);
  document.getElementById("upd-apply").addEventListener("click", onApply);
  document.getElementById("upd-cancel").addEventListener("click", () => api.post(`/api/downloads/${KEY}/cancel`).catch((e) => log(t("[업데이트] 취소 실패: {0}", tErr(e)), "log-error")));
  document.getElementById("upd-log-btn").addEventListener("click", toggleLog);
  document.getElementById("update-banner-go").addEventListener("click", () => document.querySelector('.nav-btn[data-tab="update"]').click());
  document.getElementById("update-banner-close").addEventListener("click", () => { bannerDismissed = true; renderBanner(); });

  applyStatus((state && state.update) || { current: state && state.version });
  applyProgress(((state && state.downloads) || {})[KEY]);
  on("update_status", applyStatus);
  on("download_progress", (p) => { if (p && p.key === KEY) applyProgress(p); });
  // 브라우저 탭으로 열어 둔 경우: 적용 뒤 새 관리 패널에 ws가 재연결되면 /api/state를 다시 읽어
  // 현재 버전·phase("applying" 고착)·진행 표시를 새 패널 기준으로 맞춘다(pywebview 경로는 창이 새로 뜨므로 무관).
  on("reconnect", async () => {
    try {
      const s = await api.get("/api/state");
      applyStatus((s && s.update) || { current: s && s.version });
      applyProgress(((s && s.downloads) || {})[KEY]);
    } catch (_) { /* 재연결 직후 일시 실패는 다음 이벤트가 덮는다 */ }
  });
}

/** /api/state.update 또는 ws update_status 페이로드를 버전·버튼 활성·마지막 결과·배너에 반영한다. */
function applyStatus(st) {
  lastStatus = st || {};
  document.getElementById("upd-current").textContent = disp(lastStatus.current);
  const latestEl = document.getElementById("upd-latest");
  if (lastStatus.error) latestEl.textContent = t("확인 실패 — {0}", String(tMsg(lastStatus, "error")).slice(0, 60));   // error_i18n으로 번역
  else if (!lastStatus.latest) latestEl.textContent = "—";
  else latestEl.textContent = lastStatus.available ? t("{0} 사용 가능", disp(lastStatus.latest)) : t("최신 버전입니다 ({0})", disp(lastStatus.latest));
  const busy = ["downloading", "staged", "applying"].includes(lastStatus.phase);
  document.getElementById("upd-apply").disabled = !lastStatus.available || busy;
  document.getElementById("upd-check").disabled = busy;
  const last = lastStatus.last_result;
  document.getElementById("upd-last").textContent = last ? `${last.ok ? t("성공") : t("실패")} — ${last.line}` : t("기록 없음");
  renderBanner();
}

/** 상단 업데이트 배너 표시 여부 — 새 버전이 있고, 닫지 않았고, 적용 중이 아닐 때만. */
function renderBanner() {
  const b = document.getElementById("update-banner");
  const show = Boolean(lastStatus && lastStatus.available) && !bannerDismissed && lastStatus.phase !== "applying";
  b.classList.toggle("hidden", !show);
  if (show) document.getElementById("update-banner-ver").textContent = disp(lastStatus.latest);
}

/** download_progress(key=ServerUpdate) 페이로드를 진행 막대·속도·상태·취소 버튼에 반영한다. */
function applyProgress(p) {
  const payload = p || {};
  document.getElementById("upd-bar").value = payload.pct || 0;
  document.getElementById("upd-pct").textContent = t("진행률: {0}% ({1} / {2})", payload.pct || 0, humanBytes(payload.received), humanBytes(payload.total));
  document.getElementById("upd-speed").textContent = payload.speed_bps ? t("속도: {0}", `${humanBytes(payload.speed_bps)}/s`) : t("속도: {0}", "-");
  document.getElementById("upd-status").textContent = payload.status_text ? tMsg(payload, "status_text") : t("상태: 대기");
  document.getElementById("upd-cancel").disabled = !payload.running;
}

/** [최신 버전 확인] — POST /api/update/check 결과를 applyStatus로 반영한다. */
async function onCheck() {
  const btn = document.getElementById("upd-check"); btn.disabled = true;
  document.getElementById("upd-latest").textContent = t("확인 중…");
  try { applyStatus(await api.post("/api/update/check")); }
  catch (e) { log(t("[업데이트] 확인 실패: {0}", tErr(e)), "log-error"); btn.disabled = false; }
}

/** [지금 업데이트] — POST /api/update/apply(다운로드 시작). 이후 진행은 ws가 잇는다. */
async function onApply() {
  const btn = document.getElementById("upd-apply"); btn.disabled = true;
  try { await api.post("/api/update/apply"); log(t("[업데이트] 다운로드를 시작합니다 — 완료되면 서버를 멈추고 적용 후 관리 패널이 다시 시작됩니다"), "log-warning"); }
  catch (e) { log(t("[업데이트] 시작 실패: {0}", tErr(e)), "log-error"); btn.disabled = false; }
}

/** [로그 보기] — 마지막 적용 로그(GET /api/update/last-log)를 펼치거나 접는다. */
async function toggleLog() {
  const pre = document.getElementById("upd-log");
  if (!pre.classList.contains("hidden")) { pre.classList.add("hidden"); return; }
  try { pre.textContent = (await api.get("/api/update/last-log")).text || t("(기록 없음)"); pre.classList.remove("hidden"); }
  catch (e) { log(t("[업데이트] 로그 조회 실패: {0}", tErr(e)), "log-error"); }
}
