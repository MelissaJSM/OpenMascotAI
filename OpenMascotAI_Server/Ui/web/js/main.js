import { api } from "./api.js";
import { connect, on } from "./ws.js";
import * as dirty from "./dirty.js";
import * as monitoring from "./tabs/monitoring.js";
import * as llm from "./tabs/llm.js";
import * as ttsfilter from "./tabs/ttsfilter.js";
import * as asr from "./tabs/asr.js";
import * as library from "./tabs/library.js";
import * as character from "./tabs/character.js";
import * as memory from "./tabs/memory.js";
import * as sql from "./tabs/sql.js";
import * as update from "./tabs/update.js";

const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };

// 모든 탭의 폼 상태를 한 객체로 — 설정 적용(PUT 본문)과 dirty 판정(기준선 비교)이 같은 함수를 쓴다.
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
    document.querySelectorAll(".tab").forEach((t) => t.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
  });
});

// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고,
// 실행 중 적용(= 전 프로세스 재시작)은 확인창을 거친다. clean이어도 버튼은 눌린다 —
// 판정에 구멍이 있어도 적용 자체가 막히면 안 된다.
let running = false;        // WS status.running — 메인 프로세스 생존
let overall = "stopped";    // WS status.overall
let applying = false;       // PUT 진행 중

const RESTART_CONFIRM =
  "설정을 저장하고 메인 서버를 재시작합니다.\n" +
  "진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.\n" +
  "계속할까요?";

function updateApplyButton() {
  const btn = document.getElementById("apply-btn");
  if (!btn) return;            // 프로그램 종료로 body가 비워진 뒤 폴링·status가 와도 죽지 않게
  const isDirty = dirty.isDirty();
  let label = "설정 적용";
  let sub = "";                // 둘째 줄(작게) — 사이드바 폭(180px)에 한 줄로는 안 들어간다
  let disabled = false;
  if (applying) { label = "저장 중…"; disabled = true; }
  else if (overall === "restarting") { label = "재시작 중…"; disabled = true; }
  else if (isDirty) sub = running ? "변경 있음 (재시작)" : "변경 있음";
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
  updateApplyButton();
});

// PUT /api/config — 저장 결과(warnings 등)는 onSaved를 가진 탭에 넘기고, 거부(400)·실패는
// System 로그에 남긴다. 성공하면 onSaved까지 끝난 뒤 기준선을 다시 잡아 강조를 끈다(onSaved가
// 폼을 고쳐도 기준선에 포함되게). 실패면 dirty 유지.
async function applyConfig() {
  let result;
  try {
    result = await api.put("/api/config", collectAll());
  } catch (err) {
    monitoring.appendLog({ channel: "system", css: "log-error",
                           message: `설정 저장 실패: ${err.message}` });
    // 거부 사유(400 detail 포함)를 탭에도 넘긴다 — 어느 행이 막았는지 그 자리에서 보이게
    for (const mod of Object.values(tabs)) {
      if (mod.onSaved) mod.onSaved({ ok: false, warnings: [], error: err.message });
    }
    return;
  }
  for (const w of (result && result.warnings) || []) {
    monitoring.appendLog({ channel: "system", css: "log-warning", message: `설정 경고: ${w}` });
  }
  monitoring.appendLog({ channel: "system", css: "log-success",
                         message: (result && result.restarted)
                           ? "설정 저장됨 — 메인 서버를 재시작합니다"
                           : "설정 저장됨 — 다음 서버 시작 시 반영됩니다" });
  for (const mod of Object.values(tabs)) {
    if (mod.onSaved) mod.onSaved(result);
  }
  dirty.rebase();
}

document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying) return;
  if (running && !window.confirm(RESTART_CONFIRM)) return;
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

// 프로그램 종료 (기존 ExitButton 동작)
document.getElementById("exit-btn").addEventListener("click", async () => {
  dirty.rebase();              // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다
  try { await api.post("/api/shutdown"); } catch (_) {}
  document.body.innerHTML = "<p style='margin:2rem'>종료되었습니다. 이 창은 닫아도 됩니다.</p>";
  window.close();   // pywebview에서는 무시될 수 있음 — watch_shutdown이 창을 닫는다
});

async function boot() {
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
  // 폼 복원이 끝난 지금이 기준선. LLM 모델 목록은 비동기라 목록이 오면 collect() 값의 표기가
  // 바뀐다 — model_select가 보류 적용 뒤(사용자가 아직 안 건드렸으면) 다시 잡는다.
  dirty.install(collectAll);
  dirty.rebase();
  updateApplyButton();
  connect();
}
boot();
