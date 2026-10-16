// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/num_field.js
// 숫자 칸 검사(보고서 U7) — 칸 정의({label, min, max, int, def})로 값의 문제(숫자 아님·정수 아님·범위 밖)를 사람 말로 내고,
// 칸 옆 사유 줄(.num-reason)을 그린다. 바꾸지 않은 저장값이 범위 밖이면 막지 않고 경고만(서버 config_service.validate_numbers와
// 같은 규칙). LLM 탭의 로컬 화면(tabs/llm.js)과 API 화면(tabs/llm/api_view.js)이 같이 쓴다 — 탭끼리는 import하지 않으므로
// gpu_util.js처럼 공용 모듈에 둔다. 범위 값은 각 탭의 칸 정의가 가진다(서버 NUMBER_RULES와 정적 테스트가 대조한다).
// EN: Numeric field checks for the LLM tab (local and API views) — plain-language problems (not a number / not an
//     integer / out of range), the reason line next to a field, and the "unchanged stored value only warns" rule that
//     mirrors the server's validate_numbers.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 칸 정의의 허용 범위 글 — 상한이 있으면 "0~2", 없으면 "0 이상". */
export function rangeText(f) {
  return f.max === undefined || f.max === null ? t("{0} 이상", f.min) : `${f.min}~${f.max}`;
}

/** 칸의 원값 — 숫자 칸에 숫자가 아닌 글을 쳤으면 브라우저가 value를 ""로 비우므로(badInput) 문제로 보이게 "?"를 돌려준다. */
export function rawOf(input) {
  return input && input.validity && input.validity.badInput ? "?" : (input ? input.value : "");
}

/** 값 하나의 문제(번역된 사유) 또는 null. 빈 칸은 문제가 아니다(기본값을 쓴다). */
export function problemOf(f, raw) {
  const text = String(raw ?? "").trim();
  if (text === "") return null;
  const n = Number(text);
  if (!Number.isFinite(n)) return t("숫자를 넣으세요");
  if (f.int && !Number.isInteger(n)) return t("정수로 넣으세요");
  if (n < f.min || (f.max !== undefined && f.max !== null && n > f.max)) return t("{0} 범위로 넣으세요", rangeText(f));
  return null;
}

/** 두 값이 같은 숫자인가(표기만 다른 "0.8"·0.8 포함). 하나라도 숫자가 아니면 글자로 비교한다. */
export function sameValue(a, b) {
  if (b === undefined || b === null) return false;
  const x = Number(String(a ?? "").trim());
  const y = Number(String(b).trim());
  if (String(a ?? "").trim() !== "" && Number.isFinite(x) && Number.isFinite(y)) return Math.abs(x - y) < 1e-9;
  return String(a ?? "").trim() === String(b).trim();
}

/**
 * 칸 하나의 상태 — "bad"(바꾼 값이 문제 → 적용을 막는다), "kept"(저장값 그대로인데 범위 밖 → 경고만), "empty"(비움 → 기본값),
 * "ok". saved는 마지막으로 저장된(또는 불러온) 값.
 */
export function stateOf(f, raw, saved) {
  if (String(raw ?? "").trim() === "") return "empty";
  if (!problemOf(f, raw)) return "ok";
  return sameValue(raw, saved) ? "kept" : "bad";
}

/**
 * 칸 옆 사유 줄을 그리고 상태를 돌려준다. input은 칸 요소, reason은 사유 span(.num-reason). bad면 칸 테두리도 빨강.
 * 문구: bad = 문제 사유, kept = 저장돼 있던 값이 범위 밖이라 그대로 둔다는 경고, empty = 비우면 쓰는 기본값.
 */
export function renderReason(f, input, reason, saved) {
  const raw = rawOf(input);
  const state = stateOf(f, raw, saved);
  input.classList.toggle("bad", state === "bad");
  if (!reason) return state;
  reason.classList.remove("bad", "warn", "info");
  if (state === "bad") {
    reason.textContent = problemOf(f, raw);
    reason.classList.add("bad");
  } else if (state === "kept") {
    reason.textContent = t("저장돼 있던 값이 권장 범위({0}) 밖입니다 — 바꾸지 않으면 그대로 저장됩니다", rangeText(f));
    reason.classList.add("warn");
  } else if (state === "empty") {
    reason.textContent = t("비우면 기본값 {0}", f.def);
    reason.classList.add("info");
  } else {
    reason.textContent = "";
  }
  return state;
}

/** 칸을 보이게 한다 — 접힌 <details> 안이면 펼치고, 화면 가운데로 굴린 뒤 초점을 준다. 숨은 화면이나, '고급 설정 보기'가 꺼져 숨은
 *  고급 카드 안의 칸(기본 화면)이면 아무것도 못 한다 — [설정 적용]이 그런 칸에 막히면 main.js가 '고급 설정 보기'를 켜고 그 칸으로 갈지 먼저
 *  묻고(창), 켠 뒤에 이 함수를 부른다(계획 7). */
export function revealField(input) {
  if (!input) return;
  const details = input.closest("details");
  if (details && !details.open) details.open = true;
  input.scrollIntoView({ block: "center" });
  input.focus();
}
