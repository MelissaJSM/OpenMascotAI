// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/ttsfilter/util.js
// TTS/필터 탭 공용 소형 유틸 — 라디오/셀렉트 HTML 조립·읽기·쓰기, 진릿값 해석.
// tabs/ttsfilter.js의 잡동사니 섹션을 그대로 옮겼다 (aux_gpu.js·ref_audio.js도 쓴다).
// ──────────────────────────────────────────────────────────────────────────────
export function radioHtml(name, label, value, checked) {
  return `<label><input type="radio" name="${name}" value="${value}"` +
    `${checked ? " checked" : ""}> ${label}</label>`;
}

export function optionsHtml(values) {
  return values.map((v) => `<option value="${v}">${v}</option>`).join("");
}

export function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}

export function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}

export function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

export function setSelect(id, value) {
  const sel = document.getElementById(id);
  const want = String(value).trim().toLowerCase();
  // 대소문자는 무시하고 맞춘다. 목록에 없는 값은 무시한다 (findText < 0 분기와 같은 취지).
  const hit = Array.from(sel.options).find((o) => o.value.toLowerCase() === want);
  if (hit) sel.value = hit.value;
}

// DB는 tinyint(0/1), config.json은 bool/문자열로 올 수 있다 — 둘 다 받는다
export function truthy(v) {
  if (typeof v === "string") return v !== "" && v !== "0" && v.toLowerCase() !== "false";
  return Boolean(v);
}
