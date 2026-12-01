// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library.js
// 다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3 — 예전 '라이브러리', 탭 id·DOM id는 그대로) — 하위 탭 셋 "필수 파일 · Qwen3.8 27B ·
// 캐릭터 말투(LoRA)"(세그먼트 버튼, aria-pressed — 2026-12-01: 대화 모델 하위 탭은 Qwen3.8 27B 하나).
// 줄 그리기는 tabs/library/rows.js(쉬운 상태 칸·버튼 짝·받는 동안만 진행 막대·'▸ 자세히'),
// 이름·하는 일·원래 이름 표는 tabs/library/catalog.js와 홈과 같은 js/essentials.js. 이 파일은 자료와 요청만 맡는다:
//   · 진행 상황은 서버가 소유한다 — /api/state.downloads(부팅 스냅샷)와 ws download_progress를 줄에 그대로 넘긴다. ws가 열릴 때마다(js/ws.js
//     로컬 "open") /api/state를 다시 읽어 줄을 맞춘다 — 끊긴 동안이나 부팅 때 읽은 뒤 연결되기까지의 틈에 놓친 메시지가 있을 수 있다(첫 연결은
//     그 틈에 받는 중이던 줄이 있을 때만). 요청을 보낸 뒤 진행 메시지를 받은 줄은 그 메시지가 더 새것이라 그대로 둔다.
//   · 대화 엔진 두 줄은 /api/state의 설치 빌드(llama_installed_builds)·새 버전(llama_update — 관리 서버 기동 점검이 찾은 최신 빌드와
//     비교한 '새 버전 있음 [업데이트]', 로그 경고 줄은 고급 '기록·진단'에 그대로)·NVIDIA 판정(cuda_item)을 함께 본다. 설치가 끝나면 /api/state를
//     다시 읽어 맞추고(답이 오기 전에는 '새 버전 있음'을 보이지 않는다 — rows.js), 이미 있던 설치본이 새 빌드로 바뀌었으면 그 줄에 다시 시작
//     안내 한 줄. 기동 점검이 아직이거나(checked false) 지난 다시 읽기가 실패했으면 이 탭을 열 때 다시 읽고(20초에 한 번까지 — 부팅 때 읽은 것은
//     세지 않는다), 탭이 그대로 보이면 10초 뒤 한 번 더 읽는다. 늦게 온 옛 응답은 버린다.
//   · Qwen3.8 27B 하위 탭 맨 위에 이 컴퓨터의 그래픽카드 메모리(/api/state.gpu·ws gpu — 목록 구성이 같으면 다시 그리지 않고, 조회가 한두 번
//     실패해도 마지막 정상 목록을 둔다). 여덟 줄(1·2·3·4·5·6·8·16비트)은 한 리포에서 본체·mmproj·MTP를 골라 받는다(서버 build_qwen38_items). 받을 수
//     있는 대화 모델·캐릭터 말투가 아직 없으면 그 하위 탭에 길 안내(직접 구한 모델 넣기·외부 서비스 — 설명서 링크).
//   · 캐릭터 말투(LoRA) 줄은 /api/state.lora_items(서버 등록부 — 캐릭터 × Qwen 크기)로 캐릭터별로 묶어 그린다 — 줄 이름은 짝이 되는 대화 모델
//     이름("Qwen3.8 27B 8비트용"), 확인 창·알림에서는 캐릭터 이름까지("루시아(Qwen3.8 27B 8비트용)"), 저장 위치·파일 이름 규칙(서버 tooltip)은
//     그 줄의 '▸ 자세히'.
//   · [받기]/[다시 받기]/[업데이트]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 패널 안 창으로 묻고(취소하면
//     받던 파일이 지워질 수 있다 — dialog.js cancelDownloadDialog, 창이 열린 동안 받기가 끝났으면 보내지 않는다) POST …/cancel, [전부 받기]는
//     POST /api/downloads/essentials. 요청이 도는 동안 누른 버튼은 공용 js/busy.js로
//     바쁨(aria-disabled — 포커스 유지, 바쁜 동안의 누름은 무시한다). [전부 받기]는 필수 파일 줄이 하나라도 받는 중인 동안에도 바쁨이다.
// 모듈 계약: init(state)만 — 설정과 무관해 applyConfig/collectConfig는 두지 않는다.
// EN: Downloads tab — three sub-tabs (essential files, the Qwen3.8 27B sizes, character styles). Rows are drawn by tabs/library/rows.js from
//     the server-owned progress (/api/state.downloads + ws download_progress, re-synced from /api/state whenever the socket opens);
//     the chat-engine rows also show "update available" from the startup check's latest build and a restart note after an update.
//     The Qwen3.8 27B sub-tab shows this PC's graphics memory and a way forward when nothing can be downloaded yet. Busy buttons use
//     the shared js/busy.js (aria-disabled, focus stays); "Download all" stays busy while any essential row downloads.
//     main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
import { on } from "../ws.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import { CLIENT_SCREENS } from "../client_screens.js";
import { pageUrl } from "../docs.js";
import { ESSENTIAL_NAMES } from "../essentials.js";
import { listSignature } from "../gpu_util.js";
import { language, t, tErr, tMsg } from "../i18n.js";
import { ORIGINAL_NAMES, QWEN_MODELS, ROLES, modelName } from "./library/catalog.js";
import { paintRow, rowHtml, setRowText, sizeText } from "./library/rows.js";

// 필수 파일 7줄·Qwen3.8 27B 4줄 — 서버 등록부(build_essential_registry·build_qwen38_items)와 같은 순서(tests/manager/test_registry.py가 대조)
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
const QWEN_KEYS = ["Qwen38_27b_q1", "Qwen38_27b_q2", "Qwen38_27b_q3", "Qwen38_27b_q4", "Qwen38_27b_q5", "Qwen38_27b_q6", "Qwen38_27b_q8", "Qwen38_27b_bf16"];
const ENGINE_KEYS = ["LlamaCpp", "LlamaCppCuda"];   // 대화 엔진 두 줄 — 설치 빌드·새 버전을 /api/state에서 본다

// 하위 탭 이름 — 버튼 id(lib-subtab-<name>)·화면 id(lib-view-<name>) 접미와 같다
const SUBTABS = ["essential", "qwen", "lora"];

// /api/state.lora_items — {key, character, file, model, tooltip, …} 목록(서버 등록부 순서). 키는 rowHtml의 id 속성(innerHTML)에
// 들어가므로 영숫자·밑줄만 통과시킨다 — 그리기와 조회가 늘 같은 id를 보게.
const LORA_KEY_RE = /^[A-Za-z0-9_]+$/;
const STATE_RETRY_MS = 20_000;    // 기동 점검(대화 엔진 새 버전)이 아직이거나 지난 다시 읽기가 실패했을 때 이 탭을 열며 /api/state를 다시 읽는 최소 간격
const STATE_RECHECK_MS = 10_000;  // 그런 채 탭이 그대로 보이면 한 번 더 읽기까지
const PC_FAIL_TICKS = 3;          // 그래픽카드 조회가 이만큼 잇달아 실패해야 마지막 정상 목록 대신 실패 안내를 그린다(ws gpu는 1초마다 — 한 번 실패에 깜박이지 않게)

const rowState = new Map();     // 줄 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양·다시 그리기)
const rowSeen = new Map();      // 줄 키 → 그 줄의 마지막 download_progress를 받았을 때의 progressSeq — 다시 읽은 /api/state가 더 새 메시지를 덮지 않게
const restartNote = new Set();  // 이미 있던 설치본을 새 빌드로 바꾼 대화 엔진 줄 — 다시 시작 안내(그 줄을 다시 받기 시작하면 지운다)
let progressSeq = 0;            // 지금까지 받은 download_progress 수
let state = {};                 // 마지막 /api/state(부팅·다시 읽기) — 대화 엔진 줄의 빌드·새 버전·NVIDIA 판정, 캐릭터 말투 목록
let stateSeq = 0;               // /api/state 다시 읽기 순번 — 늦게 온 옛 응답은 버린다
let stateReadAt = 0;            // /api/state를 마지막으로 다시 읽은 때(ms) — 부팅 때 읽은 것은 세지 않는다(0)
let stateStale = false;         // 지난 다시 읽기가 실패했다 — 다음에 이 탭을 열 때 다시 읽는다
let recheckTimer = null;        // 탭을 연 뒤 한 번 더 읽는 타이머
let socketOpened = false;       // ws가 한 번이라도 열렸는가 — 첫 연결과 재연결을 가른다
let allRequesting = false;      // [전부 받기] 요청이 도는 중
let pcSig = null;               // 그래픽카드 메모리 줄에 지금 그려진 목록의 서명 — 같으면 다시 그리지 않는다
let pcListed = false;           // 그래픽카드 메모리 줄에 지금 정상 목록이 그려져 있는가
let pcFails = 0;                // 그래픽카드 조회가 잇달아 실패한 수

/** 기록·진단 탭 서버 기록 창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** /api/state.lora_items 중 키가 안전한(영숫자·밑줄) 항목만. 없으면 빈 목록. */
function loraItems(s) {
  const items = (s && Array.isArray(s.lora_items)) ? s.lora_items : [];
  return items.filter((item) => item && typeof item.key === "string" && LORA_KEY_RE.test(item.key));
}

/** 캐릭터 말투 줄을 캐릭터별로 묶는다(서버 순서 유지) — [[캐릭터 이름, [항목…]], …]. 캐릭터 이름은 값이라 번역하지 않는다. */
function loraGroups(items) {
  const groups = new Map();
  for (const item of items) {
    const name = typeof item.character === "string" && item.character ? item.character : "";
    if (!groups.has(name)) groups.set(name, []);
    groups.get(name).push(item);
  }
  return Array.from(groups.entries());
}

/** 이 탭이 그리는 모든 줄 키(필수 + 대화 모델(Qwen3.8 27B) + 캐릭터 말투). */
function allRowKeys() {
  return ESSENTIAL_KEYS.concat(QWEN_KEYS, loraItems(state).map((item) => item.key));
}

// ── 화면 조립 ─────────────────────────────────────────────────────────────────
/** 탭 화면(하위 탭 버튼·세 화면·줄들)을 그리고 이름·첫 상태·버튼·ws를 배선한다. main.js가 부팅 때 한 번 부른다(state = /api/state). */
export function init(s) {
  state = s || {};
  const lora = loraItems(state);
  document.getElementById("tab-library").innerHTML = `
    <div class="row lib-subtabs">
      <div class="seg" id="lib-subtabs" role="group" aria-label="${t("받을 것 고르기")}">
        <button type="button" id="lib-subtab-essential" class="active" aria-pressed="true">${t("필수 파일")}</button>
        <button type="button" id="lib-subtab-qwen" aria-pressed="false">Qwen3.8 27B</button>
        <button type="button" id="lib-subtab-lora" aria-pressed="false">${t("캐릭터 말투(LoRA)")}</button>
      </div>
    </div>
    <div id="lib-view-essential">
      <div class="card" id="lib-essential-card">
        <div class="row card-head"><h3>${t("필수 파일")}</h3><span class="spacer"></span>
          <button type="button" id="lib-download-all">${t("전부 받기")}</button></div>
        <div class="card-note">${t("서버가 쓰는 엔진과 모델입니다. 처음 한 번 [전부 받기]로 한꺼번에 받으면 됩니다 — 이미 받은 것은 확인만 하고 건너뜁니다.")}</div>
        <ul class="lib-list">${ESSENTIAL_KEYS.map(rowHtml).join("")}</ul>
      </div>
    </div>
    <div id="lib-view-qwen" hidden>
      <div class="card" id="lib-model-card">
        <div class="row card-head"><h3>Qwen3.8 27B</h3></div>
        <div class="lib-pc"><span class="muted">${t("이 컴퓨터의 그래픽카드 메모리:")}</span> <span id="lib-pc-mem"></span></div>
        <div class="card-note">${t("같은 모델을 여러 크기로 받을 수 있습니다. 숫자가 작을수록 가볍지만 답의 품질이 떨어집니다. 그래픽카드 메모리에 맞는 것 하나만 받으세요 — 그림을 보는 파일과 답을 빨리 뽑는 파일도 같은 폴더에 함께 받습니다.")}</div>
        <div class="card-note">${t("필요한 메모리는 대략적인 값입니다 — 받은 뒤 대화 모델 탭의 예상이 더 정확합니다.")}</div>
        <div class="row lib-hint" id="lib-model-none" hidden>
          <span class="muted">${t("아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span>
          <a class="docs-inline" id="lib-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>
        <ul class="lib-list">${QWEN_KEYS.map(rowHtml).join("")}</ul>
      </div>
    </div>
    <div id="lib-view-lora" hidden>
      <div class="card" id="lib-lora-card">
        <div class="row card-head"><h3>${t("캐릭터 말투(LoRA)")}</h3></div>
        <div class="card-note">${t("캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요 — 받은 뒤 대화 모델 탭의 '캐릭터 말투(LoRA)'에서 고릅니다.")}</div>
        <div class="row lib-hint" id="lib-lora-none" hidden>
          <span class="muted">${t("아직 받을 수 있는 캐릭터 말투(LoRA)가 없습니다 — 고르지 않으면 원래 말투로 대화합니다")}</span></div>
        ${loraGroups(lora).map(([name, items]) => `
        <h4 class="lib-group" data-user-text></h4>
        <ul class="lib-list">${items.map((item) => rowHtml(item.key)).join("")}</ul>`).join("")}
      </div>
    </div>`;

  // 이름·하는 일은 textContent로만 넣는다(innerHTML에 서버 글을 넣지 않는다)
  for (const key of ESSENTIAL_KEYS) setRowText(key, t(ESSENTIAL_NAMES[key]), roleText(key));
  // 대화 모델(Qwen3.8 27B) 줄 — 필요한 메모리 뒤에 누구에게 맞는지 한마디(메모리만으로는 줄을 가르기 어렵다, 점검 PU-02). 이름에 '4비트'
  // 같은 말이 있어 이름도 번역한다
  for (const m of QWEN_MODELS) setRowText(m.key, t(m.name), t("필요한 그래픽카드 메모리: {0}", t(m.need)) + ` — ${t(m.fit)}`);
  const heads = document.querySelectorAll("#lib-lora-card .lib-group");
  loraGroups(lora).forEach(([name], i) => { if (heads[i]) heads[i].textContent = name; });
  paintLoraFit();   // 줄 이름("Qwen3.8 27B 8비트용") — 짝이 되는 대화 모델을 받았는지는 아래 첫 상태를 넣은 뒤 다시 그린다
  document.getElementById("lib-model-doc").href = pageUrl("llm", language());   // 설명서 '대화 모델' — 모델 폴더에 직접 넣는 법·외부 서비스

  // 첫 상태 — /api/state.downloads 스냅샷(Core/manager/downloads.snapshot). 부팅 때 읽은 것은 다시 읽기 간격에 세지 않는다(stateReadAt 0)
  const downloads = state.downloads || {};
  for (const key of allRowKeys()) {
    rowState.set(key, downloads[key] || {});
    repaint(key);
    wireRow(key);
  }
  paintLoraFit();
  paintHints();
  paintDownloadAll();
  renderPcMemory(state.gpu);
  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
  for (const name of SUBTABS) {
    document.getElementById(`lib-subtab-${name}`).addEventListener("click", () => switchSubtab(name));
  }
  on("download_progress", onDownloadProgress);
  on("gpu", renderPcMemory);          // 1초마다 — 목록 구성이 바뀐 틱에만 다시 그린다
  on("open", onSocketOpen);           // 처음 연결·재연결 — 놓친 진행 메시지를 /api/state로 맞춘다
  // 기동 점검(대화 엔진 새 버전)이 아직이었거나 지난 다시 읽기가 실패했으면 이 탭을 열 때 다시 읽는다 — 패널이 점검보다 먼저 떴을 수 있다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "library") onTabShown();
  });
  // 홈 '처음 설정' ②가 받은 대화 모델이 없을 때 이 탭의 'Qwen3.8 27B' 하위 탭으로 바로 보낸다(tabs/monitoring/setup_card.js — 탭끼리는
  // import하지 않아 window 이벤트로 받는다, 점검 PU-01). 아는 하위 탭 이름만 받는다
  window.addEventListener("oma:library-subtab", (e) => {
    if (e.detail && SUBTABS.includes(e.detail.name)) switchSubtab(e.detail.name);
  });
}

/** 필수 파일 줄의 하는 일 한 줄(번역). */
function roleText(key) {
  return key === "Speaker" ? t(ROLES.Speaker, t(CLIENT_SCREENS.onlyMyVoice)) : t(ROLES[key]);
}

/** 캐릭터 말투(LoRA) 줄의 이름("Qwen3.8 27B 8비트용")과 그 아래 한 줄 — 짝이 되는 대화 모델(item.model — 다운로드 키)을 받아 두었는지.
 *  캐릭터마다 크기별로 줄이 늘어서 있어 받은 대화 모델과 같은 크기를 직접 찾아야 했다(점검 PU-11). 받아 두었는지 모르면(installed가
 *  참·거짓이 아니다) 한 줄은 비운다. 대화 모델 줄의 상태가 바뀔 때마다 다시 부른다 — 글이 같으면 다시 쓰지 않는다(rows.js setRowText). */
function paintLoraFit() {
  for (const item of loraItems(state)) {
    const installed = (rowState.get(item.model) || {}).installed;
    const fit = installed === true ? t("받아 둔 대화 모델과 짝이 맞습니다")
      : installed === false ? t("짝이 되는 대화 모델을 아직 받지 않았습니다 — 그 모델을 받아야 쓸 수 있습니다") : "";
    setRowText(item.key, t("{0}용", t(modelName(item.model))), fit);
  }
}

// ── 줄 그리기 ────────────────────────────────────────────────────────────────
/** 줄 하나를 마지막 페이로드와 줄 종류별 덧붙임(대화 엔진 빌드·원래 이름·저장 위치)으로 다시 그린다. */
function repaint(key) {
  paintRow(key, rowState.get(key), rowExtras(key));
}

/** 줄 종류별 paintRow 덧붙임 — '▸ 자세히' 글 줄(원래 이름, Qwen3.8 27B는 저장 위치·함께 받는 파일까지)과 받을 수 없을 때의 안내. */
function rowExtras(key) {
  if (ENGINE_KEYS.includes(key)) return engineExtras(key);
  const item = loraItems(state).find((x) => x.key === key);
  if (item) return { detail: item.tooltip ? [tMsg(item, "tooltip")] : [] };
  const detail = ORIGINAL_NAMES[key] ? [t("원래 이름: {0}", ORIGINAL_NAMES[key])] : [];
  // Qwen3.8 27B 줄 — 받는 곳(키 = 모델 폴더 이름)과 함께 받는 파일. 경로·파일 이름은 값으로만 끼운다(원래 이름처럼 — 기본 화면 글에
  // 개발 용어를 쓰지 않는다). 16비트는 본체가 두 조각이다
  if (QWEN_KEYS.includes(key)) {
    detail.push(t("저장 위치: {0}", `Models/LLM/${key}/`),
                t("함께 받는 파일: 그림을 보는 파일 {0} · 답을 빨리 뽑는 파일 {1}", "mmproj-F16.gguf", "mtp-Qwen3.8-27B-Q4_0.gguf"));
    if (key === "Qwen38_27b_bf16") detail.push(t("본체가 두 조각으로 나뉘어 있습니다 — 둘 다 같은 폴더에 받아야 켜집니다"));
  }
  return { detail };
}

/** 대화 엔진 줄의 설치 빌드(s — /api/state: llama_installed_builds의 NVIDIA 쪽 cuda, 아니면 vulkan·옛 llama_installed_build). 없으면 "". */
function installedBuild(s, key) {
  const builds = (s && s.llama_installed_builds) || {};
  const build = key === "LlamaCppCuda" ? builds.cuda : (builds.vulkan || (s && s.llama_installed_build));
  return typeof build === "string" ? build : "";
}

/** 대화 엔진 두 줄 — '새 버전 있음'(서버 llama_update — 설치 빌드가 기동 점검의 최신 빌드보다 낮다), 원래 이름(NVIDIA 쪽은 받을 판 13.x 또는
 *  설치된 판)·설치된 빌드·가장 새 빌드, NVIDIA 쪽을 받을 수 없을 때의 안내, 새 빌드로 바꾼 뒤(받기를 마친 동안)의 다시 시작 안내. */
function engineExtras(key) {
  const builds = state.llama_installed_builds || {};
  const upd = state.llama_update || {};
  const cuda = key === "LlamaCppCuda";
  const item = state.cuda_item || {};
  const version = cuda ? (builds.cuda_version || item.version || "") : "";
  const detail = [t("원래 이름: {0}", cuda && version ? `llama.cpp (CUDA ${version})` : ORIGINAL_NAMES[key])];
  const installed = installedBuild(state, key);
  if (installed) detail.push(t("설치된 빌드: {0}", installed));
  if (installed && upd.latest) detail.push(t("가장 새 빌드: {0}", upd.latest));
  const done = Boolean((rowState.get(key) || {}).done);
  return { update: Boolean(cuda ? upd.cuda : upd.vulkan), detail, offHint: cuda ? cudaOffHint() : "",
           note: restartNote.has(key) && done ? t("서버가 켜져 있으면 다시 시작해야 새 버전을 씁니다") : "" };
}

/** NVIDIA 쪽 줄을 받을 수 없을 때의 안내 — Windows가 아니면(/api/state.platform) Windows에서만 받는다는 것과 이 컴퓨터가 쓰는 줄, 아니면
 *  그래픽카드·드라이버 조건. 서버 사유 원문은 '▸ 자세히'(rows.js). */
function cudaOffHint() {
  return typeof state.platform === "string" && state.platform && state.platform !== "Windows"
    ? t("Windows에서만 받을 수 있습니다 — 이 컴퓨터는 위의 대화 엔진으로 대화합니다")
    : t("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다");
}

/** 받을 수 있는 대화 모델·캐릭터 말투가 하나도 없으면(모두 올라오기 전) 그 하위 탭에 길 안내를 보인다. */
function paintHints() {
  const none = (keys) => keys.length > 0 && keys.every((k) => (rowState.get(k) || {}).available === false);
  document.getElementById("lib-model-none").hidden = !none(QWEN_KEYS);
  document.getElementById("lib-lora-none").hidden = !none(loraItems(state).map((item) => item.key));
}

/** 메가바이트 → "24GB"(정수에 가까우면 정수, 아니면 소수 한 자리). */
function gbText(mb) {
  const gb = (Number(mb) || 0) / 1024;
  return `${Math.abs(gb - Math.round(gb)) < 0.05 ? Math.round(gb) : gb.toFixed(1)}GB`;
}

/** 대화 모델 하위 탭 맨 위 "이 컴퓨터의 그래픽카드 메모리:" 줄 — 카드마다 이름(드라이버 값 — data-user-text·textContent)과 용량. 내장이 아닌
 *  카드를 먼저, 그런 카드가 둘 이상이면 그 합계, 내장 그래픽은 맨 뒤에 "(내장)"으로(합계는 내장 앞 — 내장은 합계에 들지 않는다). 목록이 비면
 *  까닭과 할 일 — 조회 실패(error)는 PC_FAIL_TICKS번 잇달아 실패할 때까지 그려 둔 정상 목록을 둔다. ws gpu는 1초마다 오므로 구성이 같으면
 *  다시 그리지 않는다. */
function renderPcMemory(payload) {
  const box = document.getElementById("lib-pc-mem");
  if (!box) return;
  const list = (payload && Array.isArray(payload.list)) ? payload.list : [];
  const error = Boolean(payload && payload.error);
  pcFails = !list.length && error ? pcFails + 1 : 0;
  if (pcFails && pcFails < PC_FAIL_TICKS && pcListed) return;     // 한두 번 실패로는 그려 둔 정상 목록을 바꾸지 않는다
  const sig = listSignature(list) + (list.length ? "" : (error ? "|error" : "|none"));
  if (sig === pcSig) return;
  pcSig = sig;
  pcListed = list.length > 0;
  box.replaceChildren();
  if (!list.length) {
    box.textContent = error ? t("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요")
      : t("그래픽카드를 찾지 못했습니다 — 대화 모델 탭에서 외부 서비스를 쓸 수 있습니다");
    return;
  }
  const parts = [];
  const card = (g) => {
    const name = document.createElement("span");
    name.dataset.userText = "";          // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = String(g.gpu_name || "");
    parts.push([name, ` ${gbText(g.gpu_total)}` + (g.integrated ? ` ${t("(내장)")}` : "")]);
  };
  const dedicated = list.filter((g) => !g.integrated);
  dedicated.forEach(card);
  if (dedicated.length > 1) {
    parts.push([t("합계 {0}", gbText(dedicated.reduce((sum, g) => sum + (Number(g.gpu_total) || 0), 0)))]);
  }
  list.filter((g) => g.integrated).forEach(card);
  parts.forEach((nodes, i) => {
    if (i) box.append(" · ");
    box.append(...nodes);
  });
}

// ── /api/state 다시 읽기 ─────────────────────────────────────────────────────
/** 이 탭이 열렸다 — 기동 점검이 아직이거나 지난 다시 읽기가 실패했으면 /api/state를 다시 읽는다(20초에 한 번까지 — 부팅 때 읽은 것은 세지
 *  않는다). 그런 채 탭이 그대로 보이면 10초 뒤 한 번 더 읽는다(탭을 연 직후에 점검이 끝나도 '새 버전 있음'이 보이게). */
function onTabShown() {
  if (!needsReread()) return;
  if (Date.now() - stateReadAt > STATE_RETRY_MS) refreshState();
  clearTimeout(recheckTimer);
  recheckTimer = setTimeout(() => {
    recheckTimer = null;
    if (needsReread() && libraryShown() && !document.hidden) refreshState();
  }, STATE_RECHECK_MS);
}

/** /api/state를 다시 읽어야 하는가 — 기동 점검이 아직이거나(llama_update.checked false) 지난 다시 읽기가 실패했다. */
function needsReread() {
  const checked = Boolean(state.llama_update && state.llama_update.checked);
  return !checked || stateStale;
}

/** 다운로드 탭이 지금 보이는가(사이드바 활성 탭). */
function libraryShown() {
  const section = document.getElementById("tab-library");
  return Boolean(section && section.classList.contains("active"));
}

/** ws가 열렸다(js/ws.js 로컬 "open" — 처음 연결·재연결). 끊긴 동안이나 부팅 때 /api/state를 읽은 뒤 연결되기까지의 틈에 놓친 download_progress가
 *  있을 수 있어 /api/state를 다시 읽어 줄을 맞춘다 — 첫 연결은 그 틈에 받는 중이던 줄이 있을 때만(끝났다는 메시지를 놓쳤을 수 있다), 재연결은 늘. */
function onSocketOpen() {
  const first = !socketOpened;
  socketOpened = true;
  if (first && !allRowKeys().some((key) => (rowState.get(key) || {}).running)) return;
  refreshState();
}

/** GET /api/state를 다시 읽어 줄을 맞춘다 — ws가 열릴 때(놓친 진행 메시지), 대화 엔진 설치가 끝난 뒤(설치 빌드·새 버전), 기동 점검이 아직이던 채
 *  이 탭을 열 때. 다운로드 줄은 요청을 보낸 뒤 진행 메시지를 받지 않은 줄에만 서버 스냅샷을 넣는다(받은 줄은 그 메시지가 더 새것이다). 이미 있던
 *  대화 엔진 설치본이 새 빌드로 바뀌었으면 그 줄에 다시 시작 안내. 늦게 온 옛 응답은 버린다. 실패는 서버 기록에만 남기고, 다음에 이 탭을 열 때
 *  다시 읽는다(간격 제한을 되돌린다). */
async function refreshState() {
  const seq = ++stateSeq;
  const since = progressSeq;
  stateReadAt = Date.now();
  let fresh;
  try {
    fresh = await api.get("/api/state");
  } catch (err) {
    if (seq === stateSeq) {
      stateReadAt = 0;
      stateStale = true;
    }
    appendLog({ channel: "system", css: "log-error", message: t("다운로드 탭: 설치 상태를 다시 읽지 못했습니다 — {0}", tErr(err)) });
    return;
  }
  if (seq !== stateSeq || !fresh) return;
  stateStale = false;
  for (const key of ENGINE_KEYS) {
    const before = installedBuild(state, key);
    const after = installedBuild(fresh, key);
    if (before && after && before !== after) restartNote.add(key);
  }
  state = { ...state, ...fresh, lora_items: state.lora_items };   // 줄 목록(캐릭터 말투)은 부팅 때 그린 그대로
  const rows = (fresh.downloads && typeof fresh.downloads === "object") ? fresh.downloads : {};
  for (const key of allRowKeys()) {
    const p = rows[key];
    if (p && typeof p === "object" && (rowSeen.get(key) || 0) <= since) rowState.set(key, p);
    repaint(key);
  }
  paintLoraFit();
  paintHints();
  paintDownloadAll();
}

// ── 버튼 ─────────────────────────────────────────────────────────────────────
/** 줄의 [받기]·[취소]에 POST /api/downloads/{key}/start·cancel을 배선한다. */
function wireRow(key) {
  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  if (!start || !cancel) return;
  start.addEventListener("click", async () => {
    if (isBusy(start) || start.disabled) return;
    setBusy(start, true);
    try {
      await api.post(`/api/downloads/${key}/start`);
      // 곧바로 download_progress(running)가 와서 [취소]로 바뀐다(포커스도 따라간다)
    } catch (err) {
      log(t("{0} 받기를 시작하지 못했습니다: {1}", rowTitle(key), tErr(err)), "log-error");
    } finally {
      setBusy(start, false);
    }
  });
  cancel.addEventListener("click", async () => {
    if (isBusy(cancel)) return;
    // 받은 양이 있으면 묻는다 — 취소하면 받던 파일이 지워져 처음부터 다시 받아야 할 수 있다(보고서 U12)
    const received = Number((rowState.get(key) || {}).received || 0);
    if (received > 0) {
      if (!(await confirmDialog(cancelDownloadDialog(key, received, start)))) return;
      // 창이 열린 동안 받기가 끝나거나 실패하거나 멈췄으면(진행 메시지 — 줄이 이미 그 결과를 보인다) 취소할 것이 없다 — 어느 쪽인지는
      // 줄이 말하므로 알림은 줄을 보라고만
      if (!(rowState.get(key) || {}).running) {
        log(t("{0} 받기가 묻는 사이 멈춰 취소하지 않았습니다 — 줄의 상태를 확인하세요", rowTitle(key)), "log-warning");
        return;
      }
    }
    setBusy(cancel, true);
    try {
      await api.post(`/api/downloads/${key}/cancel`);
    } catch (err) {
      log(t("{0} 받기를 취소하지 못했습니다: {1}", rowTitle(key), tErr(err)), "log-error");
    } finally {
      setBusy(cancel, false);
    }
  });
}

/** 받기 [취소] 창(받은 양이 있을 때) — 지워질 수 있는 것(받은 만큼)과 다시 받을 때 처음부터 받아야 할 수 있다는 것. 버튼은 [계속 받기]·[받기 취소]
 *  (창의 취소와 받기 취소가 같은 낱말로 헷갈리지 않게). 창이 열린 동안 받기가 끝나 [취소]가 숨으면 닫은 뒤 포커스는 그 줄의 [받기]·[다시 받기](start). */
function cancelDownloadDialog(key, received, start) {
  return {
    title: t("{0} 받기를 취소할까요?", rowTitle(key)),
    items: [t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received)), t("다시 받을 때 처음부터 받아야 할 수 있습니다.")],
    confirm: t("받기 취소"),
    cancel: t("계속 받기"),
    danger: true,
    fallback: start,
  };
}

/** 줄 이름(확인 창·알림용) — 화면에 보이는 그대로. 캐릭터 말투 줄은 묶음 제목(캐릭터 이름)이 줄 밖에 있어 캐릭터 이름까지 붙인다
 *  ("루시아(Qwen3.8 27B 8비트용)" — 줄에 보이는 이름 "Qwen3.8 27B 8비트용"만으로는 어느 캐릭터인지 모른다). */
function rowTitle(key) {
  const item = loraItems(state).find((x) => x.key === key);
  if (item && typeof item.character === "string" && item.character) return t("{0}({1}용)", item.character, t(modelName(item.model)));
  return (document.getElementById(`lib-title-${key}`) || {}).textContent || key;
}

/** [전부 받기] 바쁨 — 요청이 도는 동안과 필수 파일 줄이 하나라도 받는 중인 동안(일괄 받기가 도는 동안 다시 눌러 같은 일을 겹쳐 시키지 않게). */
function paintDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  setBusy(btn, allRequesting || ESSENTIAL_KEYS.some((key) => (rowState.get(key) || {}).running));
}

/** [전부 받기] — POST /api/downloads/essentials(서버가 빠진 필수 파일을 차례로 받는다). 바쁜 동안의 누름은 무시한다. */
async function onDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  if (isBusy(btn)) return;
  allRequesting = true;
  paintDownloadAll();
  try {
    await api.post("/api/downloads/essentials");
  } catch (err) {
    log(t("필수 파일을 한꺼번에 받지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    allRequesting = false;
    paintDownloadAll();
  }
}

// ── 하위 탭 ──────────────────────────────────────────────────────────────────
/** 하위 탭(essential·qwen·lora) 화면과 버튼 표시(aria-pressed)를 바꾼다. */
function switchSubtab(which) {
  for (const name of SUBTABS) {
    const active = name === which;
    document.getElementById(`lib-view-${name}`).hidden = !active;
    const btn = document.getElementById(`lib-subtab-${name}`);
    btn.classList.toggle("active", active);
    btn.setAttribute("aria-pressed", String(active));
  }
}

// ── ws "download_progress" ──────────────────────────────────────────────────
/** ws "download_progress" — 줄 상태 반영([전부 받기] 바쁨 포함), 대화 엔진 설치가 끝났으면 /api/state를 다시 읽어 빌드를 맞춘다. */
function onDownloadProgress(payload) {
  if (!payload || !payload.key || !rowState.has(payload.key)) return;   // 이 탭이 그리지 않는 줄(예: 정확한 음성 인식 모델)
  const before = rowState.get(payload.key) || {};
  rowState.set(payload.key, payload);
  rowSeen.set(payload.key, ++progressSeq);
  if (payload.running && !before.running) restartNote.delete(payload.key);   // 다시 받기 시작 — 다시 시작 안내는 끝난 뒤 다시 판정한다
  repaint(payload.key);
  if (before.installed !== payload.installed && QWEN_KEYS.includes(payload.key)) paintLoraFit();   // 대화 모델을 받았다 — 짝이 맞는 말투 줄 표시
  if (before.available !== payload.available) paintHints();
  if (Boolean(before.running) !== Boolean(payload.running) && ESSENTIAL_KEYS.includes(payload.key)) paintDownloadAll();
  // 대화 엔진 줄이 받기를 마쳤다 — 설치된 빌드는 파일을 다시 훑어야 알 수 있어 /api/state를 다시 읽는다
  if (ENGINE_KEYS.includes(payload.key) && before.running && !payload.running) refreshState();
}
