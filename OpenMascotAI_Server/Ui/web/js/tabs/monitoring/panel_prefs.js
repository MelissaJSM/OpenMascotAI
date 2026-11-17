// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/panel_prefs.js
// 홈 '자동 시작' 카드(예전 이름 '켜는 방법' — 사용법 안내처럼 읽혀 2026-11-17 점검 PU-17에서 내용대로 바꿨다. 스펙 2026-10-13
// control-panel-ui §3-1) — 자동 시작 두 칸은 [설정 적용]을 거치지 않고 누르는 즉시 저장한다
// ('바로 저장' 표시 — 서버 재시작 없음, data/ui_prefs.json). 아래 한 줄은 캐릭터 앱은 따로 켠다는 안내(화면 이름은 client_screens.js).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
//     관리 패널 실행] — GET/PUT /api/autostart. 로그인 시 실행은 Windows 시작 프로그램(HKCU Run)에 지금 명령으로 등록한다 —
//     등록된 명령이 지금과 다르면(설치 폴더를 옮김·업데이트 전의 python.exe 등록, 묶음 S11) 안내 줄과 [다시 등록]을 보인다.
//     Windows가 아니면 그 칸을 끈다.
//   · System 로그 카드 머리의 [진단 로그 파일]은 로그창과 함께 '기록·진단' 탭(tabs/logs/diag_log.js)으로 옮겼다(2단계).
//   저장이 실패하면 체크를 되돌리고 사유를 알린다. 결과 한 줄은 init이 받은 report(System 로그 + 사이드바 알림)로.
// 부르는 곳: tabs/monitoring.js(cardHtml을 홈에 넣고 init을 부른다).
// EN: The home's "How it starts" card — auto-start preferences that save on click (no Apply, no restart) — start the server with the panel
//     and launch the panel at Windows sign-in (re-register hint when the registered command differs - moved install or an
//     entry from before an update). A failed save reverts the checkbox. The diagnostic log file toggle moved to
//     tabs/logs/diag_log.js.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { CLIENT_SCREENS } from "../../client_screens.js";
import { t, tErr, tMsg } from "../../i18n.js";

let report = () => {};          // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다
let saving = false;             // 자동 시작 저장 중 — 연타로 요청이 겹치지 않게
let loginSupported = true;      // 로그인 시 실행을 설정할 수 있는 OS인가(GET /api/autostart의 login_supported)

/** 홈 '자동 시작' 카드 — '바로 저장' 표시·자동 시작 두 칸·캐릭터 앱은 따로 켠다는 안내(스펙 2026-10-13 control-panel-ui §3-1). 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card" id="mon-startup">
      <div class="row card-head"><h3>${t("자동 시작")}</h3>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></div>
      ${autostartRowHtml()}
      <p class="card-note">${t("캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}' 칸을 켜 두면 Windows에 로그인할 때 함께 켜집니다", t(CLIENT_SCREENS.etcTab), t(CLIENT_SCREENS.autostart))}</p>
    </div>`;
}

/** 자동 시작 두 칸과 다시 등록 안내(처음엔 숨김) — cardHtml이 넣는다. 고정 문구뿐. */
export function autostartRowHtml() {
  return `
      <div class="row mon-autostart">
        <label title="${t("관리 패널을 켤 때 필요한 파일과 대화 모델이 준비돼 있으면 서버도 함께 시작합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-server"> ${t("관리 패널을 켜면 서버도 시작")}</label>
        <label title="${t("Windows 시작 프로그램에 관리 패널을 등록합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-login"> ${t("Windows에 로그인하면 관리 패널 실행")}</label>
        <span id="mon-autostart-stale" class="log-warning" hidden>${t("등록된 실행 명령이 지금 설치와 다릅니다 — 설치 폴더를 옮겼거나 업데이트로 실행 방식이 바뀌었습니다. [다시 등록]을 누르세요.")}</span>
        <button id="mon-autostart-reregister" hidden>${t("다시 등록")}</button>
      </div>`;
}

/** 칸을 배선하고 지금 값을 읽는다. opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-autostart-server").addEventListener("change", (e) => saveAutostart("server", e.target));
  document.getElementById("mon-autostart-login").addEventListener("change", (e) => saveAutostart("login", e.target));
  document.getElementById("mon-autostart-reregister").addEventListener("click", reregister);
  loadAutostart();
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

/** 저장 실패의 원문 — 서버 tech(레지스트리 쓰기 오류 등 — 번역 틀이 있으면 옮긴다), 관리 패널에 닿지 못했으면 브라우저 원문, 사유 없는
 *  응답이면 요청 원문("PUT /api/autostart → 500"). 결과 알림이 아니라 서버 기록 줄 끝에만 붙인다(report의 tech). 없으면 "". */
function failureTech(err) {
  if (!err) return "";
  const tech = tMsg({ tech: err.tech || "", tech_i18n: err.techI18n }, "tech");
  return tech || (!err.detail && !Array.isArray(err.detailI18n) && err.message ? String(err.message) : "");
}

/**
 * 자동 시작 칸 하나를 바로 저장한다(PUT /api/autostart {server | login}). 실패하면 체크를 되돌리고 사유를 알린다 — 서버의 쉬운 한 줄(할 일까지 —
 * "Windows 시작 프로그램에 등록하지 못했습니다 — …")을 그대로 한 번만(예전에는 "자동 시작 설정을 저장하지 못했습니다: "로 감싸 '못했습니다'가 두 번
 * 나왔다 — 8단계 검토), 원문은 서버 기록 줄 끝에(failureTech).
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
    report(tErr(err), "log-error", failureTech(err));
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
    report(tErr(err), "log-error", failureTech(err));
  } finally {
    button.disabled = false;
  }
}
