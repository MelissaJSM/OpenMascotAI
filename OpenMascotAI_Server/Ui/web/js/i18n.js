// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/i18n.js
// 관리 패널 웹 UI의 번역 계층 — t()(고정 문구)·tMeta/tMsg/tErr(서버가 보낸 {tpl, args} 문구)·localizeDom(정적 HTML 스윕).
// main.js boot가 맨 먼저 loadI18n()을 불러 표(i18n/en.json)를 올리고, 이후 모든 탭 모듈이 t()·tMsg()·tErr()를 쓴다.
// EN: Translation layer for the web admin panel — Korean source strings are the keys, en.json is the
//     table. t() for fixed UI text, tMeta/tMsg/tErr for server-sent {tpl, args} messages, localizeDom()
//     for the static HTML sweep. main.js calls loadI18n() first thing in boot; every tab imports t().
// ──────────────────────────────────────────────────────────────────────────────
// 웹 UI 문자열 조회(스펙 2026-09-15 ui-i18n §5). 한국어 원문이 키 — 영어가 아니거나 표에 없으면 원문.
// 추출기(scripts/i18n)가 t()의 문자열 리터럴 인자를 키로 모은다: 리터럴로 쓰고, 값은 {0} 자리표시자 + 인자로 넘긴다.
// 모듈 최상위 상수에서 t()를 부르지 않는다(표가 로드되기 전에 평가돼 원문으로 굳는다) — 상수는 원문 + // loc-key, 쓰는 곳에서 t(상수).
import { api, NO_REASON } from "./api.js";

let lang = "ko";
let table = new Map();          // `${ctx}\u0001${ko}` → en

/** 표의 조회 키 — 문맥(ctx)과 원문을 제어문자 U+0001로 이어 붙인다(원문에 나올 수 없는 구분자). */
const keyOf = (ko, ctx) => `${ctx || ""}\u0001${ko}`;

/** 현재 UI 언어 — "ko" | "en". main.js 언어 토글이 다음 언어를 정할 때 읽는다. */
export function language() { return lang; }

// 부팅(loadI18n)·테스트 공용 — 영어가 아니거나 표가 없으면 한국어.
/**
 * 번역 표를 교체한다. language가 "en"이고 data.entries([{ko, en, ctx?}])가 배열일 때만 영어 모드,
 * 그 밖에는 표를 비우고 한국어 모드. en이 빈 문자열인 항목(미번역)은 넣지 않아 t()가 원문을 돌려준다.
 */
export function setTable(language, data) {
  lang = language === "en" && data && Array.isArray(data.entries) ? "en" : "ko";
  table = new Map();
  if (lang !== "en") return;
  for (const e of data.entries) {
    if (e && typeof e.ko === "string" && typeof e.en === "string" && e.en) table.set(keyOf(e.ko, e.ctx), e.en);
  }
}

/** 템플릿의 {0}·{1}… 자리표시자를 args로 치환한다. 인자가 모자란 자리는 그대로 둔다(번역 표 오류를 눈에 보이게). */
function format(tpl, args) {
  return tpl.replace(/\{(\d+)\}/g, (m, i) => (Number(i) < args.length ? String(args[Number(i)]) : m));
}

// t("원문"), t("원문 {0}", 값), t("원문", { ctx: "문맥" })
/**
 * 고정 UI 문구 번역. ko는 한국어 원문(=키, 리터럴로 써야 추출기가 모은다). 나머지 인자는 {0}… 치환값이며
 * 마지막 인자가 {ctx}를 가진 객체면 같은 원문을 문맥별로 다르게 번역하는 키 접미로 쓴다.
 * 한국어 모드이거나 표에 없으면 원문(치환만 적용)을 돌려준다.
 */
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
/** 서버 ui_fields/ui_text가 만든 {tpl, args} 하나를 문자열로(중첩 인자는 재귀 번역). 형태가 아니면 빈 문자열. */
export function tMeta(meta) {
  if (!meta || typeof meta.tpl !== "string") return "";
  const args = (Array.isArray(meta.args) ? meta.args : [])
    .map((a) => (a && typeof a === "object" && typeof a.tpl === "string" ? tMeta(a) : a));
  return t(meta.tpl, ...args);
}

// 서버 페이로드의 사람용 문구 — <field>_i18n {tpl, args}가 있으면 템플릿으로, 없으면 원문으로 번역(스펙 §6-3).
/** payload[field]를 화면 문구로 — payload[`${field}_i18n`]이 있으면 tMeta, 없으면 원문 문자열을 t()로. 문자열이 아니면 값 그대로. */
export function tMsg(payload, field) {
  if (!payload) return "";
  const meta = payload[`${field}_i18n`];
  if (meta && typeof meta.tpl === "string") return tMeta(meta);
  const v = payload[field];
  return typeof v === "string" ? t(v) : (v ?? "");
}

// api.js 에러 — detail_i18n(검증 메시지 목록)이 있으면 조각별로, 없으면 detail·message 원문으로 번역.
/** api.js가 던진 Error를 사용자용 한 줄로. detailI18n 조각은 " / "로 잇는다. err가 없으면 빈 문자열. */
export function tErr(err) {
  if (err && Array.isArray(err.detailI18n)) {
    return err.detailI18n.map((m) => tMeta(m)).join(" / ");
  }
  // 관리 패널이 답했는데 사유가 없는 응답(본문 없는 500 등 — api.js가 err.status만 단다)은 쉬운 한 줄 — 요청 원문("POST /api/… → 500")은
  // 기본 화면에 내지 않는다(err.message — 부르는 쪽이 '▸ 자세히'·서버 기록에 둔다)
  if (err && !err.detail && err.status) return t(NO_REASON);
  return t((err && (err.detail || err.message)) || "");
}

// 번역 대상 속성 — 화면·툴팁에 보이는 것만. 추출기(scan_html_texts)의 속성 목록과 맞춰야 한다.
const ATTRS = ["title", "placeholder", "aria-label", "alt"];

// 정적 HTML 스윕(스펙 §5-2) — 텍스트 노드·속성의 앞뒤 공백을 뗀 값이 표에 있으면 바꾼다(추출기 scan_html_texts와 같은 규칙).
/**
 * root 아래 정적 HTML을 제자리 번역한다(영어 모드에서만). <script>/<style> 안은 건너뛰고,
 * data-src-en 이미지는 영어판으로 갈아 끼운다. 부팅 때 document.body 한 번 — 탭이 그린 동적 DOM은 t()로 번역돼 온다.
 */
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

/** 주소창 ?lang= 값 — "ko"·"en"이면 그 값, 그 밖(없음 포함)이면 "". 그 창에서만 쓰고 저장하지 않는다
 *  (스펙 2026-10-13 control-panel-ui §7 — 검사·촬영용. 지정 창에서 언어 토글을 누르면 저장하지 않고 주소창 지정만 바꾼다 — 저장하지 않는 점은 view.js의 ?view=와 같다). */
export function langFromQuery(search) {
  const v = new URLSearchParams(search || "").get("lang");
  return v === "ko" || v === "en" ? v : "";
}

// 부팅(main.js boot) — 주소창 ?lang=(저장 안 함) 또는 저장된 언어(없으면 브라우저 언어로 정해 저장) → 영어면 표 로드 →
// 정적 HTML·제목 번역. 어느 단계가 실패해도 한국어로 계속 부팅한다.
/**
 * 부팅 진입점(main.js boot의 첫 await). 주소창 ?lang=이 있으면 그것(조회·저장 없이), 없으면
 * /api/ui-language → 필요하면 브라우저 언어로 정해 저장 →
 * 영어면 i18n/en.json 로드 → setTable → <html lang>·제목·정적 DOM·언어 토글 표시까지 갱신한다.
 * 탭 DOM이 그려지기 전에 끝나야 탭의 t() 호출이 표를 본다.
 */
export async function loadI18n() {
  let pref = langFromQuery(location.search);   // 주소창 지정 — 그 창에서만, 저장하지 않는다
  if (!pref) {
    try { pref = (await api.get("/api/ui-language")).language || ""; } catch (_) { /* 구 서버·네트워크 — 한국어 */ }
    if (pref !== "ko" && pref !== "en") {
      pref = (navigator.language || "").toLowerCase().startsWith("ko") ? "ko" : "en";
      try { await api.put("/api/ui-language", { language: pref }); } catch (_) { /* 저장 실패해도 이번 세션은 적용 */ }
    }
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
