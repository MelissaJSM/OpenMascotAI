// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/api.js
// 관리 서버 REST 래퍼 — fetch를 감싸 JSON 본문·오류(detail/detail_i18n) 처리를 한 곳에 모은다.
// 모든 탭 모듈·i18n.js·filepicker.js가 `api.get/post/put/del`로 관리 서버(Core/manager)를 부른다.
// 관리 서버에 닿지도 못한 실패(fetch 자체의 거부 — 브라우저 원문 "Failed to fetch")는 사람 말 사유로 바꿔 던진다
// (err.network = true) — tErr가 그대로 번역해 부팅 실패 카드·각 탭의 결과 줄·사이드바 알림이 원문 대신 이 문장을 보인다(W1 후속).
// 문장은 용어 사전의 '관리 패널'과 다음 할 일 — "관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요"(5c 최종 검토), 브라우저
// 원문은 err.tech('▸ 자세히'). 그 Error를 만드는 networkError는 내보낸다 — fetch를 직접 쓰는 곳(download.js fetchFile, tabs/sql.js의
// 백업 파일 받기·되돌리기)도 같은 꼴로 던진다.
// 오류 본문의 기술 원문(tech·tech_i18n — 서버 ui_value("tech", …), 예: 컨셉 만들기 400·409)도 err.tech·err.techI18n으로 옮긴다 —
// 기본 화면에는 쉬운 사유(detail)만 두고 원문은 '▸ 자세히'에 보인다(스펙 2026-10-13 control-panel-ui §4-5·§6-2, 3b 후속).
// EN: Thin REST wrapper over fetch for the management server — JSON bodies, and on non-2xx
//     an Error carrying FastAPI's `detail` / `detail_i18n` for tErr() to translate (plus the server's machine `code`,
//     the raw `tech` / `tech_i18n` for a "Details" fold and the HTTP `status`). A request that never reached the
//     server becomes an Error with a plain-language message ("the connection to the control panel was lost - reopen the
//     control panel window"; err.network, the browser's own text in err.tech for a "Details" fold) — built by the exported
//     networkError, which raw fetch callers (download.js, tabs/sql.js) reuse.
//     Imported by every tab module, i18n.js and filepicker.js.
// ──────────────────────────────────────────────────────────────────────────────
// 관리 패널(이 화면을 띄운 프로그램)에 닿지 못했을 때의 사유 — 원문 키(tErr가 t()로 번역한다). 데이터·업데이트 탭의 결과 줄도 이 글이다
const NETWORK_FAILURE = "관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요"; // loc-key
// 관리 패널이 답했지만 사유가 없을 때(본문 없는 500 등)의 쉬운 한 줄 — 원문 키(i18n.js tErr가 쓴다). 요청 원문("GET /api/state → 500")은
// err.message에 남아 부르는 쪽이 '▸ 자세히'·서버 기록에만 둔다(관리 패널 3a·3b 후속 — 예전에는 그 원문이 기본 화면 알림에 나왔다)
export const NO_REASON = "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key

/**
 * 관리 서버에 닿지도 못한 fetch 실패(cause — 브라우저의 TypeError) → 사람 말 사유를 든 Error(err.network = true, err.cause = 원문,
 * err.tech = 원문 글 — '▸ 자세히'). req()와, fetch를 직접 쓰는 곳(download.js fetchFile·tabs/sql.js — 백업 파일 받기·multipart 되돌리기)이
 * 같은 꼴로 던진다 — 받는 쪽은 err.network만 본다.
 */
export function networkError(cause) {
  const err = new Error(NETWORK_FAILURE);
  err.detail = NETWORK_FAILURE;
  err.detailI18n = null;
  err.tech = cause ? String(cause) : "";
  err.techI18n = null;
  err.network = true;
  err.cause = cause;
  return err;
}

/**
 * fetch 한 번 — body가 있으면 JSON으로 직렬화해 보내고, 응답도 JSON으로 푼다.
 * 비-2xx면 `${method} ${path} → ${status}` 메시지의 Error를 던진다(err.detail·err.detailI18n·err.code·err.tech·err.techI18n 동봉).
 * 연결 자체가 안 되면 networkError(NETWORK_FAILURE를 detail로 든 Error, err.network = true)를 던진다.
 */
async function req(method, path, body) {
  const opt = { method, headers: {} };
  if (body !== undefined) {
    opt.headers["Content-Type"] = "application/json";
    opt.body = JSON.stringify(body);
  }
  let r;
  try {
    r = await fetch(path, opt);
  } catch (cause) {
    // 관리 서버가 꺼졌거나 재기동 중 — 브라우저 원문(TypeError: Failed to fetch) 대신 사람 말로
    throw networkError(cause);
  }
  if (!r.ok) {
    // FastAPI는 거부 사유를 {"detail": ...}에 담는다 — 문자열이면 메시지에 붙인다. 서버가 붙인 기계 코드(code)·기술 원문(tech)도 받아 둔다
    let detail = "";
    let detailI18n = null;
    let code = "";
    let tech = "";
    let techI18n = null;
    try {
      const j = await r.json();
      if (j && typeof j.detail === "string") detail = j.detail;
      if (j && Array.isArray(j.detail_i18n)) detailI18n = j.detail_i18n;
      if (j && typeof j.code === "string") code = j.code;
      if (j && typeof j.tech === "string") tech = j.tech;
      if (j && j.tech_i18n && typeof j.tech_i18n.tpl === "string") techI18n = j.tech_i18n;
    } catch (_) { /* 본문이 JSON이 아니면 상태 코드만 */ }
    const err = new Error(`${method} ${path} → ${r.status}${detail ? ` (${detail})` : ""}`);
    err.detail = detail;   // 사용자向 문구만 쓰고 싶은 소비자용 (없으면 빈 문자열)
    err.detailI18n = detailI18n;   // 검증 메시지 조각별 {tpl, args} — i18n.js tErr가 번역(없으면 null)
    err.code = code;       // 서버 기계 코드(예: 캐릭터 프로필 409 "exists" — 덮어쓰기 확인, 보고서 F16). 없으면 빈 문자열
    err.tech = tech;       // '▸ 자세히'에 둘 기술 원문(예외 이름·종료 코드 등). 없으면 빈 문자열
    err.techI18n = techI18n;   // 그 원문에 든 우리 문장의 번역 틀 {tpl, args}(없으면 null) — tMsg({ tech, tech_i18n }, "tech")로 옮긴다
    err.status = r.status;
    throw err;
  }
  return r.json();
}
/** 메서드별 단축 호출 — get(p)·post(p, b)·put(p, b)·del(p). 전부 req()로 가고 Promise<JSON>을 돌려준다. */
export const api = {
  get: (p) => req("GET", p),
  post: (p, b) => req("POST", p, b),
  put: (p, b) => req("PUT", p, b),
  del: (p) => req("DELETE", p),
};
