// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character.js
// 캐릭터 탭(스펙 2026-10-13 control-panel-ui §4-5) — 위에서부터 '이름' 카드(내 이름·캐릭터 이름 — 대화에 그대로 쓰인다, 내 성별·생년월일은
// '▸ 더 알려 주기'), '컨셉 재료' 카드(컨셉 글을 만드는 재료 CHARACTER_PROFILE — 성격·말투·나와의 관계·호칭·하지 말 것, 나머지는 '▸ 더 자세히
// 적기', [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래 '저장해 둔 캐릭터(프로필)'
// 카드(character/profiles.js — 보고서 F16).
//   · 로컬 모드 생성은 서버(Supervisor) 정지 상태에서만, API 모드는 서버 실행 여부와 무관(외부 서비스 1회 호출·토큰 과금)
//     — 버튼 활성·안내는 WS status(running·provider_mode)로 따라간다(스펙 4차 §4-3)
//   · 생성 결과는 컨셉 textarea에 채우기만 한다(저장은 왼쪽 아래 [설정 적용] 버튼)
//   · 컨셉 칸이 비어 있지 않으면 덮기 전에 묻고, 생성 뒤에는 [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(보고서 U13)
//   · {characterName}/{userName} 변수 체계는 폐기 — 실명이 그대로 들어간다
//   · '컨셉 재료' 칸들은 관리 패널만 읽는다(CHARACTER_PROFILE) — 제목의 data-apply-keys로 main.js가 '재시작 없음' 표시를 단다(보고서 F17)
//   · 칸 묶음의 설정 키 표시(data-setting)는 levels.js settingAttrs가 단다 — 바로 가기(goto.js)가 그 칸을 찾는다. 이 탭의 설정 키는 모두
//     기본 화면이라 숨긴 값 알림(hidden_values.js)이 셀 고급 칸이 없다
// EN: Character tab — a "Names" card (your name and the character name, used in the chat as written; your gender and birthday
//     under a fold), a "Concept material" card (the fields the concept is generated from — main four visible, the rest under a
//     fold — plus the generate button), the "Character concept" card (the text the chat actually uses, one-shot undo) and the
//     saved character profiles at the bottom. main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills
//     the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import * as dirty from "../dirty.js";
import { settingAttrs } from "../levels.js";
import { on } from "../ws.js";
import * as profiles from "./character/profiles.js";
import { t, tErr, tMsg } from "../i18n.js";

// 내 정보(설정 키 1:1). 라벨·성별 옵션은 원문 키(옵션 값은 저장값 그대로) — 그릴 때 t(). 내 이름은 '이름' 카드에, 성별·생년월일은 그 카드의
// '▸ 더 알려 주기' 안에(USER_MORE) 그린다
const USER_FIELDS = [
  { key: "USER_NAME", id: "user-name", label: "내 이름", type: "text", placeholder: "캐릭터가 나를 부를 이름" }, // loc-key
  { key: "USER_GENDER", id: "user-gender", label: "내 성별", type: "select", // loc-key
    options: ["", "남성", "여성"] }, // loc-key
  { key: "USER_BIRTH", id: "user-birth", label: "내 생년월일", type: "date" }, // loc-key
];
const USER_MORE = ["USER_GENDER", "USER_BIRTH"];

// 컨셉 재료(CHARACTER_PROFILE JSON 키 1:1 — 서버 concept_gen.FIELD_LABELS와 키·순서 동일). 카드에 보이는 칸은 MATERIAL_BASIC, 나머지는
// '▸ 더 자세히 적기' 안에 MATERIAL_MORE 순서로(스펙 §4-5)
const PROFILE_FIELDS = [
  { key: "gender", label: "성별", type: "select", options: ["", "남성", "여성"] }, // loc-key
  { key: "birth", label: "생년월일", type: "date" }, // loc-key
  { key: "traits", label: "성격", type: "textarea" }, // loc-key
  { key: "speech", label: "말투", type: "text" }, // loc-key
  { key: "relation", label: "나와의 관계·호칭", type: "text" }, // loc-key
  { key: "job", label: "직업·배경", type: "text" }, // loc-key
  { key: "likes", label: "좋아하는 것", type: "text" }, // loc-key
  { key: "dislikes", label: "싫어하는 것", type: "text" }, // loc-key
  { key: "taboo", label: "하지 말 것", type: "text" }, // loc-key
  { key: "first_person", label: "1인칭", type: "text" }, // loc-key
];
const MATERIAL_BASIC = ["traits", "speech", "relation", "taboo"];
const MATERIAL_MORE = ["gender", "birth", "first_person", "job", "likes", "dislikes"];

let serverRunning = false;   // WS status.running — 생성 버튼 게이트 표시용
let apiMode = false;         // WS status.provider_mode === "api" — API 모드는 서버 게이트 없이 과금 안내만(스펙 4차 §4-3)
let previousConcept = null;  // 생성 결과로 덮기 직전의 컨셉 — [이전 글로 되돌리기] 한 번용(쓰면 null)

/** 필드 정의(f.type: select·textarea·text·date, f.placeholder — 입력 칸 안내 글 원문)에 맞는 입력 요소 HTML. id = idPrefix + (f.id 또는 f.key). */
function inputHtml(f, idPrefix) {
  const id = `${idPrefix}${f.id || f.key}`;
  if (f.type === "select")
    return `<select id="${id}">` +
      f.options.map((o) => `<option value="${o}">${o ? t(o) : t("선택 안 함")}</option>`).join("") +
      `</select>`;
  if (f.type === "textarea") return `<textarea id="${id}" class="grow" rows="4"></textarea>`;
  return `<input type="${f.type}" id="${id}" class="grow"${f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""}>`;
}

/** 라벨 + 입력 요소 한 행의 HTML — label for로 칸과 묶는다(보고서 U14, 화면 읽기·라벨 클릭으로 칸 이동). attrs는 칸 묶음 표시
 *  (levels.js settingAttrs — 설정 키 하나에 1:1인 칸만. 컨셉 재료 칸들은 한 키를 함께 저장해 바깥 묶음이 표시를 단다). */
function rowHtml(f, idPrefix, attrs = "") {
  const id = `${idPrefix}${f.id || f.key}`;
  return `<div class="row"${attrs ? ` ${attrs}` : ""}><label for="${id}" style="min-width:160px">${t(f.label)}</label>` +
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

/** 탭 DOM을 조립하고 생성 버튼·ws status/concept_gen 이벤트를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-character").innerHTML = `
    <div class="card" id="ch-name-card">
      <h3>${t("이름", { ctx: "캐릭터 탭 카드" })}</h3>
      ${userRowHtml("USER_NAME")}
      <div class="row" ${settingAttrs("CHARACTER_NAME")}><label for="ch-name" style="min-width:160px">${t("캐릭터 이름")}</label>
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
        <span id="ch-generate-status" class="muted"></span>
      </div>
    </div>
    <div class="card" id="ch-concept-card">
      <div class="row card-head"><h3>${t("캐릭터 컨셉")}<span class="muted"> — ${t("대화에 실제로 쓰이는 설명 글")}</span></h3>
        <span class="spacer"></span>
        <button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button></div>
      <div class="row" ${settingAttrs("CHARACTER_CONCEPT")}><textarea id="ch-concept" class="grow" rows="10" aria-label="${t("캐릭터 컨셉")}"></textarea></div>
      <div class="card-note">${t("직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다.")}</div>
    </div>
    ${profiles.cardHtml()}`;

  const btn = document.getElementById("ch-generate");
  const status = document.getElementById("ch-generate-status");
  const concept = document.getElementById("ch-concept");
  const undo = document.getElementById("ch-concept-undo");

  // [이전 글로 되돌리기] — 생성 결과로 덮기 직전의 글을 한 번 되살린다(보고서 U13). 프로그램적 변경이라 dirty를 바로 다시 본다.
  undo.addEventListener("click", () => {
    if (previousConcept === null) return;
    concept.value = previousConcept;
    previousConcept = null;
    undo.hidden = true;
    dirty.recheck();
    status.textContent = t("이전 컨셉으로 되돌렸습니다");
  });

  const API_NOTE = "API 모드: 외부 서비스로 생성합니다(토큰 과금)"; // loc-key
  /** 생성 버튼 활성 여부와 안내 문구를 현재 모드·서버 상태로 다시 계산한다. keepText면 문구는 건드리지 않는다. */
  const refreshGate = (keepText = false) => {
    // 생성 요청 중(busy)에는 status 재수신이 와도 버튼을 다시 켜지 않는다. API 모드는 서버 실행 여부와 무관(스펙 4차 §4-3).
    btn.disabled = (!apiMode && serverRunning) || !!btn.dataset.busy;
    btn.title = "";
    if (btn.dataset.busy || keepText) return;   // keepText: 요청 직후의 완료/실패 문구를 안내로 덮지 않는다
    if (apiMode) status.textContent = t(API_NOTE);
    else if (serverRunning) status.textContent = t("서버 구동 중에는 생성할 수 없습니다 — 서버 정지 후 사용");
    else status.textContent = "";
  };
  /** ws "status" 페이로드에서 running·provider_mode를 읽어 게이트를 갱신한다. */
  const applyStatus = (payload) => {
    if (!payload) return;
    serverRunning = !!payload.running;
    apiMode = payload.provider_mode === "api";
    refreshGate();
  };
  on("status", applyStatus);
  applyStatus(state && state.status);     // 첫 WS 프레임 전에도 맞도록 /api/state 스냅샷으로 먼저 세운다(ttsfilter와 같은 순서)

  // 스테이지 문구는 원문 키 — 표시할 때 t(STAGE_TEXT[p.stage] || p.stage)
  const STAGE_TEXT = { loading: "모델 로드 중…(수십 초 걸릴 수 있습니다)", // loc-key
                       generating: "컨셉 생성 중…", // loc-key
                       api: "외부 API 호출 중…", // loc-key
                       done: "완료", error: "실패" }; // loc-key
  on("concept_gen", (p) => {
    const stage = t(STAGE_TEXT[p.stage] || p.stage);
    status.textContent = p.detail ? `${stage} — ${tMsg(p, "detail")}` : stage;
  });

  btn.addEventListener("click", async () => {
    // 다듬어 둔 컨셉을 버튼 한 번에 잃지 않게 — 비어 있지 않으면 먼저 묻는다(보고서 U13)
    if (concept.value.trim() && !window.confirm(t("지금 컨셉을 새로 생성한 글로 바꿉니다.") + "\n"
        + t("생성 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다.") + "\n" + t("계속할까요?"))) return;
    btn.disabled = true; btn.dataset.busy = "1";
    status.textContent = t("요청 중…");
    try {
      const res = await api.post("/api/character/generate", {
        character_name: document.getElementById("ch-name").value,
        user_name: document.getElementById("ch-user-name").value,
        profile: collectProfile(),
      });
      // 덮기 직전 값을 기억한다(생성 중에 손본 글까지) — 비어 있었으면 되돌릴 것이 없다
      previousConcept = concept.value.trim() ? concept.value : null;
      concept.value = res.concept;
      undo.hidden = previousConcept === null;
      dirty.recheck();
      status.textContent = t("완료 — 컨셉을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요");
    } catch (err) {
      // 서버가 준 사유(detail)만 보여준다 — "POST /api/... → 400" 프리픽스는 소음
      status.textContent = t("실패: {0}", tErr(err));
    } finally {
      delete btn.dataset.busy;
      refreshGate(true);      // 버튼 게이트만 갱신 — 결과 문구는 다음 status 프레임까지 남긴다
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
