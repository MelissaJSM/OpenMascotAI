// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql.js
// 데이터 탭(사이드바 data-tab="sql", 스펙 2026-10-13 control-panel-ui §4-7) — 위에서부터:
//   · '백업' 카드 — [지금 백업 파일 만들기](GET /api/db/export — fetch로 받아 상태를 본 뒤에만 blob으로 저장, 실패는 200 + JSON {ok:false,
//     error, tech}로도 온다)·[백업에서 되돌리기](숨긴 file input → 확인 창 → multipart POST /api/db/import) + 안내 두 줄. 되돌리기는 서버가
//     켜져 있거나 켜지는 중이면 막는다 — 판정은 홈·캐릭터 탭과 같은 service_state.serverBusy(서버 run_while_idle의 '떠 있는 프로세스가 없을
//     때'와 같은 뜻): 버튼은 aria-disabled(busy.js setBlocked — 포커스가 남고, 화면 낭독기가 까닭 줄을 함께 읽는다 — aria-describedby는
//     막혔을 때만 단다) + 까닭 한 줄 + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop). 램프가 아직 못 본 프로세스는 서버가
//     code "server_running"으로 거절한다 — 그 거절은 깨끗이 멈춘 상태 프레임(service_state.cleanStop)이나 [서버 잠시 멈추기]가 끝날
//     때까지 막아 둔다(tabs/character.js와 같은 규칙).
//   · '자동 백업'(sql/auto_backup.js — 바로 저장)·'대화 내보내기'(sql/chat_export.js) 카드
//   · '초기화' 카드(빨강, 따로 떨어진 카드 — 공통 설계 §6-2, 예전 데이터 표 도구줄의 두 버튼) — [대화 기록 모두 지우기](POST
//     /api/db/clear-logs — 대화 기록·대화 목록과 대화에서 뽑아낸 기억, 직접 적은 기억은 남는다)·[서버 설정 처음으로](POST
//     /api/db/reset-settings — 대화·기억·API 키는 남는다), 패널 안 창 두 번(dialog.js — 첫 창은 지워지는 것·남는 것·지우기 전 백업, 둘째 창은
//     되돌릴 수 있는지 — 자동 백업이 켜져 있으면 백업에서 되돌릴 수 있다고, 아니면 되돌릴 수 없다고). 둘째 창은 줄 맨 앞(dialog.js
//     followUp). 서버는 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못하면 하지 않는다(그 약속 — 결과 줄에 서버의 쉬운 사유, 원문은
//     '▸ 자세히'), 하면 결과 줄에 그 백업 파일 이름("지우기 전 백업: …"). 처음으로 되돌리는 것에는 다른 기기에서 접속 허용도 든다(창이 말한다).
//     "지우기 전에 자동으로 백업합니다"는 자동 백업이 켜져 있을 때만 그렇게 말하고, 꺼져 있으면 먼저 백업하라고 한다(auto_backup.js가 알린다).
//   · 고급(data-level="advanced"): '데이터 파일'(위치·열 수 있는지 — GET /api/db/status, 탭을 열 때 다시 읽는다), '개발자 도구 — 데이터 표
//     직접 편집'(sql/browser.js — 경고 한 줄)
//   · 결과는 카드마다 결과 줄(sql/lines.js — role="status", 서버 사유 원문은 '▸ 자세히', 같은 줄을 System 로그에도). 사이드바 알림은 쓰지
//     않는다. 단, 페이지를 새로 읽는 결과(서버 설정 처음으로·되돌리기·데이터 표 설정 칸 저장)는 main.js가 새로 읽은 뒤 사이드바 알림으로
//     알리고, 이 탭은 같은 글을 그 카드의 결과 줄에 로그 없이 다시 둔다 — 줄은 init이 만들면서 채우므로 바뀜으로 읽히지 않는다(한 번만 읽힌다).
//     그 결과 줄 자리(sqlLine)를 넘긴 새로 읽기만 그렇게 한다 — 이 탭에서 누른 [변경 취소]·언어 전환의 안내는 사이드바 알림에만 둔다.
//   · 관리 패널에 닿지 못한 실패는 fetch를 직접 쓰는 곳(백업 파일 받기·되돌리기)도 api.js networkError 꼴로 바꿔 공용 한 줄(lines.js
//     failure)로 알린다 — 브라우저 원문("Failed to fetch")은 '▸ 자세히'.
//   · 설정 처음으로·되돌리기가 성공하면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js, 보고서 D6) — 옛 폼 그대로
//     [설정 적용]을 누르면 그 전 설정이 다시 저장되고, 되돌린 뒤 데이터 표·기억 탭의 옛 행 번호로 편집하면 새 데이터의 같은 번호 행이
//     바뀐다(N2). 미적용 변경이 있으면 확인 창에 "함께 사라진다"를 덧붙인다.
//   · 대화 기록 지우기는 설정과 무관하므로 새로 읽지 않고 데이터 표와 기억 탭만 다시 읽는다(window 이벤트 oma:db-changed, N2).
//   · 확인 창은 페이지를 멈추지 않는다 — 답을 받은 뒤 다시 본다: 되돌리기는 그사이 서버가 켜져 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면
//     그만두고(그 카드 결과 줄에 할 일), 지우기·처음으로는 다른 데이터 작업이 시작됐으면 그만둔다(refuseWhileBusy).
//   · 데이터 작업(백업·되돌리기·지우기·처음으로)은 한 번에 하나(busy). 누른 버튼은 바쁨 표시(busy.js setBusy — 포커스가 남는다). 다른
//     작업이 도는 동안 누른 버튼은 그 카드 결과 줄에 "다른 데이터 작업이 끝난 뒤 다시 누르세요"(refuseWhileBusy). 되돌리는 동안은 '초기화'
//     두 버튼과 데이터 표 편집도 막는다(restoring — 되돌린 데이터와 섞이지 않게).
//   · 렌더는 전부 textContent — 서버 문자열을 HTML로 해석하지 않는다.
// EN: Data tab — a "Backup" card (create a backup file now / restore from a backup; restore is blocked with a reason and a
//     "Pause the server" button while the server is on or starting, using the shared service_state.serverBusy rule), the
//     "Automatic backup" and "Export conversation" cards, a separate red "Reset" card (delete all chat history / reset server
//     settings, double-confirmed, auto-backed-up first when automatic backup is on — the server refuses if that backup fails,
//     and the result line names the backup file) and advanced cards for the data file and the
//     developer table editor. Results stay in each card's status line with raw reasons in a "Details" fold; a restore locks the
//     resets and table edits. main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api, networkError } from "../api.js";
import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
import { filenameFrom, saveBlob } from "../download.js";
import { reloadLossLines, reloadPage, reloadState } from "../reload.js";
import { cleanStop, serverBusy } from "../service_state.js";
import { on } from "../ws.js";
import * as autoBackup from "./sql/auto_backup.js";
import * as browser from "./sql/browser.js";
import * as chatExport from "./sql/chat_export.js";
import { failure, lineHtml, say } from "./sql/lines.js";
import { t, tMsg } from "../i18n.js";

// 원문 키 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다(쓰는 곳에서 t())
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요"; // loc-key
const GATE_CLICK = "먼저 [서버 잠시 멈추기]를 누르세요 — 서버가 멈추면 되돌릴 수 있습니다"; // loc-key
const EXPORT_FAILED = "백업 파일을 만들지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const IMPORT_FAILED = "되돌리지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const CLEAR_FAILED = "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요"; // loc-key
const RESET_FAILED = "서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요"; // loc-key
const OTHER_JOB = "다른 데이터 작업이 끝난 뒤 다시 누르세요"; // loc-key

let serverOn = false;        // 마지막 상태 프레임이 서버가 켜져 있거나 켜지는 중이라 한다(service_state.serverBusy) — 되돌리기 게이트
let refused = false;         // 서버가 code server_running으로 거절했다 — 깨끗이 멈춘 프레임(cleanStop)이나 [서버 잠시 멈추기]가 끝날 때까지 막는다
let busy = false;            // 데이터 작업(백업·되돌리기·지우기·처음으로)이 도는 중 — 한 번에 하나
let busyLine = "";           // 그 작업이 진행·결과를 쓰는 결과 줄 id — 같은 카드의 다른 버튼은 그 줄을 덮지 않는다(refuseWhileBusy)
let restoring = false;       // 되돌리는 중 — '초기화' 두 버튼과 데이터 표 편집을 막는다
let pausedHere = false;      // 이 화면의 [서버 잠시 멈추기]로 서버를 멈췄다 — 되돌린 뒤 홈에서 다시 켜라고 덧붙인다
let autoBackupOn = null;     // 자동 백업이 켜져 있나(auto_backup.js가 알린다 — 모르면 null) — '초기화' 카드의 지우기 전 백업 안내
let statusSeq = 0;           // GET /api/db/status 요청 번호 — 늦게 온 앞 응답이 새 결과를 덮지 않게
let statusSig = null;        // 마지막으로 그린 '데이터 파일' 상태 — 같으면 다시 쓰지 않는다(화면 낭독기·로그가 같은 줄을 되풀이하지 않게)

/** '초기화' 카드·확인 창의 지우기 전 백업 한 줄 — 자동 백업이 꺼져 있으면 먼저 백업하라고 한다. 아직 모르면 "". */
function backupNote() {
  if (autoBackupOn === null) return "";
  return autoBackupOn ? t("지우기 전에 자동으로 백업합니다.")
    : t("자동 백업이 꺼져 있어 지우기 전에 백업하지 않습니다 — 필요하면 먼저 위 [지금 백업 파일 만들기]를 누르세요.");
}

/** 창의 지우기 전 백업 줄 — 자동 백업이 꺼져 있으면 노란 줄(먼저 백업하라고), 아직 모르면 null(줄 없음). */
function backupItem() {
  const note = backupNote();
  return note ? { text: note, warn: autoBackupOn === false } : null;
}

/** 마지막 확인 창의 되돌리기 줄 — 자동 백업이 켜져 있으면 그 전 데이터가 백업으로 남아 되돌릴 수 있고, 아니면(꺼짐·모름) 되돌릴 수 없다. */
function undoLine() {
  return autoBackupOn ? t("자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다 — 필요하면 [백업에서 되돌리기]로 되돌릴 수 있습니다.")
    : t("되돌릴 수 없습니다 — 마지막 확인입니다.");
}

/** 데이터 작업은 한 번에 하나 — 눌린 버튼이 바쁘면(자기 작업이 도는 중 — 바쁨 표시가 이미 말한다) 조용히, 다른 데이터 작업이 도는 중이면
 *  그 버튼 카드의 결과 줄(line)에 까닭을 말하고 true — 단 그 작업이 같은 줄에 진행을 쓰는 중이면('백업' 카드의 만들기·되돌리기) 진행 줄이
 *  이미 말하므로 덮지 않는다(예전에는 "다른 데이터 작업이…"가 "백업 파일을 만드는 중…"을 덮었다 — 관리 패널 5d 후속, 계획 8). 둘 다 아니면
 *  false(누름을 받는다). */
function refuseWhileBusy(button, line) {
  if (isBusy(button)) return true;
  if (!busy) return false;
  if (line !== busyLine) say(line, t(OTHER_JOB), "log-warning", [], { log: false });
  return true;
}

/** [백업에서 되돌리기]를 지금 받을 수 없으면 까닭을 '백업' 카드 결과 줄에 말하고 true — 다른 데이터 작업이 도는 중(refuseWhileBusy)이거나 서버가
 *  켜져 있다(GATE_CLICK). 누를 때, 파일을 고른 뒤, 확인 창 뒤에 본다 — 그 사이에 바뀔 수 있다(예전에는 파일을 고르는 사이 서버가 켜지면 말없이
 *  끝났다 — 관리 패널 5d 후속, 계획 8). */
function refuseImport(importBtn) {
  if (refuseWhileBusy(importBtn, "sql-backup")) return true;
  if (!isBlocked(importBtn)) return false;
  say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
  return true;
}

/** fetch 한 번(백업 파일 받기·multipart 되돌리기 — api.js는 JSON 전용) — 관리 패널에 닿지 못하면 api.js와 같은 꼴의 Error(networkError —
 *  err.network)를 던진다: 결과 줄은 공용 한 줄(lines.js failure), 브라우저 원문은 '▸ 자세히'. */
async function send(path, init) {
  try {
    return await fetch(path, init);
  } catch (cause) {
    throw networkError(cause);
  }
}

/** 성공 뒤 페이지를 새로 읽는다 — 데이터 탭·지금 보던 표로 돌아와 결과를 그 카드(line)의 결과 줄에 다시 두고, 사이드바 알림은 main.js가
 *  띄운다. tech는 '▸ 자세히'에 둘 원문(빈 줄은 뺀다). */
function reloadWithNotice(notice, css = "log-success", line = "sql-reset", tech = []) {
  reloadPage({ tab: "sql", notice, noticeCss: css, sqlTable: browser.currentTableName(), sqlLine: line,
               sqlTech: tech.filter((x) => typeof x === "string" && x.trim()) });
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM(백업·자동 백업·대화 내보내기·초기화 + 고급 데이터 파일·개발자 도구)을 조립하고 배선한 뒤 상태를 읽는다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-sql").innerHTML = `
    <div class="card" id="sql-backup-card">
      <h3>${t("백업")}</h3>
      <div class="row">
        <button id="sql-export" class="accent">${t("지금 백업 파일 만들기")}</button>
        <button id="sql-import">${t("백업에서 되돌리기")}</button>
        <input type="file" id="sql-import-file" accept=".db" hidden>
      </div>
      <div class="row" id="sql-import-gate" hidden>
        <span id="sql-import-reason" class="muted">${t(GATE_TEXT)}</span>
        <button id="sql-stop-server">${t("서버 잠시 멈추기")}</button>
      </div>
      ${lineHtml("sql-backup")}
      <div class="card-note">${t("백업 파일에는 대화·기억·설정이 모두 들어 있습니다(외부 서비스 API 키와 접속 코드는 빼고). 되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다.")}</div>
    </div>

    ${autoBackup.cardHtml()}
    ${chatExport.cardHtml()}

    <div class="card danger-card" id="sql-reset-card">
      <h3>${t("초기화")}</h3>
      <div class="row"><span class="muted">${t("대화 기록을 지우면 대화에서 뽑아낸 기억도 함께 지워집니다(직접 적은 기억은 남습니다). 서버 설정을 처음으로 되돌려도 대화와 기억은 남습니다.")}</span></div>
      <div class="row">
        <button id="sql-clear-logs" class="danger">${t("대화 기록 모두 지우기")}</button>
        <button id="sql-reset-settings" class="danger">${t("서버 설정 처음으로")}</button>
      </div>
      <div class="row"><span id="sql-reset-backup" class="muted"></span></div>
      ${lineHtml("sql-reset")}
    </div>

    <div class="card" id="sql-file-card" data-level="advanced">
      <h3>${t("데이터 파일")}</h3>
      <div class="row"><div class="field grow"><label for="sql-db-path">${t("위치")}</label>
        <input type="text" id="sql-db-path" class="grow" readonly placeholder="${t("서버에서 경로를 불러오는 중...")}"></div></div>
      ${lineHtml("sql-db")}
    </div>
    ${browser.browserCardHtml()}`;

  const importBtn = document.getElementById("sql-import");
  document.getElementById("sql-export").addEventListener("click", onExport);
  // 되돌리기 버튼은 숨긴 file input을 여는 트리거 — 실제 처리는 change에서. 막혀 있으면 까닭을 결과 줄로 알린다(포커스는 그대로)
  importBtn.addEventListener("click", () => {
    if (refuseImport(importBtn)) return;
    document.getElementById("sql-import-file").click();
  });
  document.getElementById("sql-import-file").addEventListener("change", onImportFile);
  document.getElementById("sql-stop-server").addEventListener("click", onStopServer);
  document.getElementById("sql-clear-logs").addEventListener("click", onClearLogs);
  document.getElementById("sql-reset-settings").addEventListener("click", onResetSettings);
  autoBackup.init({ onSettings: (s) => { autoBackupOn = Boolean(s.enabled); renderBackupNote(); } });
  chatExport.init();                            // 대화 내보내기 — 형식·기간을 골라 파일로
  browser.init({ locked: () => restoring });    // 개발자 도구 카드 배선 + 첫 조회 — 되돌리는 동안은 고치지 않는다

  on("status", applyStatus);
  applyStatus(state && state.status);          // 첫 WS 프레임 전에도 맞도록 /api/state 스냅샷으로 먼저 세운다
  // 탭을 열 때 '데이터 파일' 상태를 다시 읽는다(자동 백업 카드는 auto_backup.js가 스스로 다시 읽는다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "sql") refreshStatus();
  });

  // 설정 처음으로·되돌리기·설정 칸 저장 뒤 새로 읽은 페이지 — 그 결과를 그 카드의 결과 줄에 다시 둔다(사이드바 알림은 main.js가 띄우고,
  // System 로그에는 다시 남기지 않는다 — 서버 재생분보다 앞 맨 위에 끼던 W1 문제). 결과 줄 자리(sqlLine)를 넘긴 새로 읽기만 — 이 탭에서
  // 누른 [변경 취소]의 안내(sqlLine 없음)는 사이드바 알림뿐이다(빨간 '초기화' 카드에 들어가거나 그 제목으로 포커스가 가지 않게)
  const back = reloadState();
  if (back && back.tab === "sql" && back.notice && back.sqlLine) {
    const line = String(back.sqlLine);
    say(line, String(back.notice), back.noticeCss || "log-success", Array.isArray(back.sqlTech) ? back.sqlTech : [], { log: false });
    setTimeout(() => focusCardOf(line), 0);       // main.js가 이 탭을 연 뒤에(부팅의 나머지가 끝난 다음) — 포커스가 body에 머물지 않게
  }
  refreshStatus();
}

/** 결과 줄이 든 카드의 제목에 포커스(tabindex="-1") — 새로 읽은 뒤(그 결과는 사이드바 알림이 읽는다) 키보드 사용자가 body에서 시작하지
 *  않게. 보이지 않는 카드(고급 카드인데 '고급 설정 보기'가 꺼짐)면 그대로 둔다. */
function focusCardOf(line) {
  const status = document.getElementById(`${line}-status`);
  const card = status ? status.closest(".card") : null;
  const title = card ? card.querySelector("h3") : null;
  if (!title || !title.checkVisibility()) return;
  title.setAttribute("tabindex", "-1");
  title.focus();
}

// ── 되돌리기 게이트 ───────────────────────────────────────────────────────────
/** ws "status"(또는 /api/state.status) — 서버가 켜져 있는지는 홈·캐릭터 탭과 같은 공용 판정(service_state.serverBusy). 서버가 거절한
 *  막힘(refused)은 깨끗이 멈춘 프레임(cleanStop)이 와야 풀린다. 서버가 다시 켜지면 '이 화면에서 멈춤' 표시를 거둔다. */
function applyStatus(payload) {
  if (!payload) return;
  serverOn = serverBusy(payload);
  if (cleanStop(payload)) refused = false;
  if (serverOn) pausedHere = false;
  refreshGate();
}

/** [백업에서 되돌리기]·까닭 줄·[서버 잠시 멈추기]를 지금 상태로 맞춘다. 막혔으면 버튼은 aria-disabled(setBlocked — 포커스가 남는다)와 까닭
 *  줄 설명(aria-describedby — 막혔을 때만), 풀리면 그 둘을 거둔다. 숨는 [서버 잠시 멈추기]에 포커스가 있었으면 [백업에서 되돌리기]로 옮긴다. */
function refreshGate() {
  const importBtn = document.getElementById("sql-import");
  const stopBtn = document.getElementById("sql-stop-server");
  const gate = document.getElementById("sql-import-gate");
  if (!importBtn || !stopBtn || !gate) return;
  const blocked = (serverOn || refused) && !restoring;
  const stopFocused = document.activeElement === stopBtn;
  setBlocked(importBtn, blocked);
  if (blocked) importBtn.setAttribute("aria-describedby", "sql-import-reason");
  else importBtn.removeAttribute("aria-describedby");
  gate.hidden = !blocked;
  if (stopFocused && gate.hidden) importBtn.focus();
}

/** [서버 잠시 멈추기] — 홈 [중지]와 같은 요청(서버가 다 멈출 때까지 기다린다). 멈추면 상태 프레임을 기다리지 않고 [백업에서 되돌리기]를 연다
 *  (포커스도 그리로). 바쁜 동안의 누름은 무시한다. */
async function onStopServer() {
  const stopBtn = document.getElementById("sql-stop-server");
  if (isBusy(stopBtn)) return;
  setBusy(stopBtn, true);
  say("sql-backup", t("서버를 멈추는 중…"));
  try {
    await api.post("/api/server/stop");
    pausedHere = true;
    serverOn = false;
    refused = false;
    setBusy(stopBtn, false);
    refreshGate();
    say("sql-backup", t("서버를 멈췄습니다 — 이제 [백업에서 되돌리기]를 누를 수 있습니다. 되돌린 뒤 홈에서 [시작]을 누르세요"), "log-success");
  } catch (err) {
    const [, tech] = failure(err, "");
    say("sql-backup", t("서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요"), "log-error", tech);
  } finally {
    setBusy(stopBtn, false);
  }
}

// ── '데이터 파일'(고급) ─────────────────────────────────────────────────────────
/** GET /api/db/status — 데이터 파일 위치와 열 수 있는지. 늦게 온 앞 응답은 버리고, 같은 상태는 다시 쓰지 않는다. 사유 원문은 '▸ 자세히'. */
async function refreshStatus() {
  const seq = ++statusSeq;
  let text;
  let css;
  let tech = [];
  try {
    const out = await api.get("/api/db/status");
    if (seq !== statusSeq) return;
    const path = document.getElementById("sql-db-path");
    if (path && path.value !== (out.path || "")) path.value = out.path || "";
    if (out.ok) {
      text = t("열 수 있습니다");
      css = "log-success";
    } else {
      text = t("데이터 파일을 열지 못했습니다 — 백업 파일이 있으면 위 [백업에서 되돌리기]로 되돌리세요");
      css = "log-error";
      tech = [out.error ? tMsg(out, "error") : ""];
    }
  } catch (err) {
    if (seq !== statusSeq) return;
    [, tech] = failure(err, "");
    text = t("데이터 파일 상태를 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다");
    css = "log-error";
  }
  const sig = JSON.stringify([text, css, tech]);
  if (sig === statusSig) return;
  statusSig = sig;
  say("sql-db", text, css, tech, { log: css !== "log-success" });
}

// ── 백업 파일 만들기 ──────────────────────────────────────────────────────────
// 파일 이름(Content-Disposition)·blob 저장은 download.js 공용(대화 내보내기·진단 묶음과 같다). 이 엔드포인트는 실패를
// 200 + JSON {ok:false, error, tech}로도 주므로 Content-Type으로 한 번 더 가른다.
/** [지금 백업 파일 만들기] — GET /api/db/export를 blob으로 받아 a[download]로 저장한다. JSON 응답이면 서버의 쉬운 사유를 결과 줄에. */
async function onExport() {
  const button = document.getElementById("sql-export");
  if (refuseWhileBusy(button, "sql-backup")) return;
  busy = true;
  busyLine = "sql-backup";
  setBusy(button, true);
  say("sql-backup", t("백업 파일을 만드는 중…"));
  try {
    const r = await send("/api/db/export");
    const type = r.headers.get("Content-Type") || "";
    if (!r.ok || type.includes("application/json")) {
      const out = await r.json().catch(() => null);
      say("sql-backup", out && out.error ? tMsg(out, "error") : t(EXPORT_FAILED), "log-error",
          [out ? tMsg(out, "tech") : "", r.ok ? "" : `HTTP ${r.status}`]);
      return;
    }
    const blob = await r.blob();
    const filename = filenameFrom(r.headers.get("Content-Disposition")) || "lucia-backup.db";
    saveBlob(blob, filename);
    say("sql-backup", t("백업 파일을 내려받았습니다: {0}", filename), "log-success");
  } catch (err) {
    const [plain, tech] = failure(err, t(EXPORT_FAILED));
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    setBusy(button, false);
  }
}

// ── 백업에서 되돌리기 ─────────────────────────────────────────────────────────
/** 되돌리는 동안 '초기화' 두 버튼을 잠근다(되돌린 데이터와 섞이지 않게). 포커스는 바쁨 표시가 붙은 [백업에서 되돌리기]에 있다. */
function lockResets(on) {
  for (const id of ["sql-clear-logs", "sql-reset-settings"]) {
    const btn = document.getElementById(id);
    if (btn) btn.disabled = on;
  }
}

/** 숨긴 file input의 change — 확인 창 뒤 multipart POST /api/db/import로 데이터를 바꾼다. 성공하면 페이지를 새로 읽는다(D6·N2). 서버가
 *  code server_running으로 거절하면 게이트를 닫고(refused) 까닭을 알린다. */
async function onImportFile(ev) {
  const file = ev.target.files && ev.target.files[0];
  ev.target.value = "";                           // 같은 파일 재선택도 change가 나게
  if (!file) return;
  const importBtn = document.getElementById("sql-import");
  if (refuseImport(importBtn)) return;            // 파일을 고르는 사이 서버가 켜졌거나 다른 데이터 작업이 시작됐다
  if (!(await confirmDialog(restoreBackupDialog(file.name)))) return;
  // 창이 열린 동안 서버가 켜져(상태 프레임) 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면 되돌리지 않는다 — 할 일을 그 카드 결과 줄에
  if (refuseImport(importBtn)) return;
  busy = true;
  busyLine = "sql-backup";
  restoring = true;
  setBusy(importBtn, true);
  lockResets(true);
  say("sql-backup", t("되돌리는 중…"));
  try {
    const fd = new FormData();
    fd.append("file", file);
    // api.post는 JSON 전용이라 multipart는 fetch를 직접 쓴다(send — 관리 패널에 닿지 못하면 api.js와 같은 꼴로 던진다)
    const r = await send("/api/db/import", { method: "POST", body: fd });
    if (!r.ok) {
      say("sql-backup", t(IMPORT_FAILED), "log-error", [`HTTP ${r.status}`]);
      return;
    }
    const out = await r.json();
    if (out && out.ok) {
      // 되돌린 데이터 기준으로 폼·데이터 표·기억 탭을 전부 다시 읽는다 — 옛 행 번호로 편집하지 않게(보고서 D6·N2)
      const message = t("백업에서 되돌렸습니다.")
                      + (out.backup ? " " + t("되돌리기 전 데이터는 data/{0}에 따로 저장했습니다.", out.backup) : "")
                      + (out.warning ? " " + tMsg(out, "warning") : "")
                      // 접속 코드는 백업에 없다 — 되돌린 설정이 다른 기기 접속을 켜 둔 것이면 코드 없이 열려 있을 수 있다(점검 S-3)
                      + " " + t("접속 코드는 백업에 없습니다 — 기기 연결 탭에서 켜져 있는지 확인하세요.")
                      + (pausedHere ? " " + t("홈에서 [시작]을 누르면 서버가 다시 켜집니다.") : "");
      reloadWithNotice(message, out.warning ? "log-warning" : "log-success", "sql-backup", [tMsg(out, "tech")]);
      return;
    }
    if (out && out.code === "server_running") {
      refused = true;          // 램프가 아직 못 본 프로세스 — 깨끗이 멈춘 프레임이나 [서버 잠시 멈추기]가 끝날 때까지 둔다
      say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
      return;
    }
    say("sql-backup", out && out.error ? tMsg(out, "error") : t(IMPORT_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
  } catch (err) {
    const [plain, tech] = failure(err, t(IMPORT_FAILED));
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    restoring = false;
    lockResets(false);
    setBusy(importBtn, false);
    refreshGate();                                  // 바쁨을 풀면 aria-disabled도 빠진다 — 막혀 있으면 다시 단다
  }
}

/** [백업에서 되돌리기] 창 — 바뀌는 것(지금 데이터 전부), 고른 파일(사용자 데이터), 되돌리는 길(바꾸기 전 따로 저장 — 그 파일로 다시 되돌릴 수
 *  있다), 새로 읽기라 사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는 것만). 입력을 남기는 길("먼저
 *  저장하세요")은 붙이지 않는다 — 되돌리기가 데이터 파일을 통째로 바꿔 먼저 저장한 기억 메모·기억·프로필도 백업의 것으로 바뀐다(keepHint: false). */
function restoreBackupDialog(fileName) {
  return {
    title: t("백업에서 되돌릴까요?"),
    items: [t("지금 데이터(대화·기억·설정)를 고른 백업 파일의 내용으로 바꿉니다."),
            { label: t("고른 파일:"), text: fileName, user: true },
            t("바꾸기 전에 지금 데이터를 서버 폴더의 data 안에 따로 저장하므로, 그 파일로 다시 되돌릴 수 있습니다."),
            // 접속 코드는 백업 파일에 없다(데이터 파일 밖에 따로 둔다) — 백업의 '다른 기기에서 접속 허용'은 돌아오는데 코드는 이 컴퓨터의 것
            // 그대로라, 다른 컴퓨터에서 만든 백업이면 코드 없이 열린 채가 될 수 있다(2026-11-17 점검 S-3). 되돌린 뒤 볼 곳을 미리 말한다
            t("접속 코드와 외부 서비스 API 키는 백업 파일에 들어 있지 않습니다 — 되돌린 뒤 기기 연결 탭에서 접속 코드가 켜져 있는지 확인하세요."),
            ...reloadLossLines({ keepHint: false })],
    confirm: t("되돌리기"),
    danger: true,
  };
}

// ── 초기화 ───────────────────────────────────────────────────────────────────
/** '초기화' 카드의 지우기 전 백업 줄 — 자동 백업 켜짐 여부가 정해질 때마다(auto_backup.js). 꺼져 있으면 노란 글로 먼저 백업하라고 한다. */
function renderBackupNote() {
  const el = document.getElementById("sql-reset-backup");
  if (!el) return;
  const text = backupNote();
  if (el.textContent !== text) el.textContent = text;
  el.className = autoBackupOn === false ? "log-warning" : "muted";
}

/** [대화 기록 모두 지우기] — 확인 창 두 번 뒤 POST /api/db/clear-logs. 데이터 표·기억 탭을 다시 읽고(oma:db-changed) 자동 백업 카드도
 *  다시 읽는다(지우기 전 백업이 하나 늘었다). */
async function onClearLogs() {
  const button = document.getElementById("sql-clear-logs");
  if (refuseWhileBusy(button, "sql-reset")) return;
  // 되돌릴 수 없는 삭제 — 두 번 묻는다(첫 창은 지워지는 것·남는 것·지우기 전 백업, 둘째 창은 되돌릴 수 있는지)
  if (!(await confirmDialog(clearLogsDialog()))) return;
  // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
  if (!(await confirmDialog(clearLogsFinalDialog()))) return;
  // 창이 열린 동안 다른 데이터 작업이 시작됐으면 지우지 않는다 — 그 카드 결과 줄에 까닭(refuseWhileBusy)
  if (refuseWhileBusy(button, "sql-reset")) return;
  busy = true;
  busyLine = "sql-reset";
  setBusy(button, true);
  say("sql-reset", t("대화 기록을 지우는 중…"));
  try {
    const out = await api.post("/api/db/clear-logs");
    if (out && out.ok) {
      // 자동 백업이 켜져 있으면 지우기 전 백업 파일 이름까지(서버는 그 백업을 만들지 못하면 지우지 않는다 — 마지막 창의 약속)
      say("sql-reset", out.backup ? t("대화 기록을 모두 지웠습니다 — 지우기 전 백업: {0}", out.backup) : t("대화 기록을 모두 지웠습니다"),
          "log-success");
      // 지운 행이 표·기억 탭에 남아 있으면 그 번호로 편집·삭제하게 된다(보고서 N2) — 둘 다 다시 읽는다
      await browser.refreshTables();
      window.dispatchEvent(new CustomEvent("oma:db-changed"));
      autoBackup.refresh();
    } else {
      say("sql-reset", out && out.error ? tMsg(out, "error") : t(CLEAR_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
    }
  } catch (err) {
    const [plain, tech] = failure(err, t(CLEAR_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    setBusy(button, false);
  }
}

/** [대화 기록 모두 지우기] 첫 창 — 지워지는 것·남는 것(서버 동작 그대로 — Core/db/sql.delete_all_logs), 지우기 전 백업 줄. */
function clearLogsDialog() {
  return {
    title: t("대화 기록을 모두 지울까요?"),
    items: [t("지워지는 것: 모든 대화 기록과 대화 목록, 대화에서 뽑아낸 기억"),
            t("남는 것: 직접 적은 기억과 '직접 남기는 기억' 글, 서버 설정"),
            backupItem()],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [대화 기록 모두 지우기] 마지막 창 — 되돌릴 수 있는지(자동 백업). 제목이 무엇을 지우는지 말한다(화면 낭독기는 제목과 이 줄만 읽는다).
 *  두 번 묻는 창의 둘째 창이라 줄 맨 앞에 선다(followUp — 첫 창이 떠 있는 동안 줄을 선 다른 창이 둘 사이에 끼지 않게). */
function clearLogsFinalDialog() {
  return { title: t("대화 기록을 정말 모두 지울까요?"), items: [undoLine()], confirm: t("모두 지우기"), danger: true, followUp: true };
}

/** [서버 설정 처음으로] 첫 창 — 처음으로 돌아가는 것(서버 설정 표 전부 — Core/db/sql.reset_settings: 다른 기기에서 접속 허용도 꺼진다 —
 *  메인·음성 파일 서버 주소가 이 컴퓨터만으로 돌아간다)·남는 것(설정 표 밖 — 대화 기록·기억·저장해 둔 캐릭터, 따로 저장하는 외부 서비스 API
 *  키·접속 코드), 지우기 전 백업 줄, 새로 읽기라 사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는
 *  것만). */
function resetSettingsDialog() {
  return {
    title: t("서버 설정을 처음으로 되돌릴까요?"),
    items: [t("처음으로 돌아가는 것: 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉을 포함한 서버 설정 전부"),
            t("다른 기기에서 접속 허용도 꺼져 다른 기기에서는 접속할 수 없게 됩니다 — 다시 쓰려면 '기기 연결' 탭에서 허용하세요."),
            t("남는 것: 대화 기록·기억·저장해 둔 캐릭터·외부 서비스 API 키·접속 코드"),
            backupItem(), ...reloadLossLines()],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [서버 설정 처음으로] 마지막 창 — 되돌릴 수 있는지(자동 백업). 제목이 무엇을 되돌리는지 말한다. 두 번 묻는 창의 둘째 창(followUp). */
function resetSettingsFinalDialog() {
  return { title: t("서버 설정을 정말 처음으로 되돌릴까요?"), items: [undoLine()], confirm: t("처음으로 되돌리기"), danger: true,
           followUp: true };
}

/** [서버 설정 처음으로] — 확인 창 두 번 뒤 POST /api/db/reset-settings(대화·기억은 남는다). 성공하면 페이지를 새로 읽는다(D6). */
async function onResetSettings() {
  const button = document.getElementById("sql-reset-settings");
  if (refuseWhileBusy(button, "sql-reset")) return;
  if (!(await confirmDialog(resetSettingsDialog()))) return;
  // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
  if (!(await confirmDialog(resetSettingsFinalDialog()))) return;
  // 창이 열린 동안 다른 데이터 작업이 시작됐으면 처음으로 되돌리지 않는다 — 그 카드 결과 줄에 까닭(refuseWhileBusy)
  if (refuseWhileBusy(button, "sql-reset")) return;
  busy = true;
  busyLine = "sql-reset";
  setBusy(button, true);
  say("sql-reset", t("서버 설정을 처음으로 되돌리는 중…"));
  try {
    const out = await api.post("/api/db/reset-settings");
    if (out && out.ok) {
      // 자동 백업이 켜져 있으면 되돌리기 전 백업 파일 이름까지(서버는 그 백업을 만들지 못하면 되돌리지 않는다 — 마지막 창의 약속)
      const message = t("서버 설정을 처음으로 되돌렸습니다.") + (out.restarted ? " " + t("서버를 다시 시작합니다.") : "")
                      + (out.backup ? " " + t("처음으로 되돌리기 전 백업: {0}", out.backup) : "");
      // 폼을 기본값으로 다시 채운다 — 옛 폼 그대로 적용하면 처음으로 되돌리기 전 설정이 되살아난다(보고서 D6)
      reloadWithNotice(message);
      return;
    }
    say("sql-reset", out && out.error ? tMsg(out, "error") : t(RESET_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
  } catch (err) {
    const [plain, tech] = failure(err, t(RESET_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    setBusy(button, false);
  }
}
