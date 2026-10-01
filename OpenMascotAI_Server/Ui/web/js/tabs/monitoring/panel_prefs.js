// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/panel_prefs.js
// 모니터링 탭의 관리 패널 설정 두 묶음 — [설정 적용]을 거치지 않고 누르는 즉시 저장한다(서버 재시작 없음, data/ui_prefs.json).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): 상태 카드 아래 줄의 [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
//     관리 패널 실행] — GET/PUT /api/autostart. 로그인 시 실행은 Windows 시작 프로그램(HKCU Run)에 지금 명령으로 등록한다 —
//     등록된 명령이 지금과 다르면(설치 폴더를 옮김·업데이트 전의 python.exe 등록, 묶음 S11) 안내 줄과 [다시 등록]을 보인다.
//     Windows가 아니면 그 칸을 끈다.
//   · 진단 로그 파일(보고서 D18, 결정 G9 — 기본 꺼짐): System 로그 카드 머리의 [진단 로그 파일] — GET/PUT
//     /api/diagnostics/log-file. 켜면 System 로그를 data/logs/server.log에도 남긴다(대화 모델 로그는 빼지만 대화 조각이 섞일 수 있다).
//     회전은 Core/manager/diag_log와 같다 — 1MB가 차면 새 파일, 이전 파일은 server.log.1~3(BACKUP_COUNT)까지.
//   저장이 실패하면 체크를 되돌리고 사유를 알린다. 결과 한 줄은 init이 받은 report(System 로그 + 사이드바 알림)로.
// 부르는 곳: tabs/monitoring.js(autostartRowHtml·diagLogToggleHtml을 카드에 넣고 init을 부른다).
// EN: Panel preferences on the monitoring tab that save on click (no Apply, no restart) — start the server with the panel and
//     launch the panel at Windows sign-in (re-register hint when the registered command differs - moved install or an
//     entry from before an update), plus the diagnostic log file toggle.
//     A failed save reverts the checkbox.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { t, tErr } from "../../i18n.js";

let report = () => {};          // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다
let saving = false;             // 자동 시작 저장 중 — 연타로 요청이 겹치지 않게
let loginSupported = true;      // 로그인 시 실행을 설정할 수 있는 OS인가(GET /api/autostart의 login_supported)

/** 상태 카드 아래 줄 — 자동 시작 두 칸과 다시 등록 안내(처음엔 숨김). 고정 문구뿐. */
export function autostartRowHtml() {
  return `
      <div class="row mon-autostart">
        <label title="${t("관리 패널을 켤 때 필수 파일과 대화 모델이 준비돼 있으면 메인 서버도 함께 시작합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-server"> ${t("관리 패널을 켜면 서버도 시작")}</label>
        <label title="${t("Windows 시작 프로그램에 관리 패널을 등록합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-login"> ${t("Windows에 로그인하면 관리 패널 실행")}</label>
        <span id="mon-autostart-stale" class="log-warning" hidden>${t("등록된 실행 명령이 지금 설치와 다릅니다 — 설치 폴더를 옮겼거나 업데이트로 실행 방식이 바뀌었습니다. [다시 등록]을 누르세요.")}</span>
        <button id="mon-autostart-reregister" hidden>${t("다시 등록")}</button>
      </div>`;
}

/** System 로그 카드 머리의 [진단 로그 파일] 칸. 고정 문구뿐(파일 경로는 init 뒤 title로). */
export function diagLogToggleHtml() {
  return `<label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>`;
}

/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-autostart-server").addEventListener("change", (e) => saveAutostart("server", e.target));
  document.getElementById("mon-autostart-login").addEventListener("change", (e) => saveAutostart("login", e.target));
  document.getElementById("mon-autostart-reregister").addEventListener("click", reregister);
  document.getElementById("mon-diag-log").addEventListener("change", (e) => saveDiagLog(e.target));
  loadAutostart();
  loadDiagLog();
}

// ── 자동 시작(F11) ─────────────────────────────────────────────────────────────
/** GET /api/autostart 응답을 칸에 그린다 — 로그인 시 실행을 지원하지 않는 OS면 그 칸을 끄고, 등록된 명령이 지금과 다르면
 *  (login_stale) 안내를 보인다. */
function renderAutostart(s) {
  const server = document.getElementById("mon-autostart-server");
  const login = document.getElementById("mon-autostart-login");
  if (!server || !login || !s) return;
  server.checked = Boolean(s.server);
  login.checked = Boolean(s.login);
  loginSupported = s.login_supported !== false;
  login.disabled = !loginSupported;
  login.parentElement.title = loginSupported
    ? t("Windows 시작 프로그램에 관리 패널을 등록합니다. 바로 저장됩니다.")
    : t("로그인 시 관리 패널 실행은 Windows에서만 설정할 수 있습니다");
  const stale = Boolean(s.login && s.login_stale);
  document.getElementById("mon-autostart-stale").hidden = !stale;
  document.getElementById("mon-autostart-reregister").hidden = !stale;
}

/** 자동 시작 설정을 읽는다. 실패하면 두 칸을 끈 채 둔다(곁가지 — 경고 한 줄만). */
async function loadAutostart() {
  try {
    renderAutostart(await api.get("/api/autostart"));
  } catch (err) {
    for (const id of ["mon-autostart-server", "mon-autostart-login"]) document.getElementById(id).disabled = true;
    report(t("자동 시작 설정을 읽지 못했습니다: {0}", tErr(err)), "log-warning");
  }
}

/**
 * 자동 시작 칸 하나를 바로 저장한다(PUT /api/autostart {server | login}). 실패하면 체크를 되돌리고 사유를 알린다.
 * which: "server"(관리 패널을 켜면 서버도 시작)·"login"(Windows에 로그인하면 관리 패널 실행). box는 그 체크 칸.
 */
async function saveAutostart(which, box) {
  if (saving) { box.checked = !box.checked; return; }
  saving = true;
  box.disabled = true;
  const on = box.checked;
  try {
    renderAutostart(await api.put("/api/autostart", { [which]: on }));
    const message = which === "server"
      ? (on ? t("관리 패널을 켤 때 서버도 시작합니다") : t("관리 패널을 켤 때 서버를 시작하지 않습니다"))
      : (on ? t("Windows에 로그인하면 관리 패널이 실행됩니다") : t("Windows에 로그인해도 관리 패널을 실행하지 않습니다"));
    report(message, "log-success");
  } catch (err) {
    box.checked = !on;
    report(t("자동 시작 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    saving = false;
    box.disabled = which === "login" && !loginSupported;
  }
}

/** [다시 등록] — 옛 등록(옮긴 설치의 경로·업데이트 전의 python.exe) 대신 지금 명령으로 로그인 시 실행을 다시 등록한다. */
async function reregister() {
  const button = document.getElementById("mon-autostart-reregister");
  button.disabled = true;
  try {
    renderAutostart(await api.put("/api/autostart", { login: true }));
    report(t("지금 관리 패널 경로로 다시 등록했습니다"), "log-success");
  } catch (err) {
    report(t("자동 시작 설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

// ── 진단 로그 파일(D18) ────────────────────────────────────────────────────────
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
