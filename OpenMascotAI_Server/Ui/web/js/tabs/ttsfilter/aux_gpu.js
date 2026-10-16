// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/aux_gpu.js
// 목소리·듣기 탭 — 보조 GPU 슬롯(목소리·감정 분석 두 그룹, 고급 카드) 렌더·틱 갱신·설정 수집/복원 (tabs/ttsfilter.js에서 분리).
// 슬롯 상태(gpuList/gpuError)는 이 모듈이 소유하고, ttsfilter.js는
// initGpuState(state)로 초기 스냅샷만 넘긴 뒤 공개 함수로만 접근한다 (llm/gpu.js와 같은 원칙).
//
// 슬롯 개수는 실제 GPU 수를 따른다(스펙 2026-09-11) — 옛 .ui 위젯 5세트 상한은 없다.
//   · 행 = gpuList 순번(슬롯 i ↔ gpuList[i]), 컨테이너 #tf-{prefix}-slots를 renderAuxSlots가 채운다
//   · 목록 서명이 바뀐 틱에만 행을 다시 만들고, 선택은 gpu_id로 기억해 되살린다(selectedId)
//   · 목록이 비면 자리표시 1행("No GPU" / "GPU 감지 실패")만 남긴다
//   · 이름이 같은 카드가 둘 이상이면 행 이름표 끝에 "(1번)"·"(2번)" — 대화 모델 탭 그래픽카드 줄과 같은 번호(gpu_util.cardNumbers·numberTag)
// EN: Aux GPU slot rows (TTS and filter groups) for the TTS/filter tab — owns the gpu list state, re-renders on
//     list-signature change and keeps the single selection by gpu_id. Cards with the same name get the same "#1"/"#2"
//     numbers as on the chat-model tab. Driven by ttsfilter.js.
// ──────────────────────────────────────────────────────────────────────────────
import { cardNumbers, gpuLabel, listSignature, numberTag, usageText } from "../../gpu_util.js";
import { t, tMsg } from "../../i18n.js";

// 보조 GPU 슬롯 그룹 — 원본 prefix(TtsGpu/FilterGpu)와 1:1
export const AUX_TTS = "tts";
export const AUX_FILTER = "filter";
const PREFIXES = [AUX_TTS, AUX_FILTER];

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
const renderedList = {};        // prefix → 지금 DOM 행이 반영하고 있는 목록 — 스냅샷은 이 순번으로 읽어야 gpu_id가 맞는다
let gpuError = "";
let listSig = "";               // 지금 그려진 목록의 서명 — 틱마다 오는 같은 목록에는 다시 그리지 않는다
const selectedId = {};          // prefix → 선택된 gpu_id (없으면 undefined) — 행을 다시 만들 때 되살린다

// init(state)가 받은 초기 GPU 스냅샷 반영
/** /api/state 스냅샷의 gpu 목록·오류·서명을 모듈 상태로 받는다(ttsfilter.js init 첫 줄). */
export function initGpuState(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = tMsg(state && state.gpu, "error") || "";     // 서버 error_i18n으로 번역(Vulkan 조회 실패 사유)
  listSig = listSignature(gpuList);
}

// ttsfilter.js가 fieldset 안에 끼워 넣는 컨테이너 — 행은 renderAuxSlots가 채운다
/** 그룹(prefix)의 슬롯 컨테이너 HTML(빈 div). */
export function auxSlotsHtml(prefix) {
  return `<div id="tf-${prefix}-slots"></div>`;
}

/** GPU 행 라벨 문자열("이름 (총메모리MB)", 내장 그래픽이면 "(내장)" — gpu_util.gpuLabel, 같은 이름의 카드가 둘 이상이면 끝에 "(1번)" —
 *  대화 모델 탭 그래픽카드 줄과 같은 번호) — info가 없으면 "No GPU". */
function labelText(info) {
  if (!info) return "No GPU";
  const tag = numberTag(cardNumbers(gpuList).get(info.gpu_id));
  return gpuLabel(info) + (tag ? " " + tag : "");
}

// 행 HTML — 정적 구조와 슬롯 순번만 넣는다. GPU 이름은 드라이버 문자열이라 textContent로 따로 채운다(HTML 주입 차단).
/** 그룹 prefix의 슬롯 i 행 HTML(이미지·라벨·라디오·사용량 자리). */
function rowHtml(prefix, i) {
  return `
          <div class="row">
            <img id="tf-${prefix}-img-${i}" src="img/gpu.png" alt="" width="26" height="26"
                 style="object-fit:contain">
            <span id="tf-${prefix}-label-${i}" class="grow"></span>
            <label><input type="radio" name="tf-${prefix}-gpu" value="${i}"> ${t("사용")}</label>
            <span id="tf-${prefix}-pct-${i}" class="muted"
                  style="min-width:200px;text-align:right">N/A</span>
          </div>`;
}

// 현재 DOM에서 선택된 gpu_id를 기억한다 — 실제 GPU 행이 선택돼 있을 때만 덮어쓴다.
// 순번은 renderedList(DOM이 반영 중인 목록) 기준이다 — gpuList는 이미 새 목록으로 바뀌어 있을 수 있다.
/** 그룹의 DOM에서 현재 선택된 gpu_id를 selectedId[prefix]에 기억한다(행 재구성 직전). */
function snapshotSelection(prefix) {
  const list = renderedList[prefix] || [];
  for (let slot = 0; slot < list.length; slot++) {
    const radio = auxRadio(prefix, slot);
    if (radio && !radio.disabled && radio.checked) { selectedId[prefix] = Number(list[slot].gpu_id); return; }
  }
}

// ── 보조 GPU 슬롯 ────────────────────────────────────────────────────────────
// 컨테이너를 gpuList 길이만큼 채운다. 빈 슬롯(GPU 없음)은 흑백/비활성, 선택이 하나도
// 없으면 첫 행을 기본 선택한다. 다시 부르면 직전 선택을 gpu_id로 되살린다.
/** 그룹의 슬롯 행 전체를 다시 그리고 선택·오류 라벨을 복원한다. */
export function renderAuxSlots(prefix) {
  const box = document.getElementById(`tf-${prefix}-slots`);
  if (!box) return;
  snapshotSelection(prefix);

  const count = Math.max(gpuList.length, 1);         // 빈 목록은 자리표시 1행
  let html = "";
  for (let i = 0; i < count; i++) html += rowHtml(prefix, i);
  box.innerHTML = html;
  renderedList[prefix] = gpuList.slice();

  let anyChecked = false;
  for (let i = 0; i < count; i++) {
    const info = gpuList[i];
    const exists = Boolean(info);
    const img = document.getElementById(`tf-${prefix}-img-${i}`);
    const label = document.getElementById(`tf-${prefix}-label-${i}`);
    const radio = auxRadio(prefix, i);

    img.style.filter = exists ? "" : "grayscale(1) brightness(.55)";   // 빈 슬롯은 흑백
    label.textContent = labelText(info);
    label.title = "";
    label.classList.toggle("muted", !exists);

    radio.disabled = !exists;
    radio.checked = exists && Number(info.gpu_id) === selectedId[prefix];
    if (radio.checked) anyChecked = true;
  }

  const first = auxRadio(prefix, 0);
  if (!anyChecked && first && !first.disabled) first.checked = true;

  // 목록이 비었을 때 'GPU 없음'과 'Vulkan 조회 실패'를 구분할 수 있게 사유를 노출한다
  if (!gpuList.length && gpuError) applyGpuErrorLabel(prefix, gpuError);
}

// 슬롯 0 라벨에만 조회 실패 사유를 표시/해제한다. 행 전체를 다시 그리지 않는 이유는
// 일시적인 조회 실패는 목록 구성이 바뀐 것이 아니기 때문이다 — 사유만 알리고 상태는 둔다.
/** 그룹의 슬롯 0 라벨에 GPU 조회 실패 사유를 표시하거나(err) 원래 이름으로 되돌린다(빈 문자열). */
function applyGpuErrorLabel(prefix, err) {
  const label = document.getElementById(`tf-${prefix}-label-0`);
  if (!label) return;
  if (err) {
    label.textContent = t("GPU 감지 실패");
    label.title = err;
    return;
  }
  label.textContent = labelText(gpuList[0]);
  label.title = "";
}

/** 그룹·슬롯 순번의 라디오 input 요소(없으면 null). */
function auxRadio(prefix, slot) {
  return document.querySelector(`input[name="tf-${prefix}-gpu"][value="${slot}"]`);
}

// 선택된 슬롯의 Vulkan gpu_id. 선택/GPU 없음은 -1(자동).
// 그룹이 비활성(모드 꺼짐)이어도 마지막 선택을 그대로 돌려준다 — 라디오의 체크 상태는
// 부모 그룹의 활성/비활성과 무관하게 유지된다 (collect_aux_gpu_selection 줄 277~287).
/** 그룹에서 선택된 슬롯의 Vulkan gpu_id. 선택·GPU가 없으면 -1(자동). */
export function collectAuxGpu(prefix) {
  for (let slot = 0; slot < gpuList.length; slot++) {
    const radio = auxRadio(prefix, slot);
    if (radio && radio.checked) return Number(gpuList[slot].gpu_id);
  }
  return -1;
}

// 저장된 gpu_id를 슬롯 라디오에 반영. 목록에 없으면 슬롯 0 폴백.
// 그룹이 비활성 상태로 로드되는 중이어도 복원되어야 하므로 disabled 가드는 두지 않는다
// (apply_aux_gpu_selection 줄 289~300). 목록이 아직 비어 있으면 기억(selectedId)에만 남겨
// 두고, 목록이 감지돼 행이 생길 때 renderAuxSlots가 되살린다.
/** 저장된 gpu_id를 그룹의 슬롯 라디오에 반영한다. 목록에 없으면 슬롯 0. */
export function applyAuxGpu(prefix, gpuIndex) {
  selectedId[prefix] = Number(gpuIndex);
  let targetSlot = 0;
  for (let slot = 0; slot < gpuList.length; slot++) {
    if (Number(gpuList[slot].gpu_id) === Number(gpuIndex)) { targetSlot = slot; break; }
  }
  const radio = auxRadio(prefix, targetSlot);
  if (radio) radio.checked = true;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신, 목록 구성이 바뀐 틱에는 행 재구성 (LLM 탭과 같은 형식)
/** ws "gpu" 핸들러(1초) — 두 그룹의 사용량 라벨 갱신, 조회 실패는 사유만, 목록 서명이 바뀌면 행 재구성. */
export function onGpuTick(payload) {
  const list = (payload && payload.list) || [];
  const err = tMsg(payload, "error") || "";
  // 조회 실패 틱: 빈 목록을 반영하면 collectAuxGpu가 -1(자동)로 떨어져 사용자의
  // GPU 지정이 사라진다 — 상태는 그대로 두고 사유만 알린다 (LLM 탭과 같은 규칙).
  if (err) {
    gpuError = err;
    PREFIXES.forEach((p) => applyGpuErrorLabel(p, err));
    return;
  }
  gpuList = list;
  if (gpuError) {
    gpuError = "";
    PREFIXES.forEach((p) => applyGpuErrorLabel(p, ""));     // 복구 — 슬롯 0 라벨 원복
  }
  // 기동 직후 Vulkan 지연 감지·장치 추가/제거 — 서명이 바뀐 틱에만 행을 다시 만든다.
  // 선택은 gpu_id로 기억해 되살리므로 재구성이 사용자의 선택을 리셋하지 않는다.
  const sig = listSignature(list);
  if (sig !== listSig) {
    listSig = sig;
    PREFIXES.forEach((p) => renderAuxSlots(p));
  }

  for (const prefix of PREFIXES) {
    gpuList.forEach((info, i) => {
      const el = document.getElementById(`tf-${prefix}-pct-${i}`);
      if (el) el.textContent = usageText(info);
    });
  }
}
