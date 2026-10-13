// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/view.js
// '고급 설정 보기' 스위치(스펙 2026-10-13 control-panel-ui §7, 스펙 2026-10-13 user-centered-ui §4-2) — 켜면 <body>에
// show-advanced가 붙어 data-level="advanced" 요소가 보이고, 끄면 CSS(style.css)가 숨긴다. 값은 GET/PUT /api/ui-view
// (data/ui_prefs.json)에 바로 저장한다(설정 적용과 무관 — '바로 저장'). 주소창 ?view=simple|advanced는 그 창에서만 보기를 정하고
// 저장하지 않는다(검사·촬영용 — scripts/ui/collect_panel.py). 바뀌면 window에 oma:view-changed {advanced}를 쏜다.
// 부르는 곳: main.js boot(install → load), 사이드바 #view-btn.
// EN: "Show advanced settings" switch — toggles body.show-advanced (CSS hides [data-level="advanced"] otherwise),
//     persists immediately via /api/ui-view, honours a non-persisting ?view=simple|advanced override for tests and
//     screenshots, and dispatches oma:view-changed.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t, tErr } from "./i18n.js";
import { notify } from "./notice.js";

let advanced = false;      // 지금 고급 항목을 보이는가
let pinned = false;        // 주소창 ?view=로 정해진 창인가 — 그 창에서는 저장하지 않는다

/** 주소창 ?view= 값 — "simple"이면 false, "advanced"이면 true, 그 밖(없음 포함)이면 null. */
export function viewFromQuery(search) {
  const v = new URLSearchParams(search || "").get("view");
  if (v === "simple") return false;
  if (v === "advanced") return true;
  return null;
}

/** 지금 고급 항목을 보이는가. */
export function isAdvanced() {
  return advanced;
}

/** <body> 클래스와 사이드바 스위치 표시를 지금 값에 맞춘다. */
function render() {
  document.body.classList.toggle("show-advanced", advanced);
  const btn = document.getElementById("view-btn");
  if (btn) {
    btn.classList.toggle("on", advanced);
    btn.setAttribute("aria-pressed", advanced ? "true" : "false");
  }
}

/** 바뀐 값을 알린다 — 고급 전용 탭을 보던 중이었으면 main.js가 첫 탭으로 옮긴다. */
function announce() {
  window.dispatchEvent(new CustomEvent("oma:view-changed", { detail: { advanced } }));
}

/** 부팅(main.js) — 주소창 지정이 있으면 그것(저장 안 함), 없으면 저장값(GET /api/ui-view, 실패하면 꺼짐). */
export async function load() {
  const fromQuery = viewFromQuery(location.search);
  if (fromQuery !== null) {
    advanced = fromQuery;
    pinned = true;
  } else {
    try {
      advanced = Boolean((await api.get("/api/ui-view")).advanced);
    } catch (_) {
      advanced = false;      // 옛 서버·네트워크 — 기본 화면으로
    }
  }
  render();
}

/** 스위치를 켜고 끈다 — 화면을 먼저 바꾸고 저장한다. 주소창 지정 창은 저장하지 않는다. 저장에 실패하면 되돌리고 알린다. */
export async function setAdvanced(on) {
  const prev = advanced;
  advanced = Boolean(on);
  render();
  announce();
  if (pinned) return;
  try {
    await api.put("/api/ui-view", { advanced });
  } catch (err) {
    advanced = prev;
    render();
    announce();
    notify(t("'고급 설정 보기'를 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

/** 부팅에서 한 번 — 사이드바 스위치를 누르면 켜고 끈다. */
export function install() {
  const btn = document.getElementById("view-btn");
  if (btn) btn.addEventListener("click", () => setAdvanced(!advanced));
  render();
}
