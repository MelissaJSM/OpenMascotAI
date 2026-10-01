# ──────────────────────────────────────────────────────────────────────────────
# Core/server/turn_activity.py
# 채팅 활동 카운터(보고서 D8) — 큐에 들어갔거나 처리 중인 chat 턴 수(모든 연결 합계). 백그라운드 작업이
# "지금 사용자 턴이 있는가"를 보고 모델·TTS를 양보한다: 사실 기억 추출(memory/worker._run)은 활동 중이면
# 시작하지 않고 다시 예약하고, 기동 TTS 감정 워밍업(server/app._warmup_tts_emotions)은 남은 합성을 그만둔다.
# 배경: 말하는 도중 끼어든 뒤 끊긴 턴의 마무리가 schedule()로 양보 표시를 지워, 새 턴의 1차·2차 LLM 호출 사이에
# 추출이 모델 락을 잡았다. 양보 표시(_yield)는 지워질 수 있지만 이 카운터는 새 턴이 끝나야 내려간다.
# 올리고 내리는 곳: ws_loop._reader가 chat을 큐에 넣을 때 begin, ws_loop._dispatcher가 그 chat을 처리·선점·실패
# 어느 길로든 끝낼 때(연결 종료로 큐가 비워질 때 포함) end. 스레드 안전 — 읽는 쪽은 Timer·워밍업 스레드다.
# EN: Process-wide count of chat turns that are queued or running across all WS connections. The reader bumps it
#     when it enqueues a chat and the dispatcher drops it when that chat finishes, is superseded or is discarded.
#     Background work (memory extraction, TTS emotion warm-up) checks active() and backs off. Thread-safe.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import threading

logger = logging.getLogger("server.turn_activity")

_lock = threading.Lock()
_count = 0      # 큐 대기 + 처리 중인 chat 턴 수 — 0 아래로 내려가지 않는다


def begin() -> None:
    """chat 한 건이 큐에 들어갔다 — 디스패처가 그 chat을 끝낼 때 end()로 짝을 맞춘다."""
    global _count
    with _lock:
        _count += 1


def end() -> None:
    """chat 한 건이 끝났다(처리·선점·실패·연결 종료로 버림). 짝이 안 맞는 호출이 다음 턴의 표시를 지우지 않게 0에서
    멈추되, 조용히 넘기지 않고 debug 한 줄을 남긴다 — 정리 경로가 같은 chat을 두 번 내리는 결함이 보이게."""
    global _count
    with _lock:
        if _count > 0:
            _count -= 1
            return
    logger.debug("채팅 활동 end()가 begin() 짝 없이 불림 — 0에서 멈춤(정리 경로 중복 의심)")   # loc-ignore — 진단 로그


def count() -> int:
    """지금 큐에 있거나 처리 중인 chat 턴 수."""
    with _lock:
        return _count


def active() -> bool:
    """사용자 chat 턴이 하나라도 대기·진행 중이면 True — 백그라운드 작업은 이때 모델·TTS를 잡지 않는다."""
    return count() > 0


def reset_for_tests() -> None:
    """테스트용 — 카운터를 0으로 되돌린다(리더만 돌리고 디스패처 없이 끝나는 테스트의 잔여값 정리)."""
    global _count
    with _lock:
        _count = 0
