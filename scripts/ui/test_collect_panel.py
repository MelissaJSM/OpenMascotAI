# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_collect_panel.py
# 관리 패널 기본 화면 글 수집기의 순수 함수 테스트 — 주소 만들기·항목 만들기·수집 스크립트 계약·검사기 연결.
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
# EN: Pure-function tests for the control-panel simple-view collector (URL, items, collect-script contract, checker hook).
# ──────────────────────────────────────────────────────────────────────────────
import json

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
                   "checkVisibility"):
        assert needle in js, needle


def test_gathered_rejects_empty():
    with pytest.raises(cp.CollectError):
        cp._gathered("tab/llm", "ko", ["  ", None])
    assert cp._gathered("tab/llm", "ko", ["대화 모델"]) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]


def test_main_exit_codes(tmp_path, monkeypatch):
    out = tmp_path / "c.json"
    monkeypatch.setattr(cp, "collect", lambda base_url, langs: cp.to_items("tab/llm", "ko", ["대화 모델"]))
    assert cp.main(["--out", str(out)]) == 0
    assert json.loads(out.read_text(encoding="utf-8")) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]
    monkeypatch.setattr(cp, "collect", lambda base_url, langs: cp.to_items("tab/llm", "ko", ["컨텍스트 13312"]))
    assert cp.main(["--out", str(out)]) == 1
    assert cp.main(["--out", str(out), "--no-check"]) == 0


def test_main_returns_2_when_collect_fails(tmp_path, monkeypatch):
    def boom(base_url, langs):
        raise cp.CollectError("[ko] tab/llm: 0")
    monkeypatch.setattr(cp, "collect", boom)
    out = tmp_path / "c.json"
    assert cp.main(["--out", str(out)]) == 2
    assert not out.exists()


def test_visible_text_script_on_fixture_page():
    """실제 크로미움에서 — 접힌 details 안·숨김·글 상자·사용자 데이터·자세히는 빼고, 안내 글·고른 선택지는 넣고, 공백은 접는다.
    playwright가 있을 때만(uv run --with playwright --with pytest) — conda 환경에서는 건너뛴다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="root">
  <p>보임</p>
  <details><summary>접힘 제목</summary><p>접힌 내용</p></details>
  <details open><summary>펼침 제목</summary><p>펼친 내용</p></details>
  <div style="visibility:hidden">숨김</div>
  <div hidden>hidden 속성</div>
  <div style="display:none">display none</div>
  <select><option>고르지 않음</option><option selected>고른 것</option></select>
  <select data-user-text><option selected>사용자 선택</option></select>
  <input placeholder="안내 글">
  <textarea>글 상자 내용</textarea>
  <div data-user-text><span>사용자 글</span></div>
  <div data-detail><span>자세히 글</span></div>
  <p>여러   칸
     공백</p>
</div>"""
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            got = page.evaluate(cp.VISIBLE_TEXTS_JS, "#root")
        finally:
            browser.close()
    assert got == ["보임", "접힘 제목", "펼침 제목", "펼친 내용", "여러 칸 공백", "안내 글", "고른 것"]
