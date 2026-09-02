# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_gate.py
# ObserveGate 판정 규칙(스펙 2026-09-02 §3) — now_fn 주입으로 시간을 제어한다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate


class Clock:
    def __init__(self, t=1000.0):
        self.t = t

    def __call__(self):
        return self.t

    def advance(self, sec):
        self.t += sec


def _hash_fn(value, calls=None):
    """dHash 계산 콜러블 스텁 — 호출 횟수를 calls 리스트에 남긴다."""
    def fn():
        if calls is not None:
            calls.append(value)
        return value
    return fn


CFG = GateConfig(hash_threshold=10, speak_cooldown_sec=180, speak_max_per_hour=8,
                 dynamic_pass_count=3, dynamic_cooldown_sec=120)
NO_META = FrameMeta()


# ── dHash 규칙 (기존 동작 재현) ────────────────────────────────────────────────

def test_first_tick_passes_and_fills_current_hash():
    gate = ObserveGate(now_fn=Clock())
    d = gate.decide(CFG, NO_META, _hash_fn(0b1010))
    assert d.action == "pass" and d.rule == "pass"
    assert d.distance is None and d.current_hash == 0b1010


def test_similar_frame_dropped_by_hash_and_state_untouched():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 0, spoke=False)
    d = gate.decide(CFG, NO_META, _hash_fn(0b111))        # 거리 3 < 10
    assert d.action == "drop" and d.rule == "hash" and d.distance == 3
    assert gate.last_hash == 0                             # 폐기 프레임으로 기준을 갱신하지 않는다


def test_changed_frame_passes_with_distance():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 0, spoke=False)
    d = gate.decide(CFG, NO_META, _hash_fn((1 << 12) - 1))  # 거리 12 ≥ 10
    assert d.action == "pass" and d.rule == "pass" and d.distance == 12
    assert d.current_hash == (1 << 12) - 1


def test_commit_updates_last_hash():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 42, spoke=False)
    assert gate.last_hash == 42


# ── 발화 예산 ──────────────────────────────────────────────────────────────────

def test_cooldown_after_speak_drops_without_hashing():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=True)
    calls = []
    clock.advance(179)
    d = gate.decide(CFG, NO_META, _hash_fn(0xFFFF, calls))
    assert d.action == "drop" and d.rule == "budget"
    assert calls == []                                     # 예산 폐기는 PIL 디코드를 아낀다
    assert d.current_hash is None


def test_cooldown_expires_after_configured_seconds():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=True)
    clock.advance(180)
    d = gate.decide(CFG, NO_META, _hash_fn(0xFFFF))
    assert d.action == "pass"


def test_speak_without_flag_does_not_start_cooldown():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=False)
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).rule == "pass"


def test_hourly_cap_blocks_ninth_speak_until_first_expires():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    for _ in range(8):
        gate.commit(CFG, NO_META, 0, spoke=True)
        clock.advance(200)                                 # 쿨다운(180)은 매번 지난다
    assert gate.budget_remaining(CFG) == 0
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).rule == "budget"
    # 첫 발화(t=1000)가 3600초 밖으로 나가는 순간 한 자리가 난다
    clock.t = 1000.0 + 3600.0
    assert gate.budget_remaining(CFG) == 1
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).action == "pass"


def test_budget_remaining_counts_down():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    assert gate.budget_remaining(CFG) == 8
    gate.commit(CFG, NO_META, 0, spoke=True)
    assert gate.budget_remaining(CFG) == 7
