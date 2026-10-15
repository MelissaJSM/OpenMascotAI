// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/estimate.js
// 대화 모델 탭 '대화 모델' 카드의 그래픽카드 메모리 예상(스펙 2026-10-13 control-panel-ui §4-1) — POST /api/llm/vram-estimate 응답을 쉬운
// 말로 그린다: 메모리를 쓰는 카드마다 "예상 18.9 / 24.0GB — 여유 있음 / 부족할 수 있음 / 켜지지 않을 가능성이 높음"(카드가 여럿이면 줄
// 앞에 카드 이름 — data-user-text), 부품별 쉬운 이름 합계("대화 모델 16.4 · 목소리 1.9 · 감정 분석 0.6GB")와 "대략적인 값" 한 문장,
// 서버 비고(notes — 3b에서 쉬운 문장이 됐다) 한 줄씩. 계산 실패 원문(tech)과 요청 실패 사유는 '▸ 자세히'(js/details.js)에만.
// 내장 그래픽만 있을 때의 외부 서비스 권유 줄(#llm-gpu-igpu-note — llm/gpu.js가 채운다)도 이 묶음에 둔다. 고급 '그래픽카드 세부'
// 카드의 카드별 예상 줄(llm/gpu.js renderEstimate)은 같은 이름표(PART_NAMES·LEVEL_WORDS)를 쓴다. 조회·디바운스는 llm.js가 한다.
// 부르는 곳: tabs/llm.js(html을 '대화 모델' 카드에 넣고 응답마다 render, 요청 실패면 renderError), tabs/llm/gpu.js(이름표·gb).
// EN: Plain-language graphics-memory estimate on the chat-model card — "estimated used / total GB — level word" per loaded card,
//     a per-part breakdown with plain names, an "approximate" sentence and the server's plain notes; the raw failure text goes
//     to a Details fold. The advanced per-card lines (llm/gpu.js) share the part names and level words.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { t, tErr, tMeta, tMsg } from "../../i18n.js";

// 부품 이름·수준 낱말 — 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()). 키는 서버 응답(Core/hardware/
// vram_estimate.estimate_per_gpu의 items·level)과 같다.
export const PART_NAMES = {
  llm: "대화 모델", // loc-key
  tts: "목소리", // loc-key
  emotion: "감정 분석", // loc-key
  asr: "음성 인식", // loc-key
};
export const PART_KEYS = ["llm", "tts", "emotion", "asr"];
export const LEVEL_WORDS = {
  ok: "여유 있음", // loc-key
  warn: "부족할 수 있음", // loc-key
  over: "켜지지 않을 가능성이 높음", // loc-key
};
const LEVEL_CLASS = { ok: "est-ok", warn: "gpu-est-warn", over: "gpu-est-over" };

/** MB 값을 소수 한 자리 GB 글로. */
export function gb(mb) {
  return (Number(mb) / 1024).toFixed(1);
}

/** '대화 모델' 카드에 넣는 예상 묶음 HTML — 고정 문구뿐(값은 render가 textContent로 넣는다). */
export function html() {
  return `
      <div class="est" id="llm-est">
        <div class="row est-head"><span class="est-title">${t("그래픽카드 메모리")}</span>
          <div class="est-lines grow" id="llm-est-lines"></div></div>
        <div class="est-sub muted" id="llm-est-parts"></div>
        <div class="est-sub muted" id="llm-est-notes"></div>
        <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
        ${moreHtml("llm-est-more")}
      </div>`;
}

/** 줄 자리에 글 한 줄(div)을 더한다 — name이 있으면 카드 이름(사용자 데이터)을 앞에, level이 있으면 뒤에 낱말(색). 전부 textContent. */
function addLine(box, text, name = "", level = "") {
  const line = document.createElement("div");
  if (name) {
    const who = document.createElement("span");
    who.dataset.userText = "";                 // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다
    who.textContent = name;
    line.append(who, ": ");
  }
  line.append(text);
  if (level) {
    const word = document.createElement("span");
    word.className = LEVEL_CLASS[level] || "";
    word.textContent = t(LEVEL_WORDS[level]);
    line.append(" — ", word);
  }
  box.appendChild(line);
}

/** 비고 자리를 문장 목록으로 채운다(한 줄에 하나). */
function setNotes(texts) {
  const notes = document.getElementById("llm-est-notes");
  if (!notes) return;
  notes.replaceChildren();
  for (const text of texts) {
    const div = document.createElement("div");
    div.textContent = text;
    notes.appendChild(div);
  }
}

/** 계산·조회 실패 — 쉬운 한 줄만 보이고 원문은 '▸ 자세히'. */
function renderFailure(detail) {
  const lines = document.getElementById("llm-est-lines");
  if (!lines) return;
  lines.replaceChildren();
  addLine(lines, t("예상을 계산하지 못했습니다"));
  document.getElementById("llm-est-parts").textContent = "";
  setNotes([]);
  fillMore("llm-est-more", [detail]);
}

/**
 * vram-estimate 응답을 그린다 — 메모리를 쓰는 카드(total_mb > 0)마다 한 줄, 부품별 합계와 "대략적인 값" 한 문장, 서버 비고. 서버가
 * 계산에 실패해 원문(tech)을 실었으면 실패 한 줄과 '▸ 자세히'.
 */
export function render(data) {
  const lines = document.getElementById("llm-est-lines");
  const parts = document.getElementById("llm-est-parts");
  if (!lines || !parts) return;
  if (data && (data.tech || data.tech_i18n)) {
    renderFailure(tMsg(data, "tech"));
    return;
  }
  const gpus = data && Array.isArray(data.gpus) ? data.gpus : [];
  const rows = gpus.filter((r) => Number(r.total_mb) > 0);
  lines.replaceChildren();
  if (!gpus.length) addLine(lines, t("그래픽카드를 찾지 못해 예상할 수 없습니다"));
  else if (!rows.length) addLine(lines, t("아직 그래픽카드 메모리를 쓰는 부품이 없습니다"));
  for (const row of rows) {
    const level = Object.prototype.hasOwnProperty.call(LEVEL_WORDS, row.level) ? row.level : "ok";
    addLine(lines, t("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb)), rows.length > 1 ? String(row.gpu_name || "") : "", level);
  }
  const sums = PART_KEYS.map((key) => [key, rows.reduce((s, r) => s + (Number((r.items || {})[key]) || 0), 0)]).filter(([, mb]) => mb > 0);
  parts.textContent = sums.length
    ? `${sums.map(([key, mb]) => `${t(PART_NAMES[key])} ${gb(mb)}`).join(" · ")}GB. ${t("대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.")}`
    : "";
  // 서버 비고는 쉬운 문장(notes), notes_i18n은 같은 순서의 {tpl, args} — 있으면 템플릿으로 번역
  const notes = (data && data.notes) || [];
  const metas = (data && data.notes_i18n) || [];
  setNotes(notes.map((n, i) => (metas[i] ? tMeta(metas[i]) : t(n))));
  fillMore("llm-est-more", []);
}

/** 조회 요청 자체가 실패했을 때(관리 서버 응답 없음 등) — 쉬운 한 줄과 '▸ 자세히'의 사유. */
export function renderError(err) {
  renderFailure(tErr(err));
}
