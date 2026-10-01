# ──────────────────────────────────────────────────────────────────────────────
# tests/speech/test_tts_launcher.py
# TTS 기동 래퍼(Core/speech/tts_launcher.py, 보안 부록 S9) — 제어 라우트(/control·/set_*)를 떼고, 기동마다 받은 키를
# Authorization: Bearer로 요구하며, api_v2를 직접 실행할 때와 같은 작업 폴더·sys.argv·sys.path[0]으로 불러온다.
# 실제 api_v2.py(모델 적재)는 쓰지 않는다 — 같은 모양의 가짜 FastAPI 앱·가짜 api_v2.py로 본다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from Core.speech import tts_launcher

KEY = "k" * 64
AUTH = {"Authorization": f"Bearer {KEY}"}


def _fake_tts_app():
    app = FastAPI()

    @app.get("/control")
    async def control(command: str = None):
        return {"ran": command}

    @app.get("/tts")
    async def tts_get(text: str = ""):
        return {"text": text}

    @app.post("/tts")
    async def tts_post():
        return {"ok": True}

    @app.get("/set_refer_audio")
    async def set_refer_audio(refer_audio_path: str = None):
        return {"set": refer_audio_path}

    @app.get("/set_gpt_weights")
    async def set_gpt(weights_path: str = None):
        return {"set": weights_path}

    @app.get("/set_sovits_weights")
    async def set_sovits(weights_path: str = None):
        return {"set": weights_path}

    return app


def test_strip_control_routes_removes_control_and_set_routes_only():
    app = _fake_tts_app()
    removed = tts_launcher.strip_control_routes(app)
    assert sorted(removed) == ["/control", "/set_gpt_weights", "/set_refer_audio", "/set_sovits_weights"]
    paths = [getattr(r, "path", "") for r in app.router.routes]
    assert "/tts" in paths and not any(tts_launcher.is_control_route(p) for p in paths)


def test_guarded_app_requires_the_launch_key():
    app = _fake_tts_app()
    tts_launcher.strip_control_routes(app)
    c = TestClient(tts_launcher.BearerKeyMiddleware(app, KEY))
    assert c.get("/tts", params={"text": "a"}).status_code == 401
    assert c.get("/tts", headers={"Authorization": "Bearer wrong"}).status_code == 401
    assert c.get("/tts", headers={"Authorization": KEY}).status_code == 401
    assert c.post("/tts").status_code == 401
    assert c.get("/tts", params={"text": "a"}, headers=AUTH).json() == {"text": "a"}
    assert c.get("/tts", headers={"Authorization": f"bearer {KEY}"}).status_code == 200
    assert c.post("/tts", headers=AUTH).json() == {"ok": True}


@pytest.mark.parametrize("path", ["/control?command=exit", "/control?command=restart",
                                  "/set_refer_audio?refer_audio_path=x.wav", "/set_gpt_weights", "/set_sovits_weights"])
def test_control_routes_are_gone_even_with_the_key(path):
    app = _fake_tts_app()
    tts_launcher.strip_control_routes(app)
    c = TestClient(tts_launcher.BearerKeyMiddleware(app, KEY))
    assert c.get(path).status_code == 401
    assert c.get(path, headers=AUTH).status_code == 404


def test_guard_passes_lifespan_through():
    from contextlib import asynccontextmanager
    events = []

    @asynccontextmanager
    async def lifespan(app):
        events.append("startup")
        yield
        events.append("shutdown")

    app = FastAPI(lifespan=lifespan)
    with TestClient(tts_launcher.BearerKeyMiddleware(app, KEY)):
        pass
    assert events == ["startup", "shutdown"]


def test_guard_refuses_an_empty_key():
    with pytest.raises(ValueError):
        tts_launcher.BearerKeyMiddleware(_fake_tts_app(), "")


# ── api_v2를 원래와 같은 조건으로 불러오기 ────────────────────────────────────

FAKE_API_V2 = '''
import argparse
import os
import sys

from fastapi import FastAPI

SEEN = {"cwd": os.getcwd(), "argv": list(sys.argv), "path0": sys.path[0], "name": __name__, "file": __file__}
parser = argparse.ArgumentParser()
parser.add_argument("-a", "--bind_addr", type=str, default="127.0.0.1")
parser.add_argument("-p", "--port", type=int, default=9880)
parser.add_argument("-d", "--device", type=str, default="auto")
args = parser.parse_args()
host = args.bind_addr
port = args.port
APP = FastAPI()


@APP.get("/control")
async def control(command: str = None):
    return {"ran": command}


@APP.get("/tts")
async def tts(text: str = ""):
    return {"text": text}


@APP.get("/set_refer_audio")
async def set_refer_audio(refer_audio_path: str = None):
    return {"set": refer_audio_path}


if __name__ == "__main__":
    raise SystemExit("the launcher must not run the direct-start block")
'''


@pytest.fixture
def fake_tts_dir(tmp_path, monkeypatch):
    """가짜 Lib/GptSoVits(api_v2.py)를 만들고, 불러오기가 바꾸는 작업 폴더·sys.argv·sys.path·sys.modules를 원래대로 되돌린다."""
    folder = tmp_path / "GptSoVits"
    folder.mkdir()
    (folder / "api_v2.py").write_text(FAKE_API_V2, encoding="utf-8")
    saved_path = list(sys.path)
    monkeypatch.chdir(tmp_path)
    monkeypatch.setattr(sys, "argv", ["launcher.py", "-a", "127.0.0.1", "-p", "4595", "-d", "cpu"])
    yield folder
    sys.path[:] = saved_path
    sys.modules.pop("api_v2", None)


def test_load_api_v2_matches_a_direct_run(fake_tts_dir):
    script = str(fake_tts_dir / "api_v2.py")
    module = tts_launcher.load_api_v2(script, ["-a", "127.0.0.1", "-p", "4595", "-d", "cpu"])
    seen = module.SEEN
    assert os.path.normcase(seen["cwd"]) == os.path.normcase(str(fake_tts_dir))
    assert seen["argv"] == [script, "-a", "127.0.0.1", "-p", "4595", "-d", "cpu"]
    assert os.path.normcase(seen["path0"]) == os.path.normcase(str(fake_tts_dir))
    assert seen["name"] == "api_v2" and os.path.normcase(seen["file"]) == os.path.normcase(script)
    assert (module.host, module.port) == ("127.0.0.1", 4595)
    assert sys.modules["api_v2"] is module


def test_load_api_v2_replaces_the_launcher_folder_at_the_head_of_sys_path(fake_tts_dir):
    """스크립트로 띄우면 sys.path[0]이 런처 폴더(Core/speech)다 — 그 폴더 모듈이 TTS 쪽 이름을 가리지 않게 TTS 폴더로 바꾼다."""
    launcher_dir = os.path.dirname(os.path.abspath(tts_launcher.__file__))
    sys.path.insert(0, launcher_dir)
    tts_launcher.load_api_v2(str(fake_tts_dir / "api_v2.py"), [])
    assert os.path.normcase(sys.path[0]) == os.path.normcase(str(fake_tts_dir))
    assert os.path.normcase(launcher_dir) not in [os.path.normcase(p) for p in sys.path[:2]]


def test_main_serves_the_guarded_app_with_the_same_bind(fake_tts_dir, monkeypatch):
    import uvicorn
    captured = {}
    monkeypatch.setattr(uvicorn, "run", lambda **kw: captured.update(kw))
    monkeypatch.setattr(tts_launcher, "API_V2_PATH", str(fake_tts_dir / "api_v2.py"))
    monkeypatch.setenv(tts_launcher.KEY_ENV, KEY)

    assert tts_launcher.main(["-a", "127.0.0.1", "-p", "4595", "-d", "cpu"]) == 0

    assert (captured["host"], captured["port"], captured["workers"]) == ("127.0.0.1", 4595, 1)
    c = TestClient(captured["app"])
    assert c.get("/tts", params={"text": "x"}).status_code == 401
    assert c.get("/tts", params={"text": "x"}, headers=AUTH).json() == {"text": "x"}
    assert c.get("/control", params={"command": "exit"}, headers=AUTH).status_code == 404


def test_main_without_key_does_not_load_api_v2(monkeypatch, capsys):
    monkeypatch.delenv(tts_launcher.KEY_ENV, raising=False)

    def must_not_load(*args, **kwargs):
        raise AssertionError("api_v2 must not be loaded without a key")

    monkeypatch.setattr(tts_launcher, "load_api_v2", must_not_load)
    assert tts_launcher.main(["-p", "4595"]) != 0
    assert tts_launcher.KEY_ENV in capsys.readouterr().out


def test_main_reports_a_missing_api_v2(monkeypatch, tmp_path, capsys):
    monkeypatch.setenv(tts_launcher.KEY_ENV, KEY)
    monkeypatch.setattr(tts_launcher, "API_V2_PATH", str(tmp_path / "nope" / "api_v2.py"))
    assert tts_launcher.main([]) != 0
    assert "api_v2.py" in capsys.readouterr().out


def test_launcher_imports_only_the_standard_library_before_api_v2():
    """api_v2보다 먼저 다른 패키지를 불러오면 원래 실행과 import 순서가 달라진다 — 모듈 머리는 표준 라이브러리만."""
    import ast
    with open(tts_launcher.__file__, encoding="utf-8") as f:
        tree = ast.parse(f.read())
    names = set()
    for node in tree.body:
        if isinstance(node, ast.Import):
            names.update(a.name.split(".")[0] for a in node.names)
        elif isinstance(node, ast.ImportFrom):
            names.add((node.module or "").split(".")[0])
    assert names and names <= set(sys.stdlib_module_names), names - set(sys.stdlib_module_names)


def test_key_env_name_is_the_same_for_launcher_supervisor_and_client():
    """감독자가 넣는 env 이름 = 런처가 읽는 이름 = 메인 서버 tts_client가 읽는 이름."""
    from Core.manager import supervisor_launch
    from Core.speech import tts_client
    assert tts_launcher.KEY_ENV == supervisor_launch.TTS_KEY_ENV == tts_client.KEY_ENV == "TTS_API_KEY"


def test_supervisor_points_at_this_launcher_and_api_v2_location():
    """감독자가 띄우는 경로가 이 런처이고, 런처가 부르는 api_v2는 예전 기동 경로(Lib/GptSoVits/api_v2.py)와 같다."""
    server_root = os.path.abspath(os.path.join(os.path.dirname(tts_launcher.__file__), "..", ".."))
    assert os.path.normcase(tts_launcher.__file__) == os.path.normcase(
        os.path.join(server_root, "Core", "speech", "tts_launcher.py"))
    assert os.path.normcase(tts_launcher.API_V2_PATH) == os.path.normcase(
        os.path.join(server_root, "Lib", "GptSoVits", "api_v2.py"))

