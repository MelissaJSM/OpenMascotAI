# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_web_tools.py
# 일반 채팅(자비스 OFF)의 웹 도구 루프 — 도구 2개 노출·LoRA 유지·max_calls 3,
# 서버 실행 도구의 한마디(모델 평문 우선, 없으면 TOOL_SAY 세그먼트 → tool_running 순서),
# 도구 없는 턴의 와이어 필드 동일성, '웹 검색 사용' 꺼짐 폴백. 스펙 2026-09-02 §2·§3·§9.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import threading
from types import SimpleNamespace

import pytest

import Core.jarvis as jt
import Core.llm.prompts as llm_prompts
import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
import Core.server.handlers.segment_stream as segment_stream
from Core.server.stream_session import stream_sessions

# env 픽스처가 대체하기 전의 진짜 빌더 — 프롬프트 본문을 봐야 하는 테스트가 되돌려 쓴다.
_REAL_BUILD_WEB_CHAT = llm_prompts.build_web_chat_messages
_REAL_BUILD_JARVIS_CHAT = llm_prompts.build_jarvis_chat_messages


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]

    def ops(self):
        return [f.get("op") if f.get("op") != "status" else f"status:{f.get('stage')}" for f in self.sent]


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
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    fake_emotion = lambda text: "neutral"
    monkeypatch.setattr(chat.analyzer, "analyze_emotion", fake_emotion)   # chat·chat_support·turn 공용(소유 모듈 1곳)
    monkeypatch.setattr(segment_stream, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: ([], ""))
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys+web"},
                                         {"role": "user", "content": a[0]}])
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys+jarvis+web"},
                                         {"role": "user", "content": a[0]}])
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None, ws=None,
                              tool_turn=None, session_id=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat.common, "record_log", fake_record_log)     # chat·chat_support·turn 공용(소유 모듈 1곳)

    searches = []

    def fake_search(query, max_results=5, *, cache=None):
        searches.append(query)
        return True, "1. 기상청 — https://kma.go.kr\n   서울 맑음 28도"

    monkeypatch.setattr(chat.web_tools, "search", fake_search)

    turns = []          # LLM 호출별 이벤트 스크립트
    seen = []           # 각 호출의 (tools 이름 목록, use_lora)
    images = []         # 각 호출의 image_paths (도구 왕복 뒤에도 사진이 남는지)
    tool_msgs = []      # 각 호출 시점 messages 안의 tool 결과 페이로드 목록
    prompts = []        # 각 호출의 messages 스냅샷 (프롬프트 주입 검증용)

    def fake_stream_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                                extra_prompt_tokens=0, use_lora=False, cancel=None,
                                measured_prompt_tokens=None, **kw):
        seen.append(([t["function"]["name"] for t in (tools or [])], use_lora))
        images.append(list(image_paths or []))
        prompts.append(list(messages))
        tool_msgs.append([json.loads(m["content"]) for m in messages if m.get("role") == "tool"])
        script = turns.pop(0)
        for item in script:
            if cancel is not None and cancel.is_set():
                return
            if item[0] == "gate":
                item[1].wait(5)
                continue
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake_stream_jarvis_turn)
    return SimpleNamespace(turns=turns, seen=seen, logged=logged, searches=searches,
                           images=images, tool_msgs=tool_msgs, prompts=prompts)


def _run(ws, data, conn_key="c1"):
    asyncio.run(chat.handle_chat(ws, data, conn_key=conn_key))


def test_plain_chat_exposes_two_web_tools_and_keeps_lora(env):
    """자비스 OFF 턴도 도구 루프를 탄다 — 도구는 web 2개, LoRA는 덮어쓰지 않는다(use_lora=True)."""
    env.turns.append([("content", "안녕하세요! "), ("message", _msg("안녕하세요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert env.seen == [(["web_search", "read_webpage"], True)]
    assert [s["text"] for s in ws.frames("chat_segment")] == ["안녕하세요!"]


def test_plain_chat_without_tool_call_has_same_wire_shape_as_before(env):
    """도구 없이 끝난 일반 턴 — 프레임 순서·chat_end 필드가 기존 일반 스트리밍 경로와 같다."""
    env.turns.append([("content", "첫 문장이에요. 둘째 문장이에요. "),
                      ("message", _msg("첫 문장이에요. 둘째 문장이에요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "user_time": "t"})
    assert ws.ops() == ["status:fetch_context", "status:processing", "chat_segment", "chat_segment", "chat_end"]
    end = ws.frames("chat_end")[0]
    # req_id는 스펙 2026-09-02 §3, source는 스펙 2026-09-10 §3-2로 추가된 필드 — 나머지 필드는 기존 그대로다
    assert set(end) == {"op", "turn_id", "llm_response", "emotion", "segments", "error", "req_id", "source"}
    assert end["source"] == "chat"
    assert end["req_id"] == ""          # 클라가 안 보내면 빈 문자열
    assert end["llm_response"] == "첫 문장이에요. 둘째 문장이에요." and end["segments"] == 2 and end["error"] == ""
    assert env.logged == [("hi", "첫 문장이에요. 둘째 문장이에요.", "neutral")]


def test_server_tool_without_model_phrase_gets_tool_say_segment_before_running(env):
    """모델이 평문 없이 web_search를 부름 → TOOL_SAY 세그먼트가 tool_running보다 먼저 나간다."""
    env.turns.append([("message", _msg("", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("content", "서울은 맑고 28도래요! "), ("message", _msg("서울은 맑고 28도래요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})

    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jt.TOOL_SAY["web_search"]
    assert segs[1] == "서울은 맑고 28도래요!"
    ops = ws.ops()
    assert ops.index("chat_segment") < ops.index("status:tool_running")
    assert env.searches == ["서울 날씨"]
    end = ws.frames("chat_end")[0]
    assert end["llm_response"] == f"{segs[0]} 서울은 맑고 28도래요!" and end["segments"] == 2
    assert env.logged[0][1].startswith(segs[0]) and "web_search" in env.logged[0][1]


def test_server_tool_with_model_phrase_is_not_padded(env):
    """모델이 한마디를 스트리밍했으면(say="") 서버 문구를 보태지 않는다."""
    env.turns.append([("content", "날씨를 찾아볼게요. "),
                      ("message", _msg("날씨를 찾아볼게요. ", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("content", "맑아요! "), ("message", _msg("맑아요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})
    assert [s["text"] for s in ws.frames("chat_segment")] == ["날씨를 찾아볼게요.", "맑아요!"]


def test_silent_final_after_server_phrase_gets_web_fallback(env):
    """서버 한마디만 나가고 모델 마무리가 비면 — 침묵 대신 폴백 문장이 붙는다.
    (emitter.emitted가 TOOL_SAY로 이미 차 있어도 '마지막 호출'이 무방출이면 폴백, 최종 리뷰 I-1)"""
    env.turns.append([("message", _msg("", [("web_search", {"query": "q"})]))])
    env.turns.append([("message", _msg(""))])          # 평문도 도구도 없이 끝난 마무리 호출
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})

    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jt.TOOL_SAY["web_search"]
    assert segs[1] == chat.jarvis_turn._EMPTY_FINAL_FALLBACK_WEB
    assert len(segs) == 2
    assert ws.frames("chat_end")[0]["error"] == ""


def test_model_final_text_suppresses_fallback(env):
    """마무리 호출이 한 문장이라도 냈으면 폴백을 덧붙이지 않는다."""
    env.turns.append([("message", _msg("", [("web_search", {"query": "q"})]))])
    env.turns.append([("content", "맑아요! "), ("message", _msg("맑아요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})

    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[-1] == "맑아요!" and chat.jarvis_turn._EMPTY_FINAL_FALLBACK_WEB not in segs


def test_second_silent_batch_gets_its_own_phrase(env, monkeypatch):
    """검색 뒤 침묵한 채 read_webpage를 또 부르면 그 배치에도 한마디가 붙는다."""
    monkeypatch.setattr(chat.web_tools, "read_page",
                        lambda url: (True, "title: 기상청\nurl: https://kma.go.kr\n---\n맑음"))
    env.turns.append([("message", _msg("", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("message", _msg("", [("read_webpage", {"url": "https://kma.go.kr"})]))])
    env.turns.append([("content", "맑대요. "), ("message", _msg("맑대요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 자세히"})
    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jt.TOOL_SAY["web_search"]
    assert segs[1] in jt.TOOL_SAY["read_webpage"]
    assert segs[2] == "맑대요."


def test_plain_chat_budget_is_three_calls(env):
    """일반 채팅 예산 3회 — 4번째 호출은 클라/서버 실행 없이 call_budget_exceeded로 되돌아가고,
    예산 소진 뒤 마무리 호출은 tools 없이 간다."""
    for _ in range(3):
        env.turns.append([("message", _msg("", [("web_search", {"query": "q"})]))])
    env.turns.append([("message", _msg("", [("web_search", {"query": "q4"})]))])   # 4번째 → 예산 초과
    env.turns.append([("content", "정리했어요. "), ("message", _msg("정리했어요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "계속 찾아줘"})
    assert env.searches == ["q", "q", "q"]
    assert env.seen[-1][0] == []                       # 마지막 호출은 tools 없음
    assert ws.frames("chat_end")[0]["error"] == ""


def test_cancel_during_phrase_skips_server_tool(env):
    """한마디 방출 전에 취소되면 검색을 실행하지 않는다."""
    gate = threading.Event()
    env.turns.append([("content", "첫 문장. "), ("gate", gate),
                      ("message", _msg("첫 문장. ", [("web_search", {"query": "q"})]))])
    ws = FakeWebSocket()

    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, {"text": "hi"}, conn_key="c1"))
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        stream_sessions.cancel("c1")
        gate.set()
        await task

    asyncio.run(go())
    assert env.searches == []
    assert ws.frames("chat_end")[0]["error"] == "cancelled"


def test_chat_web_tools_off_falls_back_to_plain_stream(env, monkeypatch):
    """'웹 검색 사용' 꺼짐(DB chat_web_tools=0) — 도구 없는 예전 일반 스트리밍 경로(generate_chat_response_stream)."""
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    used = []

    def fake_plain(user_input, recent_conversation, emotion, image_paths=None,
                   use_think=False, memory_block="", cancel=None, activity_block=""):
        used.append(user_input)
        yield "예전 경로예요."

    monkeypatch.setattr(chat.llm_handler, "generate_chat_response_stream", fake_plain)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert used == ["hi"] and env.seen == []
    assert [s["text"] for s in ws.frames("chat_segment")] == ["예전 경로예요."]


def test_jarvis_turn_still_uses_jarvis_settings(env):
    """자비스 ON은 기존대로 — 카테고리 전체 도구, use_lora 기본 False."""
    env.turns.append([("content", "네! "), ("message", _msg("네! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": {"enabled": True}})
    names, use_lora = env.seen[0]
    assert "launch_app" in names and "web_search" in names and use_lora is False


# ── 이미지 턴·환각 도구·준비 단계 예외 (리뷰 반영 2026-09-02) ─────────────────

def test_image_stays_attached_across_the_tool_roundtrip(env, monkeypatch):
    """사진을 보며 검색하는 턴 — 검색 뒤 마무리 호출에도 이미지가 남아 있어야 한다."""
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("message", _msg("", [("web_search", {"query": "제품 가격"})]))])
    env.turns.append([("content", "3만원쯤 해요. "), ("message", _msg("3만원쯤 해요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이 사진 속 제품 지금 얼마야?", "image_ids": ["x.jpg"]})
    assert env.images == [["/tmp/x.jpg"], ["/tmp/x.jpg"]]
    assert env.searches == ["제품 가격"]


def test_jarvis_turn_still_drops_the_image_after_the_first_call(env, monkeypatch):
    """자비스는 현행 유지 — 첫 호출에만 이미지를 싣는다."""
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("message", _msg("", [("web_search", {"query": "q"})]))])
    env.turns.append([("content", "됐어요. "), ("message", _msg("됐어요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이거 찾아줘", "image_ids": ["x.jpg"],
              "jarvis": {"enabled": True, "tool_timeout": 1, "confirm_wait": 0}})
    assert env.images == [["/tmp/x.jpg"], []]


def test_hallucinated_client_tool_is_refused_without_a_tool_request(env):
    """web_only 턴이 프롬프트에 없는 launch_app을 지어내면 — tool_request도 한마디도 나가지 않고
    tool_not_available만 모델에게 되돌아간다."""
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    env.turns.append([("content", "그건 못 해요. "), ("message", _msg("그건 못 해요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "메모장 열어줘"})
    assert ws.frames("tool_request") == []
    assert ws.frames("chat_segment")[0]["text"] == "그건 못 해요."     # 한마디 없음
    assert env.tool_msgs[-1] == [{"ok": False, "error": chat.jarvis_turn._TOOL_NOT_AVAILABLE}]


def test_prepare_failure_cleans_up_temp_images(env, monkeypatch):
    """준비 단계에서 터져도 업로드된 임시 이미지는 지운다(누수 방지)."""
    cleaned = []
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: cleaned.append(list(paths)))

    def boom(*a, **k):
        raise RuntimeError("prompt boom")

    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", boom)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "image_ids": ["x.jpg"]})
    assert ["/tmp/x.jpg"] in cleaned
    assert any(f.get("op") == "error" for f in ws.sent)


# ── 실제 빌더·레거시(비스트리밍) 스모크 ──────────────────────────────────────

def test_prepare_tool_context_web_only_uses_the_real_builder(monkeypatch):
    """페이크 없이 — 시스템 프롬프트가 [웹 검색] 지시문으로 끝나고 도구·예산·LoRA가 web_only 값."""
    import Core.llm.prompts as llm_prompts

    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: ([], ""))
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    ws = FakeWebSocket()

    ctx = asyncio.run(chat.jarvis_turn._prepare_tool_context(ws, "오늘 환율 알려줘", False, [], {},
                                                 web_only=True))
    assert [t["function"]["name"] for t in ctx.tools] == ["web_search", "read_webpage"]
    assert ctx.use_lora is True and ctx.max_calls == 3 and ctx.web_only is True
    assert ctx.messages[0]["role"] == "system"
    assert ctx.messages[0]["content"].endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)


def test_legacy_non_streaming_web_only_runs_the_tool_without_a_phrase(env, monkeypatch):
    """STREAM_CHAT=False — 도구는 돌지만 한마디는 없다(세그먼트 채널이 없다, 스펙 §3-1)."""
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    replies = [_msg("", [("web_search", {"query": "환율"})]), _msg("1300원이래요!")]
    seen = []

    def fake_run_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                             extra_prompt_tokens=0, use_lora=False, measured_prompt_tokens=None, **kw):
        seen.append(([t["function"]["name"] for t in (tools or [])], use_lora))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_run_jarvis_turn)
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 환율?"})

    assert seen == [(["web_search", "read_webpage"], True), (["web_search", "read_webpage"], True)]
    assert env.searches == ["환율"]
    assert ws.frames("chat_segment") == []                  # 한마디 없음 — 레거시 계약
    results = ws.frames("chat_result")
    assert len(results) == 1 and results[0]["llm_response"] == "1300원이래요!"
    assert [f for f in ws.sent if f.get("stage") == "tool_running"]
    assert env.logged[0][0] == "오늘 환율?" and "web_search" in env.logged[0][1]


# ── [최근 화면 활동] 블록 주입 (스펙 2026-09-08 quiet-observe §3-3) ───────────────

def test_activity_block_reaches_the_tool_prompt(env, monkeypatch):
    """자비스/웹 도구 경로도 [최근 화면 활동]을 실은 프롬프트로 LLM을 부른다 — 로그는 원문만."""
    from Core.observe.gate import FrameMeta
    from Core.observe.timeline import (normalize_observation, timeline_store,
                                              verify_observation)

    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", _REAL_BUILD_WEB_CHAT)
    timeline_store.clear()
    try:
        meta = FrameMeta("Code", "a")
        obs = verify_observation(normalize_observation(
            {"evidence": "e", "app": "x", "activity": "coding", "subject": "a.py",
             "confidence": "high", "same_as_previous": False}), meta)
        timeline_store.get("c1").apply(obs, meta)

        env.turns.append([("content", "코딩하셨어요. "), ("message", _msg("코딩하셨어요. "))])
        ws = FakeWebSocket()
        asyncio.run(chat.handle_chat(ws, {"text": "나 아까 뭐 했지?"},
                                     conn_key="c1:k", client_id="c1"))
        prompt = env.prompts[0][-1]["content"]
        assert "[최근 화면 활동]\n" in prompt and "코딩 — a.py (지금)" in prompt
        assert env.logged[0][0] == "나 아까 뭐 했지?"      # 로그는 사용자 원문만
    finally:
        timeline_store.clear()


def test_quiet_mode_also_silences_the_say_before_a_tool(env, monkeypatch):
    """조용한 모드(보고서 F10) — 자비스 스트리밍 턴의 도구 앞 한마디(서버가 대신 낸 TOOL_SAY 세그먼트)와 마무리 문장 모두
    합성하지 않는다. 글·순서는 그대로다."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("seg.wav", "http://x/seg.wav"))
    env.turns.append([("message", _msg("", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("content", "서울은 맑고 28도래요! "), ("message", _msg("서울은 맑고 28도래요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?", "tts": False,
              "jarvis": {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1}})
    segs = ws.frames("chat_segment")
    assert len(segs) == 2 and segs[0]["text"] in jt.TOOL_SAY["web_search"]
    assert segs[1]["text"] == "서울은 맑고 28도래요!"
    assert all(s["tts_enabled"] is False and s["audio_filename"] == "" for s in segs)
    assert tts == [] and env.searches == ["서울 날씨"]


# ── [사진 확인] 블록 게이트(스펙 2026-10-07 image-lookup §3-3) ─────────────────

def test_image_turn_gets_the_lookup_block_in_the_user_message(env, monkeypatch):
    """사진 + web_search 있는 일반 채팅 턴 — 블록이 마지막 user 메시지에만 들어간다(system엔 없음)."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", _REAL_BUILD_WEB_CHAT)
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("content", "라면이에요. "), ("message", _msg("라면이에요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이게 뭐야?", "image_ids": ["x.jpg"]})
    msgs = env.prompts[0]
    assert "[사진 확인]" in msgs[-1]["content"]
    assert "[사진 확인]" not in msgs[0]["content"]


def test_text_only_turn_has_no_lookup_block(env, monkeypatch):
    """사진이 없으면 블록도 없다 — 글만 보낸 턴의 프롬프트는 종전과 같다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", _REAL_BUILD_WEB_CHAT)
    env.turns.append([("content", "안녕! "), ("message", _msg("안녕! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert all("[사진 확인]" not in str(m.get("content")) for m in env.prompts[0])


def test_jarvis_turn_without_web_tools_has_no_lookup_block(env, monkeypatch):
    """자비스에서 web 종류를 꺼 둔 턴 — 부를 web_search가 없으니 블록도 없다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages", _REAL_BUILD_JARVIS_CHAT)
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("content", "모르겠어요. "), ("message", _msg("모르겠어요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이게 뭐야?", "image_ids": ["x.jpg"],
              "jarvis": {"enabled": True, "tool_timeout": 1, "confirm_wait": 0, "allow_web": False}})
    assert "web_search" not in env.seen[0][0]
    assert all("[사진 확인]" not in str(m.get("content")) for m in env.prompts[0])
