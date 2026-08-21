# Core/__version__.py — 서버 버전 원천. 클라이언트 bundleVersion과 같은 번호(릴리스 태그 vX.Y.Z 하나).
import re
import asyncio

from Core.__version__ import __version__


def test_version_is_plain_semver():
    assert re.fullmatch(r"\d+\.\d+\.\d+", __version__), __version__


def test_main_server_health_exposes_version(monkeypatch):
    # Core/server/app.py의 /health — 클라이언트가 버전 불일치를 안내하는 근거.
    import Core.server.app as server_app
    monkeypatch.setattr(server_app, "SERVER_IS_READY", True)
    resp = asyncio.run(server_app.health())
    import json
    body = json.loads(resp.body)
    assert body["status"] == "ok"
    assert body["version"] == __version__
