# ──────────────────────────────────────────────────────────────────────────────
# Core/server/notify_trigger.py
# 외부 트리거 POST /notify(보고서 F23)의 규칙 — 누가 부를 수 있나, 본문 검사, 분당 상한. 엔드포인트는 Core/server/app.py,
# 연결별 큐 넣기는 Core/server/ws_loop.enqueue_server_op(op notify → 알림과 같은 발화 경로, source="notify").
#   · 부르는 쪽: 기본은 이 컴퓨터(루프백)만. 접속 토큰이 켜져 있으면 다른 기기도 받는다 — 토큰 확인은 바깥 미들웨어
#     (Core/runtime/access_guard)가 이미 했다. 브라우저 교차 출처 POST는 Origin 가드가 막는다.
#   · 본문: JSON 객체 {"text": 필수 문자열, "app": 선택 문자열}. 공백·줄바꿈은 한 칸으로 접는다(프롬프트 블록 위조 방지 —
#     관찰 창 제목과 같은 규칙). text는 접은 뒤 NOTIFY_TEXT_MAX_CHARS자까지, app은 NOTIFY_APP_MAX_CHARS자에서 자른다.
#     본문 바이트 상한은 app.py의 BodyLimitMiddleware(NOTIFY_BODY_MAX_BYTES)가 읽기 전에 건다.
#   · 상한: 전역 NOTIFY_RATE_WINDOW_SEC 안에 NOTIFY_RATE_LIMIT건.
# EN: Rules for the external trigger POST /notify — loopback-only unless the access token is on (then the token
#     middleware has already verified the caller), body validation with whitespace folding and length caps, and a
#     global per-minute rate window. The endpoint lives in server/app.py and queues op "notify" via ws_loop.
# ──────────────────────────────────────────────────────────────────────────────
import re
import threading
import time
from collections import deque

from Core.runtime import access_guard

NOTIFY_TEXT_MAX_CHARS = 2000          # 알림 본문 상한(공백을 접은 뒤 글자 수)
NOTIFY_APP_MAX_CHARS = 64             # 앱 이름 상한 — 넘으면 자른다
NOTIFY_BODY_MAX_BYTES = 16 * 1024     # 요청 본문 바이트 상한(2,000자 × UTF-8 + JSON 몫)
NOTIFY_RATE_LIMIT = 30                # 창 안에서 받는 요청 수
NOTIFY_RATE_WINDOW_SEC = 60.0
DEFAULT_APP_NAME = "외부 알림"         # loc-ignore — app을 안 보냈을 때 LLM 프롬프트의 App Name

_WS_RUN = re.compile(r"\s+")


class RateWindow:
    """전역 요청 창 — window초 안에 limit건까지 받는다. 스레드 안전(이벤트 루프 밖에서 불려도 된다)."""

    def __init__(self, limit: int = NOTIFY_RATE_LIMIT, window: float = NOTIFY_RATE_WINDOW_SEC, clock=time.monotonic):
        """limit·window: 위 규칙. clock: 단조 시계(테스트가 바꾼다)."""
        self.limit = limit
        self.window = window
        self._clock = clock
        self._hits: deque = deque()
        self._lock = threading.Lock()

    def admit(self) -> float:
        """한 건을 받을 수 있으면 기록하고 0, 아니면 다시 받을 수 있을 때까지 남은 초(0보다 큼)."""
        with self._lock:
            now = self._clock()
            while self._hits and now - self._hits[0] >= self.window:
                self._hits.popleft()
            if len(self._hits) >= self.limit:
                return max(0.001, self.window - (now - self._hits[0]))
            self._hits.append(now)
            return 0

    def clear(self) -> None:
        """기록을 비운다(테스트용)."""
        with self._lock:
            self._hits.clear()


rate = RateWindow()


def reset_for_tests() -> None:
    """테스트용 — 분당 상한 창을 비운다."""
    rate.clear()


def caller_allowed(client_host) -> bool:
    """이 요청을 받아도 되는가 — 이 컴퓨터(루프백)는 언제나, 다른 기기는 접속 토큰이 켜져 있을 때만(토큰 일치는 바깥
    미들웨어가 이미 확인했다 — 틀리면 여기까지 오지 않는다)."""
    return access_guard.is_loopback(client_host) or access_guard.token_enabled()


def _fold(value: str) -> str:
    """연속 공백·줄바꿈을 한 칸으로 접고 앞뒤 공백을 뗀다."""
    return _WS_RUN.sub(" ", value).strip()


def parse_body(body) -> tuple:
    """요청 본문 → (알림 op 데이터 {"app_name", "content"}, None) 또는 (None, 오류 코드).
    오류 코드: bad_request(객체가 아님)·empty_text(text가 없거나 문자열이 아니거나 비었음)·text_too_long."""
    if not isinstance(body, dict):
        return None, "bad_request"
    text = body.get("text")
    if not isinstance(text, str) or not _fold(text):
        return None, "empty_text"
    text = _fold(text)
    if len(text) > NOTIFY_TEXT_MAX_CHARS:
        return None, "text_too_long"
    app = body.get("app")
    app_name = _fold(app)[:NOTIFY_APP_MAX_CHARS] if isinstance(app, str) else ""
    return {"app_name": app_name or DEFAULT_APP_NAME, "content": text}, None
