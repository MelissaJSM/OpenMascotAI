from types import SimpleNamespace

import pytest

import Core.llm.rag_search as rag_search
from Core.llm import url_guard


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


def _ddgs_raising(exc):
    """어느 카테고리를 불러도 exc를 던지는 DDGS 대역 클래스."""
    class BrokenDDGS:
        def __init__(self, **kwargs):  # DDGS(timeout=...) 생성 인자 수용
            pass

        def __getattr__(self, name):
            def boom(*args, **kwargs):
                raise exc
            return boom
    return BrokenDDGS


def test_run_ddgs_search_returns_empty_when_ddgs_finds_nothing(monkeypatch):
    """ddgs는 결과가 없으면 DDGSException("No results found.")을 낸다 — 그것만 빈 목록(결과 없음)이다."""
    from ddgs.exceptions import DDGSException
    monkeypatch.setattr(rag_search, "DDGS", _ddgs_raising(DDGSException("No results found.")))
    assert rag_search.run_ddgs_search("쿼리", "text", max_results=3) == []


def test_run_ddgs_search_raises_when_the_search_engines_are_unreachable(monkeypatch):
    """인터넷이 끊겨 엔진에 닿지 못한 것은 '결과 없음'이 아니다 — SearchUnavailable로 올린다(점검 2026-11-17 S-6).
    ddgs는 엔진의 통신 예외를 DDGSException(그 예외)로 감싸 내고, ddgs 밖의 예외(소켓·이름 풀이)도 같은 취급."""
    from ddgs.exceptions import DDGSException, TimeoutException
    engine_error = DDGSException("ConnectError: dns error")
    for exc in (DDGSException(engine_error), RuntimeError("network down"), OSError("getaddrinfo failed")):
        monkeypatch.setattr(rag_search, "DDGS", _ddgs_raising(exc))
        with pytest.raises(rag_search.SearchUnavailable) as caught:
            rag_search.run_ddgs_search("쿼리", "text", max_results=3)
        assert caught.value.timed_out is False
        assert "인터넷 연결" in str(caught.value)

    monkeypatch.setattr(rag_search, "DDGS", _ddgs_raising(TimeoutException("operation timed out")))
    with pytest.raises(rag_search.SearchUnavailable) as caught:
        rag_search.run_ddgs_search("쿼리", "text", max_results=3)
    assert caught.value.timed_out is True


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


# ── 본문 추출의 대상 주소 검사(보안 부록 S7) ─────────────────────────────────
# 이름 풀이(url_guard.resolve_host)와 HTTP 클라이언트(_page_client)를 대역으로 바꾼다 — 실제 네트워크는 타지 않는다.

class _Resp:
    def __init__(self, status=200, location=None, markdown="# 제목\n\n본문"):
        self.status_code = status
        self.headers = {"location": location} if location else {}
        self.text_markdown = markdown


class _Client:
    def __init__(self):
        self.pages = {}
        self.requested = []

    def get(self, url):
        self.requested.append(url)
        return self.pages[url]


@pytest.fixture
def net(monkeypatch):
    names = {}

    def fake_resolve(host, port):
        if host not in names:
            raise OSError("name not found")
        return list(names[host])

    client = _Client()
    monkeypatch.setattr(url_guard, "resolve_host", fake_resolve)
    monkeypatch.setattr(rag_search, "_page_client", lambda: client)
    return SimpleNamespace(names=names, client=client)


@pytest.mark.parametrize("url", ["http://127.0.0.1:3990/private-path", "http://localhost:3545/private-path",
                                 "http://192.168.0.1/", "http://10.0.0.8/private-path", "http://169.254.1.1/private-path",
                                 "http://[::1]:3990/", "http://0.0.0.0:3545/", "http://intranet.example/",
                                 "http://news.example\\@127.0.0.1/p", "http://user@news.example/p",
                                 "file:///etc/host-file", "ftp://news.example/a", "https://unknown.example/"])
def test_extract_refuses_unsafe_or_non_public_targets_without_any_request(net, url):
    net.names.update({"localhost": ["127.0.0.1"], "intranet.example": ["10.1.2.3"],
                      "news.example": ["93.184.216.34"]})
    assert rag_search.fetch_full_content(url) == ""
    assert net.client.requested == []


def test_extract_requests_the_rebuilt_url_not_the_raw_input(net):
    """판정한 호스트와 실제로 요청하는 URL이 같다 — 대문자 호스트·조각(#)을 정규화한 형태로 요청한다."""
    net.names["news.example"] = ["93.184.216.34"]
    net.client.pages["https://news.example/a?b=1"] = _Resp(markdown="본문")
    assert rag_search.fetch_full_content("HTTPS://News.Example/a?b=1#frag") == "본문"
    assert net.client.requested == ["https://news.example/a?b=1"]


def test_extract_reads_public_page(net):
    net.names["news.example"] = ["93.184.216.34"]
    net.client.pages["https://news.example/a"] = _Resp(markdown="# 기사\n\n내용")
    assert rag_search.fetch_full_content("https://news.example/a") == "# 기사\n\n내용"


def test_extract_checks_every_redirect_hop(net):
    net.names.update({"a.example": ["93.184.216.34"], "b.example": ["93.184.216.35"]})
    net.client.pages["http://a.example/x"] = _Resp(301, "https://a.example/x")
    net.client.pages["https://a.example/x"] = _Resp(302, "https://b.example/final")
    net.client.pages["https://b.example/final"] = _Resp(markdown="끝")
    assert rag_search.fetch_full_content("http://a.example/x") == "끝"
    assert net.client.requested == ["http://a.example/x", "https://a.example/x", "https://b.example/final"]


@pytest.mark.parametrize("target", ["http://192.168.0.1/private-path", "http://127.0.0.1:3990/private-path",
                                    "http://inside.example/", "file:///etc/host-file",
                                    "http://news.example\\@127.0.0.1/p", "http://user@news.example/p"])
def test_extract_stops_at_redirect_to_unsafe_or_non_public_target(net, target):
    net.names.update({"a.example": ["93.184.216.34"], "inside.example": ["172.16.0.9"],
                      "news.example": ["93.184.216.34"]})
    net.client.pages["https://a.example/x"] = _Resp(302, target)
    assert rag_search.fetch_full_content("https://a.example/x") == ""
    assert net.client.requested == ["https://a.example/x"]


def test_extract_resolves_relative_redirects(net):
    net.names["a.example"] = ["93.184.216.34"]
    net.client.pages["https://a.example/old"] = _Resp(308, "/new?x=1")
    net.client.pages["https://a.example/new?x=1"] = _Resp(markdown="새 글")
    assert rag_search.fetch_full_content("https://a.example/old") == "새 글"


def test_extract_gives_up_on_redirect_loops_and_bad_answers(net):
    net.names["a.example"] = ["93.184.216.34"]
    net.client.pages["https://a.example/loop"] = _Resp(302, "https://a.example/loop")
    assert rag_search.fetch_full_content("https://a.example/loop") == ""
    assert len(net.client.requested) == rag_search.MAX_REDIRECTS + 1
    net.client.pages["https://a.example/gone"] = _Resp(404)
    net.client.pages["https://a.example/nowhere"] = _Resp(302)
    assert rag_search.fetch_full_content("https://a.example/gone") == ""
    assert rag_search.fetch_full_content("https://a.example/nowhere") == ""


def test_page_client_does_not_follow_redirects_by_itself(monkeypatch):
    """리다이렉트는 fetch_full_content가 단계마다 검사하며 직접 따라간다 — 클라이언트 자동 추적은 끈다."""
    seen = {}

    class SpyClient:
        def __init__(self, **kwargs):
            seen.update(kwargs)

    monkeypatch.setattr(rag_search.primp, "Client", SpyClient)
    rag_search._page_client()
    assert seen["follow_redirects"] is False
    assert seen["timeout"] == rag_search.DDGS_TIMEOUT_SEC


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


# ── 검색 지역값(검토 S10 후속): 위키백과는 한국어판, DuckDuckGo는 한국 지역 코드 ─────────────
def test_text_search_region_language_part_is_korean(monkeypatch):
    """ddgs는 지역값 하나를 모든 엔진에 넘기고 위키백과·구글 등은 나라-언어의 언어 부분을 쓴다 — kr-kr이면 kr.wikipedia
    (카누리어)로 갔다. 글 검색 지역값은 나라 kr, 언어 ko다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("서울 날씨", "text", max_results=3)
    country, lang = FakeDDGS.last.calls[0]["kwargs"]["region"].split("-")
    assert (country, lang) == ("kr", "ko")


@pytest.mark.parametrize("category", ["news", "images", "videos"])
def test_duckduckgo_only_categories_keep_the_duckduckgo_region_code(monkeypatch, category):
    """뉴스·그림·동영상은 DuckDuckGo 엔진뿐이라 DuckDuckGo 지역 코드(한국 kr-kr)를 그대로 쓴다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("서울", category, max_results=3)
    assert FakeDDGS.last.calls[0]["kwargs"]["region"] == "kr-kr"


def test_text_engines_get_korean_wikipedia_and_the_duckduckgo_korea_code():
    """이 검색기가 만드는 DDGS의 실제 엔진(설치된 ddgs, 네트워크 없이 요청만 만든다) — 글 검색 지역값으로 위키백과는 ko.wikipedia,
    구글은 한국어·한국, DuckDuckGo 글 엔진은 DuckDuckGo 지역 코드 kr-kr을 받는다. DuckDuckGo 쪽은 ddgs 9.16의 엔진 캐시에
    끼운 대역이라, 판을 올려 끼우기가 먹지 않으면 여기서 깨진다."""
    ddgs = rag_search._new_ddgs()
    region = rag_search.TEXT_REGION
    args = {"query": "서울", "region": region, "safesearch": "moderate", "timelimit": None}
    [wiki] = ddgs._get_engines("text", "wikipedia")
    wiki.build_payload(**args)
    assert wiki.search_url.startswith("https://ko.wikipedia.org/")
    [google] = ddgs._get_engines("text", "google")
    payload = google.build_payload(**args)
    assert (payload["hl"], payload["lr"], payload["cr"]) == ("ko-KR", "lang_ko", "countryKR")
    [duck] = ddgs._get_engines("text", "duckduckgo")
    assert duck.build_payload(**args)["l"] == "kr-kr"


# ── 글 검색 엔진 선택·백과사전 결과 자리(2026-10-07 실측) ─────────────────────────────────
# web_search는 최신 정보용인데 ddgs 'auto'는 백과사전 엔진(wikipedia·grokipedia)을 늘 먼저 묻고, 재정렬기(SimpleFilterRanker)가
# wikipedia.org 결과를 무조건 1위로 올린다 — "오늘 달러 환율"→"오일 달러 환류", "서울 날씨"→"서울 강씨"가 1번으로 LLM에 들어갔다.

def _installed_text_engines():
    from ddgs.engines import ENGINES
    return set(ENGINES["text"])


def test_text_search_asks_only_general_engines(monkeypatch):
    """글 검색은 설치된 ddgs의 글 엔진 가운데 백과사전 엔진을 뺀 나머지를 backend로 명시해 묻는다(auto가 아니다)."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("오늘 달러 환율", "text", max_results=5)
    backend = FakeDDGS.last.calls[0]["kwargs"]["backend"]
    assert backend != "auto"
    asked = set(backend.split(","))
    assert asked == _installed_text_engines() - rag_search.ENCYCLOPEDIA_ENGINES
    assert "wikipedia" in _installed_text_engines()          # 빼는 대상이 실제로 있는 판인지(판이 바뀌면 여기서 알린다)
    assert not (asked & rag_search.ENCYCLOPEDIA_ENGINES)


def test_text_search_engine_order_is_shuffled_like_auto():
    """엔진 순서는 호출마다 섞는다 — ddgs auto처럼 한 엔진에 요청이 몰려 차단(429·챌린지)되는 일을 줄인다."""
    orders = {rag_search._text_backends() for _ in range(30)}
    assert len(orders) > 1
    assert {frozenset(o.split(",")) for o in orders} == {frozenset(_installed_text_engines() - rag_search.ENCYCLOPEDIA_ENGINES)}


def test_text_backends_fall_back_to_auto_when_registry_is_unreadable(monkeypatch):
    """ddgs 판이 바뀌어 엔진 등록부를 못 읽으면 예전처럼 auto로 묻는다(검색이 죽는 것보다 낫다)."""
    monkeypatch.setattr(rag_search, "ENGINES", {})
    assert rag_search._text_backends() == "auto"


@pytest.mark.parametrize("category", ["news", "images", "videos", "books"])
def test_other_categories_keep_ddgs_auto_backend(monkeypatch, category):
    """뉴스·그림·동영상·책은 전용 엔진만 있어 backend를 건드리지 않는다."""
    _patch_ddgs(monkeypatch)
    rag_search.run_ddgs_search("서울", category, max_results=3)
    assert "backend" not in FakeDDGS.last.calls[0]["kwargs"]


def test_text_search_moves_wikipedia_pages_after_the_other_results(monkeypatch):
    """일반 엔진이 돌려준 위키백과 문서는 ddgs가 1위로 올려 놓아도 다른 결과 뒤로 보낸다 — 순서는 그 외 결과끼리 그대로, 번호도 다시 매긴다."""
    class WikiFirstDDGS(FakeDDGS):
        def text(self, query, **kwargs):
            return self._record("text", query, kwargs, [
                {"title": "손흥민 - 위키백과", "href": "https://ko.wikipedia.org/wiki/손흥민", "body": "축구 선수"},
                {"title": "손흥민 경기 결과 1", "href": "https://news.example/1", "body": "1골"},
                {"title": "손흥민 경기 결과 2", "href": "https://sports.example/2", "body": "2골"},
            ])

    monkeypatch.setattr(rag_search, "DDGS", WikiFirstDDGS)
    docs = rag_search.run_ddgs_search("손흥민 최근 경기 결과", "text", max_results=3)
    assert [d["url"] for d in docs] == ["https://news.example/1", "https://sports.example/2",
                                        "https://ko.wikipedia.org/wiki/손흥민"]
    assert [d["index"] for d in docs] == [1, 2, 3]


def test_text_search_keeps_a_wikipedia_only_result(monkeypatch):
    """위키백과 문서밖에 없으면 그대로 1건 — 뒤로 보낼 뿐 버리지 않는다."""
    class WikiOnlyDDGS(FakeDDGS):
        def text(self, query, **kwargs):
            return self._record("text", query, kwargs,
                                [{"title": "세종", "href": "https://ko.wikipedia.org/wiki/세종", "body": "조선 4대 왕"}])

    monkeypatch.setattr(rag_search, "DDGS", WikiOnlyDDGS)
    docs = rag_search.run_ddgs_search("세종대왕 업적", "text", max_results=3)
    assert [d["url"] for d in docs] == ["https://ko.wikipedia.org/wiki/세종"]
