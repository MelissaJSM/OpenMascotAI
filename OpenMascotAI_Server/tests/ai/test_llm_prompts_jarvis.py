# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_jarvis.py
# 자비스 모드 시스템 지시문(build_jarvis_chat_messages) — system 메시지 끝에만 덧붙는지 검증.
# 자동 RAG 경로 토글(JARVIS_AUTOSEARCH)·턴 검색 캐시 채우기도 여기서 본다.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib

import Core.ai.llm_prompts as llm_prompts
import Core.runtime.server_config as server_config


def test_build_jarvis_chat_messages_appends_addendum_to_system_only(monkeypatch):
    base = [{"role": "system", "content": "페르소나"},
            {"role": "user", "content": "이전"}, {"role": "assistant", "content": "답"},
            {"role": "user", "content": "[사용자 메시지]\n메모장 켜줘"}]
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [dict(m) for m in base])

    out = llm_prompts.build_jarvis_chat_messages("메모장 켜줘", [], "", has_image=False, summary="")
    assert out[0]["role"] == "system"
    assert out[0]["content"].startswith("페르소나")
    assert llm_prompts.JARVIS_SYSTEM_ADDENDUM.strip() in out[0]["content"]
    assert out[1:] == base[1:]


def test_build_jarvis_chat_messages_without_system_inserts_one(monkeypatch):
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [{"role": "user", "content": "hi"}])
    out = llm_prompts.build_jarvis_chat_messages("hi", [], "")
    assert out[0] == {"role": "system",
                      "content": (llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM).strip()}
    assert out[1] == {"role": "user", "content": "hi"}


def test_addendum_mentions_core_rules():
    a = llm_prompts.JARVIS_SYSTEM_ADDENDUM
    for kw in ("도구", "호출", "거부", "list_windows"):
        assert kw in a
    assert len(a) < 900, "프롬프트 토큰 절약 — 짧게 유지"


def test_addendum_text_is_pinned():
    """서버 상수 = 데이터셋 tools config system = 노트북 6종 상수(바이트 고정).
    문구를 바꾸면 데이터셋·노트북도 함께 바꾸고 재학습 — 그때 이 해시도 갱신."""
    a = llm_prompts.JARVIS_SYSTEM_ADDENDUM
    assert hashlib.sha256(a.encode("utf-8")).hexdigest() == "35784a22f4dfd2e4498cfd172efe54990920e1413e39273870cebc936047069e"


def test_addendum_forbids_faking_scheduled_tool_completion():
    """예약형 도구(타이머·알람·리마인더)의 결과를 완료로 각색하지 말라는 지시가 있어야 한다.

    2026-08-26 실측: set_timer가 "10초 뒤에 알려드릴게요"를 돌려줬는데 모델이 만료 5초 전에
    "[알람] [띠링! 10초 끝났어요!"라고 응답했다. 실제 알림은 클라이언트가 따로 보내므로
    사용자에게는 같은 사건이 두 번 온 것처럼 보인다.
    """
    a = llm_prompts.JARVIS_SYSTEM_ADDENDUM
    for kw in ("타이머", "알람", "리마인더", "예약"):
        assert kw in a, f"예약형 도구 지시에 '{kw}'가 없다"
    scheduled = next(ln for ln in a.splitlines() if "타이머" in ln)
    assert "지어내지" in scheduled, "완료를 지어내지 말라는 금지가 명시되어야 한다"


def test_addendum_carries_the_prompt_variant_guards():
    """2026-08-27 프롬프트 변형 실측(스펙 부록 F)에서 채택한 세 줄이 남아 있어야 한다.

    V0(기존 7줄) 대비 V3(10줄)이 전체 정확도 86→90 %, HOWTO 81→91 %, 특이도 79→86 %,
    CMD_SOFT 재현율 96→100 %. 세 줄 중 하나라도 빠지면 그 실측이 무효가 된다.
    """
    lines = llm_prompts.JARVIS_SYSTEM_ADDENDUM.splitlines()

    howto = next((ln for ln in lines if "방법·가능 여부" in ln), None)
    assert howto, "방법·능력 질문 가드 줄이 없다"
    assert "도구를 부르지 말고" in howto and "실제로 해 달라는 요청일 때만" in howto, \
        "가드가 진짜 명령까지 죽이지 않도록 '실제 요청일 때만 부른다'는 반대쪽 문구가 함께 있어야 한다"

    mixed = next((ln for ln in lines if "잡담과 명령이 한 턴에" in ln), None)
    assert mixed and "잡담에도 한 마디 답한다" in mixed, "잡담+명령 혼합 턴 지시가 없다"

    cancel = next((ln for ln in lines if "취소" in ln and "되돌려" in ln), None)
    assert cancel, '"취소"·"되돌려" 판단 기준 줄이 없다'
    assert "직전에 실제로 한 동작" in cancel and "되묻는다" in cancel


# ── 자동 RAG 경로 토글·턴 캐시 ───────────────────────────────────

def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "검색지시")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def _fake_search(monkeypatch, docs, calls):
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "text", "confidence": 0.99, "rule": "model"})

    def fake(**kw):
        calls.append(kw)
        return {"best_text": "### [문서 1 | DDGS Text] 내용: 맑음",
                "search_query": kw.get("search_query"), "docs": docs}

    monkeypatch.setattr(llm_prompts, "preprocess_webrag", fake)


def test_jarvis_turn_fills_search_cache_for_web_search_tool(monkeypatch):
    """JARVIS_AUTOSEARCH=on일 때: 자동 RAG가 찾은 문서를 턴 캐시에 남긴다.
    (실측상 모델이 검색어를 새로 써서 교차 히트는 드물다 — 메커니즘만 고정한다)"""
    _persona(monkeypatch)
    monkeypatch.setenv("JARVIS_AUTOSEARCH", "on")
    calls, docs = [], [{"title": "t", "url": "u", "snippet": "맑음"}]
    _fake_search(monkeypatch, docs, calls)

    cache = {}
    messages = llm_prompts.build_jarvis_chat_messages("오늘 서울 날씨", [], "", search_cache=cache)
    assert "[실시간 네트워크 참고 정보]" in messages[-1]["content"]
    assert cache == {"오늘 서울 날씨": docs}
    assert len(calls) == 1


def test_jarvis_turn_does_not_cache_empty_docs(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.setenv("JARVIS_AUTOSEARCH", "on")
    calls = []
    _fake_search(monkeypatch, [], calls)
    cache = {}
    llm_prompts.build_jarvis_chat_messages("오늘 서울 날씨", [], "", search_cache=cache)
    assert cache == {}


def test_autosearch_defaults_to_off_and_skips_auto_rag(monkeypatch):
    """기본값 off — 자비스 턴·일반 채팅 턴 모두 자동 RAG 문맥을 넣지 않는다(2026-09-02부터 양쪽).
    자동 문맥이 있으면 모델이 도구를 부르지 않고 근거 없는 회피 답변이 늘어난다(스펙 부록 B)."""
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)

    cache = {}
    jarvis = llm_prompts.build_jarvis_chat_messages("오늘 서울 날씨", [], "", search_cache=cache)
    assert "[실시간 네트워크 참고 정보]" not in jarvis[-1]["content"]
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" not in plain[-1]["content"]
    assert calls == [] and cache == {}


def test_autosearch_on_restores_the_old_auto_rag_behaviour(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.setenv("JARVIS_AUTOSEARCH", "on")
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)

    messages = llm_prompts.build_jarvis_chat_messages("오늘 서울 날씨", [], "")
    assert "[실시간 네트워크 참고 정보]" in messages[-1]["content"]
    assert len(calls) == 1
