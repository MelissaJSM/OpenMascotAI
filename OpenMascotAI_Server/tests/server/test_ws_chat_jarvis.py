# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_jarvis.py
# 자비스 채팅 루프 — tools 주입·tool_request/tool_result 왕복·상한·타임아웃·선점·캡처 첨부·로그 요약.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.server.tool_waiter import tool_waiter


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


def _msg(content="", tool_calls=None):
    m = {"role": "assistant", "content": content}
    if tool_calls:
        m["tool_calls"] = [{"id": f"tc{i}", "type": "function",
                            "function": {"name": n, "arguments": json.dumps(a, ensure_ascii=False)}}
                           for i, (n, a) in enumerate(tool_calls)]
    return m


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(chat, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx: ([], ""))
    monkeypatch.setattr(chat.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat, "record_log", fake_record_log)

    replies = []
    seen_messages = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0):
        seen_messages.append(([dict(m) for m in messages], list(tools or [])))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    legacy = []
    monkeypatch.setattr(chat, "generate_llm_response", lambda **kw: legacy.append(kw) or "legacy reply")
    return SimpleNamespace(replies=replies, seen=seen_messages, logged=logged, legacy=legacy)


def _run(ws, data, conn_key="c1", resolver=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, conn_key=conn_key))
        if resolver:
            await resolver(task)
        await task
    asyncio.run(go())


def _jarvis(**over):
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 1, "confirm_wait": 1}
    d.update(over)
    return d


async def _first_request(ws, tries=100):
    for _ in range(tries):
        await asyncio.sleep(0.01)
        req = next((m for m in ws.sent if m["op"] == "tool_request"), None)
        if req:
            return req
    raise AssertionError("tool_request not sent")


def test_mode_off_uses_legacy_path_untouched(env):
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert env.legacy and env.seen == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "legacy reply"


def test_jarvis_enabled_no_tool_call_behaves_like_chat(env):
    env.replies.append(_msg("그냥 대화"))
    ws = FakeWebSocket()
    _run(ws, {"text": "기분 어때", "jarvis": _jarvis()})
    assert env.legacy == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "그냥 대화"
    assert env.seen[0][1], "tools가 주입되어야 한다"
    assert env.logged == [("기분 어때", "그냥 대화", "Neutral")]


def test_single_tool_roundtrip(env):
    env.replies.append(_msg("메모장 켤게요", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await _first_request(ws)
        assert req["name"] == "launch_app"
        assert json.loads(req["args_json"]) == {"name_or_path": "notepad"}
        assert req["risk"] == "safe" and req["say"] == "메모장 켤게요"
        assert {"op": "status", "stage": "tool_running"} in ws.sent
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "pid 123"})

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "켰어요!"
    msgs2 = env.seen[1][0]
    assert msgs2[-2]["role"] == "assistant" and msgs2[-2]["tool_calls"]
    assert set(msgs2[-2].keys()) == {"role", "content", "tool_calls"}, "원본 message dict를 재사용하지 않는다(reasoning_content 등 제거)"
    assert msgs2[-1]["role"] == "tool" and msgs2[-1]["tool_call_id"] == msgs2[-2]["tool_calls"][0]["id"]
    assert json.loads(msgs2[-1]["content"]) == {"ok": True, "output": "pid 123"}
    assert env.logged[0][1] == "켰어요!\n[도구] launch_app(name_or_path=notepad) ok"
    assert tool_waiter.pending_count("c1") == 0


def test_denied_result_is_passed_to_llm_and_reported(env):
    env.replies.append(_msg("", [("move_to_recycle_bin", {"path": "a.txt"})]))
    env.replies.append(_msg("알겠어요, 안 지울게요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await _first_request(ws)
        assert req["risk"] == "confirm" and req["say"] is None
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "denied_by_user"})

    _run(ws, {"text": "a.txt 지워", "jarvis": _jarvis()}, resolver=resolver)
    tool_msg = env.seen[1][0][-1]
    assert json.loads(tool_msg["content"])["error"] == "denied_by_user"
    assert env.logged[0][1].endswith("[도구] move_to_recycle_bin(path=a.txt) 실패(denied_by_user)")


def test_timeout_returns_timeout_error_to_llm(env):
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("응답이 없네요"))
    ws = FakeWebSocket()
    _run(ws, {"text": "볼륨?", "jarvis": _jarvis(tool_timeout=0.05, confirm_wait=0)})
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "timeout"}
    assert ws.sent[-1]["llm_response"] == "응답이 없네요"
    assert tool_waiter.pending_count("c1") == 0


def test_unknown_tool_and_bad_args_do_not_roundtrip(env):
    env.replies.append(_msg("", [("fly_to_moon", {}), ("set_volume", {"level": "loud"})]))
    env.replies.append(_msg("그건 못 해요"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert not any(m["op"] == "tool_request" for m in ws.sent)
    tools_msgs = [m for m in env.seen[1][0] if m["role"] == "tool"]
    assert "unknown_tool" in json.loads(tools_msgs[0]["content"])["error"]
    assert "wrong type" in json.loads(tools_msgs[1]["content"])["error"]


def test_max_calls_exceeded_finishes_without_tools(env):
    for _ in range(2):
        env.replies.append(_msg("", [("get_datetime", {})]))
    env.replies.append(_msg("여기까지 했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        seen = set()
        for _ in range(300):
            await asyncio.sleep(0.005)
            for m in ws.sent:
                if m["op"] == "tool_request" and m["call_id"] not in seen:
                    seen.add(m["call_id"])
                    tool_waiter.resolve("c1", m["call_id"], {"call_id": m["call_id"], "ok": True, "output": "12:00"})
            if task.done():
                break

    _run(ws, {"text": "x", "jarvis": _jarvis(max_calls=2)}, resolver=resolver)
    assert len(env.seen) == 3
    assert env.seen[2][1] == [], "상한 초과 마무리 호출은 tools 없이"
    assert ws.sent[-1]["llm_response"] == "여기까지 했어요"


def test_category_filter_from_settings_reaches_tools(env):
    env.replies.append(_msg("ok"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis(allow_app=False, allow_shell=True)})
    names = [t["function"]["name"] for t in env.seen[0][1]]
    assert "launch_app" not in names and "run_powershell" in names


def test_preempted_turn_ends_silently_without_chat_result(env):
    env.replies.append(_msg("", [("get_volume", {})]))
    ws = FakeWebSocket()

    async def resolver(task):
        await _first_request(ws)
        tool_waiter.preempt("c1")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert not any(m["op"] in ("chat_result", "error") for m in ws.sent)
    assert env.logged == []
    assert tool_waiter.pending_count("c1") == 0


def test_send_failure_discards_registration(env, monkeypatch):
    env.replies.append(_msg("", [("get_volume", {})]))
    ws = FakeWebSocket()
    real_send = ws.send_json

    async def failing_send(obj):
        if obj.get("op") == "tool_request":
            raise RuntimeError("socket closed")
        await real_send(obj)

    ws.send_json = failing_send
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert tool_waiter.pending_count("c1") == 0
    assert any(m["op"] == "error" for m in ws.sent)


def test_capture_screen_result_attaches_image_to_next_turn(env, monkeypatch, tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("화면에 메모장이 떠 있네요"))
    captured_paths = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0):
        captured_paths.append(list(image_paths or []))
        env.seen.append(([dict(m) for m in messages], list(tools or [])))
        return env.replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    ws = FakeWebSocket()

    async def resolver(task):
        req = await _first_request(ws)
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "shot.jpg"})

    _run(ws, {"text": "화면에 뭐 있어?", "jarvis": _jarvis()}, resolver=resolver)
    assert captured_paths[1] == [str(img)]
    assert env.seen[1][0][-1]["role"] == "user" and "캡처" in env.seen[1][0][-1]["content"]
    assert not img.exists(), "턴 종료 후 임시 이미지 정리"
