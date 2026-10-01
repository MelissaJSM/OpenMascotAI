# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/config_service.py
# GPU 구성 검증 (GET /api/config의 gpu_valid 판정).
# 설정 단일화(2026-08-07): config.json 입출력(load_config/save_config)은 S2에서,
# DB 행 정규화(normalize_db_row·DB_TO_CONFIG)는 fetch 라우트와 함께 S3에서 소멸 —
# 저장은 sql_settings.save_command, 로드는 server_config가 DB에서 직접 한다
# (DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나).
# 지금 남은 것은 검증 4종 — GPU 구성(validate_gpu_config)·TTS 참조 음성(validate_ref_audio)·
# API 모드 설정(validate_api_settings)·숫자 설정(validate_numbers, 보고서 U7). 전부 routes/config.py의 GET/PUT /api/config가 부른다.
# API 키를 실어 보낼 base_url 검사·정규화(check_api_base_url)는 연결 테스트(routes/llm_api.py)·저장(routes/config.py)이
# 같이 쓴다(보안 부록 S10) — 판정한 호스트와 requests가 접속하는 호스트가 어긋나지 않게 url_guard.normalize_url로 다시 조립한다.
# 숫자 설정은 숫자로 못 읽거나 범위 밖이면 거부하되, 저장값을 그대로 다시 보낸 경우는 경고만 한다(base_url 기존값 보호와 같은 방식).
# 통과한 숫자 문자열("4096.0")은 normalize_numbers가 숫자로 바꿔 저장되게 한다.
# 범위 표(NUMBER_RULES)는 웹 LLM 탭 칸 범위와 같다 — 자비스 컨텍스트 하한(jarvis_context_hint)도 여기서 웹에 준다.
# 다른 기기 접속(보안 S2 2단계): ALLOW_REMOTE 토글을 메인·음성 파일 서버 바인드 주소로 바꾸고(apply_allow_remote, 지금 상태와
# 같으면 그대로), 접속 토큰 쓰기의 길이·문자 집합을 본다(access_token_problem).
# EN: Validation helpers for the config routes — saved-vs-current GPU layout, per-emotion TTS
#     reference audio (wav length/language/text), API-mode settings and numeric settings (type/range, with
#     unchanged stored values only warned about). Called from routes/config.py; config load/save itself lives in
#     server_config and db_service. api_base_url_problem (shared with the connection test) keeps preset keys on
#     their own host and plain http on this PC/LAN. Also maps the ALLOW_REMOTE toggle onto both bind hosts and
#     validates access-token writes.
# ──────────────────────────────────────────────────────────────────────────────
import functools
import ipaddress
import json
import logging
import math
import os
import re
import wave
from dataclasses import dataclass

import Core.runtime.server_config as server_config
from Core.llm import url_guard
from Core.llm.providers import presets
from Core.runtime import access_guard
from Core.runtime.ui_text import UiText, ui_fields, ui_text, ui_value

logger = logging.getLogger("system.manager.config")


def validate_gpu_config(saved_gpus: list, current_gpus: list) -> bool:
    """저장된 GPU 구성과 현재 시스템이 일치하는지 (Ui/config_binding.py 줄 79~91 이식)."""
    if not saved_gpus or len(saved_gpus) != len(current_gpus):
        return False
    for i, saved in enumerate(saved_gpus):
        current = current_gpus[i]
        if (saved.get("name") != current["gpu_name"]
                or saved.get("total_mb") != current["gpu_total"]
                or saved.get("index") != current["gpu_id"]):
            logger.warning(f"GPU 변경 감지: 저장됨={saved.get('name')}, 현재={current['gpu_name']}")
            return False
    return True


# ── TTS 감정별 참조 음성 검증 (PUT /api/config 전처리) ──────────────────────
REF_AUDIO_MIN_SEC = 3.0     # GPT-SoVITS 권장 참조 길이 하한
REF_AUDIO_MAX_SEC = 10.0    # 상한 — 벗어나면 거부가 아니라 경고


def _wav_duration(path: str):
    """WAV 길이(초). 읽지 못하면 None.

    venv에 soundfile이 있으면 그걸 쓴다(float/확장 포맷도 읽음). 없으면 표준 wave.
    """
    try:
        import soundfile  # 선택 의존 — Lib/GptSoVits 환경에는 있고 최소 설치엔 없을 수 있다
    except Exception:     # ImportError 또는 libsndfile 로드 실패(OSError) — wave로 폴백
        soundfile = None
    if soundfile is not None:
        try:
            info = soundfile.info(path)
            return float(info.duration) if info.samplerate else None
        except Exception:
            return None
    try:
        with wave.open(path, "rb") as w:
            rate = w.getframerate()
            return (w.getnframes() / rate) if rate else None
    except (wave.Error, EOFError, OSError):
        return None


def _ref_msg(key, reason) -> dict:
    """"참조 음성[감정키]: 사유" 한 건 — 사유는 중첩 템플릿(웹 ref_audio.js가 args[0]으로 행을 찾고 args[1]을 번역)."""
    return ui_fields("msg", "참조 음성[{0}]: {1}", key, reason)


def validate_ref_audio(overrides) -> tuple[list[dict], list[dict]]:
    """감정별 참조 음성 덮어쓰기 검증 → (errors, warnings). 각 원소는 ui_fields("msg", …) 딕셔너리.

    errors가 하나라도 있으면 호출부는 저장을 거부한다(400). warnings는 저장은 하되
    사용자에게 알린다. 메시지는 전부 "참조 음성[감정키]: 사유" 형식 — UI가 감정키로
    행을 찾아 옆에 표시한다(템플릿이 있으면 msg_i18n args로, 구 응답은 원문 파싱).
    """
    errors, warnings = [], []
    if isinstance(overrides, str):          # DB 저장 형태(JSON 문자열)도 받는다 — _apply와 동일
        try:
            overrides = json.loads(overrides) if overrides.strip() else {}
        except ValueError:
            return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES: JSON을 해석할 수 없습니다")], []
    if not isinstance(overrides, dict):
        return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다")], []
    for key, item in overrides.items():
        if key not in server_config.TTS_EMOTION_KEYS:
            errors.append(_ref_msg(key, ui_text("알 수 없는 감정 키입니다")))
            continue
        if not isinstance(item, dict):
            errors.append(_ref_msg(key, ui_text("항목 형식이 잘못되었습니다")))
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(_ref_msg(key, ui_text("지원하지 않는 대사 언어 '{0}' (ko/ja/en/zh)", lang)))
        path = str(item.get("path") or "")
        if not path:
            errors.append(_ref_msg(key, ui_text("파일 경로가 비어 있습니다")))
            continue
        if not os.path.isfile(path):
            errors.append(_ref_msg(key, ui_text("파일이 없습니다 — {0}", path)))
            continue
        if not path.lower().endswith(".wav"):
            errors.append(_ref_msg(key, ui_text(".wav 파일만 지원합니다 — {0}", os.path.basename(path))))
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(_ref_msg(key, ui_text("WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}",
                                                os.path.basename(path))))
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(_ref_msg(key, ui_text("길이 {0}초 — 권장 {1}~{2}초를 벗어나 품질이 떨어질 수 있습니다",
                                                  f"{duration:.1f}", f"{REF_AUDIO_MIN_SEC:.0f}",
                                                  f"{REF_AUDIO_MAX_SEC:.0f}")))
        if not str(item.get("text") or "").strip():
            warnings.append(_ref_msg(key, ui_text("대사가 비어 있습니다 — 참조 음성의 대사를 넣어야 억양·품질이 좋아집니다")))
    return errors, warnings


def _host_in_scope(host: str, expected: str) -> bool:
    """host가 프리셋 기본 호스트와 같거나 그 하위 호스트인지(G17) — api.openai.com이면 eu.api.openai.com은 허용,
    openai.com이나 다른 등록 도메인은 불허. 상위(등록) 도메인까지 넓히지 않는다."""
    return host == expected or host.endswith("." + expected)


def check_api_base_url(preset: str, base_url, field: str = "msg"):
    """API 키를 실어 보낼 base_url을 검사·정규화한다 → (문제 문구 ui_fields(field, …) 또는 None, 저장할 정규화 문자열 또는 None).

    빈 값은 프리셋 기본 주소라 문제없다(사용자 정의만 필수) — (None, "")를 준다. 그 밖에는 ① http:// 또는 https://
    ② url_guard.normalize_url로 해석 결과를 다시 조립(authority 역슬래시·사용자 정보 거부, 두 해석기 호스트 불일치 거부)
    ③ 사용자 정의가 아니면 호스트가 프리셋 기본 호스트거나 그 하위 호스트(_host_in_scope) ④ http://는 이 PC·내부망 주소만
    (로컬 추론 서버) — 키가 다른 서비스로 가거나 평문으로 바깥에 나가지 않게 한다(보안 부록 S10). 문제면 정규화 문자열은
    None(그 값은 저장하지 않는다). http:// 호스트 이름은 풀어서 본다(블로킹)."""
    url = str(base_url or "").strip()
    if not url:
        if preset == "custom":
            return ui_fields(field, "API 설정: 사용자 정의 프리셋은 base_url이 필요합니다"), None
        return None, ""
    low = url.lower()
    if not (low.startswith("http://") or low.startswith("https://")):
        return ui_fields(field, "API 설정: base_url은 http:// 또는 https://로 시작해야 합니다"), None
    norm = url_guard.normalize_url(url)
    if norm is None:
        return ui_fields(field, "API 설정: base_url의 주소를 읽을 수 없습니다"), None
    scheme, host, normalized = norm
    expected = presets.default_host(preset)
    if expected and not _host_in_scope(host, expected):
        label = UiText(presets.PRESETS[preset]["label"])     # 라벨은 표의 번역 키 — 받는 쪽이 중첩 번역한다
        return (ui_fields(field, "API 설정: {0}의 base_url은 {1} 주소만 쓸 수 있습니다 — 다른 주소는 '사용자 정의'를 고르세요",
                          label, expected), None)
    if scheme == "http" and not url_guard.is_internal_host(host):
        if not _is_ip_literal(host):
            # 내부망 이름이 공인 IPv6 등 바깥 주소로도 풀리면 거부된다 — IP로 넣으면 된다는 힌트를 싣는다(S3 후속, 웹 W2)
            return (ui_fields(field, "API 설정: http:// 주소는 이 PC나 내부망에서만 쓸 수 있습니다 — 외부 서비스는 https://를 "
                                     "쓰세요. 내부망 컴퓨터라면 이름 대신 IP 주소로 입력하세요(예: http://192.168.0.10:8000/v1)"),
                    None)
        return (ui_fields(field, "API 설정: http:// 주소는 이 PC나 내부망에서만 쓸 수 있습니다 — 외부 서비스는 https://를 쓰세요"),
                None)
    return None, normalized


def _is_ip_literal(host: str) -> bool:
    """host가 IP 표기(IPv4·IPv6, 영역 표기 %n 포함)인지 — 이름이면 False."""
    try:
        ipaddress.ip_address(str(host).strip("[]").split("%", 1)[0])
        return True
    except ValueError:
        return False


def api_base_url_problem(preset: str, base_url, field: str = "msg"):
    """check_api_base_url의 문제 문구만(연결 테스트용) — 문제없으면 None."""
    return check_api_base_url(preset, base_url, field)[0]


def validate_api_settings(merged: dict) -> list[dict]:
    """API 모드 설정 검증(스펙 §8) — 모델 ID 등 base_url 밖의 항목만 본다. 로컬 모드면 검사하지 않는다.
    errors(ui_fields("msg", …) 딕셔너리)가 하나라도 있으면 호출부는 저장을 거부한다(400, 전역·DB 불변).

    base_url은 여기서 보지 않는다 — routes/config.py가 check_api_base_url로 따로 보고, 바뀐 값만 거부하고 기존 값은
    경고만 남긴다(계획 §1.1 "기존 동작 유지")."""
    if server_config.normalize_provider_mode(merged.get("LLM_PROVIDER_MODE")) != "api":
        return []
    errors: list[dict] = []
    if not str(merged.get("API_MODEL") or "").strip():
        errors.append(ui_fields("msg", "API 설정: 모델 ID가 비어 있습니다 — 연결 테스트 뒤 모델을 고르세요"))
    return errors


# ── 숫자 설정 검증 (PUT /api/config 전처리, 보고서 U7) ────────────────────────
@dataclass(frozen=True)
class NumberRule:
    """숫자 설정 키 하나의 규칙 — 정수 여부, 하한, 상한(None = 제한 없음), 화면 이름(웹이 번역하는 중첩 템플릿)."""
    integer: bool
    low: float
    high: float | None
    label: UiText


# 키 → 규칙. 웹 LLM 탭(llm.js PARAM_NUMS·SAMPLING_NUMS)·API 화면(api_view.js) 칸의 범위와 같아야 한다 — 정적 테스트가
# 대조한다. CPU 스레드는 PC마다 코어 수가 달라(다른 PC에서 옮긴 DB) 하한만 본다(웹은 코어 수까지만 고르게 한다).
NUMBER_RULES = {
    "CONTEXT": NumberRule(True, 2048, 262144, ui_text("컨텍스트")),
    "GPU_LAYERS": NumberRule(True, -1, 999, ui_text("GPU 레이어")),
    "CPU_THREADS": NumberRule(True, 1, None, ui_text("CPU 스레드")),
    "LLM_TEMPERATURE": NumberRule(False, 0, 2, ui_text("Temperature")),
    "LLM_TOP_K": NumberRule(True, 0, 200, ui_text("Top K")),
    "LLM_TOP_P": NumberRule(False, 0, 1, ui_text("Top P")),
    "LLM_MIN_P": NumberRule(False, 0, 1, ui_text("Min P")),
    "LLM_REPETITION_PENALTY": NumberRule(False, 0.5, 2, ui_text("Repetition Penalty")),
    "LLM_PRESENCE_PENALTY": NumberRule(False, -2, 2, ui_text("Presence Penalty")),
    "LLM_FREQUENCY_PENALTY": NumberRule(False, -2, 2, ui_text("Frequency Penalty")),
    "API_CONTEXT_TOKENS": NumberRule(True, 1024, 2000000, ui_text("컨텍스트 크기")),
    "API_PRICE_INPUT": NumberRule(False, 0, None, ui_text("입력")),
    "API_PRICE_OUTPUT": NumberRule(False, 0, None, ui_text("출력")),
    "API_PRICE_CACHE": NumberRule(False, 0, None, ui_text("캐시 읽기")),
    "OBSERVE_API_CALLS_PER_HOUR": NumberRule(True, 0, None, ui_text("시간당 관찰 호출 상한(0=무제한)")),
    "API_DAILY_TOKEN_BUDGET": NumberRule(True, 0, None, ui_text("하루 토큰 예산(0=무제한)")),
}


def _as_number(value):
    """설정 값 → 유한한 float, 숫자로 못 읽으면 None. 불리언·None·빈 문자열·NaN·inf·목록은 숫자가 아니다.
    float로 못 바꾸는 큰 정수(JSON 정수는 자릿수 제한이 없다 — OverflowError)도 숫자로 보지 않는다(500 대신 사유)."""
    if isinstance(value, bool) or value is None:
        return None
    if isinstance(value, (int, float)):
        try:
            number = float(value)
        except OverflowError:
            return None
    elif isinstance(value, str) and value.strip():
        try:
            number = float(value.strip())
        except ValueError:
            return None
    else:
        return None
    return number if math.isfinite(number) else None


# 사유 문구에 끼울 값의 최대 길이 — 넘으면 앞부분만 보이고 "…"(수백 자리 정수·긴 문자열이 알림 한 줄을 덮지 않게)
_SHOWN_MAX = 24


def _shown(value) -> str:
    """사유 문구에 끼울 값 표기 — 정수 값은 소수점 없이(13312.0 → 13312), 숫자가 아니면 받은 그대로(길면 앞부분만)."""
    number = _as_number(value)
    if number is None:
        text = "" if value is None else str(value)
        return text if len(text) <= _SHOWN_MAX else text[:_SHOWN_MAX - 1] + "…"
    return str(int(number)) if number.is_integer() else str(number)


def _number_problem(rule: NumberRule, value):
    """값 하나의 문제 문구(ui_text) — 숫자가 아님·정수가 아님·범위 밖. 문제없으면 None."""
    number = _as_number(value)
    shown = _shown(value)
    if number is None:
        return ui_text("{0}: '{1}'은(는) 숫자로 읽을 수 없습니다", rule.label, shown)
    if rule.integer and not number.is_integer():
        return ui_text("{0}: {1}은(는) 정수여야 합니다", rule.label, shown)
    if rule.high is None:
        if number < rule.low:
            return ui_text("{0}: {1}은(는) {2} 이상이어야 합니다", rule.label, shown, _shown(rule.low))
        return None
    if not rule.low <= number <= rule.high:
        return ui_text("{0}: {1}은(는) {2}~{3} 범위를 벗어났습니다", rule.label, shown, _shown(rule.low), _shown(rule.high))
    return None


def _same_value(new, old) -> bool:
    """요청 값이 저장값과 같은가 — 둘 다 숫자면 수로(0.8 == "0.8"), 아니면 글자로(손상된 저장값을 그대로 다시 보낸 경우)."""
    a, b = _as_number(new), _as_number(old)
    if a is not None and b is not None:
        return math.isclose(a, b, rel_tol=0, abs_tol=1e-9)
    return old is not None and str(new) == str(old)


def validate_numbers(data: dict, old: dict) -> tuple[list[dict], list[dict]]:
    """숫자 설정 검증 → (errors, warnings), 각 원소는 ui_fields("msg", …) 딕셔너리.

    요청(data)에 든 NUMBER_RULES 키만 본다. 숫자로 못 읽거나·정수 키에 소수거나·범위 밖이면 문제다. 그 값이 저장값(old,
    현 스냅샷)과 같으면 — 사용자가 바꾸지 않은 기존 값이면 — 경고만 남기고(S3 base_url 기존값 보호와 같은 방식, 무관한 설정
    저장까지 막지 않게), 바꾼 값이면 거부한다(호출부가 400, 전역·DB 불변). server_config의 기본값 대체(보고서 D5)는 그 뒤의
    마지막 방어선이다."""
    errors: list[dict] = []
    warnings: list[dict] = []
    for key, rule in NUMBER_RULES.items():
        if key not in data:
            continue
        problem = _number_problem(rule, data[key])
        if problem is None:
            continue
        if _same_value(data[key], old.get(key)):
            warnings.append(ui_fields("msg", "{0} — 저장돼 있던 값이라 그대로 둡니다", problem))
        else:
            errors.append(ui_value("msg", problem))
    return errors, warnings


def normalize_numbers(data: dict) -> None:
    """검증을 통과한 숫자 설정 값을 숫자형으로 바꿔 둔다(제자리) — "4096.0" 같은 문자열이 그대로 전역·DB에 들어가거나
    server_config의 int() 변환에서 기본값으로 바뀌지 않게(W2 검토 후속). 정수 키는 정수 값이면 int, 실수 키는 float.
    숫자로 못 읽는 값(저장값 그대로라 경고만 남긴 손상 값)·규칙 밖 키는 건드리지 않는다. validate_numbers 뒤에 부른다."""
    for key, rule in NUMBER_RULES.items():
        if key not in data:
            continue
        number = _as_number(data[key])
        if number is None:
            continue
        data[key] = int(number) if rule.integer and number.is_integer() else number


# ── 자비스 컨텍스트 하한 (웹 LLM 탭 경고, 보고서 U7) ───────────────────────────
# 자비스 턴의 히스토리 예산 가드(루틴 스펙 §6 — tests/runtime/test_server_config의 3,000토큰 가드와 같은 값).
JARVIS_HISTORY_MIN_TOKENS = 3000


@functools.lru_cache(maxsize=1)
def _jarvis_tools_tokens() -> int:
    """기본 자비스 도구 목록(build_tools({}))이 프롬프트에서 차지할 추정 토큰(3문자≈1토큰) — 못 구하면 0.
    카탈로그는 실행 중에 바뀌지 않으므로 한 번만 계산한다(순수 파이썬 모듈, 수십 ms)."""
    try:
        import Core.jarvis as jt
        return int(jt.estimate_tools_tokens(jt.build_tools({}), None))
    except Exception:       # 카탈로그 import·계산 실패 — 경고 기준만 빠질 뿐 상태 응답은 깨지 않는다
        logger.warning("자비스 도구 목록 크기를 계산하지 못했습니다 — 컨텍스트 하한 경고를 생략합니다", exc_info=True)
        return 0


def jarvis_context_hint() -> dict | None:
    """웹 LLM 탭 컨텍스트 칸의 자비스 하한 경고 기준 — {"tools": 도구 목록 토큰, "history": 3000, "min": 둘의 합}.
    도구 목록 크기를 못 구하면 None(경고를 띄우지 않는다)."""
    tools = _jarvis_tools_tokens()
    if tools <= 0:
        return None
    return {"tools": tools, "history": JARVIS_HISTORY_MIN_TOKENS, "min": tools + JARVIS_HISTORY_MIN_TOKENS}


# ── 다른 기기 접속(보안 S2 2단계) — 바인드 주소 토글과 접속 토큰 형식 ──────────────────
REMOTE_BIND_HOST = "0.0.0.0"     # 다른 기기에서 접속 허용 — 모든 인터페이스
LOCAL_BIND_HOST = "127.0.0.1"    # 이 컴퓨터에서만(새 설치 기본값)
ACCESS_TOKEN_MIN_CHARS = 16
ACCESS_TOKEN_MAX_CHARS = 128
# URL 쿼리(token=)에 인코딩 없이 실을 수 있는 문자만 — 헤더(Bearer)에도 그대로 들어간다.
_ACCESS_TOKEN_RE = re.compile(r"[A-Za-z0-9._~-]+")


def access_token_problem(token):
    """접속 토큰 쓰기 검증 — 길이(16~128자)·문자 집합(영문·숫자·. _ ~ -). 문제면 ui_fields("msg", …), 통과면 None."""
    if (not isinstance(token, str) or not ACCESS_TOKEN_MIN_CHARS <= len(token) <= ACCESS_TOKEN_MAX_CHARS
            or not _ACCESS_TOKEN_RE.fullmatch(token)):
        return ui_fields("msg", "접속 토큰은 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있습니다",
                         ACCESS_TOKEN_MIN_CHARS, ACCESS_TOKEN_MAX_CHARS)
    return None


def allows_remote(config: dict) -> bool:
    """설정 스냅샷의 바인드가 다른 기기를 받는가 — 메인·음성 파일 서버 중 하나라도 받으면 참(GET /api/config의 ALLOW_REMOTE)."""
    return (access_guard.bind_allows_remote(config.get("MAIN_SERVER_HOST"))
            or access_guard.bind_allows_remote(config.get("AUDIO_SERVER_HOST")))


def apply_allow_remote(data: dict, current: dict):
    """PUT /api/config의 ALLOW_REMOTE(참·거짓)를 메인·음성 파일 서버 바인드 주소로 바꿔 data에 넣는다(키는 data에서 뺀다).

    지금 상태(allows_remote — 두 바인드 중 하나라도 다른 기기를 받는가)와 같으면 아무것도 바꾸지 않는다 — 화면이 현재 값을
    그대로 다시 보내도 직접 정한 LAN 주소를 덮지 않는다(저장값 불변). 바뀌면 두 바인드를 함께 0.0.0.0(켬)·127.0.0.1(끔)로
    맞춘다. 같은 요청에서 주소를 직접 바꿨으면(지금 값과 다르면) 그 값이 이기고, 지금 값 그대로 실려 온 주소 키(화면이 읽은
    값을 되돌려 보냄)는 토글을 따른다 — 그래야 폼이 주소 칸과 토글을 함께 보내도 끄기가 먹힌다.
    값이 참·거짓이 아니면 ui_fields("msg", …)를 돌려준다(호출자가 400으로 거부, 전역·DB 불변). 문제가 없으면 None."""
    if "ALLOW_REMOTE" not in data:
        return None
    allow = data.pop("ALLOW_REMOTE")
    if not isinstance(allow, bool):
        return ui_fields("msg", "다른 기기 접속 허용 값은 참·거짓이어야 합니다")
    if allow == allows_remote(current):
        return None
    host = REMOTE_BIND_HOST if allow else LOCAL_BIND_HOST
    for key in ("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST"):
        if key not in data or data[key] == current.get(key):
            data[key] = host
    return None
