// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs.js
// '기록·진단' 탭(고급 전용 — 사이드바 버튼·묶음 이름에 data-level="advanced", 스펙 2026-10-13 control-panel-ui §2·§4-9).
// 모니터링 탭에서 옮겨 온 System 로그·LLM 로그 두 창(경고·오류만·복사·비우기·세로 크기 조절)과 System 로그 머리의
// [진단 로그 파일](바로 저장, logs/diag_log.js). 줄은 ws "log"가 채우고(재연결이면 먼저 비운다 — 서버가 재생 버퍼를 다시 보낸다),
// 다른 탭과 main.js는 appendLog를 import해 System 로그창에 안내를 남긴다. main.js 탭 등록부 맨 앞이라 다른 탭이 그리기 전에
// 창이 생긴다. 설정 키는 없다(main.js는 init만 부른다).
// EN: "Logs & diagnostics" tab (advanced only) — the System / LLM log panes (problems-only filter, copy, clear, resizable)
//     and the diagnostic-log-file toggle, moved from the monitoring tab. Other modules import appendLog; main.js boots this
//     module first so the panes exist before anyone logs.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../ws.js";
import { copyText } from "../clipboard.js";
import { notify } from "../notice.js";
import * as diagLog from "./logs/diag_log.js";
import { t, tErr } from "../i18n.js";

const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 로그 도구·진단 로그 파일·ws log/reconnect를 배선한다. main.js가 부팅 때 맨 먼저 한 번 부른다. */
export function init() {
  document.getElementById("tab-logs").innerHTML = `
    <div class="card">
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
        ${diagLog.toggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>`;

  document.getElementById("mon-sys-clear").addEventListener("click", () => clearPane("log-system"));
  document.getElementById("mon-llm-clear").addEventListener("click", () => clearPane("log-llm"));
  // 로그창 도구(보고서 U19) — 경고·오류만(정보 줄 숨김, 지우지 않는다)·복사(보이는 줄만)
  document.getElementById("mon-sys-problems").addEventListener("change", (e) => {
    const pane = document.getElementById("log-system");
    pane.classList.toggle("only-problems", e.target.checked);
    pane.scrollTop = pane.scrollHeight;
  });
  document.getElementById("mon-sys-copy").addEventListener("click", () => copyPane("log-system"));
  document.getElementById("mon-llm-copy").addEventListener("click", () => copyPane("log-llm"));
  diagLog.init({ report });          // 진단 로그 파일(바로 저장)

  on("log", appendLog);
  // 재연결 시 서버가 로그 재생 버퍼를 통째로 다시 보낸다 — 먼저 비워야 같은 줄이
  // 중복 누적되지 않는다. 재생 버퍼가 최근 로그를 곧바로 다시 채우므로 손실은 없다.
  on("reconnect", clearLogPanes);

  // 숨은 탭에서는 스크롤 값이 0이라 꼬리를 따라가지 못한다 — '기록·진단'을 열 때 두 창을 맨 아래로(main.js showTab이 쏜다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (!e.detail || e.detail.tab !== "logs") return;
    for (const id of ["log-system", "log-llm"]) {
      const pane = document.getElementById(id);
      if (pane) pane.scrollTop = pane.scrollHeight;
    }
  });
}

/** 로그창 하나를 비운다. */
function clearPane(id) {
  const pane = document.getElementById(id);
  if (pane) pane.innerHTML = "";
}

/** System·LLM 로그창을 모두 비운다(재연결 시 재생 버퍼 중복 방지). */
function clearLogPanes() {
  clearPane("log-system");
  clearPane("log-llm");
}

/** 로그창(id)의 보이는 줄(경고·오류만이면 그 줄만)을 복사한다. */
async function copyPane(id) {
  const pane = document.getElementById(id);
  if (!pane) return;
  const lines = Array.from(pane.children).filter((div) => div.offsetParent !== null || !pane.classList.contains("only-problems"))
    .map((div) => div.textContent);
  if (!lines.length) { report(t("복사할 로그가 없습니다"), "log-warning"); return; }
  try {
    await copyText(lines.join("\n"));
    report(t("로그 {0}줄을 복사했습니다", lines.length), "log-success");
  } catch (err) {
    report(t("로그를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
