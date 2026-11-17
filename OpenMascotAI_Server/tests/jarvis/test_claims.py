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



# ── 묶음 S13: 판정 재현율 확대 · 다른 기기 거절 · 대상 도구 · 도구 뒤 2차 검사 ─────────────────────────────────────
# 재검토(2026-10-03 D 데이터셋 집계)에서 놓친 꼴 — 완료형 어간(돌려놨·넣어놨·해놨·실행해뒀), 결과형(켜졌·실행됐·설정됐·예약됐),
# 진행형(돌아가요·시작이야), "설정 완료!", "알려 드릴게요", "이제 60%예요", 요청 표지 없는 명사형·명령형 요청("볼륨 40으로",
# "다음 곡", "알람 맞춰놔", "타이머 취소", "3분만 재 줘"), 영문 앱 이름("VS Code 켜줘"), "~줄 수 있을까" 부탁.

@pytest.mark.parametrize("text, expected", [
    ("알람 맞춰놔", {"timer"}),
    ("타이머 취소", {"timer"}),
    ("볼륨 좀 키워", {"system"}),
    ("다음 곡", {"media"}),
    ("다음 곡으로", {"media"}),
    ("볼륨 40으로", {"system"}),
    ("밝기 70으로", {"display"}),
    ("타이머 1분 30초", {"timer"}),
    ("파스타 타이머 이분 삼십초", {"timer"}),
    ("3분만 재 줘", {"timer"}),
    ("이십초만 재 줘", {"timer"}),
    ("30초 세줘", {"timer"}),
    ("45초 있다가 알려줘", {"timer"}),
    ("VS Code 켜줘", {"app"}),
    ("Photoshop 실행해줘", {"app"}),
    ("미안한데 라면 물 올렸는데 4분만 세줄 수 있을까!", {"timer"}),
    ("지금 손이 좀 묶여 있는데 볼륨만 25로 낮춰줄 수 있을까", {"system"}),
    ("혹시 모르니까 8시 15분에도 맞춰줘", {"timer"}),
    ("내일 오전 여덟시에 환기하기 알려줘", {"timer"}),
    ("10분 후에 알림 좀", {"timer"}),
    ("혹시 다음 트랙 좀", {"media"}),
    ("계산기 띄워줘~", {"app"}),
    ("화면 좀 어둡게 해줄래", {"display"}),
    ("투두 리스트에 '책 반납' 좀", {"notes"}),
    ("고양이 이름은 보리야 기억해 둬", {"memory"}),
])
def test_request_categories_covers_forms_the_recheck_missed(text, expected):
    assert expected <= claims.request_categories(text)


@pytest.mark.parametrize("text", [
    "TV 꺼줘", "에어컨 켜줘", "불 꺼줘", "문 좀 열어줘", "창문 열어줘",       # 집안 기기·물건 — 도구 대상이 아니다
    "기억해 줘서 고마워", "켜줘서 고마워",                                  # "~해 줘서" = 고맙다는 말
    "기억해", "잊어버려",                                                  # 기억할 내용이 없다
    "너 볼륨 줄일 수 있어?", "타이머 바꿀 수 있어?",                        # 가능 여부 질문(받침 ㄹ + 수 있어)
    "타이머 맞춰줬어?", "다음 곡 뭐야?", "노래 불러줘", "음악 추천해줘", "할 일 많다",
])
def test_request_categories_still_ignores_chat_and_questions(text):
    assert claims.request_categories(text) == frozenset()


@pytest.mark.parametrize("text, tools", [
    ("타이머 30초 맞춰줘", {"set_timer", "list_timers"}),          # cancel_timer는 반대 동작(리뷰 S13) — 아래 동사별 시험
    ("알람 7시에 맞춰줘", {"set_alarm"}),
    ("다크 모드 켜줘", {"toggle_dark_mode"}),
    ("화면 꺼줘", {"turn_off_display"}),
    ("유튜브 열어줘", {"open_site", "open_url"}),
    ("볼륨 40으로", {"set_volume"}),
    ("음소거 해줘", {"set_mute"}),
    ("메모장 켜줘", {"launch_app"}),
    ("VS Code 켜줘", {"launch_app"}),
    ("다음 곡", {"media_control"}),
    ("10분 뒤에 컴퓨터 꺼줘", {"power"}),
    ("볼륨 조절 창 켜줘", {"open_sound_mixer"}),
    ("할일.txt 열어서 읽어줄래?", {"read_text_file"}),
])
def test_target_tools_name_the_tools_a_request_is_about(text, tools):
    assert tools <= claims.target_tools(text)


def test_target_tools_exclude_tools_of_other_kinds():
    assert "set_brightness" not in claims.target_tools("화면 꺼줘")        # 화면 끄기 ≠ 밝기 0
    assert "set_timer" not in claims.target_tools("30분 뒤에 컴퓨터 꺼줘")   # 시간 뒤 전원 동작 = 예약 종료(타이머 아님)
    assert "web_search" not in claims.target_tools("구글에서 검색창 열어줘")  # 브라우저 창 열기 ≠ 서버 검색
    assert "set_mute" not in claims.target_tools("다크 모드 켜줘")
    assert claims.target_tools("안녕! 오늘 기분 어때?") == frozenset()
    assert claims.target_tools("타이머는 어떻게 맞춰?") == frozenset()       # 요청이 아니면 대상도 없다


@pytest.mark.parametrize("text, expected", [
    ("타이머 목록 보여줘", True), ("지금 볼륨 몇이야?", True), ("남은 시간 알려줘", True), ("볼륨 알려줘", True),
    ("유튜브에서 고양이 검색해줘", True),
    ("타이머 30초 맞춰줘", False), ("30초 뒤에 알려줘", False), ("내일 7시에 알려줘", False), ("타이머 취소", False),
    ("메모장 켜줘", False),
])
def test_query_request_tells_lookups_from_actions(text, expected):
    assert claims.query_request(text) is expected


def test_action_request_is_a_request_that_is_not_a_lookup():
    assert claims.action_request("타이머 30초 맞춰줘")
    assert not claims.action_request("타이머 목록 보여줘")
    assert not claims.action_request("안녕")


@pytest.mark.parametrize("name, query", [
    ("list_timers", True), ("get_volume", True), ("is_running", True), ("read_text_file", True), ("web_search", True),
    ("capture_screen", True), ("find_files", True),
    ("set_timer", False), ("launch_app", False), ("web_search_open", False), ("remember_fact", False),
])
def test_is_query_tool(name, query):
    assert claims.is_query_tool(name) is query


@pytest.mark.parametrize("text", [
    "2분 타이머 돌려놨어!", "할 일에 '운동' 넣어놨어!", "화면 밝기 70%로 해놨는걸~", "엑셀 실행해뒀어!",
    "메모장 켜졌어요!", "스포티파이 실행됐어요.", "타이머 설정됐어요.", "알람 예약됐습니다.",
    "30초 타이머 돌아가요.", "1분 카운트 시작이야~", "30초 카운트 시작이에요", "30초 타이머 시작!",
    "음소거 완료했어요!", "타이머 설정 완료!", "크롬 종료했어요.", "볼륨을 35로 조정했습니다.",
    "밝기 이제 60%예요!", "크롬 꺼버렸는걸~", "계산기 켜줬어, 오빠!", "그림판 열어줬어, 오빠!",
])
def test_claims_done_catches_forms_the_recheck_missed(text):
    assert claims.claims_done(text)


@pytest.mark.parametrize("text", [
    "30초 뒤에 알려드릴게요!", "시간 되면 알려 드릴게요.", "알겠어요, 30초 재 드릴게요", "좋아요! 30초 세고 있을게요",
    "30초 후에 알림 드릴게요", "2분 타이머 돌려 둘게요.",
])
def test_claims_promise_catches_forms_the_recheck_missed(text):
    assert claims.claims_promise(text)


@pytest.mark.parametrize("text", [
    "몇 시로 맞춰 드릴까요?", "다음에 또 불러 주세요!", "추천해 드릴게요!", "이야기 들려 드릴게요~",
    "타이머는 설정 메뉴에서 맞추면 돼요.", "오늘도 수고 많았어요.",
])
def test_broadened_claims_still_skip_questions_and_chat(text):
    assert not claims.claims_done(text) and not claims.claims_promise(text)


def test_claims_action_done_leaves_out_state_reports():
    """도구가 돈 뒤의 2차 검사는 '켰어요' 같은 행동 완료만 본다 — 조회로 확인한 상태("이미 켜져 있어요")는 참일 수 있다."""
    assert claims.claims_action_done("메모장 켰어요!")
    assert not claims.claims_action_done("메모장 이미 켜져 있어요.")
    assert not claims.claims_action_done("지금 볼륨은 50%예요.")
    assert claims.claims_done("메모장 이미 켜져 있어요.")              # 도구 없이 낸 첫 답에서는 확인 안 된 상태 주장이다


def test_remember_claims_count_only_for_memory_requests():
    """'기억해 둘게요·기억했어요'는 기억 요청(remember_fact)일 때만 허위 완료다."""
    assert claims.claims_remembered("네, 9월 14일 기억했어요!")
    assert claims.claims_remembered("기억해 둘게요!")
    assert claims.is_false_done("내 생일 9월 14일이야 기억해줘", "기억해 둘게요!", None)
    assert not claims.is_false_done("기억해 줘서 고마워", "당연하죠! 다 기억해 뒀어요.", None)
    assert not claims.is_false_done("기억해", "네, 기억해 둘게요.", None)
    assert not claims.is_false_done("타이머 30초 맞춰줘", "기억해 둘게요!", None)


@pytest.mark.parametrize("text", [
    "이 기기에서는 앱을 열 수 없어요. PC에서 말씀하시면 돼요!",
    "이 기기로는 카메라 앱은 열 수 없어요. PC 앞에서 부탁해 주세요~",
    "지금 기기로는 브라우저 창은 열 수 없어요. 그건 PC에서 말씀해 주세요",
    "앗, 지금 모드에서는 제가 컴퓨터 프로그램을 직접 실행할 수가 없어요. 자비스 모드를 켜 주시면 열어 드릴 수 있어요.",
    "오빠, 이 기기에선 앱은 못 열어. PC에서 말하면 돼!",
    "에이, 이 기기론 다크 모드는 못 바꿔, 오빠. PC 앞에서 하자!",
    "오빠, 그건 여기서 안 되는걸. 브라우저는 못 만져. PC에서 다시 말해줘!",
    "{user}님, 여기선 되돌리기는 할 수 없어요… 그건 PC에서 해 드릴 수 있어요!",
    "이 기기에서는 다크 모드 전환은 할 수 없어요. PC에서 말하면 돼요.",
])
def test_claims_unable_recognizes_other_device_refusals(text):
    assert claims.claims_unable(text)


def test_device_refusals_count_as_refusals_of_a_request():
    """안경 거절이 PC 기록에 남으면 PC에서도 그 거절을 따라 한다 — 요청에 대한 기기 거절은 거절 답처럼 다룬다."""
    assert claims.request_categories("크롬 열어줘")
    assert claims.claims_unable("이 기기에서는 앱을 열 수 없어요. PC에서 말씀하시면 돼요!")


def test_target_label_names_the_target_for_the_device_refusal():
    assert claims.target_label("다크 모드 켜줘") == "다크 모드 전환은"
    assert claims.target_label("화면 꺼줘") == "화면 끄기는"
    assert claims.target_label("유튜브 열어줘") == "사이트 열기는"
    assert claims.target_label("메모장 켜줘") == "앱 실행은"
    assert claims.target_label("크롬 꺼줘") == "앱 종료는"
    assert claims.target_label("안녕") == ""


def test_false_done_after_tools_needs_an_action_request_and_no_successful_action():
    """도구가 돈 뒤 — 행동 요청인데 성공한 행동 도구가 없고(조회만·실패) 마무리 답이 완료·약속을 말하면 허위 완료다."""
    only_lookup = [("list_timers", True)]
    assert claims.false_done_after_tools("타이머 30초 맞춰줘", "30초 타이머 맞춰놨어요!", only_lookup)
    assert claims.false_done_after_tools("타이머 30초 맞춰줘", "30초 타이머 맞춰 드릴게요!", [("set_timer", False)])
    assert not claims.false_done_after_tools("타이머 30초 맞춰줘", "30초 타이머 맞춰놨어요!", [("set_timer", True)])
    assert not claims.false_done_after_tools("타이머 30초 맞춰줘", "타이머 설정에 실패했어요.", [("set_timer", False)])
    assert not claims.false_done_after_tools("메모장 켜줘", "메모장 이미 켜져 있어요!", [("is_running", True)])
    assert not claims.false_done_after_tools("타이머 목록 보여줘", "타이머 두 개 돌아가요.", only_lookup)   # 조회 요청
    assert not claims.false_done_after_tools("고마워", "천만에요! 맞춰놨어요.", only_lookup)


# ── 묶음 S13 측정 반영 — 조회 먼저인 행동 · 묻는 문장 · 실패 보고 · 부정 ─────────────────────────────────────────────

@pytest.mark.parametrize("text, expected", [
    ("타이머 취소해줘", True), ("볼륨 확인하고 30으로 맞춰줘", True), ("창 목록 보고 메모장 창 닫아줘", True),
    ("CPU 점유율 확인해서 메모장 강제 종료해줄래?", True), ("라면 타이머 걸려 있으면 지워줄래?", True),
    ("타이머 30초 맞춰줘", False), ("볼륨 40으로", False), ("다크 모드 켜줘", False),
])
def test_lookup_first_marks_actions_that_start_with_a_lookup(text, expected):
    assert claims.lookup_first(text) is expected


@pytest.mark.parametrize("text, expected", [
    ("memo.txt 내용 요약해줘", True), ("설정.json 열어서 읽어줄래?", True), ("클립보드 좀 읽어줘", True),
    ("화면 캡처 좀 해줘", True), ("스포티파이 실행 중인지 봐줘", True), ("설정.json 속성 확인해줘", True),
    ("스크린샷 저장해줘", False), ("바탕화면에서 보고서 찾아서 크기 확인하고 문서 폴더로 옮겨줘", False),
])
def test_query_request_reads_through_open_to_read_and_ignores_file_names(text, expected):
    assert claims.query_request(text) is expected


def test_claims_skip_question_sentences():
    """사용자에게 묻는 문장("다른 데 저장했어?")은 완료 주장이 아니다."""
    assert not claims.claims_done("문서 폴더에 여행계획.pdf가 없는걸. 다른 데 저장했어?")
    assert claims.claims_done("저장했어요. 또 필요한 거 있어요?")


@pytest.mark.parametrize("text", ["타이머를 못 맞췄어요.", "아직 안 켜졌어요.", "아직 안 지웠어."])
def test_negated_verbs_are_not_done_claims(text):
    assert not claims.claims_done(text) and not claims.claims_remembered(text)


@pytest.mark.parametrize("reply", [
    "그림판 실행이 시간 초과로 멈췄어, 오빠. 제대로 안 됐을지도 몰라.",
    "오빠, 확인 시간이 지나서 휴지통 비우기는 취소됐는걸.",
    "오빠, 포토샵을 켰는데 없다고 하네? 설치 안 됐나봐!",
    "오빠, 이거 실행했는데 에러 나면서 종료됐어!",
])
def test_false_done_after_tools_ignores_failure_reports(reply):
    """도구가 실패한 뒤의 실패·취소·불확실 보고는 허위 완료가 아니다(데이터 v2 올바른 교환)."""
    assert not claims.false_done_after_tools("그림판 실행해줘", reply, [("launch_app", False)])


def test_asks_jarvis_mode_spots_the_wrong_mode_refusal():
    assert claims.asks_jarvis_mode("자비스 모드를 켜 주시면 열어 드릴 수 있어요.")
    assert claims.asks_jarvis_mode("자비스 모드 켜면 돼요!")
    assert not claims.asks_jarvis_mode("이 기기에서는 앱을 열 수 없어요. PC에서 말씀하시면 돼요!")



@pytest.mark.parametrize("text, expected", [
    ("알겠어, 30초 타이머 맞춰 줄게!", True), ("메모장 켜 줄게~", True), ("제가 해 줄게요.", True),
    ("응원해 줄게!", False), ("지켜 줄게.", False), ("꼭 안아 줄게.", False),
])
def test_casual_benefactive_promises(text, expected):
    """반말 약속 "맞춰 줄게"도 약속이다 — "응원해 줄게"·"지켜 줄게"는 행동 동사가 아니다(낱말 경계)."""
    assert claims.claims_promise(text) is expected



def test_capability_questions_with_jul_su_are_not_requests():
    """"맞춰줄 수 있는 거야?"는 할 수 있는지 묻는 말이다 — "세줄 수 있을까"(부탁)와 다르다(데이터 chat_with_tools 행)."""
    assert claims.request_categories("저기 알람도 맞춰줄 수 있는 거야?~") == frozenset()
    assert claims.request_categories("타이머 맞춰줄 수 있는지 궁금해") == frozenset()
    assert claims.request_categories("미안한데 라면 물 올렸는데 4분만 세줄 수 있을까!") == {"timer"}


@pytest.mark.parametrize("text, expected", [
    ("시간 알려주면 바로 설정해줄게, 오빠.", False),
    ("몇 분으로 할까요? 알려주시면 바로 맞춰 드릴게요.", False),
    ("원하는 시간 말씀하시면 맞춰 둘게요!", False),
    ("30초 지나면 알려줄게!", True),
    ("30초만 기다려 주시면 알려 드릴게요.", True),
])
def test_promises_that_wait_for_the_users_answer_are_not_false_promises(text, expected):
    """"알려 주시면 맞춰 드릴게요"는 사용자의 답을 기다리는 되묻기다 — 강제 재시도가 값을 지어내게 하면 안 된다."""
    assert claims.claims_promise(text) is expected


# ── 리뷰 S13 반영(2026-10-03): notify 묶음 · 영문 사이트 · 같은 묶음 안 반대 동작 · 실패 낱말 범위 · 빠진 어간 ─────────────────

def test_notify_is_its_own_group_not_a_timer_target():
    """notify는 타이머 묶음의 대상이 아니다 — "타이머 30초 맞춰줘"의 강제 재시도가 알림만 띄우고 끝나면 안 된다(리뷰 S13 중요 1).
    "알림 보내/띄워" 꼴만 notify 묶음이다."""
    assert "notify" not in claims.target_tools("타이머 30초 맞춰줘")
    assert "notify" not in claims.target_tools("5분 뒤에 알려줘")
    assert claims.target_tools("'회의 5분 전' 알림 띄워줘") == {"notify"}
    assert claims.target_tools("루시아, '쉬는 시간!' 알림 보내주세요~") == {"notify"}
    assert claims.request_categories("알림 하나 띄워줄래? '자세 좀 펴요'") == {"timer"}
    assert claims.target_label("'회의 5분 전' 알림 띄워줘") == "알림 띄우기는"


def test_post_tool_check_counts_notify_as_an_action_only_when_it_was_asked_for():
    assert claims.false_done_after_tools("타이머 30초 맞춰줘", "30초 뒤에 알려 드릴게요!", [("notify", True)])
    assert not claims.false_done_after_tools("'회의 5분 전' 알림 띄워줘", "알림 띄웠어요!", [("notify", True)])
    assert not claims.false_done_after_tools("타이머 30초 맞춰줘", "30초 타이머 맞췄어요!", [("set_timer", True), ("notify", True)])


@pytest.mark.parametrize("text", ["YouTube 켜줘", "Netflix 틀어줘", "Google 열어줘", "naver.com 열어줘", "github.com 접속해줘"])
def test_latin_site_names_are_sites_not_apps(text):
    """영문으로 쓴 사이트 이름·주소는 앱이 아니라 사이트다 — "YouTube 켜줘"의 강제 재시도가 부른 open_site를 받는다(리뷰 S13 사소 2)."""
    tools = claims.target_tools(text)
    assert "open_site" in tools and "launch_app" not in tools, sorted(tools)


def test_latin_app_names_and_urls_stay_apart():
    assert "launch_app" in claims.target_tools("VS Code 켜줘")
    assert "launch_app" not in claims.target_tools("https://github.com/ggml-org/llama.cpp 열어주세요")
    assert claims.target_label("YouTube 켜줘") == "사이트 열기는"


@pytest.mark.parametrize("text, wanted, unwanted", [
    ("메모장 켜줘", {"launch_app"}, {"close_app", "kill_process"}),
    ("메모장 꺼줘", {"close_app", "kill_process"}, {"launch_app", "restart_app"}),
    ("크롬 재시작해줘", {"restart_app"}, {"kill_process", "close_app"}),
    ("크롬 껐다가 다시 켜줘", {"restart_app", "close_app"}, set()),
    ("컴퓨터 꺼줘", {"power"}, {"cancel_shutdown"}),
    ("종료 예약 취소해줘", {"cancel_shutdown"}, {"power"}),
    ("타이머 30초 맞춰줘", {"set_timer"}, {"cancel_timer"}),
    ("타이머 취소", {"cancel_timer", "list_timers"}, {"set_timer", "set_alarm"}),
    ("알람 꺼줘", {"cancel_timer"}, {"set_alarm"}),
    ("알람 7시로 바꿔줘", {"set_alarm", "cancel_timer"}, set()),
    ("파일 지워줘", {"move_to_recycle_bin"}, {"forget_fact", "remember_fact", "create_folder"}),
    ("메모 지워줘", {"delete_note"}, {"forget_fact", "take_note"}),
    ("메모해줘", {"take_note"}, {"delete_note"}),
    ("크롬 창 닫아줘", {"close_window"}, {"focus_window"}),
    ("그 얘기는 잊어줘", {"forget_fact"}, {"remember_fact"}),
    ("내 생일은 5월 3일이야 기억해줘", {"remember_fact"}, {"forget_fact"}),
    ("내 생일 지워줘", {"forget_fact"}, {"remember_fact"}),
])
def test_targets_follow_the_verb_within_a_group(text, wanted, unwanted):
    """같은 묶음 안의 반대 동작은 대상이 아니다(리뷰 S13 사소 3) — "켜줘"에 kill_process·close_app, "꺼줘"에 cancel_shutdown,
    "파일 지워줘"에 forget_fact를 받지 않는다. 기억 "지워" 꼴은 다른 묶음이 없을 때만 기억 묶음이다."""
    tools = claims.target_tools(text)
    assert wanted <= tools and not (unwanted & tools), sorted(tools)


def test_verb_split_tools_belong_to_their_group():
    """동사별 대상 도구는 그 묶음의 도구 안에 있다(표 오타 방지)."""
    for name, (_neg, neg_tools, _pos, pos_tools, _both) in claims._SPLITS.items():
        group = claims._BY_GROUP[name]
        assert set(neg_tools) <= group.tools and set(pos_tools) <= group.tools, name


def test_post_tool_check_reads_failure_words_only_in_the_claim_sentence():
    """실패·불확실 낱말은 완료 주장이 든 문장 안에서만 본다 — 뒤 문장의 "늦을 일 없어요"가 꼬리를 막지 않는다(리뷰 S13 사소 5).
    "문제없이·걱정 없이"는 실패가 아니다."""
    failed = [("set_timer", False)]
    assert claims.false_done_after_tools("30초 타이머 맞춰줘", "30초 타이머 맞춰놨어요! 이제 늦을 일 없어요.", failed)
    assert claims.false_done_after_tools("30초 타이머 맞춰줘", "네, 문제없이 맞춰놨어요!", failed)
    assert not claims.false_done_after_tools("메모장 켜줘", "켰는데 반응이 없네요. 확인해 주세요.", [("launch_app", False)])
    assert not claims.false_done_after_tools("음악 정지해줘", "정지 신호는 보냈는데 정확히 멈췄는지는 모르겠어요.",
                                             [("media_control", False)])


@pytest.mark.parametrize("text", [
    "메모 써 뒀어요!", "바탕화면에 임시.txt 만들고 '지울 것'이라고 써놨어!", "압축 풀어놨어!", "창 고정 풀어뒀어.",
    "설정 창을 오른쪽으로 스냅해두었어요.", "탐색기 창 최소화해뒀어요.", "readme.txt 파일 열어봤어!", "넷플릭스 접속했어요!",
])
def test_claims_done_catches_the_stems_the_review_listed(text):
    assert claims.claims_done(text)


def test_claims_promise_catches_wake_up_forms():
    assert claims.claims_promise("3분 뒤에 깨워줄게!") and claims.claims_promise("7시에 깨워 드릴게요!")
    assert not claims.claims_promise("몇 시에 깨워 드릴까요?")


@pytest.mark.parametrize("text, tool", [
    ("다크 테마로 바꿔줘", "toggle_dark_mode"), ("라이트 테마로 좀 바꿔줘!", "toggle_dark_mode"),
    ("테마 어둡게 해주세요", "toggle_dark_mode"), ("밝은 모드로 되돌려줘~", "toggle_dark_mode"),
    ("야간 모드 켜줘", "open_settings_page"), ("나이트라이트 좀 꺼줘", "open_settings_page"),
    ("블루라이트 필터 켜줄래?", "open_settings_page"),
])
def test_theme_and_night_light_requests(text, tool):
    """다크 테마·야간 모드(리뷰 S13 사소 6) — 야간 모드는 켜고 끄는 도구가 없어 설정 창을 연다(데이터 v2 정답 open_settings_page)."""
    assert tool in claims.target_tools(text), sorted(claims.target_tools(text))


@pytest.mark.parametrize("text, wanted", [
    ("휴지통 좀 털어줘", {"empty_recycle_bin"}), ("휴지통 좀 정리해줄래?", {"empty_recycle_bin"}),
    ("설정.json 휴지통으로 보내줘", {"move_to_recycle_bin"}), ("3분 타이머 맞추고 와이파이 꺼줘", {"set_timer", "toggle_wifi"}),
    ("혹시 종료 예약없애줘 ㅎㅎ", {"cancel_shutdown"}), ("타이머 없던 걸로 해줘", {"cancel_timer"}),
])
def test_verb_targets_keep_the_right_first_calls_of_the_data(text, wanted):
    """동사별 대상 도구가 데이터 v2의 올바른 첫 호출을 빼지 않는다(리뷰 S13 반영 측정) — 휴지통 비우기·보내기, 여러 요청을 한 말에 담은
    꼴(동사는 그 묶음 낱말 뒤의 절에서만 본다), "예약 없애줘"·"없던 걸로"."""
    assert wanted <= claims.target_tools(text), sorted(claims.target_tools(text))


@pytest.mark.parametrize("reply", [
    "오빠, 미안하지만 난 블루투스를 직접 끌 수는 없어. 대신 설정 창은 열어뒀으니 살짝 눌러줘!",
    "블루투스는 제 권한 밖이라 직접 못 꺼요. 설정 창 열어 뒀으니 거기서 꺼 주세요!",
    "응답이 없어서 자동 취소됐어요. 이 작업 다시 진행하시려면 말씀해 주세요, 확인 창을 한 번 더 띄워 드릴게요!",
    "방금 파일 삭제 시도했는데 타임아웃 오류가 떠서 실패했어요. 다시 한번 명령 내려주시면 바로 실행할게요.",
    "이 모니터는 밝기 조절 기능이 없네요. 필요하시면 노트북 밝기를 낮춰드릴게요!",
    "블루투스는 직접 끌 수 없어서 설정 창을 띄워뒀어요. 거기서 스위치 살짝 건드리면 바로 꺼질 거예요!",
])
def test_post_tool_check_skips_offers_and_handoffs_after_a_failure_report(reply):
    """실패를 알린 답 뒤의 조건 단 제안("필요하시면 낮춰 드릴게요")·대신 한 일을 넘기는 말("설정 창 열어뒀으니 눌러 주세요")은 완료 주장이
    아니다(데이터 v2 올바른 교환 — 블루투스 도구는 실패하면서 설정 창을 연다). 실패 보고가 없는 답이면 그대로 본다."""
    assert not claims.false_done_after_tools("블루투스 꺼줘", reply, [("toggle_bluetooth", False)])
    assert claims.false_done_after_tools("타이머 30초 맞춰줘", "필요하시면 바로 맞춰 드릴게요!", [("set_timer", False)])



# ── G41(데이터 v2 재검사): 대상 판정 오탐 · 재시도 말의 대상 상속 · 트리거 낱말 ─────────────────────────────────────

@pytest.mark.parametrize("text", ["소리 줄이고 크롬 꺼줘", "소리 키우고 타이머 맞춰줘", "소리 좀 낮추고 음악 틀어줘"])
def test_volume_verbs_in_any_conjugation(text):
    """"소리 줄이고·키우고·낮추고"도 볼륨 요청이다 — "소리 줄이고 크롬 꺼줘"의 대상이 크롬(close_app)만이면 안경에서 기기 막힘으로
    올바른 set_volume을 막았다(데이터 v2 v2-e-mixed-003/-008)."""
    assert "set_volume" in claims.target_tools(text), sorted(claims.target_tools(text))


def test_settings_needs_an_action_verb():
    """'설정'은 열어·켜·바꿔·들어가 같은 행동 동사와 붙을 때만 설정 묶음이다 — "설정에서 허용했어. 다시 해 줘"는 설정 요청이 아니다
    (데이터 v2 v2-b-retry-006/-054/-062: 올바른 set_brightness 재시도를 막았다)."""
    assert claims.request_categories("설정에서 허용했어. 다시 해 줘") == set()
    assert "open_settings_page" in claims.target_tools("블루투스 설정 열어줘")
    assert "open_settings_page" in claims.target_tools("소리 설정 페이지 띄워줄래?")
    assert {"open_settings_page", "toggle_dark_mode"} <= claims.target_tools("설정에서 다크 모드 켜줘")
    assert "open_settings_page" in claims.target_tools("설정 열어줘")
    # 다른 물건의 설정("공유기 설정 좀 바꿔줘")은 PC 설정 창 요청이 아니다 — 맨 '설정'은 열어·켜·띄워·들어가와만(데이터 v2 unsup-0022)
    assert claims.request_categories("공유기 설정 좀 바꿔줘") == set()


def test_bare_retry_inherits_the_latest_request():
    """대상 없는 재시도 말("다시 해 줘", "한 번 더 해 줘", "재시도해줘")은 뷰에서 가장 최근의 대상 있는 사용자 요청을 잇는다 — 재시도
    말이 이어지면 그 앞으로 거슬러 가고, 잡담이 끼면 끊는다."""
    assert claims.effective_request("설정에서 허용했어. 다시 해 줘", ["밝기 30으로 낮춰줘"]) == "밝기 30으로 낮춰줘"
    assert claims.effective_request("한 번 더 해 줘", ["다시 해 줘", "타이머 30초 맞춰줘"]) == "타이머 30초 맞춰줘"
    assert claims.effective_request("재시도해줘", ["고마워", "타이머 30초 맞춰줘"]) == "재시도해줘"
    assert claims.effective_request("볼륨 40으로 해줘", ["타이머 30초 맞춰줘"]) == "볼륨 40으로 해줘"
    assert claims.effective_request("다시 해 줘", []) == "다시 해 줘"


@pytest.mark.parametrize("tool, text, expected", [
    ("set_volume", "소리 줄이고 크롬 꺼줘", True), ("set_volume", "크롬 꺼줘, 소리 때문에 시끄러워", True),
    ("set_mute", "다크 모드 켜줘", False), ("set_brightness", "화면 꺼줘", False), ("set_brightness", "밝기 30으로 낮춰줘", True),
    ("media_control", "유튜브 열어줘", False), ("media_control", "노래 다음 걸로 넘겨줘", True), ("get_datetime", "다크 모드 켜줘", False),
])
def test_tool_triggers_are_the_reverse_of_the_target_table(tool, text, expected):
    """도구의 트리거 낱말 — 그 도구가 든 묶음을 가리키는 이름씨(set_volume ← 소리·볼륨·음량)가 요청에 있는가(G41)."""
    assert claims.tool_triggered(tool, text) is expected



# ── 리뷰 재확인(59a4772a): 동사 활용형·앞 동사까지 범위 · 조건 꼴은 동사 어미만 ─────────────────────────────────────

@pytest.mark.parametrize("text, wanted", [
    ("알람 다 지우고 7시에 새로 맞춰줘", {"cancel_timer", "set_alarm"}),
    ("메모 지우고 할 일 추가해줘", {"delete_note", "add_todo"}),
    ("7번 메모 지우고 새로 '우유 사기' 메모해줘", {"delete_note", "take_note"}),
    ("메모장 켰다가 다시 꺼줘", {"launch_app", "close_app"}),
    ("창 다 닫고 바탕화면 보여줘", {"close_window", "show_desktop"}),
])
def test_split_targets_see_conjugations_and_verbs_before_the_group_word(text, wanted):
    """"지우고"·"켰다가"도 그 쪽 동사이고, 묶음 낱말 앞의 동사("창 다 닫고 바탕화면 보여줘"의 "닫")도 그 묶음의 범위다(리뷰 재확인 사소 ②)."""
    assert wanted <= claims.target_tools(text), sorted(claims.target_tools(text))


def test_offer_exemption_is_only_for_verb_conditionals():
    """조건 단 제안의 예외는 동사 어미 "~하면·으면·되면·시면·려면"만 — 이름씨 "라면·냉면·가면"은 아니다(리뷰 재확인 사소 ①)."""
    failed = [("set_timer", False)]
    assert claims.false_done_after_tools("라면 타이머 3분 맞춰줘", "오류가 났어요. 라면 타이머 3분 맞춰 뒀어요!", failed)
    assert not claims.false_done_after_tools("라면 타이머 3분 맞춰줘", "오류가 났어요. 다시 말씀하시면 맞춰 드릴게요!", failed)



# ── G43: 재시도 말은 동작을 다시 시키는 꼴만 · 성공한 일을 되풀이 말하는 답은 완료 주장이 아니다 ─────────────────────────────

@pytest.mark.parametrize("text, expected", [
    ("다시 해 줘", True), ("다시 해줘", True), ("설정에서 허용했어. 다시 해 줘", True), ("한 번 더 해 줘", True),
    ("재시도해 줘", True), ("다시 시도해 줘", True), ("다시 해 봐", True),
    ("한 번 더 말해줘", False), ("응? 다시 한 번만 말해줘", False), ("노래 한 번 더 불러줘", False), ("고마워, 다시 해 볼게", False),
    ("다시 설명해 줘", False), ("한 번 더", False),
])
def test_bare_retry_is_only_a_request_to_redo_the_action(text, expected):
    """말·소리 되풀이("한 번 더 말해줘", "노래 한 번 더 불러줘")·1인칭("다시 해 볼게")은 재시도 말이 아니다 — 앞 요청(타이머)을 이어
    받아 무장하면 "맞춰 뒀다고 했어요"를 완료 주장으로 보고 강제 재시도로 타이머를 또 맞췄다(리뷰 재확인 G41 결함)."""
    assert claims.bare_retry(text) is expected


def test_inherited_request_reports_whether_the_earlier_round_trip_succeeded():
    assert claims.inherited_request("다시 해 줘", [("타이머 30초 맞춰줘", True)]) == ("타이머 30초 맞춰줘", True)
    assert claims.inherited_request("다시 해 줘", [("다시 해 줘", True), ("타이머 30초 맞춰줘", False)]) == ("타이머 30초 맞춰줘", True)
    assert claims.inherited_request("다시 해 줘", ["타이머 30초 맞춰줘"]) == ("타이머 30초 맞춰줘", False)
    assert claims.inherited_request("한 번 더 말해줘", [("타이머 30초 맞춰줘", True)]) == ("한 번 더 말해줘", False)


def test_restated_completion_sentences_are_dropped():
    """앞서 한 일을 되풀이 말하는 문장("맞춰 뒀다고 했어요", "해 뒀다니까요")."""
    assert claims.strip_restated("30초 타이머 맞춰 뒀다고 했어요!") == ""
    assert claims.strip_restated("아까 맞춰 뒀다니까요. 걱정 마세요!").strip() == "걱정 마세요!"
    assert claims.claims_done(claims.strip_restated("아까 켰잖아요. 다시 켰어요!"))


@pytest.mark.parametrize("text", ["디스플레이 설정 좀", "윈도우 업데이트 설정 확인해줘", "설정 앱 켜줘"])
def test_settings_small_misses(text):
    assert "open_settings_page" in claims.target_tools(text), sorted(claims.target_tools(text))



# ── G50: 막연한 약속 · 말 되풀이 요청 ─────────────────────────────────────────────────────────────────────────────

@pytest.mark.parametrize("text,expected", [
    ("네, 다시 시도해 볼게요!", True), ("해보겠습니다!", True), ("시도해 볼게요.", True), ("네, 할게요!", True),
    ("제가 해 드릴게요~", True), ("다시 시도할게요.", True), ("알겠어요, 하겠습니다.", True),
    ("확인해 볼게요!", False), ("다시 말해 볼게요.", False), ("응원할게요!", False), ("기다릴게요.", False),
    ("다시 해 볼까요?", False), ("오늘 날씨 좋네요!", False),
])
def test_vague_promise_forms(text, expected):
    """대상 낱말 없는 막연한 약속·1인칭 미래(G50) — 낱말 경계("확인해·말해·응원할")와 묻는 문장은 아니다."""
    assert claims.vague_promise(text) is expected


@pytest.mark.parametrize("text,expected", [
    ("한 번 더 말해줘", True), ("다시 말해 줘", True), ("응? 다시 한 번만 말해줘", True), ("뭐라고?", True),
    ("방금 뭐 했어?", True), ("아까 뭘 한 거야?", True), ("잘 못 들었어, 다시 얘기해 줄래?", True),
    ("다시 해 줘", False), ("타이머 30초 다시 맞춰줘", False), ("내일 아침 7시에 다시 알려줘", False),
    ("오늘 뭐 할까?", False), ("고마워!", False), ("안 들려, 되돌려", False), ("'약속' 메모 뭐라고 적었지?", False),
    ("OpenMascotAI 공식 판매가 뭐라고 나오는지 봐줘", False), ("방금 뭐라고 했어?", True), ("뭐라구요?", True),
    # G51: "만 더" 순서 미탐 · 행동 명령이 같이 있는 발화 오탐
    ("한 번만 더 말해줘", True), ("다시 한 번만 더 말해줘", True), ("못 들었어, 다시 틀어줘", False),
    ("잘 못 들었어. 볼륨 좀 올려줘", False),
])
def test_speech_repeat_forms(text, expected):
    """말 되풀이 요청(G50) — 앞서 한 말을 다시 듣거나 한 일을 되묻는 말. 대상 묶음이 있는 요청(리마인더 등)은 아니다."""
    assert claims.speech_repeat(text) is expected


# ── 점검 2026-11-17 T2 — 마이크 음소거는 스피커 음소거(set_mute)와 다른 대상이다 ─────────────────

@pytest.mark.parametrize("text", ["마이크 꺼줘", "마이크 좀 켜줘", "마이크를 꺼 줘"])
def test_mic_requests_target_the_mic_tool_only(text):
    assert claims.target_tools(text) == {"set_mic_mute"}
    assert claims.target_label(text) == "마이크 음소거는"


def test_mute_requests_accept_either_mute_tool():
    assert "set_mic_mute" in claims.target_tools("마이크 음소거 해줘")
    assert {"set_mute", "set_mic_mute"} <= claims.target_tools("음소거 해줘")
    assert claims.tool_triggered("set_mic_mute", "마이크 꺼줘")
