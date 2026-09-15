// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/asr.js
// 음성인식 탭 — Qwen3-ASR 온오프·모델 선택·보조 GPU 슬롯 + 1.7B 선택 다운로드.
// 클라 Whisper → 서버 Qwen3-ASR 전환(2026-08-13)의 관리 UI.
//   · 온오프 라디오(기본 아니오) — 꺼짐이면 모델/GPU 그룹 disabled
//     (ttsfilter의 updateTtsUiState와 같은 규칙 — 잠겨도 체크/선택 상태는 보존)
//   · 모델 select: 0.6b(기본 다운로드) / 1.7b(선택 다운로드 — 아래 카드에서 받는다)
//   · 보조 GPU 슬롯: 단일 선택 / 선택 없으면 슬롯 0 기본 / 저장은 Vulkan gpu_id
//     (없으면 -1=자동) / 복원은 gpu_id→슬롯, 목록에 없으면 슬롯 0 폴백
//     — ttsfilter의 auxSlots 로직을 접두어 "asr-"·단일 그룹으로 복제했다.
//     행 수는 실제 GPU 수(스펙 2026-09-11): 목록 서명이 바뀐 틱에만 재구성, 선택은 gpu_id로 보존,
//     빈 목록은 자리표시 1행("No GPU" / "GPU 감지 실패").
//     탭 간 공유 모듈을 두지 않는 복제 관례는 ttsfilter가 LLM 탭을 복제한
//     선례를 그대로 따른 것이다.
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · 서비스 상태: supervisor.snapshot()의 "asr" 키(disabled/booting/running/
//     error/stopped)를 ws "status" 이벤트로 받아 `상태 : {문자열}`로 표시한다
//     (monitoring 탭이 같은 이벤트로 램프를 갱신하는 것과 동일 계약).
//   · 1.7B 다운로드: POST /api/downloads/Asr17/start — 진행/완료/실패는
//     ws "download_progress"(key="Asr17")가 소유한다 (library 탭과 같은 계약).
//   · 저사양 프리셋(4차 §2) — 모니터링 탭 버튼의 window 이벤트 oma:apply-low-vram-preset를 받아
//     음성인식을 끈다(detail.dryRun이면 세기만, detail.changed에 누적). 저장은 "설정 적용" 흐름.
//     실제 적용이면 직전 값을 detail.prev.ASR_ENABLED에 남기고, 원래대로(§2-4)는 oma:apply-vram-restore의
//     detail.values.ASR_ENABLED로 되돌린다(현재와 다를 때만 세고 적용).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { listSignature, usageText } from "../gpu_util.js";
import { t, tErr, tMsg } from "../i18n.js";

// 모델 콤보 — value는 저장되는 ASR_MODEL 값(server_config.ASR.ASR_MODEL: "0.6b"|"1.7b"). 라벨은 원문 — 그릴 때 t(label)
const MODELS = [
  { value: "0.6b", label: "Qwen3-ASR-0.6B (기본, 약 1GB)" }, // loc-key
  { value: "1.7b", label: "Qwen3-ASR-1.7B (선택 다운로드, 약 2.5GB)" }, // loc-key
];

// 1.7B 다운로드 잡 키 — Core/manager/registry.py build_asr_optional_item()의 key
const DL_KEY = "Asr17";

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let renderedList = [];          // 지금 DOM 행이 반영하고 있는 목록 — 스냅샷은 이 순번으로 읽어야 gpu_id가 맞는다
let gpuError = "";
let listSig = "";               // 지금 그려진 목록의 서명 — 틱마다 오는 같은 목록에는 다시 그리지 않는다
let selectedId;                 // 선택된 gpu_id (없으면 undefined) — 행을 다시 만들 때 되살린다

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = tMsg(state && state.gpu, "error") || "";     // 서버 error_i18n으로 번역(Vulkan 조회 실패 사유)
  listSig = listSignature(gpuList);

  document.getElementById("tab-asr").innerHTML = `
    <div class="card">
      <div class="row"><h3>${t("음성인식 (Qwen3-ASR)")}</h3>
        <span id="asr-status" class="muted">${t("상태 : {0}", "-")}</span></div>
      <div class="row">
        <fieldset><legend>${t("음성인식 사용")}</legend>
          ${radioHtml("asr-enable", t("네"), "yes", false)}
          ${radioHtml("asr-enable", t("아니오"), "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="asr-model-group" class="grow" disabled><legend>${t("모델 선택")}</legend>
          <div class="field"><label>${t("모델")}</label>
            <select id="asr-model">${MODELS.map(
              (m) => `<option value="${m.value}">${t(m.label)}</option>`).join("")}</select></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="asr-gpu-group" class="grow" disabled><legend>${t("GPU 선택")}</legend>
          ${auxSlotsHtml()}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("1.7B 모델 다운로드 (선택)")}</h3>
      <div class="row">
        <button id="asr-dl-start">${t("다운로드")}</button>
        <span id="asr-dl-status" class="muted">${t("상태: 대기")}</span>
      </div>
    </div>`;

  renderAuxSlots();

  radios("asr-enable").forEach((r) => r.addEventListener("change", updateAsrUiState));
  document.getElementById("asr-dl-start").addEventListener("click", onDownloadStart);

  // 기본 체크(아니오)에 맞춰 종속 그룹 상태를 명시적으로 세워 출발한다
  // — 라디오가 이미 그 값이면 change 이벤트가 오지 않기 때문이다 (ttsfilter와 동일).
  updateAsrUiState();

  // 초기 상태 복원 — 첫 ws 이벤트까지 "-"로 두지 않는다 (monitoring/library와 동일).
  applyServiceStatus(state && state.status);
  applyDownloadState(((state && state.downloads) || {})[DL_KEY]);

  on("status", applyServiceStatus);
  on("download_progress", onDownloadProgress);
  on("gpu", onGpuTick);

  // 저사양 프리셋(스펙 4차 §2, 모니터링 탭 버튼): dryRun이면 바뀔 항목만 센다, 아니면 실제로 끈다.
  // 프로그램적 변경은 change 이벤트가 없으므로 종속 그룹을 명시 동기화한다 (ttsfilter와 같은 규칙).
  window.addEventListener("oma:apply-low-vram-preset", (e) => {
    if (!e.detail) return;              // detail 없는 디스패치는 계약 밖 — 세지도 바꾸지도 않는다
    if (getRadio("asr-enable")) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      // 실제 적용이면 바꾸기 직전 값을 detail.prev에 남긴다(§2-4) — 모니터링 탭이 기억한다
      if (!e.detail.dryRun && e.detail.prev && typeof e.detail.prev === "object") e.detail.prev.ASR_ENABLED = true;
      if (!e.detail.dryRun) { setRadio("asr-enable", false); updateAsrUiState(); }
    }
  });
  // 원래대로(§2-4) — detail.values.ASR_ENABLED가 boolean이고 현재 값과 다를 때만 센다(dryRun 아니면 적용 + 종속 그룹 동기화).
  window.addEventListener("oma:apply-vram-restore", (e) => {
    if (!e.detail || !e.detail.values || typeof e.detail.values !== "object") return;
    const values = e.detail.values;
    if (typeof values.ASR_ENABLED !== "boolean") return;
    const enabled = values.ASR_ENABLED;
    if (getRadio("asr-enable") !== enabled) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (!e.detail.dryRun) { setRadio("asr-enable", enabled); updateAsrUiState(); }
    }
  });
}

// ── 서비스 상태 표시 ─────────────────────────────────────────────────────────
// ws "status" payload = supervisor.snapshot() — {overall, in, out, llm, tts, asr,
// audio, error_hint, running}. 여기서는 "asr" 문자열만 그대로 보여준다.
function applyServiceStatus(s) {
  const el = document.getElementById("asr-status");
  if (el) el.textContent = t("상태 : {0}", (s && s.asr) || "-");
}

// ── 온오프 종속 위젯 활성화 (ttsfilter updateTtsUiState와 같은 규칙) ──────────
// 꺼짐이면 모델 select와 GPU 슬롯 그룹을 잠근다 — 잠겨도 선택 상태는 보존되므로
// 다시 켜면 마지막 선택이 그대로 살아난다.
function updateAsrUiState() {
  const enabled = getRadio("asr-enable");
  document.getElementById("asr-model-group").disabled = !enabled;
  document.getElementById("asr-gpu-group").disabled = !enabled;
}

// ── 1.7B 선택 다운로드 ───────────────────────────────────────────────────────
async function onDownloadStart() {
  const button = document.getElementById("asr-dl-start");
  const label = document.getElementById("asr-dl-status");
  button.disabled = true;
  label.textContent = t("상태: 시작 요청 중...");
  label.className = "muted";
  try {
    await api.post(`/api/downloads/${DL_KEY}/start`);
    // 성공하면 곧바로 download_progress(running=true)가 와서 버튼/라벨을 이어받는다.
  } catch (err) {
    button.disabled = false;                        // 실패 시 버튼 복구
    label.textContent = t("상태: 시작 실패 — {0}", tErr(err));
    label.className = "log-error";
  }
}

// ws "download_progress" — 이 탭은 Asr17 한 행만 다루므로 키가 다르면 무시한다.
function onDownloadProgress(payload) {
  if (!payload || payload.key !== DL_KEY) return;
  applyDownloadState(payload);
}

// download_progress payload 계약: key, running, done, error, pct, received, total,
// speed_bps, eta_s, status_text, disabled (Core/manager/downloads.py 모듈 상단 주석).
// 라이브러리 탭의 Asr 행은 0.6B(key "Asr")라 1.7B(Asr17)는 이 요약 라벨이 유일한
// 진행 표시다 — 그래도 진행률 막대는 두지 않고 status_text+% 요약만 보여준다.
// 취소 버튼도 두지 않았다(서버에 /api/downloads/Asr17/cancel은 있으나 의도된 절제
// — 선택 다운로드 1건에 취소 UI까지는 과하다).
function applyDownloadState(p) {
  const button = document.getElementById("asr-dl-start");
  const label = document.getElementById("asr-dl-status");
  if (!button || !label) return;
  const payload = p || {};

  button.disabled = Boolean(payload.disabled) || Boolean(payload.running);
  label.textContent = payload.status_text
    ? tMsg(payload, "status_text") + (payload.running ? ` (${payload.pct || 0}%)` : "")
    : t("상태: 대기");
  label.className = payload.error ? "log-error" : (payload.done ? "log-success" : "muted");
}

// ── 보조 GPU 슬롯 (ttsfilter aux_gpu 복제 — 접두어 "asr-"·단일 그룹) ──────────
// fieldset 안에 끼워 넣는 컨테이너 — 행은 renderAuxSlots가 채운다
function auxSlotsHtml() {
  return `<div id="asr-gpu-slots"></div>`;
}

function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

function labelText(info) {
  return info ? `${info.gpu_name} (${info.gpu_total}MB)` : "No GPU";
}

// 행 HTML — 정적 구조와 슬롯 순번만 넣는다. GPU 이름은 드라이버 문자열이라 textContent로 따로 채운다(HTML 주입 차단).
function rowHtml(i) {
  return `
          <div class="row">
            <img id="asr-gpu-img-${i}" src="img/gpu.png" alt="" width="26" height="26"
                 style="object-fit:contain">
            <span id="asr-gpu-label-${i}" class="grow"></span>
            <label><input type="radio" name="asr-gpu" value="${i}"> ${t("사용")}</label>
            <span id="asr-gpu-pct-${i}" class="muted"
                  style="min-width:200px;text-align:right">N/A</span>
          </div>`;
}

// 현재 DOM에서 선택된 gpu_id를 기억한다 — 실제 GPU 행이 선택돼 있을 때만 덮어쓴다.
// 순번은 renderedList(DOM이 반영 중인 목록) 기준이다 — gpuList는 이미 새 목록으로 바뀌어 있을 수 있다.
function snapshotSelection() {
  for (let slot = 0; slot < renderedList.length; slot++) {
    const radio = auxRadio(slot);
    if (radio && !radio.disabled && radio.checked) { selectedId = Number(renderedList[slot].gpu_id); return; }
  }
}

// 컨테이너를 gpuList 길이만큼 채운다. 빈 슬롯(GPU 없음)은 흑백/비활성, 선택이 하나도
// 없으면 첫 행을 기본 선택한다. 다시 부르면 직전 선택을 gpu_id로 되살린다.
function renderAuxSlots() {
  const box = document.getElementById("asr-gpu-slots");
  if (!box) return;
  snapshotSelection();

  const count = Math.max(gpuList.length, 1);         // 빈 목록은 자리표시 1행
  let html = "";
  for (let i = 0; i < count; i++) html += rowHtml(i);
  box.innerHTML = html;
  renderedList = gpuList.slice();

  let anyChecked = false;
  for (let i = 0; i < count; i++) {
    const info = gpuList[i];
    const exists = Boolean(info);
    const img = document.getElementById(`asr-gpu-img-${i}`);
    const label = document.getElementById(`asr-gpu-label-${i}`);
    const radio = auxRadio(i);

    img.style.filter = exists ? "" : "grayscale(1) brightness(.55)";   // 빈 슬롯은 흑백
    label.textContent = labelText(info);
    label.title = "";
    label.classList.toggle("muted", !exists);

    radio.disabled = !exists;
    radio.checked = exists && Number(info.gpu_id) === selectedId;
    if (radio.checked) anyChecked = true;
  }

  const first = auxRadio(0);
  if (!anyChecked && first && !first.disabled) first.checked = true;

  // 목록이 비었을 때 'GPU 없음'과 'Vulkan 조회 실패'를 구분할 수 있게 사유를 노출한다
  if (!gpuList.length && gpuError) applyGpuErrorLabel(gpuError);
}

// 슬롯 0 라벨에만 조회 실패 사유를 표시/해제한다. 행 전체를 다시 그리지 않는 이유는
// 일시적인 조회 실패는 목록 구성이 바뀐 것이 아니기 때문이다 — 사유만 알리고 상태는 둔다.
function applyGpuErrorLabel(err) {
  const label = document.getElementById("asr-gpu-label-0");
  if (!label) return;
  if (err) {
    label.textContent = t("GPU 감지 실패");
    label.title = err;
    return;
  }
  label.textContent = labelText(gpuList[0]);
  label.title = "";
}

function auxRadio(slot) {
  return document.querySelector(`input[name="asr-gpu"][value="${slot}"]`);
}

// 선택된 슬롯의 Vulkan gpu_id. 선택/GPU 없음은 -1(자동).
// 그룹이 비활성(온오프 꺼짐)이어도 마지막 선택을 그대로 돌려준다 — 라디오의 체크
// 상태는 부모 그룹의 활성/비활성과 무관하게 유지된다 (ttsfilter collectAuxGpu와 동일).
function collectAuxGpu() {
  for (let slot = 0; slot < gpuList.length; slot++) {
    const radio = auxRadio(slot);
    if (radio && radio.checked) return Number(gpuList[slot].gpu_id);
  }
  return -1;
}

// 저장된 gpu_id를 슬롯 라디오에 반영. 목록에 없으면 슬롯 0 폴백.
// 그룹이 비활성 상태로 로드되는 중이어도 복원되어야 하므로 disabled 가드는 두지 않는다.
// 목록이 아직 비어 있으면 기억(selectedId)에만 남겨 두고, 목록이 감지돼 행이 생길 때 renderAuxSlots가 되살린다.
function applyAuxGpu(gpuIndex) {
  selectedId = Number(gpuIndex);
  let targetSlot = 0;
  for (let slot = 0; slot < gpuList.length; slot++) {
    if (Number(gpuList[slot].gpu_id) === Number(gpuIndex)) { targetSlot = slot; break; }
  }
  const radio = auxRadio(targetSlot);
  if (radio) radio.checked = true;
}

// ws "gpu" 이벤트(1초 주기) — 사용량 라벨 갱신, 목록 구성이 바뀐 틱에는 행 재구성 (LLM/ttsfilter 탭과 같은 형식)
function onGpuTick(payload) {
  const list = (payload && payload.list) || [];
  const err = tMsg(payload, "error") || "";
  // 조회 실패 틱: 빈 목록을 반영하면 collectAuxGpu가 -1(자동)로 떨어져 사용자의
  // GPU 지정이 사라진다 — 상태는 그대로 두고 사유만 알린다 (ttsfilter와 같은 규칙).
  if (err) {
    gpuError = err;
    applyGpuErrorLabel(err);
    return;
  }
  gpuList = list;
  if (gpuError) {
    gpuError = "";
    applyGpuErrorLabel("");              // 복구 — 슬롯 0 라벨 원복
  }
  // 기동 직후 Vulkan 지연 감지·장치 추가/제거 — 서명이 바뀐 틱에만 행을 다시 만든다.
  // 선택은 gpu_id로 기억해 되살리므로 재구성이 사용자의 선택을 리셋하지 않는다.
  const sig = listSignature(list);
  if (sig !== listSig) {
    listSig = sig;
    renderAuxSlots();
  }

  gpuList.forEach((info, i) => {
    const el = document.getElementById(`asr-gpu-pct-${i}`);
    if (el) el.textContent = usageText(info);
  });
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — ttsfilter와 동일).
export function applyConfig(data) {
  if (!data) return;
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("ASR_ENABLED")) setRadio("asr-enable", truthy(data.ASR_ENABLED));
  if (has("ASR_MODEL")) setSelect("asr-model", data.ASR_MODEL);
  if (has("ASR_GPU_INDEX")) applyAuxGpu(parseInt(data.ASR_GPU_INDEX, 10));

  // 로드 값이 기본 체크(아니오)와 같으면 change 이벤트가 오지 않아 종속 그룹이
  // 어긋난다 — ttsfilter가 applyConfig 끝에서 명시 동기화하는 것과 같은 이유.
  updateAsrUiState();
}

export function collectConfig() {
  return {
    ASR_ENABLED: getRadio("asr-enable"),
    ASR_MODEL: document.getElementById("asr-model").value,
    ASR_GPU_INDEX: collectAuxGpu(),
  };
}

// ── 잡동사니 (ttsfilter와 동일 유틸 — 공유 모듈 없는 복제 관례) ──────────────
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
  // 대소문자는 무시하고 맞춘다. 목록에 없는 값은 무시한다 (ttsfilter setSelect와 동일).
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

// DB는 tinyint(0/1), 구 config.json은 bool/문자열로 올 수 있다 — 둘 다 받는다
function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
