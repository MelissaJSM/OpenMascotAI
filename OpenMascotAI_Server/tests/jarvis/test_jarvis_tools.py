# tests/jarvis/test_jarvis_tools.py
import json

import pytest

import Core.jarvis as jt


def _names(tools):
    return [t["function"]["name"] for t in tools]


def test_catalog_names_unique_and_categories_known():
    names = [s.name for s in jt.CATALOG]
    assert len(names) == len(set(names)), "도구 이름 중복"
    for spec in jt.CATALOG:
        assert spec.category in jt.CATEGORIES, spec.name
        assert spec.risk_group in (None, *jt.RISK_GROUPS), spec.name
        # 서버 실행 도구(web_search·read_webpage)의 설명은 재학습 데이터셋과 글자 단위로
        # 같아야 해서 예외 — 나머지는 프롬프트 비대화를 막기 위해 120자 상한.
        limit = 200 if spec.server_side else 120
        assert len(spec.description) <= limit, f"{spec.name} 설명이 너무 길다"
        assert isinstance(spec.parameters, dict)
        for req in spec.required:
            assert req in spec.parameters, f"{spec.name}: required {req}가 parameters에 없음"
        assert not (spec.risk_group and spec.dynamic_risk), f"{spec.name}: risk_group과 dynamic_risk는 동시에 쓰지 않는다"


def test_power_all_actions_including_lock_require_confirm():
    """잠금 포함 전 동작 power 확인 — 구현 초기의 lock 무확인 예외는 설정 탭 문구·체크리스트와
    어긋나 제거됐다(2026-08-28 실측 제보). 클라 SystemTools 위험 판정과 파리티."""
    spec = jt.get_tool("power")
    assert spec.risk_group == "power"
    assert spec.dynamic_risk is None


def test_build_tools_default_settings_excludes_shell_only():
    tools = jt.build_tools({})
    names = _names(tools)
    assert "launch_app" in names
    assert "run_powershell" not in names, "shell 카테고리는 기본 OFF"
    for t in tools:
        assert t["type"] == "function"
        fn = t["function"]
        assert fn["parameters"]["type"] == "object"
        assert "properties" in fn["parameters"]
        json.dumps(t)  # 직렬화 가능


def test_build_tools_respects_allow_flags():
    tools = jt.build_tools({"allow_app": False, "allow_shell": True})
    names = _names(tools)
    assert "launch_app" not in names
    assert "run_powershell" in names


def test_build_tools_every_category_has_at_least_one_tool():
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    names = set(_names(jt.build_tools(all_on)))
    for c in jt.CATEGORIES:
        assert any(s.name in names for s in jt.CATALOG if s.category == c), c


@pytest.mark.parametrize("name,args,settings,expected", [
    ("launch_app", {"name_or_path": "notepad"}, {}, "safe"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {}, "confirm"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {"confirm_recycle": False}, "safe"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {"confirm_master": False}, "safe"),
    ("power", {"action": "lock"}, {}, "confirm"),   # 잠금 무확인 예외 제거(2026-08-28)
    ("power", {"action": "shutdown"}, {}, "confirm"),
    ("close_app", {"name": "notepad"}, {}, "safe"),
    ("close_app", {"name": "notepad", "force": True}, {}, "confirm"),
    ("close_app", {"name": "notepad", "force": True}, {"confirm_force_kill": False}, "safe"),
    ("write_text_file", {"path": "a.txt", "text": "x"}, {}, "confirm"),
    ("write_text_file", {"path": "a.txt", "text": "x", "append": True}, {}, "safe"),
    ("type_text", {"text": "hi"}, {}, "confirm"),
    ("type_text", {"text": "hi"}, {"confirm_input": False}, "safe"),
    # PowerShell은 마스터가 꺼져도 자기 토글로 독립 제어
    ("run_powershell", {"script": "ls"}, {"confirm_master": False}, "confirm"),
    ("run_powershell", {"script": "ls"}, {"confirm_master": False, "confirm_powershell": False}, "safe"),
    ("toggle_wifi", {"on": False}, {}, "confirm"),
    ("close_app", {"name": "x", "force": "false"}, {}, "safe"),
    ("write_text_file", {"path": "a", "text": "x", "append": "false"}, {}, "confirm"),
    # launch_app: 셸 호스트에 인자를 붙이거나 스크립트를 실행하면 run_powershell과 같은 위험
    ("launch_app", {"name_or_path": "cmd", "args": "/c dir"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "cmd"}, {}, "safe"),
    ("launch_app", {"name_or_path": "C:\\x\\run.bat"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "notepad", "args": "a.txt"}, {}, "safe"),
    ("launch_app", {"name_or_path": "cmd", "args": "/c dir"}, {"confirm_master": False}, "confirm"),
    # open_path/open_with/play_file: 실행 파일·스크립트·셸 호스트는 launch_app과 같은 powershell 위험(클라 ShellLaunch 미러)
    ("open_path", {"path": "C:\\x\\run.bat"}, {}, "confirm"),
    ("open_path", {"path": "C:\\x\\tool.exe"}, {"confirm_master": False}, "confirm"),
    ("open_path", {"path": "a.txt"}, {}, "safe"),
    ("open_with", {"path": "a.ps1", "app": "powershell"}, {}, "confirm"),
    ("open_with", {"path": "a.txt", "app": "cmd.exe"}, {}, "confirm"),
    ("open_with", {"path": "a.txt", "app": "notepad"}, {}, "safe"),
    ("play_file", {"path": "song.mp3"}, {}, "safe"),
    ("play_file", {"path": "evil.scr"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "Windows PowerShell", "args": "-Command ls"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "C:\\x\\ps.lnk", "args": "-c"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "C:\\x\\ps.lnk"}, {}, "safe"),
    ("open_with", {"path": "C:\\x\\evil.exe", "app": "explorer"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "탐색기", "args": "C:\\Users\\me\\Desktop"}, {}, "safe"),
    ("launch_app", {"name_or_path": "explorer", "args": "C:\\x\\evil.exe"}, {}, "confirm"),
    # 부록 S4 ① — 일반 앱이라도 인자가 문서·미디어 파일 하나가 아니면 확인(플래그·여러 인자·비문서 파일)
    ("launch_app", {"name_or_path": "notepad", "args": "--new-window"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "notepad", "args": "a.iso"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "chrome", "args": "a.txt b.txt"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "code", "args": '"C:\\docs\\report.docx"'}, {}, "safe"),
    ("launch_app", {"name_or_path": "mpv", "args": "clip.mp4"}, {}, "safe"),
    ("launch_app", {"name_or_path": "notepad", "args": "--new"}, {"confirm_master": False}, "confirm"),
    # 부록 S4 ③ — 열기 계열은 문서·미디어 허용 목록 밖이면 확인(폴더·확장자 없음은 안전)
    ("open_path", {"path": "disk.iso"}, {}, "confirm"),
    ("open_path", {"path": "C:\\Users\\me\\Documents"}, {}, "safe"),
    ("open_path", {"path": "song.mp3"}, {}, "safe"),
    ("open_with", {"path": "disk.iso", "app": "notepad"}, {}, "confirm"),
    ("play_file", {"path": "weird.xyz"}, {}, "confirm"),
    # SVG는 스크립트를 품을 수 있고 기본 앱이 브라우저일 수 있어 열기 허용 목록에서 뺐다(검토 2) — 클라 AppAliases와 파리티
    ("open_path", {"path": "logo.svg"}, {}, "confirm"),
    ("open_with", {"path": "logo.svg", "app": "notepad"}, {}, "confirm"),
    ("launch_app", {"name_or_path": "notepad", "args": "logo.svg"}, {}, "confirm"),
    # 부록 S4 ② — 실행·스크립트 파일을 만들거나(append 포함) 이름을 그것으로 바꾸거나 그 대상으로 복사·이동하면 확인
    ("write_text_file", {"path": "run.bat", "text": "x"}, {}, "confirm"),
    ("write_text_file", {"path": "run.bat", "text": "x", "append": True}, {}, "confirm"),
    ("write_text_file", {"path": "hook.py", "text": "x", "append": True}, {}, "confirm"),
    ("rename", {"path": "a.txt", "new_name": "evil.bat"}, {}, "confirm"),
    ("rename", {"path": "a.txt", "new_name": "ok.txt"}, {}, "safe"),
    ("copy", {"src": "a", "dst": "x.exe"}, {}, "confirm"),
    ("copy", {"src": "a", "dst": "x.txt"}, {}, "safe"),
    ("move", {"src": "a", "dst": "x.ps1"}, {}, "confirm"),
    ("move", {"src": "a", "dst": "x.txt"}, {}, "safe"),
    # mascot quit/restart: 되돌릴 수 없어 confirm_master 와 무관하게 app_exit 토글만 본다
    ("mascot", {"action": "quit"}, {}, "confirm"),
    ("mascot", {"action": "restart"}, {}, "confirm"),
    ("mascot", {"action": "quit"}, {"confirm_master": False}, "confirm"),
    ("mascot", {"action": "restart"}, {"confirm_master": False}, "confirm"),
    ("mascot", {"action": "quit"}, {"confirm_app_exit": False}, "safe"),
    ("mascot", {"action": "QUIT"}, {}, "confirm"),
    ("mascot", {"action": "open_settings"}, {}, "safe"),
    ("mascot", {"action": "hide"}, {"confirm_master": True}, "safe"),
    # 캐릭터 교체·생각 모드·관찰 모드는 마스터 토글을 따르는 mascot_mode 그룹
    ("mascot", {"action": "set_character", "value": "히요리"}, {}, "confirm"),
    ("mascot", {"action": "toggle_think", "value": "on"}, {}, "confirm"),
    ("mascot", {"action": "set_character", "value": "x"}, {"confirm_mascot_mode": False}, "safe"),
    ("mascot", {"action": "toggle_think"}, {"confirm_master": False}, "safe"),
    # toggle_observe: 실사용 로그에서 서술문을 명령으로 오인해 조용히 켜진 사례가 나와 mascot_mode로 옮겼다(2026-09-01).
    ("mascot", {"action": "toggle_observe", "value": "on"}, {}, "confirm"),
    ("mascot", {"action": "toggle_observe"}, {}, "confirm"),
    ("mascot", {"action": "toggle_observe"}, {"confirm_mascot_mode": False}, "safe"),
    # app_exit와 달리 mascot_mode는 마스터를 따른다 — 마스터를 끄면 관찰 모드도 묻지 않는다.
    ("mascot", {"action": "toggle_observe"}, {"confirm_master": False}, "safe"),
    # search_in_files: 읽기 전용이라 확인 없음
    ("search_in_files", {"query": "계약", "root": "~/Documents"}, {}, "safe"),
    # toggle_bluetooth는 설정 페이지만 열므로(직접 토글 미지원) 확인 없음
    ("toggle_bluetooth", {"on": True}, {}, "safe"),
])
def test_risk_for(name, args, settings, expected):
    assert jt.risk_for(name, args, settings) == expected


def test_risk_for_unknown_tool_is_safe():
    assert jt.risk_for("no_such_tool", {}, {}) == "safe"


def test_validate_args_ok_and_errors():
    assert jt.validate_args("set_volume", {"level": 30}) is None
    assert "unknown_tool" in jt.validate_args("nope", {})
    assert "missing" in jt.validate_args("set_volume", {})
    assert "type" in jt.validate_args("set_volume", {"level": "loud"})
    assert "enum" in jt.validate_args("power", {"action": "explode"})
    assert "type" in jt.validate_args("zip", {"paths": "a.txt", "dst": "a.zip"})
    assert jt.validate_args("zip", {"paths": ["a.txt"], "dst": "a.zip"}) is None
    assert jt.validate_args("search_in_files", {"query": "x"}) is None
    assert "missing" in jt.validate_args("search_in_files", {"root": "~"})
    assert "maximum" in jt.validate_args("search_in_files", {"query": "x", "max": 99})
    # 정수 필드에 정수형 실수(30.0)는 허용, 불리언은 정수로 취급하지 않음
    assert jt.validate_args("set_volume", {"level": 30.0}) is None
    assert "type" in jt.validate_args("set_volume", {"level": True})
    assert "args must be an object" in jt.validate_args("set_volume", ["x"])


def test_to_openai_does_not_alias_shared_schema_objects():
    a = next(t for t in jt.build_tools({}) if t["function"]["name"] == "set_volume")
    b = next(t for t in jt.build_tools({}) if t["function"]["name"] == "set_brightness")
    a["function"]["parameters"]["properties"]["level"]["maximum"] = 5
    assert b["function"]["parameters"]["properties"]["level"]["maximum"] == 100
    assert jt.LEVEL["maximum"] == 100


def test_parse_tool_calls_native_openai_format():
    msg = {"role": "assistant", "content": "",
           "tool_calls": [{"id": "call_1", "type": "function",
                           "function": {"name": "set_volume", "arguments": "{\"level\": 30}"}}]}
    calls = jt.parse_tool_calls(msg)
    assert len(calls) == 1
    c = calls[0]
    assert (c.id, c.name, c.args, c.error) == ("call_1", "set_volume", {"level": 30}, None)


def test_parse_tool_calls_arguments_may_be_dict_and_missing_id_gets_generated():
    msg = {"tool_calls": [{"type": "function", "function": {"name": "get_volume", "arguments": {}}}]}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "get_volume" and calls[0].args == {} and calls[0].id


def test_parse_tool_calls_bad_json_arguments_reports_error():
    msg = {"tool_calls": [{"id": "x", "function": {"name": "set_volume", "arguments": "{level: 30"}}]}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "set_volume" and calls[0].args == {} and "invalid JSON" in calls[0].error


def test_parse_tool_calls_fallback_tool_call_tag_in_content():
    msg = {"content": "좋아요! <tool_call>{\"name\": \"launch_app\", \"arguments\": {\"name_or_path\": \"notepad\"}}</tool_call>"}
    calls = jt.parse_tool_calls(msg)
    assert len(calls) == 1 and calls[0].name == "launch_app" and calls[0].args == {"name_or_path": "notepad"}


def test_parse_tool_calls_fallback_whole_content_json_with_parameters_key():
    msg = {"content": "{\"name\": \"set_volume\", \"parameters\": {\"level\": 10}}"}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "set_volume" and calls[0].args == {"level": 10}


def test_parse_tool_calls_plain_text_returns_empty():
    assert jt.parse_tool_calls({"content": "오늘 기분 좋아요!"}) == []
    assert jt.parse_tool_calls({"content": "{\"mood\": \"happy\"}"}) == []
    assert jt.parse_tool_calls({}) == []


def test_estimate_tools_tokens_with_and_without_tokenizer():
    tools = jt.build_tools({})

    class Tok:
        def encode(self, text):
            return text.split()

    with_tok = jt.estimate_tools_tokens(tools, Tok())
    without = jt.estimate_tools_tokens(tools, None)
    assert with_tok > 0 and without > 0
    assert jt.estimate_tools_tokens([], None) == 0


def test_full_catalog_token_budget_heuristic():
    """전체 ON 기준 tools JSON 크기 가드 — 설명이 늘어나 프롬프트가 비대해지는 회귀를 막는다.
    (토크나이저 없는 환경 — 3문자≈1토큰 휴리스틱. 실제 토큰은 모델 실측 단계에서 기록; 스펙 §6.2)
    상한 8900 — 실측 카탈로그(95개 도구, 설명 최대 120자·서버 실행 도구만 200자)가 계획서 초안
    (약 70개·≤12단어) 대비 커진 상태를 반영한 값이다(2026-08-22 측정 7274 → 2026-08-24
    search_in_files 추가로 7547 → 2026-08-25 web_search·read_webpage 추가로 7786 →
    2026-08-28 register_alias 추가로 7947 → 2026-09-11 repeat 인자·start_pomodoro·undo_last·list_undo 추가로
    8366 → 2026-09-11 routine 추가로 8573 → 같은 날 get_browser_url·set_audio_output 추가로 8750 + 여유분 →
    2026-10-02 S9: 상한은 그대로 두고 미지원 도구 3개 제거·enum/범위와 겹친 설명·창 제목 설명 줄임으로 자리를 만들어
    remember_fact·forget_fact·view_file·알람/리마인더 routine 인자를 얹어 8896 — 배터리 전후 도구 정답 동일 →
    같은 날 검토 반영(remember_fact content "absolute dates", 새 도구 설명 줄임)으로 8899).
    슬롯 컨텍스트 12288(2026-08-27 상향, 이전 10240) 중 도구 선언이 차지하는 몫이라, 더 늘릴 때는
    실측(부록 A: gemma-4 실제 4,630 토큰으로 휴리스틱이 1.53배 과대추정 / 부록 C: Qwen3.8 실제
    6,533 토큰으로 1.16배)과 오호출률을 함께 확인할 것."""
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    assert jt.estimate_tools_tokens(jt.build_tools(all_on), None) <= 8900


def test_format_args_caps_length():
    s = jt.format_args({"script": "x" * 200})
    assert len(s) <= 80
    assert s.endswith("...")


def test_format_args_short_is_untouched():
    assert jt.format_args({"name_or_path": "notepad"}) == "name_or_path=notepad"


def test_summarize_calls_and_new_call_id():
    s = jt.summarize_calls([
        ("launch_app", {"name_or_path": "notepad"}, True, None),
        ("set_volume", {"level": 30}, False, "denied_by_user"),
    ])
    assert s == "[도구] launch_app(name_or_path=notepad) ok; set_volume(level=30) 실패(denied_by_user)"
    assert jt.summarize_calls([]) == ""
    a, b = jt.new_call_id(), jt.new_call_id()
    assert len(a) == 8 and a != b


def test_parse_tool_calls_native_non_dict_function_is_skipped():
    assert jt.parse_tool_calls({"tool_calls": [{"id": "x", "function": "not_a_dict"}]}) == []


def test_parse_tool_calls_tag_fallback_nested_braces_and_multiple_calls():
    content = ('<tool_call>{"name": "a", "arguments": {"x": {"y": 1}}}</tool_call> 그리고 '
               '<tool_call>{"name": "b", "arguments": {"t": "a{b}c"}}</tool_call>')
    calls = jt.parse_tool_calls({"content": content})
    assert [c.name for c in calls] == ["a", "b"]
    assert calls[0].args == {"x": {"y": 1}} and calls[1].args == {"t": "a{b}c"}


# ── default_say — 모델이 say를 안 줬을 때의 기본 한마디 (스펙 부록 D.9) ────────

def test_default_say_covers_every_category_within_limits():
    """카테고리 전수 + 길이·변형 수 가드. 20자를 넘으면 클라 말풍선이 두 줄로 터진다."""
    assert set(jt.DEFAULT_SAY) == set(jt.CATEGORIES)
    for category, variants in jt.DEFAULT_SAY.items():
        assert 2 <= len(variants) <= 3, category
        for line in variants:
            assert line.strip() == line and line
            assert len(line) <= jt.SAY_MAX_CHARS, (category, line)


def test_default_say_lines_have_no_addressee():
    """호칭은 캐릭터마다 다르다(멜리사님/오빠) — 기본 문구는 호칭 없이 정중체만 쓴다."""
    for variants in list(jt.DEFAULT_SAY.values()) + [jt.GENERIC_SAY]:
        for line in variants:
            for banned in ("님", "오빠", "당신", "너"):
                assert banned not in line, line


def test_default_say_is_deterministic_per_call_id():
    for call_id in ("tc0", "abc123", ""):
        assert jt.default_say("launch_app", call_id) == jt.default_say("launch_app", call_id)


def test_default_say_varies_across_call_ids():
    """같은 도구라도 턴이 바뀌면(call_id가 바뀌면) 늘 같은 대사를 반복하지 않는다."""
    seen = {jt.default_say("launch_app", f"tc{i}") for i in range(20)}
    assert len(seen) >= 2
    assert seen <= set(jt.DEFAULT_SAY["app"])


def test_default_say_follows_the_tool_category():
    assert jt.default_say("take_note", "a") in jt.DEFAULT_SAY["notes"]
    assert jt.default_say("open_url", "a") in jt.DEFAULT_SAY["web"]
    assert jt.default_say("capture_screen", "a") in jt.DEFAULT_SAY["screen"]


def test_default_say_unknown_tool_falls_back_without_raising():
    for name in ("does_not_exist", "", None, 123):
        assert jt.default_say(name, "tc0") in jt.GENERIC_SAY
    assert jt.default_say("launch_app", None) in jt.DEFAULT_SAY["app"]


# ── 서버 실행 도구의 도구별 한마디(TOOL_SAY) — 카테고리표보다 우선 (스펙 2026-09-02 §3-2) ───

def test_tool_say_overrides_category_for_server_tools():
    assert jt.default_say("web_search", "a") in jt.TOOL_SAY["web_search"]
    assert jt.default_say("read_webpage", "a") in jt.TOOL_SAY["read_webpage"]
    assert set(jt.TOOL_SAY) == set(jt.SERVER_TOOLS)


def test_tool_say_lines_are_short_neutral_and_non_committal():
    """20자 이내·호칭 없음·결과를 미리 단정하지 않는다("찾아볼게요"는 되고 "~래요"는 안 된다)."""
    assert len(jt.TOOL_SAY["web_search"]) >= 5 and len(jt.TOOL_SAY["read_webpage"]) >= 3
    for name, variants in jt.TOOL_SAY.items():
        for line in variants:
            assert line.strip() == line and 4 <= len(line) <= jt.SAY_MAX_CHARS, (name, line)
            for banned in ("님", "오빠", "당신", "너", "래요", "라고", "이었", "였어"):
                assert banned not in line, (name, line)
            assert line.endswith("게요"), (name, line)


def test_tool_say_varies_across_call_ids():
    seen = {jt.default_say("web_search", f"tc{i}") for i in range(30)}
    assert len(seen) >= 3


# ── build_web_tools — 일반 채팅에 싣는 서버 실행 도구 2개 (스펙 2026-09-02 §2-1) ────────

def test_build_web_tools_returns_exactly_the_two_server_tools_in_catalog_form():
    tools = jt.build_web_tools()
    assert [t["function"]["name"] for t in tools] == ["web_search", "read_webpage"]
    full = {t["function"]["name"]: t for t in jt.build_tools({})}
    for t in tools:
        assert t == full[t["function"]["name"]]      # 자비스 프롬프트와 같은 정의(=데이터셋과 동일)


def test_build_web_tools_ignores_category_toggles():
    """일반 채팅의 웹 도구는 자비스 카테고리 토글과 무관하게 항상 2개."""
    assert jt.category_allowed("web_search", {"allow_web": False}) is False
    assert "web_search" not in [t["function"]["name"] for t in jt.build_tools({"allow_web": False})]
    assert len(jt.build_web_tools()) == 2


def test_tools_signature_follows_the_tool_set():
    """뷰 시작점을 도구 구성별로 기억하는 키(보고서 P1) — 같은 설정이면 같고, 카테고리·루틴 이름이 바뀌면 다르다."""
    base = jt.tools_signature(jt.build_tools({}))
    assert base and base == jt.tools_signature(jt.build_tools({}))
    assert base != jt.tools_signature(jt.build_tools({"allow_media": False}))
    assert base != jt.tools_signature(jt.build_tools({"routines": ["작업 세트"]}))
    assert jt.tools_signature([]) == "" and jt.tools_signature(None) == ""


def test_web_tool_names_are_server_tools():
    assert set(jt.WEB_TOOL_NAMES) <= jt.SERVER_TOOLS
    assert set(jt.TOOL_SAY) == set(jt.SERVER_TOOLS)


def test_default_say_hash_is_stable_across_processes():
    """내장 hash()는 프로세스마다 시드가 달라진다 — crc32 고정 해시여야 한다."""
    import zlib
    variants = jt.DEFAULT_SAY["app"]
    expected = variants[zlib.crc32(b"tc7") % len(variants)]
    assert jt.default_say("launch_app", "tc7") == expected


def test_parse_tool_calls_keeps_extra_content():
    msg = {"role": "assistant", "content": "", "tool_calls": [
        {"id": "c1", "type": "function", "function": {"name": "open_site", "arguments": "{}"},
         "extra_content": {"google": {"thought_signature": "SIG"}}},
        {"id": "c2", "type": "function", "function": {"name": "set_volume", "arguments": "{}"}}]}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].extra == {"google": {"thought_signature": "SIG"}} and calls[1].extra is None


# ── 자비스 새 도구(보고서 F19 기억 관리·F20 예약 루틴·F21 파일 보기) ────────────────────

def test_memory_category_defaults_on_for_old_clients_and_follows_an_explicit_flag():
    """구 클라(allow_memory 키 없음)는 켬, 명시적으로 false를 보낸 클라만 끔 — 서버 기본값이 구 클라 호환 규칙이다."""
    assert "memory" in jt.CATEGORIES and jt.DEFAULT_ALLOW["memory"] is True
    assert {"remember_fact", "forget_fact"} <= set(_names(jt.build_tools({})))
    assert not ({"remember_fact", "forget_fact"} & set(_names(jt.build_tools({"allow_memory": False}))))
    assert jt.category_allowed("remember_fact", {}) is True
    assert jt.category_allowed("forget_fact", {"allow_memory": False}) is False


def test_memory_tools_run_on_the_server_and_use_the_fact_categories():
    from Core.memory.facts import FACT_CATEGORIES
    for name in ("remember_fact", "forget_fact"):
        spec = jt.get_tool(name)
        assert spec.category == "memory" and spec.server_side is True
        assert spec.risk_group is None and spec.dynamic_risk is None
        assert name in jt.SERVER_TOOLS
    remember = jt.get_tool("remember_fact")
    assert remember.required == ("content",)
    assert tuple(remember.parameters["category"]["enum"]) == FACT_CATEGORIES, "기억 분류와 글자 단위로 같아야 한다"
    assert jt.get_tool("forget_fact").required == ("query",)


def test_memory_tool_phrases_do_not_promise_the_result():
    """기억 저장·삭제는 거부될 수 있다(꺼짐·상한·읽은 뒤·후보 여럿) — 미리 하는 한마디가 결과를 단정하지 않는다(S9 검토)."""
    for line in jt.TOOL_SAY["remember_fact"] + jt.TOOL_SAY["forget_fact"]:
        for banned in ("기억해 둘", "기억할게", "지울게", "잊을게", "적어 둘"):
            assert banned not in line, line


def test_remember_fact_asks_for_absolute_dates():
    """상대 날짜("내일")로 저장하면 다음 날 뜻이 바뀐다 — 추출기 규칙 3처럼 절대 날짜로 적게 한다."""
    assert "absolute" in jt.get_tool("remember_fact").parameters["content"]["description"]


def test_view_file_is_a_safe_file_tool_dispatched_to_the_client_by_name():
    """이미지는 클라가 첨부(tool_request), PDF·DOCX는 서버가 가로채 읽는다 — 카탈로그상으로는 클라 디스패치 도구."""
    spec = jt.get_tool("view_file")
    assert spec.category == "file" and spec.server_side is False and "view_file" not in jt.SERVER_TOOLS
    assert spec.required == ("path",)
    assert jt.risk_for("view_file", {"path": "a.pdf"}, {}) == "safe"
    assert jt.validate_args("view_file", {"path": "a.pdf", "start": 1800}) is None
    assert "minimum" in jt.validate_args("view_file", {"path": "a.pdf", "start": -1})


def test_alarm_and_reminder_take_an_optional_routine_name():
    for name in ("set_alarm", "add_reminder"):
        spec = jt.get_tool(name)
        assert spec.parameters["routine"]["type"] == "string"
        assert "routine" not in spec.required
        assert "routine" in spec.description, "모델이 인자의 뜻을 설명에서 읽는다"


def test_unused_stub_tools_are_not_in_the_catalog():
    """클라가 늘 미지원으로 답하던 도구 3개는 프롬프트에서 뺐다 — 새 도구 몫의 토큰(배터리 전후 동일 확인, S9)."""
    for name in ("clipboard_history", "ocr_active_window", "set_night_light"):
        assert jt.get_tool(name) is None


def test_enum_and_range_schemas_carry_no_duplicate_description():
    """enum·minimum/maximum이 이미 말하는 값을 description에 한 번 더 적지 않는다(토큰 예산, S9)."""
    for spec in jt.CATALOG:
        for key, schema in spec.parameters.items():
            desc = schema.get("description", "")
            if "enum" in schema:
                assert desc != "|".join(schema["enum"]), (spec.name, key)
            if "minimum" in schema and "maximum" in schema:
                assert desc != f"{schema['minimum']}-{schema['maximum']}", (spec.name, key)


def test_validate_args_treats_blank_required_strings_as_missing():
    """필수 문자열 인자가 빈 값이면 누락으로 되돌린다(클라 왕복 없음 — 클라는 빈 값을 '찾을 수 없음'으로 답했다, 묶음 S12).
    선택 인자의 빈 값은 그대로 둔다."""
    assert jt.validate_args("set_alarm", {"time": ""}) == "missing required argument: time"
    assert jt.validate_args("launch_app", {"name_or_path": "   "}) == "missing required argument: name_or_path"
    assert jt.validate_args("set_timer", {"seconds": 5, "label": ""}) is None
    assert jt.validate_args("launch_app", {"name_or_path": "notepad"}) is None


def test_validate_args_blank_cancel_label_points_to_list_timers():
    """라벨 없는 취소("타이머 꺼줘")를 빈 값으로 보내면 클라가 못 찾는다 — 목록에서 번호를 찾아 다시 부르게 알려 준다."""
    err = jt.validate_args("cancel_timer", {"id_or_label": ""})
    assert err.startswith("missing required argument: id_or_label") and "list_timers" in err


def test_build_tools_limits_client_tools_to_supported_tools_when_given():
    """jarvis.supported_tools(선택, 묶음 S12) — 클라가 실제로 실행하는 도구 이름 목록. 있으면 그 밖의 클라 실행 도구를 빼고,
    서버 실행 도구(웹·기억)는 카테고리 허용만 본다. 없거나 목록이 아니면 종전 그대로(구 클라·PC)."""
    glass = {f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in jt.CATEGORIES if c != "memory"}
    supported = ["set_timer", "cancel_timer", "list_timers", "set_volume", "set_brightness", "media_control"]
    names = [t["function"]["name"] for t in jt.build_tools({**glass, "supported_tools": supported})]
    # calculate(점검 2026-11-17) — timer 카테고리의 서버 실행 도구라 안경도 같이 받는다(클라 왕복이 없다)
    assert set(names) == set(supported) | {"web_search", "read_webpage", "remember_fact", "forget_fact", "calculate"}
    assert "power" in [t["function"]["name"] for t in jt.build_tools(glass)]          # 없으면 종전 그대로
    assert jt.build_tools({**glass, "supported_tools": "set_timer"}) == jt.build_tools(glass)   # 목록이 아니면 무시
    off = {**glass, "allow_timer": False, "supported_tools": supported}
    assert "set_timer" not in [t["function"]["name"] for t in jt.build_tools(off)]  # 카테고리가 꺼지면 목록에 있어도 뺀다


def test_undo_last_description_agrees_with_the_jarvis_addendum():
    """undo_last 설명이 지시문의 "'취소'·'되돌려'는 직전에 실제로 한 동작 기준, 대상이 불분명하면 되묻는다"와 어긋나지 않는다
    (예전 설명 "(no need to ask which)"는 되묻기를 막았다 — 데이터 분석 관찰, 묶음 S12). 취소·되돌려 단서는 남긴다."""
    desc = jt.get_tool("undo_last").description
    assert "no need to ask" not in desc and "취소" in desc and "되돌려" in desc


# ── Qwen XML 툴콜 폴백(묶음 S12) ─────────────────────────────────────────────────
# llama-server 네이티브 파싱이 실패해 Qwen3.8 XML 꼴 툴콜이 본문으로 새면 호출이 통째로 사라지고 앞의 한마디("맞춰 둘게요")만
# 나갔다(파인튜닝 점검 결함 M6) — 폴백이 이 꼴도 읽어 정상 호출로 실행한다(위험·확인 파이프라인 그대로, 출처 xml 표시).

def test_parse_tool_calls_reads_qwen_xml_fallback():
    """XML 꼴은 값을 원문 글자로 읽는다(묶음 S13 — JSON으로 다시 읽지 않는다). 형은 도구 스키마가 정한다(restore_text_args raw)."""
    content = ("네, 2분 맞춰 둘게요!\n\n<tool_call>\n<function=set_timer>\n<parameter=seconds>\n120\n</parameter>\n"
               "<parameter=label>\n라면\n</parameter>\n</function>\n</tool_call>")
    calls = jt.parse_tool_calls({"content": content})
    assert [(c.name, c.args, c.source) for c in calls] == [("set_timer", {"seconds": "120", "label": "라면"}, "xml")]
    assert jt.restore_text_args("set_timer", calls[0].args, raw=True) == {"seconds": 120, "label": "라면"}


def test_parse_tool_calls_xml_values_keep_multiline_text_and_json_scalars():
    content = ("<tool_call>\n<function=type_text>\n<parameter=text>\n줄1\n줄2\n</parameter>\n</function>\n</tool_call>"
               "<tool_call>\n<function=set_mute>\n<parameter=on>\ntrue\n</parameter>\n</function>\n</tool_call>")
    calls = jt.parse_tool_calls({"content": content})
    assert [(c.name, c.args) for c in calls] == [("type_text", {"text": "줄1\n줄2"}), ("set_mute", {"on": "true"})]
    assert [jt.restore_text_args(c.name, c.args, raw=True) for c in calls] == [{"text": "줄1\n줄2"}, {"on": True}]


def test_parse_tool_calls_native_and_json_fallback_sources():
    native = {"tool_calls": [{"id": "a", "function": {"name": "get_volume", "arguments": "{}"}}]}
    assert jt.parse_tool_calls(native)[0].source == "native"
    tagged = {"content": '<tool_call>{"name": "get_volume", "arguments": {}}</tool_call>'}
    assert jt.parse_tool_calls(tagged)[0].source == "json"


def test_restore_text_args_turns_json_scalars_back_into_text_for_string_params():
    """XML 꼴은 문자열 인자를 따옴표 없이 싣는다 — "3"(번호)이 3으로 읽히면 문자열 인자에는 다시 글자로 돌린다."""
    assert jt.restore_text_args("cancel_timer", {"id_or_label": 3}) == {"id_or_label": "3"}
    assert jt.restore_text_args("set_timer", {"seconds": 120, "label": 30}) == {"seconds": 120, "label": "30"}
    assert jt.restore_text_args("set_mute", {"on": True}) == {"on": True}
    assert jt.restore_text_args("type_text", {"text": True}) == {"text": "true"}
    assert jt.restore_text_args("없는_도구", {"x": 1}) == {"x": 1}



def test_xml_fallback_null_and_quoted_values():
    """XML 폴백(묶음 S13) — null은 인자에서 뺀다(글자 "null"을 보내지 않는다 — 필수 인자면 누락으로 되돌아간다). 문자열 인자는
    따옴표까지 원문 그대로 둔다(JSON으로 다시 읽지 않는다)."""
    content = ('<tool_call>\n<function=set_timer>\n<parameter=seconds>\n30\n</parameter>\n'
               '<parameter=label>\n"라면"\n</parameter>\n</function>\n</tool_call>')
    call = jt.parse_tool_calls({"content": content})[0]
    assert jt.restore_text_args(call.name, call.args, raw=True) == {"seconds": 30, "label": '"라면"'}
    null = '<tool_call>\n<function=cancel_timer>\n<parameter=id_or_label>\nnull\n</parameter>\n</function>\n</tool_call>'
    call = jt.parse_tool_calls({"content": null})[0]
    args = jt.restore_text_args(call.name, call.args, raw=True)
    assert args == {} and jt.validate_args("cancel_timer", args).startswith("missing required argument: id_or_label")
    assert jt.restore_text_args("set_timer", {"seconds": 30, "label": None}) == {"seconds": 30}     # JSON 꼴 null도 뺀다


def test_xml_fallback_string_args_keep_the_original_text():
    """문자열 인자는 공백·따옴표·지수 표기까지 원문 그대로 — 숫자 필드만 숫자로 바꾼다(묶음 S13)."""
    raw = {"seconds": "1e2", "label": "  1e5 \"따옴표\"  "}
    assert jt.restore_text_args("set_timer", raw, raw=True) == {"seconds": 100, "label": "  1e5 \"따옴표\"  "}
    assert jt.restore_text_args("set_timer", {"seconds": " 30.0 "}, raw=True) == {"seconds": 30}
    assert jt.restore_text_args("set_timer", {"seconds": "삼십"}, raw=True) == {"seconds": "삼십"}   # 못 읽으면 원문(검증이 되돌린다)
    assert jt.validate_args("set_timer", {"seconds": "삼십"}).startswith("argument 'seconds' has wrong type")
    assert jt.restore_text_args("set_mute", {"on": "False"}, raw=True) == {"on": False}
    assert jt.restore_text_args("set_volume", {"level": "40", "extra": "7"}, raw=True) == {"level": 40, "extra": 7}


def test_xml_fallback_parses_values_verbatim_without_trimming_spaces():
    content = ('<tool_call>\n<function=type_text>\n<parameter=text>\n  hello 1e5  \n</parameter>\n</function>\n</tool_call>')
    assert jt.parse_tool_calls({"content": content})[0].args == {"text": "  hello 1e5  "}


# ── 묶음 S13 후속: 마무리 답이 비었을 때의 대신 말 ─────────────────────────────────────────────────────────────
from Core.jarvis import say as _say      # noqa: E402


def test_empty_final_reply_reports_failure_when_nothing_succeeded():
    """도구가 전부 실패했는데 마무리 답이 비면 "처리했어요"가 아니라 실패 보고 + 첫 실패 사유."""
    out = _say.empty_final_reply([("launch_app", {}, False, "timeout")], [{"ok": False, "error": "timeout"}])
    assert out == "요청하신 작업을 하지 못했어요. 응답이 없었어요."
    assert _say.empty_final_reply([("set_volume", {}, False, "denied_by_user"), ("set_mute", {}, False, "timeout")],
                                  [{"ok": False, "error": "denied_by_user"}, {"ok": False, "error": "timeout"}]) \
        == "요청하신 작업을 하지 못했어요. 확인 창에서 취소됐어요."
    msg = "읽은 내용은 바로 기억하지 않아요 — 사용자가 다시 말해 주면 기억해요"
    assert _say.empty_final_reply([("remember_fact", {}, False, "needs_user_confirm")],
                                  [{"ok": False, "error": "needs_user_confirm", "output": msg}]) \
        == "요청하신 작업을 하지 못했어요. 읽은 내용은 바로 기억하지 않아요"
    assert _say.empty_final_reply([("x", {}, False, "weird_code")], [{"ok": False, "error": "weird_code"}]) \
        == "요청하신 작업을 하지 못했어요."


def test_empty_final_reply_summarizes_a_lookup_when_only_lookups_succeeded():
    assert _say.empty_final_reply([("get_volume", {}, True, None)], [{"ok": True, "output": "50%"}]) == "확인한 결과예요. 50%"
    long = "1. 메모장 (notepad)\n2. 탐색기 (explorer)\n3. 크롬"
    assert _say.empty_final_reply([("list_windows", {}, True, None)], [{"ok": True, "output": long}]) \
        == "확인한 결과예요. 1. 메모장"
    assert _say.empty_final_reply([("capture_screen", {}, True, None)], [{"ok": True, "output": "captured; image attached below"}]) \
        == "확인은 했는데 결과를 정리하지 못했어요."


def test_empty_final_reply_keeps_the_done_phrase_when_an_action_succeeded():
    assert _say.empty_final_reply([("list_timers", {}, True, None), ("set_timer", {}, True, None)],
                                  [{"ok": True, "output": "없음"}, {"ok": True, "output": "타이머 30초"}]) == _say.EMPTY_FINAL_DONE


@pytest.mark.parametrize("error, reason", [
    ("confirm_timeout", "확인 창에 답이 없었어요."), ("unsupported", "이 기기에서는 쓸 수 없는 기능이에요."),
    ("tool_not_available", "이 기기에서는 쓸 수 없는 기능이에요."), ("category_disabled", "꺼져 있는 기능이에요."),
    ("call_budget_exceeded", "한 번에 할 수 있는 횟수를 넘었어요."), ("cancelled", "중간에 멈췄어요."),
    ("missing required argument: seconds", "필요한 값이 빠졌거나 맞지 않았어요."),
    ("argument 'level' above maximum 100", "필요한 값이 빠졌거나 맞지 않았어요."), ("unknown_tool: foo", "모르는 기능이에요."),
    ("파일을 찾을 수 없습니다", "파일을 찾을 수 없습니다"),
])
def test_failure_reason_maps_error_codes_to_short_sentences(error, reason):
    assert _say.failure_reason(error, None) == reason


def test_empty_final_reply_does_not_read_out_external_content():
    """바깥 글을 들여오는 조회(클립보드·파일·웹 본문 — turn._EXTERNAL_READ_TOOLS)는 결과를 소리 내어 읽지 않는다(비밀번호·파일 내용이
    음성으로 나가지 않게). 숫자·아는 낱말이 없는 영문 결과와 구조 글(JSON 꼴)도 싣지 않는다."""
    secret = [("get_clipboard_text", {}, True, None)], [{"ok": True, "output": "비밀번호 1234"}]
    assert _say.empty_final_reply(*secret, unspoken={"get_clipboard_text"}) == _say.EMPTY_FINAL_LOOKUP_UNREADABLE
    playing = _say.empty_final_reply([("get_now_playing", {}, True, None)], [{"ok": True, "output": "Dynamite - BTS"}])
    assert playing == _say.EMPTY_FINAL_LOOKUP_UNREADABLE       # 영어 제목은 한국어 TTS로 읽지 않는다(리뷰 S13 사소 8)
    info = _say.empty_final_reply([("get_system_info", {}, True, None)], [{"ok": True, "output": '{"cpu": 12}'}])
    assert info == _say.EMPTY_FINAL_LOOKUP_UNREADABLE



@pytest.mark.parametrize("output, spoken", [
    ("volume: 50%", "음량 50%"), ("volume: 30% (muted)", "음량 30% 음소거"), ("brightness: 70%", "밝기 70%"),
    ("85% (charging)", "85% 충전 중"), ("speed: 120 Mbps", "120 Mbps"),
    ("chrome (pid 4120) cpu 12.5% mem 300 MB", "프로세서 12.5% 메모리 300 MB"),
    ("제목: 밤편지 | 아티스트: 아이유 | 앱: Spotify | 상태: Playing", "제목 밤편지, 아티스트 아이유, 상태 재생 중"),
    ("2026-10-03 (토) 09:45:12", "2026-10-03 (토) 09:45:12"), ("(예약된 타이머·알람이 없어요)", "예약된 타이머·알람이 없어요"),
])
def test_lookup_summary_reads_labels_and_numbers_not_english(output, spoken):
    """영어 도구 출력을 한국어 TTS가 그대로 읽지 않게(리뷰 S13 사소 8) — 키 이름은 한국어 라벨 표로(표에 없으면 값만), 영어가 섞인 값은
    숫자·단위·아는 상태 낱말만 읽는다."""
    out = _say.empty_final_reply([("get_volume", {}, True, None)], [{"ok": True, "output": output}])
    assert out == f"확인한 결과예요. {spoken}"


@pytest.mark.parametrize("output", ["Dynamite - BTS", "제목: Dynamite | 아티스트: BTS", "captured; image attached below"])
def test_lookup_summary_without_numbers_or_known_words_is_unreadable(output):
    out = _say.empty_final_reply([("get_now_playing", {}, True, None)], [{"ok": True, "output": output}])
    assert out == _say.EMPTY_FINAL_LOOKUP_UNREADABLE


# ── 점검 2026-11-17 — 종료 예약 상한·마이크 음소거·간격 반복·프롬프트에서 뺀 도구 ─────────────────

def test_power_delay_accepts_hours():
    """T1 — 상한이 3600일 때 모델이 "2시간 뒤"를 720초로 줄여 넣었다(실측 15/15). 하루까지 받는다."""
    assert jt.validate_args("power", {"action": "shutdown", "delay_sec": 7200}) is None
    assert jt.validate_args("power", {"action": "shutdown", "delay_sec": 86400}) is None
    assert jt.validate_args("power", {"action": "shutdown", "delay_sec": 86401}) == "argument 'delay_sec' above maximum 86400"
    assert "seconds" in jt.get_tool("power").parameters["delay_sec"]["description"]


def test_mic_mute_is_a_separate_client_tool():
    """T2 — "마이크 음소거"가 스피커 set_mute로 갔다(실측 10/10). 마이크 도구를 따로 두고 설명에서 둘을 가른다."""
    mic = jt.get_tool("set_mic_mute")
    assert mic.category == "system" and mic.server_side is False and mic.required == ("on",)
    assert mic.risk_group is None and mic.dynamic_risk is None
    assert "microphone" in mic.description and "speaker" in jt.get_tool("set_mute").description
    assert jt.validate_args("set_mic_mute", {"on": True}) is None


def test_set_timer_takes_repeat_flag():
    """T3 — "30분마다"가 한 번짜리로 예약됐다. set_timer가 되풀이 표식을 받는다."""
    spec = jt.get_tool("set_timer")
    assert spec.parameters["repeat"]["type"] == "boolean" and "repeat" not in spec.required
    assert jt.validate_args("set_timer", {"seconds": 1800, "label": "스트레칭", "repeat": True}) is None
    assert jt.validate_args("set_timer", {"seconds": 1800, "repeat": "yes"}) == "argument 'repeat' has wrong type (expected boolean)"


def test_retired_tools_stay_in_catalog_but_leave_the_prompt():
    """다른 도구와 겹쳐 프롬프트에서 뺀 도구(offered=False) — 모델에게는 보이지 않지만 정의는 남아 저장된 루틴 단계가 판정된다."""
    retired = {"get_battery", "run_command", "press_key", "speed_test_open"}
    assert {s.name for s in jt.CATALOG if not s.offered} == retired
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    names = {t["function"]["name"] for t in jt.build_tools(all_on)}
    assert not (names & retired) and len(names) == len(jt.CATALOG) - len(retired)
    for name in retired:
        assert jt.get_tool(name) is not None
    assert jt.validate_args("press_key", {"key": "enter"}) is None
    # 키 하나는 send_hotkey가 맡는다 — 설명이 그렇게 말해야 모델이 고른다
    assert "enter" in jt.get_tool("send_hotkey").description
