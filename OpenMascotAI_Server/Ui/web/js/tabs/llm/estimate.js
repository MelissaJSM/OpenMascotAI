// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/estimate.js
// 대화 모델 탭 '대화 모델' 카드의 그래픽카드 메모리 예상(스펙 2026-10-13 control-panel-ui §4-1) — POST /api/llm/vram-estimate 응답을 쉬운
// 말로 그린다: 메모리를 쓰는 카드마다 "예상 18.9 / 24.0GB — 여유 있음 / 부족할 수 있음 / 켜지지 않을 가능성이 높음"(그래픽카드가 둘 이상
// 꽂혀 있으면 줄 앞에 카드 이름 — 이름만, 내장 그래픽은 "이름 (내장)"(용량 MB는 기본 화면에 넣지 않는다)·data-user-text. 이름이 같은 카드가 둘
// 이상이면 이름 뒤에 "(1번)"·"(2번)"(영어 "#1") — 고급 카드 줄 순서이고 고급 카드 줄 이름표(llm/gpu.js)에도 같은 번호가 붙는다),
// 부품별 쉬운 이름 합계("대화 모델 16.4 · 목소리 1.9 · 감정 분석 0.6GB")와 "대략적인 값" 한 문장, 서버 비고(notes — 3b에서
// 쉬운 문장이 됐다) 한 줄씩. 카드 용량을 모르면(0 이하) "예상 18.9GB"만, 서버가 모르는 수준을 주면 낱말 없이 — 거짓으로 '여유 있음'이라 하지
// 않는다(estimateHead·estimateLevel — 고급 카드 줄도 같이 쓴다). 계산 실패 원문(tech)과 요청 실패 사유는 '▸ 자세히'(js/details.js)에만.
// 줄 자리(#llm-est-lines)는 role="status" — 화면 읽기 프로그램이 바뀔 때만 읽어 주도록 보이는 글이 같으면 다시 그리지 않는다(서명). 부품 합계·
// 비고·'▸ 자세히'는 그 밖에 둔다. 어느 카드든 모자라면(부족할 수 있음·켜지지 않을 가능성이 높음) 가장 싼 조치 한 줄(#llm-est-tip — 그래픽카드
// 메모리를 쓰고 있는 목소리를 CPU로·음성 인식 끄기, 그다음에 더 작은 대화 모델 — 2026-11-17 점검 PU-03). 내장 그래픽만 있을 때의 외부 서비스 권유 줄(#llm-gpu-igpu-note — llm/gpu.js가 채운다)도 이 묶음에 둔다.
// 고급 '그래픽카드 세부' 카드의 카드별 예상 줄(llm/gpu.js renderEstimate)은 같은 이름표(PART_NAMES·LEVEL_WORDS)를 쓴다. 조회·디바운스는 llm.js가 한다.
// 카드 번호(cardNumbers·numberTag)는 공용 gpu_util.js에 있다 — 목소리·듣기 탭의 그래픽카드 줄도 같은 번호를 쓴다.
// 부르는 곳: tabs/llm.js(html을 '대화 모델' 카드에 넣고 응답마다 render(data, GPU 목록), 요청 실패면 renderError),
//           tabs/llm/gpu.js(부품 이름표·gb·estimateHead·estimateLevel).
// EN: Plain-language graphics-memory estimate on the chat-model card — "estimated used / total GB — level word" per loaded card
//     (prefixed with the card name once more than one card is installed — the name only, plus "(integrated)" for integrated
//     graphics, no memory size — and numbered "#1", "#2" (Korean "(1번)") when the names repeat; the advanced row labels in
//     llm/gpu.js carry the same numbers), a per-part breakdown with plain names, an "approximate" sentence and the server's plain
//     notes; the raw failure text goes to a Details fold. Unknown capacity drops the "/ total" and the level word; an unknown level
//     never shows "enough room". The lines box is a role="status" live region that is rebuilt only when its visible text changes.
//     The advanced per-card lines (llm/gpu.js) share the part names, level words and those rules.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { cardNumbers, numberTag } from "../../gpu_util.js";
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

/** 카드 한 장의 수준 키(ok·warn·over) — 용량을 모르거나(0 이하) 서버가 모르는 수준을 주면 ""(낱말을 붙이지 않는다 — 거짓 '여유 있음' 금지). */
export function estimateLevel(row) {
  const known = Number(row.capacity_mb) > 0;
  return known && Object.prototype.hasOwnProperty.call(LEVEL_WORDS, row.level) ? row.level : "";
}

/** "예상 a / bGB" — 용량을 모르면(0 이하) "예상 aGB". 줄 앞의 이름·뒤의 낱말은 부르는 쪽이 붙인다. */
export function estimateHead(row) {
  return Number(row.capacity_mb) > 0
    ? t("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb))
    : t("예상 {0}GB", gb(row.total_mb));
}

/** '대화 모델' 카드에 넣는 예상 묶음 HTML — 고정 문구뿐(값은 render가 textContent로 넣는다). 줄 자리만 role="status"(바뀔 때만 읽는다). */
export function html() {
  return `
      <div class="est" id="llm-est">
        <div class="row est-head"><span class="est-title">${t("그래픽카드 메모리")}</span>
          <div class="est-lines grow" id="llm-est-lines" role="status"></div></div>
        <div class="est-sub muted" id="llm-est-parts"></div>
        <div class="est-sub muted" id="llm-est-notes"></div>
        <div class="est-sub num-reason warn" id="llm-est-tip"></div>
        <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
        ${moreHtml("llm-est-more")}
      </div>`;
}

/** 줄 자리에 글 한 줄(div)을 더한다 — 이름(name — 사용자 데이터)과 번호(tag)가 있으면 앞에, 수준 낱말(word)이 있으면 뒤에(색). 전부 textContent. */
function addLine(box, entry) {
  const line = document.createElement("div");
  if (entry.name) {
    const who = document.createElement("span");
    who.dataset.userText = "";                 // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다
    who.textContent = entry.name;
    line.append(who);
    if (entry.tag) line.append(" ", entry.tag);
    line.append(": ");
  }
  line.append(entry.text);
  if (entry.word) {
    const word = document.createElement("span");
    word.className = LEVEL_CLASS[entry.level] || "";
    word.textContent = entry.word;
    line.append(" — ", word);
  }
  box.appendChild(line);
}

/**
 * 줄 자리(role="status")를 entries로 채운다 — 보이는 글(entries의 서명)이 지금과 같으면 건드리지 않는다: 편집·탭 방문마다 오는 같은 응답으로
 * DOM이 바뀌면 화면 읽기 프로그램이 같은 말을 다시 읽어 준다.
 */
function setLines(box, entries) {
  const sig = JSON.stringify(entries);
  if (box.dataset.sig === sig) return;
  box.dataset.sig = sig;
  box.replaceChildren();
  for (const entry of entries) addLine(box, entry);
}

/** el의 글을 다를 때만 바꾼다 — 같은 글로 다시 쓰면 글 선택이 풀리고 DOM이 바뀐 것으로 잡힌다. */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 비고 자리를 문장 목록으로 채운다(한 줄에 하나) — 같은 글이면 건드리지 않는다. */
function setNotes(texts) {
  const notes = document.getElementById("llm-est-notes");
  if (!notes) return;
  const kids = notes.children;
  if (kids.length === texts.length && texts.every((text, i) => kids[i].textContent === text)) return;
  notes.replaceChildren();
  for (const text of texts) {
    const div = document.createElement("div");
    div.textContent = text;
    notes.appendChild(div);
  }
}

/** 메모리가 모자랄 때의 가장 싼 조치 한 줄(#llm-est-tip — 점검 PU-03) — 어느 카드든 '부족할 수 있음'·'켜지지 않을 가능성이 높음'이면
 *  그래픽카드 메모리를 쓰고 있는 목소리·음성 인식을 먼저 줄이라고 말한다(대화 모델을 바꾸는 것보다 싸다 — 사용설명서 tuning/low-spec.md의
 *  '직접 줄이기'와 '무엇을 포기하게 되나'와 같은 말). used는 부품별로 지금 쓰는 메모리(MB — tts·asr·llm, 안 쓰면 없음). 대화 모델이
 *  이 컴퓨터에서 돌 때만(llm > 0) 끝에 더 작은 모델을 권한다(외부 서비스로 대화하면 고를 모델이 없다). short(모자란 카드가 있는가)가 아니면
 *  비운다. 같은 글이면 건드리지 않는다. */
function setTip(short, used) {
  const tts = used.tts || 0;
  const asr = used.asr || 0;
  let text = "";
  if (short && tts > 0 && asr > 0) {
    text = t("모자라면 먼저 목소리·듣기 탭에서 목소리의 처리 장치를 CPU로 바꾸거나(약 {0}GB — 말소리가 몇 초씩 늦게 나옵니다) 음성 인식을 꺼 보세요(약 {1}GB — 목소리로 말을 걸 수 없고 글로만 대화합니다).", gb(tts), gb(asr));
  } else if (short && tts > 0) {
    text = t("모자라면 먼저 목소리·듣기 탭에서 목소리의 처리 장치를 CPU로 바꿔 보세요(약 {0}GB — 말소리가 몇 초씩 늦게 나옵니다).", gb(tts));
  } else if (short && asr > 0) {
    text = t("모자라면 먼저 목소리·듣기 탭에서 음성 인식을 꺼 보세요(약 {0}GB — 목소리로 말을 걸 수 없고 글로만 대화합니다).", gb(asr));
  }
  if (short && (used.llm || 0) > 0) {
    text = text ? `${text} ${t("그래도 모자라면 더 작은 대화 모델을 고르세요.")}` : t("모자라면 더 작은 대화 모델을 고르세요.");
  }
  setText(document.getElementById("llm-est-tip"), text);
}

/** '▸ 자세히'에 사유 원문을 넣는다 — 같은 사유가 이미 보이고 있으면 건드리지 않는다. */
function setDetail(detail) {
  const more = document.getElementById("llm-est-more");
  const body = document.getElementById("llm-est-more-body");
  if (more && body && !more.hidden && body.textContent === detail) return;
  fillMore("llm-est-more", [detail]);
}

/** '▸ 자세히'를 비워 숨긴다 — 이미 숨어 있으면 건드리지 않는다. */
function clearDetail() {
  const more = document.getElementById("llm-est-more");
  if (more && !more.hidden) fillMore("llm-est-more", []);
}

/**
 * 줄 앞에 붙일 카드 이름 — 응답의 카드(꽂힌 카드 전부, 메모리를 안 쓰는 카드도 들어 있다)마다 이름표·번호(cardNumbers — 내장 그래픽 표시는 브라우저의
 * GPU 목록 cards에서). rank는 고급 카드 줄 순서(cards 순서, 목록에 없는 카드는 뒤에 응답 순서) — 번호도 줄도 이 순서다. 카드가 둘 이상이면(multi)
 * 메모리를 쓰는 카드가 하나여도 줄마다 이름을 붙인다(어느 카드인지 알려야 한다).
 */
function cardNames(gpus, cards) {
  const roster = gpus.map((g, k) => {
    const at = cards.findIndex((c) => c.gpu_id === g.gpu_id);
    const card = at >= 0 ? cards[at] : null;
    return { gpu_id: g.gpu_id, gpu_name: g.gpu_name, integrated: Boolean(card && card.integrated), rank: at >= 0 ? at : cards.length + k };
  }).sort((a, b) => a.rank - b.rank);
  const names = cardNumbers(roster);
  const byId = new Map(roster.map((r) => [r.gpu_id, { ...names.get(r.gpu_id), rank: r.rank }]));
  return { multi: roster.length > 1, byId };
}

/** 계산·조회 실패 — 쉬운 한 줄만 보이고 원문은 '▸ 자세히'. */
function renderFailure(detail) {
  const lines = document.getElementById("llm-est-lines");
  if (!lines) return;
  setLines(lines, [{ text: t("예상을 계산하지 못했습니다") }]);
  setText(document.getElementById("llm-est-parts"), "");
  setNotes([]);
  setTip(false, {});
  setDetail(detail);
}

/**
 * vram-estimate 응답을 그린다 — 메모리를 쓰는 카드(total_mb > 0)마다 한 줄(그래픽카드가 둘 이상이면 이름·같은 이름표엔 번호 — cards는 브라우저의
 * GPU 목록, llm/gpu.js gpuInfos), 부품별 합계와 "대략적인 값" 한 문장, 서버 비고. 서버가 계산에 실패해 원문(tech)을 실었으면 실패 한 줄과 '▸ 자세히'.
 * 같은 응답을 다시 그려도 DOM은 바뀌지 않는다(줄은 서명, 나머지는 글 비교).
 */
export function render(data, cards = []) {
  const lines = document.getElementById("llm-est-lines");
  const parts = document.getElementById("llm-est-parts");
  if (!lines || !parts) return;
  if (data && (data.tech || data.tech_i18n)) {
    renderFailure(tMsg(data, "tech"));
    return;
  }
  const gpus = data && Array.isArray(data.gpus) ? data.gpus : [];
  const { multi, byId } = cardNames(gpus, cards);
  const rows = gpus.filter((r) => Number(r.total_mb) > 0).sort((a, b) => byId.get(a.gpu_id).rank - byId.get(b.gpu_id).rank);
  const entries = [];
  if (!gpus.length) entries.push({ text: t("그래픽카드를 찾지 못해 예상할 수 없습니다") });
  else if (!rows.length) entries.push({ text: t("아직 그래픽카드 메모리를 쓰는 부품이 없습니다") });
  for (const row of rows) {
    const card = multi ? byId.get(row.gpu_id) : null;
    const level = estimateLevel(row);
    entries.push({
      name: card ? card.label : "",
      tag: numberTag(card),
      text: estimateHead(row),
      level,
      word: level ? t(LEVEL_WORDS[level]) : "",
    });
  }
  setLines(lines, entries);
  const sums = PART_KEYS.map((key) => [key, rows.reduce((s, r) => s + (Number((r.items || {})[key]) || 0), 0)]).filter(([, mb]) => mb > 0);
  setText(parts, sums.length
    ? `${sums.map(([key, mb]) => `${t(PART_NAMES[key])} ${gb(mb)}`).join(" · ")}GB. ${t("대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.")}`
    : "");
  // 서버 비고는 쉬운 문장(notes), notes_i18n은 같은 순서의 {tpl, args} — 있으면 템플릿으로 번역
  const notes = (data && data.notes) || [];
  const metas = (data && data.notes_i18n) || [];
  setNotes(notes.map((n, i) => (metas[i] ? tMeta(metas[i]) : t(n))));
  // 모자란 카드가 있으면 가장 싼 조치부터 — 그래픽카드 메모리를 쓰고 있는 목소리·음성 인식(부품 합계에서)
  setTip(rows.some((r) => ["warn", "over"].includes(estimateLevel(r))), Object.fromEntries(sums));
  clearDetail();
}

/** 조회 요청 자체가 실패했을 때(관리 서버 응답 없음 등) — 쉬운 한 줄과 '▸ 자세히'의 사유. */
export function renderError(err) {
  renderFailure(tErr(err));
}
