# ──────────────────────────────────────────────────────────────────────────────
# tests/test_dataset_tools.py
# 데이터셋 파이프라인의 순수 함수 — 한마디 검증기, 가나/한자 검출, 중복률, system 접미 규칙,
# 일반 채팅 행 조립. 네트워크·HF 없이 돈다.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pandas as pd
import pytest

import Core.ai.llm_prompts as lp
from devtools.dataset import common, step_a_system, step_b_say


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


# ── step_a_system ────────────────────────────────────────────────────────────

def test_step_a_system_apply_updates_only_missing_web():
    jarvis = "{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM
    persona_only = "{{PERSONA}}"
    already = jarvis + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    rows = [
        json.dumps([{"role": "system", "content": jarvis}, {"role": "user", "content": "hi"}], ensure_ascii=False),
        json.dumps([{"role": "system", "content": persona_only}, {"role": "user", "content": "hi"}], ensure_ascii=False),
        json.dumps([{"role": "system", "content": already}, {"role": "user", "content": "hi"}], ensure_ascii=False),
    ]
    df = pd.DataFrame({"messages": rows})
    out, changed, tails = step_a_system.apply(df)
    assert changed == 2
    contents = [json.loads(m)[0]["content"] for m in out["messages"]]
    assert all(common.system_is_valid(c) for c in contents)
    assert contents[0] == already
    assert contents[1] == persona_only + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    assert contents[2] == already
    assert tails[True] == 2 and tails[False] == 1


# ── step_b_say._user_text ───────────────────────────────────────────────────

def test_user_text_server_format():
    msgs = [
        {"role": "system", "content": "sys"},
        {"role": "user", "content": common.server_user_content("오늘 서울 날씨 어때?", "2026-09-02 14:03:11")},
        {"role": "assistant", "content": "", "tool_calls": []},
    ]
    assert step_b_say._user_text(msgs, 2) == "오늘 서울 날씨 어때?"


def test_user_text_plain_content():
    msgs = [
        {"role": "system", "content": "sys"},
        {"role": "user", "content": "그냥 질문이야"},
        {"role": "assistant", "content": "", "tool_calls": []},
    ]
    assert step_b_say._user_text(msgs, 2) == "그냥 질문이야"


# ── step_b_say split/merge chunks ───────────────────────────────────────────

def test_split_merge_chunks_roundtrip(tmp_path, monkeypatch):
    monkeypatch.setattr(common, "AUTHORED", tmp_path)
    persona = "lucia"
    items = [
        {"split": "tools_train", "id": f"id{i}", "msg_index": 1, "tool": "web_search",
         "arg": "q", "user": "u", "prior_tools": [], "say": ""}
        for i in range(5)
    ]
    path = step_b_say._worklist_path(persona)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(items, ensure_ascii=False), encoding="utf-8")

    chunk_paths = step_b_say.split_chunks(persona, chunk_size=2)
    assert len(chunk_paths) == 3
    for p in chunk_paths:
        chunk = json.loads(p.read_text(encoding="utf-8"))
        for it in chunk:
            it["say"] = f"say-{it['i']}"
        p.write_text(json.dumps(chunk, ensure_ascii=False), encoding="utf-8")

    merged_path = step_b_say.merge_chunks(persona)
    merged = json.loads(merged_path.read_text(encoding="utf-8"))
    assert [it["say"] for it in merged] == [f"say-{i}" for i in range(5)]
    assert all("i" not in it for it in merged)
    assert [it["id"] for it in merged] == [f"id{i}" for i in range(5)]
