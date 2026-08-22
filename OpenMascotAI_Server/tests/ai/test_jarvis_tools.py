# tests/ai/test_jarvis_tools.py
import json

import pytest

import Core.ai.jarvis_tools as jt


def _names(tools):
    return [t["function"]["name"] for t in tools]


def test_catalog_names_unique_and_categories_known():
    names = [s.name for s in jt.CATALOG]
    assert len(names) == len(set(names)), "도구 이름 중복"
    for spec in jt.CATALOG:
        assert spec.category in jt.CATEGORIES, spec.name
        assert spec.risk_group in (None, *jt.RISK_GROUPS), spec.name
        assert len(spec.description) <= 120, f"{spec.name} 설명이 너무 길다"
        assert isinstance(spec.parameters, dict)
        for req in spec.required:
            assert req in spec.parameters, f"{spec.name}: required {req}가 parameters에 없음"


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
    ("power", {"action": "lock"}, {}, "safe"),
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
