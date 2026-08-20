// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter.js
// TTS/필터 탭 — TTS 모드·언어·장기기억, TTS/필터 보조 GPU 슬롯 5개.
// 기존 PyQt 위젯(Ui/config_binding.py + Ui/system_controller.py + Ui/gpu_panel.py)의
// 규칙을 1:1로 옮겼다.
//   · TTS 모드 0=끄기 / 1=GPU / 2=CPU  (원본 TTSModeOff/Gpu/CpuButton)
//   · 켜짐(1·2)이면 언어 그룹 활성, GPU 모드(1)일 때만 TTS GPU 슬롯 그룹 활성
//     (_update_tts_ui_state) — 그룹이 잠겨도 라디오 체크 상태는 그대로 보존한다
//   · 필터 GPU 사용(yes)일 때만 필터 GPU 슬롯 그룹 활성 (_sync_filter_gpu_slots)
//   · 보조 GPU 슬롯: 단일 선택 / 선택 없으면 슬롯 0 기본 / 저장은 Vulkan gpu_id
//     (없으면 -1=자동) / 복원은 gpu_id→슬롯, 목록에 없으면 슬롯 0 폴백
//     (gpu_panel.setup_aux_gpu_slots · collect_aux_gpu_selection · apply_aux_gpu_selection)
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · RAG 테스트 → POST /api/rag/test — ddgs 웹 검색 1회 실행 (검색 차단 진단,
//     2026-08-07 SQL 탭에서 이사 — 기능 진단이라 이 탭이 소속에 맞다)
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { usageText } from "../gpu_util.js";
import { pickFile } from "../filepicker.js";
import { basename, dirOf } from "./llm/model_paths.js";
import { appendLog } from "./monitoring.js";

const GPU_SLOTS = 5;            // .ui 위젯 5세트와 같은 의도된 상한 (LLM 탭과 동일)

// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20)
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];

// 참조 음성 대사 언어 — 기본은 서버(/api/tts/ref-audio/defaults의 langs)로 덮인다
let PROMPT_LANGS = ["ko", "ja", "en", "zh"];
// 감정별 참조 음성 기본값 — key → {label, path, text, lang}. 서버에서 1회 받는다.
let refDefaults = {};
let refKeys = ["neutral", "happy", "sad", "angry", "surprise"];   // 서버 응답 순서로 덮인다

// TTS 모드 라디오 — 라벨은 원본 .ui 문구, value는 저장되는 TTS_MODE 값
const TTS_MODES = [
  { value: "1", label: "GPU 모드" },
  { value: "2", label: "CPU 모드" },
  { value: "0", label: "아니오", checked: true },   // .ui 기본 체크 = 끄기
];

// 보조 GPU 슬롯 그룹 — 원본 prefix(TtsGpu/FilterGpu)와 1:1
const AUX_TTS = "tts";
const AUX_FILTER = "filter";

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let gpuError = "";
let everHadGpu = false;         // 한 번이라도 GPU를 본 적이 있는가 (슬롯 재구성 가드)

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = (state && state.gpu && state.gpu.error) || "";
  everHadGpu = gpuList.length > 0;

  document.getElementById("tab-ttsfilter").innerHTML = `
    <div class="card">
      <div class="row"><h3>TTS</h3></div>
      <div class="row">
        <fieldset><legend>TTS 사용</legend>
          ${TTS_MODES.map((m) => radioHtml("tf-mode", m.label, m.value, m.checked)).join("")}
        </fieldset>
        <fieldset><legend>장기기억(요약)</legend>
          ${radioHtml("tf-memory", "네", "yes", true)}
          ${radioHtml("tf-memory", "아니오", "no", false)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-lang-group" class="grow" disabled><legend>언어 설정</legend>
          <div class="field"><label>언어</label>
            <select id="tf-language">${optionsHtml(LANGUAGES)}</select></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-ref-group" class="grow"><legend>감정별 참조 음성 (원샷 클로닝)</legend>
          <div class="row">
            <span class="muted grow">감정마다 참조 .wav(PCM 권장, 3~10초)와 그 음성의 대사·언어를 지정합니다. 비워 두면 내장 기본 음성을 씁니다.</span>
            <button id="tf-ref-reset-all">전부 기본값</button>
          </div>
          <div id="tf-ref-rows"></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-tts-gpu-group" class="grow" disabled><legend>TTS GPU 선택</legend>
          ${auxSlotsHtml(AUX_TTS)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>감정분석·검색분류</h3>
      <div class="row">
        <fieldset><legend>GPU 사용</legend>
          ${radioHtml("tf-filter-use", "GPU 사용", "yes", false)}
          ${radioHtml("tf-filter-use", "CPU 모드", "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-filter-gpu-group" class="grow" disabled><legend>GPU 선택</legend>
          ${auxSlotsHtml(AUX_FILTER)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>RAG (웹 검색 진단)</h3>
      <div class="row">
        <button id="tf-rag-test">RAG 테스트</button>
        <span id="tf-rag-result" class="muted">결과 : (버튼을 누르면 ddgs 웹 검색을 1회 실행합니다)</span>
      </div>
    </div>`;

  renderRefRows();
  document.getElementById("tf-ref-reset-all").addEventListener("click", () => {
    refKeys.forEach((k) => resetRefRow(k));
  });
  loadRefDefaults();          // 비동기 — 도착하면 '기본' 행을 채운다

  renderAuxSlots(AUX_TTS);
  renderAuxSlots(AUX_FILTER);

  radios("tf-mode").forEach((r) => r.addEventListener("change", updateTtsUiState));
  radios("tf-filter-use").forEach((r) => r.addEventListener("change", syncFilterGpuSlots));
  document.getElementById("tf-rag-test").addEventListener("click", onRagTest);

  // .ui 기본 체크(끄기 / CPU 모드)에 맞춰 종속 그룹 상태를 명시적으로 세워 출발한다
  // — 라디오가 이미 그 값이면 change 이벤트가 오지 않기 때문이다.
  updateTtsUiState();
  syncFilterGpuSlots();

  on("gpu", onGpuTick);
}

// ── RAG 진단 ─────────────────────────────────────────────────────────────────
// ddgs 웹 검색 1회를 실제로 실행해 검색 차단 환경(방화벽·네트워크)을 진단한다.
// 첫 실행은 ddgs 지연 import 때문에 몇 초 걸릴 수 있다 (서버가 20초 타임아웃 보유).
async function onRagTest() {
  const button = document.getElementById("tf-rag-test");
  const result = document.getElementById("tf-rag-result");
  button.disabled = true;
  result.textContent = "결과 : 검색 중... (첫 실행은 몇 초 걸립니다)";
  result.className = "muted";
  try {
    const out = await api.post("/api/rag/test");
    if (out && out.ok) {
      result.textContent =
        `결과 : OK — ${out.count}건, ${out.elapsed_ms}ms (첫 결과: ${out.first_title})`;
      result.className = "log-success";
    } else {
      result.textContent = `결과 : FAIL — ${(out && out.error) || "알 수 없는 오류"}`;
      result.className = "log-error";
    }
  } catch (err) {
    result.textContent = `결과 : FAIL — ${err.message}`;
    result.className = "log-error";
  } finally {
    button.disabled = false;
  }
}

function auxSlotsHtml(prefix) {
  let html = "";
  for (let i = 0; i < GPU_SLOTS; i++) {
    html += `
          <div class="row">
            <img id="tf-${prefix}-img-${i}" src="img/gpu.png" alt="" width="26" height="26"
                 style="object-fit:contain">
            <span id="tf-${prefix}-label-${i}" class="grow"></span>
            <label><input type="radio" name="tf-${prefix}-gpu" value="${i}"> 사용</label>
            <span id="tf-${prefix}-pct-${i}" class="muted"
                  style="min-width:200px;text-align:right">N/A</span>
          </div>`;
  }
  return html;
}

function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

function optionsHtml(values) {
  return values.map((v) => `<option value="${v}">${v}</option>`).join("");
}

// ── TTS 종속 위젯 활성화 (_update_tts_ui_state 줄 204~221) ───────────────────
// TTS가 켜져(GPU/CPU) 있으면 언어 그룹을, GPU 모드일 때만 TTS GPU 슬롯 그룹을 연다.
// 설정 로드(applyConfig)는 필터 설정도 함께 받으므로 TTS가 꺼져도 잠그지 않는다.
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-lang-group").disabled = !on;
  // 참조 음성 그룹은 TTS 모드와 무관하게 열어 둔다 — 저장(PUT)이 깨진 경로를 400으로 막으므로
  // TTS가 꺼진 상태에서도 [기본값]으로 행을 되돌릴 수 있어야 한다 (리뷰 2026-08-20).
  document.getElementById("tf-tts-gpu-group").disabled = mode !== 1;
}

// 필터 GPU 사용 여부 → GPU 선택 슬롯 그룹 (_sync_filter_gpu_slots 줄 223~229)
function syncFilterGpuSlots() {
  document.getElementById("tf-filter-gpu-group").disabled = !getRadio("tf-filter-use");
}

function currentTtsMode() {
  const hit = radios("tf-mode").find((r) => r.checked);
  return hit ? parseInt(hit.value, 10) : 0;
}

function setTtsMode(mode) {
  const target = radios("tf-mode").find((r) => r.value === String(mode));
  if (target) target.checked = true;
}

// ── 감정별 참조 음성 (원샷) ──────────────────────────────────────────────────
// 행 상태는 row.dataset.custom("1"=사용자 지정 / ""=기본). 기본 행은 기본값을 회색으로
// 보여 주고 [기본값] 버튼이 잠긴다. 저장은 사용자 지정 행만 TTS_REF_AUDIO_OVERRIDES로.
// 경로·대사·라벨은 서버 문자열이므로 innerHTML에 섞지 않고 value/textContent로만 넣는다.
function refRowHtml(key) {
  return `
          <div class="row tf-ref-row" data-key="${key}">
            <span id="tf-ref-label-${key}" style="min-width:40px"></span>
            <input type="text" id="tf-ref-path-${key}" class="grow" readonly placeholder="(.wav 파일)">
            <button id="tf-ref-browse-${key}">찾기</button>
            <input type="text" id="tf-ref-text-${key}" class="grow" placeholder="참조 음성의 대사">
            <select id="tf-ref-lang-${key}">${optionsHtml(PROMPT_LANGS)}</select>
            <span id="tf-ref-badge-${key}" class="muted">기본</span>
            <button id="tf-ref-reset-${key}" disabled>기본값</button>
            <span id="tf-ref-warn-${key}" class="log-warning"></span>
          </div>`;
}

function renderRefRows() {
  const host = document.getElementById("tf-ref-rows");
  host.innerHTML = refKeys.map(refRowHtml).join("");     // key는 화이트리스트 상수뿐
  for (const key of refKeys) {
    document.getElementById(`tf-ref-label-${key}`).textContent = refLabel(key);
    document.getElementById(`tf-ref-browse-${key}`).addEventListener("click", () => onRefBrowse(key));
    document.getElementById(`tf-ref-reset-${key}`).addEventListener("click", () => resetRefRow(key));
    document.getElementById(`tf-ref-text-${key}`).addEventListener("input", () => markRefCustom(key));
    document.getElementById(`tf-ref-lang-${key}`).addEventListener("change", () => markRefCustom(key));
    setRefRow(key, refDefaults[key] || {}, false);
  }
}

function refLabel(key) {
  const d = refDefaults[key];
  return (d && d.label) || key;
}

// 서버에서 기본값 1회 수신 — 이미 사용자 지정인 행은 건드리지 않고 기본 행만 채운다.
async function loadRefDefaults() {
  let out;
  try {
    out = await api.get("/api/tts/ref-audio/defaults");
  } catch (err) {
    appendLog({ channel: "system", css: "log-warning",
                message: `참조 음성 기본값을 불러오지 못했습니다: ${err.message}` });
    for (const key of refKeys) {                 // 행은 그대로, 기본값 칸은 비운 채 사유만
      const el = document.getElementById(`tf-ref-warn-${key}`);
      if (el) el.textContent = "기본값을 불러오지 못했습니다";
    }
    return;
  }
  const emotions = (out && out.emotions) || [];
  if (out && Array.isArray(out.langs) && out.langs.length) PROMPT_LANGS = out.langs.map(String);
  if (emotions.length) {
    refKeys = emotions.map((e) => e.key);
    refDefaults = {};
    for (const e of emotions) refDefaults[e.key] = e;
  }
  // 키 순서/언어 목록이 바뀌었을 수 있으므로 다시 그리되, 사용자 지정 행은 값 보존
  const keep = collectRefOverrides();
  renderRefRows();
  applyRefOverrides(keep);
}

function refRow(key) {
  return document.querySelector(`.tf-ref-row[data-key="${key}"]`);
}

function setRefRow(key, item, custom) {
  const row = refRow(key);
  if (!row) return;
  const path = item.path ? String(item.path) : "";
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = path;
  pathEl.value = path ? basename(path) : "";
  pathEl.title = path;
  document.getElementById(`tf-ref-text-${key}`).value = item.text ? String(item.text) : "";
  setSelect(`tf-ref-lang-${key}`, item.lang || "ko");
  row.dataset.custom = custom ? "1" : "";
  pathEl.classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-text-${key}`).classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-badge-${key}`).textContent = custom ? "사용자" : "기본";
  document.getElementById(`tf-ref-reset-${key}`).disabled = !custom;
  document.getElementById(`tf-ref-warn-${key}`).textContent = "";
}

function markRefCustom(key) {
  const row = refRow(key);
  if (!row || row.dataset.custom === "1") return;
  row.dataset.custom = "1";
  document.getElementById(`tf-ref-path-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-text-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-badge-${key}`).textContent = "사용자";
  document.getElementById(`tf-ref-reset-${key}`).disabled = false;
}

function resetRefRow(key) {
  setRefRow(key, refDefaults[key] || {}, false);
}

async function onRefBrowse(key) {
  const cur = document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "";
  const picked = await pickFile({ exts: [".wav"], start: cur ? dirOf(cur) : "" });
  if (!picked) return;
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = picked;
  pathEl.value = basename(picked);
  pathEl.title = picked;
  markRefCustom(key);
}

// 사용자 지정 행만 모은다 — 없으면 {} (= 서버의 덮어쓰기 전부 삭제)
function collectRefOverrides() {
  const out = {};
  for (const key of refKeys) {
    const row = refRow(key);
    if (!row || row.dataset.custom !== "1") continue;
    out[key] = {
      path: document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "",
      text: document.getElementById(`tf-ref-text-${key}`).value,
      lang: document.getElementById(`tf-ref-lang-${key}`).value,
    };
  }
  return out;
}

function applyRefOverrides(overrides) {
  const dict = (overrides && typeof overrides === "object") ? overrides : {};
  for (const key of refKeys) {
    const item = dict[key];
    if (item && typeof item === "object") setRefRow(key, item, true);
    else setRefRow(key, refDefaults[key] || {}, false);
  }
}

// 저장 응답의 경고/거부 사유를 "참조 음성[감정키]: ..." 형식에서 감정키로 찾아 행 옆에 표시한다.
// 거부(400)는 여러 사유가 " / "로 이어져 오므로 쪼개서 각 행에 나눠 붙인다.
function showRefWarnings(warnings) {
  for (const key of refKeys) {
    const el = document.getElementById(`tf-ref-warn-${key}`);
    if (el) el.textContent = "";
  }
  const re = /참조 음성\[([a-z]+)\]:\s*([^/]*)/g;
  for (const w of warnings || []) {
    let m;
    while ((m = re.exec(String(w))) !== null) {
      const el = document.getElementById(`tf-ref-warn-${m[1]}`);
      if (!el) continue;
      const msg = m[2].trim();
      el.textContent = el.textContent ? `${el.textContent} · ${msg}` : msg;
    }
  }
}

// ── 보조 GPU 슬롯 ────────────────────────────────────────────────────────────
// gpu_panel.setup_aux_gpu_slots 줄 231~275 — 빈 슬롯은 흑백/비활성, 선택이 하나도
// 없으면 첫 슬롯을 기본 선택한다. 이미 켜진 선택은 건드리지 않는다.
function renderAuxSlots(prefix) {
  let anyChecked = false;

  for (let i = 0; i < GPU_SLOTS; i++) {
    const info = gpuList[i];
    const exists = Boolean(info);
    const img = document.getElementById(`tf-${prefix}-img-${i}`);
    const label = document.getElementById(`tf-${prefix}-label-${i}`);
    const radio = auxRadio(prefix, i);

    img.style.filter = exists ? "" : "grayscale(1) brightness(.55)";   // 빈 슬롯은 흑백
    label.textContent = exists ? `${info.gpu_name} (${info.gpu_total}MB)` : "No GPU";
    label.title = "";
    label.classList.toggle("muted", !exists);

    radio.disabled = !exists;
    if (!exists) radio.checked = false;
    else if (radio.checked) anyChecked = true;
  }

  const first = auxRadio(prefix, 0);
  if (!anyChecked && first && !first.disabled) first.checked = true;

  // 목록이 비었을 때 'GPU 없음'과 'Vulkan 조회 실패'를 구분할 수 있게 사유를 노출한다
  if (!gpuList.length && gpuError) applyGpuErrorLabel(prefix, gpuError);
}

// 슬롯 0 라벨에만 조회 실패 사유를 표시/해제한다. 슬롯 전체를 다시 그리지 않는
// 이유는 renderAuxSlots가 라디오 선택을 기본값(슬롯 0)으로 되돌리기 때문이다.
function applyGpuErrorLabel(prefix, err) {
  const label = document.getElementById(`tf-${prefix}-label-0`);
  if (!label) return;
  if (err) {
    label.textContent = "GPU 감지 실패";
    label.title = err;
    return;
  }
  const info = gpuList[0];
  label.textContent = info ? `${info.gpu_name} (${info.gpu_total}MB)` : "No GPU";
  label.title = "";
}

function auxRadio(prefix, slot) {
  return document.querySelector(`input[name="tf-${prefix}-gpu"][value="${slot}"]`);
}

// 선택된 슬롯의 Vulkan gpu_id. 선택/GPU 없음은 -1(자동).
// 그룹이 비활성(모드 꺼짐)이어도 마지막 선택을 그대로 돌려준다 — 라디오의 체크 상태는
// 부모 그룹의 활성/비활성과 무관하게 유지된다 (collect_aux_gpu_selection 줄 277~287).
function collectAuxGpu(prefix) {
  for (let slot = 0; slot < gpuList.length && slot < GPU_SLOTS; slot++) {
    const radio = auxRadio(prefix, slot);
    if (radio && radio.checked) return Number(gpuList[slot].gpu_id);
  }
  return -1;
}

// 저장된 gpu_id를 슬롯 라디오에 반영. 목록에 없으면 슬롯 0 폴백.
// 그룹이 비활성 상태로 로드되는 중이어도 복원되어야 하므로 disabled 가드는 두지 않는다
// (apply_aux_gpu_selection 줄 289~300).
function applyAuxGpu(prefix, gpuIndex) {
  let targetSlot = 0;
  for (let slot = 0; slot < gpuList.length && slot < GPU_SLOTS; slot++) {
    if (Number(gpuList[slot].gpu_id) === Number(gpuIndex)) { targetSlot = slot; break; }
  }
  const radio = auxRadio(prefix, targetSlot);
  if (radio) radio.checked = true;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신 (LLM 탭과 같은 형식)
function onGpuTick(payload) {
  const list = (payload && payload.list) || [];
  const err = (payload && payload.error) || "";
  // 조회 실패 틱: 빈 목록을 반영하면 collectAuxGpu가 -1(자동)로 떨어져 사용자의
  // GPU 지정이 사라진다 — 상태는 그대로 두고 사유만 알린다 (LLM 탭과 같은 규칙).
  if (err) {
    gpuError = err;
    applyGpuErrorLabel(AUX_TTS, err);
    applyGpuErrorLabel(AUX_FILTER, err);
    return;
  }
  // 기동 직후 Vulkan 일시 실패로 목록이 비어 있었다면 감지되는 즉시 슬롯을 재구성한다.
  // 한 번이라도 목록을 구성한 뒤에는 다시 구성하지 않는다 — 조회가 한 틱 비었다가
  // 돌아왔다는 이유로 사용자의 GPU 선택을 리셋하면 안 된다 (LLM 탭과 같은 스티키 가드).
  gpuList = list;
  if (gpuError) {
    gpuError = "";
    applyGpuErrorLabel(AUX_TTS, "");     // 복구 — 슬롯 0 라벨 원복
    applyGpuErrorLabel(AUX_FILTER, "");
  }
  if (!everHadGpu && list.length) {
    everHadGpu = true;
    renderAuxSlots(AUX_TTS);
    renderAuxSlots(AUX_FILTER);
  }

  for (const prefix of [AUX_TTS, AUX_FILTER]) {
    for (let i = 0; i < GPU_SLOTS; i++) {
      const el = document.getElementById(`tf-${prefix}-pct-${i}`);
      if (el) el.textContent = usageText(list[i]);
    }
  }
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
export function applyConfig(data) {
  if (!data) return;
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("TTS_LANGUAGE")) setSelect("tf-language", data.TTS_LANGUAGE);
  if (has("MEMORY_SUMMARY_ENABLE")) setRadio("tf-memory", truthy(data.MEMORY_SUMMARY_ENABLE));
  if (has("TTS_MODE")) setTtsMode(parseInt(data.TTS_MODE, 10) || 0);
  if (has("TTS_GPU_INDEX")) applyAuxGpu(AUX_TTS, parseInt(data.TTS_GPU_INDEX, 10));
  if (has("FILTER_USE_GPU")) setRadio("tf-filter-use", truthy(data.FILTER_USE_GPU));
  if (has("FILTER_GPU_INDEX")) applyAuxGpu(AUX_FILTER, parseInt(data.FILTER_GPU_INDEX, 10));
  if (has("TTS_REF_AUDIO_OVERRIDES")) applyRefOverrides(data.TTS_REF_AUDIO_OVERRIDES);

  // 로드 값이 .ui 기본 체크와 같으면 change 이벤트가 오지 않아 종속 그룹이 어긋난다
  // — 원본이 _sync_tts_ui를 항상 부르는 것과 같은 이유로 여기서 명시 동기화한다.
  updateTtsUiState();
  syncFilterGpuSlots();
}

export function collectConfig() {
  return {
    TTS_LANGUAGE: document.getElementById("tf-language").value,
    MEMORY_SUMMARY_ENABLE: getRadio("tf-memory"),
    TTS_MODE: currentTtsMode(),
    TTS_GPU_INDEX: collectAuxGpu(AUX_TTS),
    FILTER_USE_GPU: getRadio("tf-filter-use"),
    FILTER_GPU_INDEX: collectAuxGpu(AUX_FILTER),
    TTS_REF_AUDIO_OVERRIDES: collectRefOverrides(),
  };
}

// 저장 결과 훅 (main.js) — 성공이면 warnings, 거부/실패면 error 문자열이 온다.
// 둘 다 "참조 음성[감정키]: 사유" 조각을 행 옆에 표시한다 (이전 저장의 경고는 지운다).
export function onSaved(result) {
  const items = [...((result && result.warnings) || [])];
  if (result && result.error) items.push(String(result.error));
  showRefWarnings(items);
}

// ── 잡동사니 ─────────────────────────────────────────────────────────────────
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

function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다. 목록에 없는 값은 무시한다 (findText < 0 분기와 같은 취지).
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

// DB는 tinyint(0/1), config.json은 bool/문자열로 올 수 있다 — 둘 다 받는다
function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
