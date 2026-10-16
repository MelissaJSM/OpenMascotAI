// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs.js
// '기록·진단' 탭(고급 전용 — 사이드바 버튼·묶음 이름에 data-level="advanced", 스펙 2026-10-13 control-panel-ui §2·§4-9).
// 위에서부터 서버 상태(표시등 6개·실행 백엔드·실행 정보 — logs/server_state.js) · 진단([진단 정보 복사]·[진단 묶음 저장]) · 서버 기록(예전
// 'System 로그') · 대화 모델 기록(예전 'LLM 로그' — 두 이름은 스펙 2026-10-13 control-panel-ui §2 표, 계획 8) · GPU 사용량 · API 사용량(API
// 모드에서만) · 웹 검색 시험 — 모두 다른 탭에서 옮겨 왔다(2단계·홈 단계, 동작 그대로). 코드의 "System 로그창"은 서버 기록 창이다.
//   · 로그 두 창(경고·오류만·복사·비우기·세로 크기 조절)과 System 로그 머리의 [진단 로그 파일](바로 저장, logs/diag_log.js).
//     줄은 ws "log"가 채우고(재연결이면 먼저 비운다 — 서버가 재생 버퍼를 다시 보낸다), 다른 탭과 main.js는 appendLog를 import해
//     System 로그창에 안내를 남긴다. main.js 탭 등록부 맨 앞이라 다른 탭이 그리기 전에 창이 생긴다.
//   · 진단 두 버튼 — 홈 '문제' 카드의 같은 버튼과 같은 동작이다. 진단 줄·준비 점검을 모으는 쪽이 모니터링(홈)이고 모니터링이
//     이 모듈을 import하므로, 반대로 부르지 않고 window 이벤트(oma:diag-copy·oma:diag-bundle, detail.button = 누른 버튼)로 넘긴다.
//     받은 쪽(tabs/monitoring.js)은 detail.handled를 참으로 단다 — 홈 탭이 부팅에 실패해 받을 리스너가 없으면 그 표시가 없어 이 탭이 까닭을 알린다.
//   · GPU·API 사용량 카드 — logs/usage.js.
//   · 웹 검색 시험(버튼 이름은 아직 'RAG 테스트') — POST /api/rag/test로 ddgs 검색 1회(목소리 탭에서 옮김).
// 설정 키는 없다(main.js는 init만 부른다).
// EN: "Logs & diagnostics" tab (advanced only) — diagnostics buttons (handled by the monitoring module through window events),
//     the System / LLM log panes with the diagnostic-log-file toggle, GPU / API usage cards and the web-search test, all moved
//     from other tabs without behaviour changes, under the server-state card (six raw lamps, backend, runtime line — moved from
//     the home tab). Other modules import appendLog; main.js boots this module first.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { copyText } from "../clipboard.js";
import { notify } from "../notice.js";
import * as diagLog from "./logs/diag_log.js";
import * as serverState from "./logs/server_state.js";
import * as usage from "./logs/usage.js";
import { t, tErr, tMsg } from "../i18n.js";

const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다
const EARLY_MAX = 200;        // 로그창이 생기기 전에 받아 두는 줄 수 상한
const early = [];             // 로그창이 생기기 전(부팅 중 — 이 탭 init 전, '고급 설정 보기' 저장 실패 같은)에 온 줄 — init이 붙인다

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 진단 버튼·로그 도구·사용량 카드·웹 검색 시험·ws log/reconnect를 배선한다. main.js가 부팅 때 맨 먼저 부른다. */
export function init(state) {
  document.getElementById("tab-logs").innerHTML = `
    ${serverState.cardHtml()}
    <div class="card" id="logs-diag">
      <div class="row"><h3>${t("진단")}</h3><span class="spacer"></span>
        <button id="logs-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="logs-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("서버 기록")}</h3><span class="spacer"></span>
        ${diagLog.toggleHtml()}
        <label title="${t("정보·성공 줄을 숨기고 노란 경고와 빨간 오류만 봅니다")}"><input type="checkbox" id="mon-sys-problems"> ${t("경고·오류만")}</label>
        <button id="mon-sys-copy">${t("복사")}</button>
        <button id="mon-sys-clear">${t("비우기")}</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("대화 모델 기록")}</h3><span class="spacer"></span>
        <button id="mon-llm-copy">${t("복사")}</button>
        <button id="mon-llm-clear">${t("비우기")}</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>
    ${usage.gpuCardHtml()}
    ${usage.apiCardHtml()}
    <div class="card" id="logs-rag">
      <h3>${t("웹 검색 시험")}</h3>
      <div class="row">
        <button id="logs-rag-test">${t("RAG 테스트")}</button>
        <span id="logs-rag-result" class="muted">${t("결과 : (버튼을 누르면 ddgs 웹 검색을 1회 실행합니다)")}</span>
      </div>
    </div>`;
  // 로그창이 생기기 전에 들어온 줄을 차례대로 붙인다 — 예전에는 버렸다(관리 패널 1단계 최종 검토: 부팅 중 스위치 저장 실패 줄)
  for (const p of early.splice(0)) appendLog(p);

  // 진단 두 버튼 → 모니터링(window 이벤트, 순환 import 금지) — 누른 버튼을 실어 보내 그 버튼을 잠근다. 받는 쪽(monitoring.js)이
  // detail.handled를 남긴다 — 홈 탭이 부팅에 실패해 받을 리스너가 없으면 눌러도 아무 일이 없으므로 그때는 알린다
  for (const [id, type] of [["logs-diag-copy", "oma:diag-copy"], ["logs-diag-bundle", "oma:diag-bundle"]]) {
    const button = document.getElementById(id);
    button.addEventListener("click", () => {
      const detail = { button, handled: false };
      window.dispatchEvent(new CustomEvent(type, { detail }));
      if (!detail.handled) report(t("홈 탭을 불러오지 못해 진단 기능을 쓸 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-error");
    });
  }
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
  document.getElementById("logs-rag-test").addEventListener("click", onRagTest);

  // 로그 구독은 사용량 카드·진단 로그 파일 배선보다 먼저 — 그쪽이 예외를 내 이 탭이 초기화 실패로 끝나도 로그창은 계속 채워진다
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

  diagLog.init({ report });          // 진단 로그 파일(바로 저장)
  usage.init(state);                 // GPU·API 사용량 카드(ws gpu·status, 이 탭이 보이는 동안 30초 주기)
  serverState.init(state);           // 서버 상태 카드(표시등·실행 백엔드 — ws status, 실행 정보는 이 탭이 보이는 동안 5초 주기)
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

// ── 웹 검색 시험(스펙 §4-9 — 버튼 이름은 아직 'RAG 테스트') ───────────────────────
// ddgs 웹 검색 1회를 실제로 실행해 검색 차단 환경(방화벽·네트워크)을 진단한다.
// 첫 실행은 ddgs 지연 import 때문에 몇 초 걸릴 수 있다 (서버가 20초 타임아웃 보유).
/** [RAG 테스트] — POST /api/rag/test로 ddgs 검색 1회를 실행해 결과를 표시한다. */
async function onRagTest() {
  const button = document.getElementById("logs-rag-test");
  const result = document.getElementById("logs-rag-result");
  button.disabled = true;
  result.textContent = t("결과 : 검색 중... (첫 실행은 몇 초 걸립니다)");
  result.className = "muted";
  try {
    const out = await api.post("/api/rag/test");
    if (out && out.ok) {
      result.textContent =
        t("결과 : OK — {0}건, {1}ms (첫 결과: {2})", out.count ?? "", out.elapsed_ms ?? "", out.first_title ?? "");
      result.className = "log-success";
    } else {
      result.textContent = t("결과 : FAIL — {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류"));
      result.className = "log-error";
    }
  } catch (err) {
    result.textContent = t("결과 : FAIL — {0}", tErr(err));
    result.className = "log-error";
  } finally {
    button.disabled = false;
  }
}

// 다른 탭도 사용자 안내를 같은 System 로그창에 남길 수 있도록 내보낸다
// (기존 PyQt판에서 각 컨트롤러가 같은 logger로 남기던 문구들).
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). 로그창이 아직
 *  없으면(부팅 중) 받아 두었다가 init이 붙인다(EARLY_MAX줄까지). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) {
    if (early.length < EARLY_MAX) early.push(p);
    return;
  }
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
