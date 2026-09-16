from Core.llm.providers.replay_store import ReplayStore


def test_remember_and_lookup_by_any_id():
    s = ReplayStore(max_entries=3)
    s.remember(["call_a", "call_b"], ["blk1", "blk2"])
    assert s.lookup(["call_a"]) == ["blk1", "blk2"]
    assert s.lookup(["call_b", "call_a"]) == ["blk1", "blk2"]
    assert s.lookup(["nope"]) is None
    assert s.lookup([]) is None


def test_eviction_keeps_most_recent():
    s = ReplayStore(max_entries=2)
    s.remember(["1"], "a"); s.remember(["2"], "b"); s.remember(["3"], "c")
    assert s.lookup(["1"]) is None and s.lookup(["2"]) == "b" and s.lookup(["3"]) == "c"


def test_remember_without_ids_is_noop():
    s = ReplayStore()
    s.remember([], "x")
    assert len(s) == 0


def test_remember_none_is_noop():
    s = ReplayStore()
    s.remember(None, "x")
    assert len(s) == 0 and s.lookup(None) is None


def test_concurrent_remember_and_lookup_do_not_raise():
    import threading
    s = ReplayStore(max_entries=8)
    errors = []

    def worker(n):
        try:
            for i in range(200):
                s.remember([f"{n}-{i}"], [n, i])
                s.lookup([f"{n}-{i}", f"{(n + 1) % 4}-{i}"])
        except Exception as e:                      # pragma: no cover — 실패 경로
            errors.append(e)

    threads = [threading.Thread(target=worker, args=(n,)) for n in range(4)]
    for t in threads: t.start()
    for t in threads: t.join()
    assert errors == [] and len(s) <= 8
