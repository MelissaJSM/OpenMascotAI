// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm.js
// 대화 모델 탭(사이드바 data-tab="llm", 스펙 2026-10-13 control-panel-ui §4-1) — 맨 위 '어디서 대화를 처리할까요?'(llm/provider_mode.js),
// 이 컴퓨터 화면(#llm-local-view)과 외부 서비스 화면(#llm-api-view, llm/api_view.js), 맨 아래 '대화 기능'(웹 검색 — llm/web_search.js,
// 로컬·API 두 화면 아래에 하나). 이 컴퓨터 화면의 기본 화면은 '대화 모델' 카드 하나(대화 모델·캐릭터 말투(LoRA) 드롭다운·
// [목록 새로고침]·[모델 폴더 열기] — llm/model_select.js). 고급 화면('고급 설정 보기' — 카드에 data-level="advanced")에 '성능·메모리'
// (컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성(MTP)·SWA), '그래픽카드 세부'(실행 백엔드·카드별 사용/비율 — llm/gpu.js·분할
// 방식·합친 모델 줄 — 텐서 병렬이거나 합친 모델 파일이 있거나 만드는 중일 때), '샘플링'([기본값으로]) 카드. 칸마다 levels.js
// settingAttrs로 설정 키 표시(data-setting, 고급 키면 data-level)를 단다 — 숨긴 값 알림·칸까지 옮기기가 그 표시로 칸을 찾는다.
//   · 대화 모델 고르기는 Models/LLM/ 폴더 드롭다운(llm/model_select.js) — 찾기/자동 선택/해제 없음(2026-09-02)
//   · 순정 모드 라디오는 캐릭터 말투(LoRA) "없음 (원래 말투)"로 흡수됐다
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · 실행 백엔드(BACKEND: 자동·Vulkan·CUDA)·다중 GPU 분할 방식(SPLIT_MODE: 레이어·텐서 — 옛 row는 서버가 tensor로 읽는다)
//     드롭다운은 '그래픽카드 세부' 카드에 있다 — 텐서 병렬은 CUDA + GPU 2장 이상에서만 활성이고,
//     실행 중인 백엔드는 ws "status"의 llm_backend로 그 카드 머리에 표시한다
//     (스펙 2026-09-07 §5-2). 텐서 병렬 + 캐릭터 말투(LoRA)는 합친 모델(model_select의 합친 모델 줄, 스펙 2026-10-10 lora-merge)이
//     있어야 서버가 뜬다 — 없거나 다르면 분할 방식 옆에 합치기 상태에 맞는 경고(mergeWarning — 합친 모델 줄의 버튼 이름으로,
//     updateBackendControls, oma:lora-merge-changed). 분할 방식은 합친 모델 줄에도 알린다(setSplitMode — 레이어 분할이면 그 줄은 쓰지 않는
//     합친 모델을 지우라고만 한다).
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · 프로바이더 모드(LLM_PROVIDER_MODE: local·api, 스펙 2026-09-10 §7-2) — 로컬 화면(#llm-local-view)과
//     API 화면(#llm-api-view, llm/api_view.js)이 둘 다 DOM에 있고 하나만 보인다. 모드 값은 숨은
//     #llm-provider-mode에 있으며 collectConfig는 양쪽 키를 항상 낸다(샘플링 4종만 보이는 화면 값).
//     화면 전환(setProviderMode)은 맨 위 '어디서 대화를 처리할까요?' 카드(llm/provider_mode.js — 2단계에서 모니터링에서 옮김)의
//     고르기(main.js — 폼만 바꾼다)·설정 로드가 부르고, 저장은 [설정 적용](바뀌었으면 그 결과를 묻는 창 — 스펙 2026-10-13 control-panel-ui
//     §5-2). 그 카드에 저사양·원래대로 묶음도 있다(폼이 API일 때). 모델 없이 외부 서비스를 고르면 main.js가 안내 카드를 켜고
//     (apiModelId·showApiSetupNote, 보고서 U6), 모델을 고르기 전에는 [설정 적용]을 막는다(validateConfig — 서버도 거부한다).
//   · 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 기본 화면 '대화 모델' 카드에 쉬운 말 묶음(llm/estimate.js — "예상 N / M GB — 여유 있음"·
//     부품별 쉬운 이름·"대략적인 값", 스펙 2026-10-13 control-panel-ui §4-1), 고급 '그래픽카드 세부' 카드 슬롯마다 카드별 줄(llm/gpu.js).
//     main.js가 setConfigCollector(collectAll)로 주입한 전체 폼 수집 함수로 POST /api/llm/vram-estimate를
//     0.5초 디바운스 조회한다(다른 탭의 TTS·ASR 값도 계산에 들어간다). 트리거 = 이 탭의 input/change·
//     탭 표시(oma:tab-shown)·저사양 프리셋 적용(oma:apply-low-vram-preset)·원래대로 적용(oma:apply-vram-restore)·
//     GPU 목록 변경·설정 로드. 폴링 없음.
//   · 숫자 칸(보고서 U7) — 범위는 API 화면·서버 검증(config_service.NUMBER_RULES)과 같다. change 때 칸 옆에 사유를 보이고
//     (num_field.js), [설정 적용]은 바꾼 값이 범위 밖이면 막는다(validateConfig — main.js가 부른다). 저장돼 있던 값이 범위
//     밖이면 경고만. 컨텍스트는 단위(토큰)와 자비스 하한 경고(도구 목록 + 3,000, /api/state.jarvis_context)를 붙인다.
//   · 화면 구성(보고서 U9) — 카드마다 설명서(docs/manual/ko/server/llm.md)의 쉬운 문장 한 줄. 고급 카드 셋은 '고급 설정 보기'를 켜야
//     보인다(예전 <details> "고급 설정" 접기 대신 — 스펙 2026-10-13 control-panel-ui §4-1). id·#tab-llm 이벤트 위임은 그대로다.
// GPU 슬롯 로직은 llm/gpu.js에 있다.
// EN: Chat-model tab — the "where" card, the this-computer view (basic: the chat model + character style (LoRA) card; advanced
//     cards shown by "Show advanced": performance & memory, graphics-card details with the merged-model line, sampling with a
//     reset button), the external-service view, the chat-features card, numeric field checks and the debounced VRAM estimate.
//     Fields carry data-setting markers from levels.js settingAttrs. main.js calls init/applyConfig/collectConfig/onSaved/
//     validateConfig/setProviderMode/setConfigCollector.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import * as dirty from "../dirty.js";
import { notify } from "../notice.js";
import { ESSENTIAL_NAMES } from "../essentials.js";
import { problemOf, rawOf, renderReason, revealField, sameValue } from "../num_field.js";
import { settingAttrs } from "../levels.js";
import * as estimate from "./llm/estimate.js";
import * as gpu from "./llm/gpu.js";
import * as modelSelect from "./llm/model_select.js";
import * as apiView from "./llm/api_view.js";
import * as modeCard from "./llm/provider_mode.js";
import * as webSearch from "./llm/web_search.js";
import { appendLog } from "./logs.js";
import { t, tErr, tMsg } from "../i18n.js";

// 숫자 입력 — 범위는 API 화면(api_view.js)·서버 검증(config_service.NUMBER_RULES)과 같다(보고서 U7, 정적 테스트가 대조한다).
// def(빈 칸이 쓰는 값)는 DB 기본값(sql_schema serverSettings DEFAULT)과 같다 — 새 설치의 첫 [설정 적용]이 그 값을 저장한다.
// CONTEXT의 def는 서버 코드 기본값(server_config.LLM.CONTEXT = serverSettings.context_length DDL DEFAULT = 13312) —
// 자비스 도구 카탈로그가 프롬프트에서 8천 토큰 넘게 먹어 작은 값으로는 대화가 성립하지 않는다(2026-08-27). step 256은
// 컨텍스트 값 관례(256의 배수)에 맞춘 화살표 간격이다(직접 입력은 아무 정수나 된다).
const PARAM_NUMS = [
  { key: "CONTEXT", id: "context", label: "컨텍스트", min: 2048, max: 262144, step: 256, def: 13312, int: true, unit: "토큰" }, // loc-key
  { key: "GPU_LAYERS", id: "gpu-layers", label: "GPU 레이어", min: -1, max: 999, step: 1, def: -1, int: true }, // loc-key
];
const SAMPLING_NUMS = [
  { key: "LLM_TEMPERATURE", id: "temperature", label: "Temperature", min: 0, max: 2, step: 0.1, def: 0.8 },
  { key: "LLM_TOP_K", id: "top-k", label: "Top K", min: 0, max: 200, step: 1, def: 40, int: true },
  { key: "LLM_TOP_P", id: "top-p", label: "Top P", min: 0, max: 1, step: 0.01, def: 0.9 },
  { key: "LLM_MIN_P", id: "min-p", label: "Min P", min: 0, max: 1, step: 0.01, def: 0.05 },
  { key: "LLM_REPETITION_PENALTY", id: "rep-penalty", label: "Repetition Penalty", min: 0.5, max: 2, step: 0.01, def: 1.05 },
  { key: "LLM_PRESENCE_PENALTY", id: "pre-penalty", label: "Presence Penalty", min: -2, max: 2, step: 0.01, def: 0 },
  { key: "LLM_FREQUENCY_PENALTY", id: "freq-penalty", label: "Frequency Penalty", min: -2, max: 2, step: 0.01, def: 0 },
];
// API 화면에 같은 키의 칸이 있는 샘플링 4종 — API 모드에서는 그 칸 값이 저장되므로 로컬 칸은 보내지도 검사하지도 않는다
const SHARED_SAMPLING = ["LLM_TEMPERATURE", "LLM_TOP_P", "LLM_PRESENCE_PENALTY", "LLM_FREQUENCY_PENALTY"];

let savedNums = {};             // 마지막으로 불러오거나 저장한 숫자 설정 값(키 → 값) — "바꾸지 않은 저장값"(경고만) 판정
let jarvisContext = null;       // /api/state.jarvis_context — {tools, history, min}, 못 받으면 null(경고 생략)
let threadMax = 1;              // 이 PC 코어 수(state.cpu_count) — CPU 스레드 선택지 상한, 넘는 저장값은 임시 항목 + 경고
// 기존 콤보박스(.ui) 항목 그대로 소문자다 — 저장 값이 그대로 llama-server의
// --cache-type-k/v로 흘러가므로(Core/LlamaCpp/gpu_config.normalize_cache_type) 표기를 바꾸지 않는다
const CACHE_QUANTS = ["f16", "q8_0", "q4_0"];

// ── 실행 백엔드 상태 (스펙 2026-09-07 §5-2) ──────────────────────────────────
// OS 게이트만 본다 — 이 OS에서 CUDA 프리빌드를 쓸 수 있는가(Windows).
// GPU·드라이버 자격은 /api/state.cuda_availability가 따로 판정한다(다운로드 탭 행 제목).
let cudaSupported = false;      // /api/state.cuda_supported
let installedBuilds = {};       // /api/state.llama_installed_builds — {vulkan, cuda, cuda_version}

// 사용자 안내는 기록·진단 탭의 System 로그창에 남긴다 (llm/gpu.js의 log와 같은 래퍼)
/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

// ── 예상 VRAM(스펙 2026-09-10 4차 §3-4) ─────────────────────────────────────
// main.js가 주입한 전체 폼 수집 함수(collectAll)로 /api/llm/vram-estimate를 0.5초 디바운스 조회한다.
// 탭 모듈은 main.js를 import하지 않으므로(순환 금지) 수집 함수는 주입받는다. 응답 순번(estimateSeq)은
// 3차 사용량 카드(logs/usage.js refreshUsage)와 같은 패턴 — 늦게 온 옛 응답이 새 줄을 덮지 않게 한다.
const ESTIMATE_DEBOUNCE_MS = 500;
let collectAllConfig = null;
let estimateTimer = null;
let estimateSeq = 0;

/** main.js가 전체 폼 수집 함수를 주입한다 — 주입 즉시 첫 예상 VRAM 조회를 예약한다. */
export function setConfigCollector(fn) { collectAllConfig = fn; scheduleEstimate(); }

/** 예상 VRAM 조회를 0.5초 디바운스로 예약한다(수집 함수가 아직 없으면 무시). */
function scheduleEstimate() {
  if (!collectAllConfig) return;
  clearTimeout(estimateTimer);
  estimateTimer = setTimeout(refreshEstimate, ESTIMATE_DEBOUNCE_MS);
}

/** POST /api/llm/vram-estimate를 불러 '대화 모델' 카드의 쉬운 예상 묶음(llm/estimate.js)과 고급 카드의 카드별 줄(llm/gpu.js)을
 *  갱신한다. 늦게 온 옛 응답은 버린다. 조회 자체가 실패하면 카드별 줄은 비우고 쉬운 묶음은 실패 한 줄('▸ 자세히'에 사유). */
async function refreshEstimate() {
  if (!collectAllConfig) return;
  const seq = ++estimateSeq;
  let data;
  const body = collectAllConfig();
  delete body.API_KEY;                 // 키 칸의 글은 예상과 무관하다 — 키를 다른 요청에 싣지 않는다([설정 적용]만 보낸다)
  try {
    data = await api.post("/api/llm/vram-estimate", body);
  } catch (err) {
    if (seq !== estimateSeq) return;
    gpu.renderEstimate(null);        // 조회 실패 — 줄을 비운다(추정은 곁가지, 카드를 깨지 않는다)
    estimate.renderError(err);
    return;
  }
  if (seq !== estimateSeq) return;   // 더 새 요청이 나갔다 — 늦게 온 응답은 버린다
  gpu.renderEstimate(data);
  estimate.render(data, gpu.gpuInfos());   // 카드 이름·번호는 고급 카드 줄과 같은 목록 순서로
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM(로컬·API 화면)을 조립하고 하위 모듈·ws·백엔드 드롭다운·예상 VRAM 트리거를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  gpu.initGpuState(state);
  const cpuCount = (state && state.cpu_count) || 1;
  threadMax = Math.max(1, cpuCount);

  document.getElementById("tab-llm").innerHTML = `
    <input type="hidden" id="llm-provider-mode" value="local">
    ${modeCard.cardHtml()}
    <div id="llm-local-view">
    <div class="card" id="llm-model-card">
      <h3>${t("대화 모델")}</h3>
      ${modelSelect.html()}
      ${estimate.html()}
      <div class="card-note">${t("캐릭터 말투(LoRA)는 캐릭터의 말버릇을 입히는 파일입니다 — '없음 (원래 말투)'를 고르면 모델의 원래 말투로 대화합니다.")}</div>
      <div class="card-note">${t("직접 구한 대화 모델은 모델마다 폴더 하나에 담아 다른 대화 모델 폴더들 옆에 넣으세요 — [모델 폴더 열기]는 고른 모델의 폴더를 엽니다(고른 모델이 없으면 모델 폴더들이 있는 곳을 엽니다).")}</div>
    </div>

    <div class="card" id="llm-perf" data-level="advanced">
      <h3>${t("성능·메모리")}</h3>
      <div class="row">
        ${numFieldHtml(PARAM_NUMS[0])}
        <div class="field" ${settingAttrs("CPU_THREADS")}><label for="llm-threads">${t("CPU 스레드")}</label>
          <select id="llm-threads" aria-describedby="llm-threads-reason">${optionsHtml(threadOptions(cpuCount))}</select>
          <span class="num-reason" id="llm-threads-reason"></span></div>
      </div>
      <div id="llm-context-jarvis" class="num-reason warn" aria-live="polite"></div>
      <div class="row">
        <div class="field" ${settingAttrs("CACHE_QUANT")}><label for="llm-cache-quant">${t("캐시 양자화")}</label>
          <select id="llm-cache-quant">${optionsHtml(CACHE_QUANTS)}</select></div>
        ${numFieldHtml(PARAM_NUMS[1])}
      </div>
      <div class="row">
        ${modelSelect.mtpHtml(radioHtml)}
        <fieldset ${settingAttrs("SWA_FULL")} title="${t("요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.")}">
          <legend>${t("SWA 전체 캐시 (--swa-full)")}</legend>
          ${radioHtml("llm-swa", t("예"), "yes", false)}
          ${radioHtml("llm-swa", t("아니오"), "no", true)}
        </fieldset>
      </div>
      <div class="card-note">${t("컨텍스트는 한 번에 기억할 수 있는 대화의 길이(토큰)입니다. 그래픽카드 메모리에 가장 크게 영향을 주니 모자라면 여기부터 줄이세요. CPU 스레드는 모델을 전부 그래픽카드에 올리면 거의 영향이 없습니다.")}</div>
      <div class="card-note">${t("캐시 양자화를 f16에서 q8_0으로 바꾸면 캐시 메모리가 절반 가까이 줄고 답의 품질은 거의 그대로입니다. GPU 레이어는 몇 층을 그래픽카드에 올릴지 정합니다(-1이면 전부).")}</div>
      <div class="card-note">${t("빠른 생성(MTP)은 답을 미리 짐작해 속도를 올립니다(모델 폴더에 그 파일이 있을 때만). SWA 전체 캐시는 요청마다 붙는 지연을 줄이지만 그래픽카드 메모리를 크게 더 씁니다 — 메모리가 아주 넉넉할 때만 켜세요.")}</div>
    </div>

    <div class="card" id="llm-gpu-card" data-level="advanced">
      <div class="row card-head"><h3>${t("그래픽카드 세부")}</h3>
        <span id="llm-backend-active" class="muted"></span></div>
      <div class="row">
        <div class="field" ${settingAttrs("BACKEND")} title="${t("자동: 선택 GPU가 전부 NVIDIA이고 llama.cpp (CUDA)가 설치돼 있으면 CUDA, 아니면 Vulkan. CUDA 기동에 실패하면 자동 모드에서만 Vulkan으로 한 번 재시도합니다.")}">
          <label for="llm-backend">${t("실행 백엔드")}</label>
          <select id="llm-backend">
            <option value="auto">${t("자동")}</option>
            <option value="vulkan">Vulkan</option>
            <option value="cuda">CUDA</option>
          </select></div>
        <span id="llm-backend-note" class="muted"></span>
      </div>
      <div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>
      <div class="row">
        <div class="field" ${settingAttrs("SPLIT_MODE")} title="${t("텐서 병렬(실험)은 CUDA + GPU 2장 이상에서만. 가중치와 KV 캐시를 카드들에 나눠 동시에 계산합니다. llama.cpp의 실험 기능이라 서버가 뜨지 않으면 레이어 분할로 두세요.")}">
          <label for="llm-split-mode">${t("다중 GPU 분할 방식")}</label>
          <select id="llm-split-mode">
            <option value="layer">${t("레이어 분할")}</option>
            <option value="tensor">${t("텐서 병렬(실험)")}</option>
          </select></div>
        <span id="llm-split-note" class="muted"></span>
      </div>
      <div id="llm-merge-wrap" hidden>${modelSelect.mergeHtml()}</div>
      <div class="card-note">${t("실행 백엔드는 자동으로 두는 것을 권합니다. 카드가 여러 장이면 사용 체크와 비율로 몫을 나눕니다.")}</div>
      <div class="card-note">${t("텐서 병렬은 CUDA에서 카드가 두 장 이상일 때만 고를 수 있습니다. Vulkan에서는 레이어 분할로 돌아갑니다.")}</div>
    </div>

    <div class="card" id="llm-sampling" data-level="advanced">
      <div class="row card-head"><h3>${t("샘플링")}</h3><span class="spacer"></span>
        <button id="llm-sampling-defaults" title="${t("샘플링 일곱 칸을 기본값으로 되돌립니다. [설정 적용]을 눌러야 저장됩니다.")}">${t("기본값으로")}</button></div>
      <div class="row">${SAMPLING_NUMS.map(numFieldHtml).join("")}</div>
      <div class="card-note">${t("대부분은 기본값 그대로 두면 됩니다. 같은 말을 반복하면 Repetition Penalty를 1.1 정도로 올리고, 엉뚱한 소리를 하면 Temperature를 0.6 정도로 낮춰 보세요.")}</div>
    </div>
    </div>
    <div id="llm-api-view" hidden>${apiView.html()}</div>
    ${webSearch.cardHtml()}`;

  modeCard.init(state);                  // 맨 위 카드 — [이 컴퓨터]/[외부 서비스]는 main.js에 전환 요청, 저사양·원래대로는 폼만 바꾼다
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
  document.getElementById("llm-split-mode").addEventListener("change", updateBackendControls);
  window.addEventListener("oma:lora-merge-changed", updateBackendControls);   // 합친 모델 상태가 바뀌면 경고도 다시
  gpu.onSelectionChanged(updateBackendControls);
  on("status", (s) => applyBackendStatus(s));
  applyBackendStatus(state && state.status);
  updateBackendControls();

  // 예상 VRAM 트리거(§3-4) — 이 탭의 폼 변경(합성 이벤트 포함: 프리셋 적용이 값을 바꾸고 input을 쏜다),
  // 탭 표시(다른 탭의 TTS·ASR 값이 바뀌었을 수 있다), 저사양 프리셋 적용(dryRun은 미리보기라 제외),
  // GPU 목록 서명 변경. 첫 조회는 main.js의 setConfigCollector가 잡는다.
  // API 키 입력칸(#api-key)은 예상 VRAM과 무관하고 글자마다 input이 오므로 제외(키 입력마다 POST 방지).
  // '대화 기능' 카드의 웹 검색 사용 라디오(name="llm-web", llm/web_search.js)도 그래픽카드 메모리와 무관하다 — 제외.
  const tab = document.getElementById("tab-llm");
  /** 탭 안 input/change — API 키 입력칸·웹 검색 라디오만 빼고 예상 VRAM 재조회를 예약한다. */
  const onFormChange = (e) => {
    if (e.target && (e.target.id === "api-key" || e.target.name === "llm-web")) return;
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

  // 숫자 칸 사유(보고서 U7) — 값을 바꾸고 칸을 떠날 때(change) 칸 옆에 사유를 보인다. 같은 위임 리스너가 로컬·API 두 화면을 맡는다
  jarvisContext = (state && state.jarvis_context) || null;
  tab.addEventListener("change", (e) => {
    const f = e.target && e.target.dataset ? fieldOf(e.target.dataset.num, e.target.id) : null;
    if (!f) return;
    renderFieldReason(f);
    if (f.key === "CONTEXT") renderJarvisHint();
  });
  document.getElementById("llm-sampling-defaults").addEventListener("click", resetSamplingDefaults);
  document.getElementById("llm-threads").addEventListener("change", renderThreadsReason);
}

// ── 숫자 칸 검사(보고서 U7) ─────────────────────────────────────────────────
/** 로컬 화면 칸 정의에 요소 id를 붙인 목록(검사·사유 표시용). */
function localFields() {
  return PARAM_NUMS.concat(SAMPLING_NUMS).map((f) => ({ ...f, el: `llm-${f.id}`, view: "local" }));
}

/** 이번 [설정 적용]에 실릴 숫자 칸 — collectConfig와 같은 규칙(API 모드면 샘플링 4종은 API 화면 칸, 로컬 화면 칸은 뺀다). */
function sentFields() {
  const api = providerMode() === "api";
  const local = localFields().filter((f) => !(api && SHARED_SAMPLING.includes(f.key)));
  const remote = apiView.numFields().filter((f) => api || !SHARED_SAMPLING.includes(f.key));
  return local.concat(remote);
}

/** 칸 요소(data-num 키·id)에 맞는 칸 정의 — 로컬·API 화면 모두에서 찾는다. 없으면 null. */
function fieldOf(key, id) {
  if (!key) return null;
  return localFields().concat(apiView.numFields()).find((f) => f.key === key && f.el === id) || null;
}

/** 칸 하나의 사유 줄을 그린다(num_field.renderReason). 저장값은 마지막으로 불러오거나 저장한 값. */
function renderFieldReason(f) {
  const input = document.getElementById(f.el);
  if (input) renderReason(f, input, document.getElementById(`${f.el}-reason`), savedNums[f.key]);
}

/** 모든 숫자 칸의 사유를 다시 그린다(설정 로드·저장·기본값 되돌리기 뒤). 고급 카드 안 경고는 '고급 설정 보기'를 켜야 보인다 —
 *  기본 화면에서는 탭 아래 숨긴 값 알림이 기본값과 다른 고급 값을 알린다(스펙 2026-10-13 control-panel-ui §4 공통). */
function renderAllReasons() {
  for (const f of localFields().concat(apiView.numFields())) renderFieldReason(f);
  renderJarvisHint();
}

/** 컨텍스트 칸 아래 자비스 하한 경고 — 로컬 컨텍스트가 도구 목록 + 3,000토큰보다 작으면(서버가 준 기준) 한 줄. */
function renderJarvisHint() {
  const el = document.getElementById("llm-context-jarvis");
  if (!el) return;
  const input = document.getElementById("llm-context");
  const value = input ? Number(input.value) : NaN;
  const floor = jarvisContext && jarvisContext.min;
  el.textContent = (floor && Number.isFinite(value) && input.value !== "" && value < floor)
    ? t("자비스를 쓰려면 적어도 {0} 토큰이 필요합니다(도구 설명 약 {1} + 대화 기록 3,000). 이보다 작으면 도구를 제대로 못 쓸 수 있습니다.",
        floor.toLocaleString("ko-KR"), Number(jarvisContext.tools).toLocaleString("ko-KR"))
    : "";
}

/** 모듈 계약(main.js) — 적용을 막을 문제 [{message, reveal, key?, input?, label?, reason?, view?, where?}](key·input — main.js가 숨은 고급 칸인지
 * 보고 쉬운 이름으로 말한다, label — 그 칸의 이름표, reason — 칸의 사유(범위 밖이면 넣을 수 있는 범위 — main.js의 '고급 설정 보기' 창), view —
 * 그 칸이 있는 처리 방식 화면("local" | "api" — 다른 화면이면 main.js가 그 화면으로 가는 길을 알린다), where — 다른 처리 방식 화면의 칸이면 그
 * 화면 이름(기록 줄)). 외부 서비스인데 모델을 고르지 않았으면 문제다(서버도 거부한다 — 창을 띄우기 전에 막는다, 스펙 2026-10-13 control-panel-ui
 * §5-2). 숫자 칸은 바꾼 값이 숫자가 아니거나 범위 밖이면 문제다. 저장돼 있던 값을 그대로 둔 칸은 막지 않는다(사유 줄의 경고만, 서버도 경고만
 * 남긴다). 순수 읽기 + 사유 줄 갱신. */
export function validateConfig() {
  const problems = [];
  if (providerMode() === "api" && !apiView.modelId()) {
    problems.push({ message: t("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요"),
                    reveal: apiView.revealModelPick });
  }
  for (const f of sentFields()) {
    const input = document.getElementById(f.el);
    if (!input) continue;
    const raw = rawOf(input);
    const problem = problemOf(f, raw);
    if (!problem || sameValue(raw, savedNums[f.key])) continue;
    renderFieldReason(f);
    const where = f.view === providerMode() ? "" : " " + (f.view === "api" ? t("(외부 서비스 화면)") : t("(이 컴퓨터 화면)"));
    problems.push({ message: t("{0}: {1}", t(f.label), problem) + where, key: f.key, input, label: t(f.label), reason: problem, view: f.view,
                    where, reveal: () => revealField(input) });
  }
  return problems;
}

/** [기본값으로] — 샘플링 일곱 칸을 기본값(DB 기본값과 같다)으로 되돌린다. 저장은 [설정 적용]이 한다. */
function resetSamplingDefaults() {
  for (const f of SAMPLING_NUMS) document.getElementById(`llm-${f.id}`).value = String(f.def);
  for (const f of localFields()) if (SAMPLING_NUMS.some((s) => s.key === f.key)) renderFieldReason(f);
  dirty.recheck();
  log(t("샘플링을 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"), "log-success");
}

// ws "download_progress" — 모델 목록과 CUDA 설치 상태를 한 핸들러에서 갱신한다
/** ws "download_progress" 핸들러 — 완료 시 모델 목록 재조회, CUDA 설치 완료면 설치 상태 재조회. */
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
/** 실행 백엔드·분할 방식 드롭다운의 활성 상태와 안내문을 현재 선택·설치 상태로 다시 계산한다. */
function updateBackendControls() {
  const backend = document.getElementById("llm-backend").value;
  const split = document.getElementById("llm-split-mode");
  const note = document.getElementById("llm-backend-note");
  // 자동은 CUDA 빌드가 실제로 설치돼 있어야 CUDA로 간다 — 미설치면 Vulkan으로 떨어지므로
  // 텐서 병렬도 못 쓴다. 강제 cuda는 그대로 두어 아래 "받으세요" 안내가 보이게 한다.
  const cudaLike = backend === "cuda"
    || (backend === "auto" && gpu.allCheckedNvidia() && Boolean(installedBuilds.cuda));
  const count = gpu.checkedGpus().length;
  let reason = "";
  if (backend === "auto" && gpu.allCheckedNvidia() && !installedBuilds.cuda) reason = t("CUDA 미설치");
  else if (!cudaLike) reason = t("Vulkan은 미지원");
  else if (count < 2) reason = t("GPU 2장 이상 필요");
  split.disabled = Boolean(reason);
  split.title = reason;
  // 분할 방식은 고급 '그래픽카드 세부' 카드에 있다 — 텐서 병렬을 못 쓰는 사유는 그 옆에, 백엔드 옆에는 엔진 받기 안내만.
  // 텐서 병렬 + 캐릭터 말투(LoRA)인데 합친 모델이 없거나 다르면(스펙 2026-10-10 lora-merge) 서버가 기동을 거부하므로 여기서 미리
  // 경고한다 — 할 일은 합친 모델 줄의 상태·버튼 이름에 맞춘다(mergeWarning).
  const splitNote = document.getElementById("llm-split-note");
  // 합친 모델 줄이 분할 방식에 맞는 할 일을 말하도록 알린다(레이어 분할이면 낡은 합친 모델도 지우라고만 — 바뀔 때만 줄을 다시 읽는다)
  modelSelect.setSplitMode(split.value);
  const merge = modelSelect.mergeState();
  let noteText = reason ? t("텐서 병렬: {0}", reason) : "";
  let warn = false;
  if (!reason && split.value === "tensor" && modelSelect.loraSelected()) {
    noteText = mergeWarning(merge);
    warn = Boolean(noteText);
  }
  if (splitNote) {
    splitNote.textContent = noteText;
    splitNote.className = warn ? "num-reason warn" : "muted";
  }
  // 합친 모델 줄은 분할 방식이 텐서 병렬일 때, 그리고 합친 모델 파일이 있거나(ok·stale·broken) 만드는 중일 때 보인다 — 레이어 분할로
  // 바꾼 뒤나 분할 드롭다운이 잠겨도 수 GB 파일을 지우고 만드는 중인 것을 취소할 수 있게(스펙 2026-10-13 control-panel-ui §4-1,
  // 2026-10-15 변경). 줄 자체(캐릭터 말투(LoRA)를 골랐을 때만)는 model_select가 정하고, 여기서는 감싼 칸을 보이거나 숨긴다
  const hasMerged = Boolean(merge && (merge.running || ["ok", "stale", "broken"].includes(merge.state)));
  const mergeWrap = document.getElementById("llm-merge-wrap");
  if (mergeWrap) {
    const had = mergeWrap.contains(document.activeElement);
    mergeWrap.hidden = split.value !== "tensor" && !hasMerged;
    // 합친 모델을 지워 줄이 숨으면(레이어 분할) 포커스를 분할 방식 칸으로(잠겨 있으면 카드 제목) — body로 떨어지지 않게
    if (had && mergeWrap.hidden) {
      const title = mergeWrap.closest(".card") ? mergeWrap.closest(".card").querySelector("h3") : null;
      if (!split.disabled) split.focus();
      else if (title) {
        title.setAttribute("tabindex", "-1");
        title.focus();
      }
    }
  }
  note.textContent = (backend === "cuda" && cudaSupported && !installedBuilds.cuda)
    ? t("다운로드 탭에서 '{0}'을 받으세요 — 받은 뒤 서버를 다시 시작하면 반영됩니다", t(ESSENTIAL_NAMES.LlamaCppCuda)) : "";
}

/** 텐서 병렬 + 캐릭터 말투(LoRA)일 때 분할 방식 옆 경고 — 합친 모델 상태(model_select mergeState)에 맞춰, 합친 모델 줄에 실제로 있는
 *  버튼 이름으로 할 일을 말한다(model_select renderMerge와 같은 갈래: 만드는 중 → 끝나길 기다림, 다름·손상 → [다시 만들기], 합칠 수
 *  없음(blocked — 만들기 버튼이 없다) → 레이어 분할이나 말투 없음, 없음 → [합친 모델 만들기], 상태 모름(조회 전·실패) → 그 줄을 보라).
 *  합친 모델이 맞으면 "". */
function mergeWarning(m) {
  if (!m) return t("텐서 병렬 + 캐릭터 말투(LoRA): 합친 모델이 필요합니다 — 아래 합친 모델 줄의 상태를 확인하세요");
  if (m.running) return t("텐서 병렬: 합친 모델을 만드는 중입니다 — 끝난 뒤 서버를 시작하세요");
  if (m.state === "ok") return "";
  if (m.state === "stale" || m.state === "broken") {
    return t("텐서 병렬 + 캐릭터 말투(LoRA): 합친 모델을 다시 만들어야 합니다 — 아래 [다시 만들기]를 누르세요");
  }
  if (m.blocked) {
    return t("텐서 병렬 + 캐릭터 말투(LoRA): 이 모델과 말투로는 합친 모델을 만들 수 없습니다 — 분할 방식을 '레이어 분할'로 두거나 캐릭터 말투(LoRA)를 '없음 (원래 말투)'로 두세요");
  }
  return t("텐서 병렬 + 캐릭터 말투(LoRA): 합친 모델이 필요합니다 — 아래 [합친 모델 만들기]로 만드세요");
}

// 상태 라벨에서 감출 사유 — 비NVIDIA PC·리눅스에서는 이게 정상이라 괄호로 붙이면
// "CUDA를 설치하라"는 안내로 읽힌다. 감출 게 아닌 사유(설정·자동·CUDA 실패로 폴백)는
// 그대로 보인다. 모니터링 탭에도 같은 취지의 규칙이 있다
// (Ui/web/js/tabs/monitoring.js — 탭끼리는 서로 import하지 않으므로 목록은 파일마다 둔다).
const HIDDEN_BACKEND_REASONS = ["CUDA 미설치", "이 OS는 Vulkan만 지원", "선택 GPU 없음"]; // loc-ignore — 서버 사유 원문 접두어 비교

// ws "status" — 실행 중인 백엔드 표시 (LLM이 내려가 있으면 비운다)
/** ws "status"의 llm_backend를 '그래픽카드 세부' 카드 머리 라벨에 표시한다(대화 모델 정지·오류면 비운다). */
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
/** GET /api/state로 llama.cpp 설치 빌드 정보를 다시 읽고 드롭다운을 갱신한다. */
async function refreshInstalledBuilds() {
  try {
    const st = await api.get("/api/state");
    installedBuilds = (st && st.llama_installed_builds) || {};
    updateBackendControls();
  } catch (err) { log(t("[llama.cpp] 설치 상태 재조회 실패: {0}", tErr(err)), "log-error"); }
}

/** 숫자 입력 필드 HTML — 칸 묶음(설정 키 표시 settingAttrs)·label(for)·input[type=number](data-num = 설정 키)·단위·사유 줄
 *  (.num-reason, 보고서 U7·U14). */
function numFieldHtml(f) {
  const id = `llm-${f.id}`;
  return `<div class="field" ${settingAttrs(f.key)}><label for="${id}">${t(f.label)}</label>` +
    `<input type="number" id="${id}" data-num="${f.key}" min="${f.min}" max="${f.max}" ` +
    `step="${f.step}" style="width:96px" value="${f.def}" aria-describedby="${id}-reason">` +
    (f.unit ? `<span class="field-unit">${t(f.unit)}</span>` : "") +
    `<span class="num-reason" id="${id}-reason"></span></div>`;
}

/** 라디오 한 개의 HTML 조각(model_select.html에도 넘겨준다). */
function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

/** 문자열 배열을 option 목록 HTML로. */
function optionsHtml(values) {
  return values.map((v) => `<option value="${v}">${v}</option>`).join("");
}

/** CPU 스레드 드롭다운 항목("1"부터 cpuCount까지). */
function threadOptions(cpuCount) {
  return Array.from({ length: Math.max(1, cpuCount) }, (_, i) => String(i + 1));
}

/** 저장된 CPU 스레드를 드롭다운에 고른다(W2 검토 후속) — 1~이 PC 코어 수 밖의 저장값(다른 PC에서 옮긴 DB·0)은 그 값을
 * 임시 항목(data-kept)으로 넣어 고른 채 둔다. 목록에 없다고 무시하면 화면은 "1"이 되고, 다른 칸을 적용할 때 1로 조용히
 * 바뀌어 저장된다(기존 저장값은 경고만 — 보고서 U7). 옆 사유 줄에 경고를 보인다. 저장 뒤(onSaved)에도 다시 맞춘다. */
function applyThreads(value) {
  const sel = document.getElementById("llm-threads");
  sel.querySelectorAll("option[data-kept]").forEach((o) => o.remove());
  const n = Number(value);
  if (Number.isInteger(n) && (n < 1 || n > threadMax)) {
    const opt = document.createElement("option");
    opt.value = opt.textContent = String(n);
    opt.dataset.kept = "1";
    if (n < 1) sel.prepend(opt); else sel.append(opt);
  }
  setSelect("llm-threads", value);
  renderThreadsReason();
}

/** CPU 스레드 사유 줄 — 고른 값이 1~이 PC 코어 수 밖이면(임시 항목 = 저장값뿐) 바꾸지 않으면 그대로 저장된다는 노란 경고. */
function renderThreadsReason() {
  const sel = document.getElementById("llm-threads");
  const reason = document.getElementById("llm-threads-reason");
  if (!sel || !reason) return;
  const n = Number(sel.value);
  reason.classList.remove("bad", "warn", "info");
  if (n > threadMax) {
    reason.textContent = t("저장돼 있던 값이 이 컴퓨터의 코어 수({0})보다 많습니다 — 바꾸지 않으면 그대로 저장됩니다", threadMax);
  } else if (n < 1) {
    reason.textContent = t("저장돼 있던 값이 권장 범위({0}) 밖입니다 — 바꾸지 않으면 그대로 저장됩니다", `1~${threadMax}`);
  } else {
    reason.textContent = "";
    return;
  }
  reason.classList.add("warn");
}

// ── 라디오 유틸 ──────────────────────────────────────────────────────────────
/** 같은 name의 라디오 input 배열. */
function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}

/** 체크된 라디오의 value가 "yes"인지 — 예/아니오 라디오 읽기. */
function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}

/** 예/아니오 라디오를 value(boolean)에 맞춰 체크한다(change 이벤트는 나지 않는다). */
function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다 (config_binding의 None 보존 규칙 — 백엔드 normalize가
// None 컬럼을 이미 제거하므로 "없는 키 = 갱신 안 함"이 그대로 성립한다).
/** 모듈 계약 — 설정 로드 값을 로컬·API 화면과 하위 모듈에 반영한다(있는 키만). main.js가 GET /api/config 뒤에 부른다. */
export function applyConfig(data) {
  if (!data) return;
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("LLM_PROVIDER_MODE")) setProviderMode(data.LLM_PROVIDER_MODE);
  apiView.apply(data);
  webSearch.apply(data);             // 대화 기능 — 웹 검색 사용(CHAT_WEB_TOOLS)

  modelSelect.applySelection(data);
  if (has("SWA_FULL")) setRadio("llm-swa", truthy(data.SWA_FULL));

  for (const f of PARAM_NUMS.concat(SAMPLING_NUMS)) {
    if (has(f.key)) document.getElementById(`llm-${f.id}`).value = String(data[f.key]);
  }
  if (has("CPU_THREADS")) applyThreads(data.CPU_THREADS);
  if (has("CACHE_QUANT")) setSelect("llm-cache-quant", data.CACHE_QUANT);

  if (has("BACKEND")) setSelect("llm-backend", data.BACKEND);
  if (has("SPLIT_MODE")) setSelect("llm-split-mode", data.SPLIT_MODE);

  gpu.applyGpuConfig(data);
  // 복원된 GPU 선택까지 반영된 뒤에 분할 드롭다운의 활성 상태를 정한다
  updateBackendControls();
  // 불러온 숫자 값을 "저장값"으로 기억하고 사유를 그린다 — 범위 밖 저장값은 처음부터 경고로 보인다(보고서 U7)
  for (const f of localFields().concat(apiView.numFields())) if (has(f.key)) savedNums[f.key] = data[f.key];
  renderAllReasons();
  scheduleEstimate();                // 스냅샷 로드 뒤 1회(프로그램 반영은 input/change를 쏘지 않는다)
}

/** 모듈 계약 — LLM 설정 키 전부를 모은다(샘플링 4종은 보이는 화면 값). dirty 폴링이 매초 부르므로 순수 읽기. */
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
    ...webSearch.collect(),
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
/** 저장 결과 훅(main.js) — 성공했을 때만 model_select의 폴백 기준·숫자 저장값을 옮기고 첫 API 전환 안내를 내린다. 저장된 값은 보낸 폼이다
 * (sentAll — main.js가 PUT 본문으로 보낸 설정 전체): 지금 화면을 다시 읽으면 저장하는 동안 고친 칸(미적용으로 남는다)이 저장값으로 들어가
 * "바꾼 값만 검사"를 비켜 가 다음 [설정 적용]이 범위 밖 값을 그대로 보냈다(7단계 최종 검토). 보낸 폼이 없으면(옛 호출) 지금 화면. API 키 칸은
 * 보낸 키가 저장됐으면 비우고 힌트를 단다(api_view.keySaved — 매개변수 이름을 몸통의 const sent와 같게 지으면 호출 때 ReferenceError가 난다).
 * 거부면 API 설정 사유(base_url·키 모양 등)를 API 화면 연결 카드에 한 줄로 보인다(S3 후속). */
export function onSaved(result, sentAll) {
  if (result && result.ok) {
    const sent = sentAll || collectConfig();
    modelSelect.markSaved(sent);
    apiView.keySaved(result, sentAll);
    // 첫 외부 서비스 안내는 저장으로 끝난다 — 저장하는 동안 처리 방식을 다시 골랐으면(모델 없이 외부 서비스, 미적용) 그 고르기의 안내는 남긴다
    apiView.showSetupNote(providerMode() === "api" && sent.LLM_PROVIDER_MODE !== "api" && !apiView.modelId());
    // 숫자 저장값은 키마다 보낸 값 — 같은 키의 로컬·API 화면 칸이 함께 쓴다(처리 방식을 다시 골랐어도 저장된 것은 보낸 화면의 값이다)
    for (const f of localFields().concat(apiView.numFields())) if (sent[f.key] !== undefined) savedNums[f.key] = sent[f.key];
    // CPU 스레드 — 화면이 보낸 값 그대로면 새 저장값으로 다시 맞춘다(범위 안이면 임시 항목·경고를 걷는다). 저장하는 동안 다른 값을 골랐으면 그
    // 고르기(미적용)는 그대로 두고, 더는 저장값이 아닌 임시 항목만 걷는다
    const threads = document.getElementById("llm-threads");
    if (threads.value === String(sent.CPU_THREADS)) applyThreads(sent.CPU_THREADS);
    else threads.querySelectorAll("option[data-kept]").forEach((o) => { if (!o.selected && o.value !== String(sent.CPU_THREADS)) o.remove(); });
    renderAllReasons();
  }
  apiView.showSaveProblems(result);
}

// ── 잡동사니 ─────────────────────────────────────────────────────────────────
/** select에 value를 대소문자 무시로 맞춘다. 목록에 없거나 비활성인 항목은 무시. */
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

/** 서버가 준 불리언 표기(0/1·"0"·"false"·bool)를 boolean으로 해석한다. */
function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}

// ── 프로바이더 모드 ──────────────────────────────────────────────────────────
// 맨 위 카드의 전환 요청(main.js)·설정 로드가 부른다 — 화면만 바꾼다(저장은 main.js의 적용 흐름).
/** 로컬/API 화면을 전환하고 oma:provider-mode-view로 다른 탭에 알린다. 저장은 하지 않는다. */
export function setProviderMode(mode) {
  const m = mode === "api" ? "api" : "local";
  document.getElementById("llm-provider-mode").value = m;
  document.getElementById("llm-local-view").hidden = (m === "api");
  document.getElementById("llm-api-view").hidden = (m !== "api");
  if (m !== "api") apiView.showSetupNote(false);   // 첫 API 전환을 그만두고 로컬로 돌아왔다
  // 맨 위 카드(llm/provider_mode.js)·TTS 탭 안내가 "폼에서 고른 모드"를 따라가도록 알린다 — 첫 API 전환이 화면만 바꿨거나
  // 저장이 거부돼 저장 모드와 어긋난 동안에도 화면끼리는 일관되게 보여야 한다(탭끼리는 import하지 않는다).
  window.dispatchEvent(new CustomEvent("oma:provider-mode-view", { detail: { mode: m } }));
  scheduleEstimate();                // API 모드는 LLM 몫이 빠진다(§3-4) — 모드 전환도 폼 변경이다
}

/** 폼이 현재 보여주는 프로바이더 모드("local" 또는 "api"). */
export function providerMode() {
  return document.getElementById("llm-provider-mode").value;
}

/** API 화면 폼의 모델 ID(비어 있으면 "") — main.js가 첫 API 전환(저장 없이 안내)을 가를 때 읽는다(보고서 U6). */
export function apiModelId() {
  return apiView.modelId();
}

/** 첫 API 전환 안내 카드를 보이거나 숨긴다 — main.js가 모델 ID 없이 API로 바꿀 때 켠다. */
export function showApiSetupNote(show) {
  apiView.showSetupNote(show);
}

/** [설정 적용]이 API 키를 함께 저장했을 때 결과 줄에 붙일 한 줄(어느 서비스 자리에 저장했는지와 끝 4자 — api_view.keySavedText), 아니면 "".
 *  main.js가 저장 결과 줄에 붙인다(sent — 보낸 설정 전체). 순수 읽기. */
export function apiKeySavedText(result, sent) {
  return apiView.keySavedText(result, sent);
}
