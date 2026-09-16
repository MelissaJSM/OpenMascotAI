import Core.llm.rag_search as rag_search


class FakeDDGS:
    """어느 카테고리 메서드가 어떤 인자로 불렸는지 기록하는 DDGS 대역."""

    last = None

    def __init__(self, **kwargs):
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


def test_run_ddgs_search_never_fetches_full_content_for_search_results(monkeypatch):
    """검색 결과 본문 추가 fetch(DDGS.extract)는 제거됐다 — 스니펫만 쓴다 (왕복 1~2회 절감)."""
    _patch_ddgs(monkeypatch)
    monkeypatch.setattr(rag_search, "fetch_full_content",
                        lambda url: (_ for _ in ()).throw(AssertionError("extract 호출됨")))
    for category in ("text", "news", "images"):
        docs = rag_search.run_ddgs_search("쿼리", category, max_results=3)
        assert docs[0]["full_content"] == ""


def test_ddgs_client_is_created_with_timeout(monkeypatch):
    captured = {}

    class SpyDDGS(FakeDDGS):
        def __init__(self, **kwargs):
            captured.update(kwargs)
            super().__init__(**kwargs)

    monkeypatch.setattr(rag_search, "DDGS", SpyDDGS)
    rag_search.run_ddgs_search("쿼리", "text", max_results=3)
    assert captured.get("timeout") == rag_search.DDGS_TIMEOUT_SEC


def test_run_ddgs_search_books_has_no_region(monkeypatch):
    """ddgs.books는 region 인자를 받지 않는다 (기존 동작 유지)."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("쿼리", "books", max_results=3)
    assert "region" not in FakeDDGS.last.calls[0]["kwargs"]


def test_run_ddgs_search_returns_empty_on_exception(monkeypatch):
    class BrokenDDGS:
        def __init__(self, **kwargs):  # DDGS(timeout=...) 생성 인자 수용
            pass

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


def test_keyword_gate_functions_are_removed():
    """하드코딩 키워드 게이트는 완전히 삭제되어야 한다 (회귀 방지)."""
    assert not hasattr(rag_search, "is_search_needed")
    assert not hasattr(rag_search, "detect_search_intent")
    assert not hasattr(rag_search, "ALL_SEARCH_KEYWORDS")


def test_auto_rag_preprocessor_is_removed():
    """자동 RAG 주입(라우터 → preprocess_webrag → 프롬프트) 경로는 라우터 퇴역과 함께 삭제됐다."""
    assert not hasattr(rag_search, "preprocess_webrag")
    assert not hasattr(rag_search, "NO_RESULT_TEXT")
    assert not hasattr(rag_search, "RAG_MAX_CONTEXT_CHARS")
