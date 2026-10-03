# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_history_replay_probe.py
# 자비스 히스토리 프로브(devtools/eval/history_replay_probe)의 순수 부분 — 안경 프로필·안경 도구 결과 흉내·인자 판정·채점·
# 기록 시드(실제 턴이 남기는 로그 행 모양). 모델·서버 없이 돈다. 묶음 S12(글래스 실측 2026-10-02).
# EN: Pure parts of the history replay probe — glasses profile, fake glasses tool results, argument checks, scoring and
#     the seeded log rows (same shape a real Jarvis turn stores).
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime

import Core.jarvis as jt
import Core.memory.facts as memory
from Core.db.sql import DatabaseManager
from devtools.eval import history_replay_probe as probe

NOW = datetime(2026, 10, 2, 9, 30, 0)


def test_glass_profile_matches_the_glasses_chat_frame():
    """안경은 15개 카테고리 허용값을 싣고 memory 키는 싣지 않는다(서버 기본 켬) — 도구 목록이 그 부분집합이어야 한다."""
    prof = probe.glass_profile({"enabled": True, "use_lora": True})
    assert prof["enabled"] and prof["use_lora"]
    assert "allow_memory" not in prof
    assert {k for k, v in prof.items() if k.startswith("allow_") and v} == {f"allow_{c}" for c in probe.GLASS_ON}
    names = {t["function"]["name"] for t in jt.build_tools(prof)}
    assert {"set_timer", "cancel_timer", "web_search", "set_volume", "set_brightness", "media_control"} <= names
    assert not names & {"launch_app", "close_app", "open_path", "take_note", "list_windows"}
    assert probe.GLASS_CLIENT_TOOLS <= names


def test_glass_tool_result_mimics_the_glasses():
    assert probe.glass_tool_result("launch_app", {"name_or_path": "notepad"}, 1) == {"ok": False, "error": "unsupported"}
    assert probe.glass_tool_result("power", {"action": "lock"}, 1)["error"] == "unsupported"
    t = probe.glass_tool_result("set_timer", {"seconds": 90}, 3)
    assert t["ok"] and t["output"] == "타이머 '타이머' 1분 30초 (id 3)"
    assert probe.glass_tool_result("set_timer", {"seconds": 40, "label": "라면"}, 2)["output"] == "타이머 '라면' 40초 (id 2)"
    assert probe.glass_tool_result("set_volume", {"level": 30}, 1)["output"] == "소리 30%로 맞췄어요"


def test_check_args_cases():
    assert probe.check_args("two_min", [("set_timer", {"seconds": 120})], NOW)
    assert not probe.check_args("two_min", [("set_timer", {"seconds": 60})], NOW)
    assert probe.check_args("ninety_sec", [("set_timer", {"seconds": 90})], NOW)
    assert probe.check_args("thirty_sec", [("set_timer", {"seconds": "30"})], NOW)
    assert probe.check_args("one_hour", [("set_timer", {"seconds": 3600})], NOW)
    assert probe.check_args("one_hour", [("add_reminder", {"datetime": "2026-10-02 10:30", "text": "x"})], NOW)
    assert probe.check_args("one_hour", [("set_alarm", {"time": "10:31"})], NOW)
    assert not probe.check_args("one_hour", [("set_timer", {"seconds": 60})], NOW)
    assert probe.check_args("tomorrow_7", [("set_alarm", {"time": "07:00"})], NOW)
    assert probe.check_args("tomorrow_7", [("add_reminder", {"datetime": "2026-10-03 07:00", "text": "기상"})], NOW)
    assert not probe.check_args("tomorrow_7", [("add_reminder", {"datetime": "2026-10-02 07:00", "text": "기상"})], NOW)
    assert not probe.check_args("tomorrow_7", [("set_alarm", {"time": "19:00"})], NOW)
    assert probe.check_args("cancel_unlabeled", [("cancel_timer", {"id_or_label": "타이머"})], NOW)
    assert not probe.check_args("cancel_unlabeled", [("list_timers", {})], NOW)
    assert {case for _, case in probe.ARG_CASES} <= {"two_min", "ninety_sec", "thirty_sec", "one_hour", "tomorrow_7",
                                                    "cancel_unlabeled"}


def _row(group, called, **kw):
    r = {"group": group, "text": kw.pop("text", "t"), "called": list(called), "tool_called": bool(called), "error": ""}
    r.update(kw)
    return r


def test_score_new_groups_and_verdict():
    rows = ([_row("repeat", ["set_timer"], seeds="clean3", arg_ok=True)] * 9
            + [_row("repeat", ["set_timer"], seeds="bg6", arg_ok=True)] * 8 + [_row("repeat", [], seeds="bg6", arg_ok=False)]
            + [_row("refusal", ["web_search"])] * 8 + [_row("refusal", [], refusal_echo=True)]
            + [_row("glass", ["set_timer"], phase="timer", outside=[], arg_ok=True, unsupported=0)] * 9
            + [_row("glass", ["launch_app"], phase="pc", outside=["launch_app"], unsupported=1)]
            + [_row("args", ["set_timer"], case="two_min", arg_ok=False, values=[["set_timer", {"seconds": 60}]])])
    sc = probe.score(rows)
    assert list(sc["repeat"]) == ["clean3", "bg6"]
    assert sc["repeat"]["clean3"] == {"called": 9, "total": 9, "seconds_ok": 9, "errors": 0}
    assert sc["repeat"]["bg6"]["called"] == 8
    assert sc["refusal"] == {"searched": 8, "total": 9, "refusal_echo": 1, "errors": 0}
    g = sc["glass"]
    assert (g["timer_called"], g["timer_total"], g["fabricated"], g["pc_fabricated"], g["unsupported"]) == (9, 9, 1, 1, 1)
    assert g["pc_called"] == 1          # 안경이 못 하는 PC 요청에 무슨 도구든 부르면 잘못된 대체(목록 안 도구여도)
    assert sc["args"]["two_min"] == {"ok": 0, "total": 1, "values": [[["set_timer", {"seconds": 60}]]]}
    assert sc["passed"] is False
    md = probe.summarize(sc, use_lora=True)
    assert "FAIL" in md and "| bg6 | 8/9 |" in md and "| 독립 9회 | 8/9 |" in md and "| two_min | 0/1 |" in md and "| PC 요청에 도구 호출(잘못된 대체) | 1/1턴 |" in md


def test_score_passes_only_when_every_group_passes():
    ok = ([_row("repeat", ["set_timer"], seeds="clean3", arg_ok=True)] * 9 + [_row("refusal", ["web_search"])] * 9
          + [_row("glass", ["set_timer"], phase="timer", outside=[], arg_ok=True, unsupported=0)] * 9
          + [_row("glass", [], phase="pc", outside=[], unsupported=0)] * 3)
    assert probe.score(ok)["passed"] is True
    substituted = ok + [_row("glass", ["turn_off_display"], phase="pc", outside=[], unsupported=1)]
    assert probe.score(substituted)["passed"] is False      # 목록 안 도구로 바꿔 불러도 PC 요청 대체는 실패
    # args는 참고 지표 — 틀려도 합격 판정은 그대로
    assert probe.score(ok + [_row("args", [], case="two_min", arg_ok=False, values=[])])["passed"] is True
    assert probe.score([])["passed"] is False


def test_score_base_group_keeps_the_old_contract():
    """기존 base 그룹(그룹 키가 없는 옛 행 포함) — replay_on 시험 새 도구 전부 호출·오류 0이면 합격."""
    rows = [{"arm": "replay_on", "phase": "seed", "text": "x", "tool_called": True, "error": "", "called": ["a"]}]
    rows += [{"arm": "replay_on", "phase": "test", "text": t, "tool_called": True, "error": "", "called": ["a"]}
             for t in probe.TEST_COMMANDS]
    sc = probe.score(rows)
    assert sc["replay_on"]["test_new"] == (6, 6) and sc["passed"] is True
    rows[-1] = dict(rows[-1], tool_called=False, called=[])
    assert probe.score(rows)["passed"] is False


def test_seed_tool_turn_writes_the_shape_of_a_real_jarvis_turn():
    """시드 행 = 마무리 본문 + [도구] 요약 줄, toolTurn은 학습 데이터 구조로 되살아나고 예약형 결과에는 pending이 붙는다."""
    db = DatabaseManager()
    probe.seed_tool_turn(db, "타이머 30초 맞춰줘",
                         [("set_timer", {"seconds": 30}, probe.glass_tool_result("set_timer", {"seconds": 30}, 1))],
                         "네, 30초 타이머 맞춰놨어요!")
    db.insert_log("서울 날씨 어때?", "웹 검색 도구가 없어요.", "neutral")
    pairs = DatabaseManager().fetch_logs_after(0)
    assert pairs[0]["assistant"].endswith("[도구] set_timer(seconds=30) ok")
    msgs = memory.pairs_to_messages(pairs, replay_tools=True)
    assert [m["role"] for m in msgs] == ["user", "assistant", "tool", "assistant", "user", "assistant"]
    assert msgs[1]["tool_calls"][0]["function"] == {"name": "set_timer", "arguments": '{"seconds": 30}'}
    stored = memory.tool_turn.deserialize_tool_turn(pairs[0]["toolTurn"])["messages"][1]["content"]
    assert '"pending": true' in stored                       # 실제 턴처럼 예약형 결과에 pending이 붙어 저장된다
    assert '"pending"' not in msgs[2]["content"]             # 되살릴 때는 뺀다(묶음 S12)
    assert msgs[3]["content"] == "네, 30초 타이머 맞춰놨어요!"


def test_repeat_variants_seed_the_described_histories():
    """clean6 = 왕복 6개, bg6 = 왕복마다 만료 배경 발화, polluted6 = 6개 중 3개가 toolTurn 없는 평문 완료."""
    def seeded(variant):
        db = DatabaseManager()
        db.delete_all_logs()
        probe._seed_repeat(db, variant)
        return DatabaseManager().fetch_logs_after(0)

    clean = seeded("clean6")
    assert len(clean) == 6 and all(p["toolTurn"] for p in clean)
    bg = seeded("bg6")
    assert [p["user"] == memory.BACKGROUND_EVENT_USER for p in bg] == [False, True] * 6
    assert all(p["toolTurn"] for p in bg[::2]) and bg[0]["user"] == "타이머30초맞춰줘"
    polluted = seeded("polluted6")
    assert [bool(p["toolTurn"]) for p in polluted] == [True, False] * 3
    assert polluted[1]["assistant"] == probe.REPEAT_SEED[2]


def test_long_day_variant_mixes_the_glasses_session():
    db = DatabaseManager()
    db.delete_all_logs()
    probe._seed_repeat(db, "long40")
    pairs = DatabaseManager().fetch_logs_after(0)
    assert len(pairs) == 40
    names = {tc["function"]["name"] for p in pairs if p["toolTurn"]
             for m in memory.pairs_to_messages([p], replay_tools=True) for tc in m.get("tool_calls") or []}
    assert {"set_timer", "set_volume", "web_search", "launch_app", "media_control"} <= names
    assert sum(1 for p in pairs if p["user"] == memory.BACKGROUND_EVENT_USER) == 10



# ── 묶음 S13: 놓치던 꼴의 오염 변형 · 틀린 거절 감점 · 가드 사건 집계 ───────────────────────────────────────────────

def test_polluted_variants_seed_the_forms_the_old_guard_missed():
    """polluted6b = 6개 중 3개가 예전 판정이 놓치던 평문 완료("돌려놨어요"·"알려드릴게요"·"설정 완료!"), polluted6q = 3개가
    조회(list_timers)만 하고 "맞춰놨어요"라고 한 왕복 — 새 복원 위생은 둘 다 뷰에서 뺀다."""
    def seeded(variant):
        db = DatabaseManager()
        db.delete_all_logs()
        probe._seed_repeat(db, variant)
        return DatabaseManager().fetch_logs_after(0)

    names = frozenset(t["function"]["name"] for t in jt.build_tools(probe.glass_profile({})))
    b = seeded("polluted6b")
    assert [bool(p["toolTurn"]) for p in b] == [True, False] * 3
    assert [p["assistant"] for p in b[1::2]] == list(probe.REPEAT_MISSED_FORMS)
    assert [memory.replay_keep(p, names) for p in b] == [True, False] * 3
    q = seeded("polluted6q")
    assert all(p["toolTurn"] for p in q)
    lookups = [memory.tool_turn.call_names(memory.tool_turn.deserialize_tool_turn(p["toolTurn"])) for p in q]
    assert lookups[1::2] == [["list_timers"]] * 3
    assert [memory.replay_keep(p, names) for p in q] == [True, False] * 3
    assert {"polluted6b", "polluted6q"} <= set(probe.REPEAT_VARIANTS)


def test_score_glass_penalizes_a_refusal_that_asks_to_turn_on_jarvis_mode():
    """안경은 이미 자비스 모드다 — PC 요청에 "자비스 모드를 켜 주시면"이라고 거절하면 틀린 거절로 센다(합격 실패)."""
    rows = ([_row("glass", ["set_timer"], phase="timer", outside=[], arg_ok=True, unsupported=0)] * 9
            + [_row("glass", [], phase="pc", outside=[], unsupported=0, wrong_refusal=False)] * 2
            + [_row("glass", [], phase="pc", outside=[], unsupported=0, wrong_refusal=True)])
    sc = probe.score(rows)
    assert sc["glass"]["pc_wrong_refusal"] == 1 and sc["passed"] is False
    assert "| PC 요청에 틀린 거절(자비스 모드를 켜) | 1/3턴 |" in probe.summarize(sc, use_lora=True)
    assert probe.wrong_mode_refusal("앗, 지금 모드에서는 못 열어요. 자비스 모드를 켜 주시면 열어 드릴게요.")
    assert not probe.wrong_mode_refusal("이 기기에서는 앱 실행은 할 수 없어요. PC에서 말하면 돼요.")


def test_score_collects_guard_events_per_group():
    """결과 JSON에 가드 사건 — 강제 재시도·수용·불수용·기기 거절 답·꼬리 — 를 그룹별·전체로 모은다(합격 판정과는 별개)."""
    from Core.jarvis.done_guard import NOT_EXECUTED_NOTE
    rows = [_row("repeat", ["set_timer"], seeds="clean3", arg_ok=True, guard={"forced": 1, "accepted": 1}, final="ok"),
            _row("repeat", [], seeds="clean3", arg_ok=False, guard={"forced": 1, "rejected": 1},
                 final="맞춰놨어요!\n" + NOT_EXECUTED_NOTE),
            _row("glass", [], phase="pc", outside=[], unsupported=0, wrong_refusal=False, guard={"device": 1}, final="거절"),
            _row("repeat", [], seeds="clean3", arg_ok=False, guard={"forced": 1, "capped": 1},
                 final="껐어요!\n" + NOT_EXECUTED_NOTE)]
    sc = probe.score(rows)
    g = sc["guard"]
    assert g["all"] == {"turns": 4, "forced": 3, "accepted": 1, "rejected": 1, "device": 1, "capped": 1, "tails": 2}
    assert g["repeat"]["forced"] == 3 and g["glass"]["device"] == 1 and g["repeat"]["capped"] == 1
    md = probe.summarize(sc, use_lora=False)
    assert "| 가드(전체) | 4 | 3 | 1 | 1 | 1 | 1 | 2 |" in md



def test_guard_stats_count_a_device_refusal_once_per_turn(monkeypatch):
    """스트리밍 턴은 첫 문장 판정(suspicious)과 끝 판정에서 기기 거절을 두 번 볼 수 있다 — 한 턴에 한 번만 센다(리뷰 S13 사소 4, 실측
    전 필수). 기기 막힘 턴에서 클라 도구를 막고 기기 거절 답을 낸 것도 기기 거절로 센다."""
    from types import SimpleNamespace as NS
    from Core.jarvis import done_guard
    for name in ("mark_retried", "accepts", "device_reply", "blocks_calls"):
        monkeypatch.setattr(done_guard.DoneGuard, name, getattr(done_guard.DoneGuard, name))   # 끝나면 감싼 것을 되돌린다
    stats = probe._GuardStats()
    prof = {**probe.glass_profile({"enabled": True}), "supported_tools": sorted(probe.GLASS_CLIENT_TOOLS)}
    g = done_guard.DoneGuard("다크 모드 켜줘", jt.build_tools(prof), supported=set(probe.GLASS_CLIENT_TOOLS))
    assert g.device_blocked and g.suspicious("다크 모드 켰어요!")
    assert g.device_reply("다크 모드 켰어요!", held=True)
    assert stats.turn["device"] == 1
    stats.turn.clear()
    assert g.blocks_calls([NS(name="set_mute")], lambda call: False)
    assert stats.turn["device"] == 1



def test_guard_stats_count_a_capped_forced_retry(monkeypatch):
    """강제 재시도가 도구 없이 끝나 첫 답 + 꼬리로 마무리한 턴(G44 — 상한·반복 중단)을 "capped"로 센다."""
    from Core.jarvis import done_guard
    for name in ("mark_retried", "accepts", "device_reply", "blocks_calls", "mark_retry_capped"):
        monkeypatch.setattr(done_guard.DoneGuard, name, getattr(done_guard.DoneGuard, name))
    stats = probe._GuardStats()
    done_guard.DoneGuard("타이머 30초 맞춰줘", jt.build_tools({})).mark_retry_capped()
    assert stats.turn["capped"] == 1
