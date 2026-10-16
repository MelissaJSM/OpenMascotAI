// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/browser.js
// 데이터 탭 — 고급 '개발자 도구 — 데이터 표 직접 편집' 카드(data-level="advanced" — 스펙 2026-10-13 control-panel-ui §4-7·§5-3, 공통 설계
// §4-1: 개발자 도구로 묶고 경고 한 줄 "잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요") (tabs/sql.js에서 분리, llm/gpu.js와 같은
// 하위 모듈 관례). 고급 화면이라 표·열 이름(logs·PK·NULL 등)은 그대로 둔다.
//   · 테이블 드롭다운(행 수 표시) + 새로고침 → 그리드 (페이지 50행)
//   · 셀 더블클릭 → textarea 인라인 편집 (Enter 저장 · Shift+Enter 줄바꿈 · Esc 취소) — 셀 편집 저장 방식은 그대로(스펙 §5-3)
//   · 행 클릭 선택 → [선택 행 삭제] (logs 외 테이블에선 비활성, 패널 안 창으로 1회 확인 — 그사이 표가 바뀌었으면 지우지 않는다). 대화 기록
//     전체·서버 설정을 지우는 두 버튼은 데이터 탭
//     '초기화' 카드로 옮겼다(공통 설계 §6-2 — [새로고침] 같은 버튼 옆에 두지 않는다)
//   · 키보드(보고서 U14) — 셀은 Tab으로 옮겨 다니고(tabindex), Enter = 편집(더블클릭과 같다), Space = 그 행 선택(클릭과 같다). 꺼지는
//     버튼(이전·다음·선택 행 삭제)에 포커스가 있었으면 테이블 드롭다운으로 옮긴다(body로 떨어지지 않게), 누른 [선택 행 삭제]는 바쁨 표시
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단). 테이블 드롭다운은 사용자 데이터 표시(data-user-text)
//   · 결과는 이 카드의 결과 줄(lines.js — role="status", 사유 원문은 '▸ 자세히', System 로그에도). 사이드바 알림은 쓰지 않는다
//   · serverSettings 셀을 저장하면 페이지를 새로 읽어 모든 탭 폼을 새 값으로 다시 채운다(reload.js, 보고서 D6) —
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이나 저장하지 않은 입력(js/unsaved.js)이 있으면 저장 전에 패널 안 창으로
//     묻는다(그사이 표를 다시 읽었거나
//     되돌리기가 시작됐으면 그 편집은 옛 칸이라 저장하지 않는다).
//     새로 읽은 뒤에도 같은 테이블로 돌아오고(reloadState().sqlTable) 결과는 이 카드의 결과 줄에 다시 보인다(sqlLine).
//   · 데이터 탭이 되돌리는 동안(opts.locked())은 셀 편집·행 삭제를 받지 않는다 — 되돌린 데이터와 섞이지 않게.
//   · 테이블 목록·행 조회는 요청 번호로 늦게 온 앞 응답을 버린다(드롭다운을 바꾼 뒤 옛 표의 행이 새 표 이름 아래 그려지지 않게). 셀 저장·행
//     삭제는 지금 그리드에 그린 행의 테이블(gridTable)로 보낸다 — 드롭다운을 바꾼 뒤 새 행이 오기 전에 끝낸 편집도 엉뚱한 표를 고치지 않는다.
// EN: Advanced "Developer tools - edit data tables directly" card of the Data tab (with a warning) — table dropdown, paged grid
//     (50 rows), inline cell edit and logs-row delete over /api/db/browse/*. sql.js embeds browserCardHtml() and calls init();
//     refreshTables/currentTableName are exported for sql.js (reload after clearing the chat history, keep the table across a
//     page reload). Results go to the card's own status line; edits are refused while the Data tab restores a backup.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
import * as dirty from "../../dirty.js";
import { reloadLossLines, reloadPage, reloadState } from "../../reload.js";
import * as unsaved from "../../unsaved.js";
import { failure, lineHtml, say } from "./lines.js";
import { t, tMsg } from "../../i18n.js";

// 셀을 고치면 관리 서버 설정이 바뀌는 테이블 — 저장 뒤 페이지를 새로 읽어 폼을 맞춘다(D6)
const SETTINGS_TABLE = "serverSettings";
const LINE = "sql-dev";     // 이 카드의 결과 줄(lines.js)
const LOCKED_TEXT = "데이터를 되돌리는 중에는 고칠 수 없습니다 — 끝난 뒤 다시 해 보세요"; // loc-key

const PAGE_SIZE = 50;

let currentTable = "";      // 드롭다운에서 선택된 테이블 이름
let gridTable = "";         // 지금 그리드에 그린 행(columns·rows)의 테이블 — 셀 저장·행 삭제는 이 이름으로
let tablesSeq = 0;          // 테이블 목록 요청 번호 — 늦게 온 앞 응답은 버린다
let rowsSeq = 0;            // 행 조회 요청 번호 — 늦게 온 앞 응답(옛 표·옛 쪽)은 버린다
let columns = [];           // [{name, pk}] — /rows 응답의 컬럼 메타
let rows = [];              // 현재 페이지의 행 (원시 값 2차원 배열)
let total = 0;              // 테이블 전체 행 수
let offset = 0;             // 현재 페이지 시작 오프셋
let selectedPk = null;      // 선택 행의 PK 값 (없으면 null)
let editing = false;        // 편집 textarea 열림 여부 (동시 편집 방지)
let locked = () => false;   // 데이터 탭이 되돌리는 중인가 — init이 받는다

// ── 카드 마크업 (sql.js의 innerHTML 템플릿에 삽입된다) ───────────────────────
/** '개발자 도구 — 데이터 표 직접 편집' 카드 HTML(고급) — sql.js의 innerHTML 템플릿에 끼워 넣는다. */
export function browserCardHtml() {
  return `
    <div class="card" id="sql-dev-card" data-level="advanced">
      <h3>${t("개발자 도구 — 데이터 표 직접 편집")}</h3>
      <div class="card-note card-warn">${t("잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.")}</div>
      <div class="row">
        <div class="field"><label for="sqlb-table">${t("테이블")}</label>
          <select id="sqlb-table" data-user-text></select></div>
        <button id="sqlb-refresh">${t("새로고침")}</button>
        <button id="sqlb-delete" class="danger" disabled>${t("선택 행 삭제")}</button>
        <span class="spacer"></span>
        <button id="sqlb-prev" disabled>${t("이전")}</button>
        <span id="sqlb-range" class="muted">0 / 0</span>
        <button id="sqlb-next" disabled>${t("다음")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("셀 더블클릭으로 편집 (Enter 저장 · Shift+Enter 줄바꿈 · Esc 취소).")}
        ${t("키보드: Tab으로 칸 이동 · Enter 편집 · Space 행 선택.")}
        ${t("행 삭제는 logs 테이블만 됩니다 — 대화 기록 전체와 서버 설정은 위 '초기화' 카드에서 지우세요.")}
      </span></div>
      <div class="row"><div id="sqlb-grid" class="sqlb-grid grow"></div></div>
      ${lineHtml(LINE)}
    </div>`;
}

// ── 초기화 (sql.js init 끝에서 호출) ─────────────────────────────────────────
/** 카드 버튼·페이지 이동·테이블 change를 배선하고 테이블 목록을 조회한다(sql.js init에서). opts.locked() — 데이터 탭이 되돌리는 중인가. */
export function init(opts = {}) {
  if (typeof opts.locked === "function") locked = opts.locked;
  document.getElementById("sqlb-refresh").addEventListener("click", refreshTables);
  document.getElementById("sqlb-delete").addEventListener("click", onDeleteRow);
  document.getElementById("sqlb-prev").addEventListener("click", () => {
    loadRows(Math.max(0, offset - PAGE_SIZE));
  });
  document.getElementById("sqlb-next").addEventListener("click", () => {
    if (offset + PAGE_SIZE < total) loadRows(offset + PAGE_SIZE);
  });
  document.getElementById("sqlb-table").addEventListener("change", (ev) => {
    currentTable = ev.target.value;
    loadRows(0);
  });
  // 새로 읽기 전에 보던 테이블로 돌아온다(설정 셀 편집·초기화·복원 뒤) — 목록에 없으면 refreshTables가 첫 항목으로
  const back = reloadState();
  if (back && typeof back.sqlTable === "string") currentTable = back.sqlTable;
  refreshTables();
}

/** 지금 드롭다운에서 고른 테이블 이름(없으면 "") — sql.js가 새로 읽기 뒤 같은 테이블로 돌아오게 넘긴다. */
export function currentTableName() {
  return currentTable;
}

// ── 테이블 목록 ──────────────────────────────────────────────────────────────
/** GET /api/db/browse/tables로 드롭다운을 다시 채우고 첫 페이지를 읽는다. sql.js가 대화 기록을 지운 뒤에도 부른다(N2). 늦게 온 앞 응답은 버린다. */
export async function refreshTables() {
  const select = document.getElementById("sqlb-table");
  const seq = ++tablesSeq;
  try {
    const out = await api.get("/api/db/browse/tables");
    if (seq !== tablesSeq) return;
    if (!out.ok) {
      say(LINE, t("테이블 목록 조회 실패"), "log-error", [out.error ? tMsg(out, "error") : ""]);
      return;
    }
    const names = out.tables.map((tb) => tb.name);
    select.textContent = "";                    // option 전부 제거
    for (const tb of out.tables) {
      const opt = document.createElement("option");
      opt.value = tb.name;
      opt.textContent = t("{0} ({1}행)", tb.name, tb.rows);
      select.appendChild(opt);
    }
    // 기존 선택 유지 — 사라진 테이블이면 첫 항목으로
    if (!names.includes(currentTable)) currentTable = names[0] || "";
    select.value = currentTable;
    await loadRows(0);
  } catch (err) {
    if (seq !== tablesSeq) return;
    const [, tech] = failure(err, "");
    say(LINE, t("테이블 목록 조회 실패"), "log-error", tech);
  }
}

// ── 행 조회 (페이지 단위) ────────────────────────────────────────────────────
/** 현재 테이블의 한 페이지(50행)를 GET /api/db/browse/rows로 읽어 그린다. 빈 마지막 페이지면 한 페이지 뒤로. 늦게 온 앞 응답(드롭다운을
 *  바꾸기 전 표·이전 쪽)은 버린다 — 옛 표의 행이 새 표 이름 아래 그려지면 셀 저장이 엉뚱한 표로 간다. */
async function loadRows(newOffset) {
  const seq = ++rowsSeq;
  const table = currentTable;
  if (!table) {
    gridTable = "";
    columns = []; rows = []; total = 0; offset = 0;
    renderGrid();
    return;
  }
  try {
    const out = await api.get(
      `/api/db/browse/rows?table=${encodeURIComponent(table)}`
      + `&limit=${PAGE_SIZE}&offset=${newOffset}`);
    if (seq !== rowsSeq) return;
    if (!out.ok) {
      say(LINE, t("행 조회 실패"), "log-error", [out.error ? tMsg(out, "error") : ""]);
      return;
    }
    // 삭제 등으로 마지막 페이지가 통째로 사라졌으면 한 페이지 뒤로 물러난다
    if (out.rows.length === 0 && newOffset > 0 && out.total > 0) {
      return loadRows(Math.max(0, newOffset - PAGE_SIZE));
    }
    gridTable = table;
    columns = out.columns;
    rows = out.rows;
    total = out.total;
    offset = newOffset;
    selectedPk = null;                          // 페이지가 바뀌면 선택 해제
    renderGrid();
  } catch (err) {
    if (seq !== rowsSeq) return;
    const [, tech] = failure(err, "");
    say(LINE, t("행 조회 실패"), "log-error", tech);
  }
}

// ── 그리드 렌더 (전부 textContent) ───────────────────────────────────────────
/** PK 컬럼의 인덱스(없으면 -1). */
function pkIndex() {
  return columns.findIndex((c) => c.pk > 0);
}

/** 셀 표시 문자열 — null·undefined는 "NULL". */
function display(value) {
  return value === null || value === undefined ? "NULL" : String(value);
}

/** td에 값을 textContent·title로 넣는다. */
function paintCell(td, value) {
  td.textContent = display(value);
  td.title = display(value);                    // 말줄임된 긴 값은 title로 전체 표시
}

/** 그리드 표를 전부 다시 그린다(편집 중이던 textarea는 취소 처리). */
function renderGrid() {
  // 그리드를 다시 그리면 열려 있던 textarea는 DOM과 함께 파괴된다 — cancel()이
  // 불릴 기회가 없으므로 여기서 editing을 반드시 리셋한다. 안 하면 편집 중
  // 페이지 이동/새로고침 한 번에 세션 내내 더블클릭 편집이 조용히 죽는다.
  if (editing) {
    editing = false;
    say(LINE, t("그리드를 다시 그려 진행 중이던 셀 편집을 취소했습니다."), "log-warning");
  }
  const grid = document.getElementById("sqlb-grid");
  grid.textContent = "";
  updateControls();
  if (!columns.length) {
    const empty = document.createElement("span");
    empty.className = "muted";
    empty.textContent = t("표시할 테이블이 없습니다.");
    grid.appendChild(empty);
    return;
  }

  const table = document.createElement("table");
  const thead = document.createElement("thead");
  const headRow = document.createElement("tr");
  for (const c of columns) {
    const th = document.createElement("th");
    th.textContent = c.pk > 0 ? `${c.name} (PK)` : c.name;
    headRow.appendChild(th);
  }
  thead.appendChild(headRow);
  table.appendChild(thead);

  const tbody = document.createElement("tbody");
  const pkIdx = pkIndex();
  rows.forEach((row, rowIdx) => {
    const tr = document.createElement("tr");
    tr.addEventListener("click", () => selectRow(tr, row, pkIdx));
    row.forEach((value, colIdx) => {
      const td = document.createElement("td");
      paintCell(td, value);
      td.tabIndex = 0;                                     // 키보드로 칸을 옮겨 다닌다(보고서 U14)
      td.addEventListener("dblclick", () => beginEdit(td, rowIdx, colIdx));
      td.addEventListener("keydown", (ev) => {
        if (ev.target !== td) return;                      // 편집 중인 textarea의 키는 그쪽 처리기가 받는다
        if (ev.key === "Enter") { ev.preventDefault(); beginEdit(td, rowIdx, colIdx); }
        else if (ev.key === " ") { ev.preventDefault(); selectRow(tr, row, pkIdx); }
      });
      tr.appendChild(td);
    });
    tbody.appendChild(tr);
  });
  table.appendChild(tbody);
  grid.appendChild(table);
}

/** 페이지 범위 표시와 이전/다음/삭제 버튼 활성을 현재 상태로 맞춘다. 꺼지는 버튼에 포커스가 있었으면 테이블 드롭다운으로 옮긴다
 *  (마지막 쪽에서 [다음]·지운 뒤의 [선택 행 삭제] — body로 떨어지지 않게). */
function updateControls() {
  const focused = document.activeElement;
  const start = total === 0 ? 0 : offset + 1;
  const end = offset + rows.length;
  document.getElementById("sqlb-range").textContent = `${start}~${end} / ${total}`;
  document.getElementById("sqlb-prev").disabled = offset <= 0;
  document.getElementById("sqlb-next").disabled = offset + PAGE_SIZE >= total;
  document.getElementById("sqlb-delete").disabled =
    !(gridTable === "logs" && selectedPk !== null);
  if (focused && focused.disabled && ["sqlb-prev", "sqlb-next", "sqlb-delete"].includes(focused.id)) {
    document.getElementById("sqlb-table").focus();
  }
}

// ── 행 선택 ──────────────────────────────────────────────────────────────────
/** 행 클릭 — 선택 강조를 옮기고 selectedPk를 기억한다(편집 중엔 무시). */
function selectRow(tr, row, pkIdx) {
  if (editing) return;                          // 편집 중엔 선택을 바꾸지 않는다
  const prev = tr.parentElement.querySelector(".selected");
  if (prev) prev.classList.remove("selected");
  tr.classList.add("selected");
  selectedPk = pkIdx >= 0 ? row[pkIdx] : null;
  updateControls();
}

// ── 셀 인라인 편집 ───────────────────────────────────────────────────────────
/** 셀 더블클릭 — textarea 인라인 편집을 연다(되돌리는 중·PK 없음·PK 컬럼·동시 편집은 거부). */
function beginEdit(td, rowIdx, colIdx) {
  if (locked()) {
    say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
    return;
  }
  if (editing) {
    // renderGrid가 editing을 리셋하므로 여기 걸리는 건 진짜 동시 편집 시도뿐
    say(LINE, t("다른 셀을 편집 중입니다 — 저장(Enter)하거나 취소(Esc)한 뒤 시도하세요."), "log-warning", [], { log: false });
    return;
  }
  const pkIdx = pkIndex();
  if (pkIdx < 0) {
    say(LINE, t("PK가 없는 테이블은 편집할 수 없습니다."), "log-warning", [], { log: false });
    return;
  }
  if (columns[colIdx].pk > 0) {
    say(LINE, t("PK 컬럼은 편집할 수 없습니다."), "log-warning", [], { log: false });
    return;
  }
  editing = true;
  const original = rows[rowIdx][colIdx];
  const ta = document.createElement("textarea");
  ta.value = original === null || original === undefined ? "" : String(original);
  ta.rows = 3;
  ta.setAttribute("aria-label", t("{0} 편집 — Enter 저장 · Esc 취소", `${gridTable}.${columns[colIdx].name}`));
  td.textContent = "";
  td.appendChild(ta);
  ta.focus();

  /** 편집 취소 — 원래 값으로 셀을 되돌리고 키보드 초점을 그 칸에 돌려준다. */
  const cancel = () => {
    editing = false;
    paintCell(td, original);
    td.focus();
  };
  let saving = false;                                // 저장 요청이 도는 중 — 그동안의 Enter·Esc는 받지 않는다(같은 저장을 또 보내거나 되돌리지 않게)
  ta.addEventListener("keydown", async (ev) => {
    if (saving) {
      if (ev.key === "Enter" || ev.key === "Escape") ev.preventDefault();
      return;
    }
    if (ev.key === "Escape") { cancel(); return; }
    if (ev.key !== "Enter" || ev.shiftKey) return;   // Shift+Enter는 줄바꿈
    ev.preventDefault();
    if (locked()) {                                   // 편집을 연 뒤 되돌리기가 시작됐다 — 저장하지 않고 원래 값으로
      cancel();
      say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
      return;
    }
    // 설정 칸은 저장 뒤 페이지를 새로 읽는다 — 미적용 폼 변경·저장하지 않은 입력이 있으면 사라지므로 먼저 묻는다(취소하면 편집 계속)
    if (gridTable === SETTINGS_TABLE && (dirty.isDirty() || unsaved.any())) {
      if (!(await confirmDialog(settingsCellDialog()))) {
        ta.focus();
        return;
      }
      // 창이 열린 동안 표를 다시 읽었거나(다른 표·데이터 탭의 지우기 — 이 칸이 사라진다) 되돌리기가 시작됐으면 이 편집은 옛 칸이다
      if (!ta.isConnected || gridTable !== SETTINGS_TABLE || locked()) {
        if (ta.isConnected) cancel();
        say(LINE, t("묻는 사이 표가 바뀌어 저장하지 않았습니다 — 칸을 다시 골라 고치세요"), "log-warning", [], { log: false });
        return;
      }
    }
    // 저장 중 재입력 방지 — disabled가 아니라 읽기 전용(+aria-busy): 포커스를 든 칸이 disabled가 되면 포커스가 body로 떨어져 저장이 실패해
    // 칸이 되돌아갈 때까지 키보드 사용자가 길을 잃는다. 저장이 끝나면(성공·실패 모두 칸을 다시 그리지만, 그대로 남는 경우를 위해) 푼다
    saving = true;
    ta.readOnly = true;
    ta.setAttribute("aria-busy", "true");
    try {
      await saveCell(td, rowIdx, colIdx, ta.value, cancel);
    } finally {
      saving = false;
      ta.readOnly = false;
      ta.removeAttribute("aria-busy");
    }
  });
}

/** serverSettings 칸 저장 창(적용하지 않은 변경이나 저장하지 않은 입력이 있을 때) — 저장하면 페이지를 새로 읽고 그것이 사라진다는 것(reload.js
 *  reloadLossLines — 있는 것만, 입력은 이름까지). 저장해도 그것을 잃으므로 빨강. */
function settingsCellDialog() {
  return {
    title: t("이 칸을 저장할까요?"),
    items: [t("이 칸을 저장하면 페이지를 새로 읽어 저장된 설정을 다시 불러옵니다."),
            ...reloadLossLines()],
    confirm: t("저장"),
    danger: true,
  };
}

/** POST /api/db/browse/update로 셀 값을 저장한다 — 이 편집을 연 그리드의 테이블(gridTable)·행·열로 보낸다. 실패하면 cancel로 원복.
 *  저장하는 동안 그리드를 다시 그렸으면(다른 표·다른 쪽 — 새 행은 서버에서 막 읽었다) 옛 칸은 고쳐 그리지 않는다. */
async function saveCell(td, rowIdx, colIdx, value, cancel) {
  const table = gridTable;
  const shown = rows;
  const column = columns[colIdx].name;
  const name = `${table}.${column}`;
  try {
    const out = await api.post("/api/db/browse/update", {
      table,
      pk: shown[rowIdx][pkIndex()],
      column,
      value,
    });
    if (out && out.ok) {
      if (rows === shown) {
        rows[rowIdx][colIdx] = value;
        editing = false;
        paintCell(td, value);
        td.focus();                                  // 키보드로 이어서 다른 칸을 고칠 수 있게
      }
      const saved = t("저장됨: {0}", name) + (out.hint ? ` — ${tMsg(out, "hint")}` : "");
      if (table === SETTINGS_TABLE) {
        // 관리 서버 설정이 바뀌었다 — 모든 탭 폼을 새 값으로 다시 채운다(옛 폼으로 적용하면 이 칸이 덮인다, D6)
        reloadPage({ tab: "sql", sqlTable: table, notice: saved, sqlLine: LINE });
        return;
      }
      say(LINE, saved, "log-success");
    } else {
      cancel();                                      // 실패 시 원복
      say(LINE, t("{0} 저장 실패", name), "log-error", [(out && out.error) ? tMsg(out, "error") : ""]);
    }
  } catch (err) {
    cancel();
    const [, tech] = failure(err, "");
    say(LINE, t("{0} 저장 실패", name), "log-error", tech);
  }
}

// ── 선택 행 삭제 (logs 전용) ─────────────────────────────────────────────────
/** [선택 행 삭제] 창 — 지워지는 행(logs 표의 대화 한 줄 — 번호)과 되돌릴 수 없다는 것. */
function deleteRowDialog(pk) {
  return {
    title: t("고른 행을 지울까요?"),
    items: [t("logs 표에서 {0}번 행(대화 한 줄)을 지웁니다.", pk), t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/** [선택 행 삭제] — logs 테이블만, 창으로 물은 뒤 POST /api/db/browse/delete-row. 누른 버튼은 바쁨 표시(포커스가 남는다). */
async function onDeleteRow() {
  const button = document.getElementById("sqlb-delete");
  if (selectedPk === null || gridTable !== "logs" || isBusy(button)) return;
  if (locked()) {
    say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
    return;
  }
  const pk = selectedPk;
  if (!(await confirmDialog(deleteRowDialog(pk)))) return;
  // 창이 열린 동안 표를 다시 읽어 고른 행이 바뀌었거나(선택이 풀린다) 되돌리기가 시작됐으면 지우지 않는다
  if (selectedPk !== pk || gridTable !== "logs" || locked()) {
    say(LINE, t("묻는 사이 표가 바뀌어 지우지 않았습니다 — 행을 다시 고르세요"), "log-warning", [], { log: false });
    return;
  }

  setBusy(button, true);                             // 요청 중 중복 클릭 방지
  try {
    const out = await api.post("/api/db/browse/delete-row",
                               { table: gridTable, pk: selectedPk });
    if (out && out.ok) {
      say(LINE, t("행 삭제 완료: logs pk={0}", selectedPk), "log-success");
      selectedPk = null;
      await refreshTables();                         // 드롭다운 행 수 + 그리드 갱신
    } else {
      say(LINE, t("행 삭제 실패"), "log-error", [(out && out.error) ? tMsg(out, "error") : ""]);
    }
  } catch (err) {
    const [, tech] = failure(err, "");
    say(LINE, t("행 삭제 실패"), "log-error", tech);
  } finally {
    setBusy(button, false);
    updateControls();                                // 선택 상태 기준으로 재계산
  }
}
