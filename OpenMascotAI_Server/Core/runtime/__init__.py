# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/
# 프로세스 수명 공통 — 전역 설정(server_config), 포트/프로세스 유틸, 재시작 제어,
# 기동 시 필수 파일 점검(essential_check), 자식 프로세스 출력 진단(failure_diagnosis).
# 그 밖에 외부 API 키 저장(secrets), 웹 UI 언어 설정(ui_prefs), 화면 문구 i18n 래퍼(ui_text).
# 층 패키지라 주제 패키지(llm·speech·manager 등)가 이쪽을 import하고, 이쪽은 그들을 import하지 않는다.
# EN: Process-lifetime layer package — global settings, port/process helpers, restart control,
#     startup file checks, child-output diagnosis, API-key secrets, UI language prefs and i18n text
#     wrappers. Imported by the topic packages; must not import them back (no circular deps).
# ──────────────────────────────────────────────────────────────────────────────
