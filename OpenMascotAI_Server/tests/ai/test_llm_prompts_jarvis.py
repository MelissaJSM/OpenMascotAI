# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_jarvis.py
# 자비스 모드 시스템 지시문(build_jarvis_chat_messages) — system 메시지 끝에만 덧붙는지 검증.
# ──────────────────────────────────────────────────────────────────────────────
import Core.ai.llm_prompts as llm_prompts


def test_build_jarvis_chat_messages_appends_addendum_to_system_only(monkeypatch):
    base = [{"role": "system", "content": "페르소나"},
            {"role": "user", "content": "이전"}, {"role": "assistant", "content": "답"},
            {"role": "user", "content": "[사용자 메시지]\n메모장 켜줘"}]
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [dict(m) for m in base])

    out = llm_prompts.build_jarvis_chat_messages("메모장 켜줘", [], "", user_info=None, has_image=False, summary="")
    assert out[0]["role"] == "system"
    assert out[0]["content"].startswith("페르소나")
    assert llm_prompts.JARVIS_SYSTEM_ADDENDUM.strip() in out[0]["content"]
    assert out[1:] == base[1:]


def test_build_jarvis_chat_messages_without_system_inserts_one(monkeypatch):
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [{"role": "user", "content": "hi"}])
    out = llm_prompts.build_jarvis_chat_messages("hi", [], "")
    assert out[0] == {"role": "system", "content": llm_prompts.JARVIS_SYSTEM_ADDENDUM.strip()}
    assert out[1] == {"role": "user", "content": "hi"}


def test_addendum_mentions_core_rules():
    a = llm_prompts.JARVIS_SYSTEM_ADDENDUM
    for kw in ("도구", "호출", "거부", "list_windows"):
        assert kw in a
    assert len(a) < 900, "프롬프트 토큰 절약 — 짧게 유지"
