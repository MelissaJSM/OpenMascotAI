// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character/profiles.js
// 캐릭터 탭 맨 아래 '저장해 둔 캐릭터(프로필)' 카드(보고서 F16 1단계, 스펙 2026-10-13 control-panel-ui §4-5) — 설명서 server/character.md
// "캐릭터 프로필" 절의 화면.
//   · 목록: GET /api/character-profiles → 표(이름·사용 중·캐릭터 이름·컨셉 앞부분·목소리(바꾼 감정 수 — 풍선은 감정 이름)·캐릭터 말투(LoRA)·
//     저장 시각 — 열 이름은 용어 사전대로)와 행마다 [불러오기]·[삭제](좁은 창에서도 오른쪽에 붙은 열 — style.css). 개수/상한(max — 50)을
//     제목 옆에 보인다. 이름·캐릭터 이름·컨셉·말투 이름 칸은 사용자 데이터(data-user-text — 기본 화면 글 검사에서 뺀다). 말투 이름은
//     lora_names.js(받은 것은 캐릭터 이름, 풍선은 파일 이름만 — 전체 경로는 보이지 않는다).
//     목록은 탭을 열 때마다 다시 읽고(요청 번호로 늦은 응답은 버린다), 내용이 같으면 다시 그리지 않는다(서명). 못 읽으면 그 자리에 쉬운
//     한 줄과 '▸ 자세히'(서버 사유, 사유 없는 응답이면 요청 원문) — 다시 그려도 포커스는 제목으로(body로 떨어지지 않게).
//   · [프로필로 저장]: 서버는 "지금 적용된" 설정으로 저장한다 — 프로필 몫(PROFILE_KEYS)에 적용하지 않은 변경이 있으면 먼저
//     [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면 409 code "exists" → 덮어쓸지 묻고 overwrite: true로 다시.
//     꽉 차면(409 full)·이름이 잘못되면(400) 서버의 사람 말 사유.
//   · [불러오기]: 무엇이 바뀌는지 묻고(새로 읽기라 사라지는 미적용 변경·저장하지 않은 입력 안내 포함 — reload.js reloadLossLines) POST /load → 경고(없는 캐릭터 말투·쓸 수 없는 목소리 파일)를
//     모아 두고, 실행 중이고 재시작이 필요하면 지금 다시 시작할지 묻는다(POST /api/server/restart — 불러오기 자체는 재시작하지
//     않는다). 끝나면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js — 결과·경고는 사이드바 알림으로).
//   · [삭제]: 확인 뒤 DELETE ?name=. 지금 설정은 그대로다. 표를 다시 그려도 포커스는 그 자리 행의 버튼으로(row_focus.js — body로 떨어지지 않게).
//   · 이름·컨셉·경로는 서버 문자열이라 textContent·title로만 넣는다. 요청은 busy로 한 번에 하나, 누른 버튼은 바쁨 표시(js/busy.js — 포커스 유지).
//   · 확인은 패널 안 창(dialog.js — 창 글은 이 파일의 …Dialog 함수). 요청이 도는 동안(busy — 창이 열린 동안 포함) 목록을 다시 읽지 않아
//     창이 묻는 프로필이 그사이 바뀌지 않는다 — 다른 창이 지운 프로필은 서버의 사유가 결과다. 불러온 뒤 다시 시작 창은 첫 포커스가
//     [나중에 하기]이고(누른 버튼이 아니라 불러오기가 끝나서 뜬다), 답을 받은 뒤 상태 프레임(ws status)으로 서버를 다시 본다 — 그사이
//     꺼졌거나 이미 다시 시작 중이거나 다시 시작이 지나갔으면 보내지 않는다(main.js offerRestart와 같다). 끊기는 것·걸리는 시간 줄은
//     main.js의 다시 시작 창과 같은 공용 줄(restart_cost.js — 상태 프레임의 저장된 처리 방식으로).
//   · 이름 칸에 적고 [프로필로 저장]하지 않은 이름은 저장하지 않은 입력이다(js/unsaved.js — 캐릭터 탭 점·다른 탭으로 갈 때 묻는 창, 스펙
//     2026-10-13 control-panel-ui §5-2). 저장하면 칸을 비운다 — 저장한 이름이 그대로일 때만(기다리는 사이 새로 적은 이름은 남는다).
// 부르는 곳: tabs/character.js(cardHtml을 탭 맨 아래에 넣고 init을 부른다).
// EN: Saved character profiles card at the bottom of the Character tab — list with "in use" marks (voice and character-style
//     columns named as in the glossary, user data marked data-user-text, re-read when the tab is shown and redrawn only when it
//     changed, focus kept across redraws), save the applied settings under a name (asks to Apply first when profile fields have
//     unapplied edits; confirms overwrite on 409 "exists"), load with a confirm, warnings and an optional restart, then reload
//     the page; delete with a confirm.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
import { fillMore, moreHtml } from "../../details.js";
import * as dirty from "../../dirty.js";
import { loraFileName, loraLabel } from "../../lora_names.js";
import { notify } from "../../notice.js";
import { reloadLossLines, reloadPage } from "../../reload.js";
import { restartCostText } from "../../restart_cost.js";
import { rememberFocus, restoreFocus } from "../../row_focus.js";
import { refPart, refWarningCount, refWarningPointer } from "../../voice_file_notes.js";
import * as unsaved from "../../unsaved.js";
import { on } from "../../ws.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMeta } from "../../i18n.js";

// 프로필에 들어가는 설정 키 — 서버 Core/db/sql_profiles.PROFILE_FIELDS의 값과 같다(정적 테스트가 대조한다)
const PROFILE_KEYS = ["CHARACTER_NAME", "CHARACTER_CONCEPT", "CHARACTER_PROFILE", "USER_NAME", "TTS_REF_AUDIO_OVERRIDES",
                      "LORA_PATH"];
const NAME_MAX = 40;         // 서버 profile_service.PROFILE_NAME_MAX와 같다(입력 칸 maxlength)
// 목소리 칸 풍선의 감정 이름(원문 — 그릴 때 t()) — 서버 Core/speech/tts_client.EMOTION_LABELS와 같다(정적 테스트가 대조한다). 표에는
// 바꾼 감정 수만, 풍선에는 "기쁨, 슬픔"처럼 이름으로(목록 응답 ref_audio는 감정 키 happy·sad…)
const EMOTION_NAMES = {
  neutral: "보통", // loc-key
  happy: "기쁨", // loc-key
  sad: "슬픔", // loc-key
  angry: "분노", // loc-key
  surprise: "당황", // loc-key
};

let busy = false;            // 요청 하나가 도는 중 — 더블클릭·연타로 같은 요청이 겹치지 않게
let listSeq = 0;             // 목록 요청 번호 — 늦게 온 앞 응답이 새 목록을 덮지 않게
let listSig = null;          // 마지막으로 그린 목록의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
let svc = null;              // 마지막 상태 프레임의 서버(running·overall·mode — ws status) — 불러온 뒤 다시 시작 창이 열린 동안 바뀌었는지 보고,
                             // 창의 걸리는 시간 줄은 저장된 처리 방식(mode)으로 고른다(모르면 null)
let restartSeen = false;     // 불러온 뒤 다시 시작 창을 연 뒤 서버가 다시 시작하기 시작했는가 — 창을 열 때 끄고 상태 프레임이 켠다(serviceOf)

/** 기록·진단 탭 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 서버의 사람 말 사유가 든 오류인가(detail·detail_i18n — 관리 패널에 닿지 못했으면 api.js가 그 사유를 싣는다). */
function hasReason(err) {
  return Boolean(err && (err.detail || Array.isArray(err.detailI18n)));
}

/** 오류 → 사유 한 줄 — 서버의 사람 말 사유, 사유 없는 응답이면 일반 문장("POST /api/… → 500" 같은 요청 원문을 기본 화면에 내지 않는다). */
function reasonOf(err) {
  return hasReason(err) ? tErr(err) : t("관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요");
}

/** 목록을 못 읽었을 때 '▸ 자세히' 줄 — 서버 사유, 사유 없는 응답(본문 없는 500 등)이면 요청 원문(err.message — "GET … → 500"). */
function detailLines(err) {
  return [hasReason(err) ? tErr(err) : String((err && err.message) || "")];
}

/** 감정 키 목록 → 풍선에 보일 감정 이름("기쁨, 슬픔" — 모르는 키는 그대로). */
function emotionNames(keys) {
  return keys.map((k) => (EMOTION_NAMES[k] ? t(EMOTION_NAMES[k]) : String(k))).join(", ");
}

/** 카드 HTML — 제목·개수, 안내 한 줄, 이름 칸·[프로필로 저장], 목록 자리, 목록을 못 읽었을 때의 '▸ 자세히'. 고정 문구뿐(목록은 refresh가 그린다). */
export function cardHtml() {
  return `
    <div class="card" id="ch-profiles">
      <div class="row card-head"><h3 id="ch-profiles-title">${t("저장해 둔 캐릭터(프로필)")}</h3><span id="ch-profile-count" class="muted"></span></div>
      <div class="muted">${t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다.")}</div>
      <div class="row">
        <label for="ch-profile-name">${t("프로필 이름")}</label>
        <input type="text" id="ch-profile-name" class="grow" maxlength="${NAME_MAX}" autocomplete="off"
               placeholder="${t("예: 루시아 기본")}">
        <button id="ch-profile-save" class="accent">${t("프로필로 저장")}</button>
      </div>
      <div class="row"><div id="ch-profile-list" class="sqlb-grid grow profile-grid"></div></div>
      ${moreHtml("ch-profile-more")}
    </div>`;
}

/** 버튼을 배선하고 목록을 처음 읽는다. character.js init이 cardHtml을 그린 뒤 한 번 부른다. 탭을 열 때마다 다시 읽는다. */
export function init() {
  const save = document.getElementById("ch-profile-save");
  save.addEventListener("click", () => withBusy(save, saveProfile));
  document.getElementById("ch-profile-name").addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(save, saveProfile); }
  });
  // 적고 저장하지 않은 프로필 이름 — 탭 점·떠날 때 묻기(js/unsaved.js, 순수 읽기)
  unsaved.register("character", () => {
    const input = document.getElementById("ch-profile-name");
    return input && input.value.trim() ? [t("캐릭터 탭에 적던 프로필 이름")] : [];
  });
  // 다른 창·캐릭터 앱에서 바뀌었을 수 있다 — 탭을 열 때 다시 읽는다(내용이 같으면 다시 그리지 않는다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "character" && !busy) refresh();
  });
  // 불러온 뒤 다시 시작 창의 답을 받은 뒤 서버를 다시 본다(loadProfile) — 이 카드는 상태를 그리지 않고 마지막 값만 둔다
  on("status", (s) => { svc = serviceOf(s, svc); });
  refresh();
}

/** 상태 프레임 → 서버 {running, overall, mode}(mode = 저장된 처리 방식 "api"·"local" — main.js savedMode와 같은 값). 다시 시작이 새로
 *  시작됐으면(앞 프레임은 다시 시작 중이 아니었다) restartSeen을 켠다 — 불러온 뒤 다시 시작 창이 열린 동안 다시 시작이 지나갔는지 본다
 *  (loadProfile — 이미 끝나 다시 켜졌어도 또 보내면 한 번 더 끊긴다). */
function serviceOf(s, prev) {
  const next = { running: Boolean(s.running), overall: s.overall || "stopped", mode: s.provider_mode === "api" ? "api" : "local" };
  if (next.overall === "restarting" && (!prev || prev.overall !== "restarting")) restartSeen = true;
  return next;
}

/** 요청 하나를 busy로 감싼다 — 진행 중이면 무시하고, 끝날 때까지 누른 버튼에 바쁨 표시(포커스는 그대로 — js/busy.js). */
async function withBusy(button, fn) {
  if (busy) return;
  busy = true;
  setBusy(button, true);
  try {
    await fn();
  } finally {
    busy = false;
    setBusy(button, false);
  }
}

/** GET /api/character-profiles로 목록을 다시 읽어 그린다. 실패(데이터 파일을 열 수 없음 등)는 목록 자리에 쉬운 한 줄과 '▸ 자세히'(사유 —
 *  사유 없는 응답이면 요청 원문). 표가 사라져도 포커스는 카드 제목으로(삭제 직후 실패 등 — body로 떨어지지 않게). 늦게 온 앞 요청의
 *  응답은 버린다(listSeq). */
async function refresh() {
  const list = document.getElementById("ch-profile-list");
  const count = document.getElementById("ch-profile-count");
  if (!list || !count) return;
  const seq = ++listSeq;
  let data;
  try {
    data = await api.get("/api/character-profiles");
  } catch (err) {
    if (seq !== listSeq) return;
    count.textContent = "";
    listSig = null;
    const mark = rememberFocus(list);
    list.replaceChildren(messageLine(t("저장해 둔 캐릭터 목록을 불러오지 못했습니다 — 잠시 뒤 이 탭을 다시 열어 보세요")));
    restoreFocus(list, mark, document.getElementById("ch-profiles-title"));
    fillMore("ch-profile-more", detailLines(err));
    return;
  }
  if (seq !== listSeq) return;
  fillMore("ch-profile-more", []);
  const profiles = Array.isArray(data.profiles) ? data.profiles : [];
  count.textContent = t("{0} / {1}개", profiles.length, data.max ?? "-");
  renderList(profiles);
}

/** 목록 자리에 안내 한 줄(빈 목록·오류). */
function messageLine(text) {
  const div = document.createElement("div");
  div.className = "muted profile-empty";
  div.textContent = text;
  return div;
}

/** 프로필 표를 그린다 — 행마다 [불러오기]·[삭제](aria-label에 프로필 이름). 서버 문자열은 textContent·title로만, 사용자 데이터 칸은
 *  data-user-text. 내용이 지난번과 같으면 그대로 두고, 다시 그리면 포커스를 그 자리 행의 버튼(없으면 카드 제목)으로 돌려준다. */
function renderList(profiles) {
  const list = document.getElementById("ch-profile-list");
  const sig = JSON.stringify(profiles);
  if (sig === listSig) return;
  listSig = sig;
  const mark = rememberFocus(list);
  if (!profiles.length) {
    list.replaceChildren(messageLine(t("저장된 프로필이 없습니다. 위에 이름을 적고 [프로필로 저장]을 누르세요.")));
    restoreFocus(list, mark, document.getElementById("ch-profiles-title"));
    return;
  }
  const table = document.createElement("table");
  const head = table.createTHead().insertRow();
  for (const h of [t("이름"), t("캐릭터 이름"), t("컨셉"), t("목소리"), t("캐릭터 말투(LoRA)"), t("저장 시각"), t("작업")]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    head.appendChild(th);
  }
  const body = table.createTBody();
  for (const p of profiles) {
    const tr = body.insertRow();
    tr.dataset.row = String(p.name);
    const nameCell = tr.insertCell();
    const name = document.createElement("span");
    name.dataset.userText = "";
    name.textContent = p.name;
    nameCell.title = p.name;
    nameCell.appendChild(name);
    if (p.current) {
      const badge = document.createElement("span");
      badge.className = "profile-current";
      badge.textContent = t("사용 중");
      badge.title = t("지금 설정과 같은 프로필입니다");
      nameCell.append(" ", badge);
    }
    /** 칸 하나 — userText면 사용자 데이터(기본 화면 글 검사에서 뺀다). */
    const cell = (text, title, userText = false) => {
      const td = tr.insertCell();
      td.textContent = text;
      if (title) td.title = title;
      if (userText) td.dataset.userText = "";
      return td;
    };
    cell(p.character_name || "—", p.character_name || "", true);
    cell(p.concept_preview || "—", p.concept_chars ? t("{0}자 — {1}", p.concept_chars, p.concept_preview) : "", true);
    const refs = Array.isArray(p.ref_audio) ? p.ref_audio.length : 0;
    cell(refs ? t("감정 {0}개 바꿈", refs) : t("기본 목소리"), refs ? emotionNames(p.ref_audio) : "");
    cell(loraLabel(p.lora_path) || "—", loraFileName(p.lora_path), true);   // 풍선은 파일 이름만(전체 경로 아님)
    cell(p.saved_at || "");
    const actions = tr.insertCell();
    actions.className = "profile-actions";
    const load = document.createElement("button");
    load.dataset.act = "load";
    load.textContent = t("불러오기");
    load.setAttribute("aria-label", t("'{0}' 불러오기", p.name));
    load.addEventListener("click", () => withBusy(load, () => loadProfile(p.name)));
    const del = document.createElement("button");
    del.dataset.act = "delete";
    del.className = "danger";
    del.textContent = t("삭제");
    del.setAttribute("aria-label", t("'{0}' 삭제", p.name));
    del.addEventListener("click", () => withBusy(del, () => deleteProfile(p.name)));
    actions.append(load, " ", del);
  }
  list.replaceChildren(table);
  restoreFocus(list, mark, document.getElementById("ch-profiles-title"));
}

/**
 * [프로필로 저장] — 지금 적용된 설정의 캐릭터 몫을 이름으로 저장한다(POST /api/character-profiles). 프로필 몫에 적용하지 않은
 * 변경이 있으면 먼저 [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면(409 code "exists") 덮어쓸지 묻고
 * overwrite: true로 다시 보낸다. 끝나면 이름 칸을 비우고(저장한 이름이 그대로일 때만) 목록을 다시 읽는다. busy 안에서 불린다(init).
 */
async function saveProfile() {
  const input = document.getElementById("ch-profile-name");
  const name = input.value.trim();
  if (!name) {
    log(t("프로필 이름을 적어 주세요"), "log-warning");
    input.focus();
    return;
  }
  const pending = dirty.changedKeys().filter((k) => PROFILE_KEYS.includes(k));
  if (pending.length) {
    if (!(await confirmDialog(saveAppliedDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 칸은 창이 막고(바탕 inert) 목록 다시 읽기는 busy가 막는다
  }
  let out;
  try {
    out = await api.post("/api/character-profiles", { name });
  } catch (err) {
    if (err.code === "exists") {
      // 같은 이름의 프로필이 있다(서버 사유는 질문 꼴 — 창은 덮어쓰면 무엇이 바뀌는지를 말한다)
      if (!(await confirmDialog(overwriteDialog(name)))) return;
      // 창이 열린 동안 바뀌는 것 없음 — 그사이 다른 창이 그 프로필을 지웠어도 덮어쓰기 요청은 같은 이름으로 새로 저장한다
      try {
        out = await api.post("/api/character-profiles", { name, overwrite: true });
      } catch (err2) {
        log(t("프로필 저장 실패: {0}", reasonOf(err2)), "log-error");
        return;
      }
    } else {
      log(t("프로필 저장 실패: {0}", reasonOf(err)), "log-error");
      return;
    }
  }
  log(out && out.created ? t("'{0}' 프로필을 저장했습니다", name) : t("'{0}' 프로필을 덮어썼습니다", name), "log-success");
  // 저장한 이름이 그대로 칸에 있을 때만 비운다 — 기다리는 사이(창이 열린 동안 포함) 새로 적은 이름은 저장하지 않은 입력으로 남는다
  if (input.value.trim() === name) input.value = "";
  unsaved.recheck();           // 저장했다 — 적던 이름이 없어졌으면 탭 점을 바로 거둔다
  await refresh();
}

/** [프로필로 저장] 창(프로필 몫에 적용하지 않은 변경이 있을 때) — 저장되는 것은 지금 적용된 설정이고 고친 내용은 들어가지 않는다는 것,
 *  넣는 길([취소] 뒤 [설정 적용], 그다음 [프로필로 저장]을 다시). */
function saveAppliedDialog() {
  return {
    title: t("지금 적용된 설정으로 저장할까요?"),
    items: [t("캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장되고, 고친 내용은 들어가지 않습니다."),
            t("고친 내용까지 넣으려면 [취소]를 누르고 [설정 적용]을 누른 뒤 [프로필로 저장]을 다시 누르세요.")],
    confirm: t("적용된 설정으로 저장"),
  };
}

/** 같은 이름 덮어쓰기 창(409 code "exists") — 그 프로필의 값이 지금 적용된 설정으로 바뀌고 되돌릴 수 없다. */
function overwriteDialog(name) {
  return {
    title: t("'{0}' 프로필을 덮어쓸까요?", name),
    items: [t("같은 이름의 프로필이 이미 있습니다 — 덮어쓰면 그 프로필의 값이 지금 적용된 설정으로 바뀝니다."),
            t("덮어쓴 프로필은 되돌릴 수 없습니다.")],
    confirm: t("덮어쓰기"),
    danger: true,
  };
}

/** [불러오기] 창 — 바뀌는 것(캐릭터 몫 설정 — 바로 저장된다), 지금 값을 남기는 길([프로필로 저장] 먼저 — 아니면 되돌릴 수 없다), 새로 읽기라
 *  사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는 것만). */
function loadDialog(name) {
  return {
    title: t("'{0}' 프로필을 불러올까요?", name),
    items: [t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)가 이 프로필 값으로 바뀌고 바로 저장됩니다."),
            t("지금 값을 남기려면 먼저 [프로필로 저장]으로 저장해 두세요 — 저장해 두지 않으면 되돌릴 수 없습니다."),
            ...reloadLossLines()],
    confirm: t("불러오기"),
    danger: true,
  };
}

/** 불러온 뒤 다시 시작 창(실행 중이고 다시 시작이 필요할 때) — main.js 저장 뒤 다시 시작 창과 같은 제목·버튼, 끊기는 것·걸리는 시간도 같은
 *  공용 줄(restart_cost.js — 프로필은 처리 방식을 바꾸지 않으므로 상태 프레임의 저장된 처리 방식, 모르면 이 컴퓨터). 누른 버튼이 아니라
 *  불러오기가 끝나서 뜨는 창이라 첫 포커스는 [나중에 하기](focusCancel — 빨강은 아니다, main.js와 같다). */
function loadRestartDialog() {
  return {
    title: t("서버를 지금 다시 시작할까요?"),
    items: [t("프로필을 불러왔습니다 — 서버를 다시 시작해야 대화에 반영됩니다."), restartCostText(svc ? svc.mode : "local"),
            t("나중에 홈에서 [다시 시작]을 눌러도 됩니다.")],
    confirm: t("지금 다시 시작"),
    cancel: t("나중에 하기"),
    focusCancel: true,
  };
}

/** [삭제] 창 — 지우는 것은 저장해 둔 이 프로필뿐(지금 설정은 그대로), 되돌릴 수 없다. */
function deleteProfileDialog(name) {
  return {
    title: t("'{0}' 프로필을 지울까요?", name),
    items: [t("저장해 둔 이 프로필만 지웁니다 — 지금 설정은 그대로입니다."), t("지운 프로필은 되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/** 응답의 경고 목록 → 번역된 글 목록(warnings_i18n이 있으면 템플릿으로, 없으면 원문). */
function warningTexts(out) {
  return ((out && out.warnings) || []).map((w, i) => {
    const m = out.warnings_i18n && out.warnings_i18n[i];
    return m && m.tpl ? tMeta(m) : t(w);
  });
}

/**
 * 프로필을 불러온다 — 무엇이 바뀌는지 묻고 POST /api/character-profiles/load. 실행 중이고 재시작이 필요하면 지금 다시 시작할지
 * 묻는다. 끝나면 페이지를 새로 읽어(캐릭터 탭으로 돌아옴) 결과·경고를 사이드바 알림으로 보인다.
 */
async function loadProfile(name) {
  if (!(await confirmDialog(loadDialog(name)))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 목록 다시 읽기는 busy가 막고, 그사이 다른 창이 지운 프로필은 서버가 사유로 거절한다
  let out;
  try {
    out = await api.post("/api/character-profiles/load", { name });
  } catch (err) {
    log(t("프로필 불러오기 실패: {0}", reasonOf(err)), "log-error");
    return;
  }
  // 목소리 파일 경고는 새로 읽은 뒤 목소리·듣기 탭이 그 줄에 단다(refWarnings — reload.js로 넘긴다) — 알림에는 몇 개인지와 그곳만(계획 8 —
  // 예전에는 경고 글을 " / "로 모두 이어 한 알림에 대시가 여럿 쌓였다). 그 밖의 경고(캐릭터 말투(LoRA) 파일 없음·데이터 파일 저장 실패)는 글로
  const metas = out.warnings_i18n || [];
  const refWarnings = metas.filter((m) => refPart(m));
  const notes = warningTexts(out).filter((_, i) => !refPart(metas[i]));
  if (out.db_saved === false) notes.push(t("설정을 데이터 파일에 저장하지 못했습니다 — 관리 패널을 다시 켜면 이전 설정으로 돌아갈 수 있습니다"));
  let tail = "";
  if (out.restart_required && out.running) {
    restartSeen = false;       // 창이 열린 동안 다시 시작이 지나가면 상태 프레임이 켠다(serviceOf)
    if (await confirmDialog(loadRestartDialog())) {
      // 창이 열린 동안 다시 시작이 시작됐으면 그것이 반영하고(이미 끝나 다시 켜졌어도), 서버가 꺼졌으면 다음에 켤 때 반영된다 — 다시 시작을
      // 보내지 않는다(main.js offerRestart와 같다)
      if (svc && svc.overall === "restarting") {
        tail = t("서버가 이미 다시 시작하는 중입니다 — 끝나면 불러온 설정이 반영됩니다");
      } else if (svc && !svc.running) {
        tail = t("묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 불러온 설정이 반영됩니다");
      } else if (restartSeen) {
        tail = t("묻는 사이 서버가 다시 시작해 불러온 설정이 이미 반영됐습니다");
      } else {
        try {
          await api.post("/api/server/restart");
          tail = t("서버를 다시 시작합니다");
        } catch (err) {
          notes.push(t("서버를 다시 시작하지 못했습니다 — {0}", reasonOf(err)));
        }
      }
    } else {
      tail = t("홈에서 [다시 시작]을 누르면 대화에 반영됩니다");
    }
  }
  const parts = [t("'{0}' 프로필을 불러왔습니다", name)];
  if (tail) parts.push(tail);
  if (refWarnings.length) parts.push(refWarningPointer(refWarningCount(refWarnings)));   // 파일 수(같은 감정의 경고 여럿은 하나)
  if (notes.length) parts.push(t("경고: {0}", notes.join(" / ")));
  // 폼을 저장된(불러온) 설정으로 다시 채운다 — 옛 폼 그대로 [설정 적용]을 누르면 불러오기 전 값이 되살아난다(reload.js)
  reloadPage({ tab: "character", focus: "ch-profiles-title", notice: parts.join(" · "), refWarnings,
               noticeCss: notes.length || refWarnings.length ? "log-warning" : "log-success" });
}

/** 프로필을 지운다 — 창으로 물은 뒤 DELETE /api/character-profiles?name=. 지금 설정은 그대로다. */
async function deleteProfile(name) {
  if (!(await confirmDialog(deleteProfileDialog(name)))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 목록 다시 읽기는 busy가 막고, 그사이 다른 창이 지웠으면 서버 사유가 결과다
  try {
    await api.del(`/api/character-profiles?name=${encodeURIComponent(name)}`);
    log(t("'{0}' 프로필을 지웠습니다", name), "log-success");
  } catch (err) {
    log(t("프로필 삭제 실패: {0}", reasonOf(err)), "log-error");
  }
  await refresh();
}
