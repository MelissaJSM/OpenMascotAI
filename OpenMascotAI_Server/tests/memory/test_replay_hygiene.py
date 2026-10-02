# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_replay_hygiene.py
# 자비스 히스토리 뷰 정리(묶음 S12, 글래스 실측 2026-10-02) — 복원 뷰에서 이번 턴과 어긋나 본보기가 되는 쌍을 뺀다:
#   이번 턴 도구 목록에 없는 도구의 왕복(안경 = 도구 부분집합), 기기에서 안 돼 실패만 한 왕복(unsupported 등), 옛 형식(요약 줄만
#   있고 toolTurn이 없는) 자비스 턴, 도구 없이 완료만 말한 쌍, 지난 "도구가 없어요" 답. 일반 채팅 뷰와 DB 경계는 그대로다.
# EN: Jarvis replay-view hygiene — drops history pairs that would act as bad exemplars for this turn's tool set.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import Core.memory.facts as memory
import Core.memory.tool_turn as tt
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


def _turn(name, args, result, final="했어요!"):
    msgs = [{"role": "assistant", "content": "", "tool_calls": [
                {"id": "c1", "type": "function", "function": {"name": name, "arguments": json.dumps(args, ensure_ascii=False)}}]},
            {"role": "tool", "tool_call_id": "c1", "content": json.dumps(result, ensure_ascii=False)}]
    return tt.serialize_tool_turn(msgs, final)


def _pair(i, user, assistant, tool_turn=None):
    return {"id": i, "user": user, "assistant": assistant, "toolTurn": tool_turn}


TIMER = _turn("set_timer", {"seconds": 30}, {"ok": True, "output": "타이머 '타이머' 30초 (id 1)", "pending": True},
              "네, 30초 타이머 맞춰놨어요!")
NOTEPAD = _turn("launch_app", {"name_or_path": "notepad"}, {"ok": True, "output": "launched notepad"}, "메모장 켰어요!")
GLASS_NAMES = frozenset({"set_timer", "cancel_timer", "set_volume", "web_search", "read_webpage"})


def test_keeps_tool_turns_whose_tools_are_offered_this_turn():
    assert memory.replay_keep(_pair(1, "타이머 30초 맞춰줘", "네, 30초 타이머 맞춰놨어요!\n[도구] set_timer(seconds=30) ok", TIMER),
                              GLASS_NAMES)


def test_drops_tool_turns_with_tools_missing_from_this_turn():
    """안경(도구 부분집합)의 기록에 PC에서 부른 launch_app 왕복 — 이번 턴 목록에 없는 도구는 되살리지 않는다."""
    pc = _pair(1, "메모장 켜줘", "메모장 켰어요!\n[도구] launch_app(name_or_path=notepad) ok", NOTEPAD)
    assert not memory.replay_keep(pc, GLASS_NAMES)
    assert memory.replay_keep(pc, GLASS_NAMES | {"launch_app"})
    assert memory.replay_keep(pc, None)                       # 목록을 모르면(None) 거르지 않는다


@pytest.mark.parametrize("error, kept", [("unsupported", False), ("not_implemented", False),
                                         ("tool_not_available", False), ("category_disabled", False),
                                         ("timeout", True), ("denied_by_user", True)])
def test_drops_tool_turns_that_only_failed_for_being_unavailable(error, kept):
    """기기에서 안 돼 실패만 한 왕복(안경의 unsupported)은 다른 기기·설정에서 '이건 안 된다'는 본보기가 된다 — 진짜 실패는 남긴다."""
    failed = _turn("set_volume", {"level": 30}, {"ok": False, "error": error}, "죄송해요, 못 했어요.")
    assert memory.replay_keep(_pair(1, "소리 30으로 해줘", "죄송해요, 못 했어요.", failed), GLASS_NAMES) is kept


def test_drops_old_format_jarvis_turn_without_tool_turn():
    """toolTurn이 생기기 전(2026-09-24 이전) 자비스 턴 — 요약 줄만 있어 뷰에서는 '명령 → 했어요' 평문 쌍이 된다."""
    old = _pair(1, "볼륨 30으로 맞춰줘", "볼륨 30으로 맞췄어요.\n[도구] set_volume(level=30) ok")
    assert not memory.replay_keep(old, None)


def test_drops_plain_false_completion_pairs():
    """도구 없이 '맞춰놨어요'만 남은 쌍 — 한 번 기록되면 다음 턴의 본보기가 된다(허위 완료 연쇄)."""
    assert not memory.replay_keep(_pair(1, "타이머60초맞춰줘", "네, 60초 타이머 맞춰놨어요!"), GLASS_NAMES)


def test_drops_stale_capability_refusals():
    """그때 꺼져 있던 도구의 '도구가 없어요' 답 — 지금 도구 목록이 기준이다(같은 답을 되풀이하던 실측)."""
    assert not memory.replay_keep(_pair(1, "서울 날씨 어때?", "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요."),
                                  GLASS_NAMES)


@pytest.mark.parametrize("user, assistant", [
    ("고마워", "천만에요! 또 필요하면 불러주세요."),
    ("타이머는 어떻게 맞춰?", "'타이머 30초 맞춰줘'처럼 말씀하시면 돼요."),
    ("오늘 뭐 했어?", "저는 하루 종일 멜리사님 기다렸어요!"),
])
def test_keeps_ordinary_conversation(user, assistant):
    assert memory.replay_keep(_pair(1, user, assistant), GLASS_NAMES)


@pytest.mark.parametrize("assistant", ["띠링! 30초 타이머 끝났어요!", "멜리사님, 코딩 중이시네요!"])
def test_drops_background_utterances_from_the_jarvis_view(assistant):
    """관찰·알림이 먼저 건넨 말(배경 발화)은 자비스 뷰에서 뺀다 — 학습 0건이고 "타이머 끝났어요"를 흉내 낸다(파인튜닝 점검 H3)."""
    assert not memory.replay_keep(_pair(1, memory.BACKGROUND_EVENT_USER, assistant), GLASS_NAMES)


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    memory.reset_view_anchors()
    yield DatabaseManager()
    memory.reset_view_anchors()


def _seed_mixed(db):
    db.insert_log("메모장 켜줘", "메모장 켰어요!\n[도구] launch_app(name_or_path=notepad) ok", "neutral", tool_turn=NOTEPAD)
    db.insert_log("타이머 30초 맞춰줘", "네, 30초 타이머 맞춰놨어요!\n[도구] set_timer(seconds=30) ok", "neutral", tool_turn=TIMER)
    db.insert_log("서울 날씨 어때?", "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.", "neutral")
    db.insert_log(memory.BACKGROUND_EVENT_USER, "띠링! 30초 타이머 끝났어요!", "happy")
    db.insert_log("고마워", "천만에요!", "happy")


def test_fetch_chat_context_replay_view_applies_hygiene_for_this_turn_tools(db):
    _seed_mixed(db)
    info = {}
    hist, _ = memory.fetch_chat_context(db, None, 13312, view_reserve_tokens=10, replay_tools=True,
                                        replay_names=GLASS_NAMES, view_key="glass", view_info=info)
    users = [m["content"] for m in hist if m["role"] == "user"]
    assert users == ["타이머 30초 맞춰줘", "고마워"]                    # PC 왕복·지난 거절이 빠졌다
    assert any(m.get("tool_calls") for m in hist)
    # 컨텍스트 가드가 떨굴 블록(user 경계)과 뷰 시작점 장부(ids)가 같은 쌍을 가리킨다
    assert len(memory.history_block_sizes(hist)) == len(info["ids"]) == 2
    assert info["ids"] == [2, 5]


def test_fetch_chat_context_replay_without_names_and_plain_view_are_unchanged(db):
    _seed_mixed(db)
    plain, _ = memory.fetch_chat_context(db, None, 13312)
    assert [m["content"] for m in plain if m["role"] == "user"] == ["메모장 켜줘", "타이머 30초 맞춰줘", "서울 날씨 어때?",
                                                                     memory.BACKGROUND_EVENT_NOTE, "고마워"]
    # replay_names가 없으면 도구 목록 규칙은 쓰지 않는다(목록을 모른다) — 기록 오염 규칙(지난 거절)만 적용
    hist, _ = memory.fetch_chat_context(db, None, 13312, replay_tools=True)
    assert [m["content"] for m in hist if m["role"] == "user"] == ["메모장 켜줘", "타이머 30초 맞춰줘", "고마워"]
    assert db.fetch_memory_state()["window_start_log_id"] == 0          # DB 경계는 그대로



def test_prompt_views_strip_the_not_executed_note_line():
    """가드가 붙인 표시 줄은 로그에만 — 프롬프트 히스토리에서는 [도구] 요약 줄처럼 걷어낸다(형식 모방 방지)."""
    from Core.jarvis.done_guard import NOT_EXECUTED_NOTE
    assert memory.strip_tool_summary("네, 맞춰놨어요!\n" + NOT_EXECUTED_NOTE) == "네, 맞춰놨어요!"
    assert memory.strip_tool_summary("앞 문장 " + NOT_EXECUTED_NOTE + " 뒤 문장") == "앞 문장 " + NOT_EXECUTED_NOTE + " 뒤 문장"



def test_replayed_scheduled_results_drop_pending_and_note():
    """예약형 도구 결과의 pending·note는 이번 턴의 지어내기 방지용 — 기록으로 되살릴 때는 뺀다(학습 데이터 0건, 파인튜닝 점검)."""
    msgs = tt.replay_messages(TIMER, "")
    tool = json.loads(next(m for m in msgs if m["role"] == "tool")["content"])
    assert tool == {"ok": True, "output": "타이머 '타이머' 30초 (id 1)"}
    assert '"pending": true' in tt.deserialize_tool_turn(TIMER)["messages"][1]["content"]       # DB 원문은 그대로
    plain = _turn("set_timer", {"seconds": 30}, {"ok": True, "output": "타이머 '타이머' 30초 (id 1)"}, "네, 30초 타이머 맞춰놨어요!")
    assert tt.replay_tokens(TIMER) == tt.replay_tokens(plain)          # 뷰 축소도 뺀 크기로 센다


def _seed_numbered(db, start, end):
    for i in range(start, end + 1):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")


def test_jarvis_view_pair_cap_jumps_in_chunks_and_stays_pinned(db, monkeypatch):
    """자비스 뷰 쌍 수 상한(JARVIS_HISTORY_MAX_PAIRS) — 넘칠 때만 상한의 VIEW_CHUNK_RATIO만큼으로 한 번에 줄이고 그 시작점을 고정한다
    (매 턴 한 쌍씩 밀면 KV 프리픽스가 매 턴 깨진다, 보고서 P1). 일반 채팅 뷰에는 상한이 없다."""
    monkeypatch.setattr(server_config.LLM, "JARVIS_HISTORY_MAX_PAIRS", 8, raising=False)
    _seed_numbered(db, 1, 20)
    firsts, counts = [], []
    for turn in range(21, 25):
        hist, _ = memory.fetch_chat_context(db, None, 13312, view_reserve_tokens=10, replay_tools=True, view_key="k")
        firsts.append(hist[0]["content"])
        counts.append(len(hist) // 2)
        _seed_numbered(db, turn, turn)
    # 첫 턴: 20쌍 > 8 → 8×0.75=6쌍(u015..u020). 다음 두 턴은 7·8쌍으로 같은 시작점, 9쌍이 되는 턴에 다시 6쌍으로 옮긴다
    assert firsts == ["u015", "u015", "u015", "u018"] and counts == [6, 7, 8, 6]
    plain, _ = memory.fetch_chat_context(db, None, 13312)
    assert len(plain) // 2 == 24



@pytest.mark.parametrize("user, assistant", [
    ("요즘 뉴스 봤어?", "저는 실시간 정보를 볼 수 없어서 잘 몰라요."),
    ("넌 검색할 수 있어?", "지금은 검색할 수 없어요."),
    ("문 좀 열어줘", "네, 열어 드릴게요!"),
    ("TV 꺼줘", "죄송해요, TV를 끄는 기능이 없어요."),
])
def test_keeps_chat_pairs_that_only_sound_like_refusals_or_promises(user, assistant):
    """'못 해요'·'드릴게요' 꼴이라도 사용자 발화가 도구 요청(또는 검색할 정보 질문)이 아니면 자비스 뷰에서 빼지 않는다(검토 사소 a)."""
    assert memory.replay_keep(_pair(1, user, assistant), GLASS_NAMES)



# ── 묶음 S13: 꼬리 붙은 턴 · 조회만 하고 완료를 말한 왕복 · 다른 기기 거절 ─────────────────────────────────────────────
from Core.jarvis.done_guard import NOT_EXECUTED_NOTE

PC_NAMES = frozenset({"set_timer", "cancel_timer", "list_timers", "launch_app", "is_running", "web_search", "read_webpage"})


def _turn_many(calls, final):
    msgs = []
    for i, (name, args, result) in enumerate(calls):
        msgs.append({"role": "assistant", "content": "", "tool_calls": [
            {"id": f"c{i}", "type": "function", "function": {"name": name, "arguments": json.dumps(args, ensure_ascii=False)}}]})
        msgs.append({"role": "tool", "tool_call_id": f"c{i}", "content": json.dumps(result, ensure_ascii=False)})
    return tt.serialize_tool_turn(msgs, final)


def test_drops_pairs_the_guard_marked_as_not_executed():
    """가드가 꼬리를 붙인 턴(로그 assistant에 표시 줄이 따로 있다)은 도구 왕복이 있든 없든 본보기에서 뺀다."""
    plain = _pair(1, "타이머 30초 맞춰줘", f"30초 타이머 돌려놨어요!\n{NOT_EXECUTED_NOTE}")
    assert not memory.replay_keep(plain, PC_NAMES)
    lookup = _turn_many([("list_timers", {}, {"ok": True, "output": "타이머 없음"})], "30초 타이머 돌려놨어요!")
    marked = _pair(2, "타이머 30초 맞춰줘", f"30초 타이머 돌려놨어요!\n{NOT_EXECUTED_NOTE}\n[도구] list_timers() ok", lookup)
    assert not memory.replay_keep(marked, PC_NAMES)


def test_drops_round_trips_that_only_looked_up_and_then_claimed_done():
    """행동 요청에 조회 도구만 돌고 마무리 답이 완료를 말한 왕복(묶음 S13 2차 검사와 같은 기준) — 실제 실행 없는 완료의 본보기."""
    lookup = _turn_many([("list_timers", {}, {"ok": True, "output": "타이머 없음"})], "30초 타이머 맞춰놨어요!")
    assert not memory.replay_keep(_pair(1, "타이머 30초 맞춰줘", "30초 타이머 맞춰놨어요!\n[도구] list_timers() ok", lookup),
                                  PC_NAMES)
    failed = _turn_many([("set_timer", {"seconds": 30}, {"ok": False, "error": "timeout"})], "30초 타이머 맞췄어요!")
    assert not memory.replay_keep(_pair(2, "타이머 30초 맞춰줘", "30초 타이머 맞췄어요!", failed), PC_NAMES)


def test_keeps_round_trips_whose_claims_the_tools_back():
    done = _turn_many([("list_timers", {}, {"ok": True, "output": "없음"}),
                       ("set_timer", {"seconds": 30}, {"ok": True, "output": "타이머 30초"})], "30초 타이머 맞춰놨어요!")
    assert memory.replay_keep(_pair(1, "타이머 30초 맞춰줘", "30초 타이머 맞춰놨어요!", done), PC_NAMES)
    running = _turn_many([("is_running", {"name": "notepad"}, {"ok": True, "output": "running"})], "메모장 이미 켜져 있어요!")
    assert memory.replay_keep(_pair(2, "메모장 켜줘", "메모장 이미 켜져 있어요!", running), PC_NAMES)
    listed = _turn_many([("list_timers", {}, {"ok": True, "output": "[1] 30초"})], "타이머 하나 돌아가요.")
    assert memory.replay_keep(_pair(3, "타이머 목록 보여줘", "타이머 하나 돌아가요.", listed), PC_NAMES)


def test_device_refusals_stay_only_while_the_target_tools_are_still_missing():
    """다른 기기의 거절("이 기기에서는 … 수 없어요. PC에서 말하면 돼요")은 지금 목록에 대상 도구가 있으면(PC) 빼고, 지금도 없으면
    (같은 안경) 맞는 답이라 남긴다. 목록을 모르면 종전처럼 뺀다."""
    refusal = _pair(1, "크롬 열어줘", "이 기기에서는 앱을 열 수 없어요. PC에서 말씀하시면 돼요!")
    assert not memory.replay_keep(refusal, PC_NAMES)
    assert memory.replay_keep(refusal, GLASS_NAMES)
    assert not memory.replay_keep(refusal, None)
    weather = _pair(2, "서울 날씨 어때?", "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.")
    assert memory.replay_keep(weather, frozenset({"set_timer"}))        # 지금도 웹 검색이 없다 — 맞는 답
    assert not memory.replay_keep(weather, GLASS_NAMES)                  # 지금은 있다 — 지난 거절은 뺀다



def test_drops_round_trips_whose_server_fallback_claimed_done_without_any_success():
    """도구가 전부 실패했는데 서버가 대신 "요청하신 작업을 처리했어요."라고 남긴 옛 왕복은 요청 판정과 무관하게 완료가 아니다 —
    뺀다. 성공이 있으면 남기고, 새 실패 보고("하지 못했어요")는 정직한 실패라 남긴다."""
    from Core.jarvis.say import EMPTY_FINAL_DONE, EMPTY_FINAL_FAILED
    failed = _turn_many([("set_volume", {"level": 30}, {"ok": False, "error": "timeout"})], EMPTY_FINAL_DONE)
    assert not memory.replay_keep(_pair(1, "볼륨?", EMPTY_FINAL_DONE, failed), PC_NAMES | {"set_volume"})
    worked = _turn_many([("launch_app", {"name_or_path": "notepad"}, {"ok": True, "output": "launched"})], EMPTY_FINAL_DONE)
    assert memory.replay_keep(_pair(2, "메모장", EMPTY_FINAL_DONE, worked), PC_NAMES)
    honest = _turn_many([("set_volume", {"level": 30}, {"ok": False, "error": "timeout"})],
                        f"{EMPTY_FINAL_FAILED} 응답이 없었어요.")
    assert memory.replay_keep(_pair(3, "볼륨 30으로 해줘", f"{EMPTY_FINAL_FAILED} 응답이 없었어요.", honest),
                              PC_NAMES | {"set_volume"})
