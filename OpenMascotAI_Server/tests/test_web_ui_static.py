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
    # 탭 본체(tabs/ttsfilter.js): 저장 키·그룹/버튼 id·저장 결과 훅
    src = _read("tabs/ttsfilter.js")
    for needle in ("TTS_REF_AUDIO_OVERRIDES", "tf-ref-group", "tf-ref-reset-all",
                   "export function onSaved", "refAudio.collectRefOverrides()",
                   "refAudio.applyRefOverrides(", "refAudio.showRefWarnings("):
        assert needle in src, f"{needle} 누락"
    # 참조 음성 하위 모듈(tabs/ttsfilter/ref_audio.js): 기본값 API·.wav 파일 선택
    sub = _read("tabs/ttsfilter/ref_audio.js")
    for needle in ("/api/tts/ref-audio/defaults", 'pickFile({ exts: [".wav"]',
                   "export function collectRefOverrides", "export function applyRefOverrides",
                   "export function showRefWarnings"):
        assert needle in sub, f"{needle} 누락"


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


def test_llm_tab_has_swa_full_toggle():
    src = _read("tabs/llm.js")
    for needle in ('radioHtml("llm-swa"', "--swa-full", "VRAM",
                   'setRadio("llm-swa"', "SWA_FULL: getRadio"):   # 적용·수집 양쪽 배선까지 고정
        assert needle in src, f"{needle} 누락"


def test_js_modules_have_balanced_brackets():
    """Node가 없는 환경의 최소 문법 가드 — 문자열·템플릿·주석을 걷어낸 뒤 괄호 균형만 본다."""
    for rel in ("api.js", "main.js", "tabs/ttsfilter.js", "tabs/ttsfilter/aux_gpu.js",
                "tabs/ttsfilter/ref_audio.js", "tabs/ttsfilter/util.js", "tabs/update.js"):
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


def test_js_relative_imports_resolve():
    """ES 모듈 상대 import 지정자가 실제 파일로 해석되는지 — 하위 폴더(tabs/llm, tabs/ttsfilter)로
    모듈을 옮길 때 `../`를 한 단계 빠뜨리면 테스트는 통과한 채 탭만 런타임에 죽는다(Node 없는 CI 가드)."""
    modules = []
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                modules.append(os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/"))
    assert modules, "JS 모듈을 찾지 못함"
    for rel in modules:
        base = os.path.dirname(os.path.join(WEB, rel))
        for spec in re.findall(r'from\s+"(\.[^"]+)"', _read(rel)):
            target = os.path.normpath(os.path.join(base, spec))
            assert os.path.isfile(target), f"{rel} → {spec} (해석: {target})"
