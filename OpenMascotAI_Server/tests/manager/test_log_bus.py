import logging

import pytest

from Core.manager.log_bus import SUCCESS_LEVEL, BusLogHandler, level_class, setup_manager_loggers

_MANAGER_LOGGER_NAMES = ("system", "llm")


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


@pytest.fixture
def reset_manager_loggers():
    """setup_manager_loggers()가 건드리는 전역 system/llm 로거 상태를 스냅샷·복원한다.
    복원 없이 두면 테스트가 끝나도 죽은 FakeBus에 묶인 핸들러가 남아 다른 테스트의
    로그를 삼키거나 caplog에 영향을 줄 수 있다."""
    snapshot = {}
    for name in _MANAGER_LOGGER_NAMES:
        lg = logging.getLogger(name)
        snapshot[name] = (list(lg.handlers), lg.propagate, lg.level)
    yield
    for name in _MANAGER_LOGGER_NAMES:
        lg = logging.getLogger(name)
        handlers, propagate, level = snapshot[name]
        lg.handlers = handlers
        lg.propagate = propagate
        lg.setLevel(level)


def test_level_class_mapping():
    assert level_class(logging.CRITICAL) == "log-critical"
    assert level_class(logging.ERROR) == "log-error"
    assert level_class(logging.WARNING) == "log-warning"
    assert level_class(SUCCESS_LEVEL) == "log-success"
    assert level_class(logging.INFO) == "log-info"
    assert level_class(logging.DEBUG) == "log-debug"


def test_handler_publishes_formatted_record():
    bus = FakeBus()
    h = BusLogHandler(bus, channel="system")
    h.setFormatter(logging.Formatter("[%(name)s] %(message)s"))
    rec = logging.LogRecord("system", logging.ERROR, __file__, 1, "boom", None, None)
    h.emit(rec)
    assert bus.events == [("log", {
        "channel": "system", "level": logging.ERROR,
        "css": "log-error", "message": "[system] boom",
    })]


def test_setup_attaches_system_and_llm_loggers(reset_manager_loggers):
    bus = FakeBus()
    setup_manager_loggers(bus)
    assert logging.getLogger("system").propagate is False
    assert logging.getLogger("system").level == logging.INFO
    logging.getLogger("system").info("hello-system")
    logging.getLogger("llm").warning("hello-llm")
    channels = [p["channel"] for _, p in bus.events]
    assert "system" in channels and "llm" in channels
    # 중복 부착 방지: 두 번 불러도 핸들러가 늘지 않는다
    n = len(logging.getLogger("system").handlers)
    setup_manager_loggers(bus)
    assert len(logging.getLogger("system").handlers) == n


def test_setup_rebinds_existing_handler_to_latest_bus(reset_manager_loggers):
    # create_app()이 호출마다 새 EventBus를 만드는 시나리오 재현: 두 번째 setup 이후에는
    # 마지막 bus로만 이벤트가 가야 하고, 핸들러가 늘어나서도 안 된다(첫 bus는 죽은 채 방치됨).
    bus1 = FakeBus()
    bus2 = FakeBus()
    setup_manager_loggers(bus1)
    n = len(logging.getLogger("system").handlers)

    setup_manager_loggers(bus2)
    assert len(logging.getLogger("system").handlers) == n

    logging.getLogger("system").info("hello-system")
    logging.getLogger("llm").warning("hello-llm")

    assert bus1.events == []
    channels2 = [p["channel"] for _, p in bus2.events]
    assert "system" in channels2 and "llm" in channels2


def test_emit_never_propagates_publish_failure():
    """로깅이 애플리케이션을 죽이면 안 된다 — 버스 발행이 터져도 emit은 조용히 끝난다.

    (구 Ui/qt_log_handler.QtLogHandler.emit의 계약 복원. 이벤트 루프가 닫힌 종료
     시점처럼 publish가 던지는 순간이 실제로 존재한다.)"""
    class BoomBus:
        def publish(self, type_, payload):
            raise RuntimeError("bus is gone")

    handler = BusLogHandler(BoomBus(), channel="system")
    handler.setFormatter(logging.Formatter("%(message)s"))
    record = logging.LogRecord("system", logging.ERROR, __file__, 1,
                               "터져도 되는 메시지", None, None)

    errors = []
    handler.handleError = lambda rec: errors.append(rec)

    handler.emit(record)          # 예외가 밖으로 새면 안 된다

    assert errors == [record], "실패는 handleError로 흡수되어야 한다"
