// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/gpu_util.js
// GPU 사용량 표기 공통 규칙 — LLM 탭 · TTS/필터 탭 · 모니터링 탭이 같은 문구를 쓴다.
// ws "gpu" 이벤트 항목 형태: {gpu_id, gpu_name, gpu_total, gpu_used}
//   · gpu_used는 사용량 provider(PDH/NVML/sysfs)가 값을 못 주면 null로 온다
//   · 원본 규칙은 Ui/gpu_panel.py update_gpu_usage(줄 128~161)
// ──────────────────────────────────────────────────────────────────────────────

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
  if (pct === null) return `--% (사용량 미지원 / ${total}MB)`;
  return `${pct.toFixed(1)}% (${info.gpu_used}MB / ${total}MB)`;
}
