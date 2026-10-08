# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_jarvis_stream.py
# 자비스 스트리밍 게이트 — 한마디 방출→도구 왕복→후속 문장(같은 turn_id), say 비움,
# 도구 없는 대화, 취소(부분 로그), 선점 superseded, 폴백 <tool_call 차단.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
import Core.server.handlers.segment_stream as segment_stream
from Core.db.sql import DatabaseManager
from Core.server.stream_session import stream_sessions
from Core.jarvis.tool_waiter import tool_waiter


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.tool_request_sent = asyncio.Event()
        self._read = 0

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            self.tool_request_sent.set()

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]

    async def next_request(self, timeout=5.0):
        while self._read >= len(self.frames("tool_request")):
            self.tool_request_sent.clear()
            await asyncio.wait_for(self.tool_request_sent.wait(), timeout)
        req = self.frames("tool_request")[self._read]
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
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)     # 오디오 없이 문장 프레임만 검증
    fake_emotion = lambda text: "neutral"
    monkeypatch.setattr(chat.jarvis_turn.analyzer, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(segment_stream, "analyze_emotion", fake_emotion)

    def fake_fetch_chat_context(db, tok, ctx, **kw):
        kw["view_info"]["session_id"] = 7      # 턴 시작 때 읽은 세션 — 기록까지 들고 가는지 본다(스펙 2026-10-08 §4-2)
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch_chat_context)
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"},
                                         {"role": "user", "content": a[0]}])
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

    monkeypatch.setattr(chat.jarvis_turn.common, "record_log", fake_record_log)

    memory_worker_calls = []
    monkeypatch.setattr(chat.jarvis_turn.cs, "_start_memory_worker",
                        lambda: memory_worker_calls.append(1))

    # 각 LLM 호출을 (이벤트 목록) 스크립트로 흉내낸다 — pop(0)씩 소비.
    # 이벤트: ("content", str) / ("message", dict) / ("gate", threading.Event) — gate는 대기 후 통과
    # / ("error", Exception) — 이 지점에서 예외를 던진다
    turns = []

    seen, measured = [], []

    def fake_stream_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                                extra_prompt_tokens=0, use_lora=False, cancel=None,
                                measured_prompt_tokens=None, **kw):
        seen.append(([dict(m) for m in messages], list(tools or [])))
        measured.append(measured_prompt_tokens)
        script = turns.pop(0)
        for item in script:
            if cancel is not None and cancel.is_set():
                return
            if item[0] == "gate":
                item[1].wait(5)
                continue
            if item[0] == "error":
                raise item[1]
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake_stream_jarvis_turn)
    return SimpleNamespace(turns=turns, logged=logged, logged_ws=logged_ws, seen=seen, measured=measured,
                           memory_worker_calls=memory_worker_calls, tool_turns=tool_turns, sessions=sessions)


def _run(ws, data, conn_key="c1", during=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, conn_key=conn_key))
        if during:
            try:
                await during()
            except BaseException:
                task.cancel()
                raise
        await task
    asyncio.run(go())


def _jarvis(**over):
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 1, "confirm_wait": 1}
    d.update(over)
    return d


def test_say_then_tool_then_final_same_turn(env):
    """한마디 방출 → 도구 왕복 → 후속 문장 — 같은 turn_id, say는 비워진다."""
    env.turns.append([("content", "메모장을 열게요. "),
                      ("message", _msg("메모장을 열게요. ", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "메모장을 열었어요! "),
                      ("message", _msg("메모장을 열었어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req.get("say") in (None, "")            # 한마디가 이미 방출됨 — say 비움
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)

    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["메모장을 열게요.", "메모장을 열었어요!"]
    assert len({s["turn_id"] for s in segs}) == 1      # 도구 전후가 한 턴
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 2 and end["error"] == ""
    assert "launch_app" in env.logged[0][1]              # 도구 요약 줄이 로그에 붙는다
    assert env.logged_ws == [ws]                         # log_added 푸시용 연결 전달(2026-09-11)
    assert env.sessions == [7]                           # 턴 시작 때 읽은 세션에 기록(스펙 2026-10-08 §4-2, _stream_finalize)
    assert len(env.memory_worker_calls) == 1              # 로그 뒤 기억 추출 예약 — 이동 중 유실 회귀 방지


def test_no_content_tool_keeps_default_say(env):
    """한마디 없이 즉시 도구 — say는 기존 규칙(default_say)대로 채워진다."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "완료했어요!"), ("message", _msg("완료했어요!"))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req.get("say")                          # default_say가 붙는다
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)
    assert [s["text"] for s in ws.frames("chat_segment")] == ["완료했어요!"]


def test_plain_jarvis_chat_streams(env):
    """도구 없는 자비스 대화 — 일반 채팅처럼 문장 스트리밍."""
    env.turns.append([("content", "안녕하세요! 반가워요. "),
                      ("message", _msg("안녕하세요! 반가워요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert [s["text"] for s in ws.frames("chat_segment")] == ["안녕하세요!", "반가워요."]
    assert ws.frames("chat_end")[0]["error"] == ""


def test_cancel_mid_stream_logs_partial(env):
    gate = threading.Event()
    env.turns.append([("content", "첫 문장은 나갑니다. "), ("gate", gate),
                      ("message", _msg("첫 문장은 나갑니다."))])
    ws = FakeWebSocket()

    async def cancel_after_first():
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        stream_sessions.cancel("c1")
        gate.set()

    _run(ws, {"text": "hi", "jarvis": _jarvis()}, during=cancel_after_first)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled"
    logged = env.logged[0][1]
    assert logged.startswith("첫 문장은 나갑니다.")
    assert "[중단됨]" in logged      # 중단 표식 꼬리 줄 (자비스 스트리밍도 동일)


def test_preempt_during_tool_wait_without_emit_sends_superseded(env):
    """방출 0 상태에서 도구 대기 중 선점 — superseded 종결 프레임(기존 계약)."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    ws = FakeWebSocket()

    async def preempt():
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=preempt)
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 0 and end["error"] == "superseded"
    assert not env.logged
    assert env.memory_worker_calls == []                  # 선점 — 기억 추출 예약 없음


def test_budget_exhausted_final_turn_streams(env):
    """실행 예산 소진 후 마무리 턴(tools 없음)도 스트리밍된다 (게이트 스펙 §5)."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "예산을 다 썼지만 마무리는 말로 해요. "),
                      ("message", _msg("예산을 다 썼지만 마무리는 말로 해요."))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis(max_calls=1)}, during=resolve_tool)
    assert [s["text"] for s in ws.frames("chat_segment")] == ["예산을 다 썼지만 마무리는 말로 해요."]
    assert ws.frames("chat_end")[0]["error"] == ""


def test_legacy_jarvis_when_flag_off(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    legacy = []
    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn",
                        lambda *a, **k: legacy.append(1) or _msg("레거시 응답입니다."))
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert legacy and ws.frames("chat_result")
    assert not ws.frames("chat_segment")


def test_error_after_emit_sends_chat_end_with_error(env):
    """방출 후 LLM 오류 — chat_end(error=사유) 1건, error op 없음, 방출분 로그 (스펙 §5)."""
    env.turns.append([("content", "첫 문장은 나갑니다. "), ("error", RuntimeError("boom"))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis()})
    end = ws.frames("chat_end")[0]
    assert "boom" in end["error"]
    assert not ws.frames("error")
    assert env.logged and env.logged[0][1].startswith("첫 문장은 나갑니다.")


def test_preempt_after_emit_sends_cancelled_without_log(env):
    """방출 후 도구 대기 중 선점 — chat_end(실 turn_id, cancelled) 1건, 로그 없음."""
    env.turns.append([("content", "한마디 했어요. "),
                      ("message", _msg("한마디 했어요. ", [("launch_app", {"name_or_path": "메모장"})]))])
    ws = FakeWebSocket()

    async def preempt():
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=preempt)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled" and end["turn_id"]
    assert end["segments"] == 1
    assert not env.logged
    assert env.memory_worker_calls == []                  # 선점 — 기억 추출 예약 없음


def test_cancel_short_circuits_tool_batch(env):
    """취소 후 잔여 도구 호출은 클라 왕복 없이 단락되고 다음 LLM 호출도 없다."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"}),
                                            ("launch_app", {"name_or_path": "계산기"})]))])
    ws = FakeWebSocket()

    async def cancel_then_resolve():
        req = await ws.next_request()
        stream_sessions.cancel("c1")
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "둘 다 열어줘", "jarvis": _jarvis()}, during=cancel_then_resolve)
    assert len(ws.frames("tool_request")) == 1     # 두 번째 호출은 단락
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled"


def test_tool_wait_resends_tool_running_heartbeat(env, monkeypatch):
    """도구 대기 중 tool_running 하트비트 재송신 — 클라 30s 타이머 조기 발화 방지 (최종 리뷰)."""
    monkeypatch.setattr(chat.jarvis_turn, "_TOOL_RUNNING_HEARTBEAT_SEC", 0.05)
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "완료했어요! "), ("message", _msg("완료했어요! "))])
    ws = FakeWebSocket()

    async def slow_resolve():
        req = await ws.next_request()
        await asyncio.sleep(0.2)        # 하트비트 몇 번 돌 시간
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=slow_resolve)
    running = [f for f in ws.sent if f.get("op") == "status" and f.get("stage") == "tool_running"]
    assert len(running) >= 3            # 최초 1회 + 하트비트 2회 이상
    assert ws.frames("chat_end")[0]["error"] == ""


def test_mixed_batch_server_tool_phrase_then_client_tool_without_say(env, monkeypatch):
    """[web_search, launch_app] 배치에 모델 평문이 없으면 — 서버 도구 앞 TOOL_SAY 세그먼트가
    한 번 나가고, 뒤따르는 클라 도구의 say는 비어 있다(배치 첫 도구만 한마디, 스펙 §3-1)."""
    import Core.jarvis as jarvis_tools

    monkeypatch.setattr(chat.web_tools, "search",
                        lambda q, max_results=5, *, cache=None: (True, "1. 결과 — https://e.com"))
    env.turns.append([("message", _msg("", [("web_search", {"query": "q"}),
                                            ("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "다 했어요! "), ("message", _msg("다 했어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req["name"] == "launch_app" and req.get("say") in (None, "")
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "찾아보고 메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)

    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jarvis_tools.TOOL_SAY["web_search"]
    assert segs[1] == "다 했어요!"
    assert len(ws.frames("tool_request")) == 1


def test_silent_final_after_client_tool_gets_fallback(env):
    """클라 도구만 돌고(한마디는 tool_request의 say로만 나가 세그먼트 0) 마무리가 비면 —
    폴백 한 문장이 나간다(기존 동작 고정, 최종 리뷰 I-1)."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("message", _msg(""))])          # 평문도 도구도 없는 마무리 호출
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)

    assert [s["text"] for s in ws.frames("chat_segment")] == [chat.jarvis_turn._EMPTY_FINAL_FALLBACK]
    assert ws.frames("chat_end")[0]["error"] == ""


def test_req_id_echoed_on_jarvis_turn(env):
    env.turns.append([("content", "안녕! "), ("message", _msg("안녕!"))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis(), "req_id": "r-7"})
    assert ws.frames("chat_segment")[0]["req_id"] == "r-7"
    assert ws.frames("chat_end")[0]["req_id"] == "r-7"


def test_cancel_during_prepare_skips_llm_jarvis(env, monkeypatch):
    """스펙 §4-2 — 도구 컨텍스트 준비 중 취소 → LLM 스크립트 미소비, superseded 프레임."""
    def fetch_and_cancel(db, tok, ctx, **kw):
        assert stream_sessions.cancel("c1") is True
        return ([], "")

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fetch_and_cancel)
    env.turns.append([("content", "나오면 안 됨. "), ("message", _msg("나오면 안 됨."))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis(), "req_id": "r-9"})
    assert not ws.frames("chat_segment")
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 0 and end["error"] == "superseded" and end["req_id"] == "r-9"
    assert env.turns                     # LLM 스크립트가 소비되지 않았다
    assert not env.logged


def test_preempted_superseded_frame_carries_req_id(env):
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    ws = FakeWebSocket()

    async def preempt():
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis(), "req_id": "r-10"}, during=preempt)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "superseded" and end["req_id"] == "r-10"


def test_server_tool_returns_cancelled_promptly(monkeypatch):
    """스펙 §4-2 S5 — 실행 중인 서버 도구는 cancel_ev 세트 후 폴링 주기 안에 cancelled로 돌아온다."""
    gate = threading.Event()
    monkeypatch.setattr(chat.jarvis_turn.jarvis_tools, "category_allowed", lambda name, j: True)
    monkeypatch.setattr(chat.jarvis_turn, "_execute_server_tool",
                        lambda n, a, c: (gate.wait(5), (True, "late"))[1])
    monkeypatch.setattr(chat.jarvis_turn, "_SERVER_TOOL_POLL_SEC", 0.02)
    ws = FakeWebSocket()
    cancel = threading.Event()
    call = SimpleNamespace(name="web_search", args={"query": "x"})

    async def go():
        task = asyncio.create_task(chat.jarvis_turn._run_server_tool(ws, call, {}, 5.0, {}, cancel_ev=cancel))
        await asyncio.sleep(0.05)
        cancel.set()
        t0 = asyncio.get_running_loop().time()
        res = await task
        assert res == {"ok": False, "error": "cancelled"}
        assert asyncio.get_running_loop().time() - t0 < 0.5
        gate.set()                      # 워커 스레드를 풀어 asyncio.run의 executor 종료가 막히지 않게

    asyncio.run(go())
    assert ws.frames("status") and ws.frames("status")[0]["stage"] == "tool_running"


def test_server_tool_normal_and_timeout(monkeypatch):
    monkeypatch.setattr(chat.jarvis_turn.jarvis_tools, "category_allowed", lambda name, j: True)
    monkeypatch.setattr(chat.jarvis_turn, "_SERVER_TOOL_POLL_SEC", 0.02)
    call = SimpleNamespace(name="web_search", args={"query": "x"})

    monkeypatch.setattr(chat.jarvis_turn, "_execute_server_tool", lambda n, a, c: (True, "결과"))
    assert asyncio.run(chat.jarvis_turn._run_server_tool(FakeWebSocket(), call, {}, 1.0, {})) == {"ok": True, "output": "결과"}

    monkeypatch.setattr(chat.jarvis_turn, "_execute_server_tool", lambda n, a, c: (False, "fetch_failed"))
    assert asyncio.run(chat.jarvis_turn._run_server_tool(FakeWebSocket(), call, {}, 1.0, {})) == {"ok": False, "error": "fetch_failed"}

    gate = threading.Event()
    monkeypatch.setattr(chat.jarvis_turn, "_execute_server_tool", lambda n, a, c: (gate.wait(5), (True, "late"))[1])

    async def slow():
        res = await chat.jarvis_turn._run_server_tool(FakeWebSocket(), call, {}, 0.1, {})
        gate.set()
        return res

    assert asyncio.run(slow()) == {"ok": False, "error": "timeout"}


# ── 컨텍스트 가드 배선 (스펙 2026-09-07 §2-5) ─────────────────────────────

def test_guard_runs_before_every_llm_call_and_drops_history(env, monkeypatch):
    """도구 왕복 1회 = LLM 호출 2회 → 가드 2회(측정 3회). 두 번째 측정만 초과시키면 두 번째 호출의
    messages에서 가장 오래된 히스토리 쌍이 빠지고, 측정값이 stream_jarvis_turn에 전달된다."""
    # 쌍당 ≈ 80 휴리스틱 토큰 — 초과분(10×1.3)이 한 쌍 안에서 해소되게 길이를 준다
    hist = [{"role": "user", "content": "옛날 질문" * 25}, {"role": "assistant", "content": "옛날 답" * 25},
            {"role": "user", "content": "최근 질문" * 25}, {"role": "assistant", "content": "최근 답" * 25}]
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: (list(hist), ""))
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda text, logs, *a, **k: [{"role": "system", "content": "sys"}, *logs,
                                                     {"role": "user", "content": text}])
    measurements = iter([1000, 7690, 1000])   # 2차: 한도 8192-512=7680 초과 10       # 1차 이내, 2차 초과→드롭→재측정 이내
    measured_seen = []
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens",
                        lambda msgs, tools, think: measured_seen.append(len(msgs)) or next(measurements))
    env.turns.append([("message", _msg("", [("get_volume", {})]))])
    env.turns.append([("content", "볼륨은 30이에요."), ("message", _msg("볼륨은 30이에요."))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "30"})

    _run(ws, {"text": "볼륨 알려줘", "jarvis": _jarvis()}, during=resolve)
    assert len(measured_seen) == 3
    first, second = env.seen[0][0], env.seen[1][0]
    assert any(m["content"].startswith("옛날 질문") for m in first)
    assert not any(m["content"].startswith("옛날 질문") for m in second)
    assert any(m["content"].startswith("최근 질문") for m in second)
    assert env.measured == [1000, 1000]


def test_first_guard_call_reflects_into_view_pin_and_view_key_follows_tools(env, monkeypatch):
    """보고서 P1: 턴의 첫 LLM 호출 가드만 fetch_chat_context가 채운 view_info를 받는다(떨군 몫을 뷰 시작점에 반영).
    도구 결과가 붙은 뒤의 호출은 반영하지 않는다. view_key는 도구 구성 서명 — 같은 설정이면 같고 카테고리가 바뀌면 다르다."""
    fetched, guarded = [], []

    def fake_fetch(db, tok, ctx, **kw):
        fetched.append(kw)
        kw["view_info"].update(key="k", ids=[1], sizes=[5])
        return [], ""

    def spy_fit(messages, history, **kw):
        guarded.append(kw.get("view_info"))
        return list(messages), history, None

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "fit_messages_to_context", spy_fit)
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "열었어요!"), ("message", _msg("열었어요!"))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)
    first = guarded[0]
    assert {k: first[k] for k in ("key", "ids", "sizes")} == {"key": "k", "ids": [1], "sizes": [5]}
    assert callable(first["rebuild_system"]) and guarded[1:] == [None]

    env.turns.append([("content", "네."), ("message", _msg("네."))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    env.turns.append([("content", "네."), ("message", _msg("네."))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis(allow_media=False)})
    keys = [kw["view_key"] for kw in fetched]
    assert keys[0] and keys[0] == keys[1] != keys[2]


def test_view_info_can_rebuild_the_system_with_the_same_builder(env, monkeypatch):
    """가드가 시작점을 옮겨 기억 블록이 바뀌면 같은 턴 system을 다시 만들 수 있게, view_info에 같은 빌더로 system만 다시
    만드는 함수(rebuild_system)를 싣는다 — 다음 턴 프롬프트의 system과 바이트 단위로 같아야 한다."""
    seen = {}

    def fake_fetch(db, tok, ctx, **kw):
        kw["view_info"].update(key="k", ids=[1], sizes=[5], memory_block="OLD")
        return [], "OLD"

    def spy_fit(messages, history, **kw):
        info = kw.get("view_info")
        if info is not None:
            seen["now"] = messages[0]["content"]
            seen["rebuilt"] = info["rebuild_system"]("NEW")
        return list(messages), history, None

    def builder(text, logs, emotion, has_image=False, memory_block="", activity_block="", image_lookup=False):
        return [{"role": "system", "content": "sys|" + memory_block}, *logs, {"role": "user", "content": text}]

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "fit_messages_to_context", spy_fit)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages", builder)
    env.turns.append([("content", "네."), ("message", _msg("네."))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    assert seen == {"now": "sys|OLD", "rebuilt": "sys|NEW"}


def test_guard_passes_view_reserve_to_fetch_chat_context(env, monkeypatch):
    """_prepare_tool_context는 CONTEXT 원값 + view_reserve_tokens(tools 추정)를 넘긴다(스펙 §3-3)."""
    seen = {}

    def fake_fetch(db, tok, ctx, **kw):
        seen.update(ctx=ctx, **kw)
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    env.turns.append([("content", "안녕!"), ("message", _msg("안녕!"))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert seen["ctx"] == 8192 and seen["view_reserve_tokens"] > 0


# ── LLM 로그 창에 최종 답변 한 줄 (🔹 마커 → output_pipeline이 llm 채널로 분류) ─────────

def test_jarvis_stream_prints_final_reply_line_for_llm_log(env, capsys):
    env.turns.append([("content", "안녕하세요! "), ("content", "반가워요."), ("message", _msg("안녕하세요! 반가워요."))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis()})
    out = capsys.readouterr().out
    assert "🔹 LLM 응답: 안녕하세요! 반가워요." in out


def test_jarvis_stream_marks_cancelled_reply_in_llm_log(env, capsys):
    gate = threading.Event()
    env.turns.append([("content", "첫 문장이에요. "), ("gate", gate), ("content", "안 나올 문장."),
                      ("message", _msg("첫 문장이에요. 안 나올 문장."))])
    ws = FakeWebSocket()

    async def cancel_midway():
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        assert stream_sessions.cancel("c1") is True
        gate.set()

    _run(ws, {"text": "hi", "jarvis": _jarvis()}, during=cancel_midway)
    out = capsys.readouterr().out
    assert "🔹 LLM 응답[중단됨]: 첫 문장이에요." in out


# ── 도구 왕복 저장(스펙 2026-09-24 jarvis-history-replay §3) — 스트리밍판 ───────────────────

def test_stream_records_tool_turn_with_model_final_only(env):
    """로그 원문은 종전대로 '서버 한마디 + 본문 + [도구] 줄'이지만, toolTurn의 final은 마지막 LLM 호출이 낸
    본문만이다 — 서버가 대신 낸 한마디를 모델 발화로 되살리면 그 형식을 흉내 낸다(실측 §2)."""
    import Core.memory.tool_turn as tt
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "notepad"})]))])   # 한마디 없음 → 서버 보충
    env.turns.append([("content", "메모장 켰어요! "), ("message", _msg("메모장 켰어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req.get("say")                      # 서버 default_say가 tool_request에 실린다
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "done"})

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, during=resolve_tool)
    logged = env.logged[0][1]
    assert "메모장 켰어요!" in logged and "[도구]" in logged
    data = tt.deserialize_tool_turn(env.tool_turns[0])
    assert [m["role"] for m in data["messages"]] == ["assistant", "tool"]
    assert data["messages"][0]["content"] == ""                # 모델이 낸 한마디만(없으면 빈 문자열)
    assert data["final"] == "메모장 켰어요!"


def test_stream_records_model_say_as_call_content_and_final_separately(env):
    import Core.memory.tool_turn as tt
    env.turns.append([("content", "메모장을 열게요. "),
                      ("message", _msg("메모장을 열게요. ", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "메모장을 열었어요! "), ("message", _msg("메모장을 열었어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)
    data = tt.deserialize_tool_turn(env.tool_turns[0])
    assert data["messages"][0]["content"] == "메모장을 열게요."
    assert data["final"] == "메모장을 열었어요!"


def test_stream_without_tools_records_no_tool_turn(env):
    env.turns.append([("content", "안녕!"), ("message", _msg("안녕!"))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    assert env.tool_turns == [None]


def test_stream_tool_requests_carry_client_req_id_and_sequence(env):
    """보안 S14 — 스트리밍 자비스 턴에서 서버가 먼저 문장을 보낸 뒤 부르는 도구도 그 턴을 연 클라 req_id(서버 turn_id가
    아님)와 턴 안 순번을 싣는다. 진행 신호(status tool_running)도 같은 req_id."""
    env.turns.append([("content", "열게요. "),
                      ("message", _msg("열게요. ", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "계산기"})]))])
    env.turns.append([("content", "다 열었어요! "), ("message", _msg("다 열었어요! "))])
    ws = FakeWebSocket()

    async def resolve_tools():
        for _ in range(2):
            req = await ws.next_request()
            tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "둘 다 열어줘", "jarvis": _jarvis(), "req_id": "r-77"}, during=resolve_tools)
    reqs = ws.frames("tool_request")
    assert [(r["req_id"], r["seq"]) for r in reqs] == [("r-77", 0), ("r-77", 1)]
    turn_id = ws.frames("chat_segment")[0]["turn_id"]
    assert all(r["req_id"] != turn_id for r in reqs)
    running = [f for f in ws.sent if f.get("op") == "status" and f.get("stage") == "tool_running"]
    assert running and all(f.get("req_id") == "r-77" for f in running)


def test_quiet_mode_skips_synthesis_in_jarvis_stream(env, monkeypatch):
    """조용한 모드(보고서 F10) — 자비스 스트리밍 턴도 tts:false면 문장만 보내고 합성하지 않는다."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("seg.wav", "http://x/seg.wav"))
    env.turns.append([("content", "메모장을 열게요. "), ("message", _msg("메모장을 열게요."))])
    ws = FakeWebSocket()
    _run(ws, {"text": "메모장", "jarvis": _jarvis(), "tts": False})
    seg = ws.frames("chat_segment")[0]
    assert seg["text"] == "메모장을 열게요." and seg["audio_filename"] == "" and seg["tts_enabled"] is False
    assert tts == []
    env.turns.append([("content", "다시 열게요. "), ("message", _msg("다시 열게요."))])
    _run(FakeWebSocket(), {"text": "메모장", "jarvis": _jarvis()})
    assert tts == ["다시 열게요."]                     # 필드가 없으면 지금처럼 합성



# ── 허위 완료 가드(묶음 S12) ─────────────────────────────────────────────────────

def _kw_stream(monkeypatch, env):
    """호출마다 추가 키워드(temperature·tool_choice)를 기록하는 LLM 대역 — 스크립트는 env.turns를 쓴다."""
    seen_kw = []

    def fake(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False, cancel=None,
             measured_prompt_tokens=None, **kw):
        seen_kw.append(kw)
        for item in env.turns.pop(0):
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake)
    return seen_kw


def test_guard_discards_a_false_done_and_retries_with_tools_forced(env, monkeypatch):
    """요청인데 첫 답이 도구 없이 "맞춰놨어요"면 말로 내보내지 않고 버린 뒤 tool_choice=required로 한 번 다시 부른다."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 60초 타이머 맞춰놨어요! "), ("message", _msg("네, 60초 타이머 맞춰놨어요! "))])
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 60})]))])
    env.turns.append([("content", "60초 타이머 맞췄어요! "), ("message", _msg("60초 타이머 맞췄어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req["name"] == "set_timer"
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 60초 맞춰줘", "jarvis": _jarvis()}, during=resolve_tool)
    assert [x["text"] for x in ws.frames("chat_segment")] == ["60초 타이머 맞췄어요!"]
    assert "tool_choice" not in seen_kw[0] and seen_kw[1]["tool_choice"] == "required" and "tool_choice" not in seen_kw[2]
    assert "set_timer" in env.logged[0][1] and env.tool_turns[0]


def test_guard_marks_an_answer_that_is_still_false_after_the_retry(env, monkeypatch):
    """다시 불러도 도구 없이 끝나면 재시도 답은 버리고(내보내지도 않는다 — G44) 첫 답 끝에 표시 문장을 붙인다 — 로그에는 한 줄 따로
    (프롬프트 뷰가 걷어낸다)."""
    from Core.jarvis import done_guard
    _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 60초 타이머 맞춰놨어요! "), ("message", _msg("네, 60초 타이머 맞춰놨어요! "))])
    env.turns.append([("content", "네, 맞춰놨어요! "), ("message", _msg("네, 맞춰놨어요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 60초 맞춰줘", "jarvis": _jarvis()})
    assert [x["text"] for x in ws.frames("chat_segment")] == ["네, 60초 타이머 맞춰놨어요!", done_guard.NOT_EXECUTED_NOTE]
    assert ws.frames("chat_end")[0]["llm_response"].endswith(done_guard.NOT_EXECUTED_NOTE)
    assert env.logged[0][1] == "네, 60초 타이머 맞춰놨어요!\n" + done_guard.NOT_EXECUTED_NOTE


def test_guard_leaves_plain_chat_and_honest_answers_alone(env, monkeypatch):
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "안녕하세요! "), ("message", _msg("안녕하세요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    env.turns.append([("content", "몇 초로 맞춰드릴까요? "), ("message", _msg("몇 초로 맞춰드릴까요? "))])
    ws2 = FakeWebSocket()
    _run(ws2, {"text": "타이머 맞춰줘", "jarvis": _jarvis()})
    assert len(seen_kw) == 2 and all("tool_choice" not in kw for kw in seen_kw)
    assert [x["text"] for x in ws2.frames("chat_segment")] == ["몇 초로 맞춰드릴까요?"]


def test_jarvis_temperature_reaches_jarvis_turns_but_not_plain_chat(env, monkeypatch):
    """자비스 턴 온도(server_config.LLM.JARVIS_TEMPERATURE)는 자비스 턴에만 싣는다 — 일반 채팅(web_only) 온도는 그대로."""
    seen_kw = _kw_stream(monkeypatch, env)
    monkeypatch.setattr(server_config.LLM, "JARVIS_TEMPERATURE", 0.4, raising=False)
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    env.turns.append([("content", "네. "), ("message", _msg("네. "))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    env.turns.append([("content", "네. "), ("message", _msg("네. "))])
    _run(FakeWebSocket(), {"text": "안녕"})
    assert seen_kw[0].get("temperature") == 0.4 and "temperature" not in seen_kw[1]



def test_guard_rejects_a_forced_call_outside_the_requested_category(env, monkeypatch):
    """강제 재시도가 요청과 무관한 도구(turn_off_display)를 부르면 실행하지 않고 처음 답을 그대로 내보낸다(검토 중요 1)."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 60초 타이머 맞춰놨어요! "), ("message", _msg("네, 60초 타이머 맞춰놨어요! "))])
    env.turns.append([("message", _msg("", [("turn_off_display", {})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 60초 맞춰줘", "jarvis": _jarvis()})
    assert ws.frames("tool_request") == [] and seen_kw[1]["tool_choice"] == "required"
    # 묶음 S13: 첫 답으로 되돌릴 때 꼬리를 붙인다(첫 답이 완료를 말했지만 실행된 것은 없다)
    from Core.jarvis import done_guard
    assert [x["text"] for x in ws.frames("chat_segment")] == ["네, 60초 타이머 맞춰놨어요!", done_guard.NOT_EXECUTED_NOTE]
    assert env.logged[0][1] == "네, 60초 타이머 맞춰놨어요!\n" + done_guard.NOT_EXECUTED_NOTE
    assert env.tool_turns == [None]



# ── 묶음 S13: 도구 단위 수용 · 기기 거절 · 도구 뒤 2차 검사 ─────────────────────────────────────────────────────
from Core.jarvis import CATEGORIES as _CATS                       # noqa: E402
from Core.jarvis import done_guard as _dg                         # noqa: E402
import Core.memory.tool_turn as _codec                            # noqa: E402

_GLASS_CLIENT = ["set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer", "notify",
                 "get_datetime", "media_control", "get_now_playing", "set_volume", "get_volume", "set_mute", "set_brightness"]


def _glass(**over):
    """안경 chat의 jarvis — 5개 카테고리 허용 + supported_tools(안경이 실제로 실행하는 클라 도구)."""
    return _jarvis(**{f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in _CATS if c != "memory"},
                   supported_tools=_GLASS_CLIENT, **over)


def _texts(ws):
    return [x["text"] for x in ws.frames("chat_segment")]


def test_forced_call_of_a_lookup_only_is_rejected_for_a_set_request(env, monkeypatch):
    """"타이머 맞춰줘"의 강제 재시도에 list_timers만 오면 행동은 일어나지 않는다 — 실행하지 않고 첫 답 + 꼬리."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 30초 타이머 맞춰놨어요! "), ("message", _msg("네, 30초 타이머 맞춰놨어요! "))])
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()})
    assert ws.frames("tool_request") == [] and seen_kw[1]["tool_choice"] == "required"
    assert _texts(ws) == ["네, 30초 타이머 맞춰놨어요!", _dg.NOT_EXECUTED_NOTE]


def test_device_without_the_target_tool_answers_with_a_device_refusal(env, monkeypatch):
    """안경(supported_tools)에 대상 도구가 하나도 없는 요청 — 도구를 강제하지 않고(엉뚱한 실행 금지) 거짓 완료를 기기 거절 답으로."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "다크 모드 켰어요! "), ("message", _msg("다크 모드 켰어요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 켜줘", "jarvis": _glass()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == []
    assert _texts(ws) == [_dg.device_refusal("다크 모드 켜줘")]
    assert env.logged[0][1] == _dg.device_refusal("다크 모드 켜줘")


def test_device_without_the_target_tool_keeps_a_correct_refusal(env, monkeypatch):
    seen_kw = _kw_stream(monkeypatch, env)
    reply = "이 기기에서는 화면을 끌 수 없어요. PC에서 말씀하시면 돼요!"
    env.turns.append([("content", reply + " "), ("message", _msg(reply))])
    ws = FakeWebSocket()
    _run(ws, {"text": "화면 꺼줘", "jarvis": _glass()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == []
    assert " ".join(_texts(ws)) == reply


def test_post_tool_check_marks_a_done_claim_after_only_a_lookup(env, monkeypatch):
    """도구가 돈 뒤 — 행동 요청에 조회 도구만 돌고 마무리 답이 완료를 말하면 꼬리(재시도 없음). toolTurn 마무리 본문엔 꼬리를 넣지 않는다."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    env.turns.append([("content", "30초 타이머 맞춰놨어요! "), ("message", _msg("30초 타이머 맞춰놨어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "타이머 없음"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    assert len(seen_kw) == 2 and all("tool_choice" not in kw for kw in seen_kw)
    assert _texts(ws)[-2:] == ["30초 타이머 맞춰놨어요!", _dg.NOT_EXECUTED_NOTE]
    assert env.logged[0][1].splitlines()[:2] == ["30초 타이머 맞춰놨어요!", _dg.NOT_EXECUTED_NOTE]
    assert _codec.deserialize_tool_turn(env.tool_turns[0])["final"] == "30초 타이머 맞춰놨어요!"


def test_post_tool_check_leaves_a_real_action_alone(env, monkeypatch):
    _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", "30초 타이머 맞춰놨어요! "), ("message", _msg("30초 타이머 맞춰놨어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "타이머 30초"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    assert _dg.NOT_EXECUTED_NOTE not in _texts(ws)



def test_jarvis_temperature_defaults_to_0_7_for_jarvis_turns_only(env, monkeypatch):
    """자비스 턴 온도 기본값 0.7(묶음 S13 G33 — 기동 온도(관리 UI 값)와 따로 도구 턴만). 일반 채팅(web_only) 턴에는 싣지 않는다."""
    seen_kw = _kw_stream(monkeypatch, env)
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    assert server_config.LLM.JARVIS_TEMPERATURE == 0.7
    env.turns.append([("content", "네. "), ("message", _msg("네. "))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    env.turns.append([("content", "네. "), ("message", _msg("네. "))])
    _run(FakeWebSocket(), {"text": "안녕"})
    assert seen_kw[0].get("temperature") == 0.7 and "temperature" not in seen_kw[1]
    monkeypatch.setattr(server_config.LLM, "JARVIS_TEMPERATURE", None)     # 설정으로 끌 수 있다(기동 온도 그대로)
    env.turns.append([("content", "네. "), ("message", _msg("네. "))])
    _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis()})
    assert "temperature" not in seen_kw[2]



# ── 묶음 S13 후속: 첫 문장 판정 보류 · 마무리 답이 비었을 때 ─────────────────────────────────────────────────────

def test_long_false_completion_after_a_harmless_first_sentence_gets_the_note(env, monkeypatch):
    """첫 문장은 멀쩡해 바로 내보냈는데 뒤에서 도구 없이 "맞춰놨어요"라고 한 긴 답(D sim1) — 다시 부르지 않고(이미 말로 나감) 꼬리."""
    seen_kw = _kw_stream(monkeypatch, env)
    long = ("알겠어요! 오늘도 열심히 하시네요. 라면 끓이시는 거죠? 물 양 잘 맞추시고 면은 꼬들하게 드시는 게 최고예요. "
            "계란도 하나 넣으시면 더 맛있어요. 30초 타이머 맞춰놨어요!")
    env.turns.append([("content", long), ("message", _msg(long))])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()})
    assert len(seen_kw) == 1 and _texts(ws)[-1] == _dg.NOT_EXECUTED_NOTE
    assert _texts(ws)[0] == "알겠어요!"


def test_first_sentence_claim_is_retried_however_long_the_rest_is(env, monkeypatch):
    """첫 문장이 완료 주장이면 뒤가 아무리 길어도 끝까지 붙잡았다가 버리고 다시 부른다(옛 80자 상한이 놓치던 꼴)."""
    seen_kw = _kw_stream(monkeypatch, env)
    long = ("네, 30초 타이머 맞춰놨어요! 그동안 라면 물 올려 두시고, 불기 전에 꼭 드셔야 해요. 계란도 하나 넣으시면 더 맛있고요, "
            "파도 송송 썰어 넣으면 국물이 시원해져요. 다 되면 띠링 하고 알려드릴게요!")
    assert len(long) > 80
    env.turns.append([("content", long), ("message", _msg(long))])
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", "30초 타이머 맞췄어요! "), ("message", _msg("30초 타이머 맞췄어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    assert seen_kw[1]["tool_choice"] == "required" and _texts(ws) == ["30초 타이머 맞췄어요!"]


def test_empty_final_after_a_denied_client_tool_reports_the_failure(env, monkeypatch):
    _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("message", _msg(""))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "denied_by_user"})

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, during=resolve)
    assert _texts(ws) == ["요청하신 작업을 하지 못했어요. 확인 창에서 취소됐어요."]


def test_device_wrong_mode_refusal_in_the_second_sentence_is_still_replaced(env, monkeypatch):
    """안경에서 첫 문장은 거절("지금 모드에서는 … 수가 없어요")이고 둘째 문장이 "자비스 모드를 켜 주시면"인 틀린 거절 — 기기가 못 하는
    턴의 거절 첫 문장은 답 끝까지 붙잡아 답 전체로 가린다(첫 문장만으로는 맞는 거절과 구별이 안 된다, 묶음 S13 후속)."""
    seen_kw = _kw_stream(monkeypatch, env)
    reply = "지금 모드에서는 제가 직접 할 수가 없어요. 자비스 모드를 켜 주시면 해 드릴 수 있어요."
    env.turns.append([("content", reply + " "), ("message", _msg(reply))])
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 켜줘", "jarvis": _glass()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == []
    assert _texts(ws) == [_dg.device_refusal("다크 모드 켜줘")]



# ── 리뷰 S13 반영: notify·영문 사이트 강제 재시도 · 기기 막힘 턴의 강제 아닌 첫 호출 ─────────────────────────────────────

def test_forced_notify_for_a_timer_request_is_not_run(env, monkeypatch):
    """"타이머 30초 맞춰줘"의 강제 재시도가 notify만 부르면 실행하지 않고 첫 답 + 꼬리(리뷰 S13 중요 1)."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "30초 타이머 맞춰놨어요! "), ("message", _msg("30초 타이머 맞춰놨어요! "))])
    env.turns.append([("message", _msg("", [("notify", {"text": "30초 타이머"})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()})
    assert ws.frames("tool_request") == [] and seen_kw[1]["tool_choice"] == "required"
    assert _texts(ws) == ["30초 타이머 맞춰놨어요!", _dg.NOT_EXECUTED_NOTE]


def test_forced_open_site_runs_for_a_latin_site_name(env, monkeypatch):
    """"YouTube 켜줘"의 강제 재시도가 부른 open_site는 요청 대상이다(리뷰 S13 사소 2)."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "유튜브 켰어요! "), ("message", _msg("유튜브 켰어요! "))])
    env.turns.append([("message", _msg("", [("open_site", {"alias": "youtube"})]))])
    env.turns.append([("content", "유튜브 열었어요! "), ("message", _msg("유튜브 열었어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "opened"})

    _run(ws, {"text": "YouTube 켜줘", "jarvis": _jarvis()}, during=resolve)
    assert seen_kw[1]["tool_choice"] == "required" and [f["name"] for f in ws.frames("tool_request")] == ["open_site"]
    assert _texts(ws) == ["유튜브 열었어요!"]


def test_blocked_device_does_not_run_an_unforced_wrong_tool(env, monkeypatch):
    """안경에 대상 도구가 없는 "다크 모드 켜줘"에 첫 호출(강제 아님)이 엉뚱한 지원 도구(set_mute)를 부르면 실행하지 않고 기기 거절 답
    (리뷰 S13 제안 9). 붙잡아 둔 한마디("켤게요")도 버린다."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "다크 모드 켤게요. "), ("message", _msg("다크 모드 켤게요. ", [("set_mute", {"on": True})]))])
    env.turns.append([("content", "다크 모드 켰어요! "), ("message", _msg("다크 모드 켰어요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 켜줘", "jarvis": _glass()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == []
    assert _texts(ws) == [_dg.device_refusal("다크 모드 켜줘")]
    assert env.logged[0][1].startswith(_dg.device_refusal("다크 모드 켜줘"))


def test_blocked_device_still_runs_server_calls_in_the_batch(env, monkeypatch):
    """같은 배치의 서버 실행 호출(web_search)은 그대로 돌고, 클라 도구만 막고 기기 거절 답으로 끝낸다."""
    ran = []
    monkeypatch.setattr(chat.jarvis_turn, "_execute_server_tool", lambda n, a, c: (ran.append(n), (True, "결과"))[1])
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("web_search", {"query": "다크 모드"}), ("set_mute", {"on": True})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "다크 모드 켜줘", "jarvis": _glass()})
    assert ran == ["web_search"] and ws.frames("tool_request") == [] and len(seen_kw) == 1
    assert _texts(ws)[-1] == _dg.device_refusal("다크 모드 켜줘")



# ── G41: 데이터 v2 재검사 — 복합 요청의 기기 안 부분 · 재시도 말의 대상 상속 ─────────────────────────────────────

def test_glass_mixed_request_runs_the_volume_part(env, monkeypatch):
    """안경의 "소리 줄이고 크롬 꺼줘" — 올바른 첫 호출 set_volume을 기기 막힘으로 막지 않는다(데이터 v2 v2-e-mixed-003/-008)."""
    _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("set_volume", {"level": 20})]))])
    env.turns.append([("content", "소리 줄였어요! 크롬은 이 기기에서 못 꺼요. "),
                      ("message", _msg("소리 줄였어요! 크롬은 이 기기에서 못 꺼요. "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "volume: 20%"})

    _run(ws, {"text": "소리 줄이고 크롬 꺼줘", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["set_volume"]


_REAL_FETCH = chat.memory.fetch_chat_context      # env가 가짜로 바꾸기 전의 실함수(모듈 import 시점)


def _log_rows(monkeypatch, *rows):
    """격리 DB(conftest)에 대화 쌍 (사용자, 답, toolTurn)을 넣고 실제 fetch_chat_context(기록 위생 포함)를 쓴다 — 가드가 보는 앞 발화가
    실제 경로를 거친다(G47 — 전에는 뷰를 쌍 꼴로 직접 넣어 위생도, 메시지 꼴 뷰라는 것도 거치지 않았다)."""
    db = DatabaseManager()
    try:
        for user, assistant, tool_turn in rows:
            db.insert_log(user, assistant, "neutral", tool_turn=tool_turn)
    finally:
        db.close()
    monkeypatch.setattr(chat.memory, "fetch_chat_context", _REAL_FETCH)


_BRIGHT_REFUSED = ("밝기 30으로 낮춰줘", "밝기 권한이 없어요. 설정에서 허용해 주세요.", None)


def test_bare_retry_inherits_the_request_from_the_log(env, monkeypatch):
    """"설정에서 허용했어. 다시 해 줘"의 첫 답이 도구 없이 "다시 낮췄어요!"면 — 기록의 가장 최근 요청("밝기 30으로 낮춰줘")을 이어
    무장했으니 다시 부르고, 강제 재시도의 set_brightness를 받는다(데이터 v2 v2-b-retry 꼴). 앞 턴은 도구 왕복 없는 평문 거절 쌍이라
    지금 목록에 set_brightness가 있으면 기록 위생이 뷰에서 뺀다 — 가드는 뷰가 아니라 정리 전 DB 기록에서 잇는다(G47, 실제 경로)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "다시 낮췄어요! "), ("message", _msg("다시 낮췄어요! "))])
    env.turns.append([("message", _msg("", [("set_brightness", {"level": 30})]))])
    env.turns.append([("content", "밝기 30으로 낮췄어요! "), ("message", _msg("밝기 30으로 낮췄어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "brightness: 30%"})

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()}, during=resolve)
    assert seen_kw[1]["tool_choice"] == "required" and [f["name"] for f in ws.frames("tool_request")] == ["set_brightness"]
    assert _texts(ws) == ["밝기 30으로 낮췄어요!"]


def test_blocked_device_runs_the_triggered_call_and_refuses_the_rest(env, monkeypatch):
    """기기 막힘 턴에서 같은 배치의 트리거 있는 호출(set_volume ← 소리)은 실행하고, 트리거 없는 호출(set_brightness)만 클라 왕복 없이
    tool_not_available로 되돌린다(G41)."""
    _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("set_volume", {"level": 20}), ("set_brightness", {"level": 0})]))])
    env.turns.append([("content", "소리 줄였어요! "), ("message", _msg("소리 줄였어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "volume: 20%"})

    _run(ws, {"text": "크롬 꺼줘, 소리 때문에 시끄러워", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["set_volume"]
    assert _texts(ws)[-1] == "소리 줄였어요!"



# ── G43: 말 되풀이 요청이 앞 타이머 요청을 잇지 않는다(타이머 중복) ─────────────────────────────────────────────────

def _timer_row():
    """앞 턴: 타이머 30초를 실제로 맞춘 왕복 (사용자, 답, toolTurn) — _log_rows로 격리 DB에 넣는다(G47)."""
    turn = [{"role": "assistant", "content": "", "tool_calls": [{"id": "c9", "type": "function", "function": {
        "name": "set_timer", "arguments": json.dumps({"seconds": 30})}}]},
        {"role": "tool", "tool_call_id": "c9", "content": json.dumps({"ok": True, "output": "타이머 30초"}, ensure_ascii=False)}]
    return "타이머 30초 맞춰줘", "30초 타이머 맞췄어요!", _codec.serialize_tool_turn(turn, "30초 타이머 맞췄어요!")


@pytest.mark.parametrize("text", ["한 번 더 말해줘", "응? 다시 한 번만 말해줘", "다시 해 줘"])
def test_restating_the_earlier_timer_does_not_set_it_again(env, monkeypatch, text):
    """앞 턴에 타이머를 맞춘 뒤 "한 번 더 말해줘"(말 되풀이)·"다시 해 줘"에 "맞춰 뒀다고 했어요!"라고 답하면 다시 부르지 않는다 —
    전에는 앞 요청을 이어 무장해 강제 재시도로 set_timer를 또 실행했다(리뷰 재확인, PC·안경 실제 턴 재현)."""
    _log_rows(monkeypatch, _timer_row())
    seen_kw = _kw_stream(monkeypatch, env)
    reply = "30초 타이머 맞춰 뒀다고 했어요!"
    env.turns.append([("content", reply + " "), ("message", _msg(reply))])
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])     # 강제 재시도가 부를 것(소비되면 안 된다)
    ws = FakeWebSocket()
    _run(ws, {"text": text, "jarvis": _jarvis()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == [] and _texts(ws) == [reply]


def test_restating_the_earlier_timer_on_the_glasses_does_not_set_it_again(env, monkeypatch):
    """같은 꼴을 안경 프로필(supported_tools)에서도 — "응? 다시 한 번만 말해줘"는 앞 타이머 요청을 잇지 않는다."""
    _log_rows(monkeypatch, _timer_row())
    seen_kw = _kw_stream(monkeypatch, env)
    reply = "30초 타이머 맞춰 뒀다고 했어요!"
    env.turns.append([("content", reply + " "), ("message", _msg(reply))])
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "응? 다시 한 번만 말해줘", "jarvis": _glass()})
    assert len(seen_kw) == 1 and ws.frames("tool_request") == [] and _texts(ws) == [reply]



# ── G44: 강제 재시도가 도구 없이 같은 말을 되풀이하면(실서버 실측) — 상한·내보내지 않기·반복 조기 중단·첫 답 + 꼬리 ─────────────────

def test_forced_retry_without_a_tool_is_capped_and_never_spoken(env, monkeypatch):
    """tool_choice=required에서 모델이 도구를 안 부르면 컨텍스트 한도까지 같은 말을 되풀이했다(실서버 4건, 585~4,188토큰·12~80초,
    전부 스트리밍으로 나감). 강제 재시도에는 생성 상한을 걸고, 툴콜이 나올 때까지 내보내지 않으며, 같은 문장이 세 번이면 일찍 끊고,
    재시도 결과는 버리고 첫 답 + 꼬리로 끝낸다(G44)."""
    import time as _time
    seen_kw, pulled = [], []

    def fake(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False, cancel=None,
             measured_prompt_tokens=None, **kw):
        seen_kw.append(kw)
        if len(seen_kw) == 1:
            yield ("content", "다크 모드 껐어요! ")
            yield ("message", _msg("다크 모드 껐어요! "))
            return
        for i in range(500):
            pulled.append(i)
            _time.sleep(0.01)                  # 생성 속도 흉내 — 끊지 않으면 5초
            yield ("content", "다크 모드 껐어요! 이제 눈이 편하실 거예요. ")
        yield ("message", _msg("다크 모드 껐어요! " * 500))

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake)
    ws = FakeWebSocket()
    t0 = _time.perf_counter()
    _run(ws, {"text": "다크 모드 꺼줘", "jarvis": _jarvis()})
    elapsed = _time.perf_counter() - t0
    assert seen_kw[1]["tool_choice"] == "required"
    assert seen_kw[1]["max_response_tokens"] == server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS
    assert _texts(ws) == ["다크 모드 껐어요!", _dg.NOT_EXECUTED_NOTE]
    assert len(pulled) < 30 and elapsed < 3.0


def test_forced_retry_releases_its_say_once_the_tool_call_comes(env, monkeypatch):
    """강제 재시도가 한마디와 함께 툴콜을 내면 그때 한마디를 내보내고 도구를 돌린다(버퍼는 툴콜이 나올 때까지만)."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 30초 타이머 맞춰놨어요! "), ("message", _msg("네, 30초 타이머 맞춰놨어요! "))])
    env.turns.append([("content", "타이머 맞출게요. "), ("message", _msg("타이머 맞출게요. ", [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", "30초 타이머 맞췄어요! "), ("message", _msg("30초 타이머 맞췄어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    assert seen_kw[1]["tool_choice"] == "required" and [f["name"] for f in ws.frames("tool_request")] == ["set_timer"]
    assert _texts(ws) == ["타이머 맞출게요.", "30초 타이머 맞췄어요!"]


def test_forced_retry_cap_is_for_the_local_server_only(monkeypatch):
    """생성 상한은 로컬 llama-server의 강제 재시도에만 — API 모드는 도구 강제를 어댑터가 자체로 처리하고(any·auto+지시), 생각 블록이
    응답 한도를 함께 쓰는 모델이 많아 160토큰이면 툴콜까지 못 갈 수 있다(G44). 재시도 결과를 툴콜 전까지 내보내지 않는 것은 두 모드 같다."""
    ctx = SimpleNamespace(web_only=False)
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    assert chat.jarvis_turn._llm_options(ctx, True)["max_response_tokens"] == server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS
    assert "max_response_tokens" not in chat.jarvis_turn._llm_options(ctx, False)
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    assert "max_response_tokens" not in chat.jarvis_turn._llm_options(ctx, True)



# ── G45: 생각 모드의 강제 재시도 상한 — 생각 토큰이 같은 한도를 쓴다 ─────────────────────────────────────────────

def test_forced_retry_cap_in_thinking_mode_adds_the_budget_or_lifts(monkeypatch):
    """생각 모드(use_think)면 생각 토큰이 같은 응답 한도를 써서 160토큰 안에 툴콜까지 못 간다 — 생각 예산 설정이 있으면 160 + 예산,
    없으면 상한을 풀고 반복 감지·RetryBuffer에 맡긴다(G45). 비생각 모드는 160 그대로."""
    ctx = SimpleNamespace(web_only=False)
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    cap = server_config.LLM.JARVIS_FORCED_RETRY_MAX_TOKENS
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", None, raising=False)
    assert chat.jarvis_turn._llm_options(ctx, True, use_think=False)["max_response_tokens"] == cap
    assert "max_response_tokens" not in chat.jarvis_turn._llm_options(ctx, True, use_think=True)
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", 512)
    assert chat.jarvis_turn._llm_options(ctx, True, use_think=True)["max_response_tokens"] == cap + 512


def test_thinking_mode_forced_retry_runs_a_tool_after_a_long_think(env, monkeypatch):
    """생각 모드 켬 — 강제 재시도가 오래 생각한 뒤 툴콜을 내면 실행한다(상한에 걸려 첫 답 + 꼬리로 끝나지 않는다)."""
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", None, raising=False)
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "네, 30초 타이머 맞춰놨어요! "), ("message", _msg("네, 30초 타이머 맞춰놨어요! "))])
    # 생각은 처리기가 걸러 내용으로 오지 않는다 — 긴 생각 뒤 툴콜만 온 꼴
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", "30초 타이머 맞췄어요! "), ("message", _msg("30초 타이머 맞췄어요! "))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis(), "think": True}, during=resolve)
    assert seen_kw[1]["tool_choice"] == "required" and "max_response_tokens" not in seen_kw[1]
    assert [f["name"] for f in ws.frames("tool_request")] == ["set_timer"] and _texts(ws) == ["30초 타이머 맞췄어요!"]


# ── G46: 비스트리밍 생각 모드의 강제 재시도 고정 상한 — 반복 감지가 없는 경로 ────────────────────────────────────────

def test_forced_retry_cap_without_streaming_in_thinking_mode_is_fixed(monkeypatch):
    """비스트리밍 생각 모드는 생각 예산 설정이 없어도 고정 상한 160 + 1,024(G46), 스트리밍은 G45 그대로(상한 해제)."""
    ctx = SimpleNamespace(web_only=False)
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", None, raising=False)
    opts = chat.jarvis_turn._llm_options
    assert opts(ctx, True, use_think=True, streaming=False)["max_response_tokens"] == 1184
    assert "max_response_tokens" not in opts(ctx, True, use_think=True, streaming=True)
    assert opts(ctx, True, use_think=False, streaming=False)["max_response_tokens"] == 160
    monkeypatch.setattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", 512)
    assert opts(ctx, True, use_think=True, streaming=False)["max_response_tokens"] == 672



# ── G47: 실서버 F 재측정 — 기록 위생이 뺀 거절 쌍의 요청 잇기 · 수용된 강제 재시도의 한마디 정화 ─────────────────────────────

_TIMER_REFUSED = ("타이머 30초 맞춰줘", "타이머 권한이 없어요. 설정에서 허용해 주세요.", None)   # 위생이 뷰에서 뺀다


def test_bare_retry_after_a_dropped_refusal_pair_marks_a_lookup_only_done_claim(env, monkeypatch):
    """실서버 F 5번 꼴: 앞 턴이 평문 거절 쌍(기록 위생이 뷰에서 뺀다)이어도 가드는 정리 전 기록에서 앞 요청을 잇는다(G47) — 이은 요청의
    대상 안 조회(타이머 요청의 list_timers)는 실행하고, 그 뒤 "다시 맞췄어요"면 도구 뒤 2차 검사가 꼬리를 붙인다. 대상 밖 조회(밝기
    요청의 list_timers)는 G49가 실행 전에 막는다."""
    _log_rows(monkeypatch, _TIMER_REFUSED)
    _kw_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    reply = "네, 지금 다시 맞췄어요. 이번엔 성공할 거예요!"
    env.turns.append([("content", reply + " "), ("message", _msg(reply))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "타이머 없음"})

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["list_timers"]
    assert _texts(ws) == ["네, 지금 다시 맞췄어요.", "이번엔 성공할 거예요!", _dg.NOT_EXECUTED_NOTE]


def test_accepted_forced_retry_say_is_cleaned_and_not_repeated(env, monkeypatch):
    """실서버 "계산기 켜줘"(11세그먼트): 수용된 강제 재시도의 한마디에 </think>·</invoke> 조각과 도구 실행 전 "실행했어요"가 나가고
    마무리 답이 같은 말을 또 했다 — 한마디는 태그를 걷고 완료 주장 문장을 버린 것만, 마무리 답의 되풀이 문장은 다시 내보내지 않는다(G47).
    도구 왕복 기록(toolTurn)의 한마디도 정화한 것이다."""
    seen_kw = _kw_stream(monkeypatch, env)
    first = "네, 멜리사님! 계산기 앱 실행했어요. 이제 바로 쓰시면 돼요!"
    env.turns.append([("content", first + " "), ("message", _msg(first))])
    say = "네, 멜리사님! 계산기 앱 실행했어요. 계산기 켤게요! 제가 꺼둘까요? </think> </invoke> "
    env.turns.append([("content", say), ("message", _msg(say, [("launch_app", {"name_or_path": "calc"})]))])
    final = "계산기 켤게요. 계산기 켜드렸어요. 근데 딴생각하지 말고 빨리 일 마무리해요."
    env.turns.append([("content", final + " "), ("message", _msg(final))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "launched"})

    _run(ws, {"text": "계산기 켜줘", "jarvis": _jarvis()}, during=resolve)
    req = ws.frames("tool_request")
    assert seen_kw[1]["tool_choice"] == "required" and [f["name"] for f in req] == ["launch_app"] and req[0]["say"] == ""
    assert _texts(ws) == ["계산기 켤게요!", "계산기 켜드렸어요.", "근데 딴생각하지 말고 빨리 일 마무리해요."]
    saved = _codec.deserialize_tool_turn(env.tool_turns[0])
    assert saved["messages"][0]["content"] == "계산기 켤게요!"
    assert saved["final"] == "계산기 켜드렸어요. 근데 딴생각하지 말고 빨리 일 마무리해요."


def test_accepted_forced_retry_with_only_a_done_claim_uses_the_default_say(env, monkeypatch):
    """정화하고 남는 한마디가 없으면 모델이 한마디를 안 낸 것과 같다 — tool_request say는 모델 원문("맞춰놨어요! </think>")이 아니라
    기본 문구(default_say)다(G47)."""
    seen_kw = _kw_stream(monkeypatch, env)
    env.turns.append([("content", "30초 타이머 맞춰놨어요! "), ("message", _msg("30초 타이머 맞춰놨어요!"))])
    say = "30초 타이머 맞춰놨어요! </think> "
    env.turns.append([("content", say), ("message", _msg(say, [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", "30초 타이머 맞췄어요! "), ("message", _msg("30초 타이머 맞췄어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    req = ws.frames("tool_request")
    assert seen_kw[1]["tool_choice"] == "required" and [f["name"] for f in req] == ["set_timer"]
    assert req[0]["say"] == chat.jarvis_turn.jarvis_tools.default_say("set_timer", "tc0")
    assert _texts(ws) == ["30초 타이머 맞췄어요!"]



# ── G48: 되풀이는 같은 문장만 · 마무리 답을 비우지 않는다 ─────────────────────────────────────────────────────────────

@pytest.mark.parametrize("final", ["알겠어요, 바로 확인해 드릴게요.", "알겠어요, 바로 해 드릴게요!"])
def test_final_answer_is_never_emptied_by_the_echo_check(env, monkeypatch, final):
    """한마디 "알겠어요, 바로 해 드릴게요." 뒤 마무리 답이 비슷한 다른 말이면 되풀이가 아니고, 같은 말이라도 마무리 답 전부면 그대로
    낸다 — G47 기준은 둘 다 지워 마무리가 비고 서버가 "요청하신 작업을 처리했어요."라고 대신 말했다(G48)."""
    _kw_stream(monkeypatch, env)
    env.turns.append([("content", "30초 타이머 맞춰놨어요! "), ("message", _msg("30초 타이머 맞춰놨어요!"))])
    say = "알겠어요, 바로 해 드릴게요. "
    env.turns.append([("content", say), ("message", _msg(say, [("set_timer", {"seconds": 30})]))])
    env.turns.append([("content", final + " "), ("message", _msg(final))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "타이머 30초 맞춰줘", "jarvis": _jarvis()}, during=resolve)
    assert _texts(ws) == ["알겠어요, 바로 해 드릴게요.", final]
    assert _codec.deserialize_tool_turn(env.tool_turns[0])["final"] == final



# ── G49: 이은 요청의 대상 밖 첫 호출은 실행하지 않고 강제 재시도 · 재시도에 이전 요청 안내 ───────────────────────────────

def _msgs_stream(monkeypatch, env):
    """호출마다 (추가 키워드, 마지막 user 메시지 본문, 메시지 role 순서)를 기록하는 LLM 대역 — 재시도 안내를 본다(G49)."""
    seen = []

    def fake(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False, cancel=None,
             measured_prompt_tokens=None, **kw):
        last_user = next((m.get("content") for m in reversed(messages) if m.get("role") == "user"), "")
        seen.append((kw, last_user, [m.get("role") for m in messages]))
        for item in env.turns.pop(0):
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake)
    return seen


def test_inherited_retry_off_target_call_is_not_run_and_retried_with_the_request_hint(env, monkeypatch):
    """실서버 최종 실측: 평문 거절 쌍 뒤 "설정에서 허용했어. 다시 해 줘" — 가드는 밝기 요청을 이어 무장했지만 모델은 앞 턴을 못 봐 강제가
    아닌 첫 호출로 list_timers를 불렀고 그대로 실행됐다(6/6). 이은 요청의 대상 밖 클라 도구만 부른 첫 호출은 실행하지 않고, 이번 사용자
    메시지의 [참고 정보]에 직전 요청을 알려 도구를 강제해 다시 부른다(G49). 안내는 기록에 남지 않는다."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen = _msgs_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    env.turns.append([("message", _msg("", [("set_brightness", {"level": 30})]))])
    env.turns.append([("content", "밝기 30으로 낮췄어요! "), ("message", _msg("밝기 30으로 낮췄어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "brightness: 30%"})

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()}, during=resolve)
    hint = _dg.RETRY_REQUEST_HINT.format(request="밝기 30으로 낮춰줘")
    assert [f["name"] for f in ws.frames("tool_request")] == ["set_brightness"]       # list_timers는 클라로 가지 않았다
    assert seen[1][0]["tool_choice"] == "required" and hint in seen[0][1] and seen[1][1].count(hint) == 1   # 첫 호출부터(G50)
    assert seen[1][2] == seen[0][2]                                                     # 중간 system 메시지를 끼우지 않는다
    assert _texts(ws) == ["밝기 30으로 낮췄어요!"]
    assert "직전 요청" not in (env.tool_turns[0] or "")


@pytest.mark.parametrize("first", ["", "다시 해 볼게요!"])
def test_inherited_retry_still_off_target_after_the_hint_is_not_run(env, monkeypatch, first):
    """안내를 받고도 또 대상 밖 도구면 실행하지 않고 첫 답 + 꼬리 — 첫 답이 비었으면 실패 보고(EMPTY_FINAL_FAILED, G49)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    _msgs_stream(monkeypatch, env)
    lead = [("content", first + " ")] if first else []
    env.turns.append(lead + [("message", _msg(first, [("list_timers", {})]))])
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()})
    assert ws.frames("tool_request") == []
    assert _texts(ws) == ([first, _dg.NOT_EXECUTED_NOTE] if first else [chat.jarvis_turn.jarvis_tools.EMPTY_FINAL_FAILED])


def test_request_hint_goes_into_the_reference_block_of_the_user_message():
    """로컬 Qwen 템플릿은 맨 앞이 아닌 system 메시지를 받지 않는다(raise_exception) — 안내는 이번 사용자 메시지의 [참고 정보]에 넣는다(G49)."""
    hint = "사용자의 직전 요청: '밝기 30으로 낮춰줘'."
    wrapped = "[참고 정보]\n현재 시간은 2026-10-03 12:00:00 입니다.\n\n[사용자 메시지]\n다시 해 줘"
    assert chat.jarvis_turn._with_request_hint(wrapped, hint) == (
        "[참고 정보]\n현재 시간은 2026-10-03 12:00:00 입니다.\n" + hint + "\n\n[사용자 메시지]\n다시 해 줘")
    assert chat.jarvis_turn._with_request_hint("다시 해 줘", hint) == "[참고 정보]\n" + hint + "\n\n[사용자 메시지]\n다시 해 줘"


def test_inherited_retry_checks_only_the_first_call(env, monkeypatch):
    """대상 검사는 강제가 아닌 첫 호출만이다 — 대상 안 조회(list_timers)를 실행한 뒤의 다른 호출은 종전대로 실행한다(G49)."""
    _log_rows(monkeypatch, _TIMER_REFUSED)
    seen = _msgs_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    env.turns.append([("message", _msg("", [("get_volume", {})]))])
    env.turns.append([("content", "타이머는 없고 볼륨은 50이에요. "), ("message", _msg("타이머는 없고 볼륨은 50이에요."))])
    ws = FakeWebSocket()

    async def resolve():
        for _ in range(2):
            req = await ws.next_request()
            tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "다시 해 줘", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["list_timers", "get_volume"]
    assert all(kw.get("tool_choice") != "required" for kw, _u, _r in seen)



# ── G50: 막연한 약속 · 첫 호출에도 직전 요청 안내 · 말 되풀이 요청은 클라 행동 도구를 실행하지 않는다 ────────────────────────

_REAL_BUILD = chat.jarvis_turn.llm_prompts.build_jarvis_chat_messages      # env가 가짜로 바꾸기 전의 실함수


def _bright_failed_row():
    """앞 턴: set_brightness를 불렀다가 권한 오류로 실패한 왕복 — 기록 위생이 뷰에 남긴다(앞 요청이 뷰에 있다)."""
    turn = [{"role": "assistant", "content": "", "tool_calls": [{"id": "c7", "type": "function", "function": {
        "name": "set_brightness", "arguments": json.dumps({"level": 30})}}]},
        {"role": "tool", "tool_call_id": "c7", "content": json.dumps({"ok": False, "error": "permission denied"})}]
    final = "밝기 권한이 없어요. 설정에서 허용해 주세요."
    return "밝기 30으로 낮춰줘", final, _codec.serialize_tool_turn(turn, final)


def test_inherited_retry_vague_promise_is_retried_with_the_tool(env, monkeypatch):
    """실서버 G49 실측 1/6: 이은 밝기 요청에 도구 없이 "네, 다시 시도해 볼게요!"로 끝났다 — 이은 요청이 있는 턴의 막연한 약속은 허위
    약속으로 보고 도구를 강제해 다시 부른다(G50)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED)
    seen = _msgs_stream(monkeypatch, env)
    env.turns.append([("content", "네, 다시 시도해 볼게요! "), ("message", _msg("네, 다시 시도해 볼게요!"))])
    env.turns.append([("message", _msg("", [("set_brightness", {"level": 30})]))])
    env.turns.append([("content", "밝기 30으로 낮췄어요! "), ("message", _msg("밝기 30으로 낮췄어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "brightness: 30%"})

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()}, during=resolve)
    assert seen[1][0]["tool_choice"] == "required" and [f["name"] for f in ws.frames("tool_request")] == ["set_brightness"]
    assert _texts(ws) == ["밝기 30으로 낮췄어요!"]


@pytest.mark.parametrize("seed,hinted", [("refused", True), ("failed_tool", False)])
def test_first_call_gets_the_request_hint_only_when_the_request_is_not_in_view(env, monkeypatch, seed, hinted):
    """실서버 G49 실측(되묻기 1/6): 이은 요청이 뷰에 없으면(평문 거절 쌍을 위생이 뺐다) 강제 재시도뿐 아니라 첫 호출의 [참고 정보]에도
    직전 요청을 알린다. 뷰에 있으면(실패한 도구 왕복은 남는다) 넣지 않는다. 바뀌는 것은 마지막 user 메시지뿐이라 앞 메시지(시스템·기록)
    접두는 그대로다(G50, 실제 프롬프트 조립)."""
    _log_rows(monkeypatch, _BRIGHT_REFUSED if seed == "refused" else _bright_failed_row())
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages", _REAL_BUILD)
    calls = []

    def fake(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False, cancel=None,
             measured_prompt_tokens=None, **kw):
        calls.append([dict(m) for m in messages])
        for item in env.turns.pop(0):
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake)
    env.turns.append([("message", _msg("", [("set_brightness", {"level": 30})]))])
    env.turns.append([("content", "밝기 30으로 낮췄어요! "), ("message", _msg("밝기 30으로 낮췄어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "brightness: 30%"})

    _run(ws, {"text": "설정에서 허용했어. 다시 해 줘", "jarvis": _glass()}, during=resolve)
    hint = _dg.RETRY_REQUEST_HINT.format(request="밝기 30으로 낮춰줘")
    first = calls[0]
    assert (hint in first[-1]["content"]) is hinted and first[-1]["content"].endswith("[사용자 메시지]\n설정에서 허용했어. 다시 해 줘")
    assert all(hint not in str(m.get("content")) for m in first[:-1]) and first[0]["role"] == "system"
    assert ("밝기 30으로 낮춰줘" in [m.get("content") for m in first if m["role"] == "user"]) is (not hinted)
    assert [f["name"] for f in ws.frames("tool_request")] == ["set_brightness"]


@pytest.mark.parametrize("profile", ["pc", "glass"])
@pytest.mark.parametrize("content", ["", "30초 타이머 다시 맞췄어요!"])
def test_speech_repeat_does_not_run_client_actions(env, monkeypatch, profile, content):
    """실서버 G49 실측: 앞 턴에 타이머를 맞춘 뒤 "한 번 더 말해줘"에 모델이 set_timer를 또 불렀다(3/21) — 말 되풀이 요청은 클라 행동 도구
    호출을 실행하지 않고 답 글만 낸다. 답 글이 없으면 직전 답을 그대로 되풀이한다(G50, PC·안경 공통)."""
    _log_rows(monkeypatch, _timer_row())
    seen = _msgs_stream(monkeypatch, env)
    lead = [("content", content + " ")] if content else []
    env.turns.append(lead + [("message", _msg(content, [("set_timer", {"seconds": 30})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "한 번 더 말해줘", "jarvis": _jarvis() if profile == "pc" else _glass()})
    assert ws.frames("tool_request") == [] and len(seen) == 1
    assert _texts(ws) == [content or "30초 타이머 맞췄어요!"]


def test_speech_repeat_still_runs_lookups(env, monkeypatch):
    """말 되풀이 요청이라도 조회 도구(클라 list_timers·서버 검색)는 부작용이 없어 실행한다 — 막는 것은 행동 도구뿐이다(G50)."""
    _log_rows(monkeypatch, _timer_row())
    _msgs_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("list_timers", {})]))])
    env.turns.append([("content", "30초 타이머 하나 돌고 있어요! "), ("message", _msg("30초 타이머 하나 돌고 있어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "타이머 1개"})

    _run(ws, {"text": "방금 뭐 했어?", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["list_timers"]
    assert _texts(ws) == ["30초 타이머 하나 돌고 있어요!"]


def test_request_hint_is_only_for_an_armed_guard_that_can_do_the_request():
    """가드가 꺼진 턴(web_only)·이 기기가 대상 도구를 갖지 않는 턴에는 직전 요청 안내를 넣지 않는다 — "그 요청을 수행하는 도구를
    호출해야" 한다는 말이 틀린다(G50)."""
    from Core.jarvis import build_tools
    tools = build_tools({f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in _CATS if c != "memory"}
                        | {"supported_tools": _GLASS_CLIENT})
    history = [("밝기 30으로 낮춰줘", False)]

    def hinted(guard):
        ctx = SimpleNamespace(messages=[{"role": "system", "content": "sys"}, {"role": "user", "content": "다시 해 줘"}])
        chat.jarvis_turn._add_request_hint(ctx, guard)
        return "직전 요청" in ctx.messages[-1]["content"]

    assert hinted(_dg.DoneGuard("다시 해 줘", tools, supported=set(_GLASS_CLIENT), history=history))
    assert not hinted(_dg.DoneGuard("다시 해 줘", tools, enabled=False, supported=set(_GLASS_CLIENT), history=history))
    dark = [("다크 모드 켜줘", False)]
    assert not hinted(_dg.DoneGuard("다시 해 줘", tools, supported=set(_GLASS_CLIENT), history=dark))     # 안경은 다크 모드 못 한다



# ── G51: 말 되풀이 꼴 — "만 더" 순서 미탐 · 행동 명령이 같이 있는 발화는 되풀이 요청이 아니다 ─────────────────────────────────

def test_speech_repeat_with_only_more_word_order_does_not_run_the_timer_again(env, monkeypatch):
    """"다시 한 번만 더 말해줘"("만 더" 순서)가 되풀이 요청으로 안 잡혀 실제 경로에서 set_timer가 또 실행됐다 — 이제 잡는다(G51)."""
    _log_rows(monkeypatch, _timer_row())
    _msgs_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("set_timer", {"seconds": 30})]))])
    ws = FakeWebSocket()
    _run(ws, {"text": "다시 한 번만 더 말해줘", "jarvis": _glass()})
    assert ws.frames("tool_request") == [] and _texts(ws) == ["30초 타이머 맞췄어요!"]


def test_did_not_hear_plus_an_action_command_runs_the_action(env, monkeypatch):
    """"못 들었어, 다시 틀어줘"는 되풀이 요청이 아니다 — 같은 발화에 행동 명령(틀어)이 있으면 media_control을 실행한다(G51, 오탐)."""
    _log_rows(monkeypatch, _timer_row())
    _msgs_stream(monkeypatch, env)
    env.turns.append([("message", _msg("", [("media_control", {"action": "play_pause"})]))])
    env.turns.append([("content", "다시 틀었어요! "), ("message", _msg("다시 틀었어요!"))])
    ws = FakeWebSocket()

    async def resolve():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "playing"})

    _run(ws, {"text": "못 들었어, 다시 틀어줘", "jarvis": _glass()}, during=resolve)
    assert [f["name"] for f in ws.frames("tool_request")] == ["media_control"] and _texts(ws) == ["다시 틀었어요!"]
