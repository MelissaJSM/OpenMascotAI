# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts.py
# 프롬프트 빌더(Core/ai/llm_prompts) — RAG 컨텍스트 주입 규칙.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.ai.llm_prompts as llm_prompts
import Core.ai.rag_search as rag_search
import Core.runtime.server_config as server_config


@pytest.fixture(autouse=True)
def _autosearch_on(monkeypatch):
    """이 파일은 자동 RAG 주입 경로 자체를 검증한다 — 2026-09-02부터 기본 off라 명시적으로 켠다."""
    monkeypatch.setenv("AUTOSEARCH", "on")


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "검색지시")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def _route_search(monkeypatch, best_text):
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "text", "confidence": 0.99, "rule": "model"})
    monkeypatch.setattr(llm_prompts, "preprocess_webrag", lambda **kw: {"best_text": best_text})


def test_no_result_fallback_text_is_not_injected(monkeypatch):
    """검색이 결과 없음/타임아웃으로 폴백하면 RAG 블록을 프롬프트에 넣지 않는다.
    (선행 버그: 가드가 '검색 결과가 없습니다'를 찾았지만 실제 폴백 문구는 '…찾지 못했습니다'라
    한 번도 발동하지 않았다 — 이제 rag_search.NO_RESULT_TEXT 상수로 판별한다.)"""
    _set_persona(monkeypatch)
    _route_search(monkeypatch, rag_search.NO_RESULT_TEXT)
    messages = llm_prompts._build_chat_messages("오늘 날씨", [], "", has_image=False)
    user = messages[-1]["content"]
    assert "[실시간 네트워크 참고 정보]" not in user
    assert "[검색 관련 지시사항]" not in user
    assert rag_search.NO_RESULT_TEXT not in user


def test_real_search_context_is_injected(monkeypatch):
    _set_persona(monkeypatch)
    _route_search(monkeypatch, "### [문서 1 | DDGS Text]\n- 제목: t\n- 링크: u\n- 내용: 맑음\n")
    messages = llm_prompts._build_chat_messages("오늘 날씨", [], "", has_image=False)
    user = messages[-1]["content"]
    assert "[실시간 네트워크 참고 정보]" in user and "맑음" in user
    assert "[검색 관련 지시사항]" in user


def test_rag_cost_constants_are_pinned():
    """성능 상수의 실제 값 — 테스트가 상수를 monkeypatch하므로 값 자체는 여기서 고정한다."""
    assert rag_search.RAG_MAX_CONTEXT_CHARS == 1200
    assert rag_search.RAG_SEARCH_TIMEOUT_SEC == 6.0
    assert rag_search.DDGS_TIMEOUT_SEC == 5


def test_concept_is_used_verbatim_no_format(monkeypatch):
    """변수 체계 폐기(2026-08-27) — 컨셉은 치환 없이 그대로 쓰이고 {중괄호}도 안전하다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "당신은 루시아입니다. {이런 중괄호}도 문제없다.")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "USER_GENDER", "여성")
    monkeypatch.setattr(server_config.LLM, "USER_BIRTH", "1993-06-02")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    system = msgs[0]["content"]
    assert "당신은 루시아입니다. {이런 중괄호}도 문제없다." in system
    assert "멜리사" in system and "여성" in system and "1993-06-02" in system


def test_user_info_block_omitted_when_name_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "컨셉")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    assert "인적 정보" not in msgs[0]["content"]


def test_search_instruction_is_used_verbatim(monkeypatch):
    """검색 지시어(LLM_RAG_SEARCH_FORMAT)도 치환 없이 원문 그대로 — {중괄호} 안전."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "컨셉")
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "검색시 {지시} 그대로")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "news", "confidence": 1.0, "rule": "model"})
    monkeypatch.setattr(llm_prompts, "preprocess_webrag",
                        lambda **kw: {"best_text": "검색결과", "docs": [], "search_query": "q"})
    msgs = llm_prompts._build_chat_messages("오늘 뉴스", [], "")
    joined = "\n".join(m["content"] for m in msgs)
    assert "검색시 {지시} 그대로" in joined
