// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/reload.js
// 페이지 새로 읽기 — 폼을 저장된 설정으로 다시 채워야 할 때(데이터 탭 [서버 설정 처음으로]·[백업에서 되돌리기]·데이터 표의 serverSettings
// 셀 편집, [변경 취소]·언어 전환, 캐릭터 프로필 불러오기). 탭의 applyConfig는 "목록에 없는 값은 화면 유지" 규칙이라 부분 갱신으로는 덜
// 반영되므로 통째로 새로 읽는다(보고서 D6·U18). 새로 읽은 뒤 돌아갈 탭·안내 한 줄(사이드바 알림)과 데이터 탭이 쓰는 것(데이터 표 테이블
// sqlTable, 그 결과를 다시 둘 카드 결과 줄 sqlLine과 '▸ 자세히' 원문 sqlTech)은 sessionStorage로 넘기고(main.js boot·tabs/sql.js·
// tabs/sql/browser.js가 reloadState()로 받는다), 저장소가 막혀 있으면 조용히 생략한다.
// 탭 모듈을 import하지 않는다 — dirty.js처럼 어디서든 import할 수 있어야 한다.
// EN: Full page reload for "re-read the saved settings" flows (settings reset, restore from a backup, serverSettings cell edit,
//     discard changes, language switch, loading a character profile). The tab to return to, a one-line notice and the Data
//     tab's extras (table, result line, detail lines) ride across the reload in sessionStorage; everything degrades
//     gracefully when storage is blocked.
// ──────────────────────────────────────────────────────────────────────────────
import * as dirty from "./dirty.js";

const KEY = "oma.reload";
let taken;                  // undefined = 아직 안 꺼냄, null = 넘겨받은 것 없음, 객체 = 직전 페이지가 넘긴 상태

/**
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 한 번 받는다
 * (sqlLine — 데이터 탭이 notice를 다시 둘 카드 결과 줄 id, 없으면 사이드바 알림뿐 · sqlTech — 그 줄의 '▸ 자세히' 원문 목록).
 * 미적용 경고(beforeunload)는 내지 않는다 — 부르는 쪽이 이미 묻거나(변경 취소·언어) 서버 값이 바뀌었다(초기화·복원).
 */
export function reloadPage(state = {}) {
  try { window.sessionStorage.setItem(KEY, JSON.stringify(state)); } catch (_) { /* 저장 불가 — 첫 탭으로 돌아간다 */ }
  dirty.rebase();
  location.reload();
}

/** 직전 reloadPage가 넘긴 상태(없으면 null). 처음 부를 때 저장소에서 꺼내 지우고, 그 뒤로는 같은 값을 돌려준다. */
export function reloadState() {
  if (taken !== undefined) return taken;
  taken = null;
  try {
    const raw = window.sessionStorage.getItem(KEY);
    window.sessionStorage.removeItem(KEY);
    const value = raw ? JSON.parse(raw) : null;
    if (value && typeof value === "object" && !Array.isArray(value)) taken = value;
  } catch (_) { taken = null; }
  return taken;
}
