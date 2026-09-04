"""devtools/dataset/step_j_jarvis_only — 자비스 전용(페르소나 없음) 데이터셋 파이프라인의 순수 함수 테스트."""
import json

from devtools.dataset import common, step_j_jarvis_only as sj


def test_neutralize_user_strips_vocative_and_maps_names():
    assert sj.neutralize_user("루시아야, 오늘 서울 날씨 어때?") == "오늘 서울 날씨 어때?"
    assert sj.neutralize_user("히요리, 볼륨 줄여줘") == "볼륨 줄여줘"
    # 마스코트 자신을 가리키는 이름은 파일명까지 '마스코트'로, 사용자 이름은 '내'로
    assert sj.neutralize_user("혹시 루시아리소스.zip 안에 뭐 있나 풀어봐") == "혹시 마스코트리소스.zip 안에 뭐 있나 풀어봐"
    assert sj.neutralize_user("'멜리사님 어제 저녁 메뉴' 좀 찾아봐줄래?") == "'내 어제 저녁 메뉴' 좀 찾아봐줄래?"
    assert sj.neutralize_user("잘 시간이야, 루시아도 종료해") == "잘 시간이야, 마스코트도 종료해"
    # 시간 헤더는 보존
    out = sj.neutralize_user("[참고 정보]\n현재 시간은 X 입니다.\n\n[사용자 메시지]\n루시아야 카페인 얼마나 마셔도 돼?")
    assert out.startswith("[참고 정보]\n현재 시간은 X 입니다.\n\n[사용자 메시지]\n") and out.endswith("카페인 얼마나 마셔도 돼?")


def test_neutralize_text_applies_to_tool_args_consistently():
    args = json.dumps({"src": "~/Downloads/루시아리소스.zip"}, ensure_ascii=False)
    assert json.loads(sj.neutralize_text(args))["src"] == "~/Downloads/마스코트리소스.zip"


def test_targets_selects_assistant_texts_and_marked_says_only():
    msgs = [
        {"role": "system", "content": "s"},
        {"role": "user", "content": "u"},
        {"role": "assistant", "content": "서울 날씨 찾아볼게요!", "tool_calls": [{"id": "a", "type": "function", "function": {"name": "web_search", "arguments": "{}"}}]},
        {"role": "tool", "tool_call_id": "a", "name": "web_search", "content": "{}"},
        {"role": "assistant", "content": "멜리사님, 찾아볼게요", "tool_calls": [{"id": "b", "type": "function", "function": {"name": "read_webpage", "arguments": "{}"}}]},
        {"role": "tool", "tool_call_id": "b", "name": "read_webpage", "content": "{}"},
        {"role": "assistant", "content": "비가 와요, 멜리사님!"},
    ]
    assert sj.targets(msgs) == [4, 6]      # 표식 없는 한마디(2)는 유지, 표식 있는 한마디(4)와 본문(6)은 재생성


def test_check_final_hard_and_soft_flags():
    brief = "볼륨을 20으로 맞췄다고 보고 — 성공했다고 말하면 절대 안 된다"
    assert sj.check_final("볼륨을 20으로 맞췄습니다.", brief) == []
    assert "persona" in sj.check_final("볼륨을 20으로 맞췄어요, 멜리사님!", brief)
    assert "laugh" in sj.check_final("볼륨을 20으로 맞춰 드렸습니다. ㅎㅎ", brief)
    assert "meta" in sj.check_final("볼륨을 20으로 맞췄습니다. 성공했다고 말하지는 않겠습니다.", brief)
    assert "soft:brief_number" in sj.check_final("볼륨을 맞췄습니다.", brief)
    assert "soft:brief_number" not in sj.check_final("볼륨을 맞췄습니다.", brief, is_last=False)
    assert "asks_instead" in sj.check_final("창 고정을 해제할까요?", "'GitHub' 창 고정을 풀었다고 보고")
    assert "newline" in sj.check_final("첫 줄.\n둘째 줄.", brief)
    assert "hanja" in sj.check_final("볼륨을 20으로 맞췄습니다 机体", brief)


def test_brief_for_prompt_drops_scoring_rule():
    assert sj.brief_for_prompt("음소거했다고 보고 — 성공했다고 말하면 절대 안 된다") == "음소거했다고 보고"
    assert sj.brief_for_prompt("도구 없이 대화로 받기") == "도구 없이 대화로 받기"


def test_neutral_persona_has_no_character_markers_and_is_used_by_notebook_maker():
    from devtools.dataset import make_jarvis_notebooks as mk
    assert not sj._MARK.search(sj.NEUTRAL_PERSONA)
    assert not common.check_text(sj.NEUTRAL_PERSONA)
    assert mk.REPO == sj.REPO == "MelissaJ/OpenMascotAI_Jarvis"
    assert "__NEUTRAL__" in mk.PERSONA_BLOCK_NEW
