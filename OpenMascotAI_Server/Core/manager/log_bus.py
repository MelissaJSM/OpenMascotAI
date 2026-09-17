# ──────────────────────────────────────────────────────────────────────────────
# logging → 이벤트 버스 브리지 (Ui/qt_log_handler.py 대체).
# 레벨별 색은 프런트 CSS 클래스(log-*)가 담당한다.
# app.create_app()이 setup_manager_loggers(bus)를 불러 "system"/"llm" 로거에 핸들러를 붙이면,
# 이후 그 로거로 남긴 모든 기록이 EventBus "log" 이벤트가 되어 웹 UI 로그창에 흐른다.
# EN: Bridge from the logging module to the EventBus — BusLogHandler turns each record on the
#     "system"/"llm" loggers into a "log" event for the web log panel. Wired once by app.create_app()
#     via setup_manager_loggers(bus); colors are chosen client-side from the css class returned here.
# ──────────────────────────────────────────────────────────────────────────────
import logging

# INFO(20)와 WARNING(30) 사이의 성공 레벨 — 로그창에서 초록 계열로 렌더링된다.
SUCCESS_LEVEL = 25
logging.addLevelName(SUCCESS_LEVEL, "SUCCESS")

_FMT = logging.Formatter("[%(asctime)s][%(name)s][%(levelname)s] %(message)s", "%H:%M:%S")


def level_class(levelno: int) -> str:
    """로그 레벨 → 프런트 CSS 클래스명."""
    if levelno >= logging.CRITICAL: return "log-critical"
    if levelno >= logging.ERROR: return "log-error"
    if levelno >= logging.WARNING: return "log-warning"
    if levelno == SUCCESS_LEVEL: return "log-success"
    if levelno == logging.DEBUG: return "log-debug"
    return "log-info"


class BusLogHandler(logging.Handler):
    """로그 레코드를 이벤트 버스 log 이벤트로 발행한다. 어떤 실패도 밖으로 전파하지 않는다."""

    def __init__(self, bus, channel: str, level=logging.NOTSET):
        """bus: 발행할 EventBus. channel: 로그창 구분용 채널명("system"/"llm") — 페이로드에 그대로 실린다."""
        super().__init__(level=level)
        self.bus = bus
        self.channel = channel

    def emit(self, record: logging.LogRecord):
        """레코드 1건을 "log" 이벤트로 발행한다. 어느 스레드에서든 호출 가능(EventBus.publish가 스레드 안전)."""
        try:
            self.bus.publish("log", {
                "channel": self.channel,
                "level": record.levelno,
                "css": level_class(record.levelno),
                "message": self.format(record),
            })
        except Exception:
            self.handleError(record)


def setup_manager_loggers(bus) -> None:
    """system/llm 두 로거에 버스 핸들러를 부착한다 (ui_main._init_logging 대체).

    create_app()은 호출마다 새 EventBus를 만들 수 있다. 이미 BusLogHandler가
    부착돼 있으면 새로 추가하지 않고 그 핸들러의 bus만 최신 bus로 재바인딩한다
    (핸들러 중복 없이, 항상 마지막으로 setup한 bus가 이긴다)."""
    for name in ("system", "llm"):
        lg = logging.getLogger(name)
        lg.setLevel(logging.INFO)
        lg.propagate = False
        existing = next((h for h in lg.handlers if isinstance(h, BusLogHandler)), None)
        if existing is not None:
            existing.bus = bus
        else:
            h = BusLogHandler(bus, channel=name)
            h.setFormatter(_FMT)
            lg.addHandler(h)
