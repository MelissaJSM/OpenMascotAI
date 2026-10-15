// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library.js
// 다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3 — 예전 '라이브러리', 탭 id·DOM id는 그대로) — 하위 탭 셋 "필수 파일 · 대화 모델 ·
// 캐릭터 말투(LoRA)"(세그먼트 버튼, aria-pressed). 줄 그리기는 tabs/library/rows.js(쉬운 상태 칸·버튼 짝·받는 동안만 진행 막대·'▸ 자세히'),
// 이름·하는 일·원래 이름 표는 tabs/library/catalog.js와 홈과 같은 js/essentials.js. 이 파일은 자료와 요청만 맡는다:
//   · 진행 상황은 서버가 소유한다 — /api/state.downloads(부팅 스냅샷)와 ws download_progress를 줄에 그대로 넘긴다.
//   · 대화 엔진 두 줄은 /api/state의 설치 빌드(llama_installed_builds)·새 버전(llama_update — 관리 서버 기동 점검이 찾은 최신 빌드와
//     비교한 '새 버전 있음 [업데이트]', 로그 경고 줄은 고급 '기록·진단'에 그대로)·NVIDIA 판정(cuda_item)을 함께 본다. 설치가 끝나면 /api/state를
//     다시 읽어 맞추고, 기동 점검이 아직이면(checked false) 이 탭을 열 때 다시 읽는다(20초에 한 번까지 — 늦게 온 옛 응답은 버린다).
//   · 대화 모델 하위 탭 맨 위에 이 컴퓨터의 그래픽카드 메모리(/api/state.gpu·ws gpu — 목록 구성이 같으면 다시 그리지 않는다). 받을 수 있는
//     대화 모델·캐릭터 말투가 아직 없으면 그 하위 탭에 길 안내(직접 구한 모델 넣기·외부 서비스 — 설명서 링크).
//   · 캐릭터 말투(LoRA) 줄은 /api/state.lora_items(서버 등록부)로 캐릭터별로 묶어 그린다 — 줄 이름은 짝이 되는 대화 모델 이름("Gemma4 31B용"),
//     저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
//   · [받기]/[다시 받기]/[업데이트]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 묻고(취소하면 받던 파일이 지워질 수
//     있다) POST …/cancel, [전부 받기]는 POST /api/downloads/essentials. 요청이 도는 동안 누른 버튼은 공용 js/busy.js로
//     바쁨(aria-disabled — 포커스 유지, 바쁜 동안의 누름은 무시한다).
// 모듈 계약: init(state)만 — 설정과 무관해 applyConfig/collectConfig는 두지 않는다.
// EN: Downloads tab — three sub-tabs (essential files, chat models, character styles). Rows are drawn by tabs/library/rows.js from
//     the server-owned progress (/api/state.downloads + ws download_progress); the chat-engine rows also show "update available"
//     from the startup check's latest build. The chat-model sub-tab shows this PC's graphics memory and a way forward when nothing
//     can be downloaded yet. Busy buttons use the shared js/busy.js (aria-disabled, focus stays). main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { on } from "../ws.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import { CLIENT_SCREENS } from "../client_screens.js";
import { pageUrl } from "../docs.js";
import { ESSENTIAL_NAMES } from "../essentials.js";
import { listSignature } from "../gpu_util.js";
import { language, t, tErr, tMsg } from "../i18n.js";
import { MODELS, ORIGINAL_NAMES, ROLES, modelName } from "./library/catalog.js";
import { paintRow, rowHtml, setRowText, sizeText } from "./library/rows.js";

// 필수 파일 7줄·대화 모델 5줄 — 서버 등록부(build_essential_registry·build_default_registry)와 같은 순서(tests/manager/test_registry.py가 대조)
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
const QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"];

// 하위 탭 이름 — 버튼 id(lib-subtab-<name>)·화면 id(lib-view-<name>) 접미와 같다
const SUBTABS = ["essential", "qat", "lora"];

// /api/state.lora_items — {key, character, file, model, tooltip, …} 목록(서버 등록부 순서). 키는 rowHtml의 id 속성(innerHTML)에
// 들어가므로 영숫자·밑줄만 통과시킨다 — 그리기와 조회가 늘 같은 id를 보게.
const LORA_KEY_RE = /^[A-Za-z0-9_]+$/;
const STATE_RETRY_MS = 20_000;  // 기동 점검(대화 엔진 새 버전)이 아직일 때 이 탭을 열며 /api/state를 다시 읽는 최소 간격

const rowState = new Map();     // 줄 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양·다시 그리기)
let state = {};                 // 마지막 /api/state(부팅·다시 읽기) — 대화 엔진 줄의 빌드·새 버전·NVIDIA 판정, 캐릭터 말투 목록
let stateSeq = 0;               // /api/state 다시 읽기 순번 — 늦게 온 옛 응답은 버린다
let stateReadAt = 0;            // /api/state를 마지막으로 읽은 때(ms — 부팅 포함)
let pcSig = null;               // 그래픽카드 메모리 줄에 지금 그려진 목록의 서명 — 같으면 다시 그리지 않는다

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

/** 이 탭이 그리는 모든 줄 키(필수 + 대화 모델 + 캐릭터 말투). */
function allRowKeys() {
  return ESSENTIAL_KEYS.concat(QAT_KEYS, loraItems(state).map((item) => item.key));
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
        <button type="button" id="lib-subtab-qat" aria-pressed="false">${t("대화 모델", { ctx: "다운로드 하위 탭" })}</button>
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
    <div id="lib-view-qat" hidden>
      <div class="card" id="lib-model-card">
        <div class="row card-head"><h3>${t("대화 모델", { ctx: "다운로드 하위 탭" })}</h3></div>
        <div class="lib-pc"><span class="muted">${t("이 컴퓨터의 그래픽카드 메모리:")}</span> <span id="lib-pc-mem"></span></div>
        <div class="card-note">${t("그래픽카드 메모리에 맞는 크기를 받으세요. 필요한 메모리는 대략적인 값입니다 — 받은 뒤 대화 모델 탭의 예상이 더 정확합니다.")}</div>
        <div class="row lib-hint" id="lib-model-none" hidden>
          <span class="muted">${t("아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span>
          <a class="docs-inline" id="lib-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>
        <ul class="lib-list">${QAT_KEYS.map(rowHtml).join("")}</ul>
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
  for (const m of MODELS) setRowText(m.key, m.name, t("필요한 그래픽카드 메모리: {0}", t(m.need)));
  const heads = document.querySelectorAll("#lib-lora-card .lib-group");
  loraGroups(lora).forEach(([name], i) => { if (heads[i]) heads[i].textContent = name; });
  for (const item of lora) setRowText(item.key, t("{0}용", modelName(item.model)));
  document.getElementById("lib-model-doc").href = pageUrl("llm", language());   // 설명서 '대화 모델' — 모델 폴더에 직접 넣는 법·외부 서비스

  // 첫 상태 — /api/state.downloads 스냅샷(Core/manager/downloads.snapshot)
  stateReadAt = Date.now();
  const downloads = state.downloads || {};
  for (const key of allRowKeys()) {
    rowState.set(key, downloads[key] || {});
    repaint(key);
    wireRow(key);
  }
  paintHints();
  renderPcMemory(state.gpu);
  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
  for (const name of SUBTABS) {
    document.getElementById(`lib-subtab-${name}`).addEventListener("click", () => switchSubtab(name));
  }
  on("download_progress", onDownloadProgress);
  on("gpu", renderPcMemory);          // 1초마다 — 목록 구성이 바뀐 틱에만 다시 그린다
  // 기동 점검(대화 엔진 새 버전)이 아직이었으면 이 탭을 열 때 다시 읽는다 — 패널이 점검보다 먼저 떴을 수 있다
  window.addEventListener("oma:tab-shown", (e) => {
    const checked = Boolean(state.llama_update && state.llama_update.checked);
    if (e.detail && e.detail.tab === "library" && !checked && Date.now() - stateReadAt > STATE_RETRY_MS) refreshState();
  });
}

/** 필수 파일 줄의 하는 일 한 줄(번역). */
function roleText(key) {
  return key === "Speaker" ? t(ROLES.Speaker, t(CLIENT_SCREENS.onlyMyVoice)) : t(ROLES[key]);
}

// ── 줄 그리기 ────────────────────────────────────────────────────────────────
/** 줄 하나를 마지막 페이로드와 줄 종류별 덧붙임(대화 엔진 빌드·원래 이름·저장 위치)으로 다시 그린다. */
function repaint(key) {
  paintRow(key, rowState.get(key), rowExtras(key));
}

/** 줄 종류별 paintRow 덧붙임 — '▸ 자세히' 글 줄과 받을 수 없을 때의 안내. */
function rowExtras(key) {
  if (key === "LlamaCpp" || key === "LlamaCppCuda") return engineExtras(key);
  const item = loraItems(state).find((x) => x.key === key);
  if (item) return { detail: item.tooltip ? [tMsg(item, "tooltip")] : [] };
  return { detail: ORIGINAL_NAMES[key] ? [t("원래 이름: {0}", ORIGINAL_NAMES[key])] : [] };
}

/** 대화 엔진 두 줄 — '새 버전 있음'(서버 llama_update — 설치 빌드가 기동 점검의 최신 빌드보다 낮다), 원래 이름(NVIDIA 쪽은 받을 판 13.x 또는
 *  설치된 판)·설치된 빌드·가장 새 빌드, NVIDIA 쪽을 받을 수 없을 때의 안내. */
function engineExtras(key) {
  const builds = state.llama_installed_builds || {};
  const upd = state.llama_update || {};
  const cuda = key === "LlamaCppCuda";
  const item = state.cuda_item || {};
  const version = cuda ? (builds.cuda_version || item.version || "") : "";
  const detail = [t("원래 이름: {0}", cuda && version ? `llama.cpp (CUDA ${version})` : ORIGINAL_NAMES[key])];
  const installed = cuda ? builds.cuda : (builds.vulkan || state.llama_installed_build);
  if (installed) detail.push(t("설치된 빌드: {0}", installed));
  if (installed && upd.latest) detail.push(t("가장 새 빌드: {0}", upd.latest));
  return { update: Boolean(cuda ? upd.cuda : upd.vulkan), detail,
           offHint: cuda ? t("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다") : "" };
}

/** 받을 수 있는 대화 모델·캐릭터 말투가 하나도 없으면(모두 올라오기 전) 그 하위 탭에 길 안내를 보인다. */
function paintHints() {
  const none = (keys) => keys.length > 0 && keys.every((k) => (rowState.get(k) || {}).available === false);
  document.getElementById("lib-model-none").hidden = !none(QAT_KEYS);
  document.getElementById("lib-lora-none").hidden = !none(loraItems(state).map((item) => item.key));
}

/** 메가바이트 → "24GB"(정수에 가까우면 정수, 아니면 소수 한 자리). */
function gbText(mb) {
  const gb = (Number(mb) || 0) / 1024;
  return `${Math.abs(gb - Math.round(gb)) < 0.05 ? Math.round(gb) : gb.toFixed(1)}GB`;
}

/** 대화 모델 하위 탭 맨 위 "이 컴퓨터의 그래픽카드 메모리:" 줄 — 카드마다 이름(드라이버 값 — data-user-text·textContent)과 용량, 내장 그래픽은
 *  "(내장)", 내장이 아닌 카드가 둘 이상이면 합계. 목록이 비면 까닭과 할 일. ws gpu는 1초마다 오므로 구성이 같으면 다시 그리지 않는다. */
function renderPcMemory(payload) {
  const box = document.getElementById("lib-pc-mem");
  if (!box) return;
  const list = (payload && Array.isArray(payload.list)) ? payload.list : [];
  const error = Boolean(payload && payload.error);
  const sig = listSignature(list) + (list.length ? "" : (error ? "|error" : "|none"));
  if (sig === pcSig) return;
  pcSig = sig;
  box.replaceChildren();
  if (!list.length) {
    box.textContent = error ? t("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요")
      : t("그래픽카드를 찾지 못했습니다 — 대화 모델 탭에서 외부 서비스를 쓸 수 있습니다");
    return;
  }
  list.forEach((g, i) => {
    if (i) box.append(" · ");
    const name = document.createElement("span");
    name.dataset.userText = "";          // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = String(g.gpu_name || "");
    box.append(name, ` ${gbText(g.gpu_total)}` + (g.integrated ? ` ${t("(내장)")}` : ""));
  });
  const dedicated = list.filter((g) => !g.integrated);
  if (dedicated.length > 1) {
    box.append(" · " + t("합계 {0}", gbText(dedicated.reduce((sum, g) => sum + (Number(g.gpu_total) || 0), 0))));
  }
}

/** GET /api/state를 다시 읽어 대화 엔진 줄(설치 빌드·새 버전)을 맞춘다 — 설치가 끝난 뒤, 기동 점검이 아직이던 채 이 탭을 열 때.
 *  늦게 온 옛 응답은 버린다. 실패는 서버 기록에만(다음에 탭을 열 때 다시 읽는다). */
async function refreshState() {
  const seq = ++stateSeq;
  stateReadAt = Date.now();
  let fresh;
  try {
    fresh = await api.get("/api/state");
  } catch (err) {
    appendLog({ channel: "system", css: "log-error", message: t("다운로드 탭: 설치 상태를 다시 읽지 못했습니다 — {0}", tErr(err)) });
    return;
  }
  if (seq !== stateSeq || !fresh) return;
  state = { ...state, ...fresh, lora_items: state.lora_items };   // 줄 목록(캐릭터 말투)은 부팅 때 그린 그대로
  for (const key of ["LlamaCpp", "LlamaCppCuda"]) repaint(key);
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
    if (received > 0 && !window.confirm(t("{0} 받기를 취소할까요?", rowTitle(key)) + "\n"
                                        + t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received)))) return;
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

/** 줄 이름(화면에 보이는 그대로 — 확인 창·알림용). */
function rowTitle(key) {
  return (document.getElementById(`lib-title-${key}`) || {}).textContent || key;
}

/** [전부 받기] — POST /api/downloads/essentials(서버가 빠진 필수 파일을 차례로 받는다). */
async function onDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  if (isBusy(btn)) return;
  setBusy(btn, true);
  try {
    await api.post("/api/downloads/essentials");
  } catch (err) {
    log(t("필수 파일을 한꺼번에 받지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(btn, false);
  }
}

// ── 하위 탭 ──────────────────────────────────────────────────────────────────
/** 하위 탭(essential·qat·lora) 화면과 버튼 표시(aria-pressed)를 바꾼다. */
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
/** ws "download_progress" — 줄 상태 반영, 대화 엔진 설치가 끝났으면 /api/state를 다시 읽어 빌드를 맞춘다. */
function onDownloadProgress(payload) {
  if (!payload || !payload.key || !rowState.has(payload.key)) return;   // 이 탭이 그리지 않는 줄(예: 정확한 음성 인식 모델)
  const before = rowState.get(payload.key) || {};
  rowState.set(payload.key, payload);
  repaint(payload.key);
  if (before.available !== payload.available) paintHints();
  // 대화 엔진 줄이 받기를 마쳤다 — 설치된 빌드는 파일을 다시 훑어야 알 수 있어 /api/state를 다시 읽는다
  if ((payload.key === "LlamaCpp" || payload.key === "LlamaCppCuda") && before.running && !payload.running) refreshState();
}
