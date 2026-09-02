import { api } from "./api.js";
import { connect } from "./ws.js";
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

// 탭 전환
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".tab").forEach((t) => t.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
  });
});

// 설정 적용: 모든 탭의 폼 상태를 모아 PUT /api/config (기존 ApplyButton 동작)
// 저장 결과(warnings 등)는 onSaved를 가진 탭에 넘기고, 거부(400)·실패는 System 로그에 남긴다.
document.getElementById("apply-btn").addEventListener("click", async () => {
  const data = {};
  for (const mod of Object.values(tabs)) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  let result;
  try {
    result = await api.put("/api/config", data);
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
  for (const mod of Object.values(tabs)) {
    if (mod.onSaved) mod.onSaved(result);
  }
});

// 프로그램 종료 (기존 ExitButton 동작)
document.getElementById("exit-btn").addEventListener("click", async () => {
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
  connect();
}
boot();
