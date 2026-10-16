"""Supervisor API 모드(스펙 §6) — llm 프로세스 미생성, 포트·env 생략, 램프/라벨, ASR 독자 백엔드 결정."""
import asyncio
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
from Core.manager import supervisor_launch
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def _api(monkeypatch, key="k"):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x"})
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: key)


async def _sup():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return Supervisor(bus, workdir=".")


def test_snapshot_carries_provider_mode_and_api_label(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        snap = sup.snapshot()
        assert snap["provider_mode"] == "api"
        assert snap["llm_backend"] == {"active": "api", "label": "API · openai · gpt-x",
                                       "label_i18n": {"tpl": "API · {0} · {1}", "args": ["openai", "gpt-x"]},
                                       "reason": "", "reason_i18n": None}
    asyncio.run(go())


def test_snapshot_local_mode_unchanged(monkeypatch):
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "local"})
        sup = await _sup()
        snap = sup.snapshot()
        assert snap["provider_mode"] == "local"
        assert snap["llm_backend"] == {"active": None, "label": "", "reason": "", "reason_i18n": None}
    asyncio.run(go())


def test_start_llm_api_without_key_marks_error_but_continues(monkeypatch):
    async def go():
        _api(monkeypatch, key=None)
        sup = await _sup()
        env = {"LLAMA_API_KEY": "stale"}
        assert await sup._start_llm_api(env) is True
        assert "LLAMA_API_KEY" not in env
        assert sup.snapshot()["llm"] == "error"
        assert "저장돼 있지 않습니다" in sup.snapshot()["llm_backend"]["reason"]
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요", "args": []}
        # 폴러가 받은 health detail_i18n도 reason_i18n으로 이어진다
        sup._apply_api_health({"status": "unauthorized", "detail": "API 키 거부(HTTP 401)",
                               "detail_i18n": {"tpl": "API 키 거부(HTTP {0})", "args": ["401"]}})
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키 거부(HTTP {0})", "args": ["401"]}
        sup._apply_api_health({"status": "down", "detail": "ConnectionError: x"})
        assert sup.snapshot()["llm_backend"] == {**sup.snapshot()["llm_backend"], "reason": "ConnectionError: x",
                                                 "reason_i18n": None}
        assert sup.llm_backend_decision is None
    asyncio.run(go())


def test_start_llm_api_with_key_is_booting(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        assert await sup._start_llm_api({}) is True
        assert sup.snapshot()["llm"] == "booting"
    asyncio.run(go())


def test_start_llm_api_looks_up_key_by_key_preset(monkeypatch):
    """openai_responses는 openai 키를 공유한다(프리셋 표 key_preset) — 램프 판정도 그 이름으로 조회해야 한다."""
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai_responses", "API_MODEL": "gpt-x"})
        from Core.runtime import secrets
        asked = []
        monkeypatch.setattr(secrets, "get_api_key", lambda preset: asked.append(preset) or "k")
        sup = await _sup()
        assert await sup._start_llm_api({}) is True
        assert asked == ["openai"] and sup.snapshot()["llm"] == "booting"
    asyncio.run(go())


def test_start_locked_skips_llm_process_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        called = []
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_pick_python_exe", lambda: "python")

        async def fake_llm(env, env_llm): called.append("llm"); return True
        async def fake_api(env): called.append("api"); return True
        async def fake_tts(env, py): called.append("tts"); return True
        async def fake_asr(env): called.append("asr"); return True
        async def fake_main(env, py): called.append("main"); return False   # 폴링 시작 전에 멈춘다
        monkeypatch.setattr(sup, "_start_llm", fake_llm)
        monkeypatch.setattr(sup, "_start_llm_api", fake_api)
        monkeypatch.setattr(sup, "_start_tts", fake_tts)
        monkeypatch.setattr(sup, "_start_asr", fake_asr)
        monkeypatch.setattr(sup, "_start_main", fake_main)
        await sup._start_locked()
        assert called == ["api", "tts", "asr", "main"]
    asyncio.run(go())


def test_restart_without_a_key_stays_restarting_until_a_starting_lamp(monkeypatch):
    """8단계 검토 — 다시 시작의 기동에서 키가 없는 API 모드의 대화 모델 램프(error)는 웹 launching()이 '켜는 중'으로 보지 않는다. 그 프레임에서
    "restarting"을 내리면 다음 램프까지 홈이 '서버가 꺼져 있습니다'+[시작]으로 깜빡였다 — 그 프레임은 아직 "restarting"이고, 다음 '켜는 중'
    램프(목소리 booting)와 같은 프레임에서 내린다."""
    async def go():
        _api(monkeypatch, key=None)
        sup = await _sup()
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_pick_python_exe", lambda: "python")

        async def fake_tts(env, py):
            sup._set_service("tts", "booting")
            return True

        async def fake_asr(env): return True
        async def fake_main(env, py): return False   # 폴링 시작 전에 멈춘다
        monkeypatch.setattr(sup, "_start_tts", fake_tts)
        monkeypatch.setattr(sup, "_start_asr", fake_asr)
        monkeypatch.setattr(sup, "_start_main", fake_main)
        frames = []
        monkeypatch.setattr(sup, "_publish", lambda: frames.append(
            (sup.snapshot()["overall"], sup.snapshot()["llm"], sup.snapshot()["tts"])))
        sup._set_overall_quiet("restarting")
        await sup._start_locked()
        error = next(i for i, frame in enumerate(frames) if frame[1] == "error")
        assert all(overall == "restarting" for overall, _llm, _tts in frames[:error + 1]), frames
        assert frames[error + 1] == ("stopped", "error", "booting"), frames
        assert sup._restart_lamp_pending is False
    asyncio.run(go())


def test_a_first_start_without_a_key_publishes_the_error_lamp_as_before(monkeypatch):
    """다시 시작이 아닌 처음 켜기는 예전 그대로 — 키 없는 대화 모델 램프(error)가 바로 나가고 overall은 "stopped"(내릴 "restarting"이 없다)."""
    async def go():
        _api(monkeypatch, key=None)
        sup = await _sup()
        frames = []
        monkeypatch.setattr(sup, "_publish", lambda: frames.append((sup.snapshot()["overall"], sup.snapshot()["llm"])))
        assert await sup._start_llm_api({}) is True
        assert frames == [("stopped", "error")]
    asyncio.run(go())


def test_startup_ports_skip_llama_port_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        server_config._apply({**server_config.snapshot(), "TTS_MODE": 0, "ASR_ENABLED": False})
        sup = await _sup()
        checked = []
        monkeypatch.setattr(supervisor_launch, "is_port_free", lambda h, p: checked.append(p) or True)
        assert sup._check_and_free_startup_ports() is True
        assert server_config.PORTS.LLAMA_PORT not in checked
        assert sup.port in checked
    asyncio.run(go())


def test_environment_has_no_llama_url_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        env = sup._prepare_environment()
        assert "LLAMA_SERVER_URL" not in env and "LLAMA_SERVER_MODEL" not in env
        assert "TTS_SERVER_URL" in env
    asyncio.run(go())


def test_asr_decides_own_backend_when_llm_decision_missing(monkeypatch, tmp_path):
    async def go():
        _api(monkeypatch)
        server_config._apply({**server_config.snapshot(), "ASR_ENABLED": True, "ASR_GPU_INDEX": -1, "GPU_INDEX": "0"})
        sup = await _sup()
        sup.llm_backend_decision = None
        binary = SimpleNamespace(exe_path="llama-server.exe", bin_dir=".")
        decision = SimpleNamespace(binary=binary, backend=SimpleNamespace(name="vulkan", label="Vulkan"),
                                   reason="자동", error="", gpus=())
        seen = {}

        def fake_decide(base_dir, system, setting, gpu_csv, all_gpus, resolve):
            seen["csv"] = gpu_csv
            return decision
        monkeypatch.setattr(supervisor_launch.backend_select, "decide", fake_decide)
        monkeypatch.setattr(supervisor_launch.gpu_info, "get_all_vram_info", lambda: [])
        # 모델 파일 존재 검사는 실제 임시 파일로 통과시킨다(os.path.exists를 전역 패치하지 않는다)
        m = tmp_path / "m.gguf"; m.write_bytes(b"x")
        mm = tmp_path / "mm.gguf"; mm.write_bytes(b"x")
        monkeypatch.setattr("Core.speech.asr.model_paths", lambda model: (str(m), str(mm)))
        monkeypatch.setattr(supervisor_launch.backend_select, "apply_backend_env",
                            lambda env, d, csv, gpus, b: dict(env))
        spawned = {}

        async def fake_spawn(name, program, args, cwd, env):
            spawned["name"] = name; spawned["program"] = program; return True
        monkeypatch.setattr(sup, "_spawn", fake_spawn)
        assert await sup._start_asr({}) is True
        assert spawned["name"] == "asr" and spawned["program"] == "llama-server.exe"
        assert seen["csv"] == "0"          # ASR_GPU_INDEX=-1이면 LLM.GPU_INDEX를 선호 GPU로 쓴다
    asyncio.run(go())


def test_api_probe_runs_on_first_tick_then_every_60(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        calls = []
        monkeypatch.setattr("Core.llm.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: (calls.append(1) or {"status": "ok"})))
        gen = sup._generation
        for _ in range(61):
            await sup._probe_llm_any(None, "http://unused", gen)
        assert len(calls) == 2
        assert sup.snapshot()["llm"] == "running" and sup.snapshot()["llm_backend"]["reason"] == ""
    asyncio.run(go())


def test_api_probe_unauthorized_sets_error_with_hint(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        monkeypatch.setattr("Core.llm.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: {"status": "unauthorized", "detail": "API 키 거부(HTTP 401)"}))
        await sup._probe_llm_any(None, "http://unused", sup._generation)
        assert sup.snapshot()["llm"] == "error"
        assert sup.snapshot()["llm_backend"]["reason"] == "API 키 거부(HTTP 401)"
    asyncio.run(go())


def test_api_probe_ignores_stale_generation(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        monkeypatch.setattr("Core.llm.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: {"status": "ok"}))
        await sup._probe_llm_any(None, "http://unused", sup._generation - 1)
        assert sup.snapshot()["llm"] == "stopped"
    asyncio.run(go())


def test_local_probe_path_unchanged(monkeypatch):
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "local"})
        sup = await _sup()
        hit = []
        async def fake(client, url, generation): hit.append(url)
        monkeypatch.setattr(sup, "_probe_llm", fake)
        await sup._probe_llm_any(None, "http://llm/health", sup._generation)
        assert hit == ["http://llm/health"]
    asyncio.run(go())


def test_stop_locked_keeps_llama_port_in_api_mode(monkeypatch):
    """API 모드에선 LLAMA_PORT가 우리 것이 아니다 — 정지 시 그 포트를 쓰는 무관한 프로세스를 죽이지 않는다.
    켠 서비스(여기선 TTS) 포트 정리는 그대로다 — 꺼진 서비스 포트는 정지 때도 건드리지 않으므로(보고서 D1) TTS를 켜 둔다."""
    async def go():
        _api(monkeypatch)
        monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
        sup = await _sup()
        freed = []
        for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                    "Core.manager.supervisor_launch"):
            monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: freed.append(port) or True)
        await sup._stop_locked()
        assert server_config.PORTS.LLAMA_PORT not in freed
        assert server_config.PORTS.TTS_PORT in freed          # 다른 포트 정리는 그대로
    asyncio.run(go())


def test_stop_locked_frees_llama_port_in_local_mode(monkeypatch):
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "local"})
        sup = await _sup()
        freed = []
        for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                    "Core.manager.supervisor_launch"):
            monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: freed.append(port) or True)
        await sup._stop_locked()
        assert server_config.PORTS.LLAMA_PORT in freed
    asyncio.run(go())
