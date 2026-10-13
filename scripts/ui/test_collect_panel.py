# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_collect_panel.py
# 관리 패널 기본 화면 글 수집기의 순수 함수 테스트 — 주소 만들기·항목 만들기·수집 스크립트 계약·검사기 연결.
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
# EN: Pure-function tests for the control-panel simple-view collector (URL, items, collect-script contract, checker hook).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import check_simple_view as c
import collect_panel as cp


def test_page_url_adds_view_and_lang():
    assert cp.page_url("http://127.0.0.1:3990/", "en") == "http://127.0.0.1:3990/?view=simple&lang=en"
    assert cp.page_url("http://127.0.0.1:3990", "ko", "advanced") == "http://127.0.0.1:3990/?view=advanced&lang=ko"


@pytest.mark.parametrize("lang, view", [("jp", "simple"), ("ko", "expert")])
def test_page_url_rejects_unknown(lang, view):
    with pytest.raises(ValueError):
        cp.page_url("http://127.0.0.1:3990", lang, view)


def test_to_items_dedupes_and_drops_blank():
    items = cp.to_items("tab/monitoring", "ko", ["준비됨", "  ", "준비됨", "시작", None])
    assert items == [{"lang": "ko", "where": "tab/monitoring", "text": "준비됨"},
                     {"lang": "ko", "where": "tab/monitoring", "text": "시작"}]


def test_items_feed_the_checker():
    items = cp.to_items("tab/llm", "ko", ["컨텍스트 13312", "대화 모델"])
    got = [(v.where, v.rule_id) for v in c.check_items(items, c.load_terms())]
    assert got == [("tab/llm", "context-ko")]


def test_visible_text_script_skips_user_data_details_and_hidden():
    # 사용자 데이터·'▸ 자세히'·글 상자·선택지 목록은 빼고, 안내 글·고른 선택지는 넣고, 숨은 요소는 뺀다는 계약
    js = cp.VISIBLE_TEXTS_JS
    for needle in ("[data-user-text]", "[data-detail]", "textarea", "select", "placeholder", "selectedIndex",
                   "getClientRects", "display"):
        assert needle in js, needle
