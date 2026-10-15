// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/lora_names.js
// 캐릭터 말투(LoRA) 표시 이름(스펙 2026-10-13 control-panel-ui §4-1·§8) — 다운로드 탭에서 받은 파일(다운로드 등록부 규칙 이름
// {캐릭터}-{모델키 소문자}.lora.gguf — /api/state.lora_items의 file)은 캐릭터 이름(같은 항목의 character — 예: 루시아), 직접 넣은 파일은
// 확장자(.lora.gguf)를 뺀 파일 이름. 원래 파일 이름은 부르는 쪽이 풍선 도움말로 보인다. 캐릭터 이름은 값이라 번역하지 않는다.
// 부르는 곳: main.js(boot — setLoraItems), tabs/llm/model_select.js(캐릭터 말투 드롭다운), tabs/monitoring.js(홈 정보 줄),
// tabs/character/profiles.js('저장해 둔 캐릭터' 표의 캐릭터 말투 칸).
// 아무것도 import하지 않는다.
// EN: Display names for character-style (LoRA) files — the character name for files saved by the Downloads tab (matched by the
//     registry's file name from /api/state.lora_items), otherwise the file name without .lora.gguf.
// ──────────────────────────────────────────────────────────────────────────────
let byFile = new Map();   // 받은 파일 이름(소문자) → 캐릭터 이름

/** 다운로드 등록부 항목(/api/state.lora_items — {file, character, …})을 받는다. 부팅 때 한 번(main.js). 옛 서버의 항목에는 둘이 없다. */
export function setLoraItems(items) {
  byFile = new Map();
  for (const item of Array.isArray(items) ? items : []) {
    if (item && typeof item.file === "string" && typeof item.character === "string" && item.character) {
      byFile.set(item.file.toLowerCase(), item.character);
    }
  }
}

/** 경로의 파일 이름(슬래시·역슬래시 모두 구분자로 본다). */
export function loraFileName(path) {
  return String(path || "").split("\\").join("/").split("/").pop() || "";
}

/** 캐릭터 말투(LoRA) 경로 → 표시 이름 — 받은 파일이면 캐릭터 이름, 아니면 .lora.gguf(없으면 .gguf)를 뺀 파일 이름. 비면 ""(없음). */
export function loraLabel(path) {
  const file = loraFileName(path);
  if (!file) return "";
  return byFile.get(file.toLowerCase()) || file.replace(/\.lora\.gguf$/i, "").replace(/\.gguf$/i, "");
}
