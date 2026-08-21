import Core.ai.rag_search as rag_search


class FakeDDGS:
    """어느 카테고리 메서드가 어떤 인자로 불렸는지 기록하는 DDGS 대역."""

    last = None

    def __init__(self):
        FakeDDGS.last = self
        self.calls = []

    def _record(self, method, query, kwargs, results):
        self.calls.append({"method": method, "query": query, "kwargs": kwargs})
        return results

    def text(self, query, **kwargs):
        return self._record("text", query, kwargs,
                            [{"title": "t", "href": "http://a", "body": "b"}])

    def news(self, query, **kwargs):
        return self._record("news", query, kwargs,
                            [{"title": "n", "url": "http://n", "body": "nb"}])

    def images(self, query, **kwargs):
        return self._record("images", query, kwargs,
                            [{"title": "i", "image": "http://img", "source": "src", "thumbnail": "http://th"}])

    def videos(self, query, **kwargs):
        return self._record("videos", query, kwargs,
                            [{"title": "v", "content": "http://vid", "description": "vd"}])

    def books(self, query, **kwargs):
        return self._record("books", query, kwargs,
                            [{"title": "b", "url": "http://book", "info": "bi"}])


def _patch_ddgs(monkeypatch):
    FakeDDGS.last = None
    monkeypatch.setattr(rag_search, "DDGS", FakeDDGS)
    # 본문 추출은 네트워크를 타므로 항상 차단
    monkeypatch.setattr(rag_search, "fetch_full_content", lambda url: "본문내용")


def test_run_ddgs_search_dispatches_each_category(monkeypatch):
    """category 인자가 해당 ddgs 메서드로 그대로 디스패치되어야 한다."""
    _patch_ddgs(monkeypatch)
    for category, method in [("text", "text"), ("news", "news"),
                             ("images", "images"), ("videos", "videos"),
                             ("books", "books")]:
        docs = rag_search.run_ddgs_search("쿼리", category, max_results=3)
        assert FakeDDGS.last.calls[0]["method"] == method
        assert FakeDDGS.last.calls[0]["query"] == "쿼리"
        assert len(docs) == 1


def test_run_ddgs_search_unknown_category_falls_back_to_text(monkeypatch):
    """스펙: category가 유효 목록 외 값이면 text로 폴백한다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("쿼리", "weather", max_results=3)
    assert FakeDDGS.last.calls[0]["method"] == "text"


def test_run_ddgs_search_extracts_full_content_only_for_text_and_news(monkeypatch):
    """text/news 상위 결과만 본문 추출(full_content)하고 images 등은 하지 않는다."""
    _patch_ddgs(monkeypatch)
    text_docs = rag_search.run_ddgs_search("쿼리", "text", max_results=3)
    assert text_docs[0]["full_content"] == "본문내용"

    image_docs = rag_search.run_ddgs_search("쿼리", "images", max_results=3)
    assert image_docs[0]["full_content"] == ""


def test_run_ddgs_search_books_has_no_region(monkeypatch):
    """ddgs.books는 region 인자를 받지 않는다 (기존 동작 유지)."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("쿼리", "books", max_results=3)
    assert "region" not in FakeDDGS.last.calls[0]["kwargs"]


def test_run_ddgs_search_returns_empty_on_exception(monkeypatch):
    class BrokenDDGS:
        def __getattr__(self, name):
            def boom(*args, **kwargs):
                raise RuntimeError("network down")
            return boom

    monkeypatch.setattr(rag_search, "DDGS", BrokenDDGS)
    assert rag_search.run_ddgs_search("쿼리", "text", max_results=3) == []


# ── extract 카테고리 ──────────────────────────────────────────────────────────

def test_extract_category_pulls_url_content(monkeypatch):
    """extract 판정 시 메시지 속 URL의 본문을 단일 문서로 돌려준다."""
    _patch_ddgs(monkeypatch)
    docs = rag_search.run_ddgs_search(
        "이 글 요약해줘 https://example.com/article?id=1", "extract", max_results=3)

    assert len(docs) == 1
    assert docs[0]["url"] == "https://example.com/article?id=1"
    assert docs[0]["full_content"] == "본문내용"
    # URL 본문 추출 경로는 ddgs 검색 메서드를 태우지 않는다
    assert FakeDDGS.last is None


def test_extract_category_without_url_falls_back_to_text_search(monkeypatch):
    """스펙: extract 판정인데 URL이 없으면 text 검색으로 폴백한다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("이 글 요약해줘", "extract", max_results=3)
    assert FakeDDGS.last.calls[0]["method"] == "text"


def test_extract_category_returns_empty_when_extraction_fails(monkeypatch):
    _patch_ddgs(monkeypatch)
    monkeypatch.setattr(rag_search, "fetch_full_content", lambda url: "")
    docs = rag_search.run_ddgs_search("https://example.com 봐줘", "extract", max_results=3)
    assert docs == []


# ── preprocess_webrag ────────────────────────────────────────────────────────

def test_preprocess_webrag_no_longer_gates_by_keywords(monkeypatch):
    """검색 여부 판단은 호출자(라우터) 몫 — 키워드가 전혀 없는 문장도 검색을 실행해야 한다."""
    _patch_ddgs(monkeypatch)
    result = rag_search.preprocess_webrag(
        question="오늘 기분이 좋네", search_query="서울 벚꽃 개화 시기", category="text"
    )
    assert FakeDDGS.last.calls[0]["query"] == "서울 벚꽃 개화 시기"
    assert result["docs"], "검색이 실행되어 docs가 채워져야 한다"
    assert "[문서 1" in result["best_text"]


def test_preprocess_webrag_reports_no_results(monkeypatch):
    monkeypatch.setattr(rag_search, "run_ddgs_search", lambda *a, **k: [])
    result = rag_search.preprocess_webrag(question="q", search_query="q", category="text")
    assert result["docs"] == []
    assert result["best_text"] == "검색 결과를 찾지 못했습니다."


def test_keyword_gate_functions_are_removed():
    """하드코딩 키워드 게이트는 완전히 삭제되어야 한다 (회귀 방지)."""
    assert not hasattr(rag_search, "is_search_needed")
    assert not hasattr(rag_search, "detect_search_intent")
    assert not hasattr(rag_search, "ALL_SEARCH_KEYWORDS")
