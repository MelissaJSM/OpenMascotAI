// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/gpu_util.js
// GPU 사용량 표기 공통 규칙 — LLM 탭 · TTS/필터 탭 · 모니터링 탭이 같은 문구를 쓴다.
// ws "gpu" 이벤트 항목 형태: {gpu_id, gpu_name, gpu_total, gpu_used}
//   · gpu_used는 사용량 provider(PDH/NVML/sysfs)가 값을 못 주면 null로 온다
//   · 원본 규칙은 Ui/gpu_panel.py update_gpu_usage(줄 128~161)
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

// 사용량 백분율(0~100). 값을 못 얻으면 null — 호출부가 '미지원'으로 표기한다.
export function usagePercent(info) {
  if (!info) return null;
  const used = info.gpu_used;
  if (used === null || used === undefined) return null;
  const total = info.gpu_total === undefined ? 1 : info.gpu_total;
  return (used / (total || 1)) * 100;
}

// 슬롯 라벨 오른쪽에 붙는 사용량 문구. 슬롯이 비어 있으면(GPU 없음) "N/A".
export function usageText(info) {
  if (!info) return "N/A";
  const total = info.gpu_total === undefined ? 1 : info.gpu_total;
  const pct = usagePercent(info);
  if (pct === null) return t("--% (사용량 미지원 / {0}MB)", total);
  return `${pct.toFixed(1)}% (${info.gpu_used}MB / ${total}MB)`;
}

// GPU 목록 구성의 서명 — gpu_id·이름·용량만 쓴다. 사용량(gpu_used)은 매 틱 바뀌므로 뺀다.
// 선택 슬롯(LLM/TTS·필터/음성인식)과 모니터링 카드가 "구성이 바뀐 틱에만 행을 다시 만든다"의
// 판정 근거로 같은 값을 쓴다(스펙 2026-09-11 §3-1).
export function listSignature(list) {
  return (list || []).map((g) => `${g.gpu_id}:${g.gpu_name}:${g.gpu_total}`).join("|");
}
