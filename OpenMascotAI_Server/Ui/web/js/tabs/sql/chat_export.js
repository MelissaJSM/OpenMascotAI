// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/chat_export.js
// DB 탭 "대화 내보내기" 카드(보고서 F9) — 설명서 server/maintenance.md "대화 내보내기" 절의 화면.
// 형식(Markdown·텍스트·JSON)과 기간(시작·끝 날짜 — 두 날짜 모두 포함, 한쪽을 비우면 처음부터·끝까지, 둘 다 비우면 전체)을 골라
// [대화 내보내기]를 누르면 GET /api/logs/export?format=&from=&to=&lang=(지금 화면 언어 — 파일 속 제목·이름표가 따른다)를 fetch로
// 받아 상태를 확인한 뒤에만 blob으로 저장한다(download.js — 링크로 받으면 서버 오류 JSON이 파일로 저장된다). 오류(형식·기간 400,
// DB 503)는 서버의 사람 말 사유(detail_i18n). 시작이 끝보다 뒤면 보내지 않고 알린다. 내보낸 파일에는 대화가 그대로 들어 있다는
// 안내를 카드에 둔다. 날짜 칸은 설정이 아니라 [설정 적용]·미적용 판정과 무관하다.
// 부르는 곳: tabs/sql.js(cardHtml을 데이터베이스 카드 아래에 넣고 init을 부른다 — 결과는 sql.js가 준 report로).
// EN: "Export conversation" card on the DB tab — pick a format and an optional date range, fetch /api/logs/export in the
//     current panel language, check the status and save the file as a blob; server reasons are shown in plain words.
// ──────────────────────────────────────────────────────────────────────────────
import { fetchFile, saveBlob } from "../../download.js";
import { language, t, tErr } from "../../i18n.js";

// 형식 — 서버 chat_export.FORMATS의 값. 라벨은 원문 키(그릴 때 t())
const FORMATS = [
  { value: "md", label: "Markdown (.md)" },
  { value: "txt", label: "텍스트 (.txt)" }, // loc-key
  { value: "json", label: "JSON (.json)" },
];

let report = () => {};       // 결과 한 줄(DB 탭 로그 + System 로그 + 사이드바 알림) — init이 받는다

/** 카드 HTML — 형식·기간·[대화 내보내기]와 안내. 고정 문구뿐. */
export function cardHtml() {
  const options = FORMATS.map((f) => `<option value="${f.value}">${t(f.label)}</option>`).join("");
  return `
    <div class="card" id="sql-chat-card">
      <h3>${t("대화 내보내기")}</h3>
      <div class="muted">${t("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 데이터베이스 백업과 달리 대화만 들어갑니다(기억·설정 제외).")}</div>
      <div class="row">
        <div class="field"><label for="sql-chat-format">${t("형식")}</label><select id="sql-chat-format">${options}</select></div>
        <fieldset class="chat-range"><legend>${t("기간")}</legend>
          <label for="sql-chat-from">${t("시작")}</label><input type="date" id="sql-chat-from">
          <span class="muted">~</span>
          <label for="sql-chat-to">${t("끝")}</label><input type="date" id="sql-chat-to">
        </fieldset>
        <button id="sql-chat-export">${t("대화 내보내기")}</button>
      </div>
      <div class="card-note">${t("두 날짜 모두 포함합니다. 한쪽을 비우면 처음부터 또는 끝까지, 둘 다 비우면 전체를 내보냅니다. 파일 속 제목과 이름표는 관리 패널 언어를 따릅니다.")}</div>
      <div class="card-note card-warn">${t("내보낸 파일에는 대화가 그대로 들어 있습니다. 다른 사람에게 보내거나 공유 폴더에 둘 때는 조심하세요.")}</div>
    </div>`;
}

/** [대화 내보내기]를 배선한다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("sql-chat-export").addEventListener("click", onExport);
}

/** [대화 내보내기] — 기간을 확인하고 GET /api/logs/export를 받아(상태 확인 뒤) 파일로 저장한다. */
async function onExport() {
  const button = document.getElementById("sql-chat-export");
  const format = document.getElementById("sql-chat-format").value;
  const from = document.getElementById("sql-chat-from").value;
  const to = document.getElementById("sql-chat-to").value;
  if (from && to && from > to) {          // YYYY-MM-DD는 글자 순서가 곧 날짜 순서다
    report(t("기간의 시작 날짜가 끝 날짜보다 뒤입니다 — 날짜를 바꿔 주세요"), "log-warning");
    return;
  }
  const query = new URLSearchParams({ format, lang: language() });
  if (from) query.set("from", from);
  if (to) query.set("to", to);
  button.disabled = true;
  try {
    const { blob, filename } = await fetchFile(`/api/logs/export?${query}`);
    const name = filename || `openmascotai-chat.${format}`;
    saveBlob(blob, name);
    report(t("대화를 내보냈습니다: {0} — 대화가 그대로 들어 있으니 보관에 조심하세요", name), "log-success");
  } catch (err) {
    report(t("대화 내보내기 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}
