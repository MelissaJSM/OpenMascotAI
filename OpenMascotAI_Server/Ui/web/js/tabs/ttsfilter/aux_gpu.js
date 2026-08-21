// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/aux_gpu.js
// TTS/필터 탭 — 보조 GPU 슬롯(TTS/필터 각 5개) 렌더·틱 갱신·설정 수집/복원 (tabs/ttsfilter.js에서 분리).
// 슬롯 상태(gpuList/gpuError/everHadGpu)는 이 모듈이 소유하고, ttsfilter.js는
// initGpuState(state)로 초기 스냅샷만 넘긴 뒤 공개 함수로만 접근한다 (llm/gpu.js와 같은 원칙).
// ──────────────────────────────────────────────────────────────────────────────
import { usageText } from "../../gpu_util.js";

export const GPU_SLOTS = 5;            // .ui 위젯 5세트와 같은 의도된 상한 (LLM 탭과 동일)

// 보조 GPU 슬롯 그룹 — 원본 prefix(TtsGpu/FilterGpu)와 1:1
export const AUX_TTS = "tts";
export const AUX_FILTER = "filter";

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let gpuError = "";
let everHadGpu = false;         // 한 번이라도 GPU를 본 적이 있는가 (슬롯 재구성 가드)

// init(state)가 받은 초기 GPU 스냅샷 반영 — 기존 ttsfilter.js init 첫머리의 대입 그대로다
export function initGpuState(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = (state && state.gpu && state.gpu.error) || "";
  everHadGpu = gpuList.length > 0;
}

export function auxSlotsHtml(prefix) {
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

// ── 보조 GPU 슬롯 ────────────────────────────────────────────────────────────
// gpu_panel.setup_aux_gpu_slots 줄 231~275 — 빈 슬롯은 흑백/비활성, 선택이 하나도
// 없으면 첫 슬롯을 기본 선택한다. 이미 켜진 선택은 건드리지 않는다.
export function renderAuxSlots(prefix) {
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
export function collectAuxGpu(prefix) {
  for (let slot = 0; slot < gpuList.length && slot < GPU_SLOTS; slot++) {
    const radio = auxRadio(prefix, slot);
    if (radio && radio.checked) return Number(gpuList[slot].gpu_id);
  }
  return -1;
}

// 저장된 gpu_id를 슬롯 라디오에 반영. 목록에 없으면 슬롯 0 폴백.
// 그룹이 비활성 상태로 로드되는 중이어도 복원되어야 하므로 disabled 가드는 두지 않는다
// (apply_aux_gpu_selection 줄 289~300).
export function applyAuxGpu(prefix, gpuIndex) {
  let targetSlot = 0;
  for (let slot = 0; slot < gpuList.length && slot < GPU_SLOTS; slot++) {
    if (Number(gpuList[slot].gpu_id) === Number(gpuIndex)) { targetSlot = slot; break; }
  }
  const radio = auxRadio(prefix, targetSlot);
  if (radio) radio.checked = true;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신 (LLM 탭과 같은 형식)
export function onGpuTick(payload) {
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
