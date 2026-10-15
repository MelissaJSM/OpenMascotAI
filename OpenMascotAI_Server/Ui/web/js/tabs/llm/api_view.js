// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/api_view.js
// LLM 탭의 API 모드 화면(스펙 2026-09-10 §7-2) — 연결·모델·단가·관찰 비용 가드·생성 파라미터 카드 5개.
//   · 맨 위 안내 카드(#api-setup-note)는 모델 ID 없이 처음 API로 바꿀 때만 보인다(보고서 U6 — main.js가 켜고 llm.js가 끈다).
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다.
//   · 연결 테스트(POST /api/llm/test)는 폼의 프리셋·base_url + 저장된 키로 GET /models.
//   · 프리셋을 바꾸면 base_url 입력을 비운다(빈 값 = 그 서비스 기본 주소) — 옛 주소에 새 서비스의 키가 실리지 않게.
//   · collect()는 순수 함수(폴링이 매초 부른다) — 네트워크·DOM 변경 없음.
//   · 숫자 칸(보고서 U7) — 범위는 서버 검증(config_service.NUMBER_RULES)과 같다. 칸 정의는 numFields()로 llm.js에 넘겨 같은
//     검사·사유 줄(num_field.js)을 쓴다. 생성 파라미터 카드에 [기본값으로].
//   · 저장 거부 사유 중 "API 설정: …"(base_url 등)은 연결 카드 아래 한 줄(#api-save-note)로도 보인다 — 내부망 이름이
//     공인 주소로도 풀려 http://가 거부되면 서버 사유에 "IP 주소로 입력" 힌트가 들어 있다(S3 후속).
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 "바로 적용" 배지를 단다(보고서 F17).
// EN: API-mode view of the LLM tab — connection/key, model, prices, observe cost guards and sampling cards (with a reset
//     button). llm.js embeds html() and calls wire/apply/collect/collectSampling/numFields/showSaveProblems.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { notify } from "../../notice.js";
import { renderReason } from "../../num_field.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMeta, tMsg } from "../../i18n.js";

let presets = [];          // /api/llm/presets
let pendingPreset = null;  // 프리셋 목록이 오기 전에 applyConfig가 준 값 — 목록이 오면 적용(model_select와 같은 보류 패턴)
let keySet = false;        // 현재 프리셋에 키가 저장돼 있는가(/api/config의 API_KEY_SET)
let keyHint = "";

const SAMPLING = [
  { key: "LLM_TEMPERATURE", id: "api-temperature", label: "Temperature", min: 0, max: 2, step: 0.1, def: 0.8 },
  { key: "LLM_TOP_P", id: "api-top-p", label: "Top P", min: 0, max: 1, step: 0.01, def: 0.9 },
  { key: "LLM_PRESENCE_PENALTY", id: "api-pre-penalty", label: "Presence Penalty", min: -2, max: 2, step: 0.01, def: 0 },
  { key: "LLM_FREQUENCY_PENALTY", id: "api-freq-penalty", label: "Frequency Penalty", min: -2, max: 2, step: 0.01, def: 0 },
];
// 컨텍스트 크기 — 히스토리 예산 계산용(70%). 범위는 서버 NUMBER_RULES.API_CONTEXT_TOKENS와 같다
const CONTEXT = { key: "API_CONTEXT_TOKENS", id: "api-context", label: "컨텍스트 크기", min: 1024, max: 2000000, step: 1024, def: 32000, int: true }; // loc-key

// 단가(1M 토큰당 USD, 3차 스펙 §2-2) — 0이면 서버가 추정 금액을 내지 않는다(사용량 카드에 "단가 미설정").
// 라벨은 원문(모듈 최상위 상수는 표 로드 전에 평가된다) — 그릴 때 t(label)
const PRICES = [
  { key: "API_PRICE_INPUT", id: "api-price-input", label: "입력", min: 0, def: 0 }, // loc-key
  { key: "API_PRICE_OUTPUT", id: "api-price-output", label: "출력", min: 0, def: 0 }, // loc-key
  { key: "API_PRICE_CACHE", id: "api-price-cache", label: "캐시 읽기", min: 0, def: 0 }, // loc-key
];
// 관찰 비용 가드(3차 스펙 §2-3) — 관찰(리얼톡) LLM 호출만 제한한다. 0=무제한이 유효값이므로 `|| 기본값`을 쓰면 안 된다.
const GUARDS = [
  { key: "OBSERVE_API_CALLS_PER_HOUR", id: "api-observe-calls", label: "시간당 관찰 호출 상한(0=무제한)", min: 0, step: 1, def: 20, int: true }, // loc-key
  { key: "API_DAILY_TOKEN_BUDGET", id: "api-daily-budget", label: "하루 토큰 예산(0=무제한)", min: 0, step: 1000, def: 0, int: true }, // loc-key
];

/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 숫자 입력 필드 HTML — label(for)·input(data-num = 설정 키, 상한이 없으면 max 생략)·사유 줄(보고서 U7·U14). width는 칸 폭(px). */
function numField(f, width = 96) {
  return `<div class="field"><label for="${f.id}">${t(f.label)}</label>` +
    `<input type="number" id="${f.id}" data-num="${f.key}" min="${f.min}"` +
    (f.max !== undefined ? ` max="${f.max}"` : "") +
    ` step="${f.step || 0.001}" style="width:${width}px" value="${f.def}" aria-describedby="${f.id}-reason">` +
    `<span class="num-reason" id="${f.id}-reason"></span></div>`;
}

/** llm.js가 검사·사유 표시에 쓰는 칸 정의 목록 — 샘플링 4종·컨텍스트 크기·단가 3종·가드 2종(el = 요소 id, view = "api"). */
export function numFields() {
  return [...SAMPLING, CONTEXT, ...PRICES, ...GUARDS].map((f) => ({ ...f, el: f.id, view: "api" }));
}

/** API 화면 카드 5개(+ 첫 전환 안내 카드)의 HTML — llm.js가 #llm-api-view 안에 넣는다. */
export function html() {
  return `
    <div class="card notice" id="api-setup-note" hidden>
      <h3>${t("외부 서비스로 바꾸는 중")}</h3>
      <div>${t("서비스를 고르고 API 키를 저장한 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.")}</div>
      <div class="muted">${t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.")} ${t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.")}</div>
      <div class="muted">${t("그만두려면 이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르세요.")}</div>
    </div>
    <div class="card">
      <div class="row"><h3>${t("연결")}</h3><span class="muted">${t("그래픽카드 메모리가 부족할 때 외부 LLM 서비스를 씁니다")}</span></div>
      <div class="row">
        <div class="field"><label for="api-preset">${t("서비스")}</label><select id="api-preset"></select></div>
        <div class="field grow"><label for="api-base-url">base_url</label><input type="text" id="api-base-url" class="grow" placeholder="${t("프리셋 기본값")}"></div>
      </div>
      <div class="row">
        <div class="field grow"><label for="api-key">${t("API 키")}</label>
          <input type="password" id="api-key" class="grow" autocomplete="off" placeholder="${t("키를 입력하고 저장")}"></div>
        <button id="api-key-save">${t("키 저장")}</button>
        <button id="api-key-delete">${t("삭제")}</button>
        <span id="api-key-hint" class="muted"></span>
      </div>
      <div class="row">
        <button id="api-test">${t("연결 확인")}</button>
        <span id="api-test-status" class="muted"></span>
      </div>
      <div class="muted" id="api-preset-note"></div>
      <div class="num-reason bad" id="api-save-note" role="alert"></div>
    </div>
    <div class="card">
      <h3>${t("모델")}</h3>
      <div class="row">
        <div class="field grow"><label for="api-model">${t("모델 ID")}</label>
          <input type="text" id="api-model" class="grow" placeholder="${t("[연결 확인] 뒤 목록에서 고르거나 직접 입력")}"></div>
        <div class="field" id="api-model-pick-field" hidden><label for="api-model-pick">${t("목록에서 고르기")}</label>
          <select id="api-model-pick"></select></div>
        <div class="field"><label for="api-context">${t("컨텍스트 크기")}</label>
          <input type="number" id="api-context" data-num="API_CONTEXT_TOKENS" min="1024" max="2000000" step="1024" style="width:110px"
                 value="32000" aria-describedby="api-context-reason"><span class="field-unit">${t("토큰")}</span>
          <span class="num-reason" id="api-context-reason"></span></div>
      </div>
      <div class="muted">${t("컨텍스트 크기의 70%가 대화 히스토리 예산입니다. 클수록 요청당 토큰(비용)이 늘어납니다.")}</div>
      <div class="muted">${t("도구 호출 안정성을 위해 소형 모델보다 Claude Haiku 4.5·GPT-4.1 mini급 이상을 권장합니다.")}</div>
    </div>
    <div class="card">
      <h3 data-apply-keys="API_PRICE_INPUT API_PRICE_OUTPUT API_PRICE_CACHE">${t("단가(선택)")}</h3>
      <div class="row">${PRICES.map((p) => numField(p)).join("")}</div>
      <div class="muted">${t("현재 모델의 1M 토큰당 USD. 모델을 바꾸면 다시 입력하세요. 비어 있으면 사용량 카드에 토큰만 표시됩니다.")}</div>
    </div>
    <div class="card">
      <h3>${t("관찰 비용 가드")}</h3>
      <div class="row">${GUARDS.map((g) => numField(g, 110)).join("")}</div>
      <div class="muted">${t("관찰(리얼톡) LLM 호출만 제한합니다. 넘으면 관찰만 멈추고 채팅·자비스는 계속됩니다. 설정 적용 후 반영.")}</div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>${t("생성 파라미터")}</h3><span class="spacer"></span>
        <button id="api-sampling-defaults" title="${t("생성 파라미터 네 칸을 기본값으로 되돌립니다. [설정 적용]을 눌러야 저장됩니다.")}">${t("기본값으로")}</button></div>
      <div class="row">${SAMPLING.map((f) => numField(f)).join("")}</div>
      <div class="muted" id="api-sampling-note"></div>
    </div>`;
}

// 프리셋별 안내(2차 §7-2 최종 리뷰) — 연결 카드 끝(#api-preset-note)에 표시. wire()의 프리셋 change와
// applyPendingPreset()에서 호출한다. anthropic은 temperature·top_p를 받지 않으므로 생성 파라미터
// 카드에 별도 안내(#api-sampling-note)를 붙인다 — 필드는 그대로 두고(collect()는 계속 보내되 서버가 무시).
const PRESET_NOTES = {
  // 문구는 원문 — renderPresetNote에서 t()
  openai: "gpt-5.6 계열은 도구 호출에 reasoning_effort:none이 자동으로 붙고, gpt-6 계열은 자동으로 \"OpenAI (gpt-6 이상)\" 방식으로 전환합니다.", // loc-key
  openai_responses: "gpt-6 이상 모델용(OpenAI Responses API). 키는 OpenAI와 공유하고, 모델 목록도 같습니다.", // loc-key
  xai: "추천: grok-4.20-0309-non-reasoning(첫 응답 0.8s)·grok-4.5(3s). grok-4.6은 추론이 길어 첫 응답 20s. 키는 console.x.ai에서 발급합니다.", // loc-key
  anthropic: "추천: Claude Haiku 4.5(빠름)·Sonnet 5(균형). 키는 platform.claude.com에서 발급합니다. 응답 깊이는 자비스 medium·나머지 low입니다.", // loc-key
};
const ANTHROPIC_SAMPLING_NOTE = "Claude는 temperature·top_p를 받지 않습니다(응답 깊이는 자동: 자비스 medium·나머지 low)."; // loc-key
/** 현재 프리셋의 안내문(#api-preset-note)과 anthropic 샘플링 안내(#api-sampling-note)를 갱신한다. */
function renderPresetNote() {
  const sel = document.getElementById("api-preset");
  const note = document.getElementById("api-preset-note");
  if (note && sel) note.textContent = PRESET_NOTES[sel.value] ? t(PRESET_NOTES[sel.value]) : "";
  const samplingNote = document.getElementById("api-sampling-note");
  if (samplingNote && sel) samplingNote.textContent = sel.value === "anthropic" ? t(ANTHROPIC_SAMPLING_NOTE) : "";
}

/** 프리셋 목록(GET /api/llm/presets)을 받아 드롭다운을 채우고 버튼·change를 배선한다. 비동기 — 보류된 프리셋은 목록 도착 뒤 적용한다. */
export async function wire() {
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(t("[API] 프리셋 목록 조회 실패: {0}", tErr(err)), "log-error"); presets = []; }
  const sel = document.getElementById("api-preset");
  sel.innerHTML = presets.map((p) => `<option value="${p.key}">${t(p.label)}</option>`).join("");
  // 목록이 늦게 왔다 — applyConfig가 보류해 둔 프리셋을 지금 적용하고, 사용자가 아직 아무것도
  // 안 건드렸으면 기준선을 다시 잡는다(목록 도착으로 collect() 값이 ""→"openai"로 바뀌어 dirty가 되면 안 된다)
  const wasClean = !dirty.isDirty();
  applyPendingPreset();
  if (wasClean) dirty.rebase();
  renderPresetNote();
  sel.addEventListener("change", () => {
    // 프리셋을 바꾸면 base_url 입력을 비운다(보안 부록 S10) — 빈 값은 그 서비스의 기본 주소이고 회색 안내로 보인다.
    // 옛 서비스 주소에 새 서비스의 키가 실리지 않게 한다(서버도 저장·연결 테스트에서 호스트를 대조한다).
    const baseUrl = document.getElementById("api-base-url");
    baseUrl.value = "";
    baseUrl.placeholder = presetUrl(sel.value) || "http://host:port/v1";
    baseUrl.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
    // 프리셋별로 키가 따로 저장된다 — 힌트는 다음 /api/config 로드 때 정확해진다. 우선 비운다.
    setKeyState(false, "");
    refreshKeyHint();
    renderPresetNote();
  });
  document.getElementById("api-key-save").addEventListener("click", saveKey);
  document.getElementById("api-key-delete").addEventListener("click", deleteKey);
  document.getElementById("api-test").addEventListener("click", testConnection);
  document.getElementById("api-sampling-defaults").addEventListener("click", resetSamplingDefaults);
  document.getElementById("api-model-pick").addEventListener("change", (e) => {
    if (!e.target.value) return;
    const model = document.getElementById("api-model");
    model.value = e.target.value;
    model.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
  });
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
}

/** 프리셋 키의 기본 base_url(없으면 빈 문자열). */
function presetUrl(key) {
  const p = presets.find((x) => x.key === key);
  return p ? p.base_url : "";
}

// 보류된 프리셋을 드롭다운에 반영한다 — 해당 option이 있을 때만(목록 전이면 그대로 보류).
/** 보류된 프리셋 값을 드롭다운에 반영한다(해당 option이 있을 때만). */
function applyPendingPreset() {
  if (pendingPreset === null) return;
  const sel = document.getElementById("api-preset");
  if (!sel || !Array.from(sel.options).some((o) => o.value === pendingPreset)) return;
  sel.value = pendingPreset;
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
  pendingPreset = null;
  renderPresetNote();
}

/** 키 저장 여부·힌트를 기억하고 힌트 라벨과 [삭제] 버튼 활성에 반영한다. */
function setKeyState(set, hint) {
  keySet = Boolean(set);
  keyHint = hint || "";
  const el = document.getElementById("api-key-hint");
  if (el) el.textContent = keySet ? t("저장됨 {0}", keyHint) : t("저장된 키 없음");
  const del = document.getElementById("api-key-delete");
  if (del) del.disabled = !keySet;
}

// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 현재 저장된
// 프리셋 기준으로 힌트를 주므로, 폼 프리셋 ≠ 저장 프리셋이면 "저장 후 확인"으로 안내한다.
/** 프리셋 변경 뒤 GET /api/config로 그 프리셋의 키 저장 여부를 다시 읽어 힌트를 맞춘다. */
async function refreshKeyHint() {
  const sel = document.getElementById("api-preset");
  try {
    const cfg = (await api.get("/api/config")).config;
    if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
    else document.getElementById("api-key-hint").textContent = t("키를 저장하면 이 서비스에 기억됩니다");
  } catch (_) { /* 힌트는 덤이다 */ }
}

/** [키 저장] — PUT /api/llm/api-key로 키를 즉시 저장하고 입력칸을 비운다(설정 적용과 무관). */
async function saveKey() {
  const preset = document.getElementById("api-preset").value;
  const input = document.getElementById("api-key");
  const key = input.value.trim();
  if (!key) { log(t("[API] 키가 비어 있습니다"), "log-warning"); return; }
  try {
    const r = await api.put("/api/llm/api-key", { preset, key });
    input.value = "";
    setKeyState(true, r.hint);
    log(t("[API] {0} 키 저장됨 ({1}) — 재시작 없이 다음 호출부터 적용", preset, r.hint ?? ""), "log-success");
  } catch (err) { log(t("[API] 키 저장 실패: {0}", tErr(err)), "log-error"); }
}

/** [삭제] — confirm 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. */
async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  if (!window.confirm(t("{0} 서비스의 저장된 API 키를 삭제할까요?", preset))) return;
  try {
    await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
    setKeyState(false, "");
    log(t("[API] {0} 키 삭제됨", preset), "log-success");
  } catch (err) { log(t("[API] 키 삭제 실패: {0}", tErr(err)), "log-error"); }
}

/** [연결 테스트] — POST /api/llm/test로 모델 목록을 받아 대화용 모델을 앞에 둔 드롭다운을 채운다. */
async function testConnection() {
  const status = document.getElementById("api-test-status");
  const btn = document.getElementById("api-test");
  btn.disabled = true;
  status.textContent = t("확인 중…");
  try {
    const r = await api.post("/api/llm/test", {
      preset: document.getElementById("api-preset").value,
      base_url: document.getElementById("api-base-url").value.trim(),
    });
    if (!r.ok) { status.textContent = t("실패: {0}", tMsg(r, "error")); return; }
    // 자동으로 첫 항목을 채우지 않는다 — datalist 자동완성은 "입력된 글자로 시작하는 항목"만 보여줘
    // 알파벳순 첫 모델(babbage-002)만 보이는 착시가 있었다(2026-09-10). 대신 드롭다운을 따로 둔다.
    const chat = chatLikeModels(r.models);
    const pick = document.getElementById("api-model-pick");
    pick.replaceChildren(
      optionEl("", chat.length ? t("— 대화용 모델 —") : t("— 모델 —"), true),
      ...chat.map((m) => optionEl(m, m)),
      ...(chat.length && chat.length < r.models.length ? [optionEl("", t("— 그 외(임베딩·음성·이미지 등) —"), true)] : []),
      ...r.models.filter((m) => !chat.includes(m)).map((m) => optionEl(m, m)));
    document.getElementById("api-model-pick-field").hidden = false;
    status.textContent = chat.length && chat.length < r.models.length
      ? t("연결됨 · 모델 {0}개 (대화용 {1}개)", r.models.length, chat.length)
      : t("연결됨 · 모델 {0}개", r.models.length);
  } catch (err) {
    status.textContent = t("실패: {0}", tErr(err));
  } finally {
    btn.disabled = false;
  }
}

/** option 요소 하나(textContent로 라벨을 넣는다). */
function optionEl(value, label, disabled = false) {
  const o = document.createElement("option");
  o.value = value;
  o.textContent = label;
  o.disabled = disabled;
  return o;
}

// 대화(chat completions)에 못 쓰는 모델을 뒤로 보낸다 — OpenAI /models는 임베딩·TTS·Whisper·이미지·
// 모더레이션·구형 completion 모델까지 전부 돌려준다. 이름 휴리스틱이라 완벽하진 않고, 뒤쪽 그룹도 고를 수는 있다.
const NON_CHAT_HINTS = ["embedding", "tts", "whisper", "transcribe", "dall-e", "image", "moderation",
                        "babbage", "davinci", "audio", "realtime", "search", "similarity", "edit",
                        "codex", "computer-use", "sora", "veo", "imagen", "aqa", "guard"];
/** 이름 휴리스틱(NON_CHAT_HINTS)으로 대화용으로 보이는 모델만 남긴다. */
function chatLikeModels(models) {
  return models.filter((m) => { const l = m.toLowerCase(); return !NON_CHAT_HINTS.some((h) => l.includes(h)); });
}

// ── 모듈 계약(llm.js가 호출) ─────────────────────────────────────────────────
/** 모듈 계약(llm.js applyConfig) — API 관련 저장 키를 폼에 반영한다(있는 키만). 프리셋은 목록 전이면 보류. */
export function apply(data) {
  /** data에 키가 실제 값으로 있는지(undefined·null 제외). */
  const has = (k) => data[k] !== undefined && data[k] !== null;
  if (has("API_PRESET")) {
    pendingPreset = String(data.API_PRESET);
    applyPendingPreset();          // 목록이 이미 있으면 즉시, 아니면 wire()가 목록을 받은 뒤 적용
  }
  if (has("API_BASE_URL")) document.getElementById("api-base-url").value = String(data.API_BASE_URL);
  if (has("API_MODEL")) document.getElementById("api-model").value = String(data.API_MODEL);
  if (has("API_CONTEXT_TOKENS")) document.getElementById("api-context").value = String(data.API_CONTEXT_TOKENS);
  for (const f of [...SAMPLING, ...PRICES, ...GUARDS]) {
    if (has(f.key)) document.getElementById(f.id).value = String(data[f.key]);
  }
  if (has("API_KEY_SET")) setKeyState(data.API_KEY_SET, data.API_KEY_HINT);
}

// 숫자 입력 하나를 읽는다 — 빈 칸·NaN·음수는 def로. 0은 0 그대로(가드의 0=무제한, 단가의 0=미설정).
/** 숫자 입력 하나를 parse로 읽어 0 이상 유한값이면 그대로, 아니면 def. */
function numberOr(id, def, parse) {
  const v = parse(document.getElementById(id).value);
  return Number.isFinite(v) && v >= 0 ? v : def;
}

/** 모듈 계약 — 프리셋·base_url·모델·컨텍스트·단가·가드 키를 모은다. 순수 읽기(폴링이 매초 부른다). */
export function collect() {
  const out = {
    API_PRESET: document.getElementById("api-preset").value,
    API_BASE_URL: document.getElementById("api-base-url").value.trim(),
    API_MODEL: document.getElementById("api-model").value.trim(),
    API_CONTEXT_TOKENS: parseInt(document.getElementById("api-context").value, 10) || 32000,
  };
  for (const p of PRICES) out[p.key] = numberOr(p.id, 0, parseFloat);
  for (const g of GUARDS) out[g.key] = numberOr(g.id, g.def, (s) => parseInt(s, 10));
  return out;
}

/** 폼의 모델 ID(앞뒤 공백 제거) — 비어 있으면 main.js가 첫 API 전환을 저장 없이 안내로 돌린다(보고서 U6). 순수 읽기. */
export function modelId() {
  const el = document.getElementById("api-model");
  return el ? el.value.trim() : "";
}

/** 첫 API 전환 안내 카드(#api-setup-note)를 보이거나 숨긴다 — main.js(첫 전환)·llm.js(로컬로 돌아감·저장 성공)가 부른다. */
export function showSetupNote(show) {
  const el = document.getElementById("api-setup-note");
  if (el) el.hidden = !show;
}

/**
 * 저장 결과(llm.js onSaved가 넘긴다) 중 "API 설정: …" 거부 사유를 연결 카드 아래 한 줄(#api-save-note)에 보인다 — base_url 등
 * 어느 칸이 막혔는지 그 자리에서 보이게(S3 후속 — 내부망 이름이 거부되면 서버 사유에 "IP 주소로 입력" 힌트가 있다).
 * 성공이면 줄을 지운다. 사유는 서버 템플릿(error_i18n)으로 번역한다.
 */
export function showSaveProblems(result) {
  const el = document.getElementById("api-save-note");
  if (!el) return;
  const r = result || {};
  const items = r.ok ? [] : (Array.isArray(r.error_i18n) ? r.error_i18n : []);
  const lines = items.filter((m) => m && typeof m.tpl === "string" && m.tpl.startsWith("API 설정")) // loc-ignore — 서버 템플릿 접두어 비교
    .map((m) => tMeta(m));
  el.textContent = lines.join(" / ");
}

/** [기본값으로] — 생성 파라미터 네 칸을 기본값으로 되돌리고 사유 줄을 다시 그린다. 저장은 [설정 적용]이 한다. */
function resetSamplingDefaults() {
  for (const f of SAMPLING) {
    const input = document.getElementById(f.id);
    input.value = String(f.def);
    renderReason(f, input, document.getElementById(`${f.id}-reason`), undefined);
  }
  dirty.recheck();
  log(t("생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"), "log-success");
}

// 샘플링 4종은 로컬 화면과 같은 DB 컬럼을 쓴다 — 어느 화면이 보이느냐로 어느 값을 보낼지 정한다(llm.js).
/** API 화면의 샘플링 4종 값을 모은다(빈 칸은 기본값). */
export function collectSampling() {
  const out = {};
  for (const f of SAMPLING) {
    const v = parseFloat(document.getElementById(f.id).value);
    out[f.key] = Number.isFinite(v) ? v : f.def;
  }
  return out;
}
