# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_dataset_validate.py
# devtools/dataset/validate.py의 순수 함수 row_errors 단위 테스트.
# parquet·HF 없이 messages/tools 파이썬 객체만으로 검사한다.
# ──────────────────────────────────────────────────────────────────────────────
import copy
import json

from devtools.dataset import common, validate

GOOD_SYSTEM = common.PERSONA_PLACEHOLDER + common.WEB


def _good_messages(content="환율 좀 볼게"):
    return [
        {"role": "system", "content": GOOD_SYSTEM},
        {
            "role": "user",
            "content": "오늘 환율 좀 알려줘",
        },
        {
            "role": "assistant",
            "content": content,
            "tool_calls": [
                {
                    "id": "call_1",
                    "type": "function",
                    "function": {
                        "name": "web_search",
                        "arguments": json.dumps({"query": "오늘 환율"}, ensure_ascii=False),
                    },
                }
            ],
        },
        {"role": "tool", "tool_call_id": "call_1", "content": "1 USD = 1,300 KRW"},
        {"role": "assistant", "content": "확인했어요, 오늘은 1달러에 1300원이에요."},
    ]


def _good_tools():
    return json.loads(common.WEB_TOOLS_JSON)


def test_good_row_has_no_errors():
    assert validate.row_errors("wc-0001", _good_messages(), _good_tools()) == []


def test_system_without_web_flagged():
    messages = _good_messages()
    messages[0]["content"] = common.PERSONA_PLACEHOLDER + common.JARVIS
    errors = validate.row_errors("wc-0002", messages, _good_tools())
    assert any("system" in e for e in errors)


def test_empty_content_before_web_call_flagged():
    messages = _good_messages(content="")
    errors = validate.row_errors("wc-0003", messages, _good_tools())
    assert any("한마디" in e for e in errors)


def test_committal_say_content_flagged():
    messages = _good_messages(content="1300원이래요")
    errors = validate.row_errors("wc-0004", messages, _good_tools())
    assert any("한마디 결함" in e for e in errors)


def test_mutated_tool_definition_flagged():
    tools = copy.deepcopy(_good_tools())
    tools[0]["function"]["description"] = tools[0]["function"]["description"] + " (변조됨)"
    errors = validate.row_errors("wc-0005", _good_messages(), tools)
    assert any("정의" in e for e in errors)


def test_kana_in_final_answer_flagged():
    messages = _good_messages()
    messages[-1]["content"] = "확인했어요, ステ이지 근처예요."
    errors = validate.row_errors("wc-0006", messages, _good_tools())
    assert any("kana" in e for e in errors)
