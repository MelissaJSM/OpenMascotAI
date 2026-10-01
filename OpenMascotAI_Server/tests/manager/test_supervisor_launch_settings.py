# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_supervisor_launch_settings.py
# 감독자가 기억하는 "이번 기동" 정보(검토 S8 #5·#6) — 메인 서버를 띄울 때의 설정 스냅샷(launch_settings: 재시작 판정은
# 실행 중이면 이것과 비교한다)과 이번 기동의 비밀값(child_secret_values: TTS·ASR 키에 메인 llama-server 키까지 — 진단 묶음이
# 로그에서 글자 그대로 가린다). 실제 자식 프로세스는 띄우지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

import pytest

import Core.runtime.server_config as server_config
from Core.manager.supervisor import Supervisor
from .test_supervisor import _bus_with_loop, _capture_spawn, _stub_llm_resolvers


@pytest.fixture(autouse=True)
def _restore_globals():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def _stub_start_steps(sup, monkeypatch, seen):
    """_start_locked의 무거운 단계를 대역으로 — 포트 검사·환경·서비스별 기동·상태 폴링."""
    monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
    monkeypatch.setattr(sup, "_prepare_environment", lambda: {})
    monkeypatch.setattr(sup, "_pick_python_exe", lambda: "python")
    monkeypatch.setattr(sup, "_poll_health_ready", lambda: None)

    async def ok(*a, **kw):
        seen.append(dict(sup.launch_settings() or {}))      # 자식을 띄우는 시점에 이미 기억돼 있어야 한다
        return True

    for name in ("_start_llm", "_start_tts", "_start_asr", "_start_main"):
        monkeypatch.setattr(sup, name, ok)


def test_launch_settings_are_remembered_when_the_server_starts(monkeypatch):
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert sup.launch_settings() is None                      # 아직 띄운 적 없음
        server_config._apply({**server_config.snapshot(), "CHARACTER_CONCEPT": "기동 때 컨셉"})
        seen = []
        _stub_start_steps(sup, monkeypatch, seen)
        await sup._start_locked()
        launched = sup.launch_settings()
        assert launched == server_config.snapshot() and launched["CHARACTER_CONCEPT"] == "기동 때 컨셉"
        assert seen and all(s["CHARACTER_CONCEPT"] == "기동 때 컨셉" for s in seen)
        # 띄운 뒤 설정이 바뀌어도(재시작 전) 기억한 값은 그대로 — 복사본이다
        server_config._apply({**server_config.snapshot(), "CHARACTER_CONCEPT": "나중 컨셉"})
        assert sup.launch_settings()["CHARACTER_CONCEPT"] == "기동 때 컨셉"
        launched_copy = sup.launch_settings()
        launched_copy["CHARACTER_CONCEPT"] = "바깥에서 고침"
        assert sup.launch_settings()["CHARACTER_CONCEPT"] == "기동 때 컨셉"
    asyncio.run(run())


def test_child_secret_values_include_the_main_llama_key(monkeypatch):
    """메인 llama-server 기동 키(LLAMA_API_KEY)도 이번 기동의 비밀값이다 — 새 기동 준비가 지운다."""
    async def run():
        _stub_llm_resolvers(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        _capture_spawn(sup, monkeypatch)
        env = {}
        assert await sup._start_llm(env, {}) is True
        key = env["LLAMA_API_KEY"]
        sup._child_api_keys["TTS_API_KEY"] = "t" * 64
        assert key in sup.child_secret_values() and "t" * 64 in sup.child_secret_values()
        sup._prepare_environment()
        assert key not in sup.child_secret_values() and sup.child_secret_values() == []
    asyncio.run(run())
