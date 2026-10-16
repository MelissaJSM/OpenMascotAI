// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/gpu_util.js
// GPU 사용량 표기 공통 규칙 — 대화 모델 탭 · 목소리·듣기 탭 · 기록·진단 탭이 같은 문구를 쓴다.
// ws "gpu" 이벤트 항목 형태: {gpu_id, gpu_name, gpu_total, gpu_used, gpu_load, integrated, …}
//   · gpu_used·gpu_load는 사용량 provider(PDH/NVML/sysfs)가 값을 못 주면 null로 온다
//   · integrated는 Vulkan 장치 종류가 내장 그래픽인지 — 이름 뒤 "(내장)"(gpuLabel)
//   · 이름이 같은 카드가 두 장 이상이면 "(1번)"·"(2번)"(cardNumbers·numberTag) — 대화 모델 탭(기본 화면 메모리 예상 줄·고급 '그래픽카드
//     세부' 줄)과 목소리·듣기 탭(목소리·감정 분석·음성 인식 그래픽카드 줄)이 같은 번호를 쓴다. 탭 모듈끼리는 서로 import하지 않아 여기 둔다
//   · 원본 규칙은 Ui/gpu_panel.py update_gpu_usage(줄 128~161)
// 호출처: tabs/llm/gpu.js · tabs/ttsfilter/aux_gpu.js · tabs/asr.js(선택 슬롯 — 이름표·번호) · tabs/llm/estimate.js(기본 화면 예상 줄의
//         카드 번호) · gpu_meter.js('기록·진단' GPU 카드·홈 그래픽카드 메모리 줄) · tabs/logs/usage.js(GPU 카드 표기) ·
//         tabs/monitoring/diag_copy.js(진단 정보).
// EN: Shared GPU-usage formatting for the LLM / TTS-filter / ASR slot pickers and the logs tab's GPU usage card —
//     percent, usage text, the row name (marking integrated GPUs), "#1"/"#2" numbers for cards with the same name (shared by
//     the chat-model and voice tabs) and a config signature (id:name:total) used to rebuild rows only when the GPU list
//     itself changes. Input is one item of the ws "gpu" event.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

// 사용량 백분율(0~100). 값을 못 얻으면 null — 호출부가 '미지원'으로 표기한다.
/** info(ws "gpu" 항목)의 gpu_used/gpu_total 백분율. info가 없거나 gpu_used가 null이면 null. */
export function usagePercent(info) {
  if (!info) return null;
  const used = info.gpu_used;
  if (used === null || used === undefined) return null;
  const total = info.gpu_total === undefined ? 1 : info.gpu_total;
  return (used / (total || 1)) * 100;
}

// 슬롯 라벨 오른쪽에 붙는 사용량 문구. 슬롯이 비어 있으면(GPU 없음) "N/A".
/** "12.3% (1234MB / 8192MB)" 꼴 문구. 사용량 미지원이면 "--% (사용량 미지원 / …MB)"(번역됨), GPU 없음이면 "N/A". */
export function usageText(info) {
  if (!info) return "N/A";
  const total = info.gpu_total === undefined ? 1 : info.gpu_total;
  const pct = usagePercent(info);
  if (pct === null) return t("--% (사용량 미지원 / {0}MB)", total);
  return `${pct.toFixed(1)}% (${info.gpu_used}MB / ${total}MB)`;
}

// GPU 행 이름 — "이름 (총메모리MB)", 내장 그래픽(ws "gpu" 항목의 integrated, 조사 A8 #9)이면 "(내장)"을 덧붙인다.
// 선택 슬롯(LLM·TTS/감정·음성인식)과 GPU 줄(gpu_meter.js — '기록·진단' 탭 GPU 사용량 카드)이 같은 표기를 쓴다. GPU 이름은 드라이버 문자열 —
// textContent로만 넣을 것.
/** GPU 표시 이름("이름 (12288MB)" 또는 "이름 (2048MB) (내장)"). */
export function gpuLabel(info) {
  return `${info.gpu_name} (${info.gpu_total}MB)` + (info.integrated ? " " + t("(내장)") : "");
}

/**
 * 카드 이름표와 번호 — 이름표는 "이름", 내장 그래픽이면 "이름 (내장)"(gpuLabel과 같은 "(내장)" 문구 — 용량 MB는 넣지 않는다). 같은 이름표가
 * 둘 이상이면 infos({gpu_id, gpu_name, integrated}를 줄 순서로 — ws "gpu" 목록 순서)에 나온 차례대로 nth(몇 번째)·same(몇 장). 대화 모델 탭의
 * 기본 화면 예상 줄(llm/estimate.js cardNames)·고급 카드 줄 이름표(llm/gpu.js)와 목소리·듣기 탭의 그래픽카드 줄 이름표(ttsfilter/aux_gpu.js·
 * asr.js)가 같은 번호를 쓴다. 반환: gpu_id → {label, nth, same}.
 */
export function cardNumbers(infos) {
  const labels = infos.map((c) => String(c.gpu_name || "") + (c.integrated ? " " + t("(내장)") : ""));
  const seen = new Map();
  const byId = new Map();
  infos.forEach((c, i) => {
    const nth = (seen.get(labels[i]) || 0) + 1;
    seen.set(labels[i], nth);
    byId.set(c.gpu_id, { label: labels[i], nth, same: labels.filter((l) => l === labels[i]).length });
  });
  return byId;
}

/** 같은 이름표가 둘 이상인 카드의 번호 글 — "(1번)"(영어 "#1"). 하나뿐이거나 card가 없으면 "". */
export function numberTag(card) {
  return card && card.same > 1 ? t("({0}번)", card.nth) : "";
}

// GPU 목록 구성의 서명 — gpu_id·이름·용량만 쓴다. 사용량(gpu_used)은 매 틱 바뀌므로 뺀다.
// 선택 슬롯(LLM/TTS·필터/음성인식)과 GPU 줄(gpu_meter.js — '기록·진단' 탭 카드·홈 그래픽카드 메모리 줄)이 "구성이 바뀐 틱에만 행을 다시 만든다"의
// 판정 근거로 같은 값을 쓴다(스펙 2026-09-11 §3-1).
/** GPU 목록의 구성 서명 문자열("id:name:total|…"). 이전 틱의 서명과 같으면 행을 다시 만들지 않아도 된다. */
export function listSignature(list) {
  return (list || []).map((g) => `${g.gpu_id}:${g.gpu_name}:${g.gpu_total}`).join("|");
}
