# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/redact.py
# 진단 묶음 가리기 규칙(보고서 F12) — 순수 함수(파일·DB를 만지지 않는다). 세 가지를 가린다.
#   · 사용자 폴더 이름: C:\Users\이름(슬래시·repr의 역슬래시 두 개 포함)·/home/이름·/Users/이름 → <사용자>. 경로의 나머지는
#     남긴다(어느 파일이 문제인지 봐야 한다). 규칙 글자는 W2 웹 [진단 정보 복사](Ui/web/js/redact.js)와 같다 — 테스트가 대조한다.
#   · 비밀값: 알고 있는 값(API 키·접속 토큰·이번 기동의 보조 서버 키)과 키 모양(Bearer·--api-key·주소의 token=·api_key=·
#     sk-…·AIza…·hf_…) → <비밀값>.
#   · 대화 원문: 서버 로그 중 대화 문장을 싣는 줄(TTS 요청·감정 입력·알림 반응·검색어·읽은 주소·기억 내용·자비스 도구 인자·
#     LLM 원문·오류 본문)의 그 부분, 관찰 줄의 화면 내용(lookup=·act=·subj=), 그 줄에 이어지는 줄(여러 줄 출력), LLM 표식
#     (🔸/🔹) 줄 → <대화 가림>. 새 로그 줄이 대화를 싣게 되면 CONVERSATION_RULES에 한 줄 더한다(테스트에 표본도).
#     TTS 프로세스([tts-proc]) 줄은 거꾸로 — 엔진이 합성마다 입력 문장을 그대로 찍으므로(onnx_infer/frontend.py의
#     "실제 입력된 목표 텍스트:" 다음 줄·문장 리스트 줄) 알려진 안전 줄(기동·모델 로드·장치·접근 기록·오류 위치·onnxruntime 로그·
#     포트 충돌 같은 OS 오류)만 남기고 전부 가린다(SAFE_TTS_LINES). onnxruntime 예외 줄은 이름과 상관없이 남기고, 그 밖의 예외
#     줄은 이름만(OS 오류 문구는 그대로) 남긴다. 토큰 수처럼 숫자뿐인 인자 값(prompt=1234)은 가리지 않는다.
# 부르는 곳: Core/manager/diag_bundle.py(진단 묶음 zip·미리보기).
# EN: Pure redaction rules for the diagnostics bundle — user-folder names (same patterns as the web panel's redact.js),
#     secrets (known values plus key-shaped tokens) and conversation text in log lines (rule table, observe fields,
#     continuation lines, LLM-marker lines). TTS-process lines are allow-listed instead: only known safe lines survive.
#     Used by Core/manager/diag_bundle.py.
# ──────────────────────────────────────────────────────────────────────────────
import re

from Core.manager.output_pipeline import _starts_new_record   # 자식 출력의 "새 기록 시작" 판정 — 로그 창 채널 분류와 같은 규칙

USER_PLACEHOLDER = "<사용자>"            # loc-ignore — 진단 묶음 파일 속 자리 글자(웹 [진단 정보 복사]의 t("<사용자>")와 같은 글자)
SECRET_PLACEHOLDER = "<비밀값>"          # loc-ignore — 진단 묶음 파일 속 자리 글자
CONVERSATION_PLACEHOLDER = "<대화 가림>"  # loc-ignore — 진단 묶음 파일 속 자리 글자
SET_PLACEHOLDER = "<설정됨>"             # loc-ignore — 진단 묶음 설정 값 자리 글자(값은 있는데 싣지 않음)
UNSET_PLACEHOLDER = "<없음>"             # loc-ignore — 진단 묶음 설정 값 자리 글자(값이 없음)

# 사용자 폴더 이름 — Ui/web/js/redact.js USER_DIR_PATTERNS와 같은 글자(첫 묶음은 남길 앞부분, \x5c는 역슬래시).
USER_DIR_PATTERNS = (
    re.compile(r"""([A-Za-z]:[\x5c/]{1,2}Users[\x5c/]{1,2})(?:[^\x5c/:*?"<>|\r\n]{1,64}(?=[\x5c/])|[^\x5c/\s:*?"'<>|]+)""",
               re.IGNORECASE),
    re.compile(r"""(/(?:home|Users)/)[^/\s:*?"'<>|]+"""),
)

# 비밀값 모양 — 묶음 1이 있으면 그 앞부분을 남기고 나머지를, 없으면 맞은 글 전체를 가린다.
SECRET_PATTERNS = (
    re.compile(r"(?i)(\bbearer\s+)[A-Za-z0-9._~+/=-]{8,}"),
    re.compile(r"(?i)(--api-key(?:\s+|=))\S+"),
    re.compile(r"""(?i)([?&](?:token|access_token|api[_-]?key|key)=)[^&\s"'<>]+"""),
    re.compile(r"""(?i)(\b(?:api[_-]?key|access[_-]?token|token|secret|password|passwd|x-api-key|authorization)"""
               r"""["']?\s*[:=]\s*["']?)(?!bearer\b)[^\s"',}]{4,}"""),
    re.compile(r"\bsk-[A-Za-z0-9_\-]{16,}"),
    re.compile(r"\bAIza[0-9A-Za-z_\-]{30,}"),
    re.compile(r"\b(?:ghp|gho|ghs|github_pat|hf|xai)_[A-Za-z0-9_]{20,}"),
)
_KNOWN_SECRET_MIN = 8      # 알고 있는 값은 이 길이 이상만 글자 그대로 찾는다(짧은 값이 일반 낱말을 지우지 않게)

# 대화 문장을 싣는 로그 줄 — head는 남기고 text는 가리고, tail(있으면)은 남긴다. 서버 코드의 해당 print·logger 줄 형식을 본뜬다.
CONVERSATION_RULES = (
    re.compile(r"(?P<head>TTS 요청: ')(?P<text>.*?)(?P<tail>' \(감정:.*)?$"),          # loc-ignore — 서버 로그 형식(tts_client)
    re.compile(r"(?P<head>입력: ')(?P<text>.*?)(?P<tail>' -> 예측:.*)?$"),            # loc-ignore — 서버 로그 형식(emotion.analyzer)
    re.compile(r"(?P<head>-> Msg: )(?P<text>.*)$"),                                  # 알림 반응(observe.notification)
    re.compile(r"(?P<head>검색어: )(?P<text>.*)$"),                                  # loc-ignore — 서버 로그 형식(rag_search)
    re.compile(r"(?P<head>\[web_search\][^:]*: )(?P<text>.*)$"),                     # 검색어(llm.web_tools)
    re.compile(r"(?P<head>\[read_webpage\][^:]*: )(?P<text>.*)$"),                   # 읽은 주소(llm.web_tools)
    re.compile(r"(?P<head>\[Extract\] )(?P<text>.*)$"),                              # 읽은 주소(rag_search)
    re.compile(r"(?P<head>Observe lookup[^—]*— )(?P<text>.*)$"),                     # 화면에서 읽은 이름(observe)
    re.compile(r"(?P<head>\bRaw(?: Response)?: )(?P<text>.*)$"),                     # LLM 원문(observe·llm.handler)
    re.compile(r"(?P<head>추가 무시: )(?P<text>.*)$"),                               # loc-ignore — 서버 로그 형식(memory.extract)
    re.compile(r"(?P<head>기억 추가: #\d+ \([^)]*\) )(?P<text>.*)$"),                 # loc-ignore — 서버 로그 형식(memory.service)
    re.compile(r"(?P<head>\[JARVIS\] [\w.]+\()(?P<text>.*?)(?P<tail>\) → ok=.*)?$"),  # 자비스 도구 인자(jarvis.turn)
    re.compile(r"(?P<head>TTS 서버 오류 \(\d+\): )(?P<text>.*)$"),                    # loc-ignore — 서버 로그 형식(tts_client)
    re.compile(r"(?P<head>API 400 \(재시도 규칙 없음\): )(?P<text>.*)$"),             # loc-ignore — 서버 로그 형식(openai_compat)
    re.compile(r"(?P<head>\bevidence: )(?P<text>.*)$"),                              # 관찰 근거(observe)
    re.compile(r"(?P<head>[🔸🔹])(?P<text>.*)$"),                                    # LLM 채널 표식 줄(output_pipeline)
)
# 관찰 줄(observe.handler _log_gate·_log_segment)의 화면 내용 칸 — 값만 가린다(다음 칸 앞까지). 비었거나("-") 판독 불가
# ("unknown")는 그대로 둔다. 같은 검색어가 실패 줄(Observe lookup … —)·근거 줄(evidence:)에서도 가려지므로 칸에서도 가린다.
_OBSERVE_FIELDS = (
    re.compile(r"(?P<head>\blookup=)(?P<text>.+?)(?=\s+note=)"),      # 게이트 줄: 화면에서 읽어 검색한 말
    re.compile(r"(?P<head>\bact=)(?P<text>.+?)(?=\s+app=)"),          # 구간 줄: 화면 속 활동 요약
    re.compile(r"(?P<head>\bsubj=)(?P<text>.+?)(?=\s+conf=)"),        # 구간 줄: 화면 속 대상(사람·작품 이름)
)
_EMPTY_FIELD_VALUES = frozenset({"-", "unknown", "None", ""})
# 게이트 줄의 판정 사유 — 서버는 코드(continued:hash·gated:api_guard:hourly 등)만 넣는다. 코드 모양이 아니면(글) 가린다.
_GATE_REASON = re.compile(r"(?P<head>\bObserve gate\[.*\breason=)(?P<text>.+)$")
_CODE_VALUE = re.compile(r"[A-Za-z0-9_:.\-]+")
# 어느 줄에서든 대화가 실리는 인자 이름 — 값만 가린다(다음 "이름=" 칸·쉼표·닫는 괄호·줄 끝 앞까지). 숫자뿐인 값(토큰 수
# prompt=1234 등)·None·-는 대화가 아니라 그대로 둔다.
_TEXT_ARGS = re.compile(r"\b(?P<head>(?:text|query|q|content|message|prompt)=)(?P<text>.+?)(?=\s+\w+=|[,)\n]|$)")
_PLAIN_ARG_VALUE = re.compile(r"\s*(?:-|None|[-+]?\d[\d.,]*)\s*")
# 자식 프로세스 줄의 앞머리 — "[YYYY-MM-DD HH:MM:SS] [main] " (output_pipeline이 붙인다). 그 뒤가 프로세스가 찍은 줄이다.
_CHILD_PREFIX = re.compile(r"^(?P<pre>.*?\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\] \[(?P<tag>[\w-]+)\] )(?P<inner>.*)$")

# TTS 프로세스 표시(output_pipeline 앞머리, supervisor ManagedProcess("TTS", "[tts-proc]")) — 이 줄들은 허용 목록으로 본다.
TTS_PROCESS_TAG = "tts-proc"
# TTS 프로세스에서 남겨도 되는 줄(앞머리를 뗀 본문 전체와 맞춰 본다) — 대화 문장이 끼지 않는 고정 형식만.
SAFE_TTS_LINES = (
    re.compile(r"#{12} 텍스트 (?:분할|특징 추출) #{12}"),                    # loc-ignore — 엔진 단계 머리 줄(onnx_infer/frontend)
    re.compile(r"실제 입력된 목표 텍스트(?:\(문장 분리 후\))?:"),              # loc-ignore — 엔진 머리 줄(다음 줄의 원문은 가린다)
    re.compile(r"\[onnx_infer\] .*"),                                      # ONNX 엔진 상태(장치·GPU 지정·폴백·디코드 상한)
    re.compile(r"(?:✅|🔒|❌) .*"),                                          # 기동 래퍼(tts_launcher)·api_v2의 고정 상태 줄
    re.compile(r"(?:INFO|WARNING|ERROR):\s+(?:Started server process.*|Waiting for application (?:startup|shutdown)\."
               r"|Application (?:startup|shutdown) complete\.|Uvicorn running on .*|Shutting down|Finished server process.*"
               r"|Exception in ASGI application)"),                        # uvicorn 수명 줄
    re.compile(r"""(?:INFO|WARNING|ERROR):\s+\S+ - "(?:GET|POST|PUT|DELETE|HEAD|OPTIONS|PATCH) /[^"\s?]* HTTP/[\d.]+" """
               r"""\d{3}(?: [A-Za-z ]+)?"""),                              # 접근 기록 — 쿼리 없는 주소만(쿼리에 문장이 실릴 수 있다)
    re.compile(r"Traceback \(most recent call last\):"),
    re.compile(r"""\s+File "[^"]+", line \d+(?:, in [\w<>.]+)?"""),          # 오류 위치(파일·줄) — 코드 줄은 가린다
    re.compile(r"(?:Building prefix dict from .*|Loading model from cache .*|Loading model cost [\d.]+ seconds\."
               r"|Prefix dict has been built successfully\.)"),           # jieba 사전 적재(기동)
    # onnxruntime 자체 로그 — 실제 줄은 앞에 시각이 붙는다("2026-10-01 23:23:01.0009063 [W:onnxruntime:, …]", 1.27 실측).
    # 노드·장치·형상 정보뿐이다(문장은 이 앞에서 음소 번호로 바뀐다) — 실행 중 GPU(DirectML·WebGPU) 오류의 단서라 남긴다.
    re.compile(r"(?:\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(?:\.\d+)? )?\[[VIWEF]:onnxruntime:.*"),
    re.compile(r"(?:INFO|WARNING|ERROR):\s+\[Errno \d+\] .*"),               # uvicorn OS 오류(포트 충돌 bind 실패 등)
)
# onnxruntime 예외 줄 — 이름(Fail·NoSuchFile·InvalidProtobuf·InvalidArgument·RuntimeException …)과 상관없이 남긴다. 문구는
# 상태 코드·모델 경로·그래프 정보뿐이다(경로 속 사용자 폴더 이름은 redact_log_lines가 그대로 가린다).
_ONNX_EXCEPTION = re.compile(r"[A-Za-z_][\w.]*: \[ONNXRuntimeError\].*")
# 그 밖의 예외 줄 — 이름은 남기고 문구는 가린다(입력 문장을 되비출 수 있다). OS 오류 문구([Errno n] 설명: '경로')는 남긴다.
_TTS_EXCEPTION = re.compile(r"(?P<name>[A-Za-z_][\w.]*(?:Error|Exception|Exit|Interrupt|Fail|Warning))(?P<rest>:.*)?")
_OS_ERROR_REST = re.compile(r": \[Errno \d+\] .*")


def mask_user_paths(text: str, placeholder: str = USER_PLACEHOLDER) -> str:
    """글 속 사용자 폴더 이름을 placeholder로 바꾼다 — 나머지 경로는 그대로, 두 번 넣어도 같다."""
    out = str(text)
    for pattern in USER_DIR_PATTERNS:
        out = pattern.sub(lambda m: m.group(1) + placeholder, out)
    return out


def mask_secrets(text: str, known=()) -> str:
    """알고 있는 비밀값(known — 8자 이상만)과 키 모양 글을 <비밀값>으로 바꾼다."""
    out = str(text)
    for value in sorted({str(v) for v in known if v and len(str(v)) >= _KNOWN_SECRET_MIN}, key=len, reverse=True):
        out = out.replace(value, SECRET_PLACEHOLDER)
    for pattern in SECRET_PATTERNS:
        out = pattern.sub(lambda m: (m.group(1) if pattern.groups else "") + SECRET_PLACEHOLDER, out)
    return out


def _mask_value(m: re.Match) -> str:
    """칸 하나(head=text)의 값을 가린다 — 빈 값·판독 불가·숫자뿐인 값은 대화가 아니라 그대로 둔다."""
    value = m.group("text")
    if value.strip() in _EMPTY_FIELD_VALUES or _PLAIN_ARG_VALUE.fullmatch(value):
        return m.group(0)
    return m.group("head") + CONVERSATION_PLACEHOLDER


def _mask_free_text(m: re.Match) -> str:
    """코드 칸(판정 사유 등)의 값 — 코드 모양(영문·숫자·_:.-)이나 빈 값이면 그대로, 글이 들어 있으면 가린다."""
    value = m.group("text").strip()
    if value in _EMPTY_FIELD_VALUES or _CODE_VALUE.fullmatch(value):
        return m.group(0)
    return m.group("head") + CONVERSATION_PLACEHOLDER


def mask_conversation_line(line: str) -> tuple[str, bool]:
    """로그 한 줄의 대화 문장을 가린다 → (가린 줄, 가린 것이 있는가). 규칙표에서 처음 맞는 규칙 하나를 쓰고, 이어서 관찰 줄의
    화면 내용 칸(lookup=·act=·subj=)과 대화가 실리는 인자 값(text=·query= 등)을 줄 어디서든 가린다."""
    out, masked = str(line), False
    for rule in CONVERSATION_RULES:
        m = rule.search(out)
        if m is None or not m.group("text"):
            continue
        tail = m.groupdict().get("tail") or ""
        out = out[:m.start()] + m.group("head") + CONVERSATION_PLACEHOLDER + tail
        masked = True
        break
    for pattern, mask in ((_GATE_REASON, _mask_free_text), *((p, _mask_value) for p in _OBSERVE_FIELDS),
                          (_TEXT_ARGS, _mask_value)):
        changed = pattern.sub(mask, out)
        masked = masked or changed != out
        out = changed
    return out, masked


def mask_tts_process_line(inner: str) -> str:
    """TTS 프로세스가 찍은 줄(앞머리를 뗀 본문) → 알려진 안전 줄이면 그대로, onnxruntime 예외 줄은 그대로(이름 무관), 그 밖의
    예외 줄은 이름만(OS 오류 [Errno …] 문구는 그대로), 나머지는 전부 <대화 가림>. 엔진이 합성할 문장을 그대로 찍기 때문에
    (원문 줄·문장 리스트 줄) 거꾸로 허용 목록으로 본다. 사용자 폴더 이름·비밀값은 호출부(redact_log_lines)가 이어서 가린다."""
    if not inner.strip() or any(p.fullmatch(inner) for p in SAFE_TTS_LINES) or _ONNX_EXCEPTION.fullmatch(inner):
        return inner
    m = _TTS_EXCEPTION.fullmatch(inner)
    if m is not None:
        rest = m.group("rest") or ""
        if not rest or _OS_ERROR_REST.fullmatch(rest):
            return inner
        return f"{m.group('name')}: {CONVERSATION_PLACEHOLDER}"
    return CONVERSATION_PLACEHOLDER


def redact_log_lines(lines, known_secrets=()) -> list[str]:
    """로그 줄 목록 → 대화·비밀값·사용자 폴더 이름을 가린 줄 목록. 여러 줄짜리 항목은 줄마다 나눈다.

    자식 프로세스 줄은 앞머리([시각] [main] )를 떼고 본다. TTS 프로세스 줄은 허용 목록(mask_tts_process_line)으로, 나머지는
    규칙표로 가린다 — 대화를 가린 줄에 바로 이어지는 줄(새 기록 시작이 아닌 줄, output_pipeline과 같은 판정)은 그 프로세스의
    여러 줄 출력이 이어지는 것이므로 통째로 가린다."""
    out = []
    masked_by_tag: dict = {}            # 프로세스 표시(main·tts-proc 등, 관리 패널 자신은 "") → 직전 줄을 가렸는가
    for item in lines:
        for raw in str(item).splitlines() or [""]:
            m = _CHILD_PREFIX.match(raw)
            pre, tag, inner = (m.group("pre"), m.group("tag"), m.group("inner")) if m else ("", "", raw)
            if tag == TTS_PROCESS_TAG:
                line = pre + mask_tts_process_line(inner)
            elif masked_by_tag.get(tag) and inner.strip() and not _starts_new_record(inner):
                line = pre + CONVERSATION_PLACEHOLDER
            else:
                line, masked = mask_conversation_line(raw)
                masked_by_tag[tag] = masked
            out.append(mask_user_paths(mask_secrets(line, known_secrets)))
    return out
