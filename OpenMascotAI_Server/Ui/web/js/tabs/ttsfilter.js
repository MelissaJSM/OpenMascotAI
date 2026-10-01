// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter.js
// TTS/필터 탭 — TTS 모드·언어·웹 검색 사용(장기기억 토글은 기억 탭으로 이동 2026-09-03), TTS/필터 보조 GPU 슬롯 5개.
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
//   · 웹 검색 사용(CHAT_WEB_TOOLS, 기본 네) — 일반 채팅에서 모델이 web_search/read_webpage 도구를
//     스스로 부를지. 아니오면 도구 없는 순수 대화. (검색분류 ONNX 라우터는 2026-09-02 퇴역)
//   · 저사양 프리셋(4차 §2) — 모니터링 탭 버튼이 window 이벤트 oma:apply-low-vram-preset로 알리면
//     TTS GPU→CPU(2, 꺼짐은 유지)·감정분석→CPU로 폼만 바꾼다(detail.dryRun이면 세기만, detail.changed에 누적).
//     실제 적용이면 바꾼 항목의 직전 값을 detail.prev(TTS_MODE·FILTER_USE_GPU)에 남기고, 원래대로(§2-4)는
//     oma:apply-vram-restore의 detail.values로 되돌린다(자기 키가 있고 현재와 다를 때만 세고 적용).
//   · 보조 GPU 슬롯은 ttsfilter/aux_gpu.js, 참조 음성은 ttsfilter/ref_audio.js,
//     라디오/셀렉트 소형 유틸은 ttsfilter/util.js (하위 모듈; UI·동작 불변)
//   · 참조 음성 [미리 듣기](보고서 F18)와 말 속도(TTS_SPEED, F24 — 0.8~1.3 슬라이더·숫자 칸, 적용 전 검사)는 ttsfilter/preview.js.
//     말 속도 묶음은 언어 묶음처럼 TTS가 꺼져 있으면 잠근다(값은 그대로 저장된다).
// EN: TTS/filter tab — TTS mode/language, reference voices (with preview), speaking speed, emotion-filter GPU, web search
//     toggle and RAG test; aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js.
//     main.js calls init/applyConfig/collectConfig/validateConfig/onSaved.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import * as auxGpu from "./ttsfilter/aux_gpu.js";
import * as preview from "./ttsfilter/preview.js";
import * as refAudio from "./ttsfilter/ref_audio.js";
import { radioHtml, optionsHtml, radios, getRadio, setRadio, setSelect, truthy } from "./ttsfilter/util.js";
import { t, tErr, tMsg } from "../i18n.js";

// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20)
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];

// TTS 모드 라디오 — 라벨은 원본 .ui 문구(원문 키 — 그릴 때 t(label)), value는 저장되는 TTS_MODE 값
const TTS_MODES = [
  { value: "1", label: "GPU 모드" }, // loc-key
  { value: "2", label: "CPU 모드" }, // loc-key
  { value: "0", label: "아니오", checked: true },   // loc-key — .ui 기본 체크 = 끄기
];

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM을 조립하고 하위 모듈·라디오·프리셋/모드 이벤트·ws gpu/status를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  auxGpu.initGpuState(state);

  document.getElementById("tab-ttsfilter").innerHTML = `
    <div id="tf-api-note" class="muted" hidden>${t("LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은 이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요.")}</div>
    <div class="card">
      <div class="row"><h3>TTS</h3></div>
      <div class="row">
        <fieldset><legend>${t("TTS 사용")}</legend>
          ${TTS_MODES.map((m) => radioHtml("tf-mode", t(m.label), m.value, m.checked)).join("")}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-lang-group" class="grow" disabled><legend>${t("언어 설정")}</legend>
          <div class="field"><label for="tf-language">${t("언어")}</label>
            <select id="tf-language">${optionsHtml(LANGUAGES)}</select></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-ref-group" class="grow"><legend>${t("감정별 참조 음성 (원샷 클로닝)")}</legend>
          <div class="row">
            <span class="muted grow">${t("감정마다 참조 .wav(PCM 권장, 3~10초)와 그 음성의 대사·언어를 지정합니다. 비워 두면 내장 기본 음성을 씁니다.")}</span>
            <button id="tf-ref-reset-all">${t("전부 기본값")}</button>
          </div>
          <div id="tf-ref-rows"></div>
          ${preview.sentenceHtml()}
        </fieldset>
      </div>
      ${preview.speedHtml()}
      <div class="row">
        <fieldset id="tf-tts-gpu-group" class="grow" disabled><legend>${t("TTS GPU 선택")}</legend>
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_TTS)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("감정분석")}</h3>
      <div class="row">
        <fieldset><legend>${t("GPU 사용")}</legend>
          ${radioHtml("tf-filter-use", t("GPU 사용"), "yes", false)}
          ${radioHtml("tf-filter-use", t("CPU 모드"), "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-filter-gpu-group" class="grow" disabled><legend>${t("GPU 선택")}</legend>
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_FILTER)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("웹 검색")}</h3>
      <div class="row">
        <fieldset><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("tf-web", t("예"), "yes", true)}
          ${radioHtml("tf-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("일반 채팅에서 모델이 필요할 때 스스로 웹을 검색합니다(자비스 모드는 항상 사용). 아니오면 검색 없이 대화만 합니다.")}</span>
      </div>
      <div class="row">
        <button id="tf-rag-test">${t("RAG 테스트")}</button>
        <span id="tf-rag-result" class="muted">${t("결과 : (버튼을 누르면 ddgs 웹 검색을 1회 실행합니다)")}</span>
      </div>
    </div>`;

  refAudio.renderRefRows();
  document.getElementById("tf-ref-reset-all").addEventListener("click", refAudio.resetAllRefRows);
  refAudio.loadRefDefaults();          // 비동기 — 도착하면 '기본' 행을 채운다
  preview.init();                      // 미리 듣기 재생기·말 속도 슬라이더↔숫자 칸

  auxGpu.renderAuxSlots(auxGpu.AUX_TTS);
  auxGpu.renderAuxSlots(auxGpu.AUX_FILTER);

  radios("tf-mode").forEach((r) => r.addEventListener("change", updateTtsUiState));
  radios("tf-filter-use").forEach((r) => r.addEventListener("change", syncFilterGpuSlots));
  document.getElementById("tf-rag-test").addEventListener("click", onRagTest);

  // .ui 기본 체크(끄기 / CPU 모드)에 맞춰 종속 그룹 상태를 명시적으로 세워 출발한다
  // — 라디오가 이미 그 값이면 change 이벤트가 오지 않기 때문이다.
  updateTtsUiState();
  syncFilterGpuSlots();

  on("gpu", auxGpu.onGpuTick);
  // API 모드 안내(스펙 2026-09-10 §7-3) — LLM 탭 화면이 보여주는 모드(폼 모드)를 따른다. 전환 저장이
  // 거부된 뒤에도 LLM 탭·모니터링 토글과 같은 모드를 보여야 혼동이 없다. 저장 모드는 "(아직 적용 전)" 판정에만 쓴다.
  window.addEventListener("oma:provider-mode-view", (e) => applyApiNote(e.detail.mode, savedProviderMode));
  // 저사양 프리셋(스펙 4차 §2, 모니터링 탭 버튼): dryRun이면 바뀔 항목만 센다, 아니면 실제로 바꾼다.
  // TTS는 GPU(1)일 때만 CPU(2)로 — 꺼짐(0)은 이미 CPU보다 낮은 상태라 그대로 둔다(리뷰 결정 2026-09-10).
  // 라디오를 프로그램적으로 바꾸면 change 이벤트가 오지 않으므로 종속 그룹(언어·GPU 슬롯)을 명시 동기화한다.
  // 저장·재시작은 여기서 하지 않는다 — 폼만 바뀌고 dirty 폴링(1초)이 "설정 적용"을 강조한다.
  window.addEventListener("oma:apply-low-vram-preset", (e) => {
    if (!e.detail) return;              // detail 없는 디스패치는 계약 밖 — 세지도 바꾸지도 않는다
    // 실제 적용이면 바꾸기 직전 값을 detail.prev에 남긴다(§2-4, 바꾼 항목만) — 모니터링 탭이 기억한다
    const prev = (!e.detail.dryRun && e.detail.prev && typeof e.detail.prev === "object") ? e.detail.prev : null;
    if (currentTtsMode() === 1) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (prev) prev.TTS_MODE = 1;
      if (!e.detail.dryRun) { setTtsMode(2); updateTtsUiState(); }
    }
    if (getRadio("tf-filter-use")) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      if (prev) prev.FILTER_USE_GPU = true;
      if (!e.detail.dryRun) { setRadio("tf-filter-use", false); syncFilterGpuSlots(); }
    }
  });
  // 원래대로(§2-4) — detail.values에 자기 키가 있고 현재 값과 다를 때만 센다(dryRun 아니면 적용 + 종속 그룹 동기화).
  // TTS_MODE는 0/1/2 정수, FILTER_USE_GPU는 boolean만 받는다(그 밖의 값은 무시 — 모니터링 탭이 정화해 보내지만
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
  const text = t("LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은 이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요.");
  note.textContent = pending ? t("(아직 적용 전) {0}", text) : text;
}

// ── RAG 진단 ─────────────────────────────────────────────────────────────────
// ddgs 웹 검색 1회를 실제로 실행해 검색 차단 환경(방화벽·네트워크)을 진단한다.
// 첫 실행은 ddgs 지연 import 때문에 몇 초 걸릴 수 있다 (서버가 20초 타임아웃 보유).
/** [RAG 테스트] — POST /api/rag/test로 ddgs 검색 1회를 실행해 결과를 표시한다. */
async function onRagTest() {
  const button = document.getElementById("tf-rag-test");
  const result = document.getElementById("tf-rag-result");
  button.disabled = true;
  result.textContent = t("결과 : 검색 중... (첫 실행은 몇 초 걸립니다)");
  result.className = "muted";
  try {
    const out = await api.post("/api/rag/test");
    if (out && out.ok) {
      result.textContent =
        t("결과 : OK — {0}건, {1}ms (첫 결과: {2})", out.count ?? "", out.elapsed_ms ?? "", out.first_title ?? "");
      result.className = "log-success";
    } else {
      result.textContent = t("결과 : FAIL — {0}", (out && out.error) ? tMsg(out, "error") : t("알 수 없는 오류"));
      result.className = "log-error";
    }
  } catch (err) {
    result.textContent = t("결과 : FAIL — {0}", tErr(err));
    result.className = "log-error";
  } finally {
    button.disabled = false;
  }
}

// ── TTS 종속 위젯 활성화 (_update_tts_ui_state 줄 204~221) ───────────────────
// TTS가 켜져(GPU/CPU) 있으면 언어 그룹을, GPU 모드일 때만 TTS GPU 슬롯 그룹을 연다.
// 설정 로드(applyConfig)는 필터 설정도 함께 받으므로 TTS가 꺼져도 잠그지 않는다.
/** TTS 모드에 맞춰 언어 그룹(켜짐)·TTS GPU 슬롯 그룹(GPU 모드)의 disabled를 맞춘다. */
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-lang-group").disabled = !on;
  document.getElementById("tf-speed-group").disabled = !on;     // 말 속도도 언어처럼 TTS가 켜져 있을 때만 의미가 있다
  // 참조 음성 그룹은 TTS 모드와 무관하게 열어 둔다 — 저장(PUT)이 깨진 경로를 400으로 막으므로
  // TTS가 꺼진 상태에서도 [기본값]으로 행을 되돌릴 수 있어야 한다 (리뷰 2026-08-20).
  document.getElementById("tf-tts-gpu-group").disabled = mode !== 1;
}

// 필터 GPU 사용 여부 → GPU 선택 슬롯 그룹 (_sync_filter_gpu_slots 줄 223~229)
/** 감정분석 GPU 사용 라디오에 맞춰 필터 GPU 슬롯 그룹의 disabled를 맞춘다. */
function syncFilterGpuSlots() {
  document.getElementById("tf-filter-gpu-group").disabled = !getRadio("tf-filter-use");
}

/** 체크된 TTS 모드 라디오 값(0·1·2). */
function currentTtsMode() {
  const hit = radios("tf-mode").find((r) => r.checked);
  return hit ? parseInt(hit.value, 10) : 0;
}

/** TTS 모드 라디오를 값에 맞춰 체크한다(change 이벤트는 나지 않는다). */
function setTtsMode(mode) {
  const target = radios("tf-mode").find((r) => r.value === String(mode));
  if (target) target.checked = true;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
/** 모듈 계약 — TTS·필터·웹 검색·참조 음성 저장 키를 폼에 반영한다(있는 키만). */
export function applyConfig(data) {
  if (!data) return;
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("TTS_LANGUAGE")) setSelect("tf-language", data.TTS_LANGUAGE);
  if (has("CHAT_WEB_TOOLS")) setRadio("tf-web", truthy(data.CHAT_WEB_TOOLS));
  if (has("TTS_MODE")) setTtsMode(parseInt(data.TTS_MODE, 10) || 0);
  if (has("TTS_GPU_INDEX")) auxGpu.applyAuxGpu(auxGpu.AUX_TTS, parseInt(data.TTS_GPU_INDEX, 10));
  if (has("FILTER_USE_GPU")) setRadio("tf-filter-use", truthy(data.FILTER_USE_GPU));
  if (has("FILTER_GPU_INDEX")) auxGpu.applyAuxGpu(auxGpu.AUX_FILTER, parseInt(data.FILTER_GPU_INDEX, 10));
  if (has("TTS_REF_AUDIO_OVERRIDES")) refAudio.applyRefOverrides(data.TTS_REF_AUDIO_OVERRIDES);
  if (has("TTS_SPEED")) preview.applySpeed(data.TTS_SPEED);

  // 로드 값이 .ui 기본 체크와 같으면 change 이벤트가 오지 않아 종속 그룹이 어긋난다
  // — 원본이 _sync_tts_ui를 항상 부르는 것과 같은 이유로 여기서 명시 동기화한다.
  updateTtsUiState();
  syncFilterGpuSlots();
}

/** 모듈 계약 — 이 탭의 저장 키 8개를 모은다. 순수 읽기. */
export function collectConfig() {
  return {
    TTS_LANGUAGE: document.getElementById("tf-language").value,
    CHAT_WEB_TOOLS: getRadio("tf-web"),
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
// 둘 다 "참조 음성[감정키]: 사유" 조각을 행 옆에 표시한다 (이전 저장의 경고는 지운다).
// 템플릿이 있으면 템플릿으로(번역), 없으면(구 서버·네트워크 오류) 한국어 원문을 파싱한다.
/** 저장 결과 훅(main.js) — 참조 음성 경고·거부 사유를 행 옆에 표시한다. */
export function onSaved(result) {
  const r = result || {};
  if (r.ok) preview.markSpeedSaved();      // 저장한 말 속도를 새 기준으로(바꾸지 않은 저장값은 막지 않는 규칙)
  const items = [];
  (r.warnings || []).forEach((w, i) => items.push((r.warnings_i18n && r.warnings_i18n[i]) || w));
  if (Array.isArray(r.error_i18n)) items.push(...r.error_i18n);
  else if (r.error) items.push(String(r.error));
  refAudio.showRefWarnings(items);
}
