# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_jarvis.py
# 자비스 채팅 루프 — tools 주입·tool_request/tool_result 왕복·실행 수 상한·타임아웃·
# 선점·캡처 첨부(비누적)·tool 메시지 연속성·로그 요약.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import threading
import time
from types import SimpleNamespace

import pytest

import Core.jarvis as jarvis_tools
import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.jarvis.tool_waiter import tool_waiter


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.requests = []
        self.url = SimpleNamespace(hostname="localhost")
        self.tool_request_sent = asyncio.Event()
        self._read = 0

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            self.requests.append(obj)
            self.tool_request_sent.set()

    async def next_request(self, timeout=5.0):
        """아직 읽지 않은 tool_request를 하나 꺼낸다 — 폴링 대신 이벤트 대기."""
        while self._read >= len(self.requests):
            self.tool_request_sent.clear()
            await asyncio.wait_for(self.tool_request_sent.wait(), timeout)
        req = self.requests[self._read]
        self._read += 1
        return req


def _msg(content="", tool_calls=None):
    m = {"role": "assistant", "content": content}
    if tool_calls:
        m["tool_calls"] = [{"id": f"tc{i}", "type": "function",
                            "function": {"name": n, "arguments": json.dumps(a, ensure_ascii=False)}}
                           for i, (n, a) in enumerate(tool_calls)]
    return m


@pytest.fixture
def env(monkeypatch):
    # 자비스 OFF 턴이 "예전 순수 대화 경로"로 가는지 보는 테스트가 있다 — 일반 채팅 웹 도구 루프
    # (기본 켜짐)는 꺼 둔다. 웹 도구 루프 자체는 test_ws_chat_web_tools.py가 본다(스펙 2026-09-02 §2-1).
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(chat.analyzer, "analyze_emotion", lambda text: "Neutral")

    def fake_fetch_chat_context(db, tok, ctx, **kw):
        kw["view_info"]["session_id"] = 7      # 턴 시작 때 읽은 세션 — 기록까지 들고 가는지 본다(스펙 2026-10-08 §4-2)
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch_chat_context)
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    logged = []
    logged_ws = []
    tool_turns = []
    sessions = []       # record_log가 받은 session_id

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None, ws=None,
                              tool_turn=None, session_id=None):
        logged.append((user, assistant, emotion))
        logged_ws.append(ws)
        tool_turns.append(tool_turn)
        sessions.append(session_id)

    monkeypatch.setattr(chat.common, "record_log", fake_record_log)

    replies = []
    seen_messages = []
    seen_paths = []
    seen_use_lora = []

    seen_measured = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0,
                  use_lora=False, measured_prompt_tokens=None, **kw):
        seen_measured.append(measured_prompt_tokens)
        seen_paths.append(list(image_paths or []))
        seen_use_lora.append(use_lora)
        seen_messages.append(([dict(m) for m in messages], list(tools or [])))
        # 실제 _execute_llm_request와 같은 순서로 이미지를 붙여 본다 —
        # 호출자의 messages를 오염시키면(구 동작) 다음 턴 스냅샷에 list content가 남는다.
        if image_paths:
            chat.llm_handler._attach_images(messages, list(image_paths))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    legacy = []
    monkeypatch.setattr(chat, "generate_llm_response", lambda **kw: legacy.append(kw) or "legacy reply")
    return SimpleNamespace(replies=replies, seen=seen_messages, paths=seen_paths,
                           use_lora=seen_use_lora, logged=logged, logged_ws=logged_ws, legacy=legacy,
                           measured=seen_measured, tool_turns=tool_turns, sessions=sessions)


def _run(ws, data, conn_key="c1", resolver=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, conn_key=conn_key))
        if resolver:
            try:
                await resolver(task)
            except BaseException:
                task.cancel()
                raise
        await task
    asyncio.run(go())


def _jarvis(**over):
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 1, "confirm_wait": 1}
    d.update(over)
    return d


async def _resolve_next(ws, output="ok", conn_key="c1"):
    req = await ws.next_request()
    tool_waiter.resolve(conn_key, req["call_id"], {"call_id": req["call_id"], "ok": True, "output": output})
    return req


def _roles_after_assistant(messages):
    """마지막 assistant(tool_calls) 메시지 뒤에 붙은 메시지들의 role 순서."""
    for i in range(len(messages) - 1, -1, -1):
        if messages[i]["role"] == "assistant":
            return [m["role"] for m in messages[i + 1:]]
    return []


# ── 모드 OFF ─────────────────────────────────────────────────────

def test_mode_off_uses_legacy_path_untouched(env):
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert env.legacy and env.seen == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "legacy reply"


def test_jarvis_disabled_flag_uses_legacy_path(env):
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": {"enabled": False}})
    assert env.legacy and env.seen == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "legacy reply"
    assert env.logged == [("안녕", "legacy reply", "Neutral")]
    assert env.logged_ws == [ws]        # log_added 푸시용 연결 전달(2026-09-11)


# ── 기본 왕복 ────────────────────────────────────────────────────

def test_jarvis_enabled_no_tool_call_behaves_like_chat(env):
    env.replies.append(_msg("그냥 대화"))
    ws = FakeWebSocket()
    _run(ws, {"text": "기분 어때", "jarvis": _jarvis()})
    assert env.legacy == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "그냥 대화"
    assert env.seen[0][1], "tools가 주입되어야 한다"
    assert env.logged == [("기분 어때", "그냥 대화", "Neutral")]


def test_use_lora_defaults_off_and_follows_client_setting(env):
    """jarvis.use_lora 미지정=False(LoRA 해제), True면 그대로 전달된다 — 부록 A."""
    env.replies.append(_msg("그냥 대화"))
    _run(FakeWebSocket(), {"text": "기분 어때", "jarvis": _jarvis()})
    assert env.use_lora == [False]

    env.replies.append(_msg("그냥 대화"))
    _run(FakeWebSocket(), {"text": "기분 어때", "jarvis": _jarvis(use_lora=True)})
    assert env.use_lora[-1] is True

    env.replies.append(_msg("그냥 대화"))
    _run(FakeWebSocket(), {"text": "기분 어때", "jarvis": _jarvis(use_lora=False)})
    assert env.use_lora[-1] is False


def test_build_jarvis_chat_messages_runs_off_event_loop(env, monkeypatch):
    """LLM 호출 없이도 KoELECTRA 인텐트 라우터 + 웹 RAG(최대 6s)가 도는 무거운 함수라
    이벤트 루프 스레드에서 직접 부르면 다른 연결의 하트비트·tool_result 처리가 막힌다 —
    asyncio.to_thread로 별도 스레드에서 돌아야 한다."""
    main_thread_id = threading.get_ident()
    seen_thread_ids = []

    def fake_build(*a, **k):
        seen_thread_ids.append(threading.get_ident())
        return [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}]

    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages", fake_build)
    env.replies.append(_msg("ok"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert seen_thread_ids, "build_jarvis_chat_messages가 호출되어야 한다"
    assert seen_thread_ids[0] != main_thread_id, "이벤트 루프 스레드가 아닌 별도 스레드에서 돌아야 한다"


def test_single_tool_roundtrip(env):
    env.replies.append(_msg("메모장 켤게요", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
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
    assert env.sessions == [7]          # 턴 시작 때 읽은 세션에 기록(스펙 2026-10-08 §4-2, 레거시 _run_jarvis_chat)
    assert tool_waiter.pending_count("c1") == 0


def test_scheduled_tool_result_is_marked_pending(env):
    """예약형 도구(set_timer)의 결과에는 '아직 안 울렸다'는 표시가 붙어야 한다.

    2026-08-26 실측: 표시가 없을 때 모델이 만료 5초 전에 "[알람] 띠링! 10초 끝났어요!"라고
    완료를 지어냈고, 그 응답이 로그→히스토리로 돌아 재발을 부추겼다.
    """
    env.replies.append(_msg("타이머 걸게요", [("set_timer", {"seconds": 30, "label": "테스트"})]))
    env.replies.append(_msg("30초 뒤에 알려줄게요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True,
                                                   "output": "[1] 테스트 — 30초 뒤에 알려드릴게요"})

    _run(ws, {"text": "30초 타이머", "jarvis": _jarvis()}, resolver=resolver)
    payload = json.loads(env.seen[1][0][-1]["content"])
    assert payload["pending"] is True, "예약형 도구 결과에 pending 표시가 없다"
    assert "지어내지" in payload["note"]
    assert payload["output"] == "[1] 테스트 — 30초 뒤에 알려드릴게요", "원래 출력은 그대로 남는다"


@pytest.mark.parametrize("delay,expected", [(30, True), (0, False)])
def test_power_is_pending_only_when_delayed(env, delay, expected):
    """power는 인자에 달렸다 — delay_sec>0이면 예약 종료라 아직 아무 일도 안 일어났다."""
    env.replies.append(_msg("", [("power", {"action": "shutdown", "delay_sec": delay})]))
    env.replies.append(_msg("알겠어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "종료할게요"})

    _run(ws, {"text": "꺼줘", "jarvis": _jarvis()}, resolver=resolver)
    payload = json.loads(env.seen[1][0][-1]["content"])
    assert payload.get("pending", False) is expected


@pytest.mark.parametrize("args", [
    {"action": "shutdown", "delay_sec": "곧"},   # 숫자가 아님(스키마가 막지만 판정이 죽으면 안 된다)
    {"action": "shutdown", "delay_sec": None},
    {"action": "lock"},                          # delay_sec 자체가 없음
    None,                                        # 인자 없음
])
def test_is_scheduled_never_raises_on_odd_power_args(args):
    """예약 판정은 어떤 인자가 와도 예외 없이 False로 떨어져야 한다 — 여기서 던지면 턴 전체가 깨진다."""
    assert chat.jarvis_turn._is_scheduled("power", args) is False


def test_is_scheduled_covers_all_reservation_tools():
    """전수조사(2026-08-26)에서 추린 예약형 목록 — 새 예약 도구가 생기면 여기에 추가한다."""
    for name in ("set_timer", "set_alarm", "add_reminder"):
        assert chat.jarvis_turn._is_scheduled(name, {}) is True
    assert chat.jarvis_turn._is_scheduled("power", {"delay_sec": 30}) is True
    assert chat.jarvis_turn._is_scheduled("power", {"delay_sec": 0}) is False
    for name in ("launch_app", "notify", "media_control", "mascot"):
        assert chat.jarvis_turn._is_scheduled(name, {"delay_sec": 30}) is False, name


def test_non_scheduled_tool_result_has_no_pending_marker(env):
    """즉시 끝나는 도구에는 pending을 붙이지 않는다 — 불필요한 토큰·혼동 방지."""
    env.replies.append(_msg("", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("켰어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "pid 1"})

    _run(ws, {"text": "메모장", "jarvis": _jarvis()}, resolver=resolver)
    payload = json.loads(env.seen[1][0][-1]["content"])
    assert "pending" not in payload and "note" not in payload


def test_failed_scheduled_tool_is_not_marked_pending(env):
    """실패한 예약은 예약된 게 아니다 — pending을 붙이면 모델이 걸린 줄 안다."""
    env.replies.append(_msg("", [("set_alarm", {"time": "99:99"})]))
    env.replies.append(_msg("시간을 못 알아듣겠어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "bad_time"})

    _run(ws, {"text": "알람", "jarvis": _jarvis()}, resolver=resolver)
    payload = json.loads(env.seen[1][0][-1]["content"])
    assert payload["ok"] is False and "pending" not in payload


def test_denied_result_is_passed_to_llm_and_reported(env):
    env.replies.append(_msg("", [("move_to_recycle_bin", {"path": "a.txt"})]))
    env.replies.append(_msg("알겠어요, 안 지울게요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        assert req["risk"] == "confirm"
        # 모델이 content를 비워 보내도 침묵하지 않는다 — file 카테고리 기본 한마디
        assert req["say"] in jarvis_tools.DEFAULT_SAY["file"]
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "denied_by_user"})

    _run(ws, {"text": "a.txt 지워", "jarvis": _jarvis()}, resolver=resolver)
    tool_msg = env.seen[1][0][-1]
    assert json.loads(tool_msg["content"])["error"] == "denied_by_user"
    assert env.logged[0][1].endswith("[도구] move_to_recycle_bin(path=a.txt) 실패(denied_by_user)")


def test_timeout_returns_timeout_error_to_llm(env, monkeypatch):
    # _ROUNDTRIP_SLACK_SEC(왕복 여유 3s)까지 실제로 기다리면 이 테스트가 느려진다 —
    # 슬랙 자체는 별도 테스트(test_roundtrip_slack_is_added_to_timeout)로 검증하고
    # 여기서는 0으로 죽여 tool_timeout 클램프 동작만 빠르게 확인한다.
    monkeypatch.setattr(chat.jarvis_turn, "_ROUNDTRIP_SLACK_SEC", 0)
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("응답이 없네요"))
    ws = FakeWebSocket()
    started = time.perf_counter()
    _run(ws, {"text": "볼륨?", "jarvis": _jarvis(tool_timeout=0.05, confirm_wait=0)})
    elapsed = time.perf_counter() - started
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "timeout"}
    assert ws.sent[-1]["llm_response"] == "응답이 없네요"
    assert tool_waiter.pending_count("c1") == 0
    assert elapsed >= 0.9, "tool_timeout은 최소 1초로 클램프된다 (0.05초 설정을 그대로 쓰지 않는다)"


def test_client_tool_wait_gives_routine_room_for_all_steps():
    """routine은 클라가 단계 최대 10개를 순서대로 돌리고 확인도 스스로 판정한다 — 서버 대기는
    tool_timeout×10 + confirm_wait + 슬랙. 다른 도구는 기존 식 그대로."""
    from Core import jarvis as jt
    slack = chat.jarvis_turn._ROUNDTRIP_SLACK_SEC
    assert chat.jarvis_turn._client_tool_wait("routine", "safe", 30, 20, {"action": "run", "name": "x"}) == 30 * jt.ROUTINE_MAX_STEPS + 20 + slack
    assert chat.jarvis_turn._client_tool_wait("routine", "confirm", 30, 20, {"action": "save"}) == 30 + 20 + slack, "save/delete는 기존 식"
    assert chat.jarvis_turn._client_tool_wait("routine", "safe", 30, 20, {"action": "list"}) == 30 + slack
    assert chat.jarvis_turn._client_tool_wait("get_volume", "safe", 30, 20) == 30 + slack
    assert chat.jarvis_turn._client_tool_wait("power", "confirm", 30, 20) == 30 + 20 + slack


def test_roundtrip_slack_is_added_to_timeout(env):
    """서버는 클라가 쓴 tool_timeout보다 _ROUNDTRIP_SLACK_SEC만큼 더 기다려야 한다 —
    클라 UI/왕복 지연 때문에 늦게 도착한 tool_result가 버려지지 않도록."""
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("응답이 없네요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        # tool_timeout(1s)이 지난 뒤, 슬랙(3s) 안에는 도착 — 타임아웃 처리되면 안 된다.
        await asyncio.sleep(1.5)
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "50%"})

    _run(ws, {"text": "볼륨?", "jarvis": _jarvis(tool_timeout=1, confirm_wait=0)}, resolver=resolver)
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": True, "output": "50%"}


def test_confirm_wait_zero_is_not_defaulted_to_thirty(env, monkeypatch):
    """confirm_wait: 0은 `... or 30` 관용구로 30이 되면 안 된다 — 그러면 confirm 위험군
    도구의 타임아웃이 tool_timeout+30까지 늘어나 버린다. 왕복 슬랙은 별도 테스트 대상이라
    여기서는 0으로 죽여 빠르게 확인한다."""
    monkeypatch.setattr(chat.jarvis_turn, "_ROUNDTRIP_SLACK_SEC", 0)
    env.replies.append(_msg("", [("move_to_recycle_bin", {"path": "a.txt"})]))
    env.replies.append(_msg("응답이 없네요"))
    ws = FakeWebSocket()
    started = time.perf_counter()
    _run(ws, {"text": "x", "jarvis": _jarvis(tool_timeout=1, confirm_wait=0)})
    elapsed = time.perf_counter() - started
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "timeout"}
    assert elapsed < 5.0, "confirm_wait: 0이 30으로 되돌아가면 타임아웃이 31초 가까이 걸린다"


def test_unknown_tool_and_bad_args_do_not_roundtrip(env):
    env.replies.append(_msg("", [("fly_to_moon", {}), ("set_volume", {"level": "loud"})]))
    env.replies.append(_msg("그건 못 해요"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert not any(m["op"] == "tool_request" for m in ws.sent)
    tools_msgs = [m for m in env.seen[1][0] if m["role"] == "tool"]
    assert "unknown_tool" in json.loads(tools_msgs[0]["content"])["error"]
    assert "wrong type" in json.loads(tools_msgs[1]["content"])["error"]


def test_timeouts_are_clamped_to_sane_range():
    assert chat.cs._as_float(0.2, 30.0, 1.0, 300.0) == 1.0
    assert chat.cs._as_float(10_000, 30.0, 1.0, 300.0) == 300.0
    assert chat.cs._as_float("nope", 30.0, 1.0, 300.0) == 30.0
    assert chat.cs._as_float(float("nan"), 30.0, 1.0, 300.0) == 30.0
    assert chat.cs._as_float(-3, 30.0, 0.0, 300.0) == 0.0, "confirm_wait는 0까지 허용"


def test_settings_zero_is_not_defaulted_by_or_idiom():
    """호출부가 `jarvis.get("x", default) or default`였을 때 0은 falsy라 default로
    되돌아가 하한(0.0/1)을 낼 수 없었다. 헬퍼에 None이 아닌 0을 그대로 넘겨야 한다."""
    assert chat.cs._as_float(0, 30.0, *chat.jarvis_turn._CONFIRM_WAIT_RANGE) == 0.0, "confirm_wait: 0 → 0.0"
    assert chat.cs._as_float(0, 30.0, *chat.jarvis_turn._TOOL_TIMEOUT_RANGE) == 1.0, "tool_timeout: 0 → 하한 1.0"
    assert chat.cs._clamp_int(0, 1, 8, 4) == 1, "max_calls: 0 → 하한 1"


def test_existing_image_paths_keeps_only_plain_names_inside_temp(monkeypatch, tmp_path):
    """image_id는 클라이언트가 그대로 보내는 값이다 — 임시 폴더 안의 실제 파일 이름만 남기고
    경로 성분이 섞인 값은 거른다(TEMP_IMAGE_PATH 밖으로 나가지 않는다)."""
    monkeypatch.setattr(chat.cs.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "safe.png").write_bytes(b"x")

    paths = chat.cs._existing_image_paths(["safe.png", "../../etc/passwd", "sub/dir/nope.png"])

    assert len(paths) == 1, "실제로 있는 평범한 파일 이름만 남는다"
    import os
    assert os.path.dirname(paths[0]) == str(tmp_path)
    assert os.path.basename(paths[0]) == "safe.png"


def test_existing_image_paths_rejects_ids_with_path_parts_even_if_name_exists(monkeypatch, tmp_path, tmp_path_factory):
    """경로 성분이 섞인 id는 같은 이름의 임시 파일이 있어도 쓰지 않는다 — 검증 헬퍼 하나로 관찰·알림과 같은 규칙."""
    monkeypatch.setattr(chat.cs.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "shot.png").write_bytes(b"x")
    outside = tmp_path_factory.mktemp("outside") / "shot.png"
    outside.write_bytes(b"x")

    assert chat.cs._existing_image_paths([str(outside), "../shot.png", "a/shot.png"]) == []
    assert chat.cs._existing_image_paths("shot.png") == [], "목록이 아니면 첨부 없음"
    assert outside.exists()


# ── 실행 수 상한 ─────────────────────────────────────────────────

def test_max_calls_exceeded_finishes_without_tools(env):
    for _ in range(2):
        env.replies.append(_msg("", [("get_datetime", {})]))
    env.replies.append(_msg("여기까지 했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "12:00")
        await _resolve_next(ws, "12:01")

    _run(ws, {"text": "x", "jarvis": _jarvis(max_calls=2)}, resolver=resolver)
    assert len(env.seen) == 3
    assert env.seen[2][1] == [], "상한 초과 마무리 호출은 tools 없이"
    assert ws.sent[-1]["llm_response"] == "여기까지 했어요"


def test_max_calls_zero_is_clamped_to_one_not_defaulted_to_four(env):
    """max_calls: 0은 `... or 4` 관용구로 4가 되면 안 되고 하한 1로 클램프되어야 한다 —
    즉 첫 도구 호출 이후 곧바로 tools 없이 마무리해야 한다."""
    env.replies.append(_msg("", [("get_datetime", {})]))
    env.replies.append(_msg("여기까지 했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "12:00")

    _run(ws, {"text": "x", "jarvis": _jarvis(max_calls=0)}, resolver=resolver)
    assert len(env.seen) == 2
    assert env.seen[1][1] == [], "max_calls: 0 → 하한 1이라 첫 호출 뒤 tools 없이 마무리"
    assert ws.sent[-1]["llm_response"] == "여기까지 했어요"


def test_batch_over_budget_executes_only_remaining_and_reports_rest(env):
    env.replies.append(_msg("", [("get_volume", {}), ("get_datetime", {}), ("get_active_window", {})]))
    env.replies.append(_msg("두 개만 했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "a")
        await _resolve_next(ws, "b")

    _run(ws, {"text": "x", "jarvis": _jarvis(max_calls=2)}, resolver=resolver)
    assert len([m for m in ws.sent if m["op"] == "tool_request"]) == 2, "예산만큼만 클라에 보낸다"
    tool_msgs = [m for m in env.seen[1][0] if m["role"] == "tool"]
    assert len(tool_msgs) == 3, "tool_call_id마다 tool 메시지 1건은 반드시 있어야 한다"
    assert json.loads(tool_msgs[2]["content"]) == {"ok": False, "error": "call_budget_exceeded"}
    assert env.seen[1][1] == [], "예산 소진 후 다음 호출은 tools 없이"
    assert ws.sent[-1]["llm_response"] == "두 개만 했어요"


def test_two_calls_in_one_batch_send_two_requests_and_keep_tool_messages_adjacent(env):
    env.replies.append(_msg("확인해 볼게요", [("get_volume", {}), ("get_datetime", {})]))
    env.replies.append(_msg("둘 다 봤어요"))
    ws = FakeWebSocket()
    seen_says = []

    async def resolver(task):
        for out in ("50%", "12:00"):
            req = await ws.next_request()
            seen_says.append(req["say"])
            tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": out})

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert seen_says == ["확인해 볼게요", None], "실행 전 한마디는 배치의 첫 요청에만"
    assert _roles_after_assistant(env.seen[1][0]) == ["tool", "tool"]
    assert len(env.seen) == 2 and tool_waiter.pending_count("c1") == 0


# ── 설정·선점·오류 ───────────────────────────────────────────────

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
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert not any(m["op"] in ("chat_result", "error") for m in ws.sent)
    assert env.logged == []
    assert tool_waiter.pending_count("c1") == 0
    # 클라 대기 회계(chat 1건 = 종결 프레임 1건) 계약 추가 이후: 선점도 로그 없이
    # 응답 없이 끝나지만, credit 누수를 막기 위해 chat_end(segments:0, error:superseded)
    # 프레임 정확히 1건은 나간다 — 아래 test_preempted_turn_sends_superseded_chat_end 참고.
    assert len([m for m in ws.sent if m["op"] == "chat_end"]) == 1


def test_preempted_turn_sends_superseded_chat_end(env):
    """선점된 자비스 턴도 클라 채팅 대기 회계를 위해 chat_end 종결 프레임 1건을 보낸다
    (segments:0, error:'superseded') — 안 보내면 관찰·알림 게이트가 영구 고착된다."""
    env.replies.append(_msg("", [("get_volume", {})]))
    ws = FakeWebSocket()

    async def resolver(task):
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    ends = [m for m in ws.sent if m["op"] == "chat_end"]
    assert len(ends) == 1
    assert ends[0]["segments"] == 0
    assert ends[0]["error"] == "superseded"
    assert ends[0]["llm_response"] == "" and ends[0]["emotion"] == ""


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


def test_turn_failure_after_tool_round_reports_error_and_cleans_up(env, monkeypatch, tmp_path):
    img = tmp_path / "in.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.cs.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    calls = []

    def boom_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0,
                  use_lora=False, measured_prompt_tokens=None, **kw):
        calls.append(list(image_paths or []))
        if len(calls) == 1:
            return _msg("", [("get_volume", {})])
        raise RuntimeError("llm 죽음")

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", boom_turn)
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "50%")

    _run(ws, {"text": "x", "image_ids": ["in.jpg"], "jarvis": _jarvis()}, resolver=resolver)
    assert calls[0] == [str(img)]
    err = [m for m in ws.sent if m["op"] == "error"]
    # 말풍선에 가는 사유는 예외 원문이 아니라 쉬운 말이다(점검 2026-11-17 S-1 — 원문은 서버 기록에만)
    assert err and "llm 죽음" not in err[-1]["message"]
    assert err[-1]["message"] == chat.common.chat_failure_text(RuntimeError("llm 죽음"))
    assert not any(m["op"] == "chat_result" for m in ws.sent)
    assert tool_waiter.pending_count("c1") == 0
    assert not img.exists(), "실패해도 입력 임시 이미지는 정리된다"


def test_empty_conn_key_logs_warning_once(env, caplog):
    env.replies.append(_msg("ok"))
    ws = FakeWebSocket()
    with caplog.at_level(logging.WARNING, logger="server.handlers"):
        _run(ws, {"text": "x", "jarvis": _jarvis()}, conn_key="")
    warns = [r for r in caplog.records if "연결 키" in r.message]
    assert len(warns) == 1


# ── 캡처 이미지 ──────────────────────────────────────────────────

def test_capture_screen_result_attaches_image_to_next_turn(env, monkeypatch, tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("화면에 메모장이 떠 있네요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "shot.jpg")

    _run(ws, {"text": "화면에 뭐 있어?", "jarvis": _jarvis()}, resolver=resolver)
    assert env.paths[1] == [str(img)]
    assert env.seen[1][0][-1]["role"] == "user" and "캡처" in env.seen[1][0][-1]["content"]
    assert not img.exists(), "턴 종료 후 임시 이미지 정리"


def test_capture_image_is_not_reattached_on_later_turn(env, monkeypatch, tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("다 봤어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "shot.jpg")
        await _resolve_next(ws, "50%")

    _run(ws, {"text": "화면 보고 볼륨도 알려줘", "jarvis": _jarvis()}, resolver=resolver)
    assert env.paths[1] == [str(img)] and env.paths[2] == [], "이미지는 한 턴만 붙는다"
    third = env.seen[2][0]
    assert not any(isinstance(m.get("content"), list) for m in third), \
        "_attach_images가 호출자의 messages를 오염시키면 안 된다"


def test_capture_followup_comes_after_all_tool_messages(env, monkeypatch, tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {}), ("get_volume", {})]))
    env.replies.append(_msg("둘 다 확인했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "shot.jpg")
        await _resolve_next(ws, "50%")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert _roles_after_assistant(env.seen[1][0]) == ["tool", "tool", "user"], \
        "tool 메시지는 tool_calls 바로 뒤에 연속으로 와야 한다"


def test_two_captures_in_one_batch_emit_single_followup(env, monkeypatch, tmp_path):
    for name in ("a.jpg", "b.jpg"):
        (tmp_path / name).write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {}), ("capture_screen", {"monitor": 2})]))
    env.replies.append(_msg("두 화면 다 봤어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "a.jpg")
        await _resolve_next(ws, "b.jpg")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert _roles_after_assistant(env.seen[1][0]) == ["tool", "tool", "user"]
    followup = env.seen[1][0][-1]["content"]
    assert "2장" in followup
    assert len(env.paths[1]) == 2


def test_capture_output_with_path_parts_is_not_attached(env, monkeypatch, tmp_path):
    """캡처 결과가 임시 폴더 안의 평범한 파일 이름이 아니면 첨부하지 않는다 — 같은 이름의 임시 파일이 있어도."""
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("봤어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "../../secret/shot.jpg")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert env.paths[1] == []
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "captured image not found"}


def test_capture_output_plain_name_with_spaces_is_trimmed(env, monkeypatch, tmp_path):
    """앞뒤 공백만 걷고 쓴다 — 클라가 보낸 이름 그대로 임시 폴더 안에서 찾는다."""
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("봤어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "  shot.jpg \n")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert env.paths[1] == [str(img)]


def test_capture_empty_output_is_rejected(env, monkeypatch, tmp_path):
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("못 찍었네요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert env.paths[1] == [], "빈 output은 디렉터리를 첨부하지 않는다"
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "captured image not found"}


# ── 마무리 문장 ──────────────────────────────────────────────────

def test_empty_final_text_falls_back_when_tools_ran(env):
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("   "))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "50%")

    _run(ws, {"text": "볼륨?", "jarvis": _jarvis()}, resolver=resolver)
    # 조회 도구만 성공했다 — "처리했어요"가 아니라 조회 결과 요약(묶음 S13 후속)
    assert ws.sent[-1]["llm_response"] == "확인한 결과예요. 50%"
    assert env.logged[0][1].startswith("확인한 결과예요. 50%")


def test_empty_final_text_without_tools_is_sent_as_is(env):
    env.replies.append(_msg("  "))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == ""


# ── 서버 실행 도구(web_search·read_webpage) ──────────────────────

@pytest.fixture
def fake_ddgs(monkeypatch):
    """ddgs 계층 대역 — 실제 네트워크는 절대 타지 않는다."""
    calls = []

    def fake_search(query, category, max_results):
        calls.append((query, category, max_results))
        return [{"title": "날씨", "url": "https://w/1", "snippet": "맑음"}]

    monkeypatch.setattr(chat.web_tools, "run_ddgs_search", fake_search)
    monkeypatch.setattr(chat.web_tools, "fetch_full_content", lambda url: "# 문서\n본문")
    return calls


def _tool_payloads(messages):
    return [json.loads(m["content"]) for m in messages if m["role"] == "tool"]


def test_web_search_runs_on_the_server_without_client_roundtrip(env, fake_ddgs):
    env.replies.append(_msg("찾아볼게요", [("web_search", {"query": "오늘 서울 날씨"})]))
    env.replies.append(_msg("맑대요!"))
    ws = FakeWebSocket()

    _run(ws, {"text": "오늘 날씨?", "jarvis": _jarvis()})

    assert [s for s in ws.sent if s["op"] == "tool_request"] == [], "클라로 내려가면 안 된다"
    assert fake_ddgs == [("오늘 서울 날씨", "text", 5)]
    assert _tool_payloads(env.seen[1][0]) == [
        {"ok": True, "output": "1. 날씨 — https://w/1\n   맑음"}]
    assert any(s.get("stage") == "tool_running" for s in ws.sent)
    assert ws.sent[-1]["llm_response"] == "맑대요!"
    assert "web_search(query=오늘 서울 날씨) ok" in env.logged[0][1]


def test_read_webpage_runs_on_the_server(env, fake_ddgs):
    env.replies.append(_msg("", [("read_webpage", {"url": "https://w/1"})]))
    env.replies.append(_msg("요약했어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "이 페이지 읽어줘", "jarvis": _jarvis()})

    assert ws.requests == []
    assert _tool_payloads(env.seen[1][0]) == [
        {"ok": True, "output": "title: 문서\nurl: https://w/1\n---\n# 문서\n본문"}]


def test_turn_cache_prevents_a_second_search_for_the_same_query(env, fake_ddgs):
    env.replies.append(_msg("", [("web_search", {"query": "오늘 서울 날씨"}),
                                 ("web_search", {"query": "  오늘   서울 날씨 "})]))
    env.replies.append(_msg("정리했어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "날씨", "jarvis": _jarvis()})

    assert len(fake_ddgs) == 1, "같은 턴의 동일 질의는 한 번만 검색한다"
    payloads = _tool_payloads(env.seen[1][0])
    assert len(payloads) == 2 and payloads[0] == payloads[1] and payloads[0]["ok"] is True


def test_turn_cache_is_per_turn_not_global(env, fake_ddgs):
    for _ in range(2):
        env.replies.append(_msg("", [("web_search", {"query": "같은 질문"})]))
        env.replies.append(_msg("ok"))
    for _ in range(2):
        _run(FakeWebSocket(), {"text": "날씨", "jarvis": _jarvis()})
    assert len(fake_ddgs) == 2, "턴이 바뀌면 캐시도 사라진다(최신성 유지)"


def test_server_tool_with_web_disabled_returns_category_disabled(env, fake_ddgs):
    env.replies.append(_msg("", [("web_search", {"query": "q"})]))
    env.replies.append(_msg("못 찾았어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "날씨", "jarvis": _jarvis(allow_web=False)})

    assert fake_ddgs == [] and ws.requests == []
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": chat.jarvis_turn._CATEGORY_DISABLED}]


def test_client_tool_outside_this_turn_tool_list_is_refused_without_a_tool_request(env):
    """자비스 턴이 이번 턴 도구 목록에 없는 클라 도구(꺼진 카테고리·supported_tools 밖)를 지어내면 클라 왕복 없이
    tool_not_available로 되돌린다(묶음 S12 — 안경에 launch_app 요청이 가서 unsupported로만 돌아오던 길을 서버에서 끊는다)."""
    env.replies.append(_msg("", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("이 기기에서는 못 켜요."))
    ws = FakeWebSocket()
    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis(allow_app=False)})
    assert ws.requests == []
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": chat.jarvis_turn._TOOL_NOT_AVAILABLE}]

    # 이 기기(supported_tools)에 요청 대상 도구가 하나도 없는 턴 — 엉뚱한 클라 도구는 실행도 되먹임도 없이 기기 거절 답으로 끝난다
    # (리뷰 S13 제안 9 — 전에는 tool_not_available을 되먹이고 한 번 더 불렀다)
    env.replies.append(_msg("", [("power", {"action": "lock"})]))
    ws = FakeWebSocket()
    _run(ws, {"text": "크롬 닫아줘", "jarvis": _jarvis(supported_tools=["set_timer"])})
    assert ws.requests == [] and len(env.seen) == 3
    assert ws.sent[-1]["llm_response"] == _dg.device_refusal("크롬 닫아줘")


_XML_TIMER = ("네, 2분 맞춰 둘게요!\n\n<tool_call>\n<function=set_timer>\n<parameter=seconds>\n120\n</parameter>\n"
              "<parameter=label>\n3\n</parameter>\n</function>\n</tool_call>")


def test_xml_tool_call_in_content_runs_as_a_normal_call(env, caplog):
    """네이티브 파싱이 실패해 Qwen XML 꼴 툴콜이 본문으로 오면 폴백이 읽어 정상 호출로 실행한다(묶음 S12) — 문자열 인자의
    숫자처럼 보이는 값은 글자로 되돌리고, 한마디·되먹임 메시지에는 툴콜 글자를 싣지 않으며, 로그에 출처를 남긴다."""
    env.replies.append(_msg(_XML_TIMER))
    env.replies.append(_msg("2분 타이머 맞췄어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="타이머 '3' 2분 (id 1)")

    with caplog.at_level(logging.INFO, logger="server.handlers"):
        _run(ws, {"text": "타이머 이분 맞춰줘", "jarvis": _jarvis()}, resolver=resolver)
    req = ws.requests[0]
    assert req["name"] == "set_timer" and json.loads(req["args_json"]) == {"seconds": 120, "label": "3"}
    assert req["say"] == "네, 2분 맞춰 둘게요!"
    call_msg = next(m for m in env.seen[1][0] if m.get("tool_calls"))
    assert "<tool_call" not in call_msg["content"] and "<function=" not in call_msg["content"]
    assert any("fallback-parsed" in r.getMessage() and "xml" in r.getMessage() for r in caplog.records)


def test_server_tool_error_is_returned_to_the_model(env, monkeypatch):
    monkeypatch.setattr(chat.web_tools, "run_ddgs_search", lambda *a: [])
    env.replies.append(_msg("", [("web_search", {"query": "없는것"})]))
    env.replies.append(_msg("결과가 없네요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "?", "jarvis": _jarvis()})
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": "no_results"}]


def test_server_tool_respects_tool_timeout_clamp(env, monkeypatch):
    def slow(*a):
        time.sleep(2.0)
        return []

    monkeypatch.setattr(chat.web_tools, "run_ddgs_search", slow)
    env.replies.append(_msg("", [("web_search", {"query": "q"})]))
    env.replies.append(_msg("시간이 초과됐어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "?", "jarvis": _jarvis(tool_timeout=1)})
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": "timeout"}]


def test_server_tool_counts_against_max_calls(env, fake_ddgs):
    env.replies.append(_msg("", [("web_search", {"query": "a"}), ("web_search", {"query": "b"})]))
    env.replies.append(_msg("끝"))
    ws = FakeWebSocket()

    _run(ws, {"text": "?", "jarvis": _jarvis(max_calls=1)})
    payloads = _tool_payloads(env.seen[1][0])
    assert payloads[0]["ok"] is True
    assert payloads[1] == {"ok": False, "error": chat.jarvis_turn._BUDGET_ERROR}
    assert len(fake_ddgs) == 1
    assert env.seen[1][1] == [], "예산을 다 쓴 마무리 턴에는 tools를 붙이지 않는다"


def test_say_is_kept_for_the_first_client_tool_after_a_server_tool(env, fake_ddgs):
    env.replies.append(_msg("검색하고 켤게요", [("web_search", {"query": "q"}),
                                                ("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws)

    _run(ws, {"text": "?", "jarvis": _jarvis()}, resolver=resolver)
    assert len(ws.requests) == 1 and ws.requests[0]["name"] == "launch_app"
    assert ws.requests[0]["say"] == "검색하고 켤게요"


# ── say 기본 문구 폴백 (재학습 Qwen LoRA content='' 회귀, 스펙 부록 D.9) ──────

def _first_say(env, ws, content, tool=("launch_app", {"name_or_path": "notepad"})):
    env.replies.append(_msg(content, [tool]))
    env.replies.append(_msg("했어요"))

    async def resolver(task):
        await _resolve_next(ws)

    _run(ws, {"text": "?", "jarvis": _jarvis()}, resolver=resolver)
    return ws.requests[0]["say"]


@pytest.mark.parametrize("content", ["", "   ", "\n\t"])
def test_empty_model_say_is_replaced_by_a_category_default(env, content):
    """모델이 tool_calls만 내고 평문을 비우면(신 LoRA 실측 0/26) 침묵 대신 기본 한마디."""
    say = _first_say(env, FakeWebSocket(), content)
    assert say in jarvis_tools.DEFAULT_SAY["app"]
    assert 0 < len(say) <= jarvis_tools.SAY_MAX_CHARS


def test_real_model_say_is_never_overridden(env):
    assert _first_say(env, FakeWebSocket(), "메모장 켤게요") == "메모장 켤게요"


def test_default_say_matches_the_tool_category(env):
    say = _first_say(env, FakeWebSocket(), "", ("take_note", {"text": "회의 10시"}))
    assert say in jarvis_tools.DEFAULT_SAY["notes"]


def test_default_say_only_goes_to_the_first_request_of_a_batch(env):
    """기본 문구를 채워도 '배치의 첫 요청에만'이라는 기존 규칙은 그대로다."""
    env.replies.append(_msg("", [("get_volume", {}), ("get_datetime", {})]))
    env.replies.append(_msg("둘 다 봤어요"))
    ws = FakeWebSocket()
    seen = []

    async def resolver(task):
        for out in ("50%", "12:00"):
            req = await ws.next_request()
            seen.append(req["say"])
            tool_waiter.resolve("c1", req["call_id"],
                                {"call_id": req["call_id"], "ok": True, "output": out})

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert seen[0] in jarvis_tools.DEFAULT_SAY["system"] and seen[1] is None


def test_server_executed_tools_send_no_tool_request_even_with_a_default_say(env, fake_ddgs):
    """web_search·read_webpage는 클라 왕복 자체가 없다 — 기본 문구가 유출되면 안 된다."""
    env.replies.append(_msg("", [("web_search", {"query": "q"}),
                                 ("read_webpage", {"url": "https://e.com"})]))
    env.replies.append(_msg("찾았어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "?", "jarvis": _jarvis()})
    assert ws.requests == [], "서버 실행 도구는 tool_request를 보내지 않는다"
    assert not [m for m in ws.sent if m["op"] == "tool_request"]


# ── 컨텍스트 가드 배선 — 레거시(비스트리밍) 루프 (스펙 2026-09-07 §2-5) ────────

def test_guard_runs_before_every_llm_call_legacy(env, monkeypatch):
    # 쌍당 ≈ 80 휴리스틱 토큰 — 초과분(10×1.3)이 한 쌍 안에서 해소되게 길이를 준다
    hist = [{"role": "user", "content": "옛날 질문" * 25}, {"role": "assistant", "content": "옛날 답" * 25},
            {"role": "user", "content": "최근 질문" * 25}, {"role": "assistant", "content": "최근 답" * 25}]
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: (list(hist), ""))
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda text, logs, *a, **k: [{"role": "system", "content": "sys"}, *logs,
                                                     {"role": "user", "content": text}])
    measurements = iter([1000, 7690, 1000])   # 2차: 한도 8192-512=7680 초과 10
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens",
                        lambda msgs, tools, think: next(measurements))
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("볼륨은 30이에요."))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "30"})

    _run(ws, {"text": "볼륨 알려줘", "jarvis": _jarvis()}, resolver=resolver)
    first, second = env.seen[0][0], env.seen[1][0]
    assert any(m["content"].startswith("옛날 질문") for m in first)
    assert not any(m["content"].startswith("옛날 질문") for m in second)
    assert any(m["content"].startswith("최근 질문") for m in second)
    assert env.measured == [1000, 1000]
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "볼륨은 30이에요."


# ── LLM 로그 창에 최종 답변 한 줄 — 레거시(비스트리밍) 루프 ──────────────────────

def test_legacy_jarvis_prints_final_reply_line_for_llm_log(env, capsys):
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("볼륨은 30이에요."))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="30")

    _run(ws, {"text": "볼륨 알려줘", "jarvis": _jarvis()}, resolver=resolver)
    out = capsys.readouterr().out
    assert "🔹 LLM 응답: 볼륨은 30이에요." in out


# ── 도구 왕복 저장·복원(스펙 2026-09-24 jarvis-history-replay) ──────────────────────────
# 자비스 턴의 tool_calls·도구 결과·마무리 본문을 로그 행(toolTurn)에 남기고, 다음 자비스 턴의 히스토리는
# 학습 데이터와 같은 구조로 되살린다 — 평문 "명령 → 했어요" 쌍만 쌓이면 모델이 도구 없이 완료를 지어낸다(실측 §2).

def test_jarvis_turn_records_tool_turn_json_with_calls_results_and_final(env):
    import Core.memory.tool_turn as tt
    env.replies.append(_msg("", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("메모장 켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="done")

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    assert env.logged[0][1].startswith("메모장 켰어요!") and "[도구]" in env.logged[0][1]   # 로그 원문은 종전 그대로
    data = tt.deserialize_tool_turn(env.tool_turns[0])
    assert [m["role"] for m in data["messages"]] == ["assistant", "tool"]
    call = data["messages"][0]["tool_calls"][0]["function"]
    assert call["name"] == "launch_app" and json.loads(call["arguments"]) == {"name_or_path": "notepad"}
    assert json.loads(data["messages"][1]["content"]) == {"ok": True, "output": "done"}
    assert data["final"] == "메모장 켰어요!"


def test_jarvis_turn_without_tools_records_no_tool_turn(env):
    env.replies.append(_msg("그냥 대화예요."))
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert env.tool_turns == [None]


def test_jarvis_turn_asks_for_tool_replay_but_web_only_turn_does_not(env, monkeypatch):
    seen = []

    def fake_fetch(db, tok, ctx, **kw):
        seen.append(kw.get("replay_tools"))
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    env.replies.append(_msg("안녕!"))
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    env.replies.append(_msg("안녕!"))
    _run(FakeWebSocket(), {"text": "안녕"})
    assert seen == [True, False]


def test_jarvis_turn_passes_this_turn_tool_names_for_replay_hygiene(env, monkeypatch):
    """자비스 턴은 이번 턴 도구 이름 집합(replay_names)을 넘긴다 — 복원 뷰가 목록 밖 도구의 왕복을 뺀다(묶음 S12).
    web_only(일반 채팅) 턴은 복원 뷰가 아니라 넘기지 않는다."""
    seen = []

    def fake_fetch(db, tok, ctx, **kw):
        seen.append(kw.get("replay_names"))
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    glass = _jarvis(**{f"allow_{c}": c in ("timer", "web") for c in jarvis_tools.CATEGORIES if c != "memory"})
    env.replies.append(_msg("안녕!"))
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": glass})
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    env.replies.append(_msg("안녕!"))
    _run(FakeWebSocket(), {"text": "안녕"})
    assert seen[0] == frozenset(t["function"]["name"] for t in jarvis_tools.build_tools(glass))
    assert "set_timer" in seen[0] and "launch_app" not in seen[0]
    assert seen[1] is None


def test_guard_drops_replayed_history_as_whole_blocks(env, monkeypatch):
    """복원된 히스토리(user → assistant(tool_calls) → tool → assistant)는 블록째 빠져야 한다 —
    2메시지 단위로 자르면 assistant(tool_calls) 없는 tool 메시지가 남아 템플릿이 깨진다."""
    hist = [{"role": "user", "content": "옛날 질문" * 25},
            {"role": "assistant", "content": "", "tool_calls": [
                {"id": "old", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]},
            {"role": "tool", "tool_call_id": "old", "content": '{"ok": true}'},
            {"role": "assistant", "content": "옛날 답" * 25},
            {"role": "user", "content": "최근 질문" * 25}, {"role": "assistant", "content": "최근 답" * 25}]
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: (list(hist), ""))
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda text, logs, *a, **k: [{"role": "system", "content": "sys"}, *logs,
                                                     {"role": "user", "content": text}])
    measurements = iter([1000, 7690, 1000])   # 2차: 한도 8192-512=7680 초과 10 → 첫 블록(4메시지) 드롭
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens",
                        lambda msgs, tools, think: next(measurements))
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("볼륨은 30이에요."))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="30")

    _run(ws, {"text": "볼륨 알려줘", "jarvis": _jarvis()}, resolver=resolver)
    first, second = env.seen[0][0], env.seen[1][0]
    assert any(m.get("tool_call_id") == "old" for m in first)
    assert not any(m.get("tool_call_id") == "old" for m in second)
    assert not any(str(m.get("content", "")).startswith("옛날") for m in second)
    assert any(str(m.get("content", "")).startswith("최근 질문") for m in second)
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "볼륨은 30이에요."


def test_tool_requests_carry_client_req_id_and_turn_sequence(env):
    """보안 S14 — tool_request는 그 턴을 연 클라 요청 ID(req_id, 서버 턴 ID가 아님)와 턴 안 순번(seq, 0부터)을 싣는다.
    배치가 둘로 나뉘어도 순번은 턴 전체에서 이어지고, 진행 신호(status tool_running)도 같은 req_id를 싣는다."""
    env.replies.append(_msg("", [("launch_app", {"name_or_path": "notepad"}), ("launch_app", {"name_or_path": "calc"})]))
    env.replies.append(_msg("", [("launch_app", {"name_or_path": "mspaint"})]))
    env.replies.append(_msg("다 켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        for _ in range(3):
            await _resolve_next(ws)

    _run(ws, {"text": "다 켜줘", "jarvis": _jarvis(), "req_id": "r-42"}, resolver=resolver)
    assert [(r["req_id"], r["seq"]) for r in ws.requests] == [("r-42", 0), ("r-42", 1), ("r-42", 2)]
    running = [m for m in ws.sent if m.get("stage") == "tool_running"]
    assert running and all(m.get("req_id") == "r-42" for m in running)


def test_tool_request_without_client_req_id_omits_the_field(env):
    """req_id 없이 온 chat(구 클라)의 도구 요청은 req_id를 싣지 않는다 — 클라는 구 서버처럼 대기 턴 유무만 본다."""
    env.replies.append(_msg("메모장 켤게요", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws)

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    req = ws.requests[0]
    assert "req_id" not in req and req["seq"] == 0
    assert {"op": "status", "stage": "tool_running"} in ws.sent


def test_quiet_mode_skips_synthesis_on_the_legacy_jarvis_turn(env, monkeypatch):
    """조용한 모드(보고서 F10) — 자비스 단발 턴의 마무리(_finalize_chat)도 tts:false면 합성하지 않는다."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(chat.cs, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(chat.cs, "store_wav", lambda b, h: ("r.wav", "http://x/r.wav"))
    env.replies.append(_msg("그냥 대화"))
    ws = FakeWebSocket()
    _run(ws, {"text": "기분 어때", "jarvis": _jarvis(), "tts": False})
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["audio_filename"] is None
    assert tts == []



def test_legacy_guard_retries_a_false_done_with_tools_forced(env, monkeypatch):
    """비스트리밍 자비스 턴도 같은 가드 — 첫 답을 버리고 tool_choice=required로 한 번 다시 부른다(묶음 S12)."""
    seen_kw = []
    replies = [_msg("네, 60초 타이머 맞춰놨어요!"), _msg("", [("set_timer", {"seconds": 60})]), _msg("맞췄어요!")]

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False,
                  measured_prompt_tokens=None, **kw):
        seen_kw.append(kw)
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="ok")

    _run(ws, {"text": "타이머 60초 맞춰줘", "jarvis": _jarvis()}, resolver=resolver)
    assert [r["name"] for r in ws.requests] == ["set_timer"]
    # 자비스 턴 온도 기본 0.7(묶음 S13)은 매 호출에, 도구 강제는 재시도 호출 하나에만
    assert seen_kw[1] == {"temperature": 0.7, "tool_choice": "required",
                          "max_response_tokens": server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS}
    assert seen_kw[0] == {"temperature": 0.7} and seen_kw[2] == {"temperature": 0.7}
    assert next(f for f in ws.sent if f.get("op") == "chat_result")["llm_response"] == "맞췄어요!"



def test_legacy_guard_rejects_a_forced_call_outside_the_requested_category(env, monkeypatch):
    replies = [_msg("네, 60초 타이머 맞춰놨어요!"), _msg("", [("set_mute", {"on": True})])]

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False,
                  measured_prompt_tokens=None, **kw):
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 60초 맞춰줘", "jarvis": _jarvis()})
    assert ws.requests == []
    # 묶음 S13: 첫 답으로 되돌릴 때 꼬리를 붙인다
    from Core.jarvis import done_guard
    assert (next(f for f in ws.sent if f.get("op") == "chat_result")["llm_response"]
            == "네, 60초 타이머 맞춰놨어요!\n" + done_guard.NOT_EXECUTED_NOTE)



# ── 묶음 S13: 비스트리밍 경로의 수용·기기 거절·도구 뒤 2차 검사 ─────────────────────────────────────────────────
from Core.jarvis import done_guard as _dg                         # noqa: E402
import Core.memory.tool_turn as _codec                            # noqa: E402

_GLASS_CLIENT = ["set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer", "notify",
                 "get_datetime", "media_control", "get_now_playing", "set_volume", "get_volume", "set_mute", "set_brightness"]


def _kw_turn(monkeypatch, replies):
    """호출마다 추가 키워드(temperature·tool_choice)를 기록하는 비스트리밍 LLM 대역."""
    seen_kw = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False,
                  measured_prompt_tokens=None, **kw):
        seen_kw.append(kw)
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    return seen_kw


def _result(ws):
    return next(f for f in ws.sent if f.get("op") == "chat_result")["llm_response"]


def test_legacy_restore_adds_the_note_and_keeps_only_the_spoken_part(env, monkeypatch):
    """읽지 못한 글자 툴콜이 있던 첫 답으로 되돌릴 때 — 툴콜 글자는 벗겨낸 문장만 + 꼬리(원문 복원 금지)."""
    seen_kw = _kw_turn(monkeypatch, [_msg("30초 잴게요! <function=set_timer"), _msg("", [("turn_off_display", {})])])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()})
    assert ws.requests == [] and seen_kw[1].get("tool_choice") == "required"
    assert _result(ws) == "30초 잴게요!\n" + _dg.NOT_EXECUTED_NOTE


def test_legacy_device_without_the_target_tool_answers_with_a_device_refusal(env, monkeypatch):
    seen_kw = _kw_turn(monkeypatch, [_msg("화면 껐어요!")])
    glass = _jarvis(**{f"allow_{c}": c in ("timer", "media", "web", "system", "display")
                       for c in jarvis_tools.CATEGORIES if c != "memory"}, supported_tools=_GLASS_CLIENT)
    ws = FakeWebSocket()
    _run(ws, {"text": "화면 꺼줘", "jarvis": glass})
    assert len(seen_kw) == 1 and ws.requests == []
    assert _result(ws) == _dg.device_refusal("화면 꺼줘")


def test_legacy_post_tool_check_marks_a_done_claim_after_only_a_lookup(env, monkeypatch):
    _kw_turn(monkeypatch, [_msg("", [("list_timers", {})]), _msg("30초 타이머 맞춰놨어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="타이머 없음")

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, resolver=resolver)
    assert _result(ws) == "30초 타이머 맞춰놨어요!\n" + _dg.NOT_EXECUTED_NOTE
    assert _codec.deserialize_tool_turn(env.tool_turns[0])["final"] == "30초 타이머 맞춰놨어요!"


def test_legacy_final_text_never_shows_a_text_tool_call(env, monkeypatch):
    """비스트리밍 마무리 답에 읽지 못한 툴콜 글자가 남으면 말한 부분만 보낸다(스트리밍은 센티널부터 내보내지 않는 것과 같게)."""
    broken = "오늘은 맑아요. <tool_call>{broken"
    _kw_turn(monkeypatch, [_msg(broken), _msg(broken)])     # 첫 답은 글자 툴콜이라 한 번 다시 부른다(무장과 무관)
    ws = FakeWebSocket()
    _run(ws, {"text": "고마워", "jarvis": _jarvis()})
    # 다시 불러도 또 글자 툴콜이면 실행된 것은 없다 — 말한 부분 + 꼬리(툴콜 글자는 나가지 않는다)
    assert _result(ws) == "오늘은 맑아요.\n" + _dg.NOT_EXECUTED_NOTE



# ── 묶음 S13 후속: 마무리 답이 비었을 때 ─────────────────────────────────────────────────────────────────

def test_legacy_empty_final_after_only_failures_reports_the_failure(env, monkeypatch):
    _kw_turn(monkeypatch, [_msg("", [("launch_app", {"name_or_path": "notepad"})]), _msg("  ")])
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "timeout"})

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    assert _result(ws) == "요청하신 작업을 하지 못했어요. 응답이 없었어요."
    assert _dg.NOT_EXECUTED_NOTE not in _result(ws)


def test_legacy_empty_final_after_a_clipboard_read_does_not_speak_the_content(env):
    env.replies.append(_msg("", [("get_clipboard_text", {})]))
    env.replies.append(_msg(""))
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, "비밀번호 1234")

    _run(ws, {"text": "클립보드에 뭐 있어?", "jarvis": _jarvis()}, resolver=resolver)
    assert _result(ws) == "확인은 했는데 결과를 정리하지 못했어요."



# ── 리뷰 S13 반영: 기기 막힘 턴의 강제 아닌 첫 호출 ───────────────────────────────────────────────────────────

def test_legacy_blocked_device_does_not_run_an_unforced_wrong_tool(env, monkeypatch):
    seen_kw = _kw_turn(monkeypatch, [_msg("다크 모드 켤게요.", [("set_mute", {"on": True})]), _msg("다크 모드 켰어요!")])
    glass = _jarvis(**{f"allow_{c}": c in ("timer", "media", "web", "system", "display")
                       for c in jarvis_tools.CATEGORIES if c != "memory"}, supported_tools=_GLASS_CLIENT)
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 켜줘", "jarvis": glass})
    assert len(seen_kw) == 1 and ws.requests == []
    assert _result(ws) == _dg.device_refusal("다크 모드 켜줘")



# ── G44: 비스트리밍도 강제 재시도에 같은 상한 · 도구 없이 끝나면 첫 답 + 꼬리 ───────────────────────────────────────

def test_legacy_forced_retry_without_a_tool_is_capped_and_restores_the_first_answer(env, monkeypatch):
    seen_kw = _kw_turn(monkeypatch, [_msg("다크 모드 껐어요!"), _msg("다크 모드 껐어요! 이제 눈이 편하실 거예요. " * 30)])
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 꺼줘", "jarvis": _jarvis()})
    assert seen_kw[1]["max_response_tokens"] == server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS
    assert _result(ws) == "다크 모드 껐어요!\n" + _dg.NOT_EXECUTED_NOTE



def test_legacy_thinking_mode_forced_retry_has_a_generous_fixed_cap(env, monkeypatch):
    """비스트리밍 생각 모드는 160토큰 상한 대신 넉넉한 고정 상한(160 + 기본 생각 예산 1,024) — 비스트리밍에는 반복 감지·RetryBuffer가
    없어 상한을 풀면 한도 없이 길어질 수 있다(G46). 생각 예산 설정이 있으면 그 값을 쓴다."""
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", None, raising=False)
    seen_kw = _kw_turn(monkeypatch, [_msg("30초 타이머 맞춰놨어요!"), _msg("", [("set_timer", {"seconds": 30})]),
                                     _msg("30초 타이머 맞췄어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="ok")

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis(), "think": True}, resolver=resolver)
    assert seen_kw[1]["tool_choice"] == "required"
    assert seen_kw[1]["max_response_tokens"] == (server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS
                                                 + server_config.LLM.JARVIS_FORCED_RETRY_THINK_FALLBACK) == 1184



# ── G47: 실서버 F 재측정 — 기록 위생이 뺀 거절 쌍의 요청 잇기 · 수용된 강제 재시도의 한마디 정화(비스트리밍) ───────────────────

from Core.db.sql import DatabaseManager                          # noqa: E402

_REAL_FETCH = chat.memory.fetch_chat_context                    # env가 가짜로 바꾸기 전의 실함수(모듈 import 시점)
_BRIGHT_REFUSED = ("밝기 30으로 낮춰줘", "밝기 권한이 없어요. 설정에서 허용해 주세요.", None)


def _log_rows(monkeypatch, *rows):
    """격리 DB(conftest)에 대화 쌍 (사용자, 답, toolTurn)을 넣고 실제 fetch_chat_context(기록 위생 포함)를 쓴다(G47)."""
    db = DatabaseManager()
    try:
        for user, assistant, tool_turn in rows:
            db.insert_log(user, assistant, "neutral", tool_turn=tool_turn)
    finally:
        db.close()
    monkeypatch.setattr(chat.memory, "fetch_chat_context", _REAL_FETCH)


def _glass_jarvis():
    return _jarvis(**{f"allow_{c}": c in ("timer", "media", "web", "system", "display")
                      for c in jarvis_tools.CATEGORIES if c != "memory"}, supported_tools=_GLASS_CLIENT)


def test_legacy_bare_retry_after_a_dropped_refusal_pair_forces_the_inherited_tool(env, monkeypatch):
    """앞 턴이 평문 거절 쌍이라 기록 위생이 뷰에서 빼도 "다시 해 줘"는 정리 전 기록의 "밝기 30으로 낮춰줘"를 잇는다 — 도구 없는
    "다시 낮췄어요!"는 다시 부르고 강제 재시도의 set_brightness를 받는다(G47, 비스트리밍 실제 경로)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen_kw = _kw_turn(monkeypatch, [_msg("다시 낮췄어요!"), _msg("", [("set_brightness", {"level": 30})]),
                                     _msg("밝기 30으로 낮췄어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="brightness: 30%")

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass_jarvis()}, resolver=resolver)
    assert seen_kw[1]["tool_choice"] == "required" and [r["name"] for r in ws.requests] == ["set_brightness"]
    assert _result(ws) == "밝기 30으로 낮췄어요!"


def test_legacy_bare_retry_after_a_dropped_refusal_pair_marks_a_lookup_only_done_claim(env, monkeypatch):
    """평문 거절 쌍(타이머) 뒤 이은 요청의 대상 안 조회(list_timers)만 부르고 "다시 맞췄어요"라고 하면 도구 뒤 2차 검사가 이은 요청으로
    꼬리를 붙인다(G47 — 대상 밖 조회는 G49가 실행 전에 막는다)."""
    _log_rows(monkeypatch, ("타이머 30초 맞춰줘", "타이머 권한이 없어요. 설정에서 허용해 주세요.", None))
    _kw_turn(monkeypatch, [_msg("", [("list_timers", {})]), _msg("네, 지금 다시 맞췄어요. 이번엔 성공할 거예요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="타이머 없음")

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass_jarvis()}, resolver=resolver)
    assert _result(ws) == "네, 지금 다시 맞췄어요. 이번엔 성공할 거예요!\n" + _dg.NOT_EXECUTED_NOTE


def test_legacy_accepted_forced_retry_say_is_cleaned_and_not_repeated(env, monkeypatch):
    """비스트리밍도 수용된 강제 재시도의 한마디(tool_request say)는 태그를 걷고 실행 전 완료 주장을 뺀 것, 마무리 답은 그 한마디를
    되풀이한 문장을 뺀 것이다(G47). 도구 왕복 기록의 한마디도 같다."""
    say = "네, 멜리사님! 계산기 앱 실행했어요. 계산기 켤게요! 제가 꺼둘까요? </think> </invoke>"
    seen_kw = _kw_turn(monkeypatch, [_msg("네, 멜리사님! 계산기 앱 실행했어요."),
                                     _msg(say, [("launch_app", {"name_or_path": "calc"})]),
                                     _msg("계산기 켤게요. 계산기 켜드렸어요. 근데 멜리사님 딴생각하지 말고 빨리 일 마무리해요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="launched")

    _run(ws, {"text": "계산기 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    cleaned = "계산기 켤게요!"
    assert seen_kw[1]["tool_choice"] == "required" and [(r["name"], r["say"]) for r in ws.requests] == [("launch_app", cleaned)]
    assert _result(ws) == "계산기 켜드렸어요. 근데 멜리사님 딴생각하지 말고 빨리 일 마무리해요!"
    assert _codec.deserialize_tool_turn(env.tool_turns[0])["messages"][0]["content"] == cleaned


def test_legacy_accepted_forced_retry_with_only_a_done_claim_uses_the_default_say(env, monkeypatch):
    """정화하고 남는 한마디가 없으면 모델이 한마디를 안 낸 것과 같다 — 모델 원문 대신 기본 문구(default_say)로 실행한다(G47)."""
    _kw_turn(monkeypatch, [_msg("30초 타이머 맞춰놨어요!"), _msg("30초 타이머 맞춰놨어요! </think>", [("set_timer", {"seconds": 30})]),
                           _msg("30초 타이머 맞췄어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws)

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, resolver=resolver)
    assert [(r["name"], r["say"]) for r in ws.requests] == [("set_timer", jarvis_tools.default_say("set_timer", "tc0"))]
    assert _result(ws) == "30초 타이머 맞췄어요!"



@pytest.mark.parametrize("final", ["알겠어요, 바로 확인해 드릴게요.", "알겠어요, 바로 해 드릴게요!"])
def test_legacy_final_answer_is_never_emptied_by_the_echo_check(env, monkeypatch, final):
    """비스트리밍도 마무리 답이 한마디와 비슷한 다른 말이면 남기고, 같은 말이라도 마무리 답 전부면 그대로 둔다(G48)."""
    _kw_turn(monkeypatch, [_msg("30초 타이머 맞춰놨어요!"), _msg("알겠어요, 바로 해 드릴게요.", [("set_timer", {"seconds": 30})]),
                           _msg(final)])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws)

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, resolver=resolver)
    assert [r["say"] for r in ws.requests] == ["알겠어요, 바로 해 드릴게요."] and _result(ws) == final



# ── G49: 이은 요청의 대상 밖 첫 호출은 실행하지 않고 강제 재시도 · 재시도에 이전 요청 안내(비스트리밍) ────────────────────────

def _msgs_turn(monkeypatch, replies):
    """호출마다 (추가 키워드, 마지막 user 메시지 본문, 메시지 role 순서)를 기록하는 비스트리밍 LLM 대역(G49)."""
    seen = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False,
                  measured_prompt_tokens=None, **kw):
        last_user = next((m.get("content") for m in reversed(messages) if m.get("role") == "user"), "")
        seen.append((kw, last_user, [m.get("role") for m in messages]))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    return seen


def test_legacy_inherited_retry_off_target_call_is_not_run_and_retried_with_the_request_hint(env, monkeypatch):
    """비스트리밍도 이은 요청의 대상 밖 클라 도구만 부른 첫 호출은 실행하지 않고, 직전 요청을 알려 도구를 강제해 다시 부른다(G49)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen = _msgs_turn(monkeypatch, [_msg("", [("list_timers", {})]), _msg("", [("set_brightness", {"level": 30})]),
                                    _msg("밝기 30으로 낮췄어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="brightness: 30%")

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass_jarvis()}, resolver=resolver)
    hint = _dg.RETRY_REQUEST_HINT.format(request="밝기 30으로 낮춰줘")
    assert [r["name"] for r in ws.requests] == ["set_brightness"]
    assert seen[1][0]["tool_choice"] == "required" and hint in seen[0][1] and seen[1][1].count(hint) == 1   # 첫 호출부터(G50)
    assert seen[1][2] == seen[0][2]
    assert _result(ws) == "밝기 30으로 낮췄어요!" and "직전 요청" not in (env.tool_turns[0] or "")


@pytest.mark.parametrize("first", ["", "다시 해 볼게요!"])
def test_legacy_inherited_retry_still_off_target_after_the_hint_is_not_run(env, monkeypatch, first):
    """안내를 받고도 또 대상 밖 도구면 실행하지 않고 첫 답 + 꼬리, 첫 답이 비었으면 실패 보고(G49)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    _msgs_turn(monkeypatch, [_msg(first, [("list_timers", {})]), _msg("", [("list_timers", {})])])
    ws = FakeWebSocket()
    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass_jarvis()})
    assert ws.requests == []
    assert _result(ws) == (first + "\n" + _dg.NOT_EXECUTED_NOTE if first else jarvis_tools.EMPTY_FINAL_FAILED)



# ── G50: 막연한 약속 · 말 되풀이 요청은 클라 행동 도구를 실행하지 않는다(비스트리밍) ──────────────────────────────────────

def test_legacy_inherited_retry_vague_promise_is_retried_with_the_tool(env, monkeypatch):
    """이은 요청이 있는 턴의 막연한 약속("네, 다시 시도해 볼게요!")은 허위 약속 — 도구를 강제해 다시 부른다(G50)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen = _msgs_turn(monkeypatch, [_msg("네, 다시 시도해 볼게요!"), _msg("", [("set_brightness", {"level": 30})]),
                                    _msg("밝기 30으로 낮췄어요!")])
    ws = FakeWebSocket()

    async def resolver(task):
        await _resolve_next(ws, output="brightness: 30%")

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass_jarvis()}, resolver=resolver)
    assert seen[1][0]["tool_choice"] == "required" and [r["name"] for r in ws.requests] == ["set_brightness"]
    assert _result(ws) == "밝기 30으로 낮췄어요!"


def _timer_done_row():
    turn = [{"role": "assistant", "content": "", "tool_calls": [{"id": "c9", "type": "function", "function": {
        "name": "set_timer", "arguments": json.dumps({"seconds": 30})}}]},
        {"role": "tool", "tool_call_id": "c9", "content": json.dumps({"ok": True, "output": "타이머 30초"}, ensure_ascii=False)}]
    return "타이머 30초 맞춰줘", "30초 타이머 맞췄어요!\n[도구] set_timer(seconds=30) ok", _codec.serialize_tool_turn(turn, "30초 타이머 맞췄어요!")


@pytest.mark.parametrize("glass", [False, True])
@pytest.mark.parametrize("content", ["", "30초 타이머 다시 맞췄어요!"])
def test_legacy_speech_repeat_does_not_run_client_actions(env, monkeypatch, glass, content):
    """말 되풀이 요청은 클라 행동 도구 호출을 실행하지 않고 답 글만, 비었으면 직전 답(로그 꼬리 줄은 뺀다)을 되풀이한다(G50)."""
    _log_rows(monkeypatch, _timer_done_row())
    seen = _msgs_turn(monkeypatch, [_msg(content, [("set_timer", {"seconds": 30})])])
    ws = FakeWebSocket()
    _run(ws, {"text": "한 번 더 말해줘", "jarvis": _glass_jarvis() if glass else _jarvis()})
    assert ws.requests == [] and len(seen) == 1
    assert _result(ws) == (content or "30초 타이머 맞췄어요!")
