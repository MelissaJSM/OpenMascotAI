# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_observe_probe.py
# devtools/eval/observe_probe.py의 순수 부분 — 결과 한 줄 포맷과 API 키 추출.
# 실제 llama-server 호출은 수동 실행(스펙 2026-09-08 §9-2).
# ──────────────────────────────────────────────────────────────────────────────
from devtools.eval import observe_probe
from Core.observe.gate import FrameMeta


def test_format_row_shows_model_and_verified_app():
    res = {"evidence": "observe.py 탭", "app": "VS Code", "activity": "coding", "subject": "observe.py",
           "confidence": "high", "same_as_previous": False}
    row = observe_probe.format_row("shot1.png", 720, "lora0", res, FrameMeta("Code", "t"), 8.1, 1020)
    assert row == ("shot1.png h=720 lora0 8.1s tok=1020 | act=coding app=VS Code/Code subj=observe.py "
                   "conf=high same=False lookup='' | ev=observe.py 탭")


def test_format_row_without_meta_keeps_model_app():
    res = {"evidence": "e", "app": "Notepad", "activity": "document", "subject": "memo", "confidence": "medium",
           "same_as_previous": True}
    row = observe_probe.format_row("s.png", 1080, "lora8", res, FrameMeta(), 10.0, 2140)
    assert "app=Notepad/Notepad" in row


def test_format_row_low_confidence_drops_subject():
    res = {"evidence": "e", "app": "Chrome", "activity": "browsing", "subject": "guess",
           "confidence": "low", "same_as_previous": False}
    row = observe_probe.format_row("s.png", 720, "lora0", res, FrameMeta(), 5.0, 500)
    assert "subj=unknown conf=low" in row


def test_api_key_from_cmdline():
    line = r"C:\x\llama-server.exe -m a.gguf --port 3982 --api-key abc123 --jinja"
    assert observe_probe.api_key_from_cmdline(line) == "abc123"
    assert observe_probe.api_key_from_cmdline("llama-server.exe --port 3982") == ""
