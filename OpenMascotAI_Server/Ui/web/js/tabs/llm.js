// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm.js
// LLM 탭 — 모델 지정(모델·LoRA 드롭다운, MTP·SWA 라디오), 파라미터, 샘플링, GPU 슬롯 5개.
//   · 모델 지정은 Models/LLM/ 폴더 드롭다운(llm/model_select.js) — 찾기/자동 선택/해제 없음(2026-09-02)
//   · 순정 모드 라디오는 LoRA "(없음)"으로 흡수됐다
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · 실행 백엔드(BACKEND: 자동·Vulkan·CUDA)·다중 GPU 분할 방식(SPLIT_MODE: 레이어·행)
//     드롭다운은 GPU 카드에 있다 — 행 분할은 CUDA + GPU 2장 이상에서만 활성이고,
//     실행 중인 백엔드는 ws "status"의 llm_backend로 GPU 카드 머리에 표시한다
//     (스펙 2026-09-07 §5-2)
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · 프로바이더 모드(LLM_PROVIDER_MODE: local·api, 스펙 2026-09-10 §7-2) — 로컬 화면(#llm-local-view)과
//     API 화면(#llm-api-view, llm/api_view.js)이 둘 다 DOM에 있고 하나만 보인다. 모드 값은 숨은
//     #llm-provider-mode에 있으며 collectConfig는 양쪽 키를 항상 낸다(샘플링 4종만 보이는 화면 값).
//     화면 전환(setProviderMode)은 모니터링 토글·설정 로드가 부르고, 저장은 main.js의 적용 흐름.
//   · 예상 VRAM(스펙 2026-09-10 4차 §3-4) — GPU 카드 슬롯마다 "예상 N / M GB (LLM · TTS · 감정 · ASR)" 줄.
//     main.js가 setConfigCollector(collectAll)로 주입한 전체 폼 수집 함수로 POST /api/llm/vram-estimate를
//     0.5초 디바운스 조회한다(다른 탭의 TTS·ASR 값도 계산에 들어간다). 트리거 = 이 탭의 input/change·
//     탭 표시(oma:tab-shown)·저사양 프리셋 적용(oma:apply-low-vram-preset)·원래대로 적용(oma:apply-vram-restore)·
//     GPU 목록 변경·설정 로드. 폴링 없음.
// GPU 슬롯 로직은 llm/gpu.js에 있다.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import * as gpu from "./llm/gpu.js";
import * as modelSelect from "./llm/model_select.js";
import * as apiView from "./llm/api_view.js";
import { appendLog } from "./monitoring.js";
import { t, tErr, tMeta, tMsg } from "../i18n.js";

// 숫자 입력 — min/max/step/def는 Ui/untitled.ui의 해당 스핀박스 속성 그대로다
// (명시되지 않은 속성은 Qt 기본값: QSpinBox min 0, QDoubleSpinBox min 0·max 99.99).
// 신규 설치(config.json 없음)에서 첫 [설정 적용]이 Qt판과 같은 값을 저장해야 한다.
// 예외: CONTEXT의 def는 Qt판(1024)이 아니라 서버 코드 기본값(server_config.LLM.CONTEXT =
// serverSettings.context_length DDL DEFAULT = 13312)을 따른다 — 자비스 도구 카탈로그가
// 프롬프트에서 8천 토큰 가까이 먹어 1024로는 대화가 성립하지 않는다(2026-08-27).
const PARAM_NUMS = [
  { key: "CONTEXT", id: "context", label: "컨텍스트", min: 0, max: 128000, step: 1, def: 13312, int: true }, // loc-key
  { key: "GPU_LAYERS", id: "gpu-layers", label: "GPU 레이어", min: -1, max: 999, step: 1, def: -1, int: true }, // loc-key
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

// ── 실행 백엔드 상태 (스펙 2026-09-07 §5-2) ──────────────────────────────────
// OS 게이트만 본다 — 이 OS에서 CUDA 프리빌드를 쓸 수 있는가(Windows).
// GPU·드라이버 자격은 /api/state.cuda_availability가 따로 판정한다(라이브러리 탭 행 제목).
let cudaSupported = false;      // /api/state.cuda_supported
let installedBuilds = {};       // /api/state.llama_installed_builds — {vulkan, cuda, cuda_version}

// 사용자 안내는 모니터링 탭의 System 로그창에 남긴다 (llm/gpu.js의 log와 같은 래퍼)
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

// ── 예상 VRAM(스펙 2026-09-10 4차 §3-4) ─────────────────────────────────────
// main.js가 주입한 전체 폼 수집 함수(collectAll)로 /api/llm/vram-estimate를 0.5초 디바운스 조회한다.
// 탭 모듈은 main.js를 import하지 않으므로(순환 금지) 수집 함수는 주입받는다. 응답 순번(estimateSeq)은
// 3차 사용량 카드(monitoring.js refreshUsage)와 같은 패턴 — 늦게 온 옛 응답이 새 줄을 덮지 않게 한다.
const ESTIMATE_DEBOUNCE_MS = 500;
let collectAllConfig = null;
let estimateTimer = null;
let estimateSeq = 0;

export function setConfigCollector(fn) { collectAllConfig = fn; scheduleEstimate(); }

function scheduleEstimate() {
  if (!collectAllConfig) return;
  clearTimeout(estimateTimer);
  estimateTimer = setTimeout(refreshEstimate, ESTIMATE_DEBOUNCE_MS);
}

async function refreshEstimate() {
  if (!collectAllConfig) return;
  const seq = ++estimateSeq;
  let data;
  try {
    data = await api.post("/api/llm/vram-estimate", collectAllConfig());
  } catch (err) {
    if (seq !== estimateSeq) return;
    gpu.renderEstimate(null);        // 조회 실패 — 줄을 비운다(추정은 곁가지, 카드를 깨지 않는다)
    setEstimateNotes([t("예상 VRAM 조회 실패: {0}", tErr(err))]);     // 이미 번역된 문장
    return;
  }
  if (seq !== estimateSeq) return;   // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  gpu.renderEstimate(data);
  // 서버 notes는 한국어 문장, notes_i18n은 같은 순서의 {tpl, args}(값이 끼는 문장도 번역) — 없으면 원문으로 번역
  const notes = (data && data.notes) || [];
  const metas = (data && data.notes_i18n) || [];
  setEstimateNotes(notes.map((n, i) => (metas[i] ? tMeta(metas[i]) : t(n))));
}

function setEstimateNotes(texts) {
  const el = document.getElementById("llm-gpu-est-notes");
  if (el) el.textContent = texts.join(" · ");
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(state) {
  gpu.initGpuState(state);
  const cpuCount = (state && state.cpu_count) || 1;

  document.getElementById("tab-llm").innerHTML = `
    <input type="hidden" id="llm-provider-mode" value="local">
    <div id="llm-local-view">
    <div class="card">
      <div class="row"><h3>${t("모델 지정")}</h3></div>
      ${modelSelect.html(radioHtml)}
        <fieldset title="${t("요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.")}">
          <legend>${t("SWA 전체 캐시 (--swa-full)")}</legend>
          ${radioHtml("llm-swa", t("예"), "yes", false)}
          ${radioHtml("llm-swa", t("아니오"), "no", true)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("파라미터")}</h3>
      <div class="row">
        ${numFieldHtml(PARAM_NUMS[0])}
        <div class="field"><label>${t("CPU 스레드")}</label>
          <select id="llm-threads">${optionsHtml(threadOptions(cpuCount))}</select></div>
        <div class="field"><label>${t("캐시 양자화")}</label>
          <select id="llm-cache-quant">${optionsHtml(CACHE_QUANTS)}</select></div>
        ${numFieldHtml(PARAM_NUMS[1])}
      </div>
    </div>

    <div class="card">
      <h3>${t("샘플링")}</h3>
      <div class="row">${SAMPLING_NUMS.map(numFieldHtml).join("")}</div>
    </div>

    <div class="card">
      <div class="row"><h3>GPU</h3>
        <span id="llm-backend-active" class="muted"></span></div>
      <div class="row">
        <div class="field" title="${t("자동: 선택 GPU가 전부 NVIDIA이고 llama.cpp (CUDA)가 설치돼 있으면 CUDA, 아니면 Vulkan. CUDA 기동에 실패하면 자동 모드에서만 Vulkan으로 한 번 재시도합니다.")}">
          <label>${t("실행 백엔드")}</label>
          <select id="llm-backend">
            <option value="auto">${t("자동")}</option>
            <option value="vulkan">Vulkan</option>
            <option value="cuda">CUDA</option>
          </select></div>
        <div class="field" title="${t("행 분할(텐서 병렬)은 CUDA + GPU 2장 이상에서만. PCIe 환경에서는 프롬프트 처리는 빨라지고 토큰 생성은 느려질 수 있습니다.")}">
          <label>${t("다중 GPU 분할 방식")}</label>
          <select id="llm-split-mode">
            <option value="layer">${t("레이어 분할")}</option>
            <option value="row">${t("행 분할(텐서 병렬)")}</option>
          </select></div>
        <span id="llm-backend-note" class="muted"></span>
      </div>
      <div id="llm-gpu-slots"></div>
      <div id="llm-gpu-est-notes" class="muted"></div>
      <div class="muted">${t("가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다.")}</div>
    </div>
    </div>
    <div id="llm-api-view" hidden>${apiView.html()}</div>`;

  modelSelect.wire();
  apiView.wire();                        // 비동기 — 프리셋 목록이 오면 보류한 프리셋을 적용한다
  gpu.renderGpuSlots();
  modelSelect.refresh();                 // 비동기 — applyConfig가 먼저 오면 model_select가 보류했다 적용한다

  on("gpu", gpu.onGpuTick);
  on("download_progress", onDownloadProgress);

  cudaSupported = Boolean(state && state.cuda_supported);
  installedBuilds = (state && state.llama_installed_builds) || {};
  const backendSel = document.getElementById("llm-backend");
  const cudaOpt = backendSel.querySelector('option[value="cuda"]');
  if (!cudaSupported) { cudaOpt.disabled = true; cudaOpt.title = t("이 OS는 Vulkan만 지원"); }
  backendSel.addEventListener("change", updateBackendControls);
  gpu.onSelectionChanged(updateBackendControls);
  on("status", (s) => applyBackendStatus(s));
  applyBackendStatus(state && state.status);
  updateBackendControls();

  // 예상 VRAM 트리거(§3-4) — 이 탭의 폼 변경(합성 이벤트 포함: 프리셋 적용이 값을 바꾸고 input을 쏜다),
  // 탭 표시(다른 탭의 TTS·ASR 값이 바뀌었을 수 있다), 저사양 프리셋 적용(dryRun은 미리보기라 제외),
  // GPU 목록 서명 변경. 첫 조회는 main.js의 setConfigCollector가 잡는다.
  // API 키 입력칸(#api-key)은 예상 VRAM과 무관하고 글자마다 input이 오므로 제외(키 입력마다 POST 방지).
  const tab = document.getElementById("tab-llm");
  const onFormChange = (e) => {
    if (e.target && e.target.id === "api-key") return;
    scheduleEstimate();
  };
  tab.addEventListener("input", onFormChange);
  tab.addEventListener("change", onFormChange);
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "llm") scheduleEstimate();
  });
  // 저사양·원래대로(4차 §2·§2-4) — dryRun 프로브는 폼을 바꾸지 않으므로 실제 적용에만 재조회한다.
  for (const name of ["oma:apply-low-vram-preset", "oma:apply-vram-restore"]) {
    window.addEventListener(name, (e) => {
      if (!e.detail || !e.detail.dryRun) scheduleEstimate();
    });
  }
  gpu.onListChanged(scheduleEstimate);
}

// ws "download_progress" — 모델 목록과 CUDA 설치 상태를 한 핸들러에서 갱신한다
function onDownloadProgress(p) {
  if (!p) return;
  // 어떤 다운로드든 끝나면 폴더 내용이 바뀌었을 수 있다(모델·LoRA) — 목록 재조회
  if (p.done) modelSelect.refresh();
  // CUDA 빌드가 실제로 설치된 뒤에야 안내문이 바뀐다 — library.js와 같은 판정식을 쓴다
  if (p.key === "LlamaCppCuda" && p.done
      && typeof p.status_text === "string" && p.status_text.includes("설치 완료")) { // loc-ignore — 서버 원문 비교
    refreshInstalledBuilds();
  }
}

// 백엔드·분할 드롭다운의 활성 상태와 안내문을 현재 선택으로 다시 계산한다 (스펙 2026-09-07 §5-2)
function updateBackendControls() {
  const backend = document.getElementById("llm-backend").value;
  const split = document.getElementById("llm-split-mode");
  const note = document.getElementById("llm-backend-note");
  // 자동은 CUDA 빌드가 실제로 설치돼 있어야 CUDA로 간다 — 미설치면 Vulkan으로 떨어지므로
  // 행 분할도 못 쓴다. 강제 cuda는 그대로 두어 아래 "받으세요" 안내가 보이게 한다.
  const cudaLike = backend === "cuda"
    || (backend === "auto" && gpu.allCheckedNvidia() && Boolean(installedBuilds.cuda));
  const count = gpu.checkedGpus().length;
  let reason = "";
  if (backend === "auto" && gpu.allCheckedNvidia() && !installedBuilds.cuda) reason = t("CUDA 미설치");
  else if (!cudaLike) reason = t("Vulkan은 미지원");
  else if (count < 2) reason = t("GPU 2장 이상 필요");
  split.disabled = Boolean(reason);
  split.title = reason;
  if (backend === "cuda" && cudaSupported && !installedBuilds.cuda) {
    note.textContent = t("라이브러리 탭에서 llama.cpp (CUDA)를 받으세요. 재시작 후 반영됩니다");
  } else {
    note.textContent = reason ? t("행 분할: {0}", reason) : "";
  }
}

// 상태 라벨에서 감출 사유 — 비NVIDIA PC·리눅스에서는 이게 정상이라 괄호로 붙이면
// "CUDA를 설치하라"는 안내로 읽힌다. 감출 게 아닌 사유(설정·자동·CUDA 실패로 폴백)는
// 그대로 보인다. 모니터링 탭에도 같은 취지의 규칙이 있다
// (Ui/web/js/tabs/monitoring.js — 탭끼리는 서로 import하지 않으므로 목록은 파일마다 둔다).
const HIDDEN_BACKEND_REASONS = ["CUDA 미설치", "이 OS는 Vulkan만 지원", "선택 GPU 없음"]; // loc-ignore — 서버 사유 원문 접두어 비교

// ws "status" — 실행 중인 백엔드 표시 (LLM이 내려가 있으면 비운다)
function applyBackendStatus(s) {
  const el = document.getElementById("llm-backend-active");
  if (!el) return;
  const b = s && s.llm_backend;
  if (!b || !b.active || s.llm === "stopped" || s.llm === "error") { el.textContent = ""; return; }
  const reason = b.reason || "";
  const hide = !reason || HIDDEN_BACKEND_REASONS.some((r) => reason.startsWith(r));
  el.textContent = t("실행 중: {0}", tMsg(b, "label") + (hide ? "" : " (" + tMsg(b, "reason") + ")"));
}

// 설치 완료 보고 뒤에는 파일시스템을 다시 스캔해야 정확한 설치 상태를 알 수 있다
async function refreshInstalledBuilds() {
  try {
    const st = await api.get("/api/state");
    installedBuilds = (st && st.llama_installed_builds) || {};
    updateBackendControls();
  } catch (err) { log(t("[llama.cpp] 설치 상태 재조회 실패: {0}", tErr(err)), "log-error"); }
}

function numFieldHtml(f) {
  return `<div class="field"><label>${t(f.label)}</label>` +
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
function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}

function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}

function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
export function applyConfig(data) {
  if (!data) return;
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("LLM_PROVIDER_MODE")) setProviderMode(data.LLM_PROVIDER_MODE);
  apiView.apply(data);

  modelSelect.applySelection(data);
  if (has("SWA_FULL")) setRadio("llm-swa", truthy(data.SWA_FULL));

  for (const f of PARAM_NUMS.concat(SAMPLING_NUMS)) {
    if (has(f.key)) document.getElementById(`llm-${f.id}`).value = String(data[f.key]);
  }
  if (has("CPU_THREADS")) setSelect("llm-threads", data.CPU_THREADS);
  if (has("CACHE_QUANT")) setSelect("llm-cache-quant", data.CACHE_QUANT);

  if (has("BACKEND")) setSelect("llm-backend", data.BACKEND);
  if (has("SPLIT_MODE")) setSelect("llm-split-mode", data.SPLIT_MODE);

  gpu.applyGpuConfig(data);
  // 복원된 GPU 선택까지 반영된 뒤에 분할 드롭다운의 활성 상태를 정한다
  updateBackendControls();
  scheduleEstimate();                // 스냅샷 로드 뒤 1회(프로그램 반영은 input/change를 쏘지 않는다)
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

  // 샘플링 4종(temperature·top_p·presence·frequency)은 로컬·API 화면이 같은 DB 컬럼을 쓴다 —
  // 보이는 화면의 값을 보낸다. top_k·min_p·repetition_penalty는 로컬 전용이라 늘 로컬 값.
  const mode = document.getElementById("llm-provider-mode").value;
  const sampling = mode === "api"
    ? { LLM_TOP_K: nums.LLM_TOP_K, LLM_MIN_P: nums.LLM_MIN_P, LLM_REPETITION_PENALTY: nums.LLM_REPETITION_PENALTY,
        ...apiView.collectSampling() }
    : { LLM_TEMPERATURE: nums.LLM_TEMPERATURE, LLM_TOP_K: nums.LLM_TOP_K, LLM_TOP_P: nums.LLM_TOP_P,
        LLM_MIN_P: nums.LLM_MIN_P, LLM_REPETITION_PENALTY: nums.LLM_REPETITION_PENALTY,
        LLM_PRESENCE_PENALTY: nums.LLM_PRESENCE_PENALTY, LLM_FREQUENCY_PENALTY: nums.LLM_FREQUENCY_PENALTY };

  return {
    LLM_PROVIDER_MODE: mode,
    ...apiView.collect(),
    ...modelSelect.collect(),
    SWA_FULL: getRadio("llm-swa"),
    CONTEXT: nums.CONTEXT,
    CPU_THREADS: parseInt(document.getElementById("llm-threads").value, 10) || 0,
    GPU_INDEX: gpuCfg.GPU_INDEX,
    GPU_SPLIT: gpuCfg.GPU_SPLIT,
    CACHE_QUANT: document.getElementById("llm-cache-quant").value,
    BACKEND: document.getElementById("llm-backend").value,
    SPLIT_MODE: document.getElementById("llm-split-mode").value,
    GPU_LAYERS: nums.GPU_LAYERS,
    ...sampling,
    GPU_DEVICES: gpuCfg.GPU_DEVICES,
  };
}

// 저장 성공 시에만 모델 선택 폴백 기준을 옮긴다(model_select.markSaved 참고).
export function onSaved(result) {
  if (result && result.ok) modelSelect.markSaved();
}

// ── 잡동사니 ─────────────────────────────────────────────────────────────────
function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다 (DB에 'F16'처럼 들어와도 항목을 찾도록).
  // 목록에 아예 없는 값은 무시한다 — 기존 findText < 0 분기와 같은 취지.
  // 비활성 항목도 없는 값과 똑같이 무시한다 — 리눅스에 저장된 BACKEND=cuda가
  // 고를 수 없는 항목을 선택한 채로 보이면 안 된다(기본 '자동'이 그대로 남는다).
  const hit = Array.from(sel.options).find((o) => !o.disabled && o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}

// ── 프로바이더 모드 ──────────────────────────────────────────────────────────
// 모니터링 토글·설정 로드가 부른다 — 화면만 바꾼다(저장은 main.js의 적용 흐름).
export function setProviderMode(mode) {
  const m = mode === "api" ? "api" : "local";
  document.getElementById("llm-provider-mode").value = m;
  document.getElementById("llm-local-view").hidden = (m === "api");
  document.getElementById("llm-api-view").hidden = (m !== "api");
  // 다른 탭(모니터링 토글·TTS 탭 안내)이 "폼에서 고른 모드"를 따라가도록 알린다 — 저장이 거부돼
  // 저장 모드와 어긋난 동안에도 화면끼리는 일관되게 보여야 한다(탭끼리는 import하지 않는다).
  window.dispatchEvent(new CustomEvent("oma:provider-mode-view", { detail: { mode: m } }));
  scheduleEstimate();                // API 모드는 LLM 몫이 빠진다(§3-4) — 모드 전환도 폼 변경이다
}

export function providerMode() {
  return document.getElementById("llm-provider-mode").value;
}
