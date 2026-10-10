"""/api/llm/lora-merge/* (스펙 2026-10-10 lora-merge §4) — 상태·시작(실제 작은 GGUF 병합)·409·400·삭제."""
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
    assert _pump(c, lambda: svc.snapshot()["done"] and not svc.snapshot()["running"])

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


def test_start_404_when_files_missing(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    folder = tmp_path / "Models" / "LLM" / "empty"
    folder.mkdir(parents=True)
    r = c.post("/api/llm/lora-merge/start",
               json={"folder": str(folder), "model_file": "m.gguf", "lora_path": str(folder / "x.lora.gguf")})
    assert r.status_code == 404
