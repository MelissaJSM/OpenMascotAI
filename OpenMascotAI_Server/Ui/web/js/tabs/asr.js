// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/asr.js
// 음성 인식 — Qwen3-ASR 온오프·모델 크기·보조 GPU 슬롯 + 정확한 모델(1.7B) 선택 다운로드. 2단계부터 따로인 탭이 아니라 목소리 탭
// (ttsfilter) 안 자기 자리(index.html #asr-root, 목소리 카드들 아래)에 그린다 — main.js NAV_OF가 탭 점·막힌 칸 옮기기를 그 탭으로 잇는다.
// 클라 Whisper → 서버 Qwen3-ASR 전환(2026-08-13)의 관리 UI. 기본 화면은 '듣기' 카드(음성 인식 사용·상태·캐릭터 앱에서 말 거는 법 —
// 캐릭터 앱 화면 이름은 client_screens.js), 고급 화면('고급 설정 보기')은 '음성 인식 세부' 카드(모델 크기·정확한 모델 받기·
// 그래픽카드 — 스펙 2026-10-13 control-panel-ui §4-2). 칸마다 levels.js settingAttrs로 설정 키 표시를 단다.
//   · 온오프 라디오(예/아니오, 기본 아니오) — 꺼짐이면 모델/GPU 그룹 disabled
//     (ttsfilter의 updateTtsUiState와 같은 규칙 — 잠겨도 체크/선택 상태는 보존)
//   · 모델 select: 0.6b(기본 모델 — 기본 다운로드) / 1.7b(정확한 모델 — [정확한 모델 받기]로 받는다). 1.7b는 설치 전에는
//     고를 수 없고(서버 installed, 보고서 U5), 저장값이 미설치 1.7b면 바꾸지 않고 경고만 한다 — 경고 줄은 기본 화면 '듣기' 카드에
//     둔다(음성 인식을 켜는 곳에서 보여야 서버 시작 실패를 막는다)
//   · 보조 GPU 슬롯: 단일 선택 / 선택 없으면 슬롯 0 기본 / 저장은 Vulkan gpu_id
//     (없으면 -1=자동) / 복원은 gpu_id→슬롯, 목록에 없으면 슬롯 0 폴백
//     — ttsfilter의 auxSlots 로직을 접두어 "asr-"·단일 그룹으로 복제했다.
//     행 수는 실제 GPU 수(스펙 2026-09-11): 목록 서명이 바뀐 틱에만 재구성, 선택은 gpu_id로 보존,
//     빈 목록은 자리표시 1행("No GPU" / "GPU 감지 실패"). 이름이 같은 카드가 둘 이상이면 행 이름표 끝에 "(1번)"·"(2번)"
//     (대화 모델 탭 그래픽카드 줄과 같은 번호 — 공용 gpu_util.cardNumbers·numberTag).
//     탭 간 공유 모듈을 두지 않는 복제 관례는 ttsfilter가 LLM 탭을 복제한
//     선례를 그대로 따른 것이다.
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · 서비스 상태: supervisor.snapshot()의 "asr" 키(disabled/booting/running/
//     error/stopped)를 ws "status" 이벤트로 받아 `상태: {낱말}`로 표시한다 — 낱말은 홈 부품 줄과 같은 쉬운 상태어(꺼짐·켜는 중·
//     준비됨·문제 있음·사용 안 함)다: 홈(tabs/monitoring/status_card.js)과 같은 service_state.partState를 쓴다. 저장된 설정에서 끈
//     음성 인식은 서버가 꺼져 있어도 '사용 안 함'이라 저장된 켜짐/꺼짐을 기억한다(applyConfig로 받고, 저장에 성공하면 onSaved가 맞춘다).
//   · 정확한 모델(1.7B) 다운로드: POST /api/downloads/Asr17/start — 진행/완료/실패는
//     ws "download_progress"(key="Asr17")가 소유한다 (library 탭과 같은 계약). [정확한 모델 받기]와 상태 줄은 음성 인식을 끄면
//     잠기는 모델 목록 밖 자기 줄에 둔다(꺼 둔 채로도 받을 수 있게 — 다운로드 탭에는 이 항목이 없다). 받는 중에는 disabled가 아니라
//     공용 busy.js setBusy(aria-disabled + .is-busy — style.css가 흐리게) — 방금 누른 키보드 사용자의 포커스가 남고, 바쁜 동안의 누름은 무시한다.
//   · 저사양 프리셋(4차 §2) — 대화 모델 탭 맨 위 카드의 [저사양](tabs/llm/provider_mode.js)이 쏘는 window 이벤트 oma:apply-low-vram-preset를 받아
//     음성인식을 끈다(detail.dryRun이면 세기만, detail.changed에 누적). 저장은 "설정 적용" 흐름.
//     실제 적용이면 직전 값을 detail.prev.ASR_ENABLED에 남기고, 원래대로(§2-4)는 oma:apply-vram-restore의
//     detail.values.ASR_ENABLED로 되돌린다(현재와 다를 때만 세고 적용).
// EN: Speech-recognition part of the voice & listening tab (#asr-root) — basic: the "Listening" card (on/off, status, how to
//     talk from the character app); advanced: the details card (model size, accurate-model download, graphics card).
//     The status line uses the same plain words as the home parts row (service_state.partState), the download button sits outside the
//     locked model list and is marked busy (shared busy.js — aria-disabled, never disabled) while a download runs.
//     main.js calls init/applyConfig/collectConfig/onSaved; state arrives over ws status / gpu / download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { setBusy } from "../busy.js";
import { CLIENT_SCREENS, wordScreens } from "../client_screens.js";
import { on } from "../ws.js";
import { cardNumbers, gpuLabel, listSignature, numberTag, usageText } from "../gpu_util.js";
import { settingAttrs } from "../levels.js";
import { partState } from "../service_state.js";
import { t, tErr, tMsg } from "../i18n.js";

// 모델 콤보 — value는 저장되는 ASR_MODEL 값(server_config.ASR.ASR_MODEL: "0.6b"|"1.7b"). 라벨은 원문 — 그릴 때 t(label)
const MODELS = [
  { value: "0.6b", label: "기본 모델 (약 1GB)" }, // loc-key
  { value: "1.7b", label: "정확한 모델 (약 2.5GB)" }, // loc-key
];

// 1.7B 다운로드 잡 키 — Core/manager/registry.py build_asr_optional_item()의 key
const DL_KEY = "Asr17";

let gpuList = [];               // 현재 GPU 목록 (슬롯 순서 = 이 배열 순서)
let renderedList = [];          // 지금 DOM 행이 반영하고 있는 목록 — 스냅샷은 이 순번으로 읽어야 gpu_id가 맞는다
let gpuError = "";
let listSig = "";               // 지금 그려진 목록의 서명 — 틱마다 오는 같은 목록에는 다시 그리지 않는다
let selectedId;                 // 선택된 gpu_id (없으면 undefined) — 행을 다시 만들 때 되살린다
let savedAsrOn;                 // 저장된 설정의 음성 인식 사용(모르면 undefined — 켜져 있는 것으로 본다) — 상태 줄의 '사용 안 함' 판정(홈 부품 줄과 같다)
let lastStatus = null;          // 마지막으로 받은 상태 스냅샷 — 저장된 사용 여부가 바뀌면 상태 줄을 다시 쓴다
let downloadBusy = false;       // [정확한 모델 받기]가 요청 중이거나 받는 중이다 — 누름을 무시한다(버튼은 busy.js 바쁨)

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM을 조립하고 ws 이벤트·저사양 프리셋 이벤트를 배선한다. main.js가 부팅 때 한 번 부른다(state = /api/state 스냅샷). */
export function init(state) {
  gpuList = (state && state.gpu && state.gpu.list) || [];
  gpuError = tMsg(state && state.gpu, "error") || "";     // 서버 error_i18n으로 번역(Vulkan 조회 실패 사유)
  listSig = listSignature(gpuList);
  const screens = wordScreens(t);     // 트레이 '마이크'·설정 '음성' 탭 — 문맥을 달아 번역한 이름(client_screens.js)

  document.getElementById("asr-root").innerHTML = `
    <div class="card" id="asr-listen-card">
      <div class="row card-head"><h3>${t("듣기")}</h3><span class="muted grow">${t("캐릭터가 내 말을 알아듣습니다")}</span>
        <span id="asr-status" class="muted">${t("상태: {0}", "-")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("ASR_ENABLED")}><legend>${t("음성 인식 사용")}</legend>
          ${radioHtml("asr-enable", t("예"), "yes", false)}
          ${radioHtml("asr-enable", t("아니오"), "no", true)}
        </fieldset>
      </div>
      <div id="asr-model-note" class="num-reason warn"></div>
      <div class="card-note">${t("말을 걸려면 캐릭터 앱 트레이 메뉴의 '{0}'를 켜세요. 내 목소리에만 반응하게 하려면 캐릭터 앱 설정 '{1}' 탭의 '{2}'에서 목소리를 등록하세요.",
        screens.trayMic, screens.voiceTab, t(CLIENT_SCREENS.onlyMyVoice))}</div>
    </div>

    <div class="card" id="asr-detail-card" data-level="advanced">
      <h3>${t("음성 인식 세부")}</h3>
      <div class="row">
        <fieldset id="asr-model-group" class="grow" ${settingAttrs("ASR_MODEL")} disabled><legend>${t("모델 크기")}</legend>
          <div class="row">
            <select id="asr-model" aria-label="${t("모델 크기")}">${MODELS.map(
              (m) => `<option value="${m.value}">${t(m.label)}</option>`).join("")}</select>
          </div>
          <div class="card-note">${t("기본 모델은 Qwen3-ASR-0.6B, 정확한 모델은 Qwen3-ASR-1.7B입니다 — 정확한 모델은 따로 받아야 하고 그래픽카드 메모리를 더 씁니다.")}</div>
        </fieldset>
      </div>
      <div class="row">
        <button id="asr-dl-start">${t("정확한 모델 받기")}</button>
        <span id="asr-dl-status" class="muted">${t("상태: 대기")}</span>
      </div>
      <div class="row">
        <fieldset id="asr-gpu-group" class="grow" ${settingAttrs("ASR_GPU_INDEX")} disabled><legend>${t("음성 인식에 쓸 그래픽카드")}</legend>
          ${auxSlotsHtml()}
        </fieldset>
      </div>
    </div>`;

  renderAuxSlots();

  radios("asr-enable").forEach((r) => r.addEventListener("change", updateAsrUiState));
  document.getElementById("asr-model").addEventListener("change", syncModelAvailability);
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

  // 저사양 프리셋(스펙 4차 §2, 대화 모델 탭 맨 위 카드의 버튼 — tabs/llm/provider_mode.js): dryRun이면 바뀔 항목만 센다, 아니면 실제로 끈다.
  // 프로그램적 변경은 change 이벤트가 없으므로 종속 그룹을 명시 동기화한다 (ttsfilter와 같은 규칙).
  window.addEventListener("oma:apply-low-vram-preset", (e) => {
    if (!e.detail) return;              // detail 없는 디스패치는 계약 밖 — 세지도 바꾸지도 않는다
    if (getRadio("asr-enable")) {
      e.detail.changed = (e.detail.changed || 0) + 1;
      // 실제 적용이면 바꾸기 직전 값을 detail.prev에 남긴다(§2-4) — 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)가 기억한다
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
// audio, error_hint, running}. 여기서는 "asr" 상태값을 홈 부품 줄과 같은 쉬운 상태어(꺼짐·켜는 중·준비됨·문제 있음·사용 안 함)로
// 보여준다 — 원문(stopped 등)을 그대로 내보이지 않는다(보고서 U15). 판정은 홈과 같은 service_state.partState다: 저장된 설정에서 끈
// 음성 인식은 서버가 꺼져 있어도 '사용 안 함', 메인이 내려가 있으면 지난 기동이 남긴 '문제 있음'은 꺼짐.
/** ws "status" 페이로드(또는 부팅 스냅샷)를 기억하고 상태 라벨을 다시 쓴다. */
function applyServiceStatus(s) {
  lastStatus = s || null;
  renderStatusLine();
}

/** 상태 라벨을 마지막 스냅샷의 asr 상태값과 저장된 사용 여부로 쓴다(스냅샷을 아직 못 받았으면 "-"). */
function renderStatusLine() {
  const el = document.getElementById("asr-status");
  if (!el) return;
  const word = lastStatus ? t(partState(lastStatus, "asr", { asrOn: savedAsrOn }).word) : "-";
  el.textContent = t("상태: {0}", word);
}

// ── 온오프 종속 위젯 활성화 (ttsfilter updateTtsUiState와 같은 규칙) ──────────
// 꺼짐이면 모델 select와 GPU 슬롯 그룹을 잠근다 — 잠겨도 선택 상태는 보존되므로
// 다시 켜면 마지막 선택이 그대로 살아난다.
/** 온오프 라디오 값에 맞춰 모델·GPU 그룹의 disabled를 맞춘다(체크 상태는 보존). */
function updateAsrUiState() {
  const enabled = getRadio("asr-enable");
  document.getElementById("asr-model-group").disabled = !enabled;
  document.getElementById("asr-gpu-group").disabled = !enabled;
}

// ── 정확한 모델(1.7B) 선택 다운로드 ──────────────────────────────────────────
/** [정확한 모델 받기]를 '바쁨'(요청 중·받는 중)으로 두거나 푼다 — 공용 busy.js setBusy(disabled가 아니라 aria-disabled + .is-busy)라 방금
 *  누른 키보드 사용자의 포커스가 그대로 남는다(disabled가 되면 포커스가 body로 떨어진다). 바쁜 동안의 누름은 onDownloadStart가 무시한다. */
function setDownloadBusy(busy) {
  downloadBusy = busy;
  setBusy(document.getElementById("asr-dl-start"), busy);
}

/** [정확한 모델 받기] 클릭 — POST /api/downloads/Asr17/start. 이후 표시는 download_progress가 잇는다. 요청 중이거나 받는 중이면 무시한다. */
async function onDownloadStart() {
  if (downloadBusy) return;
  const label = document.getElementById("asr-dl-status");
  setDownloadBusy(true);
  label.textContent = t("상태: 시작 요청 중...");
  label.className = "muted";
  try {
    await api.post(`/api/downloads/${DL_KEY}/start`);
    // 성공하면 곧바로 download_progress(running=true)가 와서 버튼/라벨을 이어받는다.
  } catch (err) {
    setDownloadBusy(false);                         // 실패 시 버튼 복구
    label.textContent = t("상태: 시작 실패 — {0}", tErr(err));
    label.className = "log-error";
  }
}

// ws "download_progress" — 이 탭은 Asr17 한 행만 다루므로 키가 다르면 무시한다.
/** ws "download_progress" 핸들러 — key가 Asr17인 페이로드만 applyDownloadState로 넘긴다. */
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
/** 다운로드 페이로드(또는 /api/state 스냅샷)를 버튼 활성·상태 라벨 문구·색에 반영한다. */
function applyDownloadState(p) {
  const button = document.getElementById("asr-dl-start");
  const label = document.getElementById("asr-dl-status");
  if (!button || !label) return;
  const payload = p || {};

  button.disabled = Boolean(payload.disabled);       // 이 OS에서 받을 수 없는 항목만 진짜 disabled(눌러 볼 일이 없다)
  setDownloadBusy(Boolean(payload.running));         // 받는 중은 바쁨(aria-disabled) — 방금 누른 키보드 사용자의 포커스를 지킨다
  label.textContent = payload.status_text
    ? tMsg(payload, "status_text") + (payload.running ? ` (${payload.pct || 0}%)` : "")
    : t("상태: 대기");
  label.className = payload.error ? "log-error" : (payload.done ? "log-success" : "muted");
  // 설치 여부(서버 installed — 다운로드가 끝나면 다시 판정해 싣는다). 모르면(null) 이전 판정을 유지한다
  if (payload.installed === true || payload.installed === false) asr17Installed = payload.installed;
  syncModelAvailability();
}

// 정확한 모델(1.7B) 설치 여부(/api/state.downloads.Asr17·download_progress의 installed) — 설치 전에는 고를 수 없게 한다(보고서 U5).
// 설치 안 된 1.7B를 고른 채 음성 인식을 켜면 서버 시작 전체가 실패한다(supervisor_launch — 음성 인식 모델 파일 없음).
let asr17Installed = null;

/**
 * 모델 드롭다운의 정확한 모델(1.7B) 항목을 설치 전에는 끄고, 저장값이 이미 1.7B인데 설치가 안 돼 있으면 '듣기' 카드에 경고한다.
 * 저장값은 바꾸지 않는다(사용자가 기본 모델을 고르거나 정확한 모델을 받을 때까지 그대로 — 기존 저장값 불변 원칙).
 */
function syncModelAvailability() {
  const sel = document.getElementById("asr-model");
  const note = document.getElementById("asr-model-note");
  if (!sel) return;
  const opt = sel.querySelector('option[value="1.7b"]');
  const missing = asr17Installed !== true;
  if (opt) {
    opt.disabled = missing;
    opt.title = missing ? t("[정확한 모델 받기]로 받은 뒤 고를 수 있습니다") : "";
  }
  if (note) {
    note.textContent = missing && sel.value === "1.7b"
      ? t("정확한 음성 인식 모델이 아직 설치되지 않았습니다 — '고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요(이대로 켜면 서버가 시작되지 않습니다)")
      : "";
  }
}

// ── 보조 GPU 슬롯 (ttsfilter aux_gpu 복제 — 접두어 "asr-"·단일 그룹) ──────────
// fieldset 안에 끼워 넣는 컨테이너 — 행은 renderAuxSlots가 채운다
/** GPU 슬롯 컨테이너 HTML(빈 div). */
function auxSlotsHtml() {
  return `<div id="asr-gpu-slots"></div>`;
}

/** 라디오 한 개의 HTML 조각. */
function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

/** GPU 행 라벨 문자열("이름 (총메모리MB)", 내장 그래픽이면 "(내장)" — gpu_util.gpuLabel, 같은 이름의 카드가 둘 이상이면 끝에 "(1번)" —
 *  대화 모델 탭 그래픽카드 줄과 같은 번호) — info가 없으면 "No GPU". */
function labelText(info) {
  if (!info) return "No GPU";
  const tag = numberTag(cardNumbers(gpuList).get(info.gpu_id));
  return gpuLabel(info) + (tag ? " " + tag : "");
}

// 행 HTML — 정적 구조와 슬롯 순번만 넣는다. GPU 이름은 드라이버 문자열이라 textContent로 따로 채운다(HTML 주입 차단).
/** 슬롯 i의 행 HTML(이미지·라벨·라디오·사용량 자리). */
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
/** DOM에서 현재 선택된 gpu_id를 selectedId에 기억한다(행 재구성 직전에 부른다). */
function snapshotSelection() {
  for (let slot = 0; slot < renderedList.length; slot++) {
    const radio = auxRadio(slot);
    if (radio && !radio.disabled && radio.checked) { selectedId = Number(renderedList[slot].gpu_id); return; }
  }
}

// 컨테이너를 gpuList 길이만큼 채운다. 빈 슬롯(GPU 없음)은 흑백/비활성, 선택이 하나도
// 없으면 첫 행을 기본 선택한다. 다시 부르면 직전 선택을 gpu_id로 되살린다.
/** GPU 슬롯 행 전체를 다시 그리고 선택·오류 라벨을 복원한다. init과 목록 서명이 바뀐 틱이 부른다. */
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
/** 슬롯 0 라벨에 GPU 조회 실패 사유를 표시하거나(err) 원래 이름으로 되돌린다(빈 문자열). */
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

/** 슬롯 순번의 라디오 input 요소(없으면 null). */
function auxRadio(slot) {
  return document.querySelector(`input[name="asr-gpu"][value="${slot}"]`);
}

// 선택된 슬롯의 Vulkan gpu_id. 선택/GPU 없음은 -1(자동).
// 그룹이 비활성(온오프 꺼짐)이어도 마지막 선택을 그대로 돌려준다 — 라디오의 체크
// 상태는 부모 그룹의 활성/비활성과 무관하게 유지된다 (ttsfilter collectAuxGpu와 동일).
/** 선택된 슬롯의 Vulkan gpu_id를 돌려준다. 선택·GPU가 없으면 -1(자동). */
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
/** 저장된 gpu_id(ASR_GPU_INDEX)를 슬롯 라디오에 반영한다. 목록에 없으면 슬롯 0. */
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
/** ws "gpu" 핸들러(1초) — 사용량 라벨 갱신, 조회 실패는 사유만 표시, 목록 서명이 바뀌면 행 재구성. */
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
/** 모듈 계약 — 설정 로드 값을 폼에 반영한다(있는 키만). main.js가 GET /api/config 뒤에 부른다. */
export function applyConfig(data) {
  if (!data) return;
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;

  if (has("ASR_ENABLED")) {
    savedAsrOn = truthy(data.ASR_ENABLED);                          // 저장된 켜짐/꺼짐 — 상태 줄의 '사용 안 함' 판정(홈 부품 줄과 같다)
    setRadio("asr-enable", savedAsrOn);
  }
  if (has("ASR_MODEL")) setSelect("asr-model", data.ASR_MODEL);     // 꺼진(미설치) 1.7B도 저장값이면 그대로 고른다
  if (has("ASR_GPU_INDEX")) applyAuxGpu(parseInt(data.ASR_GPU_INDEX, 10));
  syncModelAvailability();

  // 로드 값이 기본 체크(아니오)와 같으면 change 이벤트가 오지 않아 종속 그룹이
  // 어긋난다 — ttsfilter가 applyConfig 끝에서 명시 동기화하는 것과 같은 이유.
  updateAsrUiState();
  renderStatusLine();
}

/** 모듈 계약 — 설정 저장 결과(main.js가 저장이 끝날 때마다 부른다 — 실패는 ok:false). 저장에 성공했으면 보낸 폼(sent — main.js가 PUT 본문으로
 *  보낸 설정)의 켜짐/꺼짐이 저장된 값이다 — 상태 줄의 '사용 안 함' 판정을 맞춘다(홈 부품 줄은 같은 일을 GET /api/config로 다시 읽어 한다). 저장하는
 *  동안 바꾼 라디오(미적용으로 남는다)는 저장값이 아니다(7단계 최종 검토). 보낸 폼이 없으면(옛 호출) 지금 폼. 실패한 저장은 저장값을 바꾸지 않는다. */
export function onSaved(result, sent) {
  if (!result || !result.ok) return;
  savedAsrOn = truthy((sent || collectConfig()).ASR_ENABLED);
  renderStatusLine();
}

/** 모듈 계약 — 저장 키 3개(ASR_ENABLED·ASR_MODEL·ASR_GPU_INDEX)를 모은다. dirty 폴링이 매초 부르므로 순수 읽기. */
export function collectConfig() {
  return {
    ASR_ENABLED: getRadio("asr-enable"),
    ASR_MODEL: document.getElementById("asr-model").value,
    ASR_GPU_INDEX: collectAuxGpu(),
  };
}

// ── 잡동사니 (ttsfilter와 동일 유틸 — 공유 모듈 없는 복제 관례) ──────────────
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

/** select에 value를 대소문자 무시로 맞춘다. 목록에 없는 값은 무시. */
function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다. 목록에 없는 값은 무시한다 (ttsfilter setSelect와 동일).
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

// DB는 tinyint(0/1), 구 config.json은 bool/문자열로 올 수 있다 — 둘 다 받는다
/** 서버가 준 불리언 표기(0/1·"0"·"false"·bool)를 boolean으로 해석한다. */
function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
