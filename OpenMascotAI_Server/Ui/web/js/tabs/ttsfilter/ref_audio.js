// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/ref_audio.js
// 목소리 카드 '▸ 캐릭터 목소리 바꾸기'(스펙 2026-10-13 control-panel-ui §4-2) — 감정별 목소리 파일(wav)·그 파일에서 하는 말·언어
// 줄 렌더·기본값 수신·수집/복원·저장 경고 표시(tabs/ttsfilter.js에서 분리). refKeys/refDefaults/PROMPT_LANGS는 이 모듈이 소유한다.
// 줄마다 [미리 듣기](보고서 F18) — 그 줄의 지금 값(rowValues)을 preview.js playPreview에 넘긴다(저장하지 않은 값 그대로). 기본 화면의
// [미리 듣기]는 첫 감정 줄(previewFirst). 저장 경고가 생기면 접힌 칸을 펼쳐 그 줄이 보이게 한다.
// EN: Per-emotion character-voice rows (wav file, its spoken text, language) in the voice card's "Change the character's voice"
//     fold — renders rows, loads server defaults, collects/applies TTS_REF_AUDIO_OVERRIDES, shows save warnings (opening the
//     fold) and wires each row's Preview button (preview.js). Driven by ttsfilter.js.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { pickFile } from "../../filepicker.js";
import { basename, dirOf } from "../../paths.js";
import { notify } from "../../notice.js";
import { appendLog } from "../logs.js";
import * as preview from "./preview.js";
import { langOptionsHtml, setSelect } from "./util.js";
import { refPart } from "../../voice_file_notes.js";
import { t, tErr, tMeta } from "../../i18n.js";

// 참조 음성 대사 언어 — 기본은 서버(/api/tts/ref-audio/defaults의 langs)로 덮인다
let PROMPT_LANGS = ["ko", "ja", "en", "zh"];
// 감정별 참조 음성 기본값 — key → {label, path, text, lang}. 서버에서 1회 받는다.
let refDefaults = {};
// '그 파일에서 하는 말' 칸 글자 수 상한 — 서버 tts_preview.PROMPT_TEXT_MAX_CHARS와 같다(미리 듣기가 그보다 긴 글은 거절한다, 정적 테스트가 대조한다)
const PROMPT_TEXT_MAX = 300;
let refKeys = ["neutral", "happy", "sad", "angry", "surprise"];   // 서버 응답 순서로 덮인다

// ── 감정별 목소리 파일(캐릭터 목소리 바꾸기 줄) ──────────────────────────────────────────────────
// 행 상태는 row.dataset.custom("1"=사용자 지정 / ""=기본). 기본 행은 기본값을 회색으로
// 보여 주고 [기본으로] 버튼이 잠긴다. 저장은 사용자 지정 행만 TTS_REF_AUDIO_OVERRIDES로.
// 경로·대사·라벨은 서버 문자열이므로 innerHTML에 섞지 않고 value/textContent로만 넣는다.
/** 감정 key 한 행의 HTML(라벨·경로·찾기·대사·언어·배지·기본값·경고 자리). */
function refRowHtml(key) {
  return `
          <div class="row tf-ref-row" data-key="${key}">
            <span id="tf-ref-label-${key}" style="min-width:40px"></span>
            <input type="text" id="tf-ref-path-${key}" class="grow" readonly placeholder="${t("(.wav 파일)")}">
            <button id="tf-ref-browse-${key}">${t("찾기")}</button>
            <input type="text" id="tf-ref-text-${key}" class="grow" maxlength="${PROMPT_TEXT_MAX}" placeholder="${t("그 파일에서 하는 말")}">
            <select id="tf-ref-lang-${key}">${langOptionsHtml(PROMPT_LANGS)}</select>
            <span id="tf-ref-badge-${key}" class="muted">${t("기본")}</span>
            <button id="tf-ref-preview-${key}" class="tf-ref-preview">${t("미리 듣기")}</button>
            <button id="tf-ref-reset-${key}" disabled>${t("기본으로")}</button>
            <span id="tf-ref-warn-${key}" class="log-warning"></span>
          </div>`;
}

/** refKeys 순서로 행을 모두 그리고 버튼·입력 이벤트를 배선한 뒤 기본값으로 채운다. */
export function renderRefRows() {
  const host = document.getElementById("tf-ref-rows");
  host.innerHTML = refKeys.map(refRowHtml).join("");     // key는 화이트리스트 상수뿐
  for (const key of refKeys) {
    const label = refLabel(key);
    document.getElementById(`tf-ref-label-${key}`).textContent = label;
    // 화면 읽기·키보드 사용자를 위한 칸 이름(보고서 U14) — 행 앞 감정 이름은 시각적 라벨일 뿐 칸과 묶여 있지 않다
    document.getElementById(`tf-ref-path-${key}`).setAttribute("aria-label", t("{0} 목소리 파일", label));
    document.getElementById(`tf-ref-text-${key}`).setAttribute("aria-label", t("{0} 목소리 파일에서 하는 말", label));
    document.getElementById(`tf-ref-lang-${key}`).setAttribute("aria-label", t("{0} 목소리 파일의 언어", label));
    const listen = document.getElementById(`tf-ref-preview-${key}`);
    listen.setAttribute("aria-label", t("{0} 미리 듣기", label));
    listen.title = t("이 줄의 목소리 파일로 만든 목소리를 바로 들려줍니다(저장하지 않은 값 그대로, 아무것도 저장하지 않습니다)");
    listen.addEventListener("click", () => preview.playPreview(key, rowValues(key)));
    document.getElementById(`tf-ref-browse-${key}`).addEventListener("click", () => onRefBrowse(key));
    document.getElementById(`tf-ref-reset-${key}`).addEventListener("click", () => resetRefRow(key));
    document.getElementById(`tf-ref-text-${key}`).addEventListener("input", () => markRefCustom(key));
    document.getElementById(`tf-ref-lang-${key}`).addEventListener("change", () => markRefCustom(key));
    setRefRow(key, refDefaults[key] || {}, false);
  }
}

/** 감정 key의 표시 라벨(서버 기본값의 label, 없으면 key). */
function refLabel(key) {
  const d = refDefaults[key];
  return (d && d.label) ? t(d.label) : key;      // 서버 감정 라벨(원문) — 표에 있으면 번역
}

// 서버에서 기본값 1회 수신 — 이미 사용자 지정인 행은 건드리지 않고 기본 행만 채운다.
/** GET /api/tts/ref-audio/defaults로 감정 목록·기본값·언어 목록을 1회 받아 다시 그린다(사용자 지정 행은 보존). */
export async function loadRefDefaults() {
  let out;
  try {
    out = await api.get("/api/tts/ref-audio/defaults");
  } catch (err) {
    const message = t("기본 목소리 정보를 불러오지 못했습니다: {0}", tErr(err));
    appendLog({ channel: "system", css: "log-warning", message });
    notify(message, "log-warning");       // 다른 탭에서도 보이게(보고서 U1)
    for (const key of refKeys) {                 // 행은 그대로, 기본값 칸은 비운 채 사유만
      const el = document.getElementById(`tf-ref-warn-${key}`);
      if (el) el.textContent = t("기본값을 불러오지 못했습니다");
    }
    return;
  }
  const emotions = (out && out.emotions) || [];
  if (out && Array.isArray(out.langs) && out.langs.length) PROMPT_LANGS = out.langs.map(String);
  if (emotions.length) {
    refKeys = emotions.map((e) => e.key);
    refDefaults = {};
    for (const e of emotions) refDefaults[e.key] = e;
  }
  // 키 순서/언어 목록이 바뀌었을 수 있으므로 다시 그리되, 사용자 지정 행은 값 보존
  const keep = collectRefOverrides();
  renderRefRows();
  applyRefOverrides(keep);
}

/** 감정 key의 행 요소(.tf-ref-row). */
function refRow(key) {
  return document.querySelector(`.tf-ref-row[data-key="${key}"]`);
}

/** 감정 key 행의 지금 값 {label, custom, path, text, lang} — [미리 듣기]가 저장하지 않은 값 그대로 쓴다(preview.js). */
export function rowValues(key) {
  const row = refRow(key);
  return {
    label: refLabel(key),
    custom: Boolean(row && row.dataset.custom === "1"),
    path: document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "",
    text: document.getElementById(`tf-ref-text-${key}`).value,
    lang: document.getElementById(`tf-ref-lang-${key}`).value,
  };
}

/** 기본 화면 [미리 듣기] — 첫 감정 줄(보통 '기본')의 지금 값으로 미리 듣는다(preview.js — 요청·재생 중이면 무시). */
export function previewFirst() {
  if (refKeys.length) preview.playPreview(refKeys[0], rowValues(refKeys[0]));
}

/** 행에 경로·대사·언어를 넣고 사용자 지정/기본 상태(배지·회색·[기본으로] 활성)를 맞춘다. */
function setRefRow(key, item, custom) {
  const row = refRow(key);
  if (!row) return;
  const path = item.path ? String(item.path) : "";
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = path;
  pathEl.value = path ? basename(path) : "";
  // 풍선 도움말 — 기본 목소리는 프로그램 안 파일이라 파일 이름만(내부 경로 …\Lib\GptSoVits\…를 보이지 않는다), 직접 고른 파일은 그 전체 경로
  pathEl.title = custom ? path : basename(path);
  document.getElementById(`tf-ref-text-${key}`).value = item.text ? String(item.text) : "";
  setSelect(`tf-ref-lang-${key}`, item.lang || "ko");
  row.dataset.custom = custom ? "1" : "";
  pathEl.classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-text-${key}`).classList.toggle("muted", !custom);
  document.getElementById(`tf-ref-badge-${key}`).textContent = custom ? t("사용자") : t("기본");
  document.getElementById(`tf-ref-reset-${key}`).disabled = !custom;
  document.getElementById(`tf-ref-warn-${key}`).textContent = "";
}

/** 사용자가 손댄 행을 사용자 지정 상태로 바꾼다(이미 지정이면 무시). */
function markRefCustom(key) {
  const row = refRow(key);
  if (!row || row.dataset.custom === "1") return;
  row.dataset.custom = "1";
  document.getElementById(`tf-ref-path-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-text-${key}`).classList.remove("muted");
  document.getElementById(`tf-ref-badge-${key}`).textContent = t("사용자");
  document.getElementById(`tf-ref-reset-${key}`).disabled = false;
}

/** 행 하나를 서버 기본값으로 되돌린다. */
function resetRefRow(key) {
  setRefRow(key, refDefaults[key] || {}, false);
}

// "전부 기본으로" 버튼 — 모든 행을 서버 기본값으로 되돌린다 (기존 init의 클릭 핸들러 본문)
/** [전부 기본으로] — 모든 행을 서버 기본값으로 되돌린다. */
export function resetAllRefRows() {
  refKeys.forEach((k) => resetRefRow(k));
}

/** [찾기] — 서버 파일 선택기(pickFile)로 .wav를 골라 행에 넣고 사용자 지정으로 표시한다. 사용자 지정 행은 그 파일의 폴더에서,
 * 기본 행은 사용자 폴더에서 연다(선택기의 빈 시작점 — 미리 듣기는 사용자 폴더 안의 파일을 받는다, 보고서 F18). */
async function onRefBrowse(key) {
  const row = refRow(key);
  const cur = row && row.dataset.custom === "1" ? (document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "") : "";
  const picked = await pickFile({ exts: [".wav"], start: cur ? dirOf(cur) : "" });
  if (!picked) return;
  const pathEl = document.getElementById(`tf-ref-path-${key}`);
  pathEl.dataset.fullPath = picked;
  pathEl.value = basename(picked);
  pathEl.title = picked;
  markRefCustom(key);
}

// 사용자 지정 행만 모은다 — 없으면 {} (= 서버의 덮어쓰기 전부 삭제)
/** 사용자 지정 행만 {key: {path, text, lang}}로 모은다(없으면 빈 객체). */
export function collectRefOverrides() {
  const out = {};
  for (const key of refKeys) {
    const row = refRow(key);
    if (!row || row.dataset.custom !== "1") continue;
    out[key] = {
      path: document.getElementById(`tf-ref-path-${key}`).dataset.fullPath || "",
      text: document.getElementById(`tf-ref-text-${key}`).value,
      lang: document.getElementById(`tf-ref-lang-${key}`).value,
    };
  }
  return out;
}

/** 저장된 TTS_REF_AUDIO_OVERRIDES를 행에 반영한다 — 있는 키는 사용자 지정, 나머지는 기본값. */
export function applyRefOverrides(overrides) {
  const dict = (overrides && typeof overrides === "object") ? overrides : {};
  for (const key of refKeys) {
    const item = dict[key];
    if (item && typeof item === "object") setRefRow(key, item, true);
    else setRefRow(key, refDefaults[key] || {}, false);
  }
}

// 저장 응답(과 프로필 불러오기 — 새로 읽은 뒤 ttsfilter.js가 넘긴다)의 경고/거부 사유를 감정 키로 찾아 행 옆에 표시한다. items 원소는 서버 템플릿
// {tpl, args}(사유를 번역해 표시 — 틀은 공용 voice_file_notes.js REF_MSG_TPL) — 템플릿이 아닌 글(네트워크 오류 등)은 행과 무관해 건너뛴다
// (사이드바 알림이 이미 보인다). 프로필 불러오기가 감싼 꼴("{0} (이 감정은 기본 목소리로 둡니다)")은 감싼 말까지 단다.
/** 저장 응답·프로필 불러오기의 경고·거부 사유를 감정별 행 옆에 표시한다(서버 템플릿 {tpl, args}만 — 감정 키는 그 틀의 args[2]). */
export function showRefWarnings(items) {
  for (const key of refKeys) {
    const el = document.getElementById(`tf-ref-warn-${key}`);
    if (el) el.textContent = "";
  }
  let shown = false;
  /** 감정 key 행의 경고 칸에 문구를 덧붙인다. */
  const add = (key, msg) => {
    const el = document.getElementById(`tf-ref-warn-${key}`);
    if (!el || !msg) return;
    el.textContent = el.textContent ? `${el.textContent} · ${msg}` : msg;
    shown = true;
  };
  for (const w of items || []) {
    const part = refPart(w);
    if (!part) continue;   // 행과 무관한 조각(형식 오류·글 등)
    const reason = part.args[1];
    const text = reason && typeof reason === "object" ? tMeta(reason) : t(String(reason ?? ""));
    add(String(part.args[2]), part === w ? text : t(w.tpl, text));   // 줄 앞의 감정 이름은 줄이 이미 말한다
  }
  // 경고가 붙은 줄은 접힌 '캐릭터 목소리 바꾸기' 안에 있다 — 펼쳐 보인다
  const fold = document.getElementById("tf-ref-fold");
  if (shown && fold) fold.open = true;
}
