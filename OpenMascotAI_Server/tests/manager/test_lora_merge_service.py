# Core/manager/lora_merge_service.py 커버 — 한 번에 하나·진행/완료/취소/실패 보고(버스 이벤트 "lora_merge")·키 집합 고정.
import pytest

from Core.LlamaCpp import lora_merge
from Core.LlamaCpp.lora_merge import LoraMergeError, MergeResult
from Core.manager import lora_merge_service as svc_mod
from Core.manager.lora_merge_service import EVENT, LoraMergeService
from Core.runtime.ui_text import ui_text

KEYS = {"running", "done", "error", "error_code", "pct", "done_bytes", "total_bytes", "eta_s", "status_text",
        "status_text_i18n", "base_path", "lora_path", "path", "size_bytes", "size_text", "state", "targets", "upgraded",
        "seconds"}


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


@pytest.fixture(autouse=True)
def _no_throttle(monkeypatch):
    monkeypatch.setattr(svc_mod, "REPORT_INTERVAL", 0)


def _fake_merge(steps=3, raise_=None, cancel_at=None):
    """lora_merge.merge 대역 — steps번 진행 콜백 뒤 결과(또는 예외)."""
    def fake(base, lora, out_path=None, scale=8.0, *, progress=None, cancelled=None):
        for i in range(1, steps + 1):
            if cancelled is not None and cancelled():
                raise InterruptedError("cancelled")
            if progress is not None:
                progress(i * 100, steps * 100, i, steps, f"blk.{i}.w")
        if raise_ is not None:
            raise raise_
        return MergeResult(path=lora_merge.merged_path(base, lora), size_bytes=4096, targets=2, upgraded=1, seconds=0.25)
    return fake


def test_run_reports_progress_then_done(monkeypatch):
    monkeypatch.setattr(lora_merge, "merge", _fake_merge())
    bus = FakeBus()
    svc = LoraMergeService(bus)
    assert svc.start("D:/m/base.gguf", "D:/m/x.lora.gguf") is True
    assert svc.running and svc.snapshot()["running"] is True and "준비" in svc.snapshot()["status_text"]
    svc.run()
    names = [e[0] for e in bus.events]
    assert set(names) == {EVENT}
    payloads = [e[1] for e in bus.events]
    assert all(set(p) == KEYS for p in payloads)          # 키 집합 고정(웹이 그대로 읽는다)
    assert any("합치는 중" in p["status_text"] and p["pct"] in (33, 66) for p in payloads)
    last = payloads[-1]
    assert last["running"] is False and last["done"] is True and last["pct"] == 100 and last["state"] == "ok"
    assert last["size_bytes"] == 4096 and last["size_text"] == "4.00 KB" and last["targets"] == 2 and last["upgraded"] == 1
    assert last["path"].endswith("base+x.lora.merged.gguf") and "완료" in last["status_text"]
    assert svc.running is False


def test_start_is_refused_while_running(monkeypatch):
    monkeypatch.setattr(lora_merge, "merge", _fake_merge())
    svc = LoraMergeService(FakeBus())
    assert svc.start("D:/m/base.gguf", "D:/m/x.lora.gguf") is True
    assert svc.start("D:/m/base.gguf", "D:/m/y.lora.gguf") is False      # 돌고 있는 동안 두 번째는 거부
    svc.run()
    assert svc.start("D:/m/base.gguf", "D:/m/y.lora.gguf") is True       # 끝나면 다시 받는다


def test_cancel_reports_cancelled(monkeypatch):
    monkeypatch.setattr(lora_merge, "merge", _fake_merge(steps=5))
    bus = FakeBus()
    svc = LoraMergeService(bus)
    svc.start("D:/m/base.gguf", "D:/m/x.lora.gguf")
    svc.cancel()
    svc.run()
    last = bus.events[-1][1]
    assert last["running"] is False and last["done"] is False and last["error_code"] == "cancelled"
    assert "취소" in last["status_text"] and last["pct"] == 0


def test_merge_error_reports_code_and_detail(monkeypatch):
    err = LoraMergeError("disk_full", ui_text("저장 공간 부족 — {0} 필요, {1} 남음", "30.00 GB", "1.00 GB"))
    monkeypatch.setattr(lora_merge, "merge", _fake_merge(raise_=err))
    bus = FakeBus()
    svc = LoraMergeService(bus)
    svc.start("D:/m/base.gguf", "D:/m/x.lora.gguf")
    svc.run()
    last = bus.events[-1][1]
    assert last["error_code"] == "disk_full" and last["error"] == "disk_full" and last["done"] is False
    assert "저장 공간 부족" in last["status_text"] and "30.00 GB" in last["status_text"]
    # 중첩 번역 — 상태 줄 템플릿 안에 detail 템플릿이 실린다(웹 tMsg)
    meta = last["status_text_i18n"]
    assert meta["tpl"] == "상태: 실패 — {0}" and meta["args"][0]["tpl"].startswith("저장 공간 부족")


def test_unexpected_exception_is_reported_not_raised(monkeypatch):
    monkeypatch.setattr(lora_merge, "merge", _fake_merge(raise_=RuntimeError("boom")))
    bus = FakeBus()
    svc = LoraMergeService(bus)
    svc.start("D:/m/base.gguf", "D:/m/x.lora.gguf")
    svc.run()
    last = bus.events[-1][1]
    # 예외 이름은 error에만 — 상태 글(합친 모델 줄)은 쉬운 말과 원문이 있는 곳(서버 기록, 계획 8)
    assert last["error_code"] == "unknown" and last["error"] == "RuntimeError" and "RuntimeError" not in last["status_text"]
    assert "서버 기록" in last["status_text"]
    assert svc.running is False
