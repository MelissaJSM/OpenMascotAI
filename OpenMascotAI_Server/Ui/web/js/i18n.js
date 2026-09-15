// 웹 UI 문자열 조회(스펙 2026-09-15 ui-i18n §5). 한국어 원문이 키 — 영어가 아니거나 표에 없으면 원문.
// 추출기(scripts/i18n)가 t()의 문자열 리터럴 인자를 키로 모은다: 리터럴로 쓰고, 값은 {0} 자리표시자 + 인자로 넘긴다.
// 모듈 최상위 상수에서 t()를 부르지 않는다(표가 로드되기 전에 평가돼 원문으로 굳는다) — 상수는 원문 + // loc-key, 쓰는 곳에서 t(상수).
import { api } from "./api.js";

let lang = "ko";
let table = new Map();          // `${ctx}\u0001${ko}` → en

const keyOf = (ko, ctx) => `${ctx || ""}\u0001${ko}`;

export function language() { return lang; }

// 부팅(loadI18n)·테스트 공용 — 영어가 아니거나 표가 없으면 한국어.
export function setTable(language, data) {
  lang = language === "en" && data && Array.isArray(data.entries) ? "en" : "ko";
  table = new Map();
  if (lang !== "en") return;
  for (const e of data.entries) {
    if (e && typeof e.ko === "string" && typeof e.en === "string" && e.en) table.set(keyOf(e.ko, e.ctx), e.en);
  }
}

function format(tpl, args) {
  return tpl.replace(/\{(\d+)\}/g, (m, i) => (Number(i) < args.length ? String(args[Number(i)]) : m));
}

// t("원문"), t("원문 {0}", 값), t("원문", { ctx: "문맥" })
export function t(ko, ...rest) {
  let ctx = "";
  const last = rest[rest.length - 1];
  if (last && typeof last === "object" && !Array.isArray(last) && Object.prototype.hasOwnProperty.call(last, "ctx")) {
    ctx = rest.pop().ctx;
  }
  const src = typeof ko === "string" ? ko : String(ko ?? "");
  const tpl = lang === "en" ? (table.get(keyOf(src, ctx)) ?? src) : src;
  return rest.length ? format(tpl, rest) : tpl;
}

// 서버 템플릿 {tpl, args} 하나를 번역한다. args 원소가 다시 {tpl, args}면(서버 ui_text — 사유·예외 문구를 인자로
// 넘긴 경우) 먼저 그것을 번역해 끼운다. 그 밖의 인자는 값이라 번역하지 않는다.
export function tMeta(meta) {
  if (!meta || typeof meta.tpl !== "string") return "";
  const args = (Array.isArray(meta.args) ? meta.args : [])
    .map((a) => (a && typeof a === "object" && typeof a.tpl === "string" ? tMeta(a) : a));
  return t(meta.tpl, ...args);
}

// 서버 페이로드의 사람용 문구 — <field>_i18n {tpl, args}가 있으면 템플릿으로, 없으면 원문으로 번역(스펙 §6-3).
export function tMsg(payload, field) {
  if (!payload) return "";
  const meta = payload[`${field}_i18n`];
  if (meta && typeof meta.tpl === "string") return tMeta(meta);
  const v = payload[field];
  return typeof v === "string" ? t(v) : (v ?? "");
}

// api.js 에러 — detail_i18n(검증 메시지 목록)이 있으면 조각별로, 없으면 detail·message 원문으로 번역.
export function tErr(err) {
  if (err && Array.isArray(err.detailI18n)) {
    return err.detailI18n.map((m) => tMeta(m)).join(" / ");
  }
  return t((err && (err.detail || err.message)) || "");
}

const ATTRS = ["title", "placeholder", "aria-label", "alt"];

// 정적 HTML 스윕(스펙 §5-2) — 텍스트 노드·속성의 앞뒤 공백을 뗀 값이 표에 있으면 바꾼다(추출기 scan_html_texts와 같은 규칙).
export function localizeDom(root) {
  if (lang !== "en" || !root) return;
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const node of nodes) {
    const parent = node.parentElement;
    if (parent && (parent.tagName === "SCRIPT" || parent.tagName === "STYLE")) continue;
    const trimmed = node.nodeValue.trim();
    if (!trimmed) continue;
    const tr = t(trimmed);
    if (tr !== trimmed) node.nodeValue = node.nodeValue.replace(trimmed, () => tr);
  }
  // 문구가 구워진 이미지(About 배너)는 언어별 파일로 교체한다 — data-src-en="img/..._en.png".
  for (const el of root.querySelectorAll("[data-src-en]")) {
    const src = el.getAttribute("data-src-en");
    if (src) el.setAttribute("src", src);
  }
  for (const el of root.querySelectorAll("*")) {
    for (const name of ATTRS) {
      const v = el.getAttribute(name);
      if (!v || !v.trim()) continue;
      const tr = t(v.trim());
      if (tr !== v.trim()) el.setAttribute(name, tr);
    }
  }
}

// 부팅(main.js boot) — 저장된 언어(없으면 브라우저 언어로 정해 저장) → 영어면 표 로드 → 정적 HTML·제목 번역.
// 어느 단계가 실패해도 한국어로 계속 부팅한다.
export async function loadI18n() {
  let pref = "";
  try { pref = (await api.get("/api/ui-language")).language || ""; } catch (_) { /* 구 서버·네트워크 — 한국어 */ }
  if (pref !== "ko" && pref !== "en") {
    pref = (navigator.language || "").toLowerCase().startsWith("ko") ? "ko" : "en";
    try { await api.put("/api/ui-language", { language: pref }); } catch (_) { /* 저장 실패해도 이번 세션은 적용 */ }
  }
  let data = null;
  if (pref === "en") {
    try {
      const r = await fetch("i18n/en.json", { cache: "no-store" });
      if (r.ok) data = await r.json();
    } catch (_) { /* 표 없음 — 한국어 */ }
  }
  setTable(pref, data);
  document.documentElement.lang = lang;
  document.title = t(document.title);
  localizeDom(document.body);
  for (const span of document.querySelectorAll("#lang-btn [data-lang]")) {
    span.classList.toggle("on", span.dataset.lang === lang);
  }
}
