// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/api_view.js
// LLM 탭의 API 모드 화면(스펙 2026-09-10 §7-2) — 연결·모델·생성 파라미터 카드 3개.
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다.
//   · 연결 테스트(POST /api/llm/test)는 폼의 프리셋·base_url + 저장된 키로 GET /models.
//   · collect()는 순수 함수(폴링이 매초 부른다) — 네트워크·DOM 변경 없음.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { appendLog } from "../monitoring.js";

let presets = [];          // /api/llm/presets
let pendingPreset = null;  // 프리셋 목록이 오기 전에 applyConfig가 준 값 — 목록이 오면 적용(model_select와 같은 보류 패턴)
let keySet = false;        // 현재 프리셋에 키가 저장돼 있는가(/api/config의 API_KEY_SET)
let keyHint = "";

const SAMPLING = [
  { key: "LLM_TEMPERATURE", id: "api-temperature", label: "Temperature", min: 0, max: 2, step: 0.1, def: 0.8 },
  { key: "LLM_TOP_P", id: "api-top-p", label: "Top P", min: 0, max: 1, step: 0.01, def: 0.9 },
  { key: "LLM_PRESENCE_PENALTY", id: "api-pre-penalty", label: "Presence Penalty", min: -2, max: 2, step: 0.01, def: 0 },
  { key: "LLM_FREQUENCY_PENALTY", id: "api-freq-penalty", label: "Frequency Penalty", min: -2, max: 2, step: 0.01, def: 0 },
];

function log(message, css = "log-info") { appendLog({ channel: "system", css, message }); }

function numField(f) {
  return `<div class="field"><label>${f.label}</label>` +
    `<input type="number" id="${f.id}" min="${f.min}" max="${f.max}" step="${f.step}" style="width:96px" value="${f.def}"></div>`;
}

export function html() {
  return `
    <div class="card">
      <div class="row"><h3>연결</h3><span class="muted">그래픽카드 메모리가 부족할 때 외부 LLM 서비스를 씁니다</span></div>
      <div class="row">
        <div class="field"><label>서비스</label><select id="api-preset"></select></div>
        <div class="field grow"><label>base_url</label><input type="text" id="api-base-url" placeholder="프리셋 기본값"></div>
      </div>
      <div class="row">
        <div class="field grow"><label>API 키</label>
          <input type="password" id="api-key" autocomplete="off" placeholder="키를 입력하고 저장"></div>
        <button id="api-key-save">저장</button>
        <button id="api-key-delete">삭제</button>
        <span id="api-key-hint" class="muted"></span>
      </div>
      <div class="row">
        <button id="api-test">연결 테스트</button>
        <span id="api-test-status" class="muted"></span>
      </div>
    </div>
    <div class="card">
      <h3>모델</h3>
      <div class="row">
        <div class="field grow"><label>모델 ID</label>
          <input type="text" id="api-model" list="api-model-list" placeholder="연결 테스트 뒤 목록에서 고르거나 직접 입력">
          <datalist id="api-model-list"></datalist></div>
        <div class="field"><label>컨텍스트 크기</label>
          <input type="number" id="api-context" min="1024" max="2000000" step="1024" style="width:110px" value="32000"></div>
      </div>
      <div class="muted">컨텍스트 크기의 70%가 대화 히스토리 예산입니다. 클수록 요청당 토큰(비용)이 늘어납니다.</div>
      <div class="muted">도구 호출 안정성을 위해 소형 모델보다 Claude Haiku 4.5·GPT-4.1 mini급 이상을 권장합니다.</div>
    </div>
    <div class="card">
      <h3>생성 파라미터</h3>
      <div class="row">${SAMPLING.map(numField).join("")}</div>
    </div>`;
}

export async function wire() {
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(`[API] 프리셋 목록 조회 실패: ${err.message}`, "log-error"); presets = []; }
  const sel = document.getElementById("api-preset");
  sel.innerHTML = presets.map((p) => `<option value="${p.key}">${p.label}</option>`).join("");
  // 목록이 늦게 왔다 — applyConfig가 보류해 둔 프리셋을 지금 적용하고, 사용자가 아직 아무것도
  // 안 건드렸으면 기준선을 다시 잡는다(목록 도착으로 collect() 값이 ""→"openai"로 바뀌어 dirty가 되면 안 된다)
  const wasClean = !dirty.isDirty();
  applyPendingPreset();
  if (wasClean) dirty.rebase();
  sel.addEventListener("change", () => {
    document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "http://host:port/v1";
    // 프리셋별로 키가 따로 저장된다 — 힌트는 다음 /api/config 로드 때 정확해진다. 우선 비운다.
    setKeyState(false, "");
    refreshKeyHint();
  });
  document.getElementById("api-key-save").addEventListener("click", saveKey);
  document.getElementById("api-key-delete").addEventListener("click", deleteKey);
  document.getElementById("api-test").addEventListener("click", testConnection);
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
}

function presetUrl(key) {
  const p = presets.find((x) => x.key === key);
  return p ? p.base_url : "";
}

// 보류된 프리셋을 드롭다운에 반영한다 — 해당 option이 있을 때만(목록 전이면 그대로 보류).
function applyPendingPreset() {
  if (pendingPreset === null) return;
  const sel = document.getElementById("api-preset");
  if (!sel || !Array.from(sel.options).some((o) => o.value === pendingPreset)) return;
  sel.value = pendingPreset;
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
  pendingPreset = null;
}

function setKeyState(set, hint) {
  keySet = Boolean(set);
  keyHint = hint || "";
  const el = document.getElementById("api-key-hint");
  if (el) el.textContent = keySet ? `저장됨 ${keyHint}` : "저장된 키 없음";
  const del = document.getElementById("api-key-delete");
  if (del) del.disabled = !keySet;
}

// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 현재 저장된
// 프리셋 기준으로 힌트를 주므로, 폼 프리셋 ≠ 저장 프리셋이면 "저장 후 확인"으로 안내한다.
async function refreshKeyHint() {
  const sel = document.getElementById("api-preset");
  try {
    const cfg = (await api.get("/api/config")).config;
    if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
    else document.getElementById("api-key-hint").textContent = "키를 저장하면 이 서비스에 기억됩니다";
  } catch (_) { /* 힌트는 덤이다 */ }
}

async function saveKey() {
  const preset = document.getElementById("api-preset").value;
  const input = document.getElementById("api-key");
  const key = input.value.trim();
  if (!key) { log("[API] 키가 비어 있습니다", "log-warning"); return; }
  try {
    const r = await api.put("/api/llm/api-key", { preset, key });
    input.value = "";
    setKeyState(true, r.hint);
    log(`[API] ${preset} 키 저장됨 (${r.hint}) — 재시작 없이 다음 호출부터 적용`, "log-success");
  } catch (err) { log(`[API] 키 저장 실패: ${err.detail || err.message}`, "log-error"); }
}

async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  if (!window.confirm(`${preset} 서비스의 저장된 API 키를 삭제할까요?`)) return;
  try {
    await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
    setKeyState(false, "");
    log(`[API] ${preset} 키 삭제됨`, "log-success");
  } catch (err) { log(`[API] 키 삭제 실패: ${err.detail || err.message}`, "log-error"); }
}

async function testConnection() {
  const status = document.getElementById("api-test-status");
  const btn = document.getElementById("api-test");
  btn.disabled = true;
  status.textContent = "확인 중…";
  try {
    const r = await api.post("/api/llm/test", {
      preset: document.getElementById("api-preset").value,
      base_url: document.getElementById("api-base-url").value.trim(),
    });
    if (!r.ok) { status.textContent = `실패: ${r.error}`; return; }
    const list = document.getElementById("api-model-list");
    list.replaceChildren(...r.models.map((m) => { const o = document.createElement("option"); o.value = m; return o; }));
    status.textContent = `연결됨 · 모델 ${r.models.length}개`;
    const model = document.getElementById("api-model");
    if (!model.value && r.models.length) model.value = r.models[0];
  } catch (err) {
    status.textContent = `실패: ${err.detail || err.message}`;
  } finally {
    btn.disabled = false;
  }
}

// ── 모듈 계약(llm.js가 호출) ─────────────────────────────────────────────────
export function apply(data) {
  const has = (k) => data[k] !== undefined && data[k] !== null;
  if (has("API_PRESET")) {
    pendingPreset = String(data.API_PRESET);
    applyPendingPreset();          // 목록이 이미 있으면 즉시, 아니면 wire()가 목록을 받은 뒤 적용
  }
  if (has("API_BASE_URL")) document.getElementById("api-base-url").value = String(data.API_BASE_URL);
  if (has("API_MODEL")) document.getElementById("api-model").value = String(data.API_MODEL);
  if (has("API_CONTEXT_TOKENS")) document.getElementById("api-context").value = String(data.API_CONTEXT_TOKENS);
  for (const f of SAMPLING) {
    if (has(f.key)) document.getElementById(f.id).value = String(data[f.key]);
  }
  if (has("API_KEY_SET")) setKeyState(data.API_KEY_SET, data.API_KEY_HINT);
}

export function collect() {
  const out = {
    API_PRESET: document.getElementById("api-preset").value,
    API_BASE_URL: document.getElementById("api-base-url").value.trim(),
    API_MODEL: document.getElementById("api-model").value.trim(),
    API_CONTEXT_TOKENS: parseInt(document.getElementById("api-context").value, 10) || 32000,
  };
  return out;
}

// 샘플링 4종은 로컬 화면과 같은 DB 컬럼을 쓴다 — 어느 화면이 보이느냐로 어느 값을 보낼지 정한다(llm.js).
export function collectSampling() {
  const out = {};
  for (const f of SAMPLING) {
    const v = parseFloat(document.getElementById(f.id).value);
    out[f.key] = Number.isFinite(v) ? v : f.def;
  }
  return out;
}
