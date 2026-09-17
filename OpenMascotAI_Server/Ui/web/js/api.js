// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/api.js
// 관리 서버 REST 래퍼 — fetch를 감싸 JSON 본문·오류(detail/detail_i18n) 처리를 한 곳에 모은다.
// 모든 탭 모듈·i18n.js·filepicker.js가 `api.get/post/put/del`로 관리 서버(Core/manager)를 부른다.
// EN: Thin REST wrapper over fetch for the management server — JSON bodies, and on non-2xx
//     an Error carrying FastAPI's `detail` / `detail_i18n` for tErr() to translate.
//     Imported by every tab module, i18n.js and filepicker.js.
// ──────────────────────────────────────────────────────────────────────────────
// 관리 서버 REST 래퍼
/**
 * fetch 한 번 — body가 있으면 JSON으로 직렬화해 보내고, 응답도 JSON으로 푼다.
 * 비-2xx면 `${method} ${path} → ${status}` 메시지의 Error를 던진다(err.detail·err.detailI18n 동봉).
 */
async function req(method, path, body) {
  const opt = { method, headers: {} };
  if (body !== undefined) {
    opt.headers["Content-Type"] = "application/json";
    opt.body = JSON.stringify(body);
  }
  const r = await fetch(path, opt);
  if (!r.ok) {
    // FastAPI는 거부 사유를 {"detail": ...}에 담는다 — 문자열이면 메시지에 붙인다
    let detail = "";
    let detailI18n = null;
    try {
      const j = await r.json();
      if (j && typeof j.detail === "string") detail = j.detail;
      if (j && Array.isArray(j.detail_i18n)) detailI18n = j.detail_i18n;
    } catch (_) { /* 본문이 JSON이 아니면 상태 코드만 */ }
    const err = new Error(`${method} ${path} → ${r.status}${detail ? ` (${detail})` : ""}`);
    err.detail = detail;   // 사용자向 문구만 쓰고 싶은 소비자용 (없으면 빈 문자열)
    err.detailI18n = detailI18n;   // 검증 메시지 조각별 {tpl, args} — i18n.js tErr가 번역(없으면 null)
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
