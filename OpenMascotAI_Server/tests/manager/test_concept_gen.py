# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_concept_gen.py
# 캐릭터 컨셉 자동 생성 — 프롬프트 빌더(순수)·게이트 테스트. llama-server는 띄우지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
from types import SimpleNamespace

import pytest

from Core.manager import concept_gen
from Core.runtime.ui_text import UiText, exc_tech


def test_build_messages_includes_only_filled_fields():
    msgs = concept_gen.build_messages(
        "루시아", "멜리사",
        {"traits": "다정함", "speech": "반말", "job": "", "likes": None})
    assert msgs[0]["role"] == "system"
    user = msgs[1]["content"]
    assert "캐릭터 이름: 루시아" in user
    assert "사용자 이름: 멜리사" in user
    assert "성격·특성: 다정함" in user
    assert "말투: 반말" in user
    assert "직업" not in user            # 빈 값 생략
    assert "좋아하는 것" not in user     # None 생략


def test_build_messages_forbids_placeholders_in_instruction():
    msgs = concept_gen.build_messages("루시아", "", {})
    assert "변수" in msgs[0]["content"] or "플레이스홀더" in msgs[0]["content"]
    assert "사용자 이름" not in msgs[1]["content"]   # 유저 이름 비면 생략


class _Proc:
    def __init__(self, alive): self.alive = alive


class _Sup:
    """감독자 대역 — procs(생존 여부)와 수명 잠금 여부(lifecycle_busy — 켜는 중·멈추는 중·다시 시작 중)."""
    lifecycle_busy = False

    def __init__(self, alive): self.procs = {"main": _Proc(alive), "llm": _Proc(False)}


def test_generate_rejects_while_server_running():
    with pytest.raises(concept_gen.ConceptGenBusy) as e:
        asyncio.run(concept_gen.generate({}, _Sup(alive=True), bus=None))
    assert e.value.code == "server_running" and "서버가 켜져 있으면" in str(e.value)


@pytest.mark.parametrize("name", ["main", "llm", "tts", "asr"])
def test_generate_rejects_while_any_supervised_process_is_alive(name):
    """로컬 모드 컨셉 만들기는 메인뿐 아니라 감독자의 프로세스(llm·tts·asr)가 하나라도 떠 있으면 거절한다 — 메인이 먼저 끝나 보조 서버만 남은 때도
    같다. 웹의 '서버가 켜져 있는가' 판정(js/service_state.js serverBusy)이 이 기준을 따른다(5c Task 2 품질 검토)."""
    sup = _Sup(alive=False)
    sup.procs["tts"], sup.procs["asr"] = _Proc(False), _Proc(False)
    sup.procs[name] = _Proc(True)
    with pytest.raises(concept_gen.ConceptGenBusy) as e:
        asyncio.run(concept_gen.generate({}, sup, bus=None))
    assert e.value.code == "server_running"


def test_generate_rejects_while_the_supervisor_holds_its_lifecycle_lock(monkeypatch):
    """로컬 모드 컨셉 만들기는 감독자가 수명 잠금을 쥔 동안(켜는 중·멈추는 중·다시 시작 중)에도 거절한다 — 다시 시작의 멈춤과 켜기 사이에는
    프로세스가 하나도 없어, 프로세스만 보면 그 틈에 임시 대화 엔진이 같은 LLAMA_PORT로 뜬다(5c Task 2 보강 재검토). 거절 모양은 서버가 켜져
    있을 때와 같다(웹이 [서버 잠시 멈추기]를 붙이고, 깨끗이 멈춘 프레임까지 막아 둔다). 생성은 시작하지 않는다."""
    monkeypatch.setattr(concept_gen, "_run_generation", lambda *a, **k: pytest.fail("수명 잠금 중에는 생성하지 않는다"))
    sup = _Sup(alive=False)
    sup.lifecycle_busy = True
    with pytest.raises(concept_gen.ConceptGenBusy) as e:
        asyncio.run(concept_gen.generate({}, sup, bus=None))
    assert e.value.code == "server_running" and "서버가 켜져 있으면" in str(e.value)
    assert not concept_gen.is_running()


def test_generate_rejects_in_the_restart_gap_of_a_real_supervisor(monkeypatch):
    """실제 감독자로 — 수명 잠금을 쥐었지만 프로세스는 하나도 없는 때(다시 시작의 정지 뒤·기동 전)에 로컬 컨셉 만들기가 거절되고, 잠금이
    풀리면 lifecycle_busy도 풀린다."""
    from Core.manager.supervisor import Supervisor
    monkeypatch.setattr(concept_gen, "_run_generation", lambda *a, **k: pytest.fail("다시 시작의 틈에는 생성하지 않는다"))

    async def run():
        sup = Supervisor(_Bus(), workdir=".")
        assert sup.lifecycle_busy is False
        async with sup._lock:
            assert sup.lifecycle_busy is True and not any(mp.alive for mp in sup.procs.values())
            with pytest.raises(concept_gen.ConceptGenBusy) as e:
                await concept_gen.generate({}, sup, bus=None)
            assert e.value.code == "server_running"
        assert sup.lifecycle_busy is False
    asyncio.run(run())


def test_generate_rejects_when_model_unset(monkeypatch):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", "")
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "")
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus=None))


class _Bus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


def test_generate_success_path_spawns_and_cleans_up(monkeypatch, tmp_path):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(sc.LLM, "LLM_CHARACTER_NAME", "루시아")

    killed = {"n": 0}

    class _FakeProc:
        returncode = None
        def terminate(self): killed["n"] += 1
        def kill(self): killed["n"] += 1
        async def wait(self): return 0

    # _spawn_llama는 (proc, decision)을 돌려준다 — 라벨·자동 여부가 진단에 쓰인다
    _DECISION = SimpleNamespace(backend=SimpleNamespace(label="Vulkan"), fallback_allowed=False)

    async def fake_spawn(api_key):
        return _FakeProc(), _DECISION

    async def fake_wait_ready(proc, label="", auto=False):
        return None

    calls = {"n": 0, "messages": [], "max_tokens": []}

    def fake_complete(messages, api_key, max_tokens=concept_gen.GEN_MAX_TOKENS):
        calls["n"] += 1
        calls["messages"].append(messages)
        calls["max_tokens"].append(max_tokens)
        return "당신은 루시아입니다."

    monkeypatch.setattr(concept_gen, "_spawn_llama", fake_spawn)
    monkeypatch.setattr(concept_gen, "_wait_ready", fake_wait_ready)
    monkeypatch.setattr(concept_gen, "_request_completion", fake_complete)

    bus = _Bus()
    out = asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert out == {"concept": "당신은 루시아입니다."}
    assert killed["n"] >= 1                              # 임시 프로세스 정리 보장
    # 검색 지시어 2회차 생성은 라우터 퇴역(2026-09-02)과 함께 제거 — completion은 정확히 1회
    assert calls["n"] == 1
    assert calls["max_tokens"] == [concept_gen.GEN_MAX_TOKENS]
    assert not hasattr(concept_gen, "build_search_messages")
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[0] == "loading" and stages[-1] == "done"
    assert "generating" in stages and "generating_search" not in stages


def test_generate_failure_still_cleans_up(monkeypatch, tmp_path):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")

    killed = {"n": 0}

    class _FakeProc:
        returncode = None
        def terminate(self): killed["n"] += 1
        def kill(self): killed["n"] += 1
        async def wait(self): return 0

    async def fake_spawn(api_key):
        return _FakeProc(), SimpleNamespace(backend=SimpleNamespace(label="Vulkan"),
                                            fallback_allowed=False)

    async def fake_wait_ready(proc, label="", auto=False):
        raise concept_gen.ConceptGenError("로드 실패")

    monkeypatch.setattr(concept_gen, "_spawn_llama", fake_spawn)
    monkeypatch.setattr(concept_gen, "_wait_ready", fake_wait_ready)

    bus = _Bus()
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert killed["n"] >= 1
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[-1] == "error"


def test_generate_spawn_failure_publishes_error_stage(monkeypatch, tmp_path):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")

    async def fake_spawn(api_key):
        raise concept_gen.ConceptGenError("바이너리 준비 실패")
    monkeypatch.setattr(concept_gen, "_spawn_llama", fake_spawn)

    bus = _Bus()
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[0] == "loading" and stages[-1] == "error"
    # 진행 문구는 detail_i18n을 싣는다(character.js tMsg) — 평문 예외는 None
    first = [p for t, p in bus.events if t == "concept_gen"][0]
    assert first["detail_i18n"] == {"tpl": "대화 모델을 불러오는 중", "args": []} and first["tech"] == ""
    assert [p for t, p in bus.events if t == "concept_gen"][-1]["detail_i18n"] is None


def test_wait_ready_exit_message_is_plain_and_keeps_the_backend_in_tech(monkeypatch):
    """자동 모드 로드 실패 — 쉬운 문구(실행 백엔드를 바꿔 보라는 할 일)는 템플릿(웹 tErr·tMsg가 번역), 백엔드 라벨·종료 코드는
    tech('▸ 자세히')에만(스펙 2026-10-13 control-panel-ui §6-2)."""
    from Core.runtime.ui_text import UiText, exc_text

    class _Dead:
        returncode = 1
    with pytest.raises(concept_gen.ConceptGenError) as ei:
        asyncio.run(concept_gen._wait_ready(_Dead(), "CUDA 13.3", auto=True))
    msg = exc_text(ei.value)
    assert isinstance(msg, UiText) and "실행 백엔드" in msg and "CUDA" not in msg
    assert ei.value.tech == "llama-server(CUDA 13.3) exit 1 (auto backend)"
    # 실행 백엔드는 대화 모델 탭 고급 카드 '그래픽카드 세부'의 칸 — 없어진 '고급 설정' 접기 상자가 아니라 가는 길과 카드 이름으로
    # 말한다(홈 최종 검토 후속 — 엔진 준비 실패 문구도 같다)
    for text in (msg, concept_gen._ENGINE_UNAVAILABLE):
        assert "'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 실행 백엔드" in text and "고급 설정의" not in text


def test_concept_errors_that_send_you_to_change_settings_say_apply_first():
    """컨셉 만들기는 저장된 설정으로 임시 대화 엔진을 띄운다 — 대화 모델 탭에서 무언가 바꾸라는 오류 문구는 [설정 적용]을 누른 뒤 다시
    해 보라고까지 말한다(바꾸기만 하고 다시 누르면 같은 오류가 되풀이된다 — 5a Task 1 품질 검토). API 키 문구도 같다 — 키는 [설정 적용] 때
    함께 저장된다(스펙 2026-10-13 control-panel-ui §5-2 — 예전 키 칸 옆 [키 저장]은 없어졌다, 계획 7)."""
    import ast
    from pathlib import Path

    tree = ast.parse(Path(concept_gen.__file__).read_text(encoding="utf-8"))
    texts = [n.args[0].value for n in ast.walk(tree)
             if isinstance(n, ast.Call) and isinstance(n.func, ast.Name) and n.func.id == "ui_text" and n.args
             and isinstance(n.args[0], ast.Constant) and isinstance(n.args[0].value, str)]
    pointing = [s for s in texts if "대화 모델 탭" in s]
    assert len(pointing) >= 9, pointing     # 검사가 비지 않게 — 모델 고르기 둘·파일·그래픽카드 선택·엔진·불러오다 멈춤 둘·시간 초과·API 키
    assert any("API 키" in s for s in pointing), "API 키 문구도 검사에 든다(계획 7)"
    for s in pointing:
        assert "[설정 적용]을 누" in s, f"[설정 적용] 단계가 없다 — {s}"


def test_spawn_llama_uses_full_context_and_api_key(monkeypatch, tmp_path):
    """-np 슬롯 분할 보정: -c는 llm_total_context(4096)로, --api-key는 요청 키로."""
    import Core.LlamaCpp.binaries as binaries
    import Core.LlamaCpp.server_args as server_args
    import Core.runtime.process_utils as process_utils
    import Core.runtime.server_config as sc
    from types import SimpleNamespace

    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")
    from Core.LlamaCpp.backends import VULKAN

    def fake_resolve(base, system=None, *, backend):
        if backend.name == "cuda":
            raise FileNotFoundError("없음")
        return SimpleNamespace(exe_path="llama-server.exe", bin_dir=str(tmp_path), env={},
                               backend=VULKAN)
    monkeypatch.setattr(binaries, "resolve_server_binary", fake_resolve)
    import Core.hardware.gpu_info as gpu_info
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(server_args, "resolve_model_files",
                        lambda *a, **kw: ("mmproj.gguf", "", ""))
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: True)

    captured = {}

    async def fake_exec(exe, *args, **kw):
        captured["args"] = list(args)
        return SimpleNamespace(returncode=None)
    monkeypatch.setattr(asyncio, "create_subprocess_exec", fake_exec)

    proc, decision = asyncio.run(concept_gen._spawn_llama("test-key"))
    assert proc is not None and decision.backend.name == "vulkan"
    args = captured["args"]
    ctx = int(args[args.index("-c") + 1])
    assert ctx == server_args.llm_total_context(4096)   # 슬롯 분할 보정
    assert args[args.index("--api-key") + 1] == "test-key"


def _spawn_env(monkeypatch, tmp_path):
    """_spawn_llama가 포트 확보 단계까지 가도록 바이너리·모델·GPU 조회를 대역으로 바꾼다."""
    import Core.LlamaCpp.binaries as binaries
    import Core.LlamaCpp.server_args as server_args
    import Core.hardware.gpu_info as gpu_info
    import Core.runtime.server_config as sc
    from Core.LlamaCpp.backends import VULKAN

    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(binaries, "resolve_server_binary",
                        lambda base, system=None, *, backend: SimpleNamespace(
                            exe_path="llama-server.exe", bin_dir=str(tmp_path), env={}, backend=VULKAN))
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(server_args, "resolve_model_files", lambda *a, **kw: ("mmproj.gguf", "", ""))

    async def fake_exec(exe, *args, **kw):
        return SimpleNamespace(returncode=None)
    monkeypatch.setattr(asyncio, "create_subprocess_exec", fake_exec)


def test_spawn_llama_frees_the_port_off_the_event_loop(monkeypatch, tmp_path):
    """포트 정리(force_free_port — 프로세스 조회·종료 대기로 수 초)는 이벤트 루프를 막지 않게 스레드에서 돈다."""
    import threading
    import Core.runtime.process_utils as process_utils
    _spawn_env(monkeypatch, tmp_path)
    seen = []
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: False)
    monkeypatch.setattr(process_utils, "force_free_port",
                        lambda port, retries=2: seen.append(threading.current_thread() is threading.main_thread()) or True)
    proc, _ = asyncio.run(concept_gen._spawn_llama("k"))
    assert proc is not None and seen == [False]


def test_spawn_llama_names_the_program_holding_the_port(monkeypatch, tmp_path):
    """남의 프로그램이 포트를 쥐고 있으면(우리 것만 끈다, S4 D1) 그 이름·PID를 실패 문구에 싣는다 — 무엇을 끄면 되는지 보이게."""
    import Core.runtime.process_utils as process_utils
    from Core.runtime.process_utils import PortHolder
    _spawn_env(monkeypatch, tmp_path)
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: False)
    monkeypatch.setattr(process_utils, "force_free_port", lambda port, retries=2: False)
    monkeypatch.setattr(process_utils, "port_conflict", lambda port: [PortHolder(4321, "other.exe", False)])
    with pytest.raises(concept_gen.ConceptGenError) as e:
        asyncio.run(concept_gen._spawn_llama("k"))
    msg = str(e.value)
    assert "other.exe" in msg and "PID" not in msg and "3982" not in msg      # 이름만 쉬운 문구에
    assert e.value.tech == "port 3982: other.exe(PID 4321)"                  # PID·포트는 '▸ 자세히'로
    assert e.value.args[0].i18n["tpl"] == ("다른 프로그램({0})이 대화 엔진이 쓰는 통로(포트)를 쓰고 있습니다 — 그 프로그램을 "
                                           "닫은 뒤 다시 시도하세요")


def test_spawn_llama_port_failure_without_known_holder_keeps_old_message(monkeypatch, tmp_path):
    import Core.runtime.process_utils as process_utils
    _spawn_env(monkeypatch, tmp_path)
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: False)
    monkeypatch.setattr(process_utils, "force_free_port", lambda port, retries=2: False)
    monkeypatch.setattr(process_utils, "port_conflict", lambda port: [])
    with pytest.raises(concept_gen.ConceptGenError, match="비우지 못했습니다") as e:
        asyncio.run(concept_gen._spawn_llama("k"))
    assert e.value.tech == "port 3982"


def test_spawn_llama_port_held_by_an_unnamed_program_does_not_name_it(monkeypatch, tmp_path):
    """포트를 쥔 프로그램의 이름을 하나도 읽지 못했으면(자리표시 이름뿐) '다른 프로그램(알 수 없는 프로그램)' 대신 통로를 비우지
    못했다는 문구로 — 진단 port_held와 같은 규칙. 자리표시 이름·PID는 tech에 템플릿째 남는다(웹이 이름을 번역)."""
    import Core.runtime.process_utils as process_utils
    from Core.runtime.process_utils import UNKNOWN_PROCESS_NAME, PortHolder
    _spawn_env(monkeypatch, tmp_path)
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: False)
    monkeypatch.setattr(process_utils, "force_free_port", lambda port, retries=2: False)
    monkeypatch.setattr(process_utils, "port_conflict", lambda port: [PortHolder(4321, UNKNOWN_PROCESS_NAME, False)])
    with pytest.raises(concept_gen.ConceptGenError, match="비우지 못했습니다") as e:
        asyncio.run(concept_gen._spawn_llama("k"))
    assert UNKNOWN_PROCESS_NAME not in str(e.value)
    assert e.value.tech == f"port 3982: {UNKNOWN_PROCESS_NAME}(PID 4321)"
    assert e.value.tech.i18n == {"tpl": "port {0}: {1}", "args": ["3982", {"tpl": "{0}", "args": [
        {"tpl": "{0}(PID {1})", "args": [{"tpl": UNKNOWN_PROCESS_NAME, "args": []}, "4321"]}]}]}


def test_request_completion_failure_is_plain_and_keeps_only_the_status_in_tech(monkeypatch):
    """생성 요청 실패 — 쉬운 문구, 원문은 tech(exc_tech: HTTP 오류는 상태 번호만 — 요청 주소를 싣지 않는다)."""
    import requests
    resp = requests.Response()
    resp.status_code = 500
    resp.url = "http://127.0.0.1:3982/v1/chat/completions"
    monkeypatch.setattr(requests, "post", lambda *a, **k: resp)
    with pytest.raises(concept_gen.ConceptGenError, match="컨셉을 만들지 못했습니다") as e:
        concept_gen._request_completion([], "k")
    assert e.value.tech == "HTTP 500"


def test_spawn_llama_missing_model_files_says_to_apply_and_keeps_the_reason_in_tech(monkeypatch, tmp_path):
    """모델 파일 검증 실패 — 컨셉 만들기는 저장된 설정을 읽으므로 다시 고른 뒤 [설정 적용]까지 안내하고, 같은 모델이면 빠진
    파일은 '자세히'(tech — 검증 사유 원문)에서 본다."""
    import Core.LlamaCpp.server_args as server_args
    _spawn_env(monkeypatch, tmp_path)

    def missing(*a, **kw):
        raise ValueError("mmproj 없음")
    monkeypatch.setattr(server_args, "resolve_model_files", missing)
    with pytest.raises(concept_gen.ConceptGenError) as e:
        asyncio.run(concept_gen._spawn_llama("k"))
    msg = str(e.value)
    assert "[설정 적용]" in msg and "'자세히'" in msg and "mmproj" not in msg
    assert e.value.tech == "mmproj 없음"


def test_spawn_llama_hides_the_console_window_when_the_panel_has_none(monkeypatch, tmp_path):
    """로그인으로 뜬 패널(pythonw — 묶음 S11 사용자 결정)은 콘솔 창이 없어 임시 llama-server도 창 없이 띄운다. 콘솔이 있으면
    creationflags를 넘기지 않는다(지금과 같다)."""
    import Core.runtime.process_utils as process_utils
    _spawn_env(monkeypatch, tmp_path)
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: True)
    seen = []

    async def fake_exec(exe, *args, **kw):
        seen.append(kw.get("creationflags", "없음"))
        return SimpleNamespace(returncode=None)
    monkeypatch.setattr(asyncio, "create_subprocess_exec", fake_exec)
    monkeypatch.setattr(process_utils, "console_child_flags", lambda: 0x08000000)
    asyncio.run(concept_gen._spawn_llama("k"))
    monkeypatch.setattr(process_utils, "console_child_flags", lambda: 0)
    asyncio.run(concept_gen._spawn_llama("k"))
    assert seen == [0x08000000, "없음"]


# ── 라우트: /api/character/generate, /api/server/start 상호배제 가드 ─────────
def test_generate_route_maps_errors(monkeypatch):
    from types import SimpleNamespace

    from fastapi import FastAPI
    from fastapi.testclient import TestClient

    from Core.manager.routes import character as character_routes

    async def busy(fields, supervisor, bus):
        raise concept_gen.ConceptGenBusy("서버 구동 중")
    monkeypatch.setattr(character_routes.concept_gen, "generate", busy)

    app = FastAPI()
    ctx = SimpleNamespace(supervisor=_Sup(alive=True), bus=_Bus())
    app.include_router(character_routes.build_router(ctx))
    client = TestClient(app)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409 and res.json()["code"] == "busy" and res.json()["tech"] == ""

    async def server_on(fields, supervisor, bus):
        raise concept_gen.ConceptGenBusy("서버가 켜져 있습니다", code="server_running")
    monkeypatch.setattr(character_routes.concept_gen, "generate", server_on)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409 and res.json()["code"] == "server_running"     # 웹이 [서버 잠시 멈추기]를 붙일 열쇠

    async def fail(fields, supervisor, bus):
        raise concept_gen.ConceptGenError("모델 미설정", tech=exc_tech(ValueError("x")))
    monkeypatch.setattr(character_routes.concept_gen, "generate", fail)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 400 and res.json()["detail"] == "모델 미설정" and res.json()["tech"] == "ValueError: x"
    assert res.json()["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["ValueError", "x"]}   # 원문 템플릿도(웹 '▸ 자세히' 번역)

    async def ok(fields, supervisor, bus):
        return {"concept": "당신은 루시아입니다."}
    monkeypatch.setattr(character_routes.concept_gen, "generate", ok)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 200 and res.json() == {"ok": True, "concept": "당신은 루시아입니다."}


def test_server_start_route_rejects_while_generating(monkeypatch):
    """로컬 모드 컨셉 생성 중에는 /api/server/start가 409로 거부돼야 한다 (상호배타 가드 — 임시 llama-server가 LLAMA_PORT를 쥔다)."""
    from types import SimpleNamespace

    from fastapi import FastAPI
    from fastapi.testclient import TestClient

    from Core.manager.routes import system as system_routes

    monkeypatch.setattr(system_routes.concept_gen, "local_running", lambda: True)

    calls = {"fire": 0}

    def fire(coro, label):
        calls["fire"] += 1
        coro.close()      # 호출되면 안 되지만, 혹시 몰라 코루틴 경고는 막아 둔다

    ctx = SimpleNamespace(
        supervisor=_Sup(alive=False), downloads=None, update_service=None, fire=fire)
    app = FastAPI()
    app.include_router(system_routes.build_router(ctx))
    client = TestClient(app)
    res = client.post("/api/server/start")
    assert res.status_code == 409
    assert calls["fire"] == 0


class _RoutedSup(_Sup):
    """시스템 라우터가 부르는 start/restart 코루틴을 가진 감독자 대역."""

    async def start(self): pass
    async def restart(self): pass


def _system_client():
    """/api/server/* 라우터만 올린 TestClient — 컨셉 생성 중 여부는 호출 쪽이 monkeypatch로 정하고, 예약된 일(ctx.fire)의 이름을 모은다."""
    from fastapi import FastAPI
    from fastapi.testclient import TestClient

    from Core.manager.routes import system as system_routes

    labels = []

    def fire(coro, label):
        labels.append(label)
        coro.close()

    ctx = SimpleNamespace(supervisor=_RoutedSup(alive=False), downloads=None, update_service=None, fire=fire)
    app = FastAPI()
    app.include_router(system_routes.build_router(ctx))
    return TestClient(app), labels


def test_server_restart_route_rejects_while_generating(monkeypatch):
    """로컬 모드 컨셉 생성 중에는 /api/server/restart도 409 — 꺼진 서버의 다시 시작은 곧 기동이라 임시 llama-server와 같은 LLAMA_PORT를 두고
    겹친다. /api/server/start와 같은 가드·같은 쉬운 문구이고, 문구는 시작·다시 시작 어느 쪽에도 맞게 쓴다("컨셉을 만드는 중입니다 — 끝난 뒤 다시
    해 보세요" — 예전 "끝난 뒤 서버를 시작하세요"는 다시 시작에 맞지 않았다). API 모드 생성(is_running만 참)은 그 포트를 쓰지 않아 막지 않고,
    생성이 아닐 때도 그대로 예약한다(5c Task 2 품질 검토·보강 재검토)."""
    from Core.manager.routes import system as system_routes

    monkeypatch.setattr(system_routes.concept_gen, "is_running", lambda: True)
    monkeypatch.setattr(system_routes.concept_gen, "local_running", lambda: True)
    client, labels = _system_client()
    restart = client.post("/api/server/restart")
    start = client.post("/api/server/start")
    assert restart.status_code == 409 and restart.json() == start.json(), "시작과 같은 문구"
    assert restart.json()["detail"] == "컨셉을 만드는 중입니다 — 끝난 뒤 다시 해 보세요"
    assert labels == [], "거절한 요청은 재시작·시작을 예약하지 않는다"

    monkeypatch.setattr(system_routes.concept_gen, "local_running", lambda: False)    # API 모드 생성 중(is_running은 참)
    client, labels = _system_client()
    assert client.post("/api/server/restart").json() == {"ok": True}
    assert client.post("/api/server/start").json() == {"ok": True}
    assert labels == ["서버 재시작", "서버 시작"], "API 모드 생성은 서버 시작·다시 시작을 막지 않는다"

    monkeypatch.setattr(system_routes.concept_gen, "is_running", lambda: False)
    client, labels = _system_client()
    assert client.post("/api/server/restart").json() == {"ok": True}
    assert client.post("/api/server/start").json() == {"ok": True}
    assert labels == ["서버 재시작", "서버 시작"]


def test_local_running_is_set_only_while_a_local_generation_runs(monkeypatch, tmp_path):
    """local_running()은 로컬 모드 생성이 도는 동안만 참이다 — generate가 생성 잠금 안에서 모드를 기록하고, 끝나면(실패해도) 내린다.
    서버 시작·다시 시작 가드(routes/system.py)가 이것을 본다(5c Task 2 보강 재검토)."""
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "m.gguf")
    seen = []

    async def local_ok(messages, bus):
        seen.append((concept_gen.is_running(), concept_gen.local_running()))
        return {"concept": "x"}

    async def local_fail(messages, bus):
        seen.append((concept_gen.is_running(), concept_gen.local_running()))
        raise concept_gen.ConceptGenError("실패")

    monkeypatch.setattr(concept_gen, "_run_generation", local_ok)
    assert asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus=None)) == {"concept": "x"}
    monkeypatch.setattr(concept_gen, "_run_generation", local_fail)
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus=None))
    assert seen == [(True, True), (True, True)]
    assert (concept_gen.is_running(), concept_gen.local_running()) == (False, False), "끝나면(실패해도) 내린다"


def test_local_running_stays_false_during_an_api_mode_generation(api_mode_cfg, monkeypatch):
    """API 모드 생성은 is_running()만 참이고 local_running()은 거짓 — 외부 서비스 호출은 LLAMA_PORT를 쓰지 않아 서버 시작·다시 시작을
    막지 않는다. 서버가 켜져 있거나 다시 시작 중(수명 잠금)이어도 API 모드는 만든다(스펙 4차 §4-2)."""
    from Core.llm.providers import oneshot
    seen = []

    def fake_once(messages, *, max_tokens, purpose="concept", timeout=60, temperature=None):
        seen.append((concept_gen.is_running(), concept_gen.local_running()))
        return "생성된 컨셉"
    monkeypatch.setattr(oneshot, "complete_once", fake_once)
    sup = _Sup(alive=True)
    sup.lifecycle_busy = True
    assert asyncio.run(concept_gen.generate({}, sup, bus=None)) == {"concept": "생성된 컨셉"}
    assert seen == [(True, False)]
    assert (concept_gen.is_running(), concept_gen.local_running()) == (False, False)


# ── API 모드(스펙 4차 §4-2): 임시 llama-server 없이 활성 프로바이더 1회 호출 ──────
@pytest.fixture
def api_mode_cfg(monkeypatch):
    """conftest의 autouse 로컬 강제 위에 API 모드를 덮는다(snapshot/_apply로 원복)."""
    import Core.runtime.server_config as sc
    snap = sc.snapshot()
    sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x"})
    yield sc
    sc._apply(snap)


def test_generate_api_mode_runs_while_server_alive_without_llama(api_mode_cfg, monkeypatch):
    from Core.llm.providers import oneshot
    monkeypatch.setattr(concept_gen, "_spawn_llama",
                        lambda *a, **k: pytest.fail("API 모드는 llama-server를 띄우지 않는다"))
    seen = {}

    def fake_once(messages, *, max_tokens, purpose="concept", timeout=60, temperature=None):
        seen["messages"] = messages
        seen["max_tokens"] = max_tokens
        seen["timeout"] = timeout
        seen["temperature"] = temperature
        return "생성된 컨셉"
    monkeypatch.setattr(oneshot, "complete_once", fake_once)
    bus = _Bus()
    out = asyncio.run(concept_gen.generate({"character_name": "루시아"}, _Sup(alive=True), bus))
    assert out == {"concept": "생성된 컨셉"}
    # API 경로는 2048(openai_compat.API_MAX_TOKENS[concept] 상한과 같음) — 로컬 1024와 별도 상수
    assert seen["max_tokens"] == concept_gen.API_GEN_MAX_TOKENS == 2048
    assert seen["temperature"] == concept_gen.GEN_TEMPERATURE
    assert seen["timeout"] == concept_gen.COMPLETE_TIMEOUT_S
    assert seen["messages"][0]["role"] == "system"
    assert "캐릭터 이름: 루시아" in seen["messages"][1]["content"]
    events = [p for t, p in bus.events if t == "concept_gen"]
    assert events[0]["stage"] == "api" and events[0]["detail"] == "openai · gpt-x"   # UI: "외부 API 호출 중… — openai · gpt-x"
    assert events[-1]["stage"] == "done"


def test_generate_api_mode_error_mapping(api_mode_cfg, monkeypatch):
    import requests

    from Core.llm.providers import base, oneshot

    def run(exc_or_text, match):
        monkeypatch.setattr(oneshot, "complete_once",
                            (lambda *a, **k: exc_or_text) if isinstance(exc_or_text, str)
                            else (lambda *a, **k: (_ for _ in ()).throw(exc_or_text)))
        bus = _Bus()
        with pytest.raises(concept_gen.ConceptGenError, match=match) as ei:
            asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
        last = [p for t, p in bus.events if t == "concept_gen"][-1]
        assert last["stage"] == "error" and last["detail"] == str(ei.value)   # detail = 사용자 문구 전체(로컬과 동일)
        assert last["tech"] == ei.value.tech                                   # 원문은 이벤트에도 같이
        # 원문이 템플릿(exc_tech·우리 문장)이면 tech_i18n으로 함께 간다(웹이 '▸ 자세히'를 번역) — 평문이면 None
        assert last["tech_i18n"] == (ei.value.tech.i18n if isinstance(ei.value.tech, UiText) else None)
        return ei.value

    # 키 없음/거부 — 쉬운 문구, 원인(401·403 구분)은 tech
    err = run(base.LLMUnauthorized("API 키가 거부되었습니다(HTTP 403)"), "API 키가 없거나 맞지 않습니다")
    assert err.tech == "API 키가 거부되었습니다(HTTP 403)" and "HTTP" not in str(err)
    run("", "비었")
    err = run(RuntimeError("HTTP 500 — boom"), "외부 서비스에 요청하지 못했습니다")
    assert err.tech == "RuntimeError: HTTP 500 — boom"
    assert err.tech.i18n == {"tpl": "{0}: {1}", "args": ["RuntimeError", "HTTP 500 — boom"]}   # exc_tech
    # HTTP 경로 requests.Timeout(180s)은 시간 초과 문구로
    run(requests.Timeout("read timed out"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 만들지 못했습니다")
    # own_transport(Anthropic) 어댑터의 시간 초과는 builtin TimeoutError — HTTP 경로와 같은 문구(요청 실패 아님)
    err = run(TimeoutError("Anthropic 요청 시간 초과"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 만들지 못했습니다")
    assert "요청하지 못했습니다" not in str(err)


def test_generate_api_mode_failure_never_puts_a_key_into_tech(api_mode_cfg, monkeypatch):
    """API 모드 실패의 원문(tech)도 연결 확인과 같은 규칙(Core/llm/key_safety)으로 키를 가린다 — oneshot이 싣는 서비스 오류
    본문의 가린 키(xa***Ab 꼴)나, 요청 주소에 그대로 보이는 저장된 키(연결 확인과 같은 자리에서 읽는다)가 있으면 예외 이름만.
    이벤트의 tech도 같다."""
    import requests

    from Core.llm.providers import oneshot
    from Core.runtime import secrets as key_store
    key = "zzPLAINsecret42"                                   # 흔한 키 모양이 아니다 — 저장된 키를 읽어야 가려진다
    key_store.set_api_key("openai", key)
    cases = [
        (RuntimeError('HTTP 400 — {"error":"Incorrect API key provided: zz***42. You can obtain an API key from the '
                      'console."}'), "외부 서비스에 요청하지 못했습니다"),
        (requests.ConnectTimeout("HTTPSConnectionPool(host='api.example.com', port=443): Max retries exceeded with url: "
                                 f"/v1/chat/completions?k={key}"), f"{concept_gen.COMPLETE_TIMEOUT_S}초 안에 만들지 못했습니다"),
    ]
    for exc, match in cases:
        def boom(*args, _exc=exc, **kwargs):
            raise _exc
        monkeypatch.setattr(oneshot, "complete_once", boom)
        bus = _Bus()
        with pytest.raises(concept_gen.ConceptGenError, match=match) as ei:
            asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
        assert ei.value.tech == type(exc).__name__
        last = [p for t, p in bus.events if t == "concept_gen"][-1]
        assert last["stage"] == "error" and last["tech"] == type(exc).__name__ and last["tech_i18n"] is None


def test_generate_api_mode_requires_model_id(api_mode_cfg, monkeypatch):
    api_mode_cfg._apply({**api_mode_cfg.snapshot(), "API_MODEL": ""})
    with pytest.raises(concept_gen.ConceptGenError, match="모델을 고르지 않았습니다"):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))


def test_generate_api_mode_publishes_error_stage_on_failure(api_mode_cfg, monkeypatch):
    from Core.llm.providers import oneshot
    monkeypatch.setattr(oneshot, "complete_once", lambda *a, **k: (_ for _ in ()).throw(RuntimeError("x")))
    bus = _Bus()
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert [p["stage"] for t, p in bus.events if t == "concept_gen"][-1] == "error"


# ── API 모드 실패 중 할 일이 다른 것(관리 패널 3b 후속 — 계획 8) ─────────────────────────────────────────────────────
def _http_failure(status):
    """oneshot이 올리는 꼴 — requests.HTTPError(응답 상태 번호)를 RuntimeError("HTTP nnn — …")로 감싼 예외."""
    import requests
    resp = requests.Response()
    resp.status_code = status
    try:
        raise requests.HTTPError(response=resp)
    except requests.HTTPError as e:
        try:
            raise RuntimeError(f"HTTP {status} — x") from e
        except RuntimeError as wrapped:
            return wrapped


class _StatusError(Exception):
    """Anthropic 어댑터가 감싸는 SDK 오류 대역 — status_code만 있다."""
    def __init__(self, status):
        super().__init__(f"status {status}")
        self.status_code = status


def _anthropic_failure(status):
    try:
        raise _StatusError(status)
    except _StatusError as e:
        try:
            raise RuntimeError(f"Anthropic 오류(HTTP {status}): x") from e
        except RuntimeError as wrapped:
            return wrapped


@pytest.mark.parametrize("make, expected", [
    (lambda: _http_failure(429), "사용 한도에 걸렸습니다"),
    (lambda: _http_failure(402), "사용 한도에 걸렸습니다"),
    (lambda: _anthropic_failure(429), "사용 한도에 걸렸습니다"),
    (lambda: _http_failure(404), "고른 모델을 찾지 못했습니다"),
    (lambda: _anthropic_failure(404), "고른 모델을 찾지 못했습니다"),
    (lambda: __import__("requests").ConnectionError("refused"), "인터넷 연결을 확인한 뒤"),
    (lambda: _http_failure(500), "잠시 뒤 다시 시도해 보세요"),
], ids=["quota-429", "quota-402", "quota-anthropic", "model-404", "model-anthropic", "network", "other-500"])
def test_generate_api_mode_failures_say_what_to_do(api_mode_cfg, monkeypatch, make, expected):
    """외부 서비스로 컨셉을 만들다 실패하면 할 일이 다른 것을 가른다 — 사용 한도(402·429)는 잔액·한도, 모델을 못 찾음(404)은 [연결 확인] 뒤 모델
    다시 고르기, 연결 실패는 인터넷 확인. 그 밖은 예전처럼 "잠시 뒤 다시"(관리 패널 3b 후속 — 예전에는 모두 "잠시 뒤 다시"였다). 원문은 tech."""
    from Core.llm.providers import oneshot
    exc = make()

    def boom(*args, **kwargs):
        raise exc

    monkeypatch.setattr(oneshot, "complete_once", boom)
    with pytest.raises(concept_gen.ConceptGenError, match=expected) as ei:
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))
    assert ei.value.tech and "HTTP" not in str(ei.value)


def _wrapped(cause, text):
    """어댑터가 감싸는 꼴 — cause를 원인으로 단 RuntimeError(text)."""
    try:
        raise cause
    except Exception as e:      # noqa: BLE001 — 원인을 달기만 한다
        try:
            raise RuntimeError(text) from e
        except RuntimeError as wrapped:
            return wrapped


def test_generate_api_mode_connection_failures_through_the_anthropic_sdk_say_check_the_internet(api_mode_cfg, monkeypatch):
    """8단계 검토 — Anthropic 어댑터의 연결 실패(RuntimeError ← anthropic.APIConnectionError)와 httpx 전송 오류(httpx.TransportError)도
    '연결 실패'(인터넷 확인)다 — 예전에는 requests·내장 ConnectionError만 보아 '그 밖'(잠시 뒤 다시)으로 빠졌다."""
    anthropic = pytest.importorskip("anthropic")
    httpx = pytest.importorskip("httpx")
    from Core.llm.providers import oneshot
    request = httpx.Request("POST", "https://api.anthropic.com/v1/messages")
    for exc in (_wrapped(anthropic.APIConnectionError(request=request), "Anthropic 연결 실패: x"),
                _wrapped(httpx.ConnectError("refused", request=request), "x"),
                httpx.ReadError("reset", request=request)):
        def boom(*args, **kwargs):
            raise exc

        monkeypatch.setattr(oneshot, "complete_once", boom)
        with pytest.raises(concept_gen.ConceptGenError, match="인터넷 연결을 확인한 뒤") as ei:
            asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))
        assert ei.value.tech, exc
    assert concept_gen._api_failure_kind(_wrapped(ValueError("x"), "y")) == ""      # 연결과 무관한 원인은 '그 밖' 그대로
