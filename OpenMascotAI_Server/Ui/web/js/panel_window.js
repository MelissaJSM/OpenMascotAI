// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/panel_window.js
// 패널 안 창 공용 도우미(계획 6 마무리) — 확인·입력 창(dialog.js, #dialog-root)과 진단 묶음 미리보기(modal.js)·파일 고르기(filepicker.js)
// 창(#modal-root)이 같은 규칙을 쓴다:
//   · 바탕 잠그기(lockBackground·unlockBackground) — 창이 떠 있는 동안 body의 다른 자식(앱·아래 창 틀)을 inert로: 누를 수도, Tab으로 갈
//     수도, 화면 낭독기가 읽을 수도 없다. 창 틀(keep)·SCRIPT·연결 끊김 배너(NEVER_LOCKED — 누를 것이 없는 알림 줄)는 건드리지 않고, 이 모듈이
//     잠그지 않았는데 이미 inert인 것(남이 잠근 것)도
//     건드리지 않는다. 겹쳐 뜬 창(미리보기 위의 확인 창, 확인 창이 떠 있는 동안 늦게 열린 미리보기)은 요소마다 잠근 창 수를 세어 — 마지막
//     창이 닫힐 때만 푼다(먼저 닫힌 창이 다른 창의 바탕을 풀지 않게).
//   · Tab 가두기(trapTab·tabStops) — Tab·Shift+Tab이 창 안의 Tab 자리에서만 돈다(끝에서 처음으로, 처음에서 끝으로 — 창 밖이나 창 틀에
//     포커스가 있으면 Shift+Tab은 끝으로, Tab은 처음으로).
//   · 연 자리 기억과 돌려주기(rememberOpener·focusBack) — 닫으면 연 요소로. 그 요소가 사라졌거나(표를 다시 그림) 꺼졌거나 숨었으면 같은 표의
//     같은 행·같은 동작(row_focus.js) → fallback → 연 요소가 있던 카드의 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 — body로 떨어지지 않는다.
//     그 자리들이 모두 아직 잠긴 바탕 안이면(다른 패널 안 창이 아직 떠 있다 — 확인 창이 떠 있는 동안 그 아래 늦게 열린 미리보기 창) 그 창의 첫
//     Tab 자리(없으면 창 틀)로 — 포커스가 이미 그 창 안이면 그대로 둔다.
//   · 바깥(어두운 바탕) 누르기(cancelOnBackdrop) — 바탕에서 눌렀다 바탕에서 뗀 것만 취소, 두 번 누르기의 둘째 누름(click.detail 2 이상)은 받지
//     않고, 바탕을 눌러도 포커스는 창에 남는다. 세 창이 같은 규칙이다(예전에는 확인 창만 — 미리보기는 창 안에서 시작한 끌기나 창을 연 버튼의
//     둘째 누름에도 닫혔다).
//   · 창 안에서 새로 누른 것(freshPress) — 창을 연 버튼을 두 번 누르면 둘째 누름(detail 2)과 dblclick이 막 뜬 창의 그 자리(파일 고르기의 목록
//     항목)에 떨어진다. 창이 열린 뒤 창 안에서 한 번이라도 새로(detail 1) 누른 뒤의 두 번 누르기만 받는다.
//   · 창 안 알림 줄(announce) — role="status" 줄에 한 줄. 같은 글이 또 오면 비웠다가 다음 프레임에 다시 써서 화면 낭독기가 다시 읽게 한다.
//   · 누르고 있던 Enter(holdEnterRepeats) — 창이 닫히면 포커스가 연 버튼으로 돌아간다. 창을 닫은 Enter(파일 고르기의 파일 줄·창 버튼)를
//     누르고 있으면 그 반복이 연 버튼을 다시 눌러 창이 또 열렸다(계획 8 — scripts/ui/check_panel_behavior.py). 그 Enter를 떼거나 다른 키를 새로
//     누를 때까지 반복을 버린다 — focusBack이 건다.
//   · 위에 뜬 확인 창(dialogIsOpen) — #dialog-root(z-index 110)는 #modal-root(100) 위에 뜬다. 확인 창이 떠 있는 동안 아래 창은 키를 받지 않는다.
// 부르는 곳: dialog.js·modal.js·filepicker.js. row_focus.js만 import한다.
// EN: Shared helpers of the in-panel windows (dialog.js on #dialog-root, the diagnostics preview in modal.js and the file picker in
//     filepicker.js on #modal-root): lock the rest of the page with `inert` (window roots and scripts are kept, elements someone else
//     made inert are left alone, and each locked element counts the windows holding it so stacked windows unlock correctly), trap
//     Tab/Shift+Tab inside a window, remember the opener and give focus back on close (opener → same table row/action → fallback →
//     card heading → tab heading → active sidebar button → a panel window still open — never the body), the backdrop rule
//     shared by all three windows (press and release both on the backdrop, never the second click of a double-click, focus
//     stays in the window), a "fresh press" filter for double-clicks that started on the opener, an announcing status line, and
//     whether a confirm/input dialog (always on top) is open.
// ──────────────────────────────────────────────────────────────────────────────
import { rememberFocus, restoreFocus } from "./row_focus.js";

const locks = new Map();         // 이 모듈이 잠근 요소 → 그 요소를 잠가 둔 창 수(겹쳐 뜬 창 — 마지막 창이 닫힐 때만 푼다)
// 잠그지 않는 바탕 — 연결 끊김 배너(index.html #conn-banner, role="status")는 누를 것이 없는 알림 줄이라 창이 떠 있어도 화면 낭독기가 바로
// 읽게 둔다(예전에는 창이 닫힌 뒤에야 끊김을 알렸다 — 관리 패널 5d 후속, 계획 8)
const NEVER_LOCKED = ["conn-banner"];

/** 바탕을 잠근다 — body의 자식 중 창 틀(keep)·SCRIPT가 아닌 것을 inert로. 이 모듈이 잠그지 않았는데 이미 inert인 것(남이 잠근 것)은 건드리지
 *  않는다. 이 창이 잠근 요소 목록을 돌려준다 — 닫을 때 unlockBackground에 그대로 넘긴다. */
export function lockBackground(keep) {
  const quiet = [];
  for (const el of Array.from(document.body.children)) {
    if (keep.includes(el) || el.tagName === "SCRIPT" || NEVER_LOCKED.includes(el.id)) continue;
    const held = locks.get(el) || 0;
    if (!held && el.inert) continue;
    locks.set(el, held + 1);
    el.inert = true;
    quiet.push(el);
  }
  return quiet;
}

/** lockBackground가 잠근 것을 푼다 — 다른 창도 잠가 둔 요소는 그 창이 닫힐 때까지 inert로 둔다. */
export function unlockBackground(quiet) {
  for (const el of quiet) {
    const held = (locks.get(el) || 1) - 1;
    if (held > 0) {
      locks.set(el, held);
    } else {
      locks.delete(el);
      el.inert = false;
    }
  }
}

/** 창 안의 Tab 자리 — 버튼·입력 칸·고르기 칸·펼침 제목(summary)·링크·tabindex 0(목록 항목·굴려 읽는 글 칸). 꺼진 것·숨은 것(접힌 칸 안
 *  포함)은 뺀다. 문서 순서다. */
export function tabStops(box) {
  return Array.from(box.querySelectorAll('button, input, select, textarea, summary, a[href], [tabindex="0"]'))
    .filter((el) => !el.disabled && el.checkVisibility());
}

/** Tab·Shift+Tab을 창(box) 안의 Tab 자리(stops — 문서 순서)에서 돌린다 — 끝에서 처음으로, 처음에서 끝으로. 포커스가 창 밖이거나 창 틀
 *  (창 글을 누름 — tabindex=-1)에 있으면 Shift+Tab은 끝으로, 창 밖에서 Tab은 처음으로. 그 밖의 이동은 브라우저 그대로. */
export function trapTab(e, box, stops) {
  if (!stops.length) return;
  const first = stops[0];
  const last = stops[stops.length - 1];
  const inside = box.contains(document.activeElement);
  if (e.shiftKey && (!inside || document.activeElement === first || document.activeElement === box)) {
    e.preventDefault();
    last.focus();
  } else if (!e.shiftKey && (!inside || document.activeElement === last)) {
    e.preventDefault();
    first.focus();
  }
}

/** 확인·입력 창(dialog.js — #dialog-root)이 떠 있는가. 그 창은 #modal-root 창(진단 묶음 미리보기·파일 고르기)보다 위라, 그동안 아래 창은 키를
 *  받지 않는다(Esc는 확인 창만 닫고, Tab은 확인 창 안에서 돈다). */
export function dialogIsOpen() {
  const root = document.getElementById("dialog-root");
  return Boolean(root && root.firstElementChild);
}

/** 지금 포커스를 든 요소 — body·문서 밖이면 null(돌려줄 곳이 없다). */
export function focusedElement() {
  const el = document.activeElement;
  return el && el !== document.body && document.contains(el) ? el : null;
}

/** 포커스를 받을 수 있는가 — 문서 안에 있고, 꺼지지 않았고, inert 안이 아니고, 화면에 보인다. */
function usable(el) {
  return Boolean(el) && el.isConnected && !el.disabled && !el.closest("[inert]") && el.checkVisibility();
}

/** el에 포커스 — 원래 포커스를 받지 못하는 요소(제목)면 tabindex="-1"을 단다. 실제로 갔으면 true. */
function focusOn(el) {
  if (!usable(el)) return false;
  if (!el.matches("button, input, select, textarea, a[href]") && !el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
  el.focus();
  return document.activeElement === el;
}

/** 상자(카드·탭 구역) 안의 보이는 첫 제목 — 상자가 사라졌으면 null. */
function headingOf(box) {
  if (!box || !box.isConnected) return null;
  return Array.from(box.querySelectorAll("h2, h3")).find((h) => h.checkVisibility()) || null;
}

/** 창을 열 때 — 지금 포커스를 든 요소(연 요소)와 그것이 사라지거나 꺼졌을 때 대신 받을 자리(같은 표의 같은 행·카드·탭·fallback)를 기억한다.
 *  창 틀을 그리기 전에 부른다(포커스가 아직 연 요소에 있을 때). 돌려준 값은 닫을 때 focusBack에 넘긴다. */
export function rememberOpener(fallback = null) {
  const opener = focusedElement();
  const table = opener ? opener.closest("table") : null;
  const grid = table ? table.parentElement : null;       // 표째 다시 그려도 남는 자리(표를 감싼 칸)
  return { opener, grid, mark: grid ? rememberFocus(grid) : null, card: opener ? opener.closest(".card") : null,
           section: opener ? opener.closest(".tab") : null, fallback };
}

/** 아직 떠 있고 포커스를 받을 수 있는(잠기지 않은) 패널 안 창 — 확인·입력 창(#dialog-root) 또는 미리보기·파일 고르기 창(#modal-root). 없으면 null. */
function openWindow() {
  return Array.from(document.querySelectorAll("#dialog-root .dialog, #modal-root .modal")).find((box) => usable(box)) || null;
}

/** 창을 닫은 뒤의 포커스 — 연 요소 → 같은 표의 같은 행·같은 동작 → fallback → 카드 제목 → 탭 첫 제목 → 지금 탭의 사이드바 버튼.
 *  그 자리들이 모두 아직 잠긴 바탕 안이면(다른 패널 안 창이 아직 떠 있다 — 확인 창이 떠 있는 동안 그 아래 늦게 열린 미리보기 창이 남았다)
 *  그 창의 첫 Tab 자리, 없으면 창 틀로 — 포커스가 이미 그 창 안이면(아래 창이 저절로 닫혔다) 그대로 둔다. body로 떨어지지 않는다.
 *  바탕을 푼 뒤에 부른다(inert 안에는 포커스를 줄 수 없다). */
export function focusBack(at) {
  holdEnterRepeats();
  if (focusOn(at.opener)) return;
  if (at.mark && at.grid && at.grid.isConnected) {
    restoreFocus(at.grid, at.mark, null);
    if (at.grid.contains(document.activeElement)) return;
  }
  for (const el of [at.fallback, headingOf(at.card), headingOf(at.section), document.querySelector(".nav-btn.active")]) {
    if (focusOn(el)) return;
  }
  const open = openWindow();
  if (open && !open.contains(document.activeElement) && !focusOn(tabStops(open)[0])) focusOn(open);
}

/** 창이 닫힌 뒤 누르고 있던 Enter의 반복(keydown repeat — 막지 않으면 따라오는 keypress가 포커스를 받은 버튼을 누른다)을 버린다. 그 Enter를
 *  떼거나(keyup) 다른 키를 새로 누르면(반복이 아닌 keydown — 누르고 있던 Enter는 이미 뗐다) 거둔다. 창을 마우스로 닫았으면 반복이 오지 않아
 *  첫 새 누름에 거둔다 — 새 누름은 막지 않는다. */
function holdEnterRepeats() {
  const off = () => {
    document.removeEventListener("keydown", onDown, true);
    document.removeEventListener("keyup", onUp, true);
  };
  const onDown = (e) => {
    if (e.key === "Enter" && e.repeat) {
      e.preventDefault();
      e.stopImmediatePropagation();
    } else if (!e.repeat) {
      off();
    }
  };
  const onUp = (e) => { if (e.key === "Enter") off(); };
  document.addEventListener("keydown", onDown, true);
  document.addEventListener("keyup", onUp, true);
}

/** 바깥(어두운 바탕) 누르기로 cancel() — 바탕에서 눌렀다 바탕에서 뗀 것만(창 안에서 시작한 끌기 — 글 고르기 — 가 바탕에서 끝나거나, 바탕에서
 *  누른 채 창 안에서 떼면 닫지 않는다). 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)은 받지 않는다 — 창을 연 버튼을 두 번 누르면 둘째
 *  누름이 막 뜬 창의 바탕에 떨어져 읽기도 전에 창이 닫혔다. 바탕을 눌러도 포커스는 창에 남는다(mousedown의 기본 동작 — 포커스를 body로
 *  옮기기 — 를 막는다). 세 창(dialog.js·modal.js·filepicker.js)이 같은 규칙이다. */
export function cancelOnBackdrop(backdrop, cancel) {
  let downOnBackdrop = false;
  let upOnBackdrop = false;
  backdrop.addEventListener("pointerdown", (e) => { downOnBackdrop = e.target === backdrop; });
  backdrop.addEventListener("pointerup", (e) => { upOnBackdrop = e.target === backdrop; });
  backdrop.addEventListener("mousedown", (e) => { if (e.target === backdrop) e.preventDefault(); });
  backdrop.addEventListener("click", (e) => {
    if (e.target === backdrop && downOnBackdrop && upOnBackdrop && e.detail <= 1) cancel();
    downOnBackdrop = false;
    upOnBackdrop = false;
  });
}

/** 창(box) 안에서 새로 누른 누름인가를 가르는 함수를 돌려준다 — 한 번 누른 것(click.detail 1)·키보드로 누른 것(detail 0)은 늘 받고, 두 번
 *  누르기의 둘째 누름(detail 2 이상)과 dblclick은 창이 열린 뒤 이 창 안에서 새로(mousedown.detail 1) 누른 적이 있을 때만 받는다. 창을 연
 *  버튼을 두 번 누르면 둘째 누름이 막 뜬 창의 그 자리(파일 고르기 목록의 파일·폴더)에 떨어져 읽기도 전에 파일을 골라 닫거나 폴더로
 *  들어갔다 — 그 둘째 누름은 창 안에서 시작한 두 번 누르기가 아니다. 창 안에서 시작한 두 번 누르기(파일을 두 번 눌러 고르기)는 그대로다. */
export function freshPress(box) {
  let pressed = false;
  box.addEventListener("mousedown", (e) => { if (e.detail <= 1) pressed = true; }, true);
  return (e) => e.detail <= 1 || pressed;
}

/** 창 안 알림 줄(role="status")에 한 줄 — 빈 글이면 거둔다. 같은 글이 또 오면 비웠다가 다음 프레임에 다시 써서 화면 낭독기가 다시 읽게
 *  한다(그사이 창이 닫혔으면 — open()이 false — 다시 쓰지 않는다). */
export function announce(el, text, open) {
  if (!text || el.textContent !== text) {
    el.textContent = text;
    return;
  }
  el.textContent = "";
  requestAnimationFrame(() => { if (open()) el.textContent = text; });
}
