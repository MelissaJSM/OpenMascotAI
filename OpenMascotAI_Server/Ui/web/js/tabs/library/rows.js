// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library/rows.js
// 다운로드 탭 줄 하나(스펙 2026-10-13 control-panel-ui §4-3) — 쉬운 이름·하는 일 한 줄·상태 칸("받지 않음 · 약 89MB" · "받는 중 42% ·
// 12MB/s · 1분 남음" · "설치됨" · "새 버전 있음" · "실패" · "아직 올라오지 않음" · "받을 수 없음")·버튼 짝([받기]/[다시 받기]/[업데이트]/[다시 시도] ↔
// 받는 동안만 [취소])·진행 막대(받는 동안만 — 전체 크기를 모르면 값 없는 막대, 모양은 style.css가 흐르는 띠로)·상태 줄(서버 상태 글에서 머리
// "상태: "를 뗀 단계·실패 사유·결과)·안내 줄(다시 받기·업데이트가 실패해도 받아 둔 것은 그대로 쓸 수 있다는 것, 부르는 쪽 안내 — 대화 엔진을 새
// 빌드로 바꾼 뒤의 다시 시작)·'▸ 자세히'(원래 이름·빌드 번호·실패 원문 tech — 기본 화면 글 검사 밖). 두 버튼은 줄 이름을 설명으로 가리킨다
// (aria-describedby — 화면 낭독기가 "받기 — 목소리 엔진"처럼 읽는다). 받을 곳이 없는데 설치된 줄(직접 넣은 모델·말투)은 [다시 받기]를 숨긴다.
// 그리기만 한다 — 받기·취소 요청과 자료(/api/state.downloads·ws download_progress)는 tabs/library.js가 준다. 글이 같으면 다시 쓰지 않는다
// (끌어 잡은 글자 선택·화면 낭독기 위치를 지킨다). 포커스를 든 버튼이 숨으면 짝 버튼으로 옮긴다(키보드 사용자가 body로 떨어지지 않게).
// 서버 글은 tMsg로, 이름·글은 textContent로만 넣는다. 상태 칸·상태 줄은 알림 영역(live region)이 아니다 — 받는 중에는 0.5초마다 바뀐다.
// 실패 사유 코드(error_code)별 문구 DOWNLOAD_ERROR_TEXT는 서버 상태 글이 없을 때만 쓴다 — 서버(download_jobs._ERROR_STATUS)와 같은
// 원문(같은 번역 키)이다(웹 계약 테스트가 대조). 따로 보이지 않는 서버 원문 QUIET_STATUS도 download_jobs.py와 같은 글이다(같은 테스트 파일이 대조).
// EN: One Downloads-tab row — plain name, one-line role, a state cell, the action/cancel button pair (focus moves between them;
//     both are described by the row name), a progress bar only while downloading (an animated band when the size is unknown),
//     the server's step/failure line without its "Status:" prefix, a note line (a failed re-download keeps the installed copy;
//     the caller's restart note) and a Details fold (original name, build, raw failure). An installed row with no download
//     source hides its re-download button. Rendering only; tabs/library.js owns data and requests. Not a live region.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { t, tMsg } from "../../i18n.js";

// 실패 사유 코드 → 상태 글(서버 상태 글이 없을 때만). 서버 Core/manager/download_jobs.py _ERROR_STATUS와 같은 원문이다(번역 키를 함께 쓴다).
// 문구는 원문 — 쓰는 곳에서 t()
const DOWNLOAD_ERROR_TEXT = {
  network: "상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요", // loc-key
  timeout: "상태: 시간 초과 — 잠시 뒤 다시 시도하세요", // loc-key
  disk_full: "상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요", // loc-key
  permission: "상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요", // loc-key
};
// 상태 줄에 따로 보이지 않는 서버 원문 — 쉬는 줄의 첫 상태 글과 받는 동안의 일반 글(상태 칸의 "받는 중 42% …"와 같은 말). 서버
// Core/manager/download_jobs.py(BaseJob 첫 상태·_receive 시작 상태)와 같은 글이다(웹 계약 테스트가 대조)
const QUIET_STATUS = new Set(["상태: 대기", "상태: 다운로드 중..."]);   // loc-ignore — 서버 원문 비교
const KIB = 1024;
const lastDetail = new Map();       // 줄 키 → 지금 '▸ 자세히'에 든 글의 서명 — 같으면 다시 채우지 않는다(펼침·글자 선택 유지)

/** 줄 HTML — 이름·하는 일·상태·안내는 비워 두고 부르는 쪽(setRowText)·paintRow가 textContent로 채운다. 고정 문구뿐. 두 버튼은 줄 이름을
 *  설명으로 가리킨다(같은 [받기]가 줄마다 있다 — 화면 낭독기가 어느 줄의 버튼인지 읽게). */
export function rowHtml(key) {
  return `
    <li class="lib-row" id="lib-row-${key}">
      <div class="row lib-row-head">
        <span class="lib-title" id="lib-title-${key}"></span>
        <span class="lib-state" id="lib-state-${key}"></span>
        <span class="spacer"></span>
        <button type="button" id="lib-start-${key}" aria-describedby="lib-title-${key}">${t("받기")}</button>
        <button type="button" id="lib-cancel-${key}" aria-describedby="lib-title-${key}" hidden>${t("취소")}</button>
      </div>
      <div class="lib-desc muted" id="lib-desc-${key}"></div>
      <progress id="lib-bar-${key}" class="lib-bar" max="100" value="0" aria-labelledby="lib-title-${key}" hidden></progress>
      <div class="lib-status" id="lib-status-${key}"></div>
      <div class="lib-note muted" id="lib-note-${key}"></div>
      ${moreHtml(`lib-more-${key}`)}
    </li>`;
}

/** el의 글이 text와 다를 때만 바꾼다(같은 글을 다시 넣으면 끌어 잡은 선택·화면 낭독기 위치가 풀린다). */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 줄 이름·하는 일 한 줄을 넣는다(번역된 글 — 비면 하는 일 줄은 CSS가 숨긴다). */
export function setRowText(key, title, desc = "") {
  setText(document.getElementById(`lib-title-${key}`), title);
  setText(document.getElementById(`lib-desc-${key}`), desc);
}

/** 바이트 → "89MB"·"2.1GB"·"512KB"(1024 단위, GB는 소수 한 자리). 모르거나 0 이하면 "". */
export function sizeText(bytes) {
  const n = Number(bytes);
  if (bytes === null || bytes === undefined || !Number.isFinite(n) || n <= 0) return "";
  if (n >= KIB ** 3) return `${(n / KIB ** 3).toFixed(1)}GB`;
  if (n >= KIB ** 2) return `${Math.round(n / KIB ** 2)}MB`;
  return `${Math.max(1, Math.round(n / KIB))}KB`;
}

/** 남은 초 → "30초 남음"·"2분 남음"·"1시간 5분 남음". 모르면 "". */
export function remainingText(sec) {
  const s = Number(sec);
  if (sec === null || sec === undefined || !Number.isFinite(s) || s < 0) return "";
  if (s < 60) return t("{0}초 남음", Math.max(1, Math.ceil(s)));
  const minutes = Math.round(s / 60);
  if (minutes < 60) return t("{0}분 남음", minutes);
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return m ? t("{0}시간 {1}분 남음", h, m) : t("{0}시간 남음", h);
}

/** 서버 상태 글(status_text — "상태: 연결 실패 — …")을 번역해 머리 "상태: "를 뗀다 — 줄 머리는 상태 칸이 맡는다. 첫 글자는 대문자(영어). */
export function statusWords(p) {
  if (!p || !p.status_text) return "";
  const text = tMsg(p, "status_text");
  const head = t("상태: {0}", "");
  const body = head && text.startsWith(head) ? text.slice(head.length) : text;
  return body.charAt(0).toUpperCase() + body.slice(1);
}

/** 받는 동안의 상태 칸 — "받는 중 42% · 12MB/s · 1분 남음"(전체 크기를 모르면 퍼센트, 속도·남은 시간은 알 때만). */
function runningText(p) {
  const total = Number(p.total) || 0;
  const pct = Math.max(0, Math.min(100, Number(p.pct) || 0));
  const parts = [total > 0 ? t("받는 중 {0}%", pct) : t("받는 중")];
  const speed = sizeText(p.speed_bps);
  if (speed) parts.push(`${speed}/s`);
  const left = remainingText(p.eta_s);
  if (left) parts.push(left);
  return parts.join(" · ");
}

/**
 * 줄을 페이로드(download_progress — key, running, done, error, error_code, tech, pct, received, total, speed_bps, eta_s,
 * status_text, disabled, available, installed, size_bytes)대로 그린다. opts:
 *   update   — 설치돼 있는데 새 버전이 있다(대화 엔진 줄 — /api/state.llama_update). 막 받기를 마친 줄(done)에는 쓰지 않는다 — 부르는 쪽이
 *              /api/state를 다시 읽어 답이 오기 전의 옛 판정이라, "완료" 옆에 '새 버전 있음 [업데이트]'가 남고 포커스가 [업데이트]로 간다
 *   offHint  — 이 컴퓨터에서 받을 수 없는 줄(disabled)의 안내 한 줄(없으면 "이 컴퓨터에서는 받지 않습니다")
 *   note     — 상태 줄 아래 흐린 안내 한 줄(대화 엔진을 새 빌드로 바꾼 뒤의 다시 시작 안내). 받는 동안·실패한 줄은 쓰지 않는다
 *   detail   — '▸ 자세히' 글 줄(원래 이름·빌드 번호 등). 받을 수 없는 까닭(서버 상태 글)·실패 원문(tech)은 여기서 더한다.
 */
export function paintRow(key, payload, opts = {}) {
  const row = document.getElementById(`lib-row-${key}`);
  if (!row) return;
  const p = payload || {};
  const running = Boolean(p.running);
  const failed = Boolean(p.error) && !running;
  const off = Boolean(p.disabled) && !running;              // 이 컴퓨터에서 받을 수 없는 항목(OS·NVIDIA 조건)
  const pending = p.available === false && !running;        // 받을 파일이 아직 올라오지 않은 항목
  const installed = p.installed === true;
  const update = installed && !running && !failed && !p.done && Boolean(opts.update);
  const size = sizeText(p.size_bytes);
  // 설치돼 있으면 받을 곳이 아직 없어도(직접 넣은 모델·말투) '설치됨' — 그때 [다시 받기]는 숨긴다(누를 수 없는 흐린 버튼을 까닭 없이 두지 않는다)
  const kind = running ? "running" : failed ? "failed" : off ? "off"
    : update ? "update" : installed ? "installed" : pending ? "pending" : "missing";
  const noSource = kind === "installed" && pending;
  row.dataset.state = kind;

  let state;
  if (kind === "running") state = runningText(p);
  else if (kind === "failed") state = t("실패");
  else if (kind === "off") state = t("받을 수 없음");
  // 올라오기 전 줄 — 예전 '준비 중'(영어 "Coming soon")은 기다리면 받아지는 것처럼 읽혔다(점검 PU-12). 지금은 받을 수 없다는 뜻이 보이게
  else if (kind === "pending") state = t("아직 올라오지 않음");
  else if (kind === "update") state = t("새 버전 있음");
  else if (kind === "installed") state = size ? t("설치됨 · {0}", size) : t("설치됨");
  else state = size ? t("받지 않음 · 약 {0}", size) : t("받지 않음");
  setText(document.getElementById(`lib-state-${key}`), state);

  // 상태 줄 — 받을 수 없는 줄은 안내, 올라오기 전 줄은 지금은 받을 수 없다는 한 줄, 쉬는 줄의 첫 상태·받는 동안의 일반 글은 비우고,
  // 그 밖은 서버 글(단계·실패 사유·결과)
  const status = document.getElementById(`lib-status-${key}`);
  let line = "";
  if (kind === "off") line = opts.offHint || t("이 컴퓨터에서는 받지 않습니다");
  else if (kind === "pending") line = t("받을 파일이 아직 올라오지 않아 지금은 받을 수 없습니다");
  else if (kind === "failed") {
    line = statusWords(p) || (DOWNLOAD_ERROR_TEXT[p.error_code] ? statusWords({ status_text: DOWNLOAD_ERROR_TEXT[p.error_code] }) : "");
  } else if (kind !== "pending" && !QUIET_STATUS.has(p.status_text)) line = statusWords(p);
  setText(status, line);
  status.className = kind === "failed" ? "lib-status log-error" : (p.done && kind !== "running" && kind !== "off" ? "lib-status log-success" : "lib-status");

  // 안내 줄 — 다시 받기·업데이트가 실패해도 받아 둔 것(installed — 실패 뒤 서버가 다시 본 값)은 그대로 쓸 수 있다는 것, 아니면 부르는 쪽 안내
  const note = kind === "failed" ? (installed ? t("이전에 받은 것은 그대로 있어 계속 쓸 수 있습니다") : "")
    : (kind === "running" ? "" : (opts.note || ""));
  setText(document.getElementById(`lib-note-${key}`), note);

  // 버튼 짝 — 받는 동안만 [취소]. 포커스를 든 버튼이 숨으면 짝으로 옮긴다
  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  setText(start, kind === "failed" ? t("다시 시도") : kind === "update" ? t("업데이트", { ctx: "다운로드 버튼" })
    : installed ? t("다시 받기") : t("받기"));
  const hint = kind === "update" ? t("가장 새 버전을 받아 바꿉니다 — 서버를 다시 시작하면 새 버전을 씁니다")
    : (installed && kind !== "failed" ? t("이미 받은 파일은 확인만 하고 건너뛰며, 빠지거나 깨진 파일만 다시 받습니다") : "");
  if (hint) start.title = hint;
  else start.removeAttribute("title");
  start.disabled = kind === "off" || pending;               // 처음부터 받을 수 없는 줄 — 포커스를 든 채 바뀌는 일은 없다
  const hadStart = document.activeElement === start;
  const hadCancel = document.activeElement === cancel;
  start.hidden = running || noSource;                       // 받을 곳 없이 설치된 줄은 버튼 없이 '설치됨'만(받을 곳은 바뀌지 않는다 — 받는 중일 수 없다)
  cancel.hidden = !running;
  if (running && hadStart) cancel.focus();
  else if (!running && hadCancel) start.focus();

  // 진행 막대 — 받는 동안만. 전체 크기를 모르면(목록 조회·압축 풀기) 값 없는 막대(:indeterminate — style.css가 흐르는 띠로, 움직임 줄이기면 멈춘 빗금)
  const bar = document.getElementById(`lib-bar-${key}`);
  bar.hidden = !running;
  if (running && Number(p.total) > 0) bar.value = Math.max(0, Math.min(100, Number(p.pct) || 0));
  else if (running) bar.removeAttribute("value");

  // '▸ 자세히' — 부르는 쪽 글 + 받을 수 없는 까닭(서버 상태 글) + 실패·확인 중 원문(tech). 바뀔 때만 다시 채운다
  const lines = (opts.detail || []).slice();
  if (kind === "off" && statusWords(p)) lines.push(t("받을 수 없는 까닭: {0}", statusWords(p)));
  const raw = (p.tech || p.tech_i18n) ? [tMsg(p, "tech")] : [];
  const sig = JSON.stringify([lines, raw]);
  if (lastDetail.get(key) !== sig) {
    lastDetail.set(key, sig);
    fillMore(`lib-more-${key}`, lines, raw);
  }
}
