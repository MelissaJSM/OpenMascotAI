// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/gpu.js
// 대화 모델 탭 고급 '그래픽카드 세부' 카드 — GPU 슬롯 렌더·틱 갱신·설정 수집 (tabs/llm.js에서 분리).
// 슬롯 상태(gpuList/gpuError)는 이 모듈이 소유하고, llm.js는
// initGpuState(state)로 초기 스냅샷만 넘긴 뒤 공개 함수로만 접근한다.
// 선택이 바뀌면 onSelectionChanged로 등록한 콜백을 부른다 — llm.js가 백엔드·분할
// 드롭다운의 활성 상태를 다시 계산한다(스펙 2026-09-07 §5-2).
// GPU 목록 서명(gpu_id·이름·용량)이 바뀌면 onListChanged 콜백을 부른다 — llm.js가 예상 VRAM을
// 다시 조회한다(스펙 2026-09-10 4차 §3-4). 슬롯별 예상 VRAM 줄(renderEstimate)도 이 모듈이 그린다 — 부품 이름·수준 낱말은
// 기본 화면 예상 묶음(llm/estimate.js)과 같은 쉬운 말이고, 용량·수준을 모를 때의 처리(estimateHead·estimateLevel)도 같다. 그 묶음이
// 카드 이름·번호를 이 목록의 순서대로 붙이도록 gpuInfos로 목록을 내주고, 행 이름표(labelText)에도 같은 번호("(1번)")를 붙인다 —
// 같은 이름의 카드가 둘 이상일 때 기본 화면 줄과 이 행이 어느 카드인지 이어진다.
//
// 슬롯 개수는 실제 GPU 수를 따른다(스펙 2026-09-11) — 옛 .ui 위젯 5세트 상한은 없다.
//   · 행 = gpuList 순번(슬롯 i ↔ gpuList[i]), 컨테이너 #llm-gpu-slots를 renderGpuSlots가 채운다
//   · 목록 서명이 바뀐 틱에만 행을 다시 만들고, 체크/비율은 gpu_id 키로 기억해 되살린다
//     (selectionMemory) — 조회가 한 틱 비었다가 돌아와도 사용자의 선택이 리셋되지 않는다
//   · 목록이 비면 자리표시 1행("No GPU" / "GPU 감지 실패")만 남긴다
//   · 내장 그래픽(integrated, 조사 A8 #9) — 이름 뒤 "(내장)". 저장된 GPU 구성이 없는 첫 설치에서 외장 GPU가 함께 있으면
//     내장은 기본 체크를 끈다(모델이 내장 쪽으로 절반씩 나뉘지 않게). 내장만 있으면 기본 화면 예상 묶음에 외부 서비스 권유 한 줄
//     (#llm-gpu-igpu-note — 자리는 llm/estimate.js)
// EN: GPU slot rows for the chat-model tab's advanced graphics-card card — owns the gpu list state, re-renders rows on
//     list-signature change, keeps selection by gpu_id, collects GPU_INDEX/GPU_SPLIT/GPU_DEVICES and draws the per-slot VRAM
//     estimate with the same plain part names as llm/estimate.js. On a first install (no saved GPU layout) integrated GPUs
//     start unchecked when a discrete one exists. Driven by llm.js.
// ──────────────────────────────────────────────────────────────────────────────
import { appendLog } from "../logs.js";
import { notify } from "../../notice.js";
import { gpuLabel, listSignature, usageText } from "../../gpu_util.js";
import { LEVEL_WORDS, PART_KEYS, PART_NAMES, cardNumbers, estimateHead, estimateLevel, gb, numberTag } from "./estimate.js";
import { t, tMsg } from "../../i18n.js";

const NVIDIA_VENDOR_ID = 0x10DE;
let selectionListener = null;   // 체크박스 변경 시 llm.js가 드롭다운 활성 상태를 다시 계산한다
let listListener = null;        // GPU 목록 서명이 바뀌면 llm.js가 예상 VRAM을 다시 조회한다

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let renderedList = [];          // 지금 DOM 행이 반영하고 있는 목록 — 스냅샷은 이 순번으로 읽어야 gpu_id가 맞는다
let gpuError = "";
let listSig = "";               // 지금 그려진 목록의 서명 — 틱마다 오는 같은 목록에는 다시 그리지 않는다
const selectionMemory = new Map();   // gpu_id → {checked, ratio} — 행을 다시 만들 때 되살린다
let savedConfig = null;         // 마지막 applyGpuConfig(data) — 목록이 늦게 감지되면 새 행에 저장값을 적용한다

/** 체크박스 선택이 바뀔 때 부를 콜백을 등록한다(llm.js). */
export function onSelectionChanged(fn) { selectionListener = fn; }
/** GPU 목록 서명이 바뀔 때 부를 콜백을 등록한다(llm.js — 예상 VRAM 재조회). */
export function onListChanged(fn) { listListener = fn; }

/** 등록된 선택 변경 콜백을 부른다. */
function notifySelection() { if (selectionListener) selectionListener(); }

// 체크된 GPU의 gpu_info 항목 목록 (슬롯 순서)
/** 체크된(활성) GPU의 gpu_info 항목 배열(슬롯 순서). */
export function checkedGpus() {
  const out = [];
  gpuList.forEach((gpu, slot) => {
    const chk = document.getElementById(`llm-gpu-chk-${slot}`);
    if (chk && !chk.disabled && chk.checked) out.push(gpu);
  });
  return out;
}

// 체크된 GPU가 1장 이상이고 전부 NVIDIA인가 — 백엔드 자동 판정과 같은 규칙 (backend_select.select_backend)
/** 체크된 GPU가 1장 이상이고 전부 NVIDIA(vendor 0x10DE)인지. */
export function allCheckedNvidia() {
  const list = checkedGpus();
  return list.length > 0 && list.every((g) => Number(g.gpu_vendor_id) === NVIDIA_VENDOR_ID);
}

// 지금 GPU 목록(슬롯 순서) — 기본 화면 예상 줄(llm/estimate.js)이 내장 그래픽 표시와 번호 순서(1번·2번)를 여기서 읽는다
/** 지금 GPU 목록의 복사본(고급 카드 줄 순서와 같다). llm.js가 estimate.render에 넘긴다. */
export function gpuInfos() {
  return gpuList.slice();
}

// 사용자에게 보여야 하는 안내는 콘솔이 아니라 기록·진단 탭의 System 로그창에 남긴다
// (tabs/llm.js의 log와 같은 래퍼 — llm.js에서 import하면 순환이 생겨 여기서 다시 감쌌다).
/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

// init(state)가 받은 초기 GPU 스냅샷 반영
/** /api/state 스냅샷의 gpu 목록·오류·서명을 모듈 상태로 받는다(llm.js init 첫 줄). */
export function initGpuState(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = tMsg(state && state.gpu, "error") || "";     // 서버 error_i18n으로 번역(Vulkan 조회 실패 사유)
  listSig = listSignature(gpuList);   // 초기 스냅샷은 알리지 않는다 — 첫 조회는 setConfigCollector가 잡는다
}

/** GPU 행 라벨 문자열("이름 (총메모리MB)", 내장 그래픽이면 "(내장)" — gpu_util.gpuLabel, 같은 이름의 카드가 둘 이상이면 끝에 "(1번)" — 기본 화면 예상 줄과 같은 번호)
 *  — info가 없으면 "No GPU". */
function labelText(info) {
  if (!info) return "No GPU";
  const tag = numberTag(cardNumbers(gpuList).get(info.gpu_id));
  return gpuLabel(info) + (tag ? " " + tag : "");
}

// 행 HTML — 정적 구조와 슬롯 순번만 넣는다. GPU 이름은 드라이버 문자열이라 textContent로 따로 채운다(HTML 주입 차단).
/** 슬롯 i의 행 HTML(이미지·라벨·체크박스·비율·사용량·예상 VRAM 줄). */
function rowHtml(i) {
  return `
      <div class="row">
        <img id="llm-gpu-img-${i}" src="img/gpu.png" alt="" width="26" height="26"
             style="object-fit:contain">
        <span id="llm-gpu-label-${i}" class="grow"></span>
        <label><input type="checkbox" id="llm-gpu-chk-${i}"> ${t("사용")}</label>
        <div class="field"><label for="llm-gpu-ratio-${i}">${t("비율")}</label>
          <input type="number" id="llm-gpu-ratio-${i}" min="0" max="100" step="1"
                 style="width:76px" value="0"></div>
        <span id="llm-gpu-pct-${i}" class="muted"
              style="min-width:200px;text-align:right">N/A</span>
      </div>
      <div id="llm-gpu-est-${i}" class="muted gpu-est"></div>`;
}

// 현재 DOM의 체크/비율을 gpu_id 키로 기억한다 — 자리표시 행(GPU 없음)은 건너뛴다.
// 순번은 renderedList(DOM이 반영 중인 목록) 기준이다 — gpuList는 이미 새 목록으로 바뀌어 있을 수 있다.
/** DOM의 체크/비율을 gpu_id 키로 selectionMemory에 기억한다(행 재구성 직전·저장값 반영 직후). */
function snapshotSelection() {
  renderedList.forEach((gpu, slot) => {
    const chk = document.getElementById(`llm-gpu-chk-${slot}`);
    const ratio = document.getElementById(`llm-gpu-ratio-${slot}`);
    if (!chk || chk.disabled) return;
    selectionMemory.set(gpu.gpu_id, { checked: chk.checked, ratio: ratio ? ratio.value : "100" });
  });
}

// 기억에 없는 새 GPU의 초기값: 저장된 구성이 현재 목록과 맞으면 그 값, 아니면 기본 ON·100
/** 기억에 없는 GPU의 초기 체크/비율 — 저장 구성이 유효하면 그 값, 첫 설치의 내장 그래픽(외장이 함께 있을 때)은 OFF, 그 밖은 ON·100. */
function initialSelection(gpu) {
  const saved = savedConfig && gpuConfigValid(savedConfig.GPU_DEVICES) ? savedConfig : null;
  if (saved) {
    const dev = saved.GPU_DEVICES.find((s) => s.index === gpu.gpu_id);
    const active = activeIdsOf(saved.GPU_INDEX);
    const val = dev ? Number(dev.ratio_percent !== undefined ? dev.ratio_percent : dev.limit_gb) : NaN;
    return { checked: active.includes(gpu.gpu_id), ratio: Number.isFinite(val) ? String(val) : "100" };
  }
  if (skipIntegratedByDefault(gpu)) return { checked: false, ratio: "100" };
  return { checked: true, ratio: "100" };            // 존재하는 GPU는 기본 ON (기존 동작)
}

// 첫 설치(저장된 GPU 구성이 없음) 판정 — 설정이 아직 안 왔으면(부팅 init 단계) 판정하지 않는다. GPU가 바뀌어 저장 구성이
// 무효가 된 경우는 첫 설치가 아니다(그때는 예전처럼 모두 ON — 조사 V8 #9 "첫 설치에만").
/** 저장된 GPU 구성(GPU_DEVICES)이 아예 없는 첫 설치인가. 설정을 아직 받지 못했으면 false. */
function isFirstInstall() {
  if (!savedConfig) return false;
  const devices = savedConfig.GPU_DEVICES;
  return !(Array.isArray(devices) && devices.length);
}

/** gpu가 첫 설치에서 기본으로 끌 내장 그래픽인가 — 내장이고, 목록에 외장 GPU가 하나라도 있을 때만. */
function skipIntegratedByDefault(gpu) {
  return isFirstInstall() && Boolean(gpu.integrated) && gpuList.some((g) => !g.integrated);
}

/** 내장 그래픽만 있을 때 기본 화면 예상 묶음에 외부 서비스 권유 한 줄(#llm-gpu-igpu-note — llm/estimate.js)을 보인다(조사 A8 #9). */
function renderIntegratedNote() {
  const el = document.getElementById("llm-gpu-igpu-note");
  if (!el) return;
  const onlyIntegrated = gpuList.length > 0 && gpuList.every((g) => g.integrated);
  el.hidden = !onlyIntegrated;
  el.textContent = onlyIntegrated
    ? t("내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위에서 외부 서비스(API)를 고르는 것을 권합니다.")
    : "";
}

// 컨테이너 #llm-gpu-slots를 gpuList 길이만큼 채운다. 다시 부르면 직전 선택을 gpu_id로 되살린다.
/** GPU 슬롯 행 전체를 다시 그리고 선택·오류 라벨을 복원한 뒤 선택 콜백을 부른다. */
export function renderGpuSlots() {
  const box = document.getElementById("llm-gpu-slots");
  if (!box) return;
  snapshotSelection();

  const count = Math.max(gpuList.length, 1);         // 빈 목록은 자리표시 1행
  let html = "";
  for (let i = 0; i < count; i++) html += rowHtml(i);
  box.innerHTML = html;
  renderedList = gpuList.slice();

  for (let i = 0; i < count; i++) {
    const info = gpuList[i];
    const exists = Boolean(info);
    const img = document.getElementById(`llm-gpu-img-${i}`);
    const label = document.getElementById(`llm-gpu-label-${i}`);
    const chk = document.getElementById(`llm-gpu-chk-${i}`);
    const ratio = document.getElementById(`llm-gpu-ratio-${i}`);

    img.style.filter = exists ? "" : "grayscale(1) brightness(.55)";   // 빈 슬롯은 흑백
    label.textContent = labelText(info);
    label.title = "";
    label.classList.toggle("muted", !exists);

    chk.disabled = !exists;
    ratio.disabled = !exists;
    if (exists) {
      const sel = selectionMemory.get(info.gpu_id) || initialSelection(info);
      chk.checked = sel.checked;
      ratio.value = String(sel.ratio);
      chk.addEventListener("change", () => onGpuCheckboxChanged(chk));
    } else {
      chk.checked = false;
      ratio.value = "0";
    }
  }

  // 목록이 비었을 때 'GPU 없음'과 'Vulkan 조회 실패'를 구분할 수 있게 사유를 노출한다
  if (!gpuList.length && gpuError) applyGpuErrorLabel(gpuError);
  renderIntegratedNote();
  notifySelection();
}

// ── 예상 VRAM 줄(스펙 2026-09-10 4차 §3-4) ───────────────────────────────────
// llm.js가 POST /api/llm/vram-estimate 응답을 그대로 넘긴다. 슬롯 i ↔ gpuList[i].gpu_id로 행을 찾는다.
// 응답 형태: {gpus: [{gpu_id, capacity_mb, items: {llm|null, tts|null, emotion|null, asr|null}(MB),
//            total_mb, level: ok|warn|over}], llm: {kv|null, …}|null, notes: [str]}
// null(조회 실패)이나 행이 없는 슬롯은 줄을 비운다 — 추정은 곁가지라 실패해도 카드를 깨지 않는다. 부품 이름·수준 낱말은 기본 화면
// 예상 묶음(llm/estimate.js)과 같은 쉬운 말, 대화 내용을 담는 메모리를 못 셌다는 안내는 그 묶음의 서버 비고가 한다.

/** vram-estimate 응답을 슬롯별 예상 줄에 그린다("예상 a / bGB (부품 …) — 낱말", 용량을 모르면 "예상 aGB (부품 …)"). null이면 줄을 비운다. */
export function renderEstimate(data) {
  const rows = (data && Array.isArray(data.gpus)) ? data.gpus : [];
  const count = Math.max(gpuList.length, 1);
  for (let i = 0; i < count; i++) {
    const el = document.getElementById(`llm-gpu-est-${i}`);
    if (!el) continue;
    const info = gpuList[i];
    const row = info ? rows.find((r) => r.gpu_id === info.gpu_id) : null;
    el.className = "muted gpu-est";
    if (!row) { el.textContent = ""; continue; }
    const items = row.items || {};
    const parts = [];
    for (const key of PART_KEYS) {
      const v = items[key];
      if (v === null || v === undefined) continue;
      parts.push(`${t(PART_NAMES[key])} ${gb(v)}`);
    }
    const level = estimateLevel(row);       // 용량·수준을 모르면 ""(낱말 없음)
    let text = estimateHead(row);
    if (parts.length) text += ` (${parts.join(" · ")})`;
    if (level) text += " — " + t(LEVEL_WORDS[level]);
    if (level === "over") el.classList.add("gpu-est-over");
    else if (level === "warn") el.classList.add("gpu-est-warn");
    el.textContent = text;
  }
}

// 슬롯 0 라벨에만 조회 실패 사유를 표시/해제한다. 행 전체를 다시 그리지 않는 이유는
// 일시적인 조회 실패는 목록 구성이 바뀐 것이 아니기 때문이다 — 사유만 알리고 상태는 둔다.
/** 슬롯 0 라벨에 GPU 조회 실패 사유를 표시하거나(err) 원래 이름으로 되돌린다(빈 문자열). */
export function applyGpuErrorLabel(err) {
  const label = document.getElementById("llm-gpu-label-0");
  if (!label) return;
  if (err) {
    label.textContent = t("GPU 감지 실패");
    label.title = err;
    return;
  }
  label.textContent = labelText(gpuList[0]);
  label.title = "";
}

/** 체크박스 change — 마지막 하나는 해제하지 못하게 되돌리고 선택 콜백을 부른다. */
function onGpuCheckboxChanged(clicked) {
  if (checkedGpuCount() === 0) {
    clicked.checked = true;                     // 최소 하나의 GPU는 선택되어야 한다
    log(t("최소 하나의 GPU는 선택되어야 합니다."), "log-warning");
  }
  notifySelection();                            // 선택이 바뀌면 백엔드·분할 드롭다운을 다시 계산한다
}

/** 체크된 GPU 수. */
function checkedGpuCount() {
  return checkedGpus().length;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신, 목록 구성이 바뀐 틱에는 행 재구성
/** ws "gpu" 핸들러(1초) — 사용량 라벨 갱신, 조회 실패는 사유만 표시, 목록 서명이 바뀌면 행 재구성 + 목록 콜백. */
export function onGpuTick(payload) {
  const list = (payload && payload.list) || [];
  const err = tMsg(payload, "error") || "";
  // 조회 실패 틱: 목록은 비어 오지만 그것을 그대로 반영하면 collectGpuSettings가
  // 빈 구성을 저장해 사용자의 선택이 사라진다 — 상태는 그대로 두고 사유만 알린다.
  if (err) {
    gpuError = err;
    applyGpuErrorLabel(err);
    return;
  }
  gpuList = list;
  if (gpuError) {
    gpuError = "";
    applyGpuErrorLabel("");        // 복구 — 슬롯 0 라벨을 원래 이름으로 되돌린다
  }
  // 기동 직후 Vulkan 지연 감지·장치 추가/제거 — 서명이 바뀐 틱에만 행을 다시 만든다.
  // 체크/비율은 gpu_id로 기억해 되살리므로 재구성이 사용자의 선택을 리셋하지 않는다.
  const sig = listSignature(list);
  if (sig !== listSig) {
    listSig = sig;
    renderGpuSlots();
    if (listListener) listListener();   // 예상 VRAM 재조회
  }

  gpuList.forEach((info, i) => {
    const el = document.getElementById(`llm-gpu-pct-${i}`);
    if (el) el.textContent = usageText(info);
  });
}

// 저장된 GPU 구성이 현재 시스템과 같은지 (Core/manager/config_service.validate_gpu_config
// 와 같은 규칙). GET /api/config는 gpu_valid를 함께 주지만 main.js는 applyConfig에
// config만 넘기므로, 여기서 직접 판정한다.
// [주의] 백엔드 validate_gpu_config의 판정 규칙이 바뀌면 이 함수도 같이 고쳐야 한다
// — 두 곳이 어긋나면 서버는 "구성 유효"인데 화면은 저장값을 무시하는 상태가 된다.
/** 저장된 GPU_DEVICES가 현재 목록과 개수·이름·용량·id까지 같은지(서버 validate_gpu_config와 같은 규칙). */
function gpuConfigValid(savedGpus) {
  if (!Array.isArray(savedGpus) || !savedGpus.length) return false;
  if (savedGpus.length !== gpuList.length) return false;
  return savedGpus.every((s, i) =>
    s.name === gpuList[i].gpu_name &&
    s.total_mb === gpuList[i].gpu_total &&
    s.index === gpuList[i].gpu_id);
}

/** GPU_INDEX 문자열("0,1")을 숫자 gpu_id 배열로. undefined면 [0]. */
function activeIdsOf(gpuIndex) {
  return String(gpuIndex === undefined ? "0" : gpuIndex)
    .split(",").map((x) => x.trim()).filter((x) => /^\d+$/.test(x)).map(Number);
}

// GPU 위젯은 슬롯 위치(목록 순서), 저장된 index는 Vulkan gpu_id — gpu_id로 행을 찾아 반영한다.
// 목록이 아직 비어 있어 검증에 실패하면 savedConfig로 남겨 두고, 목록이 감지돼 행이 생길 때
// initialSelection이 적용한다.
/** 저장된 GPU 구성(GPU_INDEX·GPU_DEVICES)을 행에 반영한다. 목록이 아직 없으면 savedConfig로 보류.
 * 저장 구성이 아예 없는 첫 설치면 외장 GPU가 있을 때 내장 그래픽 행의 체크를 끈다(조사 A8 #9 — init 때는 설정을 몰라 켜 두었다). */
export function applyGpuConfig(data) {
  savedConfig = data || null;
  const saved = data && data.GPU_DEVICES;
  if (gpuConfigValid(saved)) {
    const active = activeIdsOf(data.GPU_INDEX);
    gpuList.forEach((gpu, slot) => {
      const s = saved.find((d) => d.index === gpu.gpu_id);
      const chk = document.getElementById(`llm-gpu-chk-${slot}`);
      if (chk) chk.checked = active.includes(gpu.gpu_id);
      const ratio = document.getElementById(`llm-gpu-ratio-${slot}`);
      const val = s ? Number(s.ratio_percent !== undefined ? s.ratio_percent : s.limit_gb) : NaN;
      if (ratio && Number.isFinite(val)) ratio.value = String(val);
    });
    snapshotSelection();               // 저장값이 기억에도 반영돼야 다음 재구성에서 살아남는다
  } else if (isFirstInstall()) {
    gpuList.forEach((gpu, slot) => {
      const chk = document.getElementById(`llm-gpu-chk-${slot}`);
      if (chk && skipIntegratedByDefault(gpu)) chk.checked = false;
    });
    snapshotSelection();
  }
  notifySelection();
}

// save_config용 GPU 수집 (gpu_panel.collect_gpu_settings 줄 192~229).
// 위젯 접근은 슬롯 위치, GPU_INDEX/GPU_SPLIT 값은 Vulkan 열거 인덱스(gpu_id) 기준이다.
// GPU_DEVICES는 현재 목록 전부를 기록한다 — validate_gpu_config가 길이까지 비교하기 때문이다.
/** 저장용 GPU 설정 — GPU_INDEX(체크된 gpu_id 목록)·GPU_SPLIT(비율)·GPU_DEVICES(현재 목록 전부). */
export function collectGpuSettings() {
  const activeIds = [];
  const devices = [];
  const maxId = gpuList.reduce((m, g) => Math.max(m, g.gpu_id), -1);
  const split = new Array(maxId + 1).fill("0");

  gpuList.forEach((gpu, slot) => {
    const chk = document.getElementById(`llm-gpu-chk-${slot}`);
    const ratioEl = document.getElementById(`llm-gpu-ratio-${slot}`);
    const enabled = chk ? chk.checked : false;
    const ratio = ratioEl ? (parseFloat(ratioEl.value) || 0) : 0;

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
/** 비율 값을 "100.0" 형식 문자열로(정수면 소수 1자리). */
function ratioText(n) {
  return Number.isInteger(n) ? n.toFixed(1) : String(n);
}
