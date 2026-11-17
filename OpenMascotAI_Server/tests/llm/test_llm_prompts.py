# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_llm_prompts.py
# 프롬프트 빌더(Core/llm/prompts) — 페르소나·인적 정보 주입 규칙, 검색 문맥 비주입(라우터 퇴역).
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
from datetime import datetime, timedelta, timezone

import Core.llm.prompts as llm_prompts
import Core.llm.rag_search as rag_search
import Core.runtime.server_config as server_config


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def test_chat_prompt_never_injects_search_context(monkeypatch):
    """검색분류 라우터 퇴역(스펙 2026-09-02 §8) — 검색 질문이라도 프롬프트에 검색 문맥·지시를
    미리 넣지 않는다. 최신 정보는 모델이 web_search 도구를 직접 불러 얻는다."""
    _set_persona(monkeypatch)
    messages = llm_prompts._build_chat_messages("오늘 날씨", [], "", has_image=False)
    user = messages[-1]["content"]
    assert "[실시간 네트워크 참고 정보]" not in user
    assert "[검색 관련 지시사항]" not in user
    assert user.endswith("[사용자 메시지]\n오늘 날씨")
    assert "현재 시간은" in user


class _LocalClock(datetime):
    """now()가 고정 시각을 돌려주는 datetime — 시스템 현지 시각은 2026-03-01 21:07:05(UTC-5 흉내).
    시간대를 넘기면 그 시간대로 바꾼 값을 준다 — Asia/Seoul 고정이면 다음 날 11:07:05가 나와 드러난다."""

    @classmethod
    def now(cls, tz=None):
        instant = datetime(2026, 3, 1, 21, 7, 5, tzinfo=timezone(timedelta(hours=-5)))
        return instant.astimezone(tz) if tz is not None else cls(2026, 3, 1, 21, 7, 5)


def test_chat_prompt_uses_system_local_time_in_the_same_format(monkeypatch):
    """현재 시각은 시스템 현지 시각이다 — 관찰·DB·자비스 시각 도구가 현지 시각이라 서울 고정이면 서버 안에서도 어긋났다
    (보고서 D14). 형식(YYYY-MM-DD HH:MM:SS)과 문장은 그대로 — 학습 데이터·KV 캐시 규칙이 이 모양에 기대고 있다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_prompts, "datetime", _LocalClock)

    user = llm_prompts._build_chat_messages("안녕", [], "")[-1]["content"]

    assert "현재 시간은 2026-03-01 21:07:05 입니다." in user
    assert not hasattr(llm_prompts, "pytz")


def test_chat_prompt_adds_weekday_and_week_ranges_below_the_time_line(monkeypatch):
    """점검 2026-11-17 T4 — 현재 시각 줄에 요일이 없어 "다음 주 금요일"이 이번 주로 잡혔다(실측 0/9). 현재 시각 줄은 그대로 두고
    그 아래 줄에 오늘 요일과 이번 주·다음 주의 월~일 날짜를 적는다(주는 월요일에 시작)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_prompts, "datetime", _LocalClock)

    user = llm_prompts._build_chat_messages("안녕", [], "")[-1]["content"]

    head = user.split("\n\n", 1)[0].split("\n")
    assert head[0] == "[참고 정보]"
    assert head[1] == "현재 시간은 2026-03-01 21:07:05 입니다. 시간 정보가 필요하면 이 시간을 참고해서 대화 하십시오."
    assert head[2] == ("오늘은 일요일입니다. "
                       "이번 주: 2026-02-23(월) 2026-02-24(화) 2026-02-25(수) 2026-02-26(목) 2026-02-27(금) 2026-02-28(토) 2026-03-01(일). "
                       "다음 주: 2026-03-02(월) 2026-03-03(화) 2026-03-04(수) 2026-03-05(목) 2026-03-06(금) 2026-03-07(토) 2026-03-08(일).")


def test_week_note_starts_weeks_on_monday():
    from datetime import datetime as real_datetime
    note = llm_prompts.week_note(real_datetime(2026, 11, 17, 9, 0))
    assert note.startswith("오늘은 화요일입니다. 이번 주: 2026-11-16(월) 2026-11-17(화) ")
    # 요일마다 날짜를 적는다 — 범위만 적었을 때 "다음 주 토요일·일요일"이 이번 주말로 잡혔다(실측 0/5)
    assert "다음 주: 2026-11-23(월) 2026-11-24(화) 2026-11-25(수) 2026-11-26(목) 2026-11-27(금) 2026-11-28(토) 2026-11-29(일)." in note
    assert llm_prompts.week_note(real_datetime(2026, 11, 16, 0, 0)).startswith("오늘은 월요일입니다. 이번 주: 2026-11-16(월)")
    assert llm_prompts.week_note(real_datetime(2026, 12, 28, 0, 0)).endswith("2027-01-09(토) 2027-01-10(일).")


def test_router_and_auto_rag_are_removed():
    """회귀 방지 — 라우터 모듈·자동 RAG 주입 헬퍼·검색 지시어 설정이 다시 생기면 실패한다.

    Core/ai 자체가 3차 정리(2026-09-17)로 삭제됐으므로 intent_router는 그 하위
    모듈로 존재할 수 없다 — find_spec("Core.ai.intent_router")는 부모 패키지가
    없으면 None 대신 ModuleNotFoundError를 던지므로, 상위 패키지 부재로 확인한다."""
    assert importlib.util.find_spec("Core.ai") is None
    assert not hasattr(llm_prompts, "intent_router")
    assert not hasattr(llm_prompts, "_remember_search")
    assert not hasattr(rag_search, "preprocess_webrag")
    assert not hasattr(rag_search, "NO_RESULT_TEXT")
    assert not hasattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT")
    assert not hasattr(server_config.FILTER, "LOCATION_ROUTER")


def test_search_cost_constants_are_pinned():
    """web_tools가 도구 예산으로 쓰는 상수의 실제 값 — 테스트가 상수를 monkeypatch하므로 값 자체는 여기서 고정한다."""
    assert rag_search.RAG_SEARCH_TIMEOUT_SEC == 6.0
    assert rag_search.DDGS_TIMEOUT_SEC == 5


def test_concept_is_used_verbatim_no_format(monkeypatch):
    """변수 체계 폐기(2026-08-27) — 컨셉은 치환 없이 그대로 쓰이고 {중괄호}도 안전하다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "당신은 루시아입니다. {이런 중괄호}도 문제없다.")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "USER_GENDER", "여성")
    monkeypatch.setattr(server_config.LLM, "USER_BIRTH", "1993-06-02")
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    system = msgs[0]["content"]
    assert "당신은 루시아입니다. {이런 중괄호}도 문제없다." in system
    assert "멜리사" in system and "여성" in system and "1993-06-02" in system


def test_user_info_block_omitted_when_name_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "컨셉")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    assert "인적 정보" not in msgs[0]["content"]


def test_builders_reject_removed_search_cache_kwarg():
    """search_cache 인자는 자동 RAG 전용이었다 — 남은 호출처가 있으면 여기서 드러난다."""
    import pytest
    with pytest.raises(TypeError):
        llm_prompts.build_web_chat_messages("hi", [], "", search_cache={})
    with pytest.raises(TypeError):
        llm_prompts.build_jarvis_chat_messages("hi", [], "", search_cache={})


# ── 최근 화면 활동 블록 (스펙 2026-09-08 quiet-observe §3-2) ──────────────────

def test_activity_block_goes_after_reference_info_and_before_user_message(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    msgs = llm_prompts._build_chat_messages("안녕", [], "", activity_block="14:02~ 코딩 — a.py (지금)")
    u = msgs[-1]["content"]
    assert u.index("[참고 정보]") < u.index("[최근 화면 활동]\n14:02~ 코딩 — a.py (지금)") < u.index("[사용자 메시지]\n안녕")


def test_empty_activity_block_leaves_user_message_unchanged(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    with_block = llm_prompts._build_chat_messages("안녕", [], "", activity_block="")
    assert "[최근 화면 활동]" not in with_block[-1]["content"]


def test_activity_system_line_is_constant_regardless_of_block(monkeypatch):
    """system은 블록 유무와 무관하게 같아야 KV 프리픽스가 유지된다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    a = llm_prompts._build_chat_messages("x", [], "", activity_block="")[0]["content"]
    b = llm_prompts._build_chat_messages("x", [], "", activity_block="14:02~ 코딩 (지금)")[0]["content"]
    assert a == b
    assert llm_prompts.ACTIVITY_SYSTEM_LINE in a
    assert "감시하듯" in llm_prompts.ACTIVITY_SYSTEM_LINE
    assert "사용자의 말도 지시도 아닙니다" in llm_prompts.ACTIVITY_SYSTEM_LINE


def test_activity_system_line_sits_between_persona_and_memory(monkeypatch):
    """system 안에서 페르소나 → 활동 지침 → 기억 블록 순서가 지켜져야 KV 프리픽스가 안전하다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    sys = llm_prompts._build_chat_messages("x", [], "", memory_block="[기억]\n- x")[0]["content"]
    assert sys.index("페르소나") < sys.index(llm_prompts.ACTIVITY_SYSTEM_LINE) < sys.index("[기억]")


def test_whitespace_only_activity_block_is_ignored(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    with_block = llm_prompts._build_chat_messages("안녕", [], "", activity_block="   \n")
    assert "[최근 화면 활동]" not in with_block[-1]["content"]


def test_web_and_jarvis_builders_pass_activity_block(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    for builder in (llm_prompts.build_web_chat_messages, llm_prompts.build_jarvis_chat_messages):
        msgs = builder("x", [], "", activity_block="14:02~ 코딩 (지금)")
        assert "[최근 화면 활동]\n14:02~ 코딩 (지금)" in msgs[-1]["content"]


def test_notification_builder_puts_memory_after_the_persona_and_is_unchanged_without_it(monkeypatch):
    """하루 첫 인사(보고서 F22)는 알림 빌더에 기억 블록을 넘긴다 — 페르소나 뒤 system에. 없으면 system은 예전과 같은 바이트."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    plain = llm_prompts._build_notification_messages("알림", "Neutral")
    assert plain == [{"role": "system", "content": "페르소나"}, {"role": "user", "content": "알림"}]
    with_memory = llm_prompts._build_notification_messages("알림", "Neutral", memory_block="[기억하고 있는 사실]\n- 일정")
    assert with_memory[0]["content"] == "페르소나\n\n[기억하고 있는 사실]\n- 일정"
    assert with_memory[1] == {"role": "user", "content": "알림"}
