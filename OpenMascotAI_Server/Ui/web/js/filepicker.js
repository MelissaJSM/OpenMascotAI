// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/filepicker.js
// 서버 측 /api/browse 기반 모달 파일 선택기 (QFileDialog 대체).
//   pickFile({exts:[".gguf"], start}) → 전체 경로 or null
//   pickDir({start})                  → 폴더 경로 or null
// 목록 항목(폴더/파일명)은 서버 파일시스템에서 온 문자열이므로 innerHTML로 붙이지
// 않고 textContent로만 넣는다 — 파일명에 태그 문자가 있어도 스크립트가 되지 않는다.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t } from "./i18n.js";

export function pickFile(opt = {}) { return openPicker({ mode: "file", ...opt }); }
export function pickDir(opt = {}) { return openPicker({ mode: "dir", ...opt }); }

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

    function makeDirItem(name, sep) {
      const li = document.createElement("li");
      li.className = "fp-dir";
      li.textContent = `📁 ${name}`;
      li.title = name;
      li.addEventListener("dblclick", () => load(join(cur, name, sep)));
      return li;
    }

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
function join(dir, name, sep) {
  const s = sep || "/";
  return dir.endsWith(s) ? dir + name : dir + s + name;
}
