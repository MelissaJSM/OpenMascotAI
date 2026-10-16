// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/modal.js
// 대화 상자 공용(보고서 U14 접근성 규칙) — #modal-root에 제목·본문·버튼을 그리고 Esc·[✕]·바깥 클릭으로 닫는다.
// role="dialog"·aria-modal·aria-labelledby를 달고, 열면 첫 버튼에 초점을 주고 닫으면 연 자리로 초점을 돌려준다.
// 본문은 부르는 쪽이 만든 Element다(서버 문자열은 textContent로 넣어 온다) — 여기서 innerHTML에 섞는 것은 고정 틀과 번역된
// 닫기 라벨뿐이다. 한 번에 하나만 연다(파일 선택기 filepicker.js도 같은 #modal-root를 쓰지만 둘이 겹쳐 뜨지 않는다).
// 부르는 곳: tabs/monitoring/diag_bundle.js(진단 묶음 미리보기). 확인·입력(예전 브라우저 기본 창)은 이 모듈이 아니라 dialog.js의 패널 안 창이다 —
// 창이 떠 있는 동안 바탕을 잠그는(inert)·Tab을 창 안에 가두는 규칙은 아직 dialog.js에만 있다(후속).
// EN: Shared dialog — draws a titled body and action buttons into #modal-root, closes on Esc, the ✕ button or a backdrop
//     click, sets role="dialog"/aria-modal/aria-labelledby, focuses the first action and returns focus to the opener on close.
//     Server text arrives as Elements built with textContent; only the fixed frame and the translated close label go through
//     innerHTML. One window at a time (the file picker, filepicker.js, shares #modal-root but never opens on top of it).
//     Used by tabs/monitoring/diag_bundle.js (diagnostic bundle preview). Confirmations and text input (the former browser
//     dialogs) are not this module but dialog.js's in-panel dialog — locking the page behind the window (inert) and keeping
//     Tab inside it exist only in dialog.js for now (a follow-up).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/**
 * 모달을 연다. title은 번역된 제목, body는 Element, actions는 [{label, cls?, onClick?(close)}](onClick이 없으면 닫기),
 * onClose는 닫힌 뒤 한 번 불린다. 닫는 함수 close()를 돌려준다(여러 번 불러도 한 번만 닫힌다).
 */
export function openModal({ title, body, actions = [], onClose = null }) {
  const root = document.getElementById("modal-root");
  const opener = document.activeElement;
  // 고정 틀 — 외부 문자열은 섞지 않는다(제목·본문·버튼 글은 아래에서 textContent·appendChild로)
  root.innerHTML = `
    <div class="modal-backdrop"><div class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">
      <div class="row card-head"><h3 id="modal-title"></h3><span class="spacer"></span>
        <button type="button" class="modal-close" aria-label="${t("닫기")}" title="${t("닫기")}">✕</button></div>
      <div class="modal-body"></div>
      <div class="row modal-actions"><span class="spacer"></span></div>
    </div></div>`;
  const backdrop = root.querySelector(".modal-backdrop");
  root.querySelector("#modal-title").textContent = title;
  root.querySelector(".modal-body").appendChild(body);
  let closed = false;

  /** 모달이 열린 동안 Esc → 닫기(보고서 U14). 닫힐 때 떼어 낸다. */
  const onKey = (e) => { if (e.key === "Escape") { e.preventDefault(); close(); } };

  /** 닫는다 — 키 처리기를 떼고 #modal-root를 비운 뒤 연 자리로 초점을 돌려주고 onClose를 한 번 부른다. */
  function close() {
    if (closed) return;
    closed = true;
    document.removeEventListener("keydown", onKey);
    root.innerHTML = "";
    if (opener && typeof opener.focus === "function" && document.contains(opener)) opener.focus();
    if (onClose) onClose();
  }

  document.addEventListener("keydown", onKey);
  root.querySelector(".modal-close").addEventListener("click", close);
  // 바깥(어두운 바탕)을 누르면 닫는다 — 창 안을 누른 것은 무시
  backdrop.addEventListener("click", (e) => { if (e.target === backdrop) close(); });
  const bar = root.querySelector(".modal-actions");
  for (const a of actions) {
    const b = document.createElement("button");
    b.type = "button";
    b.textContent = a.label;
    if (a.cls) b.className = a.cls;
    b.addEventListener("click", () => (a.onClick ? a.onClick(close, b) : close()));
    bar.appendChild(b);
  }
  const first = bar.querySelector("button") || root.querySelector(".modal-close");
  if (first) first.focus();
  return close;
}
