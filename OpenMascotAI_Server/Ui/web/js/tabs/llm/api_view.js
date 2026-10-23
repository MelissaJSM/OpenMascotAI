// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/api_view.js
// 대화 모델 탭의 외부 서비스(API) 화면(스펙 2026-09-10 §7-2, 기본/고급은 스펙 2026-10-13 control-panel-ui §4-1).
//   · 기본 화면은 '외부 서비스' 카드 하나 — 서비스·키 받는 곳 링크·API 키(칸과 [삭제])·[연결 확인](결과는 서버의 쉬운 사유,
//     원문은 '▸ 자세히')·모델 고르기(연결 확인으로 받은 목록, 대화용이 앞 — 모델 이름은 서비스가 준 값이라 data-user-text)·요금 안내.
//     주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스는 주소가 꼭 있어야 해서 그때는 기본 화면에도 보인다(syncAddressLevel).
//   · 고급 화면('고급 설정 보기')에 '외부 서비스 세부'(모델 ID 직접 입력·컨텍스트 크기·서비스별 안내)·단가·리얼톡 비용 가드·생성
//     파라미터 카드. 칸마다 levels.js settingAttrs로 설정 키 표시를 단다(숨긴 값 알림·칸까지 옮기기).
//   · 맨 위 안내 카드(#api-setup-note)는 모델 없이 처음 외부 서비스로 바꿀 때만 보인다(보고서 U6 — main.js가 켜고 llm.js가 끈다).
//   · API 키는 [설정 적용] 때 다른 설정과 함께 저장한다(스펙 2026-10-13 control-panel-ui §5-2 — 예전 [키 저장]은 없앴다): 키 칸에 글이
//     있으면 collect()가 API_KEY로 내어 미적용 표시(dirty.js — 탭 점, [설정 적용] "변경 있음 (재시작 없음)")가 켜지고, 서버(PUT /api/config)가
//     지금 저장하는 서비스의 키 자리에 쓴다. 저장되면 보낸 키 그대로인 칸만 비우고 힌트(끝 4자)를 단다(keySaved). 키는 페이지로 되돌아오지
//     않는다 — 응답·GET은 힌트뿐. [삭제]만 즉시(DELETE /api/llm/api-key — 패널 안 창 deleteKeyDialog로 먼저 묻고, 같은 키를 함께 쓰는
//     서비스(key_preset)도 이름을 댄다. 묻고 지우는 동안 [삭제]는 바쁨 — 두 번째 누름은 무시). 답을 기다리는 사이 서비스를 바꿨으면 그 답은
//     지금 서비스의 키 상태에 달지 않는다(stillPreset). 서비스를 바꿔도 칸의 글은 두고, [설정 적용] 때 그때의 서비스 자리에 저장된다(예전
//     [키 저장]도 누른 때의 서비스에 저장했다) — 그 서비스에 있던 키를 바꾸므로 결과 줄이 서비스 이름과 끝 4자를 말한다(keySavedText).
//   · 연결 확인(POST /api/llm/test)은 폼의 프리셋·base_url과 키 칸에 넣은 키(없으면 저장된 키)로 GET /models — 넣은 키는 저장하지 않는다
//     (저장은 [설정 적용]). 서비스나 주소·키 칸의 글을 바꾸면 앞 확인의 결과(결과 줄·
//     '▸ 자세히'·모델 목록)를 지우고 아직 안 온 답은 요청 번호로 알아봐 버린다(resetCheck·testSeq) — 앞 서비스의 모델이 새 서비스 것처럼
//     고르기 칸에 남아 저장되지 않게. 사용자 정의 서비스는 주소 칸이 기본 화면에 있어서 서버 실패 문장의 '고급 설정 보기를 켜고' 안내
//     대신 웹 문장(CUSTOM_FAILURES)을 보이고, 서버 문장은 '▸ 자세히'에 둔다. 확인하는 동안 [연결 확인]은 disabled가 아니라 바쁨(공용
//     busy.js — 누른 키보드 사용자의 포커스가 남는다, 바쁜 동안의 누름은 무시).
//   · 프리셋을 바꾸면 base_url 입력을 비운다(빈 값 = 그 서비스 기본 주소 — 안내 글은 서비스의 기본 주소, 사용자 정의는 예시) — 옛 주소에
//     새 서비스의 키가 실리지 않게.
//   · collect()는 순수 함수(폴링이 매초 부른다) — 네트워크·DOM 변경 없음.
//   · 숫자 칸(보고서 U7) — 범위는 서버 검증(config_service.NUMBER_RULES)과 같다. 칸 정의는 numFields()로 llm.js에 넘겨 같은
//     검사·사유 줄(num_field.js)을 쓴다. 생성 파라미터 카드에 [기본값으로].
//   · 저장 거부 사유 중 "API 설정: …"(base_url 등)은 '외부 서비스' 카드 아래 한 줄(#api-save-note)로도 보인다 — 내부망 이름이
//     공인 주소로도 풀려 http://가 거부되면 서버 사유에 "IP 주소로 입력" 힌트가 들어 있다(S3 후속).
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 '재시작 없음' 표시를 단다(보고서 F17).
// EN: External-service (API) view of the chat-model tab — basic: one card with service, key page link, API key, connection check
//     (plain reason + Details), model pick and a pricing note (the address field joins it for the custom service); advanced:
//     service details (manual model ID, context size), prices, RealTalk cost guards and sampling cards with a reset button.
//     Changing the service, address or key text clears the last connection check and drops an answer that arrives late (request
//     counter). The API key field is saved by Apply with the other settings (collect() sends API_KEY while the field holds text; the
//     server answers with a masked hint only, and the result line names the service it was saved for) and the connection check uses
//     the typed key, else the saved one; Delete is immediate after
//     a dialog, and its late answer leaves a newly chosen service's key state alone. While checking,
//     the button is marked busy (shared busy.js — aria-disabled, never disabled, so keyboard focus stays) and presses are ignored.
//     llm.js embeds html() and calls wire/apply/collect/collectSampling/numFields/showSaveProblems.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { confirmDialog } from "../../dialog.js";
import { isBusy, setBusy } from "../../busy.js";
import * as dirty from "../../dirty.js";
import { fillMore, moreHtml } from "../../details.js";
import { settingAttrs } from "../../levels.js";
import { notify } from "../../notice.js";
import { renderReason } from "../../num_field.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMeta, tMsg } from "../../i18n.js";

let presets = [];          // /api/llm/presets
let pendingPreset = null;  // 프리셋 목록이 오기 전에 applyConfig가 준 값 — 목록이 오면 적용(model_select와 같은 보류 패턴)
let keySet = false;        // 현재 프리셋에 키가 저장돼 있는가(/api/config의 API_KEY_SET)
let keyHint = "";
let modelList = [];        // 마지막 [연결 확인]이 받은 모델 목록(없으면 빈 목록) — 기본 화면 모델 고르기
let testSeq = 0;           // [연결 확인] 요청 번호 — 서비스·주소를 바꾸면 올려(resetCheck) 늦게 온 앞 요청의 답을 버린다(testConnection)

// 서비스별 API 키를 받는 곳(새 창) — '사용자 정의'는 없다(링크를 숨긴다)
const KEY_PAGES = {
  openai: "https://platform.openai.com/api-keys",
  openai_responses: "https://platform.openai.com/api-keys",
  anthropic: "https://platform.claude.com/settings/keys",
  gemini: "https://aistudio.google.com/apikey",
  xai: "https://console.x.ai",
  openrouter: "https://openrouter.ai/settings/keys",
};
// 기본 화면 모델 고르기 안내 항목(웹 계약 테스트가 금지어를 본다) — 연결 확인 전·고르기 전
const PICK_AFTER_TEST = "[연결 확인]을 누르면 고를 수 있습니다"; // loc-key
const PICK_MODEL = "모델을 고르세요"; // loc-key
// 사용자 정의 서비스의 주소 칸 안내 글 — 기본 주소가 없는 서비스라 예시를 보인다(불러올 때·서비스를 바꿀 때 같은 글, renderAddressPlaceholder)
const CUSTOM_ADDRESS_EXAMPLE = "예: http://192.168.0.10:8000/v1"; // loc-key
// 사용자 정의 서비스의 연결 실패 문장 — 서버 문장 가운데 '고급 설정 보기'를 켜고 주소 칸을 보라고 안내하는 분류(address·network·
// bad_response)는, 주소 칸이 기본 화면에 있는 이 서비스에는 맞지 않는다. 그 분류만 이 문장으로 바꿔 보이고 서버 문장은 '▸ 자세히'로
// 옮긴다. 서버 문장에서 안내가 붙은 분류와 같은 목록이어야 한다(웹 계약 테스트가 대조한다).
const CUSTOM_FAILURES = {
  address: "외부 서비스 주소가 올바르지 않습니다 — 주소 칸을 확인하세요", // loc-key
  network: "서비스에 연결하지 못했습니다 — 주소 칸이 맞는지, 그 서비스가 켜져 있는지 확인하세요", // loc-key
  bad_response: "서비스가 알아볼 수 없는 답을 보냈습니다 — 주소 칸이 맞는지 확인하세요", // loc-key
};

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
// 리얼톡 비용 가드(3차 스펙 §2-3의 '관찰 비용 가드') — 리얼톡 LLM 호출만 제한한다. 0=무제한이 유효값이므로 `|| 기본값`을 쓰면 안 된다.
const GUARDS = [
  { key: "OBSERVE_API_CALLS_PER_HOUR", id: "api-observe-calls", label: "시간당 리얼톡 호출 상한(0=무제한)", min: 0, step: 1, def: 20, int: true }, // loc-key
  { key: "API_DAILY_TOKEN_BUDGET", id: "api-daily-budget", label: "하루 토큰 예산(0=무제한)", min: 0, step: 1000, def: 0, int: true }, // loc-key
];

/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 숫자 입력 필드 HTML — 칸 묶음(설정 키 표시 settingAttrs)·label(for)·input(data-num = 설정 키, 상한이 없으면 max 생략)·사유 줄
 *  (보고서 U7·U14). width는 칸 폭(px). */
function numField(f, width = 96) {
  return `<div class="field" ${settingAttrs(f.key)}><label for="${f.id}">${t(f.label)}</label>` +
    `<input type="number" id="${f.id}" data-num="${f.key}" min="${f.min}"` +
    (f.max !== undefined ? ` max="${f.max}"` : "") +
    ` step="${f.step || 0.001}" style="width:${width}px" value="${f.def}" aria-describedby="${f.id}-reason">` +
    `<span class="num-reason" id="${f.id}-reason"></span></div>`;
}

/** llm.js가 검사·사유 표시에 쓰는 칸 정의 목록 — 샘플링 4종·컨텍스트 크기·단가 3종·가드 2종(el = 요소 id, view = "api"). */
export function numFields() {
  return [...SAMPLING, CONTEXT, ...PRICES, ...GUARDS].map((f) => ({ ...f, el: f.id, view: "api" }));
}

/** 외부 서비스 화면 HTML — 첫 전환 안내 카드 + 기본 '외부 서비스' 카드 + 고급 카드 넷. llm.js가 #llm-api-view 안에 넣는다. */
export function html() {
  return `
    <div class="card notice" id="api-setup-note" hidden>
      <h3>${t("외부 서비스로 바꾸는 중")}</h3>
      <div>${t("서비스를 고르고 API 키를 넣은 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.")}</div>
      <div class="muted">${t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.")} ${t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.")}</div>
      <div class="muted">${t("그만두려면 이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르세요.")}</div>
    </div>
    <div class="card" id="api-service-card">
      <div class="row card-head"><h3>${t("외부 서비스", { ctx: "카드 제목" })}</h3>
        <span class="muted">${t("그래픽카드 메모리가 부족할 때 외부 서비스를 빌려 대화합니다")}</span></div>
      <div class="row">
        <div class="field" ${settingAttrs("API_PRESET")}><label for="api-preset">${t("서비스")}</label><select id="api-preset"></select></div>
        <a id="api-key-page" class="docs-inline" target="_blank" rel="noopener" hidden>${t("키 받는 곳 ↗")}</a>
      </div>
      <div class="row" id="api-base-url-field" ${settingAttrs("API_BASE_URL")}>
        <div class="field grow"><label for="api-base-url">${t("주소")}</label>
          <input type="text" id="api-base-url" class="grow"></div>
      </div>
      <div class="row">
        <div class="field grow"><label for="api-key">${t("API 키")}</label>
          <input type="password" id="api-key" class="grow" autocomplete="new-password" aria-describedby="api-key-hint"
                 placeholder="${t("키를 넣으면 [설정 적용] 때 저장됩니다")}"></div>
        <button id="api-key-delete">${t("삭제")}</button>
        <span id="api-key-hint" class="muted"></span>
      </div>
      <div class="row">
        <button id="api-test">${t("연결 확인")}</button>
        <span id="api-test-status" class="muted" role="status"></span>
      </div>
      ${moreHtml("api-test-more")}
      <div class="row">
        <div class="field grow" ${settingAttrs("API_MODEL")}><label for="api-model-pick">${t("모델")}</label>
          <select id="api-model-pick" class="grow" data-user-text></select></div>
      </div>
      <div class="card-note">${t("자비스 모드까지 쓰려면 Claude Haiku 4.5·GPT-4.1 mini 정도 이상의 모델을 권합니다.")}</div>
      <div class="card-note">${t("쓴 만큼 요금이 나갑니다 — 홈에서 오늘·이번 달 사용량을 볼 수 있습니다.")}</div>
      <div class="num-reason bad" id="api-save-note" role="alert"></div>
    </div>
    <div class="card" id="api-detail-card" data-level="advanced">
      <h3>${t("외부 서비스 세부")}</h3>
      <div class="row">
        <div class="field grow"><label for="api-model">${t("모델 ID 직접 입력")}</label>
          <input type="text" id="api-model" class="grow" placeholder="${t("목록에 없는 모델은 ID를 직접 넣으세요")}"></div>
        <div class="field" ${settingAttrs("API_CONTEXT_TOKENS")}><label for="api-context">${t("컨텍스트 크기")}</label>
          <input type="number" id="api-context" data-num="API_CONTEXT_TOKENS" min="1024" max="2000000" step="1024" style="width:110px"
                 value="32000" aria-describedby="api-context-reason"><span class="field-unit">${t("토큰")}</span>
          <span class="num-reason" id="api-context-reason"></span></div>
      </div>
      <div class="muted">${t("컨텍스트 크기의 70%가 대화 히스토리 예산입니다. 클수록 요청당 토큰(비용)이 늘어납니다.")}</div>
      <div class="muted" id="api-preset-note"></div>
    </div>
    <div class="card" data-level="advanced">
      <h3 data-apply-keys="API_PRICE_INPUT API_PRICE_OUTPUT API_PRICE_CACHE">${t("단가(선택)")}</h3>
      <div class="row">${PRICES.map((p) => numField(p)).join("")}</div>
      <div class="muted">${t("현재 모델의 1M 토큰당 USD. 모델을 바꾸면 다시 입력하세요. 비어 있으면 사용량 카드에 토큰만 표시됩니다.")}</div>
    </div>
    <div class="card" data-level="advanced">
      <h3>${t("리얼톡 비용 가드")}</h3>
      <div class="row">${GUARDS.map((g) => numField(g, 110)).join("")}</div>
      <div class="muted">${t("리얼톡의 LLM 호출만 제한합니다. 넘으면 리얼톡만 멈추고 채팅·자비스는 계속됩니다. 설정 적용 후 반영.")}</div>
    </div>
    <div class="card" data-level="advanced">
      <div class="row card-head"><h3>${t("생성 파라미터")}</h3><span class="spacer"></span>
        <button id="api-sampling-defaults" title="${t("생성 파라미터 네 칸을 기본값으로 되돌립니다. [설정 적용]을 눌러야 저장됩니다.")}">${t("기본값으로")}</button></div>
      <div class="row">${SAMPLING.map((f) => numField(f)).join("")}</div>
      <div class="muted" id="api-sampling-note"></div>
    </div>`;
}

// 프리셋별 안내(2차 §7-2 최종 리뷰) — 고급 '외부 서비스 세부' 카드 끝(#api-preset-note)에 표시. wire()의 프리셋 change와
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
  // 모델 고르기·모델 ID 칸은 목록을 기다리지 않고 먼저 배선한다(설정 로드가 목록보다 먼저 올 수 있다)
  document.getElementById("api-model-pick").addEventListener("change", (e) => {
    if (!e.target.value) return;
    const model = document.getElementById("api-model");
    model.value = e.target.value;
    model.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
  });
  document.getElementById("api-model").addEventListener("input", renderModelPick);   // 직접 넣은 모델 ID도 고르기 칸에 보인다
  renderModelPick();
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(t("외부 서비스 목록을 불러오지 못했습니다: {0}", tErr(err)), "log-error"); presets = []; }
  const sel = document.getElementById("api-preset");
  sel.replaceChildren(...presets.map((p) => new Option(t(p.label), p.key)));   // 이름은 글로만(HTML로 읽지 않는다)
  // 목록이 늦게 왔다 — applyConfig가 보류해 둔 프리셋을 지금 적용하고, 사용자가 아직 아무것도
  // 안 건드렸으면 기준선을 다시 잡는다(목록 도착으로 collect() 값이 ""→"openai"로 바뀌어 dirty가 되면 안 된다)
  const wasClean = !dirty.isDirty();
  applyPendingPreset();
  if (wasClean) dirty.rebase();
  renderPresetNote();
  renderKeyPage();
  syncAddressLevel();
  sel.addEventListener("change", () => {
    // 프리셋을 바꾸면 base_url 입력을 비운다(보안 부록 S10) — 빈 값은 그 서비스의 기본 주소이고 회색 안내로 보인다.
    // 옛 서비스 주소에 새 서비스의 키가 실리지 않게 한다(서버도 저장·연결 확인에서 호스트를 대조한다).
    const baseUrl = document.getElementById("api-base-url");
    baseUrl.value = "";
    renderAddressPlaceholder();
    baseUrl.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
    // 프리셋별로 키가 따로 저장된다 — 힌트는 다음 /api/config 로드 때 정확해진다. 우선 비운다.
    setKeyState(false, "");
    refreshKeyHint();
    renderPresetNote();
    renderKeyPage();
    syncAddressLevel();
    resetCheck();                    // 앞 서비스의 [연결 확인] 결과·모델 목록·아직 안 온 답은 쓸 수 없다 — [연결 확인]을 다시
  });
  document.getElementById("api-base-url").addEventListener("input", resetCheck);   // 주소를 고쳐도 앞 주소로 확인한 결과는 맞지 않는다
  document.getElementById("api-key").addEventListener("input", resetCheck);        // 키를 고쳐도 — 앞 확인은 다른 키(또는 저장된 키)로 했다
  document.getElementById("api-key-delete").addEventListener("click", deleteKey);
  document.getElementById("api-test").addEventListener("click", testConnection);
  document.getElementById("api-sampling-defaults").addEventListener("click", resetSamplingDefaults);
  renderAddressPlaceholder();
}

/** 프리셋 키의 기본 base_url(없으면 빈 문자열). */
function presetUrl(key) {
  const p = presets.find((x) => x.key === key);
  return p ? p.base_url : "";
}

/**
 * 주소 칸의 안내 글(placeholder)을 지금 서비스에 맞춘다 — 기본 주소가 있는 서비스는 그 주소(비워 두면 쓰이는 값), 기본 주소가 없는
 * 사용자 정의 서비스는 예시(CUSTOM_ADDRESS_EXAMPLE). 불러올 때·서비스를 바꿀 때 모두 이 한 곳에서 맞춘다.
 */
function renderAddressPlaceholder() {
  const sel = document.getElementById("api-preset");
  const input = document.getElementById("api-base-url");
  if (!sel || !input) return;
  input.placeholder = presetUrl(sel.value) || t(CUSTOM_ADDRESS_EXAMPLE);
}

/** 프리셋 키 → 화면 이름(목록이 없으면 키 그대로). */
function presetName(key) {
  const p = presets.find((x) => x.key === key);
  return p ? t(p.label) : key;
}

/** '키 받는 곳 ↗' 링크를 지금 서비스의 키 페이지로 맞춘다 — 사용자 정의(없음)면 숨긴다. */
function renderKeyPage() {
  const link = document.getElementById("api-key-page");
  const sel = document.getElementById("api-preset");
  if (!link || !sel) return;
  const url = KEY_PAGES[sel.value] || "";
  link.hidden = !url;
  if (url) link.href = url;
}

/**
 * 주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스는 주소가 꼭 있어야 한다 — 그때만 기본 화면에도 보인다(칸 묶음의 data-level을
 * 뗀다, 다른 서비스로 바꾸면 다시 고급). 숨긴 값 알림이 다시 세도록 oma:levels-changed를 쏜다.
 */
function syncAddressLevel() {
  const field = document.getElementById("api-base-url-field");
  const sel = document.getElementById("api-preset");
  if (!field || !sel) return;
  if (sel.value === "custom") field.removeAttribute("data-level");
  else field.setAttribute("data-level", "advanced");
  window.dispatchEvent(new CustomEvent("oma:levels-changed"));
}

/**
 * 기본 화면 모델 고르기(#api-model-pick)를 다시 그린다 — [연결 확인] 전에는 지금 모델 하나(없으면 안내 항목), 그 뒤에는 받은 목록
 * (대화용을 앞에). 지금 모델(고급 '모델 ID 직접 입력' 칸 — 저장되는 값)이 목록에 없으면 맨 앞에 더한다. 모델 이름은 textContent로만.
 */
function renderModelPick() {
  const pick = document.getElementById("api-model-pick");
  if (!pick) return;
  const current = modelId();
  const chat = chatLikeModels(modelList);
  const rest = modelList.filter((m) => !chat.includes(m));
  const opts = [];
  if (!modelList.length) {
    opts.push(current ? optionEl(current, current) : optionEl("", t(PICK_AFTER_TEST), true));
  } else {
    if (!current) opts.push(optionEl("", t(PICK_MODEL), true));
    else if (!modelList.includes(current)) opts.push(optionEl(current, current));
    opts.push(optionEl("", chat.length ? t("— 대화용 모델 —") : t("— 모델 —"), true), ...chat.map((m) => optionEl(m, m)));
    if (chat.length && rest.length) opts.push(optionEl("", t("— 그 외(대화용이 아닌 모델) —"), true));
    opts.push(...rest.map((m) => optionEl(m, m)));
  }
  pick.replaceChildren(...opts);
  pick.value = current;
}

/**
 * [연결 확인] 결과를 지운다 — 결과 줄·'▸ 자세히'·받은 모델 목록을 비우고(고르기 칸은 지금 모델 하나로), 아직 안 온 앞 요청의 답은
 * 요청 번호를 올려 버리게 하고(testConnection이 번호를 비교한다), 기다리느라 바쁨이던 [연결 확인]을 푼다. 서비스나 주소·키 칸의 글을
 * 바꾼 뒤에는 앞 확인의 결과가 지금 것처럼 남아 있으면 안 된다 — 다른 서비스(다른 키)로 받은 모델이 고르기 칸에 떠서 저장될 수 있다.
 */
function resetCheck() {
  testSeq += 1;
  modelList = [];
  const status = document.getElementById("api-test-status");
  if (status) {
    status.className = "muted";
    status.textContent = "";
  }
  fillMore("api-test-more", []);
  const btn = document.getElementById("api-test");
  setBusy(btn, false);
  renderModelPick();
}

// 보류된 프리셋을 드롭다운에 반영한다 — 해당 option이 있을 때만(목록 전이면 그대로 보류).
/** 보류된 프리셋 값을 드롭다운에 반영한다(해당 option이 있을 때만). 서비스가 실제로 바뀌면 앞 [연결 확인] 결과를 지운다. */
function applyPendingPreset() {
  if (pendingPreset === null) return;
  const sel = document.getElementById("api-preset");
  if (!sel || !Array.from(sel.options).some((o) => o.value === pendingPreset)) return;
  const changed = sel.value !== pendingPreset;
  sel.value = pendingPreset;
  renderAddressPlaceholder();
  pendingPreset = null;
  renderPresetNote();
  renderKeyPage();
  syncAddressLevel();
  if (changed) resetCheck();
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

// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 서비스마다 저장된 키의 힌트(API_KEY_HINTS — 계획 8)를
// 주므로 아직 저장하지 않은 서비스를 골라도 그 서비스의 키 유무·[삭제]가 맞다. 그 표가 없는 옛 서버면 저장된 서비스만 알고, 다른 서비스는
// "저장 후 확인"으로 안내한다. 답을 기다리는 사이 또 바꿨으면 답이 온 때의 서비스로 고른다(같은 응답에 모든 서비스가 있다).
/** 프리셋 변경 뒤 GET /api/config로 지금 고른 프리셋의 키 저장 여부를 다시 읽어 힌트·[삭제]를 맞춘다. */
async function refreshKeyHint() {
  const sel = document.getElementById("api-preset");
  try {
    const cfg = (await api.get("/api/config")).config;
    const hints = cfg.API_KEY_HINTS;
    if (hints && typeof hints === "object" && Object.prototype.hasOwnProperty.call(hints, sel.value)) {
      setKeyState(Boolean(hints[sel.value]), hints[sel.value]);
    } else if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
    else document.getElementById("api-key-hint").textContent = t("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다");
  } catch (_) { /* 힌트는 덤이다 */ }
}

/** 키 저장·삭제를 보낸 서비스(preset)가 아직 지금 서비스인가 — 답을 기다리는 사이 서비스를 바꿨으면 그 답(저장됨 힌트·[삭제] 활성)은
 *  앞 서비스의 것이라 지금 서비스의 키 칸에 달면 안 된다(서비스를 바꿀 때 힌트는 이미 새 서비스 기준으로 다시 읽었다 — refreshKeyHint).
 *  [연결 확인]의 요청 번호(testSeq)와 같은 목적이고, 보낸 서비스를 기억해 비교한다 — 바꿨다가 같은 서비스로 돌아왔으면 그 답이 맞다. */
function stillPreset(preset) {
  return document.getElementById("api-preset").value === preset;
}

/** 키 칸에 넣은 글(앞뒤 빈칸 뺌, 없으면 "") — [설정 적용]이 API_KEY로 함께 보내고(collect), [연결 확인]이 그 키로 확인한다. 순수 읽기. */
function typedKey() {
  const input = document.getElementById("api-key");
  return input ? input.value.trim() : "";
}

/**
 * [설정 적용]이 끝난 뒤(llm.js onSaved — sent는 보낸 설정) — 서버가 키를 저장했으면(api_key_saved) 보낸 키 그대로인 칸만 비우고(기다리는 사이
 * 새로 넣은 글은 지우지 않는다 — 그 글은 미적용으로 남는다, dirty.js는 API 키를 기준선에 넣지 않는다) 힌트(끝 4자)를 단다. 보낸 서비스가 아직
 * 지금 서비스일 때만 힌트·[삭제]를 바꾼다(stillPreset). 키는 응답에 없다 — 힌트뿐. main.js는 이 뒤에 보낸 폼으로 기준선을 다시 잡는다.
 */
export function keySaved(result, sent) {
  if (!result || !result.ok || !result.api_key_saved || !sent || !sent.API_KEY) return;
  const input = document.getElementById("api-key");
  if (input && input.value.trim() === sent.API_KEY) input.value = "";
  if (stillPreset(sent.API_PRESET)) setKeyState(true, result.api_key_hint);
}

/**
 * [설정 적용]이 API 키를 저장했으면 결과 줄(main.js — 사이드바 알림·System 로그)에 붙일 한 줄 — 어느 서비스 자리에 저장했는지(보낸 서비스:
 * 키를 넣은 뒤 서비스를 바꿨으면 바꾼 서비스 — 그 서비스에 있던 키가 이것으로 바뀌었다)와 끝 4자(서버 힌트 — 키 칸 옆 '저장됨' 표시와 같은 글).
 * 저장하지 않았으면 "". 키는 응답에 없다 — 힌트뿐. 순수 읽기.
 */
export function keySavedText(result, sent) {
  if (!result || !result.ok || !result.api_key_saved || !sent || !sent.API_KEY) return "";
  return t("{0} API 키를 저장했습니다({1})", presetName(sent.API_PRESET), result.api_key_hint || "");
}

/** [삭제] — 창으로 물은 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태는
 *  건드리지 않는다(stillPreset). 키 칸에 넣은 글은 그대로 둔다([설정 적용] 때 저장된다). 묻는 창과 지우는 요청이 도는 동안 버튼은
 *  바쁨(busy.js) — 그동안의 누름(두 번 누르기·Enter)은 무시한다(창이 둘 뜨고 지우기가 두 번 가지 않게). 지워 [삭제]가 꺼지면(disabled —
 *  포커스가 다음 프레임에 body로 떨어진다) 포커스는 키 칸으로 — 답을 기다리는 사이 사용자가 다른 곳으로 옮겼으면(Tab으로 [연결 확인]·서비스
 *  고르기) 그대로 둔다. */
async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  const del = document.getElementById("api-key-delete");
  if (isBusy(del)) return;
  setBusy(del, true);
  try {
    if (!(await confirmDialog(deleteKeyDialog(preset)))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 서비스 고르기는 창이 막는다(바탕 inert). 답을 기다리는 사이 바꾼 서비스는 아래 stillPreset이 본다
    try {
      await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
      if (stillPreset(preset)) setKeyState(false, "");
      log(t("{0} 키를 지웠습니다", presetName(preset)), "log-success");
    } catch (err) { log(t("API 키를 지우지 못했습니다: {0}", tErr(err)), "log-error"); }
    const now = document.activeElement;     // 답을 받은 지금의 포커스 — 꺼진 [삭제]에 남았거나 body면 키 칸으로
    if (del.disabled && (now === del || now === document.body)) document.getElementById("api-key").focus();
  } finally {
    setBusy(del, false);
  }
}

/** 같은 키를 함께 쓰는 다른 서비스 이름들 — 서버 프리셋 표의 key_preset이 같은 것(예: 'OpenAI'와 'OpenAI (gpt-6 이상)'). 서버는 key_preset
 *  자리의 키를 지우므로 그 서비스들의 키도 함께 지워진다. 없으면 빈 목록. */
function sharedKeyNames(preset) {
  const keyOf = (p) => p.key_preset || p.key;
  const mine = presets.find((p) => p.key === preset);
  return mine ? presets.filter((p) => p.key !== preset && keyOf(p) === keyOf(mine)).map((p) => t(p.label)) : [];
}

/** [삭제] 창 — 지워지는 것(이 서비스의 저장된 키 — 같은 키를 쓰는 다른 서비스가 있으면 그 이름도)과 되돌릴 수 없다는 것, 그 키를 쓰는 서비스로
 *  대화하는 중이면 키를 다시 넣을 때까지 대화가 멈춘다는 것. */
function deleteKeyDialog(preset) {
  const shared = sharedKeyNames(preset);
  return {
    title: t("{0} API 키를 지울까요?", presetName(preset)),
    items: [t("저장된 키를 지웁니다 — 되돌릴 수 없고, 다시 쓰려면 키를 다시 넣어야 합니다."),
            shared.length > 0 && t("같은 키를 쓰는 {0}에서도 키가 지워집니다.", shared.join(", ")),
            shared.length > 0 ? t("이 키를 쓰는 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다.")
                              : t("이 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/**
 * [연결 확인] — POST /api/llm/test로 모델 목록을 받아 기본 화면 모델 고르기(대화용이 앞)를 채운다. 키 칸에 넣은 키가 있으면 그 키로
 * 확인한다(key — 아직 저장 전, 서버는 저장하지 않는다), 없으면 저장된 키로. 실패는 서버의 쉬운 사유
 * (error_code별 error — Core/manager/routes/llm_api.py)만 보이고 서비스 원문(tech)은 '▸ 자세히'에. 요청 자체가 실패하면 쉬운
 * 한 줄과 '▸ 자세히'의 사유. 사용자 정의 서비스는 서버 문장의 '고급 설정 보기' 안내가 맞지 않는 분류만 CUSTOM_FAILURES 문장으로
 * 보이고 서버 문장은 '▸ 자세히'에 둔다. 답을 기다리는 사이 서비스·주소를 바꿨으면(resetCheck가 요청 번호를 올렸다) 그 답은 버린다 —
 * 앞 서비스의 결과 줄·모델 목록이 새 서비스 것처럼 보이면 안 된다. 기다리는 동안 버튼은 disabled가 아니라 바쁨(공용 busy.js — aria-disabled +
 * .is-busy)이라 Enter로 누른 키보드 사용자의 포커스가 버튼에 남고, 바쁜 동안의 누름은 무시한다(5a 최종 검토).
 */
async function testConnection() {
  const status = document.getElementById("api-test-status");
  const btn = document.getElementById("api-test");
  if (isBusy(btn)) return;                 // 확인 중의 누름(Enter·Space 포함)은 무시한다 — 요청이 겹치지 않게
  const preset = document.getElementById("api-preset").value;
  const seq = ++testSeq;
  setBusy(btn, true);
  status.className = "muted";
  status.textContent = t("확인 중…");
  fillMore("api-test-more", []);
  try {
    const r = await api.post("/api/llm/test", {
      preset,
      base_url: document.getElementById("api-base-url").value.trim(),
      ...(typedKey() ? { key: typedKey() } : {}),
    });
    if (seq !== testSeq) return;          // 기다리는 사이 서비스·주소가 바뀌었다 — 이 답은 지금 화면의 것이 아니다
    if (!r.ok) {
      const customText = preset === "custom" ? CUSTOM_FAILURES[r.error_code] : undefined;
      status.className = "log-error";
      status.textContent = t("실패: {0}", customText ? t(customText) : tMsg(r, "error"));
      fillMore("api-test-more", customText ? [tMsg(r, "error"), tMsg(r, "tech")] : [tMsg(r, "tech")]);
      return;
    }
    // 자동으로 첫 항목을 고르지 않는다 — 고른 모델은 사용자가 정한다(목록에 지금 모델이 있으면 그대로 고른 채)
    modelList = Array.isArray(r.models) ? r.models : [];
    renderModelPick();
    const chat = chatLikeModels(modelList);
    status.textContent = chat.length && chat.length < modelList.length
      ? t("연결됨 · 모델 {0}개 (대화용 {1}개)", modelList.length, chat.length)
      : t("연결됨 · 모델 {0}개", modelList.length);
  } catch (err) {
    if (seq !== testSeq) return;
    status.className = "log-error";
    status.textContent = t("실패: {0}", err && err.network ? tErr(err) : t("연결 확인을 마치지 못했습니다"));
    fillMore("api-test-more", [tErr(err)]);
  } finally {
    if (seq === testSeq) setBusy(btn, false);      // 버려진 요청은 단추를 건드리지 않는다(resetCheck가 이미 풀었고, 새 요청이 바쁨으로 뒀을 수 있다)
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
  if (has("API_MODEL")) {
    document.getElementById("api-model").value = String(data.API_MODEL);
    renderModelPick();               // 기본 화면 모델 고르기도 저장된 모델로
  }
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

/** 모듈 계약 — 프리셋·base_url·모델·컨텍스트·단가·가드 키를 모은다. 키 칸에 글이 있으면 API_KEY도(스펙 2026-10-13 control-panel-ui §5-2 —
 *  [설정 적용] 때 함께 저장된다, 칸이 비면 키를 내지 않아 미적용 표시가 꺼진다). 순수 읽기(폴링이 매초 부른다). */
export function collect() {
  const out = {
    API_PRESET: document.getElementById("api-preset").value,
    API_BASE_URL: document.getElementById("api-base-url").value.trim(),
    API_MODEL: document.getElementById("api-model").value.trim(),
    API_CONTEXT_TOKENS: parseInt(document.getElementById("api-context").value, 10) || 32000,
  };
  if (typedKey()) out.API_KEY = typedKey();
  for (const p of PRICES) out[p.key] = numberOr(p.id, 0, parseFloat);
  for (const g of GUARDS) out[g.key] = numberOr(g.id, g.def, (s) => parseInt(s, 10));
  return out;
}

/** 폼의 모델 ID(앞뒤 공백 제거) — 비어 있으면 main.js가 첫 API 전환을 저장 없이 안내로 돌린다(보고서 U6). 순수 읽기. */
export function modelId() {
  const el = document.getElementById("api-model");
  return el ? el.value.trim() : "";
}

/** 외부 서비스의 모델을 고르지 않아 [설정 적용]이 막혔을 때(llm.js validateConfig) — 받은 목록이 있으면 모델 고르기 칸, 없으면 [연결 확인]을
 *  화면 가운데로 굴려 포커스를 준다(그 막힘의 다음 할 일). */
export function revealModelPick() {
  const target = document.getElementById(modelList.length ? "api-model-pick" : "api-test");
  if (!target) return;
  target.scrollIntoView({ block: "center" });
  target.focus();
}

/** 첫 API 전환 안내 카드(#api-setup-note)를 보이거나 숨긴다 — main.js(첫 전환)·llm.js(로컬로 돌아감·저장 성공)가 부른다. */
export function showSetupNote(show) {
  const el = document.getElementById("api-setup-note");
  if (el) el.hidden = !show;
}

/**
 * 저장 결과(llm.js onSaved가 넘긴다) 중 "API 설정: …" 거부 사유를 '외부 서비스' 카드 아래 한 줄(#api-save-note)에 보인다 — base_url 등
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
