// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/util.js
// 목소리·듣기 탭 공용 소형 유틸 — 라디오/셀렉트 HTML 조립·읽기·쓰기, 진릿값 해석, 읽을 언어 이름(코드 → 쉬운 이름).
// tabs/ttsfilter.js의 잡동사니 섹션을 그대로 옮겼다 (ref_audio.js·llm/web_search.js·memory.js도 함께 쓴다).
// EN: Small shared helpers — radio/select markup, read/write, truthy parsing and spoken-language names (ttsfilter.js,
//     ref_audio.js, llm/web_search.js, memory.js).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "../../i18n.js";

/** 읽을 언어 코드 → 화면 이름(자동·한국어·일본어·중국어·영어). 모르는 코드는 그대로. '한국어'는 언어 토글의 같은 말과 영어가 달라
 *  문맥 번역(읽을 언어). */
export function langName(code) {
  switch (code) {
    case "auto": return t("자동");
    case "ko": return t("한국어", { ctx: "읽을 언어" });
    case "ja": return t("일본어");
    case "zh": return t("중국어");
    case "en": return t("영어");
    default: return String(code);
  }
}

/** 언어 코드 배열을 option 목록 HTML로 — 값은 코드(저장되는 값 그대로), 글은 langName. */
export function langOptionsHtml(codes) {
  return codes.map((c) => `<option value="${c}">${langName(c)}</option>`).join("");
}

/** 라디오 한 개의 HTML 조각. */
export function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

/** 문자열 배열을 option 목록 HTML로. */
export function optionsHtml(values) {
  return values.map((v) => `<option value="${v}">${v}</option>`).join("");
}

/** 같은 name의 라디오 input 배열. */
export function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}

/** 체크된 라디오의 value가 "yes"인지 — 예/아니오 라디오 읽기. */
export function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}

/** 예/아니오 라디오를 value(boolean)에 맞춰 체크한다(change 이벤트는 나지 않는다). */
export function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

/** select에 value를 대소문자 무시로 맞춘다. 목록에 없는 값은 무시. */
export function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다. 목록에 없는 값은 무시한다 (findText < 0 분기와 같은 취지).
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

// DB는 tinyint(0/1), config.json은 bool/문자열로 올 수 있다 — 둘 다 받는다
/** 서버가 준 불리언 표기(0/1·"0"·"false"·bool)를 boolean으로 해석한다. */
export function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
