// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/main.js
// 관리 패널 웹 UI의 진입 모듈(index.html이 type="module"로 로드) — 탭 모듈 부팅, 사이드바 탭 전환,
// 설정 적용 버튼(숫자 칸 검사 → PUT /api/config + 미적용 강조 + 재시작 확인창), 미적용 탭 점·변경 취소, 로컬↔API 모드 전환 요청,
// 언어 토글, 프로그램 종료(확인창), 부팅 실패 카드·관리 서버 연결 끊김 배너. 설정 적용 결과와 새로 읽은 뒤의 안내는
// 사이드바 결과 알림(notice.js, 보고서 U1)으로도 보인다. 탭 모듈은 main.js를 import하지 않는다(의존은 한 방향).
// EN: Entry module of the web admin panel — boots every tab module (init/applyConfig), wires the
//     sidebar tab switch, the Apply button (number-field check, then PUT /api/config with dirty highlight and
//     restart confirm), per-tab dirty dots and "discard changes", the local↔API provider-mode request from the
//     monitoring tab, the language toggle, Exit (with a confirm when something would be lost), the boot-failure card
//     and the connection-lost banner. Apply results and post-reload notices also go to the sidebar notice.
//     Tabs never import main.js; shared collectors are injected downward (dirty.install/trackTabs, llm.setConfigCollector).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { connect, on } from "./ws.js";
import * as dirty from "./dirty.js";
import * as docs from "./docs.js";
import { notify } from "./notice.js";
import { reloadPage, reloadState } from "./reload.js";
import * as monitoring from "./tabs/monitoring.js";
import * as llm from "./tabs/llm.js";
import * as ttsfilter from "./tabs/ttsfilter.js";
import * as asr from "./tabs/asr.js";
import * as library from "./tabs/library.js";
import * as character from "./tabs/character.js";
import * as memory from "./tabs/memory.js";
import * as sql from "./tabs/sql.js";
import * as update from "./tabs/update.js";
import { language, loadI18n, t, tErr, tMeta } from "./i18n.js";

// 탭 모듈 등록부 — 각 모듈은 init(state) 필수, collectConfig()/applyConfig(config)/onSaved(result)/validateConfig()는 선택.
// 순서가 곧 부팅 순서. about 탭은 정적 HTML이라 여기 없다.
const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 탭의 log() 래퍼와 같은 규칙). */
function report(message, css = "log-info") {
  monitoring.appendLog({ channel: "system", css, message });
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
/** 사이드바 탭 name을 보이고 oma:tab-shown을 쏜다 — 버튼 클릭·새로 읽은 뒤 복귀·첫 API 전환 안내가 부른다. */
function showTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  const section = document.getElementById(`tab-${name}`);
  if (!btn || !section) return;
  document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
  document.querySelectorAll(".tab").forEach((el) => el.classList.remove("active"));
  btn.classList.add("active");
  section.classList.add("active");
  // 탭이 보이게 됐다 — 주기 조회를 하는 탭(모니터링 API 사용량 카드)이 타이머를 기다리지 않고 바로 새로고침한다
  window.dispatchEvent(new CustomEvent("oma:tab-shown", { detail: { tab: name } }));
}

/** 지금 보이는 사이드바 탭 이름(없으면 "monitoring"). */
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
  return btn ? btn.dataset.tab : "monitoring";
}

document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => showTab(btn.dataset.tab));
});

// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고,
// 실행 중 적용(= 전 프로세스 재시작)은 확인창을 거친다. clean이어도 버튼은 눌린다 —
// 판정에 구멍이 있어도 적용 자체가 막히면 안 된다.
let running = false;        // WS status.running — 메인 프로세스 생존
let overall = "stopped";    // WS status.overall
let applying = false;       // PUT 진행 중
let savedMode = "local";    // WS status.provider_mode — 저장된 LLM 프로바이더 모드(토글 판정의 기준)
let changedTabLabels = [];  // 미적용 변경이 있는 탭의 버튼 이름(표시 언어) — 설정 적용 버튼 툴팁
const runningDownloads = new Set();   // 진행 중인 다운로드 키(download_progress·/api/state.downloads) — 종료 확인 사유

/** 폼(LLM 탭 화면)이 고른 프로바이더 모드 — LLM 탭이 부팅에 실패했으면 그 폼을 읽지 않고 저장된 모드로 대신한다. */
function formProviderMode() {
  return failedTabs.has("llm") ? savedMode : llm.providerMode();
}

// 실행 중 적용 확인창 — API 모드는 llama-server를 띄우지 않아 재시작이 수 초면 끝난다(스펙 2026-09-10 §7-1)
/** 메인 서버가 실행 중일 때 설정 적용 버튼이 띄우는 confirm 문구. 현재 폼의 프로바이더 모드에 따라 소요 시간 안내가 다르다. */
function restartConfirmText() {
  // 문장마다 t()를 따로 부르고 줄바꿈은 번역 밖에서 잇는다(키가 문장 단위로 남게)
  const slow = formProviderMode() === "api"
    ? t("진행 중인 대화·음성은 끊깁니다. API 모드는 모델 로딩이 없어 수 초면 끝납니다.")
    : t("진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.");
  return t("설정을 저장하고 메인 서버를 재시작합니다.") + "\n" + slow + "\n" + t("계속할까요?");
}

// 로컬↔API 전환 확인창(모니터링 토글) — 무엇이 바뀌고 무엇이 그대로인지·비용·재시작 여부를 한 번에.
// API로 가는 확인창은 모델 ID가 이미 정해져 있을 때만 뜬다(비어 있으면 아래 첫 전환 경로가 LLM 탭으로 안내한다).
/** mode("api" | "local")로 전환할 때의 confirm 문구 — 모드 설명 + (API면) 쓸 모델·비용 경고 + 미적용 변경 동반 저장 안내 + 재시작 여부. */
function modeConfirmText(mode) {
  const base = mode === "api"
    ? t("API 모드는 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)를 쓰는 모드입니다.") + "\n"
      + t("TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다.") + "\n"
      + t("LLM 탭에 정해 둔 모델 {0}(으)로 전환합니다.", llm.apiModelId()) + "\n"
    : t("로컬 모드로 돌아갑니다. 이전에 저장한 모델·GPU·LoRA 설정이 그대로 쓰입니다.") + "\n";
  // 관찰 발화 상한(observe_speak_max_per_hour)은 웹 UI에 노출되지 않아 여기서 켜짐 여부를 알 수 없다 —
  // API 전환 시에는 비용 경고를 항상 넣는다(스펙 §7-1).
  const cost = mode === "api"
    ? t("리얼톡(화면 관찰)이 켜져 있으면 이미지 비용이 계속 발생합니다. 클라이언트의 리얼톡 설정을 확인하세요.") + "\n"
    : "";
  const dirtyNote = dirty.isDirty() ? t("미적용 변경이 함께 저장됩니다.") + "\n" : "";
  const restart = running ? t("전환하면 서버가 재시작됩니다.") : t("다음 서버 시작부터 적용됩니다.");
  return base + cost + dirtyNote + restart + "\n" + t("계속할까요?");
}

// 모니터링 탭 토글(tabs/monitoring.js)이 보내는 전환 요청 — 확인 → LLM 탭 화면 전환 → 평소의 적용 흐름
// (collectAll()에 새 모드가 실려 다른 탭의 미적용 변경과 함께 저장·재시작된다). 토글 강조는 저장이 끝나
// status.provider_mode가 바뀌면 모니터링 탭이 옮긴다.
//   · 폼(LLM 탭 화면)이 이미 그 모드면 할 일 없음.
//   · 저장된 모드로 되돌리는 요청은 화면만 되돌린다(확인·저장 없음) — 첫 API 전환에서 화면만 API로 바꾼 뒤
//     그만두는 길이기도 하다.
//   · 첫 API 전환(폼의 모델 ID가 빈 정상 경로, 보고서 U6) — 저장하면 서버가 400으로 거부해 빨간 "설정 저장 실패"만
//     남는다. 저장하지 않고 화면만 API로 바꾼 뒤 LLM 탭으로 옮겨 안내한다. 미적용 표시는 남고, 서비스·키·모델 ID를
//     고른 뒤 [설정 적용]이 평소대로 저장(실행 중이면 재시작 확인)한다.
//   · LLM 탭이 부팅에 실패했으면 모드를 바꿀 폼이 없다 — 안내만 남긴다(그 탭은 저장에서도 빠져 있다).
window.addEventListener("oma:set-provider-mode", async (e) => {
  if (applying || overall === "restarting") return;
  if (failedTabs.has("llm")) {
    report(t("LLM 탭을 불러오지 못해 로컬·API 모드를 바꿀 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-warning");
    return;
  }
  const mode = e.detail.mode;
  if (mode === llm.providerMode()) return;
  if (mode === savedMode) { llm.setProviderMode(mode); dirty.recheck(); return; }
  if (mode === "api" && !llm.apiModelId()) {
    llm.setProviderMode("api");
    llm.showApiSetupNote(true);
    dirty.recheck();
    showTab("llm");
    report(t("API 모드 준비 — LLM 탭에서 서비스·키·모델 ID를 고른 뒤 [설정 적용]을 누르세요"));
    return;
  }
  if (!window.confirm(modeConfirmText(mode))) return;
  llm.setProviderMode(mode);
  if (blockedByInvalidFields()) return;   // 전환은 다른 칸과 함께 저장된다 — 범위 밖 칸이 있으면 저장하지 않는다(U7)
  applying = true;
  updateApplyButton();
  try {
    await applyConfig();          // collectAll()에 새 모드가 실려 저장·재시작된다
  } finally {
    applying = false;
    updateApplyButton();
  }
});

/**
 * 설정 적용 버튼의 라벨·둘째 줄·disabled·dirty 강조·툴팁(바뀐 탭)과 변경 취소 버튼 표시를 현재 상태
 * (applying·overall·dirty·running)에서 다시 그린다. dirty 전환·탭 목록 변경·WS status·적용 전후에 부른다.
 * 우선순위: 저장 중 > 재시작 중 > 변경 있음.
 */
function updateApplyButton() {
  const btn = document.getElementById("apply-btn");
  if (!btn) return;            // 프로그램 종료로 body가 비워진 뒤 폴링·status가 와도 죽지 않게
  const isDirty = dirty.isDirty();
  let label = t("설정 적용");
  let sub = "";                // 둘째 줄(작게) — 사이드바 폭(180px)에 한 줄로는 안 들어간다
  let disabled = false;
  if (applying) { label = t("저장 중…"); disabled = true; }
  else if (overall === "restarting") { label = t("재시작 중…"); disabled = true; }
  else if (isDirty) sub = running ? t("변경 있음 (재시작)") : t("변경 있음");
  btn.textContent = label;
  if (sub) {
    const small = document.createElement("small");
    small.textContent = sub;
    btn.appendChild(small);
  }
  btn.disabled = disabled;
  btn.classList.toggle("dirty", isDirty && !disabled);
  btn.title = isDirty && changedTabLabels.length ? t("바뀐 탭: {0}", changedTabLabels.join(", ")) : "";
  const revert = document.getElementById("revert-btn");
  if (revert) revert.hidden = !isDirty || disabled;
}
dirty.onChange(updateApplyButton);

// 미적용 변경 여부를 관리 서버에 알려 둔다 — 파이썬은 폼을 모르므로 네이티브 창 X 확인(openmascotai.py)이 이 값을 읽는다
// (POST /api/ui/dirty, 보고서 U2). 알리기 실패는 무시한다(확인창이 덜 뜰 뿐 동작은 막지 않는다).
/** dirty 전환을 관리 서버에 보고한다(메모리 보관). */
function reportDirty(isDirty) {
  api.post("/api/ui/dirty", { dirty: Boolean(isDirty) }).catch(() => {});
}
dirty.onChange(reportDirty);

/** 바뀐 탭 버튼에 점(•)을 달고 설정 적용 버튼 툴팁에 쓸 탭 이름을 모은다(보고서 U18). names = dirty.onTabsChange 목록. */
function renderDirtyTabs(names) {
  const changed = new Set(names);
  const labels = [];
  document.querySelectorAll(".nav-btn").forEach((btn) => {
    const on = changed.has(btn.dataset.tab);
    btn.classList.toggle("dirty", on);
    if (on) {
      btn.title = t("적용하지 않은 변경이 있습니다");
      labels.push(btn.textContent.trim());
    } else {
      btn.removeAttribute("title");
    }
  });
  changedTabLabels = labels;
  updateApplyButton();
}
dirty.onTabsChange(renderDirtyTabs);

on("status", (s) => {
  running = !!s.running;
  overall = s.overall || "stopped";
  savedMode = s.provider_mode === "api" ? "api" : "local";
  setConnBanner(false);        // 접속하면 서버가 status 스냅샷부터 보낸다 — 연결이 살아 있다
  updateApplyButton();
});

// PUT /api/config — 저장 결과(warnings 등)는 onSaved를 가진 탭에 넘기고, 거부(400)·실패는
// System 로그에 남긴다. 성공하면 onSaved까지 끝난 뒤 기준선을 다시 잡아 강조를 끈다(onSaved가
// 폼을 고쳐도 기준선에 포함되게). 실패면 dirty 유지.
/**
 * 설정 저장 본체 — collectAll()을 PUT /api/config로 보내고 결과를 System 로그·각 탭 onSaved에 전한다.
 * 예외를 밖으로 내지 않는다(실패도 로그로 끝). applying 플래그는 호출자가 잡고 푼다.
 */
async function applyConfig() {
  let result;
  try {
    result = await api.put("/api/config", collectAll());
  } catch (err) {
    // 거부 사유(400 detail·detail_i18n)는 tErr로 번역 — 템플릿이 없으면 detail·message 원문
    report(t("설정 저장 실패: {0}", tErr(err)), "log-error");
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
    const line = t("설정 경고: {0}", txt);
    monitoring.appendLog({ channel: "system", css: "log-warning", message: line });
    return line;
  });
  const saved = (result && result.restarted)
    ? (formProviderMode() === "api"
        ? t("설정 저장됨 — 메인 서버를 재시작합니다 (API 모드는 모델 로딩이 없어 빠릅니다)")
        : t("설정 저장됨 — 메인 서버를 재시작합니다"))
    : t("설정 저장됨 — 다음 서버 시작 시 반영됩니다");
  monitoring.appendLog({ channel: "system", css: "log-success", message: saved });
  if (warned.length) notify(saved + " · " + warned[0], "log-warning");
  else notify(saved, "log-success");
  for (const [, mod] of liveTabs()) {     // 부팅 실패 탭은 저장에 끼지 않았으니 결과 훅도 부르지 않는다
    if (mod.onSaved) mod.onSaved(result);
  }
  dirty.rebase();
  // 주 프로세스가 내려가 있어도(재시작 없이 저장된 경우 포함) 서버 put_config가 status를 직접
  // 발행하므로(관리 서버 쪽 처리) 여기서 별도로 /api/state를 당겨올 필요가 없다.
}

/**
 * 적용 전 숫자 칸 검사(보고서 U7) — 탭의 validateConfig()가 돌려준 문제([{message, reveal}] — 바꾼 값이 범위 밖이거나 숫자가
 * 아닌 칸)가 있으면 저장하지 않는다. 첫 문제의 탭으로 옮겨 그 칸을 보이고(접힌 고급 설정이면 펼친다) 사유를 로그·알림에 남긴다.
 * 저장돼 있던 값이 범위 밖인 칸은 탭이 문제로 내지 않는다(경고만 — 서버도 같은 규칙). 막았으면 true. 부팅 실패 탭은 뺀다.
 */
function blockedByInvalidFields() {
  for (const [name, mod] of liveTabs()) {
    const problems = (mod.validateConfig && mod.validateConfig()) || [];
    if (!problems.length) continue;
    showTab(name);
    if (problems[0].reveal) problems[0].reveal();
    for (const p of problems) {
      monitoring.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });
    }
    notify(t("설정을 적용하지 않았습니다 — {0}", problems[0].message), "log-error");
    return true;
  }
  return false;
}

document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying) return;
  if (blockedByInvalidFields()) return;     // 확인창보다 먼저 — 막힐 저장을 두고 재시작을 묻지 않는다
  if (running && !window.confirm(restartConfirmText())) return;
  applying = true;
  updateApplyButton();
  try {
    await applyConfig();
  } finally {
    applying = false;
    updateApplyButton();   // 재시작이 걸렸다면 곧 status(restarting)가 와서 다시 비활성된다
  }
});

// 변경 취소(보고서 U18) — 확인 뒤 페이지를 새로 읽어 저장된 설정으로 폼을 되돌린다. 보던 탭으로 돌아온다.
document.getElementById("revert-btn").addEventListener("click", () => {
  if (applying) return;
  if (!window.confirm(t("적용하지 않은 변경을 모두 버리고 마지막으로 저장된 설정으로 되돌립니다.") + "\n" + t("계속할까요?"))) return;
  reloadPage({ tab: activeTab(), notice: t("적용하지 않은 변경을 버리고 저장된 설정을 다시 불러왔습니다") });
});

// 미적용 변경이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기는 이 경고 대신 openmascotai.py의 closing
// 확인이 맡는다(reportDirty로 알린 값을 읽는다).
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty()) return;
  e.preventDefault();
  e.returnValue = "";
});

// 언어 토글(스펙 2026-09-15 ui-i18n §5-5) — 저장 후 새로고침. 새로고침은 미적용 폼 변경을 버리므로 있으면 먼저 묻는다.
// 새로 읽은 뒤에도 보던 탭으로 돌아온다(reload.js).
document.getElementById("lang-btn").addEventListener("click", async () => {
  if (applying) return;        // 설정 적용(PUT /api/config) 중에 새로고침하면 저장 결과 처리가 끊긴다
  const next = language() === "en" ? "ko" : "en";
  if (dirty.isDirty() && !confirm(t("적용하지 않은 설정 변경이 사라집니다. 언어를 바꿀까요?"))) return;
  try {
    await api.put("/api/ui-language", { language: next });
  } catch (err) {
    alert(t("언어를 저장하지 못했습니다: {0}", tErr(err)));
    return;
  }
  reloadPage({ tab: activeTab() });   // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다)
});

// ── 프로그램 종료 (보고서 U2) ─────────────────────────────────────────────────
/** download_progress 페이로드(또는 /api/state.downloads 한 항목)로 진행 중인 다운로드 집합을 갱신한다. */
function trackDownload(p) {
  if (!p || !p.key) return;
  if (p.running) runningDownloads.add(p.key);
  else runningDownloads.delete(p.key);
}
on("download_progress", trackDownload);

/** 서버가 실행·기동·재시작 중인가 — 오류로 멈춘 서버는 종료해도 끊길 것이 없다. */
function serverActive() {
  return running || (overall !== "stopped" && overall !== "오류 발생"); // loc-ignore — 서버 상태값 비교
}

/**
 * [프로그램 종료] 확인창 문구 — 서버 실행 중·다운로드 진행 중·미적용 변경을 나열한다. 사유가 없으면 ""(묻지 않고 종료).
 * 네이티브 창 X 확인(openmascotai.py CLOSE_TEXTS)과 같은 문장을 쓴다.
 */
function exitConfirmText() {
  const lines = [];
  if (serverActive()) lines.push(t("· 메인 서버가 실행 중입니다 — 진행 중인 대화·음성이 끊깁니다."));
  if (runningDownloads.size) lines.push(t("· 다운로드가 진행 중입니다 — 받던 파일은 지워질 수 있습니다."));
  if (dirty.isDirty()) lines.push(t("· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다."));
  if (!lines.length) return "";
  return [t("프로그램을 종료합니다."), ...lines, t("종료할까요?")].join("\n");
}

document.getElementById("exit-btn").addEventListener("click", async () => {
  const ask = exitConfirmText();
  if (ask && !window.confirm(ask)) return;   // 묻기는 기준선 재설정보다 먼저 — 취소하면 미적용 표시가 그대로 남는다
  dirty.rebase();              // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다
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

/** 실패 카드 한 장 — 제목·사유·(있으면) 안내 한 줄·[다시 시도](페이지 새로 읽기). 문구는 이미 번역된 값으로 받는다(textContent로만 넣는다). */
function failureCard(id, title, reason, note = "") {
  const card = document.createElement("div");
  card.id = id;
  card.className = "card boot-error";
  const h = document.createElement("h3");
  h.textContent = title;
  const p = document.createElement("p");
  p.className = "muted";
  p.textContent = reason;
  card.append(h, p);
  if (note) {
    const n = document.createElement("p");
    n.className = "muted";
    n.textContent = note;
    card.append(n);
  }
  const retry = document.createElement("button");
  retry.className = "accent";
  retry.textContent = t("다시 시도");
  retry.addEventListener("click", () => location.reload());
  card.append(retry);
  return card;
}

/** 사이드바 탭 버튼의 표시 이름(번역된 글자) — 없으면 탭 키 그대로. */
function tabLabel(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  return btn ? btn.textContent.trim() : name;
}

/**
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 모니터링 탭에 사유와 [다시 시도]를 보인다.
 * 관리 서버에 닿지도 못했으면(network) 사유는 api.js의 사람 말("관리 서버에 연결하지 못했습니다")이고 할 일을 한 줄 덧붙인다.
 */
function showBootFailure(reason, network = false) {
  if (document.getElementById("boot-error")) return;
  showTab("monitoring");
  const section = document.getElementById("tab-monitoring");
  if (section) section.prepend(failureCard("boot-error", t("관리 패널을 불러오지 못했습니다"),
                                           reason ? t("사유: {0}", reason) : t("관리 서버가 응답하지 않습니다."),
                                           network ? t("관리 패널 창(openmascotai.py)이 켜져 있는지 확인한 뒤 [다시 시도]를 누르세요.") : ""));
}

/** 탭 하나의 초기화 실패 — 그 탭에만 사유와 [다시 시도]를 보이고 나머지 탭은 계속 쓴다(그 탭은 저장에서 빠진다). */
function showTabFailure(name, err) {
  const section = document.getElementById(`tab-${name}`);
  if (section) section.prepend(failureCard(`tab-error-${name}`, t("이 탭을 불러오지 못했습니다"),
                                           t("사유: {0}", (err && err.message) || String(err)),
                                           t("이 탭의 설정은 저장에서 제외되고, 저장된 값은 그대로 둡니다.")));
}

/**
 * 부팅 순서 — i18n 표 → /api/state·/api/config → 탭 init/applyConfig → 상태 스냅샷 → dirty 기준선(전체·탭별) →
 * VRAM 추정용 수집 함수 주입 → 새로 읽기 전 탭 복귀 → WS 연결. WS는 맨 끝에 열어 첫 status 프레임이 탭 핸들러가
 * 다 등록된 뒤 오게 한다. 상태·설정을 못 읽으면 실패 카드로 끝나고, 탭 하나의 init 예외는 그 탭에만 카드를 띄운다.
 */
async function boot() {
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
  let state;
  let config;
  try {
    state = await api.get("/api/state");
    config = (await api.get("/api/config")).config;
  } catch (err) {
    showBootFailure(tErr(err), Boolean(err && err.network));
    return;
  }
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
  for (const name of failedTabs) {
    report(t("{0} 탭 초기화 실패로 이 탭의 설정은 저장에서 제외됩니다(저장된 값은 그대로 둡니다)", tabLabel(name)), "log-error");
  }
  // about 탭은 정적 — index에서 직접 렌더
  // WS 첫 status 프레임 전에도 확인창 판단이 맞도록 /api/state의 스냅샷으로 먼저 채운다
  running = !!(state.status && state.status.running);
  overall = (state.status && state.status.overall) || "stopped";
  savedMode = (state.status && state.status.provider_mode) === "api" ? "api" : "local";
  for (const p of Object.values(state.downloads || {})) trackDownload(p);
  // 폼 복원이 끝난 지금이 기준선. LLM 모델 목록은 비동기라 목록이 오면 collect() 값의 표기가
  // 바뀐다 — model_select가 보류 적용 뒤(사용자가 아직 안 건드렸으면) 다시 잡는다.
  dirty.install(collectAll);
  dirty.trackTabs(collectByTab);
  // 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 다른 탭(TTS·ASR)의 값도 계산에 들어가므로 전체 폼 수집 함수를
  // LLM 탭에 주입한다(탭 모듈은 main.js를 import하지 않는다). 주입 즉시 첫 조회가 잡힌다. LLM 탭이 실패했으면 넣지 않는다.
  if (!failedTabs.has("llm")) llm.setConfigCollector(collectAll);
  dirty.rebase();
  updateApplyButton();
  reportDirty(false);          // 새 페이지 — 이전 페이지가 남긴 "미적용 있음"을 지운다(새로 읽기 직전 보고가 끊겼을 수 있다)
  // 새로 읽기(초기화·복원·변경 취소·언어 전환) 뒤 — 보던 탭으로 돌아가고 안내 한 줄은 사이드바 결과 알림으로 보인다.
  // System 로그에 넣으면 WS 연결 뒤 서버 재생분보다 앞(맨 위)에 붙어 묻혔다(W1 후속). DB 탭 결과 줄은 sql.js가 탭 로그에 남긴다.
  const back = reloadState();
  if (back && back.tab) showTab(back.tab);
  if (back && back.notice) notify(String(back.notice), back.noticeCss || "log-success");
  connect();
}
boot().catch((err) => showBootFailure((err && err.message) || String(err)));
