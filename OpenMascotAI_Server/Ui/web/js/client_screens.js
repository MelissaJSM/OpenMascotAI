// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_screens.js
// 관리 패널 문구가 가리키는 캐릭터 앱 화면 이름(스펙 2026-10-13 control-panel-ui §11) — 캐릭터 앱 화면을 고치는 덩어리 2에서 이름이
// 바뀌면 여기만 맞춘다(영어는 캐릭터 앱 번역 표 OpenMascotAI_Client/Assets/Resources/Localization/en.json과 같은 말로 둔다). 원문 —
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아직 쓰지 않는 이름('대화 기록' 창)은 그 문구를 쓰는
// 탭별 기본 화면 단계에서 더한다. 아무것도 import하지 않는다.
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "기타", // loc-key — 캐릭터 앱 설정 창의 '기타' 탭(영어 Other)
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
  trayMic: "마이크", // loc-key — 트레이 메뉴의 마이크 켜기·끄기(영어 Microphone)
  voiceTab: "음성", // loc-key — 캐릭터 앱 설정 창의 '음성' 탭(영어 Voice)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — 그 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
};
