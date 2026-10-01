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


def test_pytz_pin_matches_code_usage():
    """시간대 고정(Asia/Seoul)을 걷어낸 뒤(보고서 D14) pytz는 어디서도 import하지 않는다 — 쓰지 않는 직접 의존성은
    핀에서 뺀다. 다시 import하게 되면 requirements.txt에도 함께 넣어야 한다(양방향 드리프트 가드)."""
    import re
    pattern = re.compile(r"^\s*(?:import\s+pytz\b|from\s+pytz\b)", re.MULTILINE)
    roots = [ROOT / "Core", ROOT / "devtools", ROOT / "scripts", ROOT / "openmascotai.py"]
    users = []
    for root in roots:
        files = [root] if root.is_file() else root.rglob("*.py")
        users += [str(p) for p in files if pattern.search(p.read_text(encoding="utf-8", errors="replace"))]
    req = (ROOT / "requirements.txt").read_text(encoding="utf-8")
    pinned = re.search(r"^pytz\b", req, re.MULTILINE) is not None
    assert pinned == bool(users), f"pytz 사용처 {users} ↔ requirements 핀 {pinned}"


def test_primp_pin_matches_direct_import():
    """Core/llm/rag_search.py가 primp를 직접 import한다(본문 추출) — ddgs가 끌어오더라도 직접 의존은 고정해야
    새 설치에서 버전이 흔들리지 않는다(ddgs의 하한 primp>=1.3.1만으로는 부족)."""
    import re
    rag = (ROOT / "Core" / "llm" / "rag_search.py").read_text(encoding="utf-8")
    req = (ROOT / "requirements.txt").read_text(encoding="utf-8")
    imports_primp = re.search(r"^\s*import\s+primp\b", rag, re.MULTILINE) is not None
    pinned = re.search(r"^primp==", req, re.MULTILINE) is not None
    assert imports_primp == pinned, f"primp 직접 import {imports_primp} ↔ requirements 고정 {pinned}"
