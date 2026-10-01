// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/auto_backup.js
// DB 탭 "자동 백업" 카드(보고서 D19/F4, 결정 G9 — 기본 켜짐·7개) — 설명서 server/maintenance.md "자동 백업" 절의 화면.
// 관리 패널을 켤 때 하루 한 번(그리고 대화 로그 초기화·서버 설정 초기화 직전에) data/backups에 데이터베이스를 복사해 두고 최근
// 것부터 보관 개수만큼 남긴다. 켜기·보관 개수는 [설정 적용]을 거치지 않고 바로 저장한다(GET/PUT /api/backup/settings —
// data/ui_prefs.json, 재시작 없음). 보관 개수는 숫자 칸 규칙(num_field — 1~keep_max 정수)으로 보고, 바꾼 값이 범위 밖이면 칸
// 옆에 사유만 보이고 저장하지 않는다. 폴더와 가장 최근 자동 백업 이름도 보인다(되돌릴 때는 [DB 가져오기(복원)]로 그 파일을 고른다).
// 저장이 실패하면 칸을 마지막 저장값으로 되돌린다.
// 부르는 곳: tabs/sql.js(cardHtml을 넣고 init을 부른다 — 결과는 sql.js가 준 report로).
// EN: "Automatic backup" card on the DB tab — daily DB snapshot on/off and how many to keep (1..keep_max), saved right away
//     through /api/backup/settings; an out-of-range count only shows the reason next to the field.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { problemOf, rawOf, renderReason } from "../../num_field.js";
import { t, tErr } from "../../i18n.js";

// 보관 개수 칸 정의(num_field) — 상한은 서버 keep_max로 덮인다. 라벨은 원문 키(그릴 때 t())
const KEEP = { label: "보관 개수", min: 1, max: 60, int: true, def: 7 }; // loc-key

let report = () => {};       // 결과 한 줄(DB 탭 로그 + System 로그 + 사이드바 알림) — init이 받는다
let saved = { enabled: true, keep: 7 };   // 마지막으로 읽거나 저장한 값 — 실패하면 되돌릴 기준
let keepSaving = false;      // 보관 개수 저장 중 — change가 겹쳐 같은 값을 두 번 보내지 않게

/** 카드 HTML — 켜기·보관 개수(사유 줄)·폴더와 최근 백업·안내. 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card" id="sql-backup-card">
      <h3>${t("자동 백업")}</h3>
      <div class="row">
        <label><input type="checkbox" id="sql-backup-enabled"> ${t("하루 한 번 자동 백업")}</label>
        <div class="field"><label for="sql-backup-keep">${t(KEEP.label)}</label>
          <input type="number" id="sql-backup-keep" min="${KEEP.min}" max="${KEEP.max}" step="1" style="width:72px"
                 aria-describedby="sql-backup-keep-reason">
          <span class="field-unit">${t("개")}</span>
          <span class="num-reason" id="sql-backup-keep-reason"></span></div>
      </div>
      <div class="row"><span id="sql-backup-info" class="muted"></span></div>
      <div class="card-note">${t("관리 패널을 켤 때 하루 한 번, 그리고 대화 로그 초기화·서버 설정 초기화 직전에 데이터베이스를 data/backups 폴더에 복사해 두고 최근 것부터 보관 개수만큼 남깁니다. 백업 파일에도 대화 기록이 들어 있습니다. 바로 저장됩니다.")}</div>
    </div>`;
}

/** 칸을 배선하고 지금 설정을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("sql-backup-enabled").addEventListener("change", saveEnabled);
  const keep = document.getElementById("sql-backup-keep");
  keep.addEventListener("input", () => renderKeepReason());
  keep.addEventListener("change", saveKeep);
  load();
}

/** 응답({enabled, keep, keep_max, folder, backups})을 칸·안내 줄에 그린다. */
function render(s) {
  if (!s) return;
  saved = { enabled: Boolean(s.enabled), keep: Number(s.keep) };
  if (Number.isInteger(s.keep_max)) KEEP.max = s.keep_max;
  if (Number.isInteger(s.keep_min)) KEEP.min = s.keep_min;
  document.getElementById("sql-backup-enabled").checked = saved.enabled;
  const keep = document.getElementById("sql-backup-keep");
  keep.value = String(saved.keep);
  keep.min = String(KEEP.min);
  keep.max = String(KEEP.max);
  keep.disabled = !saved.enabled;
  const backups = Array.isArray(s.backups) ? s.backups : [];
  const latest = backups.length ? t("가장 최근 {0}", backups[0]) : t("아직 없음");
  const info = document.getElementById("sql-backup-info");
  info.textContent = t("폴더: {0} · 자동 백업 {1}개 · {2}", s.folder || "", backups.length, latest);
  info.title = backups.join("\n");
  renderKeepReason();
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

/** GET /api/backup/settings — 실패하면 칸을 끄고 사유를 알린다. */
async function load() {
  try {
    render(await api.get("/api/backup/settings"));
  } catch (err) {
    document.getElementById("sql-backup-enabled").disabled = true;
    document.getElementById("sql-backup-keep").disabled = true;
    report(t("자동 백업 설정을 읽지 못했습니다: {0}", tErr(err)), "log-warning");
  }
}

/** [하루 한 번 자동 백업] 체크를 바로 저장한다 — 실패하면 되돌린다. */
async function saveEnabled(e) {
  const box = e.target;
  const on = box.checked;
  box.disabled = true;
  try {
    render(await api.put("/api/backup/settings", { enabled: on }));
    report(on ? t("자동 백업을 켰습니다 — 관리 패널을 켤 때 하루 한 번 백업합니다") : t("자동 백업을 껐습니다"), on ? "log-success" : "log-warning");
  } catch (err) {
    box.checked = !on;
    report(t("자동 백업 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    box.disabled = false;
  }
}

/** 보관 개수를 바로 저장한다 — 바꾼 값이 범위 밖·정수 아님이면 사유만 보이고 저장하지 않는다. 실패하면 저장값으로 되돌린다. */
async function saveKeep() {
  const input = document.getElementById("sql-backup-keep");
  const raw = rawOf(input);                       // 숫자가 아닌 글을 쳤으면 "?"(브라우저가 value를 비운다)
  const problem = problemOf(KEEP, raw);
  if (problem || String(raw).trim() === "") {
    renderKeepReason();
    if (problem) report(t("보관 개수: {0}", problem), "log-warning");
    else input.value = String(saved.keep);          // 비우면 저장값으로(서버 기본값이 아니라 지금 값을 지킨다)
    return;
  }
  const keep = Number(raw);
  if (keep === saved.keep || keepSaving) { renderKeepReason(); return; }
  keepSaving = true;
  input.disabled = true;
  try {
    render(await api.put("/api/backup/settings", { keep }));
    report(t("자동 백업 보관 개수를 {0}개로 바꿨습니다", keep), "log-success");
  } catch (err) {
    input.value = String(saved.keep);
    renderKeepReason();
    report(t("자동 백업 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    keepSaving = false;
    input.disabled = !saved.enabled;
  }
}
