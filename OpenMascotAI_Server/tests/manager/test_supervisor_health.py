import asyncio
from types import SimpleNamespace

import Core.runtime.server_config as server_config
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor


def make_sup():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return Supervisor(bus, workdir=".")


def fake_procs(sup, main=False, llm=False, tts=False):
    """실제 프로세스 없이 alive 여부만 흉내낸다 (폴 루프는 .alive만 본다)."""
    for name, alive in (("main", main), ("llm", llm), ("tts", tts)):
        sup.procs[name] = SimpleNamespace(alive=alive)


async def noop_probe(*a, **k):
    pass


class FakeResp:
    def __init__(self, status_code, payload=None, json_raises=False):
        self.status_code = status_code
        self._payload = payload or {}
        self._json_raises = json_raises

    def json(self):
        if self._json_raises:
            raise ValueError("본문이 JSON이 아님")
        return self._payload


class FakeClient:
    """httpx.AsyncClient 대역 — get()이 정해둔 응답을 주거나 예외를 던진다."""

    def __init__(self, resp):
        self._resp = resp

    async def get(self, url):
        if isinstance(self._resp, Exception):
            raise self._resp
        return self._resp


def test_apply_health_ready():
    async def run():
        sup = make_sup()
        sup._overall = "running(booting)"
        sup._apply_main_health(ok=True)
        assert sup.snapshot()["in"] == "running(ready)"
        assert sup.snapshot()["overall"] == "running(process)"
    asyncio.run(run())


def test_apply_health_booting_keeps_restarting():
    async def run():
        sup = make_sup()
        sup._overall = "restarting"
        sup._apply_main_health(ok=False)
        assert sup.snapshot()["in"] == "running(booting)"
        assert sup.snapshot()["overall"] == "restarting"   # restarting은 booting으로 강등 금지
    asyncio.run(run())


def test_apply_hb_states():
    async def run():
        sup = make_sup()
        sup._apply_hb(reachable=True, active=True)
        assert sup.snapshot()["out"] == "running(ready)"
        sup._apply_hb(reachable=True, active=False)
        assert sup.snapshot()["out"] == "running(idle)"
        sup._apply_hb(reachable=False, active=False)
        assert sup.snapshot()["out"] == "running(booting)"
    asyncio.run(run())


def test_apply_llama_health():
    async def run():
        sup = make_sup()
        sup._apply_llama_health("llm", ok=True)
        assert sup.snapshot()["llm"] == "running"
        sup._apply_llama_health("llm", ok=False)
        assert sup.snapshot()["llm"] == "booting"          # 503=모델 로딩 중
    asyncio.run(run())


def test_probe_asr_health_updates_state_like_llm():
    """ASR도 llama-server형 공용 프로브를 탄다 — /health 200이면 running, 그 외는 booting."""
    async def run():
        sup = make_sup()
        sup.procs["asr"] = SimpleNamespace(alive=True)
        gen = sup._generation
        await asyncio.wait_for(
            sup._probe_asr(FakeClient(FakeResp(200)), "http://x/health", gen), timeout=5)
        assert sup.snapshot()["asr"] == "running"
        await asyncio.wait_for(
            sup._probe_asr(FakeClient(FakeResp(503)), "http://x/health", gen), timeout=5)
        assert sup.snapshot()["asr"] == "booting"
        await asyncio.wait_for(
            sup._probe_asr(FakeClient(OSError("연결 거부")), "http://x/health", gen), timeout=5)
        assert sup.snapshot()["asr"] == "booting"
    asyncio.run(run())


def test_probe_asr_untouched_when_process_absent():
    """비활성화(프로세스 없음)면 ASR 프로브가 disabled 표시를 한 글자도 건드리지 않는다."""
    async def run():
        sup = make_sup()
        sup._service["asr"] = "disabled"
        before = sup.snapshot()
        await asyncio.wait_for(
            sup._probe_asr(FakeClient(FakeResp(200)), "http://x/health", sup._generation),
            timeout=5)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_poll_loop_stops_on_generation_change():
    """구세대 폴 태스크는 새 세션 상태를 덮지 않는다 (취소 지연 대비 세대 가드)."""
    async def run():
        sup = make_sup()
        sup._generation = 5
        sup._overall = "running(process)"
        before = sup.snapshot()
        # 세대 4(구세대) 폴 루프 — 상태를 한 글자도 건드리지 않고 즉시 끝나야 한다.
        await asyncio.wait_for(sup._poll_loop(0.01, 4), timeout=5)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_poll_loop_dead_main_marks_stopped():
    """폴링 중 main이 조용히 사라지면 in/out/audio를 stopped로 내리고 끝난다."""
    async def run():
        sup = make_sup()
        sup._overall = "running(process)"
        for k in ("in", "out", "audio"):
            sup._service[k] = "running(ready)"
        await asyncio.wait_for(sup._poll_loop(0.01, sup._generation), timeout=5)
        snap = sup.snapshot()
        assert snap["overall"] == "stopped"
        assert snap["in"] == snap["out"] == snap["audio"] == "stopped"
    asyncio.run(run())


def test_poll_loop_dead_main_keeps_error_state():
    """오류 teardown과 경합해도 '오류 발생'을 stopped로 덮지 않는다 (I1 계약 보호)."""
    async def run():
        sup = make_sup()
        sup._mark_error_hint()
        sup._set_overall("오류 발생")
        before = sup.snapshot()
        await asyncio.wait_for(sup._poll_loop(0.01, sup._generation), timeout=5)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_unexpected_exit_cancels_poller_before_lock(monkeypatch):
    """오류 표시 직후 락을 기다리는 동안 폴러가 error를 running으로 되돌리면 안 된다 (I1)."""
    async def run():
        # 정지 경로는 수퍼바이저(_stop_locked)와 ManagedProcess.stop 양쪽에서 포트를 정리한다.
        monkeypatch.setattr("Core.manager.supervisor.force_free_port",
                            lambda port, retries=2: True)
        monkeypatch.setattr("Core.manager.managed_process.force_free_port",
                            lambda port, retries=2: True)
        monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
        sup = make_sup()
        sup._set_overall("running(process)")

        started = asyncio.Event()

        async def greedy_poll():
            started.set()
            while True:   # 폴러가 매 틱 running으로 덮어쓰는 상황
                sup._service["tts"] = "running"
                sup._service["audio"] = "running"
                sup._service["llm"] = "running"
                await asyncio.sleep(0)

        sup._poll_task = asyncio.create_task(greedy_poll())
        await started.wait()

        # 다른 작업이 락을 보유 중 → _handle_unexpected_exit가 락에서 대기한다.
        await sup._lock.acquire()
        t = asyncio.create_task(sup._handle_unexpected_exit())
        await asyncio.sleep(0.2)          # 폴러가 되돌릴 시간을 충분히 준다
        snap = sup.snapshot()
        assert snap["tts"] == "error" and snap["audio"] == "error" and snap["llm"] == "error"
        assert snap["overall"] == "오류 발생"

        sup._lock.release()
        await asyncio.wait_for(t, timeout=20)
        assert sup.snapshot()["overall"] == "오류 발생"
    asyncio.run(run())


def test_poll_loop_survives_probe_exception():
    """프로브 하나가 터져도 루프가 죽지 않고 다음 틱이 계속 돈다."""
    async def run():
        sup = make_sup()
        fake_procs(sup, main=True)
        ticks = {"n": 0}

        async def boom(*a, **k):
            raise RuntimeError("프로브 폭발")

        async def counter(*a, **k):
            ticks["n"] += 1
            if ticks["n"] >= 3:
                sup._generation += 1      # 루프 종료 조건

        sup._probe_main = boom
        sup._probe_hb = counter
        sup._probe_llm = noop_probe
        sup._probe_tts = noop_probe
        sup._probe_audio = noop_probe

        await asyncio.wait_for(sup._poll_loop(0, sup._generation), timeout=5)
        assert ticks["n"] == 3
    asyncio.run(run())


def test_poll_loop_publishes_once_per_changed_tick():
    """무변화 틱은 이벤트 0건, 변화 틱은 정확히 1건만 발행한다 (틱 배치)."""
    async def run():
        sup = make_sup()
        q = sup.bus.subscribe()
        fake_procs(sup, main=True)
        seen = []
        ticks = {"n": 0}

        async def probe(*a, **k):
            ticks["n"] += 1
            seen.append(q.qsize())        # 이 틱 진입 시점까지 쌓인 status 이벤트 수
            if ticks["n"] == 3:
                sup._service["in"] = "running(ready)"   # 이 틱에서만 상태 변화
            if ticks["n"] == 4:
                sup._generation += 1      # 루프 종료 조건

        sup._probe_main = probe
        sup._probe_hb = noop_probe
        sup._probe_llm = noop_probe
        sup._probe_tts = noop_probe
        sup._probe_audio = noop_probe

        await asyncio.wait_for(sup._poll_loop(0.01, sup._generation), timeout=5)
        assert seen[:3] == [0, 0, 0]      # 무변화 2틱 동안 0건
        assert seen[3] == 1               # 변화 틱에 정확히 1건
        await asyncio.sleep(0.05)
        assert q.qsize() == 1             # 종료 틱은 추가 발행 없음
    asyncio.run(run())


def test_probe_main_ignores_stale_generation():
    """구세대 프로브 응답은 상태를 한 글자도 건드리지 않는다."""
    async def run():
        sup = make_sup()
        sup._generation = 5
        fake_procs(sup, main=True)
        sup._overall = "running(process)"
        before = sup.snapshot()
        await asyncio.wait_for(
            sup._probe_main(FakeClient(FakeResp(200)), "http://x/health", 4), timeout=5)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_probe_audio_keeps_error_when_main_dead():
    """main이 죽은 뒤의 audio 프로브는 오류 표시를 stopped로 덮지 않는다."""
    async def run():
        sup = make_sup()
        fake_procs(sup, main=False)
        sup._service["audio"] = "error"
        sup._overall = "오류 발생"
        before = sup.snapshot()
        await asyncio.wait_for(sup._probe_audio(sup._generation), timeout=5)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_probe_hb_non200_and_bad_json_are_booting():
    """비200 응답과 본문 파싱 실패는 모두 booting으로 떨어진다."""
    async def run():
        sup = make_sup()
        fake_procs(sup, main=True)
        gen = sup._generation

        await asyncio.wait_for(
            sup._probe_hb(FakeClient(FakeResp(500)), "http://x/hb/state", gen), timeout=5)
        assert sup.snapshot()["out"] == "running(booting)"

        sup._service["out"] = "running(ready)"
        await asyncio.wait_for(
            sup._probe_hb(FakeClient(FakeResp(200, json_raises=True)),
                          "http://x/hb/state", gen), timeout=5)
        assert sup.snapshot()["out"] == "running(booting)"

        sup._service["out"] = "running(ready)"
        await asyncio.wait_for(
            sup._probe_hb(FakeClient(OSError("연결 거부")), "http://x/hb/state", gen), timeout=5)
        assert sup.snapshot()["out"] == "running(booting)"
    asyncio.run(run())
