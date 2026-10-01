// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/notice.js
// 사이드바 결과 알림(보고서 U1) — [설정 적용] 바로 위 한 줄(index.html #result-notice). 작업 결과가 모니터링 탭 로그에만
// 남아 다른 탭에서는 거부·실패가 보이지 않던 문제를 메운다. 성공 초록·경고 노랑·실패 빨강이고, 성공·경고는 잠시 뒤
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 모니터링 탭으로 간다(로그에 자세한 줄).
// 부르는 곳: 각 탭의 log() 래퍼·main.js(설정 적용 결과·새로 읽은 뒤 안내). 서버 WS 로그는 여기로 오지 않는다 —
// 서버 경고마다 알림이 뜨지 않게(모니터링 appendLog는 그대로 로그창만 채운다). 탭 모듈을 import하지 않는다.
// EN: Sidebar result notice above the Apply button — success/warning fade after a few seconds, failures stay until
//     dismissed; clicking the text opens the monitoring tab. Called from each tab's log() wrapper and main.js only
//     (never from the server log stream). Imports no tab module, so any module may import it.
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

/** 글 클릭 → 모니터링 탭(자세한 줄은 System 로그에), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다. */
function wire(p) {
  if (wired) return;
  wired = true;
  p.text.addEventListener("click", () => {
    const btn = document.querySelector('.nav-btn[data-tab="monitoring"]');
    if (btn) btn.click();
  });
  p.close.addEventListener("click", dismiss);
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
  p.text.title = t("눌러서 모니터링 탭의 로그로 이동");
  p.box.title = text;                 // 세 줄을 넘는 긴 문구도 마우스를 올리면 전부 보인다
  p.box.className = `result-notice notice-${kind}`;
  p.box.setAttribute("role", kind === "error" ? "alert" : "status");
  p.box.hidden = false;
  clearTimeout(timer);
  timer = LIFETIME_MS[kind] ? setTimeout(dismiss, LIFETIME_MS[kind]) : null;
}

/** 알림을 닫는다([✕]·시간 만료). */
export function dismiss() {
  clearTimeout(timer);
  timer = null;
  const p = parts();
  if (p) p.box.hidden = true;
}
