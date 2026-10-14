// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/essentials.js
// 필수 파일 키(Core/manager/registry.py build_essential_registry)의 쉬운 이름(스펙 2026-10-13 control-panel-ui §4-3) — 홈 '처음 설정' ①과
// [시작] 확인 창이 쓰고, 다운로드 탭이 쉬운 이름으로 바뀌는 탭별 기본 화면 단계에서 같은 표를 쓴다. 엔진 원래 이름(llama.cpp·
// GptSoVits·FFmpeg…)은 기본 화면에 쓰지 않는다(공통 설계 §5-3 — '▸ 자세히'에만). 등록부와 같은 키인지 웹 계약 테스트가 대조한다.
// 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 탭 모듈을 import하지 않는다.
// EN: Plain names of the essential-file keys, used by the home's first-time setup and the [Start] confirm (the Downloads tab later).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

export const ESSENTIAL_NAMES = {
  LlamaCpp: "대화 엔진 (모든 그래픽카드)", // loc-key
  LlamaCppCuda: "대화 엔진 (NVIDIA 전용, 선택)", // loc-key
  GptSoVits: "목소리 엔진", // loc-key
  Ffmpeg: "소리 변환 도구", // loc-key
  Emotion: "감정 분석 모델", // loc-key
  Asr: "음성 인식 모델", // loc-key
  Speaker: "내 목소리 인식 모델", // loc-key
};

/** 필수 파일 키 목록 → 쉬운 이름을 쉼표로 이은 글(번역). 표에 없는 키는 그대로(등록부와 표가 어긋나면 테스트가 잡는다). */
export function essentialNames(keys) {
  return (keys || [])
    .map((k) => (Object.prototype.hasOwnProperty.call(ESSENTIAL_NAMES, k) ? t(ESSENTIAL_NAMES[k]) : String(k)))
    .join(", ");
}
