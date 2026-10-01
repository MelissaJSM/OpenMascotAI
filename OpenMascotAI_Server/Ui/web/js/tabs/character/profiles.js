// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character/profiles.js
// 캐릭터 탭 맨 위 "캐릭터 프로필" 카드(보고서 F16 1단계) — 설명서 server/character.md "캐릭터 프로필" 절의 화면.
//   · 목록: GET /api/character-profiles → 표(이름·사용 중·캐릭터 이름·컨셉 앞부분·참조 음성을 바꾼 감정 수·LoRA·저장 시각)와
//     행마다 [불러오기]·[삭제]. 개수/상한(max — 50)을 제목 옆에 보인다.
//   · [프로필로 저장]: 서버는 "지금 적용된" 설정으로 저장한다 — 프로필 몫(PROFILE_KEYS)에 적용하지 않은 변경이 있으면 먼저
//     [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면 409 code "exists" → 덮어쓸지 묻고 overwrite: true로 다시.
//     꽉 차면(409 full)·이름이 잘못되면(400) 서버의 사람 말 사유.
//   · [불러오기]: 무엇이 바뀌는지 묻고(미적용 변경은 사라진다는 안내 포함) POST /load → 경고(없는 LoRA·쓸 수 없는 참조 음성)를
//     모아 두고, 실행 중이고 재시작이 필요하면 [지금 재시작]할지 묻는다(POST /api/server/restart — 불러오기 자체는 재시작하지
//     않는다). 끝나면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js — 결과·경고는 사이드바 알림으로).
//   · [삭제]: 확인 뒤 DELETE ?name=. 지금 설정은 그대로다.
//   · 이름·컨셉·경로는 서버 문자열이라 textContent·title로만 넣는다. 요청은 busy로 한 번에 하나.
// 부르는 곳: tabs/character.js(cardHtml을 탭 맨 위에 넣고 init을 부른다).
// EN: Character-profile card at the top of the Character tab — list with "in use" marks, save the applied settings under a
//     name (asks to Apply first when profile fields have unapplied edits; confirms overwrite on 409 "exists"), load with a
//     confirm, warnings and an optional restart, then reload the page; delete with a confirm.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { notify } from "../../notice.js";
import { reloadPage } from "../../reload.js";
import { appendLog } from "../monitoring.js";
import { t, tErr, tMeta } from "../../i18n.js";

// 프로필에 들어가는 설정 키 — 서버 Core/db/sql_profiles.PROFILE_FIELDS의 값과 같다(정적 테스트가 대조한다)
const PROFILE_KEYS = ["CHARACTER_NAME", "CHARACTER_CONCEPT", "CHARACTER_PROFILE", "USER_NAME", "TTS_REF_AUDIO_OVERRIDES",
                      "LORA_PATH"];
const NAME_MAX = 40;         // 서버 profile_service.PROFILE_NAME_MAX와 같다(입력 칸 maxlength)

let busy = false;            // 요청 하나가 도는 중 — 더블클릭·연타로 같은 요청이 겹치지 않게

/** 모니터링 System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 카드 HTML — 제목·개수, 안내 한 줄, 이름 칸·[프로필로 저장], 목록 자리. 고정 문구뿐(목록은 refresh가 DOM으로 그린다). */
export function cardHtml() {
  return `
    <div class="card" id="ch-profiles">
      <div class="row card-head"><h3>${t("캐릭터 프로필")}</h3><span id="ch-profile-count" class="muted"></span></div>
      <div class="muted">${t("캐릭터마다 이름·컨셉·캐릭터 정보·사용자 이름·참조 음성·LoRA를 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다.")}</div>
      <div class="row">
        <label for="ch-profile-name">${t("프로필 이름")}</label>
        <input type="text" id="ch-profile-name" class="grow" maxlength="${NAME_MAX}" autocomplete="off"
               placeholder="${t("예: 루시아 기본")}">
        <button id="ch-profile-save" class="accent">${t("프로필로 저장")}</button>
      </div>
      <div class="row"><div id="ch-profile-list" class="sqlb-grid grow profile-grid"></div></div>
    </div>`;
}

/** 버튼을 배선하고 목록을 처음 읽는다. character.js init이 cardHtml을 그린 뒤 한 번 부른다. */
export function init() {
  document.getElementById("ch-profile-save").addEventListener("click", () => withBusy(saveProfile));
  document.getElementById("ch-profile-name").addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(saveProfile); }
  });
  refresh();
}

/** 요청 하나를 busy로 감싼다 — 진행 중이면 무시하고, 끝날 때까지 카드의 버튼을 잠근다. */
async function withBusy(fn) {
  if (busy) return;
  busy = true;
  const buttons = document.querySelectorAll("#ch-profiles button");
  buttons.forEach((b) => { b.disabled = true; });
  try {
    await fn();
  } finally {
    busy = false;
    document.querySelectorAll("#ch-profiles button").forEach((b) => { b.disabled = false; });
  }
}

/** GET /api/character-profiles로 목록을 다시 읽어 그린다. 실패(DB를 열 수 없음 등)는 목록 자리에 사유만 보인다. */
async function refresh() {
  const list = document.getElementById("ch-profile-list");
  const count = document.getElementById("ch-profile-count");
  if (!list || !count) return;
  let data;
  try {
    data = await api.get("/api/character-profiles");
  } catch (err) {
    count.textContent = "";
    list.replaceChildren(messageLine(t("프로필 목록을 불러오지 못했습니다: {0}", tErr(err))));
    return;
  }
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

/** 경로의 파일 이름(구분자 / \ 둘 다) — 없으면 "". */
function baseName(path) {
  const parts = String(path || "").split(/[\\/]/);
  return parts[parts.length - 1] || "";
}

/** 프로필 표를 그린다 — 행마다 [불러오기]·[삭제](aria-label에 프로필 이름). 서버 문자열은 textContent·title로만. */
function renderList(profiles) {
  const list = document.getElementById("ch-profile-list");
  if (!profiles.length) {
    list.replaceChildren(messageLine(t("저장된 프로필이 없습니다. 위에 이름을 적고 [프로필로 저장]을 누르세요.")));
    return;
  }
  const table = document.createElement("table");
  const head = table.createTHead().insertRow();
  for (const h of [t("이름"), t("캐릭터 이름"), t("컨셉"), t("참조 음성"), "LoRA", t("저장 시각"), t("작업")]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    head.appendChild(th);
  }
  const body = table.createTBody();
  for (const p of profiles) {
    const tr = body.insertRow();
    const nameCell = tr.insertCell();
    nameCell.textContent = p.name;
    nameCell.title = p.name;
    if (p.current) {
      const badge = document.createElement("span");
      badge.className = "profile-current";
      badge.textContent = t("사용 중");
      badge.title = t("지금 설정과 같은 프로필입니다");
      nameCell.append(" ", badge);
    }
    const cell = (text, title) => { const td = tr.insertCell(); td.textContent = text; if (title) td.title = title; return td; };
    cell(p.character_name || "—", p.character_name || "");
    cell(p.concept_preview || "—", p.concept_chars ? t("{0}자 — {1}", p.concept_chars, p.concept_preview) : "");
    const refs = Array.isArray(p.ref_audio) ? p.ref_audio.length : 0;
    cell(refs ? t("감정 {0}개", refs) : t("기본 목소리"), refs ? p.ref_audio.join(", ") : "");
    cell(baseName(p.lora_path) || "—", p.lora_path || "");
    cell(p.saved_at || "");
    const actions = tr.insertCell();
    actions.className = "profile-actions";
    const load = document.createElement("button");
    load.textContent = t("불러오기");
    load.setAttribute("aria-label", t("'{0}' 불러오기", p.name));
    load.addEventListener("click", () => withBusy(() => loadProfile(p.name)));
    const del = document.createElement("button");
    del.className = "danger";
    del.textContent = t("삭제");
    del.setAttribute("aria-label", t("'{0}' 삭제", p.name));
    del.addEventListener("click", () => withBusy(() => deleteProfile(p.name)));
    actions.append(load, " ", del);
  }
  list.replaceChildren(table);
}

/**
 * [프로필로 저장] — 지금 적용된 설정의 캐릭터 몫을 이름으로 저장한다(POST /api/character-profiles). 프로필 몫에 적용하지 않은
 * 변경이 있으면 먼저 [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면(409 code "exists") 덮어쓸지 묻고
 * overwrite: true로 다시 보낸다. 끝나면 이름 칸을 비우고 목록을 다시 읽는다. busy 안에서 불린다(init).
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
  if (pending.length && !window.confirm(
    t("캐릭터 탭이나 참조 음성에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장됩니다.") + "\n"
    + t("고친 내용까지 넣으려면 먼저 [설정 적용]을 누르세요.") + "\n" + t("그래도 지금 적용된 설정으로 저장할까요?"))) return;
  let out;
  try {
    out = await api.post("/api/character-profiles", { name });
  } catch (err) {
    if (err.code === "exists") {
      // 서버 사유가 곧 질문이다("'이름' 프로필이 이미 있습니다 — 덮어쓸까요?")
      if (!window.confirm(tErr(err))) return;
      try {
        out = await api.post("/api/character-profiles", { name, overwrite: true });
      } catch (err2) {
        log(t("프로필 저장 실패: {0}", tErr(err2)), "log-error");
        return;
      }
    } else {
      log(t("프로필 저장 실패: {0}", tErr(err)), "log-error");
      return;
    }
  }
  log(out && out.created ? t("'{0}' 프로필을 저장했습니다", name) : t("'{0}' 프로필을 덮어썼습니다", name), "log-success");
  input.value = "";
  await refresh();
}

/** 응답의 경고 목록 → 번역된 글 목록(warnings_i18n이 있으면 템플릿으로, 없으면 원문). */
function warningTexts(out) {
  return ((out && out.warnings) || []).map((w, i) => {
    const m = out.warnings_i18n && out.warnings_i18n[i];
    return m && m.tpl ? tMeta(m) : t(w);
  });
}

/**
 * 프로필을 불러온다 — 무엇이 바뀌는지 묻고 POST /api/character-profiles/load. 실행 중이고 재시작이 필요하면 [지금 재시작]할지
 * 묻는다. 끝나면 페이지를 새로 읽어(캐릭터 탭으로 돌아옴) 결과·경고를 사이드바 알림으로 보인다.
 */
async function loadProfile(name) {
  const lines = [t("'{0}' 프로필을 불러옵니다.", name),
                 t("캐릭터 이름·컨셉·캐릭터 정보·사용자 이름·참조 음성·LoRA가 이 프로필 값으로 바뀌고 바로 저장됩니다.")];
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경은 사라집니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
  let out;
  try {
    out = await api.post("/api/character-profiles/load", { name });
  } catch (err) {
    log(t("프로필 불러오기 실패: {0}", tErr(err)), "log-error");
    return;
  }
  const notes = warningTexts(out);
  if (out.db_saved === false) notes.push(t("설정을 DB에 저장하지 못했습니다 — 관리 패널을 다시 켜면 이전 설정으로 돌아갈 수 있습니다"));
  let tail = "";
  if (out.restart_required && out.running) {
    if (window.confirm(t("프로필을 불러왔습니다. 메인 서버를 재시작해야 대화에 반영됩니다.") + "\n" + t("지금 재시작할까요?"))) {
      try {
        await api.post("/api/server/restart");
        tail = t("메인 서버를 재시작합니다");
      } catch (err) {
        notes.push(t("[{0} 실패] {1}", t("서버 재시작"), tErr(err)));
      }
    } else {
      tail = t("모니터링 탭에서 [재시작]하면 대화에 반영됩니다");
    }
  }
  const parts = [t("'{0}' 프로필을 불러왔습니다", name)];
  if (tail) parts.push(tail);
  if (notes.length) parts.push(t("경고: {0}", notes.join(" / ")));
  // 폼을 저장된(불러온) 설정으로 다시 채운다 — 옛 폼 그대로 [설정 적용]을 누르면 불러오기 전 값이 되살아난다(reload.js)
  reloadPage({ tab: "character", notice: parts.join(" · "), noticeCss: notes.length ? "log-warning" : "log-success" });
}

/** 프로필을 지운다 — 확인 뒤 DELETE /api/character-profiles?name=. 지금 설정은 그대로다. */
async function deleteProfile(name) {
  if (!window.confirm(t("'{0}' 프로필을 지울까요? 지금 설정은 그대로입니다.", name))) return;
  try {
    await api.del(`/api/character-profiles?name=${encodeURIComponent(name)}`);
    log(t("'{0}' 프로필을 지웠습니다", name), "log-success");
  } catch (err) {
    log(t("프로필 삭제 실패: {0}", tErr(err)), "log-error");
  }
  await refresh();
}
