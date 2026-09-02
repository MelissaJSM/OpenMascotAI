// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_paths.js
// 경로 문자열 유틸 — 참조 음성 탭(ttsfilter/ref_audio.js)이 쓴다.
// LLM 탭의 모델 경로 위젯·자동 선택 헬퍼는 2026-09-02 드롭다운화로 사라졌다(llm/model_select.js).
// ──────────────────────────────────────────────────────────────────────────────

function sepIndex(p) {
  return Math.max(p.lastIndexOf("/"), p.lastIndexOf("\\"));
}

export function basename(p) {
  const i = sepIndex(p);
  return i < 0 ? p : p.slice(i + 1);
}

export function dirOf(p) {
  const i = sepIndex(p);
  return i < 0 ? "" : p.slice(0, i);
}
