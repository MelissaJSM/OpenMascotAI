# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_tool_turn.py
# 자비스 턴의 도구 왕복(assistant tool_calls → tool 결과) 저장·복원 — 프롬프트 히스토리에 학습 데이터와
# 같은 구조로 되살리기 위한 직렬화 규칙(스펙 2026-09-24 jarvis-history-replay §3).
# ──────────────────────────────────────────────────────────────────────────────
import json

import Core.memory.tool_turn as tt


def _call_msg(name="set_volume", args=None, content="", extra=None, cid="tc0"):
    item = {"id": cid, "type": "function",
            "function": {"name": name, "arguments": json.dumps(args if args is not None else {"level": 30},
                                                                ensure_ascii=False)}}
    if extra is not None:
        item["extra_content"] = extra
    return {"role": "assistant", "content": content, "tool_calls": [item]}


def _tool_msg(payload, cid="tc0"):
    return {"role": "tool", "tool_call_id": cid, "content": json.dumps(payload, ensure_ascii=False)}


# ── serialize ────────────────────────────────────────────────────────────────

def test_serialize_returns_none_when_no_tool_calls():
    assert tt.serialize_tool_turn([], "답변") is None
    assert tt.serialize_tool_turn([{"role": "assistant", "content": "그냥 말"}], "답변") is None


def test_serialize_keeps_call_and_result_and_final_round_trip():
    msgs = [_call_msg(), _tool_msg({"ok": True, "output": "volume: 30%"})]
    text = tt.serialize_tool_turn(msgs, "볼륨 30으로 맞췄어요.")
    data = tt.deserialize_tool_turn(text)
    assert data["final"] == "볼륨 30으로 맞췄어요."
    assert [m["role"] for m in data["messages"]] == ["assistant", "tool"]
    call = data["messages"][0]["tool_calls"][0]
    assert call == {"id": "tc0", "type": "function",
                    "function": {"name": "set_volume", "arguments": '{"level": 30}'}}
    assert data["messages"][1] == {"role": "tool", "tool_call_id": "tc0",
                                   "content": '{"ok": true, "output": "volume: 30%"}'}


def test_serialize_strips_provider_extras_from_tool_calls():
    """Gemini thought_signature 등 프로바이더 확장은 되살리지 않는다 — 다음 턴엔 다른 프로바이더일 수 있다."""
    msgs = [_call_msg(extra={"google": {"thought_signature": "abc"}}), _tool_msg({"ok": True})]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "끝"))
    assert "extra_content" not in data["messages"][0]["tool_calls"][0]


def test_serialize_drops_capture_followup_user_messages():
    """capture_screen 뒤에 붙는 user 안내문은 이미지를 전제한다 — 이미지는 되살리지 않으므로 함께 뺀다."""
    msgs = [_call_msg("capture_screen", {}), _tool_msg({"ok": True, "output": "captured; image attached below"}),
            {"role": "user", "content": "(자동 첨부) 방금 capture_screen으로 캡처한 화면 이미지 1장입니다."}]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "화면엔 브라우저가 떠 있어요."))
    assert [m["role"] for m in data["messages"]] == ["assistant", "tool"]


def test_serialize_truncates_long_tool_output_but_keeps_json_valid():
    msgs = [_call_msg("list_dir", {"path": "C:/x"}), _tool_msg({"ok": True, "output": "x" * 5000})]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "끝"))
    payload = json.loads(data["messages"][1]["content"])
    assert payload["ok"] is True
    assert len(payload["output"]) <= tt.REPLAY_OUTPUT_CHARS + 1     # 말줄임 1자 허용


def test_serialize_truncates_long_argument_values_but_keeps_json_valid():
    msgs = [_call_msg("write_text_file", {"path": "a.txt", "text": "y" * 3000}), _tool_msg({"ok": True})]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "끝"))
    args = json.loads(data["messages"][0]["tool_calls"][0]["function"]["arguments"])
    assert args["path"] == "a.txt"
    assert len(args["text"]) <= tt.REPLAY_ARG_CHARS + 1


def test_serialize_keeps_non_json_tool_content_truncated():
    msgs = [_call_msg(), {"role": "tool", "tool_call_id": "tc0", "content": "plain " * 500}]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "끝"))
    assert len(data["messages"][1]["content"]) <= tt.REPLAY_OUTPUT_CHARS + 1


def test_serialize_keeps_model_say_as_call_content():
    msgs = [_call_msg(content="메모장 켤게요."), _tool_msg({"ok": True})]
    data = tt.deserialize_tool_turn(tt.serialize_tool_turn(msgs, "메모장 켰어요!"))
    assert data["messages"][0]["content"] == "메모장 켤게요."


def test_serialize_gives_up_on_oversized_turns():
    msgs = []
    for i in range(tt.REPLAY_MAX_MESSAGES):
        msgs += [_call_msg(cid=f"c{i}"), _tool_msg({"ok": True}, cid=f"c{i}")]
    assert tt.serialize_tool_turn(msgs, "끝") is None


# ── deserialize ──────────────────────────────────────────────────────────────

def test_deserialize_rejects_garbage():
    assert tt.deserialize_tool_turn(None) is None
    assert tt.deserialize_tool_turn("") is None
    assert tt.deserialize_tool_turn("not json") is None
    assert tt.deserialize_tool_turn(json.dumps({"v": 99, "messages": [], "final": ""})) is None
    assert tt.deserialize_tool_turn(json.dumps({"v": 1, "messages": "oops", "final": ""})) is None
    assert tt.deserialize_tool_turn(json.dumps({"v": 1, "messages": [], "final": ""})) is None   # 호출 0건


def test_deserialize_rejects_messages_of_wrong_shape():
    bad = json.dumps({"v": 1, "final": "", "messages": [{"role": "assistant", "content": "x"}, {"role": "tool"}]})
    assert tt.deserialize_tool_turn(bad) is None


# ── replay ───────────────────────────────────────────────────────────────────

def test_replay_messages_appends_final_assistant_from_stored_final():
    text = tt.serialize_tool_turn([_call_msg(), _tool_msg({"ok": True})], "볼륨 30으로 맞췄어요.")
    out = tt.replay_messages(text, "폴백 본문")
    assert [m["role"] for m in out] == ["assistant", "tool", "assistant"]
    assert out[-1] == {"role": "assistant", "content": "볼륨 30으로 맞췄어요."}


def test_replay_messages_uses_fallback_when_stored_final_is_empty():
    text = tt.serialize_tool_turn([_call_msg(), _tool_msg({"ok": True})], "")
    out = tt.replay_messages(text, "저장된 본문")
    assert out[-1]["content"] == "저장된 본문"


def test_replay_messages_returns_none_for_invalid_text():
    assert tt.replay_messages(None, "x") is None
    assert tt.replay_messages("{}", "x") is None


def test_replay_tokens_counts_calls_results_and_final():
    class Tok:
        def encode(self, s):
            return list(s)

    text = tt.serialize_tool_turn([_call_msg(content="켤게요"), _tool_msg({"ok": True, "output": "done"})], "켰어요")
    n = tt.replay_tokens(text, Tok())
    # 이름·인자·결과·한마디·본문이 전부 세어져야 한다 — 최소한 그 글자 수 이상
    assert n >= len("set_volume") + len('{"level": 30}') + len('{"ok": true, "output": "done"}') + len("켤게요") + len("켰어요")
    assert tt.replay_tokens(None, Tok()) == 0
