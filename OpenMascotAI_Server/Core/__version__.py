"""서버 버전 원천 — 클라이언트 `ProjectSettings.asset`의 bundleVersion과 같은 번호를 쓴다
(릴리스 태그 vX.Y.Z 하나로 클라 zip·서버 zip을 함께 묶는다). scripts/package-release.ps1이 둘의 일치를 검사한다."""
# ──────────────────────────────────────────────────────────────────────────────
# Core/__version__.py
# 읽는 곳: Core/manager/app.py(UpdateService current_version)·manager/routes/system.py(/api/system)·
# Core/server/app.py(메인 서버 상태 응답). Core/ 최상위에 남는 유일한 모듈이다(CLAUDE.md §3).
# EN: Single source of the server version string. Must equal the Unity client's bundleVersion;
#     scripts/package-release.ps1 enforces the match. Read by the update service and status routes.
# ──────────────────────────────────────────────────────────────────────────────
__version__ = "1.0.1"
