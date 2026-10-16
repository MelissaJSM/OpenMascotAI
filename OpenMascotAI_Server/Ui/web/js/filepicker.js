// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/filepicker.js
// 서버 측 /api/browse 기반 모달 파일 선택기 (QFileDialog 대체).
//   pickFile({exts:[".gguf"], start}) → 전체 경로 or null
//   pickDir({start})                  → 폴더 경로 or null
// 목록 항목(폴더/파일명)은 서버 파일시스템에서 온 문자열이므로 innerHTML로 붙이지
// 않고 textContent로만 넣는다 — 파일명에 태그 문자가 있어도 스크립트가 되지 않는다.
// 키보드로도 쓴다(보고서 U14) — 항목은 Tab으로 옮겨 다니고(tabindex), 폴더는 Enter·Space로 들어가며, 파일은 Space로 고르고
// Enter로 확정한다(더블클릭과 같다). Esc는 어디서든 취소. 목록을 다시 그리면 첫 항목에 초점을 둔다.
// 시작 폴더가 없으면 사용자 폴더(서버가 준 home — 긴 경로)에서 연다: 참조 음성 미리 듣기는 사용자 폴더 안의 파일을 받는다
// (보고서 F18, 설명서 tts-filter-rag "미리 듣기"). 거기를 열 수 없으면 드라이브 목록의 첫 루트로.
// 열 수 없는 폴더(접근 불가·없어짐·네트워크 경로)는 목록 아래 알림 줄(role="status")에 쉬운 한 줄과 할 일 — 서버 404 본문의 쉬운 사유
// (detail·detail_i18n — 원문은 tech라 이 창에는 보이지 않는다), 관리 패널과 끊겼으면 api.js의 공용 한 줄. 그때 지금 목록·위치·드라이브 표시는
// 그대로 두고(예전에는 목록을 지워 그 안의 포커스가 body로 떨어졌다) 포커스도 누른 자리에 남는다. 빈 폴더로 들어가 목록에 고를 것이 없으면
// 포커스는 위치 칸으로(창 안에 남는다).
// 창 접근성(계획 6 마무리 — dialog.js와 같은 공용 도우미 panel_window.js): role="dialog"·aria-modal·aria-labelledby(창 제목 '파일 고르기'·
// '폴더 고르기'). 열면 포커스는 곧바로 창 안(창 틀 — 목록을 받으면 첫 항목으로)이고, 창이 떠 있는 동안 바탕(앱)은 inert, Tab·Shift+Tab은
// 창 안에서만 돈다(위치 칸·[위로]·드라이브·목록 항목·[선택]·[취소]). 창 글을 눌러도 포커스는 창 틀에 남는다. 닫으면 연 버튼으로 — 사라졌거나
// 숨었으면 카드 제목·탭 제목·사이드바 버튼 순(body로 떨어지지 않는다). 포커스를 돌려준 다음에 고른 경로를 넘긴다. 위에 확인·입력 창(dialog.js)이
// 떠 있는 동안과 이미 처리된 키(defaultPrevented)는 Esc·Tab을 받지 않는다.
// 창에 온 것이 아닌 누름은 받지 않는다(6단계 최종 검토 — 확인 창과 같은 규칙): [찾기]를 두 번 누르면 둘째 누름(click.detail 2)과 dblclick이 막 뜬
// 창의 그 자리 목록 항목에 떨어져 읽기도 전에 파일을 골라 닫거나 폴더로 들어갔다 — 두 번 누르기와 파일 한 번 누르기는 창이 열린 뒤 창 안에서
// 새로 누른 것만 받는다(panel_window.js freshPress — 창 안에서 파일을 두 번 눌러 고르기는 그대로). [찾기]에서 누르고 있던 Enter의 반복은 목록
// 항목을 누르지 않는다(첫 파일을 골라 닫거나 첫 폴더로 들어갔다). 누르고 있던 Esc의 반복은 창을 닫지 않는다(위 확인 창을 닫은 Esc를 누른 채면
// 이 창까지 닫혔다 — 8단계 검토). [선택]·[취소]는 둘째 누름을 받지 않는다. 바깥(어두운 바탕)은 다른 두 창처럼
// 바탕에서 눌렀다 바탕에서 뗀 것만 취소이고(창 글에서 시작한 끌기·둘째 누름은 아니다 — cancelOnBackdrop), 바탕을 눌러도 포커스는 창에 남는다.
// 호출처: tabs/ttsfilter/ref_audio.js(참조 음성 찾아보기). 모달은 index.html의 #modal-root에 그린다.
// EN: Modal file/folder picker backed by the server's /api/browse (replaces QFileDialog) —
//     pickFile()/pickDir() resolve to a full path or null. Entries are inserted via textContent only and are
//     keyboard-operable (Tab, Enter/Space, Esc closes). Without a start folder it opens the user folder (long path).
//     A folder that cannot be opened shows a plain line with a next step in a status line under the list (the raw OS
//     error stays in the response's tech); the current list, location and focus are kept. A titled role="dialog" with
//     aria-modal: focus moves in on open, the rest of the page is inert and Tab stays inside, and on close focus goes back
//     to the opener or a sensible fallback (never the body) before the result resolves — the helpers shared with dialog.js
//     (panel_window.js). Keys meant for a confirm dialog on top, or already handled, are ignored. Input not meant for it is
//     ignored too: double-clicks and single file clicks count only after a fresh press inside the window (the second click of
//     a double-click on [Browse] used to pick the file under the pointer), held-Enter repeats press no list item, held-Esc
//     repeats do not close it (after the first Esc closed a confirm dialog on top), [Select] and
//     [Cancel] ignore the second click, and the backdrop cancels only on a press and release both on it, like the other
//     windows. Used by tabs/ttsfilter/ref_audio.js; renders into #modal-root.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t, tErr } from "./i18n.js";
import { announce, cancelOnBackdrop, dialogIsOpen, focusBack, freshPress, lockBackground, rememberOpener, tabStops, trapTab,
  unlockBackground } from "./panel_window.js";

// 폴더를 열 수 없을 때의 한 줄(서버 404 본문과 같은 문장 — 서버 쉬운 사유가 없는 실패에 쓴다)
const OPEN_FAILED = "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요"; // loc-key

/** 파일 선택 모달. opt.exts로 확장자 필터(예: [".gguf"]), opt.start로 시작 폴더. 선택한 전체 경로 또는 취소 시 null. */
export function pickFile(opt = {}) { return openPicker({ mode: "file", ...opt }); }
/** 폴더 선택 모달. opt.start로 시작 폴더. 현재 위치의 폴더 경로 또는 취소 시 null. */
export function pickDir(opt = {}) { return openPicker({ mode: "dir", ...opt }); }

/**
 * 모달을 그리고 탐색 상태(cur·parent·selected·closed)를 클로저에 두는 본체.
 * mode "file"이면 파일을 골라야 선택 버튼이 활성, "dir"이면 현재 폴더가 결과.
 * 반환 Promise는 선택·취소·더블클릭 중 하나로 정확히 한 번 resolve된다(reject 없음) — 포커스를 연 자리로 돌려준 다음에.
 */
function openPicker({ mode, exts = [], start = "" }) {
  return new Promise((resolve) => {
    const root = document.getElementById("modal-root");
    const at = rememberOpener();   // 연 자리 — 틀을 그리기 전에(포커스가 아직 [찾기]에 있을 때) 기억한다
    // 정적 템플릿 — 여기에는 외부 문자열이 섞이지 않는다(창 제목은 아래에서 textContent로)
    root.innerHTML = `
      <div class="modal-backdrop"><div class="modal" role="dialog" aria-modal="true" aria-labelledby="fp-title">
        <div class="row card-head"><h3 id="fp-title"></h3></div>
        <div class="row">
          <input type="text" id="fp-path" class="grow" readonly aria-label="${t("현재 폴더")}">
          <button id="fp-up">${t("위로")}</button>
        </div>
        <select id="fp-roots" aria-label="${t("드라이브")}"></select>
        <ul id="fp-list" class="fp-list" aria-label="${t("폴더와 파일 — Enter 열기·고르기, Space 고르기, Esc 닫기")}"></ul>
        <p id="fp-msg" class="fp-msg" role="status"></p>
        <div class="row">
          <span class="spacer"></span>
          <button id="fp-ok" class="accent" ${mode === "file" ? "disabled" : ""}>${t("선택")}</button>
          <button id="fp-cancel">${t("취소")}</button>
        </div>
      </div></div>`;

    const $ = (id) => root.querySelector(id);
    const box = $(".modal");
    box.tabIndex = -1;         // 창 글을 누르면 포커스가 창 틀로 — body로 떨어지지 않는다(틀은 Tab 순서 밖)
    const fresh = freshPress(box);   // 창 안에서 새로 누른 것인가 — [찾기]를 두 번 누른 둘째 누름(detail 2·dblclick)은 목록 항목에 닿지 않게
    $("#fp-title").textContent = mode === "dir" ? t("폴더 고르기") : t("파일 고르기");
    let cur = "", parent = "", selected = null, closed = false;
    let quiet = [];            // 이 창이 잠근 바탕(lockBackground) — 닫을 때 그것만 푼다
    const tried = new Set();   // 처음 들어갈 곳 후보(사용자 폴더 → 루트들) 중 이미 시도한 곳 — 실패하면 다음 후보, 다 실패하면 안내만

    /** 모달이 열린 동안 Esc → 취소(보고서 U14), Tab·Shift+Tab은 창 안에서. 누르고 있던 Esc의 반복은 닫지 않는다 — 위에 뜬 확인 창을 닫은 Esc를
     *  누른 채면 그 반복이 이 창까지 닫았다(8단계 검토). 위에 뜬 확인 창이 받는 키와 이미 처리된 키(defaultPrevented)는 건드리지 않는다. 닫힐 때
     *  떼어 낸다. */
    const onKey = (e) => {
      if (e.defaultPrevented || dialogIsOpen()) return;
      if (e.key === "Escape") {
        e.preventDefault();
        if (!e.repeat) done(null);
      } else if (e.key === "Tab") {
        trapTab(e, box, tabStops(box));
      }
    };
    document.addEventListener("keydown", onKey);
    // 닫힌 뒤에 돌아온 응답이 남의 DOM(또는 사라진 DOM)을 건드리지 않게 한다. 바탕을 풀고 포커스를 연 자리로 돌려준 다음에 답을 넘긴다
    // (그 뒤 부르는 쪽이 옮기는 포커스가 이긴다)
    const done = (v) => {
      if (closed) return;
      closed = true;
      document.removeEventListener("keydown", onKey);
      unlockBackground(quiet);
      root.innerHTML = "";
      focusBack(at);
      resolve(v);
    };
    // [선택]·[취소]는 두 번 누르기의 둘째 누름(click.detail 2 이상)을 받지 않는다 — 키보드로 누른 것(detail 0)은 그대로. [위로]는 창 안에서 새로
    // 누른 두 번 누르기면 두 번 올라간다(창을 연 [찾기]의 둘째 누름만 막는다)
    $("#fp-cancel").onclick = (e) => { if (e.detail > 1) return; done(null); };
    $("#fp-ok").onclick = (e) => { if (e.detail > 1) return; done(mode === "dir" ? (cur || null) : selected); };
    $("#fp-up").onclick = (e) => { if (fresh(e) && parent) load(parent); };
    $("#fp-roots").onchange = (e) => load(e.target.value);
    // 바깥(어두운 바탕)을 눌렀다가 바탕에서 뗀 것만 취소 — 창 글에서 시작한 끌기·둘째 누름은 아니다(확인 창·미리보기 창과 같은 규칙)
    cancelOnBackdrop($(".modal-backdrop"), () => done(null));

    /**
     * dir을 /api/browse로 읽어 목록을 다시 그린다. dir이 빈 문자열이면 루트(드라이브) 목록과 사용자 폴더(home)만 받아
     * 사용자 폴더로(못 열면 첫 루트로) 들어간다. 모달이 닫힌 뒤 늦게 돌아온 응답은 closed 플래그로 버린다.
     */
    async function load(dir) {
      if (closed) return;
      let out;
      try {
        const q = dir
          ? `?dir=${encodeURIComponent(dir)}` +
            (exts.length ? `&exts=${encodeURIComponent(exts.join(","))}` : "")
          : "";
        out = await api.get(`/api/browse${q}`);
      } catch (err) {
        if (closed) return;
        // 접근 불가 폴더 등 — 지금 목록·위치·포커스는 그대로 두고 쉬운 사유와 할 일만 알린다(서버 404 본문의 쉬운 사유, 관리 패널과
        // 끊겼으면 공용 한 줄 — 서버 원문은 tech라 이 창에는 내지 않는다). 드라이브 표시는 지금 위치로 되돌린다
        showMessage(err && (err.network || Array.isArray(err.detailI18n)) ? tErr(err) : t(OPEN_FAILED));
        selectRootOf(cur);
        // 시작 폴더(start)가 지워졌거나 접근 불가라 한 번도 어디에도 못 들어갔다면
        // 루트 목록으로 폴백한다 — 그러지 않으면 탐색이 아예 불가능한 빈 모달이 남는다.
        if (dir && !cur) load("");
        return;
      }
      if (closed) return;

      fillRoots(out.roots || [], dir ? out.path : "");
      if (!dir) {                              // 최초 진입: 사용자 폴더(out.home, 긴 경로), 못 열었으면 다음 후보(루트)로
        const next = [out.home, ...(out.roots || [])].find((p) => p && !tried.has(p));
        if (next) { tried.add(next); load(next); }
        else showMessage(t("탐색할 수 있는 드라이브가 없습니다"));
        return;
      }

      cur = out.path;
      parent = out.parent;
      selected = null;
      showMessage("");                         // 들어갔다 — 지난 실패 줄은 거둔다
      $("#fp-path").value = cur;
      $("#fp-ok").disabled = (mode === "file");   // 파일 모드는 파일을 골라야 활성

      const list = $("#fp-list");
      list.innerHTML = "";
      for (const d of out.dirs || []) list.appendChild(makeDirItem(d.name, out.sep));
      if (mode === "file") {
        for (const f of out.files || []) list.appendChild(makeFileItem(f.name, out.sep));
      }
      list.scrollTop = 0;
      // 키보드로 이어서 고를 수 있게 첫 항목에 초점을 둔다(드라이브 드롭다운을 쓰는 중이면 그대로 둔다). 고를 것이 없는 빈 폴더인데 포커스가
      // 창 밖(지운 목록 항목에 있다가 body로 떨어짐)이면 위치 칸으로 — 창 안에 남는다
      if (document.activeElement === $("#fp-roots")) return;
      const first = list.querySelector("li[tabindex]");
      if (first) first.focus();
      else if (!root.contains(document.activeElement)) $("#fp-path").focus();
    }

    /** 폴더 행 <li> — 더블클릭·Enter·Space로 그 폴더에 들어간다. name은 서버 문자열이라 textContent로만 넣는다. 더블클릭은 창 안에서 새로
     *  누른 것만(fresh — [찾기]를 두 번 누른 둘째 누름이 그 자리 폴더로 들어가지 않게), 누르고 있던 키의 반복(e.repeat)은 받지 않는다. */
    function makeDirItem(name, sep) {
      const li = document.createElement("li");
      li.className = "fp-dir";
      li.textContent = `📁 ${name}`;
      li.title = name;
      li.tabIndex = 0;
      li.addEventListener("dblclick", (e) => { if (fresh(e)) load(join(cur, name, sep)); });
      li.addEventListener("keydown", (e) => {
        if (e.key === "Enter" || e.key === " ") {
          e.preventDefault();
          if (!e.repeat) load(join(cur, name, sep));
        }
      });
      return li;
    }

    /** 파일 행 <li> — 클릭·Space로 선택(선택 버튼 활성), 더블클릭·Enter면 그 자리에서 확정한다. 파일 모드에서만 만든다. 클릭·더블클릭은 창
     *  안에서 새로 누른 것만(fresh — [찾기]를 두 번 누른 둘째 누름이 그 자리 파일을 골라 닫지 않게), 누르고 있던 키의 반복(e.repeat — [찾기]를
     *  연 Enter를 누른 채면 첫 파일을 골라 닫았다)은 받지 않는다. */
    function makeFileItem(name, sep) {
      const li = document.createElement("li");
      li.className = "fp-file";
      li.textContent = `📄 ${name}`;
      li.title = name;
      li.tabIndex = 0;
      /** 이 파일을 고른 상태로 표시한다(선택 버튼 활성). */
      const pick = () => {
        $("#fp-list").querySelectorAll(".fp-file").forEach((x) => x.classList.remove("sel"));
        li.classList.add("sel");
        selected = join(cur, name, sep);
        $("#fp-ok").disabled = false;
      };
      li.addEventListener("click", (e) => { if (fresh(e)) pick(); });
      li.addEventListener("dblclick", (e) => { if (fresh(e)) done(join(cur, name, sep)); });
      li.addEventListener("keydown", (e) => {
        if (e.key !== " " && e.key !== "Enter") return;
        e.preventDefault();
        if (e.repeat) return;
        if (e.key === " ") pick();
        else if (e.key === "Enter") done(join(cur, name, sep));
      });
      return li;
    }

    /** 드라이브(루트) 드롭다운을 다시 채우고, path가 속한 루트를 선택 상태로 맞춘다(대소문자 무시 접두 비교). */
    function fillRoots(roots, path) {
      const sel = $("#fp-roots");
      sel.innerHTML = "";
      for (const r of roots) {
        const opt = document.createElement("option");
        opt.value = r;
        opt.textContent = r;
        sel.appendChild(opt);
      }
      selectRootOf(path);
    }

    /** 드라이브 드롭다운을 path가 속한 루트로 맞춘다 — 드라이브 표시가 실제 위치와 어긋나지 않게(못 들어간 드라이브를 고른 채 남지 않게). */
    function selectRootOf(path) {
      const sel = $("#fp-roots");
      const hit = Array.from(sel.options).find((o) => path && path.toLowerCase().startsWith(o.value.toLowerCase()));
      if (hit) sel.value = hit.value;
    }

    /** 목록 아래 알림 줄(role="status")에 한 줄 — 빈 글이면 거둔다. 목록은 건드리지 않는다(그 안의 포커스가 body로 떨어지지 않게). 같은 글이
     *  또 오면(다른 폴더도 열 수 없음) 비웠다가 다음 프레임에 다시 써서 화면 낭독기가 다시 읽게 한다. */
    function showMessage(text) {
      const msg = $("#fp-msg");
      announce(msg, text, () => !closed);
    }

    // 바탕을 잠그고(앱 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root, 연결 끊김 배너는 빼고) 포커스를 곧바로 창 안(창 틀)으로 — 목록을 받으면 첫 항목으로
    quiet = lockBackground([root, document.getElementById("dialog-root")]);
    box.focus();
    load(start);
  });
}

// 경로 결합 — 루트("C:\", "/")는 이미 구분자로 끝나므로 겹쳐 붙이지 않는다
/** dir + name을 서버가 알려준 구분자 sep(없으면 "/")로 잇는다. 서버 OS의 구분자를 따르므로 클라이언트 OS와 무관. */
function join(dir, name, sep) {
  const s = sep || "/";
  return dir.endsWith(s) ? dir + name : dir + s + name;
}
