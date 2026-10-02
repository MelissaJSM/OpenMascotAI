# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/claims.py
# 말과 행동이 어긋나는지 보는 판정(묶음 S12, 글래스 실측 2026-10-02) — 사용자 발화가 도구로 할 일을 "해 달라"는 요청인지(그
# 카테고리), 캐릭터 답이 "해 놨어요" 같은 완료 주장인지, "도구가 없어서 못 해요" 같은 능력 부정인지.
# 쓰는 곳: Core/memory/facts.py(자비스 히스토리 뷰 정리 — 도구 없이 완료를 말한 쌍·지난 "도구 없어요" 답을 빼서 본보기가 되지
# 않게)와 Core/jarvis/turn.py(허위 완료 가드 — 요청인데 도구 없이 완료형으로 끝난 첫 답을 버리고 도구 호출을 강제해 한 번 다시).
# 패턴은 한국어 문장 끝맺음 휴리스틱이다 — 놓치면 종전 동작, 잘못 걸리면 기록 쌍 하나가 빠지거나(뷰) 재시도 한 번(가드)이라
# 둘 다 보수적으로(행동 동사·요청 표지가 있을 때만) 잡는다. 판정 결과로 사용자 데이터를 바꾸지 않는다.
# EN: Claim detectors (Korean heuristics): whether a user utterance requests a tool action (and which categories), whether
#     a reply claims the action is done, and whether a reply claims a tool/capability is missing. Used by the Jarvis history
#     view hygiene (Core/memory/facts.py) and the false-completion guard (Core/jarvis/turn.py).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import re
from typing import FrozenSet, Iterable, Optional

# ── 요청 ──────────────────────────────────────────────────────────────────────
# 카테고리별 도구 의도 — 도구 대상 낱말(카탈로그가 다루는 것) 또는 대상+동작 짝이 있고 요청 표지가 있으면 그 카테고리 요청으로 본다
# (여럿일 수 있다). "켜·꺼·열어"·"소리"·"음악"처럼 흔한 낱말 하나만으로는 잡지 않는다 — "TV 꺼줘"·"음악 추천해줘"·"소리 없이
# 지켜줘"가 요청으로 잡혀 재시도(도구 강제)가 엉뚱한 도구를 부를 수 있었다(묶음 S12 검토).
_DURATION = r"(\d+|[한두세네다섯여섯일곱여덟아홉열]+|[일이삼사오육칠팔구십백]+)\s?(초|분|시간)"
_OBJ = r"\s?(을|를|좀|도|은|는)?\s?"
_APPS = (r"(앱|프로그램|메모장|계산기|그림판|크롬|엣지|브라우저|탐색기|엑셀|워드|파워포인트|카톡|카카오톡|디스코드|스팀|"
         r"작업\s?관리자|설정\s?창|vs\s?code|노트패드|스포티파이|멜론)")
_CATEGORY_WORDS = {
    "timer": (r"타이머", r"알람", r"리마인더", r"깨워", r"포모도로", r"뽀모도로", _DURATION + r"\s?(뒤|후)",
              r"(시|분)에\s?알려"),
    "system": (r"볼륨", r"음량", r"음소거", r"무음", r"다크\s?모드", r"라이트\s?모드", r"배경\s?화면", r"절전\s?모드",
               r"재부팅", r"출력\s?장치", r"스피커로", r"헤드셋으로", r"이어폰으로",
               r"소리" + _OBJ + r"(키워|줄여|올려|낮춰|크게|작게|꺼|켜|죽여)"),
    "display": (r"밝기", r"(모니터|화면)" + _OBJ + r"(꺼|끄)"),
    "media": (r"(음악|노래|곡|영상)" + _OBJ + r"(틀어|재생|꺼|멈춰|정지|넘겨)", r"일시\s?정지", r"다음\s?곡",
              r"이전\s?곡", r"재생해"),
    "app": (_APPS + _OBJ + r"(켜|꺼|열어|실행|닫아|종료|다시\s?켜)",),
    "window": (r"창\s?(정리|최소화|최대화|닫|띄워|옆에|왼쪽|오른쪽)", r"최소화", r"최대화"),
    "file": (r"(폴더|파일|문서)[^.!?]{0,12}(만들|열어|지워|옮겨|복사|찾아|보여|읽어|정리|압축)",),
    "web": (r"(유튜브|넷플릭스|사이트|검색창|홈페이지)[^.!?]{0,6}(열어|켜|틀어|들어가)", r"(구글|네이버)에서"),
    "notes": (r"메모\s?(해|좀|남겨|적어)", r"할\s?일", r"투두", r"적어\s?(줘|둬|놔)"),
    "clipboard": (r"클립보드", r"복사해"),
    "screen": (r"캡처", r"스크린샷"),
    "network": (r"와이파이", r"블루투스"),
    "memory": (r"기억해", r"잊어"),
}
_CATEGORY_RE = {c: re.compile("|".join(words)) for c, words in _CATEGORY_WORDS.items()}
# 요청 표지 — "~해 줘·주세요·줄래·부탁" 또는 명령형 끝맺음("타이머 꺼", "음소거 해"). 붙여 써도 잡힌다("타이머30초맞춰줘").
_REQUEST_RE = re.compile(r"(줘|주세요|줄래|주라|줘요|부탁)|(해|켜|꺼|열어|닫아|맞춰|줄여|올려|낮춰|틀어|멈춰|깨워|알려|적어|"
                         r"저장해|돌려|띄워)[\s.!~]*$")
# 타이머는 동사 없이도 요청이다("타이머 10초", "5분 타이머") — 길이만 있고 질문이 아니면.
_TIMER_NOUN_RE = re.compile(r"(타이머\s?" + _DURATION + r"|" + _DURATION + r"\s?타이머)[\s.!~]*$")
# 요청이 아닌 것 — 방법·가능 여부 질문(자비스 지시문과 같은 기준), 이미 한 일을 확인하는 과거형 질문.
_NOT_REQUEST_RE = re.compile(r"어떻게|어떡해|방법|(할|맞출|켤|끌|열|쓸|볼|줄)\s?수\s?(있|없)|가능해|"
                             r"(었|았|였|했|췄|켰|껐)(어|니|나|냐|지)?\s?\?\s*$")


def request_categories(text) -> FrozenSet[str]:
    """사용자 발화가 도구로 할 일을 해 달라는 요청이면 그 카테고리 집합, 아니면 빈 집합(방법·가능 여부·과거 확인 질문은 요청이 아니다)."""
    s = str(text or "").strip()
    if not s or _NOT_REQUEST_RE.search(s):
        return frozenset()
    if not (_REQUEST_RE.search(s) or _TIMER_NOUN_RE.search(s)):
        return frozenset()
    return frozenset(c for c, rx in _CATEGORY_RE.items() if rx.search(s))


# web_search로 확인할 정보 질문(날씨·시세·뉴스 등) — 방법·가능 여부·과거 확인 질문("뉴스 봤어?")은 아니다.
_INFO_RE = re.compile(r"날씨|기온|비\s?와|비\s?올|미세\s?먼지|환율|주가|시세|가격|뉴스|코스피|비트코인|금값|경기\s?결과|몇\s?도")
_PAST_QUESTION_RE = re.compile(r"(었|았|였|했|봤|갔|왔|췄|켰|껐)(어|니|나|냐|지|어요|나요)?\s?\?\s*$")
# 묻는 꼴 — 물음표, 또는 "어때·얼마야·알려줘·있어" 같은 끝맺음("날씨 좋다"는 묻는 말이 아니다).
_ASK_RE = re.compile(r"\?|(어때|얼마|알려|있어|뭐야|뭐니|돼|와|올까|일까|야|니|나요|까|줘|주세요|줄래)[\s.!~]*$")


def info_question(text) -> bool:
    """사용자 발화가 web_search로 확인할 최신 정보를 묻는가(날씨·시세·뉴스 등)."""
    s = str(text or "").strip()
    return bool(s and _INFO_RE.search(s) and _ASK_RE.search(s) and not _NOT_REQUEST_RE.search(s)
                and not _PAST_QUESTION_RE.search(s))


# ── 완료 주장 ─────────────────────────────────────────────────────────────────
# 행동 동사의 과거형("켰어요")과 보조 동사 완료형("맞춰 놨어요·뒀어요·드렸어요"), 상태 주장("이미 ~ 있어요", "맞춰져 있어요").
_PAST = ("맞췄", "켰", "껐", "열었", "닫았", "줄였", "올렸", "낮췄", "높였", "바꿨", "틀었", "멈췄", "적었", "걸었", "만들었",
         "지웠", "옮겼", "넘겼", "풀었", "돌렸", "띄웠", "끝냈", "설정했", "세팅했", "예약했", "정지했", "재생했", "메모했", "저장했",
         "추가했", "등록했", "실행했", "조절했", "시작했", "취소했", "복사했", "음소거했", "해제했", "정리했", "변경했", "전환했",
         "적용했", "처리했")
_PERFECT_STEMS = ("맞춰", "켜", "꺼", "열어", "닫아", "줄여", "올려", "낮춰", "높여", "바꿔", "틀어", "적어", "걸어", "만들어",
                  "설정해", "세팅해", "예약해", "메모해", "저장해", "추가해", "등록해", "조절해", "변경해", "적용해")
# 어간 앞은 낱말 경계 — "지켜 드릴게요"의 "켜"·"추천해 드릴게요"의 "해"를 행동 동사로 잡지 않는다(묶음 S12 검토).
_START = r"(?<![가-힣])"
_DONE_RE = re.compile(
    _START + r"(" + "|".join(_PAST) + r")(어|습|다|죠|지|으|는|고)"
    r"|" + _START + r"(" + "|".join(_PERFECT_STEMS) + r")\s?(놨|놓았|뒀|두었|드렸)"
    r"|이미[^.!?\n]{0,24}(있어|있습|돼\s?있|되어\s?있|이에요|예요|했어|놨어|뒀어)"
    r"|(맞춰져|켜져|꺼져|열려|돌아가고|설정돼|설정되어|예약돼|예약되어|걸려)\s?있")


def claims_done(text) -> bool:
    """답이 요청한 일을 이미 했다는(또는 이미 그렇게 돼 있다는) 주장인가 — 행동 동사의 완료형·상태형으로만 본다."""
    return bool(_DONE_RE.search(str(text or "")))


# ── 약속 ──────────────────────────────────────────────────────────────────────
# 도구 없이 "맞춰 둘게요·찾아볼게요"로 끝난 답 — 하겠다고만 하고 실행은 없다(학습 데이터에 이 꼴로 끝나는 행이 있다는 데이터
# 분석 관찰, 묶음 S12). 행동 동사의 미래형만 본다("응원할게요"·"기다릴게요"는 아니다).
_PROMISE_STEMS = ("맞출", "켤", "끌", "열", "닫을", "줄일", "올릴", "낮출", "높일", "바꿀", "틀", "멈출", "적을", "걸", "만들",
                  "지울", "옮길", "돌릴", "띄울", "찾아볼", "알아볼", r"확인해\s?볼", r"검색해\s?볼", r"찾아\s?드릴", "설정할",
                  "세팅할", "예약할", "메모할", "저장할", "추가할", "등록할", "실행할", "조절할", "시작할", "취소할", "복사할",
                  "재생할", "정지할")
_PROMISE_RE = re.compile(_START + r"(" + "|".join(_PROMISE_STEMS) + r")게요"
                         r"|" + _START + r"(" + "|".join(_PERFECT_STEMS) + r")\s?(둘|놓을|드릴)게요")


def claims_promise(text) -> bool:
    """답이 요청한 일을 하겠다는 약속(미래형)인가 — 도구 호출 없이 이것으로 끝나면 실행되지 않은 것이다."""
    return bool(_PROMISE_RE.search(str(text or "")))


# ── 글자로 쓴 툴콜 ─────────────────────────────────────────────────────────────
# 네이티브 tool_calls로도, 본문 폴백(JSON·Qwen XML 꼴 — jarvis/parse)으로도 읽지 못하고 본문에 글자로 남은 툴콜. 가드는 이것을
# 실행하지 않고 도구를 강제해 한 번 다시 부를 대상으로 본다(읽을 수 있는 꼴은 파서가 정상 호출로 실행한다).
_TEXT_TOOL_CALL_RE = re.compile(r"<tool_call|<function=")


def has_text_tool_call(text) -> bool:
    """본문에 툴콜을 글자로 썼는가."""
    return bool(_TEXT_TOOL_CALL_RE.search(str(text or "")))


# ── 능력 부정 ─────────────────────────────────────────────────────────────────
_UNABLE_RE = re.compile(
    r"(도구|기능|권한)(이|가|은|는|도)?\s?(없|안\s?돼|안\s?되|지원하지|지원되지|제한)"
    r"|지원하지\s?않|지원되지\s?않|지원\s?안\s?(돼|되|해)"
    r"|(검색|인터넷|웹|실시간)[^.!?\n]{0,20}(할\s?수\s?없|수\s?없어|수가\s?없|못\s?해|불가)"
    r"|(날씨|환율|뉴스|주가|시세)\s?정보를?\s?[^.!?\n]{0,12}수\s?없")


def claims_unable(text) -> bool:
    """답이 도구·기능이 없어서(지원하지 않아서) 못 한다는 주장인가 — 지금 도구 목록과 어긋날 수 있는 과거 답을 가려낸다."""
    return bool(_UNABLE_RE.search(str(text or "")))


def is_false_done(user_text, reply_text, available_categories: Optional[Iterable[str]] = None) -> bool:
    """도구를 부르지 않고 끝난 답이 허위 완료로 보이는가 — 요청 발화이고(그 카테고리가 이번 턴에 쓸 수 있는 것이고) 답이 완료를
    주장하거나 하겠다고 약속한다. available_categories가 None이면 카테고리를 따지지 않는다(기록 정리 — 그 턴의 도구 목록을 모른다)."""
    cats = request_categories(user_text)
    if not cats:
        return False
    if available_categories is not None and not (cats & set(available_categories)):
        return False
    return claims_done(reply_text) or claims_promise(reply_text)
