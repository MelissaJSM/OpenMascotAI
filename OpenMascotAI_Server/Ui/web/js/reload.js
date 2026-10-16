// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/reload.js
// 페이지 새로 읽기 — 폼을 저장된 설정으로 다시 채워야 할 때(데이터 탭 [서버 설정 처음으로]·[백업에서 되돌리기]·데이터 표의 serverSettings
// 셀 편집, [변경 취소]·언어 전환, 캐릭터 프로필 불러오기). 탭의 applyConfig는 "목록에 없는 값은 화면 유지" 규칙이라 부분 갱신으로는 덜
// 반영되므로 통째로 새로 읽는다(보고서 D6·U18). 새로 읽은 뒤 돌아갈 탭·안내 한 줄(사이드바 알림)과 데이터 탭이 쓰는 것(데이터 표 테이블
// sqlTable, 그 결과를 다시 둘 카드 결과 줄 sqlLine과 '▸ 자세히' 원문 sqlTech)은 sessionStorage로 넘기고(main.js boot·tabs/sql.js·
// tabs/sql/browser.js가 reloadState()로 받는다), 저장소가 막혀 있으면 조용히 생략한다.
// 새로 읽는 창에 넣을 '사라지는 것' 줄(reloadLossLines·inputLossLine — 적용하지 않은 설정 변경·저장하지 않은 입력, 계획 7 — 스펙 2026-10-13
// control-panel-ui §5-2)도 여기 둔다 — 새로 읽는 창(변경 취소·언어·프로필 불러오기·백업에서 되돌리기·서버 설정 처음으로·설정 칸 저장)이 같은
// 글을 쓴다. 입력을 남기는 길("[취소]를 누르고 먼저 저장하세요")은 그 일이 저장한 입력을 그대로 둘 때만 붙인다 — 백업에서 되돌리기는 데이터
// 파일을 통째로 바꿔 먼저 저장한 기억 메모·기억·프로필도 사라지므로 붙이지 않는다({ keepHint: false }).
// 탭 모듈을 import하지 않는다 — dirty.js처럼 어디서든 import할 수 있어야 한다.
// EN: Full page reload for "re-read the saved settings" flows (settings reset, restore from a backup, serverSettings cell edit,
//     discard changes, language switch, loading a character profile). The tab to return to, a one-line notice and the Data
//     tab's extras (table, result line, detail lines) ride across the reload in sessionStorage; everything degrades
//     gracefully when storage is blocked.
// ──────────────────────────────────────────────────────────────────────────────
import * as dirty from "./dirty.js";
import * as unsaved from "./unsaved.js";
import { t } from "./i18n.js";

const KEY = "oma.reload";
let taken;                  // undefined = 아직 안 꺼냄, null = 넘겨받은 것 없음, 객체 = 직전 페이지가 넘긴 상태

/**
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, focus?, refWarnings?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 받는다
 * (refWarnings — 프로필 불러오기의 목소리 파일 경고 {tpl, args} 목록: 목소리·듣기 탭이 그 줄에 단다, tabs/ttsfilter.js ·
 * focus — 새로 읽은 뒤 포커스를 줄 요소 id: 누른 버튼·그 일의 카드 제목, 없으면 지금 탭 버튼 — main.js focusAfterReload ·
 * sqlLine — 데이터 탭이 notice를 다시 둘 카드 결과 줄 id, 없으면 사이드바 알림뿐 · sqlTech — 그 줄의 '▸ 자세히' 원문 목록).
 * 미적용·저장하지 않은 입력 경고(beforeunload)는 내지 않는다(dirty.release·unsaved.release) — 부르는 쪽이 이미 묻거나(변경 취소·언어·프로필
 * 불러오기·설정 칸 저장·초기화·복원 — 사라지는 것은 그 창이 reloadLossLines로 말한다) 서버 값이 바뀌었다.
 */
export function reloadPage(state = {}) {
  try { window.sessionStorage.setItem(KEY, JSON.stringify(state)); } catch (_) { /* 저장 불가 — 첫 탭으로 돌아간다 */ }
  dirty.release();             // 떠나기로 했다 — 미적용 경고를 끈다(창이 이미 말했거나 서버 값이 바뀌었다)
  unsaved.release();           // 저장하지 않은 입력 경고도 끈다(창이 이미 말했다)
  location.reload();
}

/** 페이지를 새로 읽는 창에 넣을 줄 — 적용하지 않은 설정 변경(dirty.js)이 있으면 그 줄, 저장하지 않은 입력(unsaved.js)이 있으면 그 이름(과 남기는
 *  길 — inputLossLine의 opts.keepHint). 없는 것은 빼고 돌려준다 — 창 본문 목록에 펼쳐 넣는다(...reloadLossLines()). */
export function reloadLossLines(opts = {}) {
  return [dirty.isDirty() ? t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.") : "", inputLossLine(opts)]
    .filter(Boolean);
}

/** 저장하지 않은 입력이 있으면 그 이름 한 줄(페이지를 새로 읽는 창), 없으면 "". keepHint(기본 참)면 남기는 길("[취소]를 누르고 먼저 저장")까지 —
 *  그 일이 먼저 저장한 입력을 그대로 둘 때만 맞는 말이다. 백업에서 되돌리기는 데이터 파일을 통째로 바꿔 저장한 입력도 사라지므로 거짓으로 부른다. */
export function inputLossLine({ keepHint = true } = {}) {
  const inputs = unsaved.names();
  if (!inputs) return "";
  return keepHint ? t("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.", inputs)
    : t("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다.", inputs);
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
