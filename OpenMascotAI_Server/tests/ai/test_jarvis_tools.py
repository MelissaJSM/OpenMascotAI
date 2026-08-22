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
