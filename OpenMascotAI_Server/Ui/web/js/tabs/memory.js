// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭 — 항목별 사실 기억(스펙 2026-09-03 §10).
//   · 카드 1: 장기기억 사용 토글(설정 적용 시 MEMORY_ENABLE로 저장 — TTS/필터 탭에서 이사) + 현황 + 로그 영역
//   · 카드 2: 목록 표(분류·내용·상태·출처·갱신) — 행별 [수정](인라인)·[삭제], 추가 폼, [기억 전체 초기화](confirm 2중)
//   · 상태: 직접 작성(user) / 노출 중(프롬프트에 들어감) / 윈도우 안(숨김 — 출처 대화 원문이 아직 히스토리에 있음)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단, sql/browser.js 관례)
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

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 인라인 편집 중인 사실 id (없으면 null)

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

function categoryOptions(selected) {
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === selected ? " selected" : ""}>${l}</option>`).join("");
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
        <button id="mem-clear" class="danger">기억 전체 초기화</button>
      </div>
      <div class="row"><span class="muted">
        대화가 끝날 때마다 사용자의 인적사항·취향·관계·약속·사건을 항목으로 뽑아 저장합니다.
        출처 대화가 아직 히스토리 창 안에 있으면 "윈도우 안(숨김)", 밀려나면 "노출 중"으로 프롬프트에 들어갑니다.
        직접 작성·편집한 항목은 로그 삭제와 무관하게 남습니다. 사용 여부는 [설정 적용]으로 저장됩니다.
      </span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:72px"></div></div>
    </div>

    <div class="card">
      <h3>기억 목록</h3>
      <div class="row">
        <div class="field"><label>분류</label>
          <select id="mem-add-category">${categoryOptions("other")}</select></div>
        <input type="text" id="mem-add-content" class="grow" maxlength="120"
               placeholder="예: 사용자는 고양이 모카를 키운다">
        <button id="mem-add" class="accent">추가</button>
      </div>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
    </div>`;

  document.getElementById("mem-refresh").addEventListener("click", refresh);
  document.getElementById("mem-clear").addEventListener("click", onClear);
  document.getElementById("mem-add").addEventListener("click", onAdd);
  document.getElementById("mem-add-content").addEventListener("keydown", (ev) => {
    if (ev.key === "Enter") onAdd();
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
async function refresh() {
  try {
    const out = await api.get("/api/memory/facts");
    if (!out.ok) {
      log(`기억 조회 실패: ${out.error || "알 수 없는 오류"}`, "log-error");
      return;
    }
    facts = out.facts || [];
    document.getElementById("mem-stats").textContent =
      `기억 ${out.count} / ${out.max}건 · 윈도우 경계 log ${out.window_start_log_id} · 추출 log ${out.last_fact_log_id}까지`;
    renderGrid();
  } catch (err) {
    log(`기억 조회 요청 실패: ${err.message}`, "log-error");
  }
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
}

function viewRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  cell(tr, LABEL[f.category] || f.category);
  cell(tr, f.content, f.content);
  cell(tr, statusOf(f));
  const sources = f.sources || [];
  cell(tr, sources.length ? `log ${sources.join(", ")}` : "—");
  cell(tr, f.updated_at || "");
  const td = tr.insertCell();
  const edit = document.createElement("button");
  edit.textContent = "수정";
  edit.addEventListener("click", () => { editingId = f.id; renderGrid(); });
  const del = document.createElement("button");
  del.textContent = "삭제";
  del.className = "danger";
  del.addEventListener("click", () => onDelete(f));
  td.append(edit, " ", del);
  return tr;
}

function editRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  tr.insertCell().appendChild(sel);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  const tdContent = tr.insertCell();
  tdContent.colSpan = 4;
  tdContent.appendChild(input);
  const td = tr.insertCell();
  const save = document.createElement("button");
  save.textContent = "저장";
  save.className = "accent";
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value));
  const cancel = document.createElement("button");
  cancel.textContent = "취소";
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter") onSave(f.id, input.value, sel.value);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
async function onAdd() {
  const input = document.getElementById("mem-add-content");
  const content = input.value.trim();
  const category = document.getElementById("mem-add-category").value;
  if (!content) return;
  try {
    const out = await api.post("/api/memory/facts", { content, category });
    if (!out.ok) { log(`기억 추가 실패: ${out.error}`, "log-error"); return; }
    input.value = "";
    log(`기억 추가: #${out.id} (${LABEL[category]}) ${content}`, "log-success");
    await refresh();
  } catch (err) {
    log(`기억 추가 요청 실패: ${err.message}`, "log-error");
  }
}

async function onSave(id, content, category) {
  try {
    const out = await api.put(`/api/memory/facts/${id}`, { content: content.trim(), category });
    if (!out.ok) { log(`기억 수정 실패: ${out.error}`, "log-error"); return; }
    editingId = null;
    log(`기억 수정: #${id} → 직접 작성으로 전환`, "log-success");
    await refresh();
  } catch (err) {
    log(`기억 수정 요청 실패: ${err.message}`, "log-error");
  }
}

async function onDelete(f) {
  if (!confirm(`기억 #${f.id}을(를) 삭제할까요?\n${f.content}`)) return;
  try {
    const out = await api.del(`/api/memory/facts/${f.id}`);
    if (!out.ok) { log(`기억 삭제 실패: ${out.error}`, "log-error"); return; }
    log(`기억 삭제: #${f.id}`, "log-warning");
    await refresh();
  } catch (err) {
    log(`기억 삭제 요청 실패: ${err.message}`, "log-error");
  }
}

async function onClear() {
  if (!confirm("기억을 전부 지울까요? 직접 작성한 항목도 함께 사라집니다.")) return;
  if (!confirm("정말로 초기화합니다. 되돌릴 수 없습니다.")) return;
  try {
    const out = await api.post("/api/memory/clear");
    if (!out.ok) { log(`기억 초기화 실패: ${out.error}`, "log-error"); return; }
    log(`기억 전체 초기화: ${out.deleted}건 삭제`, "log-warning");
    await refresh();
  } catch (err) {
    log(`기억 초기화 요청 실패: ${err.message}`, "log-error");
  }
}
