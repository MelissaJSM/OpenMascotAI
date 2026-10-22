// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_screens.js
// 관리 패널 문구가 가리키는 캐릭터 앱 화면 이름(스펙 2026-10-13 control-panel-ui §11) — 캐릭터 앱 화면을 고치는 덩어리 2에서 이름이
// 바뀌면 여기만 맞춘다(영어는 캐릭터 앱 번역 표 OpenMascotAI_Client/Assets/Resources/Localization/en.json과 같은 말로 둔다). 원문 —
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 캐릭터 앱이 덩어리 2에서 이름을 바꿀 화면('대화 기록' 창 — 지금
// 이름 '로그')은 맨 아래 NEXT_CLIENT_SCREENS에 둔다(탭별 기본 화면 5c). 아무것도 import하지 않는다.
// 캐릭터 앱 2026-10 탭 재구성(덩어리 2 C2 — 스펙 2026-10-16 character-app-ui §13)으로 설정 창 탭 이름이 바뀌었다: 기타 → 일반, 음성 → 소리·마이크
// (음성 + 사운드), 서버 → 서버 연결. 새 두 이름은 다른 곳의 같은 낱말과 겹치지 않아 문맥 없이 상수로 둔다. 그 탭들의 칸 이름은 덩어리 2 C4c(스펙
// 2026-10-16 character-app-ui §5-3·§13)에서 바뀌었다: 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기.
// 한 낱말 이름(트레이의 '마이크')은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 그 이름은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버 연결' 탭의 '서버 주소' 칸).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them. The one-word
//     name (tray "Microphone") is translated with a context by wordScreens(t) so it never mixes with the same word elsewhere; the
//     caller passes t because this module loads nothing.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "일반", // loc-key — 캐릭터 앱 설정 창의 '일반' 탭(옛 기타, 영어 General)
  autostart: "Windows를 켜면 함께 켜기", // loc-key — 그 탭의 자동 실행 칸(영어 Start with Windows)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — '소리·마이크' 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
  serverIp: "서버 주소", // loc-key — 캐릭터 앱 설정 창 '서버 연결' 탭의 서버 주소 칸(영어 Server address)
  voiceTab: "소리·마이크", // loc-key — 캐릭터 앱 설정 창의 '소리·마이크' 탭(옛 음성 + 사운드, 영어 Sound & mic)
  serverTab: "서버 연결", // loc-key — 캐릭터 앱 설정 창의 '서버 연결' 탭(옛 서버, 영어 Server connection)
};

/** 한 낱말인 캐릭터 앱 화면 이름의 번역 — {trayMic}. t = i18n.js의 t(부르는 쪽이 넘긴다). 영어는 캐릭터 앱 번역 표와 같은 말이다. */
export function wordScreens(t) {
  return {
    trayMic: t("마이크", { ctx: "캐릭터 앱 화면" }), // 트레이 메뉴의 마이크 켜기·끄기(영어 Microphone)
  };
}

// 캐릭터 앱이 덩어리 2에서 새 이름으로 바꿀 화면(스펙 2026-10-13 control-panel-ui §4-6·§11) — 관리 패널은 스펙대로 새 이름을 먼저 쓴다.
// 캐릭터 앱 번역 표에는 아직 없어 영어는 용어 사전(scripts/ui/terms.json glossary — '대화 기록' = chat history)을 따른다. 캐릭터 앱이
// 이름을 바꾸면 위 CLIENT_SCREENS로 옮긴다(그때부터 영어를 캐릭터 앱 번역 표와 맞추는 검사를 받는다).
// 부르는 곳: tabs/memory.js(기억 탭 '대화 목록' 안내).
export const NEXT_CLIENT_SCREENS = {
  chatHistory: "대화 기록", // loc-key — 캐릭터 앱의 대화 기록 창(지금 이름 '로그', 영어 Log)
};
