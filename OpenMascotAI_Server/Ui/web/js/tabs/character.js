// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character.js
// 캐릭터 탭(스펙 2026-10-13 control-panel-ui §4-5) — 위에서부터 '이름' 카드(내 이름·캐릭터 이름 — 대화에 그대로 쓰인다, 내 성별·생년월일은
// '▸ 더 알려 주기'), '컨셉 재료' 카드(컨셉 글을 만드는 재료 CHARACTER_PROFILE — 성격·말투·나와의 관계·호칭·하지 말 것, 나머지는 '▸ 더 자세히
// 적기', [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래 '저장해 둔 캐릭터(프로필)'
// 카드(character/profiles.js — 보고서 F16).
//   · 로컬 모드 생성은 서버(Supervisor)의 프로세스가 하나도 떠 있지 않을 때만, API 모드는 서버 실행 여부와 무관(외부 서비스 1회 호출·요금)
//     — 버튼 활성·안내는 WS status로 따라간다(스펙 4차 §4-3). 서버가 켜져 있는지는 홈과 같은 공용 판정 service_state.serverBusy다(메인 생존·
//     켜는 중·다시 시작 중·메인 없이 남은 보조 서버 — 메인 생존(running)만 보지 않는다). 로컬 모드에서 서버가 켜져 있으면 "서버가 켜져
//     있으면 만들 수 없습니다" + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop). 램프로 알 수 없는 틈(오류 정리 중에 남은
//     프로세스)은 서버가 409 code "server_running"으로 거절한다 — 그 거절은 깨끗이 멈춘 상태 프레임(service_state.cleanStop)이나
//     [서버 잠시 멈추기]가 끝날 때까지 막아 둔다(켜는 중·메인만 내려간 다음 프레임이 곧바로 풀지 않는다). 서버를 켠 채 만들기는 2단계 — 스펙 §10.
//     막혀 있는 동안은 까닭과 순서 한 줄(#ch-generate-how), 이 화면에서 멈춘 뒤에는 다시 켜러 가는 [홈으로 가기](#ch-go-home — 2026-11-17 점검 PU-13)
//   · 진행 줄은 한 줄 — 단계 이름만(서버 이벤트의 같은 뜻 문구를 겹쳐 붙이지 않는다, 3b 후속). 결과는 요청 응답으로: 완료, 또는 서버의 쉬운
//     사유 + '▸ 자세히'(err.tech — 서버 원문). 진행·결과 줄은 role="status"
//   · 바쁜 버튼은 js/busy.js setBusy(포커스를 지킨다). 포커스를 든 버튼이 꺼지거나 숨으면 짝 버튼·글 상자로 옮긴다 — body로 떨어지지 않게
//   · 생성 결과는 컨셉 textarea에 채우기만 한다(저장은 왼쪽 아래 [설정 적용] 버튼)
//   · 컨셉 칸에 글이 있어도 묻지 않고 만든다 — 만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있어서다(보고서 U13 — 공통 설계 2026-10-13
//     user-centered-ui §6-2 "확인은 되돌릴 수 없는 동작에만", 계획 8에서 창을 없앴다). 덮었으면 완료 줄이 그 버튼을 말한다
//   · {characterName}/{userName} 변수 체계는 폐기 — 실명이 그대로 들어간다
//   · '컨셉 재료' 칸들은 관리 패널만 읽는다(CHARACTER_PROFILE) — 제목의 data-apply-keys로 main.js가 '재시작 없음' 표시를 단다(보고서 F17)
//   · 칸 묶음의 설정 키 표시(data-setting)는 levels.js settingAttrs가 단다 — 바로 가기(goto.js)가 그 칸을 찾는다. 이 탭의 설정 키는 모두
//     기본 화면이라 숨긴 값 알림(hidden_values.js)이 셀 고급 칸이 없다
// EN: Character tab — a "Names" card (your name and the character name, used in the chat as written; your gender and birthday
//     under a fold), a "Concept material" card (the fields the concept is generated from — main four visible, the rest under a
//     fold — plus the generate button; in local mode a running server blocks it and a "Pause the server" button stops it), the
//     "Character concept" card (the text the chat actually uses, one-shot undo) and the saved character profiles at the bottom.
//     Progress is one plain line, failures are the server's plain reason with the raw cause in a "Details" fold.
//     main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { fillMore, moreHtml } from "../details.js";
import * as dirty from "../dirty.js";
import { goLabel, goTab } from "../goto.js";
import { settingAttrs } from "../levels.js";
import { cleanStop, serverBusy } from "../service_state.js";
import { on } from "../ws.js";
import * as profiles from "./character/profiles.js";
import { t, tErr, tMsg } from "../i18n.js";

// 내 정보(설정 키 1:1). 라벨·성별 옵션은 원문 키(옵션 값은 저장값 그대로) — 그릴 때 t(). 내 이름은 '이름' 카드에, 성별·생년월일은 그 카드의
// '▸ 더 알려 주기' 안에(USER_MORE) 그린다. 이름 칸은 브라우저 자동 완성을 끈다(캐릭터 이름 칸과 같다 — 다른 곳에서 적은 이름이 끼어들지 않게)
const USER_FIELDS = [
  { key: "USER_NAME", id: "user-name", label: "내 이름", type: "text", placeholder: "캐릭터가 나를 부를 이름", autocomplete: "off" }, // loc-key
  { key: "USER_GENDER", id: "user-gender", label: "내 성별", type: "select", // loc-key
    options: ["", "남성", "여성"] }, // loc-key
  { key: "USER_BIRTH", id: "user-birth", label: "내 생년월일", type: "date" }, // loc-key
];
const USER_MORE = ["USER_GENDER", "USER_BIRTH"];

// 컨셉 재료(CHARACTER_PROFILE JSON 키 1:1 — 서버 concept_gen.FIELD_LABELS와 키·순서 동일). 카드에 보이는 칸은 MATERIAL_BASIC, 나머지는
// '▸ 더 자세히 적기' 안에 MATERIAL_MORE 순서로(스펙 §4-5). 화면 이름은 쉬운 말이고 키·저장 형식은 그대로다(first_person은 '1인칭' 대신
// '자기를 부르는 말' + 예시 안내 글 — 서버 생성 프롬프트의 라벨은 서버 몫)
const PROFILE_FIELDS = [
  { key: "gender", label: "성별", type: "select", options: ["", "남성", "여성"] }, // loc-key
  { key: "birth", label: "생년월일", type: "date" }, // loc-key
  // 빈 칸마다 예시(placeholder) — 무엇을 얼마나 적는지 칸 이름만으로는 알기 어려웠다(점검 PU-07). 특정 캐릭터가 아닌 흔한 예로 쓴다
  { key: "traits", label: "성격", type: "textarea", placeholder: "예: 밝고 장난기가 많다. 걱정이 많아 자주 챙겨 준다." }, // loc-key
  { key: "speech", label: "말투", type: "text", placeholder: "예: 반말, 짧고 다정하게" }, // loc-key
  { key: "relation", label: "나와의 관계·호칭", type: "text", placeholder: "예: 오랜 친구 — 나를 이름으로 부른다" }, // loc-key
  { key: "job", label: "직업·배경", type: "text", placeholder: "예: 대학생, 카페에서 일한다" }, // loc-key
  { key: "likes", label: "좋아하는 것", type: "text", placeholder: "예: 단 것, 산책, 고양이" }, // loc-key
  { key: "dislikes", label: "싫어하는 것", type: "text", placeholder: "예: 벌레, 매운 음식" }, // loc-key
  { key: "taboo", label: "하지 말 것", type: "text", placeholder: "예: 욕설, 너무 긴 설명" }, // loc-key
  { key: "first_person", label: "자기를 부르는 말", type: "text", placeholder: "예: 나, 저" }, // loc-key
];
const MATERIAL_BASIC = ["traits", "speech", "relation", "taboo"];
const MATERIAL_MORE = ["gender", "birth", "first_person", "job", "likes", "dislikes"];

// 진행 줄(원문 — 그릴 때 t()) — 서버 이벤트 concept_gen의 진행 단계마다 한 줄. 끝 단계(done·error)는 요청 응답이 알린다
const STAGE_TEXT = { loading: "대화 모델을 불러오는 중… 보통 수십 초 걸립니다", // loc-key
                     generating: "컨셉을 만드는 중…", // loc-key
                     api: "외부 서비스에 요청하는 중…" }; // loc-key
// [컨셉 만들기]를 누른 뒤 첫 단계 줄을 내기 전에 기다리는 시간 — 서버가 바로 거절하면(서버가 켜져 있음·만드는 중) 오지도 않을 "불러오는 중…"이
// 거절 줄 앞에 번쩍이지 않게(관리 패널 5c 후속, 계획 8). 그 사이 서버의 진행 프레임이 오면 그 줄이 먼저다
const FIRST_STAGE_DELAY_MS = 300;
const API_NOTE = "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다"; // loc-key
const SERVER_ON_NOTE = "서버가 켜져 있으면 만들 수 없습니다"; // loc-key

let serverOn = false;        // 마지막 상태 프레임이 서버가 켜져 있거나 켜지는 중이라 한다(service_state.serverBusy — 홈과 같은 판정) — 로컬 모드 생성 게이트
let refused = false;         // 서버가 409 server_running으로 거절했다(램프가 아직 못 본 프로세스) — 깨끗이 멈춘 프레임(cleanStop)이나 [서버 잠시 멈추기]가 끝날 때까지 막는다
let apiMode = false;         // WS status.provider_mode === "api" — API 모드는 서버 게이트 없이 요금 안내만(스펙 4차 §4-3)
let generating = false;      // [컨셉 만들기] 요청이 도는 중 — 진행 이벤트는 이때만 그린다(다른 창이 만든 것은 그 창이 알린다)
let pausedHere = false;      // 이 화면의 [서버 잠시 멈추기]로 서버를 멈췄다 — 다 만든 뒤 홈에서 다시 켜라고 덧붙인다
let previousConcept = null;  // 생성 결과로 덮기 직전의 컨셉 — [이전 글로 되돌리기] 한 번용(쓰면 null)
let lastGenerated = null;    // 마지막으로 만든 컨셉 — 글 상자가 아직 그 글이면(손대지 않았다) 다음 생성이 previousConcept를 덮지 않는다
let firstStageTimer = null;  // 첫 단계 줄을 낼 타이머(FIRST_STAGE_DELAY_MS) — 진행 프레임·응답이 먼저 오면 지운다

/** 필드 정의(f.type: select·textarea·text·date, f.placeholder — 입력 칸 안내 글 원문, f.autocomplete — 입력 칸 autocomplete 값)에 맞는
 *  입력 요소 HTML. id = idPrefix + (f.id 또는 f.key). */
function inputHtml(f, idPrefix) {
  const id = `${idPrefix}${f.id || f.key}`;
  if (f.type === "select")
    return `<select id="${id}">` +
      f.options.map((o) => `<option value="${o}">${o ? t(o) : t("선택 안 함")}</option>`).join("") +
      `</select>`;
  if (f.type === "textarea")
    return `<textarea id="${id}" class="grow" rows="4"${f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""}></textarea>`;
  return `<input type="${f.type}" id="${id}" class="grow"${f.autocomplete ? ` autocomplete="${f.autocomplete}"` : ""}` +
    `${f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""}>`;
}

/** 라벨 + 입력 요소 한 행의 HTML — label for로 칸과 묶는다(보고서 U14, 화면 읽기·라벨 클릭으로 칸 이동). 라벨은 160px 칸(.field-label —
 *  영어처럼 긴 이름은 그 안에서 줄을 바꿔 입력 칸이 줄마다 같은 자리에서 시작한다). attrs는 칸 묶음 표시(levels.js settingAttrs — 설정 키
 *  하나에 1:1인 칸만. 컨셉 재료 칸들은 한 키를 함께 저장해 바깥 묶음이 표시를 단다). */
function rowHtml(f, idPrefix, attrs = "") {
  const id = `${idPrefix}${f.id || f.key}`;
  return `<div class="row"${attrs ? ` ${attrs}` : ""}><label for="${id}" class="field-label">${t(f.label)}</label>` +
    `${inputHtml(f, idPrefix)}</div>`;
}

/** 내 정보 칸 한 행 — 설정 키 하나에 1:1이라 칸 표시를 단다. */
function userRowHtml(key) {
  const f = USER_FIELDS.find((x) => x.key === key);
  return rowHtml(f, "ch-", settingAttrs(f.key));
}

/** 컨셉 재료 칸 한 행(id는 cp-키). */
function materialRowHtml(key) {
  return rowHtml(PROFILE_FIELDS.find((x) => x.key === key), "cp-");
}

/** 오류 → 기본 화면 한 줄 — 서버의 쉬운 사유(detail·detail_i18n — 관리 서버에 닿지 못했으면 그 사유). 사유가 없는 응답(본문 없는 500 등)이면
 *  일반 문장 — "POST /api/… → 500" 같은 원문은 '▸ 자세히'로(techLines). */
function failureText(err) {
  return err && (err.detail || Array.isArray(err.detailI18n)) ? tErr(err)
    : t("컨셉을 만들지 못했습니다 — 잠시 뒤 다시 시도해 보세요");
}

/** 오류 → '▸ 자세히' 줄 — 서버 기술 원문(tech·tech_i18n — api.js가 옮긴다), 사유가 없는 응답이면 요청 원문(err.message). 빈 줄은 fillMore가 뺀다. */
function techLines(err) {
  if (!err) return [];
  const lines = [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")];
  if (!err.detail && !Array.isArray(err.detailI18n) && err.message) lines.push(err.message);
  return lines;
}

/** 탭 DOM을 조립하고 생성 버튼·[서버 잠시 멈추기]·ws status/concept_gen 이벤트를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-character").innerHTML = `
    <div class="card" id="ch-name-card">
      <h3>${t("이름", { ctx: "캐릭터 탭 카드" })}</h3>
      ${userRowHtml("USER_NAME")}
      <div class="row" ${settingAttrs("CHARACTER_NAME")}><label for="ch-name" class="field-label">${t("캐릭터 이름")}</label>
        <input type="text" id="ch-name" class="grow" autocomplete="off" placeholder="${t("캐릭터를 부를 이름")}"></div>
      <div class="card-note">${t("두 이름은 대화에 그대로 쓰입니다.")}</div>
      <details class="fold" id="ch-user-more"><summary>${t("더 알려 주기")}</summary>
        ${USER_MORE.map(userRowHtml).join("")}
      </details>
    </div>
    <div class="card" id="ch-material-card">
      <div class="row card-head"><h3 data-apply-keys="CHARACTER_PROFILE">${t("컨셉 재료")}</h3></div>
      <div class="row"><span class="muted">${t("이 카드의 칸은 컨셉 글을 만드는 재료입니다. 대화에는 바로 아래 '캐릭터 컨셉' 글이 쓰입니다. 빈 칸은 빼고 만듭니다.")}</span></div>
      <div ${settingAttrs("CHARACTER_PROFILE")}>
        ${MATERIAL_BASIC.map(materialRowHtml).join("")}
        <details class="fold" id="ch-material-more"><summary>${t("더 자세히 적기")}</summary>
          ${MATERIAL_MORE.map(materialRowHtml).join("")}
        </details>
      </div>
      <div class="row" id="ch-generate-row">
        <button id="ch-generate" class="accent">${t("컨셉 만들기")}</button>
        <span id="ch-generate-status" class="muted" role="status"></span>
        <button id="ch-stop-server" hidden>${t("서버 잠시 멈추기")}</button>
        <button id="ch-go-home" hidden>${goLabel("monitoring")}</button>
      </div>
      <div class="card-note" id="ch-generate-how" hidden>${t("이 컴퓨터로 대화할 때는 컨셉을 만드는 동안 대화 모델을 따로 불러와서 서버를 잠시 멈춰야 합니다. 순서: [서버 잠시 멈추기] → [컨셉 만들기] → 왼쪽 아래 [설정 적용] → 홈에서 [시작]. 서버를 켜기 전에 만들어 두면 멈추지 않아도 됩니다.")}</div>
      ${moreHtml("ch-generate-more")}
    </div>
    <div class="card" id="ch-concept-card">
      <div class="row card-head"><h3>${t("캐릭터 컨셉")}<span class="muted"> — ${t("대화에 실제로 쓰이는 설명 글")}</span></h3>
        <span class="spacer"></span>
        <button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button></div>
      <div class="row" ${settingAttrs("CHARACTER_CONCEPT")}><textarea id="ch-concept" class="grow" rows="10" aria-label="${t("캐릭터 컨셉")}"
        placeholder="${t("위 [컨셉 만들기]를 누르면 여기에 글이 채워집니다. 직접 적어도 됩니다 — 예: 밝고 장난기 많은 스무 살 대학생. 나를 오랜 친구로 대하고 반말로 짧고 다정하게 말한다.")}"></textarea></div>
      <div class="card-note">${t("직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다.")}</div>
    </div>
    ${profiles.cardHtml()}`;

  const btn = document.getElementById("ch-generate");
  const stopBtn = document.getElementById("ch-stop-server");
  // [홈으로 가기] — 이 화면에서 서버를 멈춘 뒤(pausedHere) 다시 켜러 가는 바로 가기(멈추기 → 만들기 → 적용 → 홈 [시작]의 마지막 걸음 —
  // 예전에는 글로만 "홈에서 [시작]을 누르세요"였다, 점검 PU-13). 서버가 다시 켜지면 숨는다(refreshGate)
  const homeBtn = document.getElementById("ch-go-home");
  homeBtn.addEventListener("click", () => goTab("monitoring"));
  const how = document.getElementById("ch-generate-how");
  const status = document.getElementById("ch-generate-status");
  const concept = document.getElementById("ch-concept");
  const undo = document.getElementById("ch-concept-undo");
  let gateSig = null;        // 마지막으로 안내 줄을 그린 게이트(막힘·외부 서비스) — 같은 게이트의 상태 프레임은 결과 줄을 덮지 않는다
  let sayTurn = 0;           // say 순번 — 비웠다가 다음 프레임에 다시 쓰는 사이 새 줄이 왔으면 옛 글을 다시 쓰지 않는다

  /** 진행·결과 한 줄 — css는 muted·log-success·log-error, tech(원문 줄 목록)는 '▸ 자세히'에(없으면 접기를 숨긴다). 같은 글은 다시 쓰지
   *  않는다 — role=status 줄을 같은 글로 다시 쓰면 화면 낭독기가 또 읽는다(홈 큰 문장의 setText와 같은 규칙). 다만 again이면(새로 누른
   *  [컨셉 만들기]의 결과) 같은 글이어도 비웠다가 다음 프레임에 다시 쓴다 — 다시 해도 같은 사유로 바로 실패하면 첫 단계 줄이 나오기 전이라
   *  줄이 그대로여서 화면 낭독기가 새 결과를 알리지 않았다(창 안 알림 줄 panel_window.js announce와 같은 꼴, 8단계 검토). */
  const say = (text, css = "muted", tech = [], again = false) => {
    const turn = ++sayTurn;
    status.className = css;
    fillMore("ch-generate-more", tech);
    if (status.textContent !== text) {
      status.textContent = text;
    } else if (again && text) {
      status.textContent = "";
      requestAnimationFrame(() => { if (turn === sayTurn) status.textContent = text; });
    }
  };

  // [이전 글로 되돌리기] — 생성 결과로 덮기 직전의 글을 한 번 되살린다(보고서 U13). 프로그램적 변경이라 dirty를 바로 다시 본다.
  // 누른 버튼이 숨으므로 포커스는 되돌린 글 상자로(body로 떨어지지 않게)
  undo.addEventListener("click", () => {
    if (previousConcept === null) return;
    concept.value = previousConcept;
    previousConcept = null;
    undo.hidden = true;
    concept.focus();
    dirty.recheck();
    say(t("이전 글로 되돌렸습니다"));
  });

  /** 버튼 둘과 안내 줄을 지금 모드·서버 상태로 맞춘다. 로컬 모드에서 서버가 켜져 있으면 [컨셉 만들기]를 끄고 [서버 잠시 멈추기]를 보인다 —
   *  만드는 중에는 바쁨 표시(setBusy)가 맡는다. 포커스를 든 버튼이 꺼지거나 숨으면 짝 버튼으로 옮긴다. 안내 줄은 게이트가 바뀔 때만 다시
   *  쓴다(같은 상태 프레임이 와도 방금 결과 줄을 지우지 않는다 — 화면 낭독기가 같은 글을 다시 읽지 않게). */
  const refreshGate = () => {
    const blocked = !apiMode && (serverOn || refused);
    const btnFocused = document.activeElement === btn;
    const stopFocused = document.activeElement === stopBtn;
    btn.disabled = blocked && !generating;
    stopBtn.hidden = !blocked || generating;
    if (btnFocused && btn.disabled) stopBtn.focus();
    else if (stopFocused && stopBtn.hidden) btn.focus();
    // 막혀 있는 동안은 까닭과 순서 한 줄, 이 화면에서 서버를 멈춘 동안은 [홈으로 가기](포커스를 든 채 숨으면 [컨셉 만들기]로)
    how.hidden = !blocked;
    const homeFocused = document.activeElement === homeBtn;
    homeBtn.hidden = !pausedHere || apiMode || blocked;
    if (homeFocused && homeBtn.hidden) btn.focus();
    const sig = `${blocked}|${apiMode}`;
    if (generating || sig === gateSig) return;
    gateSig = sig;
    if (blocked) say(t(SERVER_ON_NOTE));
    else if (apiMode) say(t(API_NOTE));
    else say("");
  };
  /** ws "status" 페이로드로 게이트를 갱신한다. 서버가 켜져 있는지는 홈과 같은 공용 판정(service_state.serverBusy — 메인 생존·켜는 중·다시 시작
   *  중·메인 없이 남은 보조 서버)이다. 409 거절(refused)은 깨끗이 멈춘 프레임(cleanStop)이 와야 풀린다 — 켜는 중·다시 시작 중·메인만 내려간
   *  프레임이나 오류 램프 프레임이 막을 풀면 서버가 또 거절한다. 서버가 다시 켜지면 '이 화면에서 멈춤' 표시를 거둔다. */
  const applyStatus = (payload) => {
    if (!payload) return;
    serverOn = serverBusy(payload);
    if (cleanStop(payload)) refused = false;
    apiMode = payload.provider_mode === "api";
    if (serverOn) pausedHere = false;
    refreshGate();
  };
  on("status", applyStatus);
  applyStatus(state && state.status);     // 첫 WS 프레임 전에도 맞도록 /api/state 스냅샷으로 먼저 세운다(ttsfilter와 같은 순서)

  // 진행 단계 — 이 화면이 요청한 동안만 한 줄로(서버 detail은 같은 뜻이라 붙이지 않는다). 끝 단계는 요청 응답이 알린다
  on("concept_gen", (p) => {
    if (!generating || !p || !Object.prototype.hasOwnProperty.call(STAGE_TEXT, p.stage)) return;
    clearTimeout(firstStageTimer);
    firstStageTimer = null;
    say(t(STAGE_TEXT[p.stage]));
  });

  // [서버 잠시 멈추기] — 홈 [중지]와 같은 요청(서버가 다 멈출 때까지 기다린다). 바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다
  stopBtn.addEventListener("click", async () => {
    if (isBusy(stopBtn)) return;
    setBusy(stopBtn, true);
    say(t("서버를 멈추는 중…"));
    try {
      await api.post("/api/server/stop");
      pausedHere = true;
      serverOn = false;          // 멈춤이 끝났다 — 상태 프레임을 기다리지 않고 [컨셉 만들기]를 연다(포커스도 그리로). 서버가 거절한 막힘도 푼다
      refused = false;
      refreshGate();
      say(t("서버를 멈췄습니다 — 이제 [컨셉 만들기]를 누를 수 있습니다. 다 만든 뒤 홈에서 [시작]을 누르세요"));
    } catch (err) {
      say(t("서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요"), "log-error", [tErr(err)]);
    } finally {
      setBusy(stopBtn, false);
    }
  });

  btn.addEventListener("click", async () => {
    if (generating || btn.disabled) return;     // 만드는 중의 누름(Enter·Space 포함)은 무시한다
    // 다듬어 둔 컨셉은 덮여도 잃지 않는다 — 만든 뒤 [이전 글로 되돌리기]가 한 번 되돌린다(아래 previousConcept, 그래서 묻지 않는다)
    generating = true;
    setBusy(btn, true);
    // 첫 줄은 첫 단계 이름이다(로컬은 모델 불러오기, 외부 서비스는 요청 — 서버의 첫 진행 프레임과 같은 글) — 곧 바뀔 임시 문구를 먼저
    // 내면 화면 낭독기가 두 번 읽는다. 같은 글은 say가 다시 쓰지 않는다. 바로 거절될 수 있어 잠깐 기다렸다가 낸다(FIRST_STAGE_DELAY_MS)
    firstStageTimer = setTimeout(() => {
      firstStageTimer = null;
      say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));
    }, FIRST_STAGE_DELAY_MS);
    try {
      const res = await api.post("/api/character/generate", {
        character_name: document.getElementById("ch-name").value,
        user_name: document.getElementById("ch-user-name").value,
        profile: collectProfile(),
      });
      // 덮기 직전 값을 기억한다(생성 중에 손본 글까지) — 비어 있었으면 되돌릴 것이 없다. 글 상자가 아직 지난번에 만든 글 그대로면(손대지 않고
      // 또 만들었다) 그 전에 기억한 글을 둔다 — 두 번 만들면 손으로 다듬은 글이 [이전 글로 되돌리기]로도 돌아오지 않았다(8단계 검토)
      if (lastGenerated === null || concept.value !== lastGenerated) previousConcept = concept.value.trim() ? concept.value : null;
      concept.value = res.concept;
      lastGenerated = concept.value;
      undo.hidden = previousConcept === null;
      dirty.recheck();
      const done = pausedHere && !apiMode
        ? t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장한 뒤 홈에서 [시작]을 누르세요")
        : t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요");
      // 있던 글을 덮었으면 되돌리는 길도 — 그 버튼은 지금 막 나타났다(묻지 않고 덮는 대신, 계획 8). 새로 누른 결과라 같은 글이어도 다시 알린다
      say(previousConcept === null ? done : `${done}. ${t("마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요")}`, "log-success", [], true);
    } catch (err) {
      if (err && err.code === "server_running") {
        refused = true;          // 램프가 아직 못 본 프로세스 — 서버 판정을 따른다. 깨끗이 멈춘 프레임(cleanStop)이나 [서버 잠시 멈추기]가 끝날 때까지 둔다
        gateSig = null;          // 아래 refreshGate가 "서버가 켜져 있으면 …" 줄과 [서버 잠시 멈추기]를 그린다
      } else {
        say(failureText(err), "log-error", techLines(err), true);    // 다시 해도 같은 사유면 같은 글 — 그래도 다시 알린다
      }
    } finally {
      clearTimeout(firstStageTimer);
      firstStageTimer = null;
      generating = false;
      setBusy(btn, false);
      refreshGate();
    }
  });
  refreshGate();
  profiles.init();            // '저장해 둔 캐릭터(프로필)' 카드(맨 아래) — 목록 첫 조회
}

/** 컨셉 재료 입력 10칸을 CHARACTER_PROFILE JSON 객체로 모은다. */
function collectProfile() {
  const out = {};
  for (const f of PROFILE_FIELDS) out[f.key] = document.getElementById(`cp-${f.key}`).value;
  return out;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
/** 모듈 계약 — 설정 로드 값(이름·컨셉·내 정보·컨셉 재료)을 폼에 반영한다(있는 키만). */
export function applyConfig(data) {
  if (!data) return;
  /** 값이 있을 때만 해당 input에 문자열로 넣는다. */
  const setVal = (id, v) => { if (v !== undefined && v !== null) document.getElementById(id).value = String(v); };
  setVal("ch-name", data.CHARACTER_NAME);
  setVal("ch-concept", data.CHARACTER_CONCEPT);
  for (const f of USER_FIELDS) setVal(`ch-${f.id}`, data[f.key]);
  const profile = data.CHARACTER_PROFILE;
  if (profile && typeof profile === "object")
    for (const f of PROFILE_FIELDS) setVal(`cp-${f.key}`, profile[f.key] ?? "");
  // 값이 든 접기는 펼친다 — 적어 둔 값(성별·생년월일·직업 등)이 닫힌 접기 안에 숨어 있으면 비어 있는 줄 안다(관리 패널 5c 후속, 계획 8).
  // 비어 있으면 닫힌 채(처음 쓰는 사람에게는 짧은 화면), 열린 접기를 닫지는 않는다
  for (const id of ["ch-user-more", "ch-material-more"]) openFoldWithValues(id);
}

/** 접기(details) 안 입력 칸에 값이 하나라도 있으면 펼친다 — 닫지는 않는다. */
function openFoldWithValues(id) {
  const fold = document.getElementById(id);
  if (fold && Array.from(fold.querySelectorAll("input, select, textarea")).some((el) => el.value !== "")) fold.open = true;
}

/** 모듈 계약 — 캐릭터 이름·컨셉·컨셉 재료 JSON과 내 정보 키를 모은다. 순수 읽기. */
export function collectConfig() {
  const out = {
    CHARACTER_NAME: document.getElementById("ch-name").value,
    CHARACTER_CONCEPT: document.getElementById("ch-concept").value,
    CHARACTER_PROFILE: collectProfile(),
  };
  for (const f of USER_FIELDS) out[f.key] = document.getElementById(`ch-${f.id}`).value;
  return out;
}
