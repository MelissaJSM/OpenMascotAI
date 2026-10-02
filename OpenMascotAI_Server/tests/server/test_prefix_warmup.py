# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_prefix_warmup.py
# 기동 프리픽스 워밍업(보고서 P2) — 실제 첫 턴과 같은 프롬프트 앞부분을 슬롯 0에 max_tokens 1로 평가해 둔다.
# 실측(2026-10-01): 워밍업이 "ping"뿐이라 기동 뒤 첫 자비스 턴이 8,583토큰(10.3초), 일반 채팅이 1,288토큰을 다시 평가했다.
# EN: Startup prefix warm-up — same prompt prefix as the real first turn, read-only DB path, yields to chats.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import os
from types import SimpleNamespace

import pytest

import Core.jarvis as jt
import Core.llm.handler as llm_handler
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
import Core.server.prefix_warmup as warm
from Core.db.sql import DatabaseManager
from Core.llm import payload as llm_payload
from Core.server import turn_activity

JARVIS = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1, "use_lora": True,
          "allow_shell": True, "routines": ["작업 세트"], "app_aliases": ["내 편집기"], "confirm_master": False}


@pytest.fixture
def env(monkeypatch):
    """로컬 모드·장기기억 켬·웹 도구 켬·스트리밍. LLM 호출(_execute_llm_request)과 실측(measure)은 가로채 기록만 하고,
    실제 턴의 LLM(stream_jarvis_turn)은 받은 메시지를 기록한다. 감정·로그 기록·기억 추출은 끈다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(warm.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    sent, real_turns = [], []

    def fake_execute(messages, image_paths=None, **kw):
        sent.append({"messages": [dict(m) for m in messages], **kw})
        return {"role": "assistant", "content": ""} if kw.get("raw_message") else ""

    def fake_stream(messages, tools, *a, **k):
        real_turns.append([dict(m) for m in messages])
        yield ("message", {"role": "assistant", "content": "네."})

    async def no_log(*a, **k):
        return None

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", fake_execute)
    monkeypatch.setattr(llm_handler, "stream_jarvis_turn", fake_stream)
    monkeypatch.setattr(chat.jarvis_turn.analyzer, "analyze_emotion", lambda text: "neutral")
    monkeypatch.setattr(chat.jarvis_turn.common, "record_log", no_log)
    monkeypatch.setattr(chat.jarvis_turn.cs, "_start_memory_worker", lambda: None)
    warm.reset_for_tests()
    memory.reset_view_anchors()
    db = DatabaseManager()
    for i in range(1, 6):
        db.insert_log(f"질문 {i}", f"대답 {i}", "neutral")
    yield SimpleNamespace(sent=sent, real_turns=real_turns)
    warm.reset_for_tests()
    memory.reset_view_anchors()


def _run_chat(data):
    """스트리밍 채팅 한 턴 — 실제 턴이 슬롯 0에 보내는 메시지를 env.real_turns로 본다."""
    class _WS:
        def __init__(self):
            self.sent = []
            self.url = SimpleNamespace(hostname="localhost")

        async def send_json(self, obj):
            self.sent.append(obj)

    asyncio.run(chat.handle_chat(_WS(), data, conn_key="warm-test"))


def test_remember_turn_keeps_only_tool_list_inputs():
    """data/warm_cache.json에는 도구 목록을 만드는 입력과 모드만 — 대기 시간·확인 설정 같은 다른 값은 남기지 않는다."""
    warm.reset_for_tests()
    warm.remember_turn({**JARVIS, "token": "비밀"})
    with open(warm.warm_cache_path(), encoding="utf-8") as f:
        saved = json.load(f)
    assert os.path.dirname(warm.warm_cache_path()) == os.path.dirname(os.path.abspath(server_config.DB_PATH))
    assert saved["last_mode"] == "jarvis"
    assert saved["jarvis"] == {"enabled": True, "use_lora": True, "allow_shell": True,
                               "routines": ["작업 세트"], "app_aliases": ["내 편집기"]}


def test_saved_settings_rebuild_exactly_the_same_tools():
    """저장한 설정으로 만든 tools가 실제 턴(build_tools(원래 페이로드))과 같아야 프리픽스가 맞는다 — 토글이 0/1 정수여도
    (실제 턴은 bool()로 읽는다), 루틴 이름이 길어도(schema가 합계 200자에서 멈춘다) 같다."""
    warm.reset_for_tests()
    payload = {"enabled": True, "allow_media": 0, "allow_shell": 1, "routines": ["가" * 150, "나" * 120, "다"]}
    warm.remember_turn(payload)
    warm.reset_for_tests(keep_file=True)
    assert jt.build_tools(warm.load_cache()["jarvis"]) == jt.build_tools(payload)


def test_remember_turn_writes_only_when_something_changed(monkeypatch):
    warm.reset_for_tests()
    writes = []
    real = warm._write_cache
    monkeypatch.setattr(warm, "_write_cache", lambda data: writes.append(data) or real(data))
    warm.remember_turn(JARVIS)
    warm.remember_turn(JARVIS)
    warm.remember_turn(None)                 # 자비스 끔 — 모드만 바뀌고 자비스 설정은 그대로 남는다
    warm.remember_turn({"enabled": False})
    assert len(writes) == 2
    assert writes[-1]["last_mode"] == "chat" and writes[-1]["jarvis"]["routines"] == ["작업 세트"]


def test_saved_settings_keep_the_supported_tools_list():
    """jarvis.supported_tools(안경처럼 일부 도구만 구현한 클라, 묶음 S12)도 도구 목록을 정하는 입력이다 — 빈 목록까지 그대로."""
    names = [t["function"]["name"] for t in jt.build_tools({"enabled": True}) if t["function"]["name"] != "web_search"]
    for supported in (["set_timer", "set_volume"], [], names):
        warm.reset_for_tests()
        payload = {"enabled": True, "supported_tools": list(supported)}
        warm.remember_turn(payload)
        warm.reset_for_tests(keep_file=True)
        assert warm.load_cache()["jarvis"]["supported_tools"] == list(supported)
        assert jt.build_tools(warm.load_cache()["jarvis"]) == jt.build_tools(payload)


def test_broken_cache_file_is_ignored():
    warm.reset_for_tests()
    os.makedirs(os.path.dirname(warm.warm_cache_path()), exist_ok=True)
    with open(warm.warm_cache_path(), "w", encoding="utf-8") as f:
        f.write("{not json")
    assert warm.load_cache() == {}


def test_chat_prefix_matches_the_real_first_turn(env):
    """일반 채팅(웹 도구) 워밍업 메시지는 실제 첫 턴 메시지와 마지막 사용자 메시지 직전까지 같다 — system·기억 블록·
    히스토리가 바이트 단위로 같아야 KV 프리픽스가 이어진다. 도구·LoRA·슬롯도 실제 턴과 같고 응답 상한만 1."""
    assert warm.run() == ["chat"]
    warmed = env.sent[0]
    assert warmed["tools"] == jt.build_web_tools() and warmed["jarvis_turn"] is True and warmed["use_lora"] is True
    assert warmed["id_slot"] == llm_payload.SLOT_CHAT and warmed["max_response_tokens"] == 1
    assert warmed["purpose"] == "warmup"
    _run_chat({"text": "오늘 뭐 해?"})
    real = env.real_turns[0]
    assert len(real) > 2 and real[:-1] == warmed["messages"][:-1]
    assert real[-1]["role"] == warmed["messages"][-1]["role"] == "user"


def test_jarvis_prefix_matches_the_real_turn_and_last_mode_goes_last(env):
    warm.remember_turn(JARVIS)                       # 지난 세션의 마지막 턴이 자비스였다
    warm.reset_for_tests(keep_file=True)              # 새 기동 — 메모리는 비고 파일만 남는다
    assert warm.run() == ["chat", "jarvis"]           # 마지막 모드(자비스)를 맨 나중에 데워 슬롯 0에 남긴다
    jarvis_call = env.sent[1]
    assert jarvis_call["tools"] == jt.build_tools(JARVIS)          # 저장된 카테고리·루틴·별칭 그대로
    assert jarvis_call["use_lora"] is True and jarvis_call["jarvis_turn"] is True
    _run_chat({"text": "메모장 켜줘", "jarvis": JARVIS})
    assert env.real_turns[0][:-1] == jarvis_call["messages"][:-1]

    warm.remember_turn(None)
    warm.reset_for_tests(keep_file=True)
    assert warm.run() == ["jarvis", "chat"]           # 마지막이 일반 채팅이면 그쪽을 나중에


def test_jarvis_prefix_applies_the_same_replay_hygiene_as_the_real_turn(env):
    """자비스 뷰 정리(묶음 S12)도 워밍업과 실제 턴이 같다 — 도구 부분집합 설정이면 목록 밖 도구 왕복·지난 거절이 둘 다 빠진다."""
    import Core.memory.tool_turn as tt
    msgs = [{"role": "assistant", "content": "", "tool_calls": [
                {"id": "c1", "type": "function", "function": {"name": "launch_app", "arguments": '{"name_or_path": "notepad"}'}}]},
            {"role": "tool", "tool_call_id": "c1", "content": '{"ok": true, "output": "launched"}'}]
    db = DatabaseManager()
    db.insert_log("메모장 켜줘", "메모장 켰어요!\n[도구] launch_app(name_or_path=notepad) ok", "neutral",
                  tool_turn=tt.serialize_tool_turn(msgs, "메모장 켰어요!"))
    db.insert_log("서울 날씨 어때?", "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.", "neutral")
    glass = dict(JARVIS, **{f"allow_{c}": c in ("timer", "web") for c in jt.CATEGORIES if c != "memory"})
    warm.remember_turn(glass)
    warm.reset_for_tests(keep_file=True)
    assert warm.run() == ["chat", "jarvis"]
    jarvis_call = env.sent[1]
    texts = [m.get("content") for m in jarvis_call["messages"]]
    assert "메모장 켜줘" not in texts and "서울 날씨 어때?" not in texts and "질문 5" in texts
    _run_chat({"text": "타이머 30초 맞춰줘", "jarvis": glass})
    assert env.real_turns[0][:-1] == jarvis_call["messages"][:-1]


def test_warmup_does_not_move_the_db_boundary(env, monkeypatch):
    """워밍업은 읽기 전용 — 예산을 넘는 히스토리라도 DB 경계(window_start)를 옮기지 않는다(첫 실제 턴이 옮긴다)."""
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 64)
    db = DatabaseManager()
    for i in range(6, 30):
        db.insert_log(f"긴 질문 {i} " * 4, f"긴 대답 {i} " * 4, "neutral")
    assert warm.run() == ["chat"]
    assert DatabaseManager().fetch_memory_state()["window_start_log_id"] == 0


def test_warmup_yields_when_a_chat_is_waiting(env):
    turn_activity.begin()
    try:
        assert warm.run() == []
        assert env.sent == []
    finally:
        turn_activity.end()


def test_warmup_stops_between_modes_when_a_chat_arrives(env, monkeypatch):
    warm.remember_turn(JARVIS)
    warm.reset_for_tests(keep_file=True)
    real = warm.llm_handler._execute_llm_request

    def first_then_chat(*a, **k):
        turn_activity.begin()                        # 첫 워밍업 도중 사용자 chat이 큐에 들어왔다
        return real(*a, **k)

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", first_then_chat)
    try:
        assert warm.run() == ["chat"]
        assert len(env.sent) == 1
    finally:
        turn_activity.end()


def test_cancel_object_follows_chat_activity(env):
    """LLM 호출에 넘기는 취소 표시는 채팅 활동을 따른다 — 평가 도중 chat이 오면 스트림 워처가 연결을 끊는다(1~2초)."""
    assert warm.run() == ["chat"]
    cancel = env.sent[0]["cancel"]
    assert cancel.is_set() is False
    turn_activity.begin()
    try:
        assert cancel.is_set() is True
    finally:
        turn_activity.end()


def test_cancelled_llm_call_counts_as_not_warmed(env, monkeypatch):
    from Core.llm.client import LLMCancelled

    def cancelled(*a, **k):
        raise LLMCancelled()

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", cancelled)
    assert warm.run() == []


def test_failure_is_logged_and_swallowed(env, monkeypatch, caplog):
    def boom(*a, **k):
        raise RuntimeError("llama-server down")

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", boom)
    with caplog.at_level("WARNING"):
        assert warm.run() == []
    assert any("프리픽스 워밍업" in r.getMessage() for r in caplog.records)


def test_plain_chat_path_when_web_tools_are_off(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    assert warm.run() == ["chat"]
    call = env.sent[0]
    assert not call.get("tools") and not call.get("jarvis_turn") and call["max_response_tokens"] == 1
    assert call["id_slot"] == llm_payload.SLOT_CHAT
    assert call["messages"][0]["role"] == "system" and call["messages"][-1]["role"] == "user"


def test_skipped_in_api_mode(env, monkeypatch):
    from Core.llm.providers import registry
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api", raising=False)
    registry.reset()
    assert warm.run() == []
    assert env.sent == []


# ── 끊긴 워밍업 다시 데우기(S7 검토) — 하루 첫 인사·외부 트리거(슬롯 1 발화)가 끊었으면 그 뒤 한 번 다시 ──────────────

def _cut_by_background_speech():
    """채팅이 아닌 발화가 큐에 들어와 채팅 활동이 올라간 동안 워밍업이 돈다 — 시작하자마자 양보하고 끊긴 표시를 남긴다."""
    turn_activity.begin()
    try:
        assert warm.run() == []
    finally:
        turn_activity.end()


def test_cut_by_a_background_utterance_rewarms_once_after_it(env):
    _cut_by_background_speech()
    assert env.sent == []
    thread = warm.resume_if_cut()
    assert thread is not None
    thread.join(5)
    assert [c["id_slot"] for c in env.sent] == [llm_payload.SLOT_CHAT]        # 슬롯 0을 다시 데웠다
    assert warm.resume_if_cut() is None                                      # 한 번만 — 다 데웠으면 표시가 지워진다


def test_a_chat_after_the_cut_means_no_rewarm(env):
    """끊긴 뒤 채팅 턴이 돌았으면 그 턴이 프리픽스를 이미 평가했다 — 다시 데우지 않는다."""
    _cut_by_background_speech()
    warm.remember_turn(None)                     # 채팅 턴마다 불린다(handlers/chat._handle_chat_body)
    assert warm.resume_if_cut() is None and env.sent == []


def test_a_chat_that_started_before_the_cut_was_noted_also_means_no_rewarm(env, monkeypatch):
    """채팅 턴의 remember_turn이 워밍업 스레드가 끊김을 적기 전에 불려도 다시 데우지 않는다(순서 경합)."""
    from Core.llm.client import LLMCancelled

    def chat_arrives(*a, **k):
        turn_activity.begin()
        warm.remember_turn(None)
        raise LLMCancelled()

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", chat_arrives)
    try:
        assert warm.run() == []
    finally:
        turn_activity.end()
    assert warm.resume_if_cut() is None


def test_rewarm_returns_at_once_in_api_mode(env, monkeypatch):
    from Core.llm.providers import registry
    _cut_by_background_speech()
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api", raising=False)
    registry.reset()
    assert warm.resume_if_cut() is None and env.sent == []


def test_only_one_rewarm_runs_at_a_time(env, monkeypatch):
    import threading
    _cut_by_background_speech()
    gate, entered = threading.Event(), threading.Event()
    real = warm.llm_handler._execute_llm_request

    def slow(*a, **k):
        entered.set()
        gate.wait(5)
        return real(*a, **k)

    monkeypatch.setattr(warm.llm_handler, "_execute_llm_request", slow)
    first = warm.resume_if_cut()
    assert first is not None and entered.wait(5)
    assert warm.resume_if_cut() is None                                      # 도는 중 — 하나 더 띄우지 않는다
    gate.set()
    first.join(5)
    assert len(env.sent) == 1


def test_a_completed_startup_warmup_needs_no_rewarm(env):
    assert warm.run() == ["chat"]
    assert warm.resume_if_cut() is None


def test_chat_turn_remembers_mode_and_settings(env):
    """채팅 턴이 들어올 때마다 모드·자비스 설정을 기억한다 — 다음 기동 워밍업의 입력."""
    _run_chat({"text": "메모장 켜줘", "jarvis": JARVIS})
    saved = warm.load_cache()
    assert saved["last_mode"] == "jarvis" and saved["jarvis"]["routines"] == ["작업 세트"]
    _run_chat({"text": "안녕"})
    assert warm.load_cache() == {"last_mode": "chat", "jarvis": saved["jarvis"]}
