# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_eval_isolation.py
# 실측 도구 공통 DB 격리(devtools/eval/isolation) — 실 DB를 새 임시 폴더로 복사해 DB_PATH를 바꾸고, 프로세스가 끝날 때 폴더째 지운다.
# EN: The eval tools' shared DB isolation helper — copies the DB into a fresh temp folder and removes the folder at exit.
# ──────────────────────────────────────────────────────────────────────────────
import os

import Core.runtime.server_config as server_config
from devtools.eval import isolation


def test_isolated_db_copies_into_a_fresh_folder_and_registers_its_removal(tmp_path, monkeypatch):
    src = tmp_path / "lucia.db"
    src.write_bytes(b"db-bytes")
    monkeypatch.setattr(server_config, "DB_PATH", str(src))
    monkeypatch.setattr(server_config, "reload", lambda: True)
    registered = []
    monkeypatch.setattr(isolation.atexit, "register", lambda fn, *a: registered.append((fn, a)))

    copy = isolation.isolated_db("probe-test-")

    folder = os.path.dirname(copy)
    assert os.path.basename(folder).startswith("probe-test-") and folder != str(tmp_path)
    assert open(copy, "rb").read() == b"db-bytes" and server_config.DB_PATH == copy
    assert src.read_bytes() == b"db-bytes", "원본은 그대로"
    (fn, args), = registered
    fn(*args)
    assert not os.path.exists(folder), "끝날 때 사본 폴더(자동 백업 포함)를 지운다"


def test_cleanup_ignores_a_folder_that_is_already_gone(tmp_path):
    isolation.remove_dir(str(tmp_path / "없는 폴더"))
