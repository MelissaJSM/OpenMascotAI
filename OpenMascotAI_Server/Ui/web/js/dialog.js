// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/dialog.js
// 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3, 공통 설계 2026-10-13 user-centered-ui §5-4) — 브라우저 기본 창
// (confirm·prompt·alert)을 대신하는 창 하나. 제목은 하려는 일("…할까요?"), 본문 목록은 무엇이 바뀌거나 지워지는지·남는 것·되돌릴 수
// 있는지, 버튼은 [취소]와 하는 일 이름(동사 — "모두 지우기"·"다시 시작" 등, 위험한 일이면 빨강). 입력이 필요한 곳(예전 prompt)은 같은
// 창의 입력 칸이다.
//   · confirmDialog(spec) → Promise<boolean>(하는 일 버튼이면 true), promptDialog(spec) → Promise<string|null>(취소면 null). 부르는 쪽은
//     예전 confirm·prompt 한 줄을 await 한 줄로 바꾼다. spec = {title, items?, confirm, cancel?, danger?, focusCancel?, followUp?, fallback?}
//     + 입력 창은 {label, value?, maxLength?}. 글은 모두 부르는 쪽이 t()로 번역해 넘기고 여기서는 textContent로만 넣는다(서버·사용자 글이 HTML로
//     해석되지 않게). items의 한 줄은 글 하나 또는 {text, label?, user?, warn?} — user는 사용자 데이터(data-user-text — 기본 화면 글
//     검사에서 뺀다, 기억 내용·파일 이름 등), warn은 노란 줄. 빈 값(조건에 따라 빠진 줄)은 건너뛴다. 문장 끝 부호로 끝나지 않는 줄 끝에는
//     화면에 안 보이는 ". "를 붙인다 — 화면 낭독기가 본문 목록(창 설명)을 한 문장으로 이어 읽지 않게(보이는 글은 그대로).
//   · 접근성: role="alertdialog"(확인)·"dialog"(입력) + aria-modal="true", 제목은 aria-labelledby, 본문 목록은 aria-describedby. 열면
//     포커스를 창 안으로 — 위험한 일이거나 focusCancel(누르지 않았는데 뜨는 창 — 저장이 끝나 묻는 다시 시작 창: 그 전에 누르던 Enter가
//     읽기도 전에 답하지 않게, 빨강은 아니다)이면 [취소], 입력 창이면 입력 칸(글을 골라 둔다), 그 밖에는 하는 일 버튼. Tab·Shift+Tab은
//     창 안에서만 돈다 — 본문 목록이 창 높이를 넘으면(좁은 창·긴 목록) 목록도 Tab 자리에 들어와 키보드로 굴린다. 창 글(제목·본문)을
//     눌러도 포커스는 창 틀에 남는다(body로 떨어지지 않게). Esc와 바깥(어두운 바탕) 누르기는 취소다 — Esc는 아래 #modal-root 창(진단 묶음
//     미리보기·파일 고르기)까지 닫지 않고, 바깥 누르기는 바탕에서 눌렀다 바탕에서 뗀 것만이다. 한글 조합 중(isComposing·keyCode 229)의
//     Enter·Esc는 조합 몫. 창이 떠 있는 동안 바탕(body의 다른 자식)은 inert — 누를 수도, 화면 낭독기가 읽을 수도 없다. 누르고 있던 키의
//     반복(Enter·Space)과 창을 열기 전에 누른 Enter(연 쪽이 keydown을 막지 않았으면 따라오는 keypress)는 창 버튼을 누르지 않는다 — 창을
//     연 Enter로 창의 버튼까지 눌리지 않게. 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)도 창 버튼·바탕에서 받지 않는다 — 창을
//     연 버튼을 두 번 누르면 둘째 누름이 막 뜬 창(두 번 묻는 창의 둘째 창 포함)에 떨어져 읽기도 전에 답하거나 닫았다. 키보드로 누른 것
//     (detail 0)은 그대로다.
//   · 닫으면 포커스를 연 요소로 돌려준다. 그 요소가 사라졌거나(표를 다시 그림) 꺼졌거나 숨었으면 같은 표의 같은 행·같은 동작
//     (row_focus.js) → spec.fallback → 연 요소가 있던 카드의 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 순 — body로 떨어지지
//     않는다. 포커스를 돌려준 다음에 답을 넘긴다(그 뒤 부르는 쪽이 옮기는 포커스가 이긴다).
//   · 한 번에 하나 — 창이 떠 있는 동안 온 요청은 줄을 서서 앞 창이 닫힌 뒤 열린다(브라우저 기본 창처럼 차례로 묻는다). 두 번 묻는 창의
//     둘째 창은 spec.followUp으로 줄 맨 앞에 선다 — 첫 창이 떠 있는 동안 줄을 선 다른 창(저장이 끝나 묻는 다시 시작 등)이 첫 창과 둘째 창
//     사이에 끼지 않게. 그래서 창이 닫히면 다음 창은 한 박자 뒤(setTimeout 0)에 연다 — 답을 받은 쪽이 곧바로(그 사이 기다리는 요청 없이)
//     여는 둘째 창이 먼저 줄을 설 틈이다.
//   · 브라우저 기본 창과 달리 창이 떠 있는 동안에도 페이지는 돈다(상태 프레임·진행 메시지·늦게 온 응답). 부르는 쪽은 답을 받은 뒤
//     자기 전제(바쁨·서버 상태·고른 행·받는 중인지)를 다시 보고, 이제 맞지 않으면 그 자리 결과 줄에 한 줄로 알리고 그만둔다 — 부르는
//     곳마다 "창이 열린 동안" 주석으로 다시 보는 것(또는 다시 볼 것이 없는 까닭)을 적는다(웹 계약 테스트가 확인한다).
//   · 움직임 줄이기를 켠 화면은 나타나는 효과 없이 바로 보인다(style.css). 창은 화면 위에 떠서 뒤 화면의 배치를 밀지 않는다.
// 창 틀은 index.html의 #dialog-root(파일 선택기·진단 묶음 미리보기의 #modal-root와 따로 — 그 위에 뜬다). 부르는 곳: main.js와 탭 모듈의
// 확인·입력(이름이 …Dialog인 함수가 창 글을 만든다 — 기본 화면 문구 게이트가 그 함수들을 본다).
// EN: In-panel confirm/input dialog replacing the browser's confirm()/prompt()/alert() — a title, a body list, verb buttons
//     (red primary for dangerous actions) and an optional text field. Promise API: confirmDialog → boolean, promptDialog →
//     string|null. alertdialog/dialog role with aria-modal, labelled and described (a visually hidden ". " ends each body line
//     that has no sentence mark); focus moves in (cancel for dangerous actions and for program-opened offers — focusCancel —, the
//     field for prompts), Tab is trapped (an overflowing body list joins the Tab stops), clicking dialog text keeps focus in
//     the dialog, Esc (not reaching an open #modal-root window) and a press-and-release on the backdrop cancel, the rest of
//     the page is inert; IME composition, held-key repeats, the keypress of an Enter pressed before the dialog opened and the
//     second click of a double-click are ignored. Focus goes back to the opener or a sensible fallback (never the body)
//     before the answer resolves. One dialog at a time (queued); the second step of a two-step confirm (spec.followUp) goes
//     to the front of the queue, so a dialog queued meanwhile never lands between the two steps. Text is inserted with
//     textContent only.
// ──────────────────────────────────────────────────────────────────────────────
import { rememberFocus, restoreFocus } from "./row_focus.js";
import { t } from "./i18n.js";

const waiting = [];              // 열릴 차례를 기다리는 창 {spec, prompt, resolve, reject} — 앞에서부터 연다(followUp은 맨 앞에 선다)
let turning = false;             // 창이 떠 있거나 다음 창을 열 차례를 고르는 중 — 그동안 온 요청은 waiting에서 기다린다(한 번에 하나)
const SENTENCE_END = /[.!?。！？…]$/;   // 본문 목록 한 줄이 이미 문장 끝 부호로 끝났는가(itemEl — 아니면 화면 낭독기용 ". "를 붙인다)

/** 확인 창을 열고 답을 기다린다 — 하는 일 버튼이면 true, [취소]·Esc·바깥 누르기면 false. 창 틀이 없으면(부팅 실패) 묻지 못해 false. */
export function confirmDialog(spec) {
  return enqueue(spec, false);
}

/** 입력 창을 열고 답을 기다린다 — 하는 일 버튼·Enter면 입력 칸의 글(다듬지 않은 그대로), [취소]·Esc·바깥 누르기면 null. */
export function promptDialog(spec) {
  return enqueue(spec, true);
}

/** 창 요청을 줄에 세운다 — 앞 창이 닫힌 뒤 차례로 연다. spec.followUp(두 번 묻는 창의 둘째 창)은 줄 맨 앞에 선다. 아무 창도 없으면 다음
 *  마이크로태스크에 연다 — 부른 쪽의 이어지는 동기 코드가 먼저 돈다(예전 약속 사슬 줄 서기와 같은 때). */
function enqueue(spec, prompt) {
  return new Promise((resolve, reject) => {
    const entry = { spec, prompt, resolve, reject };
    if (spec && spec.followUp) waiting.unshift(entry);
    else waiting.push(entry);
    if (!turning) {
      turning = true;
      Promise.resolve().then(openNext);
    }
  });
}

/** 줄 맨 앞의 창을 연다 — 답이 나면 부른 쪽에 넘기고, 다음 창은 한 박자 뒤(setTimeout 0)에 연다: 답을 받은 쪽이 곧바로 여는 둘째 창
 *  (followUp — 답을 받은 쪽의 이어지는 코드는 마이크로태스크라 그 전에 돈다)이 먼저 줄 맨 앞에 설 틈. 창이 오류로 끝나도 줄은 이어진다. */
function openNext() {
  const entry = waiting.shift();
  if (!entry) {
    turning = false;
    return;
  }
  show(entry.spec, entry.prompt).then(entry.resolve, entry.reject).finally(() => setTimeout(openNext, 0));
}

/** 지금 포커스를 든 요소 — body·문서 밖이면 null(돌려줄 곳이 없다). */
function focusedElement() {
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

/** 창을 닫은 뒤의 포커스 — 연 요소 → 같은 표의 같은 행·같은 동작 → fallback → 카드 제목 → 탭 첫 제목 → 지금 탭의 사이드바 버튼. */
function focusBack(at) {
  if (focusOn(at.opener)) return;
  if (at.mark && at.grid && at.grid.isConnected) {
    restoreFocus(at.grid, at.mark, null);
    if (at.grid.contains(document.activeElement)) return;
  }
  for (const el of [at.fallback, headingOf(at.card), headingOf(at.section), document.querySelector(".nav-btn.active")]) {
    if (focusOn(el)) return;
  }
}

/** 화면에는 안 보이고 화면 낭독기만 읽는 글(style.css #dialog-root .dialog-sr). */
function srOnly(text) {
  const span = document.createElement("span");
  span.className = "dialog-sr";
  span.textContent = text;
  return span;
}

/** 본문 목록 한 줄 — 글 하나 또는 {text, label?, user?, warn?}(textContent로만). 문장 끝 부호로 끝나지 않는 줄("지워지는 것: …"·사용자 글)
 *  끝에는 화면에 안 보이는 ". " — 창 설명(aria-describedby)이 줄을 이어 "… 120개 파일: …"처럼 한 문장으로 읽히지 않게. */
function itemEl(item) {
  const li = document.createElement("li");
  if (typeof item === "string") {
    li.textContent = item;
  } else {
    if (item.label) li.append(item.label, " ");
    const span = document.createElement("span");
    span.textContent = String(item.text ?? "");
    if (item.user) span.dataset.userText = "";
    li.append(span);
    if (item.warn) li.className = "dialog-warn";
  }
  if (!SENTENCE_END.test(li.textContent.trim())) li.append(srOnly(". "));
  return li;
}

/** 창 하나를 그리고 답이 나면 닫는다 — 닫을 때 바탕의 inert를 거두고 포커스를 돌려준 뒤 resolve. prompt면 입력 창. */
function show(spec, prompt) {
  return new Promise((resolve) => {
    const root = document.getElementById("dialog-root");
    if (!root) {
      resolve(prompt ? null : false);
      return;
    }
    const opener = focusedElement();
    const table = opener ? opener.closest("table") : null;
    const grid = table ? table.parentElement : null;       // 표째 다시 그려도 남는 자리(표를 감싼 칸)
    const at = { opener, grid, mark: grid ? rememberFocus(grid) : null, card: opener ? opener.closest(".card") : null,
                 section: opener ? opener.closest(".tab") : null, fallback: spec.fallback || null };
    // 고정 틀 — 바깥 글은 섞지 않는다(제목·본문·버튼·이름표는 아래에서 textContent로)
    root.innerHTML = `
      <div class="dialog-backdrop"><div class="dialog" aria-modal="true" aria-labelledby="dialog-title">
        <h3 id="dialog-title"></h3>
        <ul id="dialog-body" class="dialog-list"></ul>
        <div class="dialog-field"><label for="dialog-input"></label><input type="text" id="dialog-input" autocomplete="off"></div>
        <div class="row dialog-actions"><span class="spacer"></span>
          <button type="button" class="dialog-cancel"></button><button type="button" class="dialog-confirm"></button></div>
      </div></div>`;
    const backdrop = root.querySelector(".dialog-backdrop");
    const box = root.querySelector(".dialog");
    const list = root.querySelector("#dialog-body");
    const input = root.querySelector("#dialog-input");
    const cancel = root.querySelector(".dialog-cancel");
    const ok = root.querySelector(".dialog-confirm");
    box.setAttribute("role", prompt ? "dialog" : "alertdialog");
    box.tabIndex = -1;           // 창 글(제목·본문)을 누르면 포커스가 창 틀로 — body로 떨어지지 않는다(틀은 Tab 순서 밖)
    root.querySelector("#dialog-title").textContent = spec.title;
    for (const item of spec.items || []) {
      if (item) list.append(itemEl(item));
    }
    if (list.children.length) box.setAttribute("aria-describedby", "dialog-body");
    else list.remove();
    if (prompt) {
      root.querySelector(".dialog-field label").textContent = spec.label || "";
      input.value = spec.value || "";
      if (spec.maxLength) input.maxLength = spec.maxLength;
    } else {
      root.querySelector(".dialog-field").remove();
    }
    cancel.textContent = spec.cancel || t("취소");
    ok.textContent = spec.confirm;
    ok.classList.add(spec.danger ? "danger" : "accent");

    // 본문 목록이 창 높이를 넘으면(좁은 창·긴 목록 — 목록만 굴러간다) Tab 자리에 넣어 키보드로도 굴린다. 열어 둔 채 창 크기가 바뀌어 넘치게
    // 돼도 넣는다(한 번 넣으면 두기 — 포커스를 든 채 빠지지 않게)
    const fitList = () => {
      if (list.isConnected && list.scrollHeight > list.clientHeight + 1) list.tabIndex = 0;
    };
    fitList();
    const resize = typeof ResizeObserver === "function" && list.isConnected ? new ResizeObserver(fitList) : null;
    if (resize) resize.observe(list);

    // 바탕을 잠근다 — body의 다른 자식(앱·연결 끊김 배너·#modal-root)을 inert로. 원래 inert였던 것은 건드리지 않는다
    const quiet = Array.from(document.body.children).filter((el) => el !== root && !el.inert && el.tagName !== "SCRIPT");
    for (const el of quiet) el.inert = true;

    let done = false;
    let downOnBackdrop = false;
    let upOnBackdrop = false;
    let enterDown = false;       // 창이 열린 뒤 Enter를 새로 눌렀는가 — 그 전에 누른 Enter의 keypress는 창 버튼을 누르지 않는다(onPress)
    /** 답을 낸다 — 한 번만. 키·포커스 처리기를 떼고, 바탕을 풀고, 창을 비우고, 포커스를 돌려준 뒤 resolve. */
    const finish = (yes) => {
      if (done) return;
      done = true;
      document.removeEventListener("keydown", onKey, true);
      document.removeEventListener("keypress", onPress, true);
      document.removeEventListener("focusin", onFocusIn);
      if (resize) resize.disconnect();
      const value = prompt ? (yes ? input.value : null) : yes;
      for (const el of quiet) el.inert = false;
      root.replaceChildren();
      focusBack(at);
      resolve(value);
    };
    /** Tab·Shift+Tab을 창 안에서 돌린다(끝에서 처음으로, 처음에서 끝으로 — 창 글을 눌러 창 틀에 포커스가 있으면 Shift+Tab은 끝으로).
     *  Tab 자리는 문서 순서대로 — 넘치는 본문 목록(tabindex 0)·입력 칸·[취소]·하는 일 버튼. */
    const trap = (e) => {
      const stops = Array.from(box.querySelectorAll('[tabindex="0"], input, button')).filter((el) => !el.disabled && el.checkVisibility());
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
    };
    /** 창이 떠 있는 동안의 키 — Esc 취소(아래 #modal-root 창의 Esc 처리기까지 가지 않게 여기서 멈춘다), 입력 칸의 Enter는 하는 일 버튼,
     *  누르고 있던 Enter·Space의 반복은 무시, Tab은 창 안에서. 한글 조합 중의 키(isComposing — 조합을 끝내는 Enter는 keyCode 229로만
     *  오기도 한다)는 조합 몫. */
    const onKey = (e) => {
      if (e.isComposing || e.keyCode === 229) return;
      if (e.key === "Enter" && !e.repeat) enterDown = true;
      if (e.key === "Escape") {
        e.preventDefault();
        e.stopPropagation();
        finish(false);
      } else if (e.repeat && (e.key === "Enter" || e.key === " ")) {
        e.preventDefault();
      } else if (e.key === "Enter" && e.target === input) {
        e.preventDefault();
        finish(true);
      } else if (e.key === "Tab") {
        trap(e);
      }
    };
    /** 창을 열기 전에 누른 Enter의 keypress는 버린다 — 연 쪽(입력 칸의 keydown 등)이 keydown을 막지 않았으면 그 keypress가 막 포커스를 받은
     *  창 버튼을 눌러 읽기도 전에 답했다. 창이 열린 뒤 새로 누른 Enter(enterDown — onKey)만 버튼을 누른다. */
    const onPress = (e) => {
      if (e.key === "Enter" && !enterDown) e.preventDefault();
    };
    /** 포커스가 창 밖으로 나가면(바탕은 inert라 보통은 없다) 창의 첫 자리로 되돌린다. */
    const onFocusIn = (e) => {
      if (!box.contains(e.target)) (prompt ? input : cancel).focus();
    };
    document.addEventListener("keydown", onKey, true);
    document.addEventListener("keypress", onPress, true);
    document.addEventListener("focusin", onFocusIn);
    // 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)은 받지 않는다 — 창을 연 버튼을 두 번 누르면 둘째 누름이 막 뜬 창의 버튼·바탕에
    // 떨어져 읽기도 전에 답하거나(두 번 묻는 창은 둘째 창까지) 닫았다. 키보드로 누른 것은 detail 0이라 그대로다
    cancel.addEventListener("click", (e) => { if (e.detail > 1) return; finish(false); });
    ok.addEventListener("click", (e) => { if (e.detail > 1) return; finish(true); });
    // 바깥(어두운 바탕)을 눌렀다가 바탕에서 뗀 것만 취소 — 창 안에서 시작한 끌기(입력 칸 글 고르기)가 바탕에서 끝나거나, 바탕에서 누른 채 창
    // 안에서 떼도 닫지 않는다. 바탕을 눌러도 포커스는 창에 남는다(mousedown의 기본 동작 — 포커스를 body로 옮기기 — 를 막는다)
    backdrop.addEventListener("pointerdown", (e) => { downOnBackdrop = e.target === backdrop; });
    backdrop.addEventListener("pointerup", (e) => { upOnBackdrop = e.target === backdrop; });
    backdrop.addEventListener("mousedown", (e) => { if (e.target === backdrop) e.preventDefault(); });
    backdrop.addEventListener("click", (e) => {
      if (e.target === backdrop && downOnBackdrop && upOnBackdrop && e.detail <= 1) finish(false);
      downOnBackdrop = false;
      upOnBackdrop = false;
    });

    if (prompt) {
      input.focus();
      input.select();
    } else {
      (spec.danger || spec.focusCancel ? cancel : ok).focus();
    }
  });
}
