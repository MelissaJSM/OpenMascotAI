// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/clipboard.js
// 클립보드에 글 넣기 — navigator.clipboard가 막혀 있으면(pywebview 일부·보안 문맥이 아닌 창) 숨긴 textarea + execCommand("copy")로.
// 부르는 곳: tabs/monitoring/diag_copy.js([진단 정보 복사]), tabs/logs.js(로그창 [복사] — 2단계). 탭 모듈을 import하지 않는다.
// EN: Copies text to the clipboard with an execCommand fallback. Shared by "copy diagnostics" and the log panes' copy buttons.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 클립보드에 글을 넣는다 — navigator.clipboard가 막혀 있으면 숨긴 textarea + execCommand로. 둘 다 실패하면 던진다. */
export async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return;
  } catch (_) { /* 아래 대체 경로 */ }
  const ta = document.createElement("textarea");
  ta.value = text;
  ta.style.position = "fixed";
  ta.style.opacity = "0";
  document.body.appendChild(ta);
  ta.select();
  const ok = document.execCommand("copy");
  ta.remove();
  if (!ok) throw new Error(t("클립보드에 넣지 못했습니다"));
}
