// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql.js
// DB 탭 — SQLite 상태·백업/복원 + DB 브라우저. (RAG 진단은 TTS/필터/RAG 탭으로 이사)
// MySQL 시절의 접속 정보 5필드/연결 테스트/테이블 등록은 SQLite 전환으로 소멸했다
// (경로는 서버 고정 상수, 스키마는 연결 시 ensure_schema가 자동 보장).
//   · 탭 진입 시 GET /api/db/status 로 DB 파일 경로·열기 성공 여부를 보여준다
//   · [대화 로그 초기화] → confirm 2중 확인 → POST /api/db/clear-logs
//     (logs 전체 삭제 + memoryState 리셋을 서버가 한 트랜잭션으로 수행)
//   · [DB 내보내기(백업)] → GET /api/db/export — fetch→blob→a[download] 방식.
//     location.href를 쓰지 않는 이유: 실패 시 서버가 JSON을 주는데 그 방식이면
//     JSON이 화면에 그대로 뜬다. Content-Type으로 파일/오류를 구분해 로그로 남긴다.
//   · [DB 가져오기(복원)] → 숨긴 file input + confirm → POST /api/db/import
//     (multipart) — 결과·경고·pre-restore 백업 파일명을 탭 로그 영역에 표시
//   · 결과는 탭 내 로그 영역과 System 로그(기록·진단 탭) 양쪽에 남긴다
//   · 설정 초기화·DB 복원이 성공하면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js, 보고서 D6)
//     — 옛 폼 그대로 [설정 적용]을 누르면 초기화·복원 전 설정이 다시 저장되고, 복원 뒤 DB 브라우저·기억 탭의 옛 행
//     번호로 편집하면 새 DB의 같은 번호 행이 바뀐다(N2). 새로 읽은 뒤에도 DB 탭으로 돌아와 결과 줄을 남긴다.
//     미적용 변경이 있으면 확인창에 "함께 사라진다"를 덧붙인다.
//   · 대화 로그 초기화는 설정과 무관하므로 새로 읽지 않고 DB 브라우저 표와 기억 탭만 다시 읽는다(oma:db-changed, N2)
//   · DB 브라우저(구조화 뷰어·셀 편집·행 삭제)는 sql/browser.js가 담당한다
//   · 대화 내보내기(sql/chat_export.js — 보고서 F9)·자동 백업(sql/auto_backup.js — D19) 카드는 각 모듈이 그리고, 결과 줄은
//     이 탭의 작업 로그·System 로그·사이드바 알림에 함께 남긴다(report). 파일 받기는 download.js(파일 이름·blob 저장 공용).
//   · 카드 순서: 데이터베이스(경로·상태+백업/복원+공용 작업 로그 — DB 파일 수준 작업) → 자동 백업 → 대화 내보내기
//     → DB 브라우저(행 삭제·초기화 버튼 2개 — 데이터 수준 파괴 작업).
//     초기화 버튼의 배선은 여전히 이 파일이 담당.
// EN: DB tab — SQLite status, export/import backup, automatic backup, conversation export and the log/settings reset
//     handlers; the DB browser card lives in sql/browser.js. main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import * as dirty from "../dirty.js";
import { filenameFrom, saveBlob } from "../download.js";
import { notify } from "../notice.js";
import { reloadPage, reloadState } from "../reload.js";
import { appendLog } from "./logs.js";
import * as autoBackup from "./sql/auto_backup.js";
import * as browser from "./sql/browser.js";
import * as chatExport from "./sql/chat_export.js";
import { t, tErr, tMsg } from "../i18n.js";

/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 결과 한 줄을 이 탭의 작업 로그와 System 로그·사이드바 알림 양쪽에 — 자동 백업·대화 내보내기 카드가 받는 출구. */
function report(message, css = "log-info") {
  tabLog(message, css);
  log(message, css);
}

/** 미적용 변경이 있으면 확인창에 덧붙일 한 줄(끝에 줄바꿈 포함), 없으면 "" — 새로 읽기가 그 변경을 버린다. */
function dirtyLossNote() {
  return dirty.isDirty() ? t("적용하지 않은 설정 변경도 사라집니다.") + "\n" : "";
}

/** 성공 뒤 페이지를 새로 읽는다 — DB 탭·지금 보던 테이블로 돌아와 notice를 탭 로그에 남기고 사이드바 알림으로 띄운다(알림은 main.js). */
function reloadWithNotice(notice, css = "log-success") {
  reloadPage({ tab: "sql", notice, noticeCss: css, sqlTable: browser.currentTableName() });
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM(데이터베이스 카드 + 브라우저 카드)을 조립하고 버튼을 배선한 뒤 상태를 조회한다. main.js가 부팅 때 한 번 부른다. */
export function init(_state) {
  document.getElementById("tab-sql").innerHTML = `
    <div class="card">
      <h3>${t("데이터베이스 (SQLite) · 백업/복원")}</h3>
      <div class="row">
        <div class="field grow"><label for="sql-db-path" style="min-width:80px">${t("DB 파일 경로")}</label>
          <input type="text" id="sql-db-path" class="grow" readonly
                 placeholder="${t("서버에서 경로를 불러오는 중...")}"></div>
        <button id="sql-export">${t("DB 내보내기(백업)")}</button>
        <button id="sql-import" class="danger">${t("DB 가져오기(복원)")}</button>
        <input type="file" id="sql-import-file" accept=".db" hidden>
      </div>
      <div class="row"><span id="sql-db-status" class="muted">${t("상태 : 확인 중...")}</span></div>
      <div class="row"><span class="muted">
        ${t("내보내기는 언제든 안전합니다. 가져오기는 메인 서버를 중지한 뒤에만 되고, 기존 DB는 data/ 안에 자동 백업됩니다.")}
      </span></div>
      <div class="row"><div id="sql-clear-log" class="log-pane grow" style="height:96px"></div></div>
    </div>

    ${autoBackup.cardHtml()}
    ${chatExport.cardHtml()}
    ${browser.browserCardHtml()}`;

  document.getElementById("sql-clear-logs").addEventListener("click", onClearLogs);
  document.getElementById("sql-reset-settings").addEventListener("click", onResetSettings);
  document.getElementById("sql-export").addEventListener("click", onExport);
  // 가져오기 버튼은 숨긴 file input을 여는 트리거 — 실제 처리는 change에서
  document.getElementById("sql-import").addEventListener("click", () => {
    document.getElementById("sql-import-file").click();
  });
  document.getElementById("sql-import-file").addEventListener("change", onImportFile);
  autoBackup.init({ report });                  // 자동 백업 — 켜기·보관 개수는 바로 저장
  chatExport.init({ report });                  // 대화 내보내기 — 형식·기간을 골라 파일로
  browser.init();                               // DB 브라우저 카드 배선 + 첫 조회

  // 초기화·복원·설정 셀 편집 뒤 새로 읽은 페이지 — 그 결과 줄을 탭 로그에 다시 남긴다(사이드바 알림은 main.js가 띄우고,
  // System 로그에는 남기지 않는다 — 서버 재생분보다 앞 맨 위에 끼던 W1 문제)
  const back = reloadState();
  if (back && back.tab === "sql" && back.notice) tabLog(String(back.notice), back.noticeCss || "log-success");

  refreshStatus();
}

// ── DB 상태 ──────────────────────────────────────────────────────────────────
/** GET /api/db/status로 DB 파일 경로와 열기 성공 여부를 표시한다. */
async function refreshStatus() {
  const pathInput = document.getElementById("sql-db-path");
  const status = document.getElementById("sql-db-status");
  try {
    const out = await api.get("/api/db/status");
    pathInput.value = out.path || "";
    const ok = Boolean(out.ok);
    // 실패 사유는 서버 문자열이므로 textContent로만 넣는다 (XSS 차단)
    status.textContent = ok ? t("상태 : OK (파일 열기 성공)")
                            : t("상태 : FAIL ({0})", out.error ? tMsg(out, "error") : t("열기 실패"));
    status.className = ok ? "log-success" : "log-error";
  } catch (err) {
    status.textContent = t("상태 : FAIL ({0})", tErr(err));
    status.className = "log-error";
  }
}

// ── 로그 초기화 ──────────────────────────────────────────────────────────────
/** [대화 로그 초기화] — confirm 2중 뒤 POST /api/db/clear-logs. */
async function onClearLogs() {
  // 되돌릴 수 없는 삭제 — 브라우저 confirm으로 2중 확인한다
  if (!window.confirm(t("모든 대화 로그를 삭제하고 기억을 리셋합니다.") + "\n" + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 삭제합니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;

  const button = document.getElementById("sql-clear-logs");
  button.disabled = true;                         // 요청 중 중복 클릭 방지
  try {
    const out = await api.post("/api/db/clear-logs");
    const ok = Boolean(out && out.ok);
    tabLog(ok ? t("대화 로그를 모두 삭제하고 기억을 리셋했습니다.")
              : t("초기화 실패: {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류")),
           ok ? "log-success" : "log-error");
    log(ok ? t("[로그 초기화] 완료") : t("[로그 초기화] 실패"),
        ok ? "log-success" : "log-warning");
    if (ok) {
      // 지운 행이 표·기억 탭에 남아 있으면 그 번호로 편집·삭제하게 된다(보고서 N2) — 둘 다 다시 읽는다
      await browser.refreshTables();
      window.dispatchEvent(new CustomEvent("oma:db-changed"));
    }
  } catch (err) {
    tabLog(t("초기화 요청 실패: {0}", tErr(err)), "log-error");
    log(t("[로그 초기화] 요청 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

// ── 설정 초기화 ──────────────────────────────────────────────────────────────
/** [서버 설정 초기화] — confirm 2중 뒤 POST /api/db/reset-settings(대화는 유지). 성공하면 페이지를 새로 읽는다(D6). */
async function onResetSettings() {
  // 로그 초기화와 동일한 2중 confirm — 대화는 유지됨을 명확히 안내한다
  if (!window.confirm(t("모든 설정을 기본값으로 되돌립니다.") + "\n"
      + t("대화 로그는 유지됩니다. 필요하면 먼저 [DB 내보내기]로 백업하세요.") + "\n" + dirtyLossNote() + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 초기화합니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;

  const button = document.getElementById("sql-reset-settings");
  button.disabled = true;
  try {
    const out = await api.post("/api/db/reset-settings");
    const ok = Boolean(out && out.ok);
    const message = ok ? t("서버 설정을 기본값으로 초기화했습니다.")
                         + (out.restarted ? " " + t("(메인 서버 재시작됨)") : "")
                       : t("설정 초기화 실패: {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류"));
    if (ok) {
      // 폼을 기본값으로 다시 채운다 — 옛 폼 그대로 적용하면 초기화 전 설정이 되살아난다(보고서 D6)
      reloadWithNotice(message);
      return;
    }
    tabLog(message, "log-error");
    log(t("[설정 초기화] 실패"), "log-warning");
  } catch (err) {
    tabLog(t("설정 초기화 요청 실패: {0}", tErr(err)), "log-error");
    log(t("[설정 초기화] 요청 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

// ── DB 내보내기(백업) ────────────────────────────────────────────────────────
// 파일 이름(Content-Disposition)·blob 저장은 download.js 공용(대화 내보내기·진단 묶음과 같다). 이 엔드포인트는 실패를
// 200 + JSON {ok:false, error}로도 주므로 Content-Type으로 한 번 더 가른다.
/** [DB 내보내기] — GET /api/db/export를 blob으로 받아 a[download]로 저장한다. JSON 응답이면 오류로 로그. */
async function onExport() {
  const button = document.getElementById("sql-export");
  button.disabled = true;                         // 요청 중 중복 클릭 방지
  try {
    const r = await fetch("/api/db/export");
    const type = r.headers.get("Content-Type") || "";
    if (!r.ok || type.includes("application/json")) {
      // 실패는 JSON {ok:false, error} — 파일 대신 오류를 로그로 보여준다
      const out = await r.json().catch(() => null);
      const reason = (out && out.error) ? tMsg(out, "error") : `HTTP ${r.status}`;
      tabLog(t("내보내기 실패: {0}", reason), "log-error");
      log(t("[DB 내보내기] 실패: {0}", reason), "log-warning");
      return;
    }
    const blob = await r.blob();
    const filename = filenameFrom(r.headers.get("Content-Disposition"))
                     || "lucia-backup.db";
    saveBlob(blob, filename);
    tabLog(t("백업 파일을 내려받았습니다: {0}", filename), "log-success");
    log(t("[DB 내보내기] 완료: {0}", filename), "log-success");
  } catch (err) {
    tabLog(t("내보내기 요청 실패: {0}", tErr(err)), "log-error");
    log(t("[DB 내보내기] 요청 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

// ── DB 가져오기(복원) ────────────────────────────────────────────────────────
/** 숨긴 file input의 change — confirm 뒤 multipart POST /api/db/import로 DB를 교체한다. 성공하면 페이지를 새로 읽는다(D6·N2). */
async function onImportFile(ev) {
  const file = ev.target.files && ev.target.files[0];
  ev.target.value = "";                           // 같은 파일 재선택도 change가 나게
  if (!file) return;
  if (!window.confirm(t("현재 DB를 교체합니다. 기존 DB는 data/ 안에 자동 백업됩니다.") + "\n"
                      + t("선택 파일: {0}", file.name) + "\n" + dirtyLossNote() + t("계속할까요?"))) return;

  const button = document.getElementById("sql-import");
  button.disabled = true;
  try {
    const fd = new FormData();
    fd.append("file", file);
    // api.post는 JSON 전용이라 multipart는 fetch를 직접 쓴다
    const r = await fetch("/api/db/import", { method: "POST", body: fd });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    const out = await r.json();
    if (out && out.ok) {
      // 복원된 DB 기준으로 폼·DB 브라우저·기억 탭을 전부 다시 읽는다 — 옛 행 번호로 편집하지 않게(보고서 D6·N2)
      const message = t("DB를 교체했습니다.")
                      + (out.backup ? " " + t("교체 전 백업: data/{0}", out.backup) : "")
                      + (out.warning ? " " + t("경고: {0}", tMsg(out, "warning")) : "");
      reloadWithNotice(message, out.warning ? "log-warning" : "log-success");
      return;
    } else {
      const reason = (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류");
      tabLog(t("가져오기 실패: {0}", reason), "log-error");
      log(t("[DB 가져오기] 실패: {0}", reason), "log-warning");
    }
  } catch (err) {
    tabLog(t("가져오기 요청 실패: {0}", tErr(err)), "log-error");
    log(t("[DB 가져오기] 요청 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

// 탭 내 로그 영역에 시각과 함께 한 줄 추가 — 서버/오류 문자열은 textContent로만
/** 탭 안 로그 영역(#sql-clear-log)에 시각과 함께 한 줄 추가한다(textContent). */
function tabLog(message, css) {
  const pane = document.getElementById("sql-clear-log");
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}
