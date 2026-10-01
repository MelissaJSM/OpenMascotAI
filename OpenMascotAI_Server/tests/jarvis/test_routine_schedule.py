# ──────────────────────────────────────────────────────────────────────────────
# tests/jarvis/test_routine_schedule.py
# 예약 루틴(보고서 F20) — set_alarm·add_reminder의 routine 인자를 서버가 루틴 정의(jarvis.routine_defs)로 먼저 판정한다.
# 확인이 필요한 단계가 들었거나 판정할 수 없으면(정의 없음·모르는 도구·인자 오류) 예약하지 않는다.
# EN: Tests for the scheduled-routine gate on set_alarm/add_reminder — reject routines with confirm-requiring or
#     unverifiable steps, resolve the routine name like the client RoutineStore.Find.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

from Core.jarvis import routine_schedule


def _defs(*routines):
    """클라 페이로드 모양 — [{name, steps:[{tool, args_json}], needs_confirm?}] (JsonUtility가 쓸 수 있는 꼴).
    routines: (이름, [(도구, 인자)…]) 또는 (이름, 단계, needs_confirm) — 셋째 값은 클라 StepNeedsConfirm 판정 결과(없으면 키 없음)."""
    out = []
    for name, steps, *flag in routines:
        item = {"name": name, "steps": [{"tool": t, "args_json": json.dumps(a, ensure_ascii=False)} for t, a in steps]}
        if flag:
            item["needs_confirm"] = flag[0]
        out.append(item)
    return out


# K10 클라처럼 needs_confirm을 함께 싣는 정의(별칭 대상 launch_app은 클라 판정이 있어야 판정할 수 있다)
SAFE = ("출근 모드", [("launch_app", {"name_or_path": "chrome"}), ("set_volume", {"level": 30})], False)
RISKY = ("정리 모드", [("launch_app", {"name_or_path": "notepad"}), ("move_to_recycle_bin", {"path": "a.txt"})], False)
SHELL = ("스크립트", [("run_powershell", {"script": "ls"})], False)


def _check(args, **settings):
    s = {"routine_defs": _defs(SAFE, RISKY, SHELL)}
    s.update(settings)
    return routine_schedule.check("set_alarm", args, s)


def test_calls_without_a_routine_pass_untouched():
    args = {"time": "09:00"}
    assert _check(args) is None and args == {"time": "09:00"}
    assert routine_schedule.check("launch_app", {"name_or_path": "x", "routine": "출근 모드"}, {}) is None


def test_blank_routine_is_dropped_and_passes():
    args = {"time": "09:00", "routine": "  "}
    assert _check(args) is None and "routine" not in args


def test_a_safe_routine_is_scheduled_with_its_stored_name():
    args = {"time": "09:00", "routine": "출근"}
    assert _check(args) is None
    assert args["routine"] == "출근 모드", "클라 RoutineStore.Find처럼 부분 일치 하나면 그 이름으로 바꿔 보낸다"
    args = {"datetime": "2026-10-03 09:00", "text": "출근", "routine": "출근 모드"}
    assert routine_schedule.check("add_reminder", args, {"routine_defs": _defs(SAFE)}) is None


def test_a_routine_with_a_confirm_step_is_refused():
    out = _check({"time": "09:00", "routine": "정리 모드"})
    assert out["ok"] is False and out["error"] == "routine_needs_confirm"
    assert "move_to_recycle_bin" in out["output"] and "정리 모드" in out["output"]


def test_the_confirm_judgement_follows_the_payload_settings():
    """확인 토글을 끈 사용자에게는 그 단계가 확인 대상이 아니다 — 서버 risk_for와 같은 판정."""
    assert _check({"time": "09:00", "routine": "정리 모드"}, confirm_master=False) is None
    out = _check({"time": "09:00", "routine": "스크립트"}, confirm_master=False, allow_shell=True)
    assert out["error"] == "routine_needs_confirm", "PowerShell은 마스터와 무관하게 확인"


def test_an_old_client_without_definitions_cannot_schedule_a_routine():
    out = routine_schedule.check("set_alarm", {"time": "09:00", "routine": "출근 모드"}, {"routines": ["출근 모드"]})
    assert out["ok"] is False and out["error"] == "routine_unsupported"


def test_unknown_and_ambiguous_names_are_refused():
    out = _check({"time": "09:00", "routine": "퇴근"})
    assert out["error"] == "routine_not_found"
    out = routine_schedule.check("set_alarm", {"time": "09:00", "routine": "모드"},
                                 {"routine_defs": _defs(SAFE, RISKY)})
    assert out["error"] == "routine_ambiguous"
    assert "출근 모드" in out["output"] and "정리 모드" in out["output"]


def test_exact_name_wins_over_partial_matches_case_insensitively():
    defs = _defs(("Work", [("set_volume", {"level": 10})]), ("Work Late", [("set_volume", {"level": 20})]))
    args = {"time": "09:00", "routine": "work"}
    assert routine_schedule.check("set_alarm", args, {"routine_defs": defs}) is None
    assert args["routine"] == "Work"


@pytest.mark.parametrize("step", [
    {"tool": "no_such_tool", "args_json": "{}"},
    {"tool": "set_volume", "args_json": "{\"level\": \"loud\"}"},
    {"tool": "set_volume", "args_json": "{not json"},
    {"tool": "", "args_json": "{}"},
    "not a step",
])
def test_steps_that_cannot_be_judged_refuse_the_schedule(step):
    defs = [{"name": "이상한 루틴", "steps": [step]}]
    out = routine_schedule.check("set_alarm", {"time": "09:00", "routine": "이상한 루틴"}, {"routine_defs": defs})
    assert out["ok"] is False and out["error"] == "routine_unverifiable"


def test_args_may_come_as_an_object_too():
    defs = [{"name": "볼륨", "steps": [{"tool": "set_volume", "args": {"level": 10}}]}]
    assert routine_schedule.check("set_alarm", {"time": "09:00", "routine": "볼륨"}, {"routine_defs": defs}) is None


@pytest.mark.parametrize("step", [{"tool": "show_desktop"}, {"tool": "show_desktop", "args_json": ""},
                                  {"tool": "show_desktop", "args_json": "  "}])
def test_a_step_without_args_means_no_arguments(step):
    """JsonUtility는 비운 문자열 필드를 ""로 쓴다 — 인자 없는 단계로 읽는다."""
    defs = [{"name": "바탕화면", "steps": [step]}]
    assert routine_schedule.check("set_alarm", {"time": "09:00", "routine": "바탕화면"}, {"routine_defs": defs}) is None


def test_steps_that_would_not_run_do_not_block_the_schedule():
    """꺼진 카테고리·루틴 금지 도구(self·screen) 단계는 실행 때 건너뛰므로 확인 판정에서 빠진다(클라 러너와 같다)."""
    defs = _defs(("섞인 루틴", [("move_to_recycle_bin", {"path": "a.txt"}), ("capture_screen", {}),
                              ("mascot", {"action": "quit"}), ("set_volume", {"level": 10})]))
    args = {"time": "09:00", "routine": "섞인 루틴"}
    assert routine_schedule.check("set_alarm", args, {"routine_defs": defs, "allow_file": False}) is None


def test_an_empty_routine_cannot_be_judged():
    out = routine_schedule.check("set_alarm", {"time": "09:00", "routine": "빈 루틴"},
                                 {"routine_defs": [{"name": "빈 루틴", "steps": []}]})
    assert out["error"] == "routine_unverifiable"


# ── 클라와 같은 결론(S9 검토) — 별칭 등록은 늘 확인, 클라 판정(needs_confirm) OR, 서버가 못 푸는 대상 ─────────

def _one(name, steps, *flag, **settings):
    """루틴 하나로 set_alarm 관문을 돌린 결과."""
    return routine_schedule.check("set_alarm", {"time": "09:00", "routine": name},
                                  {"routine_defs": _defs((name, steps, *flag)), **settings})


def test_alias_registration_step_always_needs_confirm_even_with_the_master_off():
    """클라 AppSettings.ShouldConfirm은 alias_register를 마스터 토글과 무관하게 늘 묻는다 — 서버 판정도 같다."""
    out = _one("별칭 루틴", [("register_alias", {"name": "회사", "target": "https://example.com"})], False,
               confirm_master=False)
    assert out["error"] == "routine_needs_confirm" and "register_alias" in out["output"]


def test_client_judgement_that_a_step_needs_confirm_refuses_the_schedule():
    """서버가 보기에 안전해도 클라가 확인 대상이라고 판정했으면(예: 기억한 허용·별칭이 가리키는 스크립트) 예약하지 않는다."""
    out = _one("볼륨 루틴", [("set_volume", {"level": 10})], True)
    assert out["error"] == "routine_needs_confirm"
    assert _one("볼륨 루틴", [("set_volume", {"level": 10})], False) is None


def test_launch_app_alias_target_needs_the_client_judgement():
    """별칭·시작 메뉴 이름은 클라만 실제 대상으로 푼다(AppAliases.ResolveTarget) — 클라 판정이 없으면 판정 불가로 거부."""
    out = _one("앱 루틴", [("launch_app", {"name_or_path": "작업도구"})])
    assert out["error"] == "routine_unverifiable" and "launch_app" in out["output"]
    assert _one("앱 루틴", [("launch_app", {"name_or_path": "작업도구"})], False) is None


def test_launch_app_absolute_paths_are_judged_by_the_server_alone():
    assert _one("문서 루틴", [("launch_app", {"name_or_path": "C:\\Users\\me\\Documents\\보고서.pdf"})]) is None
    assert _one("앱 루틴", [("launch_app", {"name_or_path": "\"C:\\Program Files\\App\\app.exe\""})]) is None
    out = _one("스크립트 루틴", [("launch_app", {"name_or_path": "C:\\tools\\run.bat"})])
    assert out["error"] == "routine_needs_confirm", "절대 경로면 서버가 확장자로 판정한다"


def test_open_with_alias_app_needs_the_client_judgement():
    """open_with의 app도 launch_app과 같은 별칭 풀이(AppAliases.ResolveTarget)를 탄다."""
    out = _one("열기 루틴", [("open_with", {"path": "C:\\a.txt", "app": "내 편집기"})])
    assert out["error"] == "routine_unverifiable"
    assert _one("열기 루틴", [("open_with", {"path": "C:\\a.txt", "app": "C:\\Apps\\editor.exe"})]) is None
    assert _one("열기 루틴", [("open_with", {"path": "C:\\a.txt", "app": "내 편집기"})], False) is None


def test_a_non_boolean_client_judgement_counts_as_missing():
    out = routine_schedule.check("set_alarm", {"time": "09:00", "routine": "앱 루틴"},
                                 {"routine_defs": [{"name": "앱 루틴", "needs_confirm": "false",
                                                    "steps": [{"tool": "launch_app",
                                                               "args_json": "{\"name_or_path\": \"chrome\"}"}]}]})
    assert out["error"] == "routine_unverifiable"
