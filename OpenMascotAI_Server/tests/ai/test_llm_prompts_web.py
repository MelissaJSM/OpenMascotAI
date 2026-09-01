# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_web.py
# [웹 검색] 지시문 — 일반 채팅 빌더(build_web_chat_messages)와 자비스 빌더가 같은 상수를
# 같은 순서로 붙이는지, 라우터가 AUTOSEARCH 기본 off에서 일반 채팅에서도 꺼지는지.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib

import Core.ai.llm_prompts as llm_prompts
import Core.runtime.server_config as server_config


def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "검색지시")


def _fake_search(monkeypatch, docs, calls):
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "text", "confidence": 0.99})

    def fake(**kw):
        calls.append(kw)
        return {"best_text": "맑음" if docs else "", "docs": docs, "search_query": kw["search_query"]}

    monkeypatch.setattr(llm_prompts, "preprocess_webrag", fake)


def test_web_addendum_text_is_pinned():
    """서버 상수 = 데이터셋 system = 노트북 상수(바이트 고정). 문구를 바꾸면 재학습이 필요하다."""
    a = llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM
    assert a.startswith("\n\n[웹 검색]\n- ")
    lines = a.strip().splitlines()
    assert lines[0] == "[웹 검색]"
    assert len(lines) == 5 and all(ln.startswith("- ") for ln in lines[1:])
    for kw in ("web_search", "한마디 먼저", "지어내지", "솔직히", "검색하지 않는다"):
        assert kw in a
    assert len(a) < 400, "프롬프트 토큰 절약 — 짧게 유지"
    # 문구를 바꾸면 데이터셋·노트북도 함께 바꾸고 재학습 — 그때 이 해시도 갱신.
    assert hashlib.sha256(a.encode("utf-8")).hexdigest() == "d058cbde8178f72abc42e6df57d72abf0278722a7c5c083fab66fe9c57a28ab1"


def test_build_web_chat_messages_appends_only_web_addendum(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    out = llm_prompts.build_web_chat_messages("오늘 서울 날씨", [], "")
    sysm = out[0]["content"]
    assert sysm.startswith("페르소나")
    assert sysm.endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert "[자비스 모드]" not in sysm
    assert out[-1]["role"] == "user" and "오늘 서울 날씨" in out[-1]["content"]


def test_jarvis_builder_appends_jarvis_then_web(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    out = llm_prompts.build_jarvis_chat_messages("메모장 켜줘", [], "")
    sysm = out[0]["content"]
    assert sysm.endswith(llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert sysm.count("[웹 검색]") == 1 and sysm.count("[자비스 모드]") == 1


def test_builders_without_system_insert_combined_addendum(monkeypatch):
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [{"role": "user", "content": "hi"}])
    web = llm_prompts.build_web_chat_messages("hi", [], "")
    assert web[0] == {"role": "system", "content": llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM.strip()}
    jarvis = llm_prompts.build_jarvis_chat_messages("hi", [], "")
    assert jarvis[0] == {"role": "system",
                         "content": (llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM).strip()}


def test_plain_chat_skips_router_when_autosearch_off(monkeypatch):
    """AUTOSEARCH 기본 off — 일반 채팅 빌더도 라우터를 부르지 않는다(2026-09-02부터)."""
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: (_ for _ in ()).throw(AssertionError("라우터가 호출됨")))
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" not in plain[-1]["content"]
    assert calls == []


def test_plain_chat_uses_router_when_autosearch_on(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.setenv("AUTOSEARCH", "on")
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" in plain[-1]["content"]
    assert len(calls) == 1


def test_explicit_autosearch_argument_overrides_env(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False, autosearch=True)
    assert "[실시간 네트워크 참고 정보]" in plain[-1]["content"]
    assert len(calls) == 1
