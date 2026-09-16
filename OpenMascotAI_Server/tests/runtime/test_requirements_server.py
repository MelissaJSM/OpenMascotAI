# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_requirements_server.py
# requirements.txt ↔ 서버 코드 드리프트 가드.
# 개발 환경에 우연히 깔린 패키지 때문에 누락이 안 드러나는 사고 방지 (우분투 실사례).
# ──────────────────────────────────────────────────────────────────────────────
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]


def test_multipart_dependency_declared():
    """Core/server/app.py의 업로드 엔드포인트(UploadFile/File)는 python-multipart가
    필요하다 — fastapi가 라우트 등록 시점에 검사하므로 없으면 메인 서버가 즉사한다."""
    app_src = (ROOT / "Core" / "server" / "app.py").read_text(encoding="utf-8")
    req = (ROOT / "requirements.txt").read_text(encoding="utf-8")
    if "UploadFile" in app_src or "File(" in app_src:
        assert "python-multipart" in req, (
            "app.py가 multipart 업로드를 쓰는데 requirements.txt에 "
            "python-multipart가 없습니다 — 새 설치에서 메인 서버가 기동 실패합니다.")
