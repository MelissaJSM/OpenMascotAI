# ──────────────────────────────────────────────────────────────────────────────
# tests/test_web_ui_static.py
# 웹 UI(JS)는 pytest로 실행할 수 없으므로 계약이 되는 문자열만 정적으로 지킨다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import re

WEB = os.path.join(os.path.dirname(__file__), "..", "Ui", "web", "js")


def _read(rel):
    with open(os.path.join(WEB, rel), encoding="utf-8") as f:
        return f.read()


def test_tts_language_list_uses_zh_not_cn():
    """ONNX 프론트엔드 SUPPORTED_LANGUAGES에는 'zh'만 있다 — 'cn'을 고르면 /tts가 400."""
    src = _read("tabs/ttsfilter.js")
    m = re.search(r"const LANGUAGES = \[([^\]]*)\]", src)
    assert m, "LANGUAGES 상수를 찾을 수 없음"
    items = re.findall(r'"([a-z_]+)"', m.group(1))
    assert "zh" in items and "cn" not in items
    assert items[0] == "auto"


def test_ttsfilter_has_ref_audio_ui_contract():
    src = _read("tabs/ttsfilter.js")
    for needle in ("TTS_REF_AUDIO_OVERRIDES", "/api/tts/ref-audio/defaults",
                   "tf-ref-group", "tf-ref-reset-all", "export function onSaved",
                   'pickFile({ exts: [".wav"]'):
        assert needle in src, f"{needle} 누락"


def test_main_passes_save_result_to_tabs():
    src = _read("main.js")
    assert "mod.onSaved" in src and "result.warnings" in src


def test_update_tab_contract():
    src = _read("tabs/update.js")
    for needle in ("/api/update/check", "/api/update/apply", "/api/update/last-log", 'on("update_status"',
                   'on("download_progress"', "ServerUpdate", "update-banner", "export function init"):
        assert needle in src, f"{needle} 누락"
    main = _read("main.js")
    assert "tabs/update.js" in main and "update" in main
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    for needle in ('data-tab="update"', 'id="tab-update"', 'id="update-banner"'):
        assert needle in html, f"{needle} 누락"


def test_js_modules_have_balanced_brackets():
    """Node가 없는 환경의 최소 문법 가드 — 문자열·템플릿·주석을 걷어낸 뒤 괄호 균형만 본다."""
    for rel in ("api.js", "main.js", "tabs/ttsfilter.js", "tabs/update.js"):
        src = _read(rel)
        stripped = re.sub(r"//[^\n]*", "", src)                      # 줄 주석
        stripped = re.sub(r"/\*.*?\*/", "", stripped, flags=re.S)    # 블록 주석
        stripped = re.sub(r"`(?:\\.|[^`\\])*`", "``", stripped, flags=re.S)   # 템플릿 리터럴
        stripped = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', stripped)
        stripped = re.sub(r"'(?:\\.|[^'\\\n])*'", "''", stripped)
        for open_, close in (("{", "}"), ("(", ")"), ("[", "]")):
            assert stripped.count(open_) == stripped.count(close), (
                f"{rel}: {open_}{close} 불균형 {stripped.count(open_)} vs {stripped.count(close)}")
        assert src.count("`") % 2 == 0, f"{rel}: 백틱 홀수"
