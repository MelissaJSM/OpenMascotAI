# ──────────────────────────────────────────────────────────────────────────────
# tests/observe/test_greeting.py
# 하루 첫 인사(보고서 F22) — WS op greeting → 알림과 같은 발화 경로(source="greeting")로 기억 블록 + 오늘 날짜·요일 + "오늘
# 일정이 기억에 있으면 짚어 주라" 지시로 한두 문장. 하루 1회는 서버도 data/greeting_state.json으로 확인하고, 아무 말도 못 했으면
# 그날 몫을 되돌린다. 끝에는 항상 greeting_result 한 건. 시각·기억 블록은 대역으로 고정한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import os
import threading
from datetime import datetime, timedelta, timezone
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.segment_stream as segment_stream
from Core.observe import greeting
from Core.observe import notification as notification_handler
from Core.server.stream_session import bg_sessions

CONN = "c1:k"
KST = timezone(timedelta(hours=9))
THURSDAY_MORNING = datetime(2026, 10, 1, 9, 5, tzinfo=KST)
MEMORY = "[기억하고 있는 사실]\n- (약속·일정) 사용자는 2026-10-01 오후 3시에 치과 예약이 있다"


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "홍길동")
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "PERSONA-MARK")
    monkeypatch.setattr(segment_stream, "analyze_emotion", lambda t: "happy")
    tts = []
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("g.wav", "http://x/g.wav"))
    clock = {"now": THURSDAY_MORNING}
    monkeypatch.setattr(greeting, "_now", lambda: clock["now"])
    mem = {"block": MEMORY}
    monkeypatch.setattr(greeting, "_memory_block", lambda: mem["block"])
    pieces = []
    seen = []

    def fake_stream(messages, **kw):
        seen.append({**kw, "messages": messages})
        cancel = kw.get("cancel")
        for p in list(pieces):
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, threading.Event):
                p.wait(5)
                continue
            yield p

    monkeypatch.setattr(notification_handler, "stream_plain_response", fake_stream)
    monkeypatch.setattr(notification_handler, "generate_llm_response",
                        lambda **kw: pytest.fail("streaming path must not call generate_llm_response"))
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)

    monkeypatch.setattr(notification_handler, "record_log", fake_log)
    greeting.reset_for_tests()
    yield SimpleNamespace(pieces=pieces, seen=seen, logged=logged, tts=tts, clock=clock, mem=mem)
    bg_sessions.cancel(CONN)
    greeting.reset_for_tests()


def _greet(data=None, during=None):
    ws = FakeWebSocket()

    async def go():
        task = asyncio.create_task(greeting.handle_greeting(ws, "c1", data or {}, conn_key=CONN))
        if during:
            await during()
        await task
    asyncio.run(go())
    return ws


def test_first_greeting_of_the_day_speaks_with_date_and_memory(env):
    env.pieces.extend(["좋은 아침이에요! ", "오늘 오후 3시에 치과 가시는 날이죠?"])
    ws = _greet()
    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["좋은 아침이에요!", "오늘 오후 3시에 치과 가시는 날이죠?"]
    assert all(s["source"] == "greeting" and s["req_id"] == "" for s in segs)
    assert ws.frames("chat_end")[0]["source"] == "greeting"
    assert ws.sent[-1] == {"op": "greeting_result", "spoken": True, "reason": "spoken", "date": "2026-10-01"}
    assert ws.frames("notification_result") == []
    call = env.seen[0]
    system, user = call["messages"][0]["content"], call["messages"][-1]["content"]
    assert "치과 예약" in system and "PERSONA-MARK" in system           # 기억 블록은 페르소나와 함께 system에
    assert "2026-10-01" in user and "(목)" in user and "오늘" in user
    assert "홍길동" not in user and "치과" not in user                  # 사람 이름·대사를 지시문에 박지 않는다
    assert call["id_slot"] == notification_handler.SLOT_MISC
    assert call["max_response_tokens"] == server_config.LLM.NOTIFY_MAX_TOKENS
    assert env.logged == [(notification_handler.memory.BACKGROUND_EVENT_USER,
                           "좋은 아침이에요! 오늘 오후 3시에 치과 가시는 날이죠?", "happy")]
    with open(greeting.state_path(), encoding="utf-8") as f:
        assert json.load(f)["last_greeting_date"] == "2026-10-01"


def test_second_greeting_the_same_day_is_refused_without_the_llm(env):
    env.pieces.extend(["안녕하세요!"])
    _greet()
    ws = _greet()
    assert ws.sent == [{"op": "greeting_result", "spoken": False, "reason": "already_greeted", "date": "2026-10-01"}]
    assert len(env.seen) == 1


def test_the_next_day_greets_again(env):
    env.pieces.extend(["안녕하세요!"])
    _greet()
    env.clock["now"] = THURSDAY_MORNING + timedelta(days=1)
    ws = _greet()
    assert ws.sent[-1] == {"op": "greeting_result", "spoken": True, "reason": "spoken", "date": "2026-10-02"}
    assert "(금)" in env.seen[-1]["messages"][-1]["content"]


def test_nothing_said_gives_the_day_back(env):
    ws = _greet()                                              # 빈 응답 — 한 문장도 못 했다
    assert ws.sent == [{"op": "greeting_result", "spoken": False, "reason": "empty", "date": "2026-10-01"}]
    env.pieces.extend(["이제 인사할게요!"])
    ws = _greet()
    assert ws.sent[-1]["spoken"] is True


def test_cut_by_a_chat_before_speaking_gives_the_day_back(env):
    gate = threading.Event()
    env.pieces.extend([gate, "늦은 인사."])

    async def preempt():
        await asyncio.sleep(0.05)
        bg_sessions.cancel(CONN)        # 리더가 새 chat 도착 때 하는 일
        gate.set()

    ws = _greet(during=preempt)
    assert ws.sent == [{"op": "greeting_result", "spoken": False, "reason": "superseded", "date": "2026-10-01"}]
    assert env.logged == []
    env.pieces.clear()
    env.pieces.extend(["다시 인사할게요!"])
    assert _greet().sent[-1]["spoken"] is True


def test_quiet_mode_greeting_has_no_voice(env):
    env.pieces.extend(["안녕하세요!"])
    ws = _greet({"tts": False})
    assert ws.frames("chat_segment")[0]["tts_enabled"] is False and env.tts == []


def test_without_memory_the_system_is_the_plain_notification_system(env):
    env.mem["block"] = ""
    env.pieces.extend(["안녕하세요!"])
    _greet()
    expected = notification_handler._build_notification_messages("x", "Neutral")[0]["content"]
    assert env.seen[0]["messages"][0]["content"] == expected


def test_state_write_failure_still_greets_once_per_process(env, monkeypatch):
    def boom(date):
        raise OSError("disk full")

    monkeypatch.setattr(greeting, "_write_state", boom)
    env.pieces.extend(["안녕하세요!"])
    assert _greet().sent[-1]["spoken"] is True
    assert _greet().sent == [{"op": "greeting_result", "spoken": False, "reason": "already_greeted",
                              "date": "2026-10-01"}]


def test_corrupt_state_file_counts_as_not_greeted(env):
    with open(greeting.state_path(), "w", encoding="utf-8") as f:
        f.write("{not json")
    env.pieces.extend(["안녕하세요!"])
    assert _greet().sent[-1]["spoken"] is True


def test_single_shot_path_carries_memory_and_its_source(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(notification_handler, "analyze_emotion", lambda t: "happy")
    monkeypatch.setattr(notification_handler, "text_to_speech", lambda t, e: b"WAV")
    monkeypatch.setattr(notification_handler, "store_wav", lambda b, h: ("g.wav", "http://x/g.wav"))
    seen = {}
    monkeypatch.setattr(notification_handler, "generate_llm_response",
                        lambda **kw: seen.update(kw) or "좋은 아침이에요!")
    ws = _greet()
    res = ws.frames("notification_result")[0]
    assert res["source"] == "greeting" and res["should_speak"] is True and res["llm_response"] == "좋은 아침이에요!"
    assert seen["memory_block"] == MEMORY and "2026-10-01" in seen["user_input"]
    assert ws.sent[-1] == {"op": "greeting_result", "spoken": True, "reason": "spoken", "date": "2026-10-01"}


def test_concurrent_claims_greet_only_once(env):
    """여러 연결(스레드)이 같은 순간 그날 인사를 잡으려 해도 하나만 잡는다 — 확인과 기록이 한 잠금 안에서 돈다."""
    workers = 16
    barrier = threading.Barrier(workers)
    results = []
    lock = threading.Lock()

    def claim():
        barrier.wait(5)
        got = greeting.claim_today("2026-10-01")[0]
        with lock:
            results.append(got)

    threads = [threading.Thread(target=claim) for _ in range(workers)]
    for t in threads:
        t.start()
    for t in threads:
        t.join(5)
    assert len(results) == workers and results.count(True) == 1


def test_superseded_in_queue_result(env):
    ws = FakeWebSocket()
    asyncio.run(greeting.send_superseded(ws))
    assert ws.sent == [{"op": "greeting_result", "spoken": False, "reason": "superseded", "date": "2026-10-01"}]
    assert not os.path.exists(greeting.state_path())          # 시작도 못 했으니 그날 몫을 쓰지 않는다
