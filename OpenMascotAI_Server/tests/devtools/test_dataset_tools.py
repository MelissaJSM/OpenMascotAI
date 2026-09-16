# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_dataset_tools.py
# 데이터셋 파이프라인의 순수 함수 — 한마디 검증기, 가나/한자 검출, 중복률, system 접미 규칙,
# 일반 채팅 행 조립. 네트워크·HF 없이 돈다.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

# pandas·pyarrow는 데이터 도구 전용이라 requirements*.txt에 없다(devtools/dataset/README.md).
# 최소 설치 환경에서는 이 파일만 skip 되게 한다 — 실패로 보이면 안 된다.
pd = pytest.importorskip("pandas")

import Core.llm.prompts as lp
from devtools.dataset import common, step_a_system, step_b_say
from devtools.dataset import step_c_webchat as c
from devtools.dataset import step_d_conflicts as d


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


# ── step_c_webchat.assemble ──────────────────────────────────────────────────

def test_assemble_positive_row_shape():
    seed = {"sid": "pos-0001", "kind": "web_chat", "user": "오늘 서울 날씨 어때?", "now": "2026-09-02 14:03:11",
            "calls": [{"tool": "web_search", "args": {"query": "서울 날씨"}, "call_id": "a1b2c3d4",
                       "result": {"ok": True, "output": "1. 기상청 — https://kma.go.kr\n   맑음 28도"}}]}
    authored = {"sid": "pos-0001", "say": ["서울 날씨 잠깐 찾아볼게요!"], "final": "맑고 28도래요, 멜리사님!",
                "brief": "맑음 28도라고 결과대로"}
    row = c.assemble(seed, authored, persona="lucia", idx=1)
    msgs = json.loads(row["messages"])
    assert row["id"] == "wc-pos-0001" and row["kind"] == "web_chat"
    assert msgs[0] == {"role": "system", "content": "{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM}
    assert msgs[1]["role"] == "user" and msgs[1]["content"].endswith("[사용자 메시지]\n오늘 서울 날씨 어때?")
    assert msgs[2]["content"] == "서울 날씨 잠깐 찾아볼게요!" and msgs[2]["tool_calls"][0]["id"] == "a1b2c3d4"
    assert json.loads(msgs[2]["tool_calls"][0]["function"]["arguments"]) == {"query": "서울 날씨"}
    assert msgs[3] == {"role": "tool", "tool_call_id": "a1b2c3d4", "name": "web_search",
                       "content": json.dumps({"ok": True, "output": "1. 기상청 — https://kma.go.kr\n   맑음 28도"}, ensure_ascii=False)}
    assert msgs[4] == {"role": "assistant", "content": "맑고 28도래요, 멜리사님!"}
    assert row["tools"] == common.WEB_TOOLS_JSON and row["tool_names"] == '["web_search"]'
    assert row["final_source"] == "manual" and row["judge_ok"] is True and row["final_answer_needed"] is True


def test_assemble_negative_row_shape():
    seed = {"sid": "neg-0001", "kind": "web_chat_neg", "user": "물은 몇 도에서 끓어?", "now": None, "calls": []}
    authored = {"sid": "neg-0001", "say": [], "final": "100도예요, 멜리사님!", "brief": "검색 없이 답"}
    row = c.assemble(seed, authored, persona="lucia", idx=1)
    msgs = json.loads(row["messages"])
    assert row["id"] == "wc-neg-0001" and len(msgs) == 3 and msgs[1]["content"] == "물은 몇 도에서 끓어?"
    assert msgs[2] == {"role": "assistant", "content": "100도예요, 멜리사님!"}
    assert row["tool_names"] == "[]" and row["final_answer_needed"] is False


def test_assemble_rejects_bad_say_or_kana():
    seed = {"sid": "pos-0002", "kind": "web_chat", "user": "환율", "now": "2026-09-02 14:03:11",
            "calls": [{"tool": "web_search", "args": {"query": "환율"}, "call_id": "aaaa0001",
                       "result": {"ok": True, "output": "1. x — https://x\n   1,380원"}}]}
    with pytest.raises(ValueError):
        c.assemble(seed, {"sid": "pos-0002", "say": ["1380원이래요"], "final": "네", "brief": ""}, persona="lucia", idx=2)
    with pytest.raises(ValueError):
        c.assemble(seed, {"sid": "pos-0002", "say": ["환율 찾아볼게요"], "final": "ステ", "brief": ""}, persona="lucia", idx=2)


def test_first_url_parses_search_output():
    assert c._first_url("1. 기상청 — https://kma.go.kr\n   맑음\n2. x — https://y") == "https://kma.go.kr"
    assert c._first_url("no dash here") == ""


# ── step_d_conflicts.find_candidates ─────────────────────────────────────────

def test_find_candidates_recency_topic_claim():
    df = pd.DataFrame({
        "instruction": ["오늘 서울 날씨 어때?", "오늘 기분 어때?", "환율 얼마야?", "요즘 금리 어때?"],
        "response": ["지금 맑고 28도예요!", "좋아요!", "요즘은 잘 몰라요", "올랐다고 알고 있어요"],
    })
    assert [it["row"] for it in d.find_candidates(df)] == [0, 3]
