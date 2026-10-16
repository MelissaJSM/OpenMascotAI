// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/view.js
// '고급 설정 보기' 스위치(스펙 2026-10-13 control-panel-ui §7, 스펙 2026-10-13 user-centered-ui §4-2) — 켜면 <body>에
// show-advanced가 붙어 data-level="advanced" 요소가 보이고, 끄면 CSS(style.css)가 숨긴다. 값은 GET/PUT /api/ui-view
// (data/ui_prefs.json)에 바로 저장한다(설정 적용과 무관 — 버튼 둘째 줄의 '바로 저장' 표시, index.html). 저장은 누른 순서대로 하나씩 하고, 실패하면 서버가
// 가진 값으로 되돌린 뒤 알린다(그사이 더 새로 누른 게 있으면 그 값을 둔다). 주소창 ?view=simple|advanced는 그 창에서만
// 보기를 정하고 저장하지 않는다(검사·촬영용 — scripts/ui/collect_panel.py). 켜고 끌 때마다 window에 oma:view-changed
// {advanced}를 쏜다(부팅의 load()는 쏘지 않는다).
// 부르는 곳: main.js boot(load → install), 사이드바 #view-btn.
// EN: "Show advanced settings" switch — toggles body.show-advanced (CSS hides [data-level="advanced"] otherwise),
//     persists immediately via /api/ui-view (saves run one at a time; a failed save reverts to the server's value
//     unless a newer toggle happened), honours a non-persisting ?view=simple|advanced override for tests and
//     screenshots, and dispatches oma:view-changed on every toggle.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t, tErr } from "./i18n.js";

let advanced = false;            // 지금 고급 항목을 보이는가(화면)
let saved = false;               // 서버가 가진 값 — 부팅 때 읽은 값, 저장에 성공할 때마다 바뀐다. 저장 실패 때 여기로 되돌린다
let pinned = false;              // 주소창 ?view=로 정해진 창인가 — 그 창에서는 저장하지 않는다
let queue = Promise.resolve();   // 저장은 누른 순서대로 하나씩
let latest = 0;                  // 가장 최근에 누른 차례 번호 — 실패한 저장이 더 새로 누른 값을 되돌리지 않게
let report = () => {};           // 결과 한 줄(System 로그 + 사이드바 알림) — install이 받는다
let installed = false;           // install을 이미 불렀나 — 두 번 부르면 클릭 하나에 두 번 바뀐다(관리 패널 1단계 최종 검토)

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

/** 부팅(main.js) — 주소창 지정이 있으면 그것(저장 안 함), 없으면 저장값(GET /api/ui-view, 실패하면 꺼짐). 알림은 쏘지 않는다. */
export async function load() {
  const fromQuery = viewFromQuery(location.search);
  if (fromQuery !== null) {
    advanced = fromQuery;
    pinned = true;
  } else {
    try {
      advanced = (await api.get("/api/ui-view")).advanced === true;
    } catch (_) {
      advanced = false;          // 옛 서버·네트워크 — 기본 화면으로
    }
    saved = advanced;            // 서버가 가진 값(읽기 실패면 꺼짐으로 본다)
  }
  render();
}

/** 스위치를 켜고 끈다 — 화면을 먼저 바꾸고, 저장은 누른 순서대로 하나씩. 주소창 지정 창은 저장하지 않는다.
 *  저장에 실패하면 그 뒤로 더 누른 게 없을 때만(누른 차례 번호로 판단) 서버가 가진 값으로 되돌리고, 실패는 늘 알린다. */
export function setAdvanced(on) {
  advanced = Boolean(on);
  render();
  announce();
  if (pinned) return Promise.resolve();
  const want = advanced;
  const mine = ++latest;
  queue = queue.then(async () => {
    try {
      await api.put("/api/ui-view", { advanced: want });
      saved = want;
    } catch (err) {
      if (mine === latest) {
        advanced = saved;
        render();
        announce();
      }
      report(t("'고급 설정 보기'를 저장하지 못했습니다: {0}", tErr(err)), "log-error");
    }
  }).catch(() => {});            // 알림이 예외를 내도 다음 저장이 멈추지 않게
  return queue;
}

/** 부팅에서 한 번(load 다음) — 사이드바 스위치를 누르면 켜고 끈다. opts.report(message, css) — 결과 한 줄. */
export function install(opts = {}) {
  if (installed) return;
  installed = true;
  if (typeof opts.report === "function") report = opts.report;
  const btn = document.getElementById("view-btn");
  if (btn) btn.addEventListener("click", () => setAdvanced(!advanced));
  render();
}
