// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/diag_bundle.js
// 홈 '문제' 카드와 '기록·진단' 탭의 [진단 묶음 저장](보고서 F12) — 설명서 server/monitoring.md "진단 묶음 저장" 절의 화면.
// 누르면 먼저 GET /api/diagnostics/bundle/preview로 묶음에 들어갈 파일을 글로 받아 미리보기 창(modal.js)에 보인다 — 파일마다
// 접힌 칸(<details>, 줄 수·가린 자리 수)이고, 가린 자리(서버 redact의 자리 글자)는 노란 표시다. 창의 [저장]이
// GET /api/diagnostics/bundle(zip)을 fetch로 받아 상태를 확인한 뒤 blob으로 저장한다(download.js — 오류 JSON이 파일이 되지 않게).
// 미리보기 뒤에는 바로 저장하라고 안내한다(그 사이 새 로그 줄이 더 들어갈 수 있고, 그 줄도 같은 규칙으로 가려진다).
// 파일 내용은 서버 글이라 textContent·텍스트 노드로만 넣는다.
// 미리보기를 받는 동안의 [진단 묶음 저장]과 zip을 받는 동안의 창 [저장]은 disabled가 아니라 바쁨(busy.js — 계획 6 마무리): 누른 포커스가 버튼에
// 남아 창이 그 버튼을 연 자리로 기억하고(닫으면 그리로 — modal.js), [저장]이 실패해도 포커스는 [저장]에 남는다(예전에는 body로 떨어졌다).
// 바쁜 동안 또 누른 것은 무시한다. 연 자리를 기억하지 못한 창(확인 창이 떠 있는 동안 늦게 열린 미리보기 — 연 자리가 그 확인 창의 버튼이다)도
// 닫으면 누른 버튼으로 돌아온다(fallback). [저장] 실패는 창 안 알림 줄과 System 로그에만 둔다(6단계 최종 검토 — 사용자 대신 정한 결정: 창이 떠
// 있는 동안 사이드바 알림은 inert라 화면 낭독기가 읽지 못하고, 같은 실패가 보이는 두 곳에 겹쳐 떴다). 창이 닫힌 뒤의 결과(저장함·미리보기를 못
// 받음)는 예전처럼 결과 한 줄(System 로그 + 사이드바 알림).
// 부르는 곳: tabs/monitoring.js([진단 묶음 저장] 버튼 → openBundlePreview — '기록·진단' 탭의 같은 버튼은 window 이벤트로 모니터링을 거친다).
// EN: "Save diagnostics bundle" — previews the bundle files first (collapsible per file, masked spots highlighted), then the
//     dialog's Save fetches the zip, checks the status and saves it as a blob. Both buttons go busy (busy.js — aria-disabled,
//     focus stays) instead of disabled while they wait, extra presses are ignored, the pressed button is the window's focus
//     fallback, and a Save failure is shown only inside the window and in the System log (the sidebar notice is inert while
//     the window is open); results after the window closes still use the report line (System log + sidebar notice).
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { fetchFile, saveBlob } from "../../download.js";
import { openModal } from "../../modal.js";
import { t, tErr } from "../../i18n.js";

// 서버 redact가 가린 자리에 쓰는 글자(Core/manager/redact.py — 정적 테스트가 대조한다). 파일 내용이라 화면 언어와 무관하게 늘 이 글자다
const MASKS = ["<사용자>", "<비밀값>", "<대화 가림>", "<설정됨>"]; // loc-ignore — 서버 redact 자리 글자(파일 내용, 번역 대상 아님)
const MASK_RE = new RegExp(MASKS.map((m) => m.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).join("|"), "g");

/**
 * [진단 묶음 저장] — 미리보기를 받아 창을 연다. 창의 [저장]이 zip을 받아 저장하고, [닫기]·Esc는 아무것도 저장하지 않는다.
 * opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림 — 창이 없을 때·닫힌 뒤). opts.log(message, css) — System 로그에만 한 줄(창이
 * 떠 있는 동안의 [저장] 실패 — 창 안 알림 줄이 알린다). opts.button — 누른 버튼(미리보기를 받는 동안 바쁨 — 포커스가 남아 창을 닫으면 그리로
 * 돌아온다, 창의 fallback이기도 하다. 없으면 홈 '문제' 카드의 버튼). 바쁜 동안 또 누른 것은 무시한다. 미리보기를 못 받으면 사유만 알린다.
 */
export async function openBundlePreview(opts = {}) {
  const report = typeof opts.report === "function" ? opts.report : () => {};
  const log = typeof opts.log === "function" ? opts.log : () => {};
  const button = opts.button || document.getElementById("mon-diag-bundle");
  if (isBusy(button)) return;
  setBusy(button, true);
  let data;
  try {
    data = await api.get("/api/diagnostics/bundle/preview");
  } catch (err) {
    report(t("진단 묶음을 미리 보지 못했습니다: {0}", tErr(err)), "log-error");
    return;
  } finally {
    setBusy(button, false);
  }
  // 연 자리를 기억하지 못했으면(확인 창이 떠 있는 동안 늦게 열린 창 — 연 자리가 그 확인 창의 버튼이라 닫힐 때 사라진다) 닫은 뒤 포커스는 누른 버튼
  openModal({
    title: t("진단 묶음 미리보기"),
    body: previewBody(data),
    actions: [
      { label: t("저장"), cls: "accent", onClick: (close, b, say) => saveBundle(close, b, say, report, log) },
      { label: t("닫기") },
    ],
    fallback: button,
  });
}

/** 안내 문단 한 개(번역된 글을 textContent로). */
function note(text) {
  const p = document.createElement("p");
  p.className = "muted bundle-note";
  p.textContent = text;
  return p;
}

/** 미리보기 본문 — 저장될 파일 이름·안내 두 줄·파일별 접힌 칸. */
function previewBody(data) {
  const wrap = document.createElement("div");
  const files = Array.isArray(data && data.files) ? data.files : [];
  wrap.append(
    note(t("저장할 파일: {0} — 아래 파일 {1}개가 zip 하나에 들어갑니다. 파일 이름을 눌러 내용을 펼쳐 보세요.",
           (data && data.filename) || "", files.length)),
    note(t("대화 기록과 기억, API 키·접속 코드 값은 들어가지 않습니다. 로그 속 대화 문장은 <대화 가림>, 이름·컨셉 같은 개인 설정은 <설정됨>, 비밀값처럼 보이는 글은 <비밀값>, 경로 속 사용자 폴더 이름은 <사용자>로 가려집니다(노란 표시).")),
    note(t("미리보기를 본 뒤에는 바로 저장하세요. 그 사이 새 로그 줄이 더 들어갈 수 있고, 그 줄도 같은 규칙으로 가려집니다.")),
  );
  for (const f of files) wrap.appendChild(fileDetails(f));
  return wrap;
}

/** 글의 줄 수(끝 줄바꿈은 줄로 세지 않는다). */
function lineCount(text) {
  if (!text) return 0;
  const n = text.split("\n").length;
  return text.endsWith("\n") ? n - 1 : n;
}

/** 파일 하나의 접힌 칸 — 이름·줄 수·가린 자리 수, 펼치면 내용(가린 자리는 <mark>). README는 자리 글자를 설명할 뿐이라 세지 않는다. */
function fileDetails(f) {
  const name = String((f && f.name) || "");
  const text = String((f && f.text) ?? "");
  const explains = /^README/i.test(name);
  const masked = explains ? 0 : (text.match(MASK_RE) || []).length;
  const det = document.createElement("details");
  det.className = "bundle-file";
  const sum = document.createElement("summary");
  sum.textContent = name;
  const meta = document.createElement("span");
  meta.className = "muted";
  meta.textContent = masked ? t("{0}줄 · 가린 자리 {1}곳", lineCount(text), masked) : t("{0}줄", lineCount(text));
  sum.append(" ", meta);
  const pre = document.createElement("pre");
  pre.tabIndex = 0;                   // 키보드로 와서 화살표로 굴려 읽는다(보고서 U14)
  if (explains) pre.textContent = text;
  else fillHighlighted(pre, text);
  det.append(sum, pre);
  return det;
}

/** pre에 글을 넣되 가린 자리(MASKS)만 <mark>로 감싼다 — 전부 텍스트 노드라 서버 글이 HTML로 해석되지 않는다. */
function fillHighlighted(pre, text) {
  let last = 0;
  for (const m of text.matchAll(MASK_RE)) {
    if (m.index > last) pre.appendChild(document.createTextNode(text.slice(last, m.index)));
    const mark = document.createElement("mark");
    mark.textContent = m[0];
    pre.appendChild(mark);
    last = m.index + m[0].length;
  }
  if (last < text.length) pre.appendChild(document.createTextNode(text.slice(last)));
}

/** 창의 [저장] — zip을 받아(상태 확인 뒤) 저장하고 창을 닫는다(그 뒤 결과 한 줄 — report: System 로그·사이드바 알림). 받는 동안 [저장]은
 *  바쁨(포커스가 남는다 — 또 누른 것은 무시). 실패하면 창은 그대로 두고 창 안 알림 줄(say)과 System 로그(log)에만 사유를 알린다 — 창이 떠
 *  있는 동안 사이드바 알림은 inert라 읽히지 않고, 보이는 두 곳에 같은 실패가 겹쳐 뜨지 않게. 포커스는 [저장]에 남는다. 받는 사이 창을
 *  닫았으면([닫기]·Esc — [저장]이 문서에서 떨어졌다) 창 안 줄이 없으니 결과 한 줄(report)로 알린다. */
async function saveBundle(close, button, say, report, log) {
  if (isBusy(button)) return;
  setBusy(button, true);
  say("");
  try {
    const { blob, filename } = await fetchFile("/api/diagnostics/bundle");
    saveBlob(blob, filename || "openmascotai-diagnostics.zip");
    close();
    report(t("진단 묶음을 저장했습니다: {0} — 보내기 전에 한 번 열어 확인하세요", filename || ""), "log-success");
  } catch (err) {
    setBusy(button, false);
    const line = t("진단 묶음을 저장하지 못했습니다: {0}", tErr(err));
    if (button.isConnected) {
      say(line);
      log(line, "log-error");
    } else {
      report(line, "log-error");
    }
  }
}
