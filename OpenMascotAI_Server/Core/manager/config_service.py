# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/config_service.py
# GPU 구성 검증 (GET /api/config의 gpu_valid 판정).
# 설정 단일화(2026-08-07): config.json 입출력(load_config/save_config)은 S2에서,
# DB 행 정규화(normalize_db_row·DB_TO_CONFIG)는 fetch 라우트와 함께 S3에서 소멸 —
# 저장은 sql_settings.save_command, 로드는 server_config가 DB에서 직접 한다
# (DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나).
# 지금 남은 것은 검증 4종 — GPU 구성(validate_gpu_config)·TTS 참조 음성(validate_ref_audio)·
# API 모드 설정(validate_api_settings)·숫자 설정(validate_numbers, 보고서 U7). 전부 routes/config.py의 GET/PUT /api/config가 부른다.
# [설정 적용]이 함께 보내는 API 키 칸(API_KEY_FIELD — 스펙 2026-10-13 control-panel-ui §5-2)은 설정이 아니라 data/secrets.json으로 간다 —
# 모양 검사(api_key_problem)는 저장(routes/config.py)과 연결 확인(routes/llm_api.py — 넣은 키로 확인)이 같이 쓴다.
# API 키를 실어 보낼 base_url 검사·정규화(check_api_base_url)는 연결 테스트(routes/llm_api.py)·저장(routes/config.py)이
# 같이 쓴다(보안 부록 S10) — 판정한 호스트와 requests가 접속하는 호스트가 어긋나지 않게 url_guard.normalize_url로 다시 조립한다.
# 숫자 설정은 숫자로 못 읽거나 범위 밖이면 거부하되, 저장값을 그대로 다시 보낸 경우는 경고만 한다(base_url 기존값 보호와 같은 방식).
# 통과한 숫자 문자열("4096.0")은 normalize_numbers가 숫자로 바꿔 저장되게 한다.
# 범위 표(NUMBER_RULES)는 웹 LLM 탭 칸 범위와 같다 — 자비스 컨텍스트 하한(jarvis_context_hint)도 여기서 웹에 준다.
# 다른 기기 접속(보안 S2 2단계): ALLOW_REMOTE 토글을 메인·음성 파일 서버 바인드 주소로 바꾸고(apply_allow_remote, 지금 상태와
# 같으면 그대로), 접속 토큰 쓰기의 길이·문자 집합을 본다(access_token_problem). 바꾼 바인드 주소는 웹 '받을 주소' 칸과 같은 모양 규칙으로
# 본다(validate_hosts·host_issue — 7단계 최종 검토: 웹만 보던 규칙이라 모양이 틀린 주소가 저장되면 다음 기동에서 서버가 뜨지 못했다).
# 재시작이 필요 없는 설정(보고서 F17): 설정 키마다 반영 방식(관리 패널 전용/재시작 필요)을 적은 표(SETTING_APPLY)가 단일
# 출처다 — 저장 전후 스냅샷을 비교해(restart_plan) 바뀐 키가 전부 관리 패널 전용이면 PUT /api/config가 재시작하지 않는다.
# 표에 없는 키는 안전하게 재시작 필요로 본다. 프로필 불러오기(routes/character.py, F16)도 같은 계획을 쓴다.
# EN: Validation helpers for the config routes — saved-vs-current GPU layout, per-emotion TTS
#     reference audio (wav length/language/text), API-mode settings and numeric settings (type/range, with
#     unchanged stored values only warned about). Called from routes/config.py; config load/save itself lives in
#     server_config and db_service. api_base_url_problem (shared with the connection test) keeps preset keys on
#     their own host and plain http on this PC/LAN. Also maps the ALLOW_REMOTE toggle onto both bind hosts, checks the shape of
#     changed bind hosts (same rule as the web's listening-address fields) and validates access-token writes. SETTING_APPLY classifies every setting as panel-only or restart-required and
#     restart_plan() turns a before/after snapshot pair into the restart decision (unknown keys restart).
# ──────────────────────────────────────────────────────────────────────────────
import functools
import ipaddress
import json
import logging
import math
import os
import re
import sqlite3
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
    """감정별 목소리 파일 한 건의 문제 — "'기쁨' 목소리 파일: 사유"(스펙 2026-10-13 control-panel-ui §6 — 예전 "참조 음성[happy]: 사유"는 감정 키와
    버튼이 아닌 대괄호를 보였다). 감정 이름(tts_client.EMOTION_LABELS — 모르는 키는 그대로)과 사유는 중첩 템플릿이라 받는 쪽이 번역한다. 감정
    키는 글에 넣지 않고 셋째 인자로만 싣는다 — 웹 ref_audio.js가 tpl(REF_MSG_TPL)로 이 문구를 알아보고 args[2]로 줄을 찾아 args[1](사유)을 그
    줄 옆에 단다. 사유에는 기술 원문(형식 이름·전체 경로)을 넣지 않는다 — 파일 이름과 할 일만."""
    from Core.speech.tts_client import EMOTION_LABELS   # 함수 안 import — tts_client는 requests를 끌어온다(관리 앱 기동 경로를 가볍게)
    label = UiText(EMOTION_LABELS[key]) if key in EMOTION_LABELS else str(key)
    return ui_fields("msg", "'{0}' 목소리 파일: {1}", label, reason, key)


def validate_ref_audio(overrides) -> tuple[list[dict], list[dict]]:
    """감정별 참조 음성 덮어쓰기 검증 → (errors, warnings). 각 원소는 ui_fields("msg", …) 딕셔너리.

    errors가 하나라도 있으면 호출부는 저장을 거부한다(400). warnings는 저장은 하되
    사용자에게 알린다. 감정별 메시지는 전부 "'감정 이름' 목소리 파일: 사유" 형식(_ref_msg) — UI가 msg_i18n의 감정 키(args[2])로
    행을 찾아 옆에 표시한다. 사유는 쉬운 말과 할 일(파일 이름만 — 전체 경로·형식 이름은 넣지 않는다).
    """
    errors, warnings = [], []
    if isinstance(overrides, str):          # DB 저장 형태(JSON 문자열)도 받는다 — _apply와 동일
        try:
            overrides = json.loads(overrides) if overrides.strip() else {}
        except ValueError:
            return [ui_fields("msg", "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 "
                                     "누르세요")], []
    if not isinstance(overrides, dict):
        return [ui_fields("msg", "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 "
                                 "누르세요")], []
    for key, item in overrides.items():
        if key not in server_config.TTS_EMOTION_KEYS:
            # 웹은 서버가 준 감정 줄만 보낸다 — 모르는 감정은 옛 페이지(서버가 바뀐 뒤 새로 읽지 않음)에서 온다
            errors.append(_ref_msg(key, ui_text("알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 고르세요")))
            continue
        if not isinstance(item, dict):
            errors.append(_ref_msg(key, ui_text("저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요")))
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(_ref_msg(key, ui_text("고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요")))
        path = str(item.get("path") or "")
        if not path:
            errors.append(_ref_msg(key, ui_text("파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요")))
            continue
        if not os.path.isfile(path):
            errors.append(_ref_msg(key, ui_text("파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요",
                                                os.path.basename(path))))
            continue
        if not path.lower().endswith(".wav"):
            errors.append(_ref_msg(key, ui_text("wav 파일이 아닙니다({0}) — wav 파일을 고르세요", os.path.basename(path))))
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(_ref_msg(key, ui_text("파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
                                                os.path.basename(path))))
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(_ref_msg(key, ui_text("길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다",
                                                  f"{duration:.1f}", f"{REF_AUDIO_MIN_SEC:.0f}",
                                                  f"{REF_AUDIO_MAX_SEC:.0f}")))
        if not str(item.get("text") or "").strip():
            warnings.append(_ref_msg(key, ui_text("'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 "
                                                  "더 자연스럽습니다")))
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
        errors.append(ui_fields("msg", "API 설정: 모델이 비어 있습니다 — [연결 확인]을 누른 뒤 모델을 고르세요"))
    return errors


# ── API 키 칸 (PUT /api/config — 스펙 2026-10-13 control-panel-ui §5-2) ──────────────────────────
# 웹 [설정 적용]이 다른 설정과 함께 보내는 API 키(키 칸에 넣고 아직 저장하지 않은 키). 설정 스냅샷의 키가 아니라 data/secrets.json에만
# 저장된다 — routes/config.py가 data에서 꺼내 secrets.set_api_key로 쓴다(DB·스냅샷·로그·응답에 싣지 않는다, 응답은 힌트만). 메인 서버가
# 요청마다 secrets.json에서 읽으므로 바꿔도 재시작이 필요 없다 — GET /api/config의 panel_only_keys에 함께 실어 웹이 [설정 적용] 둘째 줄
# ("재시작 없음")과 다시 시작 확인을 미리 안다. 설정 키가 아니라 SETTING_APPLY에는 넣지 않는다.
API_KEY_FIELD = "API_KEY"


def api_key_issue(value):
    """API 키 칸 값의 문제 종류 — "space"(글이 아니거나 빈칸·줄바꿈·제어 문자가 든 키 — secrets.set_api_key와 같은 규칙), "chars"(한글이나
    보이지 않는 글자처럼 키에 없는 글자 — ASCII 밖이거나 인쇄되지 않는 글자, 예: 폭 없는 빈칸 U+200B. 서비스 키는 모두 ASCII이고, 그 밖의 글자는
    요청 머리글에 실을 수 없거나 키를 다르게 만든다) 또는 None(문제없음·비었음 — 저장할 키가 없다). 저장(api_key_problem)과 연결 확인
    (routes/llm_api.py — error_code key_format·key_chars)이 같은 규칙을 쓴다."""
    if value is None or (isinstance(value, str) and not value.strip()):
        return None
    text = value.strip() if isinstance(value, str) else ""
    if not text or any(ch.isspace() or ord(ch) < 32 or ch == "\x7f" for ch in text):
        return "space"
    if not (text.isascii() and text.isprintable()):
        return "chars"
    return None


def api_key_problem(value):
    """API 키 칸 값의 문제 문구(ui_fields("msg", …)) 또는 None. 없거나 비었으면 None(저장할 키가 없다 — 지우기는 [삭제]).
    빈칸·줄바꿈·제어 문자(그런 키는 요청 머리글에 실을 수 없고 requests가 오류 문장에 키를 되비춘다)나 키에 없는 글자(한글·보이지 않는 글자 —
    api_key_issue)가 들어 있으면 문제다. 연결 확인(routes/llm_api.py)도 넣은 키를 같은 규칙(api_key_issue)으로 먼저 본다."""
    issue = api_key_issue(value)
    if issue == "space":
        return ui_fields("msg", "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요")
    if issue == "chars":
        return ui_fields("msg", "API 설정: API 키에 한글이나 보이지 않는 글자처럼 키에 없는 글자가 들어 있습니다 — 서비스 화면에서 키를 다시 "
                                "복사해 붙여 넣으세요")
    return None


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
    "OBSERVE_API_CALLS_PER_HOUR": NumberRule(True, 0, None, ui_text("시간당 리얼톡 호출 상한(0=무제한)")),
    "API_DAILY_TOKEN_BUDGET": NumberRule(True, 0, None, ui_text("하루 토큰 예산(0=무제한)")),
    # TTS 말 속도(보고서 F24) — server_config.TTS_SPEED_MIN~MAX와 같다(웹 TTS 탭 슬라이더는 W3)
    "TTS_SPEED": NumberRule(False, server_config.TTS_SPEED_MIN, server_config.TTS_SPEED_MAX, ui_text("말 속도")),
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


# ── 재시작이 필요 없는 설정 (보고서 F17) ──────────────────────────────────────
APPLY_PANEL = "panel"        # 관리 패널(이 프로세스)만 읽는 값 — 저장하면 바로 반영되고 메인 서버를 다시 띄울 필요가 없다
APPLY_RESTART = "restart"    # 메인 서버·자식 프로세스(llama-server·TTS·ASR)가 기동 때 읽는 값 — 재시작해야 반영된다

# 설정 키(server_config.snapshot()의 키 전부) → 반영 방식. 단일 출처다 — 새 설정을 넣으면 테스트가 여기 분류를 요구한다
# (tests/manager/test_config_restart_keys). 관리 패널 전용은 메인 서버·자식 프로세스 어디서도 읽지 않는 값만이다:
# 단가(사용량 카드 금액 — routes/usage), 컨셉 생성 재료(concept_gen), 저장 시점 GPU 목록(GET /api/config의 gpu_valid).
SETTING_APPLY = {
    # 포트·바인드 — 자식 프로세스 기동 인자와 메인·음성 파일 서버 주소
    "LLAMA_HOST": APPLY_RESTART, "LLAMA_PORT": APPLY_RESTART, "TTS_HOST": APPLY_RESTART, "TTS_PORT": APPLY_RESTART,
    "AUDIO_SERVER_HOST": APPLY_RESTART, "AUDIO_SERVER_PORT": APPLY_RESTART,
    "MAIN_SERVER_HOST": APPLY_RESTART, "MAIN_SERVER_PORT": APPLY_RESTART,
    # 대화 모델·로드 옵션 — llama-server 인자
    "LOCATION": APPLY_RESTART, "LOCATION_MODEL": APPLY_RESTART, "MMPROJ_PATH": APPLY_RESTART,
    "LORA_PATH": APPLY_RESTART, "MTP_PATH": APPLY_RESTART, "MTP_ENABLED": APPLY_RESTART, "SWA_FULL": APPLY_RESTART,
    "BACKEND": APPLY_RESTART, "SPLIT_MODE": APPLY_RESTART, "CACHE_QUANT": APPLY_RESTART,
    "GPU_INDEX": APPLY_RESTART, "GPU_SPLIT": APPLY_RESTART, "GPU_LAYERS": APPLY_RESTART,
    "GPU_DEVICES": APPLY_PANEL,              # 구성 변경 감지용 기록 — 관리 패널의 gpu_valid 판정만 읽는다
    "CPU_THREADS": APPLY_RESTART, "CONTEXT": APPLY_RESTART,
    # 생성 파라미터 — 메인 서버가 요청마다 싣는 값(기동 때 읽음)
    "LLM_TEMPERATURE": APPLY_RESTART, "LLM_TOP_K": APPLY_RESTART, "LLM_TOP_P": APPLY_RESTART,
    "LLM_MIN_P": APPLY_RESTART, "LLM_REPETITION_PENALTY": APPLY_RESTART,
    "LLM_PRESENCE_PENALTY": APPLY_RESTART, "LLM_FREQUENCY_PENALTY": APPLY_RESTART,
    # 캐릭터·사용자 — 프롬프트(메인 서버)
    "CHARACTER_NAME": APPLY_RESTART, "CHARACTER_CONCEPT": APPLY_RESTART,
    "USER_NAME": APPLY_RESTART, "USER_GENDER": APPLY_RESTART, "USER_BIRTH": APPLY_RESTART,
    "CHARACTER_PROFILE": APPLY_PANEL,        # 컨셉 생성 재료 — 관리 패널의 컨셉 생성만 읽는다
    "MEMORY_ENABLE": APPLY_RESTART, "CHAT_WEB_TOOLS": APPLY_RESTART,
    # API 모드
    "LLM_PROVIDER_MODE": APPLY_RESTART, "API_PRESET": APPLY_RESTART, "API_BASE_URL": APPLY_RESTART,
    "API_MODEL": APPLY_RESTART, "API_CONTEXT_TOKENS": APPLY_RESTART,
    "API_PRICE_INPUT": APPLY_PANEL, "API_PRICE_OUTPUT": APPLY_PANEL, "API_PRICE_CACHE": APPLY_PANEL,   # 사용량 카드 금액만
    "API_DAILY_TOKEN_BUDGET": APPLY_RESTART,  # 관찰 비용 가드(메인 서버)
    # 화면 관찰
    "OBSERVE_API_CALLS_PER_HOUR": APPLY_RESTART, "OBSERVE_HASH_THRESHOLD": APPLY_RESTART,
    "OBSERVE_TEMPERATURE": APPLY_RESTART, "OBSERVE_SPEAK_COOLDOWN_SEC": APPLY_RESTART,
    "OBSERVE_SPEAK_MAX_PER_HOUR": APPLY_RESTART, "OBSERVE_DYNAMIC_PASS_COUNT": APPLY_RESTART,
    "OBSERVE_DYNAMIC_COOLDOWN_SEC": APPLY_RESTART,
    # 감정 분석·TTS·음성인식 — 메인 서버와 TTS·ASR 자식 프로세스
    "FILTER_USE_GPU": APPLY_RESTART, "FILTER_GPU_INDEX": APPLY_RESTART,
    "TTS_MODE": APPLY_RESTART, "TTS_LANGUAGE": APPLY_RESTART, "TTS_GPU_INDEX": APPLY_RESTART,
    "TTS_REF_AUDIO_OVERRIDES": APPLY_RESTART,
    "TTS_SPEED": APPLY_RESTART,              # 메인 서버가 합성 뒤 후처리할 때 읽는다(기동 때)
    "ASR_ENABLED": APPLY_RESTART, "ASR_MODEL": APPLY_RESTART, "ASR_GPU_INDEX": APPLY_RESTART, "ASR_PORT": APPLY_RESTART,
}
# 관리 패널 전용 키 — GET /api/config의 panel_only_keys로 웹에 준다(W3: [설정 적용] 부제·확인창이 재시작 여부를 미리 안다).
PANEL_ONLY_KEYS = frozenset(key for key, how in SETTING_APPLY.items() if how == APPLY_PANEL)


def needs_restart(key: str) -> bool:
    """이 설정이 바뀌면 메인 서버를 다시 띄워야 하는가 — 표에 없는 키는 안전하게 참(재시작)."""
    return SETTING_APPLY.get(key, APPLY_RESTART) != APPLY_PANEL


def _same_setting(a, b) -> bool:
    """설정 값 두 개가 같은가 — 둘 다 숫자면 수로(0.8 == "0.8", 40 == 40.0), 불리언은 형까지(False ≠ 0), 나머지는 ==."""
    if isinstance(a, bool) or isinstance(b, bool):
        return type(a) is type(b) and a == b
    na, nb = _as_number(a), _as_number(b)
    if na is not None and nb is not None:
        return math.isclose(na, nb, rel_tol=0, abs_tol=1e-9)
    return a == b


def changed_settings(before: dict, after: dict) -> list[str]:
    """두 설정 스냅샷 사이에 값이 달라진 키(이름 순). 한쪽에만 있는 키도 바뀐 것으로 본다."""
    keys = set(before) | set(after)
    return sorted(key for key in keys if not _same_setting(before.get(key), after.get(key)))


def restart_plan(before: dict, after: dict, *, restart_if_unchanged: bool = False, running: dict | None = None) -> dict:
    """저장 전후 스냅샷 → {"restart_required", "restart_keys", "changed_keys"}.

    changed_keys는 이번 저장으로 바뀐 키 전부(before → after). restart_keys는 재시작이 필요한 키(이름 순)인데, 메인 서버가 떠
    있으면(running = 그 서버를 띄울 때의 설정 스냅샷, Supervisor.launch_settings) 떠 있는 서버와 after를 비교한다 — 프로필을
    불러오고 재시작을 미룬 변경처럼 저장은 됐지만 아직 서버에 반영되지 않은 키도 잡는다(검토 S8 #5). running이 없으면 이번에
    바뀐 키 중에서 고른다. 재시작은 restart_keys가 있을 때 — 남은 차이가 전부 관리 패널 전용이면 필요 없다. 이번 저장으로 바뀐
    키가 하나도 없을 때는 restart_if_unchanged를 따른다: [설정 적용](PUT /api/config)은 참 — 웹 확인창이 이미 재시작을 물었고
    예전 동작이 "저장하면 재시작"이었다(기본 동작 불변). 프로필 불러오기처럼 덮어쓸 것이 없으면 다시 띄울 이유가 없는 쪽은 거짓."""
    changed = changed_settings(before, after)
    pending = changed if running is None else changed_settings(running, after)
    restart_keys = [key for key in pending if needs_restart(key)]
    required = bool(restart_keys) or (restart_if_unchanged and not changed)
    return {"restart_required": required, "restart_keys": restart_keys, "changed_keys": changed}


def running_settings(supervisor) -> dict | None:
    """메인 서버가 떠 있으면 그 서버를 띄울 때의 설정 스냅샷(Supervisor.launch_settings), 아니면 None — restart_plan의 running.
    설정 저장(routes/config.py)·프로필 불러오기(routes/character.py)가 같이 쓴다."""
    if not supervisor.procs["main"].alive:
        return None
    getter = getattr(supervisor, "launch_settings", None)
    return getter() if callable(getter) else None


# ── 서버 설정 기본값(스펙 2026-10-13 control-panel-ui §7 숨긴 값 알림) ─────────────────────────────
# 출처는 서버 설정 스키마(Core/db/sql_schema.EXPECTED_SCHEMA의 serverSettings DDL DEFAULT) — '서버 설정 처음으로'
# (DatabaseManager.reset_settings: 행을 지우고 (id)만 다시 넣는다)가 만드는 값과 같다. GET /api/config가 읽기 전용으로 싣는다.
# 그래픽카드 구성에 따라 정해지는 키(DEFAULTS_IGNORE)는 기본값과 비교해도 뜻이 없다 — 웹은 [설정 적용] 때마다 이 PC의 카드
# 목록에서 이 값들을 다시 만들어 저장하므로(웹 tabs/llm/gpu.js collectGpuSettings·tabs/ttsfilter/aux_gpu.js collectAuxGpu)
# 그대로 비교하면 늘 '바뀐 값'으로 보인다.
DEFAULTS_IGNORE = ("GPU_DEVICES", "GPU_INDEX", "GPU_SPLIT", "TTS_GPU_INDEX", "FILTER_GPU_INDEX", "ASR_GPU_INDEX")


def setting_defaults() -> dict:
    """설정 키 → 기본값. 빈 메모리 DB에 serverSettings 표를 DDL 그대로 만들고 (id)만 넣어 DDL DEFAULT를 읽는다
    (reset_settings와 같은 원리). DDL 기본값이 없는 칸(캐릭터 이름·컨셉 — DB 칸이 NULL이면 코드 기본값(히요리)을 쓰고, 저장된 빈 문자열은 그대로 둔다)은 싣지 않는다. 켜기·끄기 칸은
    bool, JSON 칸은 객체·목록, 나머지는 SQLite 값 그대로(INTEGER는 int, REAL은 float, TEXT는 str). 웹은 저장 판정(_same_setting)과
    같이 숫자를 수로 비교해야 한다 — 샘플링 값은 "0.8" 글자로 저장돼 있을 수 있다."""
    from Core.db.sql_schema import EXPECTED_SCHEMA   # 함수 안 import — db_service와 같은 규칙(관리 앱 기동 경로를 가볍게)
    columns = EXPECTED_SCHEMA["serverSettings"]["columns"]
    conn = sqlite3.connect(":memory:")
    try:
        conn.row_factory = sqlite3.Row
        conn.execute("CREATE TABLE serverSettings (" + ", ".join(f"{name} {ddl}" for name, ddl in columns.items()) + ")")
        conn.execute("INSERT INTO serverSettings (id) VALUES (1)")
        row = conn.execute("SELECT * FROM serverSettings WHERE id = 1").fetchone()
    finally:
        conn.close()
    current = server_config.snapshot()
    out = {}
    for column in row.keys():
        key = server_config.DB_TO_APPLY.get(column)
        if key is None or key not in SETTING_APPLY or row[column] is None:
            continue
        out[key] = _default_value(current.get(key), row[column])
    return out


def _default_value(sample, raw):
    """DDL 기본값(raw — SQLite가 준 int·float·str)을 화면 판정용 값으로. 형은 지금 스냅샷 값(sample)에서 늘 같은 것만 본다 —
    켜기·끄기 칸(늘 bool)과 JSON 칸(늘 dict·list). 나머지는 그대로. 켜기·끄기 칸은 설정 적용과 같은 해석기
    (server_config._as_flag — 0/1·"0"/"1"·"true"/"off" 등)로 읽고, 알아볼 수 없는 글자면 지금 값과 같다고 본다(숨긴 값 알림을
    잘못 띄우지도, 표를 만들다 실패하지도 않게)."""
    if isinstance(sample, bool):
        return server_config._as_flag(raw, sample)
    if isinstance(sample, (dict, list)):
        try:
            value = json.loads(raw) if str(raw).strip() else type(sample)()
        except ValueError:
            value = type(sample)()
        return value if isinstance(value, type(sample)) else type(sample)()
    return raw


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
BIND_HOST_KEYS = ("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")   # 받을 주소(바인드) 설정 키 — 메인 서버·음성 파일 서버
ACCESS_TOKEN_MIN_CHARS = 16
ACCESS_TOKEN_MAX_CHARS = 128
# URL 쿼리(token=)에 인코딩 없이 실을 수 있는 문자만 — 헤더(Bearer)에도 그대로 들어간다.
_ACCESS_TOKEN_RE = re.compile(r"[A-Za-z0-9._~-]+")


def access_token_problem(token):
    """접속 토큰 쓰기 검증 — 길이(16~128자)·문자 집합(영문·숫자·. _ ~ -). 문제면 ui_fields("msg", …), 통과면 None.
    화면 문구는 관리 패널의 이름 '접속 코드'(용어 사전 — scripts/ui/terms.json)로 쓴다."""
    if (not isinstance(token, str) or not ACCESS_TOKEN_MIN_CHARS <= len(token) <= ACCESS_TOKEN_MAX_CHARS
            or not _ACCESS_TOKEN_RE.fullmatch(token)):
        return ui_fields("msg", "접속 코드는 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있습니다",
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
    for key in BIND_HOST_KEYS:
        if key not in data or data[key] == current.get(key):
            data[key] = host
    return None


# ── 받을 주소(바인드 주소) 모양 검사 — PUT /api/config 전처리(7단계 최종 검토) ─────────────────────────────────
# 웹 '기기 연결' 탭 '받을 주소' 카드(tabs/devices/remote.js hostProblem)와 같은 규칙 — 정적 테스트가 대조한다(하나를 고치면 다른 쪽도). 웹만
# 보던 규칙이라 저장하는 동안 고친 칸이 웹 검사를 비켜 가면 모양이 틀린 주소('bad host!')가 그대로 저장돼 다음 기동에서 서버가 뜨지 못했다.
# 웹 규칙처럼 바꾼 값만 본다(저장돼 있던 값을 그대로 다시 보낸 경우는 막지 않는다 — 무관한 설정 저장까지 막지 않게).
# 정규식은 웹과 같은 뜻 — 파이썬 \d는 전각 숫자까지 받으므로 [0-9]로 쓴다(JS \d는 ASCII뿐), 끝은 fullmatch로 본다(JS $와 같게)
_HOST_IPV6_RE = re.compile(r"[0-9A-Fa-f:.]+(?:%[0-9A-Za-z]+)?")
_HOST_DIGITS_RE = re.compile(r"[0-9.]+")
_HOST_OCTET_RE = re.compile(r"[0-9]{1,3}")
_HOST_LABEL_RE = re.compile(r"[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?")
_HOST_MAX_CHARS = 253


def host_issue(value):
    """받을 주소 값 하나의 문제 종류 — 웹 hostProblem과 같은 규칙: "empty"(비었음 — 서버가 어느 주소로 뜰지 알 수 없다), "ipv6"(쌍점이 든 값이
    IPv6 모양이 아니다 — 마디 셋 이상, 16진수·쌍점·점과 영역 표기 %n), "ipv4"(숫자와 점뿐인데 점 네 마디 0~255가 아니다), "name"(그 밖 — 영문·숫자·-
    마디(63자까지)를 .으로 이은 컴퓨터 이름(253자까지)이 아니다, 글이 아닌 값도) 또는 None(문제없음). 앞뒤 빈칸은 떼고 보고, 대괄호([…])는 IPv6
    에서만 뗀다."""
    if value is None:
        return "empty"
    if not isinstance(value, str):
        return "name"
    v = value.strip()
    if not v:
        return "empty"
    inner = v[1:-1] if v.startswith("[") and v.endswith("]") else v
    if ":" in inner:
        return None if len(inner.split(":")) >= 3 and _HOST_IPV6_RE.fullmatch(inner) else "ipv6"
    if _HOST_DIGITS_RE.fullmatch(v):
        parts = v.split(".")
        ok = len(parts) == 4 and all(_HOST_OCTET_RE.fullmatch(p) and int(p) <= 255 for p in parts)
        return None if ok else "ipv4"
    ok = len(v) <= _HOST_MAX_CHARS and all(_HOST_LABEL_RE.fullmatch(p) for p in v.split("."))
    return None if ok else "name"


def host_problem(value):
    """받을 주소 값의 문제 문구(ui_fields("msg", …)) 또는 None — 쉬운 말과 고치는 곳(기본 화면 사이드바 알림에도 보인다 — "설정을 저장하지
    못했습니다: …"). 받은 값은 앞부분만 싣는다(_shown)."""
    issue = host_issue(value)
    if issue is None:
        return None
    if issue == "empty":
        return ui_fields("msg", "받을 주소가 비어 있습니다 — '고급 설정 보기'를 켜고 기기 연결 탭의 '받을 주소' 카드에서 IP 주소나 컴퓨터 "
                                "이름을 넣으세요")
    return ui_fields("msg", "받을 주소 '{0}'은(는) IP 주소나 컴퓨터 이름이 아닙니다 — '고급 설정 보기'를 켜고 기기 연결 탭의 '받을 주소' "
                            "카드에서 고치세요", _shown(value))


def validate_hosts(data: dict, current: dict) -> list[dict]:
    """PUT /api/config의 받을 주소(BIND_HOST_KEYS) 검사 → 문제 목록(ui_fields("msg", …) — 하나라도 있으면 호출부가 400, 전역·DB 불변).
    요청에 든 키 가운데 바꾼 값(앞뒤 빈칸을 뗀 글이 지금 값과 다름)만 본다 — 저장돼 있던 값을 그대로 다시 보낸 경우는 막지 않는다(웹 규칙과 같다).
    통과한 바꾼 값은 앞뒤 빈칸을 뗀 글로 data에 되돌려 둔다(웹은 늘 뗀 글을 보낸다). apply_allow_remote 뒤에 부른다 — 토글이 채운 주소도 본다."""
    errors: list[dict] = []
    for key in BIND_HOST_KEYS:
        if key not in data:
            continue
        value = data[key]
        before = current.get(key)
        if isinstance(value, str) and isinstance(before, str) and value.strip() == before.strip():
            continue
        problem = host_problem(value)
        if problem:
            errors.append(problem)
        else:
            data[key] = value.strip()
    return errors
