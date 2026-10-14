// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭 — 항목별 사실 기억(스펙 2026-09-03 §10).
//   · 카드 1: 장기기억 사용 토글(설정 적용 시 MEMORY_ENABLE로 저장 — TTS/필터 탭에서 이사) + 현황 + 로그 영역
//             + 직접 남기는 기억(사용자 메모, 스펙 2026-09-03 user-note §6) — textarea·글자 수·[메모 저장]
//   · 카드 2: "대화 세션"(스펙 2026-10-08 §7) — 표(제목·마지막 활동·건수·상태 "현재") + 행별 [전환][이름][삭제] + [새 대화 시작][목록 새로고침].
//     GET/POST /api/sessions, POST /api/sessions/{id}/switch, PUT/DELETE /api/sessions/{id}. 이름은 prompt()(원제목 기본값 — 제목 없는 세션은 빈 칸,
//     취소·빈 값·그대로면 무시), 삭제는 confirm() 한 번("이 대화와 거기서 추출한 기억이 지워집니다"). 전환·새로·삭제 뒤 refresh()(기억 상태가 바뀐다).
//     편집 중이면 막는다. [새 대화 시작]은 새 세션을 연다(빈 세션이면 재사용 — created=false 안내). 기억(사실·메모)은 세션과 무관하게 공통.
//   · 카드 3: 목록 표(분류·내용·상태·출처·갱신) — 행별 [수정](인라인)·[삭제]
//     (손으로 새 항목을 넣는 추가 폼은 2026-09-07에 제거 — 직접 기억시킬 내용은 카드 1의 메모가 맡는다.
//      수정으로 '직접 작성'이 된 항목은 그대로 남는다)
//   · 초기화는 범위별 두 버튼(카드 1 툴바): [추출된 기억 초기화](confirm 1중) / [직접 작성 항목 초기화](confirm 2중)
//     — 각각 그 범위만 지우고 메모는 건드리지 않는다. 전체 삭제 경로는 없다
//   · 상태: 직접 작성(user) / 노출 중(프롬프트에 들어감) / 윈도우 안(숨김 — 출처 대화 원문이 아직 히스토리에 있음)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단, sql/browser.js 관례)
//   · 요청은 busy 플래그로 직렬화하고 진행 중인 버튼은 잠근다 — 더블클릭·IME 조합 Enter 이중 발화 방지
//   · 편집 중(editingId)에는 새로고침·다른 행 수정·삭제를 막는다 — 입력 중인 내용이 렌더로 날아가지 않게
//   · 메모는 사실 편집 뒤 refresh()마다 다시 읽지만, 저장 안 한 변경(noteLoaded와 다름)이 있으면 덮어쓰지 않는다
//   · 편집은 메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 매 턴 DB를 읽는다)
//   · DB 탭이 대화 로그를 초기화하면(window 이벤트 oma:db-changed) 목록을 다시 읽는다 — 옛 행이 남지 않게(보고서 N2)
// EN: Memory tab — long-term memory toggle, user note textarea, a "Conversation sessions" card (list, new, switch, rename,
//     delete over /api/sessions) and the per-fact table (inline edit/delete, scoped clears) over /api/memory/*.
//     main.js calls init/applyConfig/collectConfig.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import { radioHtml, getRadio, setRadio, truthy } from "./ttsfilter/util.js";
import { t, tErr, tMsg } from "../i18n.js";

// 서버 memory.FACT_CATEGORIES·FACT_CATEGORY_LABELS와 같은 순서·라벨. 라벨·안내 상수는 원문 키 — 그릴 때 t()
const CATEGORIES = [
  ["profile", "인적사항"], ["preference", "취향"], ["relationship", "관계"], // loc-key
  ["plan", "약속·일정"], ["event", "사건"], ["other", "기타"], // loc-key
];
const LABEL = Object.fromEntries(CATEGORIES);
const EDITING_WARN = "편집 중인 항목이 있습니다 — 먼저 저장 또는 취소하세요"; // loc-key

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 인라인 편집 중인 사실 id (없으면 null)
let busy = false;        // 요청 진행 중 — 재진입(더블클릭·Enter 반복) 차단
let noteMax = 2000;      // 사용자 메모 최대 글자 수 — GET /api/memory/note의 max_chars로 갱신
let noteLoaded = "";     // 마지막으로 서버에서 읽어 textarea에 넣은 값 — 타이핑 중(dirty) 판정 기준
let sessions = [];        // GET /api/sessions 응답의 sessions(updated_at 내림차순)
let currentSessionId = 0; // 현재 세션 id

/** 탭 안 로그 영역(#mem-log)에 시각과 함께 한 줄 추가한다(textContent). */
function tabLog(message, css) {
  const pane = document.getElementById("mem-log");
  if (!pane) return;
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}

/** 기록·진단 탭 System 로그창과 이 탭 로그 영역 양쪽에 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  tabLog(message, css);
  notify(message, css);
}

// 고정 목록(CATEGORIES)만으로 option을 만든다 — 서버 문자열은 들어오지 않는다.
// selected가 목록 밖이면 "other"를 고른다(서버가 모르는 분류를 돌려줘도 빈 select가 되지 않게).
/** 분류 select의 option HTML(고정 목록). selected가 목록 밖이면 other. */
function categoryOptions(selected) {
  const pick = LABEL[selected] ? selected : "other";
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === pick ? " selected" : ""}>${t(l)}</option>`).join("");
}

// 요청 1건을 busy로 감싼다 — 진행 중이면 무시, 버튼은 끝날 때까지 잠근다.
// (버튼이 렌더로 교체돼 떨어져 나가도 복구는 무해하다)
/** 요청 1건을 busy 플래그로 직렬화한다 — 진행 중이면 무시, button은 끝날 때까지 잠근다. */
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
/** 탭 DOM을 조립하고 버튼·메모 입력을 배선한 뒤 첫 조회를 시작한다. main.js가 부팅 때 한 번 부른다. */
export function init(_state) {
  document.getElementById("tab-memory").innerHTML = `
    <div class="card">
      <h3>${t("장기기억 (사실 기억)")}</h3>
      <div class="row">
        <fieldset><legend>${t("장기기억 사용")}</legend>
          ${radioHtml("mem-enable", t("예"), "yes", true)}
          ${radioHtml("mem-enable", t("아니오"), "no", false)}
        </fieldset>
        <span id="mem-stats" class="muted">${t("기억 {0} / {1}건", 0, 0)}</span>
        <span class="spacer"></span>
        <button id="mem-refresh">${t("새로고침")}</button>
        <button id="mem-clear-extracted" class="danger">${t("추출된 기억 초기화")}</button>
        <button id="mem-clear-user" class="danger">${t("직접 작성 항목 초기화")}</button>
      </div>
      <div class="row">
        <div class="field col grow">
          <label for="mem-note">${t("직접 남기는 기억")}</label>
          <textarea id="mem-note" rows="6" maxlength="2000" aria-describedby="mem-note-count"
                    placeholder="${t("예: 사용자의 고양이 이름은 복실이다. 다음달 3일에 이사한다.")}"></textarea>
        </div>
      </div>
      <div class="row">
        <span id="mem-note-count" class="muted">0 / 2000</span>
        <span class="spacer"></span>
        <button id="mem-note-save" class="accent">${t("메모 저장")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("직접 기억시키고 싶은 내용은 여기에 적으세요. 사용자에 관한 사실만(이름·가족·반려동물·일정 등) — 캐릭터의 말투·행동 지시는 캐릭터 탭의 컨셉에 적습니다. 이 메모는 로그 삭제·기억 초기화와 무관하게, 장기기억이 켜져 있으면 항상 프롬프트에 원문 그대로 들어갑니다.")}
      </span></div>
      <div class="row"><span class="muted">
        ${t("대화가 끝날 때마다 사용자의 인적사항·취향·관계·약속·사건을 항목으로 뽑아 저장합니다. 출처 대화가 아직 히스토리 창 안에 있으면 \"윈도우 안(숨김)\", 밀려나면 \"노출 중\"으로 프롬프트에 들어갑니다. 직접 작성·편집한 항목은 로그 삭제와 무관하게 남습니다. 초기화 버튼은 각각 추출된 항목·직접 작성 항목만 지우며 메모는 건드리지 않습니다(메모는 빈 상태로 저장해 지웁니다). 사용 여부는 [설정 적용]으로 저장됩니다.")}
      </span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:72px"></div></div>
    </div>

    <div class="card">
      <h3>${t("대화 세션")}</h3>
      <div class="row">
        <span id="mem-session-stats" class="muted"></span>
        <span class="spacer"></span>
        <button id="mem-new-conversation" title="${t("지금 대화는 목록에 남고 새 대화를 시작합니다. 기억은 그대로이고, 이전 대화로는 아래 목록에서 언제든 돌아갈 수 있습니다.")}">${t("새 대화 시작")}</button>
        <button id="mem-session-refresh">${t("목록 새로고침")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("세션은 대화 흐름 하나의 묶음입니다. 캐릭터는 현재 세션의 대화만 이어서 보고, 기억(사실 항목·메모)은 모든 세션에 공통입니다. 전환하면 클라이언트의 다음 말부터 그 세션에서 이어지며, 열려 있던 로그 창은 다시 열어야 맞습니다. 삭제는 그 세션의 대화와 거기서 추출한 기억을 지웁니다(직접 작성 항목·메모는 남습니다).")}
      </span></div>
      <div class="row"><div id="mem-session-grid" class="sqlb-grid grow"></div></div>
    </div>

    <div class="card">
      <h3>${t("기억 목록")}</h3>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
    </div>`;

  document.getElementById("mem-new-conversation").addEventListener("click", onNewConversation);
  document.getElementById("mem-refresh").addEventListener("click", onRefresh);
  document.getElementById("mem-session-refresh").addEventListener("click", onSessionRefresh);
  document.getElementById("mem-clear-extracted").addEventListener("click", onClearExtracted);
  document.getElementById("mem-clear-user").addEventListener("click", onClearUser);
  document.getElementById("mem-note").addEventListener("input", updateNoteCount);
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
  // DB 탭이 대화 로그를 초기화하면 추출된 기억도 지워진다 — 옛 목록을 보이지 않게 다시 읽는다(보고서 N2).
  // 편집 중이면 입력을 지키려고 건너뛴다(사용자가 [새로고침]으로 다시 읽는다).
  window.addEventListener("oma:db-changed", () => {
    if (editingId === null) withBusy(null, refresh);
  });
  refresh();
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
// 내부 조회 — 편집 동작 뒤에 부르므로 busy를 잡지 않는다(호출자의 busy 안에서 돈다).
/** GET /api/memory/facts로 목록·현황을 다시 읽어 그리고, 끝에 메모도 따로 읽는다. */
async function refresh() {
  const stats = document.getElementById("mem-stats");
  try {
    const out = await api.get("/api/memory/facts");
    if (!out.ok) {
      stats.textContent = t("조회 실패 — 서버 로그 확인");
      log(t("기억 조회 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error");
      return;
    }
    facts = out.facts || [];
    stats.textContent = [t("기억 {0} / {1}건", out.count ?? facts.length, out.max ?? "-"),
                         ...memoryRangeText(out),
                         ...(out.enabled === false ? [t("장기기억 꺼짐(설정 적용 전)")] : [])].join(" · ");
    renderGrid();
  } catch (err) {
    stats.textContent = t("조회 실패 — 서버 로그 확인");
    log(t("기억 조회 요청 실패: {0}", tErr(err)), "log-error");
  } finally {
    await loadNote();     // 사실 조회 성공·실패와 무관하게 메모는 따로 읽는다
    await loadSessions(); // 세션 목록도 — 전환·새로·삭제 뒤 기억 상태(노출/숨김)와 함께 바뀐다
  }
}

// 현황 줄의 두 경계(보고서 U15·세션 2026-10-08) — window_start_log_id: 현재 세션에서 캐릭터가 이어서 보는 범위의 시작(그다음 대화부터 —
// db.fetch_logs_after. 창 안의 대화에서 나온 사실은 "윈도우 안(숨김)"), last_fact_log_id: 사실 추출을 마친 마지막 대화. 0은 "처음부터"·"아직 없음",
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

/** GET /api/memory/note로 메모와 최대 글자 수를 읽는다. 저장 안 한 편집이 있으면 값은 덮지 않는다. */
async function loadNote() {
  const note = document.getElementById("mem-note");
  if (!note) return;
  try {
    const out = await api.get("/api/memory/note");
    if (!out.ok) { log(t("메모 조회 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
    noteMax = out.max_chars ?? noteMax;
    note.maxLength = noteMax;
    // dirty 가드 — 사실 편집(추가·수정·삭제·초기화·새로고침) 뒤에도 refresh()가 여기로 오므로,
    // 타이핑 중인 메모를 서버 값으로 덮어쓰지 않는다(한도만 갱신)
    if (note.value !== noteLoaded) {
      updateNoteCount();
      log(t("메모에 저장하지 않은 변경이 있어 서버 값으로 덮어쓰지 않았습니다"), "log-warning");
      return;
    }
    note.value = out.note || "";
    noteLoaded = note.value;
    updateNoteCount();
  } catch (err) {
    log(t("메모 조회 요청 실패: {0}", tErr(err)), "log-error");
  }
}

/** PUT /api/memory/note로 메모를 저장하고 서버 정규화 결과를 되읽는다. */
async function saveNote() {
  const note = document.getElementById("mem-note");
  try {
    const out = await api.put("/api/memory/note", { note: note.value });
    if (!out.ok) { log(t("메모 저장 실패: {0}", tMsg(out, "error")), "log-error"); return; }
    log(t("메모 저장 ({0}자)", out.length ?? ""), "log-success");
    noteLoaded = note.value;   // 저장한 값을 기준으로 삼아야 loadNote()가 dirty로 보지 않는다
    await loadNote();          // 서버 strip·정규화 결과를 되읽는다
  } catch (err) {
    log(t("메모 저장 요청 실패: {0}", tErr(err)), "log-error");
  }
}

/** [메모 저장] 클릭 — saveNote를 busy로 감싼다. */
function onSaveNote() {
  return withBusy(document.getElementById("mem-note-save"), saveNote);
}

/**
 * [새 대화 시작](보고서 F3·세션 2026-10-08) — 확인 뒤 POST /api/sessions. 새 세션을 열어 다음 말부터 거기에 기록한다(기록·기억 그대로, 재시작 없음).
 * 현재 세션이 비어 있으면 서버가 새로 만들지 않는다(created=false → "이미 새 대화"). 결과 뒤 목록·기억을 다시 읽는다. 편집 중이면 막는다.
 */
function onNewConversation() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-new-conversation"), async () => {
    if (!confirm(t("새 대화를 시작합니다.") + "\n"
        + t("지금 대화는 목록에 남고 새 대화가 열립니다. 기억은 그대로이고, 이전 대화로는 목록에서 언제든 돌아갈 수 있습니다.") + "\n"
        + t("계속할까요?"))) return;
    try {
      const out = await api.post("/api/sessions");
      if (!out.ok) { log(t("새 대화 시작 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      const sid = Number(out.session_id) || 0;
      log(out.created === false ? t("이미 새 대화입니다 — 현재 대화(#{0})가 비어 있어 그대로 씁니다", sid)
                                : t("새 대화 #{0}을(를) 시작했습니다 — 다음 말부터 이 대화에 기록됩니다", sid), "log-success");
      await refresh();
    } catch (err) {
      log(t("새 대화 시작 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

// [새로고침] — 편집 중이면 입력이 날아가므로 막는다
/** [새로고침] 클릭 — 편집 중이면 막고, 아니면 refresh를 busy로 감싼다. */
function onRefresh() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-refresh"), refresh);
}

// ── 대화 세션 카드(스펙 2026-10-08 §7) ────────────────────────────────────────
/** 세션 제목 — 비어 있으면(아직 아무 말도 안 한 세션) "새 대화". 클라이언트 SessionListView.DisplayTitle과 같은 규칙. */
function sessionTitle(s) {
  const title = String(s.title || "").trim();
  return title || t("새 대화");
}

/** GET /api/sessions로 목록·현재 세션을 읽어 그린다(내부 — 호출자의 busy 안에서 돈다). */
async function loadSessions() {
  const stats = document.getElementById("mem-session-stats");
  if (!stats) return;
  try {
    const out = await api.get("/api/sessions");
    if (!out.ok) {
      stats.textContent = t("대화 목록을 읽지 못했습니다");
      log(t("대화 목록 조회 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error");
      return;
    }
    sessions = out.sessions || [];
    currentSessionId = Number(out.current_session_id) || 0;
    stats.textContent = t("대화 {0}개 · 현재 #{1}", sessions.length, currentSessionId);
    renderSessions();
  } catch (err) {
    stats.textContent = t("대화 목록을 읽지 못했습니다");
    log(t("대화 목록 조회 요청 실패: {0}", tErr(err)), "log-error");
  }
}

/** [목록 새로고침] — 편집 중이면 막고 loadSessions를 busy로 감싼다. */
function onSessionRefresh() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-session-refresh"), loadSessions);
}

/** 세션 표를 전부 다시 그린다(textContent) — 행별 [전환](현재면 잠김)·[이름]·[삭제]. */
function renderSessions() {
  const grid = document.getElementById("mem-session-grid");
  if (!grid) return;
  grid.textContent = "";
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const h of ["#", t("제목"), t("마지막 활동"), t("건수"), t("상태"), t("작업")]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (sessions.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 6;
    td.className = "muted";
    td.textContent = t("대화가 없습니다.");
  }
  for (const s of sessions) tbody.appendChild(sessionRow(s));
  grid.appendChild(table);
}

/** 세션 한 행(tr). */
function sessionRow(s) {
  const tr = document.createElement("tr");
  const isCurrent = Number(s.id) === currentSessionId;
  cell(tr, String(s.id));
  cell(tr, sessionTitle(s), sessionTitle(s));
  cell(tr, s.updated_at || "");
  cell(tr, String(s.count ?? 0));
  cell(tr, isCurrent ? t("현재") : "");
  const td = tr.insertCell();
  const sw = document.createElement("button");
  sw.textContent = t("전환");
  sw.setAttribute("aria-label", t("대화 #{0}(으)로 전환", s.id));
  sw.disabled = isCurrent;
  sw.addEventListener("click", () => onSwitchSession(s, sw));
  const rn = document.createElement("button");
  rn.textContent = t("이름", { ctx: "대화 이름 바꾸기" });   // 캐릭터 프로필 표의 머리글 "이름"(Name)과 뜻이 달라 문맥을 나눈다 → Rename
  rn.setAttribute("aria-label", t("대화 #{0} 이름 바꾸기", s.id));
  rn.addEventListener("click", () => onRenameSession(s, rn));
  const del = document.createElement("button");
  del.textContent = t("삭제");
  del.className = "danger";
  del.setAttribute("aria-label", t("대화 #{0} 삭제", s.id));
  del.addEventListener("click", () => onDeleteSession(s, del));
  td.append(sw, " ", rn, " ", del);
  return tr;
}

/** [전환] — POST /api/sessions/{id}/switch. 클라이언트의 다음 말부터 그 세션(열린 로그 창은 다시 열어야 맞다). 편집 중이면 막는다. */
function onSwitchSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(button, async () => {
    try {
      const out = await api.post(`/api/sessions/${s.id}/switch`);
      if (!out.ok) { log(t("대화 전환 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0}(으)로 전환했습니다 — 클라이언트의 다음 말부터 이 대화에서 이어집니다", s.id), "log-success");
      await refresh();
    } catch (err) {
      log(t("대화 전환 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** [이름] — prompt()로 새 제목(1~40자). 기본값은 원제목(제목 없는 세션은 빈 칸). 취소·빈 값·그대로면 아무것도 안 한다. PUT /api/sessions/{id}. */
function onRenameSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  if (busy) return;   // 다른 요청이 도는 중이면 묻지도 않는다 — 묻고 나서 withBusy가 조용히 버리면 입력이 헛되다
  // 원제목 — 서버는 title이 ''일 때만 자동 제목을 채운다. 표시용 "새 대화"를 기본값으로 주면 그냥 확인만 해도 손 제목으로 박혀 자동 제목이 막힌다
  const raw = String(s.title || "").trim();
  const next = prompt(t("새 제목(1~40자)"), raw);
  if (next === null) return;
  const cleaned = next.trim();
  if (!cleaned || cleaned === raw) return;   // 빈 값·바뀐 게 없으면 헛 PUT·헛 알림 없이 끝
  return withBusy(button, async () => {
    try {
      const out = await api.put(`/api/sessions/${s.id}`, { title: cleaned });
      if (!out.ok) { log(t("제목 변경 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0} 제목 변경: {1}", s.id, out.title ?? cleaned), "log-success");
      await loadSessions();
    } catch (err) {
      log(t("제목 변경 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** [삭제] — confirm 한 번 뒤 DELETE /api/sessions/{id}. 그 세션의 대화와 거기서 추출한 기억이 지워진다. 편집 중이면 막는다. */
function onDeleteSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(button, async () => {
    if (!confirm(t("대화 #{0}을(를) 지울까요?\n{1}\n이 대화와 거기서 추출한 기억이 지워집니다. 되돌릴 수 없습니다.", s.id, sessionTitle(s)))) return;
    try {
      const out = await api.del(`/api/sessions/${s.id}`);
      if (!out.ok) { log(t("대화 삭제 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0} 삭제 — 현재 대화는 #{1}", s.id, out.current_session_id ?? ""), "log-warning");
      await refresh();
    } catch (err) {
      log(t("대화 삭제 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** 사실 항목의 상태 문구 — 직접 작성 / 노출 중 / 윈도우 안(숨김). */
function statusOf(f) {
  if (f.origin === "user") return t("직접 작성");
  return f.visible ? t("노출 중") : t("윈도우 안(숨김)");
}

/** 행에 td 하나를 textContent로 추가한다(title은 선택). */
function cell(tr, text, title) {
  const td = tr.insertCell();
  td.textContent = text;
  if (title) td.title = title;
  return td;
}

/** 사실 목록 표를 전부 다시 그린다 — 편집 중인 행은 editRow, 나머지는 viewRow. */
function renderGrid() {
  const grid = document.getElementById("mem-grid");
  grid.textContent = "";
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const h of ["#", t("분류"), t("내용"), t("상태"), t("출처"), t("갱신"), t("작업")]) {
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
    td.textContent = t("저장된 기억이 없습니다.");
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

/** 보기 모드 행(tr) — 분류·내용·상태·출처·갱신 + [수정]/[삭제] 버튼. */
function viewRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  cell(tr, LABEL[f.category] ? t(LABEL[f.category]) : f.category);
  cell(tr, f.content, f.content);
  cell(tr, statusOf(f));
  const sources = f.sources || [];
  const sourceText = sources.length ? `log ${sources.join(", ")}` : "—";
  cell(tr, sourceText, sources.length ? sourceText : t("출처 대화 없음(직접 작성)"));
  cell(tr, f.updated_at || "");
  const td = tr.insertCell();
  const edit = document.createElement("button");
  edit.textContent = t("수정");
  edit.setAttribute("aria-label", t("#{0} 수정", f.id));
  edit.addEventListener("click", () => {
    if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
    editingId = f.id;
    renderGrid();
  });
  const del = document.createElement("button");
  del.textContent = t("삭제");
  del.className = "danger";
  del.setAttribute("aria-label", t("#{0} 삭제", f.id));
  del.disabled = editingId !== null;       // 편집 중엔 다른 행 삭제 금지(행 밀림으로 편집 내용 유실 방지)
  del.addEventListener("click", () => onDelete(f, del));
  td.append(edit, " ", del);
  return tr;
}

/** 편집 모드 행(tr) — 분류 select·내용 input + [저장]/[취소], Enter 저장·Esc 취소. */
function editRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  sel.setAttribute("aria-label", t("#{0} 분류", f.id));
  tr.insertCell().appendChild(sel);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  input.setAttribute("aria-label", t("#{0} 내용", f.id));
  const tdContent = tr.insertCell();
  tdContent.colSpan = 4;
  tdContent.appendChild(input);
  const td = tr.insertCell();
  const save = document.createElement("button");
  save.textContent = t("저장");
  save.className = "accent";
  save.setAttribute("aria-label", t("#{0} 저장", f.id));
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value, save));
  const cancel = document.createElement("button");
  cancel.textContent = t("취소");
  cancel.setAttribute("aria-label", t("#{0} 편집 취소", f.id));
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter" && !ev.isComposing) onSave(f.id, input.value, sel.value, save);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
/** 인라인 편집 저장 — PUT /api/memory/facts/{id}. 빈 내용은 저장하지 않는다. */
function onSave(id, content, category, button) {
  return withBusy(button, async () => {
    const cleaned = content.trim();
    if (!cleaned) { log(t("기억 #{0} 수정: 내용이 비어 있습니다 — 저장하지 않음", id), "log-warning"); return; }
    try {
      const out = await api.put(`/api/memory/facts/${id}`, { content: cleaned, category });
      if (!out.ok) { log(t("기억 수정 실패: {0}", tMsg(out, "error")), "log-error"); return; }
      editingId = null;
      log(t("기억 수정: #{0} → 직접 작성으로 전환: {1}", id, out.content ?? cleaned), "log-success");
      await refresh();
    } catch (err) {
      log(t("기억 수정 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** [삭제] — confirm 뒤 DELETE /api/memory/facts/{id}. */
function onDelete(f, button) {
  return withBusy(button, async () => {
    if (!confirm(t("기억 #{0}을(를) 삭제할까요?\n{1}", f.id, f.content))) return;
    try {
      const out = await api.del(`/api/memory/facts/${f.id}`);
      if (!out.ok) { log(t("기억 삭제 실패: {0}", tMsg(out, "error")), "log-error"); return; }
      log(t("기억 삭제: #{0}", f.id), "log-warning");
      await refresh();
    } catch (err) {
      log(t("기억 삭제 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

// 범위별 초기화 공통 — body({scope})를 서버에 넘기고, 성공 시 편집 상태를 풀고 다시 읽는다
/** 범위별 초기화 공통 — POST /api/memory/clear(body.scope). 성공 시 편집 상태를 풀고 다시 읽는다. */
async function clearScope(body, label) {
  try {
    const out = await api.post("/api/memory/clear", body);
    if (!out.ok) { log(t("{0} 실패: {1}", label, tMsg(out, "error")), "log-error"); return; }
    editingId = null;
    log(t("{0}: {1}건 삭제", label, out.deleted ?? 0), "log-warning");
    await refresh();
  } catch (err) {
    log(t("{0} 요청 실패: {1}", label, tErr(err)), "log-error");
  }
}

/** [추출된 기억 초기화] — confirm 1중 뒤 scope=extracted로 clearScope. */
function onClearExtracted() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-clear-extracted"), async () => {
    if (!confirm(t("자동 추출된 기억을 모두 지울까요? 직접 작성·편집한 항목과 위의 메모는 남습니다."))) return;
    await clearScope({ scope: "extracted" }, t("추출된 기억 초기화"));
  });
}

/** [직접 작성 항목 초기화] — 건수 확인·confirm 2중 뒤 scope=user로 clearScope. */
function onClearUser() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-clear-user"), async () => {
    const n = facts.filter((f) => f.origin === "user").length;
    if (n === 0) { log(t("직접 작성 항목이 없습니다"), "log-warning"); return; }
    if (!confirm(t("직접 작성·편집한 항목 {0}건을 지울까요? 위의 메모는 남습니다.", n))) return;
    if (!confirm(t("정말로 지웁니다. 되돌릴 수 없습니다."))) return;
    await clearScope({ scope: "user" }, t("직접 작성 항목 초기화"));
  });
}
