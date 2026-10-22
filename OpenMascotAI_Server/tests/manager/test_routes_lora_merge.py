"""/api/llm/lora-merge/* (스펙 2026-10-10 lora-merge §4) — 상태·시작(실제 작은 GGUF 병합)·409·400·삭제(열린 파일은 409 — 쉬운 사유·원문 tech)."""
import os

import numpy as np
import pytest

import Core.runtime.server_config as server_config
from Core.LlamaCpp import lora_merge
from .test_manager_app import _pump, make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

gguf = pytest.importorskip("gguf")
# pytest가 tests/를 sys.path에 넣는다(tests/는 패키지가 아니고 tests/llamacpp/는 패키지) — 다른 설치 패키지 'tests'와 겹치지 않게 이 이름으로
from llamacpp.gguf_tiny import write_base, write_lora  # noqa: E402


def _model_folder(tmp_path, name="tiny"):
    """Models/LLM/<name>/ 아래 합성 베이스·LoRA를 만든다 — make_client의 save_dir(tmp/Models) 기준."""
    folder = tmp_path / "Models" / "LLM" / name
    folder.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(3)
    base = folder / "tiny-Q8_0.gguf"
    write_base(base, rng)
    lora = folder / "lucia-tiny.lora.gguf"
    write_lora(lora, rng)
    return folder, base, lora


def _q(folder, base, lora):
    return {"folder": str(folder), "model_file": base.name, "lora_path": str(lora)}


def test_status_start_status_delete_roundtrip(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder, base, lora = _model_folder(tmp_path)
    q = _q(folder, base, lora)

    r = c.get("/api/llm/lora-merge/status", params=q)
    assert r.status_code == 200
    js = r.json()
    assert js["state"] == "missing" and js["estimate_bytes"] > 0 and js["estimate_text"].endswith("KB")
    assert js["targets"] == 3 and js["upgraded"] == 1 and js["job"]["running"] is False and js["scale"] == 8.0

    r = c.post("/api/llm/lora-merge/start", json=q)
    assert r.status_code == 200
    js = r.json()
    assert js["ok"] is True and js["path"] == lora_merge.merged_path(str(base), str(lora)) and js["targets"] == 3
    svc = c.app.state.lora_merge
    # 실제 병합을 기다린다 — 기본 50번(1~2초)은 PC가 바쁠 때 모자라 가끔 실패했다. 끝나면 바로 빠져나온다.
    assert _pump(c, lambda: svc.snapshot()["done"] and not svc.snapshot()["running"], tries=500)

    js = c.get("/api/llm/lora-merge/status", params=q).json()
    assert js["state"] == "ok" and js["size_bytes"] > 0 and js["size_text"] and js["created"]
    assert js["estimate_bytes"] is None and js["job"]["state"] == "ok"

    r = c.post("/api/llm/lora-merge/delete", json=q)
    assert r.status_code == 200 and r.json()["ok"] is True and r.json()["deleted"] is True
    assert c.get("/api/llm/lora-merge/status", params=q).json()["state"] == "missing"
    assert c.post("/api/llm/lora-merge/delete", json=q).json()["deleted"] is False


def test_status_rejects_folder_outside_models_root(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    outside = tmp_path / "elsewhere"
    outside.mkdir()
    r = c.get("/api/llm/lora-merge/status",
              params={"folder": str(outside), "model_file": "m.gguf", "lora_path": str(outside / "x.lora.gguf")})
    assert r.status_code == 400 and "Models/LLM" in r.json()["detail"]


def test_status_allows_configured_external_location(tmp_path, monkeypatch):
    """현재 설정 LOCATION(외부 모델)은 루트 밖이어도 허용 — /api/models/open-folder와 같은 규칙."""
    c = make_client(tmp_path, monkeypatch)
    folder, base, lora = _model_folder(tmp_path)
    ext = tmp_path / "ext"
    ext.mkdir()
    import shutil
    shutil.copy(base, ext / base.name)
    shutil.copy(lora, ext / lora.name)
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(ext))
    r = c.get("/api/llm/lora-merge/status", params=_q(ext, base, ext / lora.name))
    assert r.status_code == 200 and r.json()["state"] == "missing"


def test_start_rejects_lora_outside_folder_and_bare_model_file(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder, base, lora = _model_folder(tmp_path)
    other, _, other_lora = _model_folder(tmp_path, "other")
    r = c.post("/api/llm/lora-merge/start", json={"folder": str(folder), "model_file": base.name, "lora_path": str(other_lora)})
    assert r.status_code == 400 and "LoRA" in r.json()["detail"]
    r = c.post("/api/llm/lora-merge/start",
               json={"folder": str(folder), "model_file": str(base), "lora_path": str(lora)})
    assert r.status_code == 400


def test_start_returns_400_with_i18n_detail_for_invalid_lora(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder, base, _ = _model_folder(tmp_path)
    bad = folder / "bad.lora.gguf"
    write_lora(bad, np.random.default_rng(1), general_type="model")
    r = c.post("/api/llm/lora-merge/start", json=_q(folder, base, bad))
    assert r.status_code == 400
    js = r.json()
    assert "LoRA GGUF가 아닙니다" in js["detail"] and js["detail_i18n"][0]["tpl"].startswith("LoRA GGUF가 아닙니다")


def test_start_409_while_running_and_delete_409_for_same_file(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder, base, lora = _model_folder(tmp_path)
    q = _q(folder, base, lora)
    svc = c.app.state.lora_merge
    assert svc.start(str(base), str(lora)) is True          # 돌고 있는 것처럼 점유
    try:
        assert c.post("/api/llm/lora-merge/start", json=q).status_code == 409
        assert c.post("/api/llm/lora-merge/delete", json=q).status_code == 409
    finally:
        svc.running = False
    assert c.post("/api/llm/lora-merge/cancel").json() == {"ok": True}


def test_delete_409_with_plain_reason_when_the_merged_file_is_held_open(tmp_path, monkeypatch):
    """텐서 병렬로 켠 서버가 합친 모델을 열어 두면 Windows는 그 파일을 지우지 못한다(PermissionError — fs_retry가 다시 시도한 뒤). 500(웹에는
    "POST … → 500")이 아니라 409 — 쉬운 사유와 할 일만 detail·detail_i18n에(홈 [중지] 뒤 다시), 원문은 tech·tech_i18n(웹 '▸ 자세히'). 대화
    모델이 떠 있지 않으면 다른 프로그램이 연 파일 안내(같은 꼴, code만 다르다). 파일은 그대로 남는다."""
    from types import SimpleNamespace
    from Core.runtime import fs_retry
    c = make_client(tmp_path, monkeypatch)
    folder, base, lora = _model_folder(tmp_path)
    q = _q(folder, base, lora)
    merged = lora_merge.merged_path(str(base), str(lora))
    os.makedirs(os.path.dirname(merged), exist_ok=True)
    with open(merged, "wb") as f:
        f.write(b"GGUF")

    def held_open(path):
        raise PermissionError(13, "The process cannot access the file because it is being used by another process", path)

    monkeypatch.setattr(fs_retry, "remove", held_open)
    llm = c.app.state.supervisor.procs["llm"]
    monkeypatch.setattr(llm, "proc", SimpleNamespace(returncode=None))     # 대화 모델(llama-server)이 떠 있다
    r = c.post("/api/llm/lora-merge/delete", json=q)
    assert r.status_code == 409
    js = r.json()
    assert js["code"] == "in_use"
    assert js["detail"] == "서버가 합친 모델을 쓰고 있어 지우지 못했습니다 — 홈에서 [중지]를 누른 뒤 다시 지우세요"
    assert [m["tpl"] for m in js["detail_i18n"]] == [js["detail"]]
    assert js["tech"].startswith("PermissionError: ") and js["tech_i18n"]["tpl"] == "{0}: {1}"
    assert "PermissionError" not in js["detail"] and "Errno" not in js["detail"], "원문은 tech에만"
    assert os.path.isfile(merged)

    monkeypatch.setattr(llm, "proc", None)                                  # 대화 모델이 꺼져 있다 — 다른 프로그램이 연 파일
    js = c.post("/api/llm/lora-merge/delete", json=q).json()
    assert js["code"] == "delete_failed" and js["tech"].startswith("PermissionError: ")
    assert js["detail"] == "합친 모델 파일을 지우지 못했습니다 — 그 파일을 연 프로그램이 있으면 닫은 뒤 다시 지우세요"


def test_start_404_when_files_missing(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder = tmp_path / "Models" / "LLM" / "empty"
    folder.mkdir(parents=True)
    r = c.post("/api/llm/lora-merge/start",
               json={"folder": str(folder), "model_file": "m.gguf", "lora_path": str(folder / "x.lora.gguf")})
    assert r.status_code == 404
