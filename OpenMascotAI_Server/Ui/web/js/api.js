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
    try {
      const j = await r.json();
      if (j && typeof j.detail === "string") detail = j.detail;
    } catch (_) { /* 본문이 JSON이 아니면 상태 코드만 */ }
    throw new Error(`${method} ${path} → ${r.status}${detail ? ` (${detail})` : ""}`);
  }
  return r.json();
}
export const api = {
  get: (p) => req("GET", p),
  post: (p, b) => req("POST", p, b),
  put: (p, b) => req("PUT", p, b),
};
