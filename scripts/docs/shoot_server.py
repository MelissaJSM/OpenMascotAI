# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_server.py
# 서버 관리 UI 스크린샷 자동 촬영 — 사용설명서(docs/manual)용.
#
# 왜 이 구조인가: 저장소 pytest는 conda ProjectLucia 환경에서 도는데 거기에 playwright가
# 없다. 그래서 판정 로직은 모듈 최상위에 순수 함수로 두고, Playwright는 shoot() 안에서만
# 지연 import 한다. 촬영 자체는 `uv run --with playwright python scripts/docs/shoot_server.py`
# 로 돌린다.
#
# 마스킹 원칙: 윈도우 계정명은 어떤 그림에도 남기지 않는다. 덧칠이 아니라 캡처 직전에
# DOM 텍스트를 바꾼 뒤 찍는다 — 빠뜨릴 여지가 없고 그림도 자연스럽다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import os

# 관리 UI 왼쪽 네비게이션 순서 (Ui/web/index.html:19~28의 button.nav-btn[data-tab])
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about",
]

DEFAULT_ACCOUNT = os.environ.get("USERNAME") or os.environ.get("USER") or ""


def replacement_for(lang: str) -> str:
    """그림에 남길 대체 문자열 — 문서 언어를 따른다."""
    return "user" if lang == "en" else "사용자"


def contains_account(text: str, account: str) -> bool:
    """account가 남아 있으면 True. account가 비면 검사할 것이 없으므로 False."""
    if not account:
        return False
    return account in text
