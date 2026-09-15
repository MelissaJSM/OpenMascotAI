// 관리 서버 REST 래퍼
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
export const api = {
  get: (p) => req("GET", p),
  post: (p, b) => req("POST", p, b),
  put: (p, b) => req("PUT", p, b),
  del: (p) => req("DELETE", p),
};
