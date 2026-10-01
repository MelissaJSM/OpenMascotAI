// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library.js
// 라이브러리 탭 — 필수 파일 7행 + Gemma4_QAT 5행 + LoRA 10행(서버 lora_items) 다운로드 UI.
// 기존 PyQt 위젯(Ui/untitled.ui 다운로드 그룹박스 10개 + Ui/download_controller.py +
// Ui/download_task.py·archive_download_task.py)을 1:1로 옮겼다.
//   · 진행 상황은 서버가 소유한다 — 이 파일은 렌더와 이벤트 배선만 한다
//     (Core/manager/downloads.py의 download_progress payload를 그대로 반영)
//   · human_bytes/human_time은 Ui/utils.py 줄 14~54의 JS 포팅 (아래에 그대로 둔다)
//   · llama.cpp 행 제목(Vulkan·CUDA 2행)은 설치 상태·CUDA 판정에 따라 동적이다
//     (setLlamaTitles — Ui/download_controller.py 줄 173~180 + 스펙 2026-09-07 §3-5)
//   · 받은 양이 있을 때 [취소]는 먼저 묻는다(취소하면 받던 파일이 지워질 수 있다). 실패한 행은 빨강 테두리·상태 글자에
//     [다운로드]가 [다시 시도]로 바뀐다 — 같은 항목을 다시 요청한다(보고서 U12, 색 규칙은 asr.js와 같다).
//     상태 줄은 서버가 보낸 사람 말(status_text — "{0} 필요, {1} 남음"처럼 숫자가 든 문장 포함)이 우선이고, 서버 문구가
//     없을 때만 실패 사유 코드(error_code — 서버 download_http.ERROR_CODES)별 DOWNLOAD_ERROR_TEXT 문구로 대신한다(S4 후속).
//   · 행 제목 옆에 설치 여부·용량(보고서 U5) — /api/state.downloads·download_progress의 installed·size_bytes·available.
//     설치됨이면 "설치됨" 배지·용량·[다시 받기](크기·해시가 맞는 파일은 건너뛴다), 리포 ID가 빈 항목(available false)은
//     처음부터 버튼을 끄고 "준비 중" 배지.
// 모듈 계약: init(state)만 — 다운로드 탭은 config와 무관하므로
// applyConfig/collectConfig는 두지 않는다.
// EN: Library tab — download rows for essentials, Gemma4 QAT models and character LoRAs, with an "installed" badge,
//     size and "download again", and disabled "coming soon" rows for items without a repository. The server owns
//     progress (ws download_progress); this file renders rows and wires start/cancel. main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { notify } from "../notice.js";
import { appendLog } from "./monitoring.js";
import { t, tErr, tMsg } from "../i18n.js";

// 필수 파일 7행 — 제목은 Ui/untitled.ui의 해당 QGroupBox title 그대로 (Asr·Speaker는 신규).
// LlamaCpp·LlamaCppCuda는 설치 여부·CUDA 가용성에 따라 동적으로 정해지므로 여기 두지
// 않는다 (setLlamaTitles 참고). 제목은 원문 — 그릴 때 t(ROW_TITLES[key])
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
const QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"];

const ROW_TITLES = {
  GptSoVits: "GptSoVits (TTS 구동/모델)", // loc-key
  Ffmpeg: "FFmpeg (윈도우 전용 · 오디오 처리)", // loc-key
  Emotion: "감정분석 모델", // loc-key
  Asr: "음성인식 모델 (Qwen3-ASR 0.6B)", // loc-key
  Speaker: "화자 인식 모델 (내 목소리만 듣기)", // loc-key
  Gemma4_e2b: "Gemma4 E2B (QAT)",
  Gemma4_e4b: "Gemma4 E4B (QAT)",
  Gemma4_12b: "Gemma4 12B (QAT)",
  Gemma4_26b_a4b: "Gemma4 26B-A4B (QAT)",
  Gemma4_31b: "Gemma4 31B (QAT)",
};

// 실패 사유 코드 → 할 일 문장(보고서 U12). 서버 상태 줄(status_text)이 없을 때만 대신 쓴다 — 서버는 같은 원문(같은 번역 키)에
// 숫자가 든 사람 말("저장 공간 부족 — 12 GB 필요, 3 GB 남음")까지 보내므로 이 표가 그것을 덮으면 안 된다(S4 후속).
// 코드를 싣는 쪽은 서버 Core/manager/download_http.py(S4 D17)이고, 이름을 바꾸면 여기도 함께 바꾼다. 문구는 원문 — 쓰는 곳에서 t()
const DOWNLOAD_ERROR_TEXT = {
  network: "상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요", // loc-key
  timeout: "상태: 시간 초과 — 잠시 뒤 다시 시도하세요", // loc-key
  disk_full: "상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요", // loc-key
  permission: "상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요", // loc-key
};

const lastRowState = new Map();   // 행 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양 판정)

/** 모니터링 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

// ── Ui/utils.py human_bytes/human_time 포팅 ────────────────────────────────────
const BYTE_UNITS = ["B", "KB", "MB", "GB", "TB", "PB"];

/** 바이트 수를 "12.34 MB" 형식으로(Ui/utils.py human_bytes 포팅). null이면 "-". */
function humanBytes(n) {
  if (n === null || n === undefined) return "-";
  let size = Number(n);
  let i = 0;
  while (size >= 1024 && i < BYTE_UNITS.length - 1) {
    size /= 1024;
    i += 1;
  }
  return `${size.toFixed(2)} ${BYTE_UNITS[i]}`;
}

/** 초를 "1h 02m 03s" 형식으로(human_time 포팅). 음수·비유한 값은 "-". */
function humanTime(seconds) {
  if (seconds === null || seconds === undefined || seconds < 0 || !Number.isFinite(seconds)) {
    return "-";
  }
  const total = Math.trunc(seconds);
  const s = total % 60;
  const totalM = Math.trunc(total / 60);
  const m = totalM % 60;
  const h = Math.trunc(totalM / 60);
  if (h > 0) return `${h}h ${String(m).padStart(2, "0")}m ${String(s).padStart(2, "0")}s`;
  if (m > 0) return `${m}m ${String(s).padStart(2, "0")}s`;
  return `${s}s`;
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM(서브탭 3개·행들)을 조립하고 제목·초기 진행 상태·버튼·ws를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-library").innerHTML = `
    <div class="row">
      <button id="lib-subtab-essential" class="accent">${t("필수 파일")}</button>
      <button id="lib-subtab-qat">Gemma4_QAT</button>
      <button id="lib-subtab-lora">LoRA</button>
    </div>
    <div id="lib-view-essential">
      <div class="card">
        <div class="row"><h3>${t("필수 파일")}</h3><span class="spacer"></span>
          <button id="lib-download-all">${t("전부 다운로드")}</button></div>
      </div>
      ${ESSENTIAL_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-qat" style="display:none">
      ${QAT_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-lora" style="display:none">
      <div class="card">
        <div class="row"><h3>${t("캐릭터 LoRA")}</h3></div>
        <div class="row"><span class="muted">${t("모델 폴더(Models/LLM/&lt;모델&gt;/) 안에 저장됩니다. 받은 뒤 LLM 탭의 LoRA 드롭다운에서 고르세요. 각 행에 마우스를 올리면 파일명 규칙이 보입니다.")}</span></div>
      </div>
      ${loraItems(state).map((item) => rowHtml(item.key)).join("")}
    </div>`;

  // 제목은 전부 textContent로 세운다 (innerHTML에 서버발 문자열을 절대 넣지 않는다).
  for (const key of ESSENTIAL_KEYS.concat(QAT_KEYS)) {
    if (key === "LlamaCpp" || key === "LlamaCppCuda") continue;
    setTitle(key, t(ROW_TITLES[key]));
  }
  setLlamaTitles(state);

  // LoRA 행 제목·툴팁은 서버 페이로드(tMsg로 번역) — textContent/title 속성으로만 싣는다(innerHTML 금지).
  for (const item of loraItems(state)) {
    setTitle(item.key, item.title ? tMsg(item, "title") : "");
    const row = document.getElementById(`lib-row-${item.key}`);
    if (row) row.title = item.tooltip ? tMsg(item, "tooltip") : "";
  }

  // 초기 상태 복원 — state.downloads[key] 스냅샷 (Core/manager/downloads.snapshot)
  const downloads = (state && state.downloads) || {};
  for (const key of allRowKeys(state)) {
    applyRowState(key, downloads[key]);
    wireRow(key);
  }

  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
  for (const name of SUBTABS) {
    document.getElementById(`lib-subtab-${name}`).addEventListener("click", () => switchSubtab(name));
  }

  on("download_progress", onDownloadProgress);
}

// 하위 탭 이름 — 버튼 id(lib-subtab-<name>)·뷰 id(lib-view-<name>) 접미와 같다
const SUBTABS = ["essential", "qat", "lora"];

// /api/state.lora_items — {key, title, tooltip} 목록(서버 등록부 build_lora_items 순서). 없으면 빈 목록.
// 키는 rowHtml의 id 속성(innerHTML)에 들어가므로 영숫자·밑줄만 통과시킨다 — 렌더와 조회가 늘 같은 id를 보게.
const LORA_KEY_RE = /^[A-Za-z0-9_]+$/;

/** /api/state.lora_items 중 키가 안전한(영숫자·밑줄) 항목만 돌려준다. */
function loraItems(state) {
  const items = (state && Array.isArray(state.lora_items)) ? state.lora_items : [];
  return items.filter((item) => item && typeof item.key === "string" && LORA_KEY_RE.test(item.key));
}

/** 이 탭이 그리는 모든 행 키(필수 + QAT + LoRA). */
function allRowKeys(state) {
  return ESSENTIAL_KEYS.concat(QAT_KEYS, loraItems(state).map((item) => item.key));
}

/** 다운로드 행 카드 HTML(제목은 비워 두고 setTitle이 textContent로 채운다). 제목 옆에 설치 배지·용량 자리(보고서 U5). */
function rowHtml(key) {
  return `
    <div class="card" id="lib-row-${key}">
      <div class="row"><h3 id="lib-title-${key}"></h3>
        <span id="lib-badge-${key}" class="lib-badge"></span>
        <span id="lib-size-${key}" class="lib-size muted"></span></div>
      <div class="row"><progress id="lib-bar-${key}" max="100" value="0" class="grow"></progress></div>
      <div class="row">
        <span id="lib-pct-${key}" class="muted">${t("진행률: {0}% ({1} / {2})", 0, "-", "-")}</span>
        <span id="lib-speed-${key}" class="muted">${t("속도: {0}", "-")}</span>
        <span id="lib-eta-${key}" class="muted">${t("남은시간: {0}", "")}</span>
      </div>
      <div class="row">
        <span id="lib-status-${key}">${t("상태: 대기")}</span>
        <span class="spacer"></span>
        <button id="lib-start-${key}">${t("다운로드")}</button>
        <button id="lib-cancel-${key}" disabled>${t("취소")}</button>
      </div>
    </div>`;
}

/** 행 제목 h3에 textContent로 문구를 넣는다. */
function setTitle(key, text) {
  const el = document.getElementById(`lib-title-${key}`);
  if (el) el.textContent = text;
}

// ── llama.cpp 행 제목 규칙 — Vulkan은 기존 규칙, CUDA는 설치 빌드·판정 버전·불가 사유 (스펙 2026-09-07 §3-5)
/** llama.cpp Vulkan·CUDA 두 행의 제목을 설치 상태·CUDA 판정으로 계산해 세운다. */
function setLlamaTitles(state) {
  const builds = (state && state.llama_installed_builds) || {};
  const vk = builds.vulkan || (state && state.llama_installed_build);
  setTitle("LlamaCpp", vk
    ? t("llama.cpp (Vulkan) — {0} 설치됨", vk)
    : t("llama.cpp (Vulkan) — 항상 최신 버전을 받습니다"));
  // 제목은 행의 실제 상태(다운로드 버튼의 활성 여부)와 같은 근거를 봐야 한다 —
  // cuda_item은 서버가 기동 시 확정한 필수 항목(essential_items) 그대로이고,
  // cuda_availability는 요청마다 다시 열거한 값이다. 기동 때 GPU 열거가 일시적으로
  // 실패하면 둘이 어긋나(행은 비활성인데 제목은 '선택') 사용자가 혼란스럽다.
  const item = state && state.cuda_item;
  if (builds.cuda) {
    setTitle("LlamaCppCuda", t("llama.cpp (CUDA {0}) — {1} 설치됨", builds.cuda_version ?? "", builds.cuda));
  } else if (item) {
    setTitle("LlamaCppCuda", item.enabled
      ? t("llama.cpp (CUDA {0}) — 선택 · NVIDIA 전용, 항상 최신 버전을 받습니다", item.version ?? "")
      : t("llama.cpp (CUDA) — {0}", item.reason ? tMsg(item, "reason") : t("사용 불가")));
  } else {
    // cuda_item이 없는 구버전 서버 응답용 폴백 — cuda_supported는 OS 게이트(이 프로그램은 CUDA를
    // Windows에서만 받는다), cuda_availability는 GPU·드라이버 판정이다. 리눅스에서는 드라이버 판정이
    // 통과해도 받지 않으므로 OS 사유가 판정 사유보다 앞선다. 문장은 서버 레지스트리 사유와 같다.
    const cudaSupported = Boolean(state && state.cuda_supported);
    const avail = (state && state.cuda_availability) || {};
    if (cudaSupported && avail.version) {
      setTitle("LlamaCppCuda", t("llama.cpp (CUDA {0}) — 선택 · NVIDIA 전용, 항상 최신 버전을 받습니다", avail.version));
    } else {
      const reason = !cudaSupported
        ? t("Windows 전용 (리눅스는 Vulkan 사용)") : (avail.reason ? tMsg(avail, "reason") : t("사용 불가"));
      setTitle("LlamaCppCuda", t("llama.cpp (CUDA) — {0}", reason));
    }
  }
}

// 설치 완료가 보고된 뒤에는 파일시스템을 다시 스캔해야 정확한 빌드 번호를 알 수 있다.
// status_text를 파싱해 빌드 번호를 뽑아내는 대신, GET /api/state를 다시 불러
// downloads.llama_installed_builds()(binaries.find_installed 스캔)가 계산한 값을 그대로 쓴다.
/** GET /api/state를 다시 읽어 llama.cpp 행 제목을 갱신한다(설치 완료 보고 뒤). */
async function refreshLlamaTitles() {
  try {
    const state = await api.get("/api/state");
    setLlamaTitles(state);
  } catch (err) {
    log(t("[llama.cpp] 설치 상태 재조회 실패: {0}", tErr(err)), "log-error");
  }
}

// ── 행 상태 반영 ─────────────────────────────────────────────────────────────
// download_progress payload 계약 그대로: key, running, done, error, pct, received,
// total, speed_bps, eta_s, status_text, disabled (Core/manager/downloads.py 모듈 상단 주석)
/** download_progress 페이로드를 해당 행의 막대·진행률·속도·남은시간·상태(색)·버튼(다운로드/다시 시도)에 반영한다. */
function applyRowState(key, p) {
  const bar = document.getElementById(`lib-bar-${key}`);
  if (!bar) return;   // 알 수 없는 키 — 이 탭이 그리지 않는 행(예: Asr17)
  const payload = p || {};
  lastRowState.set(key, payload);
  // 이번 세션에 아직 손대지 않은 설치된 행 — "0% · 상태: 대기" 대신 꽉 찬 막대와 "설치됨"으로 보인다(보고서 U5)
  const idleInstalled = payload.installed === true && !payload.running && !payload.done && !payload.error;

  bar.value = idleInstalled ? 100 : (payload.pct || 0);
  // 진행률·속도·남은시간 줄은 받는 동안의 정보 — 설치된 채 쉬는 행에서는 비운다
  document.getElementById(`lib-pct-${key}`).textContent = idleInstalled ? ""
    : t("진행률: {0}% ({1} / {2})", payload.pct || 0, humanBytes(payload.received), humanBytes(payload.total));
  document.getElementById(`lib-speed-${key}`).textContent = idleInstalled ? ""
    : (payload.speed_bps === null || payload.speed_bps === undefined
        ? t("속도: {0}", "-") : t("속도: {0}", `${humanBytes(payload.speed_bps)}/s`));
  document.getElementById(`lib-eta-${key}`).textContent = idleInstalled ? ""
    : (payload.eta_s === null || payload.eta_s === undefined
        ? t("남은시간: {0}", "") : t("남은시간: {0}", humanTime(payload.eta_s)));
  // 실패는 빨강·완료는 초록(asr.js applyDownloadState와 같은 규칙). 실패 중에도 새로 받기 시작하면(running) 색을 푼다
  const failed = Boolean(payload.error) && !payload.running;
  // 받을 곳이 정해지지 않은 항목(리포 ID 미채움 — available false)은 처음부터 막는다(보고서 U5)
  const unavailable = payload.available === false;
  const status = document.getElementById(`lib-status-${key}`);
  // 서버 사람 말이 우선 — 코드별 고정 문구는 서버 문구가 없을 때만(공간 부족의 "{0} 필요, {1} 남음"을 덮지 않게, S4 후속)
  if (unavailable && !payload.running) status.textContent = t("상태: 준비 중 — 아직 받을 수 있는 파일이 올라오지 않았습니다");
  else if (idleInstalled) status.textContent = t("상태: 설치됨");
  else if (payload.status_text) status.textContent = tMsg(payload, "status_text");
  else status.textContent = failed && DOWNLOAD_ERROR_TEXT[payload.error_code] ? t(DOWNLOAD_ERROR_TEXT[payload.error_code]) : "";
  status.className = failed ? "log-error" : (payload.done && !payload.running ? "log-success" : "");
  const row = document.getElementById(`lib-row-${key}`);
  if (row) row.classList.toggle("lib-row-error", failed);
  renderInstallBadge(key, payload, unavailable);

  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  // 설치됨이면 [다시 받기] — 크기·해시가 맞는 파일은 건너뛰고 빠지거나 깨진 것만 다시 받는다
  start.textContent = failed ? t("다시 시도") : (payload.installed === true ? t("다시 받기") : t("다운로드"));
  start.title = payload.installed === true && !failed
    ? t("이미 받은 파일은 크기·해시를 확인해 건너뛰고, 빠지거나 깨진 파일만 다시 받습니다") : "";
  start.disabled = Boolean(payload.disabled) || Boolean(payload.running) || unavailable;
  cancel.disabled = Boolean(payload.disabled) || !payload.running;
}

/** 행 제목 옆 배지·용량(보고서 U5) — 설치됨(초록)·준비 중(회색), 용량은 알면(설치된 파일 합 또는 받을 크기). */
function renderInstallBadge(key, payload, unavailable) {
  const badge = document.getElementById(`lib-badge-${key}`);
  const size = document.getElementById(`lib-size-${key}`);
  if (badge) {
    badge.classList.remove("installed", "pending");
    // llama.cpp 두 행은 제목이 이미 "— b1234 설치됨"(setLlamaTitles)이라 배지를 겹쳐 달지 않는다
    const titled = key === "LlamaCpp" || key === "LlamaCppCuda";
    if (payload.installed === true && !titled) { badge.textContent = t("설치됨"); badge.classList.add("installed"); }
    // 문맥 키 — 같은 원문 "준비 중"이 표시등 낱말(기동 중)로도 쓰여 번역이 다르다
    else if (unavailable) { badge.textContent = t("준비 중", { ctx: "업로드 전" }); badge.classList.add("pending"); }
    else badge.textContent = "";
  }
  if (size) {
    const bytes = Number(payload.size_bytes);
    size.textContent = Number.isFinite(bytes) && bytes > 0
      ? (payload.installed === true ? humanBytes(bytes) : t("약 {0}", humanBytes(bytes))) : "";
  }
}

// ── 버튼 배선 ────────────────────────────────────────────────────────────────
/** 행의 [다운로드]/[취소] 버튼에 POST /api/downloads/{key}/start·cancel을 배선한다. */
function wireRow(key) {
  document.getElementById(`lib-start-${key}`).addEventListener("click", async () => {
    const start = document.getElementById(`lib-start-${key}`);
    start.disabled = true;
    try {
      await api.post(`/api/downloads/${key}/start`);
      // 성공하면 곧바로 download_progress(running=true)가 와서 버튼 상태를 이어받는다.
    } catch (err) {
      start.disabled = false;
      log(t("[다운로드 시작 실패: {0}] {1}", key, tErr(err)), "log-error");
    }
  });

  document.getElementById(`lib-cancel-${key}`).addEventListener("click", async () => {
    // 받은 양이 있으면 묻는다 — 취소하면 받던 파일이 지워져 처음부터 다시 받아야 할 수 있다(보고서 U12)
    const received = Number((lastRowState.get(key) || {}).received || 0);
    if (received > 0) {
      const title = (document.getElementById(`lib-title-${key}`) || {}).textContent || key;
      if (!window.confirm(t("{0} 다운로드를 취소할까요?", title) + "\n"
                          + t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", humanBytes(received)))) return;
    }
    try {
      await api.post(`/api/downloads/${key}/cancel`);
    } catch (err) {
      log(t("[다운로드 취소 실패: {0}] {1}", key, tErr(err)), "log-error");
    }
  });
}

/** [전부 다운로드] — POST /api/downloads/essentials. */
async function onDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  btn.disabled = true;
  try {
    await api.post("/api/downloads/essentials");
  } catch (err) {
    log(t("[전부 다운로드 실패] {0}", tErr(err)), "log-error");
  } finally {
    btn.disabled = false;
  }
}

// ── 서브탭 전환 ──────────────────────────────────────────────────────────────
/** 서브탭(essential·qat·lora) 뷰 표시와 버튼 강조를 전환한다. */
function switchSubtab(which) {
  for (const name of SUBTABS) {
    const active = name === which;
    document.getElementById(`lib-view-${name}`).style.display = active ? "" : "none";
    document.getElementById(`lib-subtab-${name}`).classList.toggle("accent", active);
  }
}

// ── ws "download_progress" ──────────────────────────────────────────────────
/** ws "download_progress" 핸들러 — 행 상태 반영 + llama.cpp 설치 완료면 제목 재조회. */
function onDownloadProgress(payload) {
  if (!payload || !payload.key) return;
  applyRowState(payload.key, payload);

  // llama.cpp 설치 완료 보고 → 제목을 다시 계산해야 하므로 상태를 재조회한다
  // (status_text 문자열 파싱이 아니라 done && "설치 완료" 포함 여부만 트리거로 쓴다).
  if ((payload.key === "LlamaCpp" || payload.key === "LlamaCppCuda") && payload.done
      && typeof payload.status_text === "string" && payload.status_text.includes("설치 완료")) { // loc-ignore — 서버 원문 비교
    refreshLlamaTitles();
  }
}
