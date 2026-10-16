// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/row_focus.js
// 표를 다시 그려도 키보드 포커스를 잃지 않게(탭별 기본 화면 5c — 포커스를 든 버튼이 표째 바뀌면 포커스가 body로 떨어진다). 행(tr[data-row])의
// 동작 버튼(button[data-act])이나 행 안 입력 칸에 포커스가 있으면 다시 그리기 전에 그 행 키·동작·행 순서를 기억하고(rememberFocus), 다시 그린
// 뒤 같은 행의 같은 동작 → 그 행의 다른 쓸 수 있는 버튼 → 같은 자리의 행(지운 행이면 다음 행, 맨 끝이었으면 마지막 행) → 대신 받을 요소(카드
// 제목 등) 순으로 돌려준다(restoreFocus). 그사이 포커스가 다른 곳으로 옮겨 갔으면(사용자가 옮겼으면) 건드리지 않는다. 행 키는 비교에만 쓰고
// 선택자에 넣지 않는다(서버 글이 들어 있을 수 있다).
// 부르는 곳: tabs/character/profiles.js(저장해 둔 캐릭터 표), tabs/memory.js(기억 목록·대화 목록 표), panel_window.js(패널 안 창 —
// dialog.js·modal.js·filepicker.js — 을 닫은 뒤: 창이 열린 동안 표를 다시 그렸으면 연 버튼과 같은 행·같은 동작으로). 아무것도 import하지 않는다.
// EN: Keeps keyboard focus across a table redraw — remembers the focused row control (tr[data-row], button[data-act]) before the
//     redraw and moves focus back to the same action, another usable button of that row, the row now at that position, or a
//     fallback element (the card heading). Leaves focus alone when it already moved somewhere else.
// ──────────────────────────────────────────────────────────────────────────────

/** root 안 행(tr[data-row])에 포커스가 있으면 {row, act, index}(행 키·동작 이름·행 순서), 없으면 null — 다시 그리기 전에 부른다. */
export function rememberFocus(root) {
  const el = document.activeElement;
  if (!root || !el || !root.contains(el)) return null;
  const tr = el.closest("tr[data-row]");
  if (!tr) return null;
  const rows = Array.from(root.querySelectorAll("tr[data-row]"));
  return { row: tr.dataset.row, act: el.dataset.act || "", index: rows.indexOf(tr) };
}

/** 포커스를 받을 수 있는 버튼인가 — 꺼지지 않았고 화면에 있다. */
function usable(btn) {
  return Boolean(btn) && !btn.disabled && btn.getClientRects().length > 0;
}

/** 행 안에서 포커스를 받을 버튼 — 같은 동작, 그것이 없거나 꺼졌으면 그 행의 다른 쓸 수 있는 동작 버튼(없으면 null). */
function buttonIn(tr, act) {
  const buttons = Array.from(tr.querySelectorAll("button[data-act]"));
  return buttons.find((b) => b.dataset.act === act && usable(b)) || buttons.find(usable) || null;
}

/** 다시 그린 뒤 — mark(rememberFocus의 값)가 있고 포커스가 떨어졌으면(body 또는 문서 밖) 같은 행 → 같은 자리 행 → fallback 순으로 준다.
 *  fallback이 원래 포커스를 받지 못하는 요소(제목)면 tabindex="-1"을 단다. */
export function restoreFocus(root, mark, fallback = null) {
  if (!mark || !root) return;
  const now = document.activeElement;
  if (now && now !== document.body && document.contains(now)) return;
  const rows = Array.from(root.querySelectorAll("tr[data-row]"));
  let target = null;
  const same = rows.find((tr) => tr.dataset.row === mark.row);
  if (same) target = buttonIn(same, mark.act);
  if (!target && rows.length) target = buttonIn(rows[Math.min(Math.max(mark.index, 0), rows.length - 1)], mark.act);
  target = target || fallback;
  if (!target) return;
  if (!target.matches("button, input, select, textarea, a[href]") && !target.hasAttribute("tabindex")) {
    target.setAttribute("tabindex", "-1");
  }
  target.focus();
}
