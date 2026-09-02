# ──────────────────────────────────────────────────────────────────────────────
# tests/test_dataset_tools.py
# 데이터셋 파이프라인의 순수 함수 — 한마디 검증기, 가나/한자 검출, 중복률, system 접미 규칙,
# 일반 채팅 행 조립. 네트워크·HF 없이 돈다.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import Core.ai.llm_prompts as lp
from devtools.dataset import common


@pytest.mark.parametrize("line", ["서울 날씨 잠깐 찾아볼게요!", "환율 좀 볼게", "카페인 권장량 찾아볼게요"])
def test_say_ok(line):
    assert common.check_say(line) == []


@pytest.mark.parametrize("line,flag", [
    ("찾아봤더니 400mg이래요", "committal"),
    ("서울은 맑대요", "committal"),
    ("네", "too_short"),
    ("지금 바로 인터넷에서 서울 날씨를 아주 자세히 한번 찾아볼게요", "too_long"),
    ("ステージ 찾아볼게요", "kana"),
    ("桃瀬 찾아볼게", "hanja"),
    ("당신 것 찾아볼게요", "addressee"),
])
def test_say_flags(line, flag):
    assert flag in common.check_say(line)


def test_duplicate_ratio():
    assert common.duplicate_ratio(["a", "b", "c", "a"]) == pytest.approx(0.25)
    assert common.duplicate_ratio([]) == 0.0


def test_expected_system_suffix_rules():
    jarvis = "{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM
    assert common.new_system(jarvis) == jarvis + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    assert common.new_system("{{PERSONA}}") == "{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    already = jarvis + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    assert common.new_system(already) == already          # 멱등
    with pytest.raises(ValueError):
        common.new_system("{{PERSONA}}\n\n[알 수 없음]")


def test_system_is_valid_after_update():
    assert common.system_is_valid("{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM + lp.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert common.system_is_valid("{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert not common.system_is_valid("{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM)


def test_user_content_server_format():
    c = common.server_user_content("오늘 서울 날씨 어때?", "2026-09-02 14:03:11")
    assert c.startswith("[참고 정보]\n현재 시간은 2026-09-02 14:03:11 입니다.")
    assert c.endswith("\n\n[사용자 메시지]\n오늘 서울 날씨 어때?")


def test_tool_names_sorted_json():
    assert common.tool_names_json(["web_search", "read_webpage"]) == '["read_webpage", "web_search"]'
