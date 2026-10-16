// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/modal.js
// 대화 상자 공용(보고서 U14 접근성 규칙) — #modal-root에 제목·본문·창 안 알림 줄·버튼을 그리고 Esc·[✕]·바깥 클릭으로 닫는다.
// role="dialog"·aria-modal·aria-labelledby(제목)를 달고, 열면 첫 버튼에 초점을 준다. 창이 떠 있는 동안 바탕(앱)은 inert — 누를 수도, Tab으로
// 갈 수도, 화면 낭독기가 읽을 수도 없다 — 이고 Tab·Shift+Tab은 창 안에서만 돈다. 창 글을 눌러도 포커스는 창 틀에 남는다. 닫으면 연 자리로 초점을
// 돌려준다 — 연 요소가 사라졌거나 숨었으면 fallback·카드 제목·탭 제목·사이드바 버튼 순(body로 떨어지지 않는다). 바탕 잠그기·Tab 가두기·포커스
// 돌려주기는 dialog.js와 같은 공용 도우미 panel_window.js다(계획 6이 후속으로 미뤄 둔 것 — 계획 6 마무리에서 했다). 위에 확인·입력 창(dialog.js,
// #dialog-root)이 떠 있는 동안은 키를 받지 않는다 — 그 창의 Esc가 이 창까지 닫지 않고 Tab은 그 창 안에서 돈다(이미 처리된 키
// defaultPrevented도 건너뛴다). 버튼의 onClick은 (close, 그 버튼, say)를 받는다 — say(글)은 창 안 알림 줄(role="status")에 한 줄: 창이 떠 있는
// 동안 사이드바 알림은 inert라 화면 낭독기가 읽지 못한다.
// 창에 온 것이 아닌 누름은 받지 않는다(6단계 최종 검토 — 확인 창과 같은 규칙): 바깥 누르기는 바탕에서 눌렀다 바탕에서 뗀 것만(창 글에서 시작한
// 끌기가 바탕에서 끝나도 닫지 않는다 — panel_window.js cancelOnBackdrop), 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)은 [✕]·하는 일
// 버튼·바탕에서 받지 않고(창을 연 [진단 묶음 저장]을 두 번 누르면 둘째 누름이 막 뜬 창의 바탕에 떨어져 창이 번쩍 닫혔다), 누르고 있던 Enter의
// 반복은 버튼을 누르지 않는다(창을 연 Enter를 누른 채면 첫 버튼 [저장]이 눌려 미리보기를 읽기도 전에 저장했다). 누르고 있던 Esc의 반복도 이 창을
// 닫지 않는다(위 확인 창을 닫은 Esc를 누른 채면 이 창까지 닫혔다 — 8단계 검토). 바탕을 눌러도 포커스는 창에 남는다.
// 본문은 부르는 쪽이 만든 Element다(서버 문자열은 textContent로 넣어 온다) — 여기서 innerHTML에 섞는 것은 고정 틀과 번역된
// 닫기 라벨뿐이다. 한 번에 하나만 연다(파일 선택기 filepicker.js도 같은 #modal-root를 쓰지만 둘이 겹쳐 뜨지 않는다).
// 부르는 곳: tabs/monitoring/diag_bundle.js(진단 묶음 미리보기). 확인·입력(예전 브라우저 기본 창)은 이 모듈이 아니라 dialog.js의 패널 안 창이다.
// EN: Shared dialog — draws a titled body, an in-window status line and action buttons into #modal-root, closes on Esc, the ✕
//     button or a backdrop click, sets role="dialog"/aria-modal/aria-labelledby and focuses the first action. While it is open
//     the rest of the page is inert and Tab/Shift+Tab stay inside; clicking its text keeps focus in the window; on close focus
//     returns to the opener or a sensible fallback (never the body). The page lock, Tab trap and focus return are the helpers
//     shared with dialog.js (panel_window.js — the follow-up left by plan 6, done in its finishing step). While a confirm/input
//     dialog (dialog.js) is open on top, this window ignores keys (its Esc never closes this one; already handled keys are
//     skipped too). onClick gets (close, button, say) — say(text) writes the in-window status line, since the sidebar notice
//     is inert (not read aloud) while the window is open. Like the confirm dialog it ignores input not meant for it: the
//     backdrop closes only on a press and release both on it, the second click of a double-click is ignored on [✕], the
//     action buttons and the backdrop, a held Enter's repeats press nothing and a held Esc's repeats (after it closed a
//     confirm dialog on top) do not close this window. Server text arrives as Elements built
//     with textContent; only the fixed frame and the translated close label go through innerHTML. One window at a time
//     (the file picker, filepicker.js, shares #modal-root but never opens on top of it). Used by
//     tabs/monitoring/diag_bundle.js (diagnostic bundle preview).
//     Confirmations and text input (the former browser dialogs) are not this module but dialog.js's in-panel dialog.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";
import { announce, cancelOnBackdrop, dialogIsOpen, focusBack, lockBackground, rememberOpener, tabStops, trapTab, unlockBackground }
  from "./panel_window.js";

/**
 * 모달을 연다. title은 번역된 제목, body는 Element, actions는 [{label, cls?, onClick?(close, button, say)}](onClick이 없으면 닫기 — say(글)은
 * 창 안 알림 줄에 한 줄, 빈 글이면 거둔다), onClose는 닫힌 뒤 한 번 불린다, fallback은 연 요소가 사라졌을 때 포커스를 받을 요소(없으면 카드
 * 제목·탭 제목·사이드바 버튼). 닫는 함수 close()를 돌려준다(여러 번 불러도 한 번만 닫힌다).
 */
export function openModal({ title, body, actions = [], onClose = null, fallback = null }) {
  const root = document.getElementById("modal-root");
  const at = rememberOpener(fallback);   // 연 자리 — 틀을 그리기 전에(포커스가 아직 연 버튼에 있을 때) 기억한다
  // 고정 틀 — 외부 문자열은 섞지 않는다(제목·본문·버튼 글은 아래에서 textContent·appendChild로)
  root.innerHTML = `
    <div class="modal-backdrop"><div class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">
      <div class="row card-head"><h3 id="modal-title"></h3><span class="spacer"></span>
        <button type="button" class="modal-close" aria-label="${t("닫기")}" title="${t("닫기")}">✕</button></div>
      <div class="modal-body"></div>
      <p class="modal-msg" role="status"></p>
      <div class="row modal-actions"><span class="spacer"></span></div>
    </div></div>`;
  const backdrop = root.querySelector(".modal-backdrop");
  const box = root.querySelector(".modal");
  const msg = root.querySelector(".modal-msg");
  box.tabIndex = -1;                     // 창 글(제목·본문)을 누르면 포커스가 창 틀로 — body로 떨어지지 않는다(틀은 Tab 순서 밖)
  root.querySelector("#modal-title").textContent = title;
  root.querySelector(".modal-body").appendChild(body);
  let closed = false;
  let quiet = [];                        // 이 창이 잠근 바탕(lockBackground) — 닫을 때 그것만 푼다

  /** 창 안 알림 줄에 한 줄(빈 글이면 거둔다) — 닫힌 뒤에는 아무것도 하지 않는다. */
  const say = (text) => { if (!closed) announce(msg, text, () => !closed); };

  /** 모달이 열린 동안 Esc → 닫기(보고서 U14), Tab·Shift+Tab은 창 안에서, 누르고 있던 Enter의 반복은 막는다(버튼을 누르지 않는다 — Space의
   *  반복은 굴려 읽는 글 칸을 계속 굴리게 둔다: 버튼은 Space를 뗄 때 한 번만 눌린다). 누르고 있던 Esc의 반복도 닫지 않는다 — 위에 뜬 확인 창을
   *  닫은 Esc를 누른 채면 그 반복이 이 창까지 닫았다(8단계 검토). 위에 뜬 확인 창이 받는 키와 이미 처리된 키(defaultPrevented)는 건드리지
   *  않는다. 닫힐 때 떼어 낸다. */
  const onKey = (e) => {
    if (e.defaultPrevented || dialogIsOpen()) return;
    if (e.repeat && (e.key === "Enter" || e.key === "Escape")) {
      e.preventDefault();
    } else if (e.key === "Escape") {
      e.preventDefault();
      close();
    } else if (e.key === "Tab") {
      trapTab(e, box, tabStops(box));
    }
  };

  /** 닫는다 — 키 처리기를 떼고, 바탕을 풀고, #modal-root를 비운 뒤 연 자리로 초점을 돌려주고 onClose를 한 번 부른다. */
  function close() {
    if (closed) return;
    closed = true;
    document.removeEventListener("keydown", onKey);
    unlockBackground(quiet);
    root.innerHTML = "";
    focusBack(at);
    if (onClose) onClose();
  }

  document.addEventListener("keydown", onKey);
  // 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)은 [✕]·하는 일 버튼에서 받지 않는다 — 창을 연 버튼을 두 번 누르면 둘째 누름이 막 뜬
  // 창에 떨어진다. 키보드로 누른 것은 detail 0이라 그대로다
  root.querySelector(".modal-close").addEventListener("click", (e) => { if (e.detail > 1) return; close(); });
  // 바깥(어두운 바탕)을 눌렀다가 바탕에서 뗀 것만 닫는다 — 창 글에서 시작한 끌기(글 고르기)나 둘째 누름은 아니다(공용 도우미 — 확인 창과 같은 규칙)
  cancelOnBackdrop(backdrop, close);
  const bar = root.querySelector(".modal-actions");
  for (const a of actions) {
    const b = document.createElement("button");
    b.type = "button";
    b.textContent = a.label;
    if (a.cls) b.className = a.cls;
    b.addEventListener("click", (e) => {
      if (e.detail > 1) return;
      if (a.onClick) a.onClick(close, b, say);
      else close();
    });
    bar.appendChild(b);
  }
  // 바탕을 잠근다(앱 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root, 연결 끊김 배너는 빼고). 그다음 포커스를 창 안 첫 버튼으로
  quiet = lockBackground([root, document.getElementById("dialog-root")]);
  const first = bar.querySelector("button") || root.querySelector(".modal-close");
  if (first) first.focus();
  return close;
}
