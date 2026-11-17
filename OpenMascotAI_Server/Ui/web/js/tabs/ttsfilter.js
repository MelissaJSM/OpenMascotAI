// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter.js
// 목소리·듣기 탭의 목소리 구역(#ttsfilter-root — 예전 TTS/필터 탭, 스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '목소리'
// 카드(사용·처리 장치·읽을 언어·말 속도·미리 듣기·'▸ 캐릭터 목소리 바꾸기' 접기), 고급 화면('고급 설정 보기')에 '목소리 그래픽카드'와
// '감정 분석'(처리 장치·그래픽카드 — 켜고 끄는 칸이 없어 전부 고급) 카드. 칸마다 levels.js settingAttrs로 설정 키 표시를 단다.
// (장기기억 토글은 기억 탭으로 이동 2026-09-03, 웹 검색 사용은 대화 모델 탭으로 이동 2단계.)
// 기존 PyQt 위젯(Ui/config_binding.py + Ui/system_controller.py + Ui/gpu_panel.py)의
// 규칙을 1:1로 옮겼다.
//   · 저장되는 TTS 모드는 예전 그대로 0=끄기 / 1=GPU / 2=CPU (원본 TTSModeOff/Gpu/CpuButton) — 화면은 '목소리 사용'(예/아니오)과
//     '처리 장치'(그래픽카드 — 빠름 / CPU — 느림, 그래픽카드 메모리 안 씀)로 나눠 보이고 currentTtsMode·setTtsMode가 잇는다
//   · 켜짐(1·2)이면 처리 장치·언어·말 속도 그룹 활성, 그래픽카드(1)일 때만 목소리 그래픽카드 슬롯 그룹 활성
//     (_update_tts_ui_state) — 그룹이 잠겨도 라디오 체크 상태는 그대로 보존한다
//   · 필터 GPU 사용(yes)일 때만 필터 GPU 슬롯 그룹 활성 (_sync_filter_gpu_slots)
//   · 보조 GPU 슬롯: 단일 선택 / 선택 없으면 슬롯 0 기본 / 저장은 Vulkan gpu_id
//     (없으면 -1=자동) / 복원은 gpu_id→슬롯, 목록에 없으면 슬롯 0 폴백
//     (gpu_panel.setup_aux_gpu_slots · collect_aux_gpu_selection · apply_aux_gpu_selection)
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · RAG 테스트(웹 검색 시험)는 '기록·진단' 탭(tabs/logs.js)으로 옮겼다(2단계, 스펙 2026-10-13 control-panel-ui §4-9)
//   · 웹 검색 사용 칸은 대화 모델 탭 '대화 기능' 카드(tabs/llm/web_search.js)로 옮겼다(2단계 — 저장 키도 그쪽이 낸다)
//   · 저사양 프리셋(4차 §2) — 대화 모델 탭 맨 위 카드의 [저사양](tabs/llm/provider_mode.js)이 window 이벤트 oma:apply-low-vram-preset로 알리면
//     목소리 그래픽카드→CPU(2, 꺼짐은 유지)·감정 분석→CPU로 폼만 바꾼다(detail.dryRun이면 세기만, detail.changed에 누적).
//     실제 적용이면 바꾼 항목의 직전 값을 detail.prev(TTS_MODE·FILTER_USE_GPU)에 남기고, 원래대로(§2-4)는
//     oma:apply-vram-restore의 detail.values로 되돌린다(자기 키가 있고 현재와 다를 때만 세고 적용). 목소리가 꺼져 있으면 저장되는 값(0)은
//     그대로 두고 기억해 둔 처리 장치만 조용히 CPU로 바꾼다(실제 적용만 — 세지도 직전 값에 남기지도 않는다. 나중에 켜도 그래픽카드 메모리를 안 쓰게).
//   · 보조 GPU 슬롯은 ttsfilter/aux_gpu.js, 캐릭터 목소리(감정별 wav) 줄은 ttsfilter/ref_audio.js,
//     라디오/셀렉트·읽을 언어 이름 소형 유틸은 ttsfilter/util.js (하위 모듈)
//   · [미리 듣기](보고서 F18 — 기본 화면 줄은 첫 감정 줄의 목소리)와 말 속도(TTS_SPEED, F24 — 0.8~1.3 슬라이더·숫자 칸 "1.00배",
//     적용 전 검사)는 ttsfilter/preview.js. 말 속도 묶음은 언어 묶음처럼 목소리를 끄면 잠근다(값은 그대로 저장된다).
// EN: Voice part of the voice & listening tab (#ttsfilter-root, formerly the TTS/filter tab) — basic: the voice card (use +
//     processor split of the saved TTS mode, language, speed, preview, "Change the character's voice" fold); advanced: the
//     voice graphics card and emotion analysis cards. Aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in
//     ttsfilter/preview.js (web search → tabs/llm/web_search.js, RAG test → tabs/logs.js).
//     main.js calls init/applyConfig/collectConfig/validateConfig/onSaved.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../ws.js";
import { settingAttrs } from "../levels.js";
import { reloadState } from "../reload.js";
import * as auxGpu from "./ttsfilter/aux_gpu.js";
import * as preview from "./ttsfilter/preview.js";
import * as refAudio from "./ttsfilter/ref_audio.js";
import { radioHtml, langOptionsHtml, radios, getRadio, setRadio, setSelect, truthy } from "./ttsfilter/util.js";
import { t } from "../i18n.js";

// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20). 화면 이름은 util.langName
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM을 조립하고 하위 모듈·라디오·프리셋/모드 이벤트·ws gpu/status를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  auxGpu.initGpuState(state);

  document.getElementById("ttsfilter-root").innerHTML = `
    <div id="tf-api-note" class="muted" hidden>${t("대화는 외부 서비스로 처리하지만 목소리·감정 분석·음성 인식은 이 컴퓨터에서 처리합니다. 그래픽카드 메모리를 아끼려면 대화 모델 탭의 [저사양]을 누르세요.")}</div>
    <div class="card" id="tf-voice-card">
      <div class="row card-head"><h3>${t("목소리")}</h3><span class="muted">${t("캐릭터가 소리 내어 말합니다")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("TTS_MODE")}><legend>${t("목소리 사용")}</legend>
          ${radioHtml("tf-voice-on", t("예"), "yes", false)}
          ${radioHtml("tf-voice-on", t("아니오"), "no", true)}
        </fieldset>
        <fieldset id="tf-device-group" disabled><legend>${t("처리 장치")}</legend>
          ${radioHtml("tf-device", t("그래픽카드 — 빠름"), "1", true)}
          ${radioHtml("tf-device", t("CPU — 느림, 그래픽카드 메모리 안 씀"), "2", false)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-lang-group" ${settingAttrs("TTS_LANGUAGE")} disabled><legend>${t("읽을 언어")}</legend>
          <select id="tf-language" aria-label="${t("읽을 언어")}">${langOptionsHtml(LANGUAGES)}</select>
        </fieldset>
        <span class="muted grow">${t("목소리가 글을 어느 나라 말로 소리 낼지입니다 — 캐릭터가 대답하는 말을 바꾸지는 않습니다. 캐릭터가 쓰는 말에 맞추세요(한국어로 말하면 한국어).")}</span>
      </div>
      ${preview.speedHtml()}
      ${preview.listenHtml()}
      <details class="fold" id="tf-ref-fold">
        <summary>${t("캐릭터 목소리 바꾸기")}</summary>
        <fieldset id="tf-ref-group" ${settingAttrs("TTS_REF_AUDIO_OVERRIDES")}>
          <div class="row">
            <span class="muted grow">${t("감정마다 3~10초짜리 wav 파일과 그 파일에서 하는 말·언어를 정합니다. 비워 두면 기본 목소리를 씁니다.")}</span>
            <button id="tf-ref-reset-all">${t("전부 기본으로")}</button>
          </div>
          <div class="card-note">${t("준비할 녹음: 한 사람이 그 감정으로 말한 3~10초짜리 목소리 파일(wav — 다른 형식이면 녹음 프로그램에서 wav로 다시 저장)과 거기서 실제로 말한 내용입니다. 하나뿐이면 '보통' 줄에만 넣어도 됩니다. 기본 목소리는 일본어 음성이라, 한국어로 말한 파일을 넣으면 한국어가 더 자연스럽습니다.")}</div>
          <div id="tf-ref-rows"></div>
          ${preview.filesNoteHtml()}
        </fieldset>
      </details>
    </div>

    <div class="card" id="tf-tts-gpu-card" data-level="advanced">
      <h3>${t("목소리 그래픽카드")}</h3>
      <fieldset id="tf-tts-gpu-group" ${settingAttrs("TTS_GPU_INDEX")} disabled><legend>${t("목소리에 쓸 그래픽카드")}</legend>
        ${auxGpu.auxSlotsHtml(auxGpu.AUX_TTS)}
      </fieldset>
      <div class="card-note">${t("목소리를 켜 두고 처리 장치가 그래픽카드일 때만 고를 수 있습니다.")}</div>
    </div>

    <div class="card" id="tf-emotion-card" data-level="advanced">
      <div class="row card-head"><h3>${t("감정 분석")}</h3><span class="muted">${t("대화의 감정을 읽어 캐릭터 표정을 고릅니다")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("FILTER_USE_GPU")}><legend>${t("처리 장치")}</legend>
          ${radioHtml("tf-filter-use", t("그래픽카드"), "yes", false)}
          ${radioHtml("tf-filter-use", "CPU", "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-filter-gpu-group" class="grow" ${settingAttrs("FILTER_GPU_INDEX")} disabled><legend>${t("감정 분석에 쓸 그래픽카드")}</legend>
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_FILTER)}
        </fieldset>
      </div>
    </div>`;

  refAudio.renderRefRows();
  document.getElementById("tf-ref-reset-all").addEventListener("click", refAudio.resetAllRefRows);
  document.getElementById("tf-preview-play").addEventListener("click", refAudio.previewFirst);   // 기본 화면 [미리 듣기]
  // 비동기 — 도착하면 '기본' 행을 채운다(줄을 다시 그린다). 프로필을 불러와 새로 읽은 페이지면 그다음에 불러오기의 목소리 파일 경고를 그 줄에
  // 단다 — 알림은 "목소리 파일 N개를 확인하세요"로 짧게 가리켰다(tabs/character/profiles.js, 계획 8)
  const back = reloadState();
  refAudio.loadRefDefaults().then(() => {
    if (back && Array.isArray(back.refWarnings) && back.refWarnings.length) refAudio.showRefWarnings(back.refWarnings);
  });
  preview.init();                      // 미리 듣기 재생기·말 속도 슬라이더↔숫자 칸

  auxGpu.renderAuxSlots(auxGpu.AUX_TTS);
  auxGpu.renderAuxSlots(auxGpu.AUX_FILTER);

  for (const name of ["tf-voice-on", "tf-device"]) radios(name).forEach((r) => r.addEventListener("change", updateTtsUiState));
  radios("tf-filter-use").forEach((r) => r.addEventListener("change", syncFilterGpuSlots));

  // 화면의 기본 체크(목소리 아니오 / 감정 분석 CPU)에 맞춰 종속 그룹 상태를 명시적으로 세워 출발한다
  // — 라디오가 이미 그 값이면 change 이벤트가 오지 않기 때문이다.
  updateTtsUiState();
  syncFilterGpuSlots();

  on("gpu", auxGpu.onGpuTick);
  // API 모드 안내(스펙 2026-09-10 §7-3) — 대화 모델 탭 화면이 보여주는 모드(폼 모드)를 따른다. 전환 저장이
  // 거부된 뒤에도 대화 모델 탭 화면·맨 위 카드 토글(tabs/llm/provider_mode.js)과 같은 모드를 보여야 혼동이 없다. 저장 모드는 "(아직 적용 전)" 판정에만 쓴다.
  window.addEventListener("oma:provider-mode-view", (e) => applyApiNote(e.detail.mode, savedProviderMode));
  // 저사양 프리셋(스펙 4차 §2, 대화 모델 탭 맨 위 카드의 버튼 — tabs/llm/provider_mode.js): dryRun이면 바뀔 항목만 센다, 아니면 실제로 바꾼다.
  // 목소리는 그래픽카드(1)일 때만 CPU(2)로 — 꺼짐(0)은 이미 CPU보다 낮은 상태라 저장되는 값은 그대로 둔다(리뷰 결정 2026-09-10). 다만
  // 꺼진 채 실제로 적용하면 기억해 둔 처리 장치만 조용히 CPU로 바꾼다(나중에 켜도 그래픽카드 메모리를 안 쓰게 — 5a 품질 검토).
  // 라디오를 프로그램적으로 바꾸면 change 이벤트가 오지 않으므로 종속 그룹(언어·GPU 슬롯)을 명시 동기화한다.
  // 저장·재시작은 여기서 하지 않는다 — 폼만 바뀌고 dirty 폴링(1초)이 "설정 적용"을 강조한다.
  window.addEventListener("oma:apply-low-vram-preset", (e) => {
    if (!e.detail) return;              // detail 없는 디스패치는 계약 밖 — 세지도 바꾸지도 않는다
    // 실제 적용이면 바꾸기 직전 값을 detail.prev에 남긴다(§2-4, 바꾼 항목만) — 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)가 기억한다
    const prev = (!e.detail.dryRun && e.detail.prev && typeof e.detail.prev === "object") ? e.detail.prev : null;
    if (currentTtsMode() === 1) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (prev) prev.TTS_MODE = 1;
      if (!e.detail.dryRun) { setTtsMode(2); updateTtsUiState(); }
    } else if (currentTtsMode() === 0 && !e.detail.dryRun) {
      selectDevice(2);   // 꺼진 목소리의 저장값(0)은 그대로 — 기억해 둔 처리 장치만 조용히 CPU로(나중에 켜도 그래픽카드 메모리를 안 쓴다)
    }
    if (getRadio("tf-filter-use")) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (prev) prev.FILTER_USE_GPU = true;
      if (!e.detail.dryRun) { setRadio("tf-filter-use", false); syncFilterGpuSlots(); }
    }
  });
  // 원래대로(§2-4) — detail.values에 자기 키가 있고 현재 값과 다를 때만 센다(dryRun 아니면 적용 + 종속 그룹 동기화).
  // TTS_MODE는 0/1/2 정수, FILTER_USE_GPU는 boolean만 받는다(그 밖의 값은 무시 — 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)가 정화해 보내지만
  // 이벤트 계약상 여기서도 한 번 더 지킨다).
  window.addEventListener("oma:apply-vram-restore", (e) => {
    if (!e.detail || !e.detail.values || typeof e.detail.values !== "object") return;
    const values = e.detail.values;
    const mode = values.TTS_MODE;
    if ((mode === 0 || mode === 1 || mode === 2) && currentTtsMode() !== mode) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (!e.detail.dryRun) { setTtsMode(mode); updateTtsUiState(); }
    }
    if (typeof values.FILTER_USE_GPU === "boolean") {
      const useGpu = values.FILTER_USE_GPU;
      if (getRadio("tf-filter-use") !== useGpu) {
        e.detail.changed = (e.detail.changed || 0) + 1;
        if (!e.detail.dryRun) { setRadio("tf-filter-use", useGpu); syncFilterGpuSlots(); }
      }
    }
  });
  on("status", (s) => { savedProviderMode = (s && s.provider_mode) === "api" ? "api" : "local"; applyApiNote(formProviderMode, savedProviderMode); });
  savedProviderMode = (state && state.status && state.status.provider_mode) === "api" ? "api" : "local";
  applyApiNote(savedProviderMode, savedProviderMode);
}

let formProviderMode = "local";
let savedProviderMode = "local";

/** API 모드 안내 줄 — 폼 모드가 api일 때만 보이고, 저장 모드와 다르면 "(아직 적용 전)"을 붙인다. */
function applyApiNote(formMode, savedMode) {
  formProviderMode = formMode === "api" ? "api" : "local";
  const note = document.getElementById("tf-api-note");
  if (!note) return;
  note.hidden = formProviderMode !== "api";
  const pending = formProviderMode === "api" && savedMode !== "api";
  const text = t("대화는 외부 서비스로 처리하지만 목소리·감정 분석·음성 인식은 이 컴퓨터에서 처리합니다. 그래픽카드 메모리를 아끼려면 대화 모델 탭의 [저사양]을 누르세요.");
  note.textContent = pending ? t("(아직 적용 전) {0}", text) : text;
}

// ── TTS 종속 위젯 활성화 (_update_tts_ui_state 줄 204~221) ───────────────────
// 목소리를 쓰면(그래픽카드/CPU) 처리 장치·언어·말 속도 그룹을, 그래픽카드일 때만 목소리 그래픽카드 슬롯 그룹을 연다.
// 설정 로드(applyConfig)는 필터 설정도 함께 받으므로 목소리를 꺼도 감정 분석은 잠그지 않는다.
/** TTS 모드에 맞춰 처리 장치·언어·말 속도 그룹(켜짐)·목소리 그래픽카드 슬롯 그룹(그래픽카드)의 disabled를 맞춘다. */
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-device-group").disabled = !on;    // 처리 장치 선택은 남겨 둔다 — 다시 켜면 고른 장치로 돌아온다
  document.getElementById("tf-lang-group").disabled = !on;
  document.getElementById("tf-speed-group").disabled = !on;     // 말 속도도 언어처럼 목소리를 쓸 때만 의미가 있다
  // 캐릭터 목소리 줄은 TTS 모드와 무관하게 열어 둔다 — 저장(PUT)이 깨진 경로를 400으로 막으므로
  // 목소리를 끈 상태에서도 [기본으로]로 줄을 되돌릴 수 있어야 한다 (리뷰 2026-08-20).
  document.getElementById("tf-tts-gpu-group").disabled = mode !== 1;
}

// 필터 GPU 사용 여부 → GPU 선택 슬롯 그룹 (_sync_filter_gpu_slots 줄 223~229)
/** 감정 분석 처리 장치 라디오에 맞춰 감정 분석 그래픽카드 슬롯 그룹의 disabled를 맞춘다. */
function syncFilterGpuSlots() {
  document.getElementById("tf-filter-gpu-group").disabled = !getRadio("tf-filter-use");
}

/** 저장되는 TTS 모드(0·1·2) — '목소리 사용'이 아니오면 0, 예면 '처리 장치' 값(1 그래픽카드·2 CPU). */
function currentTtsMode() {
  if (!getRadio("tf-voice-on")) return 0;
  const hit = radios("tf-device").find((r) => r.checked);
  return hit ? parseInt(hit.value, 10) : 1;
}

/** TTS 모드 값을 두 라디오에 나눠 체크한다(change 이벤트는 나지 않는다) — 0이면 처리 장치는 그대로 둔다. */
function setTtsMode(mode) {
  const m = parseInt(mode, 10);
  setRadio("tf-voice-on", m === 1 || m === 2);
  selectDevice(m);
}

/** '처리 장치' 라디오를 값(1 그래픽카드·2 CPU)에 맞춰 체크한다 — 없는 값(0 등)은 그대로 둔다(change 이벤트는 나지 않는다). */
function selectDevice(value) {
  const device = radios("tf-device").find((r) => r.value === String(value));
  if (device) device.checked = true;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
/** 모듈 계약 — TTS·필터·참조 음성 저장 키를 폼에 반영한다(있는 키만). */
export function applyConfig(data) {
  if (!data) return;
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("TTS_LANGUAGE")) setSelect("tf-language", data.TTS_LANGUAGE);
  if (has("TTS_MODE")) setTtsMode(parseInt(data.TTS_MODE, 10) || 0);
  if (has("TTS_GPU_INDEX")) auxGpu.applyAuxGpu(auxGpu.AUX_TTS, parseInt(data.TTS_GPU_INDEX, 10));
  if (has("FILTER_USE_GPU")) setRadio("tf-filter-use", truthy(data.FILTER_USE_GPU));
  if (has("FILTER_GPU_INDEX")) auxGpu.applyAuxGpu(auxGpu.AUX_FILTER, parseInt(data.FILTER_GPU_INDEX, 10));
  if (has("TTS_REF_AUDIO_OVERRIDES")) refAudio.applyRefOverrides(data.TTS_REF_AUDIO_OVERRIDES);
  if (has("TTS_SPEED")) preview.applySpeed(data.TTS_SPEED);

  // 로드 값이 화면의 기본 체크와 같으면 change 이벤트가 오지 않아 종속 그룹이 어긋난다
  // — 원본이 _sync_tts_ui를 항상 부르는 것과 같은 이유로 여기서 명시 동기화한다.
  updateTtsUiState();
  syncFilterGpuSlots();
}

/** 모듈 계약 — 이 탭의 저장 키 7개를 모은다. 순수 읽기. */
export function collectConfig() {
  return {
    TTS_LANGUAGE: document.getElementById("tf-language").value,
    TTS_MODE: currentTtsMode(),
    TTS_GPU_INDEX: auxGpu.collectAuxGpu(auxGpu.AUX_TTS),
    FILTER_USE_GPU: getRadio("tf-filter-use"),
    FILTER_GPU_INDEX: auxGpu.collectAuxGpu(auxGpu.AUX_FILTER),
    TTS_REF_AUDIO_OVERRIDES: refAudio.collectRefOverrides(),
    TTS_SPEED: preview.collectSpeed(),
  };
}

/** 모듈 계약 — 적용 전 검사(보고서 U7 규칙): 바꾼 말 속도가 숫자가 아니거나 0.8~1.3 밖이면 [{message, reveal}]. */
export function validateConfig() {
  return preview.speedProblems();
}

// 저장 결과 훅 (main.js) — 성공이면 warnings(+warnings_i18n), 거부/실패면 error(번역됨)+error_i18n이 온다.
// 둘 다 감정별 목소리 파일 조각("'기쁨' 목소리 파일: 사유" — 서버 템플릿)을 그 감정 줄 옆에 표시한다(이전 저장의 경고는 지운다).
// 템플릿이 없는 글(네트워크 오류 등)은 줄과 무관해 ref_audio.js가 건너뛴다.
/** 저장 결과 훅(main.js) — 참조 음성 경고·거부 사유를 행 옆에 표시한다. 저장된 말 속도는 보낸 폼(sent — main.js가 PUT 본문으로 보낸 설정)의
 *  값이다 — 저장하는 동안 고친 칸(미적용으로 남는다)은 저장값이 아니라 검사를 받는다(7단계 최종 검토). */
export function onSaved(result, sent) {
  const r = result || {};
  if (r.ok) preview.markSpeedSaved(sent && sent.TTS_SPEED);   // 저장한 말 속도를 새 기준으로(바꾸지 않은 저장값은 막지 않는 규칙)
  const items = [];
  (r.warnings || []).forEach((w, i) => items.push((r.warnings_i18n && r.warnings_i18n[i]) || w));
  if (Array.isArray(r.error_i18n)) items.push(...r.error_i18n);
  else if (r.error) items.push(String(r.error));
  refAudio.showRefWarnings(items);
}
