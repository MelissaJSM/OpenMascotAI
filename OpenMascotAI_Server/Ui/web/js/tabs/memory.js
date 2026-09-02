// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭 — 항목별 사실 기억(스펙 2026-09-03 §10).
//   · 카드 1: 장기기억 사용 토글(설정 적용 시 MEMORY_ENABLE로 저장 — TTS/필터 탭에서 이사) + 현황 + 로그 영역
//             + 직접 남기는 기억(사용자 메모, 스펙 2026-09-03 user-note §6) — textarea·글자 수·[메모 저장]
//   · 카드 2: 목록 표(분류·내용·상태·출처·갱신) — 행별 [수정](인라인)·[삭제], 추가 폼
//   · 초기화는 범위별 두 버튼(카드 1 툴바): [추출된 기억 초기화](confirm 1중) / [직접 작성 항목 초기화](confirm 2중)
//     — 각각 그 범위만 지우고 메모는 건드리지 않는다. 전체 삭제 경로는 없다
//   · 상태: 직접 작성(user) / 노출 중(프롬프트에 들어감) / 윈도우 안(숨김 — 출처 대화 원문이 아직 히스토리에 있음)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단, sql/browser.js 관례)
//   · 요청은 busy 플래그로 직렬화하고 진행 중인 버튼은 잠근다 — 더블클릭·IME 조합 Enter 이중 발화 방지
//   · 편집 중(editingId)에는 새로고침·다른 행 수정·삭제를 막는다 — 입력 중인 내용이 렌더로 날아가지 않게
//   · 메모는 사실 편집 뒤 refresh()마다 다시 읽지만, 저장 안 한 변경(noteLoaded와 다름)이 있으면 덮어쓰지 않는다
//   · 편집은 메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 매 턴 DB를 읽는다)
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { appendLog } from "./monitoring.js";
import { radioHtml, getRadio, setRadio, truthy } from "./ttsfilter/util.js";

// 서버 memory.FACT_CATEGORIES·FACT_CATEGORY_LABELS와 같은 순서·라벨
const CATEGORIES = [
  ["profile", "인적사항"], ["preference", "취향"], ["relationship", "관계"],
  ["plan", "약속·일정"], ["event", "사건"], ["other", "기타"],
];
const LABEL = Object.fromEntries(CATEGORIES);
const EDITING_WARN = "편집 중인 항목이 있습니다 — 먼저 저장 또는 취소하세요";

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 인라인 편집 중인 사실 id (없으면 null)
let busy = false;        // 요청 진행 중 — 재진입(더블클릭·Enter 반복) 차단
let noteMax = 2000;      // 사용자 메모 최대 글자 수 — GET /api/memory/note의 max_chars로 갱신
let noteLoaded = "";     // 마지막으로 서버에서 읽어 textarea에 넣은 값 — 타이핑 중(dirty) 판정 기준

function tabLog(message, css) {
  const pane = document.getElementById("mem-log");
  if (!pane) return;
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}

function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  tabLog(message, css);
}

// 고정 목록(CATEGORIES)만으로 option을 만든다 — 서버 문자열은 들어오지 않는다.
// selected가 목록 밖이면 "other"를 고른다(서버가 모르는 분류를 돌려줘도 빈 select가 되지 않게).
function categoryOptions(selected) {
  const pick = LABEL[selected] ? selected : "other";
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === pick ? " selected" : ""}>${l}</option>`).join("");
}

// 요청 1건을 busy로 감싼다 — 진행 중이면 무시, 버튼은 끝날 때까지 잠근다.
// (버튼이 렌더로 교체돼 떨어져 나가도 복구는 무해하다)
async function withBusy(button, fn) {
  if (busy) return;
  busy = true;
  if (button) button.disabled = true;
  try {
    await fn();
  } finally {
    busy = false;
    if (button) button.disabled = false;
  }
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(_state) {
  document.getElementById("tab-memory").innerHTML = `
    <div class="card">
      <h3>장기기억 (사실 기억)</h3>
      <div class="row">
        <fieldset><legend>장기기억 사용</legend>
          ${radioHtml("mem-enable", "네", "yes", true)}
          ${radioHtml("mem-enable", "아니오", "no", false)}
        </fieldset>
        <span id="mem-stats" class="muted">기억 0 / 0건</span>
        <span class="spacer"></span>
        <button id="mem-refresh">새로고침</button>
        <button id="mem-clear-extracted" class="danger">추출된 기억 초기화</button>
        <button id="mem-clear-user" class="danger">직접 작성 항목 초기화</button>
      </div>
      <div class="row">
        <div class="field col grow">
          <label for="mem-note">직접 남기는 기억</label>
          <textarea id="mem-note" rows="6" maxlength="2000" aria-describedby="mem-note-count"
                    placeholder="예: 사용자의 고양이 이름은 복실이다. 다음달 3일에 이사한다."></textarea>
        </div>
      </div>
      <div class="row">
        <span id="mem-note-count" class="muted">0 / 2000</span>
        <span class="spacer"></span>
        <button id="mem-note-save" class="accent">메모 저장</button>
      </div>
      <div class="row"><span class="muted">
        사용자에 관한 사실만 적으세요(이름·가족·반려동물·일정 등). 캐릭터의 말투·행동 지시는 캐릭터 탭의 컨셉에 적습니다.
        이 메모는 로그 삭제·기억 초기화와 무관하게, 장기기억이 켜져 있으면 항상 프롬프트에 원문 그대로 들어갑니다.
      </span></div>
      <div class="row"><span class="muted">
        대화가 끝날 때마다 사용자의 인적사항·취향·관계·약속·사건을 항목으로 뽑아 저장합니다.
        출처 대화가 아직 히스토리 창 안에 있으면 "윈도우 안(숨김)", 밀려나면 "노출 중"으로 프롬프트에 들어갑니다.
        직접 작성·편집한 항목은 로그 삭제와 무관하게 남습니다. 초기화 버튼은 각각 추출된 항목·직접 작성 항목만 지우며
        메모는 건드리지 않습니다(메모는 빈 상태로 저장해 지웁니다). 사용 여부는 [설정 적용]으로 저장됩니다.
      </span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:72px"></div></div>
    </div>

    <div class="card">
      <h3>기억 목록</h3>
      <div class="row">
        <div class="field"><label>분류</label>
          <select id="mem-add-category">${categoryOptions("other")}</select></div>
        <input type="text" id="mem-add-content" class="grow" maxlength="120" aria-label="새 기억 내용"
               placeholder="예: 사용자는 고양이 모카를 키운다">
        <button id="mem-add" class="accent">추가</button>
      </div>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
    </div>`;

  document.getElementById("mem-refresh").addEventListener("click", onRefresh);
  document.getElementById("mem-clear-extracted").addEventListener("click", onClearExtracted);
  document.getElementById("mem-clear-user").addEventListener("click", onClearUser);
  document.getElementById("mem-add").addEventListener("click", onAdd);
  document.getElementById("mem-note").addEventListener("input", updateNoteCount);
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
  document.getElementById("mem-add-content").addEventListener("keydown", (ev) => {
    // 한글 IME 조합 확정 Enter(isComposing)는 무시 — 확정 후 두 번째 Enter만 추가로 친다
    if (ev.key === "Enter" && !ev.isComposing) onAdd();
  });
  refresh();
}

// ── 모듈 계약 (main.js) — 키가 있을 때만 반영 ────────────────────────────────
export function applyConfig(data) {
  if (!data) return;
  if (data.MEMORY_ENABLE !== undefined && data.MEMORY_ENABLE !== null) {
    setRadio("mem-enable", truthy(data.MEMORY_ENABLE));
  }
}

export function collectConfig() {
  return { MEMORY_ENABLE: getRadio("mem-enable") };
}

// ── 조회·렌더 ────────────────────────────────────────────────────────────────
// 내부 조회 — 편집 동작 뒤에 부르므로 busy를 잡지 않는다(호출자의 busy 안에서 돈다).
async function refresh() {
  const stats = document.getElementById("mem-stats");
  try {
    const out = await api.get("/api/memory/facts");
    if (!out.ok) {
      stats.textContent = "조회 실패 — 서버 로그 확인";
      log(`기억 조회 실패: ${out.error || "알 수 없는 오류"}`, "log-error");
      return;
    }
    facts = out.facts || [];
    stats.textContent =
      `기억 ${out.count ?? facts.length} / ${out.max ?? "-"}건 · 윈도우 경계 log ${out.window_start_log_id ?? "-"}` +
      ` · 추출 log ${out.last_fact_log_id ?? "-"}까지` +
      (out.enabled === false ? " · 장기기억 꺼짐(설정 적용 전)" : "");
    renderGrid();
  } catch (err) {
    stats.textContent = "조회 실패 — 서버 로그 확인";
    log(`기억 조회 요청 실패: ${err.message}`, "log-error");
  } finally {
    await loadNote();     // 사실 조회 성공·실패와 무관하게 메모는 따로 읽는다
  }
}

// ── 직접 남기는 기억(사용자 메모) ────────────────────────────────────────────
// 값은 textarea.value로만 읽고 쓴다 — 서버 문자열을 HTML로 해석하지 않는다.
function updateNoteCount() {
  const note = document.getElementById("mem-note");
  const count = document.getElementById("mem-note-count");
  if (!note || !count) return;
  count.textContent = `${note.value.length} / ${noteMax}`;
}

async function loadNote() {
  const note = document.getElementById("mem-note");
  if (!note) return;
  try {
    const out = await api.get("/api/memory/note");
    if (!out.ok) { log(`메모 조회 실패: ${out.error || "알 수 없는 오류"}`, "log-error"); return; }
    noteMax = out.max_chars ?? noteMax;
    note.maxLength = noteMax;
    // dirty 가드 — 사실 편집(추가·수정·삭제·초기화·새로고침) 뒤에도 refresh()가 여기로 오므로,
    // 타이핑 중인 메모를 서버 값으로 덮어쓰지 않는다(한도만 갱신)
    if (note.value !== noteLoaded) {
      updateNoteCount();
      log("메모에 저장하지 않은 변경이 있어 서버 값으로 덮어쓰지 않았습니다", "log-warning");
      return;
    }
    note.value = out.note || "";
    noteLoaded = note.value;
    updateNoteCount();
  } catch (err) {
    log(`메모 조회 요청 실패: ${err.message}`, "log-error");
  }
}

async function saveNote() {
  const note = document.getElementById("mem-note");
  try {
    const out = await api.put("/api/memory/note", { note: note.value });
    if (!out.ok) { log(`메모 저장 실패: ${out.error}`, "log-error"); return; }
    log(`메모 저장 (${out.length}자)`, "log-success");
    noteLoaded = note.value;   // 저장한 값을 기준으로 삼아야 loadNote()가 dirty로 보지 않는다
    await loadNote();          // 서버 strip·정규화 결과를 되읽는다
  } catch (err) {
    log(`메모 저장 요청 실패: ${err.message}`, "log-error");
  }
}

function onSaveNote() {
  return withBusy(document.getElementById("mem-note-save"), saveNote);
}

// [새로고침] — 편집 중이면 입력이 날아가므로 막는다
function onRefresh() {
  if (editingId !== null) { log(EDITING_WARN, "log-warning"); return; }
  return withBusy(document.getElementById("mem-refresh"), refresh);
}

function statusOf(f) {
  if (f.origin === "user") return "직접 작성";
  return f.visible ? "노출 중" : "윈도우 안(숨김)";
}

function cell(tr, text, title) {
  const td = tr.insertCell();
  td.textContent = text;
  if (title) td.title = title;
  return td;
}

function renderGrid() {
  const grid = document.getElementById("mem-grid");
  grid.textContent = "";
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const h of ["#", "분류", "내용", "상태", "출처", "갱신", "작업"]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (facts.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 7;
    td.className = "muted";
    td.textContent = "저장된 기억이 없습니다.";
  }
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f) : viewRow(f));
  grid.appendChild(table);
  // 편집 중이던 항목이 목록에서 사라졌으면(삭제·초기화·다른 클라이언트) 편집 상태를 정리한다
  if (editingId !== null && !facts.some((f) => f.id === editingId)) editingId = null;
  // 편집 행이 있으면 입력칸에 포커스 — 렌더 직후에는 레이아웃이 안 끝났을 수 있어 다음 프레임에
  if (editingId !== null) {
    requestAnimationFrame(() => grid.querySelector('input[type="text"]')?.focus());
  }
}

function viewRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  cell(tr, LABEL[f.category] || f.category);
  cell(tr, f.content, f.content);
  cell(tr, statusOf(f));
  const sources = f.sources || [];
  const sourceText = sources.length ? `log ${sources.join(", ")}` : "—";
  cell(tr, sourceText, sources.length ? sourceText : "출처 대화 없음(직접 작성)");
  cell(tr, f.updated_at || "");
  const td = tr.insertCell();
  const edit = document.createElement("button");
  edit.textContent = "수정";
  edit.setAttribute("aria-label", `#${f.id} 수정`);
  edit.addEventListener("click", () => {
    if (editingId !== null) { log(EDITING_WARN, "log-warning"); return; }
    editingId = f.id;
    renderGrid();
  });
  const del = document.createElement("button");
  del.textContent = "삭제";
  del.className = "danger";
  del.setAttribute("aria-label", `#${f.id} 삭제`);
  del.disabled = editingId !== null;       // 편집 중엔 다른 행 삭제 금지(행 밀림으로 편집 내용 유실 방지)
  del.addEventListener("click", () => onDelete(f, del));
  td.append(edit, " ", del);
  return tr;
}

function editRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  sel.setAttribute("aria-label", `#${f.id} 분류`);
  tr.insertCell().appendChild(sel);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  input.setAttribute("aria-label", `#${f.id} 내용`);
  const tdContent = tr.insertCell();
  tdContent.colSpan = 4;
  tdContent.appendChild(input);
  const td = tr.insertCell();
  const save = document.createElement("button");
  save.textContent = "저장";
  save.className = "accent";
  save.setAttribute("aria-label", `#${f.id} 저장`);
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value, save));
  const cancel = document.createElement("button");
  cancel.textContent = "취소";
  cancel.setAttribute("aria-label", `#${f.id} 편집 취소`);
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter" && !ev.isComposing) onSave(f.id, input.value, sel.value, save);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
function onAdd() {
  return withBusy(document.getElementById("mem-add"), async () => {
    const input = document.getElementById("mem-add-content");
    const content = input.value.trim();
    const category = document.getElementById("mem-add-category").value;
    if (!content) return;
    try {
      const out = await api.post("/api/memory/facts", { content, category });
      if (!out.ok) { log(`기억 추가 실패: ${out.error}`, "log-error"); return; }
      input.value = "";
      log(`기억 추가: #${out.id} (${LABEL[category]}) ${out.content ?? content}`, "log-success");
      await refresh();
    } catch (err) {
      log(`기억 추가 요청 실패: ${err.message}`, "log-error");
    }
  });
}

function onSave(id, content, category, button) {
  return withBusy(button, async () => {
    const cleaned = content.trim();
    if (!cleaned) { log(`기억 #${id} 수정: 내용이 비어 있습니다 — 저장하지 않음`, "log-warning"); return; }
    try {
      const out = await api.put(`/api/memory/facts/${id}`, { content: cleaned, category });
      if (!out.ok) { log(`기억 수정 실패: ${out.error}`, "log-error"); return; }
      editingId = null;
      log(`기억 수정: #${id} → 직접 작성으로 전환: ${out.content ?? cleaned}`, "log-success");
      await refresh();
    } catch (err) {
      log(`기억 수정 요청 실패: ${err.message}`, "log-error");
    }
  });
}

function onDelete(f, button) {
  return withBusy(button, async () => {
    if (!confirm(`기억 #${f.id}을(를) 삭제할까요?\n${f.content}`)) return;
    try {
      const out = await api.del(`/api/memory/facts/${f.id}`);
      if (!out.ok) { log(`기억 삭제 실패: ${out.error}`, "log-error"); return; }
      log(`기억 삭제: #${f.id}`, "log-warning");
      await refresh();
    } catch (err) {
      log(`기억 삭제 요청 실패: ${err.message}`, "log-error");
    }
  });
}

// 범위별 초기화 공통 — body({scope})를 서버에 넘기고, 성공 시 편집 상태를 풀고 다시 읽는다
async function clearScope(body, label) {
  try {
    const out = await api.post("/api/memory/clear", body);
    if (!out.ok) { log(`${label} 실패: ${out.error}`, "log-error"); return; }
    editingId = null;
    log(`${label}: ${out.deleted}건 삭제`, "log-warning");
    await refresh();
  } catch (err) {
    log(`${label} 요청 실패: ${err.message}`, "log-error");
  }
}

function onClearExtracted() {
  if (editingId !== null) { log(EDITING_WARN, "log-warning"); return; }
  return withBusy(document.getElementById("mem-clear-extracted"), async () => {
    if (!confirm("자동 추출된 기억을 모두 지울까요? 직접 작성·편집한 항목과 위의 메모는 남습니다.")) return;
    await clearScope({ scope: "extracted" }, "추출된 기억 초기화");
  });
}

function onClearUser() {
  if (editingId !== null) { log(EDITING_WARN, "log-warning"); return; }
  return withBusy(document.getElementById("mem-clear-user"), async () => {
    const n = facts.filter((f) => f.origin === "user").length;
    if (n === 0) { log("직접 작성 항목이 없습니다"); return; }
    if (!confirm(`직접 작성·편집한 항목 ${n}건을 지울까요? 위의 메모는 남습니다.`)) return;
    if (!confirm("정말로 지웁니다. 되돌릴 수 없습니다.")) return;
    await clearScope({ scope: "user" }, "직접 작성 항목 초기화");
  });
}
