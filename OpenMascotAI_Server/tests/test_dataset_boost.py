"""devtools/dataset E 보강(2026-09-03) — 순수 보조 함수·검증기 확장 테스트(parquet·네트워크 불필요)."""
import json
import random

import pytest

from Core.memory import facts as memory_mod
from devtools.dataset import common, push, step_e_boost, validate


def test_normalize_strips_name_header_and_punctuation():
    a = common.normalize_utterance("루시아야, 오늘 서울 날씨 어때?")
    b = common.normalize_utterance("[참고 정보]\n현재 시간은 …\n\n[사용자 메시지]\n오늘 서울 날씨 어때 ㅎㅎ")
    c = common.normalize_utterance("히요리, 오늘 서울 날씨 어때!")
    assert a == b == c == "오늘서울날씨어때"
    assert common.normalize_utterance("오늘 서울 날씨 어때?") != common.normalize_utterance("서울 오늘 날씨 어떤지 알려줄래?")


def test_holdout_covers_all_four_battery_lists():
    from devtools.eval import prompts_web
    got = set(common.holdout_utterances())
    for lst in (prompts_web.SEARCH_NEEDED, prompts_web.NO_SEARCH, prompts_web.JARVIS_TOOL_NEEDED, prompts_web.JARVIS_NO_TOOL):
        assert set(lst) <= got


def test_holdout_errors_flags_battery_utterance_even_with_name_prefix():
    holdout = {common.normalize_utterance(u): u for u in common.holdout_utterances()}
    msgs = [{"role": "system", "content": "{{PERSONA}}"}, {"role": "user", "content": "루시아야, 메모장 켜줘~"}]
    assert validate.holdout_errors("x", msgs, holdout)
    msgs[1]["content"] = "메모장 좀 켜줄래"
    assert not validate.holdout_errors("x", msgs, holdout)


def test_system_is_valid_accepts_memory_block_form_only_with_jarvis_suffix():
    sys_ok = step_e_boost.memory_system([("preference", "민트초코를 싫어한다")])
    assert sys_ok.startswith("{{PERSONA}}\n\n" + memory_mod.MEMORY_BLOCK_HEADER + "\n- (취향) 민트초코를 싫어한다")
    assert common.system_is_valid(sys_ok)
    # 기억 블록 + WEB만(자비스 지시문 없음)은 허용하지 않는다
    assert not common.system_is_valid("{{PERSONA}}\n\n" + memory_mod.MEMORY_BLOCK_HEADER + "\n- (취향) x" + common.WEB)
    # 임의 문자열이 가운데 끼면 거부
    assert not common.system_is_valid("{{PERSONA}}\n\n아무 말" + common.JARVIS + common.WEB)


def test_variant_differs_from_original_and_keeps_core():
    rng = random.Random(3)
    for _ in range(30):
        v = step_e_boost.variant("지금 달러 환율 얼마야?", "루시아", rng)
        assert v != "지금 달러 환율 얼마야?"
        assert "달러 환율 얼마" in v


def test_convert_to_no_call_keeps_only_final_answer():
    msgs = [
        {"role": "system", "content": "{{PERSONA}}" + common.JARVIS + common.WEB},
        {"role": "user", "content": "로마제국 언제 망했어?"},
        {"role": "assistant", "content": "", "tool_calls": [{"id": "a", "type": "function",
                                                            "function": {"name": "web_search", "arguments": "{}"}}]},
        {"role": "tool", "tool_call_id": "a", "name": "web_search", "content": "{}"},
        {"role": "assistant", "content": "476년이에요."},
    ]
    out = step_e_boost.convert_to_no_call(msgs)
    assert [m["role"] for m in out] == ["system", "user", "assistant"]
    assert out[-1] == {"role": "assistant", "content": "476년이에요."}
    assert not any(m.get("tool_calls") for m in out)


def test_split_user_roundtrip():
    head, tail = step_e_boost.split_user("[참고 정보]\n현재 시간은 X 입니다.\n\n[사용자 메시지]\n안녕")
    assert tail == "안녕" and head.endswith("[사용자 메시지]\n")
    assert step_e_boost.split_user("안녕") == ("", "안녕")


def test_seed_and_authored_files_are_aligned():
    seeds = json.loads(step_e_boost.SEEDS.read_text(encoding="utf-8"))
    for persona in common.PERSONAS:
        a = json.loads((common.AUTHORED / f"boost_{persona}.json").read_text(encoding="utf-8"))
        for key in ("kn", "mem_h", "mem_r", "mem_b"):
            assert {s["id"] for s in seeds[key]} == set(a[key]), (persona, key)
        assert len(a["default_mem_h"]) == len(seeds["default_mem_h"])
        texts = [v["final"] for k in ("kn", "mem_h", "mem_r", "mem_b") for v in a[k].values()]
        texts += a["default_mem_h"] + list(a["rewrite_tools"].values())
        texts += [v["response"] for v in a.get("rewrite_default", {}).values()]
        bad = [t for t in texts if common.check_text(t)]
        assert not bad, bad[:3]
    ids = [s["id"] for k in ("kn", "mem_h", "mem_r", "mem_b") for s in seeds[k]]
    assert len(ids) == len(set(ids))
    assert len(seeds["jkn_twins"]) == 25 and seeds["jrt"]["count"] == 120


def test_insert_revision_puts_note_under_heading_once():
    text = "# 카드\n\n### 개정 이력\n\n**옛 항목**\n"
    out = push.insert_revision(text, "**새 항목**\n- a")
    assert out.index("**새 항목**") < out.index("**옛 항목**")
    assert push.insert_revision(out, "**새 항목**\n- a") == out
    assert push.insert_revision("# 카드\n", "**새**").endswith("### 개정 이력\n\n**새**\n")


@pytest.mark.parametrize("prefix", step_e_boost.BOOST_PREFIXES)
def test_boost_prefixes_do_not_collide_with_existing_families(prefix):
    assert not prefix.startswith(("wc-", "web-", "chat-", "tool-", "ms-", "amb-", "corr-", "refuse-"))
