# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_gate.py
# ObserveGate 판정 규칙(스펙 2026-09-02 §3) — now_fn 주입으로 시간을 제어한다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate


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


# ── 프로세스 변경 (강한 이벤트) ────────────────────────────────────────────────

CODE = FrameMeta("Code", "observe.py - OpenMascotAI")
CODE_OTHER_FILE = FrameMeta("Code", "chat.py - OpenMascotAI")
CHROME = FrameMeta("chrome", "YouTube - Chromium")


def test_process_change_passes_without_hash_compare():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    d = gate.decide(CFG, CHROME, _hash_fn(0))               # 해시가 같아도 통과
    assert d.action == "pass" and d.rule == "process_change"
    assert d.distance is None and d.current_hash == 0       # 다음 틱 기준용 해시는 채운다


def test_process_compare_is_case_insensitive():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, FrameMeta("Chrome", "a"), 0, spoke=False)
    assert gate.decide(CFG, FrameMeta("chrome", "a"), _hash_fn(0)).rule == "hash"


def test_title_change_in_same_process_uses_hash():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    assert gate.decide(CFG, CODE_OTHER_FILE, _hash_fn(0)).rule == "hash"


def test_process_rule_skipped_on_first_tick_and_without_meta():
    gate = ObserveGate(now_fn=Clock())
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "pass"    # last_process 없음
    gate.commit(CFG, NO_META, 0, spoke=False)                       # 메타 없는 커밋
    assert gate.last_process is None
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "hash"    # 여전히 비교 대상 없음


def test_empty_process_with_title_is_not_a_process_change():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    d = gate.decide(CFG, FrameMeta("", "some title"), _hash_fn(0))
    assert d.rule == "hash"
    gate.commit(CFG, FrameMeta("", "some title"), 0, spoke=False)
    assert gate.last_process == "Code"                              # 빈 프로세스명은 기준을 덮지 않는다


def test_budget_beats_process_change():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, CODE, 0, spoke=True)
    assert gate.decide(CFG, CHROME, _hash_fn(0xFFFF)).rule == "budget"


# ── 동적 창 추론 ──────────────────────────────────────────────────────────────

def _pass_ticks(gate, clock, meta, n, start_hash=0):
    """서로 충분히 다른 해시로 n번 통과·커밋한다."""
    h = start_hash
    for _ in range(n):
        h ^= (1 << 20) - 1                                   # 매번 20비트 뒤집기 → 거리 20
        d = gate.decide(CFG, meta, _hash_fn(h))
        assert d.action == "pass", d
        gate.commit(CFG, meta, d.current_hash, spoke=False)
        clock.advance(5)


def test_three_consecutive_passes_mark_window_dynamic_and_cool_down():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    calls = []
    d = gate.decide(CFG, CHROME, _hash_fn(0xABCD, calls))
    assert d.action == "drop" and d.rule == "dynamic_cooldown"
    assert calls == []                                       # 쿨다운 폐기도 해시를 계산하지 않는다


def test_dynamic_window_recools_after_every_single_pass():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)                      # 동적 창 판정 + 쿨다운 120s
    clock.advance(120)
    d = gate.decide(CFG, CHROME, _hash_fn(0xF0F0F0))         # 만료 후 1회 통과
    assert d.action == "pass"
    gate.commit(CFG, CHROME, d.current_hash, spoke=False)
    clock.advance(5)
    assert gate.decide(CFG, CHROME, _hash_fn(0x0F0F0F)).rule == "dynamic_cooldown"


def test_hash_drop_resets_streak_but_keeps_dynamic_flag():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 2)                      # streak 2
    assert gate.decide(CFG, CHROME, _hash_fn(gate.last_hash)).rule == "hash"   # streak 0
    _pass_ticks(gate, clock, CHROME, 2)                      # 다시 2 — 아직 동적 아님
    d = gate.decide(CFG, CHROME, _hash_fn(0xFFFF00))         # 직전 0과 거리 16
    assert d.action == "pass"
    # 동적 판정 후에는 hash 폐기가 있어도 플래그가 남아 다음 통과 1회에 재쿨다운
    gate.commit(CFG, CHROME, d.current_hash, spoke=False)    # streak 3 → dynamic
    clock.advance(120)
    assert gate.decide(CFG, CHROME, _hash_fn(gate.last_hash)).rule == "hash"
    d2 = gate.decide(CFG, CHROME, _hash_fn(0x0000FF))        # 0xFFFF00과 거리 24
    gate.commit(CFG, CHROME, d2.current_hash, spoke=False)
    clock.advance(5)
    assert gate.decide(CFG, CHROME, _hash_fn(0x111111)).rule == "dynamic_cooldown"


def test_different_title_is_a_separate_window_key():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    other = FrameMeta("chrome", "다른 영상 - Chromium")
    assert gate.decide(CFG, other, _hash_fn(0xFF00FF00)).action == "pass"   # 직전 0xFFFFF와 거리 20


def test_process_change_overrides_dynamic_cooldown():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    d = gate.decide(CFG, CODE, _hash_fn(0))
    assert d.rule == "process_change"
    gate.commit(CFG, CODE, 0, spoke=False)
    clock.advance(5)
    # 영상 창으로 되돌아오면 프로세스 변경으로 한 번은 통과한다 (창 키 쿨다운은 그 뒤 다시 적용)
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "process_change"


def test_window_table_is_capped_at_50_keys():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    for i in range(60):
        meta = FrameMeta("app", f"title {i}")
        d = gate.decide(CFG, meta, _hash_fn(0xFFFFFF if i % 2 else 0))   # 매번 거리 24 → 전부 통과
        assert d.action == "pass"
        gate.commit(CFG, meta, d.current_hash, spoke=False)
    assert len(gate._windows) == 50
    assert "app|title 0" not in gate._windows and "app|title 59" in gate._windows


def test_without_meta_only_budget_and_hash_apply():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, NO_META, 5)                     # 동적 창 판정 없음
    assert gate.decide(CFG, NO_META, _hash_fn(0)).action == "pass"          # 직전 0xFFFFF와 거리 20
    assert gate._windows == {}


# ── 리뷰 반영 (2026-09-02) ────────────────────────────────────────────────────

def test_process_change_passes_do_not_count_toward_dynamic():
    """A↔B를 번갈아 써도(매번 process_change 통과) 어느 창도 동적 창이 되지 않는다."""
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, CODE, 0, spoke=False)
    for _ in range(4):
        for meta in (CHROME, CODE):
            d = gate.decide(CFG, meta, _hash_fn(0))
            assert d.rule == "process_change"
            gate.commit(CFG, meta, d.current_hash, spoke=False, rule=d.rule)
            clock.advance(5)
    # 이제 CODE에 머무르며 내용이 바뀌면 쿨다운 없이 통과해야 한다
    d = gate.decide(CFG, CODE, _hash_fn(0xFFFFFF))
    assert d.rule == "pass"


def test_window_key_normalizes_process_case():
    assert FrameMeta("Chrome", "A").key == "chrome|A"
    assert FrameMeta("chrome", "A").key == "chrome|A"


def test_lru_refresh_on_commit_keeps_recent_key():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    def tick(meta, i):
        d = gate.decide(CFG, meta, _hash_fn(0xFFFFFF if i % 2 else 0))
        assert d.action == "pass"
        gate.commit(CFG, meta, d.current_hash, spoke=False, rule=d.rule)
    first = FrameMeta("app", "first")
    tick(first, 0)
    for i in range(1, 50):
        tick(FrameMeta("app", f"other {i}"), i)          # 표가 꽉 찬다(50)
    tick(first, 50)                                      # first를 다시 커밋 → 최근으로
    for i in range(51, 61):
        tick(FrameMeta("app", f"late {i}"), i)           # 10개 더 → 가장 오래된 other 1..10이 밀려난다
    assert "app|first" in gate._windows
    assert "app|other 1" not in gate._windows and "app|late 60" in gate._windows


# ── server_config 배선 ────────────────────────────────────────────────────────

def test_gate_config_from_llm_reads_all_five_settings():
    from types import SimpleNamespace
    llm = SimpleNamespace(OBSERVE_HASH_THRESHOLD=7, OBSERVE_SPEAK_COOLDOWN_SEC=60,
                          OBSERVE_SPEAK_MAX_PER_HOUR=20, OBSERVE_DYNAMIC_PASS_COUNT=5,
                          OBSERVE_DYNAMIC_COOLDOWN_SEC=30)
    cfg = GateConfig.from_llm(llm)
    assert cfg == GateConfig(hash_threshold=7, speak_cooldown_sec=60.0, speak_max_per_hour=20,
                             dynamic_pass_count=5, dynamic_cooldown_sec=30.0)


def test_gate_config_from_llm_falls_back_to_defaults():
    from types import SimpleNamespace
    assert GateConfig.from_llm(SimpleNamespace()) == GateConfig()
