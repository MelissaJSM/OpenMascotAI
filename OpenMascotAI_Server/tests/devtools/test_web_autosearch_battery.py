# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_web_autosearch_battery.py
# 실측 배터리의 채점·판정 함수(네트워크·모델 없이 돌아가는 순수 부분)와 발화 목록 크기.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

import Core.jarvis as jt
import Core.server.handlers.chat as chat
from devtools.eval import prompts_web
from devtools.eval.web_autosearch_battery import (_hook_executed, classify_phrase_source, score_chat, score_image,
                                                  summarize, summarize_image)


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


def test_hook_executed_survives_current_dispatch_tool_batch_signature(monkeypatch):
    """_hook_executed는 *args/**kwargs로 그대로 넘기므로 server_only 등 새 키워드가 추가돼도
    깨지지 않아야 한다 — 실제(현재) _dispatch_tool_batch 시그니처를 흉내 낸 페이크로 검증."""
    async def fake_dispatch_tool_batch(websocket, conn_key, calls, jarvis, say, tool_timeout,
                                       confirm_wait, budget, executed, extra_image_paths,
                                       turn_cache, cancel_ev=None, say_emit=None, server_only=False):
        executed.append(("web_search", {"q": "a"}, "ok"))
        executed.append(("read_webpage", {"url": "b"}, "ok"))
        return ["msg"]

    monkeypatch.setattr(chat.jarvis_turn, "_dispatch_tool_batch", fake_dispatch_tool_batch)

    collected: list = []
    _hook_executed(collected)

    exec_list: list = []
    result = asyncio.run(chat.jarvis_turn._dispatch_tool_batch(
        object(), "c", [], {}, None, 1.0, 1.0, 3, exec_list, [], {},
        cancel_ev=None, say_emit=None, server_only=True))

    assert collected == exec_list
    assert result == ["msg"]

    # 같은 턴 안의 두 번째 배치 — 이미 옮겨온 항목을 중복시키지 않고 새로 생긴 것만 붙는다.
    result2 = asyncio.run(chat.jarvis_turn._dispatch_tool_batch(
        object(), "c", [], {}, None, 1.0, 1.0, 3, exec_list, [], {},
        cancel_ev=None, say_emit=None, server_only=True))

    assert collected == exec_list
    assert len(collected) == 4
    assert result2 == ["msg"]


def _row(id_, expect, searched, identified, first=1.5, query="q", final="답"):
    return {"id": id_, "text": "질문", "expect_search": expect, "searched": searched, "identified": identified,
            "query": query, "first_audio": first, "final": final}


def test_score_image_applies_spec_thresholds():
    """스펙 2026-10-07 image-lookup §5-4 — 양성 검색 ≥ 8/10·정답 ≥ 7/10, 음성 검색 ≤ 1/5."""
    pos = [_row(f"P{i}", True, True, True) for i in range(1, 8)] + [_row("P8", True, True, False)] + \
          [_row("P9", True, False, False), _row("P10", True, False, True)]
    neg = [_row(f"N{i}", False, False, True) for i in range(1, 5)] + [_row("N5", False, True, True)]
    s = score_image(pos + neg)
    assert (s["pos_total"], s["neg_total"]) == (10, 5)
    assert (s["searched_pos"], s["identified_pos"], s["false_calls"]) == (8, 8, 1)
    assert s["passed"] is True and s["first_audio_p50"] == 1.5
    assert score_image(pos + neg + [_row("N6", False, True, True)])["passed"] is False      # 오호출 2
    assert score_image(pos[:-1] + [_row("P10", True, False, False)] + neg)["identified_pos"] == 7


def test_summarize_image_renders_table_with_each_case():
    rows = [_row("P1", True, True, True, query="치즈라면", final="오뚜기예요.\n맛있죠"), _row("N1", False, False, True, query="")]
    md = summarize_image(score_image(rows), rows, character="lucia", hint=False)
    assert "블록 OFF(기준선)" in md and "| P1 |" in md and "| 치즈라면 |" in md and "오뚜기예요. 맛있죠" in md
    assert "| N1 |" in md and "| — |" in md
