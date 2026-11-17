// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭(스펙 2026-10-13 control-panel-ui §4-6 — 항목별 사실 기억은 스펙 2026-09-03 §10, 대화 세션은 2026-10-08 §7). 위에서부터:
//   · '기억' 카드 — 기억 사용(예/아니오 — [설정 적용]으로 MEMORY_ENABLE 저장), "기억 N개 (최대 80개)", 한 줄 설명, [새로고침](그 실패·
//     편집 중 경고는 이 카드의 결과 줄 — 멀리 아래 '기억 목록' 줄이 아니다)
//   · '직접 남기는 기억' 카드(사용자 메모, 스펙 2026-09-03 user-note §6) — 글 상자·글자 수·[저장], "캐릭터의 말투·행동은 캐릭터 탭에서 정합니다"
//   · '기억 목록' — 내용·분류·날짜·[수정]·[삭제](고급이면 번호·상태(노출·숨김·직접 적음)·출처 열도 — 칸에 data-level="advanced")
//   · '대화 목록'(예전 '대화 세션') — 제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제], [새 대화 시작](묻지 않는다 — 지난 대화는 목록에
//     남아 지워지는 것이 없다, 공통 설계 §6-2)·[목록 새로고침]. 안내 글의 캐릭터 앱 창 이름은 client_screens.js(덩어리 2에서 바뀌는 이름)
//   · 고급 '처리 기록' 카드 — 현재 대화의 경계·추출 완료 위치 한 줄과 처리 기록 창(#mem-log)
//   · '초기화' 카드(맨 아래, 빨강 — [새로고침] 같은 버튼과 떨어진 카드, 공통 설계 §6-2) — [뽑아낸 기억 모두 지우기](확인 1번)·[직접 적은 기억
//     모두 지우기](확인 2번). 각각 그 범위만 지우고 '직접 남기는 기억'은 건드리지 않는다. 전체 삭제 경로는 없다. 확인·이름 바꾸기는 패널 안
//     창(dialog.js — 창 글은 이 파일의 …Dialog 함수). 창이 열린 동안에도 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기)가 목록을 바꿀 수
//     있어, 답을 받은 뒤 그 대화·기억이 아직 목록에 있는지 다시 보고 없으면 그 카드 결과 줄에 "묻는 사이 … 목록에서 없어져 …하지 않았습니다 —
//     목록을 확인하세요"로 알리고 그만둔다. 대화 [삭제] 창의 되돌릴 수 있는지 줄은 묻기 전에 읽은 자동 백업 설정(GET /api/backup/settings)대로 —
//     켜져 있으면 서버가 지우기 직전에 백업을 만들어 데이터 탭에서 되돌릴 수 있고, 꺼져 있거나 읽지 못하면 되돌릴 수 없다고 말한다
//   · 결과는 그 카드 안 결과 줄(role="status")에 쉬운 한 줄로, 서버 사유·원문('DB 파일을 열 수 없습니다'·예외 글 등)은 '▸ 자세히'에. 같은
//     줄을 System 로그·'처리 기록'(둘 다 고급)에도 남긴다. 사이드바 알림은 쓰지 않는다(같은 결과를 두 곳에서 두 번 읽지 않게). 대화 [삭제]를
//     서버가 지우기 전 자동 백업을 만들지 못해 하지 않았으면(code "backup_failed") 서버의 쉬운 사유(할 일 — 저장 공간)가 그 한 줄이다.
//     [직접 적은 기억 모두 지우기]의 둘째 창은 줄 맨 앞에 선다(dialog.js followUp)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다(XSS 차단, sql/browser.js 관례). 기억 내용·대화 제목은 사용자
//     데이터(data-user-text — 기본 화면 글 검사에서 뺀다)
//   · 누른 버튼의 요청은 busy 플래그로 한 번에 하나, 누른 버튼은 바쁨 표시(js/busy.js — disabled가 아니라 포커스가 남는다). 배경 다시
//     읽기(탭 열기·데이터 탭의 초기화)는 busy를 잡지 않는다 — 그 사이 누른 [저장]·[삭제]가 아무 표시 없이 버려지지 않게. 표를 다시 그려도
//     포커스는 그 자리 행의 버튼으로(js/row_focus.js) — 창이 열린 동안 다시 그렸으면 바쁨 표시도 지금 그 행의 버튼으로 옮긴다(moveBusy).
//     목록 내용이 같으면 다시 그리지 않는다(서명). 조회는 요청 번호로 늦게 온 응답을 버린다
//   · 고치는 중(editingId)에는 새로고침·다른 행 수정·삭제·대화 동작·초기화를 막는다 — 입력 중인 내용이 다시 그리기로 날아가지 않게
//   · 메모는 저장 안 한 변경(noteLoaded와 다름)이 있으면 서버 값으로 덮어쓰지 않는다
//   · 저장하지 않은 입력(js/unsaved.js — 사이드바 탭 점·다른 탭으로 갈 때 묻는 창, 스펙 2026-10-13 control-panel-ui §5-2): 메모 글 상자가
//     마지막으로 읽거나 저장한(보낸) 글과 다르면 — 저장하는 동안 더 쓴 글도, 고치는 줄의 내용·분류가 그 줄을 열 때의 칸 값과 다르면(열어만 두고
//     그대로면 아니다 — 여러 줄 기억·모르는 분류도). 탭을 옮겨도 둘 다 그대로 남는다(위 두 규칙)
//   · 편집은 메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 매 턴 DB를 읽는다)
//   · 데이터 탭이 대화 기록을 모두 지우면(window 이벤트 oma:db-changed) 목록을 다시 읽는다 — 옛 행이 남지 않게(보고서 N2). 탭을 열 때도 다시 읽는다
// EN: Memory tab — "Memory" card (use memory, count, one-line explanation), "Notes to remember" card (user note + Save), the memory
//     list (content, category, date, edit/delete — id, status and source columns only in the advanced view), the conversation list
//     (title, last chat, continue/rename/delete, start a new one without asking), an advanced "Processing log" card and a red
//     "Reset" card at the bottom. Results go to a status line inside each card with server reasons in a "Details" fold; focus is kept
//     across table redraws. main.js calls init/applyConfig/collectConfig.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { setBusy } from "../busy.js";
import { confirmDialog, promptDialog } from "../dialog.js";
import { CLIENT_SCREENS } from "../client_screens.js";
import { fillMore, moreHtml } from "../details.js";
import { settingAttrs } from "../levels.js";
import { rememberFocus, restoreFocus } from "../row_focus.js";
import * as unsaved from "../unsaved.js";
import { appendLog } from "./logs.js";
import { radioHtml, getRadio, setRadio, truthy } from "./ttsfilter/util.js";
import { t, tErr, tMsg } from "../i18n.js";

// 서버 memory.FACT_CATEGORIES·FACT_CATEGORY_LABELS와 같은 순서·라벨. 라벨·안내 상수는 원문 키 — 그릴 때 t()
const CATEGORIES = [
  ["profile", "인적사항"], ["preference", "취향"], ["relationship", "관계"], // loc-key
  ["plan", "약속·일정"], ["event", "사건"], ["other", "기타"], // loc-key
];
const LABEL = Object.fromEntries(CATEGORIES);
const EDITING_WARN = "고치고 있는 기억이 있습니다 — 먼저 [저장]이나 [취소]를 누르세요"; // loc-key
// 고급 '상태' 열 — 직접 적거나 고친 기억 / 대화에 함께 넣는 기억 / 그 기억을 뽑은 대화가 아직 최근 대화 안에 있어 따로 넣지 않는 기억
const STATUS_WORDS = {
  user: "직접 적음", // loc-key
  visible: "노출", // loc-key
  hidden: "숨김", // loc-key
};
const STATUS_TIPS = {
  user: "직접 적은 기억입니다 — 기억 목록에서 내가 고친 기억", // loc-key
  visible: "대화에 함께 넣는 기억입니다", // loc-key
  hidden: "이 기억을 뽑은 대화가 아직 최근 대화 안에 있어 따로 넣지 않습니다", // loc-key
};
const TITLE_MAX = 40;    // 대화 이름 상한 — 서버 session_service.TITLE_MAX_CHARS와 같다

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 고치는 중인 기억 id (없으면 null)
let busy = false;        // 요청 진행 중 — 재진입(더블클릭·Enter 반복) 차단
let busyButton = null;   // withBusy가 바쁨을 단 버튼 — 창이 열린 동안 표를 다시 그렸으면 moveBusy가 지금 행의 버튼으로 옮긴다
let noteMax = 2000;      // 사용자 메모 최대 글자 수 — GET /api/memory/note의 max_chars로 갱신
let noteLoaded = "";     // 마지막으로 서버에서 읽어 textarea에 넣은 값 — 타이핑 중(저장 안 함) 판정 기준
let sessions = [];        // GET /api/sessions 응답의 sessions(updated_at 내림차순)
let currentSessionId = 0; // 지금 대화 id
let factsSeq = 0;        // 요청 번호(기억 목록·메모·대화 목록) — 늦게 온 앞 응답이 새 결과를 덮지 않게
let noteSeq = 0;
let sessionsSeq = 0;
let factsSig = null;     // 마지막으로 그린 표의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
let sessionsSig = null;
const loadFailed = new Set();   // 불러오기 실패를 보이고 있는 결과 줄(card·list·note·session) — 다음에 잘 읽히면 그 줄을 지운다

/** '처리 기록' 창(#mem-log — 고급 카드)에 시각과 함께 한 줄 추가한다(textContent). */
function tabLog(message, css) {
  const pane = document.getElementById("mem-log");
  if (!pane) return;
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}

/** 기록·진단 탭 System 로그창과 이 탭 '처리 기록'(둘 다 고급 화면)에 한 줄 남긴다. */
function record(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  tabLog(message, css);
}

/** 카드 안 결과 줄 — where는 card('기억' 카드)·note·list·session·clear(#mem-<where>-status, '▸ 자세히' #mem-<where>-more). css는
 *  muted(지움)·log-success·log-warning·log-error, tech(서버 사유·원문 줄)는 '▸ 자세히'에. 비우는 것이 아니면 기록(record)에도 남긴다.
 *  새 글은 그 줄의 '불러오기 실패' 표시를 거둔다 — 다음 불러오기 성공(loadOk)이 방금 쓴 동작 결과를 지우지 않게. */
function say(where, text, css = "muted", tech = []) {
  loadFailed.delete(where);
  const line = document.getElementById(`mem-${where}-status`);
  if (line) {
    line.className = css;
    line.textContent = text;
  }
  fillMore(`mem-${where}-more`, tech);
  if (text && css !== "muted") {
    const extra = tech.filter((x) => typeof x === "string" && x.trim());
    record(extra.length ? `${text} (${extra.join(" / ")})` : text, css);
  }
}

/** 불러오기 실패 — 결과 줄에 쉬운 한 줄과 '▸ 자세히'. 다음에 잘 읽히면(loadOk) 이 줄만 지운다(동작 결과 줄은 그대로). 표시는 say 뒤에
 *  단다 — say가 그 줄의 표시를 거두기 때문이다. */
function loadFailedSay(where, text, tech) {
  say(where, text, "log-error", tech);
  loadFailed.add(where);
}

/** 불러오기 성공 — 그 결과 줄이 불러오기 실패를 보이고 있었으면 지운다. */
function loadOk(where) {
  if (loadFailed.delete(where)) say(where, "");
}

/** 실패한 응답(ok:false — error·error_i18n)이나 요청 오류 → '▸ 자세히'에 둘 서버 사유·원문 줄 목록. */
function why(outOrErr) {
  if (!outOrErr) return [];
  if (outOrErr instanceof Error) return [(outOrErr.detail || Array.isArray(outOrErr.detailI18n)) ? tErr(outOrErr) : outOrErr.message];
  return outOrErr.error ? [tMsg(outOrErr, "error")] : [];
}

// 고정 목록(CATEGORIES)만으로 option을 만든다 — 서버 문자열은 들어오지 않는다.
// selected가 목록 밖이면 "other"를 고른다(서버가 모르는 분류를 돌려줘도 빈 select가 되지 않게).
/** 분류 select의 option HTML(고정 목록). selected가 목록 밖이면 other. */
function categoryOptions(selected) {
  const pick = LABEL[selected] ? selected : "other";
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === pick ? " selected" : ""}>${t(l)}</option>`).join("");
}

/** 요청 1건을 busy 플래그로 한 번에 하나만 — 진행 중이면 무시, 누른 버튼은 끝날 때까지 바쁨 표시(포커스 유지 — js/busy.js). button이 없어도 된다.
 *  바쁨을 단 버튼은 busyButton에 두고 끝날 때 그 버튼을 푼다 — 창이 열린 동안 표를 다시 그렸으면 moveBusy가 지금 행의 버튼으로 옮겨 둔다. */
async function withBusy(button, fn) {
  if (busy) return;
  busy = true;
  busyButton = button;
  setBusy(button, true);
  try {
    await fn();
  } finally {
    busy = false;
    setBusy(busyButton, false);
    busyButton = null;
  }
}

/** 표(gridId)에서 행 키가 row인 행의 동작(act) 버튼 — 없으면 null. 행 키는 선택자에 넣지 않고 비교만 한다(js/row_focus.js와 같은 규칙). */
function rowButton(gridId, row, act) {
  const grid = document.getElementById(gridId);
  const tr = grid ? Array.from(grid.querySelectorAll("tr[data-row]")).find((x) => x.dataset.row === String(row)) : null;
  return tr ? tr.querySelector(`button[data-act="${act}"]`) : null;
}

/** 창이 열린 동안 배경 다시 읽기(busy를 잡지 않는다)가 표를 다시 그렸으면 바쁨을 단 버튼(창을 연 버튼)은 문서에서 떨어져 있다 — 바쁨을 지금
 *  그 행의 같은 동작 버튼으로 옮긴다. 요청하는 동안 보이는 버튼이 바쁨으로 보이고 화면 낭독기에 지금 쓸 수 없는 버튼으로 읽힌다(창은 포커스도
 *  같은 행·같은 동작으로 돌려준다 — dialog.js). 버튼이 그대로 문서에 있거나 그 행이 없으면 아무것도 안 한다. */
function moveBusy(gridId, row, act) {
  if (!busyButton || busyButton.isConnected) return;
  const live = rowButton(gridId, row, act);
  if (!live) return;
  setBusy(busyButton, false);
  busyButton = live;
  setBusy(live, true);
}

/** 고치는 기억이 있으면 그 카드의 결과 줄에 알리고 참 — 다른 동작을 막는다(입력 중인 글이 다시 그리기로 날아가지 않게). */
function blockedByEditing(where) {
  if (editingId === null) return false;
  say(where, t(EDITING_WARN), "log-warning");
  return true;
}

/** 'YYYY-MM-DD HH:MM:SS' → 'YYYY-MM-DD HH:MM'(초를 뗀다). 모양이 다르면 그대로. */
function shortTime(s) {
  const v = String(s || "");
  return /^\d{4}-\d{2}-\d{2} \d{2}:\d{2}/.test(v) ? v.slice(0, 16) : v;
}

/** 기억 '날짜' 칸 — 날짜만(시각은 풍선 도움말). 모양이 다르면 그대로. */
function dateOf(s) {
  const v = String(s || "");
  return /^\d{4}-\d{2}-\d{2}/.test(v) ? v.slice(0, 10) : v;
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM을 조립하고 버튼·메모 입력을 배선한 뒤 첫 조회를 시작한다. main.js가 부팅 때 한 번 부른다. */
export function init(_state) {
  document.getElementById("tab-memory").innerHTML = `
    <div class="card" id="mem-card">
      <div class="row card-head"><h3>${t("기억")}</h3><span class="spacer"></span><button id="mem-refresh">${t("새로고침")}</button></div>
      <div class="row">
        <fieldset ${settingAttrs("MEMORY_ENABLE")}><legend>${t("기억 사용")}</legend>
          ${radioHtml("mem-enable", t("예"), "yes", true)}
          ${radioHtml("mem-enable", t("아니오"), "no", false)}
        </fieldset>
        <span id="mem-stats" class="muted"></span>
      </div>
      <div class="row"><span id="mem-card-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-card-more")}
      <div class="card-note">${t("캐릭터가 대화에서 알게 된 나에 관한 것(이름·취향·약속 같은 것)을 뽑아 두었다가 다음 대화에 씁니다. 켜고 끄기는 [설정 적용]으로 저장합니다.")}</div>
      <div class="card-note">${t("지난 대화를 이어서 하거나 이름을 바꾸고 지우는 '대화 목록'도 이 탭 아래쪽에 있습니다.")}
        <button type="button" class="link-btn" id="mem-jump-sessions">${t("대화 목록으로 내려가기")}</button></div>
    </div>

    <div class="card" id="mem-note-card">
      <h3 id="mem-note-title">${t("직접 남기는 기억")}</h3>
      <div class="row">
        <textarea id="mem-note" class="grow" rows="6" maxlength="2000" aria-labelledby="mem-note-title" aria-describedby="mem-note-count"
                  placeholder="${t("예: 고양이 이름은 복실이다. 다음 달 3일에 이사한다.")}"></textarea>
      </div>
      <div class="row">
        <span id="mem-note-count" class="muted">0 / 2000</span>
        <span id="mem-note-status" class="muted" role="status"></span>
        <span class="spacer"></span>
        <button id="mem-note-save" class="accent">${t("저장")}</button>
      </div>
      ${moreHtml("mem-note-more")}
      <div class="card-note">${t("나에 관해 꼭 기억했으면 하는 것을 적습니다. 기억을 쓰는 동안 늘 대화에 들어갑니다. 캐릭터의 말투·행동은 캐릭터 탭에서 정합니다.")}</div>
    </div>

    <div class="card" id="mem-list-card">
      <h3 id="mem-list-title">${t("기억 목록")}</h3>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
      <div class="row"><span id="mem-list-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-list-more")}
    </div>

    <div class="card" id="mem-sessions-card">
      <div class="row card-head"><h3 id="mem-sessions-title">${t("대화 목록")}</h3>
        <span id="mem-session-stats" class="muted"></span>
        <span class="spacer"></span>
        <button id="mem-new-conversation">${t("새 대화 시작")}</button>
        <button id="mem-session-refresh">${t("목록 새로고침")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 {0} 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다.", t(CLIENT_SCREENS.chatHistory))}
      </span></div>
      <div class="row"><div id="mem-session-grid" class="sqlb-grid grow"></div></div>
      <div class="row"><span id="mem-session-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-session-more")}
    </div>

    <div class="card" id="mem-log-card" data-level="advanced">
      <h3>${t("처리 기록")}</h3>
      <div class="row"><span id="mem-range" class="muted"></span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:96px"></div></div>
    </div>

    <div class="card danger-card" id="mem-reset-card">
      <h3>${t("초기화")}</h3>
      <div class="row"><span class="muted">${t("뽑아낸 기억은 캐릭터가 대화에서 저절로 뽑아 둔 기억이고, 직접 적은 기억은 위 기억 목록에서 내가 [수정]으로 고친 기억입니다. 지운 기억은 되돌릴 수 없습니다.")}</span></div>
      <div class="row"><span class="muted">${t("맨 위 '직접 남기는 기억'의 글은 어느 버튼도 지우지 않습니다 — 지우려면 그 글 상자를 비우고 [저장]을 누르세요.")}</span></div>
      <div class="row">
        <button id="mem-clear-extracted" class="danger">${t("뽑아낸 기억 모두 지우기")}</button>
        <button id="mem-clear-user" class="danger">${t("직접 적은 기억 모두 지우기")}</button>
      </div>
      <div class="row"><span id="mem-clear-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-clear-more")}
    </div>`;

  document.getElementById("mem-new-conversation").addEventListener("click", onNewConversation);
  document.getElementById("mem-refresh").addEventListener("click", onRefresh);
  document.getElementById("mem-session-refresh").addEventListener("click", onSessionRefresh);
  document.getElementById("mem-clear-extracted").addEventListener("click", onClearExtracted);
  document.getElementById("mem-clear-user").addEventListener("click", onClearUser);
  document.getElementById("mem-note").addEventListener("input", updateNoteCount);
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
  // '대화 목록'은 탭 이름('기억')으로는 찾을 수 없다(점검 PU-09) — 이 탭 맨 위 카드의 [대화 목록으로 내려가기]와 데이터 탭 '대화 내보내기'
  // 카드의 [대화 목록으로 가기](tabs/sql/chat_export.js — 탭끼리는 import하지 않아 window 이벤트 oma:memory-show-sessions)가 그 카드로 옮긴다
  document.getElementById("mem-jump-sessions").addEventListener("click", showSessions);
  window.addEventListener("oma:memory-show-sessions", showSessions);
  unsaved.register("memory", unsavedInputs);     // 저장하지 않은 입력 — 탭 점·떠날 때 묻기(js/unsaved.js)
  // 데이터 탭이 대화 기록을 모두 지우면 뽑아 둔 기억도 지워진다 — 옛 목록을 보이지 않게 다시 읽는다(보고서 N2). 캐릭터 앱과 나눈 대화로 목록이
  // 바뀌므로 탭을 열 때도 다시 읽는다. 고치는 중이면 입력을 지키려고 건너뛴다(사용자가 [새로고침]으로 다시 읽는다).
  // 배경 다시 읽기는 busy를 잡지 않는다 — 잡으면 그동안 누른 [저장]·[삭제]가 아무 표시 없이 버려진다. 겹친 조회의 늦은 응답은 요청 번호가 버린다
  window.addEventListener("oma:db-changed", () => {
    if (editingId === null) refresh();
  });
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "memory" && editingId === null) refresh();
  });
  refresh();
}

/** '대화 목록' 카드를 화면 위쪽으로 굴리고 그 제목에 초점을 준다(tabindex="-1" — 누른 버튼에서 멀리 떨어진 카드라 키보드·화면 낭독기
 *  사용자가 어디로 왔는지 알게). 기억 탭이 보이는 동안에만 뜻이 있다 — 부르는 쪽이 먼저 탭을 연다. */
function showSessions() {
  const card = document.getElementById("mem-sessions-card");
  const title = document.getElementById("mem-sessions-title");
  if (!card || !title) return;
  card.scrollIntoView({ block: "start" });
  title.setAttribute("tabindex", "-1");
  title.focus({ preventScroll: true });
}

/** 이 탭에서 저장하지 않은 입력의 이름 목록(js/unsaved.js가 1초마다 부른다 — 순수 읽기): '직접 남기는 기억' 글 상자가 마지막으로 읽거나 저장한
 *  글과 다르면, 고치는 줄의 내용·분류가 그 줄을 열 때의 칸 값(editRow가 data-orig에 적어 둔다 — 한 줄 칸은 기억의 줄바꿈을 지우고, 모르는 분류는
 *  '기타'로 보이므로 원래 기억과 바로 비교하면 열어만 둬도 다르다)과 다르면(열어만 두고 그대로면 넣지 않는다). */
function unsavedInputs() {
  const out = [];
  const note = document.getElementById("mem-note");
  if (note && note.value !== noteLoaded) out.push(t("기억 탭의 '직접 남기는 기억'에 쓰던 글"));
  const row = editingId === null ? null : document.querySelector("#mem-grid tr[data-editing]");
  const input = row && row.querySelector('input[type="text"]');
  const sel = row && row.querySelector("select");
  if (input && sel && (input.value !== input.dataset.orig || sel.value !== sel.dataset.orig)) {
    out.push(t("기억 탭에서 고치던 기억"));
  }
  return out;
}

// ── 모듈 계약 (main.js) — 키가 있을 때만 반영 ────────────────────────────────
/** 모듈 계약 — MEMORY_ENABLE 값을 라디오에 반영한다(키가 있을 때만). */
export function applyConfig(data) {
  if (!data) return;
  if (data.MEMORY_ENABLE !== undefined && data.MEMORY_ENABLE !== null) {
    setRadio("mem-enable", truthy(data.MEMORY_ENABLE));
  }
}

/** 모듈 계약 — MEMORY_ENABLE 하나를 모은다. 순수 읽기. */
export function collectConfig() {
  return { MEMORY_ENABLE: getRadio("mem-enable") };
}

// ── 조회·렌더 ────────────────────────────────────────────────────────────────
// 내부 조회 — busy를 잡지 않는다(편집 동작 뒤에는 호출자의 busy 안에서, 탭 열기 같은 배경 다시 읽기는 busy 없이 돈다).
/** GET /api/memory/facts로 목록·개수를 다시 읽어 그리고, 끝에 메모·대화 목록도 따로 읽는다. 늦게 온 앞 응답은 버린다. where는 목록을 못
 *  읽었을 때 알릴 결과 줄 — '기억' 카드 [새로고침]은 그 카드(card), 나머지(탭 열기·편집 뒤)는 '기억 목록'(list). 잘 읽히면 두 줄의 불러오기
 *  실패를 모두 거둔다. */
async function refresh(where = "list") {
  const seq = ++factsSeq;
  const stats = document.getElementById("mem-stats");
  const failed = (tech) => {
    stats.textContent = "";
    loadFailedSay(where, t("기억 목록을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요"), tech);
  };
  try {
    const out = await api.get("/api/memory/facts");
    if (seq !== factsSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("card");
    loadOk("list");
    facts = out.facts || [];
    const parts = [t("기억 {0}개 (최대 {1}개)", out.count ?? facts.length, out.max ?? "-")];
    if (out.enabled === false) parts.push(t("지금은 꺼져 있어 대화에 쓰지 않습니다"));
    stats.textContent = parts.join(" · ");
    document.getElementById("mem-range").textContent = memoryRangeText(out).join(" · ");
    renderGrid();
  } catch (err) {
    if (seq !== factsSeq) return;
    failed(why(err));
  } finally {
    await loadNote();     // 사실 조회 성공·실패와 무관하게 메모는 따로 읽는다
    await loadSessions(); // 대화 목록도 — 이어서 하기·새로·삭제 뒤 기억 상태(노출/숨김)와 함께 바뀐다
  }
}

// 고급 '처리 기록'의 두 경계(보고서 U15·세션 2026-10-08) — window_start_log_id: 지금 대화에서 캐릭터가 이어서 보는 범위의 시작(그다음 대화부터 —
// db.fetch_logs_after. 창 안의 대화에서 나온 기억은 '숨김'), last_fact_log_id: 기억 뽑기를 마친 마지막 대화. 0은 "처음부터"·"아직 없음",
// 값이 없으면(구 서버) 생략. current_session_id가 있으면 "현재 대화 #n"도 붙인다.
/** facts 응답의 현재 세션 id와 경계 id 두 개를 사람 말 조각 목록으로("현재 대화 #n"·"현재 대화의 경계: n번 대화 다음부터"·"추출 완료: m번 대화까지"). */
function memoryRangeText(out) {
  const parts = [];
  const sid = out.current_session_id;
  if (sid !== undefined && sid !== null && Number(sid) > 0) parts.push(t("현재 대화 #{0}", sid));
  const start = out.window_start_log_id;
  if (start !== undefined && start !== null) {
    parts.push(Number(start) > 0 ? t("현재 대화의 경계: {0}번 대화 다음부터", start) : t("현재 대화의 경계: 처음부터"));
  }
  const done = out.last_fact_log_id;
  if (done !== undefined && done !== null) {
    parts.push(Number(done) > 0 ? t("추출 완료: {0}번 대화까지", done) : t("추출 완료: 아직 없음"));
  }
  return parts;
}

// ── 직접 남기는 기억(사용자 메모) ────────────────────────────────────────────
// 값은 textarea.value로만 읽고 쓴다 — 서버 문자열을 HTML로 해석하지 않는다.
/** 메모 글자 수 표시(현재 / 최대)를 갱신한다. */
function updateNoteCount() {
  const note = document.getElementById("mem-note");
  const count = document.getElementById("mem-note-count");
  if (!note || !count) return;
  count.textContent = `${note.value.length} / ${noteMax}`;
}

/** GET /api/memory/note로 메모와 최대 글자 수를 읽는다. 저장 안 한 편집이 있으면 값은 덮지 않는다. 늦게 온 앞 응답은 버린다. */
async function loadNote() {
  const note = document.getElementById("mem-note");
  if (!note) return;
  const seq = ++noteSeq;
  const failed = (tech) => loadFailedSay("note", t("저장된 글을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요"), tech);
  try {
    const out = await api.get("/api/memory/note");
    if (seq !== noteSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("note");
    noteMax = out.max_chars ?? noteMax;
    note.maxLength = noteMax;
    // 저장 안 한 글 지키기 — 사실 편집(수정·삭제·초기화·새로고침) 뒤에도 refresh()가 여기로 오므로, 쓰고 있는 메모를 서버 값으로 덮지 않는다(한도만 갱신)
    if (note.value !== noteLoaded) {
      updateNoteCount();
      return;
    }
    note.value = out.note || "";
    noteLoaded = note.value;
    updateNoteCount();
    unsaved.recheck();         // 저장·다시 읽은 글이 기준이 됐다 — 탭 점을 바로 맞춘다(폴링을 기다리지 않게)
  } catch (err) {
    if (seq !== noteSeq) return;
    failed(why(err));
  }
}

/** PUT /api/memory/note로 메모를 저장하고 서버 정규화 결과를 되읽는다. 결과는 카드 안 결과 줄에. 기준(noteLoaded)은 보낸 글이다 — 저장하는 동안
 *  더 쓴 글은 보낸 글과 달라 저장하지 않은 입력으로 남고(탭 점), 되읽기(loadNote)도 그 글을 덮지 않는다. */
async function saveNote() {
  const note = document.getElementById("mem-note");
  const sent = note.value;
  try {
    const out = await api.put("/api/memory/note", { note: sent });
    if (!out.ok) {
      say("note", t("저장하지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(out));
      return;
    }
    noteLoaded = sent;         // 저장한(보낸) 값을 기준으로 — loadNote()가 저장 안 한 글로 보지 않게, 그사이 더 쓴 글은 저장 안 한 글로 남게
    say("note", out.length ? t("저장했습니다 ({0}자)", out.length) : t("비웠습니다 — 이제 직접 남기는 기억이 없습니다"), "log-success");
    await loadNote();          // 서버 strip·정규화 결과를 되읽는다
  } catch (err) {
    say("note", t("저장하지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(err));
  }
}

/** [저장] 클릭 — saveNote를 busy로 감싼다. */
function onSaveNote() {
  return withBusy(document.getElementById("mem-note-save"), saveNote);
}

/** '기억' 카드 [새로고침] 클릭 — 고치는 중이면 막고, 아니면 refresh를 busy로 감싼다. 막힘·실패는 이 카드의 결과 줄에. */
function onRefresh() {
  if (blockedByEditing("card")) return;
  return withBusy(document.getElementById("mem-refresh"), () => refresh("card"));
}

// ── 대화 목록(예전 '대화 세션' 카드 — 스펙 2026-10-08 §7, control-panel-ui §4-6) ─────────────────────────────
/** 대화에 붙은 제목(손으로 붙였거나 서버가 첫 말로 붙인 것, 앞뒤 공백 뗌) — 없으면 "". */
function ownTitle(s) {
  return String(s.title || "").trim();
}

/** 표에 보일 대화 제목 — 비어 있으면(아직 아무 말도 안 한 대화) "새 대화". 클라이언트 SessionListView.DisplayTitle과 같은 규칙. 문장 안에는
 *  ownTitle을 넣는다 — 제목이 없으면 "이 대화"·"고른 대화"로 말한다("'새 대화' 대화를 …"처럼 읽히지 않게). */
function sessionTitle(s) {
  return ownTitle(s) || t("새 대화");
}

/** GET /api/sessions로 목록·지금 대화를 읽어 그린다(내부 — busy를 잡지 않는다: 누른 버튼 뒤에는 그 busy 안에서, 배경 다시 읽기에서는
 *  busy 없이). 늦게 온 앞 응답은 버린다. */
async function loadSessions() {
  const stats = document.getElementById("mem-session-stats");
  if (!stats) return;
  const seq = ++sessionsSeq;
  const failed = (tech) => {
    stats.textContent = "";
    loadFailedSay("session", t("대화 목록을 불러오지 못했습니다 — 잠시 뒤 [목록 새로고침]을 눌러 보세요"), tech);
  };
  try {
    const out = await api.get("/api/sessions");
    if (seq !== sessionsSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("session");
    sessions = out.sessions || [];
    currentSessionId = Number(out.current_session_id) || 0;
    stats.textContent = t("대화 {0}개", sessions.length);
    renderSessions();
  } catch (err) {
    if (seq !== sessionsSeq) return;
    failed(why(err));
  }
}

/** [목록 새로고침] — 고치는 중이면 막고 loadSessions를 busy로 감싼다. */
function onSessionRefresh() {
  if (blockedByEditing("session")) return;
  return withBusy(document.getElementById("mem-session-refresh"), loadSessions);
}

/** 대화 표를 그린다 — 제목·마지막 대화·작업(고급이면 번호·기록 수도 — 칸에 data-level="advanced"). 내용이 지난번과 같으면 그대로 두고,
 *  다시 그리면 포커스를 그 자리 행의 버튼으로(js/row_focus.js — 없으면 카드 제목). */
function renderSessions() {
  const grid = document.getElementById("mem-session-grid");
  if (!grid) return;
  const sig = JSON.stringify([sessions, currentSessionId]);
  if (sig === sessionsSig) return;
  sessionsSig = sig;
  const mark = rememberFocus(grid);
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const [h, advanced] of [["#", true], [t("제목"), false], [t("마지막 대화"), false], [t("기록 수"), true], [t("작업"), false]]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    if (advanced) th.dataset.level = "advanced";
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (sessions.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 5;
    td.className = "muted";
    td.textContent = t("아직 대화가 없습니다");
  }
  for (const s of sessions) tbody.appendChild(sessionRow(s));
  grid.replaceChildren(table);
  restoreFocus(grid, mark, document.getElementById("mem-sessions-title"));
}

/** 동작 버튼 하나 — act는 포커스를 되돌릴 때 쓰는 이름(row_focus.js), label은 버튼 글, aria는 화면 낭독 이름. */
function actionButton(act, label, aria, css = "") {
  const b = document.createElement("button");
  b.dataset.act = act;
  b.textContent = label;
  b.setAttribute("aria-label", aria);
  if (css) b.className = css;
  return b;
}

/** 대화 한 행(tr) — 지금 대화에는 '지금 대화' 표시를 붙이고 [이어서 하기]를 끈다. 손으로 붙인 제목은 사용자 데이터(data-user-text). */
function sessionRow(s) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(s.id);
  const isCurrent = Number(s.id) === currentSessionId;
  const title = sessionTitle(s);
  cell(tr, String(s.id), "", true);
  const titleCell = tr.insertCell();
  titleCell.title = title;
  const name = document.createElement("span");
  name.textContent = title;
  if (ownTitle(s)) name.dataset.userText = "";
  titleCell.appendChild(name);
  if (isCurrent) {
    const badge = document.createElement("span");
    badge.className = "session-current";
    badge.textContent = t("지금 대화");
    titleCell.append(" ", badge);
  }
  cell(tr, shortTime(s.updated_at), s.updated_at || "");
  cell(tr, String(s.count ?? 0), "", true);
  const td = tr.insertCell();
  const sw = actionButton("switch", t("이어서 하기"), t("'{0}' 이어서 하기", title));
  sw.disabled = isCurrent;
  if (isCurrent) sw.title = t("지금 이어지고 있는 대화입니다");
  sw.addEventListener("click", () => onSwitchSession(s, sw));
  const rn = actionButton("rename", t("이름 바꾸기"), t("'{0}' 이름 바꾸기", title));
  rn.addEventListener("click", () => onRenameSession(s, rn));
  const del = actionButton("delete", t("삭제"), t("'{0}' 삭제", title), "danger");
  del.addEventListener("click", () => onDeleteSession(s, del));
  td.append(sw, " ", rn, " ", del);
  return tr;
}

/**
 * [새 대화 시작](보고서 F3·세션 2026-10-08) — 묻지 않고 POST /api/sessions(지난 대화는 목록에 남아 지워지는 것이 없다 — 공통 설계 §6-2).
 * 다음 말부터 새 대화에 기록한다(기록·기억 그대로, 재시작 없음). 지금 대화가 비어 있으면 서버가 새로 만들지 않는다(created=false →
 * "이미 새 대화"). 결과 뒤 목록·기억을 다시 읽는다. 고치는 중이면 막는다.
 */
function onNewConversation() {
  if (blockedByEditing("session")) return;
  return withBusy(document.getElementById("mem-new-conversation"), async () => {
    try {
      const out = await api.post("/api/sessions");
      if (!out.ok) {
        say("session", t("새 대화를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", out.created === false ? t("이미 새 대화입니다 — 지금 대화가 비어 있어 그대로 씁니다")
                                           : t("새 대화를 시작했습니다 — 캐릭터 앱의 다음 말부터 이 대화에 기록됩니다"), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("새 대화를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이어서 하기] — POST /api/sessions/{id}/switch. 캐릭터 앱의 다음 말부터 그 대화로 이어진다(열린 대화 기록 창은 다시 열어야 맞다). */
function onSwitchSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    try {
      const out = await api.post(`/api/sessions/${s.id}/switch`);
      if (!out.ok) {
        say("session", t("그 대화로 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      const own = ownTitle(s);
      say("session", own ? t("'{0}' 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다", own)
                         : t("고른 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다"), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("그 대화로 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이름 바꾸기] — 입력 창(promptDialog — 입력 칸 maxlength TITLE_MAX라 그보다 길게 넣을 수 없다, 기본값은 원제목 — 제목 없는 대화는 빈 칸)으로
 *  새 이름을 받는다. 취소·빈 값·그대로면 아무것도 안 한다. 창이 열린 동안 목록이 바뀌어 그 대화가 없어졌으면 알리고 그만둔다.
 *  PUT /api/sessions/{id}. */
async function onRenameSession(s, button) {
  if (blockedByEditing("session")) return;
  if (busy) return;   // 다른 요청이 도는 중이면 묻지도 않는다 — 묻고 나서 withBusy가 조용히 버리면 입력이 헛되다
  // 원제목 — 서버는 title이 ''일 때만 자동 제목을 채운다. 표시용 "새 대화"를 기본값으로 주면 그냥 확인만 해도 손 제목으로 박혀 자동 제목이 막힌다
  const raw = ownTitle(s);
  const next = await promptDialog(renameDialog(raw));
  if (next === null) return;
  // 창이 열린 동안 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기 — busy를 잡지 않는다)로 그 대화가 없어졌으면 바꾸지 않는다
  if (!sessions.some((x) => x.id === s.id)) {
    say("session", t("묻는 사이 그 대화가 목록에서 없어져 이름을 바꾸지 않았습니다 — 목록을 확인하세요"), "log-warning");
    return;
  }
  const cleaned = next.trim();
  if (!cleaned || cleaned === raw) return;   // 빈 값·바뀐 게 없으면 헛 요청·헛 알림 없이 끝
  return withBusy(button, async () => {
    moveBusy("mem-session-grid", s.id, "rename");   // 창이 열린 동안 표를 다시 그렸으면 바쁨은 지금 그 행의 [이름 바꾸기]에
    try {
      const out = await api.put(`/api/sessions/${s.id}`, { title: cleaned });
      if (!out.ok) {
        say("session", t("대화 이름을 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", t("대화 이름을 바꿨습니다"), "log-success");
      await loadSessions();
    } catch (err) {
      say("session", t("대화 이름을 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [삭제] — 창으로 한 번 물은 뒤 DELETE /api/sessions/{id}. 그 대화와 거기서 뽑아낸 기억이 지워진다. 고치는 중이면 막는다. 창의 되돌릴 수
 *  있는지 줄은 자동 백업 설정(autoBackupOn — 묻기 전에 읽는다)대로. 창이 열린 동안 목록이 바뀌어 그 대화가 없어졌으면 지우지 않는다. */
function onDeleteSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    const backupOn = await autoBackupOn();
    if (!(await confirmDialog(deleteSessionDialog(s, backupOn)))) return;
    // 창이 열린 동안 배경 다시 읽기(탭 열기 등 — busy를 잡지 않는다)로 그 대화가 없어졌으면 지우지 않는다. 그사이 자동 백업 설정이 바뀌면
    // 서버가 지금 설정대로 한다(켜져 있는데 백업을 못 만들면 지우지 않는다 — 아래 backup_failed)
    if (!sessions.some((x) => x.id === s.id)) {
      say("session", t("묻는 사이 그 대화가 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요"), "log-warning");
      return;
    }
    moveBusy("mem-session-grid", s.id, "delete");    // 표를 다시 그렸으면 바쁨은 지금 그 행의 [삭제]에
    try {
      const out = await api.del(`/api/sessions/${s.id}`);
      if (!out.ok && out.code === "backup_failed") {
        // 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못해 서버가 지우지 않았다 — 서버의 쉬운 사유와 할 일(저장 공간), 원문은 '▸ 자세히'
        say("session", tMsg(out, "error"), "log-error", [tMsg(out, "tech")]);
        return;
      }
      if (!out.ok) {
        say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", t("대화를 지웠습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이름 바꾸기] 입력 창 — 이름표는 글자 수 범위, 칸은 원제목(제목 없는 대화는 빈 칸)과 글자 수 상한(서버 TITLE_MAX_CHARS). */
function renameDialog(raw) {
  return {
    title: t("대화 이름 바꾸기"),
    label: t("새 이름(1~{0}자)", TITLE_MAX),
    value: raw,
    maxLength: TITLE_MAX,
    confirm: t("이름 바꾸기"),
  };
}

/** 자동 백업이 켜져 있나 — GET /api/backup/settings(데이터 탭 '자동 백업' 카드와 같은 설정). 켜져 있으면 서버가 대화를 지우기 직전에 백업을
 *  하나 만들고(만들지 못하면 지우지 않는다 — Core/db/auto_backup.before_destructive), 꺼져 있으면 백업 없이 지운다. 읽지 못하면 null — 창은
 *  되돌릴 수 없다고 말한다(모를 때는 보수적으로). */
async function autoBackupOn() {
  try {
    const s = await api.get("/api/backup/settings");
    return Boolean(s && s.enabled);
  } catch (_) {
    return null;
  }
}

/** 대화 [삭제] 창 — 지워지는 것(그 대화의 기록과 거기서 뽑아낸 기억), 지금 대화면 다음 말이 이어질 곳, 되돌릴 수 있는지(자동 백업이 켜져
 *  있으면 지우기 전 데이터가 백업으로 남아 데이터 탭에서 되돌릴 수 있다 — 데이터 탭 초기화 창과 같은 말, 꺼져 있거나 모르면 되돌릴 수 없다).
 *  [백업에서 되돌리기]는 이 화면에 없는 버튼이라 대괄호 없이 카드 이름으로. 문장에는 붙은 제목만(표시용 '새 대화'를 넣으면 "'새 대화'
 *  대화를 …"이 된다 — 제목이 없으면 "이 대화"). */
function deleteSessionDialog(s, backupOn) {
  const own = ownTitle(s);
  return {
    title: own ? t("'{0}' 대화를 지울까요?", own) : t("이 대화를 지울까요?"),
    items: [t("지워지는 것: 이 대화의 기록과 이 대화에서 뽑아낸 기억"),
            s.id === currentSessionId && t("지금 대화입니다 — 지우면 캐릭터 앱의 다음 말부터 가장 최근 대화(없으면 새 대화)로 이어집니다."),
            backupOn ? t("자동 백업이 켜져 있어 지우기 전 데이터가 백업으로 남습니다 — 필요하면 데이터 탭의 '백업' 카드에서 되돌릴 수 있습니다.")
              : t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

// ── 기억 목록 ────────────────────────────────────────────────────────────────
/** 기억의 상태 키 — user(직접 적음) / visible(노출) / hidden(숨김). */
function statusOf(f) {
  if (f.origin === "user") return "user";
  return f.visible ? "visible" : "hidden";
}

/** 행에 td 하나를 textContent로 추가한다(title은 선택, advanced면 '고급 설정 보기'를 켜야 보이는 칸). */
function cell(tr, text, title = "", advanced = false) {
  const td = tr.insertCell();
  td.textContent = text;
  if (title) td.title = title;
  if (advanced) td.dataset.level = "advanced";
  return td;
}

/** 기억 표를 그린다 — 열은 내용·분류·날짜·작업(고급이면 번호·상태·출처도). 고치는 줄은 editRow, 나머지는 viewRow. 내용(+고치는 줄)이
 *  지난번과 같으면 그대로 둔다(서명). 고치는 줄을 열었으면 그 입력 칸에, 아니면 그 자리 행의 버튼(없으면 카드 제목)에 포커스를 준다. */
function renderGrid() {
  const grid = document.getElementById("mem-grid");
  // 고치던 항목이 목록에서 사라졌으면(삭제·초기화·다른 창) 고치기 상태를 정리한다
  if (editingId !== null && !facts.some((f) => f.id === editingId)) editingId = null;
  const sig = JSON.stringify([facts, editingId]);
  if (sig === factsSig) return;
  factsSig = sig;
  // 고치는 줄을 연 채 다시 그리면(저장하는 동안 더 고친 글이 있어 줄을 닫지 않았다 — onSave) 칸에 친 글을 새 줄로 옮긴다
  const carry = editingId === null ? null : typedInRow(editingId);
  const mark = rememberFocus(grid);
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const [h, advanced] of [["#", true], [t("내용"), false], [t("분류"), false], [t("날짜"), false],
                                [t("상태"), true], [t("출처"), true], [t("작업"), false]]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    if (advanced) th.dataset.level = "advanced";
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (facts.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 7;
    td.className = "muted";
    td.textContent = t("아직 기억이 없습니다 — 대화를 나누면 캐릭터가 나에 관한 것을 뽑아 둡니다");
  }
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f, carry) : viewRow(f));
  grid.replaceChildren(table);
  const editing = grid.querySelector('tr[data-editing] input[type="text"]');
  if (editing) editing.focus();
  else restoreFocus(grid, mark, document.getElementById("mem-list-title"));
  unsaved.recheck();           // 고치는 줄을 열거나 닫았다(저장·취소·사라짐) — 탭 점을 바로 맞춘다
}

/** 보기 줄(tr) — 번호(고급)·내용(사용자 데이터)·분류·날짜·상태(고급)·출처(고급) + [수정]/[삭제]. */
function viewRow(f) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(f.id);
  cell(tr, String(f.id), "", true);
  cell(tr, f.content, f.content).dataset.userText = "";
  cell(tr, LABEL[f.category] ? t(LABEL[f.category]) : f.category);
  cell(tr, dateOf(f.updated_at), f.updated_at || "");
  const status = statusOf(f);
  cell(tr, t(STATUS_WORDS[status]), t(STATUS_TIPS[status]), true);
  const sources = f.sources || [];
  cell(tr, sources.length ? sources.join(", ") : "—",
       sources.length ? t("이 기억을 뽑은 대화 기록 번호") : t("직접 적은 기억이라 뽑은 대화가 없습니다"), true);
  const td = tr.insertCell();
  const snippet = String(f.content || "").slice(0, 40);
  const edit = actionButton("edit", t("수정"), t("'{0}' 수정", snippet));
  edit.addEventListener("click", () => {
    if (blockedByEditing("list")) return;
    editingId = f.id;
    renderGrid();
  });
  const del = actionButton("delete", t("삭제"), t("'{0}' 삭제", snippet), "danger");
  del.disabled = editingId !== null;       // 고치는 중엔 다른 행 삭제 금지(행 밀림으로 입력 내용 유실 방지)
  del.addEventListener("click", () => onDelete(f, del));
  td.append(edit, " ", del);
  return tr;
}

/** 고치는 줄(id)의 지금 칸 값 {content, category} — 그 줄이 열려 있지 않으면 null. */
function typedInRow(id) {
  const row = document.querySelector("#mem-grid tr[data-editing]");
  if (!row || row.dataset.row !== String(id)) return null;
  const input = row.querySelector('input[type="text"]');
  const sel = row.querySelector("select");
  return input && sel ? { content: input.value, category: sel.value } : null;
}

/** 고치는 줄(tr) — 내용 input·분류 select + [저장]/[취소], Enter 저장·Esc 취소. 다른 칸은 보기 줄과 같은 자리. carry({content, category})가
 *  있으면 다시 그린 줄이다 — 기준(data-orig)은 저장된 기억(f), 칸에는 그사이 친 글(저장하지 않은 입력으로 남는다). */
function editRow(f, carry = null) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(f.id);
  tr.dataset.editing = "";
  cell(tr, String(f.id), "", true);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  input.setAttribute("aria-label", t("고칠 내용"));
  tr.insertCell().appendChild(input);
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  sel.setAttribute("aria-label", t("분류"));
  tr.insertCell().appendChild(sel);
  // 열 때의 칸 값 — 저장하지 않은 입력 판정(unsavedInputs)의 기준. 한 줄 칸은 기억 내용의 줄바꿈을 지우고(브라우저 규칙) 모르는 분류는 '기타'로
  // 고르므로 원래 기억(f)이 아니라 칸에 들어간 값과 비교한다 — 열어만 두면 저장하지 않은 입력이 아니다
  input.dataset.orig = input.value;
  sel.dataset.orig = sel.value;
  if (carry) {
    input.value = carry.content;
    sel.value = carry.category;
  }
  cell(tr, dateOf(f.updated_at), f.updated_at || "");
  cell(tr, t(STATUS_WORDS[statusOf(f)]), "", true);
  cell(tr, "", "", true);
  const td = tr.insertCell();
  const save = actionButton("save", t("저장"), t("고친 기억 저장"), "accent");
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value, save));
  const cancel = actionButton("cancel", t("취소"), t("고치기 취소"));
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter" && !ev.isComposing) onSave(f.id, input.value, sel.value, save);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
/** 고친 기억 저장 — PUT /api/memory/facts/{id}. 빈 내용은 저장하지 않는다(그 줄에 머문다). 고친 기억은 직접 적은 기억이 된다. */
function onSave(id, content, category, button) {
  return withBusy(button, async () => {
    const cleaned = content.trim();
    if (!cleaned) {
      say("list", t("내용이 비어 있어 저장하지 않았습니다 — 내용을 적거나 [취소]를 누르세요"), "log-warning");
      return;
    }
    try {
      const out = await api.put(`/api/memory/facts/${id}`, { content: cleaned, category });
      if (!out.ok) {
        say("list", t("기억을 고치지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(out));
        return;
      }
      // 저장하는 동안 그 줄에 더 고친 글은 버리지 않는다(메모와 같은 규칙 — 관리 패널 7단계 후속, 계획 8): 칸이 보낸 값과 다르면 줄을 연 채
      // 두고(다시 그려도 친 글은 옮긴다 — renderGrid) 다시 [저장]을 누르라고 한다. 같으면 줄을 닫는다
      const typed = typedInRow(id);
      const more = Boolean(typed) && (typed.content.trim() !== cleaned || typed.category !== category);
      if (!more) editingId = null;
      if (more) say("list", t("고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요"), "log-warning");
      else say("list", t("고쳤습니다 — 이제 직접 적은 기억으로 남습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("list", t("기억을 고치지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(err));
    }
  });
}

/** [삭제] — 창으로 물은 뒤 DELETE /api/memory/facts/{id}. 창이 열린 동안 목록이 바뀌어 그 기억이 없어졌으면 지우지 않는다. */
function onDelete(f, button) {
  if (blockedByEditing("list")) return;
  return withBusy(button, async () => {
    if (!(await confirmDialog(deleteFactDialog(f)))) return;
    // 창이 열린 동안 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기 — busy를 잡지 않는다)로 그 기억이 없어졌으면 지우지 않는다
    if (!facts.some((x) => x.id === f.id)) {
      say("list", t("묻는 사이 그 기억이 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요"), "log-warning");
      return;
    }
    moveBusy("mem-grid", f.id, "delete");    // 표를 다시 그렸으면 바쁨은 지금 그 행의 [삭제]에
    try {
      const out = await api.del(`/api/memory/facts/${f.id}`);
      if (!out.ok) {
        say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("list", t("기억을 지웠습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** 기억 [삭제] 창 — 지워지는 기억(내용 — 사용자 데이터라 data-user-text)과 되돌릴 수 없다는 것. */
function deleteFactDialog(f) {
  return {
    title: t("이 기억을 지울까요?"),
    items: [{ label: t("지워지는 기억:"), text: f.content, user: true }, t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

// ── 초기화(맨 아래 빨간 카드) ──────────────────────────────────────────────────
/** 범위별 초기화 — POST /api/memory/clear(body.scope). 성공하면 고치기 상태를 풀고 다시 읽은 뒤 응답을, 실패면 결과 줄에 알리고 null. */
async function clearScope(body) {
  try {
    const out = await api.post("/api/memory/clear", body);
    if (!out.ok) {
      say("clear", t("지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
      return null;
    }
    editingId = null;
    await refresh();
    return out;
  } catch (err) {
    say("clear", t("지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    return null;
  }
}

/** [뽑아낸 기억 모두 지우기] — 확인 1번 뒤 scope=extracted. 직접 적은 기억과 '직접 남기는 기억' 글은 남는다. */
function onClearExtracted() {
  if (blockedByEditing("clear")) return;
  return withBusy(document.getElementById("mem-clear-extracted"), async () => {
    if (!(await confirmDialog(clearExtractedDialog()))) return;
    // 창이 열린 동안 목록이 다시 그려져도 지우는 범위(뽑아낸 기억 전부)는 같다 — 다시 볼 것 없음
    const out = await clearScope({ scope: "extracted" });
    if (out) say("clear", t("뽑아낸 기억 {0}개를 지웠습니다", out.deleted ?? 0), "log-success");
  });
}

/** [직접 적은 기억 모두 지우기] — 개수 확인·확인 2번 뒤 scope=user. 없으면 묻지 않고 알린다. '직접 남기는 기억' 글은 남는다. */
function onClearUser() {
  if (blockedByEditing("clear")) return;
  return withBusy(document.getElementById("mem-clear-user"), async () => {
    const n = facts.filter((f) => f.origin === "user").length;
    if (n === 0) {
      say("clear", t("직접 적은 기억이 없습니다"), "log-warning");
      return;
    }
    if (!(await confirmDialog(clearUserDialog(n)))) return;
    // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
    if (!(await confirmDialog(clearUserFinalDialog()))) return;
    // 창이 열린 동안 배경 다시 읽기로 직접 적은 기억이 없어졌으면 지울 것이 없다
    if (!facts.some((f) => f.origin === "user")) {
      say("clear", t("묻는 사이 직접 적은 기억이 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요"), "log-warning");
      return;
    }
    const out = await clearScope({ scope: "user" });
    if (out) say("clear", t("직접 적은 기억 {0}개를 지웠습니다", out.deleted ?? 0), "log-success");
  });
}

/** [뽑아낸 기억 모두 지우기] 창 — 남는 것(직접 적거나 고친 기억·'직접 남기는 기억' 글), 되돌릴 수 없다. */
function clearExtractedDialog() {
  return {
    title: t("대화에서 뽑아낸 기억을 모두 지울까요?"),
    items: [t("남는 것: 직접 적은 기억과 '직접 남기는 기억' 글"), t("되돌릴 수 없습니다.")],
    confirm: t("모두 지우기"),
    danger: true,
  };
}

/** [직접 적은 기억 모두 지우기] 첫 창 — 몇 개가 지워지는지, 남는 것, 한 번 더 묻는다는 것. */
function clearUserDialog(n) {
  return {
    title: t("직접 적은 기억 {0}개를 지울까요?", n),
    items: [t("남는 것: 대화에서 뽑아낸 기억과 '직접 남기는 기억' 글"), t("되돌릴 수 없어 한 번 더 묻습니다.")],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [직접 적은 기억 모두 지우기] 마지막 창 — 되돌릴 수 없다는 것만. 두 번 묻는 창의 둘째 창이라 줄 맨 앞에 선다(dialog.js followUp — 첫 창이
 *  떠 있는 동안 줄을 선 다른 창이 둘 사이에 끼지 않게). */
function clearUserFinalDialog() {
  return {
    title: t("정말 지울까요?"),
    items: [t("직접 적은 기억을 모두 지웁니다 — 되돌릴 수 없습니다.")],
    confirm: t("모두 지우기"),
    danger: true,
    followUp: true,
  };
}
