// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/paths.js
// 경로 문자열 유틸(basename·dirOf — 슬래시·역슬래시 둘 다 구분자). 탭 모듈끼리는 서로 import하지 않으므로 공용 모듈에 둔다 — 예전에는
// 대화 모델 탭의 tabs/llm/model_paths.js였고 목소리 탭이 그것을 가져다 썼다(5a 최종 검토에서 옮김). 모델 경로 위젯·자동 선택 헬퍼는
// 2026-09-02 드롭다운화로 사라졌다(tabs/llm/model_select.js).
// 부르는 곳: tabs/ttsfilter/ref_audio.js(목소리 파일 칸 — 파일 이름·풍선·파일 선택기 시작 폴더). 아무것도 import하지 않는다.
// EN: Tiny shared path-string helpers (basename/dirOf) — used by ttsfilter/ref_audio.js; a non-tab module so tabs never import
//     each other.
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
