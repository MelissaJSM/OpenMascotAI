// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/hidden_values.js
// 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7) — '고급 설정 보기'가 꺼져 있을 때, 탭 구역 안 고급 칸(levels.js settingAttrs가
// 단 data-setting 표시가 data-level="advanced" 안에 있는 칸)에 저장된 값이 서버 기본값(GET /api/config의 defaults)과 다르면 그 구역 맨
// 아래에 한 줄을 단다 — "고급 설정에서 바꾼 값이 N개 있습니다 (이름, …)" + [보기](goto.js goTab — '고급 설정 보기'를 켜고 첫 칸으로).
//   · 지금 화면이 아닌 쪽([hidden] 안 — 대화 모델 탭의 이 컴퓨터/외부 서비스 화면)의 칸은 세지 않는다. 같은 키의 칸이 여럿이면 한 번.
//   · 그래픽카드 구성에 따라 정해지는 키(defaults_ignore)와 기본값이 없는 키는 비교하지 않는다.
//   · 같다는 판정은 서버 저장 판정(Core/manager/config_service._same_setting)과 같다 — 켜기·끄기는 형까지, 숫자는 수로(0.8 == "0.8"),
//     나머지(목록·객체 포함)는 내용으로. 캐시 양자화는 빈 값(기본 — llama.cpp가 f16으로 쓴다)과 화면이 저장하는 f16을 같게 본다(NORMALIZE).
//   · 이름은 NOTICE_NAMES의 쉬운 말(고급 칸의 이름표는 기술 용어를 그대로 둔다). 칸이 있는 고급 키는 모두 여기 있어야 한다(웹 계약 테스트).
//     이름이 없는 키는 세지 않는다 — 서버가 defaults_ignore를 비워 보내도 GPU_INDEX 같은 원래 키 이름이 기본 화면에 나오지 않는다.
//   · 저장된 값 기준이다 — 폼에서 바꾸고 아직 적용하지 않은 값은 [설정 적용]이 끝난 뒤 refresh가 다시 읽어 반영한다. [설정 적용]을 잇달아
//     누르면 늦게 온 앞 응답(옛 저장값)은 요청 번호로 버린다(refreshSeq).
//   · [보기]는 알림 글을 설명으로 가리킨다(aria-describedby) — 화면 낭독기가 버튼에서 무엇을 보러 가는지 함께 읽는다.
// 고급 칸의 이름표(기술 용어 그대로)에는 이 쉬운 이름을 괄호로 덧붙인다(labelPlainNames — 둘이 서로를 품으면 덧붙이지 않는다): 알림에서 [보기]로
// 옮겨 간 칸이 알림이 말한 칸인지 잇기 어려웠다("대화 길이" → 이름표 "컨텍스트", 관리 패널 7단계 후속 — 계획 8).
// 부르는 곳: main.js(boot — 설정을 읽으면 remember, 탭을 그린 뒤 install·labelPlainNames, [설정 적용] 성공 뒤 refresh). 다시 그리는 때:
// oma:view-changed(view.js)·oma:provider-mode-view(대화 모델 탭 화면 전환)·oma:levels-changed(칸 단계가 바뀜 — 외부 서비스
// '사용자 정의'의 주소 칸, tabs/llm/api_view.js).
// EN: Hidden-values notice — while "Show advanced" is off, each tab section whose advanced setting fields hold saved values that
//     differ from the server defaults gets one line ("N values changed in advanced settings (names)") and a [Show] button that
//     turns the advanced view on and jumps to the first field (described by the notice text). Same equality rule as the
//     server's _same_setting; keys without a plain name are never listed and a late /api/config answer is dropped.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { goTab } from "./goto.js";
import { levelOf } from "./levels.js";
import { isAdvanced } from "./view.js";
import { t } from "./i18n.js";

// 고급 설정 키 → 알림에 쓰는 쉬운 이름(원문 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()).
// 컨텍스트 크기는 이 컴퓨터·외부 서비스 화면 모두 '대화 길이'다(외부 서비스 쪽은 '외부 서비스 주소'처럼 그 접두어를 붙인다). 이름에
// '기억'은 쓰지 않는다 — '기억' 탭과 헷갈린다(예전 '대화 기억 길이'·'대화 기억 압축' → '대화 길이'·'대화 캐시 압축').
export const NOTICE_NAMES = {
  CONTEXT: "대화 길이", // loc-key
  CPU_THREADS: "CPU 스레드 수", // loc-key
  CACHE_QUANT: "대화 캐시 압축", // loc-key
  GPU_LAYERS: "그래픽카드에 올릴 층 수", // loc-key
  MTP_ENABLED: "빠른 생성", // loc-key
  SWA_FULL: "답 시작 지연 줄이기", // loc-key
  BACKEND: "대화 엔진 종류", // loc-key
  SPLIT_MODE: "여러 그래픽카드 나누기 방식", // loc-key
  LLM_TEMPERATURE: "창의성", // loc-key
  LLM_TOP_K: "단어 후보 수", // loc-key
  LLM_TOP_P: "단어 후보 범위", // loc-key
  LLM_MIN_P: "최소 단어 확률", // loc-key
  LLM_REPETITION_PENALTY: "반복 줄이기", // loc-key
  LLM_PRESENCE_PENALTY: "새 주제 늘리기", // loc-key
  LLM_FREQUENCY_PENALTY: "같은 단어 줄이기", // loc-key
  API_BASE_URL: "외부 서비스 주소", // loc-key
  API_CONTEXT_TOKENS: "외부 서비스 대화 길이", // loc-key
  API_PRICE_INPUT: "입력 단가", // loc-key
  API_PRICE_OUTPUT: "출력 단가", // loc-key
  API_PRICE_CACHE: "캐시 읽기 단가", // loc-key
  API_DAILY_TOKEN_BUDGET: "하루 사용량 한도", // loc-key
  OBSERVE_API_CALLS_PER_HOUR: "리얼톡 시간당 호출 한도", // loc-key
  FILTER_USE_GPU: "감정 분석 처리 장치", // loc-key
  ASR_MODEL: "음성 인식 모델 크기", // loc-key
};

// 비교 전에 표기를 맞추는 키 — 화면이 저장하는 값과 기본값의 표기가 다르지만 뜻이 같은 것
const NORMALIZE = {
  CACHE_QUANT: (v) => (v === "" || v === null || v === undefined ? "f16" : v),   // 빈 값 = llama.cpp 기본(f16)
};

let saved = {};              // 저장된 값(GET /api/config의 config)
let defaults = {};           // 서버 기본값(GET /api/config의 defaults)
let ignore = new Set();      // 비교하지 않는 키(GET /api/config의 defaults_ignore)
let pending = false;         // 다시 그리기가 잡혀 있나 — 같은 순간의 알림 여럿을 한 번으로
let refreshSeq = 0;          // refresh 요청 번호 — 늦게 온 앞 요청의 응답(옛 저장값)이 새 응답을 덮지 않게

/** 설정 값 → 유한한 수, 숫자로 못 읽으면 null(서버 _as_number와 같은 규칙 — 불리언·빈 글자·목록은 숫자가 아니다). */
function asNumber(v) {
  if (typeof v === "number") return Number.isFinite(v) ? v : null;
  if (typeof v === "string" && v.trim() !== "") {
    const n = Number(v.trim());
    return Number.isFinite(n) ? n : null;
  }
  return null;
}

/** 목록·객체의 내용 비교용 글자 — 객체 키 순서와 무관하게. */
function canonical(v) {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    return "{" + Object.keys(v).sort().map((k) => JSON.stringify(k) + ":" + canonical(v[k])).join(",") + "}";
  }
  return JSON.stringify(v === undefined ? null : v);
}

/** 설정 값 두 개가 같은가 — 서버 config_service._same_setting과 같다: 켜기·끄기는 형까지(false ≠ 0), 둘 다 숫자면 수로
 *  (차이 1e-9 이하), 나머지는 내용으로. */
export function sameSetting(a, b) {
  if (typeof a === "boolean" || typeof b === "boolean") return a === b;
  const na = asNumber(a);
  const nb = asNumber(b);
  if (na !== null && nb !== null) return Math.abs(na - nb) <= 1e-9;
  return canonical(a) === canonical(b);
}

/** key의 값을 비교용 표기로(NORMALIZE에 없으면 그대로). */
function normalize(key, v) {
  return Object.prototype.hasOwnProperty.call(NORMALIZE, key) ? NORMALIZE[key](v) : v;
}

/** 저장값이 기본값과 다른 고급 키인가 — 기본값이 없거나 비교에서 빼는 키, 알림 이름(NOTICE_NAMES)이 없는 키는 거짓(이름 없는 키를 세면
 *  원래 키 이름이 기본 화면에 나온다 — defaults_ignore가 비어 와도 GPU_INDEX 같은 키가 새지 않게). */
function differs(key) {
  const has = (o) => Object.prototype.hasOwnProperty.call(o, key);
  if (!has(NOTICE_NAMES) || ignore.has(key) || levelOf(key) !== "advanced" || !has(defaults) || !has(saved)) return false;
  return !sameSetting(normalize(key, saved[key]), normalize(key, defaults[key]));
}

/** 탭 구역 안에서 숨은 고급 칸의 바뀐 키(화면 순서, 같은 키는 한 번) — 지금 화면이 아닌 쪽([hidden] 안)과 고급이 아닌 칸은 뺀다. */
export function changedKeys(section) {
  const out = [];
  const seen = new Set();
  for (const el of section.querySelectorAll("[data-setting]")) {
    if (!el.closest('[data-level="advanced"]') || el.closest("[hidden]")) continue;
    for (const key of el.dataset.setting.split(" ")) {
      if (seen.has(key)) continue;
      seen.add(key);
      if (differs(key)) out.push(key);
    }
  }
  return out;
}

/** 탭 구역마다 알림 줄을 맞춘다 — '고급 설정 보기'가 켜져 있거나 바뀐 값이 없으면 숨긴다. 줄은 구역 맨 끝(.hidden-values). */
function render() {
  pending = false;
  for (const section of document.querySelectorAll("#content > section.tab")) {
    const keys = isAdvanced() ? [] : changedKeys(section);
    let box = section.querySelector(":scope > .hidden-values");
    if (!keys.length) {
      if (box) box.hidden = true;
      continue;
    }
    if (!box) {
      box = document.createElement("div");
      box.className = "row hidden-values";
      section.append(box);
    }
    const tab = section.id.replace(/^tab-/, "");
    const text = document.createElement("span");
    text.className = "muted";
    text.id = `hidden-values-${tab}`;
    text.textContent = t("고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})", keys.length,
                         keys.map((k) => t(NOTICE_NAMES[k])).join(", "));
    const show = document.createElement("button");
    show.type = "button";
    show.textContent = t("보기");
    show.title = t("'고급 설정 보기'를 켜고 그 칸으로 갑니다");
    show.setAttribute("aria-describedby", text.id);       // 화면 낭독기가 "보기" 다음에 무엇을 보러 가는지(알림 글)를 읽는다
    show.addEventListener("click", () => goTab(tab, keys[0]));
    box.replaceChildren(text, show);
    box.hidden = false;
  }
}

/** 고급 칸 이름표에 숨긴 값 알림의 쉬운 이름을 괄호로 덧붙인다 — 한 키만 가진 고급 칸(data-setting이 하나, data-level="advanced")의 이름표
 *  (label·legend — 묶음 칸은 바로 아래 legend)에, 이름표와 쉬운 이름이 서로를 품지 않을 때만("빠른 생성 (MTP)"·"빠른 생성", "주소"·"외부 서비스
 *  주소"는 덧붙이지 않는다). 이름표는 고급 화면용 기술 용어 그대로 둔다(5a 결정). 부팅 때 탭 DOM을 그린 뒤 한 번(main.js) — 이미 단 이름표는
 *  건너뛴다. 사용자 글이 아닌 고정 이름표라 textContent로만 단다. */
export function labelPlainNames() {
  for (const el of document.querySelectorAll('[data-setting][data-level="advanced"]')) {
    const keys = el.dataset.setting.split(" ");
    if (keys.length !== 1 || !Object.prototype.hasOwnProperty.call(NOTICE_NAMES, keys[0])) continue;
    const label = el.matches("fieldset") ? el.querySelector(":scope > legend") : el.querySelector("label, legend");
    if (!label || label.querySelector(".plain-name")) continue;
    const name = t(NOTICE_NAMES[keys[0]]);
    const own = label.textContent.trim().toLowerCase();
    const plain = name.toLowerCase();
    if (!own || own.includes(plain) || plain.includes(own)) continue;
    const span = document.createElement("span");
    span.className = "plain-name muted";
    span.textContent = ` (${name})`;
    label.append(span);
  }
}

/** 다시 그리기를 잡는다 — 화면 전환 알림이 여럿 겹쳐도 한 번, 탭이 DOM을 다 바꾼 뒤에. */
function schedule() {
  if (pending) return;
  pending = true;
  setTimeout(render, 0);
}

/** 받은 GET /api/config 응답을 기억한다(main.js boot — 탭을 그리기 전에 읽은 응답). 기본값 표가 없으면(옛 서버·표를 못 만듦)
 *  비교할 것이 없어 알림도 없다. */
export function remember(cfg) {
  saved = (cfg && cfg.config && typeof cfg.config === "object") ? cfg.config : {};
  defaults = (cfg && cfg.defaults && typeof cfg.defaults === "object") ? cfg.defaults : {};
  ignore = new Set(Array.isArray(cfg && cfg.defaults_ignore) ? cfg.defaults_ignore : []);
}

/** 부팅(main.js — 탭 DOM이 그려진 뒤) 한 번 — 기억한 응답(remember)으로 알림을 그리고, 화면이 바뀔 때마다 다시 그린다. */
export function install() {
  for (const name of ["oma:view-changed", "oma:provider-mode-view", "oma:levels-changed"]) window.addEventListener(name, schedule);
  render();
}

/** [설정 적용]이 성공한 뒤(main.js) — 저장된 값을 다시 읽어 알림을 맞춘다. 읽지 못하면 지난 판정을 둔다. [설정 적용]을 잇달아 눌러
 *  요청이 겹치면 마지막 요청의 응답만 쓴다 — 늦게 온 앞 응답(옛 저장값)은 버린다(refreshSeq). */
export async function refresh() {
  const seq = ++refreshSeq;
  let cfg;
  try {
    cfg = await api.get("/api/config");
  } catch (_) {
    return;
  }
  if (seq !== refreshSeq) return;        // 더 나중 요청이 나갔다 — 이 응답은 옛 저장값일 수 있다
  remember(cfg);
  render();
}
