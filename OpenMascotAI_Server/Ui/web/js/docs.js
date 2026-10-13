// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/docs.js
// 탭별 설명서 링크(스펙 2026-09-22 web-manual-links) — 사이드바 #docs-link의 href를 활성 탭에 맞는
// 깃북 페이지(한/영)로 맞추고, About 탭의 #about-manual-link도 현재 언어의 사이트로 채운다.
// 문구는 index.html의 정적 텍스트(localizeDom이 번역)라 여기서는 만들지 않는다. 탭 모듈을 import하지 않는다.
// 탭 매핑 밖의 페이지(다른 기기 접속 카드의 [방화벽 여는 방법 ↗] → firewall)는 docUrl(page, lang)로 만든다.
// EN: Per-tab manual link — keeps the sidebar #docs-link pointing at the GitBook page (ko/en) for the
//     active tab and fixes the About tab's manual link for the current language. No text is built here.
// ──────────────────────────────────────────────────────────────────────────────
import { language } from "./i18n.js";

// 깃북 사이트 — 클라이언트 GuideSource.SiteBase와 같은 값(테스트가 대조한다). 영어판은 /en.
const SITE = "https://melissa-industry.gitbook.io/openmascotai";

// 사이드바 data-tab → 깃북 페이지(파일 경로, 확장자 없음). 깃북이 실제 슬러그로 307 리다이렉트한다.
// about은 없다(About 탭에는 자체 링크가 있다). 탭이 늘면 test_docs_pages_cover_every_sidebar_tab_except_about이 잡는다.
export const PAGES = {
  monitoring: "server/monitoring",
  llm: "server/llm",
  ttsfilter: "server/tts-filter-rag",
  library: "server/library",
  character: "server/character",
  memory: "server/memory",
  sql: "server/maintenance",
  update: "server/maintenance",
  // 임시 매핑 — 2단계 새 탭(기기 연결·기록·진단)은 설명서를 정리하는 덩어리 3 전까지 지금 있는 모니터링 페이지로 잇는다
  // (스펙 2026-10-13 control-panel-ui §2 — 두 탭의 내용이 아직 그 페이지에 있다)
  devices: "server/monitoring",
  logs: "server/monitoring",
};

/** 현재 언어의 깃북 사이트 루트. "en"이면 /en, 그 외는 한국어. */
export function siteUrl(lang) {
  return lang === "en" ? SITE + "/en" : SITE;
}

/** 탭의 깃북 페이지 URL. 매핑이 없으면 null. */
export function pageUrl(tab, lang) {
  const page = PAGES[tab];
  return page ? siteUrl(lang) + "/" + page : null;
}

/** 탭 매핑 밖의 설명서 페이지 URL — page는 파일 경로(확장자 없음, 예: "firewall"). 폴더 안 페이지는 깃북이 실제 슬러그로 307
 *  리다이렉트하고, 루트 페이지(firewall·faq 등)는 docs/manual/{ko,en}/.gitbook.yaml의 redirects가 보낸다(없으면 404). */
export function docUrl(page, lang) {
  return siteUrl(lang) + "/" + page;
}

/** #docs-link를 탭에 맞춘다 — 매핑이 없으면 숨긴다. */
function applyTab(tab) {
  const a = document.getElementById("docs-link");
  if (!a) return;
  const url = pageUrl(tab, language());
  a.classList.toggle("hidden", !url);
  a.href = url || siteUrl(language());   // 숨긴 상태에서도 href를 정합하게(이전 탭 주소 잔류 방지)
}

/** 지금 활성인 사이드바 탭 이름(부팅 직후는 index.html의 .active 버튼). */
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
  return btn ? btn.dataset.tab : "";
}

/** 부팅 끝에 한 번 — 현재 탭으로 맞추고 탭 전환 이벤트를 구독한다. About 링크도 언어에 맞춘다. */
export function install() {
  const about = document.getElementById("about-manual-link");
  if (about) about.href = siteUrl(language());
  applyTab(activeTab());
  window.addEventListener("oma:tab-shown", (e) => applyTab(e.detail && e.detail.tab));
}
