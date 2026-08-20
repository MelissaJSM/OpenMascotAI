// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_paths.js
// LLM 탭 — 모델 경로 설정과 그에 따른 폼 상태 동기화 (tabs/llm.js에서 분리).
// 경로 문자열 유틸 + 모델 경로 위젯이 본체이고, setModelPath가 순정모드 라디오를
// 잠그고(applyAutoSelect는 MTP 라디오를 켜는) 규칙 때문에 라디오 헬퍼
// (radios/syncStockModeControls/setMtpEnabled)도 함께 산다.
// ──────────────────────────────────────────────────────────────────────────────
import { appendLog } from "../monitoring.js";

// 사용자에게 보여야 하는 안내는 콘솔이 아니라 모니터링 탭의 System 로그창에 남긴다
// (tabs/llm.js의 log와 같은 래퍼 — llm.js에서 import하면 순환이 생겨 여기서 다시 감쌌다).
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

// ── 경로 문자열 유틸 ─────────────────────────────────────────────────────────
export function sepIndex(p) {
  return Math.max(p.lastIndexOf("/"), p.lastIndexOf("\\"));
}

export function basename(p) {
  const i = sepIndex(p);
  return i < 0 ? p : p.slice(i + 1);
}

export function dirOf(p) {
  const i = sepIndex(p);
  return i < 0 ? "" : p.slice(0, i);
}

export function splitPath(p) {
  return [dirOf(p), basename(p)];
}

// ── 모델 경로 위젯 ───────────────────────────────────────────────────────────
// 전체 경로는 dataset.fullPath에 보관하고 화면에는 파일명만 보여준다
// (Ui/config_binding.set_model_path 줄 134~148과 같은 규칙).
export function setModelPath(id, fullPath) {
  const el = document.getElementById(`llm-${id}`);
  const p = fullPath ? String(fullPath).trim() : "";
  el.dataset.fullPath = p;
  el.value = p ? basename(p) : "";
  el.title = p;
  if (id === "lora") syncStockModeControls(Boolean(p));
}

export function getModelPath(id) {
  const el = document.getElementById(`llm-${id}`);
  return el ? (el.dataset.fullPath || "") : "";
}

// LoRA가 없으면 순정 모드 선택이 무의미하므로 라디오를 잠근다. 체크 상태는 보존해
// 재지정 시 이전 설정이 그대로 살아난다 (_sync_stock_mode_controls 줄 150~158).
export function syncStockModeControls(loraAssigned) {
  radios("llm-stock").forEach((r) => { r.disabled = !loraAssigned; });
}

export function setMtpEnabled(onFlag) {
  const target = radios("llm-mtp").find((r) => r.value === (onFlag ? "yes" : "no"));
  if (target) target.checked = true;
}

export function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}

// '자동 선택' 결과 적용 — Ui/config_binding.apply_auto_select 줄 182~208 규칙 그대로.
export function applyAutoSelect(picked) {
  const modelFile = picked && picked.model_file;
  if (modelFile) {
    const [dir, name] = splitPath(modelFile);
    document.getElementById("llm-location").value = dir;
    document.getElementById("llm-model").value = name;
  } else {
    // 코어 GGUF가 없는 폴더 = 전부 초기화. 기존 선택과 새 폴더 기준 초기화가 섞인
    // 혼합 상태를 만들지 않는다 (2026-07-31 결정).
    document.getElementById("llm-location").value = "";
    document.getElementById("llm-model").value = "";
    log("[자동 선택] 폴더에 코어 GGUF가 없습니다 — 모델 선택을 초기화합니다", "log-warning");
  }
  setModelPath("mmproj", (picked && picked.mmproj) || "");
  setModelPath("lora", (picked && picked.lora) || "");

  // MTP: 발견 시 자동 켜짐 / 미발견 시 끔 (통합형은 사용자가 수동으로 켠다)
  const mtp = modelFile ? (picked.mtp || "") : "";
  setModelPath("mtp", mtp);
  setMtpEnabled(Boolean(mtp));
}

export function locationValue() {
  return document.getElementById("llm-location").value || "";
}
