// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/details.js
// '▸ 자세히' 접힘 상자 공용(공통 설계 2026-10-13 user-centered-ui §5-4 — 기술 원문·코드는 여기에만, 스펙 control-panel-ui §9-1) —
// <details class="more" data-detail>. data-detail 안은 기본 화면 글 검사(scripts/ui/collect_panel.py)가 모으지 않는다. 글은
// textContent로만 넣는다(서버 원문·경로·근거 줄). 펼침 표시(▸/▾)는 style.css가 그린다. 탭 모듈을 import하지 않는다.
// 부르는 곳: tabs/monitoring.js(데이터 열기 실패 카드), tabs/monitoring/problem_card.js('문제' 카드), tabs/monitoring/setup_card.js('처음 설정'
// 대화 모델 단계), tabs/monitoring/status_card.js(대화 모델 이유 줄 — 서버 원문), tabs/llm/api_view.js([연결 확인] 결과), tabs/llm/estimate.js
// (메모리 예상 실패 원문), tabs/library/rows.js(다운로드 줄 — 원래 이름·빌드·실패 원문), tabs/character.js([컨셉 만들기] 결과 — 서버 원문),
// tabs/character/profiles.js(프로필 목록을 못 읽었을 때), tabs/memory.js(기억 탭 카드마다 결과 줄 원문), tabs/sql/lines.js(데이터 탭 카드
// 결과 줄 — 서버 사유 원문), tabs/update.js('최신 버전' 줄과 결과 줄 — 확인·업데이트 실패 원문), tabs/ttsfilter/preview.js(미리 듣기 실패 —
// 받은 경로·합성 실패 원문).
// EN: Shared "Details" fold (<details class="more" data-detail>) — technical text lives only here and the simple-view collector
//     skips it. Text is inserted with textContent only.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 접힌 상자 HTML — 처음엔 숨김(글이 생기면 fillMore가 보인다). id는 상자, `${id}-body`는 글 자리. 고정 문구뿐. */
export function moreHtml(id) {
  return `<details class="more" id="${id}" data-detail hidden><summary>${t("자세히")}</summary>` +
    `<div class="more-body" id="${id}-body"></div></details>`;
}

/**
 * 상자 글을 채운다 — lines(문자열 목록, 빈 것은 뺀다)는 한 줄씩, raw(문자열 목록 — 근거 원문 줄)는 고정폭 칸 하나에.
 * 둘 다 비면 상자를 숨기고 접는다. 전부 textContent라 서버 글이 HTML로 해석되지 않는다.
 */
export function fillMore(id, lines = [], raw = []) {
  const box = document.getElementById(id);
  const body = document.getElementById(`${id}-body`);
  if (!box || !body) return;
  const text = lines.filter((x) => typeof x === "string" && x.trim());
  const rawLines = raw.filter((x) => typeof x === "string" && x.trim());
  body.replaceChildren();
  for (const line of text) {
    const div = document.createElement("div");
    div.textContent = line;
    body.appendChild(div);
  }
  if (rawLines.length) {
    const pre = document.createElement("pre");
    pre.className = "more-raw";
    pre.textContent = rawLines.join("\n");
    body.appendChild(pre);
  }
  box.hidden = !text.length && !rawLines.length;
  if (box.hidden) box.open = false;
}
