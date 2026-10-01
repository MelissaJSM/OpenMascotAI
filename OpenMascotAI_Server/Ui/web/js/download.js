// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/download.js
// 파일 받기 공용 — 관리 서버가 내려 주는 파일(대화 내보내기·진단 묶음 zip·참조 음성 미리듣기 wav)을 fetch로 받아 상태를 확인한
// 뒤에만 blob으로 읽는다. 링크(<a href>)로 바로 받으면 서버의 오류 JSON({detail, detail_i18n, code})이 그대로 파일로 저장되므로
// 쓰지 않는다. 비-2xx는 api.js와 같은 모양의 Error(detail·detailI18n — tErr가 사람 말로 번역 + code·status)로 던진다.
// saveBlob은 a[download]로 저장한다(pywebview 창은 openmascotai.py가 ALLOW_DOWNLOADS를 켜 둔다).
// 부르는 곳: tabs/sql.js(DB 백업 파일 이름·저장)·tabs/sql/chat_export.js·tabs/monitoring/diag_bundle.js·tabs/ttsfilter/preview.js.
// 탭 모듈을 import하지 않는다 — 어디서든 import할 수 있다.
// EN: Shared download helpers — fetch a file and check the status before reading it as a blob (so an error JSON never
//     becomes the saved file), throw api.js-shaped errors (detail/detailI18n plus code/status), read the file name from
//     Content-Disposition and save a blob through a[download].
// ──────────────────────────────────────────────────────────────────────────────
// 관리 서버에 닿지 못했을 때의 사유 — api.js와 같은 원문 키(tErr가 t()로 번역한다)
const NETWORK_FAILURE = "관리 서버에 연결하지 못했습니다"; // loc-key

/** Content-Disposition 헤더에서 다운로드 파일명을 꺼낸다(없으면 null). filename*=UTF-8''(RFC 5987) 우선, 그다음 filename="...". */
export function filenameFrom(disposition) {
  if (!disposition) return null;
  const star = disposition.match(/filename\*=UTF-8''([^;]+)/i);
  if (star) {
    try { return decodeURIComponent(star[1].trim()); } catch (e) { /* 아래 폴백 */ }
  }
  const plain = disposition.match(/filename=\x22?([^\x22;]+)\x22?/i);   // \x22 = 큰따옴표(정적 괄호 검사가 글자로 오해하지 않게)
  return plain ? plain[1].trim() : null;
}

/**
 * path를 fetch로 받는다(init은 fetch 옵션 — POST 본문 등). 2xx면 {blob, filename, type}을 돌려준다.
 * 아니면 Error를 던진다 — err.detail·err.detailI18n(서버 {detail, detail_i18n}, tErr가 번역)·err.code(서버가 붙인 기계 코드)·
 * err.status. 관리 서버에 닿지 못하면 api.js처럼 사람 말 + err.network = true. 상태를 확인하기 전에는 본문을 blob으로 읽지 않는다.
 */
export async function fetchFile(path, init = {}) {
  let r;
  try {
    r = await fetch(path, { cache: "no-store", ...init });
  } catch (cause) {
    const err = new Error(NETWORK_FAILURE);
    err.detail = NETWORK_FAILURE;
    err.detailI18n = null;
    err.network = true;
    err.cause = cause;
    throw err;
  }
  if (!r.ok) {
    let body = null;
    try { body = await r.json(); } catch (_) { /* 본문이 JSON이 아니면 상태 코드만 */ }
    const detail = body && typeof body.detail === "string" && body.detail ? body.detail : `HTTP ${r.status}`;
    const err = new Error(detail);
    err.detail = detail;
    err.detailI18n = body && Array.isArray(body.detail_i18n) ? body.detail_i18n : null;
    err.code = body && typeof body.code === "string" ? body.code : "";
    err.status = r.status;
    throw err;
  }
  const blob = await r.blob();
  return { blob, filename: filenameFrom(r.headers.get("Content-Disposition")), type: r.headers.get("Content-Type") || "" };
}

/** blob을 filename으로 저장한다 — a[download]를 잠깐 붙였다 떼고, 객체 URL은 저장이 시작된 뒤 놓는다. */
export function saveBlob(blob, filename) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename || "download";
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
