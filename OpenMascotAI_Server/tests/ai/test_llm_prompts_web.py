# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_web.py
# [웹 검색] 지시문 — 일반 채팅 빌더(build_web_chat_messages)와 자비스 빌더가 같은 상수를
# 같은 순서로 붙이는지, 일반 채팅 프롬프트에 검색 문맥이 미리 들어가지 않는지(라우터 퇴역).
# ──────────────────────────────────────────────────────────────────────────────
import hashlib

import Core.ai.llm_prompts as llm_prompts
import Core.runtime.server_config as server_config


def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")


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
    out = llm_prompts.build_web_chat_messages("오늘 서울 날씨", [], "")
    sysm = out[0]["content"]
    assert sysm.startswith("페르소나")
    assert sysm.endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert "[자비스 모드]" not in sysm
    assert out[-1]["role"] == "user" and "오늘 서울 날씨" in out[-1]["content"]


def test_jarvis_builder_appends_jarvis_then_web(monkeypatch):
    _persona(monkeypatch)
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


def test_plain_chat_never_injects_search_context(monkeypatch):
    """라우터 퇴역(스펙 2026-09-02 §8) — 일반 채팅 빌더는 검색 문맥을 프롬프트에 미리 넣지 않는다."""
    _persona(monkeypatch)
    plain = llm_prompts.build_web_chat_messages("오늘 서울 날씨", [], "")
    assert "[실시간 네트워크 참고 정보]" not in plain[-1]["content"]
    assert "[검색 관련 지시사항]" not in plain[-1]["content"]
