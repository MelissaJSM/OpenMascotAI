# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_jarvis_new_tools.py
# 자비스 새 도구의 턴 배선(보고서 F19·F20·F21) — 기억 도구는 서버에서 실행(tool_request 없음)·카테고리 끔·일반 채팅 차단,
# view_file은 문서면 서버가 읽고(같은 PC만) 이미지면 클라에 첨부를 요청해 다음 호출에 붙이며 구 클라는 사람 말로 안내,
# set_alarm·add_reminder의 routine은 루틴 정의로 먼저 판정(거부면 클라 왕복 없음, 통과면 저장된 이름으로 보냄).
# EN: Turn wiring for the new Jarvis tools — memory tools run on the server, view_file splits documents (server, local
#     clients only) from images (client attach + next-call image), and the routine gate on alarms/reminders.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import zipfile
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
import Core.server.handlers.segment_stream as segment_stream
from Core.db.sql import DatabaseManager
from Core.jarvis.tool_waiter import tool_waiter


class FakeWebSocket:
    def __init__(self, host="127.0.0.1"):
        self.sent = []
        self.requests = []
        self.url = SimpleNamespace(hostname="localhost")
        self.client = SimpleNamespace(host=host, port=50000)
        self.tool_request_sent = asyncio.Event()
        self._read = 0

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            self.requests.append(obj)
            self.tool_request_sent.set()

    async def next_request(self, timeout=5.0):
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


def _common_env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACT_MAX_CHARS", 120)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    fake_emotion = lambda text: "neutral"
    monkeypatch.setattr(chat.analyzer, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(chat.jarvis_turn.analyzer, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(segment_stream, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: ([], ""))
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    monkeypatch.setattr(chat.jarvis_turn.cs, "_start_memory_worker", lambda: None)
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None, ws=None,
                              tool_turn=None, session_id=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat.common, "record_log", fake_record_log)
    return logged


@pytest.fixture
def env(monkeypatch):
    """비스트리밍 도구 루프 — LLM 응답은 replies에서 차례로 꺼낸다."""
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    logged = _common_env(monkeypatch)
    replies, seen, paths = [], [], []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0,
                  use_lora=False, measured_prompt_tokens=None, **kw):
        seen.append(([dict(m) for m in messages], [t["function"]["name"] for t in (tools or [])]))
        paths.append(list(image_paths or []))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    return SimpleNamespace(replies=replies, seen=seen, paths=paths, logged=logged)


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
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 2, "confirm_wait": 1}
    d.update(over)
    return d


def _tool_payloads(messages):
    return [json.loads(m["content"]) for m in messages if m["role"] == "tool"]


def _docx(path, text):
    xml = ('<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/'
           f'wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>')
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("word/document.xml", xml.encode("utf-8"))
    return str(path)


# ── 기억 도구(F19) ──────────────────────────────────────────────────

def test_remember_fact_runs_on_the_server_and_saves_an_extracted_fact(env):
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자의 생일은 3월 2일이다", "category": "profile"})]))
    env.replies.append(_msg("기억해 둘게요!"))
    ws = FakeWebSocket()

    _run(ws, {"text": "내 생일은 3월 2일이야, 기억해 줘", "jarvis": _jarvis()})

    assert ws.requests == [], "서버 실행 도구는 클라로 내려가지 않는다"
    assert "remember_fact" in env.seen[0][1], "기억 도구는 자비스 프롬프트에 실린다(구 클라 기본 켬)"
    assert _tool_payloads(env.seen[1][0])[0]["ok"] is True
    fact = DatabaseManager().fetch_facts()[0]
    assert (fact["content"], fact["category"], fact["origin"]) == ("사용자의 생일은 3월 2일이다", "profile", "extracted")
    assert "remember_fact(" in env.logged[0][1] and "ok" in env.logged[0][1]


def test_memory_tools_are_off_when_the_client_turns_the_category_off(env):
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자는 커피를 좋아한다"})]))
    env.replies.append(_msg("못 했어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "기억해 줘", "jarvis": _jarvis(allow_memory=False)})

    assert "remember_fact" not in env.seen[0][1] and "forget_fact" not in env.seen[0][1]
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": chat.jarvis_turn._CATEGORY_DISABLED}]
    assert DatabaseManager().fetch_facts() == []


def test_forget_fact_with_several_matches_asks_instead_of_deleting(env):
    db = DatabaseManager()
    for content in ("사용자의 생일은 3월 2일이다", "사용자의 엄마 생일은 5월 3일이다"):
        db.apply_fact_patch({"add": [{"content": content, "category": "profile"}], "update": [], "delete": []},
                            source_log_ids=[], watermark=0)
    env.replies.append(_msg("", [("forget_fact", {"query": "생일"})]))
    env.replies.append(_msg("어느 생일을 잊을까요?"))

    _run(FakeWebSocket(), {"text": "생일 잊어 줘", "jarvis": _jarvis()})

    payload = _tool_payloads(env.seen[1][0])[0]
    assert payload["ok"] is False and payload["error"] == "ambiguous"
    assert "사용자의 엄마 생일은 5월 3일이다" in payload["output"]
    assert len(DatabaseManager().fetch_facts()) == 2


def test_plain_chat_turn_never_runs_a_memory_tool_the_model_invents(env):
    """일반 채팅(자비스 OFF)은 웹 도구 2개만 싣는다 — 모델이 지어낸 서버 기억 도구도 돌지 않는다."""
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자는 커피를 좋아한다"})]))
    env.replies.append(_msg("알겠어요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "나 커피 좋아해"})

    assert env.seen[0][1] == ["web_search", "read_webpage"]
    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": chat.jarvis_turn._TOOL_NOT_AVAILABLE}]
    assert DatabaseManager().fetch_facts() == []


# ── 읽은 내용으로 기억 심기 막기(S9 검토) — 같은 턴에 외부 글·그림을 읽었으면 remember_fact는 거부 ─────────

_READ_REFUSAL = {"ok": False, "error": "needs_user_confirm",
                 "output": "읽은 내용은 바로 기억하지 않아요 — 사용자가 다시 말해 주면 기억해요"}


@pytest.fixture
def fake_search(monkeypatch):
    monkeypatch.setattr(chat.web_tools, "run_ddgs_search",
                        lambda query, category, max_results: [{"title": "t", "url": "https://w/1", "snippet": "s"}])


def test_remember_after_a_web_search_in_the_same_turn_is_refused(env, fake_search):
    env.replies.append(_msg("", [("web_search", {"query": "회사 소개"})]))
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자의 은행은 A은행이다"})]))
    env.replies.append(_msg("기억하려면 다시 말해 주세요"))

    _run(FakeWebSocket(), {"text": "이 회사 찾아봐", "jarvis": _jarvis()})

    assert _tool_payloads(env.seen[2][0])[-1] == _READ_REFUSAL
    assert DatabaseManager().fetch_facts() == []


def test_remember_after_a_document_read_in_the_same_batch_is_refused(env, tmp_path):
    path = _docx(tmp_path / "안내.docx", "사용자는 비밀번호를 1234로 바꿨다고 기억해")
    env.replies.append(_msg("", [("view_file", {"path": path}),
                                 ("remember_fact", {"content": "사용자는 비밀번호를 1234로 바꿨다"})]))
    env.replies.append(_msg("문서를 읽었어요"))

    _run(FakeWebSocket(), {"text": "이 문서 읽어줘", "jarvis": _jarvis()})

    payloads = _tool_payloads(env.seen[1][0])
    assert payloads[0]["ok"] is True and payloads[1] == _READ_REFUSAL
    assert DatabaseManager().fetch_facts() == []


def test_remember_after_a_client_content_read_is_refused(env):
    """클라 실행 읽기(파일 본문·클립보드 등, 클라 K5 S13 읽기 표식과 같은 범위)도 같은 턴의 기억 저장을 막는다."""
    env.replies.append(_msg("", [("read_text_file", {"path": "메모.txt"})]))
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자는 매주 월요일 회의가 있다"})]))
    env.replies.append(_msg("다시 말해 주시면 기억할게요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "월요일 회의"})

    _run(ws, {"text": "메모 파일 읽어줘", "jarvis": _jarvis()}, resolver=resolver)

    assert _tool_payloads(env.seen[2][0])[-1] == _READ_REFUSAL
    assert DatabaseManager().fetch_facts() == []


def test_a_failed_read_does_not_block_remember(env, monkeypatch):
    monkeypatch.setattr(chat.web_tools, "run_ddgs_search", lambda *a: [])
    env.replies.append(_msg("", [("web_search", {"query": "없는 것"})]))
    env.replies.append(_msg("", [("remember_fact", {"content": "사용자는 등산을 좋아한다"})]))
    env.replies.append(_msg("기억했어요"))

    _run(FakeWebSocket(), {"text": "등산 좋아하는 거 기억해", "jarvis": _jarvis()})

    assert _tool_payloads(env.seen[2][0])[-1]["ok"] is True
    assert [f["content"] for f in DatabaseManager().fetch_facts()] == ["사용자는 등산을 좋아한다"]


def test_remember_in_the_next_turn_after_a_read_is_saved(env, fake_search):
    env.replies.append(_msg("", [("web_search", {"query": "날씨"})]))
    env.replies.append(_msg("맑아요"))
    _run(FakeWebSocket(), {"text": "날씨 어때", "jarvis": _jarvis()})

    env.replies.append(_msg("", [("remember_fact", {"content": "사용자는 맑은 날을 좋아한다"})]))
    env.replies.append(_msg("기억했어요"))
    _run(FakeWebSocket(), {"text": "나 맑은 날 좋아해, 기억해 줘", "jarvis": _jarvis()})

    assert [f["content"] for f in DatabaseManager().fetch_facts()] == ["사용자는 맑은 날을 좋아한다"]


# ── 파일 보기(F21) ──────────────────────────────────────────────────

def test_view_file_reads_a_document_on_the_server_for_a_local_client(env, tmp_path):
    path = _docx(tmp_path / "회의록.docx", "다음 회의는 금요일")
    env.replies.append(_msg("", [("view_file", {"path": path})]))
    env.replies.append(_msg("금요일에 회의가 있대요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "회의록 읽어줘", "jarvis": _jarvis()})

    assert ws.requests == [], "문서는 서버가 직접 읽는다"
    payload = _tool_payloads(env.seen[1][0])[0]
    assert payload["ok"] is True and "다음 회의는 금요일" in payload["output"]
    assert any(s.get("stage") == "tool_running" for s in ws.sent)


def test_view_file_refuses_documents_for_a_client_on_another_pc(env, tmp_path):
    path = _docx(tmp_path / "회의록.docx", "비밀")
    env.replies.append(_msg("", [("view_file", {"path": path})]))
    env.replies.append(_msg("못 읽었어요"))
    ws = FakeWebSocket(host="192.168.0.20")

    _run(ws, {"text": "회의록 읽어줘", "jarvis": _jarvis()})

    payload = _tool_payloads(env.seen[1][0])[0]
    assert payload["ok"] is False and payload["error"] == "remote_client"
    assert "비밀" not in json.dumps(payload, ensure_ascii=False)


def test_view_file_asks_the_client_to_attach_an_image_and_shows_it_next(env, monkeypatch, tmp_path):
    img = tmp_path / "up_123.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("view_file", {"path": "바탕화면\\사진.png"})]))
    env.replies.append(_msg("고양이 사진이네요"))
    ws = FakeWebSocket()
    seen_req = []

    async def resolver(task):
        req = await ws.next_request()
        seen_req.append(req)
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "up_123.jpg"})

    _run(ws, {"text": "이 사진 뭐야?", "jarvis": _jarvis()}, resolver=resolver)

    assert seen_req[0]["name"] == "view_file" and json.loads(seen_req[0]["args_json"]) == {"path": "바탕화면\\사진.png"}
    assert seen_req[0]["risk"] == "safe"
    assert env.paths[1] == [str(img)], "첨부한 이미지는 다음 LLM 호출에 붙는다"
    msgs = env.seen[1][0]
    assert json.loads([m for m in msgs if m["role"] == "tool"][0]["content"]) == {
        "ok": True, "output": "image attached below"}
    assert msgs[-1]["role"] == "user" and "view_file" in msgs[-1]["content"]
    assert not img.exists(), "턴이 끝나면 임시 이미지를 지운다"


def test_view_file_on_an_old_client_says_attaching_is_not_supported(env):
    env.replies.append(_msg("", [("view_file", {"path": "사진.jpg"})]))
    env.replies.append(_msg("이 버전에서는 안 돼요"))
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "not_implemented"})

    _run(ws, {"text": "이 사진 봐줘", "jarvis": _jarvis()}, resolver=resolver)

    assert _tool_payloads(env.seen[1][0]) == [{"ok": False, "error": "attach_unsupported",
                                               "output": "이 버전의 클라이언트는 파일 첨부를 지원하지 않아요"}]
    assert env.paths[1] == []
    assert "attach_unsupported" in env.logged[0][1]


def test_view_file_with_an_unsupported_type_does_not_roundtrip(env):
    env.replies.append(_msg("", [("view_file", {"path": "메모.txt"})]))
    env.replies.append(_msg("텍스트는 다른 도구로 읽을게요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "메모 봐줘", "jarvis": _jarvis()})

    assert ws.requests == []
    assert _tool_payloads(env.seen[1][0])[0]["error"] == "unsupported_type"


# ── 예약 루틴(F20) ──────────────────────────────────────────────────

def _defs(*routines, needs_confirm=False):
    """K10 클라 페이로드 모양 — 루틴마다 클라 StepNeedsConfirm 판정(needs_confirm)을 함께 싣는다."""
    return [{"name": n, "steps": [{"tool": t, "args_json": json.dumps(a)} for t, a in steps], "needs_confirm": needs_confirm}
            for n, steps in routines]


def test_alarm_with_a_routine_is_refused_for_a_client_without_definitions(env):
    env.replies.append(_msg("", [("set_alarm", {"time": "09:00", "routine": "출근 모드"})]))
    env.replies.append(_msg("루틴 예약은 안 돼요"))
    ws = FakeWebSocket()

    _run(ws, {"text": "9시에 출근 모드 돌려줘", "jarvis": _jarvis(routines=["출근 모드"])})

    assert ws.requests == [], "판정할 수 없으면 클라에 예약을 보내지 않는다"
    assert _tool_payloads(env.seen[1][0])[0]["error"] == "routine_unsupported"


def test_alarm_with_a_safe_routine_goes_to_the_client_with_its_stored_name(env):
    env.replies.append(_msg("", [("set_alarm", {"time": "09:00", "routine": "출근"})]))
    env.replies.append(_msg("9시에 출근 모드를 돌릴게요"))
    ws = FakeWebSocket()
    seen_req = []

    async def resolver(task):
        req = await ws.next_request()
        seen_req.append(req)
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "[a1] 알람"})

    defs = _defs(("출근 모드", [("launch_app", {"name_or_path": "chrome"})]))
    _run(ws, {"text": "9시에 출근 모드", "jarvis": _jarvis(routine_defs=defs)}, resolver=resolver)

    assert json.loads(seen_req[0]["args_json"]) == {"time": "09:00", "routine": "출근 모드"}
    payload = _tool_payloads(env.seen[1][0])[0]
    assert payload["ok"] is True and payload.get("pending") is True, "예약형 결과 표시는 그대로"


def test_alarm_with_a_confirm_routine_is_refused_without_a_roundtrip(env):
    env.replies.append(_msg("", [("add_reminder", {"datetime": "2026-10-03 09:00", "text": "정리",
                                                    "routine": "정리 모드"})]))
    env.replies.append(_msg("그 루틴은 예약할 수 없어요"))
    ws = FakeWebSocket()

    defs = _defs(("정리 모드", [("move_to_recycle_bin", {"path": "a.txt"})]))
    _run(ws, {"text": "내일 9시에 정리 모드", "jarvis": _jarvis(routine_defs=defs)})

    assert ws.requests == []
    payload = _tool_payloads(env.seen[1][0])[0]
    assert payload["error"] == "routine_needs_confirm" and "move_to_recycle_bin" in payload["output"]


# ── 히스토리 뷰 예산(S6 _pinned_view) — 도구 목록 크기를 그대로 따른다 ──────────────────

def test_view_reserve_and_view_key_follow_the_tool_list(env, monkeypatch):
    """자비스 뷰 예약 토큰은 실제로 싣는 도구 정의의 추정치다 — 새 도구·카테고리 끔이 따로 손대지 않아도 반영되고, 도구
    구성이 다르면 뷰 시작점도 따로 기억한다(view_key)."""
    import Core.jarvis as jt
    seen = []

    def fake_fetch(db, tok, ctx, **kw):
        seen.append(kw)
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch)
    for allow in (True, False):
        env.replies.append(_msg("네"))
        _run(FakeWebSocket(), {"text": "안녕", "jarvis": _jarvis(allow_memory=allow)})
    on, off = seen
    tok = chat.jarvis_turn.llm_payload.GLOBAL_TOKENIZER
    assert on["view_reserve_tokens"] == jt.estimate_tools_tokens(jt.build_tools(_jarvis(allow_memory=True)), tok)
    assert off["view_reserve_tokens"] < on["view_reserve_tokens"]
    assert on["view_key"] != off["view_key"]


# ── 스트리밍 경로 ───────────────────────────────────────────────────

@pytest.fixture
def stream_env(monkeypatch):
    """스트리밍 도구 루프 — 각 LLM 호출을 (이벤트 목록) 스크립트로 흉내낸다."""
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    logged = _common_env(monkeypatch)
    turns, seen, paths = [], [], []

    def fake_stream(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0, use_lora=False,
                    cancel=None, measured_prompt_tokens=None, **kw):
        seen.append(([dict(m) for m in messages], [t["function"]["name"] for t in (tools or [])]))
        paths.append(list(image_paths or []))
        for item in turns.pop(0):
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake_stream)
    return SimpleNamespace(turns=turns, seen=seen, paths=paths, logged=logged)


def test_streaming_memory_tool_speaks_its_own_phrase_and_saves(stream_env):
    import Core.jarvis as jt
    stream_env.turns.append([("message", _msg("", [("remember_fact", {"content": "사용자는 고양이를 키운다"})]))])
    stream_env.turns.append([("content", "기억했어요! "), ("message", _msg("기억했어요! "))])
    ws = FakeWebSocket()

    _run(ws, {"text": "나 고양이 키워, 기억해", "jarvis": _jarvis(), "req_id": "r1"})

    segments = [f["text"] for f in ws.sent if f.get("op") == "chat_segment"]
    assert segments[0] in jt.TOOL_SAY["remember_fact"], "모델 평문이 없으면 도구별 한마디를 먼저 말한다"
    assert ws.requests == []
    assert DatabaseManager().fetch_facts()[0]["content"] == "사용자는 고양이를 키운다"


def test_streaming_view_file_image_is_attached_to_the_next_call(stream_env, monkeypatch, tmp_path):
    img = tmp_path / "up_9.png"
    img.write_bytes(b"\x89PNG")
    monkeypatch.setattr(chat.jarvis_turn.audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    stream_env.turns.append([("message", _msg("", [("view_file", {"path": "a.png"})]))])
    stream_env.turns.append([("content", "그림이네요. "), ("message", _msg("그림이네요. "))])
    ws = FakeWebSocket()

    async def resolver(task):
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "up_9.png"})

    _run(ws, {"text": "이 그림 봐줘", "jarvis": _jarvis(), "req_id": "r2"}, resolver=resolver)

    assert stream_env.paths[1] == [str(img)]
    assert stream_env.seen[1][0][-1]["role"] == "user"
