// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/auto_backup.js
// 데이터 탭 '자동 백업' 카드(스펙 2026-10-13 control-panel-ui §4-7 — 보고서 D19/F4, 결정 G9: 기본 켜짐·7개) — 설명서 server/maintenance.md
// "자동 백업" 절의 화면. 관리 패널을 켤 때 하루 한 번(그리고 '초기화' 카드로 지우기 직전에) data/backups에 데이터를 복사해 두고 최근 것부터
// 보관 개수만큼 남긴다(지우기 직전 백업은 따로 — 30일·30개까지, Core/db/auto_backup.py, 점검 2026-11-17 S-2).
//   · 켜기·보관 개수는 [설정 적용]을 거치지 않고 바로 저장한다('바로 저장' 표시 — GET/PUT /api/backup/settings, data/ui_prefs.json, 재시작
//     없음). 보관 개수는 숫자 칸 규칙(num_field — 1~keep_max 정수)으로 보고, 바꾼 값이 범위 밖이면 칸 옆에 사유만 보이고 저장하지 않는다.
//     저장이 실패하면 칸을 마지막 저장값으로 되돌린다. 저장하는 동안 칸을 끄지 않는다(Enter로 저장한 키보드 사용자의 포커스가 body로
//     떨어지지 않게) — 저장 중에 또 누른 켜기는 되돌리고, 또 바꾼 보관 개수는 저장이 끝난 뒤 그 칸의 마지막 값으로 한 번 더 저장한다
//     (saving·keepAgain — 마지막 값이 이긴다). 그 값은 칸을 떠났어도(Tab) 앞 저장의 응답·실패가 덮지 않는다.
//   · "가장 최근: 오늘 17:29 · 5개 보관 중" + [폴더 열기](POST /api/backup/open-folder — 서버가 정한 자동 백업 폴더를 연다, 폴더 경로는 버튼의
//     풍선 도움말, 백업 이름 목록은 그 줄의 풍선 도움말). 열리면 결과 줄이 아직 지난 [폴더 열기] 실패를 보이고 있을 때만 거둔다(다른 결과는
//     그대로). 그 실패 줄을 두고 다시 누르면 먼저 "폴더를 여는 중…"으로 바꾼다 — 같은 실패가 또 나도 화면 낭독기가 다시 읽는다.
//   · 결과는 카드 안 결과 줄(lines.js — role="status", 서버 원문은 '▸ 자세히', System 로그에도). 사이드바 알림은 쓰지 않는다.
//   · 탭을 열 때(oma:tab-shown)와 refresh()(데이터 탭이 지운 뒤 — 지우기 전 백업이 하나 늘었다) 다시 읽는다. 요청 번호로 늦게 온 응답은
//     버리고(저장 중에 온 읽기 응답도 — 저장 응답이 그린다), 보관 개수 칸을 고치는 중(포커스)이면 그 칸 값은 덮지 않는다. 글이 같으면 다시
//     쓰지 않는다.
//   · 켜짐 여부는 opts.onSettings({enabled, keep})로 알린다 — '초기화' 카드의 "지우기 전에 자동으로 백업합니다" 줄(tabs/sql.js).
// 부르는 곳: tabs/sql.js(cardHtml을 '백업' 카드 아래에 넣고 init을 부른다).
// EN: "Automatic backup" card on the Data tab — daily snapshot on/off and how many to keep (1..keep_max), saved instantly through
//     /api/backup/settings ("Saves instantly" badge); an out-of-range count only shows the reason next to the field. Shows the
//     newest backup time and count with an [Open folder] button, reports results in the card's own status line, re-reads on tab
//     show (late answers dropped) and tells tabs/sql.js whether backups are on.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { problemOf, rawOf, renderReason } from "../../num_field.js";
import { failure, lineHtml, loadFailedSay, loadOk, say } from "./lines.js";
import { t } from "../../i18n.js";

// 보관 개수 칸 정의(num_field) — 상한은 서버 keep_max로 덮인다. 라벨은 원문 키(그릴 때 t())
const KEEP = { label: "보관 개수", min: 1, max: 60, int: true, def: 7 }; // loc-key
// 자동 백업 파일 이름 — lucia-auto-YYYYMMDD-HHMMSS[-이유].db(서버 Core/db/auto_backup._NAME_RE와 같은 꼴). 날짜·시·분만 꺼내 쓴다
const NAME_RE = /^lucia-auto-(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})\d{2}/;
const LINE = "sql-auto";     // 이 카드의 결과 줄(lines.js)
const SAVE_FAILED = "자동 백업 설정을 저장하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key

let onSettings = () => {};   // 켜기·보관 개수가 정해질 때마다 — tabs/sql.js가 '초기화' 카드 안내를 맞춘다
let saved = { enabled: true, keep: 7 };   // 마지막으로 읽거나 저장한 값 — 실패하면 되돌릴 기준
let loaded = false;          // 한 번이라도 읽었다 — 그 전에는 칸을 끈 채 둔다(모르는 값을 저장하지 않게)
let saving = false;          // 저장 중 — 겹친 바꿈을 받지 않는다(같은 값을 두 번 보내거나 앞 응답이 뒤 값을 덮지 않게)
let keepAgain = false;       // 저장하는 동안 보관 개수 칸을 또 바꿨다 — 끝나면 그 칸의 마지막 값으로 한 번 더 저장한다(그때까지 칸 값을 덮지 않는다)
let loadSeq = 0;             // 읽기 요청 번호 — 늦게 온 앞 응답이 새 값을 덮지 않게
let folderFailure = "";      // [폴더 열기] 실패로 결과 줄에 쓴 글 — 결과 줄이 아직 이 글일 때만 다음 누름이 "여는 중…"으로 바꾸고, 열리면 거둔다

/** 카드 HTML — '바로 저장' 표시·켜기·보관 개수(사유 줄)·가장 최근 백업과 [폴더 열기]·결과 줄·안내. 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card" id="sql-auto-card">
      <div class="row card-head"><h3>${t("자동 백업")}</h3>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></div>
      <div class="row">
        <label><input type="checkbox" id="sql-backup-enabled" disabled> ${t("하루 한 번 자동 백업")}</label>
        <div class="field"><label for="sql-backup-keep">${t(KEEP.label)}</label>
          <input type="number" id="sql-backup-keep" min="${KEEP.min}" max="${KEEP.max}" step="1" style="width:72px" disabled
                 aria-describedby="sql-backup-keep-reason">
          <span class="field-unit">${t("개")}</span>
          <span class="num-reason" id="sql-backup-keep-reason"></span></div>
      </div>
      <div class="row"><span id="sql-backup-info" class="muted"></span><button id="sql-backup-open">${t("폴더 열기")}</button></div>
      ${lineHtml(LINE)}
      <div class="card-note">${t("관리 패널을 켤 때 하루 한 번, 그리고 아래 '초기화' 카드로 지우기 직전에 데이터를 서버 폴더의 data/backups에 복사해 둡니다. 하루 한 번 백업은 최근 것부터 보관 개수만큼, 지우기 직전 백업은 30일 동안(30개까지) 남깁니다. 백업 파일에도 대화가 그대로 들어 있습니다.")}</div>
    </div>`;
}

/** 칸·[폴더 열기]를 배선하고 지금 설정을 읽는다. opts.onSettings({enabled, keep}) — 값이 정해질 때마다(tabs/sql.js). */
export function init(opts = {}) {
  if (typeof opts.onSettings === "function") onSettings = opts.onSettings;
  document.getElementById("sql-backup-enabled").addEventListener("change", saveEnabled);
  const keep = document.getElementById("sql-backup-keep");
  keep.addEventListener("input", () => renderKeepReason());
  keep.addEventListener("change", saveKeep);
  document.getElementById("sql-backup-open").addEventListener("click", openFolder);
  // 탭을 열 때 다시 읽는다 — 하루가 지나 새 백업이 생겼거나 다른 창에서 바꿨을 수 있다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "sql") load();
  });
  load();
}

/** 다시 읽는다 — 데이터 탭이 '초기화' 카드로 지운 뒤(지우기 전 자동 백업이 하나 늘었다) 부른다. */
export function refresh() {
  load();
}

/** 백업 파일 이름 → "오늘 17:29" 또는 "2026-10-14 17:29"(이 컴퓨터의 날짜 기준). 이름 꼴이 다르면 이름 그대로. */
function whenOf(name) {
  const m = NAME_RE.exec(String(name || ""));
  if (!m) return String(name || "");
  const [, y, mo, d, h, mi] = m;
  const now = new Date();
  const today = `${now.getFullYear()}${String(now.getMonth() + 1).padStart(2, "0")}${String(now.getDate()).padStart(2, "0")}`;
  return `${y}${mo}${d}` === today ? t("오늘 {0}", `${h}:${mi}`) : `${y}-${mo}-${d} ${h}:${mi}`;
}

/** 응답({enabled, keep, keep_min, keep_max, folder, backups — 최신부터})을 칸·안내 줄에 그린다. 고치는 중인 보관 개수 칸(포커스)과 저장하는
 *  동안 또 바꿔 다시 저장을 기다리는 값(keepAgain — 칸을 Tab으로 떠났어도)은 덮지 않는다. */
function render(s) {
  if (!s) return;
  saved = { enabled: Boolean(s.enabled), keep: Number(s.keep) };
  loaded = true;
  if (Number.isInteger(s.keep_max)) KEEP.max = s.keep_max;
  if (Number.isInteger(s.keep_min)) KEEP.min = s.keep_min;
  const box = document.getElementById("sql-backup-enabled");
  box.disabled = false;
  box.checked = saved.enabled;
  const keep = document.getElementById("sql-backup-keep");
  if (document.activeElement !== keep && !keepAgain) keep.value = String(saved.keep);
  keep.min = String(KEEP.min);
  keep.max = String(KEEP.max);
  keep.disabled = !saved.enabled;
  const backups = Array.isArray(s.backups) ? s.backups : [];
  const info = document.getElementById("sql-backup-info");
  const text = backups.length ? t("가장 최근: {0} · {1}개 보관 중", whenOf(backups[0]), backups.length)
                              : t("아직 자동 백업이 없습니다");
  if (info.textContent !== text) info.textContent = text;
  info.title = backups.join("\n");
  document.getElementById("sql-backup-open").title = s.folder ? t("{0} 폴더를 엽니다", s.folder) : "";
  renderKeepReason();
  onSettings({ ...saved });
}

/** 보관 개수 칸 옆 사유를 다시 그린다(범위 밖·정수 아님은 빨강). 비운 칸은 사유 없이 둔다 — 저장하면 지금 값으로 돌아간다. */
function renderKeepReason() {
  const keep = document.getElementById("sql-backup-keep");
  const reason = document.getElementById("sql-backup-keep-reason");
  if (String(keep.value).trim() === "" && !keep.validity.badInput) {
    keep.classList.remove("bad");
    reason.classList.remove("bad", "warn", "info");
    reason.textContent = "";
    return;
  }
  renderReason(KEEP, keep, reason, saved.keep);
}

/** GET /api/backup/settings — 늦게 온 앞 응답과 저장 중에 온 응답은 버린다(저장 응답이 그린다). 실패하면 결과 줄에 알리고, 한 번도 못
 *  읽었으면 칸을 끈 채 둔다(모르는 값을 저장하지 않게). */
async function load() {
  const seq = ++loadSeq;
  try {
    const s = await api.get("/api/backup/settings");
    if (seq !== loadSeq || saving) return;
    render(s);
    loadOk(LINE);
  } catch (err) {
    if (seq !== loadSeq) return;
    const [, tech] = failure(err, "");
    loadFailedSay(LINE, loaded ? t("자동 백업 설정을 다시 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다")
                               : t("자동 백업 설정을 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다"), tech);
  }
}

/** 저장 실패의 결과 줄 — 관리 패널에 닿지 못했으면 그 한 줄, 아니면 SAVE_FAILED. 서버 거절 사유(있을 때만 — 없으면 plain이 곧 SAVE_FAILED라
 *  같은 글을 되풀이하지 않는다)·원문은 '▸ 자세히'. */
function saveFailed(err) {
  const [plain, tech] = failure(err, t(SAVE_FAILED));
  const network = Boolean(err && err.network);
  const reason = network || plain === t(SAVE_FAILED) ? [] : [plain];
  say(LINE, network ? plain : t(SAVE_FAILED), "log-error", [...reason, ...tech]);
}

/** 저장이 끝났다 — 저장하는 동안 보관 개수 칸을 또 바꿨으면(keepAgain) 그 칸의 마지막 값으로 한 번 더 저장한다(마지막 값이 이긴다). */
function afterSave() {
  saving = false;
  if (keepAgain) {
    keepAgain = false;
    saveKeep();
  }
}

/** [하루 한 번 자동 백업] 체크를 바로 저장한다 — 실패하면 되돌린다. 저장 중에 또 누르면 그 누름은 되돌린다. */
async function saveEnabled(e) {
  const box = e.target;
  if (saving) { box.checked = !box.checked; return; }
  const on = box.checked;
  saving = true;
  loadSeq += 1;                 // 도는 읽기의 응답은 버린다 — 이 저장의 응답이 그린다
  try {
    render(await api.put("/api/backup/settings", { enabled: on }));
    say(LINE, on ? t("자동 백업을 켰습니다 — 관리 패널을 켤 때 하루 한 번 백업합니다")
                 : t("자동 백업을 껐습니다 — '초기화' 카드로 지우기 전에도 백업하지 않습니다"),
        on ? "log-success" : "log-warning");
  } catch (err) {
    box.checked = !on;
    saveFailed(err);
  } finally {
    afterSave();
  }
}

/** 보관 개수를 바로 저장한다 — 바꾼 값이 범위 밖·정수 아님이면 사유만 보이고 저장하지 않는다. 실패하면 저장값으로 되돌린다 — 저장하는 동안
 *  또 바꾼 값이 있으면(keepAgain) 되돌리지 않고 곧 그 값으로 한 번 더 저장한다(afterSave). */
async function saveKeep() {
  const input = document.getElementById("sql-backup-keep");
  const raw = rawOf(input);                       // 숫자가 아닌 글을 쳤으면 "?"(브라우저가 value를 비운다)
  const problem = problemOf(KEEP, raw);
  if (problem || String(raw).trim() === "") {
    renderKeepReason();
    if (problem) say(LINE, t("보관 개수: {0}", problem), "log-warning", [], { log: false });
    else input.value = String(saved.keep);          // 비우면 저장값으로(서버 기본값이 아니라 지금 값을 지킨다)
    return;
  }
  const keep = Number(raw);
  if (saving) { keepAgain = true; return; }       // 도는 저장이 끝나면 이 칸의 마지막 값으로 한 번 더(afterSave)
  if (keep === saved.keep) { renderKeepReason(); return; }
  saving = true;
  loadSeq += 1;
  try {
    render(await api.put("/api/backup/settings", { keep }));
    say(LINE, t("자동 백업 보관 개수를 {0}개로 바꿨습니다", keep), "log-success");
  } catch (err) {
    if (!keepAgain) {                             // 또 바꾼 값이 기다리면 되돌리지 않는다 — 곧 그 값으로 한 번 더 저장한다
      input.value = String(saved.keep);
      renderKeepReason();
    }
    saveFailed(err);
  } finally {
    afterSave();
  }
}

/** [폴더 열기] — 서버가 정한 자동 백업 폴더를 파일 관리자로 연다. 바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다. 결과 줄이 아직 지난
 *  [폴더 열기] 실패를 보이고 있으면 먼저 "폴더를 여는 중…"으로 바꾸고(같은 실패가 또 나도 다시 읽히게) 열리면 그 줄만 거둔다 — 다른 결과
 *  (보관 개수를 바꿨다 등 — 여는 동안 새로 쓴 것도)는 그대로 둔다. */
async function openFolder(e) {
  const btn = e.currentTarget;
  if (isBusy(btn)) return;
  const status = document.getElementById(`${LINE}-status`);
  const opening = t("폴더를 여는 중…");
  const retry = Boolean(folderFailure) && Boolean(status) && status.textContent === folderFailure;
  setBusy(btn, true);
  if (retry) say(LINE, opening);
  try {
    await api.post("/api/backup/open-folder");
    if (retry && status.textContent === opening) say(LINE, "");
  } catch (err) {
    const [plain, tech] = failure(err, t("백업 폴더를 열지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    folderFailure = plain;
    say(LINE, plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
  }
}
