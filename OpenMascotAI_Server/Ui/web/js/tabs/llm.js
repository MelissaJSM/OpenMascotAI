// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm.js
// LLM 탭 — 모델 지정(코어/mmproj/LoRA/MTP), 파라미터, 샘플링, GPU 슬롯 5개.
// 기존 PyQt 위젯(Ui/config_binding.py + Ui/gpu_panel.py)의 규칙을 1:1로 옮겼다.
//   · 경로 위젯: 전체 경로는 dataset.fullPath, 화면에는 파일명만 (set_model_path)
//   · LoRA 유무 ↔ 순정모드 라디오 활성 (_sync_stock_mode_controls)
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
// GPU 슬롯 로직은 llm/gpu.js, 경로·모델 경로 위젯은 llm/model_paths.js에 있다.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { appendLog } from "./monitoring.js";
import { pickFile, pickDir } from "../filepicker.js";
import * as gpu from "./llm/gpu.js";
import {
  dirOf, splitPath, setModelPath, getModelPath, applyAutoSelect,
  locationValue, radios, syncStockModeControls, setMtpEnabled,
} from "./llm/model_paths.js";

const GGUF = [".gguf"];

// 경로 행: config 키 / DOM 접두사 / 라벨 / 빈 값 플레이스홀더 / [해제] 안내 문구
// (안내 문구는 Ui/system_controller.py의 on_*_clear_button 로그 그대로)
const PATH_ROWS = [
  { key: "MMPROJ_PATH", id: "mmproj", label: "mmproj", ph: "(미탐지)",
    cleared: "mmproj 해제됨 — 텍스트 전용으로 구동됩니다" },
  { key: "LORA_PATH", id: "lora", label: "LoRA", ph: "(미지정)",
    cleared: "LoRA 해제됨 — 베이스 모델만 구동됩니다" },
  { key: "MTP_PATH", id: "mtp", label: "MTP", ph: "(미지정)",
    cleared: "MTP 해제됨 — MTP 사용이 꺼졌습니다" },
];

// 숫자 입력 — min/max/step/def는 Ui/untitled.ui의 해당 스핀박스 속성 그대로다
// (명시되지 않은 속성은 Qt 기본값: QSpinBox min 0, QDoubleSpinBox min 0·max 99.99).
// 신규 설치(config.json 없음)에서 첫 [설정 적용]이 Qt판과 같은 값을 저장해야 한다.
// 예외: CONTEXT의 def는 Qt판(1024)이 아니라 서버 코드 기본값(server_config.LLM.CONTEXT =
// serverSettings.context_length DDL DEFAULT = 12288)을 따른다 — 자비스 도구 카탈로그가
// 프롬프트에서 8천 토큰 가까이 먹어 1024로는 대화가 성립하지 않는다(2026-08-27).
const PARAM_NUMS = [
  { key: "CONTEXT", id: "context", label: "컨텍스트", min: 0, max: 128000, step: 1, def: 12288, int: true },
  { key: "GPU_LAYERS", id: "gpu-layers", label: "GPU 레이어", min: -1, max: 999, step: 1, def: -1, int: true },
];
const SAMPLING_NUMS = [
  { key: "LLM_TEMPERATURE", id: "temperature", label: "Temperature", min: 0, max: 99.99, step: 0.1, def: 0.5 },
  { key: "LLM_TOP_K", id: "top-k", label: "Top K", min: 0, max: 99.99, step: 1, def: 40, int: true },
  { key: "LLM_TOP_P", id: "top-p", label: "Top P", min: 0, max: 99.99, step: 0.01, def: 0.9 },
  { key: "LLM_MIN_P", id: "min-p", label: "Min P", min: 0, max: 99.99, step: 0.01, def: 0.05 },
  { key: "LLM_REPETITION_PENALTY", id: "rep-penalty", label: "Repetition Penalty", min: 1, max: 99.99, step: 0.01, def: 1.05 },
  { key: "LLM_PRESENCE_PENALTY", id: "pre-penalty", label: "Presence Penalty", min: 0, max: 99.99, step: 0.01, def: 0 },
  { key: "LLM_FREQUENCY_PENALTY", id: "freq-penalty", label: "Frequency Penalty", min: 0, max: 99.99, step: 0.01, def: 0 },
];
// 기존 콤보박스(.ui) 항목 그대로 소문자다 — 저장 값이 그대로 llama-server의
// --cache-type-k/v로 흘러가므로(Core/LlamaCpp/gpu_config.normalize_cache_type) 표기를 바꾸지 않는다
const CACHE_QUANTS = ["f16", "q8_0", "q4_0"];

// 사용자에게 보여야 하는 안내는 콘솔이 아니라 모니터링 탭의 System 로그창에 남긴다
// (기존 PyQt판이 logger로 남겨 같은 창에 보이던 문구들).
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(state) {
  gpu.initGpuState(state);
  const cpuCount = (state && state.cpu_count) || 1;

  document.getElementById("tab-llm").innerHTML = `
    <div class="card">
      <div class="row"><h3>모델 지정</h3></div>
      <div class="row">
        <div class="field grow"><label>폴더</label>
          <input type="text" id="llm-location" class="grow" readonly placeholder="(미지정)"></div>
        <div class="field grow"><label>모델</label>
          <input type="text" id="llm-model" class="grow" readonly placeholder="(미지정)"></div>
        <button id="llm-find">찾기</button>
        <button id="llm-auto">자동 선택</button>
      </div>
      ${PATH_ROWS.map(pathRowHtml).join("")}
      <div class="row">
        <fieldset><legend>순정 모드 (LoRA 제외 구동)</legend>
          ${radioHtml("llm-stock", "예", "yes", false)}
          ${radioHtml("llm-stock", "아니오", "no", true)}
        </fieldset>
        <fieldset><legend>MTP 사용</legend>
          ${radioHtml("llm-mtp", "예", "yes", false)}
          ${radioHtml("llm-mtp", "아니오", "no", true)}
        </fieldset>
        <fieldset title="요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.">
          <legend>SWA 전체 캐시 (--swa-full)</legend>
          ${radioHtml("llm-swa", "예", "yes", false)}
          ${radioHtml("llm-swa", "아니오", "no", true)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>파라미터</h3>
      <div class="row">
        ${numFieldHtml(PARAM_NUMS[0])}
        <div class="field"><label>CPU 스레드</label>
          <select id="llm-threads">${optionsHtml(threadOptions(cpuCount))}</select></div>
        <div class="field"><label>캐시 양자화</label>
          <select id="llm-cache-quant">${optionsHtml(CACHE_QUANTS)}</select></div>
        ${numFieldHtml(PARAM_NUMS[1])}
      </div>
    </div>

    <div class="card">
      <h3>샘플링</h3>
      <div class="row">${SAMPLING_NUMS.map(numFieldHtml).join("")}</div>
    </div>

    <div class="card">
      <div class="row"><h3>GPU</h3></div>
      <div id="llm-gpu-slots">${gpu.gpuSlotsHtml()}</div>
    </div>`;

  wireModelButtons();
  wirePathRows();
  gpu.renderGpuSlots();
  // LoRA 미지정 상태로 시작하므로 순정모드 라디오는 잠긴 채 출발한다
  // (이후 applyConfig가 LoRA를 채우면 setModelPath 훅이 다시 푼다 — 원본 ConfigBinder.__init__ 규칙)
  syncStockModeControls(Boolean(getModelPath("lora")));

  on("gpu", gpu.onGpuTick);
}

function pathRowHtml(r) {
  return `
      <div class="row">
        <div class="field grow"><label>${r.label}</label>
          <input type="text" id="llm-${r.id}" class="grow" readonly placeholder="${r.ph}"></div>
        <button id="llm-${r.id}-find">찾기</button>
        <button id="llm-${r.id}-clear">해제</button>
      </div>`;
}

function numFieldHtml(f) {
  return `<div class="field"><label>${f.label}</label>` +
    `<input type="number" id="llm-${f.id}" min="${f.min}" max="${f.max}" ` +
    `step="${f.step}" style="width:96px" value="${f.def}"></div>`;
}

function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

function optionsHtml(values) {
  return values.map((v) => `<option value="${v}">${v}</option>`).join("");
}

function threadOptions(cpuCount) {
  return Array.from({ length: Math.max(1, cpuCount) }, (_, i) => String(i + 1));
}

// ── 라디오 유틸 ──────────────────────────────────────────────────────────────
function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}

function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

// ── 버튼 배선 ────────────────────────────────────────────────────────────────
function wireModelButtons() {
  // 코어 모델: llama.cpp는 폴더가 아니라 단일 .gguf 파일을 받는다.
  // mmproj/LoRA는 여기서 자동 탐색하지 않는다 (각자의 버튼 / 자동 선택 담당).
  document.getElementById("llm-find").addEventListener("click", async () => {
    const path = await pickFile({ exts: GGUF, start: locationValue() });
    if (!path) return;
    const [dir, name] = splitPath(path);
    document.getElementById("llm-location").value = dir;
    document.getElementById("llm-model").value = name;
  });

  document.getElementById("llm-auto").addEventListener("click", async () => {
    const folder = await pickDir({ start: locationValue() });
    if (!folder) return;
    applyAutoSelect(await api.post("/api/models/autoselect", { folder }));
  });
}

function wirePathRows() {
  for (const r of PATH_ROWS) {
    document.getElementById(`llm-${r.id}-find`).addEventListener("click", async () => {
      const path = await pickFile({ exts: GGUF, start: dirOf(getModelPath(r.id)) || locationValue() });
      if (!path) return;
      setModelPath(r.id, path);
      // MTP는 지정하면 사용도 자동으로 켠다 (on_mtp_find_button 규칙)
      if (r.id === "mtp") setMtpEnabled(true);
    });
    document.getElementById(`llm-${r.id}-clear`).addEventListener("click", () => {
      setModelPath(r.id, "");
      // 분리형 파일만 지우고 켜진 채 남으면 미지원 베이스에서 기동 실패한다
      if (r.id === "mtp") setMtpEnabled(false);
      log(r.cleared);
    });
  }
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
export function applyConfig(data) {
  if (!data) return;
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("LOCATION")) document.getElementById("llm-location").value = data.LOCATION;
  if (has("LOCATION_MODEL")) document.getElementById("llm-model").value = data.LOCATION_MODEL;
  for (const r of PATH_ROWS) if (has(r.key)) setModelPath(r.id, data[r.key]);
  if (has("STOCK_MODE")) setRadio("llm-stock", truthy(data.STOCK_MODE));
  if (has("MTP_ENABLED")) setMtpEnabled(truthy(data.MTP_ENABLED));
  if (has("SWA_FULL")) setRadio("llm-swa", truthy(data.SWA_FULL));

  for (const f of PARAM_NUMS.concat(SAMPLING_NUMS)) {
    if (has(f.key)) document.getElementById(`llm-${f.id}`).value = String(data[f.key]);
  }
  if (has("CPU_THREADS")) setSelect("llm-threads", data.CPU_THREADS);
  if (has("CACHE_QUANT")) setSelect("llm-cache-quant", data.CACHE_QUANT);

  gpu.applyGpuConfig(data);
}

export function collectConfig() {
  const nums = {};
  for (const f of PARAM_NUMS.concat(SAMPLING_NUMS)) {
    // 빈 칸은 .ui 기본값으로 — 스핀박스는 값이 비는 상태가 없었다
    const v = parseFloat(document.getElementById(`llm-${f.id}`).value);
    const n = Number.isFinite(v) ? v : f.def;
    nums[f.key] = f.int ? Math.trunc(n) : n;
  }
  const gpuCfg = gpu.collectGpuSettings();

  return {
    LOCATION: document.getElementById("llm-location").value,
    LOCATION_MODEL: document.getElementById("llm-model").value,
    MMPROJ_PATH: getModelPath("mmproj"),
    LORA_PATH: getModelPath("lora"),
    STOCK_MODE: getRadio("llm-stock"),
    MTP_PATH: getModelPath("mtp"),
    MTP_ENABLED: getRadio("llm-mtp"),
    SWA_FULL: getRadio("llm-swa"),
    CONTEXT: nums.CONTEXT,
    CPU_THREADS: parseInt(document.getElementById("llm-threads").value, 10) || 0,
    GPU_INDEX: gpuCfg.GPU_INDEX,
    GPU_SPLIT: gpuCfg.GPU_SPLIT,
    CACHE_QUANT: document.getElementById("llm-cache-quant").value,
    GPU_LAYERS: nums.GPU_LAYERS,
    LLM_TEMPERATURE: nums.LLM_TEMPERATURE,
    LLM_TOP_K: nums.LLM_TOP_K,
    LLM_TOP_P: nums.LLM_TOP_P,
    LLM_MIN_P: nums.LLM_MIN_P,
    LLM_REPETITION_PENALTY: nums.LLM_REPETITION_PENALTY,
    LLM_PRESENCE_PENALTY: nums.LLM_PRESENCE_PENALTY,
    LLM_FREQUENCY_PENALTY: nums.LLM_FREQUENCY_PENALTY,
    GPU_DEVICES: gpuCfg.GPU_DEVICES,
  };
}

// ── 잡동사니 ─────────────────────────────────────────────────────────────────
function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다 (DB에 'F16'처럼 들어와도 항목을 찾도록).
  // 목록에 아예 없는 값은 무시한다 — 기존 findText < 0 분기와 같은 취지.
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
