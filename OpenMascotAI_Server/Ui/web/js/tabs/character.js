// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character.js
// 캐릭터 탭 — 이름 + 컨셉/피드백/검색 지시어 프롬프트.
// 기존 PyQt 위젯(Ui/untitled.ui의 CharacterLineEdit / Character*TextEdit)의
// 라벨·플레이스홀더를 그대로 옮겼다.
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
//   · 값은 GET /api/config(main.js)가 내려주는 스냅샷에서 온다 — 설정 단일화
//     (2026-08-07)로 [DB에서 불러오기] 버튼과 /api/db/character 경로는 소멸했다
// ──────────────────────────────────────────────────────────────────────────────

// 프롬프트 3종의 원본 툴팁 — 참조 변수 안내를 화면에도 한 줄로 남긴다
const VARS_HINT = "참조 변수 : {characterName} = 캐릭터 이름 / {userName} = 유저 이름";

// config 키 / DOM 접두사 / 그룹 제목 / 플레이스홀더 (문구는 .ui 그대로)
const NAME_FIELD = {
  key: "CHARACTER_NAME", id: "name", title: "캐릭터 이름",
  ph: "원하시는 캐릭터의 이름을 입력 해 주세요",
};
const TEXT_FIELDS = [
  { key: "CHARACTER_CONCEPT", id: "concept", title: "캐릭터 컨셉" },
  { key: "COMMAND_FEEDBACK", id: "feedback", title: "피드백 지시어" },
  { key: "COMMAND_SEARCH", id: "search", title: "검색 지시어" },
];

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(_state) {
  document.getElementById("tab-character").innerHTML = `
    <div class="card">
      <div class="row"><h3>${NAME_FIELD.title}</h3></div>
      <div class="row">
        <input type="text" id="ch-${NAME_FIELD.id}" class="grow"
               placeholder="${NAME_FIELD.ph}">
      </div>
    </div>
    ${TEXT_FIELDS.map(textCardHtml).join("")}`;
}

function textCardHtml(f) {
  return `
    <div class="card">
      <div class="row"><h3>${f.title}</h3>
        <span class="spacer"></span><span class="muted">${VARS_HINT}</span></div>
      <div class="row">
        <textarea id="ch-${f.id}" class="grow" rows="8"></textarea>
      </div>
    </div>`;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
export function applyConfig(data) {
  if (!data) return;
  for (const f of [NAME_FIELD].concat(TEXT_FIELDS)) {
    // 키가 없거나 None이면 화면 값을 보존한다 (config_binding의 None 보존 규칙)
    if (data[f.key] === undefined || data[f.key] === null) continue;
    document.getElementById(`ch-${f.id}`).value = String(data[f.key]);
  }
}

export function collectConfig() {
  const out = {};
  for (const f of [NAME_FIELD].concat(TEXT_FIELDS)) {
    out[f.key] = document.getElementById(`ch-${f.id}`).value;
  }
  return out;
}
