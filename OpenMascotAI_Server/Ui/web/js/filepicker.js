// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/filepicker.js
// 서버 측 /api/browse 기반 모달 파일 선택기 (QFileDialog 대체).
//   pickFile({exts:[".gguf"], start}) → 전체 경로 or null
//   pickDir({start})                  → 폴더 경로 or null
// 목록 항목(폴더/파일명)은 서버 파일시스템에서 온 문자열이므로 innerHTML로 붙이지
// 않고 textContent로만 넣는다 — 파일명에 태그 문자가 있어도 스크립트가 되지 않는다.
// 호출처: tabs/ttsfilter/ref_audio.js(참조 음성 찾아보기). 모달은 index.html의 #modal-root에 그린다.
// EN: Modal file/folder picker backed by the server's /api/browse (replaces QFileDialog) —
//     pickFile()/pickDir() resolve to a full path or null. Entries are inserted via textContent only.
//     Used by tabs/ttsfilter/ref_audio.js; renders into #modal-root.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t } from "./i18n.js";

/** 파일 선택 모달. opt.exts로 확장자 필터(예: [".gguf"]), opt.start로 시작 폴더. 선택한 전체 경로 또는 취소 시 null. */
export function pickFile(opt = {}) { return openPicker({ mode: "file", ...opt }); }
/** 폴더 선택 모달. opt.start로 시작 폴더. 현재 위치의 폴더 경로 또는 취소 시 null. */
export function pickDir(opt = {}) { return openPicker({ mode: "dir", ...opt }); }

/**
 * 모달을 그리고 탐색 상태(cur·parent·selected·closed)를 클로저에 두는 본체.
 * mode "file"이면 파일을 골라야 선택 버튼이 활성, "dir"이면 현재 폴더가 결과.
 * 반환 Promise는 선택·취소·더블클릭 중 하나로 정확히 한 번 resolve된다(reject 없음).
 */
function openPicker({ mode, exts = [], start = "" }) {
  return new Promise((resolve) => {
    const root = document.getElementById("modal-root");
    // 정적 템플릿 — 여기에는 외부 문자열이 섞이지 않는다
    root.innerHTML = `
      <div class="modal-backdrop"><div class="modal">
        <div class="row">
          <input type="text" id="fp-path" class="grow" readonly>
          <button id="fp-up">${t("위로")}</button>
        </div>
        <select id="fp-roots"></select>
        <ul id="fp-list" class="fp-list"></ul>
        <div class="row">
          <span class="spacer"></span>
          <button id="fp-ok" class="accent" ${mode === "file" ? "disabled" : ""}>${t("선택")}</button>
          <button id="fp-cancel">${t("취소")}</button>
        </div>
      </div></div>`;

    const $ = (id) => root.querySelector(id);
    let cur = "", parent = "", selected = null, closed = false;

    // 닫힌 뒤에 돌아온 응답이 남의 DOM(또는 사라진 DOM)을 건드리지 않게 한다
    const done = (v) => { closed = true; root.innerHTML = ""; resolve(v); };
    $("#fp-cancel").onclick = () => done(null);
    $("#fp-ok").onclick = () => done(mode === "dir" ? (cur || null) : selected);
    $("#fp-up").onclick = () => { if (parent) load(parent); };
    $("#fp-roots").onchange = (e) => load(e.target.value);

    /**
     * dir을 /api/browse로 읽어 목록을 다시 그린다. dir이 빈 문자열이면 루트(드라이브) 목록만 받아 첫 루트로 들어간다.
     * 모달이 닫힌 뒤 늦게 돌아온 응답은 closed 플래그로 버린다.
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
        // 접근 불가 폴더 등 — 현재 위치를 유지한 채 사유만 알린다
        showMessage(t("불러올 수 없습니다: {0}", err.message));
        // 시작 폴더(start)가 지워졌거나 접근 불가라 한 번도 어디에도 못 들어갔다면
        // 루트 목록으로 폴백한다 — 그러지 않으면 탐색이 아예 불가능한 빈 모달이 남는다.
        if (dir && !cur) load("");
        return;
      }
      if (closed) return;

      fillRoots(out.roots || [], dir ? out.path : "");
      if (!dir) {                              // 최초 진입: 첫 루트로 들어간다
        if (out.roots && out.roots.length) load(out.roots[0]);
        else showMessage(t("탐색할 수 있는 드라이브가 없습니다"));
        return;
      }

      cur = out.path;
      parent = out.parent;
      selected = null;
      $("#fp-path").value = cur;
      $("#fp-ok").disabled = (mode === "file");   // 파일 모드는 파일을 골라야 활성

      const list = $("#fp-list");
      list.innerHTML = "";
      for (const d of out.dirs || []) list.appendChild(makeDirItem(d.name, out.sep));
      if (mode === "file") {
        for (const f of out.files || []) list.appendChild(makeFileItem(f.name, out.sep));
      }
      list.scrollTop = 0;
    }

    /** 폴더 행 <li> — 더블클릭으로 그 폴더에 들어간다. name은 서버 문자열이라 textContent로만 넣는다. */
    function makeDirItem(name, sep) {
      const li = document.createElement("li");
      li.className = "fp-dir";
      li.textContent = `📁 ${name}`;
      li.title = name;
      li.addEventListener("dblclick", () => load(join(cur, name, sep)));
      return li;
    }

    /** 파일 행 <li> — 클릭으로 선택(선택 버튼 활성), 더블클릭이면 그 자리에서 확정한다. 파일 모드에서만 만든다. */
    function makeFileItem(name, sep) {
      const li = document.createElement("li");
      li.className = "fp-file";
      li.textContent = `📄 ${name}`;
      li.title = name;
      li.addEventListener("click", () => {
        $("#fp-list").querySelectorAll(".fp-file").forEach((x) => x.classList.remove("sel"));
        li.classList.add("sel");
        selected = join(cur, name, sep);
        $("#fp-ok").disabled = false;
      });
      li.addEventListener("dblclick", () => done(join(cur, name, sep)));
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
      // 현재 위치가 속한 루트를 선택 상태로 (드라이브 표시가 실제 위치와 어긋나지 않게)
      const hit = roots.find((r) => path.toLowerCase().startsWith(r.toLowerCase()));
      if (hit) sel.value = hit;
    }

    /** 목록 자리에 안내 문구 한 줄만 보여준다(오류·드라이브 없음). 클릭해도 아무 일도 없는 .fp-file 행을 재활용한다. */
    function showMessage(text) {
      const list = $("#fp-list");
      list.innerHTML = "";
      const li = document.createElement("li");
      li.className = "fp-file";
      li.textContent = text;
      list.appendChild(li);
    }

    load(start);
  });
}

// 경로 결합 — 루트("C:\", "/")는 이미 구분자로 끝나므로 겹쳐 붙이지 않는다
/** dir + name을 서버가 알려준 구분자 sep(없으면 "/")로 잇는다. 서버 OS의 구분자를 따르므로 클라이언트 OS와 무관. */
function join(dir, name, sep) {
  const s = sep || "/";
  return dir.endsWith(s) ? dir + name : dir + s + name;
}
