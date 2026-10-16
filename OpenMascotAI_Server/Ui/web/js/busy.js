// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/busy.js
// 바쁜 버튼(요청 중·재생 중·받는 중) 공용 도우미(5a 최종 검토) — disabled 대신 aria-disabled="true"와 .is-busy를 단다. 방금 누른 버튼이
// disabled가 되면 키보드 사용자의 포커스가 body로 떨어져, 일이 끝난 뒤 Tab을 처음부터 다시 눌러야 한다. aria-disabled는 포커스를 그대로 두고
// 화면 낭독기에는 지금 쓸 수 없는 버튼으로 읽힌다. 모양은 style.css의 .is-busy 한 규칙(흐리게·'일하는 중' 커서, 올리고 눌러도 바뀌지
// 않음 — 공통 버튼 규칙이 .is-busy를 빼고 반응한다, 포커스 테두리는 그대로). 바쁜 동안의 누름(Enter·Space 포함)은 부르는 쪽이 무시한다
// (isBusy 또는 자기 상태). .is-busy만 본다 — 알림의 글자 버튼(notice.js)은 aria-disabled를 다른 뜻(누를 곳이 아님)으로 쓰고 이 도우미를
// 쓰지 않는다. 진짜 disabled(이 OS에서 못 받는 항목 등)는 건드리지 않는다.
// 부르는 곳: main.js([설정 적용] — 저장·다시 시작하는 동안 바쁨, 바뀐 것이 없으면 아래 setBlocked — 계획 7),
// tabs/ttsfilter/preview.js([미리 듣기]), tabs/asr.js([정확한 모델 받기]), tabs/llm/api_view.js([연결 확인]·API 키 [삭제]),
// tabs/llm/model_select.js([합친 모델 만들기]·[합친 모델 삭제]·[모델 폴더 열기] — 6단계 Task 3·4 검토),
// tabs/library.js(다운로드 줄 [받기]·[취소]·[전부 받기]), tabs/devices/remote.js(넣을 주소 [복사]·접속 코드 [만들기]·[끄기]·[복사]).
// 탭별 기본 화면 5c부터 tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])·tabs/character/profiles.js(누른 [프로필로 저장]·[불러오기]·
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도, 5d부터 tabs/sql/auto_backup.js([폴더 열기])·tabs/sql/chat_export.js([대화 내보내기])·
// tabs/sql.js(데이터 탭 누른 버튼)·tabs/sql/browser.js([선택 행 삭제])·tabs/update.js([새 버전 확인] — 확인하는 동안, [지금 업데이트]·[취소])도 부른다.
// 6단계 마무리부터 tabs/monitoring/diag_bundle.js([진단 묶음 저장] — 미리보기를 받는 동안, 미리보기 창의 [저장] — zip을 받는 동안)도.
// 지금은 누를 수 없는 버튼(setBlocked·isBlocked — 탭별 기본 화면 5d): 일하는 중이 아니라 조건이 맞지 않는 것(서버가 켜져 있을 때의 데이터 탭
// [백업에서 되돌리기])도 같은 aria-disabled에 .is-blocked(흐리게·'안 됨' 커서)를 단다 — 포커스가 남고, 까닭은 부르는 쪽이 보이는 글로 두고
// aria-describedby로 잇는다(까닭이 풍선뿐이면 풍선 — [설정 적용]). 부르는 곳: tabs/sql.js, main.js([설정 적용] — 바뀐 것이 없을 때).
// 아무것도 import하지 않는다.
// EN: Shared busy-button helper — marks a button busy with aria-disabled="true" plus the .is-busy class (dimmed, progress cursor,
//     no hover/press feedback, focus ring kept) instead of `disabled`, so keyboard focus stays on the button just pressed. Callers
//     ignore presses while busy. notice.js's aria-disabled text button is a different use and never gets .is-busy.
// ──────────────────────────────────────────────────────────────────────────────

/** 버튼을 바쁨으로 두거나(on) 푼다 — aria-disabled="true"와 .is-busy를 함께 달고 뗀다. disabled는 건드리지 않는다. btn이 없으면 아무것도 안 한다. */
export function setBusy(btn, on) {
  if (!btn) return;
  btn.classList.toggle("is-busy", Boolean(on));
  if (on) btn.setAttribute("aria-disabled", "true");
  else btn.removeAttribute("aria-disabled");
}

/** 버튼이 바쁨인가(.is-busy) — 바쁜 동안의 누름을 무시할 때 본다. btn이 없으면 false. */
export function isBusy(btn) {
  return Boolean(btn) && btn.classList.contains("is-busy");
}

/** 버튼을 지금은 누를 수 없음으로 두거나(on) 푼다 — aria-disabled="true"와 .is-blocked. 풀 때 바쁨(.is-busy) 중이면 aria-disabled는 남긴다
 *  (setBusy(btn, false)는 aria-disabled를 늘 거두므로 바쁨을 푼 뒤에 다시 부른다). disabled는 건드리지 않는다. btn이 없으면 아무것도 안 한다. */
export function setBlocked(btn, on) {
  if (!btn) return;
  btn.classList.toggle("is-blocked", Boolean(on));
  if (on) btn.setAttribute("aria-disabled", "true");
  else if (!btn.classList.contains("is-busy")) btn.removeAttribute("aria-disabled");
}

/** 버튼이 지금은 누를 수 없음인가(.is-blocked) — 누름을 받아 까닭을 알릴 때 본다. btn이 없으면 false. */
export function isBlocked(btn) {
  return Boolean(btn) && btn.classList.contains("is-blocked");
}
