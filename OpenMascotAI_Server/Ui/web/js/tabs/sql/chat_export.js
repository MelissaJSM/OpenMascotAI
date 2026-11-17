// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/chat_export.js
// 데이터 탭 "대화 내보내기" 카드(보고서 F9, 스펙 2026-10-13 control-panel-ui §4-7 — 지금 그대로 + 개인정보 경고) — 설명서 server/maintenance.md
// "대화 내보내기" 절의 화면.
// 형식(Markdown·텍스트·JSON)과 기간(시작·끝 날짜 — 두 날짜 모두 포함, 한쪽을 비우면 처음부터·끝까지, 둘 다 비우면 전체)을 골라
// [대화 내보내기]를 누르면 GET /api/logs/export?format=&from=&to=&lang=(지금 화면 언어 — 파일 속 제목·이름표가 따른다)를 fetch로
// 받아 상태를 확인한 뒤에만 blob으로 저장한다(download.js — 링크로 받으면 서버 오류 JSON이 파일로 저장된다). 거절(형식·기간 400,
// 데이터 파일 503)은 서버의 쉬운 사유(detail_i18n)를 결과 줄에, 원문은 '▸ 자세히'(lines.js — 사이드바 알림은 쓰지 않는다). 시작이 끝보다
// 뒤면 보내지 않고 알린다. 내보낸 파일에는 대화가 그대로 들어 있다는 경고를 카드에 둔다. 날짜 칸은 설정이 아니라 [설정 적용]·미적용
// 판정과 무관하다. 누른 버튼은 받는 동안 바쁨 표시(busy.js — 포커스가 남는다).
// 대화 드롭다운(스펙 2026-10-08 §7) — GET /api/sessions로 "전체"+세션(최근 활동 순)을 채우고(포커스할 때마다 다시 읽는다) 고른 값을 session=<id> 인자로
// 보낸다. "전체"는 인자 없음 = 여러 대화가 시간순으로 섞여 나온다. 서버/DB 문자열(제목)은 option의 textContent로만 싣고, 드롭다운은 사용자
// 데이터(data-user-text — 기본 화면 글 검사에서 뺀다)다. 다시 읽은 목록이 그려 둔 것과 같으면 다시 만들지 않는다(포커스할 때마다 고른 줄을
// 지웠다 다시 달면 화면 낭독기가 목록을 또 읽는다), 늦게 온 앞 응답은 버린다(요청 번호).
// 부르는 곳: tabs/sql.js(cardHtml을 '자동 백업' 카드 아래에 넣고 init을 부른다).
// EN: "Export conversation" card on the Data tab — pick a format, an optional conversation (session) and an optional date range,
//     fetch /api/logs/export in the current panel language, check the status and save the file as a blob; the result (or the
//     server's plain reason, raw text under "Details") goes to the card's own status line.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { fetchFile, saveBlob } from "../../download.js";
import { goTab } from "../../goto.js";
import { failure, lineHtml, say } from "./lines.js";
import { language, t } from "../../i18n.js";

// 형식 — 서버 chat_export.FORMATS의 값. 라벨은 원문 키(그릴 때 t()). 고르지 않은 선택지도 기본 화면 글이라(수집기가 모두 모은다 — 계획 8)
// JSON은 확장자('.json' — 개발 파일 이름 규칙) 대신 쓰임새로 부른다. 받은 파일 이름에는 그대로 .json이 붙는다
// 맨 앞이 처음 골라져 있는 형식이다 — 메모장에서 바로 열리는 글 파일(.txt)을 앞에 둔다(예전 기본은 Markdown(.md) — 대상 사용자에게 낯선
// 형식이었다, 점검 PU-18). 값(서버 형식)은 그대로이고 이름에만 쉬운 말을 붙였다
const FORMATS = [
  { value: "txt", label: "글 파일 (.txt)" }, // loc-key
  { value: "md", label: "서식 있는 글 (Markdown .md)" }, // loc-key
  { value: "json", label: "JSON (다른 프로그램용)" }, // loc-key
];
const LINE = "sql-chat";     // 이 카드의 결과 줄(lines.js)

let sessionsSeq = 0;         // GET /api/sessions 요청 번호 — 늦게 온 앞 응답이 새 목록을 덮지 않게
let sessionsSig = null;      // 마지막으로 그린 대화 목록([id, 제목, 수] 목록) — 같으면 드롭다운을 다시 만들지 않는다

/** 카드 HTML — 형식·기간·[대화 내보내기]·결과 줄과 안내·개인정보 경고. 고정 문구뿐. */
export function cardHtml() {
  const options = FORMATS.map((f) => `<option value="${f.value}">${t(f.label)}</option>`).join("");
  return `
    <div class="card" id="sql-chat-card">
      <h3>${t("대화 내보내기")}</h3>
      <div class="muted">${t("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 백업 파일과 달리 대화만 들어갑니다(기억·설정은 빠집니다).")}</div>
      <div class="row">
        <div class="field"><label for="sql-chat-format">${t("형식")}</label><select id="sql-chat-format">${options}</select></div>
        <div class="field"><label for="sql-chat-session">${t("대화")}</label><select id="sql-chat-session" data-user-text><option value="">${t("전체")}</option></select></div>
        <fieldset class="chat-range"><legend>${t("기간")}</legend>
          <label for="sql-chat-from">${t("시작")}</label><input type="date" id="sql-chat-from">
          <span class="muted">~</span>
          <label for="sql-chat-to">${t("끝")}</label><input type="date" id="sql-chat-to">
        </fieldset>
        <button id="sql-chat-export">${t("대화 내보내기")}</button>
      </div>
      ${lineHtml(LINE)}
      <div class="card-note">${t("두 날짜 모두 포함합니다. 한쪽을 비우면 처음부터 또는 끝까지, 둘 다 비우면 전체를 내보냅니다. 파일 속 제목과 이름표는 관리 패널 언어를 따릅니다.")} ${t("대화를 고르면 그 대화만, 전체를 고르면 여러 대화가 시간순으로 섞여 나옵니다.")}</div>
      <div class="card-note card-warn">${t("내보낸 파일에는 대화가 그대로 들어 있습니다. 다른 사람에게 보내거나 공유 폴더에 둘 때는 조심하세요.")}</div>
      <div class="card-note">${t("지난 대화를 이어서 하거나 이름을 바꾸고 하나씩 지우는 곳은 기억 탭의 '대화 목록'입니다.")}
        <button type="button" class="link-btn" id="sql-chat-go-sessions">${t("대화 목록으로 가기")}</button></div>
    </div>`;
}

/** [대화 내보내기]를 배선하고 세션 드롭다운을 채운다(포커스할 때마다 다시 읽는다 — 새 세션이 생겼을 수 있다). */
export function init() {
  document.getElementById("sql-chat-export").addEventListener("click", onExport);
  // '대화 목록'은 기억 탭 안에 있어 탭 이름으로 찾기 어렵다(점검 PU-09) — 대화를 다루러 이 카드에 온 사람을 그 카드로 보낸다. 탭을 연 뒤에
  // 알린다(goTab은 그 탭 맨 위 제목에 초점을 준다 — 그다음 기억 탭이 '대화 목록' 카드로 굴려 그 제목에 초점을 옮긴다, tabs/memory.js)
  document.getElementById("sql-chat-go-sessions").addEventListener("click", () => {
    if (goTab("memory")) window.dispatchEvent(new CustomEvent("oma:memory-show-sessions"));
  });
  const sel = document.getElementById("sql-chat-session");
  sel.addEventListener("focus", () => loadSessions());
  loadSessions();
}

/** GET /api/sessions로 드롭다운을 "전체" + 세션(최근 활동 순)으로 다시 채운다. 고른 값은 유지. 그려 둔 목록과 같으면 그대로 두고, 늦게 온 앞
 *  응답은 버린다. 첫 조회가 실패하면 "전체"만, 이후 실패는 이전 목록을 유지한다(내보내기는 된다). */
async function loadSessions() {
  const sel = document.getElementById("sql-chat-session");
  if (!sel) return;
  const seq = ++sessionsSeq;
  try {
    const out = await api.get("/api/sessions");
    if (seq !== sessionsSeq || !out.ok) return;
    const items = (out.sessions || []).map((s) => [String(s.id), String(s.title || "").trim(), s.count ?? 0]);
    const sig = JSON.stringify(items);
    if (sig === sessionsSig) return;
    sessionsSig = sig;
    const keep = sel.value;   // 응답이 온 뒤에 읽는다 — 요청이 도는 동안 사용자가 고른 값을 옛 값으로 되돌리지 않게
    sel.textContent = "";
    const all = document.createElement("option");
    all.value = "";
    all.textContent = t("전체");
    sel.appendChild(all);
    for (const [id, title, count] of items) {
      const opt = document.createElement("option");
      opt.value = id;
      opt.textContent = `#${id} ${title || t("새 대화")} · ${count}`;   // 서버 문자열은 textContent로만
      sel.appendChild(opt);
    }
    if ([...sel.options].some((o) => o.value === keep)) sel.value = keep;
  } catch (_err) {
    /* 첫 조회면 "전체"만, 이후면 이전 목록 그대로 — 내보내기 자체는 된다 */
  }
}

/** [대화 내보내기] — 기간을 확인하고 GET /api/logs/export를 받아(상태 확인 뒤) 파일로 저장한다. 받는 동안의 누름은 무시한다(바쁨 표시). */
async function onExport() {
  const button = document.getElementById("sql-chat-export");
  if (isBusy(button)) return;
  const format = document.getElementById("sql-chat-format").value;
  const from = document.getElementById("sql-chat-from").value;
  const to = document.getElementById("sql-chat-to").value;
  if (from && to && from > to) {          // YYYY-MM-DD는 글자 순서가 곧 날짜 순서다
    say(LINE, t("기간의 시작 날짜가 끝 날짜보다 뒤입니다 — 날짜를 바꿔 주세요"), "log-warning", [], { log: false });
    return;
  }
  const query = new URLSearchParams({ format, lang: language() });
  if (from) query.set("from", from);
  if (to) query.set("to", to);
  const session = document.getElementById("sql-chat-session").value;   // "" = 전체(인자 없음 — 여러 대화가 시간순으로 섞인다)
  if (session) query.set("session", session);
  setBusy(button, true);
  say(LINE, t("대화를 내보내는 중…"));
  try {
    const { blob, filename } = await fetchFile(`/api/logs/export?${query}`);
    const name = filename || `openmascotai-chat.${format}`;
    saveBlob(blob, name);
    say(LINE, t("대화를 내보냈습니다: {0} — 대화가 그대로 들어 있으니 보관에 조심하세요", name), "log-success");
  } catch (err) {
    const [plain, tech] = failure(err, t("대화를 내보내지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    say(LINE, plain, "log-error", tech);
  } finally {
    setBusy(button, false);
  }
}
