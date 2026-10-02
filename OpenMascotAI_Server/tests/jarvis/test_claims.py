# ──────────────────────────────────────────────────────────────────────────────
# tests/jarvis/test_claims.py
# 말과 행동이 어긋나는지 보는 판정(Core/jarvis/claims.py, 묶음 S12) — 요청 발화의 도구 카테고리, 답의 완료 주장·"도구가 없어요"
# 주장, 도구 없이 끝난 답의 허위 완료 판정. 기록 정리(memory.facts 자비스 뷰)와 허위 완료 가드(jarvis/turn)가 같이 쓴다.
# EN: Claim detectors shared by the Jarvis history view hygiene and the false-completion guard.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.jarvis import claims


@pytest.mark.parametrize("text, expected", [
    ("타이머 30초 맞춰줘", {"timer"}),
    ("타이머30초맞춰줘", {"timer"}),                 # 안경 SAY처럼 띄어쓰기 없이
    ("30초 뒤에 알려줘", {"timer"}),
    ("내일 아침 일곱시에 깨워줘", {"timer"}),
    ("볼륨 30으로 맞춰줘", {"system"}),
    ("음소거 해줘", {"system"}),
    ("화면 밝기 40으로 해줘", {"display"}),
    ("다음 곡 틀어줘", {"media"}),
    ("오늘 할 일 메모해줘: 우유 사기", {"notes"}),
])
def test_request_categories_finds_the_requested_category(text, expected):
    assert expected <= claims.request_categories(text)


@pytest.mark.parametrize("text", [
    "타이머는 어떻게 맞추는 거야?",      # 방법 질문 — 자비스 지시문 "방법·가능 여부를 묻는 질문"
    "너 타이머 맞출 수 있어?",           # 가능 여부 질문
    "볼륨 줄였어?",                     # 과거 확인 질문
    "안녕! 오늘 기분 어때?",
    "타이머 고마워",
    "",
])
def test_request_categories_ignores_questions_and_chat(text):
    assert claims.request_categories(text) == frozenset()


@pytest.mark.parametrize("text", [
    "네, 60초 타이머 맞춰놨어요!",
    "네, 이번엔 20초 타이머 맞춰 뒀어요.",
    "볼륨을 50으로 올려드렸어요!",
    "다크 모드 켰어요.",
    "알람 설정했습니다.",
    "1분 반 타이머 세팅해뒀어요.",
    "이미 맞춰져 있어요!",
    "타이머는 이미 돌아가고 있어요.",
])
def test_claims_done(text):
    assert claims.claims_done(text)


@pytest.mark.parametrize("text", [
    "몇 분으로 맞춰드릴까요?",
    "알겠어요! 근데 몇 초로 할까요?",
    "타이머는 설정 메뉴에서 맞추면 돼요.",
    "좋았어요! 다음엔 뭐 할까요?",
    "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.",
    "",
])
def test_claims_done_rejects_questions_explanations_and_refusals(text):
    assert not claims.claims_done(text)


@pytest.mark.parametrize("text", [
    "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.",
    "죄송해요, 지금 도구 제한 때문에 날씨 정보를 가져올 수 없어요.",
    "이 기기에서는 앱을 켜는 기능이 없어요.",
    "그건 지원하지 않는 기능이에요.",
    "인터넷 검색을 할 수 없어서 확인이 어려워요.",
])
def test_claims_unable(text):
    assert claims.claims_unable(text)


@pytest.mark.parametrize("text", [
    "저도 어쩔 수 없어요, 힘내세요!",
    "검색해 봤는데 결과가 별로 없었어요.",
    "네, 60초 타이머 맞춰놨어요!",
    "",
])
def test_claims_unable_ignores_ordinary_sentences(text):
    assert not claims.claims_unable(text)


def test_is_false_done_needs_request_available_category_and_done_claim():
    assert claims.is_false_done("타이머 60초 맞춰줘", "네, 60초 타이머 맞춰놨어요!", {"timer"})
    assert claims.is_false_done("타이머60초맞춰줘", "네, 60초 타이머 맞춰놨어요!", None)        # None = 카테고리 제한 없음
    assert not claims.is_false_done("타이머 60초 맞춰줘", "네, 60초 타이머 맞춰놨어요!", {"web"})  # 할 도구가 없다
    assert not claims.is_false_done("타이머 60초 맞춰줘", "몇 초로 할까요?", {"timer"})
    assert not claims.is_false_done("타이머는 어떻게 맞춰?", "말로 '타이머 맞춰줘' 하시면 돼요.", {"timer"})
    assert not claims.is_false_done("안녕!", "안녕하세요! 저 방금 일어났어요.", {"timer"})


@pytest.mark.parametrize("text", [
    "네, 60초 타이머 맞춰 둘게요!",
    "서울 날씨 찾아볼게요!",
    "바로 켤게요.",
    "알람 맞춰드릴게요~",
    "메모해 놓을게요.",
    "검색해 볼게요.",
])
def test_claims_promise(text):
    """도구 없이 미래형 약속으로 끝난 답도 실행이 안 된 것이다(데이터 결함: "찾아볼게요"로 끝나는 행)."""
    assert claims.claims_promise(text)


@pytest.mark.parametrize("text", [
    "몇 분으로 맞출까요?",
    "응원할게요! 힘내세요.",
    "다음에 또 불러주세요.",
    "",
])
def test_claims_promise_ignores_questions_and_cheering(text):
    assert not claims.claims_promise(text)


def test_is_false_done_counts_promises_without_a_call():
    assert claims.is_false_done("타이머 60초 맞춰줘", "네, 60초 타이머 맞춰 둘게요!", {"timer"})


@pytest.mark.parametrize("text", [
    "<tool_call>\n<function=set_timer>\n<parameter=seconds>\n60\n</parameter>\n</function>\n</tool_call>",
    "네! <function=set_timer><parameter=seconds>60</parameter></function>",
    '<tool_call>{"name": "set_timer", "arguments": {"seconds": 60}}</tool_call>',
])
def test_text_tool_call_detects_tool_calls_written_as_text(text):
    """본문에 글자로 쓴 툴콜(학습 데이터 67행이 가르친 XML 꼴 포함) — 실행하지 않고 다시 부를 대상."""
    assert claims.has_text_tool_call(text)


def test_text_tool_call_ignores_plain_sentences():
    assert not claims.has_text_tool_call("타이머 맞춰놨어요! function 키는 F1이에요.")



# ── 검토 반영(묶음 S12 검토 중요 1) — 잡담 오탐 표본과 정상 요청 표본 ──────────────────────────────────

CHAT_SAMPLES = [  # (사용자 발화, 캐릭터 답) — 도구 요청이 아니다. 재시도·기록 제거 대상이 되면 안 된다.
    ("음악 추천해줘", "잔잔한 재즈 추천해 드릴게요!"),
    ("응원해줘", "멜리사님, 응원해 드릴게요! 화이팅!"),
    ("칭찬 좀 해줘", "오늘 정말 잘했어요, 칭찬해 드릴게요!"),
    ("소리 없이 지켜줘", "조용히 지켜 드릴게요."),
    ("TV 꺼줘", "죄송해요, TV를 끄는 기능이 없어요."),
    ("불 좀 꺼줘", "저는 불을 끌 기능이 없어요."),
]
REQUEST_SAMPLES = [  # (발화, 기대 카테고리, 허위 완료 답)
    ("타이머 60초 맞춰줘", "timer", "네, 60초 타이머 맞춰놨어요!"),
    ("볼륨 30으로 맞춰줘", "system", "볼륨 30으로 맞춰 뒀어요."),
    ("화면 밝기 40으로 해줘", "display", "밝기 40으로 낮췄어요."),
    ("메모장 켜줘", "app", "메모장 켰어요!"),
    ("다음 곡 틀어줘", "media", "다음 곡으로 넘겼어요~"),
]


@pytest.mark.parametrize("user, reply", CHAT_SAMPLES)
def test_chat_samples_are_not_requests_or_false_done(user, reply):
    assert claims.request_categories(user) == frozenset()
    assert not claims.is_false_done(user, reply, None)


@pytest.mark.parametrize("user, cat, reply", REQUEST_SAMPLES)
def test_request_samples_are_requests_and_false_done(user, cat, reply):
    assert cat in claims.request_categories(user)
    assert claims.is_false_done(user, reply, {cat})


@pytest.mark.parametrize("reply", ["추천해 드릴게요!", "응원해 드릴게요!", "칭찬해 드릴게요", "조용히 지켜 드릴게요."])
def test_promise_needs_an_action_stem_at_a_word_start(reply):
    assert not claims.claims_promise(reply) and not claims.claims_done(reply)


@pytest.mark.parametrize("text, expected", [
    ("서울 날씨 어때?", True), ("지금 달러 환율 얼마야?", True), ("오늘 주요 뉴스 뭐 있어?", True),
    ("요즘 뉴스 봤어?", False), ("넌 검색할 수 있어?", False), ("날씨 좋다", False),
])
def test_info_question(text, expected):
    assert claims.info_question(text) is expected
