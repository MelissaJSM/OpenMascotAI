# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/worker.py
# 사실 기억 추출 백그라운드 워커(스펙 2026-09-03 §5) — 턴 종료 후 짧은 유예를 두고 시작하고, 어느 연결에서든
# 새 chat이 도착하면 양보한다(유예 중이면 시작 취소, 진행 중이면 LLM 스트림 취소). 추출은 워터마크가 갱신되지
# 않으면 다음 턴 종료에 자연 재시도되므로(extract.run_pending_extraction) 건너뛰어도 잃는 것이 없다.
# 배경: 옛 롤링 요약 워커(2026-09-02 S4)의 유예·양보 구조를 그대로 물려받았다 — 요약 스레드가 model_lock을
# 잡은 채 돌면 다음 턴 첫 소리가 그만큼 늦었다.
# 양보 표시는 끊긴 턴의 마무리 schedule()이 지울 수 있어(보고서 D8), 시작 직전에 채팅 활동(server/turn_activity —
# 큐 대기·진행 중인 chat 턴)도 본다 — 있으면 시작하지 않고 다시 예약한다.
# API 모드는 새 쌍이 API_BATCH_MIN_PAIRS개 쌓였거나 마지막 턴 뒤 API_BATCH_QUIET_SEC 조용할 때만 추출한다(보고서 P4).
# 진입점: handlers/chat_support._start_memory_worker → schedule(), server/ws_loop.py의 chat 분기 → yield_to_chat().
# 스레드: schedule/yield_to_chat은 이벤트 루프 스레드, _run은 threading.Timer 스레드 — 상태는 _lock으로 지킨다.
# EN: Background fact-extraction worker — after each turn it arms a 2s daemon timer; a new chat on any
#     connection cancels the pending timer or signals the running extraction LLM to stop. A queued or running
#     chat turn (turn_activity) postpones the start; in API mode extraction waits for 3 new pairs or 90 s of
#     quiet. Entered via chat_support._start_memory_worker (schedule) and the WS reader (yield_to_chat).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import sys
import threading
import time

import requests

import Core.llm.handler as llm_handler
import Core.memory.extract as extract
import Core.runtime.server_config as server_config
from Core.llm.providers.base import LLMUnauthorized
from Core.db.sql import DatabaseManager
from Core.server import turn_activity

logger = logging.getLogger("server.memory")

MEMORY_GRACE_SEC = 2.0      # 턴 종료 → 추출 시작까지 유예. 연속 전송(다음 메시지)이 이 안에 오면 시작하지 않는다.
# API 모드 묶음 추출(보고서 P4) — 턴마다 사실 목록 전체를 보내는 호출이 하나 더 나가지 않게, 새 쌍이 이만큼 쌓였거나
# 마지막 턴 뒤 이만큼 조용할 때만 추출한다. 로컬 모드는 지금대로 턴마다. 늦춰져서 달라지는 곳은 주로 리얼톡 발화의 기억
# 블록과 기억 탭 표시다 — 같은 세션에서 방금 뽑은 사실은 출처가 채팅 창 안이라 채팅 프롬프트에 실리지 않는다. 다만 세션을
# 바꾼 뒤 이전 세션 배치에서 뽑힌 사실은 출처가 지금 창 밖이라 다음 턴 프롬프트에 실린다(system이 바뀌어 프리픽스 재평가
# 1회 — 스펙 2026-10-08 chat-sessions §4-4의 의도).
API_BATCH_MIN_PAIRS = 3
API_BATCH_QUIET_SEC = 90.0

_yield = threading.Event()  # 세트 = 사용자 chat이 우선 — 진행 중 추출 LLM은 조각 경계에서 중단된다
_lock = threading.Lock()
_timer = None               # threading.Timer (유예 중) — None이면 예약 없음
_running = False            # 추출 LLM 진행 중 — 이때 schedule()은 양보 표시를 지우지 않는다(취소 무효화 방지)
_pending_clear = False      # 진행 중에 schedule()이 왔다 — 진행이 끝나면 양보 표시를 지워 다음 예약이 무효 발화하지 않게 한다
_last_turn_at = 0.0         # 마지막 schedule()(턴 종료) 시각(monotonic) — API 모드의 '조용한 시간' 기준


def schedule() -> None:
    """턴 종료 시 호출 — MEMORY_GRACE_SEC 뒤 추출을 시작하는 데몬 타이머를 (재)예약하고, 마지막 턴 시각을 남긴다."""
    global _timer, _pending_clear, _last_turn_at
    if not server_config.LLM.MEMORY_ENABLE:
        return
    with _lock:
        _last_turn_at = time.monotonic()
        if _timer is not None:
            _timer.cancel()
        if not _running:
            _yield.clear()                  # 새 유예 창 — 이전 턴의 양보 표시는 소멸(진행 중 추출의 취소는 유지)
        else:
            # 진행 중(락 대기 포함)에 양보→턴 종료가 이어지면 _yield가 세트된 채 남아 새 타이머의 _run이 즉시
            # 돌아가 버린다 — 진행이 끝난 뒤(_run finally) 지우도록 표시만 남긴다.
            _pending_clear = True
        _timer = threading.Timer(MEMORY_GRACE_SEC, _run)
        _timer.daemon = True
        _timer.start()


def yield_to_chat() -> None:
    """리더의 chat 분기에서 호출 — 유예 중이면 시작을 취소하고, 진행 중이면 LLM에 취소를 전한다."""
    global _timer
    with _lock:
        if _timer is not None:
            _timer.cancel()
            _timer = None
        _yield.set()


# 자기 전송 어댑터(own_transport)의 '스트림이 중간에 끊김' 문구 — requests 예외가 아니라 RuntimeError로 올라온다. 비교용 원문이라
# 어댑터의 문구와 글자까지 같아야 한다(tests/memory/test_memory_worker.py가 어댑터 소스와 맞춰 본다).
_STREAM_CUT_MESSAGES = (
    "Responses 스트림이 response.completed 없이 끊겼습니다",   # loc-ignore — 비교용 원문(providers/openai_responses.stream)
)


def _transient_provider_failure(e: BaseException) -> bool:
    """자기 전송 어댑터(Anthropic·OpenAI Responses)가 RuntimeError로 감싸 올린 실패가 일시 장애(환경 실패)인가(점검 2026-11-17 S-9).

    Anthropic 어댑터는 SDK 오류를 원인(__cause__)으로 달아 올린다 — 연결 실패(APIConnectionError)와, 요청을 고쳐도 소용없는
    4xx(400·404·413·422 등)를 뺀 상태 오류(429·5xx·529 과부하·스트림 도중의 오류 이벤트)가 일시 장애다. 그 4xx는 같은 배치를
    다시 보내도 같으므로 지금처럼 실패로 센다(세 번 뒤 건너뛴다 — 아니면 그 배치에서 추출이 영영 멈춘다). SDK는 이미 불러온
    경우에만 본다(불러오지 않았으면 그 예외는 생길 수 없다). OpenAI Responses는 HTTP 단계의 429·5xx·연결 실패가 requests 예외라
    이미 걸러지고, 여기서는 스트림이 중간에 끊긴 경우만 본다."""
    if str(e) in _STREAM_CUT_MESSAGES:
        return True
    cause = e.__cause__
    anthropic = sys.modules.get("anthropic")
    api_error = getattr(anthropic, "APIError", None) if anthropic is not None else None
    if cause is None or not isinstance(api_error, type) or not isinstance(cause, api_error):
        return False
    status = getattr(cause, "status_code", None)
    return not (isinstance(status, int) and 400 <= status < 500 and status not in (408, 409, 429))


def _llm_call(messages):
    """추출 LLM 호출 — 양보와 환경 실패(연결·타임아웃·HTTP 오류·API 키 거부)는 None — 모델 응답 결함만 실패로 센다.

    양보(LLMCancelled)와 RequestException(ConnectionError·Timeout·HTTPError의 공통 조상 — llama-server
    재기동 중의 연결 거부·503(raise_for_status)·읽기 타임아웃), LLMUnauthorized(API 모드 키 미설정·401/403 —
    RuntimeError 계열이라 따로 잡아야 한다)는 None으로 바꿔 memory가 배치 실패로 세지 않게 한다(아니면 3턴 뒤
    그 배치가 영영 건너뛰어져 키를 고쳐도 복구되지 않는다). 자기 전송 어댑터(Anthropic·OpenAI Responses)의 일시 장애도
    같다 — requests 예외가 아니라 TimeoutError·RuntimeError로 올라와 예전에는 실패로 세어졌고, 장애가 세 번 겹치면 그 구간의
    기억 추출이 건너뛰어졌다(점검 2026-11-17 S-9, _transient_provider_failure). 그 외 예외(모델 응답 결함 등)는 그대로
    올라가 실패 카운터를 탄다.
    """
    try:
        return llm_handler.run_memory_request(messages, cancel=_yield)
    except llm_handler.LLMCancelled:
        return None
    except LLMUnauthorized as e:
        logger.warning(f"⚠️ 기억 추출 LLM 인증 실패(API 키 확인 — 키를 고치면 다음 턴에 재시도): {e}")
        return None
    except requests.exceptions.RequestException as e:
        # 환경 실패 — 모델 응답 결함이 아니므로 배치 실패 카운터에 태우지 않는다(워터마크 그대로, 다음 턴 재시도)
        logger.warning(f"⚠️ 기억 추출 LLM 환경 실패(연결·타임아웃·HTTP — 다음 턴에 재시도): {e}")
        return None
    except TimeoutError as e:
        # Anthropic 어댑터의 시간 초과(APITimeoutError → 내장 TimeoutError) — 환경 실패
        logger.warning(f"⚠️ 기억 추출 LLM 시간 초과(다음 턴에 재시도): {e}")
        return None
    except RuntimeError as e:
        if not _transient_provider_failure(e):
            raise
        logger.warning(f"⚠️ 기억 추출 LLM 일시 장애(외부 서비스 — 다음 턴에 재시도): {e}")
        return None


def _rearm(delay: float) -> None:
    """Timer 스레드(_run)에서 다음 시도를 다시 예약한다. 그 사이 schedule()이 더 새 타이머를 걸었거나
    yield_to_chat()이 양보를 세웠으면 건드리지 않는다 — 새 예약이 이기고, 양보 뒤에는 그 chat 턴의 끝이 다시 예약한다."""
    global _timer
    with _lock:
        if _timer is not None or _yield.is_set():
            return
        _timer = threading.Timer(max(0.0, delay), _run)
        _timer.daemon = True
        _timer.start()


def _batch_plan() -> tuple:
    """이번 실행의 (min_pairs, 남은 조용한 시간 초). API 모드에서 마지막 턴 뒤 API_BATCH_QUIET_SEC가 아직 안 지났으면
    새 쌍이 API_BATCH_MIN_PAIRS개 모여야 추출한다(보고서 P4). 로컬 모드이거나 조용한 시간이 지났으면 (1, 0.0)."""
    if not server_config.is_api_mode():
        return 1, 0.0
    with _lock:
        last = _last_turn_at
    quiet_left = API_BATCH_QUIET_SEC - (time.monotonic() - last)
    return (API_BATCH_MIN_PAIRS, quiet_left) if quiet_left > 0 else (1, 0.0)


def _run() -> None:
    """타이머 발화 본체(Timer 스레드) — 양보 표시가 없으면 DB를 열어 run_pending_extraction을 1회 돌린다.

    대기·진행 중인 채팅 턴이 있으면(turn_activity) 시작하지 않고 MEMORY_GRACE_SEC 뒤로 다시 예약한다(보고서 D8) —
    끊긴 턴의 마무리 schedule()이 양보 표시를 지워도 새 턴의 1·2차 LLM 호출 사이에 모델 락을 잡지 않게.
    API 모드에서 쌍이 모자라 미뤘으면 남은 조용한 시간 뒤로 다시 예약한다(보고서 P4).
    상태기계: 유예 중(_timer) → 진행 중(_running) → 종료(finally에서 _running 해제·보류된 양보 해제·DB close).
    예외는 전부 로그로 삼킨다 — Timer 스레드에서 새면 다음 예약이 조용히 죽는다.
    """
    global _timer, _running, _pending_clear
    with _lock:
        # Timer는 Thread라 current_thread()가 곧 방금 발화한 타이머다 — 발화 직후 schedule()이
        # 더 새 타이머를 걸었으면 그것을 지우지 않는다(옛 발화가 새 예약을 고아로 만드는 레이스).
        if _timer is threading.current_thread():
            _timer = None
    if _yield.is_set():
        return
    if turn_activity.active():
        _rearm(MEMORY_GRACE_SEC)        # 그 턴이 끝나면 새 schedule()이 없어도 여기서 이어 간다
        return
    min_pairs, quiet_left = _batch_plan()
    meta = {}
    db = None
    try:
        with _lock:
            _running = True
        db = DatabaseManager()
        extract.run_pending_extraction(db, _llm_call, min_pairs=min_pairs, meta=meta)
    except Exception as e:
        logger.warning(f"⚠️ 기억 추출 워커 실패(다음 턴에 재시도): {e}")
    finally:
        with _lock:
            _running = False
            if _pending_clear:
                _yield.clear()              # 진행 중에 예약된 다음 턴의 유예 창을 살린다
                _pending_clear = False
        if db is not None:
            try:
                db.close()
            except Exception as e:      # Timer 스레드에서 처리되지 않은 예외로 새지 않게
                logger.warning(f"⚠️ 기억 추출 워커 DB close 실패: {e}")
    if meta.get("deferred"):
        _rearm(quiet_left)              # 쌍이 모자라다 — 마지막 턴 뒤 조용한 시간이 차면 1쌍이라도 추출한다
