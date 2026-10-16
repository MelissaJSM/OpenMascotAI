// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/preview.js
// 목소리·듣기 탭 '목소리' 카드 — 미리 듣기(보고서 F18, 결정 G6)와 말 속도(F24). 설명서 server/tts-filter-rag.md "미리 듣기"·"말 속도" 절.
//   · 기본 화면의 "미리 들을 문장" 줄과 [미리 듣기](listenHtml — 첫 감정 줄의 목소리로, ttsfilter.js가 ref_audio.previewFirst에
//     잇는다), '▸ 캐릭터 목소리 바꾸기' 안 감정 줄마다 [미리 듣기](ref_audio.js가 단다)와 미리 들을 수 있는 파일 안내(filesNoteHtml).
//   · 미리 듣기: [미리 듣기] → 그 줄의 지금 값(사용자 지정 행은 파일·대사·언어, 기본 행·파일을
//     비운 행은 내장 기본 목소리)과 아래 "미리 들을 문장"(비우면 서버가 정해 둔 인사말)·지금 고른 TTS 언어·말 속도(적용 전 값이어도)로
//     POST /api/tts/preview → 받은 wav를 <audio>로 재생한다(download.js fetchFile — 상태를 확인한 뒤에만 소리로 읽는다). 아무것도
//     저장하지 않는다. 요청·재생 중에는 다른 미리듣기를 막는다(요청 중 표시는 응답이 끝날 때만, 재생 중 표시는 재생기가 멈추거나
//     끝나면 풀린다 — 요청을 기다리며 옛 소리를 틀었다 멈춰도 요청이 겹치지 않는다).
//     거절(409 대화 중·합성 중, 503 서버·TTS 꺼짐·준비 전, 400 파일 위치, 502 합성 실패)은 서버의 사람 말 사유(detail_i18n)를
//     상태 줄과 알림에 보이고, 원문(받은 경로·합성 실패 사유 "HTTP 500" 등 — tech)은 상태 줄 아래 '▸ 자세히'와 System 로그 줄 끝에만 둔다
//     (계획 7). 파일은 사용자 폴더·내장 목소리 폴더·지금 쓰는 참조 음성 폴더 안의 .wav만 된다는 안내를 둔다
//     (파일 선택기는 사용자 폴더에서 열고 긴 경로를 준다 — 8.3 짧은 이름은 서버가 거부한다).
//   · 말 속도: 0.8~1.3, 0.05 단계, 기본 1.0 — 슬라이더(느리게–빠르게)와 숫자 칸("1.00배")이 같은 값을 가리키고 TTS_SPEED로
//     저장된다([설정 적용], 재시작 필요). 숫자 칸은 num_field 규칙(서버 NUMBER_RULES["TTS_SPEED"]와 같은 범위)으로 보고, 바꾼 값이
//     범위 밖이면 적용을 막는다.
// 부르는 곳: tabs/ttsfilter.js(speedHtml·listenHtml·filesNoteHtml·init·collectSpeed·applySpeed·speedProblems·markSpeedSaved)와
// tabs/ttsfilter/ref_audio.js(줄의 [미리 듣기] → playPreview).
// EN: Voice preview and speaking speed for the voice card — POST /api/tts/preview with the row's unsaved values, the
//     preview sentence, the chosen TTS language and the current speed; plays the wav, blocks overlapping previews and shows the
//     server's plain-language refusal. The 0.8–1.3 speed slider mirrors a number field validated like the server rule.
// ──────────────────────────────────────────────────────────────────────────────
import { setBusy } from "../../busy.js";
import { fillMore, moreHtml } from "../../details.js";
import { fetchFile } from "../../download.js";
import { settingAttrs } from "../../levels.js";
import { problemOf, rawOf, renderReason, revealField, sameValue } from "../../num_field.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMsg } from "../../i18n.js";

// 말 속도 칸 — 서버 config_service.NUMBER_RULES["TTS_SPEED"](server_config.TTS_SPEED_MIN~MAX)와 같다(정적 테스트가 대조한다)
const SPEED = { key: "TTS_SPEED", id: "tf-speed-value", label: "말 속도", min: 0.8, max: 1.3, step: 0.05, def: 1.0 }; // loc-key

// 겹치는 미리듣기를 막는 두 표시 — 요청 중(requesting)은 요청 수명에 묶여 응답이 끝날 때만 풀리고, 재생 중(playing)은 재생기의
// 재생·멈춤·끝·오류를 따른다. 둘 중 하나라도 켜져 있으면 모든 [미리 듣기]를 '바쁨'(공용 busy.js setBusy — aria-disabled + .is-busy)으로
// 둔다 — 요청을 기다리는 동안 재생기로 옛 소리를 틀었다 멈춰도 요청 중 표시는 그대로라 새 요청이 겹치지 않는다(검토 W3 #4). disabled가
// 아닌 까닭: 방금 누른 버튼이 disabled가 되면 키보드 사용자의 포커스가 body로 떨어진다(바쁜 동안의 누름은 playPreview가 무시한다).
let requesting = false;
let playing = false;
let audioUrl = "";           // 지금 <audio>에 물린 객체 URL — 새 소리를 받으면 놓는다
let playingLabel = "";       // 지금 들려주는 감정 이름(상태 줄)
let savedSpeed = SPEED.def;  // 마지막으로 불러오거나 저장한 말 속도 — 바꾸지 않은 저장값은 막지 않는다(num_field 규칙)

/** System 로그창(고급 '기록·진단'의 서버 기록)에만 한 줄 — tech(원문 — 받은 경로·합성 실패 사유)가 있으면 줄 끝에 붙인다. 상태 줄은 다음 미리
 *  듣기가 덮으므로 원인을 나중에 찾을 수 있게(데이터 탭 lines.js say와 같다). 사이드바 알림은 띄우지 않는다 — 결과는 카드의 상태 줄(role="status")
 *  한 곳이다(예전에는 두 곳에서 화면 낭독기가 같은 말을 두 번 읽었다 — 관리 패널 5a 최종 검토, 계획 8). */
function logLine(message, css = "log-info", tech = "") {
  appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });
}

/** '목소리' 카드의 미리 듣기 줄 — 문장 칸·[미리 듣기](첫 감정 줄의 목소리 — ttsfilter.js가 배선)·재생기·상태 줄·안내. 고정 문구뿐. */
export function listenHtml() {
  return `
      <div class="row tf-preview-row">
        <label for="tf-preview-sentence">${t("미리 들을 문장")}</label>
        <input type="text" id="tf-preview-sentence" class="grow" maxlength="200" autocomplete="off"
               placeholder="${t("비우면 정해 둔 인사말을 읽습니다")}">
        <button id="tf-preview-play" class="tf-ref-preview">${t("미리 듣기")}</button>
        <audio id="tf-preview-audio" controls hidden></audio>
      </div>
      <div class="row"><span id="tf-preview-status" class="muted" role="status"></span></div>
      ${moreHtml("tf-preview-more")}
      <div class="card-note">${t("미리 듣기는 아무것도 저장하지 않습니다. 서버가 켜져 있고 목소리를 켜 두어야 하며, 캐릭터가 대답하는 중에는 잠시 기다려야 합니다.")}</div>`;
}

/** '▸ 캐릭터 목소리 바꾸기' 안에 넣는 안내 — 미리 들을 수 있는 파일 자리(서버가 그 밖의 파일은 거부한다). 고정 문구뿐. */
export function filesNoteHtml() {
  return `
          <div class="card-note">${t("미리 들을 수 있는 파일은 사용자 폴더, 기본 목소리 폴더, 지금 쓰는 목소리 파일의 폴더 안에 있는 .wav뿐입니다 — 다른 곳의 파일은 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요.")}</div>`;
}

/** 말 속도 묶음 — 느리게–빠르게 슬라이더·숫자 칸("1.00배", 사유 줄)·안내. 목소리를 끄면 ttsfilter.js가 묶음을 잠근다. */
export function speedHtml() {
  return `
      <div class="row">
        <fieldset id="tf-speed-group" class="grow" ${settingAttrs("TTS_SPEED")}><legend>${t(SPEED.label)}</legend>
          <div class="row">
            <span class="muted">${t("느리게")}</span>
            <input type="range" id="tf-speed" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def}"
                   aria-label="${t(SPEED.label)}">
            <span class="muted">${t("빠르게")}</span>
            <input type="number" id="${SPEED.id}" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def.toFixed(2)}"
                   style="width:80px" aria-label="${t("말 속도 값")}" aria-describedby="${SPEED.id}-reason"><span class="field-unit">${t("배")}</span>
            <span class="num-reason" id="${SPEED.id}-reason"></span>
          </div>
          <div class="card-note">${t("1.00배가 보통 빠르기입니다(0.80~1.30배). 빠르기만 바뀌고 목소리 높이는 그대로입니다.")}</div>
        </fieldset>
      </div>`;
}

/** 슬라이더가 화면 낭독기에 읽히는 말 — "1.00배"(영어 "1.00x"). 슬라이더 값만 읽으면 단위 없는 "1.05"로 들린다. 값이 바뀔 때마다 맞춘다. */
function syncSliderText() {
  const range = document.getElementById("tf-speed");
  range.setAttribute("aria-valuetext", `${Number(range.value).toFixed(2)}${t("배")}`);
}

/** 슬라이더·숫자 칸을 서로 묶고 재생기 이벤트(재생·멈춤·끝·오류 → 재생 중 표시만)를 배선한다. ttsfilter.js init이 한 번 부른다. */
export function init() {
  const range = document.getElementById("tf-speed");
  const value = document.getElementById(SPEED.id);
  range.addEventListener("input", () => { value.value = Number(range.value).toFixed(2); renderSpeedReason(); syncSliderText(); });
  value.addEventListener("input", () => {
    const n = Number(value.value);
    if (value.value !== "" && Number.isFinite(n)) range.value = String(Math.min(SPEED.max, Math.max(SPEED.min, n)));
    syncSliderText();
  });
  value.addEventListener("change", renderSpeedReason);
  syncSliderText();
  const audio = document.getElementById("tf-preview-audio");
  audio.addEventListener("play", () => setPlaying(true));
  audio.addEventListener("pause", () => setPlaying(false));
  audio.addEventListener("ended", () => { setPlaying(false); if (!requesting) setStatus(t("{0} 미리 듣기를 마쳤습니다", playingLabel), "muted"); });
  audio.addEventListener("error", () => setPlaying(false));
}

/** 재생 중 표시를 바꾸고 버튼을 다시 그린다 — 재생기 이벤트만 부른다(요청 중 표시는 건드리지 않는다). */
function setPlaying(on) {
  playing = on;
  refreshButtons();
}

/** 모든 [미리 듣기]를 요청 중이거나 재생 중이면 '바쁨'(busy.js setBusy — aria-disabled + .is-busy, style.css가 흐리게)으로 두고, 둘 다
 *  아니면 푼다. 겹치는 요청은 playPreview가 막는다(바쁜 동안의 누름은 무시). disabled는 쓰지 않는다 — 방금 누른 버튼이 disabled가 되면
 *  키보드 사용자의 포커스가 body로 떨어져, 요청·재생이 끝난 뒤에도 Tab을 처음부터 다시 눌러야 한다. */
function refreshButtons() {
  const busy = requesting || playing;
  for (const b of document.querySelectorAll(".tf-ref-preview")) setBusy(b, busy);
}

/** 상태 줄 한 줄(css: muted·log-warning·log-error 등). */
function setStatus(text, css) {
  const el = document.getElementById("tf-preview-status");
  if (!el) return;
  el.className = css || "muted";
  el.textContent = text;
}

/** 지금 말 속도 칸의 값 — 숫자로 읽히면 그 값, 비었거나 숫자가 아니면 null(미리듣기는 서버의 저장값을 쓴다). */
function speedForPreview() {
  const raw = rawOf(document.getElementById(SPEED.id));
  const n = Number(raw);
  return String(raw).trim() !== "" && Number.isFinite(n) ? n : null;
}

/**
 * 감정 key 한 줄을 미리 듣는다 — row는 ref_audio.js rowValues(key)의 {label, custom, path, text, lang}. 요청·재생 중이면 무시한다.
 * 사용자 지정 행은 그 파일·대사·언어를, 기본 행(또는 파일을 비운 행)은 내장 기본 목소리를 쓴다. 문장·합성 언어·말 속도는 지금 화면 값.
 */
export async function playPreview(key, row) {
  if (requesting || playing) return;
  requesting = true;                 // 요청 수명 — 아래 finally에서만 푼다(재생기 이벤트는 건드리지 않는다)
  refreshButtons();
  try {
    playingLabel = (row && row.label) || key;
    const custom = Boolean(row && row.custom && row.path);
    const body = {
      emotion: key,
      path: custom ? row.path : "",
      text: custom ? (row.text || "") : "",
      lang: custom ? (row.lang || "ko") : "ko",
      sentence: document.getElementById("tf-preview-sentence").value.trim(),
      text_lang: document.getElementById("tf-language").value,
    };
    const speed = speedForPreview();
    if (speed !== null) body.speed = speed;
    setStatus(t("{0} 목소리를 만드는 중… 처음에는 몇 초 걸릴 수 있습니다", playingLabel), "muted");
    fillMore("tf-preview-more", []);       // 앞 실패의 원문을 거둔다
    let blob;
    try {
      ({ blob } = await fetchFile("/api/tts/preview", {
        method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }));
    } catch (err) {
      // 409(대화·합성 중)·503(서버·TTS 꺼짐·준비 전)은 기다리거나 켜면 되는 상태 — 노랑, 나머지는 빨강
      const css = err.status === 409 || err.status === 503 ? "log-warning" : "log-error";
      const tech = tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech");
      setStatus(tErr(err), css);
      fillMore("tf-preview-more", [tech]);   // 원문은 '▸ 자세히'와 System 로그(고급 '기록·진단') 줄 끝에만 — 상태 줄은 쉬운 사유
      logLine(t("미리 듣기: {0}", tErr(err)), css, tech);
      // 감정 줄에서 누른 [미리 듣기]면 이 상태 줄이 접기 위라 화면 밖일 수 있다 — 보이게 굴린다(포커스는 누른 버튼에 남는다)
      const line = document.getElementById("tf-preview-status");
      if (line) line.scrollIntoView({ block: "nearest" });
      return;
    }
    const audio = document.getElementById("tf-preview-audio");
    if (audioUrl) URL.revokeObjectURL(audioUrl);
    audioUrl = URL.createObjectURL(blob);
    audio.src = audioUrl;
    audio.hidden = false;
    setStatus(t("{0} 미리 듣기 — 재생 중", playingLabel), "log-success");
    try {
      await audio.play();            // 재생이 시작되면 "play" 이벤트가 재생 중 표시를 켠다
    } catch (_) {                    // 자동 재생이 막힌 창 — 재생기의 ▶로 들으면 된다
      setStatus(t("{0} 목소리를 만들었습니다 — 재생기의 ▶를 눌러 들어 보세요", playingLabel), "muted");
    }
  } finally {
    requesting = false;
    refreshButtons();
  }
}

// ── 말 속도(TTS_SPEED) — ttsfilter.js 모듈 계약이 부른다 ─────────────────────────
/** 말 속도 칸 옆 사유를 다시 그린다(바꾼 값이 범위 밖이면 빨강, 저장돼 있던 값이면 경고만). 상태를 돌려준다. */
function renderSpeedReason() {
  const input = document.getElementById(SPEED.id);
  return renderReason(SPEED, input, document.getElementById(`${SPEED.id}-reason`), savedSpeed);
}

/** 저장 본문 몫 — 숫자 칸의 값(비었거나 숫자가 아니면 기본 1.0 — 범위 밖은 그대로 보내 적용 전 검사가 막는다). 순수 읽기. */
export function collectSpeed() {
  const n = Number(document.getElementById(SPEED.id).value);
  return document.getElementById(SPEED.id).value.trim() !== "" && Number.isFinite(n) ? n : SPEED.def;
}

/** 설정 로드 값 → 슬라이더·숫자 칸. 저장돼 있던 값은 범위 밖이어도 그대로 보이고 경고만 단다(서버와 같은 규칙). */
export function applySpeed(v) {
  const n = Number(v);
  if (!Number.isFinite(n)) return;
  savedSpeed = n;
  document.getElementById(SPEED.id).value = n.toFixed(2);     // 1 → "1.00"(배속은 두 자리로 읽는다)
  document.getElementById("tf-speed").value = String(Math.min(SPEED.max, Math.max(SPEED.min, n)));
  syncSliderText();
  renderSpeedReason();
}

/** 적용 전 검사 — 바꾼 말 속도가 숫자가 아니거나 범위 밖이면 [{message, reveal}](main.js가 저장을 막고 칸을 보인다). */
export function speedProblems() {
  const input = document.getElementById(SPEED.id);
  const raw = rawOf(input);
  const problem = problemOf(SPEED, raw);
  if (!problem || sameValue(raw, savedSpeed)) return [];
  renderSpeedReason();
  return [{ message: t("{0}: {1}", t(SPEED.label), problem), reveal: () => revealField(input) }];
}

/** 저장이 끝난 뒤 — 보낸 값(value — ttsfilter.js onSaved가 넘기는 보낸 폼의 TTS_SPEED)을 새 저장값으로(바꾸지 않은 저장값은 막지 않는 규칙의
 *  기준). 지금 칸을 다시 읽지 않는다 — 저장하는 동안 고친 값은 저장값이 아니다(7단계 최종 검토). 숫자가 아니면(옛 호출) 지금 칸의 값. */
export function markSpeedSaved(value) {
  savedSpeed = typeof value === "number" && Number.isFinite(value) ? value : collectSpeed();
  renderSpeedReason();
}
