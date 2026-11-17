# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/say.py
# 자비스 도구 카탈로그 — 도구 호출 안내 문구(say)·tools 정의 토큰 추정·결과 요약·마무리 답이 비었을 때의 대신 말.
# 진입점: jarvis/turn.py(default_say·estimate_tools_tokens·format_args·summarize_calls·empty_final_reply)와
# memory/facts.py(TOOL_SUMMARY_PREFIX로 로그 꼬리 줄을 걷어내고, EMPTY_FINAL_DONE으로 서버가 대신 말한 왕복을 가린다).
# EN: Pre-execution "say" phrases the mascot speaks while a tool runs (model text wins; these fill
#     silence only), token estimate for the tools JSON, and the one-line "[도구] ..." log summary
#     whose prefix memory/facts.py strips from prompt history.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import zlib
from typing import Dict, List, Optional, Tuple

from Core.jarvis import claims
from Core.jarvis.catalog import get_tool

# ──────────────────────────────────────────────────────────────────────────────
# tool_request.say — 실행 전 한마디 기본 문구
#
# say는 원래 모델이 tool_calls와 함께 낸 평문(content)이다. 그런데 재학습 Qwen LoRA는
# 순수 함수 호출만 내보내 content=''가 되고(실측 2026-08-26, 0/26 — 스펙 부록 D),
# 확인 팝업이 뜨거나 검색이 도는 동안 마스코트가 그냥 침묵한다. 모델이 아무것도 주지
# 않았을 때만 이 표에서 한 줄을 골라 채운다 — **모델이 준 한마디는 절대 덮지 않는다.**
#
# 규칙: 카테고리별 2~3개, 각 20자 이하, 정중체, **호칭 없음**
# (캐릭터마다 멜리사님/오빠로 갈리므로 호칭이 들어가면 다른 캐릭터에서 어색해진다).
# 어떤 줄을 고를지는 call_id 해시로 정한다 — 같은 call_id면 늘 같은 줄(테스트 안정),
# 턴이 바뀌면 call_id가 바뀌어 매번 똑같은 대사를 반복하지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
DEFAULT_SAY: Dict[str, Tuple[str, ...]] = {
    "app":       ("바로 할게요", "지금 열게요", "금방 해드릴게요"),
    "window":    ("바로 할게요", "창 좀 볼게요", "금방 정리할게요"),
    "system":    ("바로 볼게요", "시스템 좀 볼게요", "금방 확인할게요"),
    "display":   ("화면 좀 만질게요", "바로 맞출게요", "금방 조절할게요"),
    "file":      ("파일 좀 볼게요", "파일 찾아볼게요", "바로 처리할게요"),
    "web":       ("확인해 볼게요", "찾아볼게요", "검색해 볼게요"),
    "shell":     ("바로 실행할게요", "조심히 해볼게요", "금방 돌려볼게요"),
    "media":     ("소리 좀 만질게요", "바로 틀게요", "금방 맞출게요"),
    "input":     ("바로 입력할게요", "제가 눌러둘게요", "금방 해둘게요"),
    "timer":     ("적어둘게요", "타이머 맞출게요", "시간 맞춰둘게요"),
    "clipboard": ("적어둘게요", "복사해 둘게요", "잠깐 담아둘게요"),
    "notes":     ("적어둘게요", "메모해 둘게요", "받아 적을게요"),
    "screen":    ("확인해 볼게요", "화면 좀 볼게요", "잠깐 볼게요"),
    "self":      ("바로 바꿀게요", "제 모습 좀 바꿀게요", "금방 할게요"),
    "network":   ("연결 좀 볼게요", "확인해 볼게요", "금방 확인할게요"),
    "memory":    ("기억을 볼게요", "잠깐 정리할게요", "확인해 볼게요"),
}
# 카탈로그에 없는 이름(모델 환각·구버전 클라이언트)이 와도 예외 없이 무난한 한마디를 준다.
GENERIC_SAY: Tuple[str, ...] = ("잠시만요", "바로 할게요", "금방 할게요")
# 기본 문구 한 줄의 글자 상한 — 표의 문구가 이 값을 넘지 않는지 테스트가 지킨다(TTS로 짧게 끝나야 한다).
SAY_MAX_CHARS = 20

# 서버 실행 도구의 도구별 한마디 — 카테고리표(DEFAULT_SAY["web"])보다 우선한다.
# 스트리밍 루프가 모델 평문 없이 web_search를 부르면 이 문구를 chat_segment로 먼저 내보낸다
# (스펙 2026-09-02 §3-2). 결과를 미리 단정하지 않는 형태만 쓴다("찾아볼게요" O, "~래요" X).
TOOL_SAY: Dict[str, Tuple[str, ...]] = {
    "web_search":   ("잠깐 찾아볼게요", "웹에서 확인해 볼게요", "한번 검색해 볼게요",
                     "금방 찾아볼게요", "인터넷에서 찾아볼게요", "잠시 확인해 볼게요"),
    "read_webpage": ("페이지를 좀 읽어볼게요", "내용을 자세히 볼게요", "좀 더 읽어볼게요"),
    # 기억 도구(보고서 F19) — 저장·삭제는 거부될 수 있어(꺼짐·상한·읽은 뒤·후보 여럿) "기억해 둘게요"·"지울게요"처럼 결과를
    # 앞질러 말하지 않는다(S9 검토). 결과는 모델의 마무리 문장이 말한다.
    "remember_fact": ("확인해 볼게요", "잠깐 확인해 볼게요", "기억 목록을 볼게요"),
    "forget_fact":   ("기억을 찾아볼게요", "어떤 기억인지 볼게요", "확인해 볼게요"),
    # 계산(점검 2026-11-17 T5) — 타이머 카테고리표("타이머 맞출게요")가 나가면 틀린 말이라 도구별 문구를 둔다.
    "calculate":     ("계산해 볼게요", "잠깐 계산해 볼게요", "정확히 세어 볼게요"),
}


def default_say(name: str, call_id: str = "") -> str:
    """모델이 say를 안 줬을 때 쓸 기본 한마디 — 도구별 표(TOOL_SAY) → 카테고리별 표 순으로 고른다.

    순수 함수이며 예외를 던지지 않는다: 모르는 도구/빈 이름은 GENERIC_SAY로 떨어진다.
    call_id 해시는 zlib.crc32 — 파이썬 내장 hash()는 프로세스마다 시드가 달라
    같은 call_id가 재기동 뒤 다른 줄을 고른다(테스트도 불안정해진다).
    """
    variants = TOOL_SAY.get(name) if isinstance(name, str) else None
    if not variants:
        spec = get_tool(name) if isinstance(name, str) else None
        variants = DEFAULT_SAY.get(spec.category) if spec is not None else None
    if not variants:
        variants = GENERIC_SAY
    key = str(call_id or "").encode("utf-8", "replace")
    return variants[zlib.crc32(key) % len(variants)]


def estimate_tools_tokens(tools: List[dict], tokenizer) -> int:
    """tools 정의가 프롬프트에서 차지할 토큰 수 추정 — 컨텍스트 예산 차감·max_tokens 계산용.
    토크나이저가 없으면 3문자≈1토큰 휴리스틱."""
    if not tools:
        return 0
    text = json.dumps(tools, ensure_ascii=False)
    if tokenizer is not None:
        try:
            return len(tokenizer.encode(text))
        except Exception:
            pass
    return len(text) // 3


def format_args(args: Optional[dict], max_len: int = 80) -> str:
    """도구 인자를 로그용 문자열로 렌더링하고 길이를 자른다(대용량 스크립트 등이
    로그 한 줄을 뒤덮지 않도록). 자를 때는 "..."을 포함해 max_len 이하가 되게 한다."""
    arg_s = ", ".join(f"{k}={v}" for k, v in (args or {}).items())
    if len(arg_s) > max_len:
        arg_s = arg_s[:max_len - 3] + "..."
    return arg_s


# ──────────────────────────────────────────────────────────────────────────────
# 마무리 답이 비었을 때 서버가 대신 하는 말(묶음 S13 후속) — 도구는 돌았는데 모델이 마무리 문장을 비워 보냈다. 예전에는 무엇이
# 됐든 "요청하신 작업을 처리했어요."였다(전부 실패해도). 이제 이번 턴 결과로 고른다: 성공한 행동 도구가 있으면 그 말 그대로, 조회
# 도구만 성공했으면 첫 조회 결과 요약, 아무것도 성공하지 않았으면 실패 보고 + 첫 실패 사유. 규칙은 DEFAULT_SAY와 같다(정중체, 호칭
# 없음 — 캐릭터마다 호칭이 다르다).
# ──────────────────────────────────────────────────────────────────────────────
EMPTY_FINAL_DONE = "요청하신 작업을 처리했어요."
EMPTY_FINAL_LOOKUP = "확인한 결과예요."
EMPTY_FINAL_LOOKUP_UNREADABLE = "확인은 했는데 결과를 정리하지 못했어요."
EMPTY_FINAL_FAILED = "요청하신 작업을 하지 못했어요."
# 요약에 싣는 결과·사유 글자 상한 — TTS로 짧게 끝나게
EMPTY_FINAL_SUMMARY_CHARS = 60
# 오류 코드 → 짧은 사유(서버·클라 공통 코드). 코드가 같으면 _EXACT, 뒤에 이름·값이 붙는 코드는 _PREFIX의 앞에서부터 맞는 첫 줄.
_FAILURE_REASONS_EXACT = {
    "timeout": "응답이 없었어요.",
    "confirm_timeout": "확인 창에 답이 없었어요.",
    "denied_by_user": "확인 창에서 취소됐어요.",
    "unsupported": "이 기기에서는 쓸 수 없는 기능이에요.",
    "not_implemented": "이 기기에서는 쓸 수 없는 기능이에요.",
    "tool_not_available": "이 기기에서는 쓸 수 없는 기능이에요.",
    "category_disabled": "꺼져 있는 기능이에요.",
    "jarvis_disabled": "꺼져 있는 기능이에요.",
    "client_not_ready": "앱이 아직 준비되지 않았어요.",
    "call_budget_exceeded": "한 번에 할 수 있는 횟수를 넘었어요.",
    "cancelled": "중간에 멈췄어요.",
    "not_found": "대상을 찾지 못했어요.",
    "fetch_failed": "내용을 가져오지 못했어요.",
    "invalid tool_result": "결과를 읽지 못했어요.",
}
_FAILURE_REASONS_PREFIX = (
    ("unknown_tool", "모르는 기능이에요."),
    ("missing required argument", "필요한 값이 빠졌거나 맞지 않았어요."),
    ("argument '", "필요한 값이 빠졌거나 맞지 않았어요."),
    ("args must", "필요한 값이 빠졌거나 맞지 않았어요."),
    ("arguments must", "필요한 값이 빠졌거나 맞지 않았어요."),
    ("invalid JSON arguments", "필요한 값이 빠졌거나 맞지 않았어요."),
)


# 서버가 그림 첨부 자리에 남기는 결과 글(turn._attach_result_image) — 읽어 줄 결과가 아니다.
_UNSPOKEN_OUTPUTS = frozenset({"captured; image attached below", "image attached below"})
# 조회 결과를 소리 내어 읽을 때(리뷰 S13) — 클라 조회 도구 출력은 영어가 섞여 있다("volume: 50% (muted)", "85% (charging)"). 한국어 TTS가
# 영어를 읽지 않게 키 이름은 아래 라벨로(표에 없으면 값만), 영어가 섞인 값은 숫자·단위와 아래 상태 낱말만 읽는다.
_OUTPUT_LABELS = {"volume": "음량", "brightness": "밝기", "battery": "배터리", "cpu": "프로세서", "mem": "메모리", "memory": "메모리",
                  "ram": "메모리", "gpu": "그래픽", "os": "운영체제", "disk": "디스크", "wifi": "와이파이", "bluetooth": "블루투스",
                  "running": "실행 중", "ping": "응답 시간", "latency": "응답 시간"}
_OUTPUT_WORDS = {"on battery": "배터리 사용 중", "not running": "실행 중 아님", "muted": "음소거", "unmuted": "음소거 해제",
                 "charging": "충전 중", "playing": "재생 중", "paused": "일시 정지", "stopped": "정지", "connected": "연결됨",
                 "disconnected": "연결 안 됨", "none": "없음", "true": "예", "false": "아니요"}
_OUTPUT_UNITS = frozenset({"mb", "gb", "kb", "tb", "ms", "hz", "khz", "mhz", "ghz", "kbps", "mbps", "gbps", "fps", "db"})
_LATIN_RE = re.compile(r"[A-Za-z]")
_PID_RE = re.compile(r"\bpid\s?\d+(\s?,\s?\d+)*", re.IGNORECASE)
_PHRASE_RE = re.compile(r"(?<![A-Za-z])(on battery|not running)(?![A-Za-z])", re.IGNORECASE)
_LATIN_WORD_RE = re.compile(r"(?<![A-Za-z0-9])[A-Za-z][A-Za-z0-9+#'-]*")
_PAREN_RE = re.compile(r"\(([^()]*)\)")
_EMPTY_BRACKETS_RE = re.compile(r"[(\[]\s*[)\]]")
_KEY_VALUE_RE = re.compile(r"^\s*([^:：]{1,24}?)\s*[:：]\s*(.*)$")


def _has_hangul(text: str) -> bool:
    return any("가" <= ch <= "힣" for ch in text)


def _readable(summary: str) -> bool:
    """조회 결과 요약을 그대로 말해도 되는가 — 빈 글·그림 첨부 자리·구조 글(JSON·태그 꼴)이 아니고 글자나 숫자가 있다."""
    if not summary or summary in _UNSPOKEN_OUTPUTS or summary[:1] in "{[<":
        return False
    return any(ch.isalnum() for ch in summary)


def _known_word(word: str) -> str:
    """영어 상태 낱말·라벨의 한국어(모르면 빈 문자열)."""
    low = word.strip().lower()
    return _OUTPUT_WORDS.get(low) or _OUTPUT_LABELS.get(low) or ""


def _speak_value(text) -> str:
    """값 하나를 읽을 말로 — 영어가 없으면 그대로. 영어가 섞였으면 아는 상태 낱말·라벨은 한국어로 바꾸고 숫자 뒤 단위(MB 등)는 두며,
    그 밖의 영어 낱말·pid 번호·영어만 든 괄호는 뺀다(한국어 글자·숫자는 그대로)."""
    s = " ".join(str(text or "").split())
    if not _LATIN_RE.search(s):
        return s.strip(" ,.;:|-")
    s = _PID_RE.sub(" ", s)
    s = _PHRASE_RE.sub(lambda m: f" {_known_word(m.group(0))} ", s)
    s = _PAREN_RE.sub(lambda m: (m.group(0) if not _LATIN_RE.search(m.group(1))
                                 else f" {_known_word(m.group(1))} "), s)

    def latin(m):
        word = m.group(0)
        if word.lower() in _OUTPUT_UNITS and m.string[:m.start()].rstrip()[-1:].isdigit():
            return word
        return f" {_known_word(word)} "

    s = _EMPTY_BRACKETS_RE.sub(" ", _LATIN_WORD_RE.sub(latin, s))
    return " ".join(s.split()).strip(" ,.;:|-")


def _speakable(text, limit: int = EMPTY_FINAL_SUMMARY_CHARS) -> str:
    """조회 결과 첫 줄을 한국어 TTS로 읽을 말로 — " — " 앞까지, "키: 값" 조각은 한국어 키면 그대로·영어 키면 라벨(표에 없으면 값만),
    값은 _speak_value. 통째로 괄호면 벗긴다. limit자(넘으면 말줄임)."""
    line = str(text or "").strip().split("\n", 1)[0].split(" — ", 1)[0].strip()
    if line.startswith("(") and line.endswith(")") and line.count("(") == 1:
        line = line[1:-1]
    out = []
    for part in re.split(r"\s*[|;]\s*", line):
        m = _KEY_VALUE_RE.match(part)
        if m and not re.search(r"\d\s*$", m.group(1)):          # "09:45" 같은 시각은 키·값이 아니다
            key, value = m.group(1).strip(), _speak_value(m.group(2))
            if _has_hangul(key):
                if value:
                    out.append(f"{key} {value}")
                continue
            label = _OUTPUT_LABELS.get(key.lower())
            spoken = f"{label} {value}".strip() if label else value
        else:
            spoken = _speak_value(part)
        if spoken:
            out.append(spoken)
    joined = ", ".join(out)
    return joined if len(joined) <= limit else joined[:limit - 1] + "…"


def _first_clause(text, limit: int = EMPTY_FINAL_SUMMARY_CHARS) -> str:
    """결과·사유 글의 첫 줄 앞부분 — " — " 앞까지, 공백 정리, limit자(넘으면 말줄임)."""
    line = str(text or "").strip().split("\n", 1)[0].split(" — ", 1)[0]
    line = " ".join(line.split())
    return line if len(line) <= limit else line[:limit - 1] + "…"


def failure_reason(error, output) -> str:
    """도구 실패 하나의 짧은 사유 — 아는 오류 코드면 표의 문장, 아니면 한국어로 된 결과(output)·오류 글의 첫 마디. 모르면 빈 문자열."""
    code = str(error or "").strip()
    if code in _FAILURE_REASONS_EXACT:
        return _FAILURE_REASONS_EXACT[code]
    for prefix, reason in _FAILURE_REASONS_PREFIX:
        if code.startswith(prefix):
            return reason
    for text in (output, code):
        if text and _has_hangul(str(text)):
            return _first_clause(text)
    return ""


def empty_final_reply(executed, payloads, unspoken=()) -> str:
    """도구는 돌았는데 마무리 답이 비었을 때 대신 할 말. executed: turn의 [(name, args, ok, error)], payloads: 같은 순서의 도구 결과
    dict(모델에게 되먹인 tool 메시지 내용). 성공한 행동 도구가 있으면 EMPTY_FINAL_DONE, 조회만 성공했으면 첫 조회 결과 요약(읽을 만한
    결과가 아니면 EMPTY_FINAL_LOOKUP_UNREADABLE), 아무것도 성공하지 않았으면 EMPTY_FINAL_FAILED + 첫 실패 사유.
    unspoken: 결과를 소리 내어 읽지 않을 조회 도구 — 바깥 글을 들여오는 읽기(클립보드·파일·웹 본문)는 내용 대신 EMPTY_FINAL_LOOKUP_UNREADABLE."""
    rows = list(executed or ())
    pads = list(payloads or ()) + [{}] * max(0, len(rows) - len(payloads or ()))
    pairs = [(row, pad if isinstance(pad, dict) else {}) for row, pad in zip(rows, pads)]
    if any(ok and not claims.is_query_tool(name) for (name, _args, ok, _error), _pad in pairs):
        return EMPTY_FINAL_DONE
    for (name, _args, ok, _error), pad in pairs:
        if ok:
            raw = _first_clause(pad.get("output"))
            summary = "" if name in unspoken or not _readable(raw) else _speakable(pad.get("output"))
            return f"{EMPTY_FINAL_LOOKUP} {summary}" if _readable(summary) else EMPTY_FINAL_LOOKUP_UNREADABLE
    for (_name, _args, ok, error), pad in pairs:
        if not ok:
            reason = failure_reason(error or pad.get("error"), pad.get("output"))
            return f"{EMPTY_FINAL_FAILED} {reason}" if reason else EMPTY_FINAL_FAILED
    return EMPTY_FINAL_DONE


# 대화 로그에 붙는 도구 요약 줄의 머리말(단일 출처). Core.memory.facts가 프롬프트 히스토리를
# 만들 때 이 머리말로 시작하는 꼬리 줄을 걷어낸다 — 리터럴을 양쪽에 복제하지 않는다.
TOOL_SUMMARY_PREFIX = "[도구] "


def summarize_calls(results: List[Tuple[str, dict, bool, Optional[str]]]) -> str:
    """대화 로그에 남길 한 줄 요약. results = [(name, args, ok, error), ...]"""
    if not results:
        return ""
    parts = []
    for name, args, ok, error in results:
        arg_s = format_args(args)
        parts.append(f"{name}({arg_s}) " + ("ok" if ok else f"실패({error or 'error'})"))
    return TOOL_SUMMARY_PREFIX + "; ".join(parts)
