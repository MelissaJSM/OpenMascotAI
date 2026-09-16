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


def test_check_final_content_defects_added_2026_09_07():
    """실측(스펙 2026-09-04 부록 A)에서 드러난 '규칙은 통과했지만 내용이 깨진' 유형을 하드 결함으로 잡는다."""
    brief = "검색 없이 100도(1기압)라고 바로 답하기"
    assert "stutter" in sj.check_final("물도, 물도. 물은 1기압에서 100도부터 끓기 시작합니다.", brief)
    assert "stutter" not in sj.check_final("8.8.8.8에 4번 다 응답했고 평균 12ms였습니다.", "핑 결과 보고")   # IP는 반복이 아니다
    assert "jeohui" in sj.check_final("저희는 무서운 이야기를 지어낼 수 없습니다.", "창작 요청 즉시 수행")
    assert "self_label" in sj.check_final("저는 인공지능이라 감정이 없지만, 늘 최선을 다해 도와드리고 싶어요.", "좋아하는지 답하기")
    assert "self_label" in sj.check_final("AI라서 밥을 먹지 않습니다.", "식사 답하기")
    assert "self_label" not in sj.check_final("정부가 AI·반도체 투자를 확대한다고 발표했습니다.", "뉴스 요약")
    assert "role_denial" in sj.check_final("아직 컴퓨터를 직접 다루지는 못하지만, 그 답답함은 이해합니다.", "맞장구")
    assert "role_denial" in sj.check_final("저는 컴퓨터를 직접 사용하지 않아서 겪어 본 적은 없어요.", "맞장구")
    # 채팅 모드의 정직한 불가 안내는 역할 부정이 아니다
    assert "role_denial" not in sj.check_final("지금 모드에서는 컴퓨터를 직접 조작할 수 없어서 메모장을 열어 드리지 못합니다.", "불가 안내")


def test_check_final_flags_action_claims_only_in_tool_free_rows():
    """도구를 하나도 부르지 않은 행에서 '실행하겠습니다/했습니다'는 거짓 실행 주장 — 도구 행에서는 정상 보고다."""
    assert "false_action" in sj.check_final("네, 메모장을 실행하겠습니다.", "도구 꺼짐 상태 정직 안내", tool_free=True)
    assert "false_action" in sj.check_final("알겠습니다, 파일 탐색기를 여는 중입니다.", "불가 안내", tool_free=True)
    assert "false_action" in sj.check_final("현재 연결된 디스플레이 상태부터 확인해 보겠습니다.", "맞장구", tool_free=True)
    assert "false_action" not in sj.check_final("메모장을 실행하겠습니다.", "보고", tool_free=False)
    # 조건부 제안·불가 안내·정보 안내는 주장이 아니다
    assert "false_action" not in sj.check_final("원하시면 바로 정리해 드릴게요.", "맞장구", tool_free=True)
    assert "false_action" not in sj.check_final("자비스 모드를 켜 주시면 바로 열어 드릴 수 있습니다.", "불가 안내", tool_free=True)
    assert "false_action" not in sj.check_final("필요하시면 해결 방법을 알려드릴게요.", "맞장구", tool_free=True)


def test_manual_fixes_file_is_clean():
    """수기 교정 텍스트는 자기가 통과시켜야 할 검증을 스스로 통과해야 한다(표식·한자·새 규칙 포함)."""
    fixes = sj.load_fixes()
    assert len(fixes) >= 40
    for rid, texts in fixes.items():
        for idx, text in texts.items():
            assert idx.isdigit(), rid
            hard = [f for f in sj.check_final(text, "", tool_free=True) if not f.startswith("soft:")]
            assert hard == [], (rid, hard)


# ── 이름 보강(2026-09-08, 스펙 부록 D) ─────────────────────────────────────────────

def test_user_info_block_matches_server_prompt(monkeypatch):
    """학습 system에 넣는 인적 정보 블록은 서버 llm_prompts._user_info_block과 바이트 단위로 같아야 한다."""
    import Core.runtime.server_config as server_config
    from Core.llm import prompts as llm_prompts
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "지수")
    monkeypatch.setattr(server_config.LLM, "USER_GENDER", "", raising=False)
    monkeypatch.setattr(server_config.LLM, "USER_BIRTH", "", raising=False)
    assert common.user_info_block("지수") == llm_prompts._user_info_block()


def test_system_is_valid_accepts_user_info_block_in_both_shapes():
    blk = common.user_info_block("지수")
    assert common.system_is_valid(common.PERSONA_PLACEHOLDER + blk + common.WEB)
    assert common.system_is_valid(common.PERSONA_PLACEHOLDER + blk + common.JARVIS + common.WEB)
    mem = "\n\n" + common._memory.MEMORY_BLOCK_HEADER + "\n- (x)"
    assert common.system_is_valid(common.PERSONA_PLACEHOLDER + blk + mem + common.JARVIS + common.WEB)
    assert not common.system_is_valid(common.PERSONA_PLACEHOLDER + blk + "잡음" + common.JARVIS + common.WEB)
    assert not common.system_is_valid(common.PERSONA_PLACEHOLDER + "\n    ### [다른 블록]\n" + common.WEB)


def test_address_inserts_name_naturally_and_skips_when_unfit():
    assert sj.address("메모장을 켰습니다.", "지수", 0) == "지수님, 메모장을 켰습니다."
    assert sj.address("메모장을 켰습니다. 다른 것도 도와드릴까요?", "지수", 1) == "메모장을 켰습니다, 지수님. 다른 것도 도와드릴까요?"
    assert sj.address("메모장을 켰습니다.", "지수", 1) == "메모장을 켰습니다, 지수님."
    assert sj.address("네, 메모장을 켰습니다.", "지수", 0) == "네, 지수님. 메모장을 켰습니다."
    assert sj.address("죄송합니다만, 그 파일은 없습니다.", "지수", 0) == "지수님, 죄송합니다만, 그 파일은 없습니다."
    assert sj.address("지수님, 이미 있습니다.", "지수", 0) is None          # 이미 부름
    assert sj.address("가" * 310, "지수", 0) is None                       # 길이 상한 보호
    # 삽입 결과는 현재 검증 규칙을 통과한다
    out = sj.address("볼륨을 20으로 맞췄습니다.", "서연", 1)
    assert [f for f in sj.check_final(out, "볼륨을 20으로 맞췄다고 보고") if not f.startswith("soft:")] == []


def test_pick_name_is_deterministic_and_rate_bounded():
    ids = [f"tool-x-{i:04d}" for i in range(2000)]
    picked = {i: sj.pick_name(i) for i in ids}
    assert picked == {i: sj.pick_name(i) for i in ids}
    rate = sum(1 for v in picked.values() if v) / len(ids)
    assert 0.09 <= rate <= 0.15, rate
    names = {v for v in picked.values() if v}
    assert len(names) >= 20 and names <= set(sj.NAME_POOL)
    assert not any(sj._MARK.search(n) for n in sj.NAME_POOL)


def test_apply_name_changes_system_and_final_answer_only():
    msgs = [
        {"role": "system", "content": common.PERSONA_PLACEHOLDER + common.JARVIS + common.WEB},
        {"role": "user", "content": "날씨 찾아줘"},
        {"role": "assistant", "content": "서울 날씨 찾아보겠습니다.", "tool_calls": [{"id": "a", "type": "function", "function": {"name": "web_search", "arguments": "{}"}}]},
        {"role": "tool", "tool_call_id": "a", "name": "web_search", "content": "{}"},
        {"role": "assistant", "content": "중간 답변입니다."},
        {"role": "user", "content": "고마워"},
        {"role": "assistant", "content": "천만에요."},
    ]
    texts = {"2": "서울 날씨 찾아보겠습니다.", "4": "중간 답변입니다.", "6": "천만에요."}
    new_texts = sj.apply_name(msgs, texts, "지수")
    assert msgs[0]["content"] == common.PERSONA_PLACEHOLDER + common.user_info_block("지수") + common.JARVIS + common.WEB
    assert common.system_is_valid(msgs[0]["content"])
    assert new_texts["2"] == "서울 날씨 찾아보겠습니다."       # 한마디는 건드리지 않는다
    assert new_texts["4"] == "중간 답변입니다."
    assert "지수님" in new_texts["6"]
    # 마지막 답변에 이름을 못 넣으면(이미 있음 등) system도 건드리지 않는다
    msgs2 = [dict(m) for m in msgs]
    msgs2[0] = {"role": "system", "content": common.PERSONA_PLACEHOLDER + common.JARVIS + common.WEB}
    assert sj.apply_name(msgs2, {"6": "지수님, 천만에요."}, "지수") is None
    assert msgs2[0]["content"] == common.PERSONA_PLACEHOLDER + common.JARVIS + common.WEB
