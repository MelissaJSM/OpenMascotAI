// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_select.js
// 대화 모델 탭 — 모델·캐릭터 말투(LoRA) 드롭다운 (GET /api/models/llm, 스펙 2026-09-02 llm-model-dropdown §4,
// 기본 화면 이름은 스펙 2026-10-13 control-panel-ui §4-1).
//   · 모델 드롭다운('대화 모델'): Models/LLM/ 바로 아래 폴더(+ 설정이 그 밖이면 "(외부)" 항목). 고를 수 없는 폴더는 비활성 —
//     항목 이름에는 쉬운 말만, 서버 사유(코어·mmproj 파일 없음)는 그 항목의 풍선 도움말과 고급 화면 요약 줄의 '고를 수 없는 폴더'
//     목록에(renderSummary). 목록이 비면 안내 항목 하나를 골라 둔다(비활성 항목뿐이면 브라우저가 아무것도 고르지 않아 빈 칸이 된다).
//   · 캐릭터 말투(LoRA) 드롭다운: 선택한 폴더 안의 *lora*.gguf + "없음 (원래 말투)"(= 순정, LORA_PATH 빈 값). 다운로드 탭에서 받은
//     파일은 캐릭터 이름, 직접 넣은 파일은 확장자를 뺀 이름(js/lora_names.js), 원래 파일 이름은 풍선 도움말 — 한 목록에 같은 이름이 둘
//     이상이면 이름 뒤 괄호에 파일 이름. 두 드롭다운의 항목 글은 폴더·파일 이름(사용자 데이터 — data-user-text, 기본 화면 글 검사에서 빠진다).
//   · MTP 라디오('빠른 생성'): 폴더에 MTP GGUF가 없으면 비활성 + 아니오. 라디오 HTML(mtpHtml)은 llm.js가 고급 '성능·메모리' 카드에 둔다.
//   · 요약 줄("코어: … · mmproj ✓ · MTP ✓"와 고를 수 없는 폴더·사유)은 고급 화면에만(data-level="advanced"). 합친 모델 줄(mergeHtml)은
//     llm.js가 고급 '그래픽카드 세부' 카드의 분할 방식 아래에 둔다(분할 방식이 텐서 병렬이거나 합친 모델 파일이 있거나 만드는 중일 때
//     보인다 — llm.js updateBackendControls).
//   · applyConfig가 목록보다 먼저 오면 보류했다가 목록 도착 후 적용한다(boot 순서: init → applyConfig).
//     적용 뒤 dirty.rebase()로 기준선을 다시 잡는다 — boot 기준선은 저장된 문자열 그대로(목록 전엔
//     collect()가 last를 돌려준다)인데 목록이 오면 collect()가 폴더 스캔 값(구분자·대소문자 정규화,
//     MTP 파일 유무)으로 바뀌어 아무것도 안 건드려도 설정 적용 버튼이 강조된다. 이 rebase는 그런
//     "저장값 보정"도 함께 삼킨다(예: MTP 파일이 없는 폴더의 MTP_ENABLED=true → false). 목록 도착
//     전에 사용자가 이미 손댔으면 그 편집까지 삼키지 않도록 clean일 때만 다시 잡는다.
//   · collect()는 선택이 없거나 invalid면 마지막으로 저장에 성공한 선택(markSaved — 보낸 폼의 값)을 그대로 돌려준다 —
//     LLM 탭 문제로 다른 탭 설정 저장까지 막지 않는다.
//   · 합친 모델 줄(스펙 2026-10-10 lora-merge §2): 캐릭터 말투(LoRA)를 고르면 텐서 병렬용 합친 모델 상태(GET /api/llm/lora-merge/status)와
//     [합친 모델 만들기]·[다시 만들기]/[취소]/[합친 모델 삭제]가 고급 '그래픽카드 세부' 카드의 감싼 칸(#llm-merge-wrap — 보일지는 llm.js가
//     정한다) 안에 보인다. 진행은 ws "lora_merge"로 받고, 상태가 바뀔 때마다 oma:lora-merge-changed를 쏴 llm.js가 분할 방식 옆 경고(합치기
//     상태별 할 일)와 감싼 칸을 다시 그린다(mergeState — state·running·blocked, loraSelected). 분할 방식은 llm.js가 알려 준다(setSplitMode) —
//     레이어 분할은 합친 모델을 쓰지 않으므로 낡거나 손상된 합친 모델에도 다시 만들라고 하지 않고 [합친 모델 삭제]로 지우는 길만 보인다.
//     [합친 모델 삭제]는 패널 안 창(dialog.js)으로 먼저 묻는다 — 수 GB 파일이고 다시 만드는 데 10분 안팎이다(스펙 2026-10-13 control-panel-ui
//     §5-3). 포커스를 든 버튼이 숨으면 보이는 짝 버튼(없으면 카드 제목)으로 옮긴다. 요청 중인 [합친 모델 만들기]·[합친 모델 삭제]·
//     [모델 폴더 열기]는 disabled가 아니라 바쁨(공용 busy.js — 포커스가 남아 숨을 때 짝 버튼으로 옮길 수 있다, 바쁜 동안의 누름은 무시).
// EN: Model/LoRA dropdowns and the MTP ("fast generation") radio for the chat-model tab — loads GET /api/models/llm, defers
//     applyConfig until the list arrives, and falls back to the last saved selection in collect(). Also owns the "merged
//     model" line (status/start/cancel/delete of /api/llm/lora-merge, ws "lora_merge" progress) that llm.js places in the
//     advanced graphics-card card (with layer split a stale/broken merged file only offers deleting it). Repeated
//     character-style names in one list get the file name in brackets. Buttons with a request in flight are marked busy
//     (busy.js), never disabled, so keyboard focus survives. llm.js calls html/mtpHtml/mergeHtml/wire/refresh/
//     applySelection/collect/markSaved/mergeState/loraSelected/setSplitMode.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
import { on } from "../../ws.js";
import { appendLog } from "../logs.js";
import * as dirty from "../../dirty.js";
import { notify } from "../../notice.js";
import { settingAttrs } from "../../levels.js";
import { loraLabel } from "../../lora_names.js";
import { t, tErr, tMsg } from "../../i18n.js";

// 문구 상수는 원문(모듈 최상위는 표 로드 전에 평가된다) — 쓰는 곳에서 t(상수)
// 기본 화면 카드의 풍선이라 파일 형식(GGUF·mmproj·.lora.gguf)은 쓰지 않는다(풍선 문구 게이트 — 계획 8): 빠진 파일은 고급 요약 줄
// (renderSummary — 고를 수 없는 폴더와 사유), 말투 파일 이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'(서버 lora_items tooltip)에 있다
export const MODEL_TITLE =
  "모델 폴더(Models/LLM) 바로 아래 폴더를 하나씩 대화 모델로 보여 줍니다. 직접 구한 모델도 폴더째 넣으면 보입니다. 필요한 파일이 빠진 폴더는 고를 수 없고, 빠진 파일은 '고급 설정 보기'를 켜고 목록 아래 줄에서 볼 수 있습니다."; // loc-key
export const LORA_TITLE =
  "고른 대화 모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있습니다."; // loc-key
// 기본 화면에 보이는 드롭다운 글(웹 계약 테스트가 금지어를 본다) — 모델이 없을 때·말투 없음·고를 수 없는 폴더
const EMPTY_TEXT = "(받은 대화 모델이 없습니다 — 다운로드 탭에서 받거나 [모델 폴더 열기]로 연 폴더에 넣으세요)"; // loc-key
const NONE_TEXT = "없음 (원래 말투)"; // loc-key
const INVALID_TEXT = "{0} (필요한 파일이 없어 고를 수 없음)"; // loc-key
const PICK_TEXT = "대화 모델을 고르세요"; // loc-key
export const MERGE_TITLE =
  "텐서 병렬은 llama.cpp 제약으로 캐릭터 말투(LoRA) 파일을 따로 얹어 실행할 수 없습니다. 대신 말투를 가중치에 더한 '합친 모델'을 모델 폴더의 merged/ 안에 만들어 텐서 병렬일 때 자동으로 씁니다. 모델 크기만큼 디스크가 더 필요하고 27B 모델 기준 10분 안팎 걸립니다. 레이어 분할에서는 필요 없습니다 — 쓰지 않는 합친 모델은 [합친 모델 삭제]로 지우세요."; // loc-key

let entries = [];        // 목록 응답 항목(외부 항목이 있으면 맨 앞). option value = entry.folder
let mergeInfo = null;    // 현재 선택(모델+LoRA)의 합친 모델 상태 {state, running, ...} — llm.js가 mergeState()로 읽는다
let mergeData = null;    // 마지막 GET /api/llm/lora-merge/status 응답(ws 진행 틱이 job만 바꿔 다시 그린다)
let mergeSeq = 0;        // 상태 조회 일련번호 — 늦게 온 옛 응답이 새 선택의 줄을 덮지 않게 한다
let splitMode = "layer"; // 다중 GPU 분할 방식(llm.js updateBackendControls가 setSplitMode로 알린다) — 합친 모델은 텐서 병렬에서만 쓴다
let loaded = false;      // 첫 목록 도착 여부
let pending = null;      // 목록 도착 전에 온 applyConfig 값
let inflight = 0;        // 조회 일련번호 — 늦게 온 옛 응답이 새 목록을 덮지 않게 한다
// 마지막으로 성립한 선택 — collect()의 폴백. 키는 서버 저장 키 그대로.
let last = { LOCATION: "", LOCATION_MODEL: "", MMPROJ_PATH: "", LORA_PATH: "",
             MTP_PATH: "", MTP_ENABLED: false };

/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

// 서버는 불리언을 1/0/"1"/"true"로도 준다 — Boolean("0")이 true라 문자열은 따로 본다
// (tabs/llm.js의 truthy와 같은 규칙).
/** 서버가 준 불리언 표기(0/1·"0"·"false"·bool)를 boolean으로 해석한다. */
function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}

// 저장된 경로와 서버가 만든 경로는 표기가 다를 수 있다 — 서버 is_under도 normcase/realpath로 관대하게
// 보므로 그쪽이 "루트 안"이라 판정하면 (외부) 항목도 안 온다. 구분자·끝 구분자·대소문자만 맞춘다(Windows 관리 UI).
// 구분자 치환은 정규식이 아니라 split/join으로 한다 — 슬래시 정규식은 이스케이프와 닫는 구분자가
// 붙어 줄 주석 시작처럼 보이고, 줄 주석을 먼저 걷어내는 정적 문법 가드(tests/test_web_ui_static.py)가
// 그 뒤를 통째로 지운다.
/** 경로 비교용 정규화 — 슬래시를 역슬래시로, 끝 구분자 제거, 소문자화. */
function normPath(p) {
  return String(p || "").split("/").join("\\").replace(/\\+$/, "").toLowerCase();
}

/** '대화 모델' 카드 안쪽 HTML — 대화 모델·캐릭터 말투(LoRA) 드롭다운(항목 글은 폴더·파일 이름이라 data-user-text), [목록 새로고침]·
 *  [모델 폴더 열기], 고급 화면에만 보이는 요약 줄. 빠른 생성(MTP) 라디오는 mtpHtml, 합친 모델 줄은 mergeHtml — llm.js가 고급 카드에 둔다. */
export function html() {
  return `
      <div class="row">
        <div class="field grow" ${settingAttrs("LOCATION", "LOCATION_MODEL", "MMPROJ_PATH", "MTP_PATH")}><label for="llm-model-select">${t("대화 모델")}</label>
          <select id="llm-model-select" class="grow" data-user-text title="${t(MODEL_TITLE)}"></select></div>
        <button id="llm-model-refresh" title="${t("Models/LLM 폴더를 다시 읽습니다")}">${t("목록 새로고침")}</button>
        <button id="llm-model-open" title="${t("고른 대화 모델의 폴더를 탐색기로 엽니다(캐릭터 말투(LoRA) 파일도 이 폴더에 넣습니다). 고른 모델이 없으면 모델 폴더들이 있는 곳(Models/LLM)을 엽니다.")}">${t("모델 폴더 열기")}</button>
      </div>
      <div class="row" data-level="advanced"><span id="llm-model-summary" class="muted"></span></div>
      <div class="row">
        <div class="field grow" ${settingAttrs("LORA_PATH")}><label for="llm-lora-select">${t("캐릭터 말투(LoRA)")}</label>
          <select id="llm-lora-select" class="grow" data-user-text title="${t(LORA_TITLE)}"></select></div>
      </div>`;
}

/** 빠른 생성(MTP) 라디오 필드셋 HTML — llm.js가 고급 '성능·메모리' 카드에 SWA와 나란히 둔다. radioHtml은 llm.js의 조립 함수. */
export function mtpHtml(radioHtml) {
  return `
        <fieldset id="llm-mtp-group" ${settingAttrs("MTP_ENABLED")} title="${t("답을 미리 짐작해 말하는 속도를 올립니다. 모델 폴더에 빠른 생성용 파일(파일 이름에 mtp)이 있을 때만 켤 수 있습니다.")}">
          <legend>${t("빠른 생성 (MTP)")}</legend>
          ${radioHtml("llm-mtp", t("예"), "yes", false)}
          ${radioHtml("llm-mtp", t("아니오"), "no", true)}
        </fieldset>`;
}

/** 합친 모델 줄 HTML(스펙 2026-10-10 lora-merge §2) — llm.js가 고급 '그래픽카드 세부' 카드의 분할 방식 아래(#llm-merge-wrap 안)에 둔다.
 *  캐릭터 말투(LoRA)를 골랐을 때만 이 줄이 보이고(refreshMergeStatus), 분할 방식이 텐서 병렬이 아니면 감싼 칸째 숨는다(llm.js). */
export function mergeHtml() {
  return `
        <div class="row" id="llm-lora-merge-row" hidden title="${t(MERGE_TITLE)}">
          <span id="llm-lora-merge-status" class="muted"></span>
          <span class="spacer"></span>
          <button id="llm-lora-merge-start">${t("합친 모델 만들기")}</button>
          <button id="llm-lora-merge-cancel" hidden>${t("취소")}</button>
          <button id="llm-lora-merge-delete" hidden title="${t("합친 모델 파일을 지웁니다. 텐서 병렬을 쓰지 않으면 필요 없는 파일입니다.")}">${t("합친 모델 삭제")}</button>
        </div>`;
}

/** 드롭다운 change·새로고침·폴더 열기·합친 모델 버튼을 배선하고 ws "lora_merge"를 구독한다. */
export function wire() {
  document.getElementById("llm-model-select").addEventListener("change", () => onModelChange());
  document.getElementById("llm-model-refresh").addEventListener("click", () => refresh(true));
  document.getElementById("llm-model-open").addEventListener("click", openFolder);
  document.getElementById("llm-lora-select").addEventListener("change", () => refreshMergeStatus());
  document.getElementById("llm-lora-merge-start").addEventListener("click", startMerge);
  document.getElementById("llm-lora-merge-cancel").addEventListener("click", cancelMerge);
  document.getElementById("llm-lora-merge-delete").addEventListener("click", deleteMerged);
  on("lora_merge", onMergeEvent);
}

// ── 합친 모델(텐서 병렬용) ───────────────────────────────────────────────────
/** 지금 고른 LoRA 경로("" = (없음)). */
function loraValue() {
  const sel = document.getElementById("llm-lora-select");
  return sel ? (sel.value || "") : "";
}

/** 모듈 계약(llm.js) — LoRA가 (없음)이 아닌가. */
export function loraSelected() {
  return Boolean(loraValue());
}

/** 모듈 계약(llm.js) — 현재 선택의 합친 모델 상태 {state: "running"|"ok"|"missing"|"stale"|"broken", running, blocked} 또는
 *  null(LoRA 없음·미조회·조회 실패). blocked = 합칠 수 없음(서버 판정 — 합친 모델 줄에 만들기 버튼이 없다). */
export function mergeState() {
  return mergeInfo;
}

/** 모듈 계약(llm.js updateBackendControls) — 지금 분할 방식("layer"·"tensor")을 알린다. 바뀌었고 캐릭터 말투(LoRA)를 골랐으면 합친 모델
 *  상태를 다시 읽어 줄을 그린다(레이어 분할에서는 낡거나 손상된 합친 모델에 다시 만들라고 하지 않는다 — renderMerge). 앞 응답을 다시 쓰지
 *  않고 다시 읽는다 — 조회 실패 뒤나 선택을 바꾼 직후의 앞 응답은 지금 선택의 것이 아닐 수 있다. 같은 값이면 아무것도 하지 않는다 — 줄을
 *  그리면 oma:lora-merge-changed가 나가 llm.js가 이 함수를 또 부르므로, 바뀔 때만 움직여야 되돌아 부르기가 멈춘다. */
export function setSplitMode(mode) {
  const next = mode === "tensor" ? "tensor" : "layer";
  if (next === splitMode) return;
  splitMode = next;
  if (mergeQuery()) refreshMergeStatus();
}

/** 상태 조회·시작에 쓰는 (폴더, 코어 파일, LoRA) — 선택이 성립하지 않거나 LoRA가 (없음)이면 null. */
function mergeQuery() {
  const e = currentEntry();
  const lora = loraValue();
  if (!e || e.status !== "ok" || !e.model_file || !lora) return null;
  return { folder: e.folder, model_file: e.model_file, lora_path: lora };
}

/** 잡 payload가 지금 선택(모델+LoRA)의 것인가 — 서버는 os.path.join(폴더, 코어 파일)·LoRA 절대경로를 그대로 돌려준다. */
function jobMatches(job, q) {
  if (!job || !q) return false;
  return normPath(job.base_path) === normPath(`${q.folder}\\${q.model_file}`) && normPath(job.lora_path) === normPath(q.lora_path);
}

/** mergeInfo를 바꾸고 llm.js(분할 방식 옆 경고)에 알린다. */
function setMergeInfo(info) {
  mergeInfo = info;
  window.dispatchEvent(new CustomEvent("oma:lora-merge-changed", { detail: { state: info } }));
}

/** GET /api/llm/lora-merge/status로 현재 선택의 합친 모델 상태를 다시 읽어 줄을 그린다. LoRA가 (없음)이면 줄을 숨긴다. */
async function refreshMergeStatus() {
  const q = mergeQuery();
  const row = document.getElementById("llm-lora-merge-row");
  if (!row) return;
  if (!q) {
    row.hidden = true;
    mergeData = null;
    setMergeInfo(null);
    return;
  }
  const seq = ++mergeSeq;
  let data;
  try {
    data = await api.get(`/api/llm/lora-merge/status?${new URLSearchParams(q).toString()}`);
  } catch (err) {
    if (seq !== mergeSeq) return;
    row.hidden = false;
    document.getElementById("llm-lora-merge-status").textContent = t("합친 모델 상태 조회 실패: {0}", tErr(err));
    setMergeInfo(null);
    return;
  }
  if (seq !== mergeSeq) return;        // 더 새 조회가 나갔다 — 늦게 온 응답은 버린다
  mergeData = data;
  renderMerge(data, data.job);
}

/** 상태 줄·버튼을 그린다 — 진행 중(job이 이 선택의 것)이면 진행률, 아니면 파일 상태(ok/stale/broken/missing). 레이어 분할에서 낡거나
 *  손상된 합친 모델은 쓰지 않는 파일이라 다시 만들라고 하지 않고(크기·K-양자 안내도 없이) [합친 모델 삭제]로 지우는 길만 보인다. */
function renderMerge(data, job) {
  const q = mergeQuery();
  const row = document.getElementById("llm-lora-merge-row");
  const status = document.getElementById("llm-lora-merge-status");
  const start = document.getElementById("llm-lora-merge-start");
  const cancel = document.getElementById("llm-lora-merge-cancel");
  const del = document.getElementById("llm-lora-merge-delete");
  if (!row || !q) return;
  row.hidden = false;
  const mine = jobMatches(job, q);
  const running = Boolean(mine && job.running);
  const state = running ? "running" : (data.state || "missing");
  const unused = !running && splitMode !== "tensor" && (state === "stale" || state === "broken");   // 레이어 분할 — 쓰지 않는 합친 모델
  let text = "";
  let showStart = false, showDelete = false;
  if (running) {
    text = t("합친 모델 만드는 중 {0}% — {1}", job.pct, tMsg(job, "status_text"));
  } else if (state === "ok") {
    text = t("텐서 병렬용 합친 모델 있음 ({0})", data.size_text || "");
    showDelete = true;
  } else if (unused) {
    text = t("합친 모델은 레이어 분할에서는 쓰지 않습니다 — 필요 없으면 [합친 모델 삭제]로 지우세요");
    showDelete = true;
  } else if (state === "stale") {
    text = t("합친 모델이 지금 모델·LoRA와 다릅니다 — 다시 만드세요 (예상 {0})", data.estimate_text || "-");
    showStart = showDelete = true;
  } else if (state === "broken") {
    text = t("합친 모델 파일을 읽을 수 없습니다 — 지우고 다시 만드세요");
    showStart = showDelete = true;
  } else if (data.error) {
    text = t("합칠 수 없음: {0}", tMsg(data, "error"));
  } else {
    text = t("텐서 병렬용 합친 모델 없음 — 텐서 병렬을 쓰려면 만드세요 (예상 {0})", data.estimate_text || "-");
    showStart = true;
  }
  if (!running && !unused && state !== "ok" && Number(data.upgraded) > 0) {
    text += " " + t("(K-양자 텐서 {0}개는 Q8_0으로 올라가 조금 커집니다)", data.upgraded);
  }
  if (!running && mine && job.error_code && job.error_code !== "cancelled") {
    text += " · " + tMsg(job, "status_text");       // 방금 끝난 잡의 실패 사유(저장 공간 부족 등)
  }
  status.textContent = text;
  const had = [start, cancel, del].find((b) => b === document.activeElement);
  start.hidden = !showStart;
  start.textContent = state === "stale" || state === "broken" ? t("다시 만들기") : t("합친 모델 만들기");
  cancel.hidden = !running;
  del.hidden = !showDelete;
  // 포커스를 든 버튼이 숨었으면(지운 뒤 [합친 모델 삭제] 등) 보이는 짝 버튼, 없으면 이 카드의 제목으로 — body로 떨어지지 않게
  if (had && had.hidden) {
    const next = [start, cancel, del].find((b) => !b.hidden);
    const title = row.closest(".card") ? row.closest(".card").querySelector("h3") : null;
    if (next) next.focus();
    else if (title) {
      title.setAttribute("tabindex", "-1");
      title.focus();
    }
  }
  // blocked = 위 갈래의 '합칠 수 없음'(만들기 버튼 없음) — llm.js가 분할 방식 옆 경고의 할 일을 이 줄에 맞춘다(mergeWarning)
  const blocked = !running && !["ok", "stale", "broken"].includes(state) && Boolean(data.error);
  setMergeInfo({ state: running ? "running" : state, running, blocked });
}

/** [합친 모델 만들기] — POST /api/llm/lora-merge/start. 거부(400·409)는 사유를 로그·알림으로. 요청하는 동안 버튼은 disabled가 아니라
 *  바쁨(busy.js) — 누른 키보드 사용자의 포커스가 남아, 합치기가 시작돼 버튼이 숨을 때 renderMerge가 보이는 짝 버튼([취소])으로 옮긴다
 *  (disabled면 포커스가 다음 프레임에 body로 떨어져 옮길 것이 없다). 바쁜 동안의 누름(Enter·Space 포함)은 무시한다. */
async function startMerge() {
  const q = mergeQuery();
  const btn = document.getElementById("llm-lora-merge-start");
  if (!q || isBusy(btn)) return;
  setBusy(btn, true);
  try {
    const res = await api.post("/api/llm/lora-merge/start", q);
    // 파일명만 — 슬래시 정규식은 정적 문법 가드(줄 주석 제거)가 오해하므로 split으로 자른다(normPath와 같은 이유)
    const fileName = String(res.path || "").split("/").join("\\").split("\\").pop();
    log(t("합친 모델을 만들기 시작했습니다 — {0}, 예상 {1}", fileName, res.estimate_text || "-"), "log-success");
  } catch (err) {
    log(t("합친 모델을 만들기 시작하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(btn, false);
  }
  refreshMergeStatus();
}

/** [취소] — 잡은 다음 텐서 경계에서 멈추고 .part를 지운다. */
async function cancelMerge() {
  try {
    await api.post("/api/llm/lora-merge/cancel", {});
    log(t("합친 모델 만들기 취소를 요청했습니다"), "log-success");
  } catch (err) {
    log(t("합친 모델 만들기를 취소하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

/** [합친 모델 삭제] — 창으로 물은 뒤(스펙 §5-3 — 수 GB, 다시 만드는 데 10분 안팎) POST /api/llm/lora-merge/delete, 그 뒤 상태 재조회. 묻는 창과
 *  지우는 요청이 도는 동안 버튼은 바쁨(busy.js) — 그동안의 누름(두 번 누르기·Enter)은 무시한다(창이 둘 뜨고 지우기가 두 번 가지 않게). 서버가
 *  그 파일을 열어 두어 지우지 못하면(텐서 병렬로 켠 서버) 409의 쉬운 사유와 할 일([중지])이 알림에 보인다(원문은 서버 tech). */
async function deleteMerged() {
  const q = mergeQuery();
  const del = document.getElementById("llm-lora-merge-delete");
  if (!q || isBusy(del)) return;
  setBusy(del, true);
  try {
    if (!(await confirmDialog(deleteMergedDialog()))) return;
    // 창이 열린 동안 합치기가 시작됐으면(다른 창 — ws lora_merge: [합친 모델 삭제]가 숨고 [취소]가 보인다) 지우지 않는다. 고른 대화 모델이나
    // 캐릭터 말투(LoRA)가 바뀌었으면 물은 파일이 아니라 지우지 않는다. 그사이 다른 창이 지웠으면 서버가 "지울 파일이 없습니다"로 답한다.
    // 할 일에는 지금 화면에 있는 버튼만 대괄호로 — 합치는 동안의 [취소]는 보이고, [합친 모델 삭제]는 합치는 동안·다시 고른 뒤 숨어 있을 수 있다
    if (mergeInfo && mergeInfo.running) {
      log(t("묻는 사이 합치기가 시작돼 지우지 않았습니다 — 합치기가 끝나거나 [취소]로 멈춘 뒤 다시 지우세요"), "log-warning");
      return;
    }
    if (JSON.stringify(mergeQuery()) !== JSON.stringify(q)) {
      log(t("묻는 사이 고른 대화 모델이나 캐릭터 말투(LoRA)가 바뀌어 지우지 않았습니다 — 지우려면 그 둘을 다시 고른 뒤 다시 지우세요"), "log-warning");
      return;
    }
    try {
      const res = await api.post("/api/llm/lora-merge/delete", q);
      log(tMsg(res, "message"), "log-success");   // 서버의 한 문장("합친 모델을 지웠습니다"·"지울 파일이 없습니다")
    } catch (err) {
      log(t("합친 모델을 지우지 못했습니다: {0}", tErr(err)), "log-error");
    }
  } finally {
    setBusy(del, false);
  }
  refreshMergeStatus();
}

/** [합친 모델 삭제] 창 — 지워지는 것(지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일 — 크기를 알면 크기도), 남는 것(원래 두 파일),
 *  되돌릴 수 없고 다시 만드는 데 걸리는 시간(27B 기준 10분 안팎 — 줄 풍선 MERGE_TITLE과 같은 기준). 다시 만드는 버튼은 합친 모델이 있는 동안
 *  화면에 없어(지운 뒤에야 [합친 모델 만들기]가 보인다) 대괄호 없이 말한다. 창이 열린 동안 합치기가 시작돼 [합친 모델 삭제]가 숨었으면 닫은 뒤
 *  포커스는 보이는 [취소](fallback — 없으면 카드 제목, dialog.js). */
function deleteMergedDialog() {
  const size = mergeData && mergeData.state === "ok" && mergeData.size_text ? String(mergeData.size_text) : "";
  return {
    title: t("합친 모델을 지울까요?"),
    items: [size ? t("지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일({0})", size)
              : t("지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일"),
            t("원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다."),
            t("되돌릴 수 없습니다 — 다시 쓰려면 합친 모델을 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다.")],
    confirm: t("삭제"),
    danger: true,
    fallback: document.getElementById("llm-lora-merge-cancel"),
  };
}

/** ws "lora_merge" — 이 선택의 잡이면 진행률을 그리고, 끝났으면(running=false) 파일 상태를 다시 읽는다. */
function onMergeEvent(p) {
  if (!p) return;
  const q = mergeQuery();
  if (!jobMatches(p, q)) return;
  if (p.running && mergeData) {
    renderMerge(mergeData, p);
    return;
  }
  // 끝난 결과는 짧은 한 문장 — 파일·크기·걸린 시간·실패 사유는 합친 모델 줄의 상태 글(status_text)이 말한다. 예전에는 상태 글 앞에 대괄호
  // 꼬리표를 붙여 버튼이 아닌 대괄호와 'LoRA' 단독 표기가 사이드바 알림에 나왔다(관리 패널 마무리 — 계획 8). 그 줄은 고급 카드('그래픽카드 세부')에
  // 있어 실패 알림은 가는 길('고급 설정 보기'를 켜고 대화 모델 탭)까지 말한다 — 기본 화면에서 받은 알림이 보이지 않는 카드를 가리켰다(8단계 검토)
  if (p.done) log(t("합친 모델을 만들었습니다"), "log-success");
  else if (p.error_code === "cancelled") log(t("합친 모델 만들기를 취소했습니다"), "log-warning");
  else if (p.error_code) log(t("합친 모델을 만들지 못했습니다 — '고급 설정 보기'를 켜고 대화 모델 탭 '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요"), "log-error");
  refreshMergeStatus();
}

// ── 폴더 열기 ────────────────────────────────────────────────────────────────
// 고른 모델의 폴더(고른 것이 없으면 모델 폴더들이 있는 Models/LLM)를 서버가 탐색기로 연다 — 관리 UI와 서버는 같은 PC.
/** [모델 폴더 열기] — POST /api/models/open-folder로 고른 모델의 폴더(없으면 모델 폴더들이 있는 Models/LLM)를 탐색기로 연다. 요청하는 동안
 *  버튼은 disabled가 아니라 바쁨(busy.js — 누른 키보드 사용자의 포커스가 body로 떨어지지 않는다), 그동안의 누름은 무시한다. */
async function openFolder() {
  const btn = document.getElementById("llm-model-open");
  if (isBusy(btn)) return;
  setBusy(btn, true);
  try {
    const res = await api.post("/api/models/open-folder", { folder: currentFolder() });
    log(t("[모델 폴더] 열기: {0}", res.folder ?? ""));
  } catch (err) {
    log(t("[모델 폴더] 열기 실패: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(btn, false);
  }
}

// ── 목록 로드 ────────────────────────────────────────────────────────────────
/** GET /api/models/llm로 목록을 다시 읽어 드롭다운을 재구성한다. 보류된 applyConfig가 있으면 적용하고, 아니면 직전 선택을 되살린다. */
export async function refresh(byUser = false) {
  const seq = ++inflight;
  let res;
  try {
    res = await api.get("/api/models/llm");
    if (seq !== inflight) return;   // 더 새 조회가 진행 중 — 낡은 응답은 버린다
  } catch (err) {
    log(t("[모델 목록] 조회 실패: {0}", tErr(err)), "log-error");
    return;
  }
  entries = (res.external ? [res.external] : []).concat(res.models || []);
  loaded = true;
  // 지금 고른 폴더는 renderModelOptions()가 option을 전부 지우는 순간 사라진다(브라우저가 첫 항목으로
  // 되돌린다) — 그래서 재렌더 "전에" 붙잡아 둔다. 재렌더 뒤에 읽으면 다운로드가 끝날 때마다
  // (download_progress done) 모델이 소리 없이 첫 폴더로 바뀌고 LoRA·MTP까지 딸려 바뀐다.
  const keepFolder = currentFolder() || last.LOCATION;
  // 목록 도착 전 사용자가 손댔는지도 재렌더 "전에" 본다 — 재렌더 뒤에는 선택이 첫 항목으로 바뀌어 있어 늘 dirty로
  // 판정되고, 그러면 아래 보류 적용 뒤 기준선을 다시 잡지 못해 아무것도 안 건드린 첫 화면에 "변경 있음"이 남는다.
  if (pending) dirty.recheck();
  const wasClean = !dirty.isDirty();     // 목록 도착 전 사용자가 손댔으면 그 편집을 삼키지 않는다
  renderModelOptions();
  if (pending) {
    const cfg = pending;
    pending = null;
    applySelection(cfg);
    if (wasClean) dirty.rebase();
  } else {
    // 새로고침: 붙잡아 둔 선택을 되살리되 항목이 사라졌으면 아무것도 고르지 않은 상태로 둔다
    selectFolder(keepFolder);
    onModelChange();
    if (byUser && keepFolder && !currentEntry()) {
      log(t("[모델 목록] 고른 모델 폴더가 목록에 없습니다: {0}", keepFolder), "log-warning");
    }
    if (byUser) log(t("[모델 목록] {0}개 폴더", (res.models || []).length));
  }
  // 목록이 오면 collect()의 결과(폴더 항목의 mmproj·MTP 경로 등)가 바뀔 수 있다 — LLM 탭(#tab-llm)의
  // change 리스너(tabs/llm.js)가 예상 VRAM을 다시 조회하도록 합성 change를 쏜다(스펙 2026-09-10 4차 §3-4).
  // 합성 이벤트는 isTrusted가 아니라 dirty.js는 무시한다(위 rebase 뒤라 기준선에도 영향 없음). 같은 select의
  // 자체 change 핸들러(onModelChange)는 현재 LoRA 선택을 유지하는 멱등 재렌더라 부작용이 없다.
  const sel = document.getElementById("llm-model-select");
  if (sel) sel.dispatchEvent(new Event("change", { bubbles: true }));
}

/** entries로 모델 드롭다운 option을 다시 만든다(빈 목록이면 안내 항목을 골라 두고 드롭다운을 잠근다). */
function renderModelOptions() {
  const sel = document.getElementById("llm-model-select");
  sel.textContent = "";
  if (!entries.length) {
    const opt = new Option(t(EMPTY_TEXT), "");
    opt.disabled = true;
    sel.add(opt);
    // 비활성 항목 하나뿐이면 브라우저가 아무것도 고르지 않아(selectedIndex -1) 빈 칸으로 보인다 — 안내 글이 보이게 직접 고른다.
    // 값은 ""라 collect()의 폴백·[모델 폴더 열기](고른 것 없음 → Models/LLM)는 그대로다
    opt.selected = true;
    sel.disabled = true;
    return;
  }
  sel.disabled = false;
  // 아직 고르지 않았을 때 보이는 안내 항목(펼친 목록에는 숨김) — 빈 칸으로 두면 고장처럼 보인다(selectFolder가 고른다)
  const pick = new Option(t(PICK_TEXT), "");
  pick.disabled = true;
  pick.hidden = true;
  sel.add(pick);
  for (const e of entries) {
    const name = e.id_i18n ? tMsg(e, "id") : e.id;     // 폴더 이름은 값 — 외부 항목의 "(외부) …" 접두만 id_i18n으로 번역
    // 고를 수 없는 폴더는 쉬운 말만 — 서버 사유(코어·mmproj 파일 없음)는 풍선 도움말과 고급 화면 요약 줄의 '고를 수 없는 폴더' 목록에
    // (renderSummary)
    const label = e.status === "ok" ? name : t(INVALID_TEXT, name);
    const opt = new Option(label, e.folder);     // Option은 textContent로 넣는다 — 서버 문자열 innerHTML 금지
    opt.disabled = e.status !== "ok";
    if (e.status !== "ok") opt.title = tMsg(e, "problem");
    sel.add(opt);
  }
}

/** 모델 드롭다운의 현재 value(폴더 경로). */
function currentFolder() {
  return document.getElementById("llm-model-select").value || "";
}

/** 현재 선택 폴더에 해당하는 목록 항목(없으면 null). */
function currentEntry() {
  const want = normPath(currentFolder());
  if (!want) return null;
  return entries.find((e) => normPath(e.folder) === want) || null;
}

/** 폴더 경로로 option을 골라 선택한다. 없거나 비활성이면 선택 없음 — "대화 모델을 고르세요" 안내 항목(값 ""). */
function selectFolder(folder) {
  const sel = document.getElementById("llm-model-select");
  const want = normPath(folder);
  const hit = want && Array.from(sel.options).find((o) => normPath(o.value) === want && !o.disabled);
  if (hit) sel.value = hit.value;
  else if (!sel.disabled) sel.value = "";   // 아무것도 고르지 않은 상태(폴백은 collect가 처리)
}

// ── 선택 변경 → LoRA 목록·MTP 라디오·요약 줄 ───────────────────────────────────
/** 모델 선택 변경 — LoRA 목록·MTP 라디오·요약 줄·합친 모델 줄을 다시 계산한다. keepLora는 유지할 LoRA 경로. */
function onModelChange(keepLora) {
  const e = currentEntry();
  renderLoraOptions(e, keepLora);
  syncMtp(e);
  renderSummary(e);
  refreshMergeStatus();
}

/** 선택 폴더의 LoRA option을 다시 만들고 이전 선택(또는 저장값)을 경로·파일명 기준으로 되살린다. */
function renderLoraOptions(entry, keepLora) {
  const sel = document.getElementById("llm-lora-select");
  // 이전 선택이 비어 있으면 저장값으로 되돌아간다 — 폴더를 옮긴 직후 "아무것도 안 고른" 한 프레임이
  // 저장된 LoRA를 (없음)으로 지워 버리지 않게.
  const wanted = keepLora !== undefined ? keepLora : (sel.value || last.LORA_PATH);
  sel.textContent = "";
  sel.add(new Option(t(NONE_TEXT), ""));
  // 받은 것은 캐릭터 이름, 직접 넣은 것은 확장자를 뺀 파일 이름(js/lora_names.js) — 원래 파일 이름은 풍선 도움말. 한 목록에 같은 이름이
  // 둘 이상이면(받은 루시아 + 직접 넣은 '루시아.lora.gguf', 크기가 다른 루시아 둘) 이름 뒤 괄호에 파일 이름을 붙여 가른다
  const loras = (entry && entry.loras) || [];
  const names = loras.map((l) => loraLabel(l.path) || l.name);
  loras.forEach((l, i) => {
    const repeated = names.indexOf(names[i]) !== names.lastIndexOf(names[i]);
    const opt = new Option(repeated ? `${names[i]} (${l.name})` : names[i], l.path);
    opt.title = l.name;
    sel.add(opt);
  });
  // 이전 선택(또는 저장값)이 새 목록에 있으면 유지. 경로가 통째로 달라도(폴더 이동) 파일명이 같으면 같은 LoRA로 본다.
  /** 정규화 경로의 파일명 부분. */
  const base = (p) => normPath(p).split("\\").pop();
  const options = Array.from(sel.options);
  const hit = options.find((o) => normPath(o.value) === normPath(wanted))
           || (wanted ? options.find((o) => o.value && base(o.value) === base(wanted)) : undefined);
  sel.value = hit ? hit.value : "";
}

/** 폴더에 MTP GGUF가 있을 때만 MTP 라디오 그룹을 열고, 없으면 아니오로 내린다. */
function syncMtp(entry) {
  const hasMtp = Boolean(entry && entry.mtp);
  document.getElementById("llm-mtp-group").disabled = !hasMtp;
  // 선택이 아예 없을 때(entry === null)는 값을 건드리지 않는다 — 저장된 폴더를 고를 수 없는 한 프레임이
  // MTP 저장값을 아니오로 뒤집으면 안 된다. 폴더는 있는데 MTP 파일이 없을 때만 끈다.
  if (entry && !entry.mtp) setRadio("llm-mtp", false);
}

/** 요약 줄(고급 화면) — 고른 폴더의 코어 파일·mmproj·MTP 유무(문제 항목이면 사유, 선택 없음이면 저장값 유지 안내), 그리고 목록에서
 *  고를 수 없는 폴더와 그 사유(서버 판정 — 드롭다운 항목 이름에는 쉬운 말만 두므로 사유는 여기와 그 항목의 풍선 도움말에). */
function renderSummary(entry) {
  const el = document.getElementById("llm-model-summary");
  let text = "";
  if (!entry) {
    // 저장된 폴더를 고를 수 없어 아무것도 선택되지 않은 상태 — 저장값은 collect()가 그대로 유지한다고 알린다
    if (last.LOCATION) {
      text = t("저장된 설정 유지(목록에서 다시 선택 전까지) — LoRA {0} · MTP {1}",
               last.LORA_PATH ? t("있음") : t("없음"), last.MTP_ENABLED ? t("켜짐") : t("꺼짐"));
    }
  } else if (entry.status !== "ok") {
    text = t("문제: {0}", tMsg(entry, "problem"));
  } else {
    text = t("코어: {0} · mmproj {1} · MTP {2}", entry.model_file, entry.mmproj ? "✓" : t("없음"), entry.mtp ? "✓" : t("없음"));
  }
  // 폴더 이름은 값(외부 항목의 "(외부) …" 접두만 번역 — renderModelOptions와 같다), 사유는 서버 문구(tMsg)
  const invalid = entries.filter((e) => e.status !== "ok")
    .map((e) => `${e.id_i18n ? tMsg(e, "id") : e.id} (${tMsg(e, "problem")})`);
  if (invalid.length) text += (text ? " · " : "") + t("고를 수 없는 폴더: {0}", invalid.join(", "));
  el.textContent = text;
}

// ── 라디오 유틸 (llm.js와 같은 규칙) ─────────────────────────────────────────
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
// 키가 있을 때만 반영한다(다른 탭과 같은 None 보존 규칙).
/** 모듈 계약(llm.js applyConfig) — 저장된 모델·LoRA·MTP 키를 last에 담고 드롭다운에 반영한다(목록 전이면 보류). */
export function applySelection(data) {
  if (!data) return;
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;
  for (const k of Object.keys(last)) {
    if (has(k)) last[k] = k === "MTP_ENABLED" ? truthy(data[k]) : data[k];
  }
  if (!loaded) { pending = { ...last }; return; }
  selectFolder(last.LOCATION);
  if (last.LOCATION && !currentEntry()) {
    log(t("[모델 목록] 저장된 모델 폴더를 고를 수 없습니다: {0} — 목록에서 다시 선택하세요", last.LOCATION),
        "log-warning");
  }
  setRadio("llm-mtp", Boolean(last.MTP_ENABLED));
  onModelChange(last.LORA_PATH);
}

/** 모듈 계약 — 현재 선택 폴더의 저장 키 6개. 선택이 없거나 invalid면 last를 돌려준다. 순수 읽기. */
export function collect() {
  const e = currentEntry();
  if (!e || e.status !== "ok") return { ...last };
  const mtpOn = getRadio("llm-mtp") && Boolean(e.mtp);
  const out = {
    LOCATION: e.folder,
    LOCATION_MODEL: e.model_file,
    MMPROJ_PATH: e.mmproj || "",
    LORA_PATH: document.getElementById("llm-lora-select").value || "",
    MTP_PATH: e.mtp || "",
    MTP_ENABLED: mtpOn,
  };
  return out;
}

// 저장이 성공했을 때만 폴백 기준을 옮긴다 — collect()는 dirty 판정 폴링이 매초 부르므로 순수 읽기여야 한다.
// 여기서 갱신하지 않으면 폴더를 옮겼다 돌아올 때 저장된 LoRA를 되살리는 폴백(renderLoraOptions)이 깨진다.
/** 저장 성공 뒤 llm.js onSaved가 부른다 — 보낸 폼(sent — main.js가 PUT 본문으로 보낸 설정)의 모델·LoRA·MTP 키를 last(폴백 기준 — 저장된
 *  선택)로 옮긴다. 저장하는 동안 고른 모델·말투(미적용으로 남는다)는 저장값이 아니다(7단계 최종 검토 — 예전에는 지금 선택을 옮겼다). sent가
 *  없으면(옛 호출) 지금 선택(collect — 고를 수 있는 폴더일 때만). */
export function markSaved(sent) {
  if (sent) {
    for (const k of Object.keys(last)) {
      if (sent[k] !== undefined && sent[k] !== null) last[k] = k === "MTP_ENABLED" ? truthy(sent[k]) : sent[k];
    }
    return;
  }
  const e = currentEntry();
  if (e && e.status === "ok") last = { ...collect() };
}
