"""관찰 비용 가드(스펙 3차 §3) — 시간당 슬라이딩 상한·하루 예산·0=무제한·로컬 무검사·로그 1회."""
import pytest

import Core.runtime.server_config as server_config
from Core.observe.guard import ObserveApiGuard, WINDOW_SEC


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def _api(limit=20, budget=0):
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m",
                          "OBSERVE_API_CALLS_PER_HOUR": limit, "API_DAILY_TOKEN_BUDGET": budget})


def test_local_mode_never_blocks():
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local", "OBSERVE_API_CALLS_PER_HOUR": 1})
    g = ObserveApiGuard(today_tokens=lambda: 10**9)
    for t in range(5):
        assert g.allow(now=float(t)) == (True, "")
        g.note_call(now=float(t))


def test_local_mode_note_call_trims_window():
    """로컬 모드는 allow()가 _trim()을 타지 않으므로 note_call() 스스로 창 밖 항목을 정리해야 한다(무한 누적 방지)."""
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local"})
    g = ObserveApiGuard(today_tokens=lambda: 0)
    now = 0.0
    for _ in range(13):                                      # 2시간 넘게, 10분 간격으로 관찰 호출을 흉내
        assert g.allow(now=now) == (True, "")                # allow()는 local 조기 반환 경로를 타고 _trim() 없이도 항상 허용
        g.note_call(now=now)
        now += 600.0
    assert now > 2 * 3600.0                                  # 시뮬레이션한 경과 시간이 창(1시간)의 2배를 넘었는지 확인
    assert len(g._calls) <= WINDOW_SEC // 600.0 + 1           # 창(1시간) 안에 들어오는 호출 수로만 유지된다


def test_hourly_sliding_limit():
    _api(limit=2)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    assert g.allow(0.0)[0]
    g.note_call(0.0)
    assert g.allow(1.0)[0]
    g.note_call(1.0)
    ok, reason = g.allow(2.0)
    assert not ok and reason == "hourly_limit"
    ok, _ = g.allow(3600.5)
    assert ok                                               # 첫 호출(t=0)만 창 밖으로 나감, t=1은 아직 안
    g.note_call(3600.5)
    ok, reason = g.allow(3600.6)
    assert not ok and reason == "hourly_limit"              # t=1 + t=3600.5 = 2회로 다시 상한


def test_daily_budget():
    _api(limit=0, budget=1000)
    g = ObserveApiGuard(today_tokens=lambda: 999)
    assert g.allow(0.0)[0]
    g = ObserveApiGuard(today_tokens=lambda: 1000)
    assert g.allow(0.0) == (False, "daily_budget")


def test_zero_means_unlimited():
    _api(limit=0, budget=0)
    g = ObserveApiGuard(today_tokens=lambda: 10**9)
    for t in range(50):
        assert g.allow(float(t))[0]
        g.note_call(float(t))


def test_log_once_per_reason_per_hour(capsys):
    _api(limit=1)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    g.allow(0.0)
    g.note_call(0.0)
    for t in (1.0, 2.0, 3.0):
        g.allow(t)
    out = capsys.readouterr().out
    assert out.count("⏸️ 관찰 정지") == 1
    g.allow(3700.0)                                          # 창이 비어 재개
    assert "▶️ 관찰 재개" in capsys.readouterr().out


def test_snapshot_shape():
    _api(limit=20, budget=5000)
    g = ObserveApiGuard(today_tokens=lambda: 1234)
    g.note_call(0.0)
    s = g.snapshot(now=10.0)
    assert s == {"paused": False, "reason": "", "calls_last_hour": 1, "limit_per_hour": 20,
                 "budget": 5000, "used_today": 1234}


def test_snapshot_recomputes_paused_from_current_state():
    """상한 도달로 정지됐어도 창이 비면 새 allow() 틱 없이 snapshot(now)만으로 paused가 풀린다(최종 리뷰 2)."""
    _api(limit=1)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    g.allow(0.0)
    g.note_call(0.0)
    assert g.allow(1.0) == (False, "hourly_limit")
    s = g.snapshot(now=2.0)
    assert s["paused"] is True and s["reason"] == "hourly_limit" and s["calls_last_hour"] == 1
    s = g.snapshot(now=61 * 60.0)                           # allow()를 다시 부르지 않았다
    assert s["paused"] is False and s["reason"] == "" and s["calls_last_hour"] == 0


def test_snapshot_reports_daily_budget_without_allow():
    _api(limit=0, budget=1000)
    g = ObserveApiGuard(today_tokens=lambda: 1000)
    s = g.snapshot(now=0.0)
    assert s["paused"] is True and s["reason"] == "daily_budget" and s["used_today"] == 1000


def test_admit_counts_only_allowed_calls():
    """admit() = allow() + 허용이면 note_call() — 관찰 틱이 스레드에서 한 번에 부른다(판정과 적립 사이에 다른 틱이 못 낀다)."""
    _api(limit=2)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    assert g.admit(now=0.0) == (True, "") and g.admit(now=1.0) == (True, "")
    assert g.admit(now=2.0) == (False, "hourly_limit")
    assert g.snapshot(now=3.0)["calls_last_hour"] == 2          # 막힌 틱은 적립하지 않는다


def test_concurrent_admit_and_snapshot_never_exceed_the_limit():
    """allow()·snapshot()이 이벤트 루프 밖(스레드)으로 나가 동시에 돈다(보고서 A1 #14) — 창 정리 경합으로 예외가 나거나
    상한을 넘겨 적립하지 않는다."""
    import threading
    _api(limit=50)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    errors, admitted = [], []

    def admit_many():
        for _ in range(40):
            try:
                if g.admit()[0]:
                    admitted.append(1)
            except Exception as e:      # noqa: BLE001 — 경합 예외를 모은다
                errors.append(e)

    def snapshot_many():
        for _ in range(200):
            try:
                g.snapshot()
            except Exception as e:      # noqa: BLE001
                errors.append(e)

    threads = [threading.Thread(target=admit_many) for _ in range(4)] + [threading.Thread(target=snapshot_many)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    assert errors == []
    assert len(admitted) == 50 and g.snapshot()["calls_last_hour"] == 50
