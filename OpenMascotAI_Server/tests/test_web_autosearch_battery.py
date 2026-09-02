# ──────────────────────────────────────────────────────────────────────────────
# tests/test_web_autosearch_battery.py
# 실측 배터리의 채점·판정 함수(네트워크·모델 없이 돌아가는 순수 부분)와 발화 목록 크기.
# ──────────────────────────────────────────────────────────────────────────────
import Core.ai.jarvis_tools as jt
from devtools.eval import prompts_web
from devtools.eval.web_autosearch_battery import classify_phrase_source, score_chat, summarize


def test_prompt_lists_have_expected_sizes():
    assert len(prompts_web.SEARCH_NEEDED) == 20
    assert len(prompts_web.NO_SEARCH) == 20
    assert len(prompts_web.JARVIS_TOOL_NEEDED) == 20
    assert len(prompts_web.JARVIS_NO_TOOL) == 20


def test_classify_phrase_source():
    ops = ["status:fetch_context", "status:processing", "chat_segment", "status:tool_running", "chat_segment", "chat_end"]
    server_phrase = jt.TOOL_SAY["web_search"][0]
    assert classify_phrase_source(ops, [server_phrase, "맑아요"], searched=True) == "server"
    assert classify_phrase_source(ops, ["날씨 찾아볼게요.", "맑아요"], searched=True) == "model"
    silent = ["status:fetch_context", "status:processing", "status:tool_running", "chat_segment", "chat_end"]
    assert classify_phrase_source(silent, ["맑아요"], searched=True) == "none"
    assert classify_phrase_source(["chat_segment", "chat_end"], ["안녕"], searched=False) == "n/a"


def test_score_chat_applies_spec_thresholds():
    pos = [{"searched": True, "phrase": "server"}] * 18 + [{"searched": False, "phrase": "n/a"}] * 2
    neg = [{"searched": False}] * 19 + [{"searched": True}]
    s = score_chat(pos, neg)
    assert s["recall"] == 18 and s["false_calls"] == 1 and s["phrase_ok"] == 18
    assert s["passed"] is True
    s2 = score_chat(pos, neg + [{"searched": True}])
    assert s2["passed"] is False


def test_summarize_renders_markdown_table():
    md = summarize({"recall": 18, "false_calls": 1, "phrase_ok": 18, "phrase_model": 3,
                    "first_audio_p50": 1.9, "passed": True}, mode="chat", character="lucia")
    assert "| 재현율 | 18/20 |" in md and "PASS" in md
