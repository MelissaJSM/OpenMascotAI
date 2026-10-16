// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/notice.js
// 사이드바 결과 알림(보고서 U1) — [설정 적용] 바로 위 한 줄(index.html #result-notice). 작업 결과가 로그창에만
// 남아 다른 탭에서는 거부·실패가 보이지 않던 문제를 메운다. 성공 초록·경고 노랑·실패 빨강이고, 성공·경고는 잠시 뒤
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 간다 —
// 고급 전용 탭이라 '고급 설정 보기'가 꺼져 버튼이 숨어 있으면 아무 데도 가지 않고 누를 수 있는 모양도 Tab 순서도 뺀다(tabindex -1 ·
// aria-disabled — 화면 낭독기에 쓸 수 없는 버튼으로 읽힌다. 홈 단계 — 홈에는 로그가 없다. 서버 문제는 홈 '문제' 카드가 따로 보인다,
// 스펙 2026-10-13 control-panel-ui §2·§3-3).
// 부르는 곳: 각 탭의 log() 래퍼·main.js(설정 적용 결과·새로 읽은 뒤 안내, '고급 설정 보기'를 끄면 막힌 고급 칸의 알림을 쉬운 이름으로 바꿔 쓰기 —
// rewriteNotice). 서버 WS 로그는 여기로 오지 않는다 — 서버 경고마다 알림이 뜨지 않게(logs.js appendLog는 그대로 로그창만 채운다).
// 탭 모듈을 import하지 않는다.
// EN: Sidebar result notice above the Apply button — success/warning fade after a few seconds, failures stay until
//     dismissed; clicking the text opens the logs tab (while that advanced-only tab is hidden the text does nothing, is skipped
//     by Tab and is marked aria-disabled - never `disabled`, which would dim it).
//     Called from each tab's log() wrapper and main.js only (never from the server log stream). Imports no tab module.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

// 로그 css 클래스 → 알림 종류. 여기 없는 클래스(log-info·log-debug)는 결과가 아니라 진행 안내라 알리지 않는다.
const KINDS = { "log-success": "ok", "log-warning": "warn", "log-error": "error", "log-critical": "error" };
// 저절로 사라지기까지(ms) — 실패(error)는 없다: 사용자가 닫을 때까지 남는다.
const LIFETIME_MS = { ok: 5000, warn: 10000 };

let timer = null;      // 저절로 닫는 타이머
let wired = false;     // 클릭·닫기 배선을 한 번만

/** #result-notice 요소들(없으면 null) — 프로그램 종료로 body가 비워진 뒤에도 죽지 않게 매번 찾는다. */
function parts() {
  const box = document.getElementById("result-notice");
  if (!box) return null;
  return { box, text: box.querySelector(".notice-text"), msg: box.querySelector(".notice-msg"),
           close: box.querySelector(".notice-close") };
}

/** '기록·진단' 탭 버튼 — 지금 보이면('고급 설정 보기' 켬) 그 버튼, 숨었거나 없으면 null. */
function logsButton() {
  const btn = document.querySelector('.nav-btn[data-tab="logs"]');
  // main.js showTab과 같은 판정(getClientRects) — notice.js는 main.js를 import하지 않는 말단 모듈
  return btn && btn.getClientRects().length > 0 ? btn : null;
}

/** 결과 알림 글의 풍선·모양·접근성 — '기록·진단'이 보일 때만 "눌러서 … 이동"과 누를 수 있는 모양(.linked — 밑줄·손가락)을 주고 Tab
 *  순서·버튼 읽기는 그대로 둔다. 아니면 속성을 지워 #result-notice의 전체 문구 풍선이 보이게("" 은 부모 풍선을 막는다) 하고 보통 글
 *  모양으로 — 누를 곳이 아니므로 Tab 순서에서 빼고(tabindex -1) 화면 낭독기에는 쓸 수 없는 버튼(aria-disabled)으로 읽히게 한다.
 *  disabled는 쓰지 않는다(button:disabled가 글을 흐리게 한다) — 글 자체는 #result-notice의 알림 영역(role)이 읽어 준다. */
function syncHint(p) {
  const linked = Boolean(logsButton());
  p.text.classList.toggle("linked", linked);
  if (linked) {
    p.text.title = t("눌러서 기록·진단 탭의 서버 기록으로 이동");
    p.text.removeAttribute("tabindex");
    p.text.removeAttribute("aria-disabled");
  } else {
    p.text.removeAttribute("title");
    p.text.setAttribute("tabindex", "-1");
    p.text.setAttribute("aria-disabled", "true");
  }
}

/**
 * 글 클릭 → '기록·진단' 탭(자세한 줄은 System 로그에 — 숨어 있으면 아무 데도 가지 않는다), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다.
 * '고급 설정 보기'를 켜고 끌 때(window의 oma:view-changed, view.js)는 풍선을 다시 맞춘다 — 알림이 떠 있는 채로 전환해도 낡은 풍선이 남지 않게.
 */
function wire(p) {
  if (wired) return;
  wired = true;
  p.text.addEventListener("click", () => {
    // 기본 보기(기록·진단 숨김)에서는 가지 않는다 — 홈에는 로그가 없어 홈으로 보내면 눌러도 아무것도 안 보였다(2단계 최종 검토)
    const btn = logsButton();
    if (btn) btn.click();
  });
  p.close.addEventListener("click", dismiss);
  window.addEventListener("oma:view-changed", () => {
    const now = parts();            // 매번 다시 찾는다 — 처음 배선한 요소가 사라졌어도 죽지 않게
    if (now && now.text) syncHint(now);
  });
}

/**
 * 결과 한 줄을 사이드바 알림에 보인다. css는 로그 클래스(log-success·log-warning·log-error·log-critical) —
 * 그 밖의 클래스나 빈 문구는 무시한다. 이미 번역된 문구를 받는다(textContent로만 넣는다).
 */
export function notify(message, css) {
  const kind = KINDS[css];
  const p = parts();
  if (!kind || !message || !p || !p.text || !p.msg || !p.close) return;
  wire(p);
  const text = String(message);
  p.msg.textContent = text;
  syncHint(p);                        // 글 풍선 — '기록·진단'이 보일 때만 이동 안내, 숨었으면 속성을 지워 아래 전체 문구 풍선이 보이게
  p.box.title = text;                 // 세 줄을 넘는 긴 문구도 마우스를 올리면 전부 보인다
  p.box.className = `result-notice notice-${kind}`;
  p.box.setAttribute("role", kind === "error" ? "alert" : "status");
  p.box.hidden = false;
  clearTimeout(timer);
  timer = LIFETIME_MS[kind] ? setTimeout(dismiss, LIFETIME_MS[kind]) : null;
}

/** 지금 보이는 알림이 from 글이면 to 글로 바꿔 쓴다(종류·남은 시간은 그대로) — 같은 일을 지금 화면에 맞는 말로 다시 할 때(main.js — '고급 설정
 *  보기'를 끄면 [설정 적용]을 막은 고급 칸의 이름표가 든 알림을 쉬운 이름으로). 다른 알림으로 바뀌었거나 닫혔으면 아무것도 하지 않는다. 바꿨으면 true. */
export function rewriteNotice(from, to) {
  const p = parts();
  if (!p || !p.msg || p.box.hidden || !to || p.msg.textContent !== String(from)) return false;
  const text = String(to);
  p.msg.textContent = text;
  p.box.title = text;
  return true;
}

/** 알림을 닫는다([✕]·시간 만료). */
export function dismiss() {
  clearTimeout(timer);
  timer = null;
  const p = parts();
  if (p) p.box.hidden = true;
}
