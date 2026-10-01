// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/update.js
// 업데이트 탭 — 현재/최신 버전, [최신 버전 확인], [지금 업데이트](확인창 → 다운로드→검증→적용기 기동→재시작), 마지막 적용 결과.
// 상태는 /api/state.update + ws update_status, 진행률은 download_progress(key=ServerUpdate)(라이브러리 탭과 같은 계약).
//   · 오류는 예외 원문 대신 서버가 싣는 error_code(서버 update/service.py ERROR_CODES)별 사람 말로 보이고, 원문은
//     툴팁에 남긴다(보고서 U11). 다시 확인하는 동안(stage checking)은 지난 오류 대신 "확인 중…"을 보인다.
//   · [취소]는 서버가 취소를 보지 않는 단계(stage: staged·applying)에서 끈다(보고서 N3). 받은 뒤의 검증(verifying)은
//     서버가 단계 사이마다 취소를 보므로 누를 수 있다(보고서 D12).
//   · 최신 버전 옆 "변경 내용 보기" — 서버가 피드에서 실은 릴리스 페이지(notes_url, https만)를 기본 브라우저로 연다
//     (다른 외부 링크와 같은 target="_blank" 방식, 조사 A8 #14). 확인 실패는 서버가 System 로그에도 한 줄 남긴다.
// EN: Update tab — current/latest version, check and update-now (confirm, download, verify, applier, restart), last
//     result, and a "what's new" link to the release page. Errors are shown by error_code with the raw text as a
//     tooltip; Cancel is disabled once the server no longer honours it. main.js calls init(state) only; progress
//     arrives via ws update_status and download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import * as dirty from "../dirty.js";
import { notify } from "../notice.js";
import { on } from "../ws.js";
import { appendLog } from "./monitoring.js";
import { t, tErr, tMsg } from "../i18n.js";

const KEY = "ServerUpdate";
let bannerDismissed = false;
let lastStatus = null;
let lastProgress = null;      // 마지막 download_progress(key=ServerUpdate) — [취소] 활성 판정
let serverRunning = false;    // ws status.running — 확인창의 "대화가 끊긴다" 줄

// 오류 코드 → 사람 말(서버 update/service.py ERROR_CODES·error_code_of와 같은 키 — 정적 테스트가 대조한다).
// 원문(status.error)은 툴팁으로 — 문의할 때 쓴다. 문구는 원문 — 쓰는 곳에서 t(). 모르는 코드는 unknown.
const ERROR_TEXT = {
  no_release: "아직 받을 수 있는 서버 릴리스가 없습니다", // loc-key
  rate_limited: "GitHub 요청 한도를 넘었습니다 — 잠시 뒤(길어도 1시간) 다시 확인하세요", // loc-key
  network: "GitHub에 연결하지 못했습니다 — 인터넷 연결을 확인하세요", // loc-key
  disk_full: "저장 공간이 부족합니다 — 서버 폴더가 있는 드라이브의 공간을 비운 뒤 다시 시도하세요", // loc-key
  permission: "서버 폴더에 쓸 권한이 없습니다 — 폴더 권한을 확인하거나 다른 위치에 설치하세요", // loc-key
  verify_failed: "받은 파일 검증에 실패했습니다 — 다시 시도하세요", // loc-key
  unknown: "알 수 없는 오류 — System 로그를 확인하세요", // loc-key
};
// 적용이 진행 중인 phase(서버 update/service.py BUSY_PHASES와 같은 값) — 이 동안 [지금 업데이트]·[최신 버전 확인]을 끈다.
const BUSY_PHASES = ["downloading", "staged", "applying"];
// 서버가 이 단계부터는 취소를 받지 않는다(준비 완료 뒤 — 서버를 멈추고 적용기로 넘긴다) — [취소]를 끈다(보고서 N3).
// 검증(verifying) 중에는 서버가 단계 사이마다 취소를 본다(서버 update/service.py, 보고서 D12).
const CANCEL_LOCKED_STAGES = ["staged", "applying"];

/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}
/** 버전 표시 문자열 — "v" 접두를 보장한다. 값이 없으면 "—". */
function disp(v) { if (!v) return "—"; return /^v/i.test(v) ? v : `v${v}`; }
/** 바이트 수를 "12.3 MB" 형식으로. null이면 "-". */
function humanBytes(n) {
  if (n === null || n === undefined) return "-";
  const u = ["B", "KB", "MB", "GB"]; let i = 0; let x = Number(n);
  while (x >= 1024 && i < u.length - 1) { x /= 1024; i++; }
  return `${x.toFixed(i ? 1 : 0)} ${u[i]}`;
}

/** 탭 DOM을 조립하고 버튼·상단 배너·ws update_status/download_progress/status/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-update").innerHTML = `
    <div class="card">
      <div class="row card-head"><h3>${t("서버 업데이트")}</h3></div>
      <div class="row"><span>${t("현재 버전")}</span><span class="spacer"></span><b id="upd-current">—</b></div>
      <div class="row"><span>${t("최신 버전")}</span><span class="spacer"></span><span id="upd-latest">—</span>
        <a id="upd-notes" target="_blank" rel="noopener" hidden title="${t("GitHub 릴리스 페이지를 기본 브라우저로 엽니다")}">${t("변경 내용 보기 ↗")}</a>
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

  serverRunning = Boolean(state && state.status && state.status.running);
  applyStatus((state && state.update) || { current: state && state.version });
  applyProgress(((state && state.downloads) || {})[KEY]);
  on("update_status", applyStatus);
  on("download_progress", (p) => { if (p && p.key === KEY) applyProgress(p); });
  on("status", (s) => { serverRunning = Boolean(s && s.running); });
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

/** 상태의 오류를 사람 말 한 줄로 — 적용 실패(phase failed)와 확인 실패를 가른다. 오류가 없으면 "". */
function errorText(st) {
  if (!st.error) return "";
  const msg = t(ERROR_TEXT[st.error_code] || ERROR_TEXT.unknown);
  return st.phase === "failed" ? t("업데이트 실패 — {0}", msg) : t("확인 실패 — {0}", msg);
}

/** /api/state.update 또는 ws update_status 페이로드를 버전·버튼 활성·마지막 결과·배너·[취소]에 반영한다. */
function applyStatus(st) {
  lastStatus = st || {};
  document.getElementById("upd-current").textContent = disp(lastStatus.current);
  const latestEl = document.getElementById("upd-latest");
  // 다시 확인하는 동안 서버 상태에는 지난 확인의 오류가 아직 남아 있다 — 그 오류 대신 "확인 중…"을 먼저 그린다
  if (lastStatus.stage === "checking") {
    latestEl.textContent = t("확인 중…");
    latestEl.title = "";
  } else if (lastStatus.error) {
    latestEl.textContent = errorText(lastStatus);
    latestEl.title = String(tMsg(lastStatus, "error"));   // 원문(error_i18n으로 번역) — 문의·로그 대조용
  } else {
    latestEl.title = "";
    if (!lastStatus.latest) latestEl.textContent = "—";
    else latestEl.textContent = lastStatus.available ? t("{0} 사용 가능", disp(lastStatus.latest)) : t("최신 버전입니다 ({0})", disp(lastStatus.latest));
  }
  renderNotesLink(lastStatus);
  const busy = BUSY_PHASES.includes(lastStatus.phase);
  document.getElementById("upd-apply").disabled = !lastStatus.available || busy;
  document.getElementById("upd-check").disabled = busy || lastStatus.stage === "checking";
  const last = lastStatus.last_result;
  document.getElementById("upd-last").textContent = last ? `${last.ok ? t("성공") : t("실패")} — ${last.line}` : t("기록 없음");
  renderBanner();
  renderCancel();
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

/** "변경 내용 보기" 링크 — 서버가 준 릴리스 페이지(notes_url)가 https 주소일 때만 보인다(조사 A8 #14). 확인 중·실패면 숨긴다. */
function renderNotesLink(st) {
  const a = document.getElementById("upd-notes");
  if (!a) return;
  const url = httpsUrl(st.notes_url);
  const ok = Boolean(url) && Boolean(st.latest) && !st.error && st.stage !== "checking";
  a.hidden = !ok;
  if (ok) a.href = url;
  else a.removeAttribute("href");
}

/** 상단 업데이트 배너 표시 여부 — 새 버전이 있고, 닫지 않았고, 적용 중이 아닐 때만. */
function renderBanner() {
  const b = document.getElementById("update-banner");
  const show = Boolean(lastStatus && lastStatus.available) && !bannerDismissed && lastStatus.phase !== "applying";
  b.classList.toggle("hidden", !show);
  if (show) document.getElementById("update-banner-ver").textContent = disp(lastStatus.latest);
}

/** [취소] 활성 — 받는 중·검증 중일 때만, 그리고 서버가 취소를 받지 않는 단계(준비 완료·적용)에서는 끈다(N3·D12). */
function renderCancel() {
  const locked = CANCEL_LOCKED_STAGES.includes((lastStatus || {}).stage);
  document.getElementById("upd-cancel").disabled = !(lastProgress && lastProgress.running) || locked;
}

/** download_progress(key=ServerUpdate) 페이로드를 진행 막대·속도·상태·취소 버튼에 반영한다. */
function applyProgress(p) {
  const payload = p || {};
  lastProgress = payload;
  document.getElementById("upd-bar").value = payload.pct || 0;
  document.getElementById("upd-pct").textContent = t("진행률: {0}% ({1} / {2})", payload.pct || 0, humanBytes(payload.received), humanBytes(payload.total));
  document.getElementById("upd-speed").textContent = payload.speed_bps ? t("속도: {0}", `${humanBytes(payload.speed_bps)}/s`) : t("속도: {0}", "-");
  document.getElementById("upd-status").textContent = payload.status_text ? tMsg(payload, "status_text") : t("상태: 대기");
  renderCancel();
}

/** [최신 버전 확인] — POST /api/update/check 결과를 applyStatus로 반영한다. 요청 자체가 실패해도 "확인 중…"에 머물지 않는다. */
async function onCheck() {
  const btn = document.getElementById("upd-check"); btn.disabled = true;
  const latestEl = document.getElementById("upd-latest");
  latestEl.textContent = t("확인 중…");
  latestEl.title = "";
  try { applyStatus(await api.post("/api/update/check")); }
  catch (e) {
    log(t("[업데이트] 확인 실패: {0}", tErr(e)), "log-error");
    latestEl.textContent = t("확인 실패 — {0}", t("관리 서버에 요청하지 못했습니다"));
    latestEl.title = tErr(e);
    btn.disabled = false;
  }
}

/** [지금 업데이트] 확인창 문구 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경 경고. */
function applyConfirmText() {
  const s = lastStatus || {};
  const lines = [
    t("새 버전: {0}", disp(s.latest) + (s.size_bytes ? ` (${humanBytes(s.size_bytes)})` : "")),
    t("받은 뒤 서버를 멈추고 새 버전을 적용한 다음 관리 패널을 다시 시작합니다."),
  ];
  if (serverRunning) lines.push(t("진행 중인 대화·음성은 끊깁니다."));
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."));
  lines.push(t("계속할까요?"));
  return lines.join("\n");
}

/** [지금 업데이트] — 확인창 뒤 POST /api/update/apply(다운로드 시작). 이후 진행은 ws가 잇는다(보고서 U11). */
async function onApply() {
  if (!window.confirm(applyConfirmText())) return;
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
