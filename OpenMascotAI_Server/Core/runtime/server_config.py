# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/server_config.py
# 서버 전역 설정 관리 모듈
# 설정의 단일 출처는 SQLite(serverSettings 테이블, id=1 단일 행)다.
# import 시 1회 DB에서 로드해 각 클래스(LLM, TTS 등)에 매핑한다.
#
# 순환 import 금지: 이 모듈은 Core.db.sql/Core.db.sql_schema를 import하지 않는다
# (그쪽이 이 모듈을 의존한다). DB 읽기는 아래 _load_from_db()의 raw sqlite3.
#
# 쓰는 곳: 서버 코드 거의 전부가 `server_config.LLM.CONTEXT`처럼 클래스 속성으로 읽는다.
# 값을 바꾸는 곳: 기동 시 import(모듈 말미 reload()), 설정 저장(PUT /api/config: snapshot()에 머지 → _apply
# → db_service.save_command로 DB upsert), config.json 이관 훅(manager/app.py, 같은 순서), DB 복원/초기화 뒤 reload().
# snapshot()은 GET /api/config 응답·부분 머지 밑판이며 _apply(snapshot())은 전역을 바꾸지 않아야 한다.
# import 때 Core/llm/default_concept.txt를 읽어 새 설치의 캐릭터 기본값(히요리)으로 쓴다.
# 캐릭터 이름·컨셉은 DB 칸이 NULL이면 기본값을 쓰고, 저장된 빈 문자열('')은 그대로 둔다.
# EN: Global server settings as class attributes (PORTS/LLM/API/TTS/EMOTION/FILTER/ASR/SPEAKER), loaded
#     once at import from the SQLite serverSettings row via raw sqlite3 (no Core.db import — that
#     package depends on this one). DB_TO_APPLY is the column→key contract. Writers: _apply() from the
#     config route / migration hook (then save_command persists), and reload() after DB restore/reset.
#     Reads Core/llm/default_concept.txt at import as the new-install character default; for character
#     name/concept a NULL column means "use the default" while a saved '' is kept.
# ──────────────────────────────────────────────────────────────────────────────
import os
import json
import logging
import math
import sqlite3

# CUDA 백엔드 스펙(2026-09-07): BACKEND/SPLIT_MODE 정규화 순수 함수.
# gpu_config는 별도 import가 없는 순수 함수 모듈이라 순환 import가 생기지 않는다.
from Core.LlamaCpp import gpu_config as _gpu_config
# 프리셋 목록은 providers/presets.py 표에서 파생(단일 출처). presets는 의존이 없어 순환이 생기지 않는다.
from Core.llm.providers.presets import ORDER as API_PRESETS

logger = logging.getLogger("system.server_config")

# (deprecated) 구버전 설정 파일 경로 — 설정은 더 이상 config.json에서 읽지 않는다.
# 기존 사용자 1회 이관 훅(관리 서버 기동 시, Core/manager/app.py)만 참조한다.
DEFAULT_CFG = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "config.json")
)

# 모델 다운로드 경로 (프로젝트 루트/Models)
DOWNLOAD_DIR = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "Models")
)

# 런타임 코어파일 경로 (프로젝트 루트/Lib)
# llama.cpp 프리빌드, GptSoVits 엔진, 감정 ONNX가 모여 있다. LLM GGUF는 Models/ 유지.
LIB_DIR = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "Lib")
)

# DB 파일 경로 (프로젝트 루트/data — 폴더는 첫 연결 시 자동 생성, gitignore 대상)
DB_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "data", "lucia.db")
)

# 새 설치의 기본 캐릭터(스펙 2026-12-02 release-1.0.0 §3-0) — DB에 값이 없을 때(DB·행 없음, 칸 NULL)만 쓰는 코드 기본값.
# 저장된 값(빈 문자열 포함)은 그대로다. 설명 글은 파이썬 문자열이 아니라 Core/llm/default_concept.txt(UTF-8)에 둔다.
DEFAULT_CHARACTER_NAME = "히요리"   # loc-ignore — 캐릭터 이름 설정값(사용자 데이터, 번역하지 않는다)
DEFAULT_CONCEPT_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "llm", "default_concept.txt")
)


def _read_default_concept(path: str = DEFAULT_CONCEPT_PATH) -> str:
    """기본 캐릭터 설명 글(앞뒤 공백 제거) — 파일이 없거나 못 읽으면 "".

    모듈 import 때 불리므로 어떤 예외도 올리지 않는다(서버·관리 패널 기동을 막지 않는다 — reload()와 같은 규칙).
    """
    try:
        with open(path, "r", encoding="utf-8-sig") as f:   # BOM이 붙어 다시 저장돼도 U+FEFF가 프롬프트에 안 섞이게
            return f.read().strip()
    except Exception as e:   # 없음·권한·인코딩 오류 모두 같은 처리
        logger.warning("기본 캐릭터 설명 파일을 읽지 못했습니다(%s): %s", path, e)   # loc-ignore — 로그
        return ""


DEFAULT_CHARACTER_CONCEPT = _read_default_concept()

class PORTS:
    """서버 포트 및 호스트 설정"""
    LLAMA_HOST = "127.0.0.1"
    LLAMA_PORT = 3982
    TTS_HOST = "127.0.0.1"
    TTS_PORT = 4595
    # 오디오/메인 서버의 새 설치 기본 바인딩은 127.0.0.1 — 이 컴퓨터의 클라이언트만 받는다(보안 S2 2단계, 계획 G4).
    # 예전 기본값(0.0.0.0)으로 저장된 기존 DB 행은 그대로 읽힌다. 다른 기기 접속은 관리 패널의 접속 허용(ALLOW_REMOTE)이
    # 두 값을 0.0.0.0으로 바꾸고, 그때는 선택형 접속 토큰(Core/runtime/access_guard)으로 막을 수 있다.
    # (오디오 파일 URL은 클라이언트가 접속한 호스트 기준으로 발급된다 — audio_store.store_wav)
    AUDIO_SERVER_HOST = "127.0.0.1"
    AUDIO_SERVER_PORT = 3546
    MAIN_SERVER_HOST = "127.0.0.1"
    MAIN_SERVER_PORT = 3545
    # ASR(음성인식) 상시 인스턴스는 내부(로컬) 전용이라 HOST는 DB 미노출 고정값.
    # LLAMA_PORT(3982) 인접 포트.
    ASR_HOST = "127.0.0.1"
    ASR_PORT = 3983

class LLM:
    """LLM (Large Language Model) 관련 설정"""
    LOCATION: str = ""          # 모델 폴더 경로
    LOCATION_MODEL: str = ""    # 모델 파일/폴더명
    MMPROJ_PATH: str = ""       # vision projector(mmproj) GGUF 경로 (비어있으면 텍스트 전용)
    LORA_PATH: str = ""         # 런타임 LoRA GGUF 경로 (비어있으면 베이스만 로드)
    # 순정 모드(STOCK_MODE)는 2026-09-02 제거 — LoRA 제외는 LORA_PATH가 빈 것으로 표현한다.
    MTP_PATH: str = ""          # MTP draft GGUF 경로 (비어있으면 베이스 통합형으로 간주)
    MTP_ENABLED: bool = False   # MTP(--spec-type draft-mtp) 사용 여부
    SWA_FULL: bool = False      # --swa-full: SWA 레이어 KV 전체 보존(고정비↓, VRAM↑) — 기본 꺼짐

    # 모델 로드 옵션
    BACKEND: str = "auto"       # llama-server 실행 백엔드: auto / vulkan / cuda (스펙 2026-09-07)
    SPLIT_MODE: str = "layer"   # 다중 GPU 분할: layer / tensor(텐서 병렬, CUDA + 2장 이상에서만 유효; 옛 row는 tensor로 읽는다)
    CACHE_QUANT = ""            # KV 캐시 타입 (f16 / q8_0 / q4_0)
    GPU_INDEX = "0"             # 사용할 GPU 인덱스 (콤마로 구분)
    GPU_SPLIT = ""              # gpu_id 위치별 레이어 분배 비율(%) (콤마로 구분, 장치 수에 따라 5개를 넘을 수 있음)
    GPU_LAYERS = -1              # GPU에 오프로드할 레이어 수 (-1 = 전체)
    GPU_DEVICES: list = []      # 저장 시점의 GPU 목록 (구성 변경 감지용) — DB에는 JSON 문자열
    
    # 생성 파라미터 (Generation Config)
    TEMPERATURE = "0.8"
    TOP_K = "40"
    TOP_P = "0.9"
    MIN_P = "0.05"
    REPETITION_PENALTY = "1.05"
    PRESENCE_PENALTY = "0.0"
    FREQUENCY_PENALTY = "0.0"
    
    # 시스템 리소스
    CPU_THREADS = 1             # CPU 스레드 수
    # 슬롯당 컨텍스트 길이(cache_size). llama-server의 -c는 여기에 슬롯 수를 곱한 값이다
    # (Core/LlamaCpp/server_args.llm_total_context). 자비스 도구 카탈로그가 프롬프트에서
    # 8천 토큰 넘게 먹기 때문에 10,240 → 12,288(2026-08-27, 스펙 부록 C.7) → 13,312(2026-09-11,
    # 루틴 스펙 §6: 히스토리 예산 3,000토큰 가드 유지)로 올렸다. DDL DEFAULT
    # (sql_schema.serverSettings.context_length)·웹 UI llm.js의 def와 같아야 한다 —
    # 기존 사용자의 저장값은 sql_schema.VALUE_MIGRATIONS가 단계별로 상향한다.
    CONTEXT = 13312

    # 프롬프트 템플릿 (DB 또는 config.json에서 로드)
    LLM_CHAT_FORMAT: str = DEFAULT_CHARACTER_CONCEPT     # 새 설치 기본 = 히요리 설명(default_concept.txt)
    LLM_CHARACTER_NAME: str = DEFAULT_CHARACTER_NAME     # 새 설치 기본 = "히요리"
    LLM_USER_NAME: str = ""
    USER_GENDER: str = ""     # 유저 성별 (프롬프트 인적 정보용, 자유 문자열)
    USER_BIRTH: str = ""      # 유저 생년월일 yyyy-MM-dd
    CHARACTER_PROFILE: dict = {}   # 컨셉 생성 재료 (gender/birth/traits/speech/relation/job/likes/dislikes/taboo/first_person)

    # 대화 기억 설정
    MEMORY_ENABLE = True   # 장기기억(사실 기억) 사용 여부
    HISTORY_BUDGET_RATIO = 0.7     # 컨텍스트 중 히스토리 토큰 예산 비율 (코드 상수, UI 미노출)
    # 항목별 사실 기억(2026-09-03 스펙 §4-1) — 코드 상수, UI 미노출
    MEMORY_EXTRACT_MAX_PAIRS = 10     # 추출 1회당 검토할 최대 대화 쌍
    MEMORY_FACT_MAX_CHARS = 120       # 사실 한 줄 최대 글자
    MEMORY_FACTS_MAX_COUNT = 80       # 사실 총 건수 상한 (넘는 add는 버린다)
    MEMORY_PROMPT_MAX_TOKENS = 1500   # 프롬프트 [기억하고 있는 사실] 블록 토큰 상한
    MEMORY_EXTRACT_MAX_TOKENS = 1024  # 추출 응답(JSON 패치) 토큰 상한
    MEMORY_BATCH_MAX_FAILURES = 3     # 같은 배치 연속 실패 상한 — 도달하면 건너뛴다
    MEMORY_USER_NOTE_MAX_CHARS = 2000   # 직접 남기는 기억 상한(글자, ≈1,000토큰) — 초과 시 저장 거부,
                                        # 블록 토큰은 히스토리 예산에서 차감(memory.fetch_chat_context)
    NOTIFY_MAX_TOKENS = 512        # 알림 반응 최대 토큰 (코드 상수, UI 미노출) — 프롬프트의 "짧게"를
                                   # 무시하고 폭주하는 사례(2026-08-28 실측: stock 모드에서 2천+ 토큰,
                                   # 동적 한도가 수천이라 수 분간 생성)를 서버에서 강제로 자른다.
    # 관찰 JSON 응답 상한(보고서 P6) — 없으면 동적 한도(수천)대로 생성한다. 512는 evidence가 길면 JSON이 잘려
    # error:json이 될 수 있어(스키마에 길이 제한 없음) 768로 둔다. API 모드는 프리셋 상한(512)이 다시 자른다.
    OBSERVE_MAX_TOKENS = 768
    OBSERVE_SPEAK_MAX_TOKENS = 256   # 관찰 발화는 한 문장 — 동적 한도(수천)를 서버에서 자른다(한 문장 평문·<pass> 센티널, 넉넉히)
    OBSERVE_LOOKUP_MAX_TOKENS = 128   # 관찰 lookup 요약은 한 문장(스펙 2026-09-08 observe-lookup §3-2)

    # 화면 관찰(Observe) 설정
    OBSERVE_HASH_THRESHOLD = 10      # dHash 해밍 거리 임계값 (64비트 중, 미만이면 프레임 폐기)
    OBSERVE_TEMPERATURE = 0.3        # 관찰 호출 샘플링 온도 (낮게 유지해 화면에 없는 디테일 작화 억제)
    # 자비스 턴(도구를 싣는 자비스 모드 호출) 샘플링 온도 — None이면 llama-server 기동값(관리 UI 온도)을 그대로 쓴다. 코드 상수(UI 미노출).
    # 일반 채팅(자비스 OFF의 웹 도구 턴 포함)·관찰 발화 온도는 바꾸지 않는다. 묶음 S12 프로브(LoRA 켬)에서 0.4는 1.0 대비 나아진 점이
    # 없었지만, 묶음 S13(조정자 결정 G33)에서 도구 턴만 0.7로 낮춘다 — 도구 이름·인자 고르기는 낮은 온도가 맞다(학습 데이터의 도구
    # 호출은 정답이 하나다). 끄려면 None. API 모드에서 샘플링을 거부하는 어댑터(Anthropic·Responses)는 보내지 않는다.
    JARVIS_TEMPERATURE = 0.7
    # 허위 완료 가드 강제 재시도(tool_choice=required)의 생성 상한(토큰, G44) — required에서 모델이 도구를 안 부르면 끝내지 못하고
    # 컨텍스트 한도까지 같은 말을 되풀이했다(실서버 실측 4건, 585~4,188토큰·12~80초). 툴콜 JSON 하나가 넉넉히 드는 값. None이면 상한 없음.
    # 코드 상수(UI 미노출).
    JARVIS_FORCED_RETRY_MAX_TOKENS = 160
    # 생각 모드(use_think → enable_thinking)의 강제 재시도 — 생각 토큰이 같은 응답 한도를 써서 160 안에 툴콜까지 못 간다(G45). 생각 예산
    # (토큰)을 정하면 상한은 160 + 예산, None이면 스트리밍 생각 모드에서는 상한을 풀고 같은 문장 반복 감지·툴콜 전 미방출(RetryBuffer)에
    # 맡긴다(비스트리밍은 아래 기본 생각 예산, G46).
    JARVIS_FORCED_RETRY_THINK_BUDGET = None
    # 비스트리밍(STREAM_CHAT=False) 생각 모드에서 생각 예산이 없을 때의 기본 생각 예산(G46) — 비스트리밍에는 반복 감지·RetryBuffer가 없어
    # 상한을 풀면 한도 없이 길어질 수 있다. 상한은 160 + 1,024 = 1,184. 스트리밍은 G45 그대로(예산이 없으면 상한 해제).
    JARVIS_FORCED_RETRY_THINK_FALLBACK = 1024
    # 자비스 히스토리 뷰의 대화 쌍 수 상한(묶음 S12) — 도구가 적은 클라(안경 38개)는 토큰 예산만으로는 PC(94개)보다 두 배 넘게 긴
    # 기록을 보게 된다(학습 데이터는 이전 교환 최대 2개). 넘칠 때만 상한의 75%(VIEW_CHUNK_RATIO)로 한 번에 줄여 시작점을 고정한다.
    # None이면 상한 없음(토큰 예산만). 코드 상수(UI 미노출).
    JARVIS_HISTORY_MAX_PAIRS = 16
    # 관찰 발화 예산·동적 창 게이트 (스펙 2026-09-02 §4-1). 0 이하는 _apply가 기본값으로 되돌린다.
    OBSERVE_SPEAK_COOLDOWN_SEC = 180     # 발화 후 이 시간 동안은 LLM을 부르지 않는다
    OBSERVE_SPEAK_MAX_PER_HOUR = 8       # 최근 1시간 발화 상한
    OBSERVE_DYNAMIC_PASS_COUNT = 3       # 같은 창이 이 횟수 연속 통과하면 동적 창(영상·게임)
    OBSERVE_DYNAMIC_COOLDOWN_SEC = 120   # 동적 창 통과 뒤 창 단위 쿨다운
    # 이어지는 구간 발화(스펙 2026-09-12 §3-5) — 코드 상수(UI·DB 미노출). 적극적 단계에서만 쓰인다.
    # 실측으로 보정한 뒤 필요하면 DB·웹 UI로 승격한다(스펙 §8).
    OBSERVE_CONTINUED_HASH_MIN = 20            # 이 이상 벌어진 프레임만 "화면이 크게 달라졌다"로 본다
    # 동적 창(게임·영상)은 OBSERVE_DYNAMIC_COOLDOWN_SEC(120)이 프레임 자체를 막지만, 두 값이 직렬로
    # 쌓이지는 않는다 — gate.commit도 last_ask도 같은 관찰 LLM 호출 뒤라 간격이 0.1~0.5초뿐이어서
    # 쿨다운이 풀리는 순간 이 조건도 이미 충족된다. 실효 질의 간격 ~121~133초(최종 리뷰 시뮬레이션).
    OBSERVE_CONTINUED_ASK_INTERVAL_SEC = 120   # 마지막으로 '물어본' 뒤 이만큼은 다시 묻지 않는다
    # 관찰 비용 가드(API 모드 전용, 3차 스펙 §3-1) — 최근 1시간 관찰 LLM 호출 상한. 0=무제한.
    # 음수·비수치는 기본값 20으로 되돌린다(비정상 입력이 가드를 '꺼짐'으로 열면 안 된다).
    OBSERVE_API_CALLS_PER_HOUR: int = 20

    # 채팅 스트리밍 파이프라인(스펙 2026-08-31) — 코드 상수(UI/DB 미노출) 폴백 스위치.
    # False면 기존 "전량 생성 → chat_result 1프레임" 경로로 되돌아간다.
    STREAM_CHAT = True

    # 일반 채팅(자비스 OFF) 턴에 web_search·read_webpage 도구를 실어 모델이 스스로 검색하게 할지 —
    # 기본 켜짐. 꺼지면 도구 없는 순수 대화 경로. 관리 UI '웹 검색 사용' 토글(DB chat_web_tools).
    CHAT_WEB_TOOLS: bool = True

    # LLM 프로바이더 모드(스펙 2026-09-10 llm-api-mode §3-1): local=llama-server, api=외부 OpenAI 호환 API.
    # 기본은 언제나 local — API는 VRAM 부족 사용자용 보조 모드다(사용자 결정, 재논의 금지).
    PROVIDER_MODE: str = "local"


PROVIDER_MODES = ("local", "api")


def normalize_provider_mode(value) -> str:
    """PROVIDER_MODES에 있는 값만 통과, 나머지(None·오타·구버전)는 전부 local."""
    v = str(value or "").strip().lower()
    return v if v in PROVIDER_MODES else "local"


def normalize_api_preset(value) -> str:
    """API_PRESETS(providers/presets.py ORDER)에 있는 값만 통과, 나머지(None·오타·제거된 프리셋)는 openai."""
    v = str(value or "").strip().lower()
    return v if v in API_PRESETS else "openai"


class API:
    """외부 LLM API 설정(단일 프로바이더, 스펙 §3-1). 키는 DB가 아니라 Core/runtime/secrets.py에 있다."""
    PRESET: str = "openai"          # API_PRESETS 중 하나
    BASE_URL: str = ""              # 빈 값이면 프리셋 기본 URL(providers/presets.py)
    MODEL: str = ""                 # 모델 ID
    CONTEXT_TOKENS: int = 32000     # 히스토리 예산 계산용 컨텍스트 크기(70%가 히스토리 예산 — 클수록 요청당 토큰·비용 증가)
    # 단가(3차 스펙 §2-3) — 1M 토큰당 USD, 0=미설정(사용량 카드에 토큰만 표시). 모델을 바꾸면 사용자가 다시 입력한다.
    PRICE_INPUT: float = 0.0
    PRICE_OUTPUT: float = 0.0
    PRICE_CACHE: float = 0.0
    # 하루 토큰 예산(3차 스펙 §3-1) — 오늘 총 토큰이 넘으면 관찰 호출을 건너뛴다. 0=무제한.
    DAILY_TOKEN_BUDGET: int = 0


def is_api_mode() -> bool:
    """외부 API 모드인지(로컬 llama-server 대신 providers/*를 쓰는지) — 프로바이더 분기의 단일 출처."""
    return LLM.PROVIDER_MODE == "api"


def llm_context_tokens() -> int:
    """모드에 맞는 컨텍스트 크기 — 히스토리 예산·응답 한도 계산의 단일 출처."""
    if is_api_mode():
        try:
            return int(API.CONTEXT_TOKENS)
        except (TypeError, ValueError):
            return 32000
    try:
        return int(LLM.CONTEXT)
    except (TypeError, ValueError):
        return 4096

class TTS:
    """TTS (Text-to-Speech) 관련 설정.

    모델(Lucia e20)은 Lib/GptSoVits의 ONNX 파일에 내장되어 있어 경로 설정이 없다.
    샘플링 파라미터도 변환 시 그래프에 고정되어 서버가 무시하므로 두지 않는다.
    """
    TTS_MODE: int = 0               # 0=끄기, 1=GPU 모드(WebGPU→CPU 폴백), 2=CPU 강제
    TTS_LANGUAGE: str = "ko"        # auto는 한자 구간 zh 감지 시 품질 저하 가능 → ko 권장
    TEXT_SPLIT_METHOD: str = "cut5" # 문장 분할 방식 — cut5 코드 상수 (UI/config 미노출)
    TTS_GPU_INDEX: int = -1         # 사용할 GPU(Vulkan gpu_id). -1=자동(기본 어댑터)
    # 감정별 참조 음성(원샷) 사용자 지정 — {감정키: {"path","text","lang"}}.
    # 덮어쓴 감정만 담고, 없는 키 = Core/speech/tts_client.DEFAULT_REF_AUDIO의 내장 기본값.
    REF_AUDIO_OVERRIDES: dict = {}
    # 말 속도 배율(보고서 F24) — 0.8~1.3, 1.0이면 그대로. ONNX TTS 서버는 속도 인자를 무시하므로 합성 뒤 ffmpeg atempo로
    # 바꾼다(Core/speech/tts_speed). 음높이는 그대로다. DB tts_speed(REAL DEFAULT 1.0).
    TTS_SPEED: float = 1.0


# 참조 음성 감정 키·대사 언어 화이트리스트 — tts_client·config_service·UI가 공유하는 진본.
# (tts_client가 이 모듈을 import하므로 상수는 여기에 둔다 — 역방향 import 금지)
TTS_EMOTION_KEYS = ("neutral", "happy", "sad", "angry", "surprise")
TTS_PROMPT_LANGS = ("ko", "ja", "en", "zh")
# 말 속도 범위(보고서 F24) — config_service.NUMBER_RULES·웹 슬라이더(W3)와 같다. ffmpeg atempo 한 번으로 되는 범위 안이다.
TTS_SPEED_MIN, TTS_SPEED_MAX, TTS_SPEED_DEFAULT = 0.8, 1.3, 1.0


def normalize_tts_speed(value) -> float:
    """말 속도 값 정규화 — 숫자가 아니면(None·빈 값·불리언·NaN·inf) 기본값 1.0, 범위 밖 숫자는 가까운 끝(0.8·1.3)으로.

    범위 밖 숫자는 손으로 고친 DB 값처럼 저장 검증(NUMBER_RULES)을 거치지 않은 경우뿐이다 — 버리지 않고 끝값으로 붙인다."""
    if isinstance(value, bool) or value is None:
        return TTS_SPEED_DEFAULT
    try:
        speed = float(value)
    except (TypeError, ValueError, OverflowError):
        return TTS_SPEED_DEFAULT
    if not math.isfinite(speed):
        return TTS_SPEED_DEFAULT
    return min(TTS_SPEED_MAX, max(TTS_SPEED_MIN, speed))


def _normalize_ref_audio_input(value):
    """1단계: 문자열/JSON 정규화 — dict 또는 JSON 문자열을 dict로 만든다.

    빈 문자열·깨진 JSON·dict가 아닌 값은 None(호출부가 {}로 방어 — GPU_DEVICES와 같은 방어).
    """
    if isinstance(value, str):
        try:
            value = json.loads(value) if value.strip() else {}
        except ValueError:
            return None
    if not isinstance(value, dict):
        return None
    return value


def _validate_ref_audio_entry(item: dict) -> dict:
    """2단계: 항목 검증 — path/text/lang 문자열만 남긴다(lang은 소문자, 비면 "ko").

    파일 존재·언어 유효성 검사는 여기서 하지 않는다(저장 경로의
    config_service.validate_ref_audio 몫).
    """
    return {
        "path": str(item.get("path") or ""),
        "text": str(item.get("text") or ""),
        "lang": (str(item.get("lang") or "ko")).strip().lower(),
    }


def parse_ref_audio_overrides(value) -> dict:
    """dict 또는 JSON 문자열을 정규화된 덮어쓰기 dict로 만든다.

    빈 문자열·깨진 JSON·dict가 아닌 값은 {} (GPU_DEVICES와 같은 방어).
    감정 키는 TTS_EMOTION_KEYS 화이트리스트로 거르고, 항목은 path/text/lang 문자열만
    남긴다(lang은 소문자, 비면 "ko"). 파일 존재·언어 유효성 검사는 여기서 하지 않는다
    (저장 경로의 config_service.validate_ref_audio 몫).
    """
    # 3단계: 결과 조립 — 정규화된 dict를 화이트리스트로 거르며 항목별로 검증한다.
    normalized = _normalize_ref_audio_input(value)
    if normalized is None:
        return {}
    out = {}
    for key, item in normalized.items():
        if key not in TTS_EMOTION_KEYS or not isinstance(item, dict):
            continue
        out[key] = _validate_ref_audio_entry(item)
    return out


class EMOTION:
    """감정 분석 모델 설정 — ONNX 산출물 고정 경로 (Lib/Emotion)"""
    LOCATION_EMOTION: str = os.path.join(LIB_DIR, "Emotion")

class FILTER:
    """필터(감정분석 ONNX) 실행 장치 설정 — WebGPU EP→CPU 폴백.
    FILTER_*라는 이름은 감정분석·검색분류 라우터가 이 설정을 공유하던 시절의 유산이다
    (라우터는 2026-09-02 퇴역). DB 컬럼(filter_use_gpu·filter_gpu_index) 호환을 위해 이름을 유지한다."""
    FILTER_USE_GPU: bool = False  # False면 CPU 모드
    FILTER_GPU_INDEX: int = -1    # 사용할 GPU(Vulkan gpu_id). -1=자동

class ASR:
    """음성인식(Qwen3-ASR, llama-server Vulkan 상시 인스턴스) 설정"""
    ASR_ENABLED: bool = False   # 마스터 온오프 — 꺼짐이면 인스턴스 미기동, /asr 거부
    ASR_MODEL: str = "0.6b"     # "0.6b" | "1.7b"
    ASR_GPU_INDEX: int = -1     # Vulkan gpu_id. -1=자동(기본 어댑터)

class SPEAKER:
    """화자 검증(내 목소리만 듣기) — sherpa-onnx 화자 임베딩 모델 위치.

    설정값이 아니라 코드 상수다(DB·/api/config 미노출). 모델을 바꾸면 MODEL_FILE만
    바꾼다 — 저장된 프로필의 model이 달라지면 /asr/status가 speaker_stale로 알린다.
    """
    LOCATION_SPEAKER: str = os.path.join(LIB_DIR, "Speaker")
    MODEL_FILE: str = "3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx"

# ──────────────────────────────────────────────────────────────────────────────
# DB 컬럼명 → _apply 키 매핑 (serverSettings의 컬럼 전수) — 이 표가 진본이자
# 모듈 간 공개 계약이다 (sql_settings.SAVE_COLUMNS·테스트 가드가 이 표와 대조).
# tts_enable 컬럼은 0/1/2 모드 값을 담으므로 TTS_MODE 키로 매핑한다.
# ──────────────────────────────────────────────────────────────────────────────
DB_TO_APPLY = {
    "llm_location": "LOCATION", "llm_model_file": "LOCATION_MODEL",
    "llm_mmproj_path": "MMPROJ_PATH", "llm_lora_path": "LORA_PATH",
    "llm_mtp_path": "MTP_PATH", "llm_mtp_enabled": "MTP_ENABLED",
    "llm_swa_full": "SWA_FULL",
    "llm_backend": "BACKEND", "llm_split_mode": "SPLIT_MODE",
    "context_length": "CONTEXT", "cpu_threads": "CPU_THREADS",
    "llm_cache_quant": "CACHE_QUANT", "llm_gpu_layers": "GPU_LAYERS",
    "llm_gpu_index": "GPU_INDEX", "llm_gpu_split": "GPU_SPLIT",
    "llm_temperature": "LLM_TEMPERATURE", "llm_top_k": "LLM_TOP_K",
    "llm_top_p": "LLM_TOP_P", "llm_min_p": "LLM_MIN_P",
    "llm_repetition_penalty": "LLM_REPETITION_PENALTY",
    "llm_presence_penalty": "LLM_PRESENCE_PENALTY",
    "llm_frequency_penalty": "LLM_FREQUENCY_PENALTY",
    "tts_language": "TTS_LANGUAGE", "tts_enable": "TTS_MODE",
    "tts_gpu_index": "TTS_GPU_INDEX",
    "tts_ref_audio": "TTS_REF_AUDIO_OVERRIDES",
    "tts_speed": "TTS_SPEED",              # 말 속도(보고서 F24)
    "memory_enable": "MEMORY_ENABLE",
    "chat_web_tools": "CHAT_WEB_TOOLS",
    # LLM API 모드(2026-09-10)
    "llm_provider_mode": "LLM_PROVIDER_MODE", "api_preset": "API_PRESET",
    "api_base_url": "API_BASE_URL", "api_model": "API_MODEL",
    "api_context_tokens": "API_CONTEXT_TOKENS",
    # LLM API 모드 3차(2026-09-10): 단가·하루 예산·관찰 호출 상한
    "api_price_input": "API_PRICE_INPUT", "api_price_output": "API_PRICE_OUTPUT",
    "api_price_cache": "API_PRICE_CACHE",
    "api_daily_token_budget": "API_DAILY_TOKEN_BUDGET",
    "observe_api_calls_per_hour": "OBSERVE_API_CALLS_PER_HOUR",
    "filter_use_gpu": "FILTER_USE_GPU", "filter_gpu_index": "FILTER_GPU_INDEX",
    "character_name": "CHARACTER_NAME", "character_concept": "CHARACTER_CONCEPT",
    "user_name": "USER_NAME", "user_gender": "USER_GENDER",
    "user_birth": "USER_BIRTH", "character_profile": "CHARACTER_PROFILE",
    # 설정 SQLite 단일화(2026-08-07): config.json에만 있던 값들
    "gpu_devices": "GPU_DEVICES",
    "llama_host": "LLAMA_HOST", "llama_port": "LLAMA_PORT",
    "tts_host": "TTS_HOST", "tts_port": "TTS_PORT",
    "audio_server_host": "AUDIO_SERVER_HOST",
    "audio_server_port": "AUDIO_SERVER_PORT",
    "main_server_host": "MAIN_SERVER_HOST",
    "main_server_port": "MAIN_SERVER_PORT",
    "observe_hash_threshold": "OBSERVE_HASH_THRESHOLD",
    "observe_temperature": "OBSERVE_TEMPERATURE",
    "observe_speak_cooldown_sec": "OBSERVE_SPEAK_COOLDOWN_SEC",
    "observe_speak_max_per_hour": "OBSERVE_SPEAK_MAX_PER_HOUR",
    "observe_dynamic_pass_count": "OBSERVE_DYNAMIC_PASS_COUNT",
    "observe_dynamic_cooldown_sec": "OBSERVE_DYNAMIC_COOLDOWN_SEC",
    # ASR(음성인식)
    "asr_enabled": "ASR_ENABLED", "asr_model": "ASR_MODEL",
    "asr_gpu_index": "ASR_GPU_INDEX", "asr_port": "ASR_PORT",
}


def _as_int(value, default: int, key: str) -> int:
    """정수 설정 변환 — None(값 없음)은 조용히 기본값, 정수로 못 읽는 값('', 'abc', inf 등)은 기본값 + 경고.

    설정 한 칸이 깨져도 import 시의 reload()가 예외로 죽어 관리 패널·메인 서버가 둘 다 못 뜨는 일이 없게 한다
    (보고서 D5). 숫자 값은 int()와 같게 바꾼다(4.7 → 4).
    """
    if value is None:
        return default
    try:
        return int(value)
    except (TypeError, ValueError, OverflowError):
        logger.warning(f"설정 {key} 값 {value!r}을(를) 정수로 읽을 수 없어 기본값 {default}을(를) 씁니다")   # loc-ignore — 로그
        return default


def _as_float(value, default: float, key: str) -> float:
    """실수 설정 변환 — None(값 없음)은 조용히 기본값, 실수로 못 읽는 값·NaN·inf는 기본값 + 경고(_as_int와 같은 이유).
    inf·NaN은 snapshot의 JSON 직렬화(GET /api/config)를 깨뜨리므로 함께 거른다."""
    if value is None:
        return default
    try:
        v = float(value)
    except (TypeError, ValueError, OverflowError):
        v = math.nan
    if math.isfinite(v):
        return v
    logger.warning(f"설정 {key} 값 {value!r}을(를) 실수로 읽을 수 없어 기본값 {default}을(를) 씁니다")   # loc-ignore — 로그
    return default


def _positive_int(value, default: int) -> int:
    """양의 정수 설정 정규화 — None·비정수·0 이하·inf는 기본값. SQLite는 숫자 칸의 '1e999'를 REAL inf로
    담고 int(inf)는 OverflowError라, 형제 _non_negative_int처럼 함께 잡는다(보고서 D5 — 한 칸이 전체 적용을 깨지 않게)."""
    try:
        v = int(value)
    except (TypeError, ValueError, OverflowError):
        return default
    return v if v > 0 else default


def _non_negative_int(value, default: int) -> int:
    """0 이상 정수 설정 정규화 — None·비정수·음수·inf는 기본값. 0은 유효(무제한 뜻).
    int(float("inf"))는 OverflowError라 형제 _non_negative_float처럼 함께 잡는다."""
    try:
        v = int(value)
    except (TypeError, ValueError, OverflowError):
        return default
    return v if v >= 0 else default


def _non_negative_float(value, default: float) -> float:
    """0 이상 유한 실수 설정 정규화 — None·비수치·음수·NaN·inf는 기본값. 0은 유효(미설정 뜻).
    inf는 snapshot의 JSON 직렬화를 깨뜨리므로 isfinite로 걸러낸다."""
    try:
        v = float(value)
    except (TypeError, ValueError, OverflowError):
        return default
    return v if math.isfinite(v) and v >= 0 else default


def _as_flag(value, default: bool) -> bool:
    """on/off 설정 값 정규화 — bool·int·"0"/"1"·"true"/"false"·None을 모두 받는다."""
    if value is None:
        return default
    if isinstance(value, bool):
        return value
    if isinstance(value, (int, float)):
        return bool(value)
    text = str(value).strip().lower()
    if text in ("1", "true", "on", "yes"):
        return True
    if text in ("0", "false", "off", "no", ""):
        return False
    return default


def _apply_ports(data: dict):
    """설정 dict 적용 — PORTS 섹션."""
    PORTS.LLAMA_HOST = data.get("LLAMA_HOST", "127.0.0.1")
    PORTS.LLAMA_PORT = _as_int(data.get("LLAMA_PORT"), 3982, "LLAMA_PORT")
    PORTS.TTS_HOST = data.get("TTS_HOST", "127.0.0.1")
    PORTS.TTS_PORT = _as_int(data.get("TTS_PORT"), 4595, "TTS_PORT")
    PORTS.AUDIO_SERVER_HOST = data.get("AUDIO_SERVER_HOST", "127.0.0.1")
    PORTS.AUDIO_SERVER_PORT = _as_int(data.get("AUDIO_SERVER_PORT"), 3546, "AUDIO_SERVER_PORT")
    PORTS.MAIN_SERVER_HOST = data.get("MAIN_SERVER_HOST", "127.0.0.1")
    PORTS.MAIN_SERVER_PORT = _as_int(data.get("MAIN_SERVER_PORT"), 3545, "MAIN_SERVER_PORT")


def _apply_llm_core(data: dict):
    """설정 dict 적용 — LLM 섹션(모델 경로·GPU 백엔드·GPU_DEVICES 목록)."""
    LLM.LOCATION = data.get("LOCATION", "")
    LLM.LOCATION_MODEL = data.get("LOCATION_MODEL", "")
    LLM.MMPROJ_PATH = data.get("MMPROJ_PATH", "")
    LLM.LORA_PATH = data.get("LORA_PATH", "")
    LLM.MTP_PATH = data.get("MTP_PATH", "")
    LLM.MTP_ENABLED = bool(data.get("MTP_ENABLED", False))
    LLM.SWA_FULL = bool(data.get("SWA_FULL", False))

    LLM.CACHE_QUANT = data.get("CACHE_QUANT", "")
    LLM.GPU_INDEX = data.get("GPU_INDEX", "0")
    LLM.GPU_SPLIT = data.get("GPU_SPLIT", "")
    LLM.GPU_LAYERS = _as_int(data.get("GPU_LAYERS"), -1, "GPU_LAYERS")
    LLM.BACKEND = _gpu_config.normalize_backend(data.get("BACKEND", "auto"))
    LLM.SPLIT_MODE = _gpu_config.normalize_split_mode(data.get("SPLIT_MODE", "layer"))

    # GPU 검증용 목록 — DB에는 JSON 문자열로 저장되므로 파싱한다.
    # 빈 문자열/깨진 JSON/리스트가 아닌 값은 전부 [](구성 비교 불가 → 무효)로.
    devices = data.get("GPU_DEVICES", [])
    if isinstance(devices, str):
        try:
            devices = json.loads(devices) if devices.strip() else []
        except ValueError:
            devices = []
    LLM.GPU_DEVICES = devices if isinstance(devices, list) else []


def _apply_llm_sampling(data: dict):
    """설정 dict 적용 — LLM 섹션(샘플링 파라미터·스레드·컨텍스트)."""
    LLM.TEMPERATURE = data.get("LLM_TEMPERATURE", "0.8")
    LLM.TOP_K = data.get("LLM_TOP_K", "40")
    LLM.TOP_P = data.get("LLM_TOP_P", "0.9")
    LLM.MIN_P = data.get("LLM_MIN_P", "0.05")
    LLM.REPETITION_PENALTY = data.get("LLM_REPETITION_PENALTY", "1.05")
    LLM.PRESENCE_PENALTY = data.get("LLM_PRESENCE_PENALTY", "0.0")
    LLM.FREQUENCY_PENALTY = data.get("LLM_FREQUENCY_PENALTY", "0.0")

    LLM.CPU_THREADS = _as_int(data.get("CPU_THREADS"), 1, "CPU_THREADS")
    LLM.CONTEXT = data.get("CONTEXT", 13312)


def _apply_llm_character(data: dict):
    """설정 dict 적용 — LLM 섹션(캐릭터·사용자 프로필·컨셉 생성 재료)."""
    # 키가 없으면(DB 칸 NULL 포함) 새 설치 기본값 — 빈 문자열은 사용자가 비운 값이라 그대로 둔다.
    LLM.LLM_CHARACTER_NAME = data.get("CHARACTER_NAME", DEFAULT_CHARACTER_NAME)
    LLM.LLM_CHAT_FORMAT = data.get("CHARACTER_CONCEPT", DEFAULT_CHARACTER_CONCEPT)

    LLM.LLM_USER_NAME = data.get("USER_NAME", "")
    LLM.USER_GENDER = data.get("USER_GENDER", "")
    LLM.USER_BIRTH = data.get("USER_BIRTH", "")
    # 컨셉 생성 재료 — DB에는 JSON 문자열로 저장되므로 GPU_DEVICES와 같은 방식으로 정규화한다.
    # 빈 문자열/깨진 JSON/dict가 아닌 값은 전부 {} (컨셉 생성 불가 → 무효).
    profile = data.get("CHARACTER_PROFILE", {})
    if isinstance(profile, str):
        try:
            profile = json.loads(profile) if profile.strip() else {}
        except ValueError:
            profile = {}
    LLM.CHARACTER_PROFILE = profile if isinstance(profile, dict) else {}


def _apply_llm_flags(data: dict):
    """설정 dict 적용 — LLM 섹션(메모리·웹 도구 온오프 플래그)."""
    LLM.MEMORY_ENABLE = bool(data.get("MEMORY_ENABLE", True))
    # SQLite INTEGER(0/1)·UI bool·문자열 "0" 모두 정규화 — bool("0")은 참이므로 int를 거친다.
    LLM.CHAT_WEB_TOOLS = _as_flag(data.get("CHAT_WEB_TOOLS", True), True)


def _apply_api_mode(data: dict):
    """설정 dict 적용 — API 모드/providers 섹션(프리셋·컨텍스트·단가·하루 예산)."""
    # LLM API 모드 — 기본 local. 프리셋·컨텍스트는 정규화한다(_positive_int는 0 이하를 기본값으로).
    LLM.PROVIDER_MODE = normalize_provider_mode(data.get("LLM_PROVIDER_MODE", "local"))
    API.PRESET = normalize_api_preset(data.get("API_PRESET", "openai"))
    API.BASE_URL = str(data.get("API_BASE_URL", "") or "").strip()
    API.MODEL = str(data.get("API_MODEL", "") or "").strip()
    API.CONTEXT_TOKENS = _positive_int(data.get("API_CONTEXT_TOKENS"), 32000)
    # 3차: 단가·하루 예산은 0이 "미설정/무제한"이라 _positive_int 대신 0 이상 정규화(음수·비수치 → 0).
    API.PRICE_INPUT = _non_negative_float(data.get("API_PRICE_INPUT"), 0.0)
    API.PRICE_OUTPUT = _non_negative_float(data.get("API_PRICE_OUTPUT"), 0.0)
    API.PRICE_CACHE = _non_negative_float(data.get("API_PRICE_CACHE"), 0.0)
    API.DAILY_TOKEN_BUDGET = _non_negative_int(data.get("API_DAILY_TOKEN_BUDGET"), 0)


def _apply_observe(data: dict):
    """설정 dict 적용 — 관찰(observe) 섹션(시간당 호출 상한·해시·온도·쿨다운)."""
    # 관찰 상한은 0이 "무제한"이라 비정상 입력을 0으로 떨어뜨리면 가드가 열린다 — 기본값 20으로 되돌린다.
    LLM.OBSERVE_API_CALLS_PER_HOUR = _non_negative_int(data.get("OBSERVE_API_CALLS_PER_HOUR"), 20)
    LLM.OBSERVE_HASH_THRESHOLD = _as_int(data.get("OBSERVE_HASH_THRESHOLD"), 10, "OBSERVE_HASH_THRESHOLD")
    LLM.OBSERVE_TEMPERATURE = _as_float(data.get("OBSERVE_TEMPERATURE"), 0.3, "OBSERVE_TEMPERATURE")
    LLM.OBSERVE_SPEAK_COOLDOWN_SEC = _positive_int(data.get("OBSERVE_SPEAK_COOLDOWN_SEC"), 180)
    LLM.OBSERVE_SPEAK_MAX_PER_HOUR = _positive_int(data.get("OBSERVE_SPEAK_MAX_PER_HOUR"), 8)
    LLM.OBSERVE_DYNAMIC_PASS_COUNT = _positive_int(data.get("OBSERVE_DYNAMIC_PASS_COUNT"), 3)
    LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC = _positive_int(data.get("OBSERVE_DYNAMIC_COOLDOWN_SEC"), 120)


def _apply_filter(data: dict):
    """설정 dict 적용 — FILTER 섹션(감정분석 GPU on/off — 경로는 고정)."""
    FILTER.FILTER_USE_GPU = bool(data.get("FILTER_USE_GPU", False))
    FILTER.FILTER_GPU_INDEX = _as_int(data.get("FILTER_GPU_INDEX"), -1, "FILTER_GPU_INDEX")


def _apply_tts(data: dict):
    """설정 dict 적용 — TTS 섹션. TTS_MODE(0=끄기/1=GPU/2=CPU). 구버전 TTS_ENABLE(bool)은 1/0으로 해석."""
    TTS.TTS_LANGUAGE = data.get("TTS_LANGUAGE", "ko")
    if "TTS_MODE" in data:
        mode = _as_int(data.get("TTS_MODE"), 0, "TTS_MODE")
        TTS.TTS_MODE = mode if mode in (0, 1, 2) else 0
    else:
        TTS.TTS_MODE = 1 if data.get("TTS_ENABLE", False) else 0
    TTS.TTS_GPU_INDEX = _as_int(data.get("TTS_GPU_INDEX"), -1, "TTS_GPU_INDEX")
    TTS.REF_AUDIO_OVERRIDES = parse_ref_audio_overrides(data.get("TTS_REF_AUDIO_OVERRIDES", {}))
    TTS.TTS_SPEED = normalize_tts_speed(data.get("TTS_SPEED", TTS_SPEED_DEFAULT))


def _apply_asr(data: dict):
    """설정 dict 적용 — ASR(음성인식) 섹션."""
    # bool(str)은 "0"도 참으로 취급하므로(빈 문자열만 거짓) SQLite에서 문자열로
    # 올 수 있는 값을 int로 먼저 정규화한다 — bool(int(x or 0))는 "0"/0/None 모두 거짓으로 처리.
    ASR.ASR_ENABLED = bool(_as_int(data.get("ASR_ENABLED", 0) or 0, 0, "ASR_ENABLED"))
    model = str(data.get("ASR_MODEL", "0.6b")).lower()
    ASR.ASR_MODEL = model if model in ("0.6b", "1.7b") else "0.6b"
    ASR.ASR_GPU_INDEX = _as_int(data.get("ASR_GPU_INDEX"), -1, "ASR_GPU_INDEX")
    PORTS.ASR_PORT = _as_int(data.get("ASR_PORT"), 3983, "ASR_PORT")


def _apply(data: dict):
    """딕셔너리 데이터를 각 설정 클래스에 적용합니다.

    섹션별 _apply_<section> 헬퍼를 원래 대입 순서 그대로 호출한다(순서·키 이름·
    기본값은 분할 전과 동일 — 뒤 섹션이 앞 섹션 결과를 읽지는 않지만
    호출 순서는 원본 대입 순서를 유지한다). 숫자로 못 읽는 값은 예외 대신 그 키의
    코드 기본값 + 경고다(_as_int/_as_float, 보고서 D5).
    """
    _apply_ports(data)
    _apply_llm_core(data)
    _apply_llm_sampling(data)
    _apply_llm_character(data)
    _apply_llm_flags(data)
    _apply_api_mode(data)
    _apply_observe(data)
    _apply_filter(data)
    _apply_tts(data)
    _apply_asr(data)


def snapshot() -> dict:
    """현 전역 설정을 UI 키 체계 dict로 만든다 — _apply의 역방향.

    GET /api/config 응답, PUT의 부분 머지 밑판, config.json 이관 훅이 쓰는
    단일 스냅샷이다. 전역은 항상 DB와 동기이므로(PUT/이관 훅이 save_command로
    보장) DB 재조회 없이 전역에서 뜬다. GPU_DEVICES는 list 그대로 둔다 —
    json.dumps는 save_command(DB 저장)의 몫이다.

    계약: _apply(snapshot())은 전역을 바꾸지 않는다 (라운드트립 안정).
    """
    return {
        # PORTS
        "LLAMA_HOST": PORTS.LLAMA_HOST, "LLAMA_PORT": PORTS.LLAMA_PORT,
        "TTS_HOST": PORTS.TTS_HOST, "TTS_PORT": PORTS.TTS_PORT,
        "AUDIO_SERVER_HOST": PORTS.AUDIO_SERVER_HOST,
        "AUDIO_SERVER_PORT": PORTS.AUDIO_SERVER_PORT,
        "MAIN_SERVER_HOST": PORTS.MAIN_SERVER_HOST,
        "MAIN_SERVER_PORT": PORTS.MAIN_SERVER_PORT,
        # LLM — 모델·로드 옵션
        "LOCATION": LLM.LOCATION, "LOCATION_MODEL": LLM.LOCATION_MODEL,
        "MMPROJ_PATH": LLM.MMPROJ_PATH, "LORA_PATH": LLM.LORA_PATH,
        "MTP_PATH": LLM.MTP_PATH, "MTP_ENABLED": LLM.MTP_ENABLED,
        "SWA_FULL": LLM.SWA_FULL,
        "BACKEND": LLM.BACKEND, "SPLIT_MODE": LLM.SPLIT_MODE,
        "CACHE_QUANT": LLM.CACHE_QUANT,
        "GPU_INDEX": LLM.GPU_INDEX, "GPU_SPLIT": LLM.GPU_SPLIT,
        "GPU_LAYERS": LLM.GPU_LAYERS, "GPU_DEVICES": LLM.GPU_DEVICES,
        # LLM — 생성 파라미터
        "LLM_TEMPERATURE": LLM.TEMPERATURE, "LLM_TOP_K": LLM.TOP_K,
        "LLM_TOP_P": LLM.TOP_P, "LLM_MIN_P": LLM.MIN_P,
        "LLM_REPETITION_PENALTY": LLM.REPETITION_PENALTY,
        "LLM_PRESENCE_PENALTY": LLM.PRESENCE_PENALTY,
        "LLM_FREQUENCY_PENALTY": LLM.FREQUENCY_PENALTY,
        # LLM — 리소스·프롬프트·기억·관찰
        "CPU_THREADS": LLM.CPU_THREADS, "CONTEXT": LLM.CONTEXT,
        "CHARACTER_NAME": LLM.LLM_CHARACTER_NAME,
        "CHARACTER_CONCEPT": LLM.LLM_CHAT_FORMAT,
        "USER_NAME": LLM.LLM_USER_NAME, "USER_GENDER": LLM.USER_GENDER,
        "USER_BIRTH": LLM.USER_BIRTH,
        "CHARACTER_PROFILE": dict(LLM.CHARACTER_PROFILE),
        "MEMORY_ENABLE": LLM.MEMORY_ENABLE,
        "CHAT_WEB_TOOLS": LLM.CHAT_WEB_TOOLS,
        # LLM API 모드
        "LLM_PROVIDER_MODE": LLM.PROVIDER_MODE, "API_PRESET": API.PRESET,
        "API_BASE_URL": API.BASE_URL, "API_MODEL": API.MODEL,
        "API_CONTEXT_TOKENS": API.CONTEXT_TOKENS,
        "API_PRICE_INPUT": API.PRICE_INPUT, "API_PRICE_OUTPUT": API.PRICE_OUTPUT,
        "API_PRICE_CACHE": API.PRICE_CACHE,
        "API_DAILY_TOKEN_BUDGET": API.DAILY_TOKEN_BUDGET,
        "OBSERVE_API_CALLS_PER_HOUR": LLM.OBSERVE_API_CALLS_PER_HOUR,
        "OBSERVE_HASH_THRESHOLD": LLM.OBSERVE_HASH_THRESHOLD,
        "OBSERVE_TEMPERATURE": LLM.OBSERVE_TEMPERATURE,
        "OBSERVE_SPEAK_COOLDOWN_SEC": LLM.OBSERVE_SPEAK_COOLDOWN_SEC,
        "OBSERVE_SPEAK_MAX_PER_HOUR": LLM.OBSERVE_SPEAK_MAX_PER_HOUR,
        "OBSERVE_DYNAMIC_PASS_COUNT": LLM.OBSERVE_DYNAMIC_PASS_COUNT,
        "OBSERVE_DYNAMIC_COOLDOWN_SEC": LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC,
        # FILTER
        "FILTER_USE_GPU": FILTER.FILTER_USE_GPU,
        "FILTER_GPU_INDEX": FILTER.FILTER_GPU_INDEX,
        # TTS
        "TTS_MODE": TTS.TTS_MODE, "TTS_LANGUAGE": TTS.TTS_LANGUAGE,
        "TTS_GPU_INDEX": TTS.TTS_GPU_INDEX,
        "TTS_REF_AUDIO_OVERRIDES": dict(TTS.REF_AUDIO_OVERRIDES),
        "TTS_SPEED": TTS.TTS_SPEED,
        # ASR
        "ASR_ENABLED": ASR.ASR_ENABLED, "ASR_MODEL": ASR.ASR_MODEL,
        "ASR_GPU_INDEX": ASR.ASR_GPU_INDEX, "ASR_PORT": PORTS.ASR_PORT,
    }


# 마지막 설정 읽기 실패 사유("예외 이름: 메시지") — 관리 패널 상태(db_error)가 읽는다(조사 A2 #16).
# 읽기에 성공하거나 DB 파일이 아직 없으면(첫 실행 전 — 실패가 아니다) None으로 돌아온다.
_LOAD_ERROR = None
# 이 프로세스에서 DB 설정을 한 번이라도 읽어 적용했는가 — 읽기 실패 때 "기본값으로 동작"인지 "앞서 읽은 값 유지"인지 가른다.
_EVER_LOADED = False


def last_load_error():
    """마지막 설정 읽기(reload) 실패 사유 — 그 뒤로 읽기에 성공했거나 DB 파일이 없으면 None."""
    return _LOAD_ERROR


def ever_loaded() -> bool:
    """이 프로세스에서 DB 설정을 한 번이라도 읽어 적용했으면 True — 아니면 전역은 코드 기본값이다."""
    return _EVER_LOADED


def _load_from_db():
    """serverSettings(id=1) 행을 읽어 _apply 키 체계의 dict로 만든다.

    DatabaseManager(Core.db.sql)를 쓰면 sql.py ↔ server_config 순환이 생기므로
    raw sqlite3로 직접 읽는다. DB 파일/테이블/행 부재·파일 손상 등 어떤 실패도
    예외를 전파하지 않고 None을 돌려준다 → 호출부는 코드 기본값을 유지한다
    (신규 설치 첫 import는 기본값 → DatabaseManager 첫 연결이 스키마를 만든다).
    읽기 실패(손상 등)는 사유만 last_load_error()로 남긴다 — 동작은 그대로다.

    - SELECT * 라서 구버전 DB에 없는 컬럼은 그냥 빠진다 (기본값 유지).
    - NULL 컬럼은 "값 없음"으로 취급해 dict에 넣지 않는다 (기본값 유지).

    Returns:
        dict | None: 행을 읽었으면 매핑된 dict, 못 읽었으면 None
    """
    global _LOAD_ERROR
    if not os.path.isfile(DB_PATH):
        _LOAD_ERROR = None
        return None
    try:
        conn = sqlite3.connect(DB_PATH)
        try:
            conn.row_factory = sqlite3.Row
            row = conn.execute(
                "SELECT * FROM serverSettings WHERE id = 1").fetchone()
        finally:
            conn.close()
    except Exception as e:
        _LOAD_ERROR = f"{type(e).__name__}: {e}"
        return None
    _LOAD_ERROR = None
    if row is None:
        return None

    data = {}
    for col in row.keys():
        key = DB_TO_APPLY.get(col)
        if key is None or row[col] is None:
            continue
        data[key] = row[col]
    return data


def reload(path: str | None = None):
    """DB(serverSettings)에서 설정을 다시 읽어 전역 설정에 반영합니다.

    Args:
        path (str, optional): (deprecated) 과거 config.json 경로 인자 — 무시된다.
            설정의 단일 출처는 SQLite다. 시그니처는 기존 호출부 호환용으로 유지.

    Returns:
        bool: DB에서 행을 읽어 반영했으면 True. DB/행 부재·오류면 False이며
            이때 기존 전역값은 그대로 유지된다 (첫 import라면 코드 기본값).

    어떤 경우에도 예외를 올리지 않는다 — 이 함수는 모듈 import 때 실행되므로 예외가 새면 관리 패널과
    메인 서버가 둘 다 뜨지 못한다(보고서 D5). 숫자 칸의 깨진 값은 _apply가 기본값으로 바꾸고, 그 밖의
    예상 밖 예외는 적용 전 전역으로 되돌린 뒤 False다(반쯤 적용된 설정을 남기지 않는다).
    """
    global _EVER_LOADED
    data = _load_from_db()
    if data is None:
        return False
    try:
        before = snapshot()
    except Exception:
        logger.exception("설정 스냅샷 실패 — 되돌릴 기준 없이 적용합니다")   # loc-ignore — 로그
        before = None
    try:
        _apply(data)
        _EVER_LOADED = True
        return True
    except Exception:
        logger.exception("설정 적용 중 예상 밖 오류 — 기존 설정을 유지합니다")   # loc-ignore — 로그
    if before is not None:
        try:
            _apply(before)
        except Exception:
            logger.exception("설정 되돌리기 실패 — 일부 설정이 기본값일 수 있습니다")   # loc-ignore — 로그
    return False


# 모듈 임포트 시 자동으로 설정 로드 (실패해도 예외 없이 코드 기본값으로 기동)
reload()
