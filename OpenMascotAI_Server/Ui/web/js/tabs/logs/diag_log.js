// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/diag_log.js
// '기록·진단' 탭 System 로그 머리의 [진단 로그 파일](보고서 D18, 결정 G9 — 기본 꺼짐) — [설정 적용]을 거치지 않고 누르는 즉시
// 저장한다(GET/PUT /api/diagnostics/log-file, 서버 재시작 없음). 켜면 System 로그를 data/logs/server.log에도 남긴다(대화 모델
// 로그는 빼지만 대화 조각이 섞일 수 있다). 회전은 Core/manager/diag_log와 같다 — 파일 하나 1MB, 이전 파일은 server.log.1~3(BACKUP_COUNT).
// 저장이 실패하면 체크를 되돌리고 사유를 알린다. 모니터링 탭(monitoring/panel_prefs.js)에서 옮겨 왔다(2단계). 칸 바로 뒤에 '바로 저장'
// 표시(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7)를 칸과 한 덩어리로 둔다 — 옆 칸('경고·오류만')과 떨어져 보이게.
// 부르는 곳: tabs/logs.js(toggleHtml을 System 로그 카드 머리에 넣고 init을 부른다).
// EN: "Diagnostic log file" toggle on the System log card — saves on click (no Apply, no restart; marked "Saves instantly");
//     a failed save reverts it.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { t, tErr } from "../../i18n.js";

let report = () => {};          // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다

/** System 로그 카드 머리의 [진단 로그 파일] 칸과 '바로 저장' 표시(한 덩어리 — span.save-pair: 칸과 붙이고 다음 칸과는 띄운다). 고정 문구뿐
 *  (파일 경로는 init 뒤 title로). */
export function toggleHtml() {
  return `<span class="save-pair"><label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></span>`;
}

/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-diag-log").addEventListener("change", (e) => saveDiagLog(e.target));
  loadDiagLog();
}

/** GET/PUT /api/diagnostics/log-file 응답을 칸에 그린다 — 켰는데 파일을 열지 못했으면(active=false) 경고를 붙인다. */
function renderDiagLog(s) {
  const box = document.getElementById("mon-diag-log");
  const label = document.getElementById("mon-diag-log-label");
  if (!box || !label || !s) return;
  box.checked = Boolean(s.enabled);
  label.classList.toggle("log-warning", Boolean(s.enabled && !s.active));
  const base = t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.");
  label.title = s.enabled && !s.active ? t("켜 두었지만 로그 파일을 열지 못했습니다 — {0}", s.path || "") : `${base}\n${s.path || ""}`;
}

/** 진단 로그 파일 설정을 읽는다. 실패하면 칸을 끈다(곁가지). */
async function loadDiagLog() {
  try {
    renderDiagLog(await api.get("/api/diagnostics/log-file"));
  } catch (_) {
    document.getElementById("mon-diag-log").disabled = true;
  }
}

/** [진단 로그 파일] 체크를 바로 저장한다 — 실패하면 되돌린다. 켜면 무엇이 남는지(대화 조각 가능성) 결과 줄에 함께 알린다. */
async function saveDiagLog(box) {
  box.disabled = true;
  const on = box.checked;
  try {
    const s = await api.put("/api/diagnostics/log-file", { enabled: on });
    renderDiagLog(s);
    if (on && !s.active) report(t("진단 로그 파일을 켰지만 파일을 열지 못했습니다 — {0}", s.path || ""), "log-warning");
    else report(on ? t("진단 로그 파일을 켰습니다 — System 로그가 data/logs/server.log에도 남습니다")
                   : t("진단 로그 파일을 껐습니다"), "log-success");
  } catch (err) {
    box.checked = !on;
    report(t("진단 로그 파일 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    box.disabled = false;
  }
}
