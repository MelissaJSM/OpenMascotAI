# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_timeline.py
# 관찰 JSON 정규화·검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime, timedelta

from Core.server.observe_gate import FrameMeta
from Core.server.observe_timeline import (
    ACTIVITIES, CONFIDENCES, Observation, normalize_observation, verify_observation,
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
