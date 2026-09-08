# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_timeline.py
# 관찰 JSON 정규화·검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime, timedelta

from Core.server.observe_gate import FrameMeta
from Core.server.observe_timeline import (
    ACTIVITIES, ACTIVITY_KO, CONFIDENCES, Observation, Segment, Timeline, TimelineStore,
    format_segment, format_segment_ko, normalize_observation, verify_observation,
)

RAW = {"evidence": "observe.py 탭, pytest 로그", "app": "Visual Studio Code", "activity": "coding",
       "subject": "observe.py", "confidence": "high", "same_as_previous": True}


# ── 정규화 ────────────────────────────────────────────────────────────────────

def test_normalize_reads_all_six_fields():
    obs = normalize_observation(RAW)
    assert obs == Observation("observe.py 탭, pytest 로그", "Visual Studio Code", "coding",
                              "observe.py", "high", True)


def test_normalize_downgrades_values_outside_enums():
    obs = normalize_observation({**RAW, "activity": "hacking", "confidence": "sure"})
    assert obs.activity == "unknown" and obs.confidence == "low"


def test_normalize_turns_missing_or_blank_strings_into_unknown():
    obs = normalize_observation({"activity": "video", "confidence": "medium", "same_as_previous": "yes",
                                 "app": "  ", "subject": None})
    assert obs.evidence == "unknown" and obs.app == "unknown" and obs.subject == "unknown"
    assert obs.same_as_previous is True          # truthy 값은 True로


def test_normalize_truncates_long_strings():
    obs = normalize_observation({**RAW, "evidence": "가" * 400, "app": "나" * 200, "subject": "다" * 300})
    assert len(obs.evidence) == 300 and len(obs.app) == 100 and len(obs.subject) == 200


def test_enums_match_spec():
    assert ACTIVITIES == ("coding", "document", "browsing", "video", "game", "chat",
                          "media_edit", "terminal", "idle", "unknown")
    assert CONFIDENCES == ("high", "medium", "low")


def test_normalize_false_same_as_previous_stays_false():
    assert normalize_observation({**RAW, "same_as_previous": False}).same_as_previous is False
    assert normalize_observation({k: v for k, v in RAW.items() if k != "same_as_previous"}).same_as_previous is False


def test_normalize_folds_newlines_and_spaces():
    obs = normalize_observation({**RAW, "evidence": "line1\nline2   [활성 창]  x", "subject": "a\n\nb"})
    assert obs.evidence == "line1 line2 [활성 창] x"
    assert obs.subject == "a b"


def test_normalize_non_string_values_become_unknown():
    obs = normalize_observation({**RAW, "evidence": ["a", "b"], "app": 42, "subject": {"x": 1}})
    assert obs.evidence == "unknown" and obs.app == "unknown" and obs.subject == "unknown"


def test_normalize_keeps_string_at_exact_limit():
    obs = normalize_observation({**RAW, "evidence": "가" * 300})
    assert obs.evidence == "가" * 300
    obs2 = normalize_observation({**RAW, "evidence": "가" * 301})
    assert obs2.evidence == "가" * 300


# ── 검증 ──────────────────────────────────────────────────────────────────────

def test_verify_overrides_app_with_process_name():
    obs = verify_observation(normalize_observation(RAW), FrameMeta("Code", "observe.py - OpenMascotAI"))
    assert obs.app == "Code"


def test_verify_keeps_model_app_without_meta():
    obs = verify_observation(normalize_observation(RAW), FrameMeta())
    assert obs.app == "Visual Studio Code"


def test_verify_title_only_meta_keeps_model_app():
    obs = verify_observation(normalize_observation(RAW), FrameMeta("", "some title"))
    assert obs.app == "Visual Studio Code"


def test_verify_low_confidence_drops_subject():
    obs = verify_observation(normalize_observation({**RAW, "confidence": "low"}), FrameMeta("Code", "t"))
    assert obs.subject == "unknown"


def test_verify_medium_confidence_keeps_subject():
    obs = verify_observation(normalize_observation({**RAW, "confidence": "medium"}), FrameMeta("Code", "t"))
    assert obs.subject == "observe.py"


def test_verify_passes_other_fields_through():
    base = normalize_observation(RAW)
    obs = verify_observation(base, FrameMeta("Code", "t"))
    assert obs.evidence == base.evidence
    assert obs.activity == base.activity
    assert obs.confidence == base.confidence
    assert obs.same_as_previous == base.same_as_previous


def test_verify_blank_process_does_not_override_app():
    obs = verify_observation(normalize_observation(RAW), FrameMeta("   ", "t"))
    assert obs.app == "Visual Studio Code"


# ── 타임라인 ──────────────────────────────────────────────────────────────────

class Clock:
    def __init__(self, t=datetime(2026, 9, 8, 14, 2, 0)):
        self.t = t

    def __call__(self):
        return self.t

    def advance(self, sec):
        self.t = self.t + timedelta(seconds=sec)


CODE = FrameMeta("Code", "observe.py - OpenMascotAI")
CHROME = FrameMeta("chrome", "YouTube")


def _obs(activity="coding", subject="observe.py", same=True, confidence="high", app="Visual Studio Code"):
    return verify_observation(
        normalize_observation({"evidence": "e", "app": app, "activity": activity, "subject": subject,
                               "confidence": confidence, "same_as_previous": same}),
        CODE)


def test_first_observation_opens_segment():
    tl = Timeline(now_fn=Clock())
    assert tl.current() is None and tl.previous() is None
    assert tl.apply(_obs(), CODE) is True
    seg = tl.current()
    assert seg.process == "Code" and seg.app == "Code" and seg.activity == "coding"
    assert seg.subject == "observe.py" and seg.title == "observe.py - OpenMascotAI"
    assert seg.passes == 1 and seg.started_at == seg.updated_at == datetime(2026, 9, 8, 14, 2, 0)
    assert tl.previous() is None


def test_continuation_updates_time_title_passes_but_keeps_subject():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_obs(), CODE)
    clock.advance(600)
    other_title = FrameMeta("Code", "chat.py - OpenMascotAI")
    assert tl.apply(verify_observation(normalize_observation(
        {"evidence": "e2", "app": "x", "activity": "coding", "subject": "chat.py",
         "confidence": "high", "same_as_previous": True}), other_title), other_title) is False
    seg = tl.current()
    assert seg.updated_at == datetime(2026, 9, 8, 14, 12, 0) and seg.started_at == datetime(2026, 9, 8, 14, 2, 0)
    assert seg.title == "chat.py - OpenMascotAI" and seg.evidence == "e2" and seg.passes == 2
    assert seg.subject == "observe.py"                  # 같은 구간 안에서 대상은 흔들리지 않는다
    assert len(tl.segments) == 1


def test_unknown_subject_is_filled_later_once():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="unknown"), CODE)
    tl.apply(_obs(subject="observe.py"), CODE)
    assert tl.current().subject == "observe.py"
    tl.apply(_obs(subject="chat.py"), CODE)
    assert tl.current().subject == "observe.py"


def test_low_confidence_does_not_fill_subject():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="unknown"), CODE)
    tl.apply(_obs(subject="guess", confidence="low"), CODE)   # verify가 unknown으로 내린다
    assert tl.current().subject == "unknown"


def test_same_as_previous_false_opens_new_segment():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_obs(), CODE)
    clock.advance(60)
    assert tl.apply(_obs(activity="document", subject="README", same=False), CODE) is True
    assert len(tl.segments) == 2
    assert tl.previous().activity == "coding" and tl.previous().updated_at == datetime(2026, 9, 8, 14, 2, 0)
    assert tl.current().activity == "document" and tl.current().started_at == datetime(2026, 9, 8, 14, 3, 0)


def test_process_change_opens_new_segment_even_if_model_says_same():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(), CODE)
    chrome_obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": "video", "subject": "영상", "confidence": "high",
         "same_as_previous": True}), CHROME)
    assert tl.apply(chrome_obs, CHROME) is True
    assert tl.current().process == "chrome" and tl.current().app == "chrome"


_SAME_RAW = {"evidence": "e", "app": "Visual Studio Code", "activity": "coding", "subject": "observe.py",
             "confidence": "high", "same_as_previous": True}


def test_process_compare_is_case_insensitive_and_skips_empty():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(), CODE)
    lower = FrameMeta("code", "t")
    assert tl.apply(verify_observation(normalize_observation(_SAME_RAW), lower), lower) is False
    no_meta = FrameMeta()
    assert tl.apply(verify_observation(normalize_observation(_SAME_RAW), no_meta), no_meta) is False   # 메타 없음은 변경 증거가 아니다


def test_segment_without_meta_uses_model_app():
    tl = Timeline(now_fn=Clock())
    obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "Notepad", "activity": "document", "subject": "memo.txt",
         "confidence": "high", "same_as_previous": False}), FrameMeta())
    tl.apply(obs, FrameMeta())
    assert tl.current().process == "" and tl.current().app == "Notepad"


def test_segments_are_capped_at_20():
    tl = Timeline(now_fn=Clock())
    for i in range(25):
        tl.apply(_obs(subject=f"s{i}", same=False), CODE)
    assert len(tl.segments) == 20
    assert tl.segments[0].subject == "s5" and tl.segments[-1].subject == "s24"


def test_format_segment_and_previous_line():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    assert tl.previous_line() == "첫 관찰"
    tl.apply(_obs(), CODE)
    clock.advance(23 * 60)
    tl.apply(_obs(), CODE)
    assert format_segment(tl.current()) == "14:02~14:25 · Code · coding · observe.py"
    assert tl.previous_line() == "14:02~14:25 · Code · coding · observe.py"   # 관찰 호출 시점의 '직전' = current


def test_speak_lines_give_previous_and_current():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    assert tl.speak_lines() == ("없음", "없음")
    tl.apply(_obs(), CODE)
    assert tl.speak_lines() == ("없음", "14:02~14:02 · Code · coding · observe.py")
    clock.advance(60)
    tl.apply(_obs(activity="document", subject="README", same=False), CODE)
    assert tl.speak_lines() == ("14:02~14:02 · Code · coding · observe.py",
                                "14:03~14:03 · Code · document · README")


def test_format_segment_direct():
    seg = Segment(started_at=datetime(2026, 9, 8, 23, 50), updated_at=datetime(2026, 9, 9, 0, 15),
                  process="Code", app="Code", title="t", activity="coding", subject="unknown", evidence="e")
    assert format_segment(seg) == "23:50~00:15 · Code · coding · unknown"


def test_unknown_activity_is_filled_later_once():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(activity="unknown"), CODE)
    tl.apply(_obs(activity="coding"), CODE)
    assert tl.current().activity == "coding"
    tl.apply(_obs(activity="document"), CODE)
    assert tl.current().activity == "coding"


def test_late_process_meta_fills_process_and_app_once():
    tl = Timeline(now_fn=Clock())
    open_obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "Notepad", "activity": "document", "subject": "memo.txt",
         "confidence": "high", "same_as_previous": False}), FrameMeta())
    tl.apply(open_obs, FrameMeta())
    assert tl.current().process == "" and tl.current().app == "Notepad"

    late_meta = FrameMeta("Code", "t")
    late_obs = verify_observation(normalize_observation(
        {"evidence": "e2", "app": "x", "activity": "document", "subject": "memo.txt",
         "confidence": "high", "same_as_previous": True}), late_meta)
    assert tl.apply(late_obs, late_meta) is False
    assert tl.current().process == "Code" and tl.current().app == "Code"

    chrome_meta = FrameMeta("chrome", "u")
    chrome_obs = verify_observation(normalize_observation(
        {"evidence": "e3", "app": "y", "activity": "video", "subject": "s",
         "confidence": "high", "same_as_previous": True}), chrome_meta)
    assert tl.apply(chrome_obs, chrome_meta) is True


def test_missing_meta_keeps_title():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(), CODE)
    no_meta_obs = verify_observation(normalize_observation(
        {"evidence": "e2", "app": "x", "activity": "coding", "subject": "observe.py",
         "confidence": "high", "same_as_previous": True}), FrameMeta())
    assert tl.apply(no_meta_obs, FrameMeta()) is False
    assert tl.current().title == "observe.py - OpenMascotAI"


def test_all_unknown_observation_still_opens_segment():
    tl = Timeline(now_fn=Clock())
    obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": "unknown", "subject": "unknown",
         "confidence": "low", "same_as_previous": False}), FrameMeta())
    assert tl.apply(obs, FrameMeta()) is True


# ── 저장소·채팅 블록 (스펙 2026-09-08 quiet-observe §3-1) ─────────────────────

def _seg_obs(activity, subject, same=False):
    return verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": activity, "subject": subject,
         "confidence": "high", "same_as_previous": same}), CODE)


def test_store_get_returns_same_timeline_and_peek_does_not_create():
    store = TimelineStore(now_fn=Clock())
    assert store.peek("c1") is None
    tl = store.get("c1")
    assert store.get("c1") is tl and store.peek("c1") is tl
    assert store.peek("c2") is None


def test_store_put_registers_existing_timeline_as_mru():
    store = TimelineStore(now_fn=Clock())
    tl = Timeline(now_fn=Clock())
    store.put("c1", tl)
    assert store.peek("c1") is tl and store.get("c1") is tl


def test_store_is_lru_capped_at_50():
    store = TimelineStore(now_fn=Clock())
    for i in range(50):
        store.get(f"c{i}")
    store.get("c0")                     # 최근 사용으로 갱신
    store.get("c50")                    # 51번째 → 가장 오래된 c1이 밀린다
    assert store.peek("c0") is not None and store.peek("c1") is None and store.peek("c50") is not None


def test_activity_ko_covers_all_activities():
    from Core.ai.llm_prompts import OBSERVE_ACTIVITIES
    assert set(ACTIVITY_KO) == set(OBSERVE_ACTIVITIES)
    assert ACTIVITY_KO["coding"] == "코딩" and ACTIVITY_KO["video"] == "영상 시청" and ACTIVITY_KO["idle"] == "자리 비움"


def test_format_segment_ko_current_and_closed_and_unknown_subject():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_seg_obs("coding", "observe.py"), CODE)
    clock.advance(23 * 60)
    tl.apply(_seg_obs("coding", "observe.py", same=True), CODE)
    assert format_segment_ko(tl.current(), current=False) == "14:02~14:25 코딩 — observe.py"
    assert format_segment_ko(tl.current(), current=True) == "14:02~ 코딩 — observe.py (지금)"
    tl.apply(_seg_obs("browsing", "unknown"), CODE)
    assert format_segment_ko(tl.current(), current=True) == "14:25~ 웹 탐색 (지금)"


def test_recent_block_orders_oldest_first_and_marks_current():
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    tl = store.get("c1")
    tl.apply(_seg_obs("coding", "observe.py"), CODE)
    clock.advance(10 * 60)
    tl.apply(_seg_obs("video", "YouTube Shorts"), CODE)
    clock.advance(5 * 60)
    tl.apply(_seg_obs("coding", "diff 검토"), CODE)
    block = store.recent_block("c1", now=clock())
    assert block == ("14:02~14:02 코딩 — observe.py\n"
                     "14:12~14:12 영상 시청 — YouTube Shorts\n"
                     "14:17~ 코딩 — diff 검토 (지금)")


def test_recent_block_window_and_limit():
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    tl = store.get("c1")
    tl.apply(_seg_obs("coding", "old"), CODE)          # 14:02 — 4시간 전이 될 구간
    clock.advance(4 * 3600)
    for i in range(10):                                  # 18:02.. 10개 새 구간(1분 간격)
        tl.apply(_seg_obs("coding", f"s{i}"), CODE)
        clock.advance(60)
    block = store.recent_block("c1", now=clock())
    lines = block.split("\n")
    assert len(lines) == 8                               # 상한 8
    assert "old" not in block                            # 3시간 창 밖
    assert lines[0].endswith("s2") and lines[-1].endswith("s9 (지금)")


def test_recent_block_drops_current_outside_window():
    """리얼톡을 끈 뒤 오래된 마지막 구간이 '(지금)'으로 계속 붙지 않는다(최종 리뷰 반영)."""
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    store.get("c1").apply(_seg_obs("coding", "stale"), CODE)
    clock.advance(5 * 3600)
    assert store.recent_block("c1", now=clock()) == ""


def test_recent_block_current_loses_now_marker_after_grace():
    """창 안이지만 마지막 갱신이 5분 넘게 지난 현재 구간은 종료 구간 형식으로 적는다."""
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    store.get("c1").apply(_seg_obs("coding", "a.py"), CODE)
    clock.advance(299)
    assert store.recent_block("c1", now=clock()) == "14:02~ 코딩 — a.py (지금)"
    clock.advance(2)
    assert store.recent_block("c1", now=clock()) == "14:02~14:02 코딩 — a.py"


def test_recent_block_empty_cases_and_truncation():
    store = TimelineStore(now_fn=Clock())
    assert store.recent_block("nobody") == ""
    store.get("c1")
    assert store.recent_block("c1") == ""
    tl = store.get("c2")
    tl.apply(_seg_obs("document", "가" * 300), CODE)
    line = store.recent_block("c2")
    assert len(line) <= 160 and line.startswith("14:02~ 문서 작업 — ")
    assert line.endswith("(지금)")


# ── lookup·메모 (스펙 2026-09-08 observe-lookup §3-1·§3-3) ───────────────────

def test_normalize_reads_lookup_folded_and_capped():
    obs = normalize_observation({**RAW, "lookup": "  ONI\nMUSHA " + "x" * 100})
    assert obs.lookup.startswith("ONI MUSHA") and len(obs.lookup) == 60
    assert normalize_observation(RAW).lookup == ""                 # 키 없음 → ""
    assert normalize_observation({**RAW, "lookup": 7}).lookup == ""


def test_verify_keeps_lookup():
    obs = verify_observation(normalize_observation({**RAW, "lookup": "ONIMUSHA"}), FrameMeta("Code", "t"))
    assert obs.lookup == "ONIMUSHA"


def test_attach_note_and_lookup_tried():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_obs(subject="ONIMUSHA"), CODE)
    assert tl.current().note == "" and tl.current().lookup_tried is False
    tl.mark_lookup_tried()
    tl.attach_note("캡콤의 액션 게임 " + "가" * 200)
    assert tl.current().lookup_tried is True and len(tl.current().note) == 120
    tl.apply(_obs(subject="a.py", same=False), CODE)               # 새 구간은 초기화
    assert tl.current().note == "" and tl.current().lookup_tried is False


def test_format_segment_includes_note_for_speak():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="ONIMUSHA"), CODE)
    tl.attach_note("캡콤의 액션 게임")
    assert format_segment(tl.current()) == "14:02~14:02 · Code · coding · ONIMUSHA"   # 기본은 메모 없음
    assert tl.speak_lines()[1] == "14:02~14:02 · Code · coding · ONIMUSHA · 메모: 캡콤의 액션 게임"


def test_previous_line_never_includes_note():
    """관찰 호출의 [직전 구간]은 화면만 본다 — 메모가 있어도 previous_line에는 새지 않는다(§3-3)."""
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="ONIMUSHA"), CODE)
    tl.attach_note("캡콤의 액션 게임")
    assert tl.previous_line() == "14:02~14:02 · Code · coding · ONIMUSHA"
    assert "메모" not in tl.previous_line()


def test_format_segment_ko_includes_note_and_keeps_now_suffix():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="ONIMUSHA"), CODE)
    tl.attach_note("캡콤의 액션 게임")
    assert format_segment_ko(tl.current(), current=True) == "14:02~ 코딩 — ONIMUSHA (메모: 캡콤의 액션 게임) (지금)"
    tl.attach_note("가" * 120)
    line = format_segment_ko(tl.current(), current=True)
    assert len(line) <= 160 and line.endswith("(지금)")


def test_format_segment_ko_reserves_note_over_long_subject():
    """subject가 길어 room이 빠듯해도 메모(짧은 쪽)는 통째로 보존하고 subject만 잘린다."""
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="가" * 200), CODE)
    tl.attach_note("나" * 30)
    line = format_segment_ko(tl.current(), current=True)
    assert len(line) <= 160
    assert f" (메모: {'나' * 30})" in line
    assert line.endswith("(지금)")


def test_attach_note_blank_is_ignored_keeps_existing_note():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="ONIMUSHA"), CODE)
    tl.attach_note("캡콤의 액션 게임")
    tl.attach_note("   \n  ")            # 접으면 빈 문자열 → 무시, 기존 메모 유지
    assert tl.current().note == "캡콤의 액션 게임"
