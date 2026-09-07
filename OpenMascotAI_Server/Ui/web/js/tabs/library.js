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
// 모듈 계약: init(state)만 — 다운로드 탭은 config와 무관하므로
// applyConfig/collectConfig는 두지 않는다.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { appendLog } from "./monitoring.js";

// 필수 파일 7행 — 제목은 Ui/untitled.ui의 해당 QGroupBox title 그대로 (Asr·Speaker는 신규).
// LlamaCpp·LlamaCppCuda는 설치 여부·CUDA 가용성에 따라 동적으로 정해지므로 여기 두지
// 않는다 (setLlamaTitles 참고).
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
const QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"];

const ROW_TITLES = {
  GptSoVits: "GptSoVits (TTS 구동/모델)",
  Ffmpeg: "FFmpeg (윈도우 전용 · 오디오 처리)",
  Emotion: "감정분석 모델",
  Asr: "음성인식 모델 (Qwen3-ASR 0.6B)",
  Speaker: "화자 인식 모델 (내 목소리만 듣기)",
  Gemma4_e2b: "Gemma4 E2B (QAT)",
  Gemma4_e4b: "Gemma4 E4B (QAT)",
  Gemma4_12b: "Gemma4 12B (QAT)",
  Gemma4_26b_a4b: "Gemma4 26B-A4B (QAT)",
  Gemma4_31b: "Gemma4 31B (QAT)",
};

function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

// ── Ui/utils.py human_bytes/human_time 포팅 ────────────────────────────────────
const BYTE_UNITS = ["B", "KB", "MB", "GB", "TB", "PB"];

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
export function init(state) {
  document.getElementById("tab-library").innerHTML = `
    <div class="row">
      <button id="lib-subtab-essential" class="accent">필수 파일</button>
      <button id="lib-subtab-qat">Gemma4_QAT</button>
      <button id="lib-subtab-lora">LoRA</button>
    </div>
    <div id="lib-view-essential">
      <div class="card">
        <div class="row"><h3>필수 파일</h3><span class="spacer"></span>
          <button id="lib-download-all">전부 다운로드</button></div>
      </div>
      ${ESSENTIAL_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-qat" style="display:none">
      ${QAT_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-lora" style="display:none">
      <div class="card">
        <div class="row"><h3>캐릭터 LoRA</h3></div>
        <div class="row"><span class="muted">모델 폴더(Models/LLM/&lt;모델&gt;/) 안에 저장됩니다. 받은 뒤 LLM 탭의 LoRA 드롭다운에서 고르세요. 각 행에 마우스를 올리면 파일명 규칙이 보입니다.</span></div>
      </div>
      ${loraItems(state).map((item) => rowHtml(item.key)).join("")}
    </div>`;

  // 제목은 전부 textContent로 세운다 (innerHTML에 서버발 문자열을 절대 넣지 않는다).
  for (const key of ESSENTIAL_KEYS.concat(QAT_KEYS)) {
    if (key === "LlamaCpp" || key === "LlamaCppCuda") continue;
    setTitle(key, ROW_TITLES[key]);
  }
  setLlamaTitles(state);

  // LoRA 행 제목·툴팁은 서버 페이로드 그대로 — textContent/title 속성으로만 싣는다(innerHTML 금지).
  for (const item of loraItems(state)) {
    setTitle(item.key, item.title || "");
    const row = document.getElementById(`lib-row-${item.key}`);
    if (row) row.title = item.tooltip || "";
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

function loraItems(state) {
  const items = (state && Array.isArray(state.lora_items)) ? state.lora_items : [];
  return items.filter((item) => item && typeof item.key === "string" && LORA_KEY_RE.test(item.key));
}

function allRowKeys(state) {
  return ESSENTIAL_KEYS.concat(QAT_KEYS, loraItems(state).map((item) => item.key));
}

function rowHtml(key) {
  return `
    <div class="card" id="lib-row-${key}">
      <div class="row"><h3 id="lib-title-${key}"></h3></div>
      <div class="row"><progress id="lib-bar-${key}" max="100" value="0" class="grow"></progress></div>
      <div class="row">
        <span id="lib-pct-${key}" class="muted">진행률: 0% (- / -)</span>
        <span id="lib-speed-${key}" class="muted">속도: -</span>
        <span id="lib-eta-${key}" class="muted">남은시간: </span>
      </div>
      <div class="row">
        <span id="lib-status-${key}">상태: 대기</span>
        <span class="spacer"></span>
        <button id="lib-start-${key}">다운로드</button>
        <button id="lib-cancel-${key}" disabled>취소</button>
      </div>
    </div>`;
}

function setTitle(key, text) {
  const el = document.getElementById(`lib-title-${key}`);
  if (el) el.textContent = text;
}

// ── llama.cpp 행 제목 규칙 — Vulkan은 기존 규칙, CUDA는 설치 빌드·판정 버전·불가 사유 (스펙 2026-09-07 §3-5)
function setLlamaTitles(state) {
  const builds = (state && state.llama_installed_builds) || {};
  const vk = builds.vulkan || (state && state.llama_installed_build);
  setTitle("LlamaCpp", vk
    ? `llama.cpp (Vulkan) — ${vk} 설치됨`
    : "llama.cpp (Vulkan) — 항상 최신 버전을 받습니다");
  // 제목은 행의 실제 상태(다운로드 버튼의 활성 여부)와 같은 근거를 봐야 한다 —
  // cuda_item은 서버가 기동 시 확정한 필수 항목(essential_items) 그대로이고,
  // cuda_availability는 요청마다 다시 열거한 값이다. 기동 때 GPU 열거가 일시적으로
  // 실패하면 둘이 어긋나(행은 비활성인데 제목은 '선택') 사용자가 혼란스럽다.
  const item = state && state.cuda_item;
  if (builds.cuda) {
    setTitle("LlamaCppCuda", `llama.cpp (CUDA ${builds.cuda_version}) — ${builds.cuda} 설치됨`);
  } else if (item) {
    setTitle("LlamaCppCuda", item.enabled
      ? `llama.cpp (CUDA ${item.version}) — 선택 · NVIDIA 전용, 항상 최신 버전을 받습니다`
      : `llama.cpp (CUDA) — ${item.reason || "사용 불가"}`);
  } else {
    // cuda_item이 없는 구버전 서버 응답용 폴백 — cuda_supported는 OS 게이트(윈도우 전용
    // 프리빌드), cuda_availability는 GPU·드라이버 판정이다. 리눅스에서는 드라이버 판정이
    // 통과해도 받을 수 있는 빌드가 없으므로 OS 사유가 판정 사유보다 앞선다.
    const cudaSupported = Boolean(state && state.cuda_supported);
    const avail = (state && state.cuda_availability) || {};
    if (cudaSupported && avail.version) {
      setTitle("LlamaCppCuda", `llama.cpp (CUDA ${avail.version}) — 선택 · NVIDIA 전용, 항상 최신 버전을 받습니다`);
    } else {
      const reason = !cudaSupported
        ? "Windows 전용 (리눅스는 CUDA 프리빌드 없음)" : (avail.reason || "사용 불가");
      setTitle("LlamaCppCuda", `llama.cpp (CUDA) — ${reason}`);
    }
  }
}

// 설치 완료가 보고된 뒤에는 파일시스템을 다시 스캔해야 정확한 빌드 번호를 알 수 있다.
// status_text를 파싱해 빌드 번호를 뽑아내는 대신, GET /api/state를 다시 불러
// downloads.llama_installed_builds()(binaries.find_installed 스캔)가 계산한 값을 그대로 쓴다.
async function refreshLlamaTitles() {
  try {
    const state = await api.get("/api/state");
    setLlamaTitles(state);
  } catch (err) {
    log(`[llama.cpp] 설치 상태 재조회 실패: ${err.message}`, "log-error");
  }
}

// ── 행 상태 반영 ─────────────────────────────────────────────────────────────
// download_progress payload 계약 그대로: key, running, done, error, pct, received,
// total, speed_bps, eta_s, status_text, disabled (Core/manager/downloads.py 모듈 상단 주석)
function applyRowState(key, p) {
  const bar = document.getElementById(`lib-bar-${key}`);
  if (!bar) return;   // 알 수 없는 키 — 이 탭이 그리지 않는 행(예: Asr17)
  const payload = p || {};

  bar.value = payload.pct || 0;
  document.getElementById(`lib-pct-${key}`).textContent =
    `진행률: ${payload.pct || 0}% (${humanBytes(payload.received)} / ${humanBytes(payload.total)})`;
  document.getElementById(`lib-speed-${key}`).textContent =
    payload.speed_bps === null || payload.speed_bps === undefined
      ? "속도: -" : `속도: ${humanBytes(payload.speed_bps)}/s`;
  document.getElementById(`lib-eta-${key}`).textContent =
    payload.eta_s === null || payload.eta_s === undefined
      ? "남은시간: " : `남은시간: ${humanTime(payload.eta_s)}`;
  document.getElementById(`lib-status-${key}`).textContent = payload.status_text || "";

  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  start.disabled = Boolean(payload.disabled) || Boolean(payload.running);
  cancel.disabled = Boolean(payload.disabled) || !payload.running;
}

// ── 버튼 배선 ────────────────────────────────────────────────────────────────
function wireRow(key) {
  document.getElementById(`lib-start-${key}`).addEventListener("click", async () => {
    const start = document.getElementById(`lib-start-${key}`);
    start.disabled = true;
    try {
      await api.post(`/api/downloads/${key}/start`);
      // 성공하면 곧바로 download_progress(running=true)가 와서 버튼 상태를 이어받는다.
    } catch (err) {
      start.disabled = false;
      log(`[다운로드 시작 실패: ${key}] ${err.message}`, "log-error");
    }
  });

  document.getElementById(`lib-cancel-${key}`).addEventListener("click", async () => {
    try {
      await api.post(`/api/downloads/${key}/cancel`);
    } catch (err) {
      log(`[다운로드 취소 실패: ${key}] ${err.message}`, "log-error");
    }
  });
}

async function onDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  btn.disabled = true;
  try {
    await api.post("/api/downloads/essentials");
  } catch (err) {
    log(`[전부 다운로드 실패] ${err.message}`, "log-error");
  } finally {
    btn.disabled = false;
  }
}

// ── 서브탭 전환 ──────────────────────────────────────────────────────────────
function switchSubtab(which) {
  for (const name of SUBTABS) {
    const active = name === which;
    document.getElementById(`lib-view-${name}`).style.display = active ? "" : "none";
    document.getElementById(`lib-subtab-${name}`).classList.toggle("accent", active);
  }
}

// ── ws "download_progress" ──────────────────────────────────────────────────
function onDownloadProgress(payload) {
  if (!payload || !payload.key) return;
  applyRowState(payload.key, payload);

  // llama.cpp 설치 완료 보고 → 제목을 다시 계산해야 하므로 상태를 재조회한다
  // (status_text 문자열 파싱이 아니라 done && "설치 완료" 포함 여부만 트리거로 쓴다).
  if ((payload.key === "LlamaCpp" || payload.key === "LlamaCppCuda") && payload.done
      && typeof payload.status_text === "string" && payload.status_text.includes("설치 완료")) {
    refreshLlamaTitles();
  }
}
