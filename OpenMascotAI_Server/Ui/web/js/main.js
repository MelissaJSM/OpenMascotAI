// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/main.js
// 관리 패널 웹 UI의 진입 모듈(index.html이 type="module"로 로드) — 탭 모듈 부팅, 사이드바 탭 전환,
// 설정 적용 버튼(바뀐 것이 없으면 누를 수 없다 → 칸 검사 → 처리 방식이 바뀌었으면 그 결과를 묻는 창·아니면 다시 시작 확인 창 → PUT /api/config
// + 미적용 강조 — 저장 뒤 기준선은 보낸 폼이라(dirty.capture·rebase) 저장하는 동안 고친 칸은 미적용으로 남는다. 탭의 저장 결과 훅(onSaved)도
// 보낸 폼을 받아 '저장된 값' 기록을 옮기므로 그 칸은 다음 [설정 적용]의 검사도 받는다 — 7단계 최종 검토), 미적용 탭 점·변경 취소,
// 처리 방식 고르기(대화 모델 탭 맨 위 카드 — 폼만 바꾸고 저장은 [설정 적용], 저장하는 동안에도 고를 수 있다, 스펙 2026-10-13
// control-panel-ui §5-2), 언어 토글, '고급 설정 보기' 스위치 부팅(view.js — 끄면 막힌 고급 칸 알림의 이름표를 쉬운 이름으로 바꿔 쓴다),
// 프로그램 종료(확인 창), 부팅·탭 실패 카드([다시 시도] — 사라질 것이 있으면 먼저 묻는다)·관리 서버 연결 끊김 배너.
// 확인 창은 모두 패널 안 창(dialog.js — 스펙 2026-10-13 control-panel-ui §5-1)이고 창 글은 …Dialog 함수가 만든다. 창은 페이지를 멈추지
// 않으므로 답을 받은 뒤 그사이 바뀌었을 수 있는 것(저장 중·다시 시작 중·다시 시작이 지나갔는지·서버가 켜졌는지)을 다시 보고, 맞지 않으면
// 알림 한 줄로 그만둔다. 저장이 끝나서 뜨는 다시 시작 창은 첫 포커스가 [나중에 하기]다(누르던 Enter가 읽기도 전에 다시 시작하지 않게).
// 설정 적용 결과와 새로 읽은 뒤의 안내는 사이드바 결과 알림(notice.js, 보고서 U1)으로도 보인다. 탭 모듈은 main.js를
// import하지 않는다(의존은 한 방향).
// 저장하지 않은 입력(js/unsaved.js — 설정이 아닌 데이터 편집: 기억 메모·고치던 기억·적던 프로필 이름, 스펙 §5-2)도 그 탭 버튼에 점을 달고,
// 사이드바 탭 버튼으로 그 탭을 떠나기 전에 창으로 묻는다(쓰던 글은 탭을 옮겨도 그 탭에 남는다 — 잊지 않게 알리는 창). 닫거나 페이지를
// 새로 읽을 때도 이름까지 말한다(떠날 때 경고·[프로그램 종료] 창·네이티브 창 X 확인 — POST /api/ui/dirty의 unsaved, 새로 읽는 창은 reload.js).
// 재시작이 필요 없는 설정(보고서 F17): GET /api/config의 panel_only_keys로 바뀐 키(dirty.changedKeys)가 전부 관리 패널
// 전용이면 [설정 적용] 둘째 줄을 "변경 있음 (재시작 없음)"으로 보이고 재시작을 묻지 않는다 — 그때는 ?defer_restart=1로 저장해
// 서버가 그래도 재시작을 요구하면(기동 시점 설정과 다른 키 등, restart_deferred) 저장 뒤에 묻는다. 관리 전용 칸 묶음
// (탭이 data-apply-keys로 표시)에는 '재시작 없음' 표시를 단다(공통 설계 2026-10-13 user-centered-ui §6-1 — 예전 이름 '바로 적용'은
// [설정 적용] 없이 바로 저장되는 칸의 '바로 저장'과 헷갈렸다).
// EN: Entry module of the web admin panel — boots every tab module (init/applyConfig), wires the
//     sidebar tab switch, the Apply button (unavailable while nothing changed; field checks, then a dialog about a provider-mode
//     change or a restart, then PUT /api/config with dirty highlight; the baseline after a save is the snapshot that was sent, and
//     the tabs' onSaved hooks take their saved values from it too, so edits made while it was in flight stay dirty and still get
//     checked), per-tab dirty dots and "discard changes", the provider-mode pick from the chat-model tab's top card (form only -
//     Apply saves it; allowed while a save runs), the language toggle, the "show advanced settings" switch (view.js; turning it
//     off rewrites a blocked-field notice that names an advanced label), Exit (with a confirm when something would be lost), the
//     boot/tab failure cards (Retry asks first when something would be lost) and the connection-lost banner. Apply results and post-reload
//     notices also go to the sidebar notice. Every confirm is the in-panel dialog (dialog.js); after an answer the handler
//     re-checks what may have changed while the dialog was open and stops with a notice when it no longer applies.
//     Panel-only settings (panel_only_keys) apply without a restart: the button says so, saves without asking and
//     asks afterwards only when the server still reports a deferred restart; panel-only field groups get a badge.
//     Tabs never import main.js; shared collectors are injected downward (dirty.install/trackTabs, llm.setConfigCollector).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { connect, on } from "./ws.js";
import { setBlocked, setBusy } from "./busy.js";
import { confirmDialog } from "./dialog.js";
import { restartCostText } from "./restart_cost.js";
import * as dirty from "./dirty.js";
import * as unsaved from "./unsaved.js";
import * as docs from "./docs.js";
import * as view from "./view.js";
import * as hiddenValues from "./hidden_values.js";
import { levelOf } from "./levels.js";
import { setLoraItems } from "./lora_names.js";
import { notify, rewriteNotice } from "./notice.js";
import { fillMore, moreHtml } from "./details.js";
import { refWarningCount, refWarningPointer } from "./voice_file_notes.js";
import { inputLossLine, reloadLossLines, reloadPage, reloadState } from "./reload.js";
import { restartShown } from "./service_state.js";
import * as logs from "./tabs/logs.js";
import * as monitoring from "./tabs/monitoring.js";
import * as llm from "./tabs/llm.js";
import * as ttsfilter from "./tabs/ttsfilter.js";
import * as asr from "./tabs/asr.js";
import * as library from "./tabs/library.js";
import * as devices from "./tabs/devices.js";
import * as character from "./tabs/character.js";
import * as memory from "./tabs/memory.js";
import * as sql from "./tabs/sql.js";
import * as update from "./tabs/update.js";
import { language, langFromQuery, loadI18n, t, tErr, tMeta, tMsg } from "./i18n.js";

// 탭 모듈 등록부 — 각 모듈은 init(state) 필수, collectConfig()/applyConfig(config)/onSaved(result, sent)/validateConfig()는 선택.
// onSaved의 sent는 성공한 저장에서 보낸 폼(PUT 본문 — 실패면 없다): 탭의 '저장된 값' 기록은 지금 화면이 아니라 이것으로 옮긴다(7단계 최종 검토).
// 순서가 곧 부팅 순서. about 탭은 정적 HTML이라 여기 없다. 기록·진단(logs)이 맨 앞 — 다른 탭이 안내를 남기기 전에 로그창을 만든다.
const tabs = { logs, monitoring, llm, ttsfilter, asr, library, devices, character, memory, sql, update };

// 모듈 이름 → 그 화면이 있는 사이드바 탭(data-tab). 표에 없으면 같은 이름 — 음성 인식(asr)은 목소리 탭(ttsfilter) 안에 그린다
// (스펙 2026-10-13 control-panel-ui §2). 탭 점(바뀐 탭)·적용을 막은 칸으로 옮기기·초기화 실패 보고가 이 표로 탭을 찾는다.
const NAV_OF = { asr: "ttsfilter" };

// 한 탭을 둘이 나눠 그리는 모듈의 부분 이름(원문 — 쓰는 곳에서 t()) — 그 부분만 부팅에 실패하면 실패 카드·알림이 "이 탭"이 아니라 그 부분을
// 말한다(목소리·듣기 탭: 목소리 카드는 ttsfilter, 듣기 카드는 asr — 관리 패널 2단계 Task 8 검토, 예전에는 음성 인식만 실패해도 "이 탭의 설정은
// 저장에서 제외"라고 했다). 이름은 화면에 보이는 카드 제목 그대로다('듣기' — 8단계 검토, 예전 '음성 인식'은 그 탭에 없는 이름이었다)
const PART_NAMES = {
  ttsfilter: "목소리", // loc-key
  asr: "듣기", // loc-key
};

/** 모듈 이름 → 사이드바 탭 이름(NAV_OF, 없으면 그대로). */
function navOf(name) {
  return NAV_OF[name] || name;
}

// 사이드바 이름 중 같은 한국어가 다른 곳에서 다른 영어로 쓰이는 것(탭 '다운로드' ↔ 버튼 [다운로드], 묶음 '대화' ↔ 대화 내보내기 칸의
// '대화')은 정적 HTML 번역(i18n.js localizeDom — 문맥 없음)으로 갈라지지 않는다 — 번역 표를 올린 직후 문맥(ctx)을 붙여 다시 쓴다.
// 표에 문맥 번역이 없으면 t()는 한국어 원문을 돌려준다 — 그대로 쓰면 localizeDom이 문맥 없이 번역해 둔 글(Download 등)을
// 한국어로 덮으므로 원문과 같으면 손대지 않는다(한국어 화면도 이 경우 — 이미 같은 글이다).
/** 사이드바 탭 '다운로드'와 묶음 '대화'를 문맥 번역으로 바꾼다(번역이 있을 때만). 부팅 때 loadI18n 바로 뒤에 한 번. */
function localizeSidebar() {
  // [선택자, 문맥 번역, 한국어 원문] — 원문은 번역이 있는지 가리는 데만 쓴다(화면에 넣지 않는다). loc-ignore는 그 줄의 문자열을
  // 모두 번역 키에서 빼므로 원문은 t() 줄과 나눠 다음 줄에 둔다
  const labels = [
    ['.nav-btn[data-tab="library"]', t("다운로드", { ctx: "사이드바 탭" }),
     "다운로드"],   // loc-ignore — 비교용 원문
    ["#nav-cap-chat", t("대화", { ctx: "사이드바 묶음" }),
     "대화"],       // loc-ignore — 비교용 원문
  ];
  for (const [selector, label, source] of labels) {
    const el = document.querySelector(selector);
    if (el && label !== source) el.textContent = label;
  }
}

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 탭의 log() 래퍼와 같은 규칙). tech(원문)가
 *  있으면 로그 줄 끝에만 붙인다 — 알림은 쉬운 한 줄(기본 화면에 기술 원문을 내지 않는다). */
function report(message, css = "log-info", tech = "") {
  logs.appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });
  notify(message, css);
}

// 부팅 때 init/applyConfig가 예외를 낸 탭 이름(boot가 채운다). 그 탭 폼에는 기본값이 반쯤 남아 있을 수 있어
// 저장(collectAll)·미적용 판정(collectByTab)·저장 결과 훅(onSaved)에서 뺀다 — 서버 PUT /api/config는 받은 키만
// 현 설정 위에 합치므로 빠진 탭의 저장값은 그대로 지켜진다(다른 탭 때문에 [설정 적용]을 눌러도 덮이지 않는다).
const failedTabs = new Set();

/** 저장·판정에 참여하는 탭의 [이름, 모듈] 목록 — 부팅 실패 탭(failedTabs)은 뺀다. */
function liveTabs() {
  return Object.entries(tabs).filter(([name]) => !failedTabs.has(name));
}

// 모든 탭의 폼 상태를 한 객체로 — 설정 적용(PUT 본문)과 dirty 판정(기준선 비교)이 같은 함수를 쓴다.
/** 탭별 collectConfig()를 얕게 합친 설정 객체(부팅 실패 탭 제외). 키가 겹치면 뒤 탭이 이긴다. 순수 함수여야 한다 — dirty.js의 1초 폴링이 부른다. */
function collectAll() {
  const data = {};
  for (const [, mod] of liveTabs()) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  return data;
}

/** 탭 이름별 collectConfig()(부팅 실패 탭 제외) — dirty.js가 탭마다 기준선과 비교해 탭 버튼에 점을 단다(보고서 U18). 순수 함수. */
function collectByTab() {
  const out = {};
  for (const [name, mod] of liveTabs()) {
    if (mod.collectConfig) out[name] = mod.collectConfig();
  }
  return out;
}

// ── 탭 전환 ──────────────────────────────────────────────────────────────────
/**
 * 사이드바 탭 name을 보이고 oma:tab-shown을 쏜다 — 버튼 클릭·새로 읽은 뒤 복귀(boot의 reloadState)·첫 API 전환 안내·적용을 막은
 * 칸으로 옮기기(blockedByInvalidFields)·부팅 실패 카드·'고급 설정 보기'를 끈 뒤 첫 탭으로가 부른다. 열었으면 true.
 * 버튼이 숨은 탭(고급 전용인데 '고급 설정 보기'가 꺼짐 — 스펙 2026-10-13 control-panel-ui §7)은 열지 않고 지금 탭에 머문다(false) —
 * 새로 읽은 뒤 복귀나 막힌 칸이 숨은 탭을 가리켜도 숨은 탭이 열리지 않는다.
 * 연 탭의 버튼이 탭 목록(#nav-list) 스크롤 밖이면 보이는 데까지만 굴린다.
 */
function showTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  const section = document.getElementById(`tab-${name}`);
  if (!btn || !section || btn.getClientRects().length === 0) return false;
  document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
  document.querySelectorAll(".tab").forEach((el) => el.classList.remove("active"));
  btn.classList.add("active");
  section.classList.add("active");
  // 탭이 보이게 됐다 — 주기 조회를 하는 탭(API 사용량 카드 등)이 타이머를 기다리지 않고 바로 새로고침한다
  window.dispatchEvent(new CustomEvent("oma:tab-shown", { detail: { tab: name } }));
  // 탭 목록만 스크롤된다 — 버튼을 누르지 않고 온 길(새로 읽은 뒤 복귀·막힌 칸으로 옮기기·알림)이나, 위 이벤트로 설명서 링크가
  // 다시 생겨(정보 → 다른 탭) 아래 묶음이 커지면 지금 탭 버튼이 목록 밖에 있을 수 있다. 이벤트 뒤에 불러 커진 크기로 잰다
  btn.scrollIntoView({ block: "nearest" });
  return true;
}

/**
 * 탭 목록(#nav-list)의 크기가 바뀌면 지금 탭 버튼을 다시 보이게 한다(목록 밖이면 보이는 데까지만 굴린다) — 결과 알림·설명서 링크·
 * [변경 취소]로 아래 묶음(#sidebar-foot)이 커지면 목록이 줄고, 창 높이가 바뀌어도 그렇다. 목록 안 업데이트 배너는 목록 크기를
 * 바꾸지 않고 탭 버튼만 밀어 내리므로 배너도 함께 지켜본다. 부팅 때 한 번.
 */
function keepActiveTabInView() {
  const list = document.getElementById("nav-list");
  if (!list || typeof ResizeObserver !== "function") return;
  const observer = new ResizeObserver(() => {
    const btn = document.querySelector(".nav-btn.active");
    if (btn) btn.scrollIntoView({ block: "nearest" });
  });
  observer.observe(list);
  const banner = document.getElementById("update-banner");
  if (banner) observer.observe(banner);
}

/** 지금 보이는 사이드바 탭 이름(없으면 "monitoring"). */
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
  return btn ? btn.dataset.tab : "monitoring";
}

// 사이드바 탭 버튼 — 지금 탭에 저장하지 않은 입력(js/unsaved.js)이 있으면 다른 탭으로 가기 전에 묻는다(스펙 2026-10-13 control-panel-ui §5-2).
// 프로그램이 옮기는 길(바로 가기·새로 읽은 뒤 복귀·적용을 막은 칸으로)은 묻지 않는다 — 쓰던 글은 탭을 옮겨도 그 탭에 남는다.
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => leaveTabTo(btn.dataset.tab));
});

/** 사이드바 탭 버튼으로 name 탭으로 간다 — 지금 탭에 저장하지 않은 입력이 있으면 창으로 묻고([이 탭에 머물기]면 가지 않는다) 연다. 창이 열린
 *  동안 그 입력의 [저장]이 끝나 저장하지 않은 입력이 없어졌으면 물은 까닭이 없어졌으니 답과 상관없이 간다(7단계 최종 검토). */
async function leaveTabTo(name) {
  const from = activeTab();
  const inputs = from === name ? "" : unsaved.names(from);
  if (inputs) {
    const go = await confirmDialog(leaveTabDialog(inputs));
    // 창이 열린 동안 누르고 기다리던 [저장](기억 메모·프로필 이름)이 끝났을 수 있다 — 저장하지 않은 입력이 이제 없으면 [이 탭에 머물기]여도 누른
    // 탭으로 간다. 탭 버튼·칸은 창이 막고(바탕 inert), 쓰던 글은 탭을 옮겨도 그 탭에 남는다
    if (!go && unsaved.names(from)) return;
  }
  showTab(name);
}

/** 저장하지 않은 입력을 두고 다른 탭으로 갈 때의 창 — 무엇을 저장하지 않았는지(이름), 탭을 옮겨도 남지만 새로 읽거나 닫으면 사라진다는 것.
 *  다른 탭으로 가도 잃는 것이 없어 빨강이 아니다. */
function leaveTabDialog(inputs) {
  return {
    title: t("저장하지 않은 입력을 두고 다른 탭으로 갈까요?"),
    items: [t("저장하지 않은 것: {0}", inputs),
            t("탭을 옮겨도 쓰던 내용은 그 탭에 그대로 남습니다 — 페이지를 새로 읽거나 프로그램을 닫으면 사라집니다.")],
    confirm: t("다른 탭으로 가기"),
    cancel: t("이 탭에 머물기"),
  };
}

// '고급 설정 보기'를 끄면 고급 전용 탭 버튼이 사라진다 — 그 탭을 보던 중이었으면 첫 탭으로 옮긴다(스펙 2026-10-13 control-panel-ui §7).
window.addEventListener("oma:view-changed", () => {
  const btn = document.querySelector(".nav-btn.active");
  if (btn && btn.getClientRects().length === 0) showTab("monitoring");
});

// 탭 모듈의 바로 가기 요청(js/goto.js — 홈 '문제' 카드·'처음 설정'·DB 카드). 고급 전용 탭·고급 칸을 가리키면(detail.advanced)
// '고급 설정 보기'를 먼저 켠다(공통 설계 2026-10-13 user-centered-ui §4-4 — 버튼 이름이 그렇게 말한다. 이미 켜져 있으면 다시 저장하지
// 않는다). 열었는지를 detail.handled로 돌려준다 — 칸(detail.key)까지 옮기기와 초점은 이 처리가 끝난 뒤 goto.js가 한다(revealSetting).
window.addEventListener("oma:go-tab", (e) => {
  const d = e.detail || {};
  if (d.advanced && !view.isAdvanced()) view.setAdvanced(true);
  d.handled = showTab(d.tab);
});

// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3, 2026-10-13 control-panel-ui §5-2) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고, 실행 중 적용(= 전 프로세스 재시작)은 확인창을
// 거친다. 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 §5-2 — 예전에는 바뀐 것이 없어도 눌러 서버를 다시 시작했다). 서버만 다시
// 시작하려면 홈의 [다시 시작].
let running = false;        // WS status.running — 메인 프로세스 생존
let overall = "stopped";    // WS status.overall
let lastStatus = {};        // 마지막 상태 프레임(WS status·부팅 /api/state.status) — 홈에 [다시 시작]이 보이는지(service_state.restartShown — 오류 표시까지 본다)
let applying = false;       // PUT 진행 중
let restartSeen = false;    // 저장 뒤 다시 시작 창(offerRestart)을 연 뒤 서버가 다시 시작하기 시작했는가 — 창을 열 때 끄고 status가 켠다
let savedMode = "local";    // WS status.provider_mode — 저장된 LLM 프로바이더 모드(토글 판정의 기준)
let changedTabLabels = [];  // 미적용 변경이 있는 탭의 버튼 이름(표시 언어) — 설정 적용 버튼 툴팁
const runningDownloads = new Set();   // 진행 중인 다운로드 키(download_progress·/api/state.downloads) — 종료 확인 사유
let panelOnlyKeys = new Set();        // GET /api/config의 panel_only_keys — 바뀌어도 재시작이 필요 없는 설정 키(보고서 F17)

/** 폼(대화 모델 탭 화면)이 고른 프로바이더 모드 — 대화 모델 탭이 부팅에 실패했으면 그 폼을 읽지 않고 저장된 모드로 대신한다. */
function formProviderMode() {
  return failedTabs.has("llm") ? savedMode : llm.providerMode();
}

/**
 * 지금 [설정 적용]을 누르면 서버를 다시 시작해야 할 것 같은가(웹의 짐작, 보고서 F17) — 바뀐 키 중 관리 패널 전용(panel_only_keys — API 키
 * 칸도 든다)이 아닌 것이 있으면 참. 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 2026-10-13 control-panel-ui §5-2). 최종 판정은
 * 서버다(기동 시점 설정·표기 차이) — 거짓으로 짐작하고 묻지 않은 저장은 서버가 restart_deferred로 되돌려 주고 그때 묻는다
 * (applyConfig·offerRestart).
 */
function restartLikely() {
  return dirty.changedKeys().some((k) => !panelOnlyKeys.has(k));
}

/** [설정 적용]이 서버를 다시 시작하기 전의 창(보고서 F17 — 다시 시작이 필요해 보일 때만 미리 묻는다) — 끊기는 것·걸리는 시간은 지금 폼의
 *  처리 방식에 따라 다르다(공용 restart_cost.js — 다시 시작을 묻는 창은 모두 같은 줄). */
function restartDialog() {
  return {
    title: t("설정을 저장하고 서버를 다시 시작할까요?"),
    items: [restartCostText(formProviderMode())],
    confirm: t("저장하고 다시 시작"),
  };
}

// 처리 방식이 바뀐 [설정 적용]의 창(대화 모델 탭 맨 위 카드 — 고르기만 하고 [설정 적용]으로 저장한다, 스펙 2026-10-13 control-panel-ui §5-2) —
// 바뀌는 결과(어디서 처리하는지·대화가 밖으로 나가는지·요금), 다시 시작 여부, 되돌리는 곳을 한 번에. 외부 서비스로 가는 창은 모델이 정해져
// 있을 때만 뜬다(비어 있으면 [설정 적용]이 그 전에 막는다 — llm.js validateConfig).
/** mode("api" | "local")로 바꿔 저장할 때의 창 — 어디서 처리하는지(외부 서비스면 쓸 모델·대화가 그 서비스로 나감·요금, 리얼톡 요금), 다시
 *  시작 여부(지금 서버 상태 — 켜져 있으면 끊기는 것·걸리는 시간은 다시 시작을 묻는 다른 창과 같은 공용 restart_cost.js 줄, 바꿀 처리 방식
 *  기준. 답을 받은 뒤 서버 상태가 바뀌었으면 저장하지 않는다), 되돌리는 곳. 관찰 발화 상한(observe_speak_max_per_hour)은 웹에 없어
 *  리얼톡이 켜졌는지 모른다 — 외부 서비스면 늘 넣는다(스펙 2026-09-10 §7-1). 다른 설정 변경도 함께 저장되는 것은 [설정 적용]이라 따로 말하지 않는다. */
function modeDialog(mode) {
  const toApi = mode === "api";
  return {
    title: toApi ? t("대화를 외부 서비스에서 처리하도록 저장할까요?") : t("대화를 이 컴퓨터에서 처리하도록 저장할까요?"),
    items: [
      toApi ? t("OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.", llm.apiModelId())
        : t("대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다)."),
      toApi && t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다."),
      toApi && t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금도 계속 나갑니다 — 캐릭터 앱의 리얼톡 설정을 확인하세요."),
      running ? t("저장하면 서버를 다시 시작합니다.") : t("다음에 서버를 켤 때부터 적용됩니다."),
      running && restartCostText(mode),
      t("'어디서 대화를 처리할까요?' 카드에서 언제든 다시 바꿀 수 있습니다."),
    ],
    confirm: running ? t("저장하고 다시 시작") : t("저장"),
  };
}

// 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)의 고르기 — 폼(대화 모델 탭 화면)만 바꾼다(스펙 2026-10-13 control-panel-ui §5-2): 미적용
// 표시가 켜지고(그 버튼의 "(미적용)"·탭 점·[설정 적용]), 저장은 [설정 적용]이 바뀌는 결과를 창으로 알린 뒤 한다(modeDialog). 저장된 처리
// 방식으로 되돌리면 표시가 꺼진다.
//   · 모델 없이 외부 서비스를 고르면 그 화면 맨 위 안내 카드를 켠다(보고서 U6) — 모델을 고르기 전에는 [설정 적용]이 막힌다(llm.js validateConfig).
//   · 저장하는 동안에도 고를 수 있다 — 다른 칸처럼 폼만 바뀌고 미적용으로 남는다(7단계 최종 검토: 예전에는 기준선이 저장 뒤의 폼이라 그 누름을
//     말없이 버렸다. 이제 기준선·저장값 기록·결과 줄·저장 뒤 다시 시작 창은 모두 보낸 폼을 본다 — applyConfig·탭 onSaved).
//   · 대화 모델 탭이 부팅에 실패했으면 바꿀 화면이 없다 — 안내만 남긴다(그 탭은 저장에서도 빠져 있다).
window.addEventListener("oma:set-provider-mode", (e) => {
  if (failedTabs.has("llm")) {
    report(t("대화 모델 탭을 불러오지 못해 대화를 처리할 곳을 바꿀 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-warning");
    return;
  }
  const mode = e.detail.mode;
  if (mode === llm.providerMode()) return;
  llm.setProviderMode(mode);
  llm.showApiSetupNote(mode === "api" && mode !== savedMode && !llm.apiModelId());
  dirty.recheck();
});

/**
 * 설정 적용 버튼의 라벨·둘째 줄·누를 수 있는지·dirty 강조·풍선과 변경 취소 버튼 표시를 현재 상태(applying·overall·dirty·바뀐 키·running)에서
 * 다시 그린다. dirty 전환·바뀐 키·탭 목록 변경·WS status·적용 전후에 부른다. 우선순위: 저장 중 > 재시작 중 > 변경 있음 > 바뀐 것 없음.
 * 둘째 줄은 관리 전용 값만 바뀌었으면 "(재시작 없음)", 아니면 실행 중일 때 "(재시작)".
 * 누를 수 없을 때 — 저장·다시 시작하는 동안(바쁨)과 바뀐 것이 없을 때(막힘, 스펙 2026-10-13 control-panel-ui §5-2) — 는 disabled가 아니라
 * aria-disabled(busy.js setBusy·setBlocked)라 방금 누른 키보드 사용자의 포커스가 버튼에 남는다(예전에는 저장하는 동안 disabled가 되어
 * 포커스가 body로 떨어졌다). 그동안의 누름은 처리기가 무시한다. 바뀐 것이 없으면 풍선이 홈의 [다시 시작]을 가리킨다 — 그 버튼이 보일 때만
 * (서버가 켜져 있고 오류 표시가 없을 때 — 홈 버튼과 같은 공용 판정 service_state.restartShown), 아니면 버튼 이름 없이 언제 누를 수 있는지만.
 */
function updateApplyButton() {
  const btn = document.getElementById("apply-btn");
  if (!btn) return;            // 프로그램 종료로 body가 비워진 뒤 폴링·status가 와도 죽지 않게
  const isDirty = dirty.isDirty();
  const busy = applying || overall === "restarting";
  const homeRestart = restartShown(lastStatus);   // 홈에 [다시 시작]이 보인다(tabs/monitoring/status_card.js renderButtons와 같은 판정)
  let label = t("설정 적용");
  let sub = "";                // 둘째 줄(작게) — 사이드바 폭(180px)에 한 줄로는 안 들어간다
  if (applying) label = t("저장 중…");
  else if (overall === "restarting") label = t("재시작 중…");
  else if (isDirty && !restartLikely()) sub = t("변경 있음 (재시작 없음)");
  else if (isDirty) sub = running ? t("변경 있음 (재시작)") : t("변경 있음");
  btn.textContent = label;
  if (sub) {
    const small = document.createElement("small");
    small.textContent = sub;
    btn.appendChild(small);
  }
  setBusy(btn, busy);                    // 바쁨 먼저 — 바쁜 동안 setBlocked(false)는 aria-disabled를 남긴다
  setBlocked(btn, !busy && !isDirty);
  btn.classList.toggle("dirty", isDirty && !busy);
  const tip = !busy && !isDirty
    ? (homeRestart ? t("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요")
      : t("바뀐 설정이 없습니다 — 설정을 바꾸면 누를 수 있습니다"))
    : (isDirty && changedTabLabels.length ? t("바뀐 탭: {0}", changedTabLabels.join(", ")) : "");
  if (tip) btn.title = tip;
  else btn.removeAttribute("title");     // 빈 title은 화면 낭독기가 빈 설명을 읽는다
  const revert = document.getElementById("revert-btn");
  if (revert) revert.hidden = !isDirty || busy;
}
dirty.onChange(updateApplyButton);
dirty.onKeysChange(updateApplyButton);   // 관리 전용 값만 바뀌다가 재시작 키가 섞이는 등 — dirty 전환 없이도 둘째 줄이 바뀐다

// 미적용 변경·저장하지 않은 입력 여부를 관리 서버에 알려 둔다 — 파이썬은 폼을 모르므로 네이티브 창 X 확인(openmascotai.py)이 이 값을 읽는다
// (POST /api/ui/dirty, 보고서 U2 — 저장하지 않은 입력은 계획 7). 알리기 실패는 무시한다(확인창이 덜 뜰 뿐 동작은 막지 않는다).
/** 지금 미적용 변경·저장하지 않은 입력이 있는지 관리 서버에 보고한다(메모리 보관) — 둘 중 하나가 바뀔 때마다 둘 다 보낸다. */
function reportDirty() {
  api.post("/api/ui/dirty", { dirty: dirty.isDirty(), unsaved: unsaved.any() }).catch(() => {});
}
dirty.onChange(reportDirty);
unsaved.onChange(reportDirty);
// 관리 패널(이 페이지를 띄운 서버)이 다시 켜졌으면(업데이트 적용 등) 알려 둔 값이 없다 — 다시 붙을 때마다 다시 알린다(관리 패널 7단계 후속)
on("reconnect", reportDirty);

let dirtyNavTabs = new Set();      // 적용하지 않은 설정 변경이 있는 사이드바 탭(dirty.onTabsChange — 모듈 이름을 navOf로)
let unsavedNavTabs = new Set();    // 저장하지 않은 입력이 있는 사이드바 탭(unsaved.onChange)

/** 설정 변경이 있는 탭 목록을 받는다(보고서 U18) — names = dirty.onTabsChange 목록(모듈 이름). */
function renderDirtyTabs(names) {
  dirtyNavTabs = new Set(names.map(navOf));     // 모듈 이름 → 사이드바 탭(음성 인식이 바뀌면 목소리 탭에 점)
  renderTabMarks();
}

/** 탭 버튼에 점(•)을 단다 — 적용하지 않은 설정 변경(.dirty)·저장하지 않은 입력(.unsaved, 스펙 2026-10-13 control-panel-ui §5-2)이 있는 탭. 풍선은
 *  어느 쪽인지 말하고, 설정 적용 버튼 풍선에 쓸 탭 이름은 설정 변경이 있는 탭만 모은다([설정 적용]은 입력을 저장하지 않는다). */
function renderTabMarks() {
  const labels = [];
  document.querySelectorAll(".nav-btn").forEach((btn) => {
    const on = dirtyNavTabs.has(btn.dataset.tab);
    const typed = unsavedNavTabs.has(btn.dataset.tab);
    btn.classList.toggle("dirty", on);
    btn.classList.toggle("unsaved", typed);
    if (on) labels.push(btn.textContent.trim());
    if (on && typed) btn.title = t("적용하지 않은 변경과 저장하지 않은 입력이 있습니다");
    else if (on) btn.title = t("적용하지 않은 변경이 있습니다");
    else if (typed) btn.title = t("저장하지 않은 입력이 있습니다");
    else btn.removeAttribute("title");
  });
  changedTabLabels = labels;
  updateApplyButton();
}
dirty.onTabsChange(renderDirtyTabs);
unsaved.onChange((tabs) => {
  unsavedNavTabs = new Set(tabs);
  renderTabMarks();
});

on("status", (s) => {
  const was = overall;
  lastStatus = s || {};
  running = !!s.running;
  overall = s.overall || "stopped";
  if (overall === "restarting" && was !== "restarting") restartSeen = true;   // 다시 시작이 새로 시작됐다(offerRestart가 본다)
  savedMode = s.provider_mode === "api" ? "api" : "local";
  setConnBanner(false);        // 접속하면 서버가 status 스냅샷부터 보낸다 — 연결이 살아 있다
  updateApplyButton();
});

// PUT /api/config — 저장 결과(warnings 등)와 보낸 폼(sent — 탭이 저장값 기록을 옮기는 기준)은 onSaved를 가진 탭에 넘기고, 거부(400)·실패는
// System 로그에 남긴다. 성공하면 onSaved까지 끝난 뒤 보낸 폼을 기준선으로 다시 잡는다(dirty.rebase에 보낸 폼 — 저장하는 동안 고친 칸은
// 미적용으로 남는다, API 키 칸은 기준선에 들지 않아 저장되며 비워지면 강조가 꺼진다). 실패면 dirty 유지.
/**
 * 설정 저장 본체 — 폼을 한 번 모아(dirty.capture — 탭별 collectConfig) PUT /api/config로 보내고 결과를 System 로그·각 탭 onSaved에 전한다.
 * 예외를 밖으로 내지 않는다(실패도 로그로 끝 — 폼을 모으다 실패한 것도 알린다). applying 플래그는 호출자가 잡고 푼다.
 * askBeforeRestart(보고서 F17): 재시작을 미리 묻지 않은 저장 — ?defer_restart=1로 보내 서버가 멋대로 재시작하지 않게 하고,
 * 그래도 재시작이 필요하다는 답(restart_deferred)이 오면 저장을 마친 뒤 묻는다(offerRestart).
 */
async function applyConfig({ askBeforeRestart = false } = {}) {
  let snap = null;               // 보낸 폼 {config, tabs} — 저장이 끝나면 이것이 기준선이다(dirty.rebase)
  let result;
  try {
    snap = dirty.capture();      // 탭별로 한 번 모은다 — PUT 본문은 그 합(snap.config), 모으다 실패하면 아래 catch가 알린다
    result = await api.put(askBeforeRestart ? "/api/config?defer_restart=1" : "/api/config", snap.config);
  } catch (err) {
    if (!snap) {
      // 화면의 설정을 모으지 못했다(탭 화면이 덜 그려진 등) — 아무것도 보내지 않았다. 원문은 System 로그(고급 '기록·진단')에만, 알림은 쉬운 한 줄
      report(t("설정을 저장하지 못했습니다 — 화면의 설정을 읽지 못했습니다. 페이지를 새로 읽은 뒤 다시 누르세요"), "log-error",
             String((err && err.message) || err));
      return;
    }
    // 거부 사유(400 detail·detail_i18n)는 tErr로 번역 — 템플릿이 없으면 detail·message 원문
    report(t("설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
    // 거부 사유를 탭에도 넘긴다 — 어느 행이 막았는지 그 자리에서 보이게(error_i18n: 조각별 {tpl, args}). 부팅 실패 탭은 뺀다
    for (const [, mod] of liveTabs()) {
      if (mod.onSaved) mod.onSaved({ ok: false, warnings: [], error: tErr(err), error_i18n: err.detailI18n || null });
    }
    return;
  }
  // warnings는 한국어 문자열 목록, warnings_i18n은 같은 순서의 {tpl, args} — 있으면 템플릿으로 번역.
  // 로그에는 한 줄씩, 사이드바 알림에는 마지막 성공 줄 대신 경고를 남긴다(경고가 성공에 묻히지 않게)
  const warned = ((result && result.warnings) || []).map((w, i) => {
    const m = result.warnings_i18n && result.warnings_i18n[i];
    const txt = m && m.tpl ? tMeta(m) : t(w);
    const line = t("확인할 것: {0}", txt);
    logs.appendLog({ channel: "system", css: "log-warning", message: line });
    return line;
  });
  // 결과 한 줄(보고서 F17) — 재시작함 / 재시작을 웹에 맡김(아래에서 묻는다) / 관리 전용만 바뀌어 재시작 없이 반영 / 꺼진 서버라 다음 시작 때.
  // restart_required가 없는 옛 응답은 예전처럼 "다음에 서버를 켤 때 반영". 외부 서비스로 대화하면 대화 모델을 불러오지 않아 다시 시작이 빠르다 —
  // 처리 방식은 보낸 폼의 것(저장하는 동안 다시 고른 것은 미적용이다 — sentProviderMode)
  const sent = snap.config;
  const mode = sentProviderMode(sent);
  let saved;
  if (result && result.restarted) {
    saved = mode === "api"
      ? t("설정을 저장했습니다 — 서버를 다시 시작합니다(외부 서비스로 대화하면 몇 초면 끝납니다)")
      : t("설정을 저장했습니다 — 서버를 다시 시작합니다");
  } else if (result && result.restart_deferred) {
    saved = t("설정을 저장했습니다 — 서버를 다시 시작해야 반영되는 변경이 있습니다");
  } else if (result && result.restart_required === false) {
    saved = t("설정을 저장했습니다 — 재시작 없이 반영됐습니다");
  } else {
    saved = t("설정을 저장했습니다 — 다음에 서버를 켤 때 반영됩니다");
  }
  // API 키를 함께 저장했으면 어느 서비스 자리에 저장했는지와 끝 4자 — 키를 넣은 뒤 서비스를 바꿨으면 바꾼 서비스의 키가 이것으로 바뀌었다
  // (llm.apiKeySavedText — 보낸 서비스·서버 힌트, 대화 모델 탭이 부팅에 실패했으면 키를 보내지 않았다)
  const keyLine = llm.apiKeySavedText(result, sent);
  if (keyLine) saved = `${saved} · ${keyLine}`;
  logs.appendLog({ channel: "system", css: "log-success", message: saved });
  // 사이드바 알림은 짧게(관리 패널 7단계 후속 — 예전에는 저장 줄 뒤에 첫 경고 글을 그대로 이어 한 알림에 대시가 쌓였다): 목소리 파일 경고는
  // 목소리·듣기 탭이 그 줄에 달았으니(ttsfilter.js onSaved) 몇 개인지와 그곳만, 그 밖의 경고는 저장 줄의 머리와 첫 경고만(경고 글에 대시가
  // 있어 저장 줄의 꼬리는 뺀다 — 한 줄에 대시 하나). 줄마다의 경고는 위에서 서버 기록에 남겼다
  const refWarned = refWarningCount((result && result.warnings_i18n) || []);
  if (refWarned) notify(`${saved} · ${refWarningPointer(refWarned)}`, "log-warning");
  else if (warned.length) notify(`${t("설정을 저장했습니다")} · ${warned[0]}`, "log-warning");
  else notify(saved, "log-success");
  for (const [, mod] of liveTabs()) {     // 부팅 실패 탭은 저장에 끼지 않았으니 결과 훅도 부르지 않는다
    if (mod.onSaved) mod.onSaved(result, sent);
  }
  dirty.rebase(snap);          // 보낸 폼이 저장값 — 저장하는 동안 고친 칸(두 번째로 넣은 키 등)은 미적용으로 남는다
  hiddenValues.refresh();      // 숨긴 값 알림을 방금 저장한 값으로(기다리지 않는다 — 못 읽으면 지난 판정을 둔다)
  // 주 프로세스가 내려가 있어도(재시작 없이 저장된 경우 포함) 서버 put_config가 status를 직접
  // 발행하므로(관리 서버 쪽 처리) 여기서 별도로 /api/state를 당겨올 필요가 없다.
  if (result && result.restart_deferred) await offerRestart(mode);
}

/** 방금 보낸 폼의 처리 방식("api" | "local") — 대화 모델 탭이 부팅에 실패해 그 키를 보내지 않았으면 저장된 모드(savedMode). 저장 뒤의 결과
 *  줄·다시 시작 창은 지금 폼(formProviderMode)이 아니라 이것을 본다 — 저장하는 동안 처리 방식을 다시 골랐어도 저장된 것은 보낸 폼이다. */
function sentProviderMode(sent) {
  const m = sent && sent.LLM_PROVIDER_MODE;
  if (!m) return savedMode;
  return m === "api" ? "api" : "local";
}

/**
 * 저장 뒤 재시작 확인(보고서 F17) — 묻지 않고 저장했는데 서버가 재시작이 필요하다고 답했을 때(restart_deferred: 프로필을 불러오고
 * 미뤄 둔 재시작, 폼 표기 차이 등). 확인하면 POST /api/server/restart, 아니면 나중에 재시작하라는 안내만 남긴다(저장은 이미 끝났다).
 * 누른 버튼이 아니라 저장이 끝나서 뜨는 창이라 첫 포커스는 [나중에 하기](offerRestartDialog의 focusCancel — 누르던 Enter가 읽기도 전에
 * 다시 시작하지 않게). mode는 저장한 처리 방식(sentProviderMode — 다시 시작하면 그 방식으로 뜬다, 끊기는 것·걸리는 시간 줄의 기준).
 */
async function offerRestart(mode) {
  restartSeen = false;         // 창이 열린 동안 다시 시작이 지나가면 status가 켠다(시작했다 끝나 다시 켜졌어도 안다)
  if (!(await confirmDialog(offerRestartDialog(mode)))) {
    report(t("설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
    return;
  }
  // 창이 열린 동안 다시 시작이 시작됐으면 그것이 반영하고(이미 끝나 다시 켜졌어도 — 또 보내면 한 번 더 끊긴다), 서버가 꺼졌으면 다음에 켤 때
  // 반영된다 — 다시 시작을 보내지 않는다
  if (overall === "restarting" || !running || restartSeen) {
    report(overall === "restarting" ? t("서버가 이미 다시 시작하는 중입니다 — 끝나면 저장한 설정이 반영됩니다")
      : !running ? t("묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 저장한 설정이 반영됩니다")
        : t("묻는 사이 서버가 다시 시작해 저장한 설정이 이미 반영됐습니다"), "log-warning");
    return;
  }
  try {
    await api.post("/api/server/restart");
    report(t("서버를 다시 시작합니다"), "log-success");
  } catch (err) {
    report(t("서버를 다시 시작하지 못했습니다: {0}", tErr(err)), "log-error");   // 홈 [다시 시작] 실패와 같은 문장(tabs/monitoring.js)
  }
}

/** 저장 뒤 다시 시작을 묻는 창 — 다시 시작해야 반영되는 설정이 있다는 것, 끊기는 것·걸리는 시간(mode — 저장한 처리 방식 기준), 나중에 하는
 *  길(홈 [다시 시작]). 누르지 않았는데 뜨는 창이라 첫 포커스는 [나중에 하기](focusCancel — 빨강은 아니다). */
function offerRestartDialog(mode) {
  return {
    title: t("서버를 지금 다시 시작할까요?"),
    items: [t("저장한 설정 중에 서버를 다시 시작해야 반영되는 것이 있습니다."), restartCostText(mode),
            t("나중에 홈에서 [다시 시작]을 눌러도 됩니다.")],
    confirm: t("지금 다시 시작"),
    cancel: t("나중에 하기"),
    focusCancel: true,
  };
}

/**
 * 관리 패널 전용 설정(panel_only_keys)만 담은 칸 묶음에 '재시작 없음' 표시를 단다(보고서 F17) — 탭이 제목 등에 data-apply-keys
 * (공백으로 이은 설정 키)로 표시해 두고, 그 키가 전부 관리 전용일 때만 단다(서버 분류가 바뀌면 배지도 따라간다). 제목과 표시 사이에
 * 빈칸을 하나 넣는다 — 화면 낭독·글 복사에서 "컨셉 재료재시작 없음"처럼 붙어 읽히지 않게.
 */
function markPanelOnlyFields() {
  for (const el of document.querySelectorAll("[data-apply-keys]")) {
    const keys = el.dataset.applyKeys.split(/\s+/).filter(Boolean);
    if (!keys.length || !keys.every((k) => panelOnlyKeys.has(k)) || el.querySelector(".apply-badge")) continue;
    const badge = document.createElement("span");
    badge.className = "apply-badge";
    badge.textContent = t("재시작 없음");
    badge.title = t("이 칸만 바꿨다면 [설정 적용]을 눌러도 서버를 다시 시작하지 않습니다");
    el.append(" ", badge);
  }
}

/**
 * 적용 전 칸 검사(보고서 U7) — 탭의 validateConfig()가 돌려준 문제([{message, reveal, key?, input?, label?, reason?, view?, where?}] — 바꾼 값이
 * 범위 밖이거나 숫자가 아닌 칸, 외부 서비스의 모델 없음)가 있으면 저장하지 않는다. 첫 문제의 탭으로 옮겨 그 칸을 보이고(reveal) 사유를 로그·알림에
 * 남긴다. '고급 설정 보기'가 꺼져 숨은 고급 칸(levels.js advanced)이면 알림은 칸의 이름표(기술 용어 — 고급 화면용) 대신 숨긴 값 알림과 같은 쉬운
 * 이름으로 말하고, 고급을 켜면 보이는 칸(지금 처리 방식 화면 안)이면 '고급 설정 보기'를 켜고 그 칸으로 갈지 창으로 묻는다(스펙 2026-10-13
 * control-panel-ui §5-2, 공통 설계 §4-4 — 켜기는 바로 저장되는 일이라 묻지 않고 켜지 않는다). 창은 무엇이 맞지 않는지(넣을 수 있는 범위 —
 * reason)까지 말하고, 켜고 가면 알림은 그 칸의 이름표와 쉬운 이름을 함께 말한다(옮겨 간 칸은 이름표로 보인다). 켜기를 저장하지 못해 다시
 * 꺼지면(view.js) 그 칸이 다시 숨으므로 포커스를 [설정 적용]으로 돌려 둔다. 다른 처리 방식 화면의 칸은 켜도 보이지 않아 묻지 않고 그 화면으로
 * 가는 길을 알린다(otherViewNotice). 저장돼 있던 값이 범위 밖인 칸은 탭이 문제로 내지 않는다(경고만 — 서버도 같은 규칙). 막았으면 true.
 * 칸 이름표가 든 알림(고급 화면에서 막혔거나 켜고 간 뒤)은 notifyBlocked로 내 기억해 둔다 — '고급 설정 보기'를 끄면 쉬운 이름의 알림으로 바꿔
 * 쓴다(7단계 최종 검토 — 기본 화면에 '컨텍스트' 같은 이름표가 남았다). 부팅 실패 탭은 뺀다.
 */
async function blockedByInvalidFields() {
  for (const [name, mod] of liveTabs()) {
    const problems = (mod.validateConfig && mod.validateConfig()) || [];
    if (!problems.length) continue;
    for (const p of problems) {
      logs.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });   // 기록은 고급 화면 — 칸 이름표 그대로
    }
    const first = problems[0];
    const plain = hiddenFieldName(first);
    if (!plain) {
      // 숨은 탭(고급 끔)은 showTab이 열지 않는다 — 그때는 칸을 펼치지 않고 알림의 사유만 남긴다
      if (showTab(navOf(name)) && first.reveal) first.reveal();
      notifyBlocked(t("설정을 적용하지 않았습니다 — {0}", first.message), first);
      return true;
    }
    // 숨긴 고급 칸 — 고급을 켜면 보이는 칸이면(다른 처리 방식 화면([hidden]) 안이 아니면) 켜고 그 칸으로 갈지 묻는다
    const otherView = Boolean(first.input.closest("[hidden]"));
    if (!showTab(navOf(name)) || otherView) {
      notify(otherView ? otherViewNotice(plain, first.view)
        : t("설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{0}' 칸의 값을 고치세요", plain), "log-error");
      return true;
    }
    if (!(await confirmDialog(hiddenFieldDialog(plain, first.reason)))) {
      notify(t("설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{0}' 칸의 값을 고치세요", plain), "log-error");
      return true;
    }
    // 창이 열린 동안 바뀌는 것 없음 — 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다. 켜기는 이미 켜져 있으면 다시 저장하지 않는다
    const saving = view.isAdvanced() ? null : view.setAdvanced(true);   // 바로 저장 — 실패하면 view.js가 다시 끄고 그 사유를 알린다
    if (showTab(navOf(name)) && first.reveal) first.reveal();
    if (saving) await saving;
    if (!view.isAdvanced()) {
      // 켜기를 저장하지 못해 다시 꺼졌다 — 옮겨 간 칸이 다시 숨어 포커스가 body로 떨어진다. [설정 적용]으로 돌려 두고 쉬운 한 줄로 알린다
      const btn = document.getElementById("apply-btn");
      if (btn) btn.focus();
      notify(t("설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜지 못했습니다. 사이드바 맨 아래에서 다시 켠 뒤 '{0}' 칸의 값을 고치세요", plain),
             "log-error");
      return true;
    }
    notifyBlocked(t("설정을 적용하지 않았습니다 — '{0}' 칸({1})의 값을 고친 뒤 [설정 적용]을 다시 누르세요", first.label || plain, plain), first);
    return true;
  }
  return false;
}

// [설정 적용]을 막은 고급 칸의 알림 중 칸 이름표(고급 화면용 기술 용어 — '컨텍스트' 등)가 든 것 {text, problem} — '고급 설정 보기'를 끄면 그
// 이름표가 기본 화면에 남지 않게 쉬운 이름의 알림으로 바꿔 쓴다(아래 oma:view-changed). 고급 칸이 아니면(기본 칸의 이름표) 기억하지 않는다.
let labelNotice = null;

/** [설정 적용]을 막은 칸의 알림(빨강)을 보이고, 고급 칸(levels.js advanced)이면 그 글과 문제를 기억해 둔다(labelNotice). */
function notifyBlocked(text, problem) {
  notify(text, "log-error");
  labelNotice = problem && problem.key && levelOf(problem.key) === "advanced" ? { text, problem } : null;
}

/** 숨은 고급 칸이 막은 [설정 적용]의 기본 화면 알림 — 다른 처리 방식 화면([hidden])의 칸이면 그 화면으로 가는 길(otherViewNotice), 아니면
 *  '고급 설정 보기'를 켜고 고치는 길(창에서 [취소]를 골랐을 때와 같은 글). plain은 그 칸의 쉬운 이름(hiddenFieldName). */
function plainBlockNotice(p, plain) {
  return p.input && p.input.closest("[hidden]") ? otherViewNotice(plain, p.view)
    : t("설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{0}' 칸의 값을 고치세요", plain);
}

// '고급 설정 보기'를 끄면 — [설정 적용]을 막은 고급 칸의 알림(칸 이름표가 든 것)이 아직 떠 있으면 쉬운 이름의 같은 알림으로 바꿔 쓴다(7단계 최종
// 검토 — 켜고 그 칸으로 간 뒤 끄면 '컨텍스트'가 기본 화면에 남았다). 다른 알림으로 바뀌었거나 닫혔으면 그대로 둔다(rewriteNotice)
window.addEventListener("oma:view-changed", () => {
  if (view.isAdvanced() || !labelNotice) return;
  const { text, problem } = labelNotice;
  labelNotice = null;
  const plain = hiddenFieldName(problem);
  if (plain) rewriteNotice(text, plainBlockNotice(problem, plain));
});

/** 숨긴 고급 칸이 다른 처리 방식 화면에 있을 때의 알림 — '고급 설정 보기'를 켜도 그 칸은 보이지 않으므로 그 화면으로 가는 길(대화 모델 탭 맨 위
 *  카드의 버튼 — 고르기만 하면 폼만 바뀐다)과, 고친 뒤 돌아오는 길(돌아오지 않고 [설정 적용]을 누르면 처리 방식까지 바꾸게 된다)을 말한다.
 *  두 버튼은 알림이 뜰 때 이 탭 맨 위에 함께 보인다(대괄호). 한 줄에 '—'는 하나 — 돌아오는 길은 새 문장이다(7단계 최종 검토).
 *  view는 그 칸이 있는 화면("api" | "local" — llm.js validateConfig). */
function otherViewNotice(plain, view) {
  return view === "api"
    ? t("설정을 적용하지 않았습니다 — '{0}' 칸은 외부 서비스 화면에 있습니다. 이 탭 맨 위에서 [외부 서비스 (API)]를 누르고 '고급 설정 보기'를 켜면 보입니다. 고친 뒤에는 [이 컴퓨터 (그래픽카드)]로 돌아오세요", plain)
    : t("설정을 적용하지 않았습니다 — '{0}' 칸은 이 컴퓨터 화면에 있습니다. 이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르고 '고급 설정 보기'를 켜면 보입니다. 고친 뒤에는 [외부 서비스 (API)]로 돌아오세요", plain);
}

/** 문제의 칸이 '고급 설정 보기'가 꺼져 숨은 고급 칸(levels.js advanced)이면 숨긴 값 알림과 같은 쉬운 이름(hidden_values.js NOTICE_NAMES — 번역됨),
 *  아니면 "" — 그 칸의 이름표('컨텍스트' 등)는 고급 화면용 기술 용어라 기본 화면 알림·창에 쓰지 않는다. */
function hiddenFieldName(p) {
  if (view.isAdvanced() || !p || !p.key || !p.input || levelOf(p.key) !== "advanced") return "";
  const name = hiddenValues.NOTICE_NAMES[p.key];
  return name ? t(name) : "";
}

/** 숨은 고급 칸이 [설정 적용]을 막았을 때의 창 — 무엇이 막았는지(쉬운 이름)와 무엇이 맞지 않는지(reason — 칸의 사유, 범위 밖이면 넣을 수 있는
 *  범위 — num_field.js problemOf), '고급 설정 보기'를 켜면 바로 저장되고 언제든 끌 수 있다는 것. 하는 일은 켜고 그 칸으로 가기(폼은 그대로 —
 *  고친 뒤 [설정 적용]을 다시 누른다). */
function hiddenFieldDialog(name, reason) {
  return {
    title: t("'고급 설정 보기'를 켜고 그 칸으로 갈까요?"),
    items: [reason ? t("숨겨 둔 칸 '{0}'의 값이 맞지 않아 설정을 적용하지 않았습니다 — {1}.", name, reason)
      : t("숨겨 둔 칸 '{0}'의 값이 맞지 않아 설정을 적용하지 않았습니다.", name),
            t("'고급 설정 보기'는 누르는 즉시 저장되고, 사이드바 맨 아래에서 언제든 다시 끌 수 있습니다.")],
    confirm: t("켜고 그 칸으로 가기"),
  };
}

// [설정 적용](스펙 2026-10-13 control-panel-ui §5-2) — 바뀐 것이 없거나 저장·다시 시작하는 동안은 누를 수 없다(aria-disabled — 그 누름은
// 무시한다). 처리 방식(대화 모델 탭 맨 위 카드)이 바뀌었으면 바뀌는 결과를 창으로 먼저 알린다(modeDialog — 다시 시작 여부도 그 창이 말한다).
// 아니면 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻는다(보고서 F17 — W2까지는 실행 중이면 무조건 물었다). 관리 전용 값만 바뀐 것
// 같으면 묻지 않고 저장하되 서버가 재시작을 멋대로 하지 않게 하고(askBeforeRestart), 필요하다는 답이 오면 그때 묻는다.
document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying || overall === "restarting" || !dirty.isDirty()) return;
  if (await blockedByInvalidFields()) return;     // 창보다 먼저 — 막힐 저장을 두고 묻지 않는다(숨은 고급 칸이면 그 칸으로 갈지 묻는다)
  const mode = formProviderMode();
  const restart = restartLikely();
  if (mode !== savedMode) {
    const wasRunning = running;
    if (!(await confirmDialog(modeDialog(mode)))) return;
    // 창이 열린 동안 서버가 켜지거나 꺼졌으면 창이 말한 것(다시 시작하는지)과 달라진다 — 다시 시작 중이거나 저장이 시작됐어도 그만둔다
    if (applying || overall === "restarting" || running !== wasRunning) {
      report(t("묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요"), "log-warning");
      return;
    }
  } else if (running && restart) {
    if (!(await confirmDialog(restartDialog()))) return;
    // 창이 열린 동안 다시 시작이 시작됐으면(다른 창·자동 시작) 그 틈에 저장하지 않는다 — [설정 적용]도 그동안 누를 수 없다
    if (applying || overall === "restarting") {
      report(t("묻는 사이 서버가 다시 시작하기 시작해 저장하지 않았습니다 — 끝난 뒤 [설정 적용]을 다시 누르세요"), "log-warning");
      return;
    }
  }
  applying = true;
  updateApplyButton();
  try {
    await applyConfig({ askBeforeRestart: running && !restart });
  } finally {
    applying = false;
    updateApplyButton();   // 재시작이 걸렸다면 곧 status(restarting)가 와서 다시 바쁨이 된다
  }
});

// 변경 취소(보고서 U18) — 확인 뒤 페이지를 새로 읽어 저장된 설정으로 폼을 되돌린다. 보던 탭으로 돌아온다.
document.getElementById("revert-btn").addEventListener("click", async () => {
  if (applying) return;
  if (!(await confirmDialog(revertDialog()))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 저장은 창이 막고(바탕이 inert), 새로 읽어 저장된 설정을 다시 불러오는 것은 그사이 무엇이 와도 맞다
  reloadPage({ tab: activeTab(), notice: t("적용하지 않은 변경을 버리고 저장된 설정을 다시 불러왔습니다") });
});

/** [변경 취소] 창 — 버리는 것(적용하지 않은 설정 변경 — 새로 읽기라 저장하지 않은 입력이 있으면 그것도, 이름까지), 되돌릴 수 없다는 것. */
function revertDialog() {
  return {
    title: t("적용하지 않은 변경을 버릴까요?"),
    items: [t("[설정 적용]을 누르지 않은 설정 변경을 모두 버리고 마지막으로 저장된 설정을 다시 불러옵니다."),
            inputLossLine(),
            t("버린 변경은 되돌릴 수 없습니다.")],
    confirm: t("변경 버리기"),
    danger: true,
  };
}

// 미적용 변경이나 저장하지 않은 입력(js/unsaved.js — 계획 7)이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기는 이 경고 대신
// openmascotai.py의 closing 확인이 맡는다(reportDirty로 알린 값을 읽는다).
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty() && !unsaved.any()) return;
  e.preventDefault();
  e.returnValue = "";
});

// 언어 토글(스펙 2026-09-15 ui-i18n §5-5) — 저장 후 새로고침. 새로고침은 미적용 폼 변경·저장하지 않은 입력을 버리므로 있으면 먼저 묻는다.
// 새로 읽은 뒤에도 보던 탭으로 돌아온다(reload.js).
document.getElementById("lang-btn").addEventListener("click", async () => {
  if (applying) return;        // 설정 적용(PUT /api/config) 중에 새로고침하면 저장 결과 처리가 끊긴다
  const next = language() === "en" ? "ko" : "en";
  if (dirty.isDirty() || unsaved.any()) {
    if (!(await confirmDialog(languageDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 저장은 창이 막고, 언어를 바꿔 새로 읽는 것은 그사이 무엇이 와도 맞다
  }
  if (langFromQuery(location.search)) {
    // 주소창 ?lang= 지정 창(검사·촬영용) — 저장하지 않고 주소창 지정만 바꿔 새로 읽는다(저장하지 않는 점은 view.js의 ?view= 지정 창과 같다)
    const url = new URL(location.href);
    url.searchParams.set("lang", next);
    history.replaceState(null, "", url);
  } else {
    try {
      await api.put("/api/ui-language", { language: next });
    } catch (err) {
      // 사이드바 알림은 할 일까지 쉬운 한 줄, 원문은 서버 기록 줄 끝에만 — 페이지는 그대로(새로 읽지 않는다)
      report(t("언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요"), "log-error", tErr(err));
      return;
    }
  }
  // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다). 새로 읽은 뒤 포커스는 이 버튼으로(focusAfterReload)
  reloadPage({ tab: activeTab(), focus: "lang-btn" });
});

/** 언어 전환 창(적용하지 않은 변경이나 저장하지 않은 입력이 있을 때만) — 새로 읽기라 사라지는 것(있는 것만 — 입력은 이름까지)과 남기는 길. */
function languageDialog() {
  return {
    title: t("언어를 바꿀까요?"),
    items: [t("언어를 바꾸면 페이지를 새로 읽습니다."),
            dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요."),
            inputLossLine()],
    confirm: t("언어 바꾸기"),
    danger: true,
  };
}

// ── 프로그램 종료 (보고서 U2) ─────────────────────────────────────────────────
/** download_progress 페이로드(또는 /api/state.downloads 한 항목)로 진행 중인 다운로드 집합을 갱신한다. */
function trackDownload(p) {
  if (!p || !p.key) return;
  if (p.running) runningDownloads.add(p.key);
  else runningDownloads.delete(p.key);
}

// 받는 중 목록을 다시 맞추는 장치 — 다운로드 탭(tabs/library.js refreshState)과 같은 두 가드: 늦게 온 옛 응답은 버리고(resyncSeq), 요청을 보낸 뒤
// 진행 메시지를 받은 키는 그 메시지가 더 새것이라 응답으로 덮지 않는다(downloadSeen ≤ since인 키만)
const downloadSeen = new Map();   // 키 → 그 키의 마지막 download_progress를 받았을 때의 progressSeq
let progressSeq = 0;              // 지금까지 받은 download_progress 수
let resyncSeq = 0;                // /api/state 다시 읽기 순번
let socketOpened = false;         // ws가 한 번이라도 열렸는가 — 첫 연결과 재연결을 가른다

on("download_progress", (p) => {
  if (!p || !p.key) return;
  downloadSeen.set(p.key, ++progressSeq);
  trackDownload(p);
});
// 합친 모델 만들기(ws lora_merge의 running)·컨셉 만들기(ws concept_gen의 단계 — done·error면 끝)가 도는 중인가 — 종료 확인 사유(점검 S-14)
let mergeRunning = false;
let conceptRunning = false;
on("lora_merge", (p) => { mergeRunning = Boolean(p && p.running); });
on("concept_gen", (p) => { conceptRunning = Boolean(p && p.stage && p.stage !== "done" && p.stage !== "error"); });

/** 받는 중인 다운로드 목록을 /api/state로 다시 맞춘다 — 끊긴 동안 끝나거나 시작된 받기를 놓치면 [프로그램 종료] 창이 없는 다운로드를 말하거나
 *  진행 중인 것을 빠뜨렸다(관리 패널 5b 최종 검토). 늦게 온 옛 응답은 버리고, 요청 뒤 진행 메시지를 받은 키는 그대로 둔다. 읽지 못하면 지난 목록을
 *  둔다(다음 진행 메시지가 다시 맞춘다). */
async function resyncDownloads() {
  const seq = ++resyncSeq;
  const since = progressSeq;
  let state;
  try {
    state = await api.get("/api/state");
  } catch (_) {
    return;
  }
  if (seq !== resyncSeq || !state) return;
  const rows = state.downloads && typeof state.downloads === "object" ? state.downloads : {};
  for (const key of new Set([...runningDownloads, ...Object.keys(rows)])) {
    if ((downloadSeen.get(key) || 0) > since) continue;     // 요청 뒤 진행 메시지를 받았다 — 그쪽이 더 새것
    if (rows[key] && rows[key].running) runningDownloads.add(key);
    else runningDownloads.delete(key);                     // 응답에 없거나 받는 중이 아니다
  }
}

/** ws가 열렸다(처음·다시 붙을 때 — ws.js "open"). 목록은 부팅 때 읽은 /api/state로 채워 두었으므로(boot) 첫 연결은 그 사이 받는 중이던 것이
 *  있을 때만 다시 맞춘다(끝났다는 메시지를 그 틈에 놓쳤을 수 있다 — 시작은 진행 메시지가 곧 알린다), 다시 붙을 때는 늘(다운로드 탭 onSocketOpen과
 *  같은 규칙 — 8단계 검토: 예전에는 열릴 때마다 읽어 부팅 직후에도 /api/state를 한 번 더 읽었다). */
function onSocketOpen() {
  const first = !socketOpened;
  socketOpened = true;
  if (first && !runningDownloads.size) return;
  resyncDownloads();
}
on("open", onSocketOpen);

/** 서버가 실행·기동·재시작 중인가 — 오류로 멈춘 서버는 종료해도 끊길 것이 없다. */
function serverActive() {
  return running || (overall !== "stopped" && overall !== "오류 발생"); // loc-ignore — 서버 상태값 비교
}

/**
 * [프로그램 종료] 창이 말할 것 — 서버가 켜져 있음·다운로드 진행 중·미적용 변경·저장하지 않은 입력(이름까지 — 계획 7). 없으면 [](묻지 않고
 * 종료). 네이티브 창 X 확인
 * (openmascotai.py CLOSE_TEXTS)과 같은 문장이다(그쪽은 줄 앞에 "· " — 여기는 창의 본문 목록). 종료로 끊긴 다운로드는 받던 .part를 남겨
 * 다음에 이어받는다(downloads.cancel_all, 보고서 D17) — 사용자 [취소]만 조각을 지운다.
 */
function exitReasons() {
  const lines = [];
  if (serverActive()) lines.push(t("서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다."));
  if (runningDownloads.size) lines.push(t("다운로드가 진행 중입니다 — 여기서 멈추지만 받던 조각은 남아, 다음에 다시 받을 때 이어받습니다."));
  // 합친 모델 만들기·컨셉 만들기는 종료하면 그 자리에서 버려진다 — 함께 묻는다(점검 2026-11-17 S-14, 네이티브 창 X의 merge·concept 줄과 같은 문장)
  if (mergeRunning) lines.push(t("합친 모델을 만드는 중입니다 — 종료하면 여기서 멈추고, 다음에 처음부터 다시 만들어야 합니다."));
  if (conceptRunning) lines.push(t("컨셉을 만드는 중입니다 — 종료하면 만들던 컨셉이 사라집니다."));
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다."));
  const inputs = unsaved.names();
  if (inputs) lines.push(t("저장하지 않은 입력이 있습니다 — 종료하면 사라집니다."), t("저장하지 않은 것: {0}", inputs));
  return lines;
}

/** [프로그램 종료] 창 — 종료하면 멈추거나 사라지는 것(exitReasons). 적용하지 않은 설정 변경이나 저장하지 않은 입력(계획 7)이 사라질 때만 빨강
 *  (첫 포커스는 [취소] — 버리는 일이 든 창, [지금 업데이트] 창과 같은 규칙 — 6단계 최종 검토, 사용자 대신 정한 결정). 서버·다운로드만 멈추는
 *  종료는 파랑이다(받던 조각은 남아 이어받고, 서버는 다음에 다시 켠다). */
function exitDialog() {
  return { title: t("프로그램을 종료할까요?"), items: exitReasons(), confirm: t("종료"), danger: dirty.isDirty() || unsaved.any() };
}

document.getElementById("exit-btn").addEventListener("click", async () => {
  if (exitReasons().length) {   // 묻기는 미적용 판정을 끄기(release)보다 먼저 — 취소하면 미적용 표시가 그대로 남는다
    if (!(await confirmDialog(exitDialog()))) return;
    // 창이 열린 동안 바뀌어도 그대로 종료한다 — 종료를 골랐고, 그사이 시작된 다운로드도 받던 조각이 남아 다음에 이어받는다
  }
  dirty.release();             // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다 — 관리 서버에 알린 값도 지운다(reportDirty)
  unsaved.release();           // 저장하지 않은 입력도 — 경고를 끄고 관리 서버에 알린 값도 지운다(reportDirty)
  try { await api.post("/api/shutdown"); } catch (_) {}
  document.body.innerHTML = `<p style='margin:2rem'>${t("종료되었습니다. 이 창은 닫아도 됩니다.")}</p>`;
  window.close();   // pywebview에서는 무시될 수 있음 — watch_shutdown이 창을 닫는다
});

// ── 부팅 실패·연결 끊김 표시 (보고서 U16) ─────────────────────────────────────
/** 관리 서버 연결 끊김 배너를 보이거나 숨긴다(index.html #conn-banner). */
function setConnBanner(show) {
  const el = document.getElementById("conn-banner");
  if (el) el.hidden = !show;
}
on("disconnect", () => setConnBanner(true));

/** 실패 카드 한 장 — 제목·사유·'▸ 자세히'(빈 틀 — 원문 줄은 카드를 붙인 뒤 prependFailure가 채운다, 비면 숨는다)·[다시 시도](페이지 새로
 *  읽기 — retryLoad). 문구는 이미 번역된 값으로 받는다(textContent로만 넣는다 — '▸ 자세히' 틀은 고정 문구뿐인 details.js moreHtml). */
function failureCard(id, title, reason) {
  const card = document.createElement("div");
  card.id = id;
  card.className = "card boot-error";
  const h = document.createElement("h3");
  h.textContent = title;
  const p = document.createElement("p");
  p.className = "muted";
  p.textContent = reason;
  card.append(h, p);
  card.insertAdjacentHTML("beforeend", moreHtml(`${id}-more`));
  const retry = document.createElement("button");
  retry.className = "accent";
  retry.textContent = t("다시 시도");
  retry.addEventListener("click", retryLoad);
  card.append(retry);
  return card;
}

/** 실패 카드를 구역 맨 위에 넣고 '▸ 자세히'를 채운다(카드가 문서에 붙은 뒤 — fillMore는 id로 찾는다). */
function prependFailure(section, card, tech) {
  section.prepend(card);
  fillMore(`${card.id}-more`, tech);
}

/**
 * 실패 카드의 [다시 시도] — 페이지를 새로 읽어 다시 불러온다(보던 탭으로 돌아온다 — reloadPage). 탭 하나만 실패해 나머지 탭을 쓰던 중이면
 * 적용하지 않은 설정 변경·저장하지 않은 입력이 있을 수 있다 — 있으면 사라지는 것을 창으로 먼저 묻는다(새로 읽는 다른 창과 같은 줄 — reload.js
 * reloadLossLines, 7단계 최종 검토: 예전에는 묻지 않고 location.reload()로 새로 읽어 브라우저 경고만 떴다). [설정 적용]이 저장하는 동안에는
 * 새로 읽지 않고 한 줄로 알린다(저장 결과 처리가 끊긴다 — 언어 전환과 같은 까닭).
 */
async function retryLoad() {
  if (applying) {
    report(t("설정을 저장하는 중입니다 — 저장이 끝난 뒤 [다시 시도]를 누르세요"), "log-warning");
    return;
  }
  if (dirty.isDirty() || unsaved.any()) {
    if (!(await confirmDialog(retryDialog()))) return;
    // 창이 열린 동안 [설정 적용]은 시작되지 않는다(바탕 inert) — 그사이 끝난 [저장]은 사라질 것을 줄일 뿐이고, 새로 읽기는 무엇이 와도 맞다
  }
  reloadPage({ tab: activeTab() });
}

/** 실패 카드 [다시 시도]의 창(적용하지 않은 설정 변경이나 저장하지 않은 입력이 있을 때만) — 새로 읽으면 사라지는 것(있는 것만 — 입력은 이름과
 *  남기는 길까지, reloadLossLines)과 되돌릴 수 없다는 것. 버리는 일이 든 창이라 빨강(첫 포커스는 [취소]). */
function retryDialog() {
  return {
    title: t("페이지를 새로 읽을까요?"),
    items: [t("불러오지 못한 탭은 페이지를 새로 읽어야 다시 불러올 수 있습니다."), ...reloadLossLines(),
            t("사라진 것은 되돌릴 수 없습니다.")],
    confirm: t("새로 읽기"),
    danger: true,
  };
}

/** 사이드바 탭 버튼의 표시 이름(번역된 글자) — 없으면 탭 키 그대로. */
function tabLabel(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  return btn ? btn.textContent.trim() : name;
}

/**
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 홈 맨 위에 쉬운 사유 한 줄과 [다시 시도]를 보이고 원문은 '▸ 자세히'에 둔다.
 * 관리 패널에 닿지도 못했으면(err.network) 사유는 api.js의 공용 문장("관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요")
 * 하나뿐이다 — 예전에는 그 아래에 다른 할 일("관리 패널 창(openmascotai.py)이 켜져 있는지 …")과 '관리 서버'를 덧붙여 두 안내가 엇갈렸다
 * (관리 패널 5d 최종 검토). 서버가 사유를 주면 그 글, 사유 없는 응답(tErr의 쉬운 한 줄)·화면 쪽 오류(부팅 코드의 예외)는 다시 시도하라는 글.
 * '▸ 자세히'는 원문(서버 tech — 번역 틀이 있으면 옮긴다)과 요청 줄("GET /api/state → 500")이나 화면 쪽 예외 글 — 요청 줄에 붙는 서버 사유
 * 괄호는 뺀다(사유 줄과 같은 말이고, 영어 화면에서도 한국어 원문 그대로 나왔다 — 8단계 검토). 닿지 못했으면(err.network) 요청 줄 대신 브라우저 원문(tech)만.
 */
function showBootFailure(err) {
  if (document.getElementById("boot-error")) return;
  showTab("monitoring");
  const section = document.getElementById("tab-monitoring");
  if (!section) return;
  const fromServer = Boolean(err && (err.network || err.detail || Array.isArray(err.detailI18n)));
  const reason = fromServer ? tErr(err)
    : t("관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요");
  const tech = err ? [tMsg({ tech: err.tech || "", tech_i18n: err.techI18n }, "tech"), !err.network && requestLine(err)] : [];
  prependFailure(section, failureCard("boot-error", t("관리 패널을 불러오지 못했습니다"), reason), tech.filter(Boolean).map(String));
}

/** 오류의 요청 줄 — api.js가 만든 메시지("GET /api/state → 500 (서버 사유)")에서 서버 사유 괄호를 뗀 것, 화면 쪽 예외면 그 메시지(없으면 글로
 *  바꾼 오류). 사유는 번역된 한 줄이 따로 말하므로 '▸ 자세히'에 원문 한국어로 겹쳐 두지 않는다. */
function requestLine(err) {
  const message = String((err && err.message) || (err ? err : ""));
  return err && err.detail && message.endsWith(` (${err.detail})`) ? message.slice(0, -(err.detail.length + 3)) : message;
}

/** 탭 하나(또는 한 탭을 나눠 그리는 모듈의 한 부분 — PART_NAMES)의 초기화 실패 — 그 자리에만 쉬운 사유와 [다시 시도]를 보이고 나머지는 계속
 *  쓴다(그 모듈은 저장에서 빠진다). 원문(예외 글)은 '▸ 자세히'. 다른 탭 안 자기 자리(#<이름>-root — 목소리 탭의 ttsfilter-root·asr-root)가
 *  있으면 거기에, 없으면 탭 구역 맨 위에. */
function showTabFailure(name, err) {
  const section = document.getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`);
  if (!section) return;
  const part = PART_NAMES[name] ? t(PART_NAMES[name]) : "";
  const tech = [(err && err.message) || String(err)];
  prependFailure(section, failureCard(`tab-error-${name}`,
                                      part ? t("이 탭의 {0} 부분을 불러오지 못했습니다", part) : t("이 탭을 불러오지 못했습니다"),
                                      part ? t("{0} 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요", part)
                                        : t("이 탭의 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요")), tech);
}

/** 새로 읽은 뒤의 첫 포커스 — 넘겨받은 자리(id — 누른 버튼·그 일의 카드 제목, reload.js reloadPage의 focus)가 보이면 그리로, 아니면 지금 탭
 *  버튼으로. 새로 읽은 페이지는 포커스가 body에서 시작해 키보드 사용자가 맨 위부터 다시 탭해야 했다(관리 패널 5d 최종 검토). 포커스를 받지 않는
 *  요소(카드 제목)에는 tabindex="-1"을 단다. 데이터 탭 결과(sqlLine을 넘긴 새로 읽기)는 이 뒤에 tabs/sql.js가 그 카드 제목으로 옮긴다. */
function focusAfterReload(id) {
  const el = id ? document.getElementById(id) : null;
  if (el && el.getClientRects().length) {
    if (!el.matches("button, a[href], input, select, textarea, [tabindex]")) el.setAttribute("tabindex", "-1");
    el.focus();
    if (document.activeElement === el) return;
  }
  const btn = document.querySelector(".nav-btn.active");
  if (btn) btn.focus();
}

/**
 * 부팅 순서 — i18n 표 → 사이드바 문맥 번역 → 설명서 링크 → 탭 목록 크기 지켜보기 → '고급 설정 보기'(view.load) → /api/state·/api/config → 탭 init/applyConfig →
 * 상태 스냅샷 → dirty 기준선(전체·탭별) → VRAM 추정용 수집 함수 주입 → 새로 읽기 전 탭 복귀 → WS 연결. WS는 맨 끝에 열어
 * 첫 status 프레임이 탭 핸들러가 다 등록된 뒤 오게 한다. 상태·설정을 못 읽으면 실패 카드로 끝나고, 탭 하나의 init 예외는
 * 그 탭에만 카드를 띄운다.
 */
async function boot() {
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  localizeSidebar();           // 사이드바 '다운로드'·묶음 '대화'는 문맥 번역(정적 HTML 번역에는 문맥이 없다)
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
  keepActiveTabInView();       // 알림·설명서 링크·배너로 탭 목록 크기가 바뀌어도 지금 탭 버튼이 목록 안에 보이게
  await view.load();           // '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) — 저장값(또는 주소창 ?view=)으로 <body>.show-advanced를 맞춘다 — 탭을 그리기 전에
  view.install({ report });    // 스위치 배선 — 읽은 뒤에 받는다(읽는 중 누른 것이 덮이지 않게). 누르면 바로 저장
  let state;
  let config;
  try {
    state = await api.get("/api/state");
    const cfg = await api.get("/api/config");
    config = cfg.config;
    // 재시작이 필요 없는 설정 키(보고서 F17) — 없으면(옛 서버) 빈 집합: 예전처럼 실행 중이면 늘 재시작을 묻는다
    panelOnlyKeys = new Set(Array.isArray(cfg.panel_only_keys) ? cfg.panel_only_keys : []);
    hiddenValues.remember(cfg);  // 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7) — 저장값·서버 기본값·비교에서 뺄 키
  } catch (err) {
    showBootFailure(err);
    return;
  }
  setLoraItems(state.lora_items);   // 받은 캐릭터 말투(LoRA)의 캐릭터 이름(다운로드 등록부) — 탭이 그리기 전에(대화 모델 탭·홈 정보 줄)
  for (const [name, mod] of Object.entries(tabs)) {
    try {
      mod.init(state);                       // 탭 DOM 렌더 + WS 핸들러 등록
      if (mod.applyConfig) mod.applyConfig(config);
    } catch (err) {
      console.error(`탭 '${name}' 초기화 실패`, err);
      failedTabs.add(name);                  // 폼이 기본값으로 반쯤 남았을 수 있다 — 저장·판정에서 뺀다(liveTabs)
      showTabFailure(name, err);
    }
  }
  // 알림도 다음 할 일까지 — 그 탭의 실패 카드에 [다시 시도]가 있다(8단계 검토 — 예전에는 무엇이 빠졌는지만 말했다)
  for (const name of failedTabs) {
    report(PART_NAMES[name]
      ? t("{0} 탭의 {1} 부분을 불러오지 못해 그 설정은 저장에서 뺍니다(저장된 값은 그대로입니다) — 그 탭에서 [다시 시도]를 눌러 보세요",
          tabLabel(navOf(name)), t(PART_NAMES[name]))
      : t("{0} 탭을 불러오지 못해 그 탭의 설정은 저장에서 뺍니다(저장된 값은 그대로입니다) — 그 탭에서 [다시 시도]를 눌러 보세요",
          tabLabel(navOf(name))), "log-error");
  }
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 '재시작 없음' 표시
  hiddenValues.labelPlainNames();   // 탭 DOM이 그려진 뒤 — 고급 칸 이름표에 숨긴 값 알림의 쉬운 이름(괄호, 둘이 다를 때만)
  hiddenValues.install();      // 탭 DOM이 그려진 뒤 — 고급 칸에 기본값과 다른 값이 숨어 있으면 그 탭 맨 아래에 한 줄
  // about 탭은 정적 — index에서 직접 렌더
  // WS 첫 status 프레임 전에도 확인창 판단·[설정 적용] 풍선이 맞도록 /api/state의 스냅샷으로 먼저 채운다
  lastStatus = state.status || {};
  running = !!(state.status && state.status.running);
  overall = (state.status && state.status.overall) || "stopped";
  savedMode = (state.status && state.status.provider_mode) === "api" ? "api" : "local";
  for (const p of Object.values(state.downloads || {})) trackDownload(p);
  // 폼 복원이 끝난 지금이 기준선. LLM 모델 목록은 비동기라 목록이 오면 collect() 값의 표기가
  // 바뀐다 — model_select가 보류 적용 뒤(사용자가 아직 안 건드렸으면) 다시 잡는다. API 키 칸(API_KEY — 대화 모델 탭 외부 서비스 화면)은
  // 저장된 상태에 없는 키다 — 칸에 글이 있을 때만 생기고 저장되면 칸이 비므로 기준선에 넣지 않는다(칸에 글이 있으면 늘 미적용)
  dirty.install(collectAll, ["API_KEY"]);
  dirty.trackTabs(collectByTab);
  unsaved.install();           // 저장하지 않은 입력(탭이 init에서 등록했다) — 탭 점·떠날 때 묻기
  // 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 다른 탭(목소리·듣기)의 값도 계산에 들어가므로 전체 폼 수집 함수를
  // 대화 모델 탭에 주입한다(탭 모듈은 main.js를 import하지 않는다). 주입 즉시 첫 조회가 잡힌다. 대화 모델 탭이 실패했으면 넣지 않는다.
  if (!failedTabs.has("llm")) llm.setConfigCollector(collectAll);
  dirty.rebase();
  updateApplyButton();
  reportDirty();               // 새 페이지 — 이전 페이지가 남긴 "미적용 있음"·"저장하지 않은 입력 있음"을 지금 값으로 덮는다(직전 보고가 끊겼을 수 있다)
  // 새로 읽기(초기화·복원·변경 취소·언어 전환) 뒤 — 보던 탭으로 돌아가고 안내 한 줄은 사이드바 결과 알림으로 보인다.
  // System 로그에 넣으면 WS 연결 뒤 서버 재생분보다 앞(맨 위)에 붙어 묻혔다(W1 후속). 데이터 탭 결과(sqlLine을 넘긴 새로 읽기)는
  // tabs/sql.js가 같은 글을 그 카드의 결과 줄에 로그 없이 다시 두고 그 카드 제목으로 포커스를 옮긴다.
  const back = reloadState();
  if (back && back.tab) showTab(back.tab);
  if (back && back.notice) notify(String(back.notice), back.noticeCss || "log-success");
  if (back) focusAfterReload(back.focus);
  connect();
}
boot().catch((err) => showBootFailure(err));
