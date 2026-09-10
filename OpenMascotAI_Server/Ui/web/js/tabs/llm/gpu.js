// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/gpu.js
// LLM 탭 — GPU 슬롯 렌더·틱 갱신·설정 수집 (tabs/llm.js에서 분리).
// 슬롯 상태(gpuList/gpuError/everHadGpu)는 이 모듈이 소유하고, llm.js는
// initGpuState(state)로 초기 스냅샷만 넘긴 뒤 공개 함수로만 접근한다.
// 선택이 바뀌면 onSelectionChanged로 등록한 콜백을 부른다 — llm.js가 백엔드·분할
// 드롭다운의 활성 상태를 다시 계산한다(스펙 2026-09-07 §5-2).
// GPU 목록 서명(gpu_id·이름·용량)이 바뀌면 onListChanged 콜백을 부른다 — llm.js가 예상 VRAM을
// 다시 조회한다(스펙 2026-09-10 4차 §3-4). 슬롯별 예상 VRAM 줄(renderEstimate)도 이 모듈이 그린다.
// ──────────────────────────────────────────────────────────────────────────────
import { appendLog } from "../monitoring.js";
import { usageText } from "../../gpu_util.js";

export const GPU_SLOTS = 5;     // .ui 위젯 5세트와 같은 의도된 상한 (가정용 메인보드 기준)

const NVIDIA_VENDOR_ID = 0x10DE;
let selectionListener = null;   // 체크박스 변경 시 llm.js가 드롭다운 활성 상태를 다시 계산한다
let listListener = null;        // GPU 목록 서명이 바뀌면 llm.js가 예상 VRAM을 다시 조회한다

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let gpuError = "";
let everHadGpu = false;         // 한 번이라도 GPU를 본 적이 있는가 (슬롯 재구성 가드)
let listSignature = "";         // gpu_id·이름·용량으로 만든 목록 서명 — 틱마다 오는 같은 목록에는 알리지 않는다

export function onSelectionChanged(fn) { selectionListener = fn; }
export function onListChanged(fn) { listListener = fn; }

function notifySelection() { if (selectionListener) selectionListener(); }

// 사용량(gpu_used)은 매 틱 바뀌므로 서명에서 뺀다 — 예상 VRAM은 목록 구성이 바뀔 때만 다시 계산하면 된다
function signatureOf(list) {
  return list.map((g) => `${g.gpu_id}:${g.gpu_name}:${g.gpu_total}`).join("|");
}

function updateListSignature() {
  const sig = signatureOf(gpuList);
  if (sig === listSignature) return;
  listSignature = sig;
  if (listListener) listListener();
}

// 체크된 GPU의 gpu_info 항목 목록 (슬롯 순서)
export function checkedGpus() {
  const out = [];
  gpuList.forEach((gpu, slot) => {
    const chk = slot < GPU_SLOTS ? document.getElementById(`llm-gpu-chk-${slot}`) : null;
    if (chk && !chk.disabled && chk.checked) out.push(gpu);
  });
  return out;
}

// 체크된 GPU가 1장 이상이고 전부 NVIDIA인가 — 백엔드 자동 판정과 같은 규칙 (backend_select.select_backend)
export function allCheckedNvidia() {
  const list = checkedGpus();
  return list.length > 0 && list.every((g) => Number(g.gpu_vendor_id) === NVIDIA_VENDOR_ID);
}

// 사용자에게 보여야 하는 안내는 콘솔이 아니라 모니터링 탭의 System 로그창에 남긴다
// (tabs/llm.js의 log와 같은 래퍼 — llm.js에서 import하면 순환이 생겨 여기서 다시 감쌌다).
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

// init(state)가 받은 초기 GPU 스냅샷 반영 — 기존 llm.js init 첫머리의 대입 그대로다
export function initGpuState(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = (state && state.gpu && state.gpu.error) || "";
  everHadGpu = gpuList.length > 0;
  listSignature = signatureOf(gpuList);   // 초기 스냅샷은 알리지 않는다 — 첫 조회는 setConfigCollector가 잡는다
}

export function gpuSlotsHtml() {
  let html = "";
  for (let i = 0; i < GPU_SLOTS; i++) {
    html += `
      <div class="row">
        <img id="llm-gpu-img-${i}" src="img/gpu.png" alt="" width="26" height="26"
             style="object-fit:contain">
        <span id="llm-gpu-label-${i}" class="grow"></span>
        <label><input type="checkbox" id="llm-gpu-chk-${i}"> 사용</label>
        <div class="field"><label>비율</label>
          <input type="number" id="llm-gpu-ratio-${i}" min="0" max="100" step="1"
                 style="width:76px" value="0"></div>
        <span id="llm-gpu-pct-${i}" class="muted"
              style="min-width:200px;text-align:right">N/A</span>
      </div>
      <div id="llm-gpu-est-${i}" class="muted gpu-est"></div>`;
  }
  return html;
}

// ── 예상 VRAM 줄(스펙 2026-09-10 4차 §3-4) ───────────────────────────────────
// llm.js가 POST /api/llm/vram-estimate 응답을 그대로 넘긴다. 슬롯 i ↔ gpuList[i].gpu_id로 행을 찾는다.
// 응답 형태: {gpus: [{gpu_id, capacity_mb, items: {llm|null, tts|null, emotion|null, asr|null}(MB),
//            total_mb, level: ok|warn|over}], llm: {kv|null, …}|null, notes: [str]}
// null(조회 실패)이나 행이 없는 슬롯은 줄을 비운다 — 추정은 곁가지라 실패해도 카드를 깨지 않는다.
const EST_LABELS = { llm: "LLM", tts: "TTS", emotion: "감정", asr: "ASR" };
const EST_KEYS = ["llm", "tts", "emotion", "asr"];

function gb(mb) { return (Number(mb) / 1024).toFixed(1); }

export function renderEstimate(data) {
  const rows = (data && Array.isArray(data.gpus)) ? data.gpus : [];
  const kvUnknown = Boolean(data && data.llm && data.llm.kv === null);
  for (let i = 0; i < GPU_SLOTS; i++) {
    const el = document.getElementById(`llm-gpu-est-${i}`);
    if (!el) continue;
    const info = gpuList[i];
    const row = info ? rows.find((r) => r.gpu_id === info.gpu_id) : null;
    el.className = "muted gpu-est";
    if (!row) { el.textContent = ""; continue; }
    const items = row.items || {};
    const parts = [];
    for (const key of EST_KEYS) {
      const v = items[key];
      if (v === null || v === undefined) continue;
      parts.push(`${EST_LABELS[key]} ${gb(v)}${key === "llm" && kvUnknown ? "(KV 미상)" : ""}`);
    }
    let text = `예상 ${gb(row.total_mb)} / ${gb(row.capacity_mb)}GB`;
    if (parts.length) text += ` (${parts.join(" · ")})`;
    if (row.level === "over") { el.classList.add("gpu-est-over"); text += " ⚠ 기동 실패 가능성 높음"; }
    else if (row.level === "warn") { el.classList.add("gpu-est-warn"); text += " ⚠ 부족 예상"; }
    el.textContent = text;
  }
}

export function renderGpuSlots() {
  for (let i = 0; i < GPU_SLOTS; i++) {
    const info = gpuList[i];
    const exists = Boolean(info);
    const img = document.getElementById(`llm-gpu-img-${i}`);
    const label = document.getElementById(`llm-gpu-label-${i}`);
    const chk = document.getElementById(`llm-gpu-chk-${i}`);
    const ratio = document.getElementById(`llm-gpu-ratio-${i}`);

    img.style.filter = exists ? "" : "grayscale(1) brightness(.55)";   // 빈 슬롯은 흑백
    label.textContent = exists ? `${info.gpu_name} (${info.gpu_total}MB)` : "No GPU";
    label.title = "";
    label.classList.toggle("muted", !exists);

    chk.disabled = !exists;
    chk.checked = exists;                       // 존재하는 GPU는 기본 ON (기존 동작)
    ratio.disabled = !exists;
    ratio.value = exists ? "100" : "0";
    if (!chk.dataset.wired) {
      chk.addEventListener("change", () => onGpuCheckboxChanged(chk));
      chk.dataset.wired = "1";
    }
  }

  // 목록이 비었을 때 'GPU 없음'과 'Vulkan 조회 실패'를 구분할 수 있게 사유를 노출한다
  if (!gpuList.length && gpuError) applyGpuErrorLabel(gpuError);
  notifySelection();
}

// 슬롯 0 라벨에만 조회 실패 사유를 표시/해제한다. 슬롯 전체를 다시 그리지 않는
// 이유는 renderGpuSlots가 체크박스/비율을 기본값으로 되돌리기 때문이다 —
// 일시적인 조회 실패로 사용자의 선택을 잃으면 안 된다.
export function applyGpuErrorLabel(err) {
  const label = document.getElementById("llm-gpu-label-0");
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

function onGpuCheckboxChanged(clicked) {
  if (checkedGpuCount() === 0) {
    clicked.checked = true;                     // 최소 하나의 GPU는 선택되어야 한다
    log("최소 하나의 GPU는 선택되어야 합니다.");
  }
  notifySelection();                            // 선택이 바뀌면 백엔드·분할 드롭다운을 다시 계산한다
}

function checkedGpuCount() {
  let n = 0;
  for (let i = 0; i < GPU_SLOTS; i++) {
    const chk = document.getElementById(`llm-gpu-chk-${i}`);
    if (chk && !chk.disabled && chk.checked) n++;
  }
  return n;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신 (gpu_panel.update_gpu_usage 줄 128~161)
export function onGpuTick(payload) {
  const list = (payload && payload.list) || [];
  const err = (payload && payload.error) || "";
  // 조회 실패 틱: 목록은 비어 오지만 그것을 그대로 반영하면 collectGpuSettings가
  // 빈 구성을 저장해 사용자의 선택이 사라진다 — 상태는 그대로 두고 사유만 알린다.
  if (err) {
    gpuError = err;
    applyGpuErrorLabel(err);
    return;
  }
  // 기동 직후 Vulkan 일시 실패로 목록이 비어 있었다면 감지되는 즉시 슬롯을 재구성한다.
  // 한 번이라도 목록을 구성한 뒤에는 다시 구성하지 않는다 — 조회가 한 틱 비었다가
  // 돌아왔다는 이유로 사용자의 체크박스/비율 선택을 리셋하면 안 된다.
  // (원본 gpu_panel.update_gpu_usage 줄 136의 _known_gpu_count 가드와 같은 의미로,
  //  '지금 비었나'가 아니라 '한 번이라도 있었나'를 스티키로 기억한다.)
  gpuList = list;
  if (gpuError) {
    gpuError = "";
    applyGpuErrorLabel("");        // 복구 — 슬롯 0 라벨을 원래 이름으로 되돌린다
  }
  if (!everHadGpu && list.length) {
    everHadGpu = true;
    renderGpuSlots();
  }

  for (let i = 0; i < GPU_SLOTS; i++) {
    const el = document.getElementById(`llm-gpu-pct-${i}`);
    if (el) el.textContent = usageText(list[i]);
  }
  updateListSignature();     // 목록 구성이 바뀌었으면(기동 직후 감지·장치 추가/제거) 예상 VRAM을 다시 조회한다
}

// 저장된 GPU 구성이 현재 시스템과 같은지 (Core/manager/config_service.validate_gpu_config
// 와 같은 규칙). GET /api/config는 gpu_valid를 함께 주지만 main.js는 applyConfig에
// config만 넘기므로, 여기서 직접 판정한다.
// [주의] 백엔드 validate_gpu_config의 판정 규칙이 바뀌면 이 함수도 같이 고쳐야 한다
// — 두 곳이 어긋나면 서버는 "구성 유효"인데 화면은 저장값을 무시하는 상태가 된다.
function gpuConfigValid(savedGpus) {
  if (!Array.isArray(savedGpus) || !savedGpus.length) return false;
  if (savedGpus.length !== gpuList.length) return false;
  return savedGpus.every((s, i) =>
    s.name === gpuList[i].gpu_name &&
    s.total_mb === gpuList[i].gpu_total &&
    s.index === gpuList[i].gpu_id);
}

// GPU 위젯은 슬롯 위치(목록 순서), 저장된 index는 Vulkan gpu_id — 슬롯별로 매핑한다
// (Ui/config_binding._apply_gpu_config 줄 107~131).
export function applyGpuConfig(data) {
  const saved = data.GPU_DEVICES;
  if (gpuConfigValid(saved)) {
    const active = String(data.GPU_INDEX === undefined ? "0" : data.GPU_INDEX)
      .split(",").map((x) => x.trim()).filter((x) => /^\d+$/.test(x)).map(Number);

    saved.slice(0, GPU_SLOTS).forEach((s, slot) => {
      const chk = document.getElementById(`llm-gpu-chk-${slot}`);
      if (chk) chk.checked = active.includes(s.index);
      const ratio = document.getElementById(`llm-gpu-ratio-${slot}`);
      const val = Number(s.ratio_percent !== undefined ? s.ratio_percent : s.limit_gb);
      if (ratio && Number.isFinite(val)) ratio.value = String(val);
    });
    for (let slot = saved.length; slot < GPU_SLOTS; slot++) {
      const chk = document.getElementById(`llm-gpu-chk-${slot}`);
      if (chk) chk.checked = false;
    }
  }
  notifySelection();
}

// save_config용 GPU 수집 (gpu_panel.collect_gpu_settings 줄 192~229).
// 위젯 접근은 슬롯 위치, GPU_INDEX/GPU_SPLIT 값은 Vulkan 열거 인덱스(gpu_id) 기준이다.
// GPU_DEVICES는 슬롯 상한(5)과 무관하게 현재 목록 전부를 기록한다 — 목록이 6개 이상인
// 환경에서 앞 5개만 저장하면 validate_gpu_config의 길이 비교가 영영 실패해, 다음 기동에서
// 저장된 GPU 선택이 통째로 무시된다.
export function collectGpuSettings() {
  const activeIds = [];
  const devices = [];
  const maxId = gpuList.reduce((m, g) => Math.max(m, g.gpu_id), -1);
  const split = new Array(maxId + 1).fill("0");

  gpuList.forEach((gpu, slot) => {
    // 슬롯 위젯이 없는(6번째 이후) GPU는 선택 대상이 아니므로 enabled=false로 기록만 한다
    const chk = document.getElementById(`llm-gpu-chk-${slot}`);
    const ratioEl = document.getElementById(`llm-gpu-ratio-${slot}`);
    const enabled = (slot < GPU_SLOTS && chk) ? chk.checked : false;
    const ratio = (slot < GPU_SLOTS && ratioEl) ? (parseFloat(ratioEl.value) || 0) : 0;

    if (enabled) {
      activeIds.push(String(gpu.gpu_id));
      split[gpu.gpu_id] = ratioText(ratio);
    }
    devices.push({
      index: gpu.gpu_id, name: gpu.gpu_name, total_mb: gpu.gpu_total,
      enabled, ratio_percent: ratio,
    });
  });

  return {
    GPU_INDEX: activeIds.length ? activeIds.join(",") : "0",
    GPU_SPLIT: split.length ? split.join(",") : "",
    GPU_DEVICES: devices,
  };
}

// 기존 파일은 QDoubleSpinBox 값이라 "100.0" 형태로 저장됐다 — 같은 표기를 유지한다
function ratioText(n) {
  return Number.isInteger(n) ? n.toFixed(1) : String(n);
}
