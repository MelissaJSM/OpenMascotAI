// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/main.js
// 관리 패널 웹 UI의 진입 모듈(index.html이 type="module"로 로드) — 탭 모듈 부팅, 사이드바 탭 전환,
// 설정 적용 버튼(PUT /api/config + 미적용 강조 + 재시작 확인창), 로컬↔API 모드 전환 요청,
// 언어 토글, 프로그램 종료. 탭 모듈은 main.js를 import하지 않는다(의존은 한 방향).
// EN: Entry module of the web admin panel — boots every tab module (init/applyConfig), wires the
//     sidebar tab switch, the Apply button (PUT /api/config with dirty highlight and restart confirm),
//     the local↔API provider-mode request from the monitoring tab, the language toggle and Exit.
//     Tabs never import main.js; shared collectors are injected downward (dirty.install, llm.setConfigCollector).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { connect, on } from "./ws.js";
import * as dirty from "./dirty.js";
import * as docs from "./docs.js";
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

// 탭 모듈 등록부 — 각 모듈은 init(state) 필수, collectConfig()/applyConfig(config)/onSaved(result)는 선택.
// 순서가 곧 부팅 순서. about 탭은 정적 HTML이라 여기 없다.
const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };

// 모든 탭의 폼 상태를 한 객체로 — 설정 적용(PUT 본문)과 dirty 판정(기준선 비교)이 같은 함수를 쓴다.
/** 탭별 collectConfig()를 얕게 합친 설정 객체. 키가 겹치면 뒤 탭이 이긴다. 순수 함수여야 한다 — dirty.js의 1초 폴링이 부른다. */
function collectAll() {
  const data = {};
  for (const mod of Object.values(tabs)) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  return data;
}

// 탭 전환
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".tab").forEach((el) => el.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
    // 탭이 보이게 됐다 — 주기 조회를 하는 탭(모니터링 API 사용량 카드)이 타이머를 기다리지 않고 바로 새로고침한다
    window.dispatchEvent(new CustomEvent("oma:tab-shown", { detail: { tab: btn.dataset.tab } }));
  });
});

// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고,
// 실행 중 적용(= 전 프로세스 재시작)은 확인창을 거친다. clean이어도 버튼은 눌린다 —
// 판정에 구멍이 있어도 적용 자체가 막히면 안 된다.
let running = false;        // WS status.running — 메인 프로세스 생존
let overall = "stopped";    // WS status.overall
let applying = false;       // PUT 진행 중
let savedMode = "local";    // WS status.provider_mode — 저장된 LLM 프로바이더 모드(토글 판정의 기준)

// 실행 중 적용 확인창 — API 모드는 llama-server를 띄우지 않아 재시작이 수 초면 끝난다(스펙 2026-09-10 §7-1)
/** 메인 서버가 실행 중일 때 설정 적용 버튼이 띄우는 confirm 문구. 현재 폼의 프로바이더 모드에 따라 소요 시간 안내가 다르다. */
function restartConfirmText() {
  // 문장마다 t()를 따로 부르고 줄바꿈은 번역 밖에서 잇는다(키가 문장 단위로 남게)
  const slow = llm.providerMode() === "api"
    ? t("진행 중인 대화·음성은 끊깁니다. API 모드는 모델 로딩이 없어 수 초면 끝납니다.")
    : t("진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.");
  return t("설정을 저장하고 메인 서버를 재시작합니다.") + "\n" + slow + "\n" + t("계속할까요?");
}

// 로컬↔API 전환 확인창(모니터링 토글) — 무엇이 바뀌고 무엇이 그대로인지·비용·재시작 여부를 한 번에
/** mode("api" | "local")로 전환할 때의 confirm 문구 — 모드 설명 + (API면) 비용 경고 + 미적용 변경 동반 저장 안내 + 재시작 여부. */
function modeConfirmText(mode) {
  const base = mode === "api"
    ? t("API 모드는 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)를 쓰는 모드입니다.") + "\n"
      + t("TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다.") + "\n"
      + t("LLM 탭에서 모델 ID를 먼저 골라야 합니다(없으면 저장이 거부됩니다).") + "\n"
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
//   · 저장된 모드로 되돌리는 요청은 화면만 되돌린다(확인·저장 없음) — 전환 저장이 400으로 거부된 뒤
//     (첫 API 전환에서 모델 ID가 비어 있는 정상 경로) 화면만 API에 남은 상태에서 빠져나오는 길.
window.addEventListener("oma:set-provider-mode", async (e) => {
  if (applying || overall === "restarting") return;
  const mode = e.detail.mode;
  if (mode === llm.providerMode()) return;
  if (mode === savedMode) { llm.setProviderMode(mode); dirty.recheck(); return; }
  if (!window.confirm(modeConfirmText(mode))) return;
  llm.setProviderMode(mode);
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
 * 설정 적용 버튼의 라벨·둘째 줄·disabled·dirty 강조를 현재 상태(applying·overall·dirty·running)에서 다시 그린다.
 * dirty 전환·WS status·적용 전후에 부른다. 우선순위: 저장 중 > 재시작 중 > 변경 있음.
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
}
dirty.onChange(updateApplyButton);
on("status", (s) => {
  running = !!s.running;
  overall = s.overall || "stopped";
  savedMode = s.provider_mode === "api" ? "api" : "local";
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
    monitoring.appendLog({ channel: "system", css: "log-error",
                           message: t("설정 저장 실패: {0}", tErr(err)) });
    // 거부 사유를 탭에도 넘긴다 — 어느 행이 막았는지 그 자리에서 보이게(error_i18n: 조각별 {tpl, args})
    for (const mod of Object.values(tabs)) {
      if (mod.onSaved) mod.onSaved({ ok: false, warnings: [], error: tErr(err), error_i18n: err.detailI18n || null });
    }
    return;
  }
  // warnings는 한국어 문자열 목록, warnings_i18n은 같은 순서의 {tpl, args} — 있으면 템플릿으로 번역
  ((result && result.warnings) || []).forEach((w, i) => {
    const m = result.warnings_i18n && result.warnings_i18n[i];
    const txt = m && m.tpl ? tMeta(m) : t(w);
    monitoring.appendLog({ channel: "system", css: "log-warning", message: t("설정 경고: {0}", txt) });
  });
  monitoring.appendLog({ channel: "system", css: "log-success",
                         message: (result && result.restarted)
                           ? (llm.providerMode() === "api"
                               ? t("설정 저장됨 — 메인 서버를 재시작합니다 (API 모드는 모델 로딩이 없어 빠릅니다)")
                               : t("설정 저장됨 — 메인 서버를 재시작합니다"))
                           : t("설정 저장됨 — 다음 서버 시작 시 반영됩니다") });
  for (const mod of Object.values(tabs)) {
    if (mod.onSaved) mod.onSaved(result);
  }
  dirty.rebase();
  // 주 프로세스가 내려가 있어도(재시작 없이 저장된 경우 포함) 서버 put_config가 status를 직접
  // 발행하므로(관리 서버 쪽 처리) 여기서 별도로 /api/state를 당겨올 필요가 없다.
}

document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying) return;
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

// 미적용 변경이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기에서는 안 뜰 수 있다 — 덤이다.
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty()) return;
  e.preventDefault();
  e.returnValue = "";
});

// 언어 토글(스펙 2026-09-15 ui-i18n §5-5) — 저장 후 새로고침. 새로고침은 미적용 폼 변경을 버리므로 있으면 먼저 묻는다.
document.getElementById("lang-btn").addEventListener("click", async () => {
  if (applying) return;        // 설정 적용(PUT /api/config) 중에 새로고침하면 저장 결과 처리가 끊긴다
  const next = language() === "en" ? "ko" : "en";
  if (dirty.isDirty() && !confirm(t("적용하지 않은 설정 변경이 사라집니다. 언어를 바꿀까요?"))) return;
  try {
    await api.put("/api/ui-language", { language: next });
  } catch (err) {
    alert(t("언어를 저장하지 못했습니다: {0}", err.message));
    return;
  }
  dirty.rebase();              // 묻고 동의했으니 beforeunload 경고는 내지 않는다
  location.reload();
});

// 프로그램 종료 (기존 ExitButton 동작)
document.getElementById("exit-btn").addEventListener("click", async () => {
  dirty.rebase();              // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다
  try { await api.post("/api/shutdown"); } catch (_) {}
  document.body.innerHTML = `<p style='margin:2rem'>${t("종료되었습니다. 이 창은 닫아도 됩니다.")}</p>`;
  window.close();   // pywebview에서는 무시될 수 있음 — watch_shutdown이 창을 닫는다
});

/**
 * 부팅 순서 — i18n 표 → /api/state·/api/config → 탭 init/applyConfig → 상태 스냅샷 → dirty 기준선 →
 * VRAM 추정용 수집 함수 주입 → WS 연결. WS는 맨 끝에 열어 첫 status 프레임이 탭 핸들러가 다 등록된 뒤 오게 한다.
 */
async function boot() {
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
  const state = await api.get("/api/state");
  const config = (await api.get("/api/config")).config;
  for (const mod of Object.values(tabs)) {
    mod.init(state);                       // 탭 DOM 렌더 + WS 핸들러 등록
    if (mod.applyConfig) mod.applyConfig(config);
  }
  // about 탭은 정적 — index에서 직접 렌더
  // WS 첫 status 프레임 전에도 확인창 판단이 맞도록 /api/state의 스냅샷으로 먼저 채운다
  running = !!(state.status && state.status.running);
  overall = (state.status && state.status.overall) || "stopped";
  savedMode = (state.status && state.status.provider_mode) === "api" ? "api" : "local";
  // 폼 복원이 끝난 지금이 기준선. LLM 모델 목록은 비동기라 목록이 오면 collect() 값의 표기가
  // 바뀐다 — model_select가 보류 적용 뒤(사용자가 아직 안 건드렸으면) 다시 잡는다.
  dirty.install(collectAll);
  // 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 다른 탭(TTS·ASR)의 값도 계산에 들어가므로 전체 폼 수집 함수를
  // LLM 탭에 주입한다(탭 모듈은 main.js를 import하지 않는다). 주입 즉시 첫 조회가 잡힌다.
  llm.setConfigCollector(collectAll);
  dirty.rebase();
  updateApplyButton();
  connect();
}
boot();
