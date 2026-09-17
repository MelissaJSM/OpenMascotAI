// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_paths.js
// 경로 문자열 유틸 — 참조 음성 탭(ttsfilter/ref_audio.js)이 쓴다.
// LLM 탭의 모델 경로 위젯·자동 선택 헬퍼는 2026-09-02 드롭다운화로 사라졌다(llm/model_select.js).
// EN: Tiny path-string helpers (basename/dirOf) used by ttsfilter/ref_audio.js.
// ──────────────────────────────────────────────────────────────────────────────

/** 마지막 경로 구분자(슬래시 또는 역슬래시)의 위치. 없으면 -1. */
function sepIndex(p) {
  return Math.max(p.lastIndexOf("/"), p.lastIndexOf("\\"));
}

/** 경로의 마지막 요소(파일명). */
export function basename(p) {
  const i = sepIndex(p);
  return i < 0 ? p : p.slice(i + 1);
}

/** 경로의 디렉터리 부분(구분자 앞까지). 구분자가 없으면 빈 문자열. */
export function dirOf(p) {
  const i = sepIndex(p);
  return i < 0 ? "" : p.slice(0, i);
}
