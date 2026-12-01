# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_web_ui_static.py
# 웹 UI(JS)는 pytest로 실행할 수 없으므로 계약이 되는 문자열만 정적으로 지킨다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import re

WEB = os.path.join(os.path.dirname(__file__), "..", "..", "Ui", "web", "js")
CSS = os.path.join(os.path.dirname(__file__), "..", "..", "Ui", "web", "css")
CORE = os.path.join(os.path.dirname(__file__), "..", "..", "Core")


def _read(rel):
    with open(os.path.join(WEB, rel), encoding="utf-8") as f:
        return f.read()


def _read_core(rel):
    with open(os.path.join(CORE, rel), encoding="utf-8") as f:
        return f.read()


def _read_css(rel):
    with open(os.path.join(CSS, rel), encoding="utf-8") as f:
        return f.read()


def test_log_pane_stays_selectable_under_pywebview():
    """로그창은 끌어서 복사할 수 있어야 한다.

    관리 UI는 pywebview 창으로 뜨는데(openmascotai.try_native_window), pywebview는
    창을 네이티브 앱처럼 보이게 하려고 `body {user-select: none; cursor: default}`를
    주입한다(create_window의 text_select 기본값이 False, webview/js/customize.js).
    상속으로 내려오는 값이라 .log-pane에 요소 규칙을 두면 되돌릴 수 있다 —
    창 전체를 선택 가능하게 바꾸지 않고 로그창만 되살린다.
    """
    src = _read_css("style.css")
    m = re.search(r"\.log-pane\s*\{([^}]*)\}", src)
    assert m, ".log-pane 규칙을 찾을 수 없음"
    rule = m.group(1)
    for needle in ("-webkit-user-select: text", "user-select: text", "cursor: text"):
        assert needle in rule, f".log-pane에 {needle} 누락 — pywebview 상속을 못 이긴다"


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


def test_character_tab_profile_fields_match_concept_gen_labels():
    """웹 UI PROFILE_FIELDS ↔ 서버 concept_gen.FIELD_LABELS 키·순서 1:1 (스펙 2026-08-27)."""
    js = _read("tabs/character.js")
    m = re.search(r"const PROFILE_FIELDS = \[([\s\S]*?)\n\];", js)
    assert m, "PROFILE_FIELDS 상수를 찾을 수 없음"
    js_keys = re.findall(r'\{\s*key:\s*"([a-z_]+)"', m.group(1))
    assert js_keys, "PROFILE_FIELDS에서 key를 추출하지 못함"

    py = _read_core(os.path.join("manager", "concept_gen.py"))
    m = re.search(r"FIELD_LABELS = \(([\s\S]*?)\n\)", py)
    assert m, "FIELD_LABELS 상수를 찾을 수 없음"
    py_keys = re.findall(r'\("([a-z_]+)",', m.group(1))
    assert py_keys, "FIELD_LABELS에서 key를 추출하지 못함"

    assert js_keys == py_keys, f"키·순서 불일치: JS={js_keys} vs PY={py_keys}"


def test_character_tab_user_fields_are_fixed_set():
    """USER_FIELDS는 USER_NAME/USER_GENDER/USER_BIRTH 세 설정 키에 1:1 대응해야 한다."""
    js = _read("tabs/character.js")
    m = re.search(r"const USER_FIELDS = \[([\s\S]*?)\n\];", js)
    assert m, "USER_FIELDS 상수를 찾을 수 없음"
    keys = set(re.findall(r'key:\s*"([A-Z_]+)"', m.group(1)))
    assert keys == {"USER_NAME", "USER_GENDER", "USER_BIRTH"}


def test_character_tab_visible_and_folded_fields_cover_every_field():
    """캐릭터 탭은 칸을 보이는 칸과 접기 안 칸으로 나눠 그린다(스펙 2026-10-13 control-panel-ui §4-5) — 나눈 두 목록을 합치면 칸 정의와 꼭
    같다: 컨셉 재료는 MATERIAL_BASIC + MATERIAL_MORE == PROFILE_FIELDS의 키(빠진 칸은 화면에 없어 collectProfile이 null을 읽고, 겹친 칸은
    id가 둘이 된다), 내 정보는 '이름' 카드의 USER_NAME + USER_MORE == USER_FIELDS의 키(5c Task 1 품질 검토)."""
    js = _read("tabs/character.js")

    def keys_of(name, pattern):
        m = re.search(r"const %s = \[([\s\S]*?)\n\];" % name, js)
        assert m, f"{name} 상수를 찾을 수 없음"
        return re.findall(pattern, m.group(1))

    def listed(name):
        m = re.search(r"const %s = \[([^\]]*)\];" % name, js)
        assert m, f"{name} 상수를 찾을 수 없음"
        return re.findall(r'"([A-Za-z_]+)"', m.group(1))

    profile = keys_of("PROFILE_FIELDS", r'\{\s*key:\s*"([a-z_]+)"')
    material = listed("MATERIAL_BASIC") + listed("MATERIAL_MORE")
    assert len(material) == len(set(material)) and sorted(material) == sorted(profile), \
        f"컨셉 재료: 보이는 칸 + 접기 안 칸 {material} ≠ 칸 정의 {profile}"
    user = keys_of("USER_FIELDS", r'key:\s*"([A-Z_]+)"')
    shown = ["USER_NAME"] + listed("USER_MORE")
    assert len(shown) == len(set(shown)) and sorted(shown) == sorted(user), f"내 정보: 그린 칸 {shown} ≠ 칸 정의 {user}"
    tpl = _template(js, 'document.getElementById("tab-character").innerHTML')
    assert tpl.count('userRowHtml("USER_NAME")') == 1 and "USER_MORE.map(userRowHtml)" in tpl
    assert "MATERIAL_BASIC.map(materialRowHtml)" in tpl and "MATERIAL_MORE.map(materialRowHtml)" in tpl


def test_character_tab_has_no_search_directive_remnants():
    """검색 지시어(command_search)는 검색분류 라우터 퇴역(2026-09-02)과 함께 제거 — 칸·배선·스테이지 잔여 금지."""
    js = _read("tabs/character.js")
    for needle in ("generating_search", "res.search", "ch-search", "COMMAND_SEARCH"):
        assert needle not in js, f"{needle} 잔여 발견"


def test_llm_tab_owns_the_web_search_toggle():
    """'웹 검색 사용' 토글(CHAT_WEB_TOOLS)은 대화 모델 탭 '대화 기능' 카드(스펙 2026-10-13 control-panel-ui §4-1, llm/web_search.js) —
    llm.js가 applyConfig/collectConfig 양쪽에 배선하고, 카드는 로컬·API 두 화면 아래 하나(어느 모드든 보인다). 한 키를 두 탭이 내지
    않게 목소리 탭(ttsfilter.js)에는 남지 않는다. 바늘은 주석을 뺀 코드에서 찾는다(주석만 남은 배선을 통과시키지 않게)."""
    def code(rel):
        return re.sub(r"(?m)(^|\s)//[^\n]*", r"\1", _read(rel))

    ws = code("tabs/llm/web_search.js")
    assert 't("대화 기능")' in ws
    assert ws.count('"llm-web"') == 4, "라디오 이름: radioHtml 둘 + setRadio + getRadio가 같아야"
    assert re.search(r'radioHtml\("llm-web", .*?"yes", true\)', ws) and re.search(r'radioHtml\("llm-web", .*?"no", false\)', ws), \
        "기본값은 '예'(서버 기본 켬)"
    apply_ = _fn_body(ws, "export function apply(")
    assert 'setRadio("llm-web", truthy(data.CHAT_WEB_TOOLS))' in apply_ and "!== undefined" in apply_ and "!== null" in apply_
    assert 'CHAT_WEB_TOOLS: getRadio("llm-web")' in _fn_body(ws, "export function collect(")
    llm = code("tabs/llm.js")
    assert 'import * as webSearch from "./llm/web_search.js";' in llm
    assert re.search(r"^\s*webSearch\.apply\(data\);", _fn_body(llm, "export function applyConfig("), re.M)
    assert "...webSearch.collect()" in _fn_body(llm, "export function collectConfig(")
    top = llm[llm.index('document.getElementById("tab-llm").innerHTML'):llm.index("modeCard.init(state)")]
    assert top.count("webSearch.cardHtml()") == 1, "카드는 하나"
    assert top.index('<div id="llm-api-view"') < top.index("webSearch.cardHtml()"), "두 화면 아래(로컬·API 어느 모드든 보인다)"
    tf = code("tabs/ttsfilter.js")
    assert "CHAT_WEB_TOOLS" not in tf and "tf-web" not in tf
    assert "감정분석·검색분류" not in tf
    assert "웹 검색" not in tf, "목소리 탭 코드(주석 밖)에 웹 검색 칸·문구가 남지 않는다"


def test_character_tab_has_no_legacy_variable_hint():
    """{characterName}/{userName} 변수 체계는 폐기 — 안내 문구·미사용 상수 잔여 금지."""
    js = _read("tabs/character.js")
    for needle in ("VARS_HINT", "COMMAND_FEEDBACK"):
        assert needle not in js, f"{needle} 잔여 발견"


def test_js_modules_have_balanced_brackets():
    """Node가 없는 환경의 최소 문법 가드 — 문자열·템플릿·주석을 걷어낸 뒤 괄호 균형만 본다. 모듈 목록은 js/ 폴더를 훑는다(홈 단계 —
    손으로 적던 목록은 새 모듈을 빠뜨리기 쉬웠다. i18n.js·ws.js가 빠져 있었다, 2단계 최종 검토)."""
    modules = sorted(os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
                     for root, _dirs, names in os.walk(WEB) for n in names if n.endswith(".js"))
    assert len(modules) > 50, f"JS 모듈을 {len(modules)}개만 찾음 — 경로 확인"
    for rel in modules:
        src = _read(rel)
        stripped = re.sub(r"(?<!:)//[^\n]*", "", src)                # 줄 주석(주소의 "ws://"·"https://"는 주석이 아니다 — ws.js)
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


def test_js_named_imports_resolve_to_exports():
    """ES 모듈의 이름 import(`import { a, b as c } from "./x.js"`)가 대상 모듈이 실제로 내보내는 이름인지 — 이름을 잘못 쓰면
    정적 계약 테스트는 통과한 채 모듈 연결 단계에서 패널 전체가 죽는다(Node 없는 CI 가드, 2단계 import 이사 대비)."""
    def exports_of(src):
        found = set(re.findall(r"^export\s+(?:async\s+)?(?:function\*?|const|let|var|class)\s+([A-Za-z_$][\w$]*)", src, re.M))
        for block in re.findall(r"^export\s*\{([^}]*)\}", src, re.M):
            for part in block.split(","):
                if part.strip():
                    found.add(part.strip().split(" as ")[-1].strip())
        return found

    checked = 0
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js"):
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            base = os.path.dirname(os.path.join(WEB, rel))
            for imported, spec in re.findall(r'^import\s*\{([^}]*)\}\s*from\s+"(\.[^"]+)"', _read(rel), re.M):
                with open(os.path.normpath(os.path.join(base, spec)), encoding="utf-8") as f:
                    have = exports_of(f.read())
                for part in imported.split(","):
                    name = part.strip().split(" as ")[0].strip()
                    if name:
                        checked += 1
                        assert name in have, f"{rel}: {spec}에 export {name} 없음"
    assert checked > 100, f"이름 import를 {checked}개만 찾음 — 정규식이 빗나갔을 수 있음"


def test_library_tab_lora_rows_use_server_title_and_tooltip():
    """캐릭터 말투(LoRA) 줄(스펙 2026-10-13 control-panel-ui §4-3) — 서버 lora_items를 캐릭터별로 묶고(character — 값이라 번역하지 않는다)
    줄 이름은 짝이 되는 대화 모델 이름("Qwen3.8 27B 8비트용" — 서버 model 키, 이름에 '8비트' 같은 말이 있어 t()로 옮긴다), 저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
    서버 글은 textContent·tMsg로만 — innerHTML 금지. 서버 제목("… LoRA — …")은 LoRA 단독 표기라 쓰지 않는다."""
    js = _read("tabs/library.js")
    assert 'tMsg(item, "tooltip")' in js and "item.title" not in js and "row.title = item.tooltip" not in js
    assert 't("{0}용", t(modelName(item.model)))' in js and "heads[i].textContent = name" in js
    assert "${item.title}" not in js and "${item.tooltip}" not in js   # innerHTML 경유 금지
    assert '<h4 class="lib-group" data-user-text></h4>' in js, "캐릭터 이름 머리글은 비워 두고 textContent로 넣는다"


def test_llm_tab_uses_model_dropdowns_and_has_no_path_pickers():
    """모델 지정 = 드롭다운 2개(모델·LoRA) + 새로고침. 찾기/자동 선택/해제·경로 입력·순정 모드 라디오 잔재 금지."""
    js = _read("tabs/llm.js")
    sel = _read("tabs/llm/model_select.js")
    for needle in ("llm-find", "llm-auto", "-clear", "llm-location", "llm-stock",
                   "filepicker", "PATH_ROWS", "STOCK_MODE", "applyAutoSelect"):
        assert needle not in js, f"{needle} 잔재"
    for needle in ('id="llm-model-select"', 'id="llm-lora-select"', 'id="llm-model-refresh"',
                   'id="llm-model-summary"', "/api/models/llm", "MODEL_TITLE", "LORA_TITLE"):
        assert needle in sel, f"{needle} 누락"
    # 툴팁 문구 — 저장 안내와 파일명 규칙이 있는 곳(사용자 실수 방지, 사용자 요청 2026-09-02). 규칙 자체는 다운로드 탭 그 줄의 '▸ 자세히'
    # (서버 registry.py lora_items tooltip) — 기본 화면 풍선에는 파일 형식을 쓰지 않는다(계획 8 풍선 문구 게이트)
    assert "이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있습니다" in sel and "Models/LLM" in sel
    assert "{캐릭터}-{모델키 소문자}.lora.gguf" in _read_core("manager/registry.py")
    # 저장 키 배선 — 수집 결과가 서버 저장 키 6개를 그대로 낸다
    # (키 이름만 보면 last 초기화 리터럴에도 걸리므로 오른쪽 값까지 함께 본다)
    for pair in ("LOCATION: e.folder", "LOCATION_MODEL: e.model_file", "MMPROJ_PATH: e.mmproj",
                 "MTP_PATH: e.mtp", "MTP_ENABLED:", "LORA_PATH:"):
        assert pair in sel, f"{pair} 수집 누락"
    assert "normPath(" in sel and "keepFolder" in sel   # 표기 차이 정규화·재조회 시 선택 유지
    # 다운로드 완료 시 목록 재조회
    assert 'on("download_progress"' in js
    # 폴더 열기 버튼 1개 — 선택한 모델 폴더(LoRA도 여기) 또는 Models/LLM 루트 (사용자 결정 2026-09-02)
    assert 'id="llm-model-open"' in sel and "/api/models/open-folder" in sel


def test_path_utils_module_is_shared_and_keeps_only_path_utils():
    """경로 유틸(basename·dirOf)은 공용 모듈 js/paths.js에 있고 그것만 남긴다 — 라디오·자동 선택 헬퍼 잔재 금지. 예전에는 대화 모델 탭의
    tabs/llm/model_paths.js였고 목소리 탭(ttsfilter/ref_audio.js)이 다른 탭 모듈을 가져다 썼다 — 탭 모듈끼리는 서로 import하지 않는다(5a 최종 검토)."""
    src = _read("paths.js")
    for needle in ("export function basename", "export function dirOf"):
        assert needle in src
    for needle in ("setModelPath", "applyAutoSelect", "syncStockModeControls", "setMtpEnabled", "appendLog"):
        assert needle not in src, f"{needle} 잔재"
    assert "import " not in src, "paths.js는 아무것도 import하지 않는다"
    assert not os.path.exists(os.path.join(WEB, "tabs", "llm", "model_paths.js")), "옛 자리(대화 모델 탭 모듈)에 남기지 않는다"
    ref = _read("tabs/ttsfilter/ref_audio.js")
    assert 'import { basename, dirOf } from "../../paths.js";' in ref
    sources = re.findall(r'^import [^;]* from "([^"]+)";', ref, re.M)
    assert sources and not [s for s in sources if s.startswith("../llm/")], f"목소리 탭이 대화 모델 탭 모듈을 import한다 — {sources}"


def test_memory_tab_contract():
    """기억 탭(스펙 2026-09-03 §10) — nav 등록, 설정 키, API 5종, 편집 위젯 id."""
    src = _read("tabs/memory.js")
    for needle in ("export function init", "export function applyConfig", "export function collectConfig",
                   "MEMORY_ENABLE: getRadio(\"mem-enable\")", 'setRadio("mem-enable"',
                   '"/api/memory/facts"', "`/api/memory/facts/${", '"/api/memory/clear"', "api.del(",
                   "mem-clear-extracted", "mem-clear-user",
                   'scope: "extracted"', 'scope: "user"',   # 초기화는 범위별 두 버튼 — 전체 삭제 경로 없음
                   "mem-refresh", "mem-grid",
                   'user: "직접 적음"', 'visible: "노출"', 'hidden: "숨김"', "textContent",   # 고급 '상태' 열(탭별 기본 화면 5c)
                   "!ev.isComposing", "busy",          # IME 조합 Enter 이중 발화·요청 중 재진입 방지
                   'id="mem-note"', "mem-note-save", "mem-note-count",   # 직접 남기는 기억(사용자 메모)
                   '"/api/sessions"', "`/api/sessions/${", "/switch`",                 # 대화 세션 카드(스펙 2026-10-08 §7)
                   "mem-session-grid", "mem-session-refresh", "mem-session-stats", "current_session_id",
                   "await promptDialog(renameDialog(raw))", "next === null", "현재 대화의 경계",
                   "mem-new-conversation", "created",                                   # 새 대화 시작은 카드로 이사, created=false 안내
                   '"/api/memory/note"', "api.put(", "noteLoaded"):      # 저장 안 한 변경 보호(dirty 가드)
        assert needle in src, f"{needle} 누락"
    assert 'id="mem-clear"' not in src              # 옛 전체 초기화 버튼은 남기지 않는다
    # 손으로 새 항목을 넣는 추가 폼은 제거됐다(2026-09-07) — 직접 기억은 메모(mem-note)가 맡는다
    for gone in ("mem-add-content", "mem-add-category", 'id="mem-add"', "function onAdd", 'api.post("/api/memory/facts"'):
        assert gone not in src, f"{gone} 잔존"
    assert "나에 관해 꼭 기억했으면 하는 것을 적습니다." in src   # '직접 남기는 기억' 카드 안내(5c)
    # 서버 문자열은 textContent로만 — innerHTML은 정적 템플릿 + 고정 분류 option 두 곳뿐
    assert src.count("innerHTML") == 2
    assert re.search(r"innerHTML\s*=.*\$\{(f|out|err)\.", src) is None
    main = _read("main.js")
    assert "tabs/memory.js" in main and "memory" in main
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    for needle in ('data-tab="memory"', 'id="tab-memory"'):
        assert needle in html, f"{needle} 누락"
    assert html.index('data-tab="memory"') > html.index('data-tab="character"')
    assert html.index('data-tab="memory"') < html.index('data-tab="sql"')
    api = _read("api.js")
    assert 'del: (p) => req("DELETE", p)' in api
    assert '"/api/memory/new-conversation"' not in src   # 별칭 대신 정식 POST /api/sessions


def test_memory_tab_note_uses_textarea_value_only():
    """사용자 메모(스펙 2026-09-03 user-note §6) — textarea 값은 .value로만 읽고 쓴다(innerHTML 금지)."""
    src = _read("tabs/memory.js")
    assert 'id="mem-note"' in src and "<textarea" in src
    assert "note.value" in src and ".value = out.note" in src
    assert re.search(r"innerHTML\s*\+?=.*\bnote\b", src) is None


def test_ttsfilter_no_longer_owns_the_memory_toggle():
    src = _read("tabs/ttsfilter.js")
    for needle in ("MEMORY_ENABLE", "MEMORY_SUMMARY_ENABLE", "tf-memory"):
        assert needle not in src, f"{needle} 잔존 — 기억 탭으로 이동했다"


def test_llm_tab_has_backend_and_split_mode_controls():
    src = _read("tabs/llm.js")
    for needle in ('id="llm-backend"', 'value="auto"', 'value="vulkan"', 'value="cuda"',
                   'id="llm-split-mode"', 'value="layer"', 'value="tensor"',
                   "BACKEND:", "SPLIT_MODE:", 'has("BACKEND")', 'has("SPLIT_MODE")',
                   "cuda_supported", "llm-backend-active", 'on("status"'):
        assert needle in src, f"{needle} 누락"


def test_gpu_module_exposes_nvidia_selection_helpers():
    src = _read("tabs/llm/gpu.js")
    for needle in ("export function checkedGpus", "export function allCheckedNvidia",
                   "0x10DE", "onSelectionChanged"):
        assert needle in src, f"{needle} 누락"


def test_library_tab_has_cuda_row():
    """대화 엔진 (NVIDIA 전용, 선택) 줄(스펙 2026-10-13 control-panel-ui §4-3) — 받을 판·설치된 빌드는 '▸ 자세히'(원래 이름 llama.cpp
    (CUDA 13.x)), 이 컴퓨터에서 받을 수 없으면 '받을 수 없음'과 쉬운 안내 한 줄, 서버 사유는 '▸ 자세히'(rows.js). cuda_item은 기동 때 정한
    필수 항목(줄의 실제 활성 여부와 같은 근거). 예전 제목 규칙(setLlamaTitles — 엔진 이름·빌드 번호가 제목에)은 없앴다."""
    src = _read("tabs/library.js")
    for needle in ('"LlamaCppCuda"', "llama_installed_builds", "cuda_item", "builds.cuda_version || item.version",
                   't("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다")', 't("설치된 빌드: {0}", installed)'):
        assert needle in src, f"{needle} 누락"
    for gone in ("setLlamaTitles", "cuda_supported", "cuda_availability", "TODO(Task 12)"):
        assert gone not in src, f"{gone} 잔존"
    rows = _read("tabs/library/rows.js")
    assert 't("받을 수 없는 까닭: {0}", statusWords(p))' in rows and 't("받을 수 없음")' in rows


def test_monitoring_tab_shows_llm_backend_label():
    src = _read("tabs/logs/server_state.js")                                   # 실행 백엔드 라벨은 '기록·진단' 서버 상태 카드(홈 단계)
    assert 'id="st-llm-backend"' in src and "llm_backend" in src
    # 사유 접미는 폴백(사용자가 알아야 할 일)일 때만 — 비NVIDIA PC의 "CUDA 미설치" 등은 감춘다
    assert "CUDA 실패로 폴백" in src


def test_dirty_module_contract():
    """설정 적용 버튼 미적용 표시 — 스펙 2026-09-07 apply-dirty-indicator §4-1.
    탭 모듈을 import하지 않고(main.js가 수집 함수를 주입), trusted 이벤트 + 폴링으로 재판정.
    폴링은 창이 가려진 동안 쉬고 다시 보이면 바로 재판정한다(보고서 U16)."""
    src = _read("dirty.js")
    for needle in ("export function install", "export function rebase", "export function recheck",
                   "export function isDirty", "export function onChange",
                   "e.isTrusted", "setInterval(pollTick, POLL_MS)",
                   "if (!document.hidden) recheck();", '"visibilitychange"',
                   "Object.keys(v).sort()", "console.warn("):
        assert needle in src, f"{needle} 누락"
    assert 'from "./tabs/' not in src, "dirty.js는 탭 모듈을 import하지 않는다"


def test_model_select_collect_is_pure_and_llm_marks_saved():
    """collect()는 dirty 판정 폴링이 매초 부르므로 순수 읽기 — last 갱신은 저장 성공(onSaved→markSaved — 보낸 폼의 값, 7단계 최종 검토)에서만."""
    sel = _read("tabs/llm/model_select.js")
    m = re.search(r"export function collect\(\) \{(.*?)\n\}", sel, flags=re.S)
    assert m, "collect()를 찾을 수 없음"
    assert "last =" not in m.group(1), "collect() 안에서 last를 갱신하면 안 된다"
    assert "export function markSaved" in sel
    js = _read("tabs/llm.js")
    assert "export function onSaved" in js and "modelSelect.markSaved(sent);" in js


def test_apply_button_dirty_css():
    """미적용 강조는 #apply-btn.dirty 하나로 — 펄스는 reduced-motion에서 꺼진다(스펙 §3-2)."""
    src = _read_css("style.css")
    for needle in ("#sidebar #apply-btn.dirty", "#sidebar #apply-btn small", "@keyframes apply-pulse",
                   "prefers-reduced-motion: reduce"):
        assert needle in src, f"{needle} 누락"


def test_main_wires_dirty_indicator_and_restart_confirm():
    """스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3·§3-4·§4-2."""
    src = _read("main.js")
    assert 'from "./dirty.js"' in src
    # boot 직후(지금 폼) + 저장 성공 직후(보낸 폼 — 계획 7 검토 수정) 두 곳에서 기준선을 다시 잡는다
    assert src.count("dirty.rebase()") == 1 and src.count("dirty.rebase(snap)") == 1, "boot·저장 성공에서 dirty.rebase"
    for needle in ('dirty.install(collectAll, ["API_KEY"])', "dirty.onChange(updateApplyButton)",
                   'on("status"', "await confirmDialog(restartDialog())", "서버를 다시 시작합니다",
                   "변경 있음 (재시작)", "재시작 중…", "저장 중…",
                   'classList.toggle("dirty"', "result.restarted", "다음에 서버를 켤 때 반영",
                   '"beforeunload"', 'createElement("small")', "state.status.running",
                   # 기존 실패 경로 계약은 그대로(문장만 합니다체 — 계획 7)
                   "설정을 저장하지 못했습니다", "onSaved({ ok: false"):
        assert needle in src, f"{needle} 누락"
    # 기준선 재설정은 onSaved 뒤 — 보낸 폼(snap)이 기준선이라 onSaved가 비운 키 칸(API_KEY — 기준선에 들지 않는다)은 깨끗하고, 저장하는 동안
    # 고친 칸은 미적용으로 남는다(계획 7 검토 수정 — 예전에는 다시 읽은 폼이 기준선이라 그 편집을 삼켰다)
    assert src.index("mod.onSaved(result, sent)") < src.index("dirty.rebase(snap)"), "rebase는 onSaved 루프 뒤여야 한다"


def test_model_select_rebases_dirty_after_pending_apply():
    """boot 기준선은 저장된 문자열 그대로(collect()가 목록 도착 전엔 last를 돌려준다)인데, 목록이
    오면 collect()가 폴더 스캔에서 다시 만든 값(구분자·대소문자 정규화, MTP 파일 유무)으로 바뀐다 —
    보류 적용 뒤 기준선을 다시 잡지 않으면 아무것도 안 건드려도 강조가 켜진다(스펙 §3-1 rebase 3, §5).
    단, 목록 도착 전에 사용자가 손댔으면 그 편집을 삼키지 않는다(wasClean 가드).
    그 판정은 옵션을 다시 그리기 "전에" 한다 — renderModelOptions()가 선택을 첫 항목으로 되돌리므로 그 뒤에
    재판정하면 늘 dirty로 보여 rebase가 빠지고, 아무것도 안 건드린 첫 화면에 "변경 있음"·LLM 탭 점이 남았다
    (2026-10-01 브라우저 실측 — 종료·창 닫기 확인창에도 없는 미적용 변경이 나열된다)."""
    src = _read("tabs/llm/model_select.js")
    assert 'from "../../dirty.js"' in src
    m = re.search(r"if \(pending\) \{(.*?)\} else \{", src, flags=re.S)
    assert m, "refresh()의 pending 분기를 찾을 수 없음"
    assert "dirty.rebase()" in m.group(1), "pending 적용 분기 안에 dirty.rebase()가 있어야 한다"
    assert "wasClean" in m.group(1), "목록 도착 전 사용자 편집을 삼키지 않는 가드"
    body = src[src.index("export async function refresh("):src.index("function renderModelOptions()")]
    render = body.index("renderModelOptions();")
    assert body.index("dirty.recheck()") < render, "사용자 편집 판정(recheck)은 재렌더 전에"
    assert body.index("const wasClean = !dirty.isDirty();") < render, "wasClean은 재렌더 전 상태로"
    assert "dirty.recheck()" not in m.group(1), "재렌더 뒤 recheck는 첫 항목 선택을 사용자 편집으로 오인한다"


def test_api_mode_final_review_ui_contracts():
    """LLM API 모드 최종 리뷰(2026-09-10): 캐릭터 탭이 status.provider_mode를 구독(+ 스냅샷 시드 — 4차부터 API 모드
    비활성이 아니라 안내 문구 전환에 쓴다), API 컨텍스트 기본 32000 + 비용 안내, 전환 확인창에 모델 ID 선행 안내."""
    ch = _read("tabs/character.js")
    # (4차에서 API 모드 비활성은 해제 — 문구·게이트 계약은 test_phase4_concept_api_mode_ui_contract)
    assert 'provider_mode === "api"' in ch and 'on("status"' in ch
    assert "applyStatus(state && state.status)" in ch, "첫 WS 프레임 전 /api/state 스냅샷으로 시드"
    api = _read("tabs/llm/api_view.js")
    assert 'value="32000"' in api and "|| 32000" in api and "128000" not in api
    assert "컨텍스트 크기의 70%가 대화 히스토리 예산입니다. 클수록 요청당 토큰(비용)이 늘어납니다." in api
    assert "PRESET_NOTES" in api and "api-preset-note" in api
    main = _read("main.js")
    # 모델 ID가 빈 첫 전환은 확인창 없이 대화 모델 탭 안내로 간다(보고서 U6) — 확인 창은 정해 둔 모델을 알려 준다(패널 안 창, 계획 6)
    assert "LLM 탭에서 모델 ID를 먼저 골라야 합니다" not in main
    assert "고른 {0} 모델로 대화합니다" in _fn_body(main, "function modeDialog(") and "llm.apiModelId())" in _fn_body(main, "function modeDialog(")


def test_api_preset_change_clears_base_url_input():
    """보안 부록 S10: 프리셋을 바꾸면 base_url 입력을 비운다 — 옛 서비스 주소로 새 서비스의 키가 나가지 않게
    (빈 값 = 프리셋 기본 주소, 회색 안내로 보인다. 설계 문서의 "프리셋 선택 시 자동 채움"과 같은 효과)."""
    api = _read("tabs/llm/api_view.js")
    start = api.index('sel.addEventListener("change"')
    handler = api[start:api.index("\n  });", start)]
    assert 'baseUrl.value = ""' in handler
    assert 'const baseUrl = document.getElementById("api-base-url")' in handler
    assert 'baseUrl.dispatchEvent(new Event("input", { bubbles: true }))' in handler


def test_phase3_usage_ui_contracts():
    """LLM API 모드 3차(사용량 집계·추정 비용·관찰 비용 가드) UI 계약: 단가·가드 설정 카드(api_view.js)와
    '기록·진단' 탭 API 사용량 카드(logs/usage.js — 2단계에서 모니터링에서 옮겼다. API 모드에서만 보이고, 그 탭이 보이는 동안
    GET /api/usage를 오늘/이달로 조회)."""
    api = _read("tabs/llm/api_view.js")
    for needle in ("api-price-input", "api-price-output", "api-price-cache", "api-observe-calls", "api-daily-budget",
                   "API_PRICE_INPUT", "API_PRICE_OUTPUT", "API_PRICE_CACHE", "OBSERVE_API_CALLS_PER_HOUR",
                   "API_DAILY_TOKEN_BUDGET"):
        assert needle in api, f"api_view.js: {needle} 누락"
    assert "|| 20" not in api, "관찰 상한 0=무제한이 유효값 — `|| 20` 금지"
    usage = _read("tabs/logs/usage.js")                                        # 2단계에서 '기록·진단' 탭으로 옮겼다
    for needle in ("mon-usage", "fetchUsage(usageRange)", "mon-usage-guard", "data-range", 'provider_mode === "api"',
                   "usageSeq",                                        # 늦게 온 응답이 다른 범위의 표를 덮지 않게
                   "PURPOSE_LABELS", "mon-usage-scroll"):
        assert needle in usage, f"logs/usage.js: {needle} 누락"
    # 조회는 API 모드이고 '기록·진단'이 보일 때만(logsShown — 탭 구역이 활성이고 창이 가려지지 않음) — 다른 탭을 보는 동안 30초마다 돌지 않는다
    assert "usageVisible" not in usage, "이름은 apiMode(뜻: 저장 모드가 API) — 보이는지는 logsShown()이 본다"
    shown = _fn_body(usage, "function logsShown(")
    assert 'getElementById("tab-logs")' in shown and 'classList.contains("active")' in shown and "!document.hidden" in shown
    timer = usage[usage.index("usageTimer = setInterval("):]
    assert "apiMode && logsShown()" in timer[:timer.index("USAGE_REFRESH_MS")], "30초 타이머는 탭이 보일 때만"
    vis = usage[usage.index('addEventListener("visibilitychange"'):]
    assert "apiMode && logsShown()" in vis[:vis.index("\n")], "창이 다시 보일 때도 탭이 보일 때만"
    assert "if (!apiMode && nowApi && logsShown()) refreshUsage();" in _fn_body(usage, "function applyStatus("), \
        "API 모드가 된 전이에서 즉시 1회 — 탭이 보일 때만(안 보이면 탭을 열 때 읽는다)"
    # 탭 표시 시 즉시 1회(§2-4) — main.js가 쏘고 logs/usage.js가 받는다('기록·진단' 탭을 열 때)
    assert "oma:tab-shown" in _read("main.js") and "oma:tab-shown" in usage and 'e.detail.tab === "logs" && apiMode' in usage
    # 모델명·프리셋은 서버 값 — refreshUsage 본문에서 innerHTML 금지
    start = usage.index("async function refreshUsage()")
    end = usage.index("\nfunction ", start + 1)
    assert "innerHTML" not in usage[start:end], "refreshUsage: innerHTML 금지"
    css = _read_css("style.css")
    assert "#mon-usage" in css and ".mon-usage-scroll" in css, "style.css: #mon-usage/.mon-usage-scroll 누락"


def test_phase4_concept_api_mode_ui_contract():
    """LLM API 모드 4차(스펙 §4-3): 컨셉 생성은 API 모드에서도 가능 — 버튼 비활성·툴팁 제거, 과금 안내 문구,
    로컬 모드 서버 구동 중 게이트는 유지. 진행 스테이지 api 라벨."""
    ch = _read("tabs/character.js")
    assert "컨셉 자동 생성은 로컬 모드에서만 지원합니다" not in ch
    assert "API_ONLY_NOTE" not in ch
    # 요금 안내는 쉬운 말('토큰'은 기본 화면 금지어 — 탭별 기본 화면 5c), 로컬 모드만 서버 게이트
    assert 'const API_NOTE = "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다"; // loc-key' in ch
    assert "const blocked = !apiMode && (serverOn || refused);" in ch and "btn.disabled = blocked && !generating;" in ch
    assert 'api: "외부 서비스에 요청하는 중…"' in ch
    # 저장 위치 안내는 실제 버튼 위치대로(보고서 U13) — "상단 '적용'"은 없는 버튼이었다
    assert "상단 '적용'" not in ch and "'적용'으로 저장" not in ch
    assert "직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다." in ch   # '캐릭터 컨셉' 카드 아래 한 줄(5c)
    assert "완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요" in ch
    assert "클라이언트에서 이관됨" not in ch


def test_phase4_vram_estimate_ui_contracts():
    """4차 §3-4: 대화 모델 탭 예상 VRAM — 슬롯별 줄(고급 '그래픽카드 세부')·디바운스 조회·순번 가드·경고 클래스. 기본 화면의 쉬운 말
    묶음·근사치 안내는 test_llm_estimate_speaks_plainly."""
    gpu = _read("tabs/llm/gpu.js")
    assert 'id="llm-gpu-est-${i}"' in gpu and "export function renderEstimate" in gpu
    assert "gpu-est-warn" in gpu and "gpu-est-over" in gpu
    # GPU 이름·서버 문구가 줄에 들어간다 — renderEstimate 본문에서 innerHTML 금지(textContent만)
    start = gpu.index("export function renderEstimate")
    nxt = [i for i in (gpu.find("\nexport function", start + 1), gpu.find("\nfunction ", start + 1)) if i > 0]
    end = min(nxt) if nxt else len(gpu)
    assert "innerHTML" not in gpu[start:end], "renderEstimate: innerHTML 금지"
    llm = _read("tabs/llm.js")
    assert "/api/llm/vram-estimate" in llm and "export function setConfigCollector" in llm
    assert "estimateSeq" in llm and "ESTIMATE_DEBOUNCE_MS = 500" in llm
    assert '"oma:tab-shown"' in llm and '"oma:apply-low-vram-preset"' in llm
    assert "gpu.onListChanged(scheduleEstimate)" in llm     # GPU 목록 서명 변경 → 재조회
    assert "detail.dryRun" in llm                            # 저사양 프리셋 dryRun(선검사)은 조회하지 않는다
    assert 'e.target.id === "api-key"' in llm                # API 키 입력은 예상 VRAM과 무관 — 글자마다 POST 금지
    on_change = llm[llm.index("const onFormChange = (e) => {"):]
    on_change = on_change[:on_change.index("scheduleEstimate();")]
    assert 'e.target.id === "api-key"' in on_change and 'e.target.name === "llm-web"' in on_change, \
        "웹 검색 사용 라디오(llm/web_search.js)도 그래픽카드 메모리와 무관 — 바꿔도 예상 VRAM을 다시 묻지 않는다"
    # 모델 목록 도착 뒤 재조회 — 합성 change(untrusted라 dirty.js는 무시, #tab-llm 리스너만 받는다)
    assert 'new Event("change", { bubbles: true })' in _read("tabs/llm/model_select.js")
    main = _read("main.js")
    assert "llm.setConfigCollector(collectAll)" in main
    css = _read_css("style.css")
    assert ".gpu-est-warn" in css and ".gpu-est-over" in css
    assert ".gpu-est:empty" in css and ".gpu-est + .row" in css   # 빈 줄 숨김·행 간격 보정


def test_phase4_low_vram_preset_contracts():
    """4차 §2: 저사양 버튼 — dryRun 선검사 → 세 탭 폼 변경(서버 호출 없음, 묻지 않는다 — 폼만 바뀌어 [원래대로]로 되돌린다, 계획 8).
    TTS는 GPU일 때만 CPU로(꺼짐 유지). 프로그램적 변경 뒤 종속 그룹 동기화. llm.js는 실제 적용에만 재조회."""
    pm = _read("tabs/llm/provider_mode.js")                                    # 2단계에서 대화 모델 탭 맨 위 카드로 옮겼다
    assert 'id="llm-low-vram"' in pm and '"oma:apply-low-vram-preset"' in pm
    assert "이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)" in pm
    assert "function lowVramDialog(" not in pm, "[저사양]은 묻지 않는다 — 바뀌는 것은 버튼 풍선과 결과 줄이 말한다(계획 8)"
    assert 'title="${t("목소리와 감정 분석을 CPU로 바꾸고(목소리가 꺼져 있으면 그대로) 음성 인식을 꺼서 그래픽카드 메모리를 비웁니다.' in pm
    # 버튼 핸들러 본문만 잘라 본다 — 핸들러 등록부터 바로 다음 등록(llm-vram-restore, §2-4)까지
    start = pm.index('getElementById("llm-low-vram")')
    handler = pm[start:pm.index('getElementById("llm-vram-restore")', start)]
    assert "api." not in handler and "fetch(" not in handler, "버튼 핸들러는 서버를 부르지 않는다"
    assert "dryRun: true" in handler and "dryRun: false" in handler
    assert "confirmDialog" not in handler and "async" not in handler, "되돌릴 수 있는 일이라 묻지 않는다(공통 설계 §6-2 — 계획 8)"
    assert ('t("저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, 그 전에는 '
            '[원래대로]로 되돌릴 수 있습니다")') in handler, "결과 줄이 바뀐 것과 되돌리는 길을 말한다"
    assert "probe.detail.changed === 0" in handler
    assert "prev: {}" in handler and "mergeLowVramPrev(apply.detail.prev)" in handler, "실제 디스패치는 직전 값을 기억한다(§2-4)"
    tf = _read("tabs/ttsfilter.js")
    assert '"oma:apply-low-vram-preset"' in tf and "setTtsMode(2)" in tf and 'setRadio("tf-filter-use", false)' in tf
    assert "e.detail.changed" in tf
    assert "currentTtsMode() === 1" in tf and "currentTtsMode() !== 2" not in tf, "TTS는 GPU일 때만 CPU로 — 꺼짐은 유지"
    assert "{ setTtsMode(2); updateTtsUiState(); }" in tf
    assert '{ setRadio("tf-filter-use", false); syncFilterGpuSlots(); }' in tf
    asr = _read("tabs/asr.js")
    assert '"oma:apply-low-vram-preset"' in asr and 'setRadio("asr-enable", false)' in asr and "e.detail.changed" in asr
    assert '{ setRadio("asr-enable", false); updateAsrUiState(); }' in asr
    llm = _read("tabs/llm.js")
    assert "!e.detail.dryRun" in llm, "llm.js: dryRun 프로브는 예상 VRAM 재조회를 부르지 않는다"


def test_low_vram_restore_contracts():
    """4차 §2-4: 원래대로 버튼 — 저사양 직전 값을 localStorage에 기억·복원(없으면 GPU 기본값), 두 버튼은
    폼 모드(oma:provider-mode-view)가 API일 때만 보인다. 핸들러는 서버를 부르지 않고 dryRun 선검사 뒤 묻지 않고 바꾼다(계획 8)."""
    mon = _read("tabs/llm/provider_mode.js")                                   # 2단계에서 대화 모델 탭 맨 위 카드로 옮겼다
    tf = _read("tabs/ttsfilter.js")
    asr = _read("tabs/asr.js")
    llm = _read("tabs/llm.js")
    # 두 버튼 묶음 + 표시 조건 = 폼 모드가 API (renderModeToggle이 토글 강조와 같은 기준으로 갱신)
    assert '<span id="llm-vram-presets" hidden>' in mon
    assert 'id="llm-low-vram"' in mon and 'id="llm-vram-restore"' in mon
    span_start = mon.index('<span id="llm-vram-presets"')
    span = mon[span_start:mon.index("</span>", span_start)]
    assert 'id="llm-low-vram"' in span and 'id="llm-vram-restore"' in span, "두 버튼은 묶음 안에서 hidden을 함께 받는다"
    assert 'title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기). [설정 적용]을 눌러야 반영됩니다.")}"' in mon
    assert 'presets.hidden = formMode !== "api"' in mon, "표시 조건은 폼 모드(provider-mode-view)를 따른다"
    render_start = mon.index("function renderModeToggle()")
    render = mon[render_start:mon.index("\n}\n", render_start)]
    assert 'getElementById("llm-vram-presets")' in render and 'formMode !== "api"' in render
    assert "if (!formModeKnown) formMode = savedMode;" in mon, "첫 프레임은 status.provider_mode로 시드한다"
    assert "formModeKnown = true;" in mon
    # localStorage 기억 — 키·기존 키 보존·try/catch
    assert 'LOW_VRAM_PREV_KEY = "oma.lowVramPrev"' in mon
    assert "VRAM_RESTORE_DEFAULTS = { TTS_MODE: 1, FILTER_USE_GPU: true, ASR_ENABLED: true }" in mon
    for fn in ("function readLowVramPrev()", "function mergeLowVramPrev(prev)", "function clearLowVramPrev()"):
        body_start = mon.index(fn)
        body = mon[body_start:mon.index("\n}\n", body_start)]
        assert "try {" in body and "catch (_)" in body, f"{fn}: localStorage 접근은 try/catch"
    merge_start = mon.index("function mergeLowVramPrev(prev)")
    merge = mon[merge_start:mon.index("\n}\n", merge_start)]
    assert "Object.assign({}, sanitizeLowVramPrev(prev) || {}, readLowVramPrev() || {})" in merge, "이미 저장된 키는 덮지 않는다(최초 원값 보존) + 정화된 값만 저장"
    assert "memPrev = merged;" in merge, "localStorage 실패에 대비해 세션 메모리 미러에도 합친다"
    # 정화: 알려진 3키·형 검사, 유효 키 없으면 null(→ 기본값 폴백)
    san_start = mon.index("function sanitizeLowVramPrev(obj)")
    san = mon[san_start:mon.index("\n}\n", san_start)]
    assert "obj.TTS_MODE === 0 || obj.TTS_MODE === 1 || obj.TTS_MODE === 2" in san
    assert 'typeof obj.FILTER_USE_GPU === "boolean"' in san and 'typeof obj.ASR_ENABLED === "boolean"' in san
    assert "Object.keys(out).length ? out : null" in san
    read_start = mon.index("function readLowVramPrev()")
    read = mon[read_start:mon.index("\n}\n", read_start)]
    assert "sanitizeLowVramPrev(JSON.parse(raw))" in read and "return fromStorage || memPrev;" in read
    clear_start = mon.index("function clearLowVramPrev()")
    clear = mon[clear_start:mon.index("\n}\n", clear_start)]
    assert "memPrev = null;" in clear, "삭제는 localStorage와 메모리 미러 둘 다"
    assert "let memPrev = null;" in mon
    # 원래대로 핸들러 슬라이스 — 서버 호출 없음·dryRun 선검사·성공 로그·키 삭제(묻지 않는다 — 계획 8)
    start = mon.index('getElementById("llm-vram-restore")')
    handler = mon[start:mon.index('"oma:provider-mode-view"', start)]
    assert "api." not in handler and "fetch(" not in handler, "원래대로 핸들러는 서버를 부르지 않는다"
    assert '"oma:apply-vram-restore"' in handler
    assert "dryRun: true, values, changed: 0" in handler and "dryRun: false, values, changed: 0" in handler
    assert "confirmDialog" not in handler and "probe.detail.changed === 0" in handler
    assert "saved || VRAM_RESTORE_DEFAULTS" in handler, "기억이 없으면 GPU 기본값"
    assert "이미 원래 설정입니다" in handler
    assert "function restoreDialog(" not in mon and "function lowVramDialog(" not in mon
    # 결과 줄은 무엇으로 되돌렸는지(기억한 [저사양] 전 설정·기억이 없으면 기본값)를 갈라 말하고, 둘 다 되돌리는 길([저사양])까지(8단계 검토)
    remembered = handler.index('t("목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영되고, 그 전에는 '
                               '[저사양]으로 다시 바꿀 수 있습니다")')
    defaults = handler.index('t("기억해 둔 [저사양] 전 설정이 없어 기본값(목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)으로 바꿨습니다 — '
                             '[설정 적용]을 누르면 반영되고, 그 전에는 [저사양]으로 다시 바꿀 수 있습니다")')
    assert handler.index("report(saved") < remembered < defaults < handler.index('"log-success");')
    assert "clearLowVramPrev()" in handler
    # 각 탭: 직전 값 기록(detail.prev) + 원래대로 구독(값 있고 다를 때만 세고, 적용 뒤 종속 그룹 동기화)
    assert '"oma:apply-vram-restore"' in tf and "prev.TTS_MODE = 1" in tf and "prev.FILTER_USE_GPU = true" in tf
    assert "(mode === 0 || mode === 1 || mode === 2)" in tf, "TTS_MODE는 0/1/2 정수만"
    assert "{ setTtsMode(mode); updateTtsUiState(); }" in tf
    assert '{ setRadio("tf-filter-use", useGpu); syncFilterGpuSlots(); }' in tf
    assert 'typeof values.FILTER_USE_GPU === "boolean"' in tf, "boolean만 받는다"
    assert '"oma:apply-vram-restore"' in asr and "e.detail.prev.ASR_ENABLED = true" in asr
    assert 'typeof values.ASR_ENABLED !== "boolean"' in asr, "boolean만 받는다"
    assert '{ setRadio("asr-enable", enabled); updateAsrUiState(); }' in asr
    for src, name in ((tf, "ttsfilter"), (asr, "asr")):
        rs = src.index('"oma:apply-vram-restore"')
        restore = src[rs:src.index("});\n", rs)]
        assert "e.detail.changed = (e.detail.changed || 0) + 1" in restore, f"{name}: 다를 때만 changed 누적"
        assert "!e.detail.dryRun" in restore, f"{name}: dryRun이면 세기만"
    # llm.js: 두 이벤트 모두 실제 적용에만 예상 VRAM 재조회
    assert '"oma:apply-vram-restore"' in llm
    ls = llm.index('"oma:apply-low-vram-preset", "oma:apply-vram-restore"')
    sub = llm[ls:llm.index("\n  }\n", ls)]
    assert "if (!e.detail || !e.detail.dryRun) scheduleEstimate();" in sub


def test_gpu_selection_slots_follow_actual_gpu_count():
    """GPU 선택 슬롯 개수 유연화(스펙 2026-09-11): 세 모듈 모두 5칸 고정(GPU_SLOTS)을 버리고
    gpuList 길이만큼 행을 만든다. 목록 서명이 바뀐 틱에만 재구성하고 선택은 gpu_id로 보존한다.
    빈 목록은 자리표시 1행("No GPU"/"GPU 감지 실패"). GPU 이름은 textContent로만 넣는다(HTML 주입 차단)."""
    util = _read("gpu_util.js")
    assert "export function listSignature" in util, "서명 규칙은 gpu_util이 한 곳에서 소유한다"

    modules = {
        "tabs/llm/gpu.js": ("llm-gpu-slots", "renderGpuSlots"),
        "tabs/ttsfilter/aux_gpu.js": ("tf-${prefix}-slots", "renderAuxSlots"),
        "tabs/asr.js": ("asr-gpu-slots", "renderAuxSlots"),
    }
    for rel, (container, render_fn) in modules.items():
        src = _read(rel)
        assert "GPU_SLOTS" not in src, f"{rel}: 슬롯 상한 상수가 남아 있음"
        assert "everHadGpu" not in src, f"{rel}: 스티키 가드는 gpu_id 보존으로 대체됐다"
        assert container in src, f"{rel}: 행 컨테이너 {container} 누락"
        assert f"function {render_fn}" in src, f"{rel}: {render_fn} 누락"
        assert "listSignature(" in src, f"{rel}: 목록 서명 기반 재구성 누락"
        assert "No GPU" in src and "GPU 감지 실패" in src, f"{rel}: 빈 목록 자리표시 문구 누락"
        # 행 HTML(rowHtml)에는 정적 구조와 순번만 — GPU 이름(드라이버 문자열)은 textContent로 따로 채운다
        rs = src.index("function rowHtml(")
        row_fn = src[rs:src.index("\n}\n", rs)]
        assert "gpu_name" not in row_fn and "labelText" not in row_fn, f"{rel}: rowHtml에 GPU 이름 삽입 금지"
        assert "label.textContent = labelText(info)" in src, f"{rel}: 라벨은 textContent로"

    # GPU 줄 공용 도우미(gpu_meter.js — '기록·진단' 탭 GPU 사용량 카드·홈 그래픽카드 메모리 줄)도 같은 서명 규칙을 쓴다
    assert "listSignature(" in _read("gpu_meter.js") and "createGpuMeter(" in _read("tabs/logs/usage.js")
    # llm/gpu.js: 선택 보존은 gpu_id 키 스냅샷
    gpu = _read("tabs/llm/gpu.js")
    assert "snapshotSelection" in gpu and "gpu_id" in gpu
    # 호출부는 컨테이너만 두고 render를 부른다(구조 변경 없음 — 컨테이너에 설정 키 표시만 더했다, 탭별 기본 화면 단계)
    assert '<div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>' in _read("tabs/llm.js")


def test_i18n_module_contract():
    """웹 UI 번역 모듈 계약(스펙 2026-09-15 ui-i18n §5-1) — 탭 코드가 쓰는 함수와 조회 경로."""
    src = _read("i18n.js")
    for name in ("export function t(", "export function tMsg(", "export function tErr(",
                 "export function localizeDom(", "export async function loadI18n(", "export function language(",
                 "export function setTable(", "export function tMeta("):
        assert name in src, f"i18n.js에 {name} 없음"
    assert '"/api/ui-language"' in src and '"i18n/en.json"' in src
    # 서버 ui_text 중첩 인자({tpl, args})는 tMeta가 재귀로 번역하고 tMsg·tErr가 그것을 쓴다(계획 Task 22)
    tmeta = src[src.index("export function tMeta("):src.index("export function tMsg(")]
    assert "tMeta(a)" in tmeta
    assert "return tMeta(meta)" in src and "detailI18n.map((m) => tMeta(m))" in src


def test_about_banner_has_english_image():
    """About 배너는 문구가 그림에 구워져 있어 언어별 파일을 쓴다 — 영어면 data-src-en으로 교체(스펙 §5-2)."""
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        html = f.read()
    m = re.search(r'<img[^>]*src="img/openmascotai_about\.png"[^>]*>', html)
    assert m, "About 배너 <img>를 찾을 수 없음"
    assert 'data-src-en="img/openmascotai_about_en.png"' in m.group(0)
    img = os.path.join(WEB, "..", "img", "openmascotai_about_en.png")
    assert os.path.exists(img), "영어판 배너 PNG 누락"
    # localizeDom(영어일 때만 도는 스윕)이 data-src-en을 src로 옮긴다
    src = _read("i18n.js")
    sweep = src[src.index("export function localizeDom("):]
    assert "[data-src-en]" in sweep and 'setAttribute("src"' in sweep


def test_boot_loads_i18n_before_tabs_render():
    """탭 DOM이 그려지기 전에 표가 로드돼야 첫 렌더부터 번역된다(스펙 §5-3)."""
    src = _read("main.js")
    boot = src[src.index("async function boot()"):]
    assert "await loadI18n()" in boot
    assert boot.index("await loadI18n()") < boot.index("mod.init(state)")


def test_lang_toggle_is_fixed_bilingual_label():
    """언어 토글은 번역하지 않는 고정 표기(스펙 §5-5)."""
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        html = f.read()
    assert 'id="lang-btn"' in html
    assert '<span data-lang="ko">한국어</span>' in html and '<span data-lang="en">English</span>' in html


def test_api_error_carries_detail_i18n():
    """검증 오류 응답의 detail_i18n을 에러 객체에 싣는다 — tErr가 조각별로 번역(계획 Task 12 ui_msgs)."""
    assert "err.detailI18n" in _read("api.js")


# ── 탭별 설명서 링크 (스펙 2026-09-22 web-manual-links) ──────────────────────
MANUAL = os.path.join(os.path.dirname(__file__), "..", "..", "..", "docs", "manual")
CLIENT_GUIDE_SOURCE = os.path.join(os.path.dirname(__file__), "..", "..", "..", "OpenMascotAI_Client",
                                   "Assets", "Scripts", "OpenMascotAI", "Layout", "GuideSource.cs")


def _docs_pages():
    """docs.js의 PAGES 상수 → {data-tab: 'server/…'}."""
    src = _read("docs.js")
    m = re.search(r"export const PAGES = \{([\s\S]*?)\n\};", src)
    assert m, "docs.js에 PAGES 상수가 없다"
    pages = dict(re.findall(r'\b([a-z0-9_]+):\s*"([a-z0-9/_-]+)"', m.group(1)))
    assert pages, "PAGES에서 항목을 읽지 못했다"
    return pages


def test_docs_pages_cover_every_sidebar_tab_except_about():
    """사이드바 data-tab 집합 − {about} == PAGES 키 집합 — 탭이 늘면 매핑을 강제한다."""
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    tabs = set(re.findall(r'class="nav-btn[^"]*" data-tab="([a-z0-9_]+)"', html))
    assert "about" in tabs
    assert set(_docs_pages()) == tabs - {"about"}


def test_docs_pages_point_to_existing_manual_files():
    """매핑 값은 docs/manual/{ko,en}/<page>.md 로 실제 존재해야 한다(깃북 경로 = 파일 경로)."""
    for tab, page in _docs_pages().items():
        for lang in ("ko", "en"):
            path = os.path.join(MANUAL, lang, *page.split("/")) + ".md"
            assert os.path.isfile(path), f"{tab}: {lang}/{page}.md 없음"


def test_docs_link_wiring():
    """index.html 링크 요소·main.js 배선·사이트 주소가 클라이언트 GuideSource와 같은지."""
    src = _read("docs.js")
    for needle in ('const SITE = "https://melissa-industry.gitbook.io/openmascotai"',
                   "export function siteUrl", "export function pageUrl", "export function install",
                   '"oma:tab-shown"', '"docs-link"', '"about-manual-link"'):
        assert needle in src, f"{needle} 누락"
    stripped = re.sub(r"/\*.*?\*/", "", re.sub(r"//[^\n]*", "", src), flags=re.S)
    assert not re.search(r"\bt\(", stripped), "docs.js는 문구를 만들지 않는다(t() 금지)"
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    assert re.search(r'<a id="docs-link"[^>]*target="_blank"[^>]*rel="noopener"', html, flags=re.S), "#docs-link 앵커 속성 누락"
    assert 'id="about-manual-link"' in html, 'id="about-manual-link" 누락'
    main = _read("main.js")
    assert 'from "./docs.js"' in main and "docs.install()" in main
    with open(CLIENT_GUIDE_SOURCE, encoding="utf-8") as f:
        cs = f.read()
    m = re.search(r'SiteBase = "([^"]+)"', cs)
    assert m and m.group(1) == "https://melissa-industry.gitbook.io/openmascotai"


# ── 2026-09-29 점검 반영 W1(관리 패널 1) ─────────────────────────────────────
def _index_html():
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        return f.read()


def _fn_body(src, head):
    """head로 시작하는 함수 본문(다음 최상위 선언 직전까지) — 순서·포함 검사용."""
    start = src.index(head)
    ends = [i for i in (src.find("\nfunction ", start + 1), src.find("\nasync function ", start + 1),
                        src.find("\nexport ", start + 1), src.find("\ndocument.", start + 1),
                        src.find("\nwindow.", start + 1), src.find("\non(", start + 1)) if i > 0]
    return src[start:min(ends) if ends else len(src)]


def test_exit_button_confirms_what_would_be_lost_before_rebase():
    """U2: [프로그램 종료]는 서버 실행 중·다운로드 진행 중·미적용 변경·저장하지 않은 입력(계획 7)이 있으면 나열해 묻는다 — 묻기는 미적용
    판정을 끄기(dirty.release — 계획 7 검토 수정, 예전 기준선 재설정)보다 먼저. 문장은 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)과 같다."""
    import openmascotai
    main = _read("main.js")
    start = main.index('getElementById("exit-btn")')
    handler = main[start:main.index("});", start)]
    assert "if (exitReasons().length) {" in handler and "await confirmDialog(exitDialog())" in handler
    assert handler.index("await confirmDialog(") < handler.index("dirty.release()"), "확인은 판정 끄기 앞"
    assert handler.index("dirty.release()") < handler.index('"/api/shutdown"') and "dirty.rebase(" not in handler
    body = _fn_body(main, "function exitReasons()")
    for reason in ("server", "downloads", "dirty", "unsaved"):
        # 네이티브 창은 줄 앞에 "· "(글만 있는 창), 패널 안 창은 본문 목록이라 그 표시 없이 같은 문장(계획 6)
        assert openmascotai.CLOSE_TEXTS["ko"][reason].removeprefix("· ") in body, f"{reason}: 네이티브 확인창과 같은 문장이어야 한다"
    assert "serverActive()" in body and "runningDownloads.size" in body and "dirty.isDirty()" in body
    progress = main[main.index('on("download_progress", (p) => {'):]
    assert "trackDownload(p);" in progress[:progress.index("});")] and "trackDownload(p)" in main
    # 파이썬은 폼을 모르므로 미적용 여부를 관리 서버에 알려 둔다(네이티브 창 X 확인이 읽는다)
    assert '"/api/ui/dirty"' in main and "dirty.onChange(reportDirty)" in main and "reportDirty();" in main


def test_sidebar_footer_sticks_to_the_bottom():
    """U3: 설명서 링크·고급 설정 보기·언어·설정 적용·변경 취소·종료 묶음은 창이 낮아도 보이게 사이드바 아래에 붙는다."""
    html = _index_html()
    foot = html[html.index('<div id="sidebar-foot">'):html.index("</nav>")]
    for needle in ('id="docs-link"', 'id="view-btn"', 'id="lang-btn"', 'id="apply-btn"', 'id="revert-btn"',
                   'id="exit-btn"'):
        assert needle in foot, f"하단 묶음에 {needle} 누락"
    css = _read_css("style.css")
    m = re.search(r"#sidebar-foot\s*\{([^}]*)\}", css)
    assert m, "#sidebar-foot 규칙 누락"
    rule = m.group(1)
    assert "position: sticky" in rule and "bottom:" in rule and "background:" in rule


def test_monitoring_lamps_have_words_titles_and_asr():
    """U4: 표시등은 색만으로 말하지 않는다 — 낱말·툴팁, 꺼짐은 회색(오류만 빨강), 음성인식 추가, "발신" → "캐릭터 앱 연결"(용어 사전).
    표시등 6개는 홈 단계에서 '기록·진단' 탭 서버 상태 카드(tabs/logs/server_state.js)로 옮겼다."""
    mon = _read("tabs/logs/server_state.js")
    m = re.search(r"const LAMPS = \[([\s\S]*?)\n\];", mon)
    assert m, "LAMPS 상수를 찾을 수 없음"
    assert re.findall(r'key: "([a-z]+)"', m.group(1)) == ["in", "out", "llm", "tts", "asr", "audio"]
    assert '"캐릭터 앱 연결"' in m.group(1) and "발신" not in mon
    assert 'serviceState(raw, lamp.key === "out")' in mon and "box.title" in mon and "wordEl.textContent" in mon
    state = _read("service_state.js")
    for word in ("실행 중", "준비 중", "꺼짐", "오류", "사용 안 함", "연결됨", "없음"):
        assert f'"{word}"' in state, f"낱말 {word} 누락"
    css = _read_css("style.css")
    stopped = re.search(r"\.st-stopped\s*\{([^}]*)\}", css).group(1)
    assert "var(--err)" not in stopped, "꺼짐은 오류와 다른 색(회색)"
    assert "var(--err)" in re.search(r"\.st-error\s*\{([^}]*)\}", css).group(1)
    asr = _read("tabs/asr.js")      # 음성 인식 구역의 상태 줄도 원문(stopped) 대신 낱말로 — 표시등 낱말(serviceState)이 아니라 홈 부품 줄과 같은 쉬운 상태어
    assert 't(partState(lastStatus, "asr", { asrOn: savedAsrOn }).word)' in _fn_body(asr, "function renderStatusLine("), "음성인식 탭 상태도 원문(stopped) 대신 낱말로"


def test_panel_strings_use_glossary_names_realtalk_and_character_app():
    """용어 사전(scripts/ui/terms.json glossary) — 화면을 보고 먼저 말 거는 기능은 '리얼톡', 캐릭터 프로그램은 '캐릭터 앱'이다. 기본 화면만 보는
    금지어 검사(scripts/ui/check_simple_view.py)와 달리 고급 화면('고급 설정 보기')의 문구도 옛 이름 '관찰'·'클라이언트'를 쓰지 않는다
    (덩어리 3 — 리얼톡 비용 가드·사용량 카드 아래 줄·용도 라벨, 서버 상태 표시등 '캐릭터 앱 연결', 진단 복사의 실행 정보 줄). 영어는
    이미 RealTalk·character app이다. 번역 표(en.json)는 웹과 서버의 화면 문구 전부라 여기서 한 번에 본다."""
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        sources = {e["ko"] for e in json.load(f)["entries"]}
    assert "리얼톡 비용 가드" in sources and "캐릭터 앱 연결" in sources, "en.json 원문을 못 읽음 — 경로 확인"
    hits = sorted(ko for ko in sources if re.search(r"관찰|클라이언트", ko))
    assert not hits, "옛 이름 — '관찰' → '리얼톡', '클라이언트' → '캐릭터 앱':\n" + "\n".join(hits)


def test_small_display_fixes():
    """U10: API 입력칸 grow, [hidden] 우선, 날짜 칸 어두운 색. [키 저장] 버튼은 없앴다 — 키는 [설정 적용] 때 함께 저장(계획 7)."""
    api = _read("tabs/llm/api_view.js")
    for input_id in ("api-base-url", "api-key", "api-model"):
        tag = re.search(r'<input[^>]*id="%s"[^>]*>' % input_id, api).group(0)
        assert 'class="grow"' in tag, f"{input_id} 입력칸이 늘어나지 않는다"
    assert 't("키 저장")' not in api and 'id="api-key-save"' not in api, "키는 [설정 적용] 때 함께 저장한다(스펙 2026-10-13 §5-2, 계획 7)"
    css = _read_css("style.css")
    assert "[hidden] { display: none !important; }" in css
    assert "color-scheme: dark" in css
    form_selector = css.split("/* ── 폼 요소")[1].split("{")[0]
    assert 'input[type="date"]' in form_selector, "날짜 입력칸이 폼 요소 선택자에 없다"


def test_naming_is_unified():
    """U15: 메뉴 이름·예/아니오·로그 비우기·음성인식 상태·기억 탭 경계 문구."""
    html = _index_html()
    assert 'data-tab="ttsfilter">목소리·듣기</button>' in html and "TTS/필터/RAG" not in html   # 2단계 이름(스펙 §2)
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
                assert 't("네")' not in _read(rel), f"{rel}: 불리언 선택지는 예/아니오로 통일"
    logs = _read("tabs/logs.js")                                               # 로그창 [비우기]는 '기록·진단' 탭(2단계)
    assert logs.count('t("비우기")') == 2 and 't("삭제", { ctx: "로그창" })' not in logs
    mem = _read("tabs/memory.js")
    assert "윈도우 경계 log" not in mem
    # window_start_log_id는 창에서 밀려난 마지막 대화다(창 = 그보다 뒤, db.fetch_logs_after) — "n번부터"가 아니라 "n번 다음부터".
    # 세션 도입(2026-10-08)으로 "히스토리 창" 라벨은 "현재 대화의 경계"가 됐다
    assert "현재 대화의 경계: {0}번 대화 다음부터" in mem and "현재 대화의 경계: {0}번 대화부터" not in mem
    assert "추출 완료: {0}번 대화까지" in mem


def test_boot_failure_ws_banner_and_hidden_polling():
    """U16: 부팅 실패 카드 + [다시 시도], 연결 끊김 배너, 핸들러 예외 격리, 가려진 동안 폴링 생략."""
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert "showBootFailure(err);" in boot and "showTabFailure(name, err)" in boot
    # [다시 시도]는 새로 읽기 — 사라질 것이 있으면 먼저 묻고 reload.js reloadPage로(7단계 최종 검토 — test_failure_card_retry_asks_before_losing_changes)
    assert "boot().catch(" in main and 'retry.addEventListener("click", retryLoad);' in main and 't("다시 시도")' in main
    assert 'on("disconnect", () => setConnBanner(true))' in main and "setConnBanner(false)" in main
    assert 'id="conn-banner"' in _index_html()
    ws = _read("ws.js")
    emit = ws[ws.index("function emit("):ws.index("export function connect")]
    assert "try {" in emit and "catch (err)" in emit, "핸들러 하나의 예외가 다른 핸들러를 막지 않게"
    assert "emit(DISCONNECT)" in ws and "JSON.parse(e.data)" in ws
    usage = _read("tabs/logs/usage.js")                                        # API 사용량 카드는 '기록·진단' 탭(2단계)
    timer = usage[usage.index("usageTimer = setInterval("):]
    timer = timer[:timer.index("USAGE_REFRESH_MS")]
    assert "logsShown()" in timer and "refreshUsage()" in timer, "가려진 동안 사용량 폴링은 건너뛴다(logsShown이 창 가림도 본다)"
    assert "!document.hidden" in _fn_body(usage, "function logsShown(")
    assert '"visibilitychange"' in usage
    # 관리 서버 GPU 루프는 받을 사람(WS 구독자)이 없으면 쉰다
    app = _read_core(os.path.join("manager", "app.py"))
    loop = app[app.index("async def _gpu_loop"):app.index("def _startup_checks")]
    assert "bus.subscriber_count() == 0" in loop


def test_failed_tab_is_left_out_of_saving():
    """U16 검토(중요): 부팅 때 init/applyConfig가 터진 탭은 폼에 기본값이 반쯤 남는다 — 저장(collectAll)·미적용 판정
    (collectByTab)·저장 결과 훅(onSaved)에서 빼야, 다른 탭 때문에 [설정 적용]을 눌러도 그 탭의 저장값을 기본값으로
    덮지 않는다(서버 PUT /api/config는 받은 키만 현 설정 위에 합친다). 빠진 탭은 System 로그와 탭 카드에 알린다.
    LLM 탭이 빠졌으면 main.js가 그 탭 함수를 부르지 않는다(저장 확인창·모드 전환·VRAM 수집 주입)."""
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    loop_catch = boot[boot.index("mod.init(state)"):]
    loop_catch = loop_catch[loop_catch.index("} catch (err) {"):]
    assert loop_catch.index("failedTabs.add(name)") < loop_catch.index("showTabFailure(name, err)")
    assert "!failedTabs.has(name)" in _fn_body(main, "function liveTabs()")
    for fn in ("function collectAll()", "function collectByTab()"):
        assert "liveTabs()" in _fn_body(main, fn), f"{fn}: 부팅 실패 탭은 빼야 한다"
    assert _fn_body(main, "async function applyConfig(").count("liveTabs()") == 2, "onSaved(성공·실패)도 실패 탭은 부르지 않는다"
    assert "Object.values(tabs)" not in main, "탭 순회는 liveTabs()로(실패 탭 제외) — boot의 init 순회만 전체"
    # 알림도 다음 할 일까지 — 그 탭의 실패 카드 [다시 시도](8단계 검토), 한 줄에 대시 하나
    assert ('t("{0} 탭을 불러오지 못해 그 탭의 설정은 저장에서 뺍니다(저장된 값은 그대로입니다) — 그 탭에서 [다시 시도]를 눌러 보세요"'
            in main)
    assert ('t("이 탭의 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요")'
            in _fn_body(main, "function showTabFailure("))
    # LLM 탭이 빠지면 그 탭 함수(폼 DOM 접근)를 부르지 않는다 — 폼 모드는 저장된 모드로 대신한다
    assert "failedTabs.has(\"llm\") ? savedMode : llm.providerMode()" in _fn_body(main, "function formProviderMode()")
    assert "llm.providerMode()" not in _fn_body(main, "function restartDialog()")
    # 걸리는 시간 줄은 공용 restart_cost.js(6단계 Task 3·4 검토) — main.js는 폼 처리 방식을 formProviderMode()로 넘긴다(탭 함수를 직접 부르지 않는다).
    # 저장 뒤 다시 시작 창은 저장한 처리 방식(보낸 폼 — sentProviderMode, 7단계 최종 검토: 저장하는 동안 다시 고른 방식은 미적용이다)
    assert "restartCostText(formProviderMode())" in _fn_body(main, "function restartDialog()")
    assert "restartCostText(mode)" in _fn_body(main, "function offerRestartDialog(mode)")
    assert "if (!m) return savedMode;" in _fn_body(main, "function sentProviderMode(sent)"), "대화 모델 탭이 빠져 모드를 보내지 않았으면 저장된 모드"
    assert "function restartCostText(" not in main and "llm." not in _read("restart_cost.js")
    assert "llm.providerMode()" not in _fn_body(main, "async function applyConfig(")
    mode = main[main.index('window.addEventListener("oma:set-provider-mode"'):]
    mode = mode[:mode.index("\n});")]
    assert mode.index('failedTabs.has("llm")') < mode.index("llm.providerMode()")
    assert 'if (!failedTabs.has("llm")) llm.setConfigCollector(collectAll);' in boot


def test_dirty_tabs_dots_and_discard_button():
    """U18: 미적용 탭 버튼에 점, 설정 적용 툴팁에 바뀐 탭, [변경 취소]는 확인 뒤 새로 읽기. 기준선 규칙은 그대로."""
    dirty = _read("dirty.js")
    for needle in ("export function trackTabs", "export function onTabsChange", "tabBaseline = tabs ? tabStrings(tabs, true) : {};"):
        assert needle in dirty, f"{needle} 누락"
    main = _read("main.js")
    assert "dirty.trackTabs(collectByTab)" in main and "dirty.onTabsChange(renderDirtyTabs)" in main
    assert 'btn.classList.toggle("dirty", on)' in main and 't("바뀐 탭: {0}"' in main
    start = main.index('getElementById("revert-btn").addEventListener')
    handler = main[start:main.index("});", start)]
    assert "await confirmDialog(revertDialog())" in handler and "reloadPage(" in handler
    assert handler.index("await confirmDialog(") < handler.index("reloadPage(")
    css = _read_css("style.css")
    assert ".nav-btn.dirty::after" in css
    reload_js = _read("reload.js")
    assert "sessionStorage" in reload_js and "catch (_)" in reload_js
    assert reload_js.index("dirty.release()") < reload_js.index("location.reload()"), "새로 읽기 전 미적용 경고를 끈다"


def test_rebase_sites_stay_fixed_after_reload_helper():
    """기준선 재설정 자리 고정(스펙 apply-dirty §3-3) — main.js는 boot(지금 폼)·저장 성공(onSaved 뒤 — 보낸 폼)에서만 rebase하고, 페이지를
    떠날 때(종료 — 확인 뒤, 언어 전환·변경 취소·초기화·복원은 reloadPage가 한 번)는 판정을 끈다(dirty.release — 계획 7 검토 수정: rebase는
    이제 다시 판정하므로 키 칸에 글이 남아 있으면 떠날 때 경고가 났다)."""
    main = _read("main.js")
    assert main.count("dirty.rebase()") == 1 and main.count("dirty.rebase(snap)") == 1 and main.count("dirty.release()") == 1
    save = _fn_body(main, "async function applyConfig(")
    assert save.index("mod.onSaved(result, sent)") < save.index("dirty.rebase(snap)"), "저장 성공 rebase는 onSaved 루프 뒤"
    boot = main[main.index("async function boot()"):]
    assert boot.index("dirty.trackTabs(collectByTab)") < boot.index("dirty.rebase()"), "탭별 기준선도 boot rebase가 잡는다"
    lang = main[main.index('getElementById("lang-btn")'):]
    lang = lang[:lang.index("\n});")]
    assert "reloadPage(" in lang and "location.reload()" not in lang
    reload_js = _read("reload.js")
    assert reload_js.count("dirty.release()") == 1 and "dirty.rebase(" not in reload_js


def test_reset_restore_and_settings_cell_reload_the_page():
    """D6·N2: 서버 설정 초기화·DB 복원·serverSettings 셀 저장이 성공하면 페이지를 새로 읽는다(applyConfig는 부분 갱신이 불완전).
    대화 로그 초기화는 DB 브라우저 표와 기억 탭만 다시 읽는다."""
    sql = _read("tabs/sql.js")
    reset = _fn_body(sql, "async function onResetSettings()")
    assert "reloadWithNotice(message)" in reset
    imp = _fn_body(sql, "async function onImportFile(ev)")
    assert "reloadWithNotice(message" in imp and "refreshStatus()" not in imp
    clear = _fn_body(sql, "async function onClearLogs()")
    assert "await browser.refreshTables()" in clear and '"oma:db-changed"' in clear
    browser = _read("tabs/sql/browser.js")
    assert "export async function refreshTables()" in browser and "export function currentTableName()" in browser
    save = _fn_body(browser, "async function saveCell(")
    assert "table === SETTINGS_TABLE" in save and "reloadPage(" in save     # table = 이 편집을 연 그리드의 테이블(gridTable, 5d 마무리)
    assert 'const SETTINGS_TABLE = "serverSettings";' in browser
    assert '"oma:db-changed"' in _read("tabs/memory.js")


def test_provider_pick_only_changes_the_form_and_guides_a_first_api_switch():
    """U6·스펙 2026-10-13 control-panel-ui §5-2(계획 7): 처리 방식 고르기는 폼(대화 모델 탭 화면)만 바꾼다 — 창·저장 없이 미적용 표시만 켠다.
    모델 없이 외부 서비스를 고르면 안내 카드를 켜고(저장된 모드로 되돌리면 끈다), 모델을 고르기 전에는 [설정 적용]이 막힌다.
    7단계 최종 검토 — 저장하는 동안에도 고를 수 있다(예전에는 말없이 버렸다): 다른 칸처럼 미적용으로 남고, 저장 뒤의 일(기준선·저장값 기록·
    결과 줄·저장 뒤 다시 시작 창·첫 외부 서비스 안내)은 모두 보낸 폼을 본다."""
    main = _read("main.js")
    start = main.index('window.addEventListener("oma:set-provider-mode"')
    handler = main[start:main.index("\n});", start)]
    assert "confirmDialog(" not in handler and "applyConfig(" not in handler and "async" not in handler, "고르기는 저장·창 없이"
    assert "applying" not in handler, "저장하는 동안의 고르기도 받는다(폼만 바뀐다 — 미적용으로 남는다)"
    order = ['failedTabs.has("llm")', "if (mode === llm.providerMode()) return;", "llm.setProviderMode(mode);",
             'llm.showApiSetupNote(mode === "api" && mode !== savedMode && !llm.apiModelId());', "dirty.recheck();"]
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order)
    apply = _fn_body(main, "async function applyConfig(")
    order = ["const sent = snap.config;", "const mode = sentProviderMode(sent);", 'saved = mode === "api"', "mod.onSaved(result, sent);",
             "dirty.rebase(snap);", "await offerRestart(mode);"]
    assert [apply.index(x) for x in order] == sorted(apply.index(x) for x in order), "저장 뒤 결과 줄·다시 시작 창은 보낸 폼의 처리 방식"
    assert "formProviderMode()" not in apply
    saved = _fn_body(_read("tabs/llm.js"), "export function onSaved(")
    assert 'apiView.showSetupNote(providerMode() === "api" && sent.LLM_PROVIDER_MODE !== "api" && !apiView.modelId());' in saved, \
        "저장하는 동안 모델 없이 외부 서비스를 골랐으면 그 안내는 저장 뒤에도 남긴다"
    api = _read("tabs/llm/api_view.js")
    assert 'id="api-setup-note" hidden' in api and "export function modelId()" in api
    llm = _read("tabs/llm.js")
    assert "export function apiModelId()" in llm and "apiView.showSetupNote(false)" in llm


def test_update_tab_confirms_and_speaks_plainly():
    """U11·N3 → 탭별 기본 화면 5d(스펙 2026-10-13 control-panel-ui §4-8): [지금 업데이트]는 확인 창부터, 실패 문구는 서버가 싣는 쉬운 사유
    (status.error_text — 코드마다 한 문장은 서버 failure_text 한 곳, 웹 ERROR_TEXT 표는 지웠다)이고 원문(status.error·잡의 tech)은 '▸ 자세히',
    확인 요청 자체가 실패해도 "확인 중…"에 머물지 않고, 서버가 취소를 보지 않는 단계에서는 [취소]를 끈다."""
    from Core.manager.update.service import _FAILURE_TEXT, BUSY_PHASES, ERROR_CODES
    upd = _read("tabs/update.js")
    assert "const ERROR_TEXT" not in upd and set(_FAILURE_TEXT) == set(ERROR_CODES), "코드별 쉬운 사유는 서버 한 곳(failure_text)"
    assert ".slice(0, 60)" not in upd, "예외 원문 자르기 대신 서버의 쉬운 사유"
    # 다시 확인하는 동안은 지난 오류 대신 "확인 중…"(W1 검토 반영) — checking 판정이 오류 판정보다 먼저
    latest = _fn_body(upd, "function latestText(")
    assert latest.index('st.stage === "checking"') < latest.index("st.error &&")
    assert 'tMsg(st, "error_text")' in latest and '[tMsg(st, "error")]' in latest, "쉬운 사유는 서버 error_text, 원문은 '▸ 자세히'"
    result = _fn_body(upd, "function renderResult(")
    assert 't("업데이트하지 못했습니다. {0}", reason)' in result and 'tMsg(lastProgress, "tech")' in result
    assert 'st.stage !== "checking"' in result, "다시 확인하는 동안에는 지난 실패를 다시 알리지 않는다"
    # 진행 중 phase 목록은 한 곳(서버 BUSY_PHASES와 같은 값)
    busy = re.search(r"const BUSY_PHASES = \[([^\]]*)\]", upd)
    assert busy and re.findall(r'"([a-z]+)"', busy.group(1)) == list(BUSY_PHASES)
    assert upd.count('"downloading"') == 1 and "BUSY_PHASES.includes(" in _fn_body(upd, "function updating(")
    apply_fn = _fn_body(upd, "async function onApply()")
    assert apply_fn.index("await confirmDialog(applyDialog())") < apply_fn.index('"/api/update/apply"')
    confirm = _fn_body(upd, "function applyDialog()")
    assert "s.size_bytes" in confirm and "dirty.isDirty()" in confirm and "serverRunning" in confirm
    check = _fn_body(upd, "async function onCheck()")
    assert "failureOf(e, t(CHECK_FAILED))" in check.split("catch (e)")[1] and "setLatest(plain, tech);" in check
    assert "관리 서버" not in re.sub(r"//[^\n]*", "", upd), "화면 문구는 용어 사전대로(관리 패널) — api.js의 원문은 '▸ 자세히'로"
    # 서버가 검증 단계 사이마다 취소를 보므로(보고서 D12) [취소]는 준비 완료(staged)부터만 끈다
    locked = re.search(r"CANCEL_LOCKED_STAGES\s*=\s*\[([^\]]*)\]", upd)
    assert locked and set(re.findall(r'"([a-z]+)"', locked.group(1))) == {"staged", "applying"}
    assert "CANCEL_LOCKED_STAGES.includes(" in _fn_body(upd, "function renderProgress()")


def test_library_cancel_confirm_and_failed_rows():
    """U12: 받은 양이 있으면 취소 전에 묻고, 실패 줄은 빨강(상태 칸·상태 줄 — '실패'라는 글자로도 말한다) + [다시 시도](같은 항목을
    다시 요청). 서버 상태 글이 없을 때만 코드별 문구(DOWNLOAD_ERROR_TEXT)로 대신한다(줄 그리기 — tabs/library/rows.js).
    5b 마무리: 다시 받기·업데이트가 실패해도 받아 둔 것(실패 뒤 서버가 다시 본 installed)은 그대로 쓸 수 있다는 안내 줄, 확인 창·알림의
    캐릭터 말투 줄 이름은 캐릭터 이름까지("루시아(Qwen3.8 27B 8비트용)" — 줄에 보이는 "Qwen3.8 27B 8비트용"만으로는 어느 캐릭터인지 모른다)."""
    lib = _read("tabs/library.js")
    start = lib.index('cancel.addEventListener("click"')
    cancel = lib[start:lib.index("});", start)]
    assert "if (received > 0) {" in cancel and "await confirmDialog(cancelDownloadDialog(key, received, start))" in cancel
    assert cancel.index("await confirmDialog(") < cancel.index("/cancel`")
    assert "rowTitle(key)" in cancel
    title = _fn_body(lib, "function rowTitle(")
    assert 't("{0}({1}용)", item.character, t(modelName(item.model)))' in title and "loraItems(state)" in title
    row = _fn_body(_read("tabs/library/rows.js"), "export function paintRow(")
    assert 'state = t("실패")' in row and '"lib-status log-error"' in row and "row.dataset.state = kind" in row
    assert 't("다시 시도")' in row and 't("받기")' in row and "setText(start," in row, "실패 줄 버튼은 [다시 시도]"
    assert "DOWNLOAD_ERROR_TEXT[p.error_code]" in row
    assert 'kind === "failed" ? (installed ? t("이전에 받은 것은 그대로 있어 계속 쓸 수 있습니다") : "")' in row
    assert 'setText(document.getElementById(`lib-note-${key}`), note);' in row
    assert '.lib-row[data-state="failed"] .lib-state' in _read_css("style.css")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["{0}({1}용)"] == "{0} for {1}", "영어 확인 창도 'Cancel downloading Lucia for Qwen3.8 27B 8-bit?' 꼴"


def test_library_error_codes_match_server_download_codes():
    """웹 DOWNLOAD_ERROR_TEXT의 코드는 서버 다운로드 실패 코드(download_http.ERROR_CODES) 안에 있고, 같은 코드의 서버 상태 줄과
    문구가 같다 — 서버 문구와 웹 문구가 같은 번역 키를 쓴다(보고서 D17·U12)."""
    from Core.manager.download_http import ERROR_CODES
    from Core.manager.download_jobs import _ERROR_STATUS
    lib = _read("tabs/library/rows.js")                                       # 줄 그리기 모듈(탭별 기본 화면 5b)
    m = re.search(r"const DOWNLOAD_ERROR_TEXT = \{([\s\S]*?)\n\};", lib)
    texts = dict(re.findall(r'\b([a-z_]+): "([^"]+)"', m.group(1)))
    assert texts and set(texts) <= set(ERROR_CODES)
    for code, text in texts.items():
        assert _ERROR_STATUS[code] == text, code


def test_library_quiet_status_texts_match_server_download_jobs():
    """상태 줄에 따로 보이지 않는 서버 원문(rows.js QUIET_STATUS — 쉬는 줄의 첫 상태, 받는 동안의 일반 글)은 서버 download_jobs.py가 실제로
    보내는 글과 같다 — 서버 문구가 바뀌면 웹이 그 글을 상태 줄에 그대로 내보이게 되므로 여기서 잡는다(5b Task 2 품질 검토)."""
    import inspect

    from Core.manager import download_jobs
    m = re.search(r"const QUIET_STATUS = new Set\(\[([^\]]*)\]\);", _read("tabs/library/rows.js"))
    quiet = re.findall(r'"([^"]+)"', m.group(1))
    assert quiet == ["상태: 대기", "상태: 다운로드 중..."]
    assert download_jobs.BaseJob(bus=None, key="probe").last["status_text"] == quiet[0], "잡의 첫 상태 글"
    src = inspect.getsource(download_jobs)
    for text in quiet:
        assert f'ui_fields("status_text", "{text}")' in src, f"download_jobs.py가 보내지 않는 글: {text}"


def test_concept_generation_overwrites_without_asking_and_can_undo_once():
    """U13: 컨셉 칸에 글이 있어도 묻지 않고 만들고(계획 8 — 공통 설계 §6-2 "확인은 되돌릴 수 없는 동작에만"), 생성 뒤 [이전 글로 되돌리기]로 한 번
    되돌린다 — 덮었으면 완료 줄이 그 버튼을 말한다."""
    ch = _read("tabs/character.js")
    start = ch.index('btn.addEventListener("click", async () => {')
    handler = ch[start:ch.index("\n  });", start)]
    assert "confirmDialog" not in handler and "conceptDialog" not in ch and 'from "../dialog.js"' not in ch
    # 글 상자가 지난번에 만든 글 그대로면(손대지 않고 또 만들었다) 그 전에 기억한 글을 둔다 — 두 번 만들면 손으로 다듬은 글을 잃었다(8단계 검토)
    assert ("if (lastGenerated === null || concept.value !== lastGenerated) previousConcept = concept.value.trim() ? concept.value : null;"
            in handler)
    assert handler.index("concept.value = res.concept;") < handler.index("lastGenerated = concept.value;")
    assert "let lastGenerated = null;" in ch
    assert ("say(previousConcept === null ? done : `${done}. ${t(\"마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요\")}`, \"log-success\", [], true);"
            in handler), "덮었으면 되돌리는 길을 완료 줄에(새로 누른 결과라 같은 글이어도 다시 알린다)"
    assert 'id="ch-concept-undo" hidden' in ch
    undo = ch[ch.index('undo.addEventListener("click"'):]
    undo = undo[:undo.index("});")]
    assert "previousConcept = null;" in undo and "undo.hidden = true;" in undo


# ── 2026-09-29 점검 반영 W2(관리 패널 2) ─────────────────────────────────────
# W1 교훈: 코드 조각을 통째로 고정하지 않고 계약이 되는 토큰(id·API 경로·함수 이름·문구)만 본다.


def test_result_notice_sits_above_apply_and_fails_stay_until_closed():
    """U1: 사이드바 [설정 적용] 위 한 줄 알림 — 성공·경고는 잠시 뒤 사라지고 실패는 닫을 때까지 남는다. 누르면 기록·진단이 보일 때만 그 탭(홈 단계)."""
    html = _index_html()
    foot = html[html.index('<div id="sidebar-foot">'):html.index("</nav>")]
    assert 'id="result-notice"' in foot and foot.index('id="result-notice"') < foot.index('id="apply-btn"')
    assert 'class="notice-close"' in foot and 'class="notice-text"' in foot
    notice = _read("notice.js")
    for needle in ("export function notify(", "export function dismiss(", '"log-success"', '"log-warning"',
                   '"log-error"', 'nav-btn[data-tab="logs"]'):
        assert needle in notice, f"notice.js: {needle} 누락"
    lifetime = re.search(r"const LIFETIME_MS = \{([^}]*)\}", notice)
    assert lifetime and "ok" in lifetime.group(1) and "warn" in lifetime.group(1)
    assert "error" not in lifetime.group(1), "실패는 저절로 닫히지 않는다"
    assert 'from "./tabs/' not in notice, "notice.js는 탭 모듈을 import하지 않는다"
    css = _read_css("style.css")
    for needle in (".result-notice.notice-ok", ".result-notice.notice-warn", ".result-notice.notice-error"):
        assert needle in css, f"style.css: {needle} 누락"
    msg = re.search(r"\.result-notice \.notice-msg \{([^}]*)\}", css).group(1)
    assert "word-break: normal;" in msg and "overflow-wrap: anywhere;" in msg and "break-all" not in msg, \
        "알림 글은 낱말 중간에서 끊지 않는다(영어) — 칸보다 긴 낱말·경로만 아무 데서나(5c Task 1 품질 검토)"


def test_tab_log_wrappers_notify_but_server_log_stream_does_not():
    """U1: 각 탭의 log()·report() 래퍼가 알림으로 분기한다 — Ui/web/js 전부를 훑는다(예전 손 목록은 devices.js·logs.js의 report와
    profiles.js의 log를 빠뜨렸다 — 계획 8). 알림 없이 서버 기록에만 남기는 래퍼는 다른 이름이다(monitoring.js logOnly·preview.js logLine).
    기억·데이터·업데이트 탭은 카드 안 결과 줄이라 래퍼가 없다. 서버 WS 로그 핸들러(logs.js appendLog — 2단계)는 알림을 띄우지 않는다."""
    found = []
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js"):
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            for head in ("function log(", "function report("):
                if f"\n{head}" in src:
                    found.append(f"{rel} {head}")
                    assert "notify(message, css)" in _fn_body(src, f"\n{head}"), f"{rel}: {head} 래퍼가 알림으로 분기하지 않는다"
    assert len(found) >= 10, found
    logs = _read("tabs/logs.js")
    assert "notify(" not in _fn_body(logs, "export function appendLog("), "서버 로그 줄마다 알림이 뜨면 안 된다"
    assert 'on("log", appendLog)' in logs
    main = _read("main.js")
    assert 'from "./notice.js"' in main
    save = _fn_body(main, "async function applyConfig(")
    assert "notify(" in save and "report(" in save and "tErr(err)" in save and '"log-error"' in save


def test_post_reload_notice_goes_to_the_sidebar_not_the_log_top():
    """W1 후속: 새로 읽은 뒤의 안내는 System 로그 맨 위(서버 재생분보다 앞)가 아니라 사이드바 알림으로."""
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    tail = boot[boot.index("const back = reloadState();"):boot.index("connect();")]
    assert "notify(String(back.notice)" in tail and "appendLog" not in tail


def test_unreachable_manager_is_reported_in_plain_words():
    """W1 후속: 관리 서버에 닿지도 못하면 브라우저 원문("Failed to fetch") 대신 사람 말 — 부팅 실패 카드가 할 일을 덧붙인다."""
    api = _read("api.js")
    # 문장은 용어 사전의 '관리 패널' + 다음 할 일(5c 최종 검토 → 5d 마무리 — 예전 "관리 서버에 연결하지 못했습니다"), 브라우저 원문은 err.tech('▸ 자세히')
    assert 'const NETWORK_FAILURE = "관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요"; // loc-key' in api
    assert "관리 서버에 연결하지 못했습니다" not in api
    network = _fn_body(api, "export function networkError(cause)")
    assert "err.network = true;" in network and 'err.tech = cause ? String(cause) : "";' in network, \
        "fetch를 직접 쓰는 곳(download.js·tabs/sql.js)도 같은 꼴로 던지게 내보낸다"
    req = _fn_body(api, "async function req(")
    assert "try {" in req and "await fetch(path, opt)" in req and "throw networkError(cause);" in req
    dl = _read("download.js")
    assert 'import { networkError } from "./api.js";' in dl and "throw networkError(cause);" in _fn_body(dl, "export async function fetchFile(")
    assert "NETWORK_FAILURE" not in dl, "끊김 문장은 api.js 한 곳"
    main = _read("main.js")
    assert "err.network" in main
    boot_fail = _fn_body(main, "function showBootFailure(")
    # 끊겼으면 api.js의 공용 문장 하나뿐 — 다른 할 일(프로그램 파일 이름)·'관리 서버'를 덧붙이지 않는다(관리 패널 5d 최종 검토 — 계획 8)
    assert "openmascotai.py" not in boot_fail and "관리 서버" not in boot_fail and "tErr(err)" in boot_fail
    assert "[다시 시도]" in boot_fail


def test_library_rows_show_install_state_size_and_coming_soon():
    """U5 → 스펙 2026-10-13 control-panel-ui §4-3: 줄의 상태 칸은 쉬운 말 — "받지 않음 · 약 89MB" · "받는 중 42% · 12MB/s · 1분 남음" ·
    "설치됨 · 689MB" · "새 버전 있음" · "실패" · "아직 올라오지 않음"(리포 ID가 빈 항목 — 처음부터 [받기]가 꺼진다, 예전 '준비 중'(영어
    "Coming soon")은 기다리면 받아지는 것처럼 읽혀 2026-11-17 점검 PU-12에서 바꿨다 — 상태 줄에 "지금은 받을 수 없습니다" 한 줄) · "받을 수 없음".
    진행 막대는 받는 동안만(전체 크기를 모르면 값 없는 막대). 상태 줄은 서버 사람 말(머리 "상태: "를 뗀다)이 우선이고 코드별 문구는 서버 글이 없을 때만.
    5b 마무리: 받을 곳이 없는데 설치된 줄(직접 넣은 모델·말투)은 까닭 없는 흐린 [다시 받기] 대신 버튼을 숨기고, 크기를 모르는 동안의 값 없는
    막대는 빈 막대(0%)처럼 보이지 않게 흐르는 띠(움직임 줄이기면 멈춘 빗금)."""
    rows = _read("tabs/library/rows.js")
    row = _fn_body(rows, "export function paintRow(")
    for needle in ("p.installed === true", "p.available === false", 't("설치됨 · {0}", size)', 't("받지 않음 · 약 {0}", size)',
                   't("아직 올라오지 않음")', 't("받을 파일이 아직 올라오지 않아 지금은 받을 수 없습니다")',
                   't("새 버전 있음")', 't("다시 받기")', "sizeText(p.size_bytes)",
                   'start.disabled = kind === "off" || pending', "bar.hidden = !running", 'bar.removeAttribute("value")',
                   'const noSource = kind === "installed" && pending;', "start.hidden = running || noSource;"):
        assert needle in row, f"rows.js paintRow: {needle} 누락"
    assert '"준비 중"' not in row, "올라오기 전 줄을 '준비 중'으로 부르지 않는다(기다리면 받아지는 것처럼 읽힌다 — 점검 PU-12)"
    assert row.index("statusWords(p)") < row.index("DOWNLOAD_ERROR_TEXT[p.error_code]"), "서버 사람 말이 먼저"
    run = _fn_body(rows, "function runningText(")
    assert 't("받는 중 {0}%", pct)' in run and "`${speed}/s`" in run and "remainingText(p.eta_s)" in run
    assert 'const head = t("상태: {0}", "");' in _fn_body(rows, "export function statusWords(")
    css = _read_css("style.css")
    assert '.lib-row[data-state="installed"] .lib-state' in css and ".lib-desc:empty, .lib-status:empty, .lib-note:empty" in css
    for gone in (".lib-badge", ".card.lib-row-error"):
        assert gone not in css, f"style.css: 없앤 줄 모양 {gone} 잔존"
    flow = re.search(r"^\.lib-bar:indeterminate \{([^}]*)\}", css, re.M)
    assert flow and "animation: lib-bar-flow" in flow.group(1) and "@keyframes lib-bar-flow" in css
    assert ".lib-bar:indeterminate::-webkit-progress-bar" in css, "크롬 계열은 막대 바탕(--panel-2)이 띠를 가리지 않게"
    calm = css[css.index("@media (prefers-reduced-motion: reduce) {\n  .lib-bar:indeterminate"):]
    assert "animation: none;" in calm[:calm.index("\n}")] and "repeating-linear-gradient" in calm[:calm.index("\n}")]


def test_asr_large_model_is_disabled_until_installed():
    """U5: 음성인식 1.7B는 설치 전에는 고를 수 없다 — 저장값이 미설치 1.7B면 바꾸지 않고 경고만."""
    asr = _read("tabs/asr.js")
    sync = _fn_body(asr, "function syncModelAvailability(")
    for needle in ('option[value="1.7b"]', "asr17Installed !== true", "opt.disabled = missing", "asr-model-note"):
        assert needle in sync, f"asr.js syncModelAvailability: {needle} 누락"
    assert "payload.installed" in _fn_body(asr, "function applyDownloadState(")
    assert "syncModelAvailability();" in _fn_body(asr, "export function applyConfig(")


def _num_rules_js(src, const):
    """JS 상수 배열(PARAM_NUMS 등)의 {key, min, max, int} — 숫자 칸 범위 대조용."""
    m = re.search(r"const %s = \[([\s\S]*?)\n\];" % const, src)
    assert m, f"{const} 상수를 찾을 수 없음"
    out = {}
    for line in m.group(1).splitlines():
        key = re.search(r'key: "([A-Z_]+)"', line)
        if not key:
            continue
        mn = re.search(r"min: (-?[\d.]+)", line)
        mx = re.search(r"max: (-?[\d.]+)", line)
        out[key.group(1)] = (float(mn.group(1)), float(mx.group(1)) if mx else None, "int: true" in line)
    return out


def test_number_field_ranges_match_the_server_rules():
    """U7: 웹 숫자 칸 범위 = API 화면 = 서버 검증(config_service.NUMBER_RULES). 빈 칸 기본값은 DB 기본값(temperature 0.8)."""
    from Core.manager.config_service import NUMBER_RULES
    llm = _read("tabs/llm.js")
    api = _read("tabs/llm/api_view.js")
    rules = {**_num_rules_js(llm, "PARAM_NUMS"), **_num_rules_js(llm, "SAMPLING_NUMS")}
    api_rules = _num_rules_js(api, "SAMPLING")
    for key, (mn, mx, integer) in list(rules.items()) + list(api_rules.items()):
        rule = NUMBER_RULES[key]
        assert (mn, mx) == (rule.low, rule.high), f"{key}: 웹 {mn}~{mx} vs 서버 {rule.low}~{rule.high}"
        assert integer == rule.integer, f"{key}: 정수 여부가 다르다"
    for key in ("LLM_TEMPERATURE", "LLM_TOP_P", "LLM_PRESENCE_PENALTY", "LLM_FREQUENCY_PENALTY"):
        assert rules[key][:2] == api_rules[key][:2], f"{key}: 로컬·API 화면 범위가 다르다"
    assert re.search(r'key: "LLM_TEMPERATURE"[^\n]*def: 0\.8', llm), "빈 칸 기본값 = DB 기본값 0.8"
    assert "99.99" not in llm, "옛 Qt 상한(99.99)이 남았다"
    ctx = re.search(r'const CONTEXT = \{[^\n]*key: "API_CONTEXT_TOKENS"[^\n]*min: (\d+), max: (\d+)', api)
    assert ctx and (int(ctx.group(1)), int(ctx.group(2))) == (NUMBER_RULES["API_CONTEXT_TOKENS"].low,
                                                               NUMBER_RULES["API_CONTEXT_TOKENS"].high)


def test_number_fields_explain_on_change_and_block_apply():
    """U7: change 때 칸 옆 사유, 적용 전 검사(바꾼 값만 막고 저장값이 범위 밖이면 경고만). 컨텍스트 단위·자비스 하한 경고."""
    num = _read("num_field.js")
    for needle in ("export function problemOf(", "export function stateOf(", "export function renderReason(",
                   '"kept"', '"bad"', "export function revealField(", "details.open = true"):
        assert needle in num, f"num_field.js: {needle} 누락"
    llm = _read("tabs/llm.js")
    for needle in ("export function validateConfig()", "sameValue(raw, savedNums[f.key])", 'tab.addEventListener("change"',
                   "renderFieldReason(f)", 'unit: "토큰"', "llm-context-jarvis", "jarvis_context", "savedNums[f.key] = data[f.key]"):
        assert needle in llm, f"llm.js: {needle} 누락"
    main = _read("main.js")
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("});")]
    # 막힐 저장을 두고 묻지 않는다 — 처리 방식 창·재시작 창 모두 칸 검사 뒤(처리 방식 전환도 [설정 적용]이 저장한다 — 계획 7)
    assert click.index("blockedByInvalidFields()") < click.index("await confirmDialog(modeDialog(mode))") \
        < click.index("await confirmDialog(restartDialog())"), "막힐 저장을 두고 묻지 않는다"
    block = _fn_body(main, "function blockedByInvalidFields(")
    assert "mod.validateConfig" in block and "liveTabs()" in block and ".reveal()" in block


def test_getting_started_card_and_start_check():
    """홈 '처음 설정'(스펙 2026-10-13 control-panel-ui §3-2, 옛 U8 시작하기 카드) — 여섯 단계(필요한 파일·대화 모델·캐릭터·목소리(선택)·
    서버 시작·캐릭터 앱 — 안내만, 캐릭터 앱을 대신 실행하지 않는다), 상태 글 칩(완료·할 차례·대기·선택)과 바로 가기(goto.js — 새 탭 이름),
    ②는 받을 수 있는 모델이 아직 없으면 방법 보기 링크·판정 원문(model.tech)은 '▸ 자세히', ⑤ [시작]은 ①·②가 끝나야 누를 수 있다,
    ⑥은 캐릭터 앱이 하나라도 연결되면 완료. ①~③이 덜 됐을 때 뜨고 다 마치면 저절로 접히며, [닫기]는 이 창 세션 동안만, 홈 맨 아래
    "처음 설정 다시 보기"가 다시 연다. [시작]은 같은 점검(/api/setup-check — GPU 재열거 없음)으로 빠진 것을 확인창에 나열한다."""
    card = _read("tabs/monitoring/setup_card.js")
    steps = re.search(r"const STEPS = \[([\s\S]*?)\n\];", card).group(1)
    assert re.findall(r'id: "([a-z]+)"', steps) == ["files", "model", "character", "voice", "start", "apps"]
    assert re.findall(r'go: "([a-z]*)"', steps) == ["library", "llm", "character", "ttsfilter", "", "devices"]
    for needle in ('id="mon-setup"', 'tabindex="-1" hidden>', 'id="mon-setup-close"', 'id="mon-setup-reopen" hidden', 't("처음 설정 다시 보기")',
                   't("직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")', 't("방법 보기 ↗")', 'pageUrl("llm", language())',
                   'moreHtml("mon-step-model-more")', 'tMsg(model, "tech")', 'tMsg(model, "problem")', "essentialNames(missing)",
                   "v.modelsAvailable !== false", "v.appsSeen", "v.voiceOn === true", 't("할 차례")', 't("대기")',
                   't("선택", { ctx: "처음 설정 단계" })', "goLabel(s.go)", 'goTab(go.dataset.go, go.dataset.key || "")', "sessionStorage",
                   "removeItem(OLD_CLOSED_KEY)", "name.dataset.userText"):
        assert needle in card, f"setup_card.js: {needle} 누락"
    assert "localStorage.setItem" not in card and "localStorage.getItem" not in card, "[닫기]는 영구 숨김이 아니다(스펙 §3-2)"
    paint = _fn_body(card, "function paint(")
    for needle in ("flagOn(SEEN_KEY)", "reopened", "isClosed()", "allDone", "s.optional"):
        assert needle in paint, f"paint: {needle} 누락"
    start_btn = _fn_body(card, "function paintStart(")
    assert "steps.files.done && steps.model.done" in start_btn and "v.running" in start_btn, "⑤ [시작]은 ①·②가 끝나고 꺼져 있을 때만"
    for old in ("라이브러리 탭", "LLM 탭", "모델 ID", "API 모드"):
        assert old not in card, f"setup_card.js에 옛 이름 {old!r} — 새 탭 이름·쉬운 말로(3b 후속)"
    mon = _read("tabs/monitoring.js")
    for needle in ("setupCard.cardHtml()", "setupCard.reopenHtml()", "setupCard.init(", "setupCard.render(", "appsSeen",
                   "MODEL_DOWNLOAD_PREFIX", 'from "../essentials.js"', "/api/setup-check", "setupStarted"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    for gone in ("SETUP_CLOSED_KEY", "function stepHtml(", "function setupSteps(", "ESSENTIAL_LABELS", "function wireSetupCard(",
                 "라이브러리 탭", "LLM 탭"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — setup_card.js·essentials.js로 옮겼다"
    start = _fn_body(mon, "async function startServer(")
    assert "await refreshSetup()" in start and "await confirmDialog(startDialog(d))" in start
    assert start.index("await confirmDialog(") < start.index('"/api/server/start"')
    ask = _fn_body(mon, "function startDialog(")            # 창 글(계획 6 — 패널 안 창)
    assert "(다운로드 탭에서 받습니다)" in ask
    # 캐릭터 줄은 무엇이 비었는지 — 어디서 무엇을 할지(홈 마무리 — 괄호 속 탭 이름이 아니라 할 일까지). 준비 점검은 이름과 컨셉이 둘 다
    # 있어야 통과이고 두 칸을 따로 알려 주므로(readiness character.name·concept) 비어 있는 쪽만 말한다(5a Task 1 품질 검토 — 홈 최종 후속)
    for needle in ('t("캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', 't("캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")',
                   't("캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', "ch.name === true", "ch.concept === true"):
        assert needle in ask, f"startDialog: {needle} 누락"
    assert "이름이나 컨셉" not in ask and "(캐릭터 탭)" not in ask
    readiness = _read_core(os.path.join("manager", "readiness.py"))
    assert '"character": {"ok": name and concept, "name": name, "concept": concept}' in readiness
    handler = mon[mon.index('getElementById("mon-startstop").addEventListener'):]
    handler = handler[:handler.index("});")]
    assert "startServer()" in handler and '"/api/server/stop"' in handler
    # 서버 제어([시작]·[중지]·[다시 시작]) 실패는 사이드바 알림에도 보이는 쉬운 문장 하나 — 대괄호는 버튼 이름에만(예전 "[서버 재시작 실패] …",
    # 5c 최종 검토 → 5d 마무리). 다시 시작 문장은 main.js offerRestart와 같다
    assert 'callServerApi("/api/server/stop", STOP_FAILED)' in handler
    assert 'report(t(failed, tErr(err)), "log-error");' in _fn_body(mon, "async function callServerApi(") and "실패] {1}" not in mon
    for name, ko in (("START_FAILED", "서버를 켜지 못했습니다: {0}"), ("STOP_FAILED", "서버를 멈추지 못했습니다: {0}"),
                     ("RESTART_FAILED", "서버를 다시 시작하지 못했습니다: {0}")):
        assert f'const {name} = "{ko}"; // loc-key' in mon, f"monitoring.js: {name}"
    assert 'callServerApi("/api/server/start", START_FAILED);' in start
    assert 's.in === "running(ready)"' in _fn_body(mon, "function applyStatus("), "준비까지 간 세션은 ⑤를 마친다"
    assert "export function onSaved(" in mon, "설정 저장 뒤 다시 점검한다"


def test_home_setup_card_focus_redraw_list_and_wording():
    """홈 Task 5 품질 검토 — ① [닫기]·"처음 설정 다시 보기"를 키보드로 눌러도 포커스를 잃지 않는다: 닫으면 상태 카드 틀로(부르는 쪽이 focusStatus로
    넘긴다), 다시 열면 카드 틀로(role=group·tabindex=-1·aria-labelledby=제목), 포커스를 든 채 저절로 접혀도·⑤ [시작]이 포커스를 든 채 꺼져도
    상태 카드 틀로(홈 마무리). ② 5초 실행
    정보 갱신·상태 틀·설정 다시 읽기마다 부르는 render가 안 바뀐 것을 갈아 끼우지 않는다(단계 서명, ②의 '▸ 자세히'는 원문이 바뀔 때만 —
    끌어 잡은 글자 선택·펼침·화면 낭독기 위치 유지). ③ 단계는 <ol>/<li>(role=list·listitem), 번호는 끝까지 보이고 끝낸 단계는 색이 아니라
    글 칩 '완료'가 말한다. ④ ①~③에서 빠진 것을 본 적이 있다는 표시는 sessionStorage(새로 읽거나 언어를 바꿔도 카드가 사라지지 않게 —
    막힌 환경이면 이 페이지 동안만)에 두고 다 마치면 지운다. ⑤ 문구 — ② 받을 곳이 있으면 다운로드 먼저·⑥ 탭 이름(대괄호는 버튼에만)·④
    '선택'은 칩에만·⑤는 '이번에'·③ 괄호 앞 띄어쓰기, 영어 ⑤ 단계 이름은 "Start the server"(같은 원문을 쓰는 다른 곳은 그대로)."""
    card = _read("tabs/monitoring/setup_card.js")
    # ① 포커스
    html = _fn_body(card, "export function cardHtml(")
    for needle in ('id="mon-setup"', 'role="group"', 'aria-labelledby="mon-setup-title"', 'tabindex="-1"', '<h3 id="mon-setup-title">',
                   '<ol class="setup-steps" role="list">'):
        assert needle in html, f"cardHtml: {needle} 누락"
    init = _fn_body(card, "export function init(")
    close = init[init.index('getElementById("mon-setup-close")'):init.index('getElementById("mon-setup-reopen-btn")')]
    # [닫기] 뒤 포커스는 상태 카드 틀로 — 누른 [닫기]는 카드 안이라 paint의 안전장치(숨기기 전에 본 포커스)가 한 번만 옮긴다(홈 마무리 —
    # 처리기에서 또 부르면 두 번)
    assert "paint()" in close and "focusStatus()" not in close, "[닫기] 뒤 포커스는 paint가 상태 카드 틀로 — 처리기에서 다시 부르지 않는다"
    reopen = init[init.index('getElementById("mon-setup-reopen-btn")'):]
    assert "card.focus(" in reopen and reopen.index("paint()") < reopen.index("card.focus("), "다시 열면 포커스는 카드 틀로"
    paint = _fn_body(card, "function paint(")
    for needle in ("flagOn(SEEN_KEY)", "setFlag(SEEN_KEY, true)", "setFlag(SEEN_KEY, false)", 't("완료", { ctx: "처음 설정 단계" })',
                   "focusStatus()"):
        assert needle in paint, f"paint: {needle} 누락"
    assert paint.index("card.contains(document.activeElement)") < paint.index("card.hidden = isClosed()"), "숨기기 전에 포커스가 카드 안에 있었는지 본다"
    # ⑤ [시작]이 포커스를 든 채 꺼지면(서버가 켜지는 순간) 끄기 전에 상태 카드 틀로 — 꺼진 버튼에서는 포커스가 body로 떨어진다(홈 마무리)
    start_btn = _fn_body(card, "function paintStart(")
    assert "if (off && document.activeElement === btn) focusStatus();" in start_btn
    assert start_btn.index("focusStatus()") < start_btn.index("btn.disabled = off;"), "포커스를 옮긴 뒤에 끈다"
    mon = _read("tabs/monitoring.js")
    assert "focusStatus: statusCard.focusCard" in mon[mon.index("setupCard.init("):], "부르는 쪽이 상태 카드 틀로 포커스를 옮기는 함수를 넘긴다"
    assert "export function focusCard(" in _read("tabs/monitoring/status_card.js")
    # ② 안 바뀐 것은 다시 그리지 않는다
    paint_step = _fn_body(card, "function paintStep(")
    assert "stepSigs.get(s.id) === sig" in paint_step, "paintStep: 서명이 같으면 건드리지 않는다 — 서명 비교 누락"
    guard = paint_step.index("stepSigs.get(s.id) === sig")
    assert guard < paint_step.index("textContent") and guard < paint_step.index("replaceChildren()"), "서명이 같으면 글 칸을 건드리지 않는다"
    extra = _fn_body(card, "function paintModelExtra(")
    assert "tech !== shownTech" in extra, "paintModelExtra: '▸ 자세히'는 원문이 바뀔 때만 다시 채운다 — 원문 비교 누락"
    assert extra.count("fillMore(") == 1 and extra.index("tech !== shownTech") < extra.index("fillMore("), "fillMore는 원문 비교 뒤에 한 번만"
    # ③ 목록 구조 — 번호는 끝까지, 상태는 글 칩
    step = _fn_body(card, "function stepHtml(")
    for needle in ('<li class="setup-step" id="mon-step-${s.id}" role="listitem">', '<span class="step-mark">${s.mark}</span>', "</li>"):
        assert needle in step, f"stepHtml: {needle} 누락"
    assert "data-mark" not in card and '"✓"' not in card, "끝낸 단계도 번호를 ✓로 바꾸지 않는다 — 글 칩 '완료'가 말한다"
    css = _read_css("style.css")
    for needle in (".setup-steps { margin: 4px 0 0; padding: 0; list-style: none; }",
                   ".setup-step.done .step-state { border-color: var(--ok); color: var(--ok); }",
                   '.setup-step.done .step-state::before { content: "✓ "; content: "✓ " / ""; }',
                   ".setup-card:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }"):
        assert needle in css, f"style.css: {needle} 누락"
    # ④ 빠진 것을 본 적이 있다는 표시 — 이 창 세션 동안(새로 읽어도), 막힌 환경이면 이 페이지 동안만
    assert 'const SEEN_KEY = "oma.setupSeen";' in card, "빠진 것을 본 표시의 저장 키(sessionStorage)"
    assert "localStorage.setItem" not in card, "이 창 세션 동안만 — 영구 저장은 아니다"
    flags =_fn_body(card, "function flagOn(") + _fn_body(card, "function setFlag(")
    for needle in ("if (here[key]) return true;", "window.sessionStorage.getItem(key)", "here[key] = on;", "window.sessionStorage.setItem(key",
                   "window.sessionStorage.removeItem(key)"):
        assert needle in flags, f"flagOn/setFlag: {needle} 누락"
    # ⑤ 문구
    compute = _fn_body(card, "function computeSteps(")
    for needle in ('t("다운로드 탭에서 대화 모델을 받은 뒤 대화 모델 탭에서 고르고 [설정 적용]을 누르세요")', "!model.name && v.modelsAvailable !== false",
                   't("이번에 서버를 켰습니다")', "다른 컴퓨터: 기기 연결 탭에서 접속을 허용하세요", "[설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)"):
        assert needle in compute, f"computeSteps: {needle} 누락"
    for old in ("[기기 연결]", "하는 편이 편합니다", "(선택)", "서버가 켜졌습니다"):
        assert old not in card, f"setup_card.js에 옛 문구 {old!r}"
    # ③은 준비 점검(readiness — 이름과 컨셉)과 같은 두 칸을 캐릭터 탭의 칸 이름 그대로 — '성격'은 컨셉을 만드는 재료라 말하지 않는다
    # (홈 최종 검토 후속). 점검이 두 칸을 따로 알려 주므로 하나만 비었으면 그 칸만 말한다(5a Task 1 품질 검토).
    # [설정 적용]은 사이드바의 그 버튼(index.html #apply-btn)
    for needle in ('t("이름과 컨셉이 정해져 있습니다")',
                   't("캐릭터 탭에서 캐릭터 이름과 캐릭터 컨셉을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)")',
                   't("캐릭터 탭에서 캐릭터 컨셉을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)")',
                   't("캐릭터 탭에서 캐릭터 이름을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)")',
                   "ch.name === true", "ch.concept === true"):
        assert needle in compute, f"computeSteps: {needle} 누락"
    for old in ("이름과 성격을 정하고", "이름과 성격이 정해져"):
        assert old not in card, f"③은 '성격'이 아니라 캐릭터 컨셉 — 준비 점검은 이름과 컨셉을 본다({old!r})"
    character_tab = _read("tabs/character.js")
    # 캐릭터 탭의 칸 이름 — '이름' 카드의 '캐릭터 이름' 칸, '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(탭별 기본 화면 5c)
    assert '<label for="ch-name" class="field-label">${t("캐릭터 이름")}</label>' in character_tab, "캐릭터 탭의 칸 이름"
    assert '<h3>${t("캐릭터 컨셉")}<span class="muted">' in character_tab, "캐릭터 탭의 칸 이름"
    assert '<button id="apply-btn" class="accent">설정 적용</button>' in _index_html()
    assert 't("서버 시작", { ctx: "처음 설정 단계" })' in card, "⑤ 단계 이름은 문맥 키(같은 원문을 쓰는 다른 곳의 영어는 그대로)"
    assert 't("목소리 켜기")' in card, "④ 단계 이름 — '선택'은 칩에만"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    # 예전에 같은 원문을 쓰던 서버 시작 실패 알림("[서버 시작 실패] …")은 한 문장이 됐다(5d 마무리 — "서버를 켜지 못했습니다: {0}")
    assert en[("서버 시작", "처음 설정 단계")] == "Start the server", "⑤ 단계 이름은 문맥 키"
    # 상태 칩 영어는 모두 소문자(done · up next · waiting · optional) — '완료'·'선택'은 다른 곳의 같은 원문과 따로 옮긴다(홈 마무리)
    chips = [en[("완료", "처음 설정 단계")], en[("할 차례", "")], en[("대기", "")], en[("선택", "처음 설정 단계")]]
    assert chips == ["done", "up next", "waiting", "optional"], chips
    assert "optional" not in en[("목소리 켜기", "")].lower()
    download_first = en[("다운로드 탭에서 대화 모델을 받은 뒤 대화 모델 탭에서 고르고 [설정 적용]을 누르세요", "")]
    assert f"[{en[('설정 적용', '')]}]" in download_first, "영어 단추 이름 그대로"
    assert "Downloads tab" in download_first and "Chat model tab" in download_first
    devices = en[("이 컴퓨터: OpenMascotAI를 실행하세요 · 다른 컴퓨터: 기기 연결 탭에서 접속을 허용하세요", "")]
    assert devices.endswith("on the Devices tab") and "[" not in devices, "탭 이름에는 대괄호를 쓰지 않는다(대괄호는 버튼 이름)"
    character_step = en[("캐릭터 탭에서 캐릭터 이름과 캐릭터 컨셉을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)", "")]
    for name in (en[("캐릭터 이름", "")], en[("캐릭터 컨셉", "")], f"[{en[('설정 적용', '')]}]"):
        assert name in character_step, f"영어 ③도 캐릭터 탭의 칸 이름·단추 이름 그대로 — {name!r}"
    for field in ("이름", "컨셉"):     # 하나만 빈 ③ — 그 칸 이름과 단추 이름 그대로
        one = en[(f"캐릭터 탭에서 캐릭터 {field}을 정하고 [설정 적용]을 누르세요 (서버를 켜기 전에 해 두면 좋습니다)", "")]
        assert en[(f"캐릭터 {field}", "")] in one and f"[{en[('설정 적용', '')]}]" in one, f"영어 ③({field}만 빔): {one!r}"


def test_llm_tab_basic_model_card_and_advanced_cards():
    """대화 모델 탭 이 컴퓨터 화면(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면은 '대화 모델' 카드 하나(대화 모델·캐릭터 말투(LoRA)
    드롭다운 — 항목 글은 폴더·파일 이름이라 data-user-text, [목록 새로고침]·[모델 폴더 열기]). 나머지는 '고급 설정 보기'를 켜야 보이는
    카드 셋 — '성능·메모리'(컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성(MTP)·SWA), '그래픽카드 세부'(실행 백엔드·카드별
    사용/비율·분할 방식·합친 모델 줄 — 텐서 병렬이거나 합친 모델 파일이 있거나 만드는 중일 때), '샘플링'([기본값으로]). 예전 <details>
    '고급 설정' 접기는 없앤다. 칸마다 설정 키 표시(settingAttrs), id와 #tab-llm 이벤트 위임은 그대로(U9). 품질 검토(5a Task 1): 모델 넣는
    곳 안내는 버튼에 기대지 않는다([모델 폴더 열기]는 고른 모델의 폴더를 연다), 분할 방식 옆 경고는 합치기 상태별 버튼 이름, 고를 수 없는
    폴더의 사유는 고급 요약 줄에도, 기본 카드 풍선 도움말은 쉬운 이름. 5a 마무리: 레이어 분할에서 낡거나 손상된 합친 모델 줄은 지우는 길만."""
    llm = _read("tabs/llm.js")
    assert '<details class="card advanced"' not in llm and 'id="llm-advanced"' not in llm
    tpl = llm[llm.index('document.getElementById("tab-llm").innerHTML'):llm.index("modeCard.init(state)")]

    def card(card_id):
        """그 카드의 여는 태그부터 다음 카드 앞까지 — 여는 태그를 통째로 잡아 속성 순서(id·data-level)와 무관하게 본다."""
        at = tpl.index(f'id="{card_id}"')
        start = tpl.rindex("<div", 0, at)
        nxt = tpl.find('<div class="card"', at)
        return tpl[start:nxt if nxt > 0 else len(tpl)]

    model = card("llm-model-card")
    assert "data-level" not in model[:model.index(">")], "'대화 모델' 카드는 기본 화면"
    assert 't("대화 모델")' in model and "modelSelect.html()" in model and 'class="card-note"' in model
    # 모델 넣는 곳 안내는 버튼에 기대지 않는다 — [모델 폴더 열기]는 고른 모델의 폴더를 연다(model_select.js openFolder → currentFolder()).
    # 기본 화면 글이라 폴더 경로(Models/LLM)는 풍선 도움말에만 둔다('LLM'은 기본 화면 금지어)
    assert "[모델 폴더 열기]로 연 폴더" not in model and "[모델 폴더 열기]는 고른 모델의 폴더를 엽니다" in model
    assert "'없음 (원래 말투)'를 고르면" in model and "없음이면" not in model
    for card_id, title, needles in (
        ("llm-perf", "성능·메모리", ("numFieldHtml(PARAM_NUMS[0])", 'id="llm-threads"', 'settingAttrs("CPU_THREADS")',
                                    'id="llm-cache-quant"', 'settingAttrs("CACHE_QUANT")', "numFieldHtml(PARAM_NUMS[1])",
                                    "modelSelect.mtpHtml(radioHtml)", 'radioHtml("llm-swa"', 'settingAttrs("SWA_FULL")')),
        ("llm-gpu-card", "그래픽카드 세부", ('id="llm-backend"', 'settingAttrs("BACKEND")', 'settingAttrs("GPU_INDEX", "GPU_SPLIT")',
                                         'id="llm-split-mode"', 'settingAttrs("SPLIT_MODE")',
                                         '<div id="llm-merge-wrap" hidden>${modelSelect.mergeHtml()}</div>')),
        ("llm-sampling", "샘플링", ("SAMPLING_NUMS.map(numFieldHtml)", 'id="llm-sampling-defaults"')),
    ):
        body = card(card_id)
        assert 'data-level="advanced"' in body[:body.index(">")], f"{card_id}: '고급 설정 보기'를 켜야 보이는 카드"
        assert f't("{title}")' in body, f"{card_id}: 제목 {title}"
        for needle in needles:
            assert needle in body, f"{card_id}: {needle} 누락"
    assert "settingAttrs(f.key)" in _fn_body(llm, "function numFieldHtml("), "숫자 칸도 설정 키 표시"
    upd = _fn_body(llm, "function updateBackendControls(")
    # 합친 모델 줄은 텐서 병렬일 때, 그리고 합친 모델 파일이 있거나 만드는 중일 때 — 레이어 분할로 바꾼 뒤에도 지우고 취소할 수 있게
    # (5a Task 1 품질 검토 — 대신 정한 결정)
    for needle in ('merge.running || ["ok", "stale", "broken"].includes(merge.state)',
                   'mergeWrap.hidden = split.value !== "tensor" && !hasMerged', "noteText = mergeWarning(merge)",
                   "t(ESSENTIAL_NAMES.LlamaCppCuda)"):
        assert needle in upd, f"updateBackendControls: {needle} 누락"
    # 분할 방식 옆 경고는 합치기 상태별 — 합친 모델 줄에 실제로 있는 버튼 이름으로(model_select renderMerge와 같은 갈래 순서)
    warn = _fn_body(llm, "function mergeWarning(")
    for needle in ("m.running", 'm.state === "ok"', 'm.state === "stale" || m.state === "broken"', "아래 [다시 만들기]를 누르세요",
                   "m.blocked", "아래 [합친 모델 만들기]로 만드세요", "아래 합친 모델 줄의 상태를 확인하세요"):
        assert needle in warn, f"mergeWarning: {needle} 누락"
    assert warn.index("[다시 만들기]") < warn.index("m.blocked") < warn.index("[합친 모델 만들기]")
    for old in ("라이브러리 탭", "모델 지정", 'getElementById("llm-advanced")'):
        assert old not in llm, f"llm.js에 옛 이름·자리 {old!r}"
    assert "function resetSamplingDefaults()" in llm and "dirty.recheck()" in _fn_body(llm, "function resetSamplingDefaults()")
    assert 'tab.addEventListener("input", onFormChange)' in llm and 'tab.addEventListener("change", onFormChange)' in llm
    sel = _read("tabs/llm/model_select.js")
    html = _fn_body(sel, "export function html(")
    for needle in ('t("대화 모델")', 't("캐릭터 말투(LoRA)")', 't("목록 새로고침")', 't("모델 폴더 열기")',
                   'settingAttrs("LOCATION", "LOCATION_MODEL", "MMPROJ_PATH", "MTP_PATH")', 'settingAttrs("LORA_PATH")',
                   '<div class="row" data-level="advanced"><span id="llm-model-summary"'):
        assert needle in html, f"model_select.js html(): {needle} 누락"
    for select_id in ("llm-model-select", "llm-lora-select"):
        tag = re.search(r'<select id="%s"[^>]*>' % select_id, html).group(0)
        assert "data-user-text" in tag, f"{select_id}: 항목 글은 폴더·파일 이름(사용자 데이터 — 기본 화면 글 검사에서 뺀다)"
    # 기본 카드 풍선 도움말은 쉬운 이름 — 맨 "LoRA"·"MTP"·"루트" 대신(폴더 이름 Models/LLM은 그대로, 파일 형식 GGUF·mmproj는 쓰지 않는다 —
    # 빠진 파일은 고급 요약 줄에서, 계획 8)
    assert "MTP·LoRA 선택" not in sel and "필요한 파일이 빠진 폴더는 고를 수 없고" in sel and "코어 GGUF" not in sel
    assert "Models/LLM 루트" not in sel and "고른 모델이 없으면 모델 폴더들이 있는 곳(Models/LLM)을 엽니다" in html
    assert "텐서 병렬(고급 설정)" not in sel, "합친 모델 풍선 도움말 — 없어진 '고급 설정' 접기 이름"
    # 고를 수 없는 폴더의 사유는 풍선 도움말에만 두지 않는다 — 고급 요약 줄에 폴더·사유 목록(renderSummary)
    summary = _fn_body(sel, "function renderSummary(")
    for needle in ('entries.filter((e) => e.status !== "ok")', 'tMsg(e, "problem")', 't("고를 수 없는 폴더: {0}"'):
        assert needle in summary, f"renderSummary: {needle} 누락"
    assert "blocked" in _fn_body(sel, "function renderMerge("), "합칠 수 없음(만들기 버튼 없음)을 llm.js 경고에 넘긴다"
    # 레이어 분할에서 낡은·손상 합친 모델(5a 마무리) — 쓰지 않는 파일이라 다시 만들라고 하지 않고([다시 만들기]·예상 크기·K-양자 안내 없이)
    # [합친 모델 삭제]로 지우는 길만. 분할 방식은 llm.js가 알리고(setSplitMode — 바뀔 때만 상태를 다시 읽는다, 되돌아 부르기가 멈추게)
    merge = _fn_body(sel, "function renderMerge(")
    unused = 'const unused = !running && splitMode !== "tensor" && (state === "stale" || state === "broken");'
    layer = 't("합친 모델은 레이어 분할에서는 쓰지 않습니다 — 필요 없으면 [합친 모델 삭제]로 지우세요")'
    assert unused in merge and layer in merge and 't("합친 모델 삭제")' in _fn_body(sel, "export function mergeHtml(")
    branch = merge[merge.index("} else if (unused) {"):merge.index('} else if (state === "stale") {')]
    assert "showDelete = true;" in branch and "showStart" not in branch and "estimate_text" not in branch, "지우는 길만, 크기 안내 없이"
    assert merge.index('state === "ok"') < merge.index("} else if (unused) {") < merge.index('} else if (state === "stale") {')
    assert 'if (!running && !unused && state !== "ok" && Number(data.upgraded) > 0)' in merge, "K-양자 안내도 뺀다"
    split_mode = _fn_body(sel, "export function setSplitMode(")
    assert "if (next === splitMode) return;" in split_mode and "if (mergeQuery()) refreshMergeStatus();" in split_mode
    assert 'let splitMode = "layer";' in sel
    assert upd.index("modelSelect.setSplitMode(split.value);") < upd.index("const merge = modelSelect.mergeState();"), \
        "분할 방식은 합친 모델 상태를 읽기 전에 알린다"
    mtp = _fn_body(sel, "export function mtpHtml(")
    assert 'id="llm-mtp-group"' in mtp and 'settingAttrs("MTP_ENABLED")' in mtp and 't("빠른 생성 (MTP)")' in mtp
    assert 'id="llm-lora-merge-row"' in _fn_body(sel, "export function mergeHtml(") and "llm-lora-merge-row" not in html
    assert 'const NONE_TEXT = "없음 (원래 말투)"' in sel and "t(INVALID_TEXT, name)" in sel
    for old in ("라이브러리", '"(없음)"', "LoRA</label>"):
        assert old not in sel, f"model_select.js에 옛 문구 {old!r}"
    css = _read_css("style.css")
    assert "details.advanced" not in css and ".adv-group" not in css, "없앤 접기 상자의 스타일이 남았다"


def test_web_strings_do_not_name_the_old_advanced_fold():
    """대화 모델 탭의 예전 '고급 설정' 접기 상자(<details>)는 없어졌다(5a Task 1) — 고급 칸은 '고급 설정 보기'를 켜야 보이는 카드에 있다.
    번역 표(en.json — 웹과 서버의 화면 문구 전부)의 원문이 옛 접기 상자("고급 설정에서/의 …", "텐서 병렬(고급 설정)")를 가리키지 않는다.
    예외는 숨긴 값 알림 한 줄(5a Task 9 — 아직 없을 수 있다)뿐: 그 '고급 설정'은 접기 상자가 아니라 '고급 설정 보기'로 보이는 칸들이다."""
    allowed = {"고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})"}      # 5a Task 9 숨긴 값 알림(hidden_values.js)
    old_fold = re.compile(r"고급\s*설정(?!\s*보기)")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        sources = {e["ko"] for e in json.load(f)["entries"]}
    assert any("고급 설정 보기" in ko for ko in sources), "en.json 원문을 못 읽음 — 경로 확인"
    hits = sorted(ko for ko in sources if old_fold.search(ko) and ko not in allowed)
    assert not hits, "없어진 '고급 설정' 접기 상자를 가리키는 문구 — '고급 설정 보기'와 카드 이름으로:\n" + "\n".join(hits)


def test_accessibility_labels_keyboard_escape_and_contrast():
    """U14: 숫자·select 라벨 연결(for), 파일 선택기·DB 표·사용량 행 키보드(Enter/Space), 모달 Esc, 토글 글자 대비."""
    bare_label = re.compile(r"<label(?![^>]*\bfor=)[^>]*>(?!\s*<input)")
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
                hit = bare_label.search(_read(rel))
                assert not hit, f"{rel}: 칸과 묶이지 않은 label — {hit.group(0) if hit else ''}"
    fp = _read("filepicker.js")
    for needle in ("li.tabIndex = 0", '"Escape"', 'document.addEventListener("keydown", onKey)',
                   'document.removeEventListener("keydown", onKey)', 'e.key === "Enter"', 'e.key === " "'):
        assert needle in fp, f"filepicker.js: {needle} 누락"
    browser = _read("tabs/sql/browser.js")
    grid = _fn_body(browser, "function renderGrid(")
    assert "td.tabIndex = 0" in grid and 'ev.key === "Enter"' in grid and 'ev.key === " "' in grid
    rows = _fn_body(_read("tabs/logs/usage.js"), "function renderUsageRows(")
    assert "modelRow.tabIndex = 0" in rows and '"aria-expanded"' in rows and 'e.key === "Enter"' in rows
    css = _read_css("style.css")
    active = re.search(r"\.seg button\.active\s*\{([^}]*)\}", css).group(1)
    assert "#fff" not in active and "color: #0d1220" in active, "토글 글자 대비 4.5:1 이상(짙은 글자)"


def test_log_tools_and_diagnostics_copy_without_secrets():
    """U19: 로그창 [복사]·경고·오류만·세로 크기 조절, [진단 정보 복사](상태 API 값 요약 — API 키·대화 원문 없음). 진단 정보 글은
    홈 단계에서 monitoring/diag_copy.js로 옮겼고 지금 진단(status.diagnosis)·판정 원문(model.tech·db_error_tech)을 더한다."""
    card = _read("tabs/monitoring/problem_card.js")                            # 진단 두 버튼은 홈 '문제' 카드(홈 단계)
    dc = _read("tabs/monitoring/diag_copy.js")
    logs = _read("tabs/logs.js")                                               # 로그창 도구는 '기록·진단' 탭(2단계)
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert 'id="mon-diag-copy"' in card and 'from "../../clipboard.js"' in dc
    clip = _read("clipboard.js")                                                # 클립보드 도우미는 공용 모듈(2단계)
    assert "navigator.clipboard.writeText" in clip and 'document.execCommand("copy")' in clip
    text = _fn_body(dc, "function diagnosticsText(")
    for needle in ("state.version", "state.platform", "port_conflicts", "db_error", "diagLines", "llama_installed_builds",
                   "s.diagnosis", 'tMsg(d, "summary")', 'tMsg(m, "tech")', 'tMsg(state, "db_error_tech")'):
        assert needle in text, f"진단 정보에 {needle} 누락"
    for secret in ("API_KEY", "log-llm", "api-key"):
        assert secret not in text, f"진단 정보에 {secret}이(가) 들어가면 안 된다"
    assert 'p.channel === "llm"' in _fn_body(dc, "function trackDiagnosis("), "대화(LLM 채널) 줄은 모으지 않는다"
    copy = _fn_body(dc, "export async function copyDiagnostics(")
    for path in ('"/api/state"', '"/api/setup-check"', '"/api/server/runtime"'):
        assert path in copy
    rule = re.search(r"\.log-pane\s*\{([^}]*)\}", _read_css("style.css")).group(1)
    assert "resize: vertical" in rule
    assert ".log-pane.only-problems" in _read_css("style.css")


def test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis():
    """U20: GPU 부하 %(없으면 "—"), 클라이언트 연결 수, 올라간 모델·컨텍스트, 최근 [진단] 두 줄 고정, 캐시 쓰기 칸(S2 후속)."""
    mon = _read("tabs/monitoring.js")
    usage = _read("tabs/logs/usage.js")                                        # GPU·API 사용량 카드는 '기록·진단' 탭(2단계)
    meter = _fn_body(_read("gpu_meter.js"), "export function createGpuMeter(")  # 줄 그리기는 공용 gpu_meter.js(홈 단계)
    assert "gpu_load" in meter and "row.load" in meter and '"—"' in meter
    assert "-load-${i}" in _fn_body(_read("gpu_meter.js"), "function buildRows(")      # 부하 칸 id는 줄을 만들 때 달고, 틱마다 그 요소의 글만 바꾼다
    assert 'idPrefix: "mon-gpu", load: true' in usage
    srv = _read("tabs/logs/server_state.js")          # 연결 수 자리·모델·컨텍스트 줄은 '기록·진단' 서버 상태 카드(홈 단계)
    assert 'id="st-out-count"' in srv and "/api/server/runtime" in mon and "RUNTIME_REFRESH_MS" in mon
    rt = _fn_body(srv, "function renderRuntime(")
    assert "d.clients" in rt and "d.model" in rt and "d.context" in rt
    assert "d.clients" in _fn_body(mon, "function renderRuntime("), "홈 부품 줄 '캐릭터 앱'은 연결 수를 쓴다"
    dc = _read("tabs/monitoring/diag_copy.js")    # [진단] 줄은 진단 정보 글에만 모은다(홈 단계 — 화면은 구조화된 진단의 '문제' 카드)
    assert '"[진단]"' in _fn_body(dc, "function trackDiagnosis(")
    assert 'on("log", trackDiagnosis)' in dc and 'on("reconnect", resetDiagnosis)' in dc
    assert "cache_write_tokens" in _fn_body(usage, "function usageRow(") and 't("캐시 쓰기")' in usage


def test_monitoring_lists_connected_clients_under_the_lamps():
    """스펙 2026-10-13 §7: 상태 카드 정보 줄 아래 "연결된 캐릭터 앱:" 행 — client_list를 그리고, 기기 이름은 textContent·title로만
    (innerHTML 금지), 비면 행을 숨긴다. 시간 문구는 방금/N분/N시간/N일."""
    mon = _read("tabs/monitoring.js")
    assert 'id="mon-clients-row" hidden' in mon and 'id="mon-clients"' in mon
    assert "d.client_list" in _fn_body(mon, "function renderRuntime(")
    rc = _fn_body(mon, "function renderClients(")
    assert "textContent" in rc and 'setAttribute("title"' in rc and "innerHTML" not in rc
    assert "row.hidden = true" in rc and "row.hidden = false" in rc and 't("연결된 캐릭터 앱:")' in rc
    cl = _read("client_list.js")                                               # 표시 규칙은 기기 연결 탭과 함께 쓴다(2단계)
    assert 't("이 컴퓨터")' in _fn_body(cl, "export function clientDisplayName(")
    assert 't("안경")' in _fn_body(cl, "export function clientKindLabel(")
    ago = _fn_body(cl, "export function connectedAgoText(")
    assert 't("방금 접속")' in ago and 't("{0}분 전 접속"' in ago and 't("{0}시간 전 접속"' in ago and 't("{0}일 전 접속"' in ago
    assert "clientsSig" in rc and "replaceChildren" in rc                     # 서명이 같으면 다시 안 그린다(풍선 유지)
    assert "client_id" not in rc                                               # 기기 고유 식별자는 절대 그리지 않는다
    assert "client_id" not in _fn_body(cl, "export function clientDisplayName(")
    dc = _read("tabs/monitoring/diag_copy.js")                                 # 진단 정보 글은 monitoring/diag_copy.js(홈 단계)
    assert "client_list" not in _fn_body(dc, "function diagnosticsText(")       # 진단 정보 복사 글에는 이름·주소가 들어가지 않는다(스펙 §7-2)


def test_integrated_gpu_is_unchecked_on_first_install_only():
    """조사 A8 #9: 저장된 GPU 구성이 없는 첫 설치에서 외장 GPU가 있으면 내장은 기본 해제, 이름 뒤 "(내장)", 내장만 있으면 API 안내."""
    util = _read("gpu_util.js")
    assert "export function gpuLabel(" in util and 't("(내장)")' in util and "info.integrated" in util
    gpu = _read("tabs/llm/gpu.js")
    first = _fn_body(gpu, "function isFirstInstall(")
    assert "if (!savedConfig) return false;" in first and "GPU_DEVICES" in first, "설정이 오기 전·GPU가 바뀐 경우는 첫 설치가 아니다"
    skip = _fn_body(gpu, "function skipIntegratedByDefault(")
    assert "isFirstInstall()" in skip and "gpu.integrated" in skip and "!g.integrated" in skip
    assert "skipIntegratedByDefault(gpu)" in _fn_body(gpu, "function initialSelection(")
    assert "isFirstInstall()" in _fn_body(gpu, "export function applyGpuConfig(")
    assert "g.integrated" in _fn_body(gpu, "function renderIntegratedNote(") and 'id="llm-gpu-igpu-note"' in _read("tabs/llm/estimate.js")
    for rel in ("tabs/llm/gpu.js", "tabs/ttsfilter/aux_gpu.js", "tabs/asr.js"):
        assert "gpuLabel(info)" in _read(rel), f"{rel}: GPU 이름은 gpuLabel로((내장) 표시)"


def test_update_tab_links_release_notes_and_names_disk_and_permission():
    """조사 A8 #14: '바뀐 점 보기 ↗'(서버 notes_url, https만, 기본 브라우저 — target=_blank). S4 후속: 공간 부족·권한 실패도 서버가 쉬운
    사유를 싣는다(failure_text — 웹 업데이트 탭은 그 글을 그린다, 탭별 기본 화면 5d)."""
    from Core.manager.update.service import failure_text
    upd = _read("tabs/update.js")
    for needle in ('id="upd-notes"', 'target="_blank"', 'rel="noopener"', "st.notes_url", 'protocol === "https:"', 't("바뀐 점 보기 ↗")'):
        assert needle in upd, f"update.js: {needle} 누락"
    assert "renderNotesLink(lastStatus)" in _fn_body(upd, "function applyStatus(")
    # 확인 중·확인 실패일 때만 숨긴다 — 업데이트(적용)가 실패한 뒤(phase failed)에도 확인한 새 버전의 바뀐 점은 볼 수 있다(5d 마무리)
    notes = _fn_body(upd, "function renderNotesLink(")
    assert 'const checkFailed = Boolean(st.error) && st.phase !== "failed";' in notes
    assert 'const ok = Boolean(url) && Boolean(st.latest) && !checkFailed && st.stage !== "checking";' in notes
    assert str(failure_text("disk_full")).startswith("저장 공간이 부족합니다")
    assert str(failure_text("permission")).startswith("서버 폴더에 쓸 권한이 없습니다")
    feed = _read_core(os.path.join("manager", "update", "feed.py"))
    assert "html_url" in feed


def test_db_open_failure_card_points_to_restore():
    """S4 연계: DB 열기 실패 사유(db_error)를 모니터링 탭 위 카드로 — DB 탭 [DB 가져오기(복원)]·자동 백업 위치 안내."""
    mon = _read("tabs/monitoring.js")
    for needle in ('id="mon-db-error"', 'tMsg(state, "db_error")', 'goTab("sql")', "data/backups"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    tpl = mon[mon.index('id="mon-db-error"'):]
    assert mon.index('id="mon-db-error"') < mon.index("setupCard.cardHtml()") < mon.index("statusCard.cardHtml("), "탭 맨 위 카드들"
    assert 'getElementById("mon-db-error-reason").textContent' in mon, "사유(서버 문구)는 textContent로만"


def test_api_save_rejection_is_shown_on_the_connection_card():
    """S3 후속: base_url 등 "API 설정: …" 거부 사유를 API 화면 연결 카드에 한 줄로(서버 사유의 IP 주소 힌트를 그대로 보인다)."""
    api = _read("tabs/llm/api_view.js")
    assert 'id="api-save-note"' in api and "export function showSaveProblems(" in api
    show = _fn_body(api, "export function showSaveProblems(")
    assert "error_i18n" in show and "tMeta(m)" in show
    assert "apiView.showSaveProblems(result)" in _fn_body(_read("tabs/llm.js"), "export function onSaved(")
    svc = _read_core(os.path.join("manager", "config_service.py"))
    assert "IP 주소로 입력하세요" in svc


# ── W2 검토 후속: CPU 스레드 저장값 보존·진단 정보의 사용자 폴더 가리기 ───────────────────
def test_cpu_threads_keeps_an_out_of_range_saved_value_with_a_warning():
    """U7 검토 후속: 저장된 CPU 스레드가 1~이 PC 코어 수 밖(다른 PC에서 옮긴 DB·0)이면 그 값을 임시 항목으로 골라 두고
    옆에 경고만 — 목록에 없다고 조용히 1로 바뀌어 저장되면 안 된다."""
    llm = _read("tabs/llm.js")
    apply = _fn_body(llm, "export function applyConfig(")
    assert "applyThreads(data.CPU_THREADS)" in apply and 'setSelect("llm-threads"' not in apply
    keep = _fn_body(llm, "function applyThreads(")
    for needle in ("dataset.kept", 'createElement("option")', 'setSelect("llm-threads"', "renderThreadsReason()"):
        assert needle in keep, f"llm.js applyThreads: {needle} 누락"
    reason = _fn_body(llm, "function renderThreadsReason(")
    assert "코어 수" in reason and '"warn"' in reason
    assert 'id="llm-threads-reason"' in llm and 'aria-describedby="llm-threads-reason"' in llm
    assert "applyThreads(" in _fn_body(llm, "export function onSaved(")


def test_diagnostics_copy_masks_user_folder_names():
    """U19 검토 후속: [진단 정보 복사] 글 전체를 redact.maskUserPaths로 가린다(자리 글자는 번역 — <사용자>/<user>).
    redact.js는 순수 모듈(DOM·import 없음)이라 어느 모듈이든 쓸 수 있다."""
    red = _read("redact.js")
    assert "export function maskUserPaths(" in red and "export const USER_DIR_PATTERNS" in red
    assert not re.search(r"^\s*import\b", red, re.M) and "document." not in red and "window." not in red
    dc = _read("tabs/monitoring/diag_copy.js")                                 # 진단 정보 글은 monitoring/diag_copy.js(홈 단계)
    assert 'from "../../redact.js"' in dc
    body = _fn_body(dc, "function diagnosticsText(")
    assert "maskUserPaths(" in body and 't("<사용자>")' in body


def _user_dir_patterns():
    """redact.js의 USER_DIR_PATTERNS — String.raw 원문을 그대로 파이썬 re로 컴파일한다(이 규칙이 쓰는 문법은 JS와 같다)."""
    src = _read("redact.js")
    block = src[src.index("export const USER_DIR_PATTERNS"):]
    block = block[:block.index("];")]
    found = re.findall(r'source: String\.raw`([^`]*)`, flags: "([a-z]*)"', block)
    assert found, "USER_DIR_PATTERNS를 찾을 수 없음"
    return [re.compile(source, re.IGNORECASE if "i" in flags else 0) for source, flags in found]


def _mask_user_paths(text, placeholder="<사용자>"):
    """redact.maskUserPaths와 같은 순서·같은 치환(남길 앞부분 + 자리 글자)."""
    for pattern in _user_dir_patterns():
        text = pattern.sub(lambda m: m.group(1) + placeholder, text)
    return text


def _real_diagnosis_lines():
    """서버가 실제로 남기는 [진단] 줄 표본 — 진단은 실제 함수(failure_diagnosis의 diagnose·기동 진단 공장 함수)로 만들고, 줄은
    감독자 Supervisor._report_diagnosis가 감독자 로거에 남기는 원인·해결·자세히·근거를 웹 로그 줄 모양("[시각][로거][단계]
    메시지" — Core/manager/log_bus.py)으로 받는다. 경로·예외 원문은 '자세히'·'근거' 줄에 실린다(3a부터 원인·해결은 쉬운 말).
    사용자 폴더 아래 설치 — 띄어 쓴 이름·한글 이름·점 든 이름·리눅스·macOS 홈."""
    import logging
    from pathlib import PureWindowsPath
    from Core.LlamaCpp import server_args
    from Core.manager.event_bus import EventBus
    from Core.manager.supervisor import Supervisor
    from Core.runtime import failure_diagnosis as fd
    from Core.runtime.ui_text import exc_text
    diagnoses = []
    # 비정상 종료(supervisor._log_failure_diagnosis) — 규칙에 없는 파이썬 OS 오류. 예외 원문은 경로를 repr로(역슬래시 두 개)
    db = str(PureWindowsPath("C:/Users/Jane Doe/OneDrive/문서/OpenMascotAI/OpenMascotAI_Server/data/lucia.db"))
    diagnoses.append(fd.diagnose("Main", 1, ["Traceback (most recent call last):",
                                             f"OSError: {OSError(22, 'Invalid argument', db)}"]))
    # 기동 실패(supervisor_launch) — 모델 파일 검증 실패(server_args.resolve_model_files의 mmproj 사유, 한글 사용자 이름)
    model_dir = str(PureWindowsPath("C:/Users/김민지/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server/Models/LLM/mymodel"))
    try:
        server_args.resolve_model_files(model_dir, "", "", True)
    except ValueError as e:
        diagnoses.append(fd.model_files_invalid(exc_text(e)))
    # 기동 실패(supervisor_launch) — 음성 인식 모델 파일 없음(슬래시 표기·점 든 이름)
    diagnoses.append(fd.asr_model_missing(
        "C:/Users/minji.kim/OpenMascotAI/OpenMascotAI_Server/Models/ASR/Qwen3-ASR-0.6B-Q8_0.gguf"))
    # 비정상 종료 — llama-server 근거 줄(리눅스·macOS 홈)
    for raw in ("gguf_init_from_file: failed to open GGUF file "
                "'/home/jane/OpenMascotAI/OpenMascotAI_Server/Models/LLM/mymodel/core.gguf'",
                "llama_model_load: error loading model: failed to open /Users/jdoe/OpenMascotAI/Models/LLM/x/core.gguf"):
        diagnoses.append(fd.diagnose("LLM", 1, [raw]))

    lines = []

    class _WebLine(logging.Handler):
        def emit(self, record):
            lines.append(f"[12:00:01][{record.name}][{record.levelname}] {record.getMessage()}")

    lg, handler = logging.getLogger("system.server_control"), _WebLine()
    level = lg.level
    lg.addHandler(handler)
    lg.setLevel(logging.DEBUG)
    try:
        sup = Supervisor(EventBus(), workdir=".")      # 루프 없는 버스 — 로그는 재생 버퍼에 남고 상태 발행은 버려진다(event_bus.REPLAY_TYPES)
        for d in diagnoses:
            sup._report_diagnosis(d)
    finally:
        lg.removeHandler(handler)
        lg.setLevel(level)
    return lines


def test_user_path_mask_hides_names_in_real_diagnosis_lines():
    """U19 검토 후속: 진단 정보에 실리는 [진단] 줄(모델·mmproj 경로, 예외 근거)의 사용자 폴더 이름을 가린다 — Windows
    (띄어 쓴 이름·한글 이름·슬래시·repr의 역슬래시 두 개)와 리눅스·macOS 홈. 나머지 경로와 경로 없는 줄은 그대로."""
    text = "\n".join(_real_diagnosis_lines())
    for kind in ("원인", "해결", "자세히", "근거"):
        assert f"[진단] {kind}: " in text, f"표본에 [진단] {kind} 줄이 없다 — Supervisor._report_diagnosis가 바뀌었는지 확인"
    for name in ("Jane Doe", "김민지", "minji.kim", "/home/jane/", "/Users/jdoe/"):
        assert name in text, f"표본에 {name}이(가) 없다 — 서버 문구가 바뀌었는지 확인"
    masked = _mask_user_paths(text)
    for name in ("Jane Doe", "김민지", "minji.kim", "jane", "jdoe"):
        assert name not in masked, f"{name}이(가) 가려지지 않았다"
    assert masked.count("<사용자>") >= 5 and "OpenMascotAI_Server" in masked
    assert _mask_user_paths(masked) == masked                       # 두 번 가려도 같다
    plain = "[진단] 자세히: 음성인식 모델 파일 없음 — D:/Games/OpenMascotAI/Models/Asr/0.6b/x.gguf · http://127.0.0.1:3545/health"
    assert _mask_user_paths(plain) == plain                         # 사용자 폴더가 아닌 경로·URL은 그대로


# ── W3: S4·S7·S8 서버 기능 화면 ───────────────────────────────────────────────
def test_w3_apply_button_tells_a_restart_from_an_immediate_apply():
    """F17: [설정 적용] 둘째 줄 — 바뀐 키가 전부 관리 패널 전용(GET /api/config의 panel_only_keys)이면 "변경 있음 (재시작 없음)",
    아니면 실행 중일 때 "변경 있음 (재시작)". 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻고(W2의 "무조건" 정정), 관리
    전용만 바뀐 것 같으면 묻지 않고 ?defer_restart=1로 저장한 뒤 서버가 그래도 재시작을 요구하면(restart_deferred) 그때 묻는다.
    관리 전용 값만 저장했으면 "다음 서버 시작 시 반영"이라 하지 않는다. 관리 전용 칸 묶음에는 '재시작 없음' 표시(공통 설계 §6-1 —
    예전 이름 '바로 적용'은 '바로 저장'과 헷갈렸다. 탭별 기본 화면 5c)."""
    dirty_src = _read("dirty.js")
    for needle in ("export function changedKeys()", "export function onKeysChange(", "keyBaseline"):
        assert needle in dirty_src, f"dirty.js: {needle} 누락"
    main = _read("main.js")
    for needle in ("panel_only_keys", "dirty.changedKeys()", "dirty.onKeysChange(updateApplyButton)",
                   't("변경 있음 (재시작 없음)")', "defer_restart=1", "result.restart_deferred", '"/api/server/restart"',
                   't("설정을 저장했습니다 — 재시작 없이 반영됐습니다")'):
        assert needle in main, f"main.js: {needle} 누락"
    likely = _fn_body(main, "function restartLikely(")
    # 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) — 예전의 "바뀐 키가 없으면 재시작" 갈래는 없다
    assert "return dirty.changedKeys().some((k) => !panelOnlyKeys.has(k));" in likely and "!keys.length" not in likely
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("});")]
    assert "const restart = restartLikely();" in click
    assert "if (running && restart) {" in click and "await confirmDialog(restartDialog())" in click
    assert "askBeforeRestart: running && !restart" in click
    apply = _fn_body(main, "async function applyConfig(")
    assert apply.index("result.restarted") < apply.index("result.restart_deferred") < apply.index("result.restart_required === false")
    assert "다음에 서버를 켤 때 반영" in apply, "꺼진 서버에 재시작 키를 저장한 경우의 안내는 그대로"
    assert apply.index("dirty.rebase(snap)") < apply.index("await offerRestart(mode)"), "저장이 끝난 뒤에 재시작을 묻는다"
    offer = _fn_body(main, "async function offerRestart(")
    assert offer.index("await confirmDialog(offerRestartDialog(mode))") < offer.index('"/api/server/restart"')
    assert 'report(t("서버를 다시 시작하지 못했습니다: {0}", tErr(err)), "log-error");' in offer and "실패]" not in offer, \
        "실패는 쉬운 문장 하나(대괄호는 버튼 이름에만 — 홈 [다시 시작] 실패와 같은 문장)"
    badge = _fn_body(main, "function markPanelOnlyFields(")
    assert "[data-apply-keys]" in badge and "keys.every((k) => panelOnlyKeys.has(k))" in badge and 't("재시작 없음")' in badge
    # 표시 풍선은 '재시작하지 않는다'만 말한다(저장은 [설정 적용]이 한다 — "바로 저장됩니다"가 아니다), 제목과는 빈칸 하나(화면 낭독·글 복사에서
    # "컨셉 재료재시작 없음"으로 붙어 읽히지 않게, 5c Task 1 품질 검토)
    assert 'badge.title = t("이 칸만 바꿨다면 [설정 적용]을 눌러도 서버를 다시 시작하지 않습니다");' in badge
    assert 'el.append(" ", badge);' in badge and "appendChild(badge)" not in badge
    assert "바로 적용" not in "".join(_t_literals(main)), "예전 이름 '바로 적용'이 [설정 적용] 둘째 줄·결과 줄·표시에 남았다"
    assert 'data-apply-keys="CHARACTER_PROFILE"' in _read("tabs/character.js")
    assert 'data-apply-keys="API_PRICE_INPUT API_PRICE_OUTPUT API_PRICE_CACHE"' in _read("tabs/llm/api_view.js")
    assert ".apply-badge" in _read_css("style.css")


def test_w3_remote_access_card_toggle_addresses_and_token():
    """S2 2단계: 모니터링 탭 "다른 기기에서 접속" — 허용 토글(끄면 주소 칸 비활성화)과 두 바인드 주소는 [설정 적용]으로 저장되고,
    접속 토큰은 [만들기](브라우저 crypto 32자 → PUT /api/access-token → 그 자리에서만 원문·복사, 닫으면 끝 4자 힌트만)·
    [끄기](확인 → DELETE)로 바로 바뀐다. 토큰 원문은 설정 저장 본문·로그·알림·콘솔에 싣지 않는다."""
    from Core.manager import config_service
    remote = _read("tabs/devices/remote.js")                                   # 2단계에서 '기기 연결' 탭으로 옮겼다
    for needle in ('id="mon-allow-remote"', 'id: "mon-main-host"', 'id: "mon-audio-host"', 't("다른 기기에서 접속 허용")',
                   "SERVER_ACCESS_TOKEN_SET", "SERVER_ACCESS_TOKEN_HINT", "crypto.getRandomValues",
                   'api.put("/api/access-token"', 'api.del("/api/access-token")', 'id="mon-token-reveal"',
                   'id="mon-token-copy"', "export function validate(", "export function applyConfig("):
        assert needle in remote, f"remote.js: {needle} 누락"
    assert ".disabled = !allow" in _fn_body(remote, "function syncHostFields("), "끄면 주소 칸 비활성화"
    collect = _fn_body(remote, "export function collect(")
    assert "ALLOW_REMOTE" in collect and "for (const h of HOSTS) out[h.key]" in collect
    hosts = re.search(r"const HOSTS = \[([\s\S]*?)\n\];", remote).group(1)
    assert set(re.findall(r'key: "([A-Z_]+)"', hosts)) == {"MAIN_SERVER_HOST", "AUDIO_SERVER_HOST"}
    assert "TOKEN" not in collect, "토큰은 PUT /api/config 본문에 싣지 않는다"
    chars = re.search(r'const TOKEN_CHARS = "([^"]+)"', remote).group(1)
    assert config_service._ACCESS_TOKEN_RE.fullmatch(chars) and len(set(chars)) == 66
    length = int(re.search(r"const TOKEN_LENGTH = (\d+);", remote).group(1))
    assert length == 32 and config_service.ACCESS_TOKEN_MIN_CHARS <= length <= config_service.ACCESS_TOKEN_MAX_CHARS
    assert "256 - (256 % TOKEN_CHARS.length)" in _fn_body(remote, "export function makeToken("), "나머지 편향 없이(거부 표본)"
    create = _fn_body(remote, "async function createToken(")
    # 이미 켜져 있으면 바꾸기 전에 묻는다 — 확인이 토큰을 만들기 전, 그리고 켜져 있을 때만(검토 W3 #5: 늘 참이던 단언 정정)
    assert "if (tokenSet) {" in create and "await confirmDialog(rotateTokenDialog())" in create
    assert create.index("await confirmDialog(") < create.index("makeToken(") < create.index('api.put("/api/access-token"')
    for line in create.splitlines():
        if re.search(r"\btoken\b", line):
            assert not re.search(r"notify\(|appendLog\(|report\(|console\.", line), f"토큰 원문을 로그·알림에: {line.strip()}"
    assert "console." not in remote
    assert '.value = ""' in _fn_body(remote, "function closeReveal("), "닫으면 원문을 화면에서 지운다"
    off = _fn_body(remote, "async function turnTokenOff(")
    assert off.index("await confirmDialog(tokenOffDialog())") < off.index('api.del("/api/access-token")')
    dev = _read("tabs/devices.js")                                             # 모듈 계약은 '기기 연결' 탭이 넘긴다(2단계)
    for needle in ("remote.cardHtml()", "remote.init(", "export function collectConfig()", "export function applyConfig(",
                   "export function validateConfig()", "remote.collect()", "remote.validate()", "remote.applyConfig(data)",
                   "remote.onSaved(result, sent)"):
        assert needle in dev, f"devices.js: {needle} 누락"


def test_w3_remote_loopback_rule_matches_the_server():
    """'이 컴퓨터만' 주소 판정은 서버 access_guard.bind_allows_remote와 같다(검토 W3 #3) — localhost, 127.0.0.0/8 전체(앞자리 0 금지),
    ::1의 모든 표기와 IPv4 대응(::ffff:127.x.x.x), 대괄호·영역 표기(%n). 이름 몇 개만 보면 127.0.0.2 같은 저장값이 토글과 어긋난다.
    실제 판정 대조는 브라우저 확인(scratch probe)이 서버 표본으로 한다."""
    remote = _read("tabs/devices/remote.js")
    body = _fn_body(remote, "export function isLoopback(")
    for needle in ('.trim().toLowerCase()', 'v.startsWith("[") && v.endsWith("]")', '"localhost"', "isLoopbackIPv4(v)",
                   "isLoopbackIPv6(v)"):
        assert needle in body, f"isLoopback: {needle} 누락"
    v4 = _fn_body(remote, "function ipv4Parts(")
    assert "(0|[1-9]\\d{0,2})" in v4 and "<= 255" in v4, "앞자리 0·256 이상은 IP가 아니다(서버 ipaddress와 같게)"
    assert "p[0] === 127" in _fn_body(remote, "function isLoopbackIPv4("), "127.0.0.0/8 전체"
    v6 = _fn_body(remote, "function isLoopbackIPv6(")
    assert "0xffff" in v6 and "=== 1" in v6 and '"%"' in v6
    assert "LOOPBACK_NAMES" not in remote, "이름 목록 대신 서버와 같은 규칙으로"


def test_w3_autostart_and_diagnostic_log_toggles_save_right_away():
    """F11·D18: 모니터링 탭 — [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면 관리 패널 실행](등록 명령이 지금과 다르면
    다시 등록 안내 — 옮긴 설치·업데이트 전의 python.exe 등록)과 '기록·진단' 탭 System 로그 카드의 [진단 로그 파일](2단계에서
    logs/diag_log.js로 옮김)은 [설정 적용]을 거치지 않고 바로 저장하고, 실패하면 체크를 되돌린다."""
    prefs = _read("tabs/monitoring/panel_prefs.js")
    for needle in ('"/api/autostart"', 'id="mon-autostart-server"', 'id="mon-autostart-login"', 'id="mon-autostart-stale"',
                   "login_stale", "login_supported"):
        assert needle in prefs, f"panel_prefs.js: {needle} 누락"
    stale = prefs[prefs.index('id="mon-autostart-stale"'):].split("</span>", 1)[0]
    assert "옮겼거나" in stale and "업데이트" in stale, "안내는 폴더 이동만이 아니라 업데이트(예전 python.exe 등록)도 말한다"
    # 저장 실패는 서버의 쉬운 한 줄(할 일까지) 그대로 한 번만 — 예전에는 "자동 시작 설정을 저장하지 못했습니다: Windows 시작 프로그램에 등록하지
    # 못했습니다 — …"로 '못했습니다'가 두 번 나왔다(8단계 검토). 원문(서버 tech)은 서버 기록 줄 끝에만(홈 report의 tech)
    assert 't("자동 시작 설정을 저장하지 못했습니다: {0}"' not in prefs
    assert prefs.count('report(tErr(err), "log-error", failureTech(err));') == 2, "칸 저장·[다시 등록] 둘 다"
    assert 'tMsg({ tech: err.tech || "", tech_i18n: err.techI18n }, "tech")' in _fn_body(prefs, "function failureTech(")
    home_report = _fn_body(_read("tabs/monitoring.js"), "function report(")
    assert home_report.startswith('function report(message, css = "log-info", tech = "") {')
    assert "message: tech ? `${message} (${tech})` : message" in home_report and "notify(message, css);" in home_report
    assert "mon-diag-log" not in prefs, "진단 로그 파일은 logs/diag_log.js로 옮겼다"
    diag = _read("tabs/logs/diag_log.js")
    for needle in ('"/api/diagnostics/log-file"', 'id="mon-diag-log"'):
        assert needle in diag, f"diag_log.js: {needle} 누락"
    for src, fn in ((prefs, "async function saveAutostart("), (diag, "async function saveDiagLog(")):
        body = _fn_body(src, fn)
        assert "catch" in body and ".checked = !" in body, f"{fn}: 저장 실패하면 체크를 되돌린다"
    mon = _read("tabs/monitoring.js")
    for needle in ("panelPrefs.cardHtml()", "panelPrefs.init("):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    logs = _read("tabs/logs.js")
    for needle in ("diagLog.toggleHtml()", "diagLog.init("):
        assert needle in logs, f"logs.js: {needle} 누락"


def test_w3_db_auto_backup_controls_use_the_number_field_rules():
    """D19: DB 탭 자동 백업 — 켜기·보관 개수(num_field 범위 1~keep_max, 정수)는 바로 저장, 범위 밖이면 칸 옆 사유만 보이고 저장하지 않는다."""
    ab = _read("tabs/sql/auto_backup.js")
    for needle in ('"/api/backup/settings"', 'id="sql-backup-enabled"', 'id="sql-backup-keep"', 'id="sql-backup-keep-reason"',
                   "keep_max", "problemOf(", "renderReason("):
        assert needle in ab, f"auto_backup.js: {needle} 누락"
    keep = _fn_body(ab, "async function saveKeep(")
    assert keep.index("problemOf(") < keep.index("api.put("), "범위 밖이면 저장하지 않는다"
    sql = _read("tabs/sql.js")
    assert "autoBackup.cardHtml()" in sql and "autoBackup.init({ onSettings:" in sql     # 결과는 카드 결과 줄(5d) — 켜짐 여부만 받는다
    assert "chatExport.cardHtml()" in sql and "chatExport.init();" in sql


def test_w3_memory_tab_starts_a_new_conversation_without_asking():
    """F3·세션(스펙 2026-10-08 §7): 기억 탭 [새 대화 시작] — 묻지 않고 POST /api/sessions(지난 대화는 목록에 남아 지워지는 것이 없다 —
    공통 설계 2026-10-13 user-centered-ui §6-2, 탭별 기본 화면 5c) → '대화 목록' 결과 줄(created=false면 '이미 새 대화') → 목록·기억 다시
    읽기. (옛 POST /api/memory/new-conversation·boundary_log_id 알림은 정식 세션 API로 바뀌었다)"""
    mem = _read("tabs/memory.js")
    assert 'id="mem-new-conversation"' in mem and 't("새 대화 시작")' in mem
    fn = _fn_body(mem, "function onNewConversation(")
    assert "confirm(" not in fn and 'api.post("/api/sessions")' in fn
    assert "created" in fn and "await refresh()" in fn
    assert "boundary_log_id" not in fn


def test_w3_chat_export_fetches_then_saves_a_blob():
    """F9: DB 탭 [대화 내보내기] — 형식·기간을 골라 fetch로 받고 상태를 확인한 뒤에만 blob으로 저장한다(링크로 받으면 오류 JSON이
    파일이 된다). 파일 문구는 지금 화면 언어(lang). 오류는 서버의 사람 말(detail_i18n)."""
    ex = _read("tabs/sql/chat_export.js")
    for needle in ("/api/logs/export", "fetchFile(", "saveBlob(", 'id="sql-chat-format"', 'id="sql-chat-from"',
                   'id="sql-chat-to"', 'id="sql-chat-export"', "language()", '"md"', '"txt"', '"json"', 't("기간")'):
        assert needle in ex, f"chat_export.js: {needle} 누락"
    assert "location.href" not in ex and "window.open(" not in ex
    dl = _read("download.js")
    fetch_fn = _fn_body(dl, "export async function fetchFile(")
    assert fetch_fn.index("if (!r.ok)") < fetch_fn.index("r.blob()"), "상태를 확인한 뒤에만 파일로"
    assert "detail_i18n" in fetch_fn and ".code" in fetch_fn
    assert "export function filenameFrom(" in dl and "export function saveBlob(" in dl
    assert "filenameFrom(" in _read("tabs/sql.js") and "function parseFilename(" not in _read("tabs/sql.js")


def test_w3_diagnostics_bundle_previews_before_saving():
    """F12: 모니터링 탭 [진단 묶음 저장] — 먼저 /preview로 파일별 접힌 미리보기(가려진 자리 표시) 창 → [저장]이 zip을 blob으로.
    대화 내용은 들어가지 않고 비밀값은 <설정됨> 안내. 창은 Esc로 닫힌다."""
    from Core.manager import redact
    bundle = _read("tabs/monitoring/diag_bundle.js")
    for needle in ('"/api/diagnostics/bundle/preview"', '"/api/diagnostics/bundle"', "openModal(", '"details"', "saveBlob(",
                   "fetchFile(", '"mark"'):
        assert needle in bundle, f"diag_bundle.js: {needle} 누락"
    masks = re.findall(r'"(<[^"]+>)"', re.search(r"const MASKS = \[([^\]]*)\]", bundle).group(1))
    assert set(masks) == {redact.USER_PLACEHOLDER, redact.SECRET_PLACEHOLDER, redact.CONVERSATION_PLACEHOLDER,
                          redact.SET_PLACEHOLDER}, "가린 자리 표시는 서버 redact의 자리 글자와 같아야 한다"
    preview = _fn_body(bundle, "export async function openBundlePreview(")
    assert preview.index('"/api/diagnostics/bundle/preview"') < preview.index("openModal(")
    mon = _read("tabs/monitoring.js")
    assert 'id="mon-diag-bundle"' in _read("tabs/monitoring/problem_card.js")   # 버튼은 홈 '문제' 카드(홈 단계)
    assert "diagBundle.openBundlePreview" in mon and "saveBundle" not in mon
    modal = _read("modal.js")
    for needle in ('role="dialog"', 'aria-modal="true"', '"Escape"', 'document.addEventListener("keydown", onKey)',
                   'document.removeEventListener("keydown", onKey)', "export function openModal("):
        assert needle in modal, f"modal.js: {needle} 누락"


def test_w3_character_profiles_save_load_and_delete():
    """F16: 캐릭터 탭 맨 위 "캐릭터 프로필" — 목록(사용 중·50개 상한), [프로필로 저장](미적용 변경이 있으면 먼저 [설정 적용] 안내,
    같은 이름이면 덮어쓰기 확인), [불러오기](확인 → 경고 → 실행 중이고 재시작이 필요하면 [지금 재시작] 확인 → 새로 읽기), [삭제](확인)."""
    from Core.db.sql_profiles import PROFILE_FIELDS
    pf = _read("tabs/character/profiles.js")
    for needle in ('"/api/character-profiles"', '"/api/character-profiles/load"', "overwrite: true", 'code === "exists"',
                   "encodeURIComponent(", "dirty.changedKeys()", "reloadPage(", '"/api/server/restart"', "p.current",
                   "data.max", 't("프로필로 저장")', 't("불러오기")', 't("삭제")'):
        assert needle in pf, f"profiles.js: {needle} 누락"
    keys = set(re.findall(r'"([A-Z_]+)"', re.search(r"const PROFILE_KEYS = \[([^\]]*)\]", pf).group(1)))
    assert keys == set(PROFILE_FIELDS.values()), "프로필에 들어가는 설정 키는 서버 sql_profiles와 같다"
    save = _fn_body(pf, "async function saveProfile(")
    assert save.index("dirty.changedKeys()") < save.index("api.post("), "미적용 변경이 있으면 먼저 [설정 적용]을 안내"
    assert save.index('code === "exists"') < save.index("overwrite: true")
    load = _fn_body(pf, "async function loadProfile(")
    assert load.index("await confirmDialog(loadDialog(name))") < load.index('"/api/character-profiles/load"')
    assert "out.restart_required && out.running" in load
    assert load.index('"/api/server/restart"') < load.index("reloadPage(")
    delete = _fn_body(pf, "async function deleteProfile(")
    assert delete.index("await confirmDialog(deleteProfileDialog(name))") < delete.index("api.del(")
    ch = _read("tabs/character.js")
    # 탭 맨 아래(스펙 2026-10-13 control-panel-ui §4-5 — 예전에는 맨 위) — '캐릭터 컨셉' 카드 뒤
    assert "profiles.cardHtml()" in ch and ch.index("profiles.cardHtml()") > ch.index('id="ch-concept-card"'), "탭 맨 아래"


def test_w3_tts_preview_plays_one_at_a_time_and_speaks_plainly():
    """F18: TTS 탭 감정마다 [미리 듣기] — 저장하지 않은 파일·대사·언어·문장·말 속도로 POST /api/tts/preview, 받은 wav를 <audio>로.
    요청·재생 중에는 다른 미리듣기를 막고, 409·503 등은 서버의 사람 말 사유를 보인다. 파일 선택기는 사용자 폴더에서 연다."""
    pv = _read("tabs/ttsfilter/preview.js")
    for needle in ('"/api/tts/preview"', "fetchFile(", "URL.createObjectURL", "URL.revokeObjectURL", 'id="tf-preview-sentence"',
                   'id="tf-preview-audio"', 'addEventListener("ended"', "text_lang", "sentence", "speed",
                   't("미리 들을 문장")'):
        assert needle in pv, f"preview.js: {needle} 누락"
    play = _fn_body(pv, "export async function playPreview(")
    assert play.index("if (requesting || playing) return") < play.index("requesting = true") < play.index("fetchFile("), \
        "요청·재생 중 중복 차단"
    # 요청 중이라는 표시는 요청 수명에 묶인다 — 끝(성공·실패)에서만 풀리고, 재생기의 멈춤·끝은 재생 표시만 푼다(검토 W3 #4)
    assert play.index("finally") < play.rindex("requesting = false")
    init = _fn_body(pv, "export function init(")
    for event in ('"play"', '"pause"', '"ended"', '"error"'):
        handler = init[init.index(f"addEventListener({event}"):]
        handler = handler[:handler.index("\n")]
        assert "requesting =" not in handler and "setPlaying(" in handler, \
            f"{event}: 재생기 이벤트는 재생 중 표시만 바꾼다 — 요청 중 표시를 풀면 요청이 겹친다"
    assert "requesting =" not in _fn_body(pv, "function setPlaying(")
    assert "requesting || playing" in _fn_body(pv, "function refreshButtons(")
    assert "tErr(" in play, "409·503은 서버 사람 말 사유로"
    ref = _read("tabs/ttsfilter/ref_audio.js")
    assert "tf-ref-preview-" in ref and "preview.playPreview(" in ref and 't("미리 듣기")' in ref
    assert "out.home" in _read("filepicker.js"), "선택기는 사용자 폴더에서 연다(긴 경로)"


def test_w3_tts_speed_slider_matches_the_server_rule():
    """F24: 말 속도 슬라이더 0.8~1.3·0.05 단계·기본 1.0 — 서버 NUMBER_RULES["TTS_SPEED"]와 같고, 숫자 칸 검사로 적용을 막는다."""
    from Core.manager.config_service import NUMBER_RULES
    pv = _read("tabs/ttsfilter/preview.js")
    m = re.search(r'const SPEED = \{ key: "TTS_SPEED"[^\n]*min: ([\d.]+), max: ([\d.]+), step: ([\d.]+), def: ([\d.]+)', pv)
    assert m, "SPEED 칸 정의를 찾을 수 없음"
    assert (float(m.group(1)), float(m.group(2))) == (NUMBER_RULES["TTS_SPEED"].low, NUMBER_RULES["TTS_SPEED"].high)
    assert float(m.group(3)) == 0.05 and float(m.group(4)) == 1.0
    for needle in ('type="range"', 'id="tf-speed"', 'id: "tf-speed-value"', 'id="${SPEED.id}"', "problemOf(", "renderReason("):
        assert needle in pv, f"preview.js: {needle} 누락"
    tf = _read("tabs/ttsfilter.js")
    for needle in ("TTS_SPEED: preview.collectSpeed()", 'has("TTS_SPEED")', "export function validateConfig()",
                   "preview.speedProblems("):
        assert needle in tf, f"ttsfilter.js: {needle} 누락"


# ── 묶음 S10: 사용설명서(D1)와 맞춘 화면 문구 ─────────────────────────────────────
def test_s10_setup_card_counts_only_what_api_mode_needs():
    """외부 서비스(API) 모드의 ① 필요한 파일 줄은 그 모드에 필요한 것만 센다고 밝히고, 빠진 것은 그 항목만 받으라고 한다
    ([전부 받기]는 외부 서비스 모드에 필요 없는 엔진까지 받는다). 이 컴퓨터 모드는 [전부 받기](홈 단계 — '처음 설정')."""
    steps = _fn_body(_read("tabs/monitoring/setup_card.js"), "function computeSteps(")
    api = [line for line in steps.splitlines() if "외부 서비스에 필요한 것만" in line]
    assert len(api) == 2, "외부 서비스 모드 문구 둘(다 됨·빠진 것 있음)"
    assert not any("[전부 받기]" in line for line in api)
    assert '"{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 받기]로 받으세요"' in steps, "이 컴퓨터 모드 문구"


def test_setup_card_names_the_real_download_all_button():
    """'처음 설정' ①이 가리키는 버튼은 다운로드 탭에 실제로 있는 그 버튼이다 — 한국어는 tabs/library.js #lib-download-all의 t() 원문
    그대로, 영어 줄은 그 버튼의 영어 이름 그대로(예전 [전부 다운로드]는 화면에 없는 버튼 이름이었다). 버튼 이름을 바꾸면 여기가 깨진다."""
    m = re.search(r'<button type="button" id="lib-download-all">\$\{t\("([^"]+)"\)\}</button>', _read("tabs/library.js"))
    assert m, "다운로드 탭 [전부 받기] 버튼(#lib-download-all)을 찾을 수 없음"
    label = m.group(1)
    setup = _read("tabs/monitoring/setup_card.js")
    named = re.findall(r'"[^"\n]*다운로드 탭의 \[([^\]\n]+)\][^"\n]*"', setup)
    assert named == [label], f"setup_card.js가 가리키는 버튼 {named} — 다운로드 탭의 버튼 글은 [{label}]"
    assert "[전부 다운로드]" not in setup, "옛 버튼 이름(주석 포함)"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    line = f"{{0}}/{{1}}개 받음 — 빠진 것: {{2}}. 다운로드 탭의 [{label}]로 받으세요"
    assert en.get((label, "")) and en.get((line, "")), "en.json: 버튼 글과 '처음 설정' ① 줄의 번역"
    assert f"[{en[(label, '')]}]" in en[(line, "")], f"영어 줄도 버튼의 영어 이름 [{en[(label, '')]}]를 가리킨다"


# ── 2026-11-17 점검: 관리 패널 친숙도(PU-01~22·S-3 문구) ───────────────────────────────────────
def test_audit_setup_card_sends_to_downloads_counts_and_next_step():
    """점검 PU-01·08·14·20 — 홈 '처음 설정': ② 받아 둔 대화 모델이 하나도 없으면 다운로드 탭의 대화 모델 하위 탭('Qwen3.8 27B' — 2026-12-01)으로 바로 보낸다(버튼
    [대화 모델 받으러 가기] — 탭을 열기 전에 window 이벤트 oma:library-subtab, 다운로드 탭은 아는 하위 탭 이름만 받는다. 받아 둔 것이 있으면
    지금처럼 대화 모델 탭), ①은 세는 기준을 말하고, ⑥ 버튼은 다른 기기에서 쓸 때만 필요하다는 이름, 다 마쳐 접힌 뒤에는 꺼져 있는 목소리·
    음성 인식을 켜는 길 한 줄(이 페이지에서 막 마쳤을 때만 — 늘 떠 있는 잔소리가 되지 않게)."""
    card = _read("tabs/monitoring/setup_card.js")
    compute = _fn_body(card, "function computeSteps(")
    for needle in ("v.modelsInstalled === false", "v.modelsInstalled === true",
                   'modelGo = { go: "library", sub: "qwen", label: t("대화 모델 받으러 가기") };', "...(modelGo || {})",
                   "t(\"받은 대화 모델이 없습니다 — 다운로드 탭 '{0}'에서 그래픽카드 메모리에 맞는 것 하나를 받으세요.",
                   't("받은 대화 모델이 있습니다 — 대화 모델 탭에서 고르고 [설정 적용]을 누르세요")',
                   "t(\"(지금 설정에 꼭 필요한 것만 셉니다 — '선택' 항목과 꺼 둔 기능의 파일은 빼고)\")",
                   'label: t("다른 기기 연결 설정")'):
        assert needle in compute, f"computeSteps: {needle} 누락"
    init = _fn_body(card, "export function init(")
    assert init.index('new CustomEvent("oma:library-subtab", { detail: { name: go.dataset.sub } })') \
        < init.index('if (go) goTab(go.dataset.go, go.dataset.key || "");'), "하위 탭을 먼저 열고 탭으로 간다(초점은 보이는 첫 제목으로)"
    paint_step = _fn_body(card, "function paintStep(")
    for needle in ("go.dataset.go = step.go || s.go;", 'go.dataset.sub = step.sub || "";', "const label = step.label || goLabel(go.dataset.go);",
                   'step.go || "", step.sub || "", step.label || "",'):
        assert needle in paint_step, f"paintStep: {needle} 누락"
    lib = _read("tabs/library.js")
    listen = lib[lib.index('window.addEventListener("oma:library-subtab"'):]
    assert "if (e.detail && SUBTABS.includes(e.detail.name)) switchSubtab(e.detail.name);" in listen[:listen.index("});")]
    assert 'const SUBTABS = ["essential", "qwen", "lora"];' in lib, "② 가 여는 하위 탭 이름 'qwen'은 다운로드 탭의 그 이름"
    mon = _read("tabs/monitoring.js")
    assert "modelsInstalled: modelsInstalled() });" in mon and "asrOn: savedCfg.asrOn" in _fn_body(mon, "function renderSetup(")
    assert 'const MODEL_DOWNLOAD_PREFIX = "Qwen38_";' in mon, "대화 모델 줄은 Qwen3.8 27B 키(등록부 build_qwen38_items)"
    assert "modelsSubtab" not in mon
    assert 'if (typeof p.installed === "boolean") modelInstalled.set(p.key, p.installed);' in _fn_body(mon, "function trackModelDownload(")
    installed = _fn_body(mon, "function modelsInstalled(")
    assert "if (!modelInstalled.size) return null;" in installed, "모르면 null — 그때는 예전 안내 그대로(다운로드 탭으로 돌리지 않는다)"
    # 다 마친 뒤의 다음 할 일 — 접힌 자리에, 이 페이지에서 막 마쳤을 때만
    for needle in ('id="mon-setup-next" hidden', 'id="mon-setup-next-text"', 'id="mon-setup-next-go">${goLabel("ttsfilter")}'):
        assert needle in _fn_body(card, "export function reopenHtml("), f"reopenHtml: {needle} 누락"
    nxt = _fn_body(card, "function paintNext(")
    for needle in ("show && finishedHere && voiceOff && asrOff", "v.voiceOn === false", "v.asrOn === false", "row.hidden = !line;",
                   "if (row.hidden && hadFocus) focusStatus();", "if (text.textContent !== line) text.textContent = line;"):
        assert needle in nxt, f"paintNext: {needle} 누락"
    paint = _fn_body(card, "function paint(")
    assert "finishedHere = true;" in paint and "paintNext(v, card.hidden && allDone);" in paint
    assert 'next.addEventListener("click", () => goTab("ttsfilter"));' in init


def test_audit_downloads_tab_tells_models_apart_and_marks_matching_styles():
    """점검 PU-02·11 — 다운로드 탭 대화 모델(Qwen3.8 27B) 네 줄은 필요한 메모리 뒤에 누구에게 맞는지 한마디(catalog.js QWEN_MODELS fit —
    서로 다른 글, 키는 등록부와 같다)를 붙이고 필요한 메모리도 줄마다 다른 글이다. 캐릭터 말투(LoRA) 줄은 짝이 되는 대화 모델을 받아
    두었는지 한 줄(2026-12-01)."""
    from Core.manager.registry import QWEN38_KEYS
    cat = _read("tabs/library/catalog.js")
    block = cat[cat.index("export const QWEN_MODELS = ["):]
    block = block[:block.index("\n];")]
    rows = re.findall(r'\{ key: "([A-Za-z0-9_]+)", name: "([^"]+)", need: "([^"]+)", // loc-key\s*fit: "([^"]+)" \}', block)
    assert [r[0] for r in rows] == list(QWEN38_KEYS), "누구에게 맞는지 한마디는 대화 모델마다(등록부 순서)"
    assert len({r[3] for r in rows}) == len(rows), "네 줄의 한마디는 서로 다르다"
    assert len({r[2] for r in rows}) == len(rows), "필요한 메모리가 같은 글이면 가를 수 없다"
    lib = _read("tabs/library.js")
    assert 't("필요한 그래픽카드 메모리: {0}", t(m.need)) + ` — ${t(m.fit)}`' in lib and "MODEL_FIT" not in lib
    lora = _fn_body(lib, "function paintLoraFit(")
    for needle in ("(rowState.get(item.model) || {}).installed", 't("받아 둔 대화 모델과 짝이 맞습니다")',
                   't("{0}용", t(modelName(item.model)))', "installed === false"):
        assert needle in lora, f"paintLoraFit: {needle} 누락"
    assert "QWEN_KEYS.includes(payload.key)) paintLoraFit();" in _fn_body(lib, "function onDownloadProgress(")


def test_audit_chat_model_tab_cheapest_fix_presets_note_and_split_notes():
    """점검 PU-03·04·05 — 대화 모델 탭: 그래픽카드 메모리가 모자라면('부족할 수 있음'·'켜지지 않을 가능성이 높음') 가장 싼 조치(목소리를 CPU로·
    음성 인식 끄기)부터 말하는 한 줄(#llm-est-tip — 알림 영역 밖, 같은 글이면 다시 쓰지 않는다), [저사양]·[원래대로]가 무엇을 바꾸는지 한 줄
    (버튼이 보일 때만), '대화 모델' 카드 안내문은 주제마다 한 줄씩 둘."""
    est = _read("tabs/llm/estimate.js")
    box = _fn_body(est, "export function html(")
    assert 'id="llm-est-tip"' in box and box.index('id="llm-est-lines" role="status"') < box.index('id="llm-est-tip"'), "읽는 영역(role=status) 밖"
    tip = _fn_body(est, "function setTip(")
    for needle in ("목소리의 처리 장치를 CPU로 바꾸거나", "음성 인식을 꺼 보세요", "(used.llm || 0) > 0",
                   't("그래도 모자라면 더 작은 대화 모델을 고르세요.")', 'setText(document.getElementById("llm-est-tip"), text);'):
        assert needle in tip, f"setTip: {needle} 누락"
    render = _fn_body(est, "export function render(")
    assert 'setTip(rows.some((r) => ["warn", "over"].includes(estimateLevel(r))), Object.fromEntries(sums));' in render
    assert "setTip(false, {});" in _fn_body(est, "function renderFailure(")
    pm = _read("tabs/llm/provider_mode.js")
    assert 'id="llm-vram-presets-note" hidden>${t("[저사양]은 그래픽카드를 쓰던 목소리·감정 분석을 CPU로 바꾸고 음성 인식을 꺼서' in pm
    toggle = _fn_body(pm, "function renderModeToggle(")
    assert 'if (presetsNote) presetsNote.hidden = formMode !== "api";' in toggle, "버튼이 보일 때만 함께 보인다"
    llm = _read("tabs/llm.js")
    model = llm[llm.index('<div class="card" id="llm-model-card">'):llm.index('<div class="card" id="llm-perf"')]
    notes = re.findall(r'<div class="card-note">\$\{t\("([^"]+)"\)\}</div>', model)
    assert len(notes) == 2 and all(len(n) <= 130 for n in notes), "안내문은 주제마다 한 줄(캐릭터 말투 / 직접 구한 모델 넣는 곳)"
    assert "캐릭터 말투(LoRA)는" in notes[0] and "직접 구한 대화 모델은" in notes[1]


def test_audit_voice_and_character_tabs_explain_and_give_examples():
    """점검 PU-06·07·13·22 — '읽을 언어'는 목소리가 소리 낼 언어이고 대답하는 말을 바꾸지 않는다는 한 줄, 캐릭터 탭의 글 칸마다 예시
    (placeholder — 글 상자도), '캐릭터 목소리 바꾸기'는 어떤 녹음을 준비하는지(사용설명서 server/tts-filter-rag.md의 사실만), 컨셉 만들기가
    막혀 있는 동안은 까닭과 순서 한 줄·이 화면에서 서버를 멈춘 뒤에는 [홈으로 가기]."""
    tf = _read("tabs/ttsfilter.js")
    assert "캐릭터가 대답하는 말을 바꾸지는 않습니다" in tf
    ready = re.search(r'<div class="card-note">\$\{t\("(준비할 녹음: [^"]+)"\)\}</div>', tf)
    assert ready and all(word in ready.group(1) for word in ("3~10초", "wav", "실제로 말한 내용", "'보통' 줄"))
    assert tf.index("준비할 녹음:") < tf.index('<div id="tf-ref-rows"></div>'), "줄들 위에"
    ch = _read("tabs/character.js")
    fields = ch[ch.index("const PROFILE_FIELDS = ["):ch.index("const MATERIAL_BASIC")]
    for key in ("traits", "speech", "relation", "job", "likes", "dislikes", "taboo", "first_person"):
        line = next(x for x in fields.splitlines() if f'key: "{key}"' in x)
        assert 'placeholder: "예: ' in line, f"컨셉 재료 '{key}' 칸에 예시가 없다"
    html = _fn_body(ch, "function inputHtml(")
    assert html.count('${f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""}') == 2, "한 줄 칸과 글 상자 둘 다"
    assert re.search(r'<textarea id="ch-concept"[^>]*\n\s*placeholder="\$\{t\("', ch), "캐릭터 컨셉 글 상자에도 예시"
    for needle in ('<button id="ch-go-home" hidden>${goLabel("monitoring")}</button>', '<div class="card-note" id="ch-generate-how" hidden>',
                   "how.hidden = !blocked;", "homeBtn.hidden = !pausedHere || apiMode || blocked;", "if (homeFocused && homeBtn.hidden) btn.focus();",
                   'homeBtn.addEventListener("click", () => goTab("monitoring"));', 'import { goLabel, goTab } from "../goto.js";'):
        assert needle in ch, f"character.js: {needle} 누락"


def test_audit_memory_terms_conversation_list_shortcuts_and_export_default():
    """점검 PU-09·10·18 — '대화 목록'은 기억 탭 안에 있어 탭 이름으로 찾을 수 없다: 기억 탭 맨 위의 [대화 목록으로 내려가기]와 데이터 탭
    '대화 내보내기' 카드의 [대화 목록으로 가기](탭을 연 뒤 window 이벤트 oma:memory-show-sessions)가 그 카드로 옮긴다. '초기화' 카드는 두 버튼이
    지우는 것을 한 줄로 풀어 말하고(뽑아낸 기억 / 직접 적은 기억 — '직접 남기는 기억' 글과 다른 것), 대화 내보내기의 처음 형식은 글 파일(.txt)."""
    mem = _read("tabs/memory.js")
    for needle in ('id="mem-jump-sessions"', 'getElementById("mem-jump-sessions").addEventListener("click", showSessions);',
                   'window.addEventListener("oma:memory-show-sessions", showSessions);',
                   "직접 적은 기억은 위 기억 목록에서 내가 [수정]으로 고친 기억입니다", "맨 위 '직접 남기는 기억'의 글은 어느 버튼도 지우지 않습니다"):
        assert needle in mem, f"memory.js: {needle} 누락"
    show = _fn_body(mem, "function showSessions(")
    assert 'getElementById("mem-sessions-card")' in show and 'title.setAttribute("tabindex", "-1");' in show and "title.focus(" in show
    assert "직접 적거나 고친" not in "".join(_t_literals(mem)) + "".join(_t_literals(_read("tabs/sql.js"))), "한 이름 '직접 적은 기억'"
    exp = _read("tabs/sql/chat_export.js")
    assert 'if (goTab("memory")) window.dispatchEvent(new CustomEvent("oma:memory-show-sessions"));' in exp
    assert 'id="sql-chat-go-sessions"' in exp and 'import { goTab } from "../../goto.js";' in exp
    formats = re.findall(r'\{ value: "([a-z]+)", label: "([^"]+)" \}', exp)
    assert [v for v, _ in formats] == ["txt", "md", "json"], "맨 앞이 처음 골라져 있는 형식 — 메모장으로 열리는 글 파일"
    assert formats[0][1] == "글 파일 (.txt)"


def test_audit_exit_button_is_outlined_and_restore_reminds_about_the_access_code():
    """점검 PU-15·S-3 — 사이드바 [프로그램 종료]는 빨강을 테두리와 글자에만 둔다(채운 빨강은 [설정 적용]보다 눈에 띄었다 — 확인 창의 빨간
    버튼은 그대로). 백업에서 되돌리기는 접속 코드가 백업에 없다는 것과 되돌린 뒤 볼 곳을 창과 결과 줄에서 말한다."""
    css = _read_css("style.css")
    rule = re.search(r"#sidebar #exit-btn\.danger \{([^}]*)\}", css).group(1)
    assert "background: transparent" in rule and "color: var(--err)" in rule
    assert re.search(r"button\.danger \{[^}]*background: var\(--err\)", css), "다른 빨간 버튼은 그대로 채운다"
    assert '<button id="exit-btn" class="danger">프로그램 종료</button>' in _index_html()
    sql = _read("tabs/sql.js")
    assert "접속 코드와 외부 서비스 API 키는 백업 파일에 들어 있지 않습니다" in _fn_body(sql, "function restoreBackupDialog(")
    assert 't("접속 코드는 백업에 없습니다 — 기기 연결 탭에서 켜져 있는지 확인하세요.")' in _fn_body(sql, "async function onImportFile(")


def test_s10_diag_log_tooltip_matches_the_rotation():
    """진단 로그 칸 설명은 실제 회전(지금 파일 + 이전 파일 BACKUP_COUNT개, 파일 하나 MAX_BYTES)과 같다."""
    from Core.manager import diag_log
    assert diag_log.MAX_BYTES == 1024 * 1024 and diag_log.BACKUP_COUNT == 3
    diag = _read("tabs/logs/diag_log.js")                                      # 2단계에서 '기록·진단' 탭으로 옮겼다
    assert "1MB씩 세 개까지" not in diag
    assert diag.count("1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다") == 2, "칸 HTML과 상태 갱신 두 곳"


def test_s10_exit_confirm_says_partial_downloads_are_kept():
    """패널 종료는 받다 만 .part를 남겨 다음에 이어받는다(downloads.cancel_all, 보고서 D17) — 웹 종료 확인과 네이티브 창 X
    확인이 같은 사실을 말한다(지워진다고 하지 않는다)."""
    import openmascotai
    ko, en = openmascotai.CLOSE_TEXTS["ko"]["downloads"], openmascotai.CLOSE_TEXTS["en"]["downloads"]
    assert "이어받" in ko and "지워질" not in ko
    assert "resume" in en.lower() and "delete" not in en.lower()
    # 패널 안 창은 본문 목록이라 줄 앞 "· " 없이 같은 문장(계획 6)
    assert ko.removeprefix("· ") in _fn_body(_read("main.js"), "function exitReasons()")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        table = {e["ko"]: e["en"] for e in json.load(f)["entries"]}
    assert table[ko.removeprefix("· ")] == en.removeprefix("· "), "영어 화면의 종료 확인도 네이티브 창과 같은 문장"


def test_s10_cuda_row_reason_is_true_for_linux():
    """llama.cpp 릴리스에는 우분투 CUDA 빌드도 있다(tests/llamacpp/llama_release_fixture) — 이 프로그램이 CUDA를 Windows에서만
    받는다는 사실만 말한다. 다운로드 탭은 그 서버 사유를 '▸ 자세히'에 그대로(tMsg) 보인다 — 웹에 같은 문장을 따로 두지 않는다
    (예전 라이브러리 탭 폴백 제목은 없앴다, 탭별 기본 화면 5b)."""
    from Core.manager.registry import build_essential_registry
    linux = {i.key: i for i in build_essential_registry(system="Linux", gpus=[])}["LlamaCppCuda"]
    reason = str(linux.disabled_reason)
    assert "프리빌드 없음" not in reason and reason.startswith("Windows 전용")
    lib = _read("tabs/library.js")
    assert "CUDA 프리빌드 없음" not in lib and reason not in lib
    assert 't("받을 수 없는 까닭: {0}", statusWords(p))' in _read("tabs/library/rows.js")


def test_s10_about_tab_lists_current_components():
    """About 탭 목록은 루트 THIRD_PARTY_NOTICES.md와 맞는다 — 퇴역한 검색 분류기·transformers는 빼고, sherpa-onnx·pypdf를 넣고,
    FFmpeg(ffmpeg.zip)는 GPL v3로 적고, 자세한 목록은 그 파일을 가리킨다."""
    html = _index_html()
    about = html[html.index('id="tab-about"'):html.index("</section>", html.index('id="tab-about"'))]
    for gone in ("koelectra-search", "transformers", "위 두 분류기", "LGPL/GPL"):
        assert gone not in about, f"About 탭에 {gone} 이(가) 남아 있음"
    for needle in ("sherpa-onnx", "pypdf", "GPL v3", "THIRD_PARTY_NOTICES.md"):
        assert needle in about, f"About 탭에 {needle} 누락"
    # 웹 검색은 DuckDuckGo 하나가 아니라 ddgs auto 백엔드의 여러 엔진(위키백과·Grokipedia 우선 + 나머지 무작위, 검토 S10 후속)
    ddgs = next(line for line in about.splitlines() if "deedy5/ddgs" in line)
    assert "DuckDuckGo 웹 검색" not in ddgs
    for engine in ("위키백과", "Grokipedia", "Brave", "DuckDuckGo", "Google", "Mojeek", "Startpage", "Yahoo"):
        assert engine in ddgs, f"ddgs 줄에 {engine} 누락"


def test_chat_export_session_dropdown_contract():
    """대화 내보내기 카드(스펙 2026-10-08 §7) — 세션 드롭다운은 GET /api/sessions로 채우고 고른 값을 session 인자로 보낸다. 포커스할 때마다
    다시 읽되 그려 둔 목록과 같으면 다시 만들지 않고(화면 낭독기가 목록을 또 읽지 않게), 늦게 온 앞 응답은 버린다(5d 마무리)."""
    src = _read("tabs/sql/chat_export.js")
    for needle in ('id="sql-chat-session"', '"/api/sessions"', 'query.set("session"', "textContent",
                   "시간순으로 섞여", 'addEventListener("focus"'):
        assert needle in src, f"{needle} 누락"
    assert re.search(r"innerHTML\s*=.*\$\{(s|out|err)\.", src) is None   # 서버 문자열은 HTML로 해석하지 않는다(option도 textContent)
    load = _fn_body(src, "async function loadSessions(")
    assert load.index("const seq = ++sessionsSeq;") < load.index("await api.get(") < load.index("if (seq !== sessionsSeq || !out.ok) return;")
    assert load.index("if (sig === sessionsSig) return;") < load.index('sel.textContent = "";'), "같은 목록이면 드롭다운을 다시 만들지 않는다"


def test_llm_tab_has_lora_merge_controls():
    """합친 모델 줄(스펙 2026-10-10 lora-merge §2): LoRA 아래 상태·만들기/취소/삭제, 네 API, ws "lora_merge", llm.js 경고 배선."""
    sel = _read("tabs/llm/model_select.js")
    llm = _read("tabs/llm.js")
    for needle in ('id="llm-lora-merge-row"', 'id="llm-lora-merge-status"', 'id="llm-lora-merge-start"',
                   'id="llm-lora-merge-cancel"', 'id="llm-lora-merge-delete"', "/api/llm/lora-merge/status",
                   '"/api/llm/lora-merge/start"', '"/api/llm/lora-merge/cancel"', '"/api/llm/lora-merge/delete"',
                   'on("lora_merge"', "oma:lora-merge-changed", "export function mergeState(",
                   "export function loraSelected(", "MERGE_TITLE", "merged/"):
        assert needle in sel, f"{needle} 누락"
    for needle in ("modelSelect.mergeState()", "modelSelect.loraSelected()",
                   'addEventListener("oma:lora-merge-changed"', '"num-reason warn"'):
        assert needle in llm, f"{needle} 누락"


def test_firewall_guide_link_wiring():
    """다른 기기 접속 카드의 [방화벽 여는 방법 ↗] — remote.js가 docs.docUrl("firewall")로 새 창 링크를 그리고,
    그 페이지가 ko/en 설명서 파일로 있으며 두 목차(SUMMARY.md)에 올라 있다(깃북 경로 = 파일 경로)."""
    assert "export function docUrl" in _read("docs.js")
    remote = _read(os.path.join("tabs", "devices", "remote.js"))
    assert 'docUrl("firewall"' in remote
    assert re.search(r'<a class="docs-inline"[^>]*target="_blank"[^>]*rel="noopener"', remote, flags=re.S), \
        "방화벽 링크 앵커 속성 누락"
    assert ".docs-inline" in _read_css("style.css")
    for lang in ("ko", "en"):
        assert os.path.isfile(os.path.join(MANUAL, lang, "firewall.md")), f"{lang}/firewall.md 없음"
        with open(os.path.join(MANUAL, lang, "SUMMARY.md"), encoding="utf-8") as f:
            assert "(firewall.md)" in f.read(), f"{lang}/SUMMARY.md에 firewall.md 없음"


def test_levels_cover_every_setting_key():
    """설정 키마다 화면 단계(basic·advanced·internal)가 꼭 하나 — 새 설정을 넣고 분류를 빼먹으면 실패한다
    (스펙 2026-10-13 control-panel-ui §7·§9-2). 단계 값이 셋 밖이거나 쉼표가 빠지면 표 형식 검사가 먼저 실패한다."""
    from Core.manager import config_service
    src = _read("levels.js")
    m = re.search(r"export const LEVELS = \{(.*?)\n\};", src, flags=re.S)
    assert m, "LEVELS 표를 찾을 수 없음"
    body = re.sub(r"//[^\n]*", "", m.group(1))
    entry = r"([A-Z][A-Z0-9_]*)\s*:\s*\"(?:basic|advanced|internal)\""
    assert re.fullmatch(rf"\s*(?:{entry}\s*,\s*)*(?:{entry}\s*)?", body), (
        "LEVELS 표 형식 오류 — 항목마다 KEY: \"basic|advanced|internal\", 꼴(쉼표 빠짐·따옴표·소문자 접두·/* */ 주석 확인)")
    keys = re.findall(entry, body)
    assert len(keys) == len(set(keys)), "LEVELS에 같은 키가 두 번 있음"
    expected = set(config_service.SETTING_APPLY)
    assert set(keys) == expected, (f"빠짐 {sorted(expected - set(keys))} / 남음 {sorted(set(keys) - expected)} — Ui/web/js/levels.js에 단계를 넣으세요")


def test_view_switch_contract():
    """'고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) — 스위치는 사이드바 맨 아래 묶음에서 설명서 링크와 언어 토글 사이,
    바로 저장(/api/ui-view, 누른 순서대로 하나씩 — 실패하면 더 새 클릭이 없을 때만 서버가 가진 값으로 되돌림), 주소창 ?view=
    지정 창은 저장하지 않음, 꺼져 있으면 CSS가 data-level="advanced"를 숨김, 부팅은 번역 표 다음·탭을 그리기 전."""
    html = _index_html()
    foot = html[html.index('<div id="sidebar-foot">'):html.index("</nav>")]
    assert foot.index('id="docs-link"') < foot.index('id="view-btn"') < foot.index('id="lang-btn"'), \
        "스위치는 설명서 링크와 언어 토글 사이"
    start = foot.index('id="view-btn"')
    btn = foot[start:foot.index("</button>", start)]
    assert 'type="button"' in btn and 'aria-pressed="false"' in btn and "고급 설정 보기" in btn
    view = _read("view.js")
    for needle in ("export function viewFromQuery", '"show-advanced"', '"oma:view-changed"', '"aria-pressed"',
                   "export async function load", "export function install",
                   'addEventListener("click", () => setAdvanced(!advanced))'):
        assert needle in view, f"view.js에 {needle} 누락"
    assert re.search(r'if \(v === "simple"\) return false;\s*if \(v === "advanced"\) return true;', view), "?view= 해석"
    load = view[view.index("export async function load"):view.index("export function setAdvanced")]
    assert "pinned = true;" in load and "saved = advanced;" in load
    assert '(await api.get("/api/ui-view")).advanced === true' in load
    assert 'if (typeof opts.report === "function") report = opts.report;' in view
    body = view[view.index("export function setAdvanced"):view.index("export function install")]
    assert body.index("if (pinned) return") < body.index('api.put("/api/ui-view"'), "지정 창은 저장하지 않는다"
    assert re.search(r'api\.put\("/api/ui-view",\s*\{\s*advanced:\s*want\s*\}\)', body)
    assert "queue = queue.then(" in body, "저장은 누른 순서대로 하나씩"
    assert "const mine = ++latest;" in body and "if (mine === latest)" in body and "advanced = saved;" in body, \
        "실패하면 그 뒤로 더 누른 게 없을 때만(누른 차례 번호) 서버 값으로"
    assert "saved = want;" in body and "report(t(" in body, "성공하면 서버 값을 갱신하고, 실패는 늘 알린다"
    pre = body[:body.index("if (pinned) return")]
    assert "render();" in pre and "announce();" in pre, "화면을 먼저 바꾸고 알린다"
    assert ".catch(() => {})" in body, "알림이 예외를 내도 저장 줄이 멈추지 않는다"
    css = _read_css("style.css")
    assert re.search(r'body:not\(\.show-advanced\)\s*\[data-level="advanced"\]\s*\{\s*display:\s*none\s*!important;', css), \
        "고급 항목 숨김 CSS 누락"
    main = _read("main.js")
    assert 'import * as view from "./view.js";' in main
    assert main.index("await loadI18n()") < main.index("await view.load()") < main.index("mod.init(state)"), \
        "번역 표 다음, 탭을 그리기 전"
    assert re.search(r"^\s*await view\.load\(\);", main, re.M) and re.search(r"^\s*view\.install\(", main, re.M)
    assert main.index("await view.load()") < main.index("view.install("), "저장값을 읽은 뒤에 스위치를 받는다"
    assert "view.install({ report })" in main, "저장 실패를 알리도록 report를 넘긴다"
    at = main.index('"oma:view-changed"')
    assert 'showTab("monitoring")' in main[at:at + 300]


def test_lang_query_override_does_not_save():
    """주소창 ?lang=ko|en은 그 창에서만 — 저장값 조회·저장(/api/ui-language)은 지정이 없을 때만, 지정 창의 언어 토글은
    저장하지 않고 주소창 지정만 바꾼다(스펙 2026-10-13 control-panel-ui §7, 검사·촬영용 — view.js ?view=와 같은 규칙)."""
    src = _read("i18n.js")
    fn = src[src.index("export function langFromQuery"):src.index("export async function loadI18n")]
    assert '.get("lang");' in fn and 'v === "ko" || v === "en" ? v : ""' in fn
    body = src[src.index("export async function loadI18n"):]
    m = re.search(r"^\s*if \(!pref\) \{\s*$", body, re.M)
    assert m, "지정 가드 없음"
    assert body.index("langFromQuery(location.search)") < m.start()
    inside = body[m.start():body.index("let data = null;")]
    for call in ('api.get("/api/ui-language")', 'api.put("/api/ui-language"'):
        assert body.count(call) == 1 and call in inside, f"{call}는 지정이 없을 때만(가드 안, 한 번)"
    assert "setTable(pref, data);" in body
    main = _read("main.js")
    start = main.index('getElementById("lang-btn").addEventListener')
    handler = main[start:main.index("\n});", start)]
    assert handler.index("langFromQuery(location.search)") < handler.index('api.put("/api/ui-language"'), \
        "지정 창의 언어 토글은 저장하지 않는다"
    head, _, saving = handler.partition("} else {")
    assert "if (langFromQuery(location.search)) {" in head and "api.put(" not in head, "지정 창 가지는 저장하지 않는다"
    assert 'api.put("/api/ui-language"' in saving, "저장은 지정이 없는 가지(else)에서만"
    assert 'searchParams.set("lang", next)' in handler and "history.replaceState(" in handler


def test_shared_clipboard_and_client_list_helpers():
    """관리 패널 2단계(스펙 2026-10-13 control-panel-ui §12-2) 준비 — 로그창 [복사]·[진단 정보 복사]가 함께 쓰는 클립보드 도우미와
    접속한 기기 표시 규칙(이름·종류·접속 시간)을 탭 밖 공용 모듈로 뺀다. 탭 모듈을 import하지 않아 어느 탭이든 쓸 수 있다."""
    clip = _read("clipboard.js")
    assert "export async function copyText(" in clip and 't("클립보드에 넣지 못했습니다")' in clip
    cl = _read("client_list.js")
    for fn in ("export function connectedAgoText(", "export function clientKindLabel(", "export function clientDisplayName("):
        assert fn in cl, f"client_list.js: {fn} 누락"
    for rel in ("clipboard.js", "client_list.js"):
        assert 'from "./tabs/' not in _read(rel), f"{rel}는 탭 모듈을 import하지 않는다"
    mon = _read("tabs/monitoring.js")
    assert 'from "../client_list.js"' in mon
    for gone in ("async function copyText(", "function connectedAgoText(", "function clientKindLabel(",
                 "function clientDisplayName("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 공용 모듈로 옮겼다"


def test_logs_tab_owns_the_log_panes():
    """'기록·진단' 탭(스펙 2026-10-13 control-panel-ui §2·§4-9) — 고급 전용(사이드바 버튼·'고급' 묶음 이름에 data-level="advanced"),
    System·LLM 로그 두 창과 [진단 로그 파일]을 모니터링에서 옮겨 온다. appendLog는 logs.js가 내보내고 다른 탭·main.js는 그것을
    import한다. 다른 탭이 안내를 남기기 전에 창이 있도록 탭 등록부 맨 앞이고, 숨은 탭(고급 끔)은 showTab이 열지 않는다."""
    html = _index_html()
    assert '<button class="nav-btn" data-tab="logs" data-level="advanced">' in html
    cap = '<div class="nav-cap" data-level="advanced">'
    assert cap in html and html.index(cap) < html.index('data-tab="logs"'), "'고급' 묶음 이름이 탭 버튼 바로 위"
    assert '<section id="tab-logs" class="tab"></section>' in html
    assert re.search(r"\.nav-cap\s*\{", _read_css("style.css")), "묶음 이름 모양(.nav-cap)"
    logs = _read("tabs/logs.js")
    for needle in ('getElementById("tab-logs")', "export function appendLog(", 'on("log", appendLog)',
                   'on("reconnect", clearLogPanes)', "diagLog.toggleHtml()", "diagLog.init({ report })", "MAX_LOG_LINES",
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert '"oma:tab-shown"' in logs, "'기록·진단'을 열 때 두 창을 맨 아래로 — 숨은 탭(display:none)에서는 꼬리를 따라가지 못한다"
    init = _fn_body(logs, "export function init(")
    for sub in ('on("log", appendLog)', 'on("reconnect", clearLogPanes)', '"oma:tab-shown"'):
        assert init.index(sub) < init.index("usage.init(state)") and init.index(sub) < init.index("diagLog.init({ report })"), \
            f"logs.js init: {sub}는 사용량 카드·진단 로그 파일 배선보다 먼저(그쪽이 예외를 내도 로그창은 산다)"
    diag = _read("tabs/logs/diag_log.js")
    for needle in ('"/api/diagnostics/log-file"', 'id="mon-diag-log"', "export function toggleHtml(", "export function init("):
        assert needle in diag, f"diag_log.js: {needle} 누락"
    mon = _read("tabs/monitoring.js")
    for gone in ("export function appendLog(", 'id="log-system"', 'id="log-llm"', "diagLogToggleHtml", "function copyPane("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기록·진단 탭으로 옮겼다"
    assert 'import { appendLog } from "./logs.js";' in mon
    for sub in ('on("log", appendLog)', 'on("reconnect", clearLogPanes)'):
        assert sub not in mon, f"monitoring.js에 {sub} 잔존 — WS 로그창 주인은 logs.js 하나(두 곳이 구독하면 줄이 두 번 붙는다)"
    main = _read("main.js")
    assert 'import * as logs from "./tabs/logs.js";' in main and "monitoring.appendLog" not in main
    assert main.count("logs.appendLog(") == 4, "report·설정 경고·저장 결과·적용 막힘"
    assert re.search(r"const tabs = \{ logs, ", main), "로그창이 먼저 생기게 탭 등록부 맨 앞"
    show = _fn_body(main, "function showTab(")
    assert "btn.getClientRects().length === 0" in show and "return false;" in show and "return true;" in show, \
        "숨은 고급 탭은 열지 않고, 열었는지를 돌려준다"
    assert show.index("getClientRects") < show.index('classList.remove("active")'), "숨김 판정이 DOM을 바꾸기 전 — 숨은 탭이면 아무것도 건드리지 않는다"
    blocked = _fn_body(main, "function blockedByInvalidFields(")
    assert "if (showTab(" in blocked and "&& first.reveal) first.reveal();" in blocked, "막힌 칸이 숨은 탭이면 펼치지 않는다"
    boot = main[main.index("async function boot()"):]
    assert boot.index("await view.load()") < boot.index("if (back && back.tab) showTab(back.tab);"), \
        "새로 읽은 뒤 복귀도 showTab(숨은 탭 막음)을 거치고, '고급 설정 보기'를 읽은 뒤라 숨김 판정이 맞다"
    for root, _dirs, names in os.walk(os.path.join(WEB, "tabs")):
        for n in names:
            if n.endswith(".js"):
                src = _read(os.path.relpath(os.path.join(root, n), WEB))
                assert not re.search(r'import \{ appendLog \} from "\.\.?/monitoring\.js"', src), f"{n}: appendLog는 logs.js에서"
                specs = re.findall(r'from\s+"([^"]+)"', src)
                assert not [s for s in specs if s.rsplit("/", 1)[-1] == "main.js"], f"{n}: 탭 모듈은 main.js를 import하지 않는다(의존은 한 방향)"
    logs_modules = ["tabs/logs.js"] + sorted("tabs/logs/" + n for n in os.listdir(os.path.join(WEB, "tabs", "logs")) if n.endswith(".js"))
    assert {"tabs/logs/diag_log.js", "tabs/logs/usage.js"} <= set(logs_modules)
    for rel in logs_modules:
        specs = re.findall(r'from\s+"([^"]+)"', _read(rel))
        assert not [s for s in specs if "monitoring" in s], f"{rel}: monitoring을 import하지 않는다(monitoring.js가 logs.js를 import한다 — 순환 금지)"
    assert _docs_pages()["logs"] == "server/logs"


def test_result_notice_opens_the_logs_tab_when_shown():
    """결과 알림 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 — 고급 전용 탭이라 버튼이 보일 때만, 숨어 있으면 아무 데도 가지 않는다
    (2단계에는 모니터링 탭으로 갔지만 홈 단계부터 홈엔 로그가 없다)."""
    notice = _read("notice.js")
    btn = _fn_body(notice, "function logsButton(")
    assert 'nav-btn[data-tab="logs"]' in btn and "getClientRects().length > 0" in btn
    wire = _fn_body(notice, "function wire(")
    assert "logsButton()" in wire and "logsButton() ||" not in wire and 'nav-btn[data-tab="monitoring"]' not in wire
    assert 't("눌러서 기록·진단 탭의 서버 기록으로 이동")' in notice and "모니터링 탭의 로그" not in notice
    # 글 풍선: 숨었을 땐 빈 title("")이 아니라 속성을 지운다("" 은 #result-notice의 전체 문구 풍선을 막는다) — 보기 전환에도 따라간다
    assert 'removeAttribute("title")' in notice and '"oma:view-changed"' in notice
    notify = _fn_body(notice, "export function notify(")
    assert "syncHint(p)" in notify and "p.text.title" not in notify, "알림을 띄울 때 글 풍선은 syncHint 하나로 맞춘다"
    assert "syncHint(" in wire, "알림이 떠 있는 채로 '고급 설정 보기'를 전환해도 풍선이 맞는다(oma:view-changed)"


def test_logs_tab_has_diagnostics_usage_and_web_search_test():
    """'기록·진단' 탭 나머지(스펙 2026-10-13 control-panel-ui §4-9) — [진단 정보 복사]·[진단 묶음 저장](홈의 같은 버튼과 같은 동작 —
    window 이벤트로 모니터링에 넘긴다, 누른 버튼을 잠근다), GPU·API 사용량 카드(logs/usage.js), 웹 검색 시험(목소리 탭의 RAG 테스트)."""
    logs = _read("tabs/logs.js")
    for needle in ('id="logs-diag-copy"', 'id="logs-diag-bundle"', '"oma:diag-copy"', '"oma:diag-bundle"',
                   "const detail = { button, handled: false };", "new CustomEvent(type, { detail })",
                   "usage.gpuCardHtml()", "usage.apiCardHtml()", "usage.init(state)", 'id="logs-rag-test"',
                   '"/api/rag/test"', 't("웹 검색 시험")'):
        assert needle in logs, f"logs.js: {needle} 누락"
    # 받는 쪽(모니터링)이 없으면(홈 탭 부팅 실패) 눌러도 조용히 끝나지 않게 — 쏜 뒤 handled가 없으면 알린다
    send = logs[logs.index("new CustomEvent(type, { detail })"):]
    assert re.match(r"new CustomEvent\(type, \{ detail \}\)\);\s*if \(!detail\.handled\) report\(", send) and \
        't("홈 탭을 불러오지 못해 진단 기능을 쓸 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-error")' in send[:300]
    usage = _read("tabs/logs/usage.js")
    for needle in ('id="mon-gpu-body"', 'id="mon-usage" hidden', 'on("gpu", onGpuTick)', 'on("status", applyStatus)',
                   "export function gpuCardHtml(", "export function apiCardHtml(", "export function init("):
        assert needle in usage, f"logs/usage.js: {needle} 누락"
    mon = _read("tabs/monitoring.js")
    for needle in ('window.addEventListener("oma:diag-copy"', 'window.addEventListener("oma:diag-bundle"',
                   "diagCopy.copyDiagnostics(e.detail && e.detail.button)", "() => diagCopy.copyDiagnostics()"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    for gone in ('id="mon-gpu-body"', 'id="mon-usage"', "function refreshUsage(", "function onGpuTick(", "usageVisible"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기록·진단 탭으로 옮겼다"
    for ev in ("oma:diag-copy", "oma:diag-bundle"):
        assert mon.count(f'window.addEventListener("{ev}"') == 1, f"monitoring.js: {ev} 리스너는 정확히 하나(둘이면 한 번 눌러 두 번 돈다)"
        start = mon.index(f'window.addEventListener("{ev}"')
        assert "e.detail.handled = true" in mon[start:mon.index("\n  });", start)], f"{ev}: 받았다는 표시(detail.handled)를 남긴다"
    # 누른 버튼의 잠금은 성공·실패 모두 끝에 푼다(finally) — 진단 정보 글은 monitoring/diag_copy.js(홈 단계), 버튼이 없어도 죽지 않는다
    copy = _fn_body(_read("tabs/monitoring/diag_copy.js"), "export async function copyDiagnostics(")
    assert 'button || document.getElementById("mon-diag-copy")' in copy
    assert re.search(r"finally\s*\{\s*if \(btn\) btn\.disabled = false;\s*\}", copy)
    # [진단 묶음 저장]은 disabled가 아니라 바쁨(busy.js — 계획 6 마무리: 누른 포커스가 남아 미리보기 창이 그 버튼을 연 자리로 기억한다)
    bundle = _fn_body(_read("tabs/monitoring/diag_bundle.js"), "export async function openBundlePreview(")
    assert "opts.button ||" in bundle and re.search(r"finally\s*\{\s*setBusy\(button, false\);\s*\}", bundle)
    tf = _read("tabs/ttsfilter.js")
    assert "/api/rag/test" not in tf and "tf-rag" not in tf and "onRagTest" not in tf


def test_devices_tab_owns_remote_access_and_lists_clients():
    """'기기 연결' 탭(스펙 2026-10-13 control-panel-ui §2·§4-4) — 모니터링의 "다른 기기에서 접속" 카드(devices/remote.js)와 모듈 계약
    (설정 키 ALLOW_REMOTE·두 바인드 주소)을 옮기고, '연결된 기기' 카드는 /api/server/runtime의 client_list를 이 탭이 보이는 동안
    다시 읽는다. 기기 이름은 textContent로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1)."""
    html = _index_html()
    assert '<button class="nav-btn" data-tab="devices">' in html and '<section id="tab-devices" class="tab"></section>' in html
    dev = _read("tabs/devices.js")
    for needle in ('getElementById("tab-devices")', 'from "./devices/remote.js"', '"/api/server/runtime"', "client_list",
                   'e.detail.tab === "devices"', "document.hidden", "dataset.userText", 't("연결된 기기 없음")',
                   'from "../client_list.js"', "export function onSaved(",
                   "setInterval(", "devicesShown()", "seq !== refreshSeq", "row.title", "data.running"):
        assert needle in dev, f"devices.js: {needle} 누락"
    # 가려졌던 창이 다시 보이면 바로 한 번(이 탭이 보일 때만), 첫 응답 전에는 '없음'을 그리지 않는다(빈 칸 — 탭을 열 때 깜박임 없음)
    vis = dev[dev.index('addEventListener("visibilitychange"'):]
    assert "!document.hidden && devicesShown()" in vis[:vis.index("\n")] and "refreshClients()" in vis[:vis.index("\n")]
    assert "renderClients(" not in _fn_body(dev, "export function init("), "첫 응답 전에 빈 목록('연결된 기기 없음')을 그리지 않는다"
    rc = _fn_body(dev, "function renderClients(")
    assert not re.search(r"innerHTML|insertAdjacentHTML|outerHTML", rc) and "textContent" in rc and "client_id" not in rc
    assert not os.path.exists(os.path.join(WEB, "tabs", "monitoring", "remote.js")), "remote.js는 tabs/devices/로 옮겼다"
    mon = _read("tabs/monitoring.js")
    for gone in ("remote.cardHtml", "remote.init(", 'from "./monitoring/remote.js"', "export function collectConfig(",
                 "ALLOW_REMOTE", "export function validateConfig("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기기 연결 탭으로 옮겼다(홈의 applyConfig는 저장값을 읽기만 한다)"
    main = _read("main.js")
    assert 'import * as devices from "./tabs/devices.js";' in main and re.search(r"const tabs = \{[^}]*\bdevices\b", main)
    assert _docs_pages()["devices"] == "server/devices"


def test_llm_tab_top_card_chooses_where_conversations_run():
    """대화 모델 탭 맨 위 '어디서 대화를 처리할까요?'(스펙 2026-10-13 control-panel-ui §2·§4-1) — 모니터링 상태 카드의 로컬/API 토글과
    저사양·원래대로를 옮겨 온다. 동작은 그대로 — 누르면 oma:set-provider-mode(main.js가 확인·저장), 강조는 폼 모드, 저장 모드와
    다르면 "(미적용)". 2단계는 자리만 옮긴다(고르기만 하고 [설정 적용]으로 저장하는 방식은 같은 스펙 §5-2, 5단계)."""
    pm = _read("tabs/llm/provider_mode.js")
    for needle in ('t("어디서 대화를 처리할까요?")', 'id="llm-mode-local"', 'id="llm-mode-api"', '"oma:set-provider-mode"',
                   '"oma:provider-mode-view"', 'on("status", applyStatus)', 't(" (미적용)")', "export function cardHtml(",
                   "export function init(", 'from "../logs.js"'):
        assert needle in pm, f"provider_mode.js: {needle} 누락"
    # 토글 접근성 — 묶음 이름(카드 제목 재사용)·고른 쪽 aria-pressed·안쪽 포커스 테두리(.seg는 overflow: hidden), 빈 title 금지
    assert re.search(r'<div class="seg" id="llm-mode" role="group" aria-label="\$\{t\("어디서 대화를 처리할까요\?"\)\}"', pm)
    render = _fn_body(pm, "function renderModeToggle(")
    assert 'btn.setAttribute("aria-pressed", String(active))' in render
    assert 'btn.removeAttribute("title")' in render and 'btn.title = ""' not in pm and ': "";' not in render, \
        "미적용이 아니면 title 속성을 지운다(빈 title은 부모 #llm-mode의 풍선을 막는다)"
    seg_focus = re.search(r"\.seg button:focus-visible\s*\{([^}]*)\}", _read_css("style.css"))
    assert seg_focus and "outline: 2px solid var(--text)" in seg_focus.group(1) and "outline-offset: -3px" in seg_focus.group(1)
    llm = _read("tabs/llm.js")
    assert 'import * as modeCard from "./llm/provider_mode.js";' in llm and "modeCard.init(state)" in llm
    top = llm[llm.index('document.getElementById("tab-llm").innerHTML'):]
    assert top.index("modeCard.cardHtml()") < top.index('<div id="llm-local-view">'), "로컬·API 두 화면 위(어느 모드든 보인다)"
    assert llm.index('document.getElementById("tab-llm").innerHTML') < llm.index("modeCard.init(state)") < llm.index("modelSelect.wire()"), \
        "카드 배선은 탭 DOM을 그린 뒤(먼저 부르면 getElementById가 null — 탭이 죽는다)"
    mon = _read("tabs/monitoring.js")
    for gone in ("mon-mode", "mon-vram-presets", "mon-low-vram", "oma:set-provider-mode", "LOW_VRAM_PREV_KEY", "formMode"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 대화 모델 탭으로 옮겼다"
    css = _read_css("style.css")
    assert "#llm-vram-presets:not([hidden])" in css and "#mon-vram-presets" not in css
    assert "모니터링 탭에서 [로컬]" not in _read("tabs/llm/api_view.js")
    assert "모니터링 탭의 [API]" not in _read("tabs/llm/gpu.js")


def test_asr_draws_inside_the_voice_tab():
    """음성 인식은 '목소리·듣기'(ttsfilter) 탭 안 자기 자리(#asr-root)에 그린다(스펙 2026-10-13 control-panel-ui §2) — 사이드바·구역에서
    음성인식 탭이 없어지고, main.js가 모듈 → 탭 표(NAV_OF)로 탭 점·막힌 칸 옮기기·초기화 실패 카드 자리를 찾는다."""
    html = _index_html()
    assert 'data-tab="asr"' not in html and 'id="tab-asr"' not in html
    assert re.search(r'<section id="tab-ttsfilter" class="tab">\s*<div id="ttsfilter-root"></div>\s*<div id="asr-root"></div>\s*</section>',
                     html), "목소리·듣기 구역 = 자리 둘(목소리 → 음성 인식 순서)"
    tf, asr = _read("tabs/ttsfilter.js"), _read("tabs/asr.js")
    assert 'getElementById("ttsfilter-root").innerHTML' in tf and 'getElementById("tab-ttsfilter")' not in tf
    assert 'getElementById("asr-root").innerHTML' in asr and 'getElementById("tab-asr")' not in asr
    main = _read("main.js")
    assert re.search(r'const NAV_OF = \{[^}]*\basr:\s*"ttsfilter"', main)
    assert "return NAV_OF[name] || name;" in _fn_body(main, "function navOf(")
    reg = re.search(r"const tabs = \{([^}]*)\};", main).group(1)
    assert re.search(r"\bttsfilter\b", reg) and re.search(r"\basr\b", reg), "음성 인식 모듈은 등록부에 남는다(사이드바엔 없어도 목소리 탭 안에 그린다)"
    assert "names.map(navOf)" in _fn_body(main, "function renderDirtyTabs(")
    assert "showTab(navOf(name))" in _fn_body(main, "function blockedByInvalidFields(")
    assert ("getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`)"
            in _fn_body(main, "function showTabFailure("))
    assert "tabLabel(navOf(name))" in main[main.index("async function boot()"):]
    assert "asr" not in _docs_pages()


def test_sidebar_groups_and_names_follow_the_spec():
    """사이드바(스펙 2026-10-13 control-panel-ui §2) — 홈 · [캐릭터] 캐릭터·기억 · [대화] 대화 모델·목소리·듣기 ·
    [관리] 다운로드·기기 연결·데이터·업데이트·정보 · [고급] 기록·진단. 묶음 이름은 누를 수 없는 머리글(.nav-cap)이고 탭 id는 그대로다.
    탭 '다운로드'·묶음 '대화'는 다른 곳의 같은 말과 영어가 달라 main.js가 번역 표를 올린 직후 문맥 번역으로 다시 쓴다(번역이 있을 때만).
    탭 목록(#nav-list)만 스크롤되고, 지금 탭 버튼은 탭을 열 때·목록 크기가 바뀔 때 목록 안에 보이게 굴린다."""
    html = _index_html()
    nav = html[html.index('<nav id="sidebar">'):html.index('<div id="sidebar-foot">')]
    items = re.findall(r'<(?:button class="nav-btn[^"]*" data-tab="([a-z0-9_]+)"[^>]*|div class="nav-cap"[^>]*)>([^<]+)<', nav)
    assert items == [
        ("monitoring", "홈"), ("", "캐릭터"), ("character", "캐릭터"), ("memory", "기억"),
        ("", "대화"), ("llm", "대화 모델"), ("ttsfilter", "목소리·듣기"),
        ("", "관리"), ("library", "다운로드"), ("devices", "기기 연결"), ("sql", "데이터"), ("update", "업데이트"),
        ("about", "정보"), ("", "고급"), ("logs", "기록·진단"),
    ]
    assert "About Me" not in nav and '<div class="nav-cap" id="nav-cap-chat">대화</div>' in nav
    # 기본 창(1280×860)에서 아래 묶음이 탭을 가리지 않게 — 로고·탭 목록은 #nav-list 하나 안에 있고 그 목록만 스크롤된다.
    # 아래 묶음(#sidebar-foot)은 목록 밖 형제 — 목록 조각의 <div 열기·닫기 수가 같아야 목록이 묶음 앞에서 닫힌다
    lst = html[html.index('<div id="nav-list">'):html.index('<div id="sidebar-foot">')]
    assert 'id="logo"' in lst and 'data-tab="monitoring"' in lst and 'data-tab="logs"' in lst and "nav-spacer" not in html
    assert lst.count("<div") == lst.count("</div>"), "#sidebar-foot은 #nav-list 밖이다(목록이 묶음 앞에서 닫힌다)"
    css = _read_css("style.css")

    def rule(selector):
        return re.search(re.escape(selector) + r"\s*\{([^}]*)\}", css).group(1)

    nav_list = rule("#nav-list")
    assert "flex: 1 1 auto" in nav_list and "overflow-y: auto" in nav_list and ".nav-spacer" not in css
    assert "min-height: 120px" in nav_list, "아주 낮은 창에서 목록이 0px로 접히지 않게(그보다 낮으면 사이드바 전체가 스크롤)"
    assert re.search(r"#nav-list\s*>\s*\*\s*\{\s*flex-shrink:\s*0;?\s*\}", css), "목록 안 항목은 줄지 않고 넘치면 목록이 스크롤된다"
    assert "outline-offset: -2px" in rule(".nav-btn:focus-visible"), "포커스 테두리는 버튼 안쪽 — 목록 스크롤 끝에서 잘리지 않게"
    pad = re.search(r"padding:\s*(\d+)px", rule(".nav-btn"))
    assert pad and int(pad.group(1)) >= 5 and "font-size: 13px" in rule(".nav-btn"), "탭 버튼은 글자 13px·높이 28px 이상(위아래 여백 5px 이상)"
    main = _read("main.js")
    body = _fn_body(main, "function localizeSidebar(")
    # [선택자, 문맥 번역, 비교용 원문]이 한 짝 — 원문은 t() 줄과 나눈 다음 줄(loc-ignore는 그 줄의 문자열을 모두 번역 키에서 뺀다)
    for selector, label, source in (("""'.nav-btn[data-tab="library"]'""", 't("다운로드", { ctx: "사이드바 탭" })', '"다운로드"'),
                                    ('"#nav-cap-chat"', 't("대화", { ctx: "사이드바 묶음" })', '"대화"')):
        pair = (r"\[\s*" + re.escape(selector) + r"\s*,\s*" + re.escape(label) + r"\s*,[ \t]*\n\s*" + re.escape(source)
                + r"\s*\],?[ \t]*//[ \t]*loc-ignore")
        assert re.search(pair, body), f"localizeSidebar: [{selector}, {label}, {source}] 짝"
    assert "for (const [selector, label, source] of labels)" in body and "if (el && label !== source) el.textContent = label;" in body, \
        "문맥 번역이 표에 없으면(t()가 원문을 돌려준다) localizeDom이 번역해 둔 글을 한국어로 덮지 않는다"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    for ko, ctx in (("다운로드", "사이드바 탭"), ("대화", "사이드바 묶음")):
        assert en.get((ko, ctx)) and en[(ko, ctx)] != en.get((ko, "")), f"en.json: '{ko}'({ctx}) 문맥 번역이 문맥 없는 영어와 달라야 한다"
    boot = main[main.index("async function boot()"):]
    call = re.search(r"^\s*localizeSidebar\(\);", boot, re.M)       # 주석 처리된 호출은 걸러진다
    assert call and boot.index("await loadI18n()") < call.start() < boot.index("mod.init(state)")
    # 지금 탭 버튼이 목록 스크롤 밖에 남지 않게 — 탭을 열 때(oma:tab-shown 뒤: 설명서 링크가 다시 생긴 크기로)와 목록 크기가 바뀔 때
    show = _fn_body(main, "function showTab(")
    assert show.index('"oma:tab-shown"') < show.index('btn.scrollIntoView({ block: "nearest" });') < show.index("return true;")
    keep = _fn_body(main, "function keepActiveTabInView(")
    for needle in ('getElementById("nav-list")', "new ResizeObserver(", "observer.observe(list)", 'querySelector(".nav-btn.active")',
                   'scrollIntoView({ block: "nearest" })', 'getElementById("update-banner")'):
        assert needle in keep, f"keepActiveTabInView: {needle} 누락"
    assert re.search(r"^\s*keepActiveTabInView\(\);", boot, re.M), "부팅 때 한 번 건다"


def test_shared_gpu_meter_and_usage_summary_helpers():
    """홈 단계(스펙 2026-10-13 control-panel-ui §3-1) 준비 — 그래픽카드 줄과 외부 서비스 사용량 조회를 탭 밖 공용 모듈로 뺀다.
    '기록·진단' 탭 카드와 홈 상태 카드가 같은 규칙으로 그린다 — meter마다 그릴 자리·id 접두사·구성 서명·만든 줄의 요소를 따로 가진다
    (고정 id·모듈 상태 하나로는 두 곳에 못 그린다 — 2단계 최종 검토. 틱마다 전역 id로 줄을 다시 찾지 않는다). 이름·조회 실패 사유는
    textContent로만, 막대는 aria-labelledby로 이름 칸을, aria-describedby로 사용량 글을 가리킨다(홈 마무리). 금액 글은 모르는
    값(null·NaN)이면 '—'(품질 검토), 호출 수가 숫자가 아니면 0(홈 마무리 — "NaN회"가 보이지 않게)."""
    meter = _read("gpu_meter.js")
    assert "export function createGpuMeter(body, opts)" in meter
    update = _fn_body(meter, "export function createGpuMeter(")
    for needle in ("listSignature(list)", "usagePercent(info)", "opts.text(info)", "gpu_load", '"—"',
                   "rows = buildRows(", "rows[i]"):
        assert needle in update, f"createGpuMeter: {needle} 누락"
    assert "getElementById" not in update, "틱마다 전역 id로 줄을 다시 찾지 않는다 — buildRows가 돌려준 요소를 기억해 고친다"
    rows = _fn_body(meter, "function buildRows(")
    assert "opts.empty(error)" in rows and "name.dataset.userText" in rows and "textContent" in rows
    for needle in ("opts.idPrefix", "-name-${i}", "-bar-${i}", "-pct-${i}", "-load-${i}", "return refs;", "return [];"):
        assert needle in rows, f"buildRows: {needle} 누락"          # id는 그대로 달고, 만든 요소를 돌려준다
    assert 'bar.setAttribute("aria-labelledby", name.id)' in rows, "막대의 이름표 = 이름 칸(화면 낭독기)"
    assert 'bar.setAttribute("aria-describedby", text.id)' in rows, "막대의 설명 = 오른쪽 사용량 글(화면 낭독기가 값도 글로 읽는다)"
    assert not re.search(r"innerHTML|insertAdjacentHTML|outerHTML", meter), "GPU 이름은 드라이버 값 — textContent로만"
    summary = _read("usage_summary.js")
    for needle in ("export function fetchUsage(range)", "/api/usage?range=", "export function costSummary(data)",
                   "export function usdText(usd)", 't("$0.01 미만")'):
        assert needle in summary, f"usage_summary.js: {needle} 누락"
    for fn in ("export function costSummary(", "export function usdText("):       # 숫자가 아닌 금액(null·NaN)은 걸러 낸다
        assert "Number.isFinite(usd)" in _fn_body(summary, fn), f"{fn}: Number.isFinite(usd) 누락"
    assert "if (!Number.isFinite(calls)) calls = 0;" in _fn_body(summary, "export function costSummary("), "숫자가 아닌 호출 수는 0"
    assert 'return "—"' in _fn_body(summary, "export function usdText("), "모르는 금액은 줄표 — '$0.01 미만'·'약 $NaN'이 아니다"
    for rel in ("gpu_meter.js", "usage_summary.js"):
        assert 'from "./tabs/' not in _read(rel), f"{rel}는 탭 모듈을 import하지 않는다"
    usage = _read("tabs/logs/usage.js")
    assert re.search(r'createGpuMeter\(document\.getElementById\("mon-gpu-body"\), \{\s*idPrefix: "mon-gpu", load: true', usage)
    assert "fetchUsage(usageRange)" in usage and "api.get(" not in usage
    for gone in ("function buildGpuRows(", "let gpuSig"):
        assert gone not in usage, f"logs/usage.js에 {gone} 잔존 — gpu_meter.js로 옮겼다"


def test_home_problem_card_draws_the_structured_diagnosis():
    """홈 '문제' 카드(스펙 2026-10-13 control-panel-ui §3-3·§6-1) — 감독자 상태 스냅샷의 status.diagnosis가 있을 때만 상태 카드 바로
    아래에 뜬다. 원인·해결은 쉬운 말(tMsg summary·advice), 바로 가기는 action(탭이면 goto.js — 고급 전용 탭·고급 칸이면 '고급 설정
    보기'를 먼저 켠다, 설명서면 새 창 링크), [진단 정보 복사]·[진단 묶음 저장]·[닫기](보고 번호 seq를 메모리에만 — 관리 패널을 다시
    켜면 1부터), 맨 아래 '▸ 자세히'(detail·근거). 로그 줄을 베끼던 '최근 진단' 카드는 없앤다. 서버 문구는 textContent로만."""
    from Core.runtime.failure_diagnosis import ACTION_TABS
    card = _read("tabs/monitoring/problem_card.js")
    for needle in ('id="mon-problem" hidden', 'id="mon-diag-copy"', 'id="mon-diag-bundle"', 'id="mon-problem-close"',
                   'moreHtml("mon-problem-more")', 'tMsg(d, "summary")', 'tMsg(d, "advice")', 'tMsg(d, "detail")',
                   "d.evidence", 'a.kind === "tab"', 'a.kind === "doc"', "goLabel(a.target", "goTab(a.target",
                   "docUrl(a.page, language())", "dismissedSeq = current.seq", "d.seq === dismissedSeq", '"oma:view-changed"'):
        assert needle in card, f"problem_card.js: {needle} 누락"
    assert "localStorage" not in card and "sessionStorage" not in card, "[닫기]는 메모리에만(관리 패널을 다시 켜면 seq가 1부터)"
    paint = _fn_body(card, "function paint(")
    assert "innerHTML" not in paint and "textContent" in paint
    goto = _read("goto.js")
    for needle in ('"oma:go-tab"', "export function goTab(", "export function goLabel(", "export function needsAdvanced(",
                   'levelOf(key) === "advanced"', 'btn.dataset.level === "advanced"', "!isAdvanced()",
                   """t("'고급 설정 보기'를 켜고 {0}", base)"""):
        assert needle in goto, f"goto.js: {needle} 누락"
    assert 'from "./tabs/' not in goto, "goto.js는 탭 모듈을 import하지 않는다"
    labels = re.search(r"const GO_LABELS = \{([\s\S]*?)\n\};", goto).group(1)
    assert set(re.findall(r"^\s*([a-z]+):", labels, re.M)) == set(ACTION_TABS), "진단 바로 가기 대상 탭마다 버튼 이름"
    main = _read("main.js")
    start = main.index('window.addEventListener("oma:go-tab"')
    handler = main[start:main.index("\n});", start)]
    assert "if (d.advanced && !view.isAdvanced()) view.setAdvanced(true);" in handler and "d.handled = showTab(d.tab);" in handler
    assert handler.index("view.setAdvanced(true)") < handler.index("showTab(d.tab)"), "고급 전용 탭은 스위치를 켠 뒤에야 보인다"
    det = _read("details.js")
    for needle in ("export function moreHtml(", "export function fillMore(", "data-detail", 't("자세히")', "textContent"):
        assert needle in det, f"details.js: {needle} 누락"
    assert "innerHTML" not in _fn_body(det, "export function fillMore(")
    mon = _read("tabs/monitoring.js")
    assert "problemCard.cardHtml()" in mon and "problemCard.render(s.diagnosis)" in mon and "problemCard.init()" in mon
    for gone in ('id="mon-diag"', "function renderDiagnosis(", "diagPinned", "diagDismissedSig", "function goTab(",
                 "function diagnosticsText("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — '문제' 카드·goto.js·diag_copy.js로 바꿨다"
    assert 'from "../goto.js"' in mon and 'goTab("sql")' in mon
    css = _read_css("style.css")
    for needle in (".card.problem-card", "details.more > summary", "details.more[open] > summary::before",
                   'content: "▸" / "";', 'content: "▾" / "";'):   # 펼침 표시는 대체 글 "" — 화면 낭독기는 "자세히"만 읽는다
        assert needle in css, f"style.css: {needle} 누락"
    # '▸ 자세히'를 펼친 글 전체(설명 줄·근거 원문)는 끌어서 복사할 수 있다(공통 설계 §5-4 '복사 가능') — pywebview가 body에 주입하는
    # user-select: none을 요소 규칙으로 되돌린다(.log-pane과 같은 방식). 주석을 걷어낸 규칙마다 선택자 목록을 본다
    rules = re.findall(r"([^{}]+)\{([^}]*)\}", re.sub(r"/\*.*?\*/", "", css, flags=re.S))
    for target in ("details.more .more-body", "details.more .more-raw"):
        assert any(target in [s.strip() for s in sel.split(",")] and "-webkit-user-select: text;" in body
                   and re.search(r"(^|[^-])user-select: text;", body, re.M) for sel, body in rules), f"style.css: {target} 글자 선택 누락"
    assert "#mon-diag " not in css


def test_home_status_card_headline_buttons_and_parts():
    """홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨·켜는 중·꺼짐·켜지 못함·켜졌지만 문제), 주 버튼
    [시작]/[중지]/[다시 시도](켜지 못한 뒤)와 켜져 있을 때만 [다시 시작], 부품 줄(대화 모델·목소리·음성 인식·캐릭터 앱 — 쉬운 상태어
    다섯 가지, 저장된 설정에서 끈 것은 '사용 안 함'). '수신'·'오디오'는 부품 줄에 없고 문제일 때만 큰 문장이 '문제'가 된다(§2 표).
    원래 표시등 6개·실행 백엔드·실행 정보 줄은 '기록·진단' 탭 '서버 상태' 카드(§4-9)로 옮기고, 자동 시작 두 칸은 '자동 시작' 카드(예전 이름
    '켜는 방법'은 사용법 안내처럼 읽혀 2026-11-17 점검 PU-17에서 내용대로 바꿨다).
    품질 검토: 켜는 중은 메인이 뜨기 전부터(감독자 기록 — booting·"running(process)"·[다시 시도] 직후의 "오류 발생"), 켜지 못함은
    error_hint 또는 메인이 내려간 뒤의 진단(재검토 — 메인이 죽으면 진단이 먼저 온다), 준비됨을 본 뒤의 오류는 "문제로 멈췄습니다",
    '문제' 카드를 닫으면 큰 문장 꼬리·포커스, 외부 서비스 모드 이유 줄(재검토 항목은 바로 다음 테스트)."""
    card = _read("tabs/monitoring/status_card.js")
    for needle in ('id="mon-status-dot"', 'id="mon-status-line"', 'id="mon-startstop"', 'id="mon-restart" hidden',
                   'id="mon-parts"', "export function cardHtml(", "export function render(", "plainState(",
                   't("준비됐습니다 — 캐릭터와 대화할 수 있습니다")', 't("서버가 꺼져 있습니다")',
                   't("서버를 켜지 못했습니다 — 아래 안내를 확인하세요")', 't("다시 시도")', 't("다시 시작")', 't("중지")'):
        assert needle in card, f"status_card.js: {needle} 누락"
    parts = re.search(r"const PARTS = \[([\s\S]*?)\n\];", card).group(1)
    assert re.findall(r'id: "([a-z]+)"', parts) == ["llm", "tts", "asr", "apps"], "부품 줄 = 대화 모델·목소리·음성 인식·캐릭터 앱"
    head = _fn_body(card, "function headline(")
    for needle in ("if (s.error_hint || (s.diagnosis && !s.running))", "failedText(s)", '"restarting"', "launching(s)",
                   "isProblem(s.in)", "isProblem(s.audio)", '"problem"', '"starting"', '"ready"', "opts.voiceOn !== false",
                   "opts.asrOn !== false"):
        assert needle in head, f"headline: {needle} 누락"
    assert "s.overall === FAILED" not in head, "켜지 못함은 overall로 보지 않는다 — [다시 시도] 직후에도 overall은 '오류 발생'이다"
    assert "innerHTML" not in _fn_body(card, "export function render(")
    # 켜는 중은 메인 프로세스가 뜨기 전부터 — 감독자는 llm·tts·asr을 booting, 메인 직전 overall을 "running(process)"로 내지만 running은
    # 첫 폴링 틱까지 거짓이고, [다시 시도]는 error_hint만 먼저 지운다. 그동안 주 버튼은 잠그지 않은 [중지](monitoring.js도 같은 판정)
    # (켜는 중·깨끗한 정지·서버 켜짐 판정은 공용 service_state.js — 캐릭터 탭 [컨셉 만들기] 막힘과 같은 규칙. 아래 test_server_on_rule_…)
    state = _read("service_state.js")
    launch = _fn_body(state, "export function launching(")
    for needle in ("!s.running", "!s.error_hint", "!s.diagnosis", "s.overall === FAILED", '"running(process)"', '.includes("booting")'):
        assert needle in launch, f"launching: {needle} 누락"
    active = _fn_body(card, "export function active(")
    assert "serverBusy(s, { helpers: false })" in active, "홈 주 버튼 = 공용 서버 켜짐 판정에서 메인 없이 남은 보조 서버만 뺀 것"
    busy = _fn_body(state, "export function serverBusy(")
    assert "launching(st)" in busy and '"restarting"' in busy and "st.running" in busy
    buttons = _fn_body(card, "function renderButtons(")
    assert "active(s)" in buttons and 'classList.toggle("accent", !on)' in buttons
    assert "const lock = restarting || cleanup;" in buttons and "main.disabled = lock;" in buttons
    assert "const hideRestart = !restartShown(s);" in buttons, "[다시 시작]이 보이는가는 공용 판정(service_state.restartShown — [설정 적용] 풍선과 같다)"
    # 켜지 못함·멈춤 — 준비됨을 본 뒤(wasReady)면 "문제로 멈췄습니다", 꼬리는 '문제' 카드가 보일 때만 "아래 안내", 켜져 있는 동안은
    # [다시 시도]를 가리키지 않는다(그 버튼은 메인이 내려간 뒤에 생긴다)
    failed = _fn_body(card, "function failedText(")
    for needle in ("wasReady", "problemShown ? problemShown() : Boolean(s.diagnosis)",
                   't("서버가 문제로 멈췄습니다 — 아래 안내를 확인하세요")', 's.running ? t("서버가 문제로 멈췄습니다") :',
                   's.running ? t("서버를 켜지 못했습니다") :'):
        assert needle in failed, f"failedText: {needle} 누락"
    render = _fn_body(card, "export function render(")
    assert 'if (head.kind === "ready" ||' in render and "wasReady = true" in render and "wasReady = false" in render
    assert 'setText(document.getElementById("mon-status-line"), head.text)' in render
    assert "el.textContent !== text" in _fn_body(card, "function setText("), "role=status 큰 문장은 바뀔 때만 쓴다(5초 갱신)"
    assert "viewOf(partState(s, id, opts))" in _fn_body(card, "function partView("), "부품 줄 판정은 공용 service_state.partState(듣기 카드 상태 줄과 같은 말)"
    assert '!(s && s.running) && st.key === "problem" ? plainState("stopped")' in _fn_body(_read("service_state.js"), "export function partState("), \
        "메인이 내려가 있으면 '문제 있음'은 꺼짐(원인은 '문제' 카드)"
    apps = _fn_body(card, "function appsView(")
    assert 'if (!s.running) return viewOf(plainState("stopped"))' in apps and "opts.clients > 0" in apps, "0대 연결됨 대신 연결됨"
    assert 'id="mon-status" tabindex="-1"' in card and 'getElementById("mon-status")' in _fn_body(card, "export function focusCard(")
    reason = _fn_body(card, "function renderReason(")                          # 외부 서비스 모드 대화 모델 문제 이유 줄
    for needle in ("apiMode(s)", 'tMsg(b, "reason")', '.key === "problem"', "row.hidden = !show"):
        assert needle in reason, f"renderReason: {needle} 누락"
    assert 'id="mon-llm-reason" hidden' in card and 'goLabel("llm")' in card and "innerHTML" not in reason
    problem = _read("tabs/monitoring/problem_card.js")
    for needle in ("export function onDismiss(", "export function shown(", "if (dismissHandler) dismissHandler();"):
        assert needle in problem, f"problem_card.js: {needle} 누락"
    state = _read("service_state.js")
    assert "export function plainState(" in state
    for word in ("꺼짐", "켜는 중", "준비됨", "문제 있음", "사용 안 함"):
        assert f'word: "{word}"' in state, f"쉬운 상태어 {word} 누락"
    srv = _read("tabs/logs/server_state.js")                                   # 원래 표시등은 '기록·진단'(고급, §4-9)
    for needle in ("const LAMPS = [", 'id="st-llm-backend"', 'id="st-out-count"', 'id="logs-runtime"', '"/api/server/runtime"',
                   "export function cardHtml(", "export function init(", "logsShown()"):
        assert needle in srv, f"logs/server_state.js: {needle} 누락"
    logs = _read("tabs/logs.js")
    assert "serverState.cardHtml()" in logs and "serverState.init(state)" in logs
    init = _fn_body(logs, "export function init(")
    assert init.index('on("log", appendLog)') < init.index("serverState.init(state)"), "로그 구독이 먼저(카드가 예외를 내도 로그창은 산다)"
    mon = _read("tabs/monitoring.js")
    for gone in ("const LAMPS", "function lampHtml(", "BTN_MAP", "mon-lamps", 'id="st-llm-backend"', "function fmtInt(",
                 'id="mon-runtime"'):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 상태 카드(status_card.js)·'기록·진단' 서버 상태 카드로 옮겼다"
    for needle in ("statusCard.cardHtml(", "statusCard.render(", "export function applyConfig(", '"/api/config"',
                   "panelPrefs.cardHtml()"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    handler = _fn_body(mon, "function applyStatus(")
    assert "running = statusCard.active(s);" in handler, "켜는 중(메인이 뜨기 전)도 [중지] — [시작]/[중지] 판정은 상태 카드와 같게"
    assert "`${s.overall}|${s.in}|${s.out}`" in handler, "첫 앱이 붙으면(out) 실행 정보(연결 수)를 다시 읽는다"
    for needle in ("problemCard.onDismiss(() => { renderStatus(); statusCard.focusCard(); });",   # [닫기] 뒤 큰 문장·포커스
                   "statusCard.init({ problemShown: problemCard.shown });",
                   'getElementById("mon-llm-reason-go").addEventListener("click", () => goTab("llm"));'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    assert "export function collectConfig(" not in mon, "홈은 설정을 읽기만 한다(저장 키 없음)"
    prefs = _read("tabs/monitoring/panel_prefs.js")
    for needle in ("export function cardHtml(", 'id="mon-startup"', 't("자동 시작")', 't("바로 저장")', "autostartRowHtml()",
                   "t(CLIENT_SCREENS.etcTab)", "t(CLIENT_SCREENS.autostart)"):
        assert needle in prefs, f"panel_prefs.js: {needle} 누락"
    assert 't("켜는 방법")' not in prefs, "카드 이름은 내용(자동 시작 두 칸)대로 — '켜는 방법'은 사용법 안내처럼 읽힌다(점검 PU-17)"
    screens = _read("client_screens.js")
    assert "export const CLIENT_SCREENS" in screens and '"Windows를 켜면 함께 켜기"' in screens and "import " not in screens
    css = _read_css("style.css")
    for needle in (".status-dot.dot-ready", ".status-dot.dot-failed", ".status-card .status-line", ".save-badge",
                   ".status-card:focus-visible"):
        assert needle in css, f"style.css: {needle} 누락"


def test_home_status_card_crash_wording_reason_sentences_and_label():
    """Task 3 재검토 — ① 메인이 준비 뒤 죽으면 감독자는 진단을 먼저 내보낸다(running 거짓·error_hint 아직 없음·overall은
    "running(process)" 그대로): 켜지 못함·멈춤 = error_hint 또는 메인이 내려간 뒤의 진단, 기동(launching)은 진단이 없을 때만, wasReady는
    기동이 시작되거나 깨끗이 멈출 때만 지운다(메인만 사라진 "stopped" — 폴러가 먼저 본 충돌 — 에서는 남긴다), 외부 서비스 모드의
    '문제'(서버는 응답)도 켜진 상태. ② 외부 서비스 모드 이유 줄은 서버 이유 템플릿으로 고른 쉬운 문장, 원문(HTTP 번호·예외)은
    '▸ 자세히'(data-detail) — 보이는 문장은 기본 화면 용어 검사(scripts/ui) 통과. ③ 포커스를 받는 카드 틀의 이름표는 큰 문장.
    ④ 오류 정리 중(멈춤인데 메인이 아직 살아 있다)은 주 버튼 잠금·[다시 시작] 숨김. ⑦ 이유 줄은 부품 줄 바로 아래.
    ⑨ '문제' 카드를 먼저 그린 뒤 상태 카드(큰 문장 꼬리의 shown()이 그려진 카드를 본다).
    홈 마무리 — ④의 잠금은 정리가 시작된 뒤 15초까지만(메인이 강제 종료에도 살아남으면 [중지]가 영영 잠기는 막다른 상태), 잠기거나
    숨는 버튼이 포커스를 들고 있으면 먼저 카드 틀로, ②의 템플릿 셋은 서버 원문에 아직 있고 키 미설정도 이 카드의 문장으로."""
    import importlib.util
    import sys

    card = _read("tabs/monitoring/status_card.js")
    state = _read("service_state.js")      # 켜는 중(launching)·깨끗한 정지(cleanStop) 판정은 공용 모듈 — 홈 큰 문장·wasReady가 같은 것을 쓴다
    assert "!s.diagnosis" in _fn_body(state, "export function launching("), "진단이 있으면 기동이 아니다(메인이 죽은 직후에도 'running(process)')"
    render = _fn_body(card, "export function render(")
    assert "else if (launching(st) || cleanStop(st)) wasReady = false;" in render
    assert '(head.kind === "problem" && apiMode(st) && st.in === "running(ready)")) wasReady = true;' in render
    clean = _fn_body(state, "export function cleanStop(")
    assert 's.overall === "stopped"' in clean and "[s.llm, s.tts, s.asr].every(" in clean, "깨끗한 정지 = 부품까지 모두 꺼짐"
    buttons = _fn_body(card, "function renderButtons(")
    assert 'const cleanup = cleanupLocked(kind === "failed" && Boolean(s.running));' in buttons
    # 켜지 못함·멈춤이면 [다시 시작]을 숨긴다 — 메인이 살아 있는 동안 그 표시는 error_hint다(공용 restartShown이 본다, 7단계 최종 검토)
    assert "!restartShown(s)" in buttons and "!st.error_hint" in _fn_body(state, "export function restartShown(")
    # ④ 정리 잠금은 정리가 시작된 뒤 CLEANUP_LOCK_MS(15초)까지만 — 그 뒤로는 [중지]를 다시 누를 수 있다(5초 실행 정보 갱신이 다시 그린다)
    assert "const CLEANUP_LOCK_MS = 15_000;" in card
    lock = _fn_body(card, "function cleanupLocked(")
    for needle in ("if (!failedRunning) {", "cleanupSince = 0;", "if (!cleanupSince) cleanupSince = Date.now();",
                   "return Date.now() - cleanupSince < CLEANUP_LOCK_MS;"):
        assert needle in lock, f"cleanupLocked: {needle} 누락"
    # 잠기거나 숨는 버튼이 포커스를 들고 있으면 바꾸기 전에 카드 틀로 — 꺼지거나 숨은 버튼에서는 포커스가 body로 떨어진다
    assert ("if ((lock && document.activeElement === main) || (hideRestart && document.activeElement === restart)) focusCard();"
            in buttons)
    assert buttons.index("focusCard();") < buttons.index("main.disabled = lock;") < buttons.index("restart.hidden = hideRestart;")
    # ② 서버 이유 템플릿 → 이 카드의 쉬운 문장(원문은 '▸ 자세히')
    sentence = _fn_body(card, "function reasonSentence(")
    for name in ("REASON_KEY_MISSING", "REASON_KEY_REJECTED", "REASON_NO_ADDRESS"):
        assert f"tpl === {name}" in sentence, f"reasonSentence: {name} 누락"
    for tpl in ('"API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"', '"API 키 거부(HTTP {0})"',
                '"base_url 없음 — 사용자 정의 프리셋은 주소가 필요합니다"'):
        assert tpl in card, f"서버 이유 템플릿 {tpl} 누락(Core/manager/supervisor_launch.py·Core/llm/providers health)"
    # 템플릿 셋이 서버 원문(만드는 곳)에 아직 있다 — 서버 문구가 바뀌면 카드가 말없이 "연결하지 못했습니다"로 떨어진다(홈 마무리).
    # 키 미설정은 감독자 기동(API 모드 키 없음)과 두 프로바이더 health, 키 거부는 두 프로바이더, 주소 없음은 openai_compat만 낸다
    consts = dict(re.findall(r'^const (REASON_[A-Z_]+) = ("[^"\n]+");', card, re.M))
    assert set(consts) == {"REASON_KEY_MISSING", "REASON_KEY_REJECTED", "REASON_NO_ADDRESS"}, consts
    makers = {"supervisor_launch": os.path.join("manager", "supervisor_launch.py"),
              "openai_compat": os.path.join("llm", "providers", "openai_compat.py"),
              "anthropic_native": os.path.join("llm", "providers", "anthropic_native.py")}
    sources = {name: _read_core(rel) for name, rel in makers.items()}
    for name, where in (("REASON_KEY_MISSING", ("supervisor_launch", "openai_compat", "anthropic_native")),
                        ("REASON_KEY_REJECTED", ("openai_compat", "anthropic_native")),
                        ("REASON_NO_ADDRESS", ("openai_compat",))):
        for maker in where:
            assert consts[name] in sources[maker], f"{makers[maker]}에 이유 템플릿 {consts[name]}이 없다 — status_card.js {name}도 함께"
    reason = _fn_body(card, "function renderReason(")
    assert 'fillMore("mon-llm-reason-more"' in reason and "reasonSentence(b)" in reason and "raw === sentence" in reason
    # 키 미설정은 '▸ 자세히'를 두지 않는다 — 원문("API 키가 저장돼 있지 않습니다 — 관리 패널의 …")이 쉬운 문장과 같은 말이다. 키 거부·주소 없음·연결 실패 원문은
    # 그대로 둔다(홈 최종 검토 후속)
    assert "const detail = raw === sentence || (show && reasonTemplate(b) === REASON_KEY_MISSING) ? \"\" : raw;" in reason
    assert reason.count("REASON_") == 1, "'▸ 자세히'를 빼는 경우는 키 미설정 하나뿐"
    assert 'moreHtml("mon-llm-reason-more")' in card and 'from "../../details.js"' in card
    shown = re.findall(r't\("([^"]+)"\)', sentence)
    assert len(shown) == 4, shown
    # 키 미설정도 다른 셋과 같은 꼴(무엇이 문제인지 — 어디서 무엇을 할지) — 서버 문구(캐릭터 앱 말풍선용 — "관리 패널의 …")를 그대로 쓰지
    # 않는다(관리 패널 안에서는 "관리 패널의"가 군더더기다). 키는 [설정 적용] 때 저장된다(계획 7) — 키 안내도 그 단계까지
    assert ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" in shown
            and "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" not in shown)
    gate = sys.modules.get("check_simple_view")
    if gate is None:                                                   # test_basic_view_copy.py와 같은 이름으로 한 번만 불러온다
        spec = importlib.util.spec_from_file_location(
            "check_simple_view", os.path.join(os.path.dirname(__file__), "..", "..", "..", "scripts", "ui", "check_simple_view.py"))
        gate = importlib.util.module_from_spec(spec)
        sys.modules["check_simple_view"] = gate
        spec.loader.exec_module(gate)
    terms = gate.load_terms()
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    for ko in shown:
        assert en.get(ko), f"en.json: '{ko}' 번역 없음"
        for lang, text in (("ko", ko), ("en", en[ko])):
            assert not gate.find_violations(text, lang, terms), f"이유 문장 [{lang}]에 기본 화면 금지어: {text}"
    # ③ 카드 틀 이름표 · ⑦ 이유 줄은 부품 줄 바로 아래(정보 줄 위), 부르는 쪽 줄은 맨 아래
    html = _fn_body(card, "export function cardHtml(")
    assert 'id="mon-status" tabindex="-1" role="group" aria-labelledby="mon-status-line"' in html
    assert html.index('id="mon-parts"') < html.index("${reasonRowHtml()}") < html.index('id="mon-info"') < html.index("${rows}")
    goto = _read("goto.js")
    assert "tabs/monitoring/status_card.js" in goto[:goto.index("import ")], "goto.js 머리 주석: 부르는 곳에 status_card.js(goLabel)"
    # ⑨ '문제' 카드를 먼저 그린다 — 상태 카드 큰 문장의 꼬리가 shown()(그려진 카드)을 본다
    handler = _fn_body(_read("tabs/monitoring.js"), "function applyStatus(")
    assert handler.index("problemCard.render(") < handler.index("renderStatus();"), "applyStatus: problemCard.render가 먼저"


def test_home_status_card_info_apps_and_resources():
    """홈 상태 카드 아래쪽(스펙 2026-10-13 control-panel-ui §3-1) — 정보 줄("대화 모델: 폴더 이름 · 캐릭터 말투(LoRA): 이름 · 처리: 이 컴퓨터 /
    외부 서비스(이름)" — 이름은 data-user-text), "연결된 캐릭터 앱:" 줄(기기 이름은 data-user-text), 그래픽카드 메모리
    (카드마다 한 줄·막대 — 공용 gpu_meter.js, 이름은 data-user-text), 외부 서비스 모드면 "오늘 약 $… · 이번 달 약 $…"(단가가 없으면
    호출 횟수 — 공용 usage_summary.js, 홈이 보일 때만 조회). 2단계 최종 검토: 기본 보기에 그래픽카드 메모리·외부 서비스 요금이 없으면 배포 금지."""
    card = _read("tabs/monitoring/status_card.js")
    for needle in ('id="mon-info"', "export function renderInfo(", 't("대화 모델:")', 't("캐릭터 말투(LoRA):")', 't("처리:")',
                   't("이 컴퓨터")', 't("외부 서비스 {0}", info.service)', 't("없음 (원래 말투)", { ctx: "홈 정보 줄" })',
                   't("고르지 않음")', "val.dataset.userText"):
        assert needle in card, f"status_card.js: {needle} 누락"
    assert "innerHTML" not in _fn_body(card, "export function renderInfo(") + _fn_body(card, "function addItem(")
    res = _read("tabs/monitoring/resources.js")
    for needle in ('id="mon-gpu-mem"', 'id="mon-api-cost-row" hidden', "createGpuMeter(", 'idPrefix: "mon-gpu-mem"',
                   "userText: true", 'fetchUsage("today")', 'fetchUsage("month")', "costSummary(", "usdText(",
                   't("외부 서비스 요금: 오늘 {0} · 이번 달 {1}"', 't("외부 서비스 사용: 오늘 {0}회 · 이번 달 {1}회"',
                   "homeShown()", "seq !== costSeq", 'provider_mode === "api"', '"oma:tab-shown"'):
        assert needle in res, f"resources.js: {needle} 누락"
    timer = res[res.index("costTimer = setInterval("):]
    assert "apiMode && homeShown()" in timer[:timer.index("COST_REFRESH_MS")], "요금은 홈이 보이고 API 모드일 때만 30초마다"
    assert "logs/usage.js" not in res and "/logs.js" not in res, "탭 모듈을 import하지 않는다(공용 도우미만)"
    mon = _read("tabs/monitoring.js")
    for needle in ("resources.html()", "resources.init(state)", "statusCard.renderInfo(", '"/api/llm/presets"', "LORA_PATH",
                   "API_PRESET", 't("연결된 캐릭터 앱:")', "item.dataset.userText"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    assert 't("접속:")' not in mon
    cl = _read("client_list.js")
    assert 't("안경")' in cl and "글래스" not in cl, "기기 종류는 용어대로 '안경'(스펙 §4-4)"
    css = _read_css("style.css")
    for needle in (".status-card .info-row", ".status-card .res"):
        assert needle in css, f"style.css: {needle} 누락"


def test_home_status_card_info_row_redraw_and_resource_wording():
    """홈 Task 4 품질 검토 — ① 정보 줄은 보이는 칸이 바뀔 때만 다시 그린다(renderStatus는 5초 실행 정보 갱신·상태 틀·설정 다시 읽기마다
    불러, 그때마다 줄을 갈아 끼우면 끌어 잡은 글자 선택·화면 낭독기 위치가 풀린다 — monitoring.js의 clientsSig와 같은 방식).
    ② '처리' 칸은 서비스 이름에 바깥 괄호를 두지 않는다("외부 서비스 xAI (Grok)" — 이름이 이미 괄호를 가진다). ③ 요금 줄 풍선은 금액일
    때만 '추정 금액' 안내, 호출 횟수면 단가를 넣는 길(단가 칸은 고급 칸 — 고급이 꺼져 있으면 "'고급 설정 보기'를 켜고"부터, 켜고 끌
    때마다 풍선만 다시 — 홈 마무리), 읽기 실패면 풍선 없이 줄에 다음 할 일. ④ 그래픽카드 줄은 조회 실패(목록이 비고 사유가 있음)면
    "읽지 못했습니다 — 그래픽 드라이버를 확인하세요"(막다른 글이 아니게 — 홈 마무리), 내장 그래픽은 이름 뒤 "(내장)"(gpu_util.gpuLabel과
    같은 판정). ⑤ 영어 정보 줄 값은 소문자(같은 원문의 대화 모델 탭 드롭다운 항목과는 문맥 키로 따로 — 홈 최종 검토 후속)."""
    card = _read("tabs/monitoring/status_card.js")
    info = _fn_body(card, "export function renderInfo(")
    assert "let infoSig" in card and "JSON.stringify(items)" in info
    assert "if (sig === infoSig && el.firstChild) return;" in info, "서명이 같고 줄에 이미 내용이 있으면 다시 그리지 않는다"
    assert info.count("replaceChildren") == 1 and info.index("sig === infoSig") < info.index("el.replaceChildren()"), "그리기는 서명 비교 뒤"
    assert 't("외부 서비스 {0}", info.service)' in info and 't("외부 서비스 ({0})"' not in card, "서비스 이름에 바깥 괄호를 두지 않는다"
    res = _read("tabs/monitoring/resources.js")
    assert 'id="mon-api-cost"' in _fn_body(res, "export function html(") and "title=" not in _fn_body(res, "export function html("), \
        "요금 줄 풍선은 읽을 때마다 정한다(고정 title 없음)"
    refresh = _fn_body(res, "async function refreshCost(")
    for needle in ("el.title = view.hint;", 'el.removeAttribute("title");',
                   't("외부 서비스 사용량을 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다")'):
        assert needle in refresh, f"refreshCost: {needle} 누락"
    view = _fn_body(res, "function costView(")
    assert view.index('t("단가로 계산한 추정 금액입니다') < view.index('t("금액을 보려면 대화 모델 탭에서 단가를 넣으세요")'), \
        "금액이면 '추정 금액' 안내, 호출 횟수면 단가 안내"
    # 단가 칸(API_PRICE_*)은 고급 칸 — 고급이 꺼져 있으면 가는 길부터(바로 가기 버튼 이름과 같은 판정, goto.js needsAdvanced)
    advanced_hint = 't("금액을 보려면 \'고급 설정 보기\'를 켜고 대화 모델 탭에서 단가를 넣으세요")'
    assert 'needsAdvanced("llm", "API_PRICE_INPUT") && !isAdvanced()' in view and advanced_hint in view
    assert view.index('needsAdvanced("llm", "API_PRICE_INPUT")') < view.index(advanced_hint) \
        < view.index('t("금액을 보려면 대화 모델 탭에서 단가를 넣으세요")'), "고급이 꺼져 있을 때의 안내가 먼저"
    assert 'window.addEventListener("oma:view-changed", repaintCostHint);' in res, "'고급 설정 보기'를 켜고 끌 때 풍선을 다시 정한다"
    repaint = _fn_body(res, "function repaintCostHint(")
    assert "costView(lastCost[0], lastCost[1]).hint" in repaint and "textContent" not in repaint, "풍선만 — 줄 글은 그대로(선택 유지)"
    assert "label: gpuName," in res and 'info.integrated ? " " + t("(내장)") : ""' in _fn_body(res, "function gpuName(")
    assert 'error ? t("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요") : t("그래픽카드를 찾지 못했습니다")' in res
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    for ko in ("외부 서비스 {0}", "금액을 보려면 대화 모델 탭에서 단가를 넣으세요",
               "금액을 보려면 '고급 설정 보기'를 켜고 대화 모델 탭에서 단가를 넣으세요",
               "그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요",
               "외부 서비스 사용량을 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다", "없음 (원래 말투)"):
        assert en.get(ko), f"en.json: '{ko}' 번역 없음"
    assert f"'{en['고급 설정 보기']}'" in en["금액을 보려면 '고급 설정 보기'를 켜고 대화 모델 탭에서 단가를 넣으세요"], "스위치 이름은 영어 화면 이름 그대로"
    assert "(" not in en["외부 서비스 {0}"], "영어도 바깥 괄호 없이"
    # 정보 줄 값은 줄 가운데라 소문자('Character style (LoRA): none …') — 같은 원문을 쓰는 대화 모델 탭 드롭다운 항목(model_select.js
    # NONE_TEXT)은 첫 글자가 대문자다. 그래서 정보 줄은 문맥 키로 따로 옮긴다(홈 최종 검토 후속)
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en_ctx = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    assert en_ctx[("없음 (원래 말투)", "홈 정보 줄")] == "none (original style)", "정보 줄 값은 소문자로 시작"
    assert en_ctx[("없음 (원래 말투)", "")] == "None (original style)", "드롭다운 항목은 대문자로 시작"
    assert 't("없음 (원래 말투)", { ctx: "홈 정보 줄" })' in info and 'const NONE_TEXT = "없음 (원래 말투)"' in _read("tabs/llm/model_select.js")


def test_essential_plain_names_cover_the_registry():
    """필수 파일 쉬운 이름(js/essentials.js — 스펙 2026-10-13 control-panel-ui §4-3)은 서버 필수 파일 등록부의 키와 같다 — 키가 늘면 쉬운
    이름도 더해야 한다(빠지면 '처음 설정'에 영어 키가 그대로 보인다). 엔진 원래 이름은 쓰지 않는다(공통 설계 §5-3)."""
    from Core.manager.registry import build_essential_registry
    src = _read("essentials.js")
    block = re.search(r"export const ESSENTIAL_NAMES = \{([\s\S]*?)\n\};", src).group(1)
    assert re.findall(r"^\s*([A-Za-z]+):", block, re.M) == [i.key for i in build_essential_registry(system="Windows")]
    names = " ".join(re.findall(r':\s*"([^"]*)"', block))
    for engine in ("llama.cpp", "GptSoVits", "FFmpeg", "Vulkan", "CUDA", "TTS", "ASR", "Qwen"):
        assert engine not in names, f"쉬운 이름에 {engine}"
    assert "export function essentialNames(" in src and 'from "./tabs/' not in src


def test_home_db_card_notice_click_and_restart_wording():
    """홈 단계 마무리(스펙 2026-10-13 control-panel-ui §3) — DB 열기 실패 카드는 쉬운 말·데이터 탭 바로 가기·원문(db_error_tech)은
    '▸ 자세히'(3b 후속)이고 되돌리기 안내는 카드 문단 하나뿐. 결과 알림 글은 '기록·진단'(고급)이 보일 때만 그 탭으로 — 기본 보기에서는
    아무 데도 가지 않고 누를 수 있는 모양도 Tab 순서도 뺀다(홈엔 로그가 없다 — 2단계 최종 검토, 품질 검토: tabindex -1·aria-disabled).
    재시작을 미룬 안내는 홈의 새 버튼 이름 [다시 시작], 재시작 알림은 "서버를 다시 시작합니다"(용어 사전)."""
    mon = _read("tabs/monitoring.js")
    for needle in ('moreHtml("mon-db-error-more")', 'tMsg(state, "db_error_tech")', 'goLabel("sql")', 'goTab("sql")',
                   't("데이터 파일에 문제가 있습니다")',
                   # 되돌리기 안내는 카드의 고정 문단 하나뿐 — 서버의 사유 문구(db_service.db_problem)는 원인만 적는다(같은 말이 두 번 나오지 않게)
                   't("백업 파일이 있으면 데이터 탭에서 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.")'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    card = mon[mon.index('id="mon-db-error"'):mon.index("setupCard.cardHtml()")]
    for old in ("DB 탭", "DB 가져오기", "데이터베이스"):
        assert old not in card, f"DB 카드에 옛 이름 {old!r}"
    notice = _read("notice.js")
    wire = _fn_body(notice, "function wire(")
    assert 'nav-btn[data-tab="monitoring"]' not in notice, "기본 보기에서 홈으로 보내지 않는다(홈엔 로그가 없다)"
    assert "const btn = logsButton();" in wire and "if (btn) btn.click();" in wire
    m = re.search(r"function syncHint\(p\) \{(.*?)\n\}\n", notice, flags=re.S)
    assert m, "notice.js: syncHint를 찾을 수 없음"
    hint = m.group(1)
    assert 'classList.toggle("linked", linked)' in hint
    # 기본 보기: 누를 곳이 아닌 글은 Tab 순서에서 빠지고(tabindex -1) 화면 낭독기에는 쓸 수 없는 버튼(aria-disabled)으로 읽힌다 — 눌러도 아무
    # 일이 없는 버튼이 포커스를 받거나 "버튼"으로 읽히지 않게. disabled는 쓰지 않는다(button:disabled가 글을 흐리게 한다 — 글은 알림 영역이
    # 읽는다). 기록·진단이 보이면(고급) 둘 다 되돌린다
    branches = re.search(r"if \(linked\) \{(.*?)\} else \{(.*?)\}", hint, flags=re.S)
    assert branches, "syncHint: 'linked'일 때와 아닐 때 두 갈래(if (linked) { … } else { … })"
    if_linked, if_plain = branches.groups()
    assert 'removeAttribute("tabindex")' in if_linked and 'removeAttribute("aria-disabled")' in if_linked
    assert 'setAttribute("tabindex", "-1")' in if_plain and 'setAttribute("aria-disabled", "true")' in if_plain
    assert "disabled =" not in hint and 'setAttribute("disabled"' not in hint, "disabled는 글을 흐리게 한다 — aria-disabled만"
    css = _read_css("style.css")
    assert ".result-notice .notice-text.linked:hover" in css and ".result-notice .notice-text:not(.linked)" in css
    assert 't("설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다")' in _read("main.js")
    assert 't("홈에서 [다시 시작]을 누르면 대화에 반영됩니다")' in _read("tabs/character/profiles.js")
    for rel in ("main.js", "tabs/character/profiles.js"):
        assert "[재시작]하면" not in _read(rel), f"{rel}: 홈 버튼 이름은 이제 [다시 시작]"
    # 기본 보기 사이드바 알림은 "메인 서버"(→ 서버)·"재시작"(→ 다시 시작)을 쓰지 않는다(용어 사전 — 확인창 문구는 창 단계에서 고친다)
    main, profiles = _read("main.js"), _read("tabs/character/profiles.js")
    assert 'report(t("서버를 다시 시작합니다"), "log-success")' in main and 'tail = t("서버를 다시 시작합니다")' in profiles
    for text in ("설정을 저장했습니다 — 서버를 다시 시작합니다(외부 서비스로 대화하면 몇 초면 끝납니다)", "설정을 저장했습니다 — 서버를 다시 시작합니다",
                 "설정을 저장했습니다 — 서버를 다시 시작해야 반영되는 변경이 있습니다"):
        assert f't("{text}")' in main, f"main.js: {text}"
    for src in (main, profiles):
        for old in ('t("메인 서버를 재시작합니다")', 't("설정 저장됨 — 메인 서버'):
            assert old not in src, f"알림에 옛 이름 {old}"


def test_basic_view_results_reach_the_sidebar_notice():
    """기본 보기에는 로그창이 없다(2단계 — '기록·진단'은 고급 전용). 버튼을 누른 결과를 정보 줄(log-info)로 System 로그에만 남기면 기본
    보기에서는 버튼이 죽은 것처럼 보인다(2단계 최종 검토) — 결과 안내는 사이드바 알림이 뜨는 종류(성공·경고)로 남긴다. 문구는 그대로,
    카드 안 상태 줄은 탭별 기본 화면 단계."""
    pm = _read("tabs/llm/provider_mode.js")
    assert 'from "../../notice.js"' in pm and "notify(message, css)" in _fn_body(pm, "function report(")
    for text, css in (("이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)", "log-warning"),
                      ("저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, "
                       "그 전에는 [원래대로]로 되돌릴 수 있습니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning")):
        assert f'report(t("{text}"), "{css}")' in pm, f"provider_mode.js: {text}"
    # [원래대로]의 결과 줄은 무엇으로 되돌렸는지에 따라 둘 — 둘 다 성공 알림(8단계 검토)
    restore = pm[pm.index("report(saved"):]
    restore = restore[:restore.index('"log-success");') + len('"log-success");')]
    for text in ("목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영되고, 그 전에는 [저사양]으로 다시 바꿀 수 있습니다",
                 "기억해 둔 [저사양] 전 설정이 없어 기본값(목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)으로 바꿨습니다 — [설정 적용]을 누르면 "
                 "반영되고, 그 전에는 [저사양]으로 다시 바꿀 수 있습니다"):
        assert f't("{text}")' in restore, f"provider_mode.js: {text}"
    assert '"log-info"' not in pm, "결과 안내를 로그에만 남기지 않는다"
    for rel, text, css in (("tabs/llm/gpu.js", "최소 하나의 GPU는 선택되어야 합니다.", "log-warning"),
                           ("tabs/llm.js", "샘플링을 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success"),
                           ("tabs/llm/api_view.js", "생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success")):
        assert f'log(t("{text}"), "{css}")' in _read(rel), f"{rel}: {text}"
    sel = _read("tabs/llm/model_select.js")
    assert 'log(t("합친 모델을 만들기 시작했습니다 — {0}, 예상 {1}", fileName, res.estimate_text || "-"), "log-success")' in sel
    assert 'log(t("합친 모델 만들기 취소를 요청했습니다"), "log-success")' in sel
    # 사이드바 알림에 버튼이 아닌 대괄호·'LoRA' 단독 표기를 싣지 않는다(계획 8 — 예전 "[LoRA 합치기] …")
    assert "[LoRA 합치기]" not in sel
    for text in ("합친 모델을 만들었습니다", "합친 모델 만들기를 취소했습니다",
                 # 합친 모델 줄은 고급 카드라 가는 길까지(8단계 검토)
                 "합친 모델을 만들지 못했습니다 — '고급 설정 보기'를 켜고 대화 모델 탭 '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요"):
        assert f't("{text}")' in sel, text


# ── 탭별 기본 화면 5a(대화 모델·목소리·듣기 — 스펙 2026-10-13 control-panel-ui §4 공통·§4-1·§4-2) ─────────────────
_SETTING_CALL = re.compile(r"settingAttrs\(([^)]*)\)")


def _setting_marks():
    """웹 JS 모듈마다 설정 칸 표시(levels.js settingAttrs)가 단 설정 키 묶음 — {모듈: [(키, …), …]}. 인자가 문자열 리터럴이면 그 키들,
    칸 정의 배열을 돌며 부르는 꼴(settingAttrs(f.key))이면 그 모듈의 칸 정의 키(key: "…") 하나씩."""
    marks = {}
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js") or n == "levels.js":
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            groups = []
            for args in _SETTING_CALL.findall(src):
                keys = re.findall(r'"([A-Z][A-Z0-9_]*)"', args)
                if keys:
                    groups.append(tuple(keys))
                elif args.strip() == "f.key":
                    groups += [(k,) for k in re.findall(r'\bkey: "([A-Z][A-Z0-9_]*)"', src)]
                else:
                    raise AssertionError(f"{rel}: settingAttrs({args}) — 설정 키 문자열이나 칸 정의(f.key)로 부른다")
            if groups:
                marks[rel] = groups
    return marks


def _levels_table():
    """levels.js LEVELS 표 → {키: 단계}."""
    m = re.search(r"export const LEVELS = \{(.*?)\n\};", _read("levels.js"), flags=re.S)
    return dict(re.findall(r'([A-Z][A-Z0-9_]*)\s*:\s*"(basic|advanced|internal)"', re.sub(r"//[^\n]*", "", m.group(1))))


def test_setting_markers_come_from_levels():
    """설정 칸 표시(스펙 2026-10-13 control-panel-ui §4 공통·§7) — 칸 묶음의 data-setting(설정 키)·data-level(고급)은 손으로 쓰지 않고
    levels.js settingAttrs가 단계 표(LEVELS)에서 만든다 — 표와 화면이 어긋나지 않는다(1단계 후속 '드리프트 테스트'). 표시한 키는 모두
    LEVELS에 있고(모르는 키는 levelOf가 고급으로 숨겨 버린다), 한 칸이 함께 저장하는 키는 단계가 같다. internal 키(관리 패널이 스스로
    쓰는 값)에는 칸이 없다."""
    levels = _read("levels.js")
    body = _fn_body(levels, "export function settingAttrs(")
    for needle in ('`data-setting="${keys.join(" ")}"`', 'levelOf(keys[0]) === "advanced"', 'data-level="advanced"'):
        assert needle in body, f"levels.js settingAttrs: {needle} 누락"
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            if n.endswith(".js") and rel != "levels.js":
                src = _read(rel)
                assert 'data-setting="' not in src, f"{rel}: data-setting은 손으로 쓰지 않는다 — settingAttrs(…)"
                # 스크립트로 다는 길도 막는다(읽기 el.dataset.setting은 된다 — 숨긴 값 알림·칸까지 옮기기가 읽는다)
                assert not re.search(r"""setAttribute\(\s*["']data-setting["']""", src), f"{rel}: data-setting을 setAttribute로 달지 않는다"
                assert not re.search(r"\.dataset\.setting\s*=(?!=)", src), f"{rel}: dataset.setting에 쓰지 않는다 — settingAttrs(…)"
    assert "data-setting" not in _index_html()
    table = _levels_table()
    marks = _setting_marks()
    assert "tabs/llm.js" in marks and "tabs/llm/model_select.js" in marks, "settingAttrs 호출을 못 찾음 — 정규식 확인"
    for rel, groups in marks.items():
        for keys in groups:
            for key in keys:
                assert key in table, f"{rel}: {key}는 LEVELS에 없는 키"
                assert table[key] != "internal", f"{rel}: {key}는 internal — 화면에 칸이 없는 값"
            assert len({table[k] for k in keys}) == 1, f"{rel}: {keys} — 한 칸이 함께 저장하는 키는 단계가 같아야"
    llm_keys = {k for rel in ("tabs/llm.js", "tabs/llm/model_select.js") for keys in marks[rel] for k in keys}
    for key in ("CONTEXT", "CPU_THREADS", "CACHE_QUANT", "GPU_LAYERS", "MTP_ENABLED", "SWA_FULL", "BACKEND", "GPU_INDEX",
                "GPU_SPLIT", "SPLIT_MODE", "LLM_TEMPERATURE", "LLM_TOP_K", "LLM_TOP_P", "LLM_MIN_P", "LLM_REPETITION_PENALTY",
                "LLM_PRESENCE_PENALTY", "LLM_FREQUENCY_PENALTY", "LOCATION", "LORA_PATH"):
        assert key in llm_keys, f"대화 모델 탭 이 컴퓨터 화면: {key} 칸에 설정 키 표시가 없다"


def test_llm_estimate_speaks_plainly():
    """그래픽카드 메모리 예상(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면 '대화 모델' 카드에 쉬운 말 묶음(tabs/llm/estimate.js):
    메모리를 쓰는 카드마다 "예상 a / b GB — 여유 있음 / 부족할 수 있음 / 켜지지 않을 가능성이 높음"(그래픽카드가 둘 이상이면 카드 이름 —
    이름만·내장은 "(내장)"·data-user-text, 같은 이름엔 번호 "(1번)" — test_llm_estimate_names_cards_…), 부품 쉬운 이름 합계와 "대략적인 값" 한 문장, 서버 비고(3b의
    쉬운 문장)는 그대로, 계산 실패 원문(tech)·요청 실패 사유는 '▸ 자세히'. 고급 카드의 슬롯별 줄도 같은 이름표를 쓰고, 예전
    'LLM · TTS · 감정 · ASR'·'(KV 미상)'·'⚠ 기동 실패 가능성 높음'은 없앤다."""
    est = _read("tabs/llm/estimate.js")
    names = re.search(r"export const PART_NAMES = \{([\s\S]*?)\n\};", est).group(1)
    assert dict(re.findall(r'(\w+): "([^"]+)"', names)) == {"llm": "대화 모델", "tts": "목소리", "emotion": "감정 분석", "asr": "음성 인식"}
    words = re.search(r"export const LEVEL_WORDS = \{([\s\S]*?)\n\};", est).group(1)
    assert dict(re.findall(r'(\w+): "([^"]+)"', words)) == {"ok": "여유 있음", "warn": "부족할 수 있음", "over": "켜지지 않을 가능성이 높음"}
    for needle in ('id="llm-est"', 'id="llm-est-lines" role="status"', 'id="llm-est-parts"', 'id="llm-est-notes"', 'id="llm-gpu-igpu-note"',
                   'moreHtml("llm-est-more")', 't("그래픽카드 메모리")'):
        assert needle in _fn_body(est, "export function html("), f"estimate.js html(): {needle} 누락"
    render = _fn_body(est, "export function render(")
    for needle in ("estimateHead(row)", "estimateLevel(row)", "Number(r.total_mb) > 0", "cardNames(gpus, cards)", "numberTag(card)",
                   't("대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.")', "tMeta(metas[i])", 'tMsg(data, "tech")',
                   't("그래픽카드를 찾지 못해 예상할 수 없습니다")', 't("아직 그래픽카드 메모리를 쓰는 부품이 없습니다")'):
        assert needle in render, f"estimate.js render(): {needle} 누락"
    assert "tErr(err)" in _fn_body(est, "export function renderError(")
    assert 't("예상을 계산하지 못했습니다")' in _fn_body(est, "function renderFailure(") and 'fillMore("llm-est-more"' in est
    assert "who.dataset.userText" in _fn_body(est, "function addLine("), "그래픽카드 이름은 사용자 데이터"
    assert not re.search(r"innerHTML|insertAdjacentHTML|outerHTML", est), "서버 문구·카드 이름은 textContent로만"
    llm = _read("tabs/llm.js")
    model = llm[llm.index('id="llm-model-card"'):llm.index('id="llm-perf"')]
    assert "estimate.html()" in model, "예상 묶음은 기본 화면 '대화 모델' 카드에"
    refresh = _fn_body(llm, "async function refreshEstimate(")
    assert "estimate.render(data, gpu.gpuInfos())" in refresh and "estimate.renderError(err)" in refresh
    for gone in ("llm-gpu-est-notes", "function setEstimateNotes(", "가중치+KV", "예상 VRAM 조회 실패"):
        assert gone not in llm, f"llm.js에 {gone} 잔존"
    gpu = _read("tabs/llm/gpu.js")
    assert 'import { LEVEL_WORDS, PART_KEYS, PART_NAMES, estimateHead, estimateLevel, gb } from "./estimate.js";' in gpu
    assert 'import { cardNumbers, gpuLabel, listSignature, numberTag, usageText } from "../../gpu_util.js";' in gpu, \
        "카드 번호는 공용 gpu_util.js에서(목소리·듣기 탭도 같이 쓴다)"
    assert "t(LEVEL_WORDS[level])" in _fn_body(gpu, "export function renderEstimate(")
    for gone in ("EST_LABELS", "KV 미상", "기동 실패 가능성", "부족 예상", "[API]"):
        assert gone not in gpu, f"gpu.js에 {gone} 잔존 — 쉬운 이름표(estimate.js)로"
    css = _read_css("style.css")
    for needle in (".est {", ".est-sub:empty", ".est-ok"):
        assert needle in css, f"style.css: {needle} 누락"


def test_llm_estimate_lines_are_a_status_region_redrawn_only_on_change():
    """예상 줄 자리(#llm-est-lines)는 role="status"라 화면 읽기 프로그램이 바뀔 때만 읽는다(5a Task 2 품질 검토) — 그러려면 읽는 영역엔 수준 줄만 두고
    (부품 합계·비고·'▸ 자세히'·내장 그래픽 권유 줄은 뒤 형제 칸), 보이는 글이 같으면(서명) 줄을 다시 그리지 않으며, 나머지 칸도 같은 글이면 건드리지
    않는다 — 편집·탭 방문마다 같은 응답이 와도 DOM이 바뀌지 않는다."""
    est = _read("tabs/llm/estimate.js")
    box = _fn_body(est, "export function html(")
    live = re.search(r'<div class="est-lines grow" id="llm-est-lines" role="status"></div>', box)
    assert live and box.count('role="status"') == 1, "role=status는 줄 자리 하나뿐 — 비어 있는 채로 둔다(줄은 render가 채운다)"
    for later in ('id="llm-est-parts"', 'id="llm-est-notes"', 'id="llm-gpu-igpu-note"', 'moreHtml("llm-est-more")'):
        assert box.index(later) > live.end(), f"{later}는 읽는 영역 밖(뒤 형제 칸)에"
    set_lines = _fn_body(est, "function setLines(")
    assert "JSON.stringify(entries)" in set_lines and "box.dataset.sig === sig" in set_lines
    assert set_lines.index("return;") < set_lines.index("box.replaceChildren()"), "서명이 같으면 지우기 전에 돌아간다"
    assert est.count("addLine(") == 2 and "addLine(box, entry)" in set_lines, "줄은 setLines만 그린다(서명을 건너뛰지 않게)"
    assert est.count("replaceChildren()") == 2, "지우기는 setLines·setNotes 둘뿐 — 둘 다 같은 글이면 먼저 돌아간다"
    for head, guard in (("function setText(", "el.textContent !== text"), ("function setNotes(", "kids[i].textContent === text"),
                        ("function setDetail(", "body.textContent === detail"), ("function clearDetail(", "!more.hidden")):
        assert guard in _fn_body(est, head), f"estimate.js {head}: 같은 글이면 건드리지 않는 검사 누락"
    render = _fn_body(est, "export function render(")
    assert "setLines(lines, entries)" in render and "setText(parts," in render and "clearDetail();" in render
    assert "textContent =" not in render and "fillMore(" not in render, "render는 글 비교 도우미로만 쓴다"


def test_llm_estimate_names_cards_numbers_repeats_and_never_claims_unknown_room():
    """예상 줄의 이름·번호·모름 처리(5a Task 2 품질 검토·재검토) — 그래픽카드가 둘 이상 꽂혀 있으면 메모리를 쓰는 카드가 하나여도 줄마다 이름(이름만 —
    내장 그래픽은 "이름 (내장)", 용량 MB는 넣지 않는다, data-user-text), 이름이 같은 카드가 둘 이상이면 고급 카드 줄 순서대로 "(1번)"·"(2번)"(영어 #1·#2)이고
    고급 카드 줄 이름표(gpuLabel — 용량 포함)에도 같은 번호가 붙는다. 용량을 모르면(0 이하) "예상 aGB"만 — 낱말 없음, 서버가 모르는 수준을 주어도 낱말
    없음(거짓 '여유 있음' 금지) — 고급 카드 줄도 같다. 5a 마무리: 번호 도우미(cardNumbers·numberTag)는 공용 gpu_util.js로 옮겨(탭 모듈끼리는 서로
    import하지 않는다) 목소리·듣기 탭의 그래픽카드 줄(목소리·감정 분석·음성 인식)도 같은 번호를 붙인다."""
    est = _read("tabs/llm/estimate.js")
    assert "gpuLabel" not in est, "기본 화면 줄 이름에는 용량(MB)이 든 gpuLabel을 쓰지 않는다 — 이름·(내장)만"
    assert 'import { cardNumbers, numberTag } from "../../gpu_util.js";' in est
    assert "function cardNumbers(" not in est and "function numberTag(" not in est, "번호 도우미는 한 곳(gpu_util.js)에만"
    util = _read("gpu_util.js")
    numbers = _fn_body(util, "export function cardNumbers(")
    assert 'String(c.gpu_name || "") + (c.integrated ? " " + t("(내장)") : "")' in numbers and "gpu_total" not in numbers
    assert 'card && card.same > 1 ? t("({0}번)", card.nth) : ""' in _fn_body(util, "export function numberTag(")
    names = _fn_body(est, "function cardNames(")
    for needle in ("cardNumbers(roster)", "Boolean(card && card.integrated)", "cards.findIndex((c) => c.gpu_id === g.gpu_id)",
                   ".sort((a, b) => a.rank - b.rank)", "multi: roster.length > 1"):
        assert needle in names, f"cardNames: {needle} 누락"
    render = _fn_body(est, "export function render(")
    assert "const card = multi ? byId.get(row.gpu_id) : null;" in render, "이름은 꽂힌 카드 수로 정한다(메모리를 쓰는 카드 수가 아니라)"
    assert ".sort((a, b) => byId.get(a.gpu_id).rank - byId.get(b.gpu_id).rank)" in render, "줄도 고급 카드 줄 순서로"
    assert "tag: numberTag(card)," in render
    assert "rows.length > 1" not in est
    level = _fn_body(est, "export function estimateLevel(")
    assert "Number(row.capacity_mb) > 0" in level and 'hasOwnProperty.call(LEVEL_WORDS, row.level) ? row.level : ""' in level
    head = _fn_body(est, "export function estimateHead(")
    assert 't("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb))' in head and 't("예상 {0}GB", gb(row.total_mb))' in head
    gpu = _read("tabs/llm/gpu.js")
    draw = _fn_body(gpu, "export function renderEstimate(")
    assert "const level = estimateLevel(row);" in draw and "let text = estimateHead(row);" in draw
    assert 'if (level) text += " — " + t(LEVEL_WORDS[level]);' in draw
    assert 'row.level : "ok"' not in est and 'row.level : "ok"' not in gpu, "모르는 수준을 '여유 있음'으로 치지 않는다"
    assert "export function gpuInfos()" in gpu
    assert "estimate.render(data, gpu.gpuInfos())" in _fn_body(_read("tabs/llm.js"), "async function refreshEstimate(")
    label = _fn_body(gpu, "function labelText(")
    assert "gpuLabel(info)" in label and "numberTag(cardNumbers(gpuList).get(info.gpu_id))" in label, \
        "고급 카드 줄 이름표는 gpuLabel(용량 포함) 뒤에 기본 화면 줄과 같은 번호"
    # 목소리·듣기 탭의 그래픽카드 줄(목소리·감정 분석 — ttsfilter/aux_gpu.js, 음성 인식 — asr.js)도 같은 카드 두 장이면 같은 번호 — 공용 도우미로
    for rel, util_import in (("tabs/ttsfilter/aux_gpu.js", '"../../gpu_util.js"'), ("tabs/asr.js", '"../gpu_util.js"')):
        src = _read(rel)
        assert f"import {{ cardNumbers, gpuLabel, listSignature, numberTag, usageText }} from {util_import};" in src, rel
        sources = re.findall(r'^import [^;]* from "([^"]+)";', src, re.M)
        assert sources and not [s for s in sources if "llm" in s], f"{rel}: 대화 모델 탭 모듈을 import하지 않는다 — {sources}"
        other = _fn_body(src, "function labelText(")
        assert 'if (!info) return "No GPU";' in other and "numberTag(cardNumbers(gpuList).get(info.gpu_id))" in other, rel
        assert 'gpuLabel(info) + (tag ? " " + tag : "")' in other, f"{rel}: 이름표 뒤에 번호(대화 모델 탭 줄과 같은 꼴)"


def _contrast_ratio(a, b):
    """WCAG 대비 비율 — 두 #rrggbb 색(1 이상, 글자 AA는 4.5)."""
    def luminance(hex_color):
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
               for c in (int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5))]
        return 0.2126 * lin[0] + 0.7152 * lin[1] + 0.0722 * lin[2]
    hi, lo = sorted((luminance(a), luminance(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def test_error_colour_has_aa_text_contrast_on_the_panel_surfaces():
    """오류색(--err)은 글자로도 쓴다(.gpu-est-over·.st-error·문제 카드 제목) — 어두운 면(--bg·--panel·--panel-2) 위에서 WCAG AA 글자 대비 4.5:1 이상
    (예전 #d9534f는 --panel 위 4.07:1이었다, 5a Task 2 품질 검토). 바탕으로 쓰는 [프로그램 종료] 버튼(button.danger)의 글자도 마찬가지."""
    css = _read_css("style.css")
    root = re.search(r":root\s*\{([\s\S]*?)\n\}", css).group(1)
    palette = dict(re.findall(r"--([\w-]+):\s*(#[0-9a-fA-F]{6})", root))
    for surface in ("bg", "panel", "panel-2"):
        assert _contrast_ratio(palette["err"], palette[surface]) >= 4.5, f"--err가 --{surface} 위에서 4.5:1 미만"
    danger = re.search(r"button\.danger\s*\{([^}]*)\}", css).group(1)
    text = re.search(r"color:\s*(#[0-9a-fA-F]{6})", danger).group(1)
    hover = re.search(r"button\.danger:hover:not\(:disabled(?:, \.is-busy)?(?:, \.is-blocked)?\)\s*\{\s*background:\s*(#[0-9a-fA-F]{6})",
                      css).group(1)
    for fill in (palette["err"], hover):
        assert _contrast_ratio(text, fill) >= 4.5, f"[프로그램 종료] 글자 {text}가 {fill} 위에서 4.5:1 미만"
    assert css.count("--err:") == 1, "팔레트 값은 한 곳에서만 정의한다"


def test_llm_model_select_prompts_when_nothing_is_chosen():
    """대화 모델을 아직 고르지 않았으면(새 설치·저장된 폴더가 사라짐) 빈 칸 대신 "대화 모델을 고르세요" 안내 항목이 보인다 — 펼친 목록에는
    숨기고(hidden) 고를 수 없다(disabled). 값은 ""라 collect()의 폴백(마지막 저장 선택) 규칙은 그대로다."""
    sel = _read("tabs/llm/model_select.js")
    assert 'const PICK_TEXT = "대화 모델을 고르세요"' in sel
    render = _fn_body(sel, "function renderModelOptions(")
    for needle in ('new Option(t(PICK_TEXT), "")', "pick.disabled = true;", "pick.hidden = true;"):
        assert needle in render, f"renderModelOptions: {needle} 누락"
    assert render.index("pick.hidden = true;") < render.index("for (const e of entries)"), "안내 항목이 맨 앞"
    assert 'else if (!sel.disabled) sel.value = "";' in _fn_body(sel, "function selectFolder(")
    assert "sel.selectedIndex = -1" not in sel
    # 새 설치(목록이 빔) — 비활성 안내 항목 하나뿐이면 브라우저가 아무것도 고르지 않아(selectedIndex -1) 빈 칸이 된다: 직접 골라 둔다
    # (값 "" — collect()의 폴백·[모델 폴더 열기]의 Models/LLM은 그대로, 5a Task 1 품질 검토)
    empty = render[:render.index("sel.disabled = false;")]
    assert 'new Option(t(EMPTY_TEXT), "")' in empty and empty.index("sel.add(opt);") < empty.index("opt.selected = true;")


def _tab_of_module(rel):
    """웹 모듈 → 그 화면이 있는 사이드바 탭(대화 모델 = tabs/llm.js·tabs/llm/*, 목소리·듣기 = tabs/ttsfilter*·tabs/asr.js)."""
    if rel.startswith("tabs/llm"):
        return "llm"
    if rel.startswith(("tabs/ttsfilter", "tabs/asr")):
        return "ttsfilter"
    return rel


def test_goto_reveals_the_setting_field_and_moves_focus():
    """바로 가기(js/goto.js — 공통 설계 2026-10-13 user-centered-ui §4-4, 스펙 control-panel-ui §4 공통): 고급 칸 키가 있으면 main.js가
    '고급 설정 보기'를 켜고 탭을 연 뒤 그 칸(levels.js settingAttrs 표시 data-setting)으로 옮긴다 — 접힌 <details>는 열고, 같은 키의 칸이
    여럿이면 지금 보이는 것, 화면 가운데로 굴려 잠깐 강조(.setting-flash)하고 칸의 입력 요소에 초점. 키가 없거나 칸을 못 찾으면 그 탭의
    첫 제목에 tabindex="-1"로 초점 — 키보드·화면 낭독기 사용자가 body에 떨어지지 않게(홈 단계 품질 검토). 서버 진단이 가리키는 고급
    칸(failure_diagnosis tab_action의 key)은 그 탭 모듈에 칸 표시가 있어야 옮겨 갈 수 있다."""
    goto = _read("goto.js")
    reveal = _fn_body(goto, "export function revealSetting(")
    for needle in ("validKey(key)", '[data-setting~="${key}"]', 'el.closest("details")', "d.open = true", "el.getClientRects().length",
                   'el.scrollIntoView({ block: "center" })', "flash(el)", "focusQuietly(", "el.querySelector(FOCUSABLE)"):
        assert needle in reveal, f"goto.js revealSetting: {needle} 누락"
    # 5a Task 3 품질 검토 — 숨은 화면의 접기는 열지 않는다(가장 바깥 접기가 보이는지 먼저 보고, 열어도 숨어 있으면 되돌린다). 칸 묶음이
    # 보이는 높이보다 크면(그래픽카드 여러 장) 초점 받는 요소를 화면 안으로. 초점이 실제로 갔는지 보고, 안 갔으면(꺼진 fieldset —
    # 브라우저마다 다르다) 그 칸이 든 카드의 제목에. 입력 요소가 꺼져 칸 묶음이 초점을 받으면 이름표로 이름(role=group·aria-labelledby).
    assert reveal.index("getClientRects().length) continue;") < reveal.index("d.open = true"), "보이는 화면의 접기만 연다"
    assert "for (const d of opened) d.open = false;" in reveal, "열어도 숨어 있으면 연 접기를 되돌린다"
    room = "const room = Math.min(section.clientHeight, window.innerHeight);"
    assert room in reveal and 'else target.scrollIntoView({ block: target === el ? "start" : "center" });' in reveal
    assert reveal.index(room) < reveal.index("flash(el)") < reveal.index("if (focusQuietly(target)) return true;")
    assert 'el.closest(".card")' in reveal and "return Boolean(heading) && focusQuietly(heading);" in reveal
    assert "const unname = target === el ? nameFromLabel(el) : null;" in reveal
    named = _fn_body(goto, "function nameFromLabel(")
    for needle in ('el.querySelector(":scope > label[for]")', 'el.matches("fieldset")', 'el.setAttribute("role", "group")',
                   'el.setAttribute("aria-labelledby", id)'):
        assert needle in named, f"goto.js nameFromLabel: {needle} 누락"
    # 5a 마무리 — 그 이름은 바로 가기로 온 그 한 번만: 초점이 떠나면(blur, 한 번) 단 role(원래 있던 role은 둔다)·aria-labelledby를 거두고 tabindex는
    # 둔다(입력 요소가 다시 켜진 뒤 묶음 이름과 칸 이름을 두 번 읽지 않게). 초점이 가지 않았으면 떠나는 blur가 오지 않으니 그 자리에서 거둔다
    unname = named[named.index("const unname = () => {"):]
    unname = unname[:unname.index("};")]
    assert 'if (addedRole) el.removeAttribute("role");' in unname and 'el.removeAttribute("aria-labelledby");' in unname
    assert "tabindex" not in unname, "tabindex는 그대로 둔다"
    assert 'el.addEventListener("blur", unname, { once: true });' in named and "return unname;" in named
    assert 'const addedRole = !el.hasAttribute("role");' in named
    assert reveal.index("if (focusQuietly(target)) return true;") < reveal.index("if (unname) unname();"), "초점이 가지 않았으면 바로 거둔다"
    assert "/^[A-Z][A-Z0-9_]*$/" in _fn_body(goto, "function validKey("), "서버가 준 키는 모양을 본 뒤에 선택자에 넣는다"
    assert ":not(:disabled)" in goto, "꺼진 칸(부모 fieldset이 꺼진 것 포함)에는 초점을 주지 않는다"
    quiet = _fn_body(goto, "function focusQuietly(")
    assert 'el.setAttribute("tabindex", "-1")' in quiet and "preventScroll: true" in quiet
    assert "return document.activeElement === el;" in quiet, "초점이 실제로 갔는지 돌려준다"
    assert '"setting-flash"' in _fn_body(goto, "function flash(") and "clearTimeout(flashTimers.get(el))" in goto
    focus_tab = _fn_body(goto, "function focusTab(")
    assert 'querySelectorAll("h2, h3")' in focus_tab and "focusQuietly(heading || section)" in focus_tab
    # 탭 구역 자체가 스크롤 상자다 — scrollIntoView는 바깥 상자만 굴려 앞서 굴려 둔 탭(같은 탭으로 다시 와도)의 제목이 화면 밖에 남는다
    assert focus_tab.index("section.scrollTop = 0;") < focus_tab.index("focusQuietly(heading || section)")
    css = _read_css("style.css")
    tab_rule = css[css.index(".tab.active {"):]
    assert "overflow-y: auto" in tab_rule[:tab_rule.index("}")], "탭 구역이 스크롤 상자가 아니게 바뀌면 focusTab의 맨 위 올리기도 고친다"
    go = _fn_body(goto, "export function goTab(")
    assert "if (detail.handled && !(key && revealSetting(tab, key))) focusTab(tab);" in go
    assert go.index('new CustomEvent("oma:go-tab"') < go.index("revealSetting(tab, key)"), "탭이 열리고 고급이 켜진 뒤에 옮긴다"
    assert ".setting-flash" in _read_css("style.css")
    src = _read_core(os.path.join("runtime", "failure_diagnosis.py"))
    pairs = set(re.findall(r'tab_action\("([a-z]+)", "([A-Z][A-Z0-9_]*)"\)', src))
    assert pairs, "failure_diagnosis.py에서 고급 칸 바로 가기를 못 찾음 — 정규식 확인"
    marked = {(_tab_of_module(rel), key) for rel, groups in _setting_marks().items() for keys in groups for key in keys}
    for tab, key in sorted(pairs):
        assert (tab, key) in marked, f"진단 바로 가기 {tab}/{key}: 그 탭에 칸 표시(settingAttrs)가 없어 칸까지 옮겨 가지 못한다"


def test_character_style_names_come_from_the_download_registry():
    """캐릭터 말투(LoRA) 이름(스펙 2026-10-13 control-panel-ui §4-1·§8) — 다운로드 탭에서 받은 파일(등록부 규칙 이름 — /api/state.lora_items의
    file)은 캐릭터 이름(character), 직접 넣은 파일은 확장자(.lora.gguf)를 뺀 파일 이름, 없음은 "없음 (원래 말투)". 원래 파일 이름은 풍선
    도움말. 대화 모델 탭 드롭다운과 홈 정보 줄이 같은 도우미(js/lora_names.js)를 쓰고, main.js가 탭을 그리기 전에 등록부를 넘긴다. 드롭다운
    한 목록에 같은 이름이 둘 이상이면 이름 뒤 괄호에 파일 이름을 붙여 가른다(5a 마무리)."""
    names = _read("lora_names.js")
    for needle in ("export function setLoraItems(", "export function loraLabel(", "export function loraFileName(",
                   "item.file.toLowerCase()", "item.character", "byFile.get(file.toLowerCase())",
                   '.replace(/\\.lora\\.gguf$/i, "")'):
        assert needle in names, f"lora_names.js: {needle} 누락"
    assert "import " not in names, "lora_names.js는 아무것도 import하지 않는다"
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert 'import { setLoraItems } from "./lora_names.js";' in main
    assert boot.index("setLoraItems(state.lora_items);") < boot.index("mod.init(state)"), "탭이 그리기 전에 넘긴다"
    lora = _fn_body(_read("tabs/llm/model_select.js"), "function renderLoraOptions(")
    assert "const names = loras.map((l) => loraLabel(l.path) || l.name);" in lora and "opt.title = l.name;" in lora
    # 한 목록에 같은 이름이 둘 이상이면(받은 루시아 + 직접 넣은 '루시아.lora.gguf', 크기가 다른 루시아 둘) 이름 뒤 괄호에 파일 이름(5a 마무리)
    assert "const repeated = names.indexOf(names[i]) !== names.lastIndexOf(names[i]);" in lora
    assert "new Option(repeated ? `${names[i]} (${l.name})` : names[i], l.path)" in lora
    mon = _read("tabs/monitoring.js")
    assert "savedCfg.lora = loraLabel(c.LORA_PATH)" in mon and "function loraName(" not in mon, "홈 정보 줄도 같은 이름"


def _t_literals(src):
    """JS 소스의 t("…") 첫 인자 문자열 목록(번역 키) — 문구 검사용."""
    return re.findall(r'\bt\("((?:[^"\\]|\\.)*)"', src)


def test_llm_top_card_and_chat_features_speak_plainly():
    """대화 모델 탭 맨 위 '어디서 대화를 처리할까요?'(스펙 2026-10-13 control-panel-ui §4-1) — [이 컴퓨터 (그래픽카드)]·[외부 서비스 (API)]와
    한 줄 설명(대화 내용이 밖으로 나가는지·요금 — 웹 검색은 기본이 켜짐이라 이 컴퓨터 모드에서도 검색어가 나가므로 "나가지 않습니다"만 쓰지
    않는다, 품질 검토), 저사양·원래대로 안내는 용어 사전 이름(목소리·감정 분석·음성 인식). '대화 기능' 카드는 웹 검색
    켜기/끄기 + "검색어는 인터넷으로 나갑니다"(기본값이 켜짐이라). 웹 자체 문구의 옛 이름(LLM 탭·로컬·이 PC·TTS·감정분석·음성인식·
    클라이언트)은 새 이름으로 — 전환 확인창·안내 줄(main.js), 외부 서비스 첫 전환 안내 카드, 적용을 막은 칸의 화면 이름(llm.js)."""
    pm = _read("tabs/llm/provider_mode.js")
    card = _fn_body(pm, "export function cardHtml(")
    for needle in ('t("이 컴퓨터 (그래픽카드)")', 't("외부 서비스 (API)")', '<div class="card-note">',
                   "이 컴퓨터: 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다). 외부 서비스: 그래픽카드 메모리가 부족할 때"):
        assert needle in card, f"provider_mode.js cardHtml: {needle} 누락"
    assert 't("로컬")' not in pm and ">API</button>" not in pm and "llama-server" not in pm
    examples = "OpenAI·Anthropic·Google 같은 서비스를 빌려"
    assert examples in card and examples in _fn_body(_read("main.js"), "function modeDialog("), "서비스 예시는 맨 위 카드와 전환 확인 창이 같다"
    assert 't("아직 저장되지 않은 선택입니다 — [설정 적용]을 누르면 반영됩니다")' in pm, "대기 중 풍선도 버튼 이름은 대괄호로"
    ws = _read("tabs/llm/web_search.js")
    assert 'settingAttrs("CHAT_WEB_TOOLS")' in ws and "검색어는 인터넷으로 나갑니다" in _fn_body(ws, "export function cardHtml(")
    api = _read("tabs/llm/api_view.js")
    for needle in ('t("외부 서비스로 바꾸는 중")', "[이 컴퓨터 (그래픽카드)]를 누르세요", 't("연결 확인")'):
        assert needle in api, f"api_view.js: {needle} 누락"
    old = ("LLM 탭", "로컬", "이 PC", "TTS", "감정분석", "음성인식", "클라이언트", "[API]", "API 모드 준비")
    for rel in ("main.js", "tabs/llm.js", "tabs/llm/provider_mode.js", "tabs/llm/web_search.js"):
        for text in _t_literals(_read(rel)):
            for word in old:
                assert word not in text, f"{rel}: 옛 이름 {word!r} — {text[:60]}"


def test_external_service_view_basic_card_and_advanced_cards():
    """대화 모델 탭 외부 서비스 화면(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면은 '외부 서비스' 카드 하나: 서비스·키 받는 곳 ↗
    (서비스별 키 페이지, 사용자 정의는 숨김)·API 키·[연결 확인](실패는 서버의 쉬운 사유, 서비스 원문 tech는 '▸ 자세히')·모델 고르기(연결
    확인으로 받은 목록, 대화용이 앞 — 모델 이름은 data-user-text)·요금 안내. 주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스면 기본
    화면에도 보인다(그 서비스는 주소가 꼭 있어야 한다 — 후속 '대화 모델 탭'). 고급 카드: '외부 서비스 세부'(모델 ID 직접 입력·컨텍스트
    크기·서비스별 안내)·단가·관찰 비용 가드·생성 파라미터. 결과 안내는 쉬운 말(옛 '[API] …'·'연결 테스트'·'base_url' 이름표 없음).
    품질 검토 후속 — [연결 확인]의 늦게 온 답은 버린다(요청 번호 testSeq: 서비스·주소를 바꾸면 resetCheck가 올리고 결과 줄·'▸ 자세히'·
    모델 목록을 비운다). 서버 거부 문장은 화면의 [연결 확인] 이름으로 안내한다. 주소 칸 안내 글은 사용자 정의면 예시(불러올 때·바꿀 때
    같은 글). 사용자 정의의 실패 문장은 '고급 설정 보기' 안내 대신 웹 문장(서버 문장은 '▸ 자세히'). 서비스 목록은 Option, 키 칸은
    new-password. 5a 마무리: 키 저장·삭제의 늦은 답은 서비스를 바꿨으면 지금 서비스의 키 상태에 달지 않는다, 모델 고르기 뒤쪽 묶음 머리는
    '대화용이 아닌 모델'."""
    from Core.llm.providers.presets import ORDER
    api = _read("tabs/llm/api_view.js")
    tpl = _fn_body(api, "export function html(")
    svc = tpl[tpl.index('id="api-service-card"'):tpl.index('id="api-detail-card"')]
    assert "data-level" not in svc[:svc.index(">")], "'외부 서비스' 카드는 기본 화면"
    for needle in ('t("외부 서비스", { ctx: "카드 제목" })', 'settingAttrs("API_PRESET")', 'id="api-key-page"', 't("키 받는 곳 ↗")',
                   'id="api-base-url-field" ${settingAttrs("API_BASE_URL")}', 't("주소")', 'id="api-key"', 'aria-describedby="api-key-hint"', 't("연결 확인")',
                   'moreHtml("api-test-more")', 'settingAttrs("API_MODEL")', '<select id="api-model-pick" class="grow" data-user-text>',
                   't("쓴 만큼 요금이 나갑니다 — 홈에서 오늘·이번 달 사용량을 볼 수 있습니다.")', 'id="api-save-note"'):
        assert needle in svc, f"'외부 서비스' 카드: {needle} 누락"
    assert 'id="api-key" class="grow" autocomplete="new-password"' in svc and 'autocomplete="off"' not in svc, \
        "키 칸은 브라우저가 저장된 비밀번호를 끌어오지 않게 new-password"
    assert '<input type="text" id="api-base-url" class="grow">' in svc, "주소 칸 안내 글은 템플릿이 아니라 renderAddressPlaceholder가 단다"
    adv = tpl[tpl.index('id="api-detail-card"'):]
    assert adv.startswith('id="api-detail-card" data-level="advanced">') and adv.count('<div class="card" data-level="advanced">') == 3, \
        "고급 카드 넷(세부·단가·가드·생성 파라미터)"
    for needle in ('t("외부 서비스 세부")', 't("모델 ID 직접 입력")', 'id="api-model"', 'settingAttrs("API_CONTEXT_TOKENS")',
                   'id="api-preset-note"', 'data-apply-keys="API_PRICE_INPUT API_PRICE_OUTPUT API_PRICE_CACHE"',
                   "GUARDS.map((g) => numField(g, 110))", "SAMPLING.map((f) => numField(f))", 'id="api-sampling-defaults"'):
        assert needle in adv, f"고급 카드: {needle} 누락"
    assert "settingAttrs(f.key)" in _fn_body(api, "function numField(")
    pages = re.search(r"const KEY_PAGES = \{([\s\S]*?)\n\};", api).group(1)
    assert set(re.findall(r"^\s*([a-z_]+):", pages, re.M)) == set(ORDER) - {"custom"}, "서비스마다 키 받는 곳(사용자 정의는 없음)"
    assert all(url.startswith("https://") for url in re.findall(r'"(\w+://[^"]+)"', pages))
    level = _fn_body(api, "function syncAddressLevel(")
    for needle in ('sel.value === "custom"', 'field.removeAttribute("data-level")', 'field.setAttribute("data-level", "advanced")',
                   '"oma:levels-changed"'):
        assert needle in level, f"syncAddressLevel: {needle} 누락"
    for fn in ("export async function wire(", "function applyPendingPreset("):
        assert "syncAddressLevel();" in _fn_body(api, fn) and "renderKeyPage();" in _fn_body(api, fn), f"{fn}: 주소 칸·키 링크 맞추기"
    test = _fn_body(api, "async function testConnection(")
    for needle in ('preset === "custom" ? CUSTOM_FAILURES[r.error_code] : undefined',
                   't("실패: {0}", customText ? t(customText) : tMsg(r, "error"))',
                   'fillMore("api-test-more", customText ? [tMsg(r, "error"), tMsg(r, "tech")] : [tMsg(r, "tech")])', "renderModelPick();",
                   'fillMore("api-test-more", [tErr(err)])'):
        assert needle in test, f"testConnection: {needle} 누락"
    # 늦게 온 답은 버린다 — 요청 번호는 요청 때 올리고(서비스·주소를 바꾸면 resetCheck도 올린다), 답이 왔을 때 번호가 달라졌으면 성공·실패 어느
    # 쪽도 화면을 건드리지 않는다. 단추는 번호가 같을 때만 연다(버려진 요청이 새 요청의 바쁨을 풀지 않게).
    # 5a 최종 검토 — 기다리는 동안 단추는 disabled가 아니라 바쁨(공용 busy.js setBusy — aria-disabled + .is-busy): Enter로 누른 키보드 사용자의
    # 포커스가 단추에 남는다. 바쁜 동안의 누름은 번호를 올리기 전에 무시한다(요청이 겹치지 않게)
    assert 'import { isBusy, setBusy } from "../../busy.js";' in api
    assert (test.index("if (isBusy(btn)) return;") < test.index("const seq = ++testSeq;") < test.index("setBusy(btn, true);")
            < test.index("await api.post(") < test.index("if (seq !== testSeq) return;")), \
        "testConnection: 바쁘면 무시하고, 요청 번호는 요청 전에 올리고, 답을 받은 직후 비교한다"
    assert test.count("if (seq !== testSeq) return;") == 2 and test.index("} catch (err) {") < test.rindex("if (seq !== testSeq) return;"), \
        "testConnection: 성공 갈래와 실패(catch) 갈래 모두 번호를 비교한다"
    assert "if (seq === testSeq) setBusy(btn, false);" in test[test.index("} finally {"):], "testConnection: 단추는 번호가 같을 때만 연다"
    assert ".disabled" not in test, "testConnection: disabled는 방금 누른 단추의 포커스를 body로 떨어뜨린다 — 바쁨(aria-disabled)만"
    assert "let testSeq = 0;" in api
    reset = _fn_body(api, "function resetCheck(")
    for needle in ("testSeq += 1;", "modelList = [];", 'status.className = "muted";', 'status.textContent = "";', 'fillMore("api-test-more", []);',
                   "setBusy(btn, false);", "renderModelPick();"):
        assert needle in reset, f"resetCheck: {needle} 누락"
    assert ".disabled" not in reset
    wire = _fn_body(api, "export async function wire(")
    change = wire[wire.index('sel.addEventListener("change"'):wire.index('document.getElementById("api-base-url").addEventListener("input", resetCheck);')]
    assert "resetCheck();" in change and "modelList = [];" not in change, "서비스를 바꾸면 앞 [연결 확인] 결과를 지운다"
    assert 'document.getElementById("api-base-url").addEventListener("input", resetCheck);' in wire, "주소를 고쳐도 앞 결과를 지운다"
    pending = _fn_body(api, "function applyPendingPreset(")
    assert "const changed = sel.value !== pendingPreset;" in pending and "if (changed) resetCheck();" in pending, \
        "불러오며 서비스가 실제로 바뀔 때만 앞 결과를 지운다(같은 서비스를 다시 적용해도 받은 목록은 남는다)"
    # 서비스 목록은 Option으로 — 이름이 HTML로 읽히지 않는다
    assert "sel.replaceChildren(...presets.map((p) => new Option(t(p.label), p.key)));" in wire and "innerHTML" not in api
    pick = _fn_body(api, "function renderModelPick(")
    for needle in ("chatLikeModels(modelList)", "t(PICK_AFTER_TEST)", "t(PICK_MODEL)", "pick.replaceChildren(", "pick.value = current;",
                   't("— 그 외(대화용이 아닌 모델) —")'):
        assert needle in pick, f"renderModelPick: {needle} 누락"
    assert not [s for s in _t_literals(api) if "임베딩" in s], "뒤쪽 묶음 머리는 쉬운 말('대화용이 아닌 모델') — 기술 분류 이름(임베딩…)을 늘어놓지 않는다"
    assert "renderModelPick();" in _fn_body(api, "export function apply(")
    # 키 저장·삭제의 늦은 답(5a 마무리) — 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태(저장됨 힌트·[삭제])를 건드리지 않는다. 보낸 서비스를
    # 기억해 비교한다(바꿨다가 같은 서비스로 돌아왔으면 그 답이 맞다). 키 저장은 [설정 적용]이 한다(계획 7 — keySaved: 입력칸은 보낸 키 그대로일
    # 때만 비운다)
    assert 'return document.getElementById("api-preset").value === preset;' in _fn_body(api, "function stillPreset(")
    saved = _fn_body(api, "export function keySaved(")
    assert 'if (input && input.value.trim() === sent.API_KEY) input.value = "";' in saved
    assert "if (stillPreset(sent.API_PRESET)) setKeyState(true, result.api_key_hint);" in saved and saved.count("setKeyState(") == 1
    delete = _fn_body(api, "async function deleteKey(")
    assert delete.index("await api.del(") < delete.index('if (stillPreset(preset)) setKeyState(false, "");') and delete.count("setKeyState(") == 1
    # 사용자 정의 서비스는 주소 칸이 기본 화면에 있다 — 서버 실패 문장 가운데 '고급 설정 보기를 켜고 주소 칸을…' 안내가 붙은 분류만 웹 문장으로
    # 바꿔 보인다(그 목록이 서버와 같아야 한다 — 서버가 다른 분류에 같은 안내를 붙이면 여기서 잡힌다). 웹 문장에는 그 안내·base_url이 없다.
    from Core.manager.routes.llm_api import _TEST_FAILURES
    custom = re.search(r"const CUSTOM_FAILURES = \{([\s\S]*?)\n\};", api).group(1)
    advised = {code for code, msg in _TEST_FAILURES.items() if "고급 설정 보기" in msg}
    assert set(re.findall(r"^\s*([a-z_]+): ", custom, re.M)) == advised == {"address", "network", "bad_response"}, \
        "사용자 정의 실패 문장 = 서버 문장에서 '고급 설정 보기' 안내가 붙은 분류"
    sentences = re.findall(r'"([^"]+)", // loc-key', custom)
    assert len(sentences) == len(advised) and all("주소 칸" in s and "고급" not in s and "base_url" not in s for s in sentences), sentences
    # 주소 칸 안내 글 — 기본 주소가 있는 서비스는 그 주소, 없는 사용자 정의는 예시. 한 곳(renderAddressPlaceholder)에서만 달고, 불러올 때·서비스를
    # 바꿀 때 같은 글이다(옛 "http://host:port/v1"·"비우면 서비스 기본 주소" 갈래는 없다)
    assert re.search(r'^const CUSTOM_ADDRESS_EXAMPLE = "예: http://[^"]+"; // loc-key$', api, re.M)
    assert "presetUrl(sel.value) || t(CUSTOM_ADDRESS_EXAMPLE)" in _fn_body(api, "function renderAddressPlaceholder(")
    assert api.count(".placeholder =") == 1 and "http://host:port" not in api and "비우면 서비스 기본 주소" not in api
    assert "renderAddressPlaceholder();" in change and "renderAddressPlaceholder();" in pending and wire.count("renderAddressPlaceholder();") == 2, \
        "주소 칸 안내 글 — 서비스를 바꿀 때·불러올 때(보류 적용·목록 도착 뒤) 모두 같은 도우미"
    # 서버의 모델 거부 문장은 화면의 단추 이름 [연결 확인]으로 안내한다(옛 '연결 테스트'가 아니다) — 영어 문장도 영어 단추 이름
    from Core.manager import config_service
    errs = [e["msg"] for e in config_service.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": ""})]
    assert len(errs) == 1 and "[연결 확인]" in errs[0] and "연결 테스트" not in errs[0] and 't("연결 확인")' in api, errs
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert f"[{en['연결 확인']}]" in en[errs[0]], f"en.json: 모델 거부 문장의 영어에 영어 단추 이름이 있어야 한다 — {en.get(errs[0])!r}"
    for old in ("[API]", "연결 테스트", '<label for="api-base-url">base_url', "api-model-pick-field", "목록에서 고르기", "LLM 서비스"):
        assert old not in api, f"api_view.js에 옛 문구·자리 {old!r}"


def test_voice_card_basic_and_advanced_cards():
    """목소리·듣기 탭 목소리 구역(스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '목소리' 카드 하나: 목소리 사용(예/아니오)·처리 장치
    (그래픽카드 — 빠름 / CPU — 느림, 그래픽카드 메모리 안 씀 — 저장되는 TTS_MODE 0·1·2는 그대로, 두 라디오로 나눠 보일 뿐)·읽을 언어
    (코드 대신 이름)·말 속도("1.00배")·[미리 듣기](첫 감정 줄의 목소리)·'▸ 캐릭터 목소리 바꾸기' 접기(감정별 wav·그 파일에서 하는 말·
    언어, [기본으로]·[전부 기본으로] — 저장 경고가 생기면 펼친다). 고급 카드: '목소리 그래픽카드'·'감정 분석'(처리 장치·그래픽카드).
    옛 이름(TTS·GPU 모드·감정분석·참조 음성·원샷 클로닝·PCM 권장·FFmpeg·대사)은 화면 문구에 없다. 미리 듣기 거절 사유(서버)도 화면
    이름으로 — 없어진 'TTS 사용·GPU 모드' 칸을 가리키지 않는다."""
    tf = _read("tabs/ttsfilter.js")
    tpl = _fn_body(tf, "export function init(")
    voice = tpl[tpl.index('id="tf-voice-card"'):tpl.index('id="tf-tts-gpu-card"')]
    assert "data-level" not in voice[:voice.index(">")], "'목소리' 카드는 기본 화면"
    for needle in ('t("목소리")', 'settingAttrs("TTS_MODE")', 't("목소리 사용")', 'radioHtml("tf-voice-on", t("예"), "yes", false)',
                   'radioHtml("tf-voice-on", t("아니오"), "no", true)', 't("처리 장치")',
                   'radioHtml("tf-device", t("그래픽카드 — 빠름"), "1", true)',
                   'radioHtml("tf-device", t("CPU — 느림, 그래픽카드 메모리 안 씀"), "2", false)', 'settingAttrs("TTS_LANGUAGE")',
                   't("읽을 언어")', "langOptionsHtml(LANGUAGES)", "preview.speedHtml()", "preview.listenHtml()",
                   '<details class="fold" id="tf-ref-fold">', 't("캐릭터 목소리 바꾸기")', 'settingAttrs("TTS_REF_AUDIO_OVERRIDES")',
                   't("전부 기본으로")', "preview.filesNoteHtml()"):
        assert needle in voice, f"'목소리' 카드: {needle} 누락"
    adv = tpl[tpl.index('id="tf-tts-gpu-card"'):]
    assert adv.startswith('id="tf-tts-gpu-card" data-level="advanced">') and 'id="tf-emotion-card" data-level="advanced">' in adv
    for needle in ('t("목소리 그래픽카드")', 'settingAttrs("TTS_GPU_INDEX")', 't("감정 분석")', 'settingAttrs("FILTER_USE_GPU")',
                   'radioHtml("tf-filter-use", t("그래픽카드"), "yes", false)', 'settingAttrs("FILTER_GPU_INDEX")'):
        assert needle in adv, f"고급 카드: {needle} 누락"
    # 저장값은 예전 그대로(0 끄기·1 그래픽카드·2 CPU) — 두 라디오로 나눠 보이고 모을 때 다시 합친다
    cur = _fn_body(tf, "function currentTtsMode(")
    assert 'if (!getRadio("tf-voice-on")) return 0;' in cur and 'radios("tf-device")' in cur
    assert 'setRadio("tf-voice-on", m === 1 || m === 2);' in _fn_body(tf, "function setTtsMode(")
    assert 'getElementById("tf-device-group").disabled = !on;' in _fn_body(tf, "function updateTtsUiState(")
    assert 'for (const name of ["tf-voice-on", "tf-device"])' in tpl
    assert 'getElementById("tf-preview-play").addEventListener("click", refAudio.previewFirst)' in tpl
    names = _fn_body(_read("tabs/ttsfilter/util.js"), "export function langName(")
    for needle in ('t("자동")', 't("한국어", { ctx: "읽을 언어" })', 't("일본어")', 't("중국어")', 't("영어")'):
        assert needle in names, f"langName: {needle} 누락"
    pv = _read("tabs/ttsfilter/preview.js")
    speed = _fn_body(pv, "export function speedHtml(")
    for needle in ('settingAttrs("TTS_SPEED")', 't("느리게")', 't("빠르게")', 't("배")', "1.00배가 보통 빠르기입니다"):
        assert needle in speed, f"speedHtml: {needle} 누락"
    assert '<button id="tf-preview-play" class="tf-ref-preview">' in _fn_body(pv, "export function listenHtml(")
    ref = _read("tabs/ttsfilter/ref_audio.js")
    assert "langOptionsHtml(PROMPT_LANGS)" in ref and 't("기본으로")' in ref and 't("그 파일에서 하는 말")' in ref
    assert "preview.playPreview(refKeys[0], rowValues(refKeys[0]))" in _fn_body(ref, "export function previewFirst(")
    warn = _fn_body(ref, "export function showRefWarnings(")
    assert 'getElementById("tf-ref-fold")' in warn and "if (shown && fold) fold.open = true;" in warn, "경고 붙은 줄이 보이게 편다"
    assert "details.fold > summary::before" in _read_css("style.css")
    old = ("TTS", "GPU", "감정분석", "참조 음성", "원샷", "클로닝", "PCM", "FFmpeg", "대사")
    for rel in ("tabs/ttsfilter.js", "tabs/ttsfilter/preview.js", "tabs/ttsfilter/ref_audio.js", "tabs/ttsfilter/util.js"):
        for text in _t_literals(_read(rel)):
            for word in old:
                assert word not in text, f"{rel}: 옛 이름 {word!r} — {text[:60]}"
    route = _read_core(os.path.join("manager", "routes", "tts.py"))
    assert "'목소리 사용'을 '예'로 바꾸고 [설정 적용]을" in route and "TTS 사용을" not in route and "음성 합성(TTS)" not in route


def test_voice_card_review_followups():
    """5a Task 7 품질 검토 — ① [미리 듣기]는 요청·재생 중에도 disabled가 아니라 aria-disabled(+ 흐린 모양 — 5a 최종 검토부터 공용 busy.js·.is-busy)라
    방금 누른 키보드 사용자의 포커스가 body로 떨어지지 않는다 ② 서버 거절 안내의 [ ]는 버튼([설정 적용])만 — '예'는 선택지라 따옴표 ③ 외부 서비스 안내는 그래픽카드 메모리를
    아끼는 길로 대화 모델 탭의 [저사양]을 가리킨다 ④ 목소리가 꺼진 채 저사양을 실제로 적용하면 기억한 처리 장치만 조용히 CPU로(저장값 0·세는 수·
    직전 값은 그대로) ⑤ 말 속도 슬라이더는 "1.00배"로 읽힌다 ⑥ 접기 삼각형은 대체 글 문법을 모르는 엔진용 앞줄을 둔다(details.more처럼)
    ⑦ 문구·낡은 주석·안 쓰는 도우미 ⑧ 기본 목소리 파일 칸의 풍선은 파일 이름만(5a 마무리)."""
    pv = _read("tabs/ttsfilter/preview.js")
    refresh = _fn_body(pv, "function refreshButtons(")
    # 바쁨은 공용 도우미(busy.js setBusy — aria-disabled + .is-busy, 모양은 style.css의 .is-busy 한 규칙 — 5a 최종 검토)
    assert 'import { setBusy } from "../../busy.js";' in pv and "setBusy(b, busy)" in refresh
    assert ".disabled" not in refresh and 'setAttribute("disabled"' not in refresh, "disabled는 방금 누른 버튼의 포커스를 body로 떨어뜨린다"
    css = _read_css("style.css")
    assert ".is-busy { opacity: .45; cursor: progress; }" in css and ".tf-ref-preview[aria-disabled" not in css, \
        "disabled처럼 흐리게(포커스는 그대로) — 버튼마다 따로 두던 규칙 대신 공용 .is-busy"
    assert 'details.fold > summary::before { content: "▸"; content: "▸" / ""; display' in css
    assert 'details.fold[open] > summary::before { content: "▾"; content: "▾" / ""; }' in css
    # 서버 거절 안내 — 대괄호는 버튼 이름에만('예'는 선택지)
    route = _read_core(os.path.join("manager", "routes", "tts.py"))
    assert "'목소리 사용'을 '예'로 바꾸고 [설정 적용]을" in route and "[예]" not in route
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    off = "목소리가 꺼져 있습니다 — '목소리 사용'을 '예'로 바꾸고 [설정 적용]을 누른 뒤 다시 누르세요"
    assert f"'{en['예']}'" in en[off] and f"[{en['예']}]" not in en[off] and f"[{en['설정 적용']}]" in en[off], en[off]
    # 외부 서비스 안내 — 대화 모델 탭의 [저사양] 버튼(외부 서비스 화면에서만 보이고, 목소리·감정 분석을 CPU로 바꾸고 음성 인식을 끈다)
    tf = _read("tabs/ttsfilter.js")
    pm = _read("tabs/llm/provider_mode.js")
    low = re.search(r'id="llm-low-vram"[^>]*>\$\{t\("([^"]+)"\)\}</button>', pm).group(1)
    notes = re.findall(r't\("(대화는 외부 서비스로 처리하지만[^"]*)"\)', tf)
    assert len(notes) == 2 and all(n.endswith(f"그래픽카드 메모리를 아끼려면 대화 모델 탭의 [{low}]을 누르세요.") for n in notes), notes
    assert "처리 장치를 CPU로 바꾸거나 끄세요" not in tf
    assert f"[{en[low]}]" in en[notes[0]] and en["대화 모델"] in en[notes[0]], en[notes[0]]
    # 저사양 — 목소리가 꺼진 채 실제로 적용하면 기억한 처리 장치만 조용히 CPU로(켜면 그래픽카드 메모리를 쓰지 않게)
    handler = tf[tf.index('"oma:apply-low-vram-preset"'):tf.index('"oma:apply-vram-restore"')]
    assert handler.index("currentTtsMode() === 1") < handler.index("currentTtsMode() === 0 && !e.detail.dryRun")
    quiet = handler[handler.index("currentTtsMode() === 0 && !e.detail.dryRun"):]
    quiet = quiet[:quiet.index("\n    }")]
    assert "selectDevice(2);" in quiet and "changed" not in quiet and "prev" not in quiet, "조용히 — 세지도 직전 값에 남기지도 않는다"
    assert "selectDevice(m);" in _fn_body(tf, "function setTtsMode(") and 'radios("tf-device")' in _fn_body(tf, "function selectDevice(")
    # 말 속도 슬라이더 — 화면 낭독기에 "1.00배"(영어 "1.00x")로(숫자만 읽히지 않게), 값이 바뀔 때마다 맞춘다
    sync = _fn_body(pv, "function syncSliderText(")
    assert 'setAttribute("aria-valuetext"' in sync and 't("배")' in sync and 'toFixed(2)' in sync
    assert _fn_body(pv, "export function init(").count("syncSliderText();") == 3, "슬라이더 input·숫자 칸 input·처음 한 번"
    assert "syncSliderText();" in _fn_body(pv, "export function applySpeed(")
    # 문구 — 짝이 맞는 영어(빠름/느림)·읽을 언어 이름표·'목소리를 켜 두어야'·그래픽카드 칸 이름표·목소리 그래픽카드 안내
    ref = _read("tabs/ttsfilter/ref_audio.js")
    assert 't("{0} 목소리 파일의 언어", label)' in ref and "말한 언어" not in ref
    # 읽기 전용 파일 칸의 풍선(5a 마무리) — 기본 목소리는 프로그램 안 파일이라 파일 이름만(내부 경로를 보이지 않는다), 직접 고른 파일은 전체 경로
    row = _fn_body(ref, "function setRefRow(")
    assert "pathEl.title = custom ? path : basename(path);" in row and "pathEl.title = path;" not in row
    assert "pathEl.title = picked;" in _fn_body(ref, "async function onRefBrowse("), "직접 고른 파일은 전체 경로 그대로"
    listen = _fn_body(pv, "export function listenHtml(")
    assert "서버가 켜져 있고 목소리를 켜 두어야 하며" in listen and "쓰는 중" not in listen
    assert 't("목소리를 켜 두고 처리 장치가 그래픽카드일 때만 고를 수 있습니다.")' in tf
    emotion = _fn_body(tf, "export function init(")
    emotion = emotion[emotion.index('id="tf-emotion-card"'):]
    assert '<legend>${t("감정 분석에 쓸 그래픽카드")}</legend>' in emotion
    assert en["그래픽카드 — 빠름"].endswith("- fast") and en["CPU — 느림, 그래픽카드 메모리 안 씀"].startswith("CPU - slow,")
    assert en["읽을 언어"] == "Voice language"
    # 낡은 주석·안 쓰는 도우미
    assert "(원샷)" not in ref and "[기본값]" not in ref and ".ui 기본 체크" not in tf
    assert "화면(TTS 탭" not in route and "저장하지 않은 TTS 탭 값" not in route
    assert not re.search(r"\boptionsHtml\b", _read("tabs/ttsfilter/util.js")), "아무도 가져가지 않는 도우미(langOptionsHtml이 대신한다)"


def test_listen_card_basic_and_advanced_details():
    """목소리·듣기 탭 음성 인식 구역(스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '듣기' 카드: 음성 인식 사용(예/아니오)·상태(홈과
    같은 낱말)·캐릭터 앱에서 말 거는 법(트레이 '마이크', 설정 '음성' 탭의 '내 목소리만 듣기' — 이름은 client_screens.js, 영어는 캐릭터 앱
    번역 표와 같은 말)·설치 안 된 정확한 모델을 고른 경고(음성 인식을 켜는 곳에 보여야 서버 시작 실패를 막는다). 고급 카드 '음성 인식
    세부': 모델 크기(기본 모델 약 1GB·정확한 모델 약 2.5GB)·[정확한 모델 받기](따로 있던 '1.7B 모델 다운로드' 카드를 합쳤다)·그래픽카드.
    [정확한 모델 받기]·상태 줄은 음성 인식을 끄면 잠기는 모델 목록(fieldset) 밖 자기 줄이다 — 꺼 둔 채로도 받을 수 있다(다운로드 탭에는 이
    항목이 없다). 옛 이름(음성인식·Qwen3-ASR 제목·GPU 선택·0.6B/1.7B 라벨)은 화면 문구에 없다(고급 카드의 모델 안내 한 줄만 기술 이름)."""
    asr = _read("tabs/asr.js")
    tpl = _fn_body(asr, "export function init(")
    assert "const screens = wordScreens(t);" in tpl[:tpl.index('id="asr-listen-card"')], "한 낱말 이름(트레이 '마이크')은 문맥을 단 번역(wordScreens)"
    listen = tpl[tpl.index('id="asr-listen-card"'):tpl.index('id="asr-detail-card"')]
    assert "data-level" not in listen[:listen.index(">")], "'듣기' 카드는 기본 화면"
    for needle in ('t("듣기")', 'id="asr-status"', 't("상태: {0}", "-")', 'settingAttrs("ASR_ENABLED")', 't("음성 인식 사용")',
                   'id="asr-model-note"', "screens.trayMic, t(CLIENT_SCREENS.voiceTab), t(CLIENT_SCREENS.onlyMyVoice)"):
        assert needle in listen, f"'듣기' 카드: {needle} 누락"
    detail = tpl[tpl.index('id="asr-detail-card"'):]
    assert detail.startswith('id="asr-detail-card" data-level="advanced">')
    for needle in ('t("음성 인식 세부")', 'settingAttrs("ASR_MODEL")', 't("모델 크기")', 'id="asr-dl-start"', 't("정확한 모델 받기")',
                   'id="asr-dl-status"', 'settingAttrs("ASR_GPU_INDEX")', "auxSlotsHtml()"):
        assert needle in detail, f"'음성 인식 세부' 카드: {needle} 누락"
    # 모델 목록(음성 인식을 끄면 잠긴다) 안에는 select와 안내만 — 받기 버튼·상태 줄은 그 밖 자기 줄(꺼 둔 채로도 받을 수 있게), 그래픽카드 칸 앞에
    model_group = detail[detail.index('id="asr-model-group"'):detail.index("</fieldset>")]
    assert 'id="asr-model"' in model_group and 'id="asr-dl-start"' not in model_group and 'id="asr-dl-status"' not in model_group, \
        "[정확한 모델 받기]·상태 줄이 잠기는 모델 목록 안에 있다"
    assert detail.index("</fieldset>") < detail.index('id="asr-dl-start"') < detail.index('id="asr-dl-status"') < detail.index('id="asr-gpu-group"')
    assert '<legend>${t("음성 인식에 쓸 그래픽카드")}</legend>' in detail, "그래픽카드 칸 이름표 — '목소리에 쓸 그래픽카드'와 짝"
    models = re.search(r"const MODELS = \[([\s\S]*?)\n\];", asr).group(1)
    assert re.findall(r'value: "([^"]+)", label: "([^"]+)"', models) == [("0.6b", "기본 모델 (약 1GB)"), ("1.7b", "정확한 모델 (약 2.5GB)")]
    sync = _fn_body(asr, "function syncModelAvailability(")
    assert "'고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요" in sync
    for text in _t_literals(asr):
        if text.startswith("기본 모델은 Qwen3-ASR"):
            continue                      # 고급 카드의 모델 안내 — 고급 화면은 기술 이름을 그대로 둔다
        for word in ("음성인식", "Qwen", "ASR", "GPU 선택", "1.7B", "0.6B"):
            assert word not in text, f"asr.js: 옛 이름 {word!r} — {text[:60]}"
    # 캐릭터 앱 화면 이름 — 영어도 캐릭터 앱 번역 표와 같은 말(이름이 어긋나면 사용자가 그 화면을 못 찾는다). 한 낱말 이름(마이크)은 번역
    # 표에서 다른 곳의 같은 낱말과 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 wordScreens(t)가 번역한다 — 번역 표 도구는 문맥을 리터럴 t() 호출에서만
    # 뽑고 // loc-key 상수에는 달 수 없어서다. 그래서 그 이름은 상수 목록에 없고, 표에는 (원문, 문맥) 키로 들어 있다. 캐릭터 앱 2026-10 탭 재구성
    # (덩어리 2 C2)으로 기타 → 일반, 음성 → 소리·마이크, 서버 → 서버 연결 — 새 두 이름은 겹치는 낱말이 아니라 문맥 없는 상수다. 칸 이름은 C4c에서
    # 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기(스펙 2026-10-16 character-app-ui §13)
    screens_src = _read("client_screens.js")
    # 대화 기록 창(옛 '로그')은 덩어리 2 C7에서 예고 표(NEXT_CLIENT_SCREENS)에서 이 표로 왔다 — 예고 표는 없다
    assert "NEXT_CLIENT_SCREENS" not in screens_src
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("Windows를 켜면 함께 켜기", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 주소", ""), ("서버 연결", ""), ("대화 기록", "")}       # 서버 주소·서버 연결 탭 — 기기 연결 탭(5b), 대화 기록 창 — 기억 탭(덩어리 2 C7)
    words = _fn_body(screens_src, "export function wordScreens(")
    assert 'trayMic: t("마이크", { ctx: "캐릭터 앱 화면" })' in words and "voiceTab" not in words and "serverTab" not in words
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        web_en = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    client_json = os.path.join(os.path.dirname(__file__), "..", "..", "..", "OpenMascotAI_Client", "Assets", "Resources",
                               "Localization", "en.json")
    with open(client_json, encoding="utf-8") as f:
        client_en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    for ko, ctx in sorted(screens):
        assert web_en.get((ko, ctx)) and web_en.get((ko, ctx)) == client_en.get(ko), f"'{ko}': 관리 패널 영어가 캐릭터 앱과 다르다"


def test_listen_card_review_followups():
    """5a Task 8 품질 검토 — ① [정확한 모델 받기]·상태 줄은 잠기는 모델 목록 밖이라 음성 인식이 꺼져 있어도 누를 수 있다(경고가 "받으세요"라 해 놓고
    못 누르는 막다른 상태 방지 — 바로 위 테스트가 자리를 본다) ② 받는 중·요청 중에는 disabled가 아니라 aria-disabled(+ 흐린 모양 — 5a 최종 검토부터
    공용 busy.js·.is-busy)라 방금 누른 키보드 사용자의 포커스가 남고 바쁜 동안의 누름은 무시한다 ③ 듣기 카드 상태 줄은 홈 부품 줄과 같은 쉬운 상태어 — 판정을 공용
    service_state.partState 한 곳에 두고 두 화면이 쓰며, 음성 인식을 저장에서 껐으면 서버가 꺼져 있어도 '사용 안 함'(저장된 값은 applyConfig로 받고
    저장에 성공하면 onSaved가 맞춘다) ④ 문구 — 영어 경고 "(if you turn it on like this, …)", 상태 줄 띄어쓰기 한 가지('상태: …'), 그래픽카드 칸 이름표."""
    asr = _read("tabs/asr.js")
    # ② 바쁨 = aria-disabled(5a 최종 검토부터 공용 busy.js setBusy — .is-busy). 요청 중에도 받는 중에도 disabled를 쓰지 않는다(진짜 disabled는
    # 이 OS에서 못 받는 항목뿐)
    busy = _fn_body(asr, "function setDownloadBusy(")
    assert 'import { setBusy } from "../busy.js";' in asr and 'setBusy(document.getElementById("asr-dl-start"), busy);' in busy and ".disabled" not in busy
    click = _fn_body(asr, "async function onDownloadStart(")
    assert click.index("if (downloadBusy) return;") < click.index("setDownloadBusy(true);"), "바쁜 동안의 누름은 무시"
    assert "setDownloadBusy(false);" in click and ".disabled" not in click, "실패하면 바쁨을 풀고, 스스로 disabled가 되지 않는다"
    shown = _fn_body(asr, "function applyDownloadState(")
    assert "button.disabled = Boolean(payload.disabled);" in shown and "setDownloadBusy(Boolean(payload.running));" in shown
    css = _read_css("style.css")
    assert ".is-busy { opacity: .45; cursor: progress; }" in css and "#asr-dl-start[aria-disabled" not in css, \
        "disabled처럼 흐리게(포커스는 그대로) — 버튼마다 따로 두던 규칙 대신 공용 .is-busy"
    rules = re.sub(r"/\*.*?\*/", "", css, flags=re.S)                  # 주석 속 말은 규칙이 아니다
    assert not re.search(r"(^|[\s,}])button\[aria-disabled", rules), "알림의 글자 버튼(notice.js)도 aria-disabled라 전체 규칙은 두지 않는다 — .is-busy에만"
    # ③ 상태 줄 — 홈과 같은 판정(공용 partState), 저장된 켜짐/꺼짐 추적
    state = _read("service_state.js")
    part = _fn_body(state, "export function partState(")
    for needle in ("opts.voiceOn === false", "opts.asrOn === false", 'plainState("disabled")',
                   '!(s && s.running) && st.key === "problem" ? plainState("stopped")'):
        assert needle in part, f"partState: {needle} 누락"
    card = _read("tabs/monitoring/status_card.js")
    assert "viewOf(partState(s, id, opts))" in _fn_body(card, "function partView("), "홈 부품 줄도 같은 함수"
    assert 'import { partState } from "../service_state.js";' in asr and "serviceState" not in asr, "표시등 낱말(serviceState)이 아니라 홈과 같은 말"
    assert "lastStatus = s || null;" in _fn_body(asr, "function applyServiceStatus(") and "renderStatusLine();" in _fn_body(asr, "function applyServiceStatus(")
    line = _fn_body(asr, "function renderStatusLine(")
    assert 'partState(lastStatus, "asr", { asrOn: savedAsrOn })' in line and 't("상태: {0}", word)' in line
    apply = _fn_body(asr, "export function applyConfig(")
    assert "savedAsrOn = truthy(data.ASR_ENABLED);" in apply and apply.rindex("renderStatusLine();") > apply.index("savedAsrOn = ")
    saved = _fn_body(asr, "export function onSaved(")
    # 저장된 켜짐/꺼짐은 보낸 폼의 값(7단계 최종 검토 — 저장하는 동안 바꾼 라디오는 저장값이 아니다)
    assert saved.index("!result || !result.ok") < saved.index("savedAsrOn = truthy((sent || collectConfig()).ASR_ENABLED);"), \
        "실패한 저장은 저장값을 바꾸지 않는다"
    assert "renderStatusLine();" in saved
    # ④ 문구 — 상태 줄 띄어쓰기는 한 가지('상태: …'), 영어 경고·그래픽카드 칸 이름표
    assert not [text for text in _t_literals(asr) if text.startswith("상태 :")], "'상태 :' 대신 '상태:'(다운로드 줄·서버 상태 줄과 같게)"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    warn = "정확한 음성 인식 모델이 아직 설치되지 않았습니다 — '고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요(이대로 켜면 서버가 시작되지 않습니다)"
    assert en[warn].endswith("(if you turn it on like this, the server won't start)"), en[warn]
    assert en["음성 인식에 쓸 그래픽카드"] == "Graphics card for speech recognition" and en["목소리에 쓸 그래픽카드"] == "Graphics card for the voice"


def test_busy_buttons_share_one_helper_and_keep_focus():
    """바쁜 버튼 공용 도우미(5a 최종 검토) — js/busy.js setBusy(btn, on)·isBusy(btn). 바쁨은 aria-disabled="true" + .is-busy이고 disabled는
    건드리지 않는다(방금 누른 버튼이 disabled가 되면 키보드 사용자의 포커스가 body로 떨어진다). 모양은 style.css의 .is-busy 한 규칙(흐리게 .45 ·
    '일하는 중' 커서)이고, 올리고 누를 때의 공통 반응 규칙은 .is-busy를 뺀다(강조·위험 버튼도 제 색 그대로), 포커스 테두리 규칙은 그대로다.
    버튼마다 두던 [aria-disabled] 규칙은 없고 button[aria-disabled] 전체 규칙도 없다 — 알림의 글자 버튼(notice.js)은 aria-disabled를 다른 뜻(누를
    곳이 아님)으로 쓰고 이 도우미를 쓰지 않는다. [미리 듣기]·[정확한 모델 받기]·[연결 확인]이 이 도우미를 쓰고, 바쁜 동안의 누름은 무시한다."""
    busy = _read("busy.js")
    assert "import " not in busy, "busy.js는 아무것도 import하지 않는다"
    set_busy = _fn_body(busy, "export function setBusy(")
    for needle in ("if (!btn) return;", 'btn.classList.toggle("is-busy", Boolean(on));', 'if (on) btn.setAttribute("aria-disabled", "true");',
                   'else btn.removeAttribute("aria-disabled");'):
        assert needle in set_busy, f"setBusy: {needle} 누락"
    assert ".disabled" not in busy and 'setAttribute("disabled"' not in busy, "바쁨은 disabled가 아니다"
    assert 'return Boolean(btn) && btn.classList.contains("is-busy");' in _fn_body(busy, "export function isBusy(")
    # 부르는 곳 — 모두 도우미로(손으로 aria-disabled를 다는 곳이 남지 않게), 바쁜 동안의 누름은 무시. 대화 모델 탭의 합친 모델 줄·[모델 폴더
    # 열기]도(6단계 Task 3·4 검토 — disabled면 포커스가 body로 떨어져 숨는 버튼의 짝 버튼으로 옮길 것이 없었다). 진단 묶음 [진단 묶음 저장]·
    # 미리보기 창 [저장]도(6단계 마무리 — disabled면 창이 body를 연 자리로 기억했고, [저장] 실패 뒤 포커스가 창 밖 body에 남았다)
    callers = {"tabs/ttsfilter/preview.js": ("../../busy.js", "if (requesting || playing) return;"),
               "tabs/asr.js": ("../busy.js", "if (downloadBusy) return;"),
               "tabs/llm/api_view.js": ("../../busy.js", "if (isBusy(btn)) return;"),
               "tabs/llm/model_select.js": ("../../busy.js", "if (isBusy(btn)) return;"),
               "tabs/monitoring/diag_bundle.js": ("../../busy.js", "if (isBusy(button)) return;")}
    for rel, (path, ignore) in callers.items():
        src = _read(rel)
        assert re.search(r'^import \{[^}]*\bsetBusy\b[^}]*\} from "%s";' % re.escape(path), src, re.M), f"{rel}: busy.js를 import하지 않는다"
        code = re.sub(r"//[^\n]*|/\*[\s\S]*?\*/", "", src)
        assert "aria-disabled" not in code, f"{rel}: aria-disabled를 손으로 단다 — setBusy로"
        assert ignore in code, f"{rel}: 바쁜 동안의 누름을 무시하는 검사 누락"
    # notice.js는 다른 뜻의 aria-disabled(누를 곳이 아닌 글) — 도우미도 .is-busy도 쓰지 않는다
    notice = _read("notice.js")
    assert 'p.text.setAttribute("aria-disabled", "true");' in notice and "is-busy" not in notice and "busy.js" not in notice
    # 모양 — .is-busy 한 규칙(흐리게·커서, 테두리·누름 막기 없음), 공통 반응 규칙은 .is-busy를 빼고, 포커스 테두리는 바쁜 버튼에도 그대로
    css = _read_css("style.css")
    rules = re.sub(r"/\*.*?\*/", "", css, flags=re.S)
    own = re.findall(r"^\.is-busy\b[^{]*\{([^}]*)\}", rules, re.M)
    assert own == [" opacity: .45; cursor: progress; "], f".is-busy 자체를 꾸미는 규칙은 하나 — {own}"
    for sel in ("button:hover", "button:active", "button.accent:hover", "button.danger:hover"):
        assert f"{sel}:not(:disabled, .is-busy, .is-blocked) {{" in rules, f"{sel}: 바쁜·막힌 버튼은 올리고 눌러도 반응하지 않는다"
    assert not re.search(r"(^|[\s,}])button:(hover|active):not\(:disabled\)", rules), "바쁜 버튼을 빼지 않은 반응 규칙이 남았다"
    assert "[aria-disabled" not in rules, "버튼마다 두던 aria-disabled 모양 규칙 대신 .is-busy"
    focus = re.search(r"^button:focus-visible,[^{]*\{([^}]*)\}", rules, re.M)
    assert focus and "outline: 2px solid var(--accent)" in focus.group(1), "포커스 테두리 규칙은 바쁜 버튼도 빼지 않는다"


# 칸이 없는 고급 키 — 데이터 탭의 표에서만 고친다(받는 주소·포트, 리얼톡 조정값, 음성 인식 포트 — levels.js 주석과 같다)
_NO_FIELD_ADVANCED = {"LLAMA_HOST", "LLAMA_PORT", "TTS_HOST", "TTS_PORT", "AUDIO_SERVER_PORT", "MAIN_SERVER_PORT",
                      "OBSERVE_HASH_THRESHOLD", "OBSERVE_TEMPERATURE", "OBSERVE_SPEAK_COOLDOWN_SEC", "OBSERVE_SPEAK_MAX_PER_HOUR",
                      "OBSERVE_DYNAMIC_PASS_COUNT", "OBSERVE_DYNAMIC_COOLDOWN_SEC", "ASR_PORT"}


def test_hidden_values_notice_names_every_advanced_field():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7, 1단계 후속 '드리프트 테스트') — js/hidden_values.js. '고급 설정 보기'가
    꺼져 있을 때 탭 구역 안 고급 칸(data-setting이 data-level="advanced" 안에 있는 칸 — 지금 화면이 아닌 [hidden] 안은 빼고)의 저장값이
    서버 기본값(GET /api/config defaults)과 다르면 구역 맨 아래 한 줄 "고급 설정에서 바꾼 값이 N개 있습니다 (이름…)" + [보기](goto.js
    goTab — '고급 설정 보기'를 켜고 첫 칸으로). 비교는 서버 저장 판정(_same_setting)과 같은 규칙, 그래픽카드 구성 키(defaults_ignore)는
    빼고, 캐시 양자화 빈 값은 f16과 같다. 칸이 있는 고급 키는 모두 쉬운 이름이 있고(NOTICE_NAMES), 칸이 없는 고급 키는 데이터 표에서만
    고치는 값뿐이다. 5a 마무리: 이름 없는 키는 세지 않고, 늦게 온 GET /api/config 응답은 버리고, [보기]는 알림 글을 설명으로 가리키고,
    긴 글에도 [보기]가 글 옆에 남는다."""
    from Core.manager import config_service
    hv = _read("hidden_values.js")
    for needle in ("export function remember(", "export function install(", "export async function refresh(",
                   "export function sameSetting(", "export function changedKeys(", """el.closest('[data-level="advanced"]')""",
                   'el.closest("[hidden]")', "isAdvanced() ? [] : changedKeys(section)", "goTab(tab, keys[0])",
                   't("고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})"', 't("보기")',
                   '["oma:view-changed", "oma:provider-mode-view", "oma:levels-changed"]'):
        assert needle in hv, f"hidden_values.js: {needle} 누락"
    same = _fn_body(hv, "export function sameSetting(")
    assert 'typeof a === "boolean" || typeof b === "boolean"' in same and "Math.abs(na - nb) <= 1e-9" in same, "서버 _same_setting과 같은 규칙"
    assert "CACHE_QUANT: (v) =>" in hv and config_service.setting_defaults()["CACHE_QUANT"] in ("", "f16"), "캐시 양자화 빈 값 = f16"
    differs = _fn_body(hv, "function differs(")
    assert "ignore.has(key)" in differs and 'levelOf(key) !== "advanced"' in differs
    # 5a 마무리 — 이름(NOTICE_NAMES)이 없는 키는 세지 않는다(defaults_ignore가 비어 와도 GPU_INDEX 같은 원래 키 이름이 기본 화면에 나오지 않게),
    # 그래서 글에는 이름만 쓴다(키 이름으로 물러서지 않는다)
    assert "!has(NOTICE_NAMES)" in differs
    render = _fn_body(hv, "function render(")
    assert "keys.map((k) => t(NOTICE_NAMES[k]))" in render and "|| k" not in render
    # [보기]는 알림 글을 설명으로 가리킨다(화면 낭독기가 버튼과 함께 읽는다) — 글 칸 id는 탭마다 하나
    assert "text.id = `hidden-values-${tab}`;" in render and 'show.setAttribute("aria-describedby", text.id);' in render
    # 늦게 온 앞 GET /api/config 응답은 버린다 — 요청 번호를 요청 전에 올리고, 응답을 받은 뒤 비교한 다음에만 기억·그리기
    refresh = _fn_body(hv, "export async function refresh(")
    assert "let refreshSeq = 0;" in hv
    assert (refresh.index("const seq = ++refreshSeq;") < refresh.index('await api.get("/api/config")')
            < refresh.index("if (seq !== refreshSeq) return;") < refresh.index("remember(cfg);") < refresh.index("render();"))
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert 'import * as hiddenValues from "./hidden_values.js";' in main
    assert (boot.index("hiddenValues.remember(cfg);") < boot.index("mod.init(state)") < boot.index("hiddenValues.install();")
            < boot.index("connect();")), "설정을 읽으면 기억하고, 탭을 그린 뒤 그린다"
    save = _fn_body(main, "async function applyConfig(")
    assert save.index("dirty.rebase(snap);") < save.index("hiddenValues.refresh();"), "저장이 끝난 뒤 다시 읽는다"
    css = _read_css("style.css")
    assert ".hidden-values" in css
    assert ".hidden-values > span { flex: 1 1 0; min-width: 0; }" in css, "글이 길어도 [보기]가 아래 줄로 밀리지 않고 글 옆에"
    # 드리프트: 칸이 있는 고급 키 = 표시(settingAttrs)된 고급 키, 그 밖의 고급 키는 데이터 표에서만 — 비교하는 키는 모두 이름이 있다
    table = _levels_table()
    advanced = {k for k, v in table.items() if v == "advanced"}
    marked = {k for groups in _setting_marks().values() for keys in groups for k in keys if table.get(k) == "advanced"}
    assert advanced == marked | _NO_FIELD_ADVANCED and not (marked & _NO_FIELD_ADVANCED), \
        f"고급 키 분류 — 칸도 표시도 없음: {sorted(advanced - marked - _NO_FIELD_ADVANCED)}, 칸이 생긴 키: {sorted(marked & _NO_FIELD_ADVANCED)}"
    block = re.search(r"export const NOTICE_NAMES = \{([\s\S]*?)\n\};", hv).group(1)
    names = dict(re.findall(r'^\s*([A-Z][A-Z0-9_]*): "([^"]+)", // loc-key', block, re.M))
    compared = marked - set(config_service.DEFAULTS_IGNORE)
    assert set(names) == compared, f"알림 이름 — 빠짐: {sorted(compared - set(names))}, 칸 없는 이름: {sorted(set(names) - compared)}"
    # 이름 다듬기(5a Task 9 품질 검토) — 컨텍스트 크기는 두 화면 모두 '대화 길이'(외부 서비스 쪽은 접두어 — '기억' 탭과 헷갈리던 '대화 기억 길이'가
    # 아니다), SWA는 하는 일로. 5a 최종 검토: 캐시 양자화도 '기억' 대신 '캐시'(사용자를 대신해 정함) — 알림 이름에는 '기억'을 쓰지 않는다
    assert names["CONTEXT"] == "대화 길이" and names["API_CONTEXT_TOKENS"] == "외부 서비스 대화 길이", names
    assert names["SWA_FULL"] == "답 시작 지연 줄이기", names["SWA_FULL"]
    assert names["CACHE_QUANT"] == "대화 캐시 압축" and not [n for n in names.values() if "기억" in n], names
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["답 시작 지연 줄이기"] == "Shorter wait before replies" and en["감정 분석 처리 장치"] == "Emotion analysis device"
    assert en["대화 길이"] == "Chat length" and en["외부 서비스 대화 길이"].endswith("chat length")
    assert en["대화 캐시 압축"] == "Chat cache compression" and not [n for n in names.values() if "memory" in en[n].lower()]


# ── 탭별 기본 화면 5b(다운로드·기기 연결 — 스펙 2026-10-13 control-panel-ui §4-3·§4-4) ─────────────────────────────
def test_downloads_tab_plain_rows_subtabs_and_focus():
    """다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3) — 하위 탭 셋 "필수 파일 · 대화 모델 · 캐릭터 말투(LoRA)"(세그먼트 버튼,
    aria-pressed). 필수 파일 줄 이름은 홈과 같은 쉬운 이름(essentials.js), 줄마다 하는 일 한 줄(catalog.js ROLES), 원래 이름(llama.cpp·
    GptSoVits·FFmpeg…·"(QAT)")은 '▸ 자세히'에만(catalog.js ORIGINAL_NAMES — 키 대조는 tests/manager/test_registry.py). 대화 모델 줄 이름은
    "(QAT)" 없이 + 필요한 그래픽카드 메모리(설명서 표). 버튼 짝([받기]↔[취소])은 포커스를 든 쪽이 숨으면 짝으로 옮기고, 요청 중인 버튼은
    공용 js/busy.js로 바쁨(aria-disabled — 포커스 유지). 줄은 알림 영역이 아니다(받는 중에는 0.5초마다 바뀐다).
    5b 마무리: 두 버튼은 줄 이름을 설명으로 가리키고(aria-describedby — 같은 [받기]가 줄마다 있다), [전부 받기]는 필수 파일 줄이 하나라도
    받는 중인 동안에도 바쁨(일괄 받기가 도는 동안 다시 눌러 같은 일을 겹쳐 시키지 않게)."""
    from Core.manager.registry import QWEN38_KEYS, build_essential_registry
    lib = _read("tabs/library.js")
    for needle in ('id="lib-subtab-essential" class="active" aria-pressed="true"', 'class="seg" id="lib-subtabs" role="group"',
                   'btn.setAttribute("aria-pressed", String(active))', "t(ESSENTIAL_NAMES[key])", "roleText(key)",
                   't("필요한 그래픽카드 메모리: {0}", t(m.need))', 't("전부 받기")', 'from "./library/rows.js"',
                   'from "./library/catalog.js"', 'from "../essentials.js"', 'import { isBusy, setBusy } from "../busy.js";',
                   "if (isBusy(start) || start.disabled) return;", "setBusy(start, true)", "if (isBusy(cancel)) return;",
                   "setBusy(cancel, true)"):
        assert needle in lib, f"library.js: {needle} 누락"
    assert ".disabled = true" not in lib and "function setBusy(" not in lib, "바쁨은 공용 js/busy.js — disabled가 아니다(포커스가 body로 떨어지지 않게)"
    every = _fn_body(lib, "async function onDownloadAll(")
    assert "if (isBusy(btn)) return;" in every and every.count("paintDownloadAll();") == 2
    assert every.index("allRequesting = true;") < every.index("await api.post") < every.index("allRequesting = false;")
    assert "setBusy(btn, allRequesting || ESSENTIAL_KEYS.some((key) => (rowState.get(key) || {}).running));" in \
        _fn_body(lib, "function paintDownloadAll(")
    assert "ESSENTIAL_KEYS.includes(payload.key)) paintDownloadAll();" in _fn_body(lib, "function onDownloadProgress(")
    for old in ('"전부 다운로드"', "진행률:", "남은시간", "LLM 탭", "ROW_TITLES", "humanTime"):
        assert old not in lib, f"library.js에 옛 문구·이름 {old!r}"
    rows = _read("tabs/library/rows.js")
    row = _fn_body(rows, "export function paintRow(")
    assert "if (running && hadStart) cancel.focus();" in row and "else if (!running && hadCancel) start.focus();" in row
    assert "lastDetail.get(key) !== sig" in row and "fillMore(`lib-more-${key}`, lines, raw)" in row
    html = _fn_body(rows, "export function rowHtml(")
    assert "moreHtml(`lib-more-${key}`)" in html
    assert '<button type="button" id="lib-start-${key}" aria-describedby="lib-title-${key}">' in html
    assert '<button type="button" id="lib-cancel-${key}" aria-describedby="lib-title-${key}" hidden>' in html
    assert "aria-live" not in rows and 'role="status"' not in rows, "받는 중에는 0.5초마다 바뀐다 — 알림 영역에 두지 않는다"
    assert "el.textContent !== text" in _fn_body(rows, "function setText(")
    cat = _read("tabs/library/catalog.js")
    block = cat[cat.index("export const ROLES = {"):]
    roles = dict(re.findall(r'^\s*([A-Za-z]+): "([^"]+)", // loc-key', block[:block.index("\n};")], re.M))
    assert list(roles) == [i.key for i in build_essential_registry(system="Windows")], "하는 일 한 줄은 필수 파일마다(등록부 순서)"
    models = re.findall(r'\{ key: "([A-Za-z0-9_]+)", name: "([^"]+)", need: "([^"]+)"', cat)
    assert [m[0] for m in models] == list(QWEN38_KEYS), "대화 모델 줄은 등록부와 같은 키·순서"
    for word in ("llama.cpp", "GptSoVits", "GPT-SoVITS", "FFmpeg", "Vulkan", "CUDA", "QAT", "ONNX", "GGUF", "UD-Q"):
        assert not any(word in text for text in list(roles.values()) + [m[1] for m in models]), f"줄 이름·하는 일에 {word}"
    # 'Qwen'은 대화 모델 이름(고유명사 — 줄 이름에 쓴다)이지만, 필수 파일 줄의 하는 일에는 음성 인식 원래 이름(Qwen3-ASR)을 쓰지 않는다
    assert not any("Qwen" in text for text in roles.values()), "하는 일에 Qwen"
    assert 'from "' not in cat, "catalog.js는 아무것도 import하지 않는다"


def test_downloads_tab_engine_update_pc_memory_and_hints():
    """다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3) — 대화 엔진 줄의 '새 버전 있음 [업데이트]'는 서버 /api/state.llama_update(기동 점검이
    찾은 최신 빌드와 설치 빌드를 비교 — 로그 경고 줄 대신이고 로그 줄은 고급에 그대로)를 따르고, 점검이 아직이면(checked false) 이 탭을 열 때
    다시 읽는다(20초에 한 번까지, 늦게 온 옛 응답은 버린다). 대화 모델 하위 탭 맨 위에 이 컴퓨터의 그래픽카드 메모리(카드 이름은 data-user-text,
    목록 구성이 같으면 다시 그리지 않는다), 받을 수 있는 모델·말투가 아직 없으면 길 안내(막다른 글 금지). 캐릭터 말투 안내는 "받은 대화 모델과
    같은 크기의 것을 받으세요"(예전 "LLM 탭의 LoRA 드롭다운" 안내를 바꿨다).
    5b 마무리: 막 받기를 마친 엔진 줄(done)은 다시 읽기 답이 오기 전의 옛 '새 버전 있음'을 보이지 않고(rows.js — "완료" 옆 [업데이트]·그쪽으로
    가는 포커스 없음), 이미 있던 설치본이 새 빌드로 바뀌면 그 줄에 다시 시작 안내. 부팅 때 읽은 것은 20초 간격에 세지 않고, 탭이 그대로 보이면
    10초 뒤 한 번 더, 다시 읽기가 실패하면 간격을 되돌려 다음에 탭을 열 때 다시 읽는다. 리눅스의 NVIDIA 줄 안내는 'Windows 전용'. 그래픽카드
    메모리 줄은 합계를 내장 그래픽 앞에(내장은 합계에 들지 않는다), 조회 한두 번 실패에는 마지막 정상 목록을 둔다."""
    lib = _read("tabs/library.js")
    eng = _fn_body(lib, "function engineExtras(")
    assert "state.llama_update" in eng and "update: Boolean(cuda ? upd.cuda : upd.vulkan)" in eng
    assert 't("가장 새 빌드: {0}", upd.latest)' in eng
    assert 'restartNote.has(key) && done ? t("서버가 켜져 있으면 다시 시작해야 새 버전을 씁니다")' in eng
    assert "const update = installed && !running && !failed && !p.done && Boolean(opts.update);" in \
        _fn_body(_read("tabs/library/rows.js"), "export function paintRow(")
    off = _fn_body(lib, "function cudaOffHint(")
    assert 'state.platform !== "Windows"' in off and 't("Windows에서만 받을 수 있습니다' in off
    assert 't("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다")' in off
    shown = lib[lib.index('window.addEventListener("oma:tab-shown"'):]
    shown = shown[:shown.index("});")]
    assert 'e.detail.tab === "library"' in shown and "onTabShown()" in shown
    tab = _fn_body(lib, "function onTabShown(")
    for needle in ("if (!needsReread()) return;", "Date.now() - stateReadAt > STATE_RETRY_MS", "STATE_RECHECK_MS",
                   "needsReread() && libraryShown() && !document.hidden"):
        assert needle in tab, f"탭을 열 때 다시 읽기: {needle} 누락"
    assert "return !checked || stateStale;" in _fn_body(lib, "function needsReread(")
    assert "stateReadAt = Date.now()" not in _fn_body(lib, "export function init("), "부팅 때 읽은 것은 20초 간격에 세지 않는다"
    ref = _fn_body(lib, "async function refreshState(")
    assert "seq !== stateSeq" in ref and "stateReadAt = Date.now()" in ref
    fail = ref[ref.index("} catch (err) {"):ref.index("return;")]
    assert "stateReadAt = 0;" in fail and "stateStale = true;" in fail, "실패하면 다음에 탭을 열 때 다시 읽는다"
    assert "before && after && before !== after) restartNote.add(key);" in ref
    pc = _fn_body(lib, "function renderPcMemory(")
    for needle in ("listSignature(list)", "if (sig === pcSig) return;", "name.dataset.userText", 't("합계 {0}"',
                   't("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요")', 't("(내장)")',
                   "if (pcFails && pcFails < PC_FAIL_TICKS && pcListed) return;"):
        assert needle in pc, f"renderPcMemory: {needle} 누락"
    assert pc.index("dedicated.forEach(card);") < pc.index('t("합계 {0}"') < pc.index("list.filter((g) => g.integrated).forEach(card);"), \
        "합계는 내장 그래픽 앞"
    assert 'on("gpu", renderPcMemory)' in lib and "renderPcMemory(state.gpu)" in lib
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["합계 {0}"] == "Total {0}" and en["이 컴퓨터에서는 받지 않습니다"] == "Not needed on this computer"
    for needle in ('id="lib-model-none" hidden', 'id="lib-lora-none" hidden', 'pageUrl("llm", language())', 't("방법 보기 ↗")',
                   't("캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요'):
        assert needle in lib, f"library.js: {needle} 누락"
    hints = _fn_body(lib, "function paintHints(")
    assert ".available === false" in hints and "none(QWEN_KEYS)" in hints
    assert "if (before.available !== payload.available) paintHints();" in _fn_body(lib, "function onDownloadProgress(")
    assert "LoRA 드롭다운" not in lib and "LLM 탭" not in lib


def test_downloads_tab_resyncs_rows_when_the_socket_opens():
    """다운로드 줄 다시 맞추기(5b Task 2 품질 검토) — ws가 열릴 때마다 ws.js가 로컬 "open"을 쏘고(처음 연결 포함, 재연결이면 "reconnect" 다음),
    다운로드 탭은 /api/state를 다시 읽어 줄을 맞춘다. 끊긴 동안이나 부팅 때 /api/state를 읽은 뒤 연결되기까지의 틈에 놓친 진행 메시지가 있을 수
    있다 — 첫 연결은 그 틈에 받는 중이던 줄이 있을 때만(끝났다는 메시지를 놓쳤을 수 있다), 재연결은 늘. 요청을 보낸 뒤 진행 메시지를 받은 줄은
    그 메시지가 더 새것이라 서버 스냅샷으로 덮지 않는다(줄마다 받은 순번)."""
    ws = _read("ws.js")
    assert 'const OPEN = "open";' in ws
    opened = ws[ws.index("ws.onopen = () => {"):]
    opened = opened[:opened.index("};")]
    assert opened.index("emit(RECONNECT)") < opened.index("emit(OPEN);"), "재연결이면 reconnect 다음에 open"
    lib = _read("tabs/library.js")
    assert 'on("open", onSocketOpen);' in _fn_body(lib, "export function init(")
    sock = _fn_body(lib, "function onSocketOpen(")
    assert "if (first && !allRowKeys().some((key) => (rowState.get(key) || {}).running)) return;" in sock and "refreshState();" in sock
    assert "rowSeen.set(payload.key, ++progressSeq);" in _fn_body(lib, "function onDownloadProgress(")
    ref = _fn_body(lib, "async function refreshState(")
    assert ref.index("const since = progressSeq;") < ref.index('await api.get("/api/state")')
    assert "(rowSeen.get(key) || 0) <= since) rowState.set(key, p);" in ref
    assert ref.index("rowState.set(key, p)") < ref.index("paintHints();") < ref.index("paintDownloadAll();")


def test_devices_remote_card_addresses_and_access_code():
    """기기 연결 탭 '다른 기기에서 접속' 카드(스펙 2026-10-13 control-panel-ui §4-4·§8) — 접속 허용(설정 적용·다시 시작 안내) · "캐릭터 앱에 넣을
    주소"(GET /api/config LAN_ADDRESSES — 주소마다 어댑터 이름(data-user-text)과 [복사], 둘 이상이면 primary에 '보통 이것'과 VPN 안내, 받을 주소를
    특정 주소로 정해 두었으면 그 주소만, 저장된 설정이 이 컴퓨터만이면 할 일 한 줄, 주소를 못 찾으면 할 일) · 접속 코드(예전 '접속 토큰' — 꺼져
    있는데 접속 허용(폼)이 켜져 있으면 "같은 네트워크의 다른 기기와 프로그램 누구나 … 접속할 수 있습니다" 경고(무엇이 열리는지와 할 일까지), 요청 중인 버튼은 aria-disabled, 누른 버튼이 숨으면 짝으로
    포커스) · 방화벽 여는 방법 ↗. 두 바인드 주소 칸은 고급 '받을 주소' 카드(0.0.0.0 안내). 캐릭터 앱 화면 이름은 client_screens.js.
    5b 마무리: 적용 전에 허용을 켜면 두 줄이 같은 때(적용 뒤)를 말하고(예전 "지금은 이 컴퓨터만" + "누구나 접속"이 같이 떴다), 코드 경고는 저장된
    허용 또는 토글로(서버가 아직 받는 동안 사라지지 않게) — 늘 있는 알림 영역(role=status) 안. 새 코드 상자는 role=group·이름, [복사]는 안내를
    설명으로, 대체 복사 경로는 공용 clipboard.js(성공이면 포커스를 [복사]로, 실패일 때만 칸 선택). 정해 둔 받을 주소는 배지 대신 안내 한 줄
    ("'고급 설정 보기'를 켜고 '받을 주소' 카드" — 고급을 켜 두었으면 "아래 …"), 그 주소가 이 컴퓨터에 없으면 경고. 두 코드 버튼은 요청 중 서로 잠근다."""
    remote = _read("tabs/devices/remote.js")
    card = _fn_body(remote, "export function cardHtml(")
    card = card[:card.index("\n/**")]                                         # 다음 함수(hostsCardHtml)의 머리 주석은 뺀다
    for needle in ('settingAttrs("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")', 't("캐릭터 앱에 넣을 주소")', 'id="dev-addresses"',
                   'id="dev-vpn-hint" class="card-note" hidden', 'id="dev-address-off" class="card-note" hidden></div>',
                   'id="dev-address-fixed" class="card-note" hidden></div>', 't("접속 코드")',
                   '<div id="dev-code-warn-live" role="status"><div id="dev-code-warn" class="card-note card-warn" hidden></div></div>',
                   'id="mon-token-reveal" class="token-reveal" role="group" aria-label="${t("새 접속 코드")}" hidden',
                   'id="mon-token-copy" class="accent" aria-describedby="mon-token-reveal-note"',
                   "t(CLIENT_SCREENS.serverIp)", "t(CLIENT_SCREENS.serverTab)", 'docUrl("firewall", language())'):
        assert needle in card, f"remote.js cardHtml: {needle} 누락"
    for old in ("토큰", "클라이언트", "0.0.0.0", "메인 서버", 'id="mon-main-host"'):
        assert old not in card, f"기본 카드에 {old!r} — 고급 '받을 주소' 카드나 쉬운 말로"
    hosts = _fn_body(remote, "export function hostsCardHtml(")
    assert 'id="dev-hosts-card" data-level="advanced"' in hosts and "settingAttrs(f.key)" in hosts and 't("받을 주소")' in hosts
    assert "0.0.0.0" in hosts, "고급 카드는 0.0.0.0 안내를 그대로"
    addr = _fn_body(remote, "function renderAddresses(")
    for needle in ("if (sig !== addressSig)", "addr.dataset.userText", "iface.dataset.userText", 't("보통 이것")',
                   "if (a.primary && list.length > 1) {", '"dev-vpn-hint").hidden = list.length < 2', "savedAllow !== false",
                   't("이 컴퓨터의 네트워크 주소를 찾지 못했습니다', "lanKnown && !found && isPrivateIPv4(fixed)", "isAdvanced()",
                   "t(\"받을 주소를 이 주소로 정해 두었습니다 — 바꾸려면 '고급 설정 보기'를 켜고 '받을 주소' 카드에서 고치세요\")",
                   "t(\"받을 주소를 이 주소로 정해 두었습니다 — 바꾸려면 아래 '받을 주소' 카드에서 고치세요\")",
                   "t(\"정해 둔 받을 주소를 이 컴퓨터에서 찾지 못했습니다 — 네트워크가 바뀌었으면 '고급 설정 보기'를 켜고",
                   't("[설정 적용]을 누르면 다른 기기에서 위 주소로 접속할 수 있습니다")',
                   't("지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요")'):
        assert needle in addr, f"renderAddresses: {needle} 누락"
    assert 't("받을 주소로 정해 둠")' not in remote, "고급 전용 칸을 가리키는 배지 대신 바꾸는 곳을 말하는 안내 줄"
    assert 'window.addEventListener("oma:view-changed", () => renderAddresses());' in _fn_body(remote, "export function init(")
    assert 'import { isAdvanced } from "../../view.js";' in remote
    priv = _fn_body(remote, "function isPrivateIPv4(")
    assert "p[0] === 10" in priv and "p[1] >= 16 && p[1] <= 31" in priv and "p[1] === 168" in priv, "서버 lan_addresses와 같은 사설 범위"
    copy = _fn_body(remote, "async function copyAddress(")
    assert "copyText(address)" in copy and "button.focus()" in copy and "if (isBusy(button)) return;" in copy
    assert 'import { isBusy, setBusy } from "../../busy.js";' in remote and "function setBusy(" not in remote, "바쁨은 공용 js/busy.js"
    tok = _fn_body(remote, "function renderToken(")
    assert "setText(warn, codeWarning());" in tok and "warn.hidden = !warn.textContent;" in tok
    assert "if (hadOff && off.hidden) create.focus();" in tok
    warn = _fn_body(remote, "function codeWarning(")
    # 경고는 무엇이 열리는지(대화 기록을 읽고 지우기·서버 다시 시작)와 할 일(이 카드의 [만들기])까지 — 예전 한 줄은 "누구나 접속할 수
    # 있습니다"뿐이었다(2026-11-17 점검 S-3)
    for needle in ("if (tokenSet) return \"\";", "const saved = savedAllow === null ? toggle : savedAllow;",
                   't("접속 코드가 없어 같은 네트워크의 다른 기기와 프로그램 누구나 서버에 접속할 수 있습니다 — 대화 기록을 읽고 지우거나 서버를 '
                   '다시 시작할 수도 있습니다. [만들기]를 눌러 접속 코드를 켜 두세요")',
                   't("지금은 접속 코드 없이 같은 네트워크의 다른 기기와 프로그램 누구나 접속할 수 있습니다(대화 기록을 읽고 지우거나 서버를 다시 '
                   '시작할 수도 있습니다) — [설정 적용]을 누르면 이 컴퓨터만 접속합니다")',
                   't("[설정 적용]을 누르면 같은 네트워크의 다른 기기와 프로그램 누구나 접속할 수 있게 됩니다(대화 기록을 읽고 지우거나 서버를 다시 '
                   '시작할 수도 있습니다) — [만들기]로 접속 코드를 먼저 켜 두세요")'):
        assert needle in warn, f"codeWarning: {needle} 누락"
    assert warn.count("대화 기록을 읽고 지우거나 서버를 다시 시작할 수도 있습니다") == 3, "세 경고 모두 열리는 범위를 말한다"
    assert 'create.textContent = tokenSet ? t("새로 만들기") : t("만들기");' in tok, "경고가 가리키는 [만들기]는 코드가 없을 때의 그 버튼 이름"
    toggle = _fn_body(remote, "function onToggle(")
    assert "renderToken();" in toggle and "renderAddresses();" in toggle
    assert "renderToken();" in _fn_body(remote, "export function onSaved("), "저장 뒤에는 '지금'의 일로"
    assert 'setBusy(document.getElementById(id), on)' in _fn_body(remote, "function lockCodeButtons(")
    for fn in ("async function createToken(", "async function turnTokenOff("):
        body = _fn_body(remote, fn)
        assert "if (isBusy(button)) return;" in body and "lockCodeButtons(true);" in body and "lockCodeButtons(false);" in body, fn
        assert ".disabled = " not in body and "setBusy(button" not in body, fn
    assert "savedAllow === true ||" in _fn_body(remote, "function tokenOffDialog(")      # 창 글(계획 6 — 패널 안 창)
    tc = _fn_body(remote, "async function copyToken(")
    assert "await copyText(input.value);" in tc and "execCommand" not in tc
    assert tc.index("} catch (_) {") < tc.index("input.select();"), "칸 선택은 복사에 실패했을 때만"
    assert 'document.getElementById("mon-token-create").focus()' in _fn_body(remote, "function closeReveal(")
    for text in _t_literals(remote):
        assert "토큰" not in text, f"접속 코드(용어 사전) — {text[:50]}"
    apply = _fn_body(remote, "export function applyConfig(")
    assert "data.LAN_ADDRESSES" in apply and "renderAddresses();" in apply and "savedAllow = data.ALLOW_REMOTE" in apply
    assert "lanKnown = true;" in apply
    dev = _read("tabs/devices.js")
    assert dev.index("remote.cardHtml()") < dev.index("remote.hostsCardHtml()") < dev.index('id="dev-clients-card"')
    clip = _read("clipboard.js")
    body = _fn_body(clip, "export async function copyText(")
    assert "const before = document.activeElement;" in body and "before.focus(" in body, "대체 경로 뒤 포커스를 누른 버튼으로"
    assert "새 접속 코드 [복사]" in clip, "clipboard.js 머리 주석의 부르는 곳"
    assert "LAN_ADDRESSES" not in _read("tabs/monitoring/diag_copy.js"), "주소·어댑터 이름은 진단 정보 복사에 싣지 않는다"
    css = _read_css("style.css")
    assert ".dev-usual" in css and "#mon-token-create[aria-disabled" not in css, "바쁜 모양은 공용 .is-busy(버튼마다 규칙을 두지 않는다)"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["보통 이것"] == "Usually this one", "영어 배지는 대문자로 시작"


def test_devices_connected_list_states_and_local_mark():
    """'연결된 기기' 카드(스펙 2026-10-13 control-panel-ui §4-4) — 기기 이름(기기가 보낸 글 — data-user-text)·"(이 컴퓨터)"(우리 글 — 기본 화면 글
    검사에 들어가게 이름 칸 밖)·종류(PC·안경)·접속 시각. 서버가 꺼져 있으면 그 사실과 할 일 한 줄, 첫 응답 전에 읽지 못하면 "불러오지 못했습니다"
    한 줄(2단계 마무리 뒤 남은 것 — 제목만 남던 문제). 안내 줄도 서명이 같으면 다시 쓰지 않는다(5초마다 불린다).
    5b 마무리: 이름 없는 이 컴퓨터는 "이 컴퓨터"(우리 글 — 따로 표시 없이, 예전 "127.0.0.1 (이 컴퓨터)"), 이 컴퓨터에서 붙은 줄의 풍선에는 주소를
    쓰지 않는다(홈 줄도 같은 규칙 — client_list.js). 서명은 이름·종류·주소·이 컴퓨터 여부만 — 분마다 바뀌는 접속 시각은 그 칸만 제자리에서
    바꾼다(떠 있는 풍선을 지우지 않게). 목록은 <ul>/<li>."""
    dev = _read("tabs/devices.js")
    ref = _fn_body(dev, "async function refreshClients(")
    assert 'if (seq === refreshSeq && !listSig) renderNote(t("연결된 기기를 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다"));' in ref
    assert 't("서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다")' in ref
    assert ref.index("seq !== refreshSeq") < ref.index("!data.running"), "늦게 온 옛 응답은 안내 줄도 바꾸지 않는다"
    note = _fn_body(dev, "function renderNote(")
    assert "if (sig === listSig) return;" in note and "note.textContent = text;" in note
    rc = _fn_body(dev, "function renderClients(")
    assert "clientBaseName(c)" in rc and 't("이 컴퓨터")' in rc and "name.dataset.userText" in rc
    assert "here.dataset" not in rc, "'(이 컴퓨터)'는 우리 글 — 이름 칸(data-user-text) 밖"
    assert "if (!it.ours) name.dataset.userText" in rc and "clientNameIsOurs(c)" in rc and "clientHere(c)" in rc
    assert "const sig = JSON.stringify(items.map((it) => [it.name, it.ours, it.kind, it.host, it.local]));" in rc, "접속 시각은 서명에 넣지 않는다"
    same = rc[rc.index("if (sig === listSig) {"):rc.index("listSig = sig;")]
    assert 'row.querySelector(".dev-client-ago")' in same and "row.title = it.title" in same and "replaceChildren" not in same
    assert 'document.createElement("ul")' in rc and 'document.createElement("li")' in rc and "row.title = it.title;" in rc
    assert ".dev-client-list { list-style: none; margin: 0; padding: 0; }" in _read_css("style.css")
    cl = _read("client_list.js")
    assert "export function clientBaseName(" in cl and "clientBaseName(c)" in _fn_body(cl, "export function clientDisplayName(")
    base = _fn_body(cl, "export function clientBaseName(")
    assert base.index('c.kind === "glass"') < base.index('if (c.local) return t("이 컴퓨터", { ctx: "기기 이름" });'), \
        "이 컴퓨터를 거쳐 붙은 안경은 '안경'으로"
    assert "if (clientHere(c))" in _fn_body(cl, "export function clientDisplayName(")
    tip = _fn_body(cl, "export function clientTooltip(")
    assert 'if (!c.local) parts.push(c.host || "-");' in tip
    assert "title: clientTooltip(c)" in _fn_body(_read("tabs/monitoring.js"), "function renderClients("), "홈 줄도 같은 풍선 규칙"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        ctx = {(e["ko"], e.get("ctx") or ""): e["en"] for e in json.load(f)["entries"]}
    assert ctx[("이 컴퓨터", "기기 이름")] == "This computer" and ctx[("이 컴퓨터", "")] == "this computer"



# ── 탭별 기본 화면 5c(캐릭터·기억 — 스펙 2026-10-13 control-panel-ui §4-5·§4-6) ─────────────────────────────────────────
def _template(src, start):
    """탭 템플릿 조각 — start가 든 자리부터 템플릿 글을 닫는 "`;"까지."""
    i = src.index(start)
    return src[i:src.index("`;", i)]


def test_character_tab_cards_follow_the_spec():
    """캐릭터 탭(스펙 2026-10-13 control-panel-ui §4-5) — 위에서부터 '이름' 카드(내 이름·캐릭터 이름, 내 성별·생년월일은 '▸ 더 알려 주기'),
    '컨셉 재료' 카드(관리 패널만 읽는 재료라 '재시작 없음' 표시 — 제목의 data-apply-keys, 안내 한 줄, 성격·말투·나와의 관계·호칭·하지 말 것과
    나머지는 '▸ 더 자세히 적기', [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래
    '저장해 둔 캐릭터(프로필)'. 접기는 공용 모양(details.fold — 펼침 삼각형의 대체 글이 ""), 칸 표시는 levels.js settingAttrs."""
    ch = _read("tabs/character.js")
    tpl = _template(ch, 'document.getElementById("tab-character").innerHTML')
    order = [tpl.index(n) for n in ('id="ch-name-card"', 'id="ch-material-card"', 'id="ch-concept-card"', "profiles.cardHtml()")]
    assert order == sorted(order), "카드 순서: 이름 → 컨셉 재료 → 캐릭터 컨셉 → 저장해 둔 캐릭터(맨 아래)"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다(예전에는 닫는 태그가 하나 남았다)"
    names = tpl[tpl.index('id="ch-name-card"'):tpl.index('id="ch-material-card"')]
    for needle in ('t("이름", { ctx: "캐릭터 탭 카드" })', 'userRowHtml("USER_NAME")', 'settingAttrs("CHARACTER_NAME")',
                   '<details class="fold" id="ch-user-more"><summary>${t("더 알려 주기")}</summary>', "USER_MORE.map(userRowHtml)"):
        assert needle in names, f"'이름' 카드: {needle} 누락"
    assert names.index('userRowHtml("USER_NAME")') < names.index('settingAttrs("CHARACTER_NAME")') < names.index('id="ch-user-more"')
    material = tpl[tpl.index('id="ch-material-card"'):tpl.index('id="ch-concept-card"')]
    for needle in ('<h3 data-apply-keys="CHARACTER_PROFILE">${t("컨셉 재료")}</h3>', 'settingAttrs("CHARACTER_PROFILE")',
                   "t(\"이 카드의 칸은 컨셉 글을 만드는 재료입니다. 대화에는 바로 아래 '캐릭터 컨셉' 글이 쓰입니다. 빈 칸은 빼고 만듭니다.\")",
                   "MATERIAL_BASIC.map(materialRowHtml)", '<details class="fold" id="ch-material-more"><summary>${t("더 자세히 적기")}</summary>',
                   "MATERIAL_MORE.map(materialRowHtml)", '<button id="ch-generate" class="accent">${t("컨셉 만들기")}</button>'):
        assert needle in material, f"'컨셉 재료' 카드: {needle} 누락"
    concept = tpl[tpl.index('id="ch-concept-card"'):tpl.index("profiles.cardHtml()")]
    for needle in ('<h3>${t("캐릭터 컨셉")}<span class="muted"> — ${t("대화에 실제로 쓰이는 설명 글")}</span></h3>',
                   '<button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button>', 'settingAttrs("CHARACTER_CONCEPT")',
                   '<textarea id="ch-concept"'):
        assert needle in concept, f"'캐릭터 컨셉' 카드: {needle} 누락"
    # 칸 정의 — 보이는 칸·접기 안 칸은 스펙 순서, 이름은 새 이름(설정 키·재료 키는 그대로 — 저장 형식은 바뀌지 않는다)
    assert 'const USER_MORE = ["USER_GENDER", "USER_BIRTH"];' in ch
    assert 'const MATERIAL_BASIC = ["traits", "speech", "relation", "taboo"];' in ch
    assert 'const MATERIAL_MORE = ["gender", "birth", "first_person", "job", "likes", "dislikes"];' in ch
    labels = dict(re.findall(r'key: "(\w+)",(?: id: "[\w-]+",)? label: "([^"]+)"', ch))
    assert (labels["USER_NAME"], labels["USER_GENDER"], labels["USER_BIRTH"]) == ("내 이름", "내 성별", "내 생년월일")
    assert (labels["traits"], labels["relation"], labels["taboo"]) == ("성격", "나와의 관계·호칭", "하지 말 것")
    # '1인칭' 대신 쉬운 이름과 예시 안내 글(키 first_person·저장 형식은 그대로 — 5c Task 5 메모)
    assert labels["first_person"] == "자기를 부르는 말" and "1인칭" not in labels.values()
    assert '{ key: "first_person", label: "자기를 부르는 말", type: "text", placeholder: "예: 나, 저" }, // loc-key' in ch
    assert 'rowHtml(f, "ch-", settingAttrs(f.key))' in _fn_body(ch, "function userRowHtml(")
    for old in ("사용자 정보", "캐릭터 정보", "금지사항", "사용자와의 관계·호칭", "성격·특성", "사용자 이름", 't("컨셉 생성")',
                "원하시는 캐릭터의 이름"):
        assert old not in ch, f"character.js에 옛 이름 {old!r}"
    css = _read_css("style.css")
    assert "details.fold > .row { margin-top: 8px; }" in css, "접기 안 칸 줄 간격"
    assert '<div class="row" id="ch-generate-row">' in material and "#ch-generate-row { margin-top: 12px; }" in css, \
        "[컨셉 만들기] 줄은 위 접기와 띄운다"
    assert 'placeholder: "캐릭터가 나를 부를 이름"' in ch, "'내 이름' 칸 안내 글"
    assert 'f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""' in _fn_body(ch, "function inputHtml(")
    # 5c Task 1 품질 검토 — 안내 줄과 첫 칸(성격) 사이 간격, '내 이름'도 캐릭터 이름처럼 브라우저 자동 완성 끔, 칸 이름은 160px 칸(영어처럼 긴
    # 이름은 그 안에서 줄을 바꿔 입력 칸이 줄마다 같은 자리에서 시작한다 — 예전 min-width는 긴 이름이 그 줄의 칸만 밀었다)
    assert "#ch-material-card > [data-setting] { margin-top: 8px; }" in css, "'컨셉 재료' 안내 줄과 첫 칸 사이 간격"
    assert re.search(r'key: "USER_NAME",[^\n]*autocomplete: "off"', ch) and \
        'f.autocomplete ? ` autocomplete="${f.autocomplete}"` : ""' in _fn_body(ch, "function inputHtml(")
    assert 'id="ch-name" class="grow" autocomplete="off"' in ch
    assert '<label for="${id}" class="field-label">${t(f.label)}</label>' in _fn_body(ch, "function rowHtml(")
    assert ".field-label { flex: 0 0 160px; }" in css and "min-width:160px" not in ch


def test_concept_generation_flow_speaks_plainly_and_offers_to_pause_the_server():
    """[컨셉 만들기](스펙 2026-10-13 control-panel-ui §4-5·§6-2, 3b 후속) — ① api.js가 오류 본문의 tech·tech_i18n을 err.tech·err.techI18n으로
    싣는다. ② 진행 줄은 단계 이름 한 줄(서버 detail을 겹쳐 붙이지 않는다 — 이 화면이 요청한 동안만), 결과는 요청 응답으로: 실패면 서버의 쉬운
    사유(사유가 없는 응답이면 일반 문장)와 '▸ 자세히'(err.tech, 사유 없는 응답의 요청 원문). ③ 로컬 모드에서 서버가 켜져 있거나(상태) 서버가
    409 code "server_running"으로 거절하면 "서버가 켜져 있으면 만들 수 없습니다" + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop).
    ④ 바쁜 버튼은 js/busy.js setBusy, 꺼지거나 숨는 버튼이 포커스를 들고 있으면 짝 버튼·글 상자로(body로 떨어지지 않게). ⑤ 진행·결과 줄은
    role="status"이고 게이트(막힘·외부 서비스)가 바뀔 때만 안내를 다시 쓴다 — 같은 상태 프레임이 방금 결과 줄을 지우지 않는다. 첫 줄은 첫 단계
    이름이고('요청 중…'을 따로 내지 않는다) 같은 글은 다시 쓰지 않는다. 서버가 켜져 있다는 판정은 바로 아래 두 테스트가 지킨다."""
    req = _fn_body(_read("api.js"), "async function req(")
    for needle in ('if (j && typeof j.tech === "string") tech = j.tech;',
                   'if (j && j.tech_i18n && typeof j.tech_i18n.tpl === "string") techI18n = j.tech_i18n;',
                   "err.tech = tech;", "err.techI18n = techI18n;"):
        assert needle in req, f"api.js req: {needle} 누락"
    ch = _read("tabs/character.js")
    for needle in ('import { isBusy, setBusy } from "../busy.js";', 'import { fillMore, moreHtml } from "../details.js";',
                   '<span id="ch-generate-status" class="muted" role="status"></span>',
                   '<button id="ch-stop-server" hidden>${t("서버 잠시 멈추기")}</button>', 'moreHtml("ch-generate-more")',
                   'const SERVER_ON_NOTE = "서버가 켜져 있으면 만들 수 없습니다"; // loc-key'):
        assert needle in ch, f"character.js: {needle} 누락"
    stages = re.search(r"const STAGE_TEXT = \{([\s\S]*?)\};", ch).group(1)
    assert set(re.findall(r'(\w+): "', stages)) == {"loading", "generating", "api"}, "진행 단계만 — 끝 단계는 요청 응답이 알린다"
    progress = ch[ch.index('on("concept_gen"'):]
    progress = progress[:progress.index("});")]
    assert "if (!generating" in progress and "say(t(STAGE_TEXT[p.stage]))" in progress and "detail" not in progress, \
        "진행 줄은 단계 이름만(서버 detail을 겹쳐 붙이지 않는다), 이 화면이 요청한 동안만"
    click = ch[ch.index('btn.addEventListener("click", async () => {'):]
    click = click[:click.index("\n  });")]
    for needle in ("if (generating || btn.disabled) return;", "setBusy(btn, true);", "setBusy(btn, false);",
                   'err.code === "server_running"', "refused = true;", 'say(failureText(err), "log-error", techLines(err), true);',
                   'say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));'):
        assert needle in click, f"[컨셉 만들기]: {needle} 누락"
    assert "btn.disabled = true" not in click, "만드는 중은 disabled가 아니라 바쁨 표시(포커스를 지킨다)"
    assert "요청 중" not in ch, "첫 줄은 첫 단계 이름 — 곧 바뀔 '요청 중…'을 따로 내지 않는다(화면 낭독기가 두 번 읽는다)"
    say = ch[ch.index('const say = (text, css = "muted", tech = [], again = false) => {'):]
    say = say[:say.index("\n  };")]
    assert "if (status.textContent !== text) {\n      status.textContent = text;" in say, "같은 글은 다시 쓰지 않는다(role=status)"
    # 새로 누른 [컨셉 만들기]의 결과(again)는 같은 글이어도 비웠다가 다음 프레임에 다시 쓴다 — 다시 해도 같은 사유로 바로 실패하면 화면 낭독기가
    # 새 결과를 알리지 않았다(8단계 검토). 그 사이 새 줄이 오면 옛 글을 다시 쓰지 않는다(순번)
    for needle in ("const turn = ++sayTurn;", '} else if (again && text) {\n      status.textContent = "";',
                   "requestAnimationFrame(() => { if (turn === sayTurn) status.textContent = text; });"):
        assert needle in say, f"say: {needle} 누락"
    assert "tErr(err)" in _fn_body(ch, "function failureText(")
    lines = _fn_body(ch, "function techLines(")
    assert 'tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")' in lines and "err.message" in lines
    stop = ch[ch.index('stopBtn.addEventListener("click", async () => {'):]
    stop = stop[:stop.index("\n  });")]
    assert stop.index("if (isBusy(stopBtn)) return;") < stop.index("setBusy(stopBtn, true);") < stop.index('api.post("/api/server/stop")')
    assert ("serverOn = false;" in stop and "refused = false;" in stop and "refreshGate();" in stop
            and "setBusy(stopBtn, false);" in stop), "멈춤이 끝나면 상태 프레임을 기다리지 않고 막힘(서버 거절 포함)을 푼다"
    gate = ch[ch.index("const refreshGate = () => {"):]
    gate = gate[:gate.index("\n  };")]
    for needle in ("const blocked = !apiMode && (serverOn || refused);", "stopBtn.hidden = !blocked || generating;",
                   "if (btnFocused && btn.disabled) stopBtn.focus();", "else if (stopFocused && stopBtn.hidden) btn.focus();",
                   "if (generating || sig === gateSig) return;", "say(t(SERVER_ON_NOTE))", "say(t(API_NOTE))"):
        assert needle in gate, f"refreshGate: {needle} 누락"
    undo = ch[ch.index('undo.addEventListener("click"'):]
    undo = undo[:undo.index("});")]
    assert "concept.focus();" in undo, "숨는 [이전 글로 되돌리기] 대신 되돌린 글 상자에 포커스"
    for old in ("토큰", "API 모드:", "모델 로드 중", "외부 API 호출", "서버 구동 중에는", 't("실패: {0}"'):
        assert old not in ch, f"character.js에 옛 문구 {old!r}"
    assert "tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])" in _read("busy.js"), "busy.js 머리 주석의 부르는 곳"


def test_server_on_rule_is_shared_by_the_home_card_and_the_character_tab():
    """'서버가 켜져 있는가'는 한 곳(service_state.js)의 판정이다 — 홈 상태 카드 주 버튼(active)과 캐릭터 탭 [컨셉 만들기] 막힘이 같은 규칙을 쓴다
    (5c Task 2 품질 검토). 예전에는 캐릭터 탭이 status.running(메인 생존)만 봐서 켜는 중·다시 시작 중·메인만 내려가고 보조 서버가 남은 때 버튼이
    켜진 것처럼 보였고, 눌러서 서버가 409로 거절하면 다음 상태 프레임(여전히 running 거짓)이 막힘을 곧바로 풀었다([서버 잠시 멈추기]에 닿지 못한다).
    판정: 메인 생존 · 다시 시작 중 · 기동 단계(launching) · (캐릭터 탭만) 메인 없이 남은 보조 서버. 서버 거절(409)은 깨끗이 멈춘 프레임(cleanStop)이나
    [서버 잠시 멈추기]가 끝날 때까지 둔다."""
    state = _read("service_state.js")
    for needle in ("export function launching(", "export function cleanStop(", "export function serverBusy(s, { helpers = true } = {}) {"):
        assert needle in state, f"service_state.js: {needle} 누락"
    busy = _fn_body(state, "export function serverBusy(")
    for needle in ("Boolean(st.running)", '"restarting"', "launching(st)", '"booting"', 'startsWith("running")',
                   "[st.llm, st.tts, st.asr].some("):
        assert needle in busy, f"serverBusy: {needle} 누락"
    assert "helpers &&" in busy, "보조 서버 줄은 helpers가 참일 때만(홈 주 버튼은 거기서 뺀다 — 홈 보이는 동작은 그대로)"
    # 홈 — 공용 모듈의 판정을 가져다 쓰고 자기 사본을 두지 않는다
    card = _read("tabs/monitoring/status_card.js")
    assert 'import { cleanStop, launching, partState, plainState, restartShown, serverBusy } from "../../service_state.js";' in card
    assert "return serverBusy(s, { helpers: false });" in _fn_body(card, "export function active(")
    for own in ("function launching(", "function cleanStop(", "function restartShown(", "const FAILED"):
        assert own not in card, f"status_card.js에 {own} 자기 사본 — 공용 service_state.js 것을 쓴다"
    # 캐릭터 탭 — 상태 프레임은 공용 판정으로만 본다(status.running 단독 판정 금지), 서버 거절은 깨끗한 정지·[서버 잠시 멈추기] 성공에서만 푼다
    ch = _read("tabs/character.js")
    assert 'import { cleanStop, serverBusy } from "../service_state.js";' in ch
    assert ".running" not in ch, "캐릭터 탭은 status.running 하나로 서버 켜짐을 판단하지 않는다 — service_state.serverBusy"
    apply_status = ch[ch.index("const applyStatus = (payload) => {"):]
    apply_status = apply_status[:apply_status.index("\n  };")]
    for needle in ("serverOn = serverBusy(payload);", "if (cleanStop(payload)) refused = false;", "if (serverOn) pausedHere = false;"):
        assert needle in apply_status, f"applyStatus: {needle} 누락"
    assert "refused = false" not in apply_status.replace("if (cleanStop(payload)) refused = false;", ""), \
        "서버 거절은 깨끗이 멈춘 프레임에서만 푼다 — 켜는 중·메인만 내려간·오류 램프 프레임이 풀면 서버가 또 거절한다"
    assert "let refused = false;" in ch and ch.count("refused = true;") == 1 and ch.count("refused = false;") == 3, \
        "거절은 409에서 서고, 풀리는 곳은 깨끗한 정지 프레임과 [서버 잠시 멈추기] 성공 둘뿐(선언 하나 포함 refused = false; 셋)"


def test_server_on_rule_matches_the_supervisors_state_words():
    """공용 판정(service_state.serverBusy·launching·cleanStop)이 기대는 감독자 상태 낱말 — 감독자(Core/manager/supervisor*.py)가 보조 서버 램프
    (llm·tts·asr)나 overall에 새 낱말을 내면 이 테스트가 실패해 판정을 다시 보게 한다. 램프: stopped·disabled·booting·running·error — 켜졌거나 켜지는
    중은 booting·running뿐이다(error는 프로세스가 남았는지 램프만으로 알 수 없어 세지 않는다 — 서버의 409 거절이 그 틈을 메운다). overall: stopped·
    running(process)·running(booting)·restarting·오류 발생. 컨셉 만들기의 서버 쪽 거절은 감독자의 프로세스 전부(메인·llm·tts·asr)와 수명 잠금
    (Supervisor.lifecycle_busy — 다시 시작의 멈춤과 켜기 사이처럼 프로세스가 하나도 없는 틈. 웹은 그 틈의 '멈춤' 프레임에 버튼을 열지만 서버가 409로
    거절하고, 그 거절은 깨끗이 멈춘 다음 프레임까지 남는다)가 기준이다."""
    sources = "\n".join(_read_core(os.path.join("manager", name))
                        for name in ("supervisor.py", "supervisor_launch.py", "supervisor_health.py"))
    lamps = set()
    for call in re.findall(r'_set_service(?:_quiet)?\(\s*(?:"(?:llm|tts|asr)"|name)\s*,([^\n]*)\)', sources):
        lamps |= set(re.findall(r'"([a-z]+)"', call))
    for rhs in re.findall(r'self\._service\["(?:llm|tts|asr)"\]\s*=([^\n]*)', sources):
        lamps |= set(re.findall(r'"([a-z]+)"', rhs))
    known_lamps = {"stopped", "disabled", "booting", "running", "error"}
    assert known_lamps >= lamps >= {"stopped", "booting", "running", "error"}, \
        f"감독자의 보조 서버 램프 낱말이 바뀌었다 {sorted(lamps)} — service_state.serverBusy·cleanStop을 다시 본다"
    overall = set(re.findall(r'_set_overall(?:_quiet)?\(\s*"([^"]+)"', sources))
    overall |= set(re.findall(r'_set_overall(?:_quiet)?\(\s*ui_str\("([^"]+)"\)', sources))
    known_overall = {"stopped", "running(process)", "running(booting)", "restarting", "오류 발생"}
    assert known_overall >= overall >= {"stopped", "running(process)", "restarting", "오류 발생"}, \
        f"감독자의 overall 낱말이 바뀌었다 {sorted(overall)} — service_state.launching·serverBusy·cleanStop을 다시 본다"
    state = _read("service_state.js")
    assert 'const FAILED = "오류 발생";' in state and '"running(process)"' in _fn_body(state, "export function launching(")
    assert 'v === "booting" || String(v || "").startsWith("running")' in _fn_body(state, "export function serverBusy(")
    assert 'v === "stopped" || v === "disabled"' in _fn_body(state, "export function cleanStop(")
    assert "supervisor.lifecycle_busy or any(mp.alive for mp in supervisor.procs.values())" in \
        _read_core(os.path.join("manager", "concept_gen.py")), \
        "컨셉 만들기의 서버 쪽 거절 기준(감독자의 프로세스 전부·수명 잠금)이 바뀌었다 — 웹 판정(serverBusy의 helpers)을 다시 본다"


def test_saved_character_profiles_card_follows_the_glossary_and_keeps_focus():
    """'저장해 둔 캐릭터(프로필)' 카드(스펙 2026-10-13 control-panel-ui §4-5, 3b 후속) — 제목, 열 이름은 용어 사전대로(참조 음성 → 목소리,
    LoRA → 캐릭터 말투(LoRA)), 말투 칸은 lora_names.js 이름(받은 것은 캐릭터 이름 — 풍선은 파일 이름만, 전체 경로 아님), 목소리 칸 풍선은 감정
    이름(happy 같은 키가 아니다 — 서버 tts_client.EMOTION_LABELS와 같은 표), 사용자 데이터 칸(이름·캐릭터 이름·컨셉·말투 이름)은 data-user-text.
    목록은 탭을 열 때 다시 읽고(요청 번호로 늦은 응답은 버린다) 내용이 같으면 다시 그리지 않으며(서명), 다시 그려도 포커스는 그 자리 행의
    버튼(js/row_focus.js — 없으면 카드 제목)으로 — 목록을 못 읽어 표가 사라질 때도. 못 읽으면 쉬운 한 줄과 '▸ 자세히'(서버 사유, 사유 없는
    응답이면 요청 원문 — 기본 화면에는 내지 않는다, reasonOf). 다시 시작 실패는 "서버를 다시 시작하지 못했습니다 — 사유", 사유 없는 응답의
    일반 문장은 용어 사전의 '관리 패널'. 작업 열은 좁은 창에서도 오른쪽에 붙어 있다. 누른 버튼은 바쁨 표시(js/busy.js — disabled가 아니다)
    (5c Task 3 품질 검토)."""
    pf = _read("tabs/character/profiles.js")
    card = _fn_body(pf, "export function cardHtml(")
    for needle in ('<h3 id="ch-profiles-title">${t("저장해 둔 캐릭터(프로필)")}</h3>', 'moreHtml("ch-profile-more")',
                   't("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. '
                   '저장은 지금 적용된 설정으로 합니다.")'):
        assert needle in card, f"cardHtml: {needle} 누락"
    render = _fn_body(pf, "function renderList(")
    assert '[t("이름"), t("캐릭터 이름"), t("컨셉"), t("목소리"), t("캐릭터 말투(LoRA)"), t("저장 시각"), t("작업")]' in render
    for needle in ("if (sig === listSig) return;", "const mark = rememberFocus(list);", 'name.dataset.userText = "";',
                   'cell(p.character_name || "—", p.character_name || "", true);',
                   'cell(loraLabel(p.lora_path) || "—", loraFileName(p.lora_path), true);',
                   't("감정 {0}개 바꿈", refs)', 'refs ? emotionNames(p.ref_audio) : ""', 'load.dataset.act = "load";',
                   'del.dataset.act = "delete";', "tr.dataset.row = String(p.name);"):
        assert needle in render, f"renderList: {needle} 누락"
    assert "p.lora_path || \"\"" not in render and "p.ref_audio.join(" not in render, "풍선에 전체 경로·감정 키를 내지 않는다"
    assert render.count('restoreFocus(list, mark, document.getElementById("ch-profiles-title"));') == 2, \
        "빈 목록·표 두 갈래 모두 포커스를 돌려준다(없으면 카드 제목)"
    names = re.search(r"const EMOTION_NAMES = \{([\s\S]*?)\n\};", pf).group(1)
    js_names = dict(re.findall(r'(\w+): "([^"]+)", // loc-key', names))
    py_names = dict(re.findall(r'"(\w+)": ui_str\("([^"]+)"\)',
                               re.search(r"EMOTION_LABELS = \{([^}]*)\}", _read_core(os.path.join("speech", "tts_client.py"))).group(1)))
    assert js_names == py_names and py_names, f"감정 이름 표가 서버(tts_client.EMOTION_LABELS)와 다르다: {js_names} ≠ {py_names}"
    assert "t(EMOTION_NAMES[k])" in _fn_body(pf, "function emotionNames(")
    refresh = _fn_body(pf, "async function refresh(")
    assert refresh.index("const seq = ++listSeq;") < refresh.index('api.get("/api/character-profiles")')
    assert refresh.count("if (seq !== listSeq) return;") == 2, "늦게 온 성공·실패 응답 모두 버린다"
    assert 'fillMore("ch-profile-more", detailLines(err))' in refresh and 'fillMore("ch-profile-more", [])' in refresh
    failed = refresh[refresh.index("} catch (err) {"):refresh.index('fillMore("ch-profile-more", detailLines(err));')]
    assert failed.index("const mark = rememberFocus(list);") < failed.index("list.replaceChildren(") < \
        failed.index('restoreFocus(list, mark, document.getElementById("ch-profiles-title"));'), \
        "목록을 못 읽어 표가 사라져도 포커스는 카드 제목으로(삭제 직후 실패 — body로 떨어지지 않게)"
    detail = _fn_body(pf, "function detailLines(")
    assert "hasReason(err) ? tErr(err)" in detail and "err.message" in detail, "사유 없는 응답이면 '▸ 자세히'에 요청 원문"
    assert 't("관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요")' in _fn_body(pf, "function reasonOf(")
    assert 't("서버를 다시 시작하지 못했습니다 — {0}", reasonOf(err))' in _fn_body(pf, "async function loadProfile(")
    assert "관리 서버" not in "\n".join(_t_literals(pf)) and "[{0} 실패]" not in pf, "용어 사전 밖 이름·옛 '[… 실패]' 꼴"
    css = _read_css("style.css")
    for needle in (".profile-grid td.profile-actions { position: sticky; right: 0;", ".profile-grid th:last-child { z-index: 2; }",
                   ".profile-grid td.profile-actions { background: var(--panel); }",
                   ".profile-grid tbody tr:hover td.profile-actions { background: var(--panel-hi); }"):
        assert needle in css, f"style.css: {needle} 누락 — 좁은 창에서도 작업 열이 보인다"
    init = _fn_body(pf, "export function init(")
    assert '"oma:tab-shown"' in init and 'e.detail.tab === "character"' in init, "탭을 열 때 다시 읽는다"
    busy = _fn_body(pf, "async function withBusy(")
    assert "setBusy(button, true);" in busy and "setBusy(button, false);" in busy and ".disabled" not in busy
    for needle in ('t("프로필 저장 실패: {0}", reasonOf(err))', 't("프로필 저장 실패: {0}", reasonOf(err2))',
                   't("프로필 불러오기 실패: {0}", reasonOf(err))', 't("프로필 삭제 실패: {0}", reasonOf(err))'):
        assert needle in pf, f"profiles.js: {needle} 누락 — 사유는 reasonOf(요청 원문 대신 일반 문장)"
    for old in ("참조 음성", '"LoRA"', "LoRA를", "baseName(", "메인 서버", "설정을 DB에", 't("캐릭터 프로필")', "b.disabled = true"):
        assert old not in pf, f"profiles.js에 옛 문구·방식 {old!r}"
    rf = _read("row_focus.js")
    assert "import " not in rf, "row_focus.js는 아무것도 import하지 않는다"
    for needle in ("export function rememberFocus(", "export function restoreFocus(", 'el.closest("tr[data-row]")',
                   "if (now && now !== document.body && document.contains(now)) return;", 'tr.querySelectorAll("button[data-act]")',
                   "buttons.find((b) => b.dataset.act === act && usable(b)) || buttons.find(usable)"):
        assert needle in rf, f"row_focus.js: {needle} 누락"
    assert "tabs/character/profiles.js('저장해 둔 캐릭터' 표의 캐릭터 말투 칸)" in _read("lora_names.js"), "lora_names.js 부르는 곳"


def test_memory_tab_cards_follow_the_spec():
    """기억 탭(스펙 2026-10-13 control-panel-ui §4-6) — 위에서부터 '기억'(기억 사용·"기억 N개 (최대 80개)"·한 줄 설명·[새로고침]),
    '직접 남기는 기억'(글 상자·[저장]·"캐릭터의 말투·행동은 캐릭터 탭에서 정합니다"), '기억 목록'(내용·분류·날짜·[수정]·[삭제] — 번호·상태·출처
    열은 고급), '대화 목록'(제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제]·[새 대화 시작] — 번호·기록 수는 고급, 안내는 '캐릭터 앱의 대화
    기록 창' — client_screens.js CLIENT_SCREENS), 고급 '처리 기록'(경계·추출 위치 줄과 처리 기록 창), 맨 아래 빨간 '초기화'(뽑아낸 기억
    모두 지우기·직접 적은 기억 모두 지우기). 기억 내용·손으로 붙인 대화 제목은 사용자 데이터(data-user-text)."""
    mem = _read("tabs/memory.js")
    tpl = _template(mem, 'document.getElementById("tab-memory").innerHTML')
    ids = ('id="mem-card"', 'id="mem-note-card"', 'id="mem-list-card"', 'id="mem-sessions-card"', 'id="mem-log-card"',
           'id="mem-reset-card"')
    order = [tpl.index(i) for i in ids]
    assert order == sorted(order), "카드 순서: 기억 → 직접 남기는 기억 → 기억 목록 → 대화 목록 → (고급) 처리 기록 → 초기화(맨 아래)"
    assert tpl.count("<div") == tpl.count("</div>")

    def card(start, end=None):
        i = tpl.index(start)
        return tpl[i:tpl.index(end)] if end else tpl[i:]

    first = card('id="mem-card"', 'id="mem-note-card"')
    for needle in ('<h3>${t("기억")}</h3>', 'settingAttrs("MEMORY_ENABLE")', '<legend>${t("기억 사용")}</legend>', 'id="mem-stats"',
                   '<button id="mem-refresh">${t("새로고침")}</button>',
                   '<span id="mem-card-status" class="muted" role="status"></span>', 'moreHtml("mem-card-more")',
                   't("캐릭터가 대화에서 알게 된 나에 관한 것(이름·취향·약속 같은 것)을 뽑아 두었다가 다음 대화에 씁니다. '
                   '켜고 끄기는 [설정 적용]으로 저장합니다.")'):
        assert needle in first, f"'기억' 카드: {needle} 누락"
    assert 't("기억 {0}개 (최대 {1}개)", out.count ?? facts.length, out.max ?? "-")' in _fn_body(mem, "async function refresh(")
    note = card('id="mem-note-card"', 'id="mem-list-card"')
    for needle in ('<h3 id="mem-note-title">${t("직접 남기는 기억")}</h3>', 'aria-labelledby="mem-note-title"',
                   '<button id="mem-note-save" class="accent">${t("저장")}</button>',
                   '<span id="mem-note-status" class="muted" role="status"></span>', 'moreHtml("mem-note-more")',
                   "캐릭터의 말투·행동은 캐릭터 탭에서 정합니다."):
        assert needle in note, f"'직접 남기는 기억' 카드: {needle} 누락"
    listing = card('id="mem-list-card"', 'id="mem-sessions-card"')
    assert '<span id="mem-list-status" class="muted" role="status"></span>' in listing and 'moreHtml("mem-list-more")' in listing
    sessions = card('id="mem-sessions-card"', 'id="mem-log-card"')
    for needle in ('${t("대화 목록")}</h3>', '<button id="mem-new-conversation">${t("새 대화 시작")}</button>',
                   "t(CLIENT_SCREENS.chatHistory)", '<span id="mem-session-status" class="muted" role="status"></span>',
                   'moreHtml("mem-session-more")'):
        assert needle in sessions, f"'대화 목록' 카드: {needle} 누락"
    log_card = card('id="mem-log-card"', 'id="mem-reset-card"')
    assert '<div class="card" id="mem-log-card" data-level="advanced">' in tpl and 'id="mem-range"' in log_card and 'id="mem-log"' in log_card
    assert '<div class="card danger-card" id="mem-reset-card">' in tpl, "'초기화' 카드는 빨간 카드"
    reset = card('id="mem-reset-card"')
    for needle in ('<h3>${t("초기화")}</h3>',
                   '<button id="mem-clear-extracted" class="danger">${t("뽑아낸 기억 모두 지우기")}</button>',
                   '<button id="mem-clear-user" class="danger">${t("직접 적은 기억 모두 지우기")}</button>',
                   '<span id="mem-clear-status" class="muted" role="status"></span>', 'moreHtml("mem-clear-more")'):
        assert needle in reset, f"'초기화' 카드: {needle} 누락"
    assert "mem-refresh" not in reset and "mem-clear" not in first, "위험한 두 버튼은 [새로고침]과 떨어진 카드에"
    # 표 열 — 기본 화면은 내용·분류·날짜·작업 / 제목·마지막 대화·작업, 나머지 열은 고급(칸 data-level)
    grid = _fn_body(mem, "function renderGrid(")
    assert '[["#", true], [t("내용"), false], [t("분류"), false], [t("날짜"), false],' in grid
    assert '[t("상태"), true], [t("출처"), true], [t("작업"), false]]' in grid and 'th.dataset.level = "advanced"' in grid
    assert '[["#", true], [t("제목"), false], [t("마지막 대화"), false], [t("기록 수"), true], [t("작업"), false]]' in \
        _fn_body(mem, "function renderSessions(")
    assert 'td.dataset.level = "advanced"' in _fn_body(mem, "function cell(")
    view = _fn_body(mem, "function viewRow(")
    for needle in ('cell(tr, f.content, f.content).dataset.userText = "";', 'actionButton("edit", t("수정")',
                   'actionButton("delete", t("삭제")', "t(STATUS_WORDS[status]), t(STATUS_TIPS[status]), true"):
        assert needle in view, f"viewRow: {needle} 누락"
    row = _fn_body(mem, "function sessionRow(")
    for needle in ('actionButton("switch", t("이어서 하기")', 'actionButton("rename", t("이름 바꾸기")', 'actionButton("delete", t("삭제")',
                   "sw.disabled = isCurrent;", 'badge.textContent = t("지금 대화");',
                   'if (ownTitle(s)) name.dataset.userText = "";'):
        assert needle in row, f"sessionRow: {needle} 누락"
    literals = "\n".join(_t_literals(mem))
    for old in ("장기기억", "사실 기억", "클라이언트", "로그 창", "윈도우", "프롬프트", "대화 세션", "추출된 기억 초기화", "직접 작성",
                "메모 저장", "건수", "마지막 활동"):
        assert old not in literals, f"memory.js 문구에 옛 이름 {old!r}"
    for old in ('t("전환")', 't("이름", { ctx: "대화 이름 바꾸기" })', 'statusOf(f) {\n  if (f.origin === "user") return t('):
        assert old not in mem, f"memory.js에 옛 단추·문구 {old!r}"
    screens = _read("client_screens.js")
    # 캐릭터 앱이 덩어리 2 C7에서 이 이름(트레이 '대화 기록')을 쓰게 되어 CLIENT_SCREENS로 옮겼다 — 영어는 캐릭터 앱 번역 표와 같은지 위 캐릭터 앱 화면 이름 검사가 본다
    assert 'chatHistory: "대화 기록", // loc-key' in screens and "NEXT_CLIENT_SCREENS" not in screens


def test_memory_tab_results_focus_and_late_answers():
    """기억 탭 동작(스펙 2026-10-13 control-panel-ui §4-6, 공통 설계 §5-4·§6-2) — 결과는 그 카드 안 결과 줄(role="status")에 쉬운 한 줄로 쓰고
    서버 사유·원문은 '▸ 자세히'(why — 'DB 파일을 열 수 없습니다'·예외 글이 기본 화면에 나오지 않는다), 같은 줄을 System 로그·'처리 기록'
    (고급)에 남긴다 — 사이드바 알림은 쓰지 않는다(같은 결과를 두 번 읽지 않게). 누른 버튼은 바쁨 표시(js/busy.js), 표는 서명이 같으면 다시
    그리지 않고 다시 그려도 포커스는 그 자리 행으로(js/row_focus.js — 없으면 카드 제목), 고치는 줄을 열면 그 입력 칸으로. 조회 셋(기억
    목록·메모·대화 목록)은 요청 번호로 늦은 응답을 버리고, 불러오기 실패 줄은 다음에 잘 읽히면 지운다 — 그 뒤 같은 줄에 쓴 동작 결과는 지우지
    않는다(say가 표시를 거둔다, 5c Task 4 품질 검토). 배경 다시 읽기(탭 열기·데이터 탭 초기화)는 busy를 잡지 않는다 — 그동안 누른 [저장]이
    조용히 버려지지 않게(고치는 중에는 건너뛴다). '기억' 카드 [새로고침]의 막힘·실패는 그 카드의 결과 줄에. [새 대화 시작]은 묻지 않고(지워지는
    것이 없다), 대화·기억 삭제와 초기화 두 버튼은 패널 안 창으로 묻는다(계획 6) — 제목 없는 대화는 "이 대화를 지울까요?"("'새 대화'
    대화를 …"가 아니다). 대화 이름은 입력 창의 칸이 글자 수 상한을 지킨다(maxlength — 예전에는 보내기 전에 알렸다)."""
    mem = _read("tabs/memory.js")
    for needle in ('import { setBusy } from "../busy.js";', 'import { rememberFocus, restoreFocus } from "../row_focus.js";',
                   'import { fillMore, moreHtml } from "../details.js";', 'import { CLIENT_SCREENS } from "../client_screens.js";'):
        assert needle in mem, f"memory.js: {needle} 누락"
    assert "notify(" not in mem and "function log(" not in mem, "결과는 카드 안 줄로(사이드바 알림·log 래퍼 없음)"
    say = _fn_body(mem, "function say(")
    assert "fillMore(`mem-${where}-more`, tech);" in say and "record(" in say
    record = _fn_body(mem, "function record(")
    assert 'appendLog({ channel: "system", css, message });' in record and "tabLog(message, css);" in record
    why = _fn_body(mem, "function why(")
    assert 'tMsg(outOrErr, "error")' in why and "tErr(outOrErr)" in why
    assert "loadFailed.delete(where)" in _fn_body(mem, "function loadOk(")
    assert say.index("loadFailed.delete(where);") < say.index("line.textContent = text;"), \
        "새 글은 그 줄의 불러오기 실패 표시를 거둔다 — 다음 불러오기 성공이 방금 쓴 동작 결과를 지우지 않게"
    failed_say = _fn_body(mem, "function loadFailedSay(")
    assert failed_say.index('say(where, text, "log-error", tech);') < failed_say.index("loadFailed.add(where);"), \
        "불러오기 실패 표시는 say 뒤에 단다(say가 거두므로)"
    refresh = _fn_body(mem, "async function refresh(")
    assert 'async function refresh(where = "list") {' in mem and "loadFailedSay(where, " in refresh
    assert 'loadOk("card");' in refresh and 'loadOk("list");' in refresh, "잘 읽히면 두 줄('기억' 카드·기억 목록)의 불러오기 실패를 거둔다"
    on_refresh = _fn_body(mem, "function onRefresh(")
    assert 'blockedByEditing("card")' in on_refresh and '() => refresh("card")' in on_refresh, \
        "'기억' 카드 [새로고침]의 편집 중 경고·실패는 그 카드의 결과 줄(멀리 아래 '기억 목록' 줄이 아니다)"
    busy = _fn_body(mem, "async function withBusy(")
    assert "setBusy(button, true);" in busy and "setBusy(busyButton, false);" in busy and ".disabled" not in busy
    assert busy.index("busyButton = button;") < busy.index("setBusy(busyButton, false);") < busy.index("busyButton = null;"), \
        "끝날 때는 바쁨을 단 버튼(창이 열린 동안 표를 다시 그렸으면 moveBusy가 옮긴 지금 행의 버튼)을 푼다"
    for fn, seq in (("async function refresh(", "factsSeq"), ("async function loadNote(", "noteSeq"),
                    ("async function loadSessions(", "sessionsSeq")):
        body = _fn_body(mem, fn)
        assert f"const seq = ++{seq};" in body and body.count(f"if (seq !== {seq}) return;") == 2, f"{fn}: 늦게 온 성공·실패 응답을 버린다"
    for fn, sig, title in (("function renderGrid(", "factsSig", "mem-list-title"),
                           ("function renderSessions(", "sessionsSig", "mem-sessions-title")):
        body = _fn_body(mem, fn)
        assert f"if (sig === {sig}) return;" in body and "const mark = rememberFocus(grid);" in body
        assert f'restoreFocus(grid, mark, document.getElementById("{title}"));' in body
    assert "if (editing) editing.focus();" in _fn_body(mem, "function renderGrid(")
    new = _fn_body(mem, "function onNewConversation(")
    assert "confirm(" not in new and 'api.post("/api/sessions")' in new, "[새 대화 시작]은 묻지 않는다"
    for fn, call in (("function onDeleteSession(", "api.del("), ("function onDelete(", "api.del("),
                     ("function onClearExtracted(", "clearScope(")):
        body = _fn_body(mem, fn)
        assert body.index("await confirmDialog(") < body.index(call), f"{fn}: 확인 뒤에 지운다"
    for fn in ("function deleteSessionDialog(", "function onSwitchSession("):
        assert "const own = ownTitle(s);" in _fn_body(mem, fn) and "sessionTitle(" not in _fn_body(mem, fn), \
            f"{fn}: 문장에는 붙은 제목만 — 표시용 '새 대화'를 넣으면 \"'새 대화' 대화를 …\"가 된다"
    assert 't("이 대화를 지울까요?")' in _fn_body(mem, "function deleteSessionDialog(")
    assert 't("고른 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다")' in _fn_body(mem, "function onSwitchSession(")
    user = _fn_body(mem, "function onClearUser(")
    assert user.count("await confirmDialog(") == 2 and 'say("clear", t("직접 적은 기억이 없습니다"), "log-warning");' in user
    rename = _fn_body(mem, "function onRenameSession(")
    assert "await promptDialog(renameDialog(raw))" in rename
    assert "maxLength: TITLE_MAX" in _fn_body(mem, "function renameDialog("), "글자 수 상한은 입력 칸이 지킨다"
    init = _fn_body(mem, "export function init(")
    assert '"oma:tab-shown"' in init and 'e.detail.tab === "memory"' in init and '"oma:db-changed"' in init
    assert "withBusy(null" not in mem and init.count("editingId === null) refresh();") == 2, \
        "배경 다시 읽기는 busy 없이(그동안 누른 [저장]·[삭제]가 조용히 버려지지 않게), 고치는 중에는 건너뛴다"
    css = _read_css("style.css")
    for needle in (".card.danger-card { border-color: var(--err); }", ".danger-card > h3 { color: var(--err); }", ".session-current {",
                   "#mem-session-grid tbody tr { cursor: default; }"):
        assert needle in css, f"style.css: {needle} 누락"
    assert "tabs/memory.js(기억 탭의 누른 버튼)" in _read("busy.js"), "busy.js 머리 주석의 부르는 곳"


def test_memory_tab_english_counts_and_conversation_words_agree():
    """기억 탭의 영어(5c Task 4 품질 검토) — 개수 문장은 숫자가 1이어도 어색하지 않은 꼴("Memories: 1 (up to 80)" — "1 memories"가 아니다),
    제목 없는 대화의 표시 이름은 이 탭의 다른 문장과 같은 낱말(conversation — 예전 "New chat"), 고급 '처리 기록' 줄의 두 경계는 '출처' 열
    풍선·'기록 수' 열과 같은 낱말(chat entry — 예전에는 "after message #120"과 "up to conversation 131"이 섞였다)."""
    mem = _read("tabs/memory.js")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    literals = set(_t_literals(mem))
    for ko in ("기억 {0}개 (최대 {1}개)", "대화 {0}개", "뽑아낸 기억 {0}개를 지웠습니다", "직접 적은 기억 {0}개를 지웠습니다"):
        assert ko in literals, f"memory.js에 {ko!r}가 없다 — 이 검사의 목록을 고친다"
        assert not re.search(r"\{0\}\s+(?:memories|conversations)\b", en[ko]), f"{ko!r} → {en[ko]!r}: 1이면 '1 memories'로 읽힌다"
    # 확인 창 제목 — 2026-11-17 점검 PU-10에서 '직접 적거나 고친 기억'을 이 탭의 한 이름 '직접 적은 기억'으로 맞췄다(버튼·결과 줄·캐릭터 앱·
    # 설명서와 같은 말). 번역 표에 아직 없으면(표는 마지막에 한 번에 채운다) 영어 검사는 건너뛴다
    asked = "직접 적은 기억 {0}개를 지울까요?"
    assert asked in literals and not any("직접 적거나 고친" in x for x in literals), "기억 탭은 '직접 적은 기억' 한 이름으로 부른다"
    assert not re.search(r"\{0\}\s+(?:memories|conversations)\b", en.get(asked, "")), f"{asked!r} → {en.get(asked)!r}: 1이면 '1 memories'로 읽힌다"
    assert en["새 대화"] == "New conversation" and "conversation" in en["새 대화 시작"].lower(), "제목 없는 대화의 이름도 conversation"
    assert "chat entries" in en["이 기억을 뽑은 대화 기록 번호"] and en["기록 수"] == "Entries"
    for ko in ("현재 대화의 경계: {0}번 대화 다음부터", "추출 완료: {0}번 대화까지"):
        assert ko in literals and "chat entry #{0}" in en[ko], f"{ko!r} → {en[ko]!r}: '처리 기록' 줄의 두 경계는 같은 낱말"


def test_character_and_memory_tabs_hold_only_basic_settings():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7)은 캐릭터·기억 탭에 뜨지 않는다 — 두 탭의 설정 칸(settingAttrs 표시)은 모두
    기본 단계다(캐릭터 이름·컨셉·컨셉 재료·내 이름·성별·생년월일 / 기억 사용). 고급 화면에만 있는 것(기억 탭 번호·상태·출처 열, '처리 기록'
    카드)은 설정 값이 아니라 data-level="advanced" 표시뿐이다. 두 탭에 고급 설정 칸이 새로 생기면 이 검사가 먼저 알리고, 그 키의 알림
    이름(hidden_values.js NOTICE_NAMES)은 test_hidden_values_notice_names_every_advanced_field가 요구한다."""
    table = _levels_table()
    marks = _setting_marks()
    char_keys = {k for keys in marks["tabs/character.js"] for k in keys}
    assert char_keys == {"USER_NAME", "USER_GENDER", "USER_BIRTH", "CHARACTER_NAME", "CHARACTER_PROFILE", "CHARACTER_CONCEPT"}, char_keys
    assert {k for keys in marks["tabs/memory.js"] for k in keys} == {"MEMORY_ENABLE"}
    for key in char_keys | {"MEMORY_ENABLE"}:
        assert table[key] == "basic", f"{key}: 캐릭터·기억 탭의 칸은 기본 화면"
    names = re.search(r"export const NOTICE_NAMES = \{([\s\S]*?)\n\};", _read("hidden_values.js")).group(1)
    assert not [k for k in char_keys | {"MEMORY_ENABLE"} if f"{k}:" in names], "기본 칸은 숨긴 값 알림 이름이 없다"
    mem = _read("tabs/memory.js")
    assert '<div class="card" id="mem-log-card" data-level="advanced">' in mem and "data-setting" not in mem


# ── 탭별 기본 화면 5d(데이터·업데이트·정보 — 스펙 2026-10-13 control-panel-ui §4-7·§4-8) ─────────────────────────────────────
def test_data_tab_card_lines_are_shared_and_quiet():
    """데이터 탭 카드의 결과 줄 공용(tabs/sql/lines.js — 탭별 기본 화면 5d): 줄마다 role="status"와 '▸ 자세히'(details.js — data-detail), 같은
    글은 다시 쓰지 않고, 사이드바 알림 없이 System 로그에만 남긴다(같은 결과를 두 번 읽지 않게). 불러오기 실패 줄은 기억 탭 5c 마무리와 같은
    순서(say가 표시를 먼저 거두고, loadFailedSay는 say 뒤에 표시를 단다). 실패 한 줄은 서버의 쉬운 사유·api.js의 공용 끊김 문장('관리 패널과
    연결이 끊겼습니다 — …' — 업데이트 탭·다른 탭과 같은 글, 5d 마무리)·fallback 셋 중 하나이고, 원문(브라우저의 "Failed to fetch"·"HTTP 500"·
    tech)은 '▸ 자세히'로만 간다."""
    lines = _read("tabs/sql/lines.js")
    for needle in ("export function lineHtml(", "export function say(", "export function loadFailedSay(", "export function loadOk(",
                   "export function failure(", 'role="status"', "moreHtml(`${id}-more`)", 'import { appendLog } from "../logs.js";'):
        assert needle in lines, f"lines.js: {needle} 누락"
    assert "NETWORK_TEXT" not in lines, "끊김 문장은 api.js 한 곳(networkError)"
    for rel, fn in (("tabs/sql/lines.js", "export function failure("), ("tabs/update.js", "function failureOf(")):
        assert 'if (err.network) return [tErr(err), [err.tech || ""]];' in _fn_body(_read(rel), fn), \
            f"{rel}: 끊김은 api.js 공용 한 줄, 브라우저 원문(err.tech)은 '▸ 자세히'"
    assert "notify(" not in lines and "notice.js" not in lines, "사이드바 알림은 쓰지 않는다"
    say = _fn_body(lines, "export function say(")
    assert say.index("loadFailed.delete(id);") < say.index("line.textContent = text"), "새 글은 불러오기 실패 표시를 먼저 거둔다"
    assert "if (line.textContent !== text) line.textContent = text;" in say, "같은 글은 다시 쓰지 않는다(화면 낭독기가 또 읽지 않게)"
    assert 'if (log && text && css !== "muted")' in say
    failed = _fn_body(lines, "export function loadFailedSay(")
    assert failed.index("say(id, text") < failed.index("loadFailed.add(id);"), "표시는 say 뒤에 단다(기억 탭 5c 마무리와 같은 순서)"
    fail = _fn_body(lines, "export function failure(")
    assert fail.index("err.network") < fail.index("err.detailI18n"), "관리 패널에 닿지 못한 실패가 먼저 — api.js 원문은 '▸ 자세히'로"
    assert "^HTTP" in fail and "return [fallback, [...tech, err.message" in fail, "download.js의 'HTTP 500' 대체 글은 기본 화면에 쓰지 않는다"
    # fetch를 직접 쓰는 곳(백업 파일 받기·multipart 되돌리기)도 관리 패널에 닿지 못하면 api.js와 같은 꼴(networkError — err.network) —
    # 결과 줄은 공용 한 줄, 브라우저 원문("Failed to fetch")은 '▸ 자세히'(5d 마무리)
    sql = _read("tabs/sql.js")
    send = _fn_body(sql, "async function send(")
    assert "return await fetch(path, init);" in send and "throw networkError(cause);" in send
    assert 'import { api, networkError } from "../api.js";' in sql
    for fn in ("async function onExport()", "async function onImportFile(ev)"):
        assert "fetch(" not in _fn_body(sql, fn) and "await send(" in _fn_body(sql, fn), f"{fn}: fetch 대신 send"


def test_data_tab_auto_backup_card_saves_instantly_and_opens_the_folder():
    """'자동 백업' 카드(스펙 2026-10-13 control-panel-ui §4-7·§5-2 — '바로 저장'): 표시·하루 한 번·보관 개수, "가장 최근: … · N개 보관 중"과
    [폴더 열기](서버가 정한 폴더 — POST /api/backup/open-folder), 결과는 카드 결과 줄(사이드바 알림 없음). 저장하는 동안 칸을 끄지 않는다
    (Enter로 저장한 키보드 사용자의 포커스 — 겹친 바꿈은 되돌린다). 탭을 열 때 다시 읽되 늦게 온 응답·저장 중에 온 응답은 버리고 고치는 중인
    칸은 덮지 않는다 — 저장하는 동안 또 바꿔 다시 저장을 기다리는 보관 개수는 칸을 Tab으로 떠났어도 앞 저장의 응답·실패가 덮지 않는다(5d 마무리).
    [폴더 열기]가 열리면 지난 [폴더 열기] 실패 줄만 거두고(다른 결과는 그대로), 그 실패 줄을 두고 다시 누르면 "폴더를 여는 중…"으로 바꿔 같은
    실패도 다시 읽힌다. 서버 사유 없는 저장 실패는 같은 문장을 '▸ 자세히'·로그에 되풀이하지 않는다. 켜짐 여부는 데이터 탭에 알린다('초기화'
    카드의 지우기 전 백업 안내)."""
    ab = _read("tabs/sql/auto_backup.js")
    card = _fn_body(ab, "export function cardHtml(")
    for needle in ('id="sql-auto-card"', 'class="save-badge"', 't("바로 저장")', 'id="sql-backup-open"', 't("폴더 열기")',
                   "lineHtml(LINE)", 'id="sql-backup-info"'):
        assert needle in card, f"auto_backup.js 카드: {needle} 누락"
    assert 'const LINE = "sql-auto";' in ab and "report(" not in ab and "notify(" not in ab
    render = _fn_body(ab, "function render(")
    assert "if (document.activeElement !== keep && !keepAgain) keep.value = String(saved.keep);" in render, \
        "고치는 중인 칸·다시 저장을 기다리는 값(Tab으로 칸을 떠났어도)은 덮지 않는다"
    assert "onSettings({ ...saved });" in render
    assert 't("가장 최근: {0} · {1}개 보관 중", whenOf(backups[0]), backups.length)' in render and 't("아직 자동 백업이 없습니다")' in render
    assert 't("오늘 {0}"' in _fn_body(ab, "function whenOf(")
    load = _fn_body(ab, "async function load(")
    assert "if (seq !== loadSeq || saving) return;" in load and "loadOk(LINE);" in load and "loadFailedSay(LINE," in load
    for fn in ("async function saveEnabled(", "async function saveKeep("):
        body = _fn_body(ab, fn)
        assert "disabled" not in body, f"{fn}: 저장하는 동안 칸을 끄지 않는다(포커스가 body로 떨어진다)"
        assert "loadSeq += 1;" in body and "afterSave();" in body, f"{fn}: 도는 읽기 응답은 버리고 저장 표시는 꼭 내린다"
    keep = _fn_body(ab, "async function saveKeep(")
    assert keep.index("if (saving) { keepAgain = true; return; }") < keep.index("api.put("), \
        "저장하는 동안 또 바꾼 값은 되돌리지 않고 끝난 뒤 한 번 더 저장한다(마지막 값이 이긴다)"
    failed_at = keep.index("} catch (err) {")
    assert keep.index("if (!keepAgain) {", failed_at) < keep.index("input.value = String(saved.keep);", failed_at), \
        "저장 실패의 되돌리기도 다시 저장을 기다리는 값은 덮지 않는다"
    assert "if (keepAgain) {" in _fn_body(ab, "function afterSave(")
    failed = _fn_body(ab, "function saveFailed(")
    assert "const reason = network || plain === t(SAVE_FAILED) ? [] : [plain];" in failed and "[...reason, ...tech]" in failed, \
        "서버 사유가 없으면 줄과 같은 문장을 '▸ 자세히'·로그에 되풀이하지 않는다"
    opener = _fn_body(ab, "async function openFolder(")
    assert 'api.post("/api/backup/open-folder")' in opener and "if (isBusy(btn)) return;" in opener and "setBusy(btn, true);" in opener
    assert "const retry = Boolean(folderFailure) && Boolean(status) && status.textContent === folderFailure;" in opener
    assert opener.index("if (retry) say(LINE, opening);") < opener.index('api.post("/api/backup/open-folder")'), \
        "지난 [폴더 열기] 실패 줄을 두고 다시 누르면 먼저 '여는 중'으로 — 같은 실패도 다시 읽힌다"
    assert 'if (retry && status.textContent === opening) say(LINE, "");' in opener and opener.count('say(LINE, "")') == 1, \
        "열리면 [폴더 열기]가 남긴 줄만 거둔다(다른 결과 줄은 그대로)"
    assert "folderFailure = plain;" in opener
    assert 'e.detail.tab === "sql"' in _fn_body(ab, "export function init(")
    assert "export function refresh()" in ab


def test_data_tab_chat_export_card_reports_in_its_own_line():
    """'대화 내보내기' 카드(스펙 2026-10-13 control-panel-ui §4-7 — 지금 그대로 + 개인정보 경고): 받는 동안 버튼은 바쁨 표시(busy.js — 포커스
    유지), 결과·거절(서버의 쉬운 사유)은 카드 결과 줄('▸ 자세히'에 원문), 대화 드롭다운은 사용자 데이터(data-user-text — 대화 제목), 설명은
    '데이터베이스' 대신 '백업 파일'."""
    ex = _read("tabs/sql/chat_export.js")
    card = _fn_body(ex, "export function cardHtml(")
    for needle in ('id="sql-chat-session" data-user-text', "lineHtml(LINE)", "card-note card-warn",
                   't("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 백업 파일과 달리 대화만 들어갑니다(기억·설정은 빠집니다).")'):
        assert needle in card, f"chat_export.js 카드: {needle} 누락"
    assert "데이터베이스" not in ex and "report(" not in ex and "notify(" not in ex
    run = _fn_body(ex, "async function onExport(")
    assert "if (isBusy(button)) return;" in run and "setBusy(button, true);" in run and "setBusy(button, false);" in run
    assert "disabled" not in run and "failure(err," in run and 'say(LINE, plain, "log-error", tech);' in run


def test_data_tab_cards_follow_the_spec():
    """데이터 탭(스펙 2026-10-13 control-panel-ui §4-7) — 위에서부터 '백업'([지금 백업 파일 만들기]·[백업에서 되돌리기]·안내 두 줄), '자동 백업',
    '대화 내보내기', 따로 떨어진 빨간 '초기화'([대화 기록 모두 지우기]·[서버 설정 처음으로] — 데이터 표 도구줄에서 옮겼다, 지우기 전 백업 안내),
    고급 '데이터 파일'·'개발자 도구 — 데이터 표 직접 편집'(경고 한 줄). 결과는 카드 결과 줄(tabs/sql/lines.js)이고 사이드바 알림은 쓰지 않는다 —
    새로 읽은 뒤의 결과만 main.js가 사이드바 알림으로 알리고, 이 탭은 같은 글을 그 카드 결과 줄에 로그 없이 다시 둔다."""
    sql = _read("tabs/sql.js")
    tpl = _template(sql, 'document.getElementById("tab-sql").innerHTML')
    order = [tpl.index(n) for n in ('<div class="card" id="sql-backup-card">', "autoBackup.cardHtml()", "chatExport.cardHtml()",
                                    '<div class="card danger-card" id="sql-reset-card">',
                                    '<div class="card" id="sql-file-card" data-level="advanced">', "browser.browserCardHtml()")]
    assert order == sorted(order), "카드 순서: 백업 → 자동 백업 → 대화 내보내기 → 초기화(빨강) → 고급 데이터 파일 → 고급 개발자 도구"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다"
    backup = tpl[tpl.index('id="sql-backup-card"'):tpl.index("autoBackup.cardHtml()")]
    for needle in ('<button id="sql-export" class="accent">${t("지금 백업 파일 만들기")}</button>',
                   '<button id="sql-import">${t("백업에서 되돌리기")}</button>', '<div class="row" id="sql-import-gate" hidden>',
                   '<span id="sql-import-reason" class="muted">${t(GATE_TEXT)}</span>', '${t("서버 잠시 멈추기")}', 'lineHtml("sql-backup")',
                   "대화·기억·설정이 모두 들어 있습니다", "되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다."):
        assert needle in backup, f"'백업' 카드: {needle} 누락"
    reset = tpl[tpl.index('id="sql-reset-card"'):tpl.index('id="sql-file-card"')]
    for needle in ('<button id="sql-clear-logs" class="danger">${t("대화 기록 모두 지우기")}</button>',
                   '<button id="sql-reset-settings" class="danger">${t("서버 설정 처음으로")}</button>', 'id="sql-reset-backup"',
                   'lineHtml("sql-reset")'):
        assert needle in reset, f"'초기화' 카드: {needle} 누락"
    note = _fn_body(sql, "function backupNote(")
    assert 't("지우기 전에 자동으로 백업합니다.")' in note and "[지금 백업 파일 만들기]" in note, "자동 백업이 꺼져 있으면 먼저 백업하라고"
    assert "backupItem()" in _fn_body(sql, "function clearLogsDialog()") and "backupItem()" in _fn_body(sql, "function resetSettingsDialog()")
    init = _fn_body(sql, "export function init(")
    assert "autoBackup.init({ onSettings: (s) => { autoBackupOn = Boolean(s.enabled); renderBackupNote(); } });" in init
    assert 'say(line, String(back.notice)' in init and "{ log: false }" in init, \
        "새로 읽은 뒤의 결과는 그 카드 결과 줄에 로그 없이(사이드바 알림은 main.js)"
    assert 'if (back && back.tab === "sql" && back.notice && back.sqlLine) {' in init and "const line = String(back.sqlLine);" in init \
        and 'back.sqlLine || "sql-reset"' not in init, \
        "결과 줄 자리(sqlLine)를 넘긴 새로 읽기만 — 이 탭에서 누른 [변경 취소]의 안내가 빨간 '초기화' 카드에 들어가거나 그 제목으로 포커스가 가지 않게"
    assert "setTimeout(() => focusCardOf(line), 0);" in init and 'title.setAttribute("tabindex", "-1");' in _fn_body(sql, "function focusCardOf("), \
        "새로 읽은 뒤 포커스는 그 카드 제목으로(body에 머물지 않게)"
    assert 'sqlLine: line,' in _fn_body(sql, "function reloadWithNotice(")
    browser = _read("tabs/sql/browser.js")
    card = _fn_body(browser, "export function browserCardHtml(")
    for needle in ('<div class="card" id="sql-dev-card" data-level="advanced">', 't("개발자 도구 — 데이터 표 직접 편집")',
                   '<div class="card-note card-warn">${t("잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.")}</div>',
                   '<select id="sqlb-table" data-user-text></select>', "lineHtml(LINE)"):
        assert needle in card, f"개발자 도구 카드: {needle} 누락"
    assert "sql-clear-logs" not in browser and "sql-reset-settings" not in browser, "초기화 두 버튼은 '초기화' 카드로 옮겼다"
    cell = _fn_body(browser, "async function saveCell(")
    assert 'reloadPage({ tab: "sql", sqlTable: table, notice: saved, sqlLine: LINE });' in cell
    # 늦게 온 앞 응답은 버리고(요청 번호), 셀 저장·행 삭제는 지금 그리드에 그린 행의 테이블로 — 드롭다운을 바꾼 뒤 옛 표의 행이 새 표 이름
    # 아래 그려지거나, 새 행이 오기 전에 끝낸 편집이 엉뚱한 표를 고치지 않게(5d 마무리)
    tables = _fn_body(browser, "export async function refreshTables(")
    assert tables.index("const seq = ++tablesSeq;") < tables.index("await api.get(") < tables.index("if (seq !== tablesSeq) return;")
    rows = _fn_body(browser, "async function loadRows(")
    assert rows.index("const seq = ++rowsSeq;") < rows.index("await api.get(") < rows.index("if (seq !== rowsSeq) return;") \
        < rows.index("gridTable = table;")
    assert "const table = gridTable;" in cell and "currentTable" not in cell
    assert "table: gridTable, pk: selectedPk" in _fn_body(browser, "async function onDeleteRow(")
    for rel in ("tabs/sql.js", "tabs/sql/browser.js"):
        src = _read(rel)
        assert "notify(" not in src and "notice.js" not in src and "function log(" not in src and "tabLog(" not in src, \
            f"{rel}: 결과는 카드 결과 줄(사이드바 알림·탭 로그 창 없음)"


def test_data_tab_restore_waits_for_a_stopped_server():
    """[백업에서 되돌리기](스펙 2026-10-13 control-panel-ui §4-7, 3b 후속) — 서버가 켜져 있거나 켜지는 중이면 막는다: 판정은 홈·캐릭터 탭과 같은
    service_state.serverBusy(서버 run_while_idle의 '떠 있는 프로세스가 없을 때'와 같은 뜻), 버튼은 aria-disabled(busy.js setBlocked — 포커스가
    남는다)·까닭 줄 설명(막혔을 때만)·[서버 잠시 멈추기](POST /api/server/stop — 숨으면 포커스는 [백업에서 되돌리기]로). 서버가 code
    server_running으로 거절한 막힘은 깨끗이 멈춘 프레임이나 [서버 잠시 멈추기]가 끝날 때까지 둔다. 되돌리는 동안은 '초기화' 두 버튼과 데이터
    표 편집을 막는다. 데이터 작업은 한 번에 하나다."""
    sql = _read("tabs/sql.js")
    assert 'import { cleanStop, serverBusy } from "../service_state.js";' in sql
    assert 'import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";' in sql
    status = _fn_body(sql, "function applyStatus(")
    assert "serverOn = serverBusy(payload);" in status and "if (cleanStop(payload)) refused = false;" in status
    gate = _fn_body(sql, "function refreshGate(")
    for needle in ("const blocked = (serverOn || refused) && !restoring;", "setBlocked(importBtn, blocked);",
                   'importBtn.setAttribute("aria-describedby", "sql-import-reason");', 'importBtn.removeAttribute("aria-describedby");',
                   "gate.hidden = !blocked;", "if (stopFocused && gate.hidden) importBtn.focus();"):
        assert needle in gate, f"refreshGate: {needle} 누락"
    init = _fn_body(sql, "export function init(")
    # 막힌 버튼을 누르면 할 일(서버 잠시 멈추기)을 말한다 — 까닭 줄과 같은 글을 되풀이하지 않는다. 누를 때·파일을 고른 뒤·창 뒤가 같은 도우미(계획 8)
    assert "if (refuseImport(importBtn)) return;" in init
    assert 'if (!isBlocked(importBtn)) return false;\n  say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });' \
        in _fn_body(sql, "function refuseImport(")
    assert "browser.init({ locked: () => restoring });" in init and 'on("status", applyStatus);' in init
    imp = _fn_body(sql, "async function onImportFile(ev)")
    assert imp.index("await confirmDialog(restoreBackupDialog(file.name))") < imp.index("restoring = true;") < imp.index('send("/api/db/import"')
    assert "lockResets(true);" in imp and "lockResets(false);" in imp and 'out.code === "server_running"' in imp
    assert imp.index("setBusy(importBtn, false);") < imp.index("refreshGate();"), "바쁨을 푼 뒤 막힘(aria-disabled)을 다시 단다"
    stop = _fn_body(sql, "async function onStopServer(")
    assert 'api.post("/api/server/stop")' in stop and "refused = false;" in stop and "if (isBusy(stopBtn)) return;" in stop
    # 데이터 작업은 한 번에 하나 — 다른 작업이 도는 동안 누른 버튼은 그 카드 결과 줄에 까닭(조용히 무시하지 않는다, 5d 마무리)
    refuse = _fn_body(sql, "function refuseWhileBusy(")
    assert refuse.index("if (isBusy(button)) return true;") < refuse.index("if (!busy) return false;") \
        < refuse.index('say(line, t(OTHER_JOB), "log-warning", [], { log: false });')
    assert 'const OTHER_JOB = "다른 데이터 작업이 끝난 뒤 다시 누르세요"; // loc-key' in sql
    for fn, line in (("async function onClearLogs()", "sql-reset"), ("async function onResetSettings()", "sql-reset"),
                     ("async function onExport()", "sql-backup")):
        assert f'if (refuseWhileBusy(button, "{line}")) return;' in _fn_body(sql, fn), f"{fn}: 데이터 작업은 한 번에 하나"
    assert "if (refuseImport(importBtn)) return;" in init
    browser = _read("tabs/sql/browser.js")
    for fn in ("function beginEdit(", "async function onDeleteRow("):
        assert "if (locked()) {" in _fn_body(browser, fn), f"browser.js {fn}: 되돌리는 동안은 고치지 않는다"
    controls = _fn_body(browser, "function updateControls(")
    assert controls.index("const focused = document.activeElement;") < controls.index(".disabled ="), "꺼지기 전에 포커스를 기억한다"
    assert 'document.getElementById("sqlb-table").focus();' in controls
    busy = _read("busy.js")
    blocked = _fn_body(busy, "export function setBlocked(")
    for needle in ('btn.classList.toggle("is-blocked", Boolean(on));', 'if (on) btn.setAttribute("aria-disabled", "true");',
                   'else if (!btn.classList.contains("is-busy")) btn.removeAttribute("aria-disabled");'):
        assert needle in blocked, f"setBlocked: {needle} 누락"
    assert 'return Boolean(btn) && btn.classList.contains("is-blocked");' in _fn_body(busy, "export function isBlocked(")
    css = re.sub(r"/\*.*?\*/", "", _read_css("style.css"), flags=re.S)
    assert ".is-blocked { opacity: .45; cursor: not-allowed; }" in css


def test_update_tab_basic_view_follows_the_spec():
    """업데이트 탭(스펙 2026-10-13 control-panel-ui §4-8): '서버 업데이트' 카드 — 지금 버전 · 최신 버전(role=status, '▸ 자세히') · [새 버전 확인] ·
    [지금 업데이트] · '바뀐 점 보기 ↗' · 결과 줄(role=status, '▸ 자세히') · 안내 한 줄. 진행 카드는 업데이트하는 동안에만(처음엔 hidden),
    마지막 적용 기록은 고급. 결과는 사이드바 알림 없이 카드 안에서, 글이 바뀔 때만 쓴다(화면 낭독기가 같은 글을 또 읽지 않게). 꺼지거나 숨는
    버튼의 포커스는 다음 버튼·카드 제목으로 옮긴다. 정보 탭의 버전(#about-version)도 채운다."""
    upd = _read("tabs/update.js")
    tpl = _template(upd, 'document.getElementById("tab-update").innerHTML')
    order = [tpl.index(n) for n in ('<div class="card" id="upd-card">', '<div class="card" id="upd-progress-card" hidden>',
                                    '<div class="card" id="upd-last-card" data-level="advanced">')]
    assert order == sorted(order), "카드 순서: 서버 업데이트 → 진행(업데이트하는 동안만) → 고급 마지막 적용 기록"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다"
    card = tpl[:tpl.index('id="upd-progress-card"')]
    for needle in ('t("지금 버전")', '<span id="upd-latest" role="status">', 'moreHtml("upd-latest-more")', 't("새 버전 확인")',
                   't("지금 업데이트")', 't("바뀐 점 보기 ↗")', '<span id="upd-result" class="muted" role="status">',
                   'moreHtml("upd-result-more")',
                   't("업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다.")'):
        assert needle in card, f"'서버 업데이트' 카드: {needle} 누락"
    assert "GitHub" not in card and "zip" not in card, "기본 화면 안내에 개발 용어(GitHub Release·서버 zip)를 쓰지 않는다"
    assert "card.hidden = !updating();" in _fn_body(upd, "function renderProgress(")
    assert "notify(" not in upd and "notice.js" not in upd and "function log(" not in upd, "결과는 카드 안에서(사이드바 알림 없음)"
    assert "if (el && el.textContent !== text) el.textContent = text;" in _fn_body(upd, "function setText(")
    focus = _fn_body(upd, "function keepFocus(")
    assert "before.disabled" in focus and 'title.setAttribute("tabindex", "-1");' in focus
    for fn in ("function renderButtons(", "function renderProgress("):
        body = _fn_body(upd, fn)
        assert body.index("const before = document.activeElement;") < body.index("keepFocus(before);"), f"{fn}: 바꾸기 전 포커스를 기억한다"
    assert 'setBusy(check, checking || lastStatus.stage === "checking");' in _fn_body(upd, "function renderButtons("), \
        "확인하는 동안 [새 버전 확인]은 disabled가 아니라 바쁨(포커스가 남는다)"
    assert 'setText(document.getElementById("about-version"), disp(lastStatus.current));' in _fn_body(upd, "function applyStatus(")
    for fn in ("async function onCheck()", "async function onApply()", "async function onCancel()"):
        assert "if (isBusy(btn) || btn.disabled) return;" in _fn_body(upd, fn), f"{fn}: 바쁜 동안의 누름은 무시"
    # 5d 마무리 — 조사는 괄호 뒤("새 버전(v1.0.2)이 있습니다" — 버전 끝 글자에 따라 '이/가'가 틀리지 않게), '▸ 자세히'는 같은 원문을 한 번만
    # (받기 잡의 tech와 status.error가 같을 때가 많다), 사이드바 배너 [✕]는 화면 낭독용 이름을 갖고 닫히면 포커스가 지금 탭 버튼으로 간다
    assert 't("새 버전({0})이 있습니다", disp(st.latest))' in _fn_body(upd, "function latestText(") and "새 버전 {0}이" not in upd
    assert "const extra = [...new Set(tech.filter(" in _fn_body(upd, "function say(")
    banner = _fn_body(upd, "function renderBanner(")
    assert banner.index("const lostFocus = !show && b.contains(document.activeElement);") < banner.index('b.classList.toggle("hidden", !show);')
    assert 'const tab = document.querySelector(".nav-btn.active");' in banner and "tab.focus();" in banner
    assert '<button id="update-banner-close" title="이번 세션 동안 숨김" aria-label="업데이트 알림 닫기">✕</button>' in _index_html()
    check = _fn_body(upd, "async function onCheck()")
    assert check.index("const seq = ++checkSeq;") < check.index('api.post("/api/update/check")') and "if (seq !== checkSeq) return;" in check
    assert 'btn.setAttribute("aria-expanded", "true");' in _fn_body(upd, "async function toggleLog(")
    assert "renderResult(lastStatus);" in _fn_body(upd, "function applyProgress("), "진행이 먼저 끝나도 취소 결과를 놓치지 않는다"


def test_about_tab_basic_view_follows_the_spec():
    """정보 탭(스펙 2026-10-13 control-panel-ui §4-8) — 소개 한 줄(대화·목소리·감정 분석을 이 컴퓨터에서, 원하면 외부 서비스 — 예전 "모두 로컬
    GPU(Vulkan)에서"), 링크 넷(사용설명서·GitHub·새 버전 받기·문의), 라이선스 요약, 엔진·모델·패키지 이름은 접힌 '▸ 사용한 라이브러리와 모델'
    (data-detail — 기본 화면 글 검사가 모으지 않는다) 안에만. 버전은 tabs/update.js가 #about-version에 채운다. 배너 이미지의 문구도 같은
    뜻이다(docs/brand/generate.py의 서버 About 배너 — 개발 용어 없이)."""
    html = _index_html()
    start = html.index('<section id="tab-about"')
    about = html[start:html.index("</section>", start)]
    fold_at = about.index('<details class="fold" id="about-libs" data-detail>')
    basic = about[:fold_at]
    for needle in ('<span id="about-version" class="muted"></span>',
                   "대화·목소리·감정 분석은 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
                   ">사용설명서</a>", ">GitHub</a>", ">새 버전 받기</a>", ">문의</a>", "<h3>라이선스</h3>", "MIT 라이선스로 공개합니다"):
        assert needle in basic, f"정보 탭 기본 화면: {needle} 누락"
    for gone in ("로컬 GPU", "Vulkan", ">Releases</a>", ">E-Mail</a>", "LLM", "TTS", "ASR", "RAG", "로컬 백엔드"):
        assert gone not in basic, f"정보 탭 기본 화면에 {gone!r}가 남아 있다"
    # 이름 줄은 제목(h3 — 화면 낭독기의 제목 이동), 모양은 예전 문단 그대로. 소개 줄은 고르게 줄바꿈(영어가 둘째 줄에 낱말 하나만 남지 않게)하되
    # 한국어는 띄어쓰기에서만 끊는다(고르게 나누면 "분석 / 을"처럼 낱말 가운데서 끊긴다) — 5d 마무리
    assert ('<h3 style="margin:12px 0 0;font-size:16px;font-weight:600;letter-spacing:normal">OpenMascotAI '
            '<span id="about-version" class="muted"></span></h3>') in basic
    assert '<p style="margin:6px 0 0;font-size:14px;color:var(--muted);text-wrap:balance;word-break:keep-all">' in basic
    assert "<summary>사용한 라이브러리와 모델</summary>" in about[fold_at:]
    for name in ("ggml-org / llama.cpp", "RVC-Boss / GPT-SoVITS", "Microsoft / ONNX Runtime", "FFmpeg", "SQLite", "deedy5/ddgs"):
        assert about.index(name) > fold_at, f"{name}: 기술 이름은 접기 안에만"
    assert 'setText(document.getElementById("about-version")' in _read("tabs/update.js"), "버전은 업데이트 탭 모듈이 채운다"
    brand = open(os.path.join(WEB, "..", "..", "..", "..", "docs", "brand", "generate.py"), encoding="utf-8").read()
    body = brand[brand.index("def svg_about_server("):brand.index("def find_chrome(")]
    assert "chip_server_about(*chip)" in body and "CHIP_SERVER)" not in body, "서버 About 배너 칩에 기술 이름(FastAPI·llama.cpp)을 넣지 않는다"
    # 외부 서비스 모드에서도 참인 말(5d 마무리 — 예전 "대화와 목소리를 이 컴퓨터에서"는 외부 서비스로 대화할 때 틀렸다)
    assert 'TAGLINE_SERVER_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 이 컴퓨터에서 돌아가는 서버"' in brand
    assert 'TAGLINE_SERVER_EN = "Live2D / VRM desktop companion · a server on your own computer"' in brand
    assert '"about-server": render_about_server' in brand


def test_data_update_about_tabs_hold_no_setting_fields():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7)은 데이터·업데이트·정보 탭에 뜨지 않는다 — 세 탭에는 서버 설정 칸(levels.js
    settingAttrs 표시)이 없다: 자동 백업의 켜기·보관 개수는 서버 설정(SETTING_APPLY)이 아니라 바로 저장되는 관리 패널 값(data/ui_prefs.json —
    '바로 저장' 표시)이고, 고급 화면의 '데이터 파일'·'개발자 도구'·'마지막 적용 기록'은 설정 값이 아니라 data-level="advanced" 표시뿐이다.
    데이터 표에서 고치는 설정(serverSettings)은 칸이 아니라 표라 알림 대상이 아니다. 세 탭에 설정 칸이 새로 생기면 이 검사가 먼저 알리고,
    고급 키의 알림 이름(hidden_values.js NOTICE_NAMES)은 test_hidden_values_notice_names_every_advanced_field가 요구한다."""
    marks = _setting_marks()
    for rel in ("tabs/sql.js", "tabs/sql/lines.js", "tabs/sql/auto_backup.js", "tabs/sql/chat_export.js", "tabs/sql/browser.js",
                "tabs/update.js"):
        assert rel not in marks, f"{rel}: 설정 칸이 생겼다 — 기본/고급 단계와 숨긴 값 알림 이름을 정한다"
        assert "data-setting" not in _read(rel)
    html = _index_html()
    start = html.index('<section id="tab-about"')
    assert "data-setting" not in html[start:html.index("</section>", start)]
    assert '<div class="card" id="sql-file-card" data-level="advanced">' in _read("tabs/sql.js")
    assert '<div class="card" id="sql-dev-card" data-level="advanced">' in _read("tabs/sql/browser.js")
    assert '<div class="card" id="upd-last-card" data-level="advanced">' in _read("tabs/update.js")


# ── 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3 — 계획 6) ─────────────────────────────────────────────
def test_dialog_component_is_accessible_and_promise_based():
    """패널 안 창 하나(js/dialog.js — 브라우저 기본 창 confirm·prompt·alert 대신): confirmDialog → true/false, promptDialog → 글/null이라
    부르는 쪽은 예전 한 줄을 await 한 줄로 바꾼다. role="alertdialog"(확인)·"dialog"(입력) + aria-modal, 제목 aria-labelledby, 본문 목록
    aria-describedby(목록이 있을 때만). 포커스는 창 안으로(위험한 일이면 [취소], 입력 창은 입력 칸), Tab은 창 안에서 돌고, Esc·바깥 누르기는
    취소(한글 조합 중의 키는 조합 몫), 누르고 있던 키의 반복은 무시, 바탕은 inert. 글은 textContent로만 — 틀(innerHTML)에는 바깥 글이 없다."""
    src = _read("dialog.js")
    for needle in ("export function confirmDialog(spec)", "export function promptDialog(spec)", 'aria-modal="true"',
                   'aria-labelledby="dialog-title"', 'box.setAttribute("role", prompt ? "dialog" : "alertdialog");',
                   'if (list.children.length) box.setAttribute("aria-describedby", "dialog-body");',
                   "const quiet = lockBackground([root]);", "unlockBackground(quiet);",
                   'ok.classList.add(spec.danger ? "danger" : "accent");', 'cancel.textContent = spec.cancel || t("취소");',
                   "if (item.user) span.dataset.userText = \"\";", 'if (item.warn) li.className = "dialog-warn";',
                   "if (spec.maxLength) input.maxLength = spec.maxLength;",
                   'import { cancelOnBackdrop, focusBack, lockBackground, rememberOpener, trapTab, unlockBackground } from "./panel_window.js";'):
        assert needle in src, f"dialog.js: {needle} 누락"
    show = _fn_body(src, "function show(")
    frame = show[show.index("root.innerHTML = `"):show.index("`;", show.index("root.innerHTML = `"))]
    assert "${" not in frame, "창 틀에는 바깥 글을 섞지 않는다(제목·본문·버튼은 textContent)"
    assert "innerHTML" not in _fn_body(src, "function itemEl("), "본문 줄은 textContent로만"
    # 바탕 잠그기는 창 틀(#dialog-root) 자신과 원래 inert였던 것을 건드리지 않는다 — 창이 inert면 아무것도 누를 수 없고, 원래 inert는 닫을 때 풀면 안 된다.
    # 공용 도우미(panel_window.js — 진단 묶음 미리보기·파일 고르기 창도 쓴다, 계획 6 마무리)
    pw = _read("panel_window.js")
    lock = _fn_body(pw, "export function lockBackground(")
    for needle in ("for (const el of Array.from(document.body.children)) {",
                   'if (keep.includes(el) || el.tagName === "SCRIPT" || NEVER_LOCKED.includes(el.id)) continue;',
                   "if (!held && el.inert) continue;", "el.inert = true;"):
        assert needle in lock, f"lockBackground: {needle} 누락"
    assert "el.inert = false;" in _fn_body(pw, "export function unlockBackground(")
    key = show[show.index("const onKey = (e) => {"):show.index("const onPress")]
    order = ["if (e.isComposing || e.keyCode === 229) return;", 'if (e.key === "Escape") {\n        e.preventDefault();',
             '} else if (e.repeat && (e.key === "Enter" || e.key === " ")) {\n        e.preventDefault();\n      }',
             '} else if (e.key === "Enter" && e.target === input) {\n        e.preventDefault();\n        finish(true);',
             '} else if (e.key === "Tab") {\n        trap(e);']
    assert [key.index(x) for x in order] == sorted(key.index(x) for x in order), "조합 → Esc → 키 반복(막는다) → 입력 칸 Enter → Tab"
    assert 'if (e.key === "Escape") {\n        e.preventDefault();\n        e.stopPropagation();\n        finish(false);' in key
    trap = show[show.index("const trap = (e) => {"):show.index("const onKey")]
    assert "trapTab(e, box, stops);" in trap, "Tab 가두기는 공용 도우미(panel_window.js trapTab) — Tab 자리는 이 창이 고른다"
    trap_tab = _fn_body(pw, "export function trapTab(")
    assert "last.focus();" in trap_tab and "first.focus();" in trap_tab and "e.shiftKey" in trap_tab
    assert ".filter((el) => !el.disabled && el.checkVisibility());" in trap, "꺼지거나 숨은 버튼은 Tab 자리에서 뺀다"
    # 바깥을 눌렀다 뗀 것만 취소 — 창 안에서 시작한 끌기는 아니다(공용 도우미 panel_window.js cancelOnBackdrop — 6단계 최종 검토로 세 창이 함께 쓴다)
    assert "cancelOnBackdrop(backdrop, () => finish(false));" in show
    assert "e.target === backdrop && downOnBackdrop" in _fn_body(pw, "export function cancelOnBackdrop(")
    assert "downOnBackdrop" not in show, "바깥 누르기 규칙은 한 곳(panel_window.js)에만"
    assert 'if (prompt) {\n      input.focus();\n      input.select();\n    } else {\n      (spec.danger || spec.focusCancel ? cancel : ok).focus();' \
        in show, "첫 포커스 — 입력 창은 입력 칸(글을 골라 둔다), 위험한 일·focusCancel은 [취소], 그 밖에는 하는 일 버튼"
    assert 'document.addEventListener("focusin", onFocusIn);' in show and "if (!box.contains(e.target)) (prompt ? input : cancel).focus();" in show


def test_dialog_gives_focus_back_before_it_answers():
    """닫을 때 순서(계획 6): 키 처리기 떼기 → 바탕 inert 풀기 → 창 비우기 → 포커스 돌려주기 → 답(resolve) — 답을 받은 쪽이 옮기는 포커스가
    이기고, inert인 바탕에는 포커스를 줄 수 없어서다. 돌려줄 곳은 연 요소 → (표를 다시 그렸으면) 같은 표의 같은 행·같은 동작(row_focus.js)
    → spec.fallback → 연 요소가 있던 카드 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 — body로 떨어지지 않는다. 창은 한 번에 하나
    (앞 창이 닫힌 뒤 다음 창 — 줄 서기)."""
    src = _read("dialog.js")
    show = _fn_body(src, "function show(")
    finish = show[show.index("const finish = (yes) => {"):show.index("const trap")]
    order = ["if (done) return;\n      done = true;", 'document.removeEventListener("keydown", onKey, true);',
             'document.removeEventListener("keypress", onPress, true);', 'document.removeEventListener("focusin", onFocusIn);',
             "const value = prompt ? (yes ? input.value : null) : yes;", "unlockBackground(quiet);",
             "root.replaceChildren();", "focusBack(at);", "resolve(value);"]
    assert [finish.index(x) for x in order] == sorted(finish.index(x) for x in order), \
        "닫는 순서 — 답은 한 번만(둘째 답은 버린다), 입력 창은 하는 일 버튼일 때만 칸의 글(취소면 null)"
    # 연 자리 기억·돌려주기는 공용 도우미(panel_window.js — 진단 묶음 미리보기·파일 고르기 창도 같은 것, 계획 6 마무리)
    pw = _read("panel_window.js")
    back = _fn_body(pw, "export function focusBack(")
    chain = ["focusOn(at.opener)", "restoreFocus(at.grid, at.mark, null);", "at.fallback", "headingOf(at.card)", "headingOf(at.section)",
             '".nav-btn.active"', "const open = openWindow();",
             "if (open && !open.contains(document.activeElement) && !focusOn(tabStops(open)[0])) focusOn(open);"]
    assert [back.index(x) for x in chain] == sorted(back.index(x) for x in chain), "돌려줄 곳의 순서"
    assert 'for (const el of [at.fallback, headingOf(at.card), headingOf(at.section), document.querySelector(".nav-btn.active")]) {' in back
    # 그 자리들이 모두 아직 잠긴 바탕 안이면(6단계 최종 검토 — 확인 창이 떠 있는 동안 그 아래 늦게 열린 미리보기 창이 남았다: 예전에는 확인 창을
    # 닫으면 포커스가 body로 떨어졌다) 아직 떠 있는 패널 안 창의 첫 Tab 자리·창 틀로 — 포커스가 이미 그 창 안이면 그대로(빼앗지 않는다)
    assert ('return Array.from(document.querySelectorAll("#dialog-root .dialog, #modal-root .modal")).find((box) => usable(box)) || null;'
            in _fn_body(pw, "function openWindow("))
    usable = _fn_body(pw, "function usable(")
    for needle in ("el.isConnected", "!el.disabled", '!el.closest("[inert]")', "el.checkVisibility()"):
        assert needle in usable, f"usable: {needle} 누락"
    assert "const at = rememberOpener(spec.fallback || null);" in show
    opener = _fn_body(pw, "export function rememberOpener(")
    assert "const opener = focusedElement();" in opener and "rememberFocus(grid)" in opener and "fallback };" in opener
    assert 'import { rememberFocus, restoreFocus } from "./row_focus.js";' in pw
    assert "el !== document.body" in _fn_body(pw, "export function focusedElement(")
    # 줄 서기 — 떠 있는 창이 있으면(turning) 기다린다, 하나씩 연다(자세한 것은 test_second_step_of_a_two_step_confirm_goes_to_the_front_of_the_queue)
    queue = _fn_body(src, "function enqueue(")
    assert "waiting.push(entry);" in queue and "if (!turning) {" in queue
    assert "const entry = waiting.shift();" in _fn_body(src, "function openNext(")


def test_dialog_root_style_and_reduced_motion():
    """창 틀(#dialog-root)은 index.html에 #modal-root 다음 — 파일 선택기·진단 묶음 미리보기 창 위에 뜬다(z-index 110 > 100). 비어 있으면 숨고,
    화면 위에 떠서 뒤 배치를 밀지 않는다(position: fixed). 나타나는 효과는 움직임 줄이기를 켜지 않은 화면에서만."""
    html = _index_html()
    assert html.index('<div id="modal-root"></div>') < html.index('<div id="dialog-root"></div>') < html.index('<script type="module"')
    css = _read_css("style.css")
    assert "#dialog-root:empty { display: none; }" in css
    backdrop = css[css.index("#dialog-root .dialog-backdrop {"):css.index("}", css.index("#dialog-root .dialog-backdrop {"))]
    assert "position: fixed;" in backdrop and "z-index: 110;" in backdrop and "animation" not in backdrop
    motion = css.index("@media (prefers-reduced-motion: no-preference) {\n  #dialog-root .dialog-backdrop { animation: dialog-in")
    assert css.count("animation: dialog-in") == 1 and motion > 0, "효과는 no-preference 안에서만"
    assert "#dialog-root .dialog-list > li:only-child { list-style: none;" in css and "overflow-wrap: anywhere" in css
    # 창 틀(글을 누르면 포커스를 받는 tabindex=-1)에는 테두리 없음, 넘쳐서 Tab 자리에 들어온 본문 목록은 키보드로 왔을 때 테두리,
    # 화면 낭독기만 읽는 줄 끝 글(.dialog-sr)은 화면에 안 보인다
    assert "#dialog-root .dialog:focus { outline: none; }" in css
    assert "#dialog-root .dialog-list:focus-visible { outline: 2px solid var(--accent);" in css
    sr = css[css.index("#dialog-root .dialog-sr {"):css.index("}", css.index("#dialog-root .dialog-sr {"))]
    for needle in ("position: absolute;", "width: 1px;", "height: 1px;", "overflow: hidden;", "clip-path: inset(50%);", "white-space: nowrap;"):
        assert needle in sr, f".dialog-sr: {needle} 누락"


# "/"가 정규식 리터럴을 여는 자리 — 값(이름·숫자·글자열·")"·"]") 뒤가 아니라 연산자·여는 괄호·이 낱말들 뒤(_js_spans)
_JS_REGEX_WORDS = {"return", "typeof", "instanceof", "in", "of", "new", "delete", "void", "throw", "case", "do", "else", "yield", "await"}
_JS_WORD = re.compile(r"[A-Za-z_$][\w$]*")
_JS_NUMBER = re.compile(r"[0-9][\w.]*")


def _js_spans(src):
    """JS 원문의 주석·글자열·정규식 리터럴·템플릿 글 조각 [(시작, 끝, 종류)] — 앞에서부터 한 번에 읽는다(계획 6 Task 7 검토 수정): 지금
    글자열·주석·정규식 안인지 알고 읽으므로 글자열 안의 "//"·"/*"(예: "src/*.js")를 주석으로, 정규식 안의 "//"를 주석으로 읽지 않는다 —
    예전처럼 정규식을 차례로 돌리면 그 뒤의 호출까지 지워져 브라우저 기본 창 게이트를 비켜 갔다. 템플릿 글자열은 글 조각만 — ${…} 안은 코드로
    읽는다(그 안의 호출도 본다). 종류: "comment"·"str"·"regex"·"tpl"(템플릿 글 조각 — 여는 ` 또는 식을 닫는 }부터 ${ 또는 닫는 `까지).
    "/"는 값(이름·숫자·글자열·")"·"]") 뒤면 나누기, 그 밖(연산자·여는 괄호·return 등)이면 정규식 리터럴이다(줄 끝까지 닫는 "/"가 없으면 나누기)."""
    spans = []
    n = len(src)
    braces = []          # 열린 중괄호 — "{" 코드 블록, "${" 템플릿 식(짝 "}"에서 템플릿 글로 돌아간다)
    prev = ""            # 마지막 코드 토큰 — "val"(값)·"op"(연산자·괄호)·정규식 앞 낱말·""(처음)

    def template_text(start):
        """start(여는 ` 또는 식을 닫는 })부터 템플릿 글 조각 끝까지 — (다음에 읽을 위치, 그다음 토큰 앞의 prev). ${면 식으로 들어간다(식의
        처음 — 정규식이 올 수 있는 자리), 닫는 `면 템플릿이 끝난 값 뒤."""
        j = start + 1
        while j < n:
            if src[j] == "\\":
                j += 2
            elif src[j] == "`":
                spans.append((start, j + 1, "tpl"))
                return j + 1, "val"
            elif src.startswith("${", j):
                spans.append((start, j + 2, "tpl"))
                braces.append("${")
                return j + 2, "op"
            else:
                j += 1
        spans.append((start, n, "tpl"))
        return n, "val"

    i = 0
    while i < n:
        c = src[i]
        if c.isspace():
            i += 1
        elif src.startswith("//", i):
            j = src.find("\n", i)
            j = n if j < 0 else j
            spans.append((i, j, "comment"))
            i = j
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            spans.append((i, j, "comment"))
            i = j
        elif c in "\"'":
            j = i + 1
            while j < n and src[j] not in (c, "\n"):
                j += 2 if src[j] == "\\" else 1
            j = min(j + 1, n)
            spans.append((i, j, "str"))
            i, prev = j, "val"
        elif c == "`":
            i, prev = template_text(i)
        elif c == "}" and braces and braces[-1] == "${":
            braces.pop()
            i, prev = template_text(i)
        elif c == "/" and (prev in ("", "op") or prev in _JS_REGEX_WORDS):
            j, in_class = i + 1, False
            while j < n and src[j] != "\n" and (in_class or src[j] != "/"):
                if src[j] == "\\":
                    j += 1
                elif src[j] == "[":
                    in_class = True
                elif src[j] == "]":
                    in_class = False
                j += 1
            if j < n and src[j] == "/":
                m = _JS_WORD.match(src, j + 1)
                j = m.end() if m else j + 1          # 플래그(g·i·m·s·u·y)
                spans.append((i, j, "regex"))
                i, prev = j, "val"
            else:
                i, prev = i + 1, "op"                # 닫는 "/"가 없다 — 나누기
        elif _JS_WORD.match(src, i):
            word = _JS_WORD.match(src, i).group(0)
            i, prev = i + len(word), (word if word in _JS_REGEX_WORDS else "val")
        elif _JS_NUMBER.match(src, i):
            i, prev = _JS_NUMBER.match(src, i).end(), "val"
        else:
            if c == "{":
                braces.append("{")
            elif c == "}" and braces:
                braces.pop()
            i, prev = i + 1, ("val" if c in ")]" else "op")
    return spans


def _js_code_in_place(src):
    """주석·글자열·정규식 리터럴·템플릿 글을 같은 길이의 빈칸으로 바꾼 JS(줄바꿈은 그대로, 템플릿의 ${…} 식은 코드로 남는다) — 위치·줄 번호가
    원문과 같아, 코드에서 찾은 호출 아래의 원문 주석을 볼 수 있다. 걷어내는 규칙은 _js_code와 같다(_js_spans — 한 번에 읽는다)."""
    out, pos = [], 0
    for start, end, _kind in _js_spans(src):
        out.append(src[pos:start])
        out.append(re.sub(r"[^\n]", " ", src[start:end]))
        pos = end
    out.append(src[pos:])
    return "".join(out)


def _close_paren(code, start):
    """code[start]의 "("와 짝인 ")"의 위치(글자열·주석을 걷어낸 code에서) — 없으면 -1."""
    depth = 0
    for i in range(start, len(code)):
        if code[i] == "(":
            depth += 1
        elif code[i] == ")":
            depth -= 1
            if depth == 0:
                return i
    return -1


def test_every_dialog_rechecks_what_could_change_while_it_was_open():
    """브라우저 기본 창(confirm)은 페이지를 멈췄지만 패널 안 창은 멈추지 않는다 — 그사이 상태 프레임·진행 메시지·늦게 온 응답이 화면과 상태를
    바꾼다(5d 최종 검토). 그래서 창의 답을 받는 곳마다 바로 아래(그 줄과 다음 8줄 안)에 "창이 열린 동안" 주석과 함께 자기 전제(바쁨·서버 상태·
    고른 행·받는 중인지)를 다시 보고 — 이제 맞지 않으면 그 자리 결과 줄에 한 줄 알리고 그만둔다 — 다시 볼 것이 없으면 그 까닭을 적는다(계획 6).
    호출은 주석·글자열을 걷어낸 코드에서 모두 찾는다 — 답은 바로 await로 받는다(await 뒤 줄바꿈도 같다. 약속을 변수에 두거나 .then으로 이으면
    다시 보는 곳이 흩어진다). 부르는 곳은 dialog.js 머리 규칙대로 창 글 만들기 함수(이름 …Dialog)를 넘긴다(계획 6 검토 수정)."""
    found = 0
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js") or n == "dialog.js":
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            code = _js_code_in_place(src)
            assert len(code) == len(src) and code.count("\n") == src.count("\n"), rel
            lines = src.split("\n")
            for m in re.finditer(r"\b(?:confirmDialog|promptDialog)\s*\(", code):
                line = code.count("\n", 0, m.start())
                where = f"{rel}:{line + 1}"
                assert re.search(r"\bawait\s+$", code[:m.start()]), f"{where}: 창의 답은 바로 await로 받는다(약속을 넘기거나 .then으로 잇지 않는다)"
                close = _close_paren(code, m.end() - 1)
                assert close > 0, f"{where}: 괄호 짝이 없다"
                assert not re.match(r"\s*\.\s*(?:then|catch|finally)\b", code[close + 1:]), f"{where}: 창의 답에 .then을 잇지 않는다"
                arg = code[m.end():close].strip()
                assert re.match(r"\w+Dialog\(", arg), f"{where}: 창 글은 …Dialog 함수가 만든다(문구 게이트가 본다) — {arg[:60]!r}"
                assert re.search(r"//[^\n]*창이 열린 동안", "\n".join(lines[line:line + 9])), \
                    f"{where}: 창 뒤(8줄 안)에 '창이 열린 동안' 주석으로 다시 보는 것(또는 그 까닭)이 없다"
                found += 1
    assert found == sum(DIALOG_SITES.values()), f"창을 여는 곳 {found}곳 — 창 수 표(DIALOG_SITES)와 같아야 한다"


def test_dialog_ignores_input_that_was_not_meant_for_it():
    """창에 온 것이 아닌 누름은 답이 되지 않는다(계획 6 검토 수정 — 브라우저로 재현한 것들):
    · 마우스 두 번 누르기의 둘째 누름(click.detail 2 이상)은 하는 일 버튼·[취소]·바탕에서 받지 않는다 — 창을 연 버튼을 두 번 누르면 둘째 누름이
      막 뜬 창에 떨어져 두 번 묻는 창의 둘째 창("정말 지울까요?")까지 보지도 않고 답하거나, 바탕에 떨어져 창이 번쩍 닫혔다. 키보드로 누른 것은
      detail 0이라 그대로다.
    · 창을 열기 전에 누른 Enter(연 쪽이 keydown을 막지 않았으면 그 keypress가 막 포커스를 받은 창 버튼에 간다)는 창 버튼을 누르지 않는다 —
      창이 열린 뒤 새로 누른 Enter(enterDown)만. keypress 처리기는 닫을 때 뗀다.
    · Esc는 창에서 멈춘다 — 아래 #modal-root 창(modal.js·filepicker.js — document의 Esc 처리기)까지 닫지 않는다.
    · 한글 조합 중의 키는 조합 몫 — isComposing만 아니라 keyCode 229(조합 중 키를 그렇게만 알리는 경우)도.
    · 바깥 누르기는 바탕에서 눌렀다 바탕에서 뗀 것만 — 바탕에서 누른 채 창 안에서 떼면 닫지 않는다. 이 규칙(둘째 누름 무시·바탕을 눌러도
      포커스는 창에)은 6단계 최종 검토로 공용 도우미 panel_window.js cancelOnBackdrop에 옮겨 미리보기·파일 고르기 창도 함께 쓴다(동작은 그대로)."""
    show = _fn_body(_read("dialog.js"), "function show(")
    for needle in ('cancel.addEventListener("click", (e) => { if (e.detail > 1) return; finish(false); });',
                   'ok.addEventListener("click", (e) => { if (e.detail > 1) return; finish(true); });',
                   "cancelOnBackdrop(backdrop, () => finish(false));",
                   'if (e.key === "Enter" && !e.repeat) enterDown = true;',
                   'const onPress = (e) => {\n      if (e.key === "Enter" && !enterDown) e.preventDefault();\n    };',
                   'document.addEventListener("keypress", onPress, true);',
                   "e.stopPropagation();\n        finish(false);",
                   "if (e.isComposing || e.keyCode === 229) return;"):
        assert needle in show, f"dialog.js show: {needle!r} 누락"
    backdrop = _fn_body(_read("panel_window.js"), "export function cancelOnBackdrop(")
    for needle in ("if (e.target === backdrop && downOnBackdrop && upOnBackdrop && e.detail <= 1) cancel();",
                   'backdrop.addEventListener("pointerdown", (e) => { downOnBackdrop = e.target === backdrop; });',
                   'backdrop.addEventListener("pointerup", (e) => { upOnBackdrop = e.target === backdrop; });',
                   'backdrop.addEventListener("mousedown", (e) => { if (e.target === backdrop) e.preventDefault(); });',
                   "downOnBackdrop = false;\n    upOnBackdrop = false;\n  });"):
        assert needle in backdrop, f"panel_window.js cancelOnBackdrop: {needle!r} 누락"
    key = show[show.index("const onKey = (e) => {"):show.index("const onPress")]
    assert key.index("e.keyCode === 229) return;") < key.index("enterDown = true;") < key.index('if (e.key === "Escape")'), \
        "조합 중 Enter는 새 Enter가 아니다 — 조합 검사 뒤에 센다"
    assert "let enterDown = false;" in show and show.count("enterDown = true;") == 1, "창마다 새로 — 창이 열린 뒤 누른 Enter만"
    # keydown은 문서의 잡기 단계에서 받는다(창 아래 처리기·연 쪽 처리기보다 먼저) — Esc의 stopPropagation이 아래 창의 처리기를 막는다
    assert 'document.addEventListener("keydown", onKey, true);' in show
    for other in ("modal.js", "filepicker.js"):
        assert 'document.addEventListener("keydown", onKey);' in _read(other), f"{other}: Esc는 document의 거품 단계 — 창이 먼저 멈춘다"


def test_dialog_keeps_focus_inside_and_reads_each_line_apart():
    """창 안의 포커스와 읽기(계획 6 검토 수정):
    · 창 글(제목·본문)을 눌러도 포커스가 body로 떨어지지 않는다 — 창 틀이 tabindex=-1로 받고(테두리 없음), 거기서 Shift+Tab은 끝으로 돈다.
      바탕을 눌러도(mousedown) 포커스는 그대로다.
    · 본문 목록이 창 높이를 넘으면(1024×600에서 긴 목록) 키보드로 굴릴 수 있게 Tab 자리에 넣는다(tabindex 0 — 창 크기가 바뀌어 넘쳐도).
    · 화면 낭독기는 본문 목록(창 설명)을 줄마다 끊어 읽는다 — 문장 끝 부호가 없는 줄 끝에 화면에 안 보이는 ". "(보이는 글은 그대로).
    · 누르지 않았는데 뜨는 창(저장이 끝나 묻는 다시 시작)은 spec.focusCancel로 첫 포커스를 [취소] 쪽에 둔다 — 빨강(danger)과 따로."""
    src = _read("dialog.js")
    show = _fn_body(src, "function show(")
    trap = show[show.index("const trap = (e) => {"):show.index("const onKey")]
    for needle in ("box.tabIndex = -1;", "cancelOnBackdrop(backdrop, () => finish(false));",
                   "if (list.isConnected && list.scrollHeight > list.clientHeight + 1) list.tabIndex = 0;", "fitList();",
                   "resize.observe(list);", "if (resize) resize.disconnect();"):
        assert needle in show, f"dialog.js show: {needle!r} 누락"
    # 바탕을 눌러도(mousedown) 포커스는 그대로 — 공용 도우미(panel_window.js cancelOnBackdrop, 6단계 최종 검토로 옮김)
    assert 'backdrop.addEventListener("mousedown", (e) => { if (e.target === backdrop) e.preventDefault(); });' in \
        _fn_body(_read("panel_window.js"), "export function cancelOnBackdrop(")
    assert show.index("fitList();") < show.index("const quiet = "), "목록을 그린 뒤, 창을 보이기 전에 잰다"
    assert "box.querySelectorAll('[tabindex=\"0\"], input, button')" in trap, "넘친 본문 목록도 Tab 자리(문서 순서 — 목록·입력 칸·버튼)"
    assert "trapTab(e, box, stops);" in trap, "Tab 가두기는 공용 도우미(panel_window.js — 계획 6 마무리)"
    assert "(!inside || document.activeElement === first || document.activeElement === box)" in \
        _fn_body(_read("panel_window.js"), "export function trapTab("), "창 틀에서 Shift+Tab은 끝으로"
    item = _fn_body(src, "function itemEl(")
    assert 'if (!SENTENCE_END.test(li.textContent.trim())) li.append(srOnly(". "));' in item
    assert item.index("li.textContent = item;") < item.index("SENTENCE_END.test") and item.index("li.append(span);") < item.index("SENTENCE_END.test"), \
        "글 하나·이름표 있는 줄 모두 끝에"
    assert re.search(r'^const SENTENCE_END = /\[\.!\?[^\]]*\]\$/;', src, re.M), "문장 끝 부호(. ! ? …)로 끝나면 붙이지 않는다"
    assert 'span.className = "dialog-sr";' in _fn_body(src, "function srOnly(")
    assert "(spec.danger || spec.focusCancel ? cancel : ok).focus();" in show
    assert "ok.classList.add(spec.danger ? \"danger\" : \"accent\");" in show, "focusCancel은 빨강이 아니다(파란 하는 일 버튼 그대로)"


def test_main_and_home_confirms_are_panel_dialogs():
    """계획 6 Task 2 — main.js의 확인 창 여섯(처리 방식 전환·[설정 적용]의 다시 시작·저장 뒤 다시 시작·[변경 취소]·언어 전환·프로그램 종료)과
    홈 [시작] 전 점검은 패널 안 창(dialog.js)이다. 언어 저장 실패는 창이 아니라 사이드바 알림(main.js의 다른 결과와 같은 자리 — 페이지는 그대로).
    창 글은 하려는 일을 묻는 제목·바뀌거나 사라지는 것과 되돌릴 수 있는지·동사 버튼이고, 버리는 일(변경 버리기·언어 바꾸기)은 빨강이다.
    종료는 적용하지 않은 설정 변경이 사라질 때만 빨강이다([지금 업데이트] 창과 같은 규칙 — 6단계 최종 검토, 사용자 대신 정한 결정: 서버·다운로드만
    멈추는 종료는 늘 빨강이라 빨강이 무엇을 잃는지 말하지 못했다). 처리 방식 전환 창의 다시 시작 줄은 다시 시작을 묻는 다른 창과 같은 공용
    restart_cost.js 줄(바꿀 처리 방식 기준 — 끊기는 것·걸리는 시간)이다. 옛 이름 '메인 서버'는 쓰지 않는다(주석도)."""
    main = _read("main.js")
    assert 'import { confirmDialog } from "./dialog.js";' in main
    for gone in ("window.confirm(", "confirm(t(", "alert(", "restartConfirmText", "modeConfirmText", "exitConfirmText", "메인 서버"):
        assert gone not in main, f"main.js: {gone!r} 남음"
    for fn, title, verb, danger in (("restartDialog", "설정을 저장하고 서버를 다시 시작할까요?", "저장하고 다시 시작", False),
                                    ("offerRestartDialog", "서버를 지금 다시 시작할까요?", "지금 다시 시작", False),
                                    ("revertDialog", "적용하지 않은 변경을 버릴까요?", "변경 버리기", True),
                                    ("languageDialog", "언어를 바꿀까요?", "언어 바꾸기", True),
                                    ("exitDialog", "프로그램을 종료할까요?", "종료", False)):
        body = _fn_body(main, f"function {fn}(")
        assert f'title: t("{title}")' in body and f'confirm: t("{verb}")' in body, f"{fn}: 제목·동사 버튼"
        assert ("danger: true" in body) == danger, f"{fn}: 버리는 일만 늘 빨강"
    exit_body = _fn_body(main, "function exitDialog(")
    assert "danger: dirty.isDirty() || unsaved.any()" in exit_body and "focusCancel" not in exit_body, \
        "종료는 적용하지 않은 변경이나 저장하지 않은 입력이 사라질 때만 빨강(첫 포커스 [취소]), 아니면 파랑(첫 포커스 [종료] — 파란 창의 규칙)"
    assert 'if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다."));' in \
        _fn_body(main, "function exitReasons()"), "빨강일 때 창이 무엇이 사라지는지 말한다"
    assert 'cancel: t("나중에 하기")' in _fn_body(main, "function offerRestartDialog(")
    assert "focusCancel: true" in _fn_body(main, "function offerRestartDialog("), "저장이 끝나서 뜨는 창 — 첫 포커스는 [나중에 하기]"
    mode = _fn_body(main, "function modeDialog(")
    # 처리 방식은 [설정 적용]이 저장한다(계획 7) — 창은 바뀌는 결과·다시 시작 여부를 말하고 버튼은 [설정 적용]의 일(저장·저장하고 다시 시작)
    for needle in ('t("대화를 외부 서비스에서 처리하도록 저장할까요?")', 't("대화를 이 컴퓨터에서 처리하도록 저장할까요?")',
                   'confirm: running ? t("저장하고 다시 시작") : t("저장")', "running ? t(",
                   't("\'어디서 대화를 처리할까요?\' 카드에서 언제든 다시 바꿀 수 있습니다.")',
                   'running ? t("저장하면 서버를 다시 시작합니다.") : t("다음에 서버를 켤 때부터 적용됩니다."),',
                   "running && restartCostText(mode),"):
        assert needle in mode, f"modeDialog: {needle} 누락"
    assert "danger" not in mode and "dirty.isDirty()" not in mode and "외부 서비스로 바꾸기" not in mode
    assert "진행 중인 대화·음성이 끊깁니다" not in mode, "끊기는 것·걸리는 시간은 공용 restart_cost.js 줄 하나로(다시 시작을 묻는 창 모두 같은 말)"
    # 페이지를 새로 읽는 창은 사라지는 것을 정직하게 — 적용하지 않은 설정 변경과 저장하지 않은 입력(계획 7 — 있을 때만, 이름까지: reload.js)
    for fn in ("revertDialog", "languageDialog"):
        assert "inputLossLine()" in _fn_body(main, f"function {fn}(")
    lang = main[main.index('getElementById("lang-btn")'):]
    lang = lang[:lang.index("\n});")]
    assert 'report(t("언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요"), "log-error", tErr(err));' in lang
    assert lang.index("if (dirty.isDirty() || unsaved.any()) {") < lang.index("await confirmDialog(languageDialog())")
    mon = _read("tabs/monitoring.js")
    assert 'import { confirmDialog } from "../dialog.js";' in mon and "window.confirm(" not in mon
    start = _fn_body(mon, "function startDialog(")
    assert 't("준비되지 않은 채로 서버를 시작할까요?")' in start and 'confirm: t("그래도 시작")' in start and "danger" not in start
    assert "· " not in start, "창은 본문 목록 — 줄 앞 표시 없이"
    # 대화 모델 줄은 문제 문장(이미 '대화 모델'을 말한다) + 고치는 곳 — "대화 모델: 대화 모델을 고르지 않았습니다"처럼 겹치지 않게, '처음 설정' ②와
    # 같은 문장(외부 서비스면 서비스·키·모델, 이 컴퓨터면 모델 고르기)
    assert "d.model && !d.model.ok && modelProblemLine(d.model)" in start and "대화 모델: {0}" not in mon
    line = _fn_body(mon, "function modelProblemLine(")
    for needle in ('model.mode === "api"', 't("{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"))',
                   't("{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", tMsg(model, "problem"))'):
        assert needle in line, f"modelProblemLine: {needle} 누락"
    card = _read("tabs/monitoring/setup_card.js")
    assert "대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요" in card and "대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요" in card


def test_main_and_home_recheck_after_the_dialog():
    """창이 열린 동안에도 상태 프레임이 온다(브라우저 기본 창과 다르다 — 5d 최종 검토) — 답을 받은 뒤 다시 본다(계획 6):
    처리 방식 전환은 창이 말한 '다시 시작하는지'가 그대로인지(서버가 켜지거나 꺼졌으면 그만둔다)·다시 시작 중·저장 중, [설정 적용]의 다시
    시작은 다시 시작 중·저장 중, 저장 뒤 다시 시작은 이미 다시 시작 중이거나 서버가 꺼졌으면 보내지 않고 알림 한 줄, 홈 [시작]은 그사이
    켜졌으면 다시 켜지 않는다. [변경 취소]·언어·종료는 다시 볼 것이 없는 까닭을 적는다."""
    main = _read("main.js")
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    # 처리 방식이 바뀐 [설정 적용](계획 7) — 창이 말한 '다시 시작하는지'가 그대로인지(서버가 켜지거나 꺼졌으면 저장하지 않는다)·다시 시작 중·저장 중
    order = ["if (mode !== savedMode) {", "const wasRunning = running;", "await confirmDialog(modeDialog(mode))",
             'if (applying || overall === "restarting" || running !== wasRunning) {',
             'report(t("묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요"), "log-warning");',
             "} else if (running && restart) {", "await confirmDialog(restartDialog())", 'if (applying || overall === "restarting") {',
             "applying = true;"]
    assert [click.index(x) for x in order] == sorted(click.index(x) for x in order)
    # 처리 방식 카드의 버튼 이름(첫 전환 안내 카드가 [이 컴퓨터 (그래픽카드)]로 그만두는 길을 말한다)
    pm = _read("tabs/llm/provider_mode.js")
    assert '<button id="llm-mode-local" class="active">${t("이 컴퓨터 (그래픽카드)")}</button>' in pm
    assert '<button id="llm-mode-api">${t("외부 서비스 (API)")}</button>' in pm
    offer = _fn_body(main, "async function offerRestart(")
    order = ["restartSeen = false;", "await confirmDialog(offerRestartDialog(mode))", 'if (overall === "restarting" || !running || restartSeen) {',
             '"/api/server/restart"']
    assert [offer.index(x) for x in order] == sorted(offer.index(x) for x in order)
    for marker in ('getElementById("revert-btn").addEventListener', 'getElementById("lang-btn").addEventListener',
                   'getElementById("exit-btn").addEventListener'):
        part = main[main.index(marker):]
        part = part[:part.index("\n});")]
        assert "// 창이 열린 동안" in part, f"{marker}: 다시 볼 것이 없는 까닭"
    mon = _read("tabs/monitoring.js")
    start = _fn_body(mon, "async function startServer(")
    assert start.index("await confirmDialog(startDialog(d))") < start.index("if (running) return;") < start.index('"/api/server/start"')
    # 점검 응답 전에 [시작]을 두 번 누르면 같은 창이 두 번 줄을 섰다 — 점검·창·시작 요청이 도는 동안은 한 번만('처음 설정' ⑤ [시작]도 같은 길)
    order = ["if (starting) return;\n  starting = true;\n  try {", "await refreshSetup();", "await confirmDialog(startDialog(d))",
             'await callServerApi("/api/server/start", START_FAILED);', "} finally {\n    starting = false;\n  }"]
    assert [start.index(x) for x in order] == sorted(start.index(x) for x in order)
    assert "let starting = false;" in mon and "if (!running) startServer();" in mon


def test_restart_offers_focus_later_first_and_skip_a_restart_that_already_happened():
    """누른 버튼이 아니라 저장·불러오기가 끝나서 뜨는 다시 시작 창 둘(main.js 저장 뒤·profiles.js 불러온 뒤)은 첫 포커스가 [나중에 하기]다
    (spec.focusCancel — 빨강은 아니다): 그 전에 누르던 Enter를 한 번 더 누르면 읽기도 전에 서버를 다시 시작했다(계획 6 검토 — 사용자 대신 정한
    결정). 창이 열린 동안 서버가 다시 시작했다가(restarting) 다시 켜졌으면 저장·불러온 설정은 이미 반영됐다 — [지금 다시 시작]을 눌러도 또 보내지
    않고 한 줄로 알린다(또 보내면 한 번 더 끊긴다). 다시 시작이 새로 시작된 것만 센다(앞 상태가 restarting이 아니었을 때)."""
    main = _read("main.js")
    pf = _read("tabs/character/profiles.js")
    for src, fn in ((main, "function offerRestartDialog("), (pf, "function loadRestartDialog(")):
        body = _fn_body(src, fn)
        assert "focusCancel: true," in body and "danger" not in body and 'cancel: t("나중에 하기")' in body, fn
    status = main[main.index('on("status", (s) => {'):]
    status = status[:status.index("\n});")]
    assert status.index("const was = overall;") < status.index("overall = s.overall") \
        < status.index('if (overall === "restarting" && was !== "restarting") restartSeen = true;')
    offer = _fn_body(main, "async function offerRestart(")
    assert 't("묻는 사이 서버가 다시 시작해 저장한 설정이 이미 반영됐습니다")' in offer
    assert offer.index('!running ? t("묻는 사이 서버가 꺼졌습니다') < offer.index("이미 반영됐습니다") < offer.index('api.post("/api/server/restart")')
    assert 'on("status", (s) => { svc = serviceOf(s, svc); });' in _fn_body(pf, "export function init(")
    service = _fn_body(pf, "function serviceOf(")
    assert 'if (next.overall === "restarting" && (!prev || prev.overall !== "restarting")) restartSeen = true;' in service
    load = _fn_body(pf, "async function loadProfile(")
    order = ["restartSeen = false;", "await confirmDialog(loadRestartDialog())", 'svc && svc.overall === "restarting"', "svc && !svc.running",
             "} else if (restartSeen) {", 't("묻는 사이 서버가 다시 시작해 불러온 설정이 이미 반영됐습니다")', 'api.post("/api/server/restart")']
    assert [load.index(x) for x in order] == sorted(load.index(x) for x in order), "불러온 뒤 다시 시작 — 열 때 잡고, 묻고, 다시 보고, 보낸다"


def test_while_asking_notices_read_plainly_in_english():
    """"묻는 사이 …" 알림(창이 열린 동안 바뀌어 하지 않았다는 줄)의 영어는 'while asking'(서버가 물은 것처럼 읽힌다)이 아니라 창이 열려 있던
    동안이라고 말한다 — 패널 전체(Ui/web/js의 t() 원문과 en.json)에서 같은 말로(계획 6 검토 수정)."""
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        table = {e["ko"]: e["en"] for e in json.load(f)["entries"]}
    asking = {ko: en for ko, en in table.items() if ko.startswith("묻는 사이")}
    used = set()
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                used |= {ko for ko in re.findall(r'\bt\("((?:[^"\\]|\\.)*)"', _read(os.path.relpath(os.path.join(root, n), WEB)))
                         if ko.startswith("묻는 사이")}
    assert used and used == set(asking), f"코드의 '묻는 사이' 문구와 번역 표가 어긋남: {sorted(used ^ set(asking))}"
    for ko, en in asking.items():
        assert "while the question was open" in en and "while asking" not in en, f"{ko!r} → {en!r}"
    assert not any("while asking" in en for en in table.values())


def test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages():
    """[프로그램 종료] 창의 본문 줄과 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)은 네 사유(서버·다운로드·적용하지 않은 변경·저장하지 않은 입력) 모두 같은 문장이다 —
    한국어(test_exit_button_confirms_what_would_be_lost_before_rebase)만 아니라 영어 화면도(en.json의 번역 = 네이티브 창의 영어, 줄 앞 "· " 빼고).
    예전에는 다운로드 줄만 영어를 맞춰 봤다(계획 6 검토 수정)."""
    import openmascotai
    body = _fn_body(_read("main.js"), "function exitReasons()")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        table = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert set(openmascotai.CLOSE_TEXTS["ko"]) == set(openmascotai.CLOSE_TEXTS["en"]) >= {"server", "downloads", "dirty", "unsaved"}
    for reason in ("server", "downloads", "dirty", "unsaved"):
        ko = openmascotai.CLOSE_TEXTS["ko"][reason].removeprefix("· ")
        en = openmascotai.CLOSE_TEXTS["en"][reason].removeprefix("· ")
        assert f't("{ko}")' in body, f"{reason}: 웹 종료 창 줄이 네이티브 창과 다르다"
        assert table.get(ko) == en, f"{reason}: 영어 화면의 종료 창({table.get(ko)!r})과 네이티브 창({en!r})이 다르다"


def test_chat_model_tab_dialogs_and_merged_model_delete_confirm():
    """계획 6 Task 3 — 대화 모델 탭의 확인: [저사양]·[원래대로](폼만 바꾼다 — 빨강 아님, 되돌리는 길), API 키 [삭제](빨강 — 되돌릴 수 없고 다시
    넣어야 한다, [키 저장] 이름은 부르지 않는다 — 저장 방식 단계에서 없어진다), 새 확인 [합친 모델 삭제](스펙 2026-10-13 control-panel-ui §5-3 —
    수 GB·다시 만드는 데 10분 안팎: 지워지는 것·남는 것·되돌릴 수 없음). 창이 열린 동안 합치기가 시작되거나 고른 모델·말투가 바뀌면 지우지 않고
    까닭마다 할 일이 다른 알림 한 줄. 지운 뒤 숨는 버튼의 포커스는 짝 버튼·분할 방식 칸·카드 제목으로(body로 떨어지지 않게).
    6단계 Task 3·4 검토 수정: API 키 [삭제]·[합친 모델 삭제]는 묻는 창과 지우는 요청이 도는 동안 바쁨(두 번째 누름이 창을 하나 더 열지 않게),
    키 [삭제] 뒤 포커스는 답을 받은 지금 꺼진 [삭제]나 body에 있을 때만 키 칸으로(그사이 옮긴 포커스는 그대로), 창 글은 '이 서비스로'·같은 키를
    함께 쓰는 서비스 이름. [합친 모델 만들기]·[모델 폴더 열기]는 disabled가 아니라 바쁨 — disabled면 포커스가 body로 떨어져 합치기가 시작될 때
    renderMerge가 [취소]로 옮길 것이 없었다."""
    pm = _read("tabs/llm/provider_mode.js")
    # [저사양]·[원래대로]는 묻지 않는다(계획 8 — 폼만 바뀌어 되돌릴 수 있다, 공통 설계 §6-2) — 결과 줄이 되돌리는 길을 말한다
    assert 'from "../../dialog.js"' not in pm and "Dialog(" not in pm and "window.confirm(" not in pm
    presets = pm[pm.index('<span id="llm-vram-presets" hidden>'):pm.index("</span>", pm.index('<span id="llm-vram-presets" hidden>'))]
    assert '<button id="llm-low-vram"' in presets and '<button id="llm-vram-restore"' in presets, "[저사양]·[원래대로]는 한 묶음(함께 숨고 함께 보인다)"
    assert "llm-vram-restore\").hidden" not in pm and "llm-low-vram\").hidden" not in pm
    assert 'if (revert) revert.hidden = !isDirty || busy;' in _read("main.js"), "[변경 취소]는 적용하지 않은 변경이 있을 때만 보인다(저장·다시 시작하는 동안은 숨는다)"
    api = _read("tabs/llm/api_view.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in api and "window.confirm(" not in api
    key = _fn_body(api, "function deleteKeyDialog(")
    assert 't("{0} API 키를 지울까요?", presetName(preset))' in key and 'confirm: t("삭제")' in key and "danger: true" in key
    assert "키 저장" not in key, "[키 저장]은 저장 방식 단계(§5-2)에서 없어진다 — 창 글이 부르지 않는다"
    assert "const shared = sharedKeyNames(preset);" in key and 't("같은 키를 쓰는 {0}에서도 키가 지워집니다.", shared.join(", "))' in key
    assert 't("이 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다.")' in key and "외부 서비스로 대화하는 중이면" not in key, \
        "지우는 키를 쓰는 서비스로 대화할 때만 멈춘다"
    assert "keyOf(p) === keyOf(mine)" in _fn_body(api, "function sharedKeyNames("), "서버는 key_preset 자리의 키를 지운다(같은 키를 쓰는 서비스)"
    delete = _fn_body(api, "async function deleteKey(")
    order = ["if (isBusy(del)) return;", "setBusy(del, true);", "await confirmDialog(deleteKeyDialog(preset))", "// 창이 열린 동안",
             "await api.del(", "const now = document.activeElement;",
             'if (del.disabled && (now === del || now === document.body)) document.getElementById("api-key").focus();', "setBusy(del, false);"]
    assert [delete.index(x) for x in order] == sorted(delete.index(x) for x in order), "바쁘면 무시하고, 묻고, 지우고, 그때의 포커스를 본다"
    assert "hadFocus" not in delete, "포커스는 답을 받은 뒤에 본다(요청 전에 잡아 두면 그사이 옮긴 포커스를 빼앗는다)"
    ms = _read("tabs/llm/model_select.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in ms and 'import { isBusy, setBusy } from "../../busy.js";' in ms
    for fn in ("async function startMerge(", "async function openFolder("):
        body = _fn_body(ms, fn)
        assert "isBusy(btn)) return;" in body and "setBusy(btn, true);" in body and "setBusy(btn, false);" in body, fn
        assert ".disabled" not in body, f"{fn}: 누른 버튼을 disabled로 두면 포커스가 body로 떨어진다 — 바쁨(busy.js)으로"
    merged = _fn_body(ms, "async function deleteMerged(")
    order = ["if (!q || isBusy(del)) return;", "setBusy(del, true);", "await confirmDialog(deleteMergedDialog())",
             "if (mergeInfo && mergeInfo.running) {", "if (JSON.stringify(mergeQuery()) !== JSON.stringify(q)) {",
             '"/api/llm/lora-merge/delete"', "setBusy(del, false);"]
    assert [merged.index(x) for x in order] == sorted(merged.index(x) for x in order), "바쁘면 무시하고, 묻고, 다시 보고, 지운다"
    # 할 일의 대괄호는 지금 화면에 있는 버튼만(6단계 최종 검토) — 합치는 동안 [취소]는 보이지만 [합친 모델 삭제]는 숨고, 다시 고른 뒤에도 숨어
    # 있을 수 있다(그 조합의 합친 모델이 없으면)
    assert ('log(t("묻는 사이 합치기가 시작돼 지우지 않았습니다 — 합치기가 끝나거나 [취소]로 멈춘 뒤 다시 지우세요"), '
            '"log-warning");') in merged
    assert ('log(t("묻는 사이 고른 대화 모델이나 캐릭터 말투(LoRA)가 바뀌어 지우지 않았습니다 — 지우려면 그 둘을 다시 고른 뒤 다시 지우세요"), '
            '"log-warning");') in merged
    assert "[합친 모델 삭제]를" not in merged, "숨어 있을 수 있는 버튼을 대괄호로 부르지 않는다"
    assert "줄을 확인한 뒤 다시 누르세요" not in ms, "까닭마다 할 일을 말한다"
    render = _fn_body(ms, "function renderMerge(")
    assert "cancel.hidden = !running;" in render and "del.hidden = !showDelete;" in render and "start.hidden = !showStart;" in render
    ask = _fn_body(ms, "function deleteMergedDialog(")
    for needle in ('title: t("합친 모델을 지울까요?")', 'confirm: t("삭제")', "danger: true", "mergeData.size_text",
                   "원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다.",
                   't("되돌릴 수 없습니다 — 다시 쓰려면 합친 모델을 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다.")',
                   'fallback: document.getElementById("llm-lora-merge-cancel"),'):
        assert needle in ask, f"deleteMergedDialog: {needle} 누락"
    assert "[합친 모델 만들기]" not in ask, "합친 모델이 있는 동안 [합친 모델 만들기]는 화면에 없다(지운 뒤에야 보인다) — 대괄호 없이"
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"]}
    size_en = en["지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일({0})"]
    assert "file ({0}) built from" in size_en and "(LoRA) (" not in size_en, f"영어 크기 줄에 괄호가 겹친다: {size_en!r}"
    assert "27B 모델 기준 10분 안팎" in ms[ms.index("export const MERGE_TITLE"):], "창과 줄 풍선이 같은 기준을 말한다"
    render = _fn_body(ms, "function renderMerge(")
    assert render.index("const had = [start, cancel, del].find((b) => b === document.activeElement);") < render.index("del.hidden = !showDelete;")
    assert "if (had && had.hidden) {" in render
    upd = _fn_body(_read("tabs/llm.js"), "function updateBackendControls(")
    assert upd.index("const had = mergeWrap.contains(document.activeElement);") < upd.index("if (had && mergeWrap.hidden) {")
    assert "if (!split.disabled) split.focus();" in upd


def test_character_and_memory_dialogs_say_what_goes_and_recheck():
    """계획 6 Task 4 — 캐릭터 탭(컨셉 덮기·프로필 저장·같은 이름 덮어쓰기·불러오기·불러온 뒤 다시 시작·프로필 삭제)과 기억 탭(대화 이름 바꾸기 —
    입력 창·대화 삭제·기억 삭제·초기화 두 버튼)은 패널 안 창이다. 지우거나 덮는 창은 빨강·지워지는 것과 남는 것·되돌릴 수 없음, 기억 내용은
    사용자 데이터(data-user-text). 기억 탭은 배경 다시 읽기가 busy를 잡지 않아 창이 열린 동안 목록이 바뀔 수 있다 — 답을 받은 뒤 그 대화·기억이
    아직 목록에 있는지 다시 보고 없으면 그 카드 결과 줄에 알리고 그만둔다. 컨셉 덮기는 창이 열린 동안 서버가 켜져 [컨셉 만들기]가 꺼지면 만들지
    않는다(까닭 줄은 이미 보인다). 프로필을 불러온 뒤 다시 시작은 창이 열린 동안 서버가 꺼졌거나 이미 다시 시작 중이면 보내지 않는다(main.js
    offerRestart와 같다 — 상태 프레임으로 다시 본다).
    6단계 Task 3·4 검토 수정: 컨셉 창이 열린 동안 대화 처리가 외부 서비스로 바뀌면(창은 요금 줄 없이 물었다) 만들지 않고 요금과 다시 누를 버튼을
    알린다. 기억 탭은 창이 열린 동안 표를 다시 그렸으면 바쁨 표시를 지금 그 행의 버튼으로 옮긴다(moveBusy — 떨어진 옛 버튼에 달면 보이는 버튼은
    바쁨이 아니고 다른 행의 누름은 아무 표시 없이 버려진다). [프로필로 저장] 창은 [설정 적용] 뒤 [프로필로 저장]을 다시 누르라고 하고, 불러온 뒤
    다시 시작 창은 main.js의 다시 시작 창과 같은 걸리는 시간 줄(restart_cost.js — 상태 프레임의 저장된 처리 방식)."""
    ch = _read("tabs/character.js")
    # 컨셉 덮기는 묻지 않는다 — [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(계획 8 — test_concept_generation_overwrites_without_asking_and_can_undo_once)
    assert 'from "../dialog.js"' not in ch and "Dialog(" not in ch and "window.confirm(" not in ch
    assert '<button id="ch-concept-undo" hidden>' in ch
    pf = _read("tabs/character/profiles.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in pf and "window.confirm(" not in pf and "confirm(tErr(" not in pf
    for fn, title, verb, danger in (("saveAppliedDialog", "지금 적용된 설정으로 저장할까요?", "적용된 설정으로 저장", False),
                                    ("overwriteDialog", "'{0}' 프로필을 덮어쓸까요?", "덮어쓰기", True),
                                    ("loadDialog", "'{0}' 프로필을 불러올까요?", "불러오기", True),
                                    ("loadRestartDialog", "서버를 지금 다시 시작할까요?", "지금 다시 시작", False),
                                    ("deleteProfileDialog", "'{0}' 프로필을 지울까요?", "삭제", True)):
        body = _fn_body(pf, f"function {fn}(")
        assert f'title: t("{title}"' in body and f'confirm: t("{verb}")' in body, fn
        assert ("danger: true" in body) == danger, f"{fn}: 덮거나 지우는 창만 빨강"
    assert "...reloadLossLines()" in _fn_body(pf, "function loadDialog(")
    assert 't("고친 내용까지 넣으려면 [취소]를 누르고 [설정 적용]을 누른 뒤 [프로필로 저장]을 다시 누르세요.")' in _fn_body(pf, "function saveAppliedDialog(")
    # 다시 시작을 묻는 창 셋은 끊기는 것·걸리는 시간 줄을 한 곳(restart_cost.js — main.js를 import하지 않는다: 순환 없음)에서 같은 말로
    cost = _read("restart_cost.js")
    assert re.findall(r"^import [^\n]*$", cost, re.M) == ['import { t } from "./i18n.js";'] and "export function restartCostText(mode) {" in cost
    assert 'import { restartCostText } from "../../restart_cost.js";' in pf
    assert 'restartCostText(svc ? svc.mode : "local")' in _fn_body(pf, "function loadRestartDialog(")
    assert "진행 중인 대화·음성이 끊깁니다.\"" not in _fn_body(pf, "function loadRestartDialog("), "걸리는 시간을 빼먹은 옛 줄"
    assert 'mode: s.provider_mode === "api" ? "api" : "local"' in _fn_body(pf, "function serviceOf(")
    load = _fn_body(pf, "async function loadProfile(")
    order = ["await confirmDialog(loadRestartDialog())", 'svc && svc.overall === "restarting"', "svc && !svc.running",
             'api.post("/api/server/restart")']
    assert [load.index(x) for x in order] == sorted(load.index(x) for x in order), "불러온 뒤 다시 시작 — 묻고, 서버를 다시 보고, 보낸다"
    assert 'import { on } from "../../ws.js";' in pf and 'on("status", (s) => { svc = ' in _fn_body(pf, "export function init(")
    for fn in ("async function saveProfile(", "async function loadProfile(", "async function deleteProfile("):
        assert "// 창이 열린 동안" in _fn_body(pf, fn), f"{fn}: 다시 볼 것이 없는 까닭(busy가 목록 다시 읽기를 막는다)"
    mem = _read("tabs/memory.js")
    assert 'import { confirmDialog, promptDialog } from "../dialog.js";' in mem
    for gone in ("confirm(t(", "confirm((", "prompt(t(", "cleaned.length > TITLE_MAX"):
        assert gone not in mem, f"memory.js: {gone} 남음"
    rename = _fn_body(mem, "function onRenameSession(")
    order = ["await promptDialog(renameDialog(raw))", "if (next === null) return;", "if (!sessions.some((x) => x.id === s.id)) {",
             "withBusy(button", 'moveBusy("mem-session-grid", s.id, "rename");', "await api.put("]
    assert [rename.index(x) for x in order] == sorted(rename.index(x) for x in order)
    assert "async function onRenameSession(" in mem
    # 그만둔 까닭은 "묻는 사이 … 하지 않았습니다 — 할 일" 꼴(6단계 최종 검토 — 예전 "그 대화는 이미 목록에 없습니다 — 지우지 않았습니다"는 할 일이 없었다)
    assert ('say("session", t("묻는 사이 그 대화가 목록에서 없어져 이름을 바꾸지 않았습니다 — 목록을 확인하세요"), "log-warning");'
            in rename)
    assert ('say("clear", t("묻는 사이 직접 적은 기억이 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요"), "log-warning");'
            in _fn_body(mem, "function onClearUser("))
    assert "이미 목록에 없습니다" not in mem
    for fn, check, line, move in (("function onDeleteSession(", "if (!sessions.some((x) => x.id === s.id)) {",
                                   "묻는 사이 그 대화가 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요",
                                   'moveBusy("mem-session-grid", s.id, "delete");'),
                                  ("function onDelete(", "if (!facts.some((x) => x.id === f.id)) {",
                                   "묻는 사이 그 기억이 목록에서 없어져 지우지 않았습니다 — 목록을 확인하세요", 'moveBusy("mem-grid", f.id, "delete");')):
        body = _fn_body(mem, fn)
        assert body.index("await confirmDialog(") < body.index(check) < body.index(move) < body.index("api.del("), \
            f"{fn}: 묻고, 다시 보고, 바쁨을 지금 그 행의 버튼으로 옮기고, 지운다"
        assert line in body
    # 표 id·동작 이름은 그리는 곳과 같다(행 키는 선택자에 넣지 않고 비교만 — row_focus.js와 같은 규칙)
    assert 'id="mem-session-grid"' in mem and 'id="mem-grid"' in mem
    for act in ('actionButton("rename"', 'actionButton("delete"'):
        assert act in _fn_body(mem, "function sessionRow(")
    assert 'actionButton("delete"' in _fn_body(mem, "function viewRow(")
    row_button = _fn_body(mem, "function rowButton(")
    assert '.find((x) => x.dataset.row === String(row))' in row_button and "data-row=\"${" not in row_button
    move = _fn_body(mem, "function moveBusy(")
    assert move.index("if (!busyButton || busyButton.isConnected) return;") < move.index("setBusy(busyButton, false);") \
        < move.index("busyButton = live;") < move.index("setBusy(live, true);")
    user = _fn_body(mem, "function onClearUser(")
    assert user.index("await confirmDialog(clearUserFinalDialog())") < user.index('if (!facts.some((f) => f.origin === "user")) {') \
        < user.index('clearScope({ scope: "user" })')
    fact = _fn_body(mem, "function deleteFactDialog(")
    assert '{ label: t("지워지는 기억:"), text: f.content, user: true }' in fact and "danger: true" in fact, "기억 내용은 사용자 데이터"
    session = _fn_body(mem, "function deleteSessionDialog(")
    assert "s.id === currentSessionId && t(" in session and "danger: true" in session
    # 되돌릴 수 있는지는 자동 백업 설정대로(6단계 최종 검토 이월 — 자동 백업이 켜져 있으면 서버가 지우기 직전에 백업을 만들고, 만들지 못하면
    # 지우지 않는다: Core/db/sql_sessions.delete_session → auto_backup.before_destructive). 데이터 탭 초기화 창과 같은 말이고, [백업에서 되돌리기]는
    # 이 화면에 없어 카드 이름으로. 꺼져 있거나 읽지 못하면(null) 되돌릴 수 없다고(보수적으로)
    assert ('backupOn ? t("자동 백업이 켜져 있어 지우기 전 데이터가 백업으로 남습니다 — 필요하면 데이터 탭의 \'백업\' 카드에서 되돌릴 수 있습니다.")\n'
            '              : t("되돌릴 수 없습니다.")') in session
    assert "function deleteSessionDialog(s, backupOn) {" in mem
    on_backup = _fn_body(mem, "async function autoBackupOn(")
    assert 'const s = await api.get("/api/backup/settings");' in on_backup and "return Boolean(s && s.enabled);" in on_backup
    assert "} catch (_) {\n    return null;\n  }" in on_backup, "읽지 못하면 모름(null) — 창은 되돌릴 수 없다고 말한다"
    delete_session = _fn_body(mem, "function onDeleteSession(")
    order = ["return withBusy(button, async () => {", "const backupOn = await autoBackupOn();",
             "await confirmDialog(deleteSessionDialog(s, backupOn))", 'out.code === "backup_failed"']
    assert [delete_session.index(x) for x in order] == sorted(delete_session.index(x) for x in order), \
        "묻기 전에(바쁨 안에서) 자동 백업 설정을 읽고, 그 값으로 창 글을 만들고, 백업을 못 만들어 서버가 거절하면 그 사유를 알린다"
    assert 'auto_backup.before_destructive("delete-session")' in _read_core("db/sql_sessions.py"), "서버도 지우기 직전에 백업한다"
    assert 'if not ui_prefs.auto_backup_settings()["enabled"]:\n        return None' in _read_core("db/auto_backup.py"), \
        "꺼져 있으면 백업 없이 지운다(창이 '되돌릴 수 없습니다'라고 말하는 경우)"
    assert '@router.get("/api/backup/settings")' in _read_core("manager/routes/maintenance.py") and \
        'await api.get("/api/backup/settings")' in _read("tabs/sql/auto_backup.js"), \
        "창이 읽는 설정은 데이터 탭 '자동 백업' 카드와 같은 GET /api/backup/settings"
    for fn in ("clearExtractedDialog", "clearUserDialog", "clearUserFinalDialog"):
        assert "danger: true" in _fn_body(mem, f"function {fn}("), fn
    assert 'confirm: t("계속하기")' in _fn_body(mem, "function clearUserDialog(") and 'confirm: t("모두 지우기")' in _fn_body(mem, "function clearUserFinalDialog(")


def test_download_cancel_and_access_code_dialogs():
    """계획 6 Task 5 — 받은 만큼 있는 받기 [취소](빨강 — 받은 만큼 지워질 수 있다, 버튼은 [계속 받기]·[받기 취소]로 창의 취소와 갈린다)와 접속 코드
    [새로 만들기](이미 켜져 있을 때)·[끄기](빨강 — 지금 코드가 지워짐·다시 켜는 길)는 패널 안 창이다. 받기는 창이 열린 동안에도 진행 메시지가 와서
    끝나거나 실패하거나 멈출 수 있다 — 답을 받은 뒤 아직 받는 중인지 다시 보고, 아니면 취소를 보내지 않고 "묻는 사이 … 하지 않았습니다 — 할 일"
    한 줄(어느 쪽인지는 줄이 말한다 — 검토 수정: 예전 "그사이 끝나"는 실패·멈춤에도 '끝나'라 했고 할 일이 없었다). 그때 숨은 [취소] 대신
    포커스는 그 줄의 [받기]·[다시 받기](fallback). [끄기] 창의 다시 켜는 길은 대괄호 없이 — 그 버튼([만들기])은 끈 뒤에야 화면에 나온다."""
    lib = _read("tabs/library.js")
    assert 'import { confirmDialog } from "../dialog.js";' in lib and "window.confirm(" not in lib
    start = lib.index('cancel.addEventListener("click"')
    cancel = lib[start:lib.index("\n  });", start)]
    order = ["await confirmDialog(cancelDownloadDialog(key, received, start))", "if (!(rowState.get(key) || {}).running) {",
             "setBusy(cancel, true);", "/cancel`"]
    assert [cancel.index(x) for x in order] == sorted(cancel.index(x) for x in order), "묻고, 아직 받는 중인지 다시 보고, 보낸다"
    assert 'log(t("{0} 받기가 묻는 사이 멈춰 취소하지 않았습니다 — 줄의 상태를 확인하세요", rowTitle(key)), "log-warning");' in cancel
    assert "그사이" not in cancel
    ask = _fn_body(lib, "function cancelDownloadDialog(")
    for needle in ('title: t("{0} 받기를 취소할까요?", rowTitle(key))', 'confirm: t("받기 취소")', 'cancel: t("계속 받기")', "danger: true",
                   "fallback: start", 't("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received))'):
        assert needle in ask, f"cancelDownloadDialog: {needle} 누락"
    remote = _read("tabs/devices/remote.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in remote and "window.confirm(" not in remote
    rotate = _fn_body(remote, "function rotateTokenDialog(")
    assert 'title: t("접속 코드를 새로 만들까요?")' in rotate and 'confirm: t("새로 만들기")' in rotate and "danger: true" in rotate
    assert "이미 연결된 기기는 그대로지만" in rotate, "이미 연결된 기기는 다시 접속할 때까지 그대로다(머리 주석과 같은 사실)"
    off = _fn_body(remote, "function tokenOffDialog(")
    for needle in ('title: t("접속 코드를 끌까요?")', 'confirm: t("끄기")', "danger: true", "savedAllow === true", "allow && t(",
                   'items: [t("지금 코드는 지워집니다."),', 't("다시 켜려면 새 코드를 만들어 다른 기기에 넣어야 합니다.")'):
        assert needle in off, f"tokenOffDialog: {needle} 누락"
    assert "[만들기]" not in off and "[새로 만들기]" not in off, "창 안의 대괄호는 지금 화면의 버튼만 — [만들기]는 끈 뒤에 나온다"
    for fn in ("async function createToken(", "async function turnTokenOff("):
        body = _fn_body(remote, fn)
        assert body.index("await confirmDialog(") < body.index("// 창이 열린 동안") < body.index("lockCodeButtons(true);"), fn


def test_data_and_update_dialogs_say_what_goes_and_recheck():
    """계획 6 Task 6 — 데이터 탭([백업에서 되돌리기]·[대화 기록 모두 지우기]·[서버 설정 처음으로] — 둘은 창 두 번, 개발자 도구의 serverSettings 칸
    저장·[선택 행 삭제])과 업데이트 탭([지금 업데이트])은 패널 안 창이다. 첫 창은 지워지거나 바뀌는 것·남는 것·지우기 전 백업(꺼져 있으면 노란 줄),
    마지막 창은 되돌릴 수 있는지를 정직하게(자동 백업이 켜져 있으면 백업에서 되돌릴 수 있다, 아니면 없다 — 예전 둘째 창은 늘 "되돌릴 수 없습니다").
    새로 읽는 일의 창은 dirty.js가 아는 것만 말한다([설정 적용]을 누르지 않은 설정 변경). 답을 받은 뒤 다시 본다 — 되돌리기는 서버가 켜져 게이트가
    닫혔거나 다른 작업이 시작됐으면 할 일 한 줄, 지우기·처음으로는 refuseWhileBusy, 개발자 도구는 그사이 표를 다시 읽었으면(칸이 사라짐·고른 행이
    바뀜) 옛 칸·행이라 하지 않는다, 업데이트는 그사이 업데이트가 시작됐거나(진행 카드로 안내) 버튼이 꺼졌거나 창이 보인 새 버전이 바뀌었으면
    시작하지 않는다.
    검토 수정(Task 5·6·7): 둘째 창 제목은 무엇을 하는지 말한다(화면 낭독기는 제목과 되돌리기 줄만 읽는다)·줄 맨 앞(followUp). [서버 설정
    처음으로] 창은 코드가 실제로 하는 것만 — 다른 기기에서 접속 허용도 꺼지고(설정 표의 주소 칸), 접속 코드·API 키(따로 저장)·저장해 둔
    캐릭터는 남는다. 성공 줄은 지우기 전 자동 백업 파일 이름(서버가 그 백업 없이는 하지 않는다). [지금 업데이트] 창은 적용하지 않은 변경이
    사라지면 빨강, 아직 화면에 없는 진행 카드의 [취소]를 대괄호로 부르지 않는다. 개발자 도구 설정 칸은 저장하는 동안 disabled가 아니라 읽기
    전용(포커스를 든 칸이 꺼지면 body로 떨어진다)."""
    sql = _read("tabs/sql.js")
    assert 'import { confirmDialog } from "../dialog.js";' in sql and "window.confirm(" not in sql and "backupLine" not in sql
    imp = _fn_body(sql, "async function onImportFile(ev)")
    order = ["if (refuseImport(importBtn)) return;            //", "await confirmDialog(restoreBackupDialog(file.name))",
             "if (refuseImport(importBtn)) return;\n  busy = true;"]
    assert [imp.index(x) for x in order] == sorted(imp.index(x) for x in order), "고른 뒤·묻고 난 뒤 게이트·바쁨을 다시 보고, 되돌린다"
    for fn, first, final in (("async function onClearLogs()", "clearLogsDialog()", "clearLogsFinalDialog()"),
                             ("async function onResetSettings()", "resetSettingsDialog()", "resetSettingsFinalDialog()")):
        body = _fn_body(sql, fn)
        order = [f"await confirmDialog({first})", f"await confirmDialog({final})", 'if (refuseWhileBusy(button, "sql-reset")) return;\n  busy = true;']
        assert [body.index(x) for x in order] == sorted(body.index(x) for x in order), f"{fn}: 두 번 묻고 다시 본다"
    restore = _fn_body(sql, "function restoreBackupDialog(")
    # 되돌리기는 데이터 파일을 통째로 바꿔 먼저 저장한 입력도 사라진다 — 입력을 남기는 길("먼저 저장하세요")은 말하지 않는다(계획 7 검토 수정)
    for needle in ('title: t("백업에서 되돌릴까요?")', '{ label: t("고른 파일:"), text: fileName, user: true }',
                   "...reloadLossLines({ keepHint: false })", 'confirm: t("되돌리기")', "danger: true"):
        assert needle in restore, f"restoreBackupDialog: {needle} 누락"
    for fn in ("clearLogsDialog", "resetSettingsDialog"):
        body = _fn_body(sql, f"function {fn}(")
        assert "backupItem()" in body and 'confirm: t("계속하기")' in body and "danger: true" in body, fn
    assert "...reloadLossLines()" in _fn_body(sql, "function resetSettingsDialog(")
    assert "reloadLossLines" not in _fn_body(sql, "function clearLogsDialog("), "대화 기록 지우기는 페이지를 새로 읽지 않는다"
    for fn, verb, title in (("clearLogsFinalDialog", "모두 지우기", "대화 기록을 정말 모두 지울까요?"),
                            ("resetSettingsFinalDialog", "처음으로 되돌리기", "서버 설정을 정말 처음으로 되돌릴까요?")):
        body = _fn_body(sql, f"function {fn}(")
        assert "items: [undoLine()]" in body and f'confirm: t("{verb}")' in body and "danger: true" in body, fn
        assert f'title: t("{title}")' in body and "followUp: true" in body, f"{fn}: 무엇을 하는지 말하는 제목·줄 맨 앞"
    for fn in ("clearLogsDialog", "resetSettingsDialog"):
        assert "followUp" not in _js_code(_fn_body(sql, f"function {fn}(")), f"{fn}: 첫 창은 줄 끝에 선다"
    reset = _fn_body(sql, "function resetSettingsDialog(")
    lines = ['t("처음으로 돌아가는 것: 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉을 포함한 서버 설정 전부")',
             "t(\"다른 기기에서 접속 허용도 꺼져 다른 기기에서는 접속할 수 없게 됩니다 — 다시 쓰려면 '기기 연결' 탭에서 허용하세요.\")",
             't("남는 것: 대화 기록·기억·저장해 둔 캐릭터·외부 서비스 API 키·접속 코드")', "backupItem(), ...reloadLossLines()"]
    assert [reset.index(x) for x in lines] == sorted(reset.index(x) for x in lines), "처음으로 돌아가는 것 → 다른 기기 접속 → 남는 것 → 백업"
    # 창의 말이 서버 코드와 같다 — 처음으로 되돌리기는 설정 표(serverSettings)만 지우고 다시 채운다: 다른 기기 접속은 그 표의 주소 칸
    # (메인·음성 파일 서버 — 처음 값은 이 컴퓨터만), 접속 코드·API 키는 표 밖(secrets), 대화·기억·저장해 둔 캐릭터는 다른 표
    from Core.db.sql_schema import EXPECTED_SCHEMA
    settings_cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    for col in ("main_server_host", "audio_server_host"):
        assert settings_cols[col] == "TEXT DEFAULT '127.0.0.1'", f"{col}: 처음 값은 이 컴퓨터만 — 창이 '다른 기기에서 접속 허용도 꺼져'라고 말한다"
    assert not [c for c in settings_cols if re.search(r"access_token|api_key|secret", c)], "접속 코드·API 키는 설정 표에 없다 — 창이 '남는 것'이라 말한다"
    secrets_src = _read_core("runtime/secrets.py")
    assert "def set_access_token(" in secrets_src and '"api_keys"' in secrets_src, "접속 코드·API 키는 따로(secrets) 저장한다"
    assert {"logs", "memoryFacts", "memoryState", "characterProfiles"} <= set(EXPECTED_SCHEMA), "남는 것은 다른 표"
    reset_core = _read_core("db/sql.py")
    reset_fn = reset_core[reset_core.index("    def reset_settings(self)"):reset_core.index("    def delete_all_logs(self)")]
    assert re.findall(r'cur\.execute\("([A-Z]+ [A-Z]+ \w+)', reset_fn) == ["DELETE FROM serverSettings", "INSERT INTO serverSettings"]
    # 성공 줄은 지우기 전 자동 백업 파일 이름까지(서버가 그 백업 없이는 하지 않는다 — Core/db/auto_backup.BackupFailed)
    clear_fn = _fn_body(sql, "async function onClearLogs()")
    assert ('out.backup ? t("대화 기록을 모두 지웠습니다 — 지우기 전 백업: {0}", out.backup) : t("대화 기록을 모두 지웠습니다")' in clear_fn)
    assert '(out.backup ? " " + t("처음으로 되돌리기 전 백업: {0}", out.backup) : "")' in _fn_body(sql, "async function onResetSettings()")
    # 기억 탭 대화 [삭제]도 같은 서버 규칙(지우기 전 백업 없이는 지우지 않는다) — 그 거절은 서버의 쉬운 사유가 결과 줄, 원문은 '▸ 자세히'
    mem_delete = _fn_body(_read("tabs/memory.js"), "function onDeleteSession(")
    order = ['if (!out.ok && out.code === "backup_failed") {', 'say("session", tMsg(out, "error"), "log-error", [tMsg(out, "tech")]);',
             'say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));']
    assert [mem_delete.index(x) for x in order] == sorted(mem_delete.index(x) for x in order)
    undo = _fn_body(sql, "function undoLine(")
    assert "autoBackupOn ?" in undo and "[백업에서 되돌리기]" in undo and "되돌릴 수 없습니다 — 마지막 확인입니다." in undo
    assert "warn: autoBackupOn === false" in _fn_body(sql, "function backupItem(") and "return note ? " in _fn_body(sql, "function backupItem(")
    browser = _read("tabs/sql/browser.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in browser and "window.confirm(" not in browser
    edit = _fn_body(browser, "function beginEdit(")
    order = ["await confirmDialog(settingsCellDialog())", "if (!ta.isConnected || gridTable !== SETTINGS_TABLE || locked()) {",
             "ta.readOnly = true;", 'ta.setAttribute("aria-busy", "true");', "await saveCell(", "ta.readOnly = false;",
             'ta.removeAttribute("aria-busy");']
    assert [edit.index(x) for x in order] == sorted(edit.index(x) for x in order), "묻고, 그 칸이 아직 있는지 다시 보고, 읽기 전용으로 저장한다"
    assert "ta.disabled" not in edit, "포커스를 든 칸을 disabled로 두면 포커스가 body로 떨어진다"
    assert "if (saving) {" in edit and edit.index("if (saving) {") < edit.index('if (ev.key === "Escape") { cancel(); return; }'), \
        "저장하는 동안의 Enter·Esc는 받지 않는다(읽기 전용 칸도 키는 받는다)"
    row = _fn_body(browser, "async function onDeleteRow(")
    order = ["const pk = selectedPk;", "await confirmDialog(deleteRowDialog(pk))", 'if (selectedPk !== pk || gridTable !== "logs" || locked()) {',
             "setBusy(button, true);"]
    assert [row.index(x) for x in order] == sorted(row.index(x) for x in order)
    assert "pk=" not in _fn_body(browser, "function deleteRowDialog(") and "danger: true" in _fn_body(browser, "function deleteRowDialog(")
    assert "danger: true" in _fn_body(browser, "function settingsCellDialog("), "저장해도 적용하지 않은 변경·저장하지 않은 입력을 잃는다"
    upd = _read("tabs/update.js")
    assert 'import { confirmDialog } from "../dialog.js";' in upd and "window.confirm(" not in upd
    apply_fn = _fn_body(upd, "async function onApply()")
    order = ["const asked = lastStatus.latest;", "await confirmDialog(applyDialog())", "if (updating()) {",
             "'업데이트하는 중' 카드에서 진행을 확인하세요", "if (isBusy(btn) || btn.disabled) {\n    say(", "'최신 버전' 줄을 확인하세요",
             "if (lastStatus.latest !== asked) {", "[지금 업데이트]를 다시 누르세요", "disp(lastStatus.latest)", "setBusy(btn, true);"]
    assert [apply_fn.index(x) for x in order] == sorted(apply_fn.index(x) for x in order), \
        "창이 보인 새 버전을 적어 두고, 묻고, 이미 업데이트하는 중·버튼이 꺼짐·새 버전이 바뀜을 다시 보고, 시작한다"
    ask = _fn_body(upd, "function applyDialog()")
    assert 'title: t("지금 업데이트할까요?")' in ask and 'confirm: t("지금 업데이트")' in ask
    assert "danger: dirty.isDirty() || Boolean(inputs)," in ask, "적용하지 않은 변경이나 저장하지 않은 입력이 사라지면 빨강(첫 포커스는 [취소])"
    assert "t(\"받는 동안에는 '업데이트하는 중' 카드에서 멈출 수 있습니다.\")" in ask and "[취소]" not in ask, \
        "받는 동안 멈추는 길 — 진행 카드와 그 [취소]는 받기가 시작돼야 화면에 나오므로 대괄호 없이 카드 이름만"


# 패널 안 창으로 묻는 곳(계획 6) — 파일마다 창을 여는 수(합계도 이 표에서 센다). 새 창을 더하거나 빼면 이 표와 실측 점검표(DIALOG_CHECKLIST)를
# 함께 고친다(브라우저 기본 창을 바꾸고 합친 모델 삭제 확인을 더한 것 — main.js의 언어 저장 실패 alert는 창이 아니라 사이드바 알림이 됐다).
# 계획 7: 처리 방식 창은 [설정 적용]으로 옮겼고(수는 그대로), [설정 적용]을 막은 숨은 고급 칸의 창(main.js hiddenFieldDialog)과 저장하지 않은
# 입력을 두고 탭을 떠날 때의 창(leaveTabDialog)을 더했다(그 실측은 계획 7 문서 docs/superpowers/plans/2026-10-16-control-panel-7-save-model.md의
# 실측 점검표). 7단계 최종 검토: 실패 카드의 [다시 시도]가 사라질 것(적용하지 않은 변경·저장하지 않은 입력)이 있으면 묻는 창(main.js retryDialog)을
# 더했다(문구는 기본 화면 문구 게이트 test_dialog_texts_have_no_dev_terms가 함께 본다 — 브라우저 실측은 그 커밋의 보고)
# 계획 8: 되돌릴 수 있는 세 동작([저사양]·[원래대로] — provider_mode.js 2, 컨셉 덮기 — character.js 1)은 창을 없앴다(공통 설계 §6-2 "확인은
# 되돌릴 수 없는 동작에만"). 지우기 셋([대화 기록 모두 지우기]·[서버 설정 처음으로]·기억 초기화)의 두 번 묻는 창은 그대로다.
DIALOG_SITES = {"main.js": 9, "tabs/monitoring.js": 1, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
                "tabs/character/profiles.js": 5, "tabs/memory.js": 6, "tabs/library.js": 1, "tabs/devices/remote.js": 2,
                "tabs/sql.js": 5, "tabs/sql/browser.js": 2, "tabs/update.js": 1}
DIALOG_CHECKLIST = "docs/superpowers/plans/2026-10-16-control-panel-6-dialogs.md Task 7 Step 8(창마다 열어 보는 실측 점검표)"


def _web_js_files():
    """Ui/web/js 아래 JS 파일 — WEB 기준 상대 경로(/)."""
    out = []
    for root, _dirs, names in os.walk(WEB):
        out += [os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/") for n in names if n.endswith(".js")]
    return sorted(out)


def _template_stub(piece):
    """템플릿 글 조각 → 이음매만(여는 `·식을 닫는 } + 식을 여는 ${·닫는 `) — 글은 걷고 ${…} 식은 코드로 이어지게."""
    end = "${" if piece.endswith("${") else ("`" if piece.endswith("`") and len(piece) > 1 else "")
    return piece[0] + end


def _js_code(src, keep_strings=False):
    """주석과 글자열·정규식 리터럴을 걷어낸 JS — 호출만 남긴다. 한 번에 읽는다(_js_spans): 글자열 안의 "//"·"/*"나 정규식 안의 "//"가 그 뒤
    코드를 지우지 않고, 템플릿의 ${…} 식은 코드로 남는다. keep_strings면 글자열·템플릿 글은 그대로 두고 주석만 걷는다(대괄호로 꺼내는 이름
    window["confirm"]을 볼 때)."""
    out, pos = [], 0
    for start, end, kind in _js_spans(src):
        out.append(src[pos:start])
        piece = src[start:end]
        if kind == "comment":
            out.append(" " if piece.startswith("/*") else "")
        elif keep_strings and kind != "regex":
            out.append(piece)
        elif kind == "str":
            out.append(piece[0] * 2)
        elif kind == "regex":
            out.append("/r/")
        else:
            out.append(_template_stub(piece))
        pos = end
    out.append(src[pos:])
    return "".join(out)


# 브라우저 기본 창(confirm·prompt·alert)으로 가는 길 — 그냥 부르기·옵셔널 부르기(다른 객체의 같은 이름 메서드 obj.confirm(·창 글의 confirm: 키와
# 패널 안 창 confirmDialog(는 빼고), 전역 객체로 꺼내기(window·self·globalThis·top·parent·frames — 부르지 않고 꺼내 두는 것도), 구조 분해로
# 꺼내기, 다른 이름에 두기, .call·.apply·.bind. 전역 객체에서 대괄호로 꺼내기(window["confirm"])는 글자열을 남긴 코드에서 본다
# (_NATIVE_DIALOG_KEY — 다른 객체의 obj["confirm"]은 그 객체의 값이라 뺀다)
_NATIVE_NAMES = r"(?:confirm|prompt|alert)"
_NATIVE_GLOBALS = r"(?:window|self|globalThis|top|parent|frames)"
_NATIVE_DIALOG_PATTERNS = (
    ("부르기", re.compile(r"(?<![\w$.])%s\s*(?:\?\.\s*)?\(" % _NATIVE_NAMES)),
    ("전역 객체로 꺼내기", re.compile(r"\b%s\s*(?:\?\.|\.)\s*%s\b" % (_NATIVE_GLOBALS, _NATIVE_NAMES))),
    ("구조 분해로 꺼내기", re.compile(r"\{[^{}]*\b%s\b[^{}]*\}\s*=\s*%s\b" % (_NATIVE_NAMES, _NATIVE_GLOBALS))),
    ("다른 이름에 두기", re.compile(r"=\s*%s\s*[;\n]" % _NATIVE_NAMES)),
    (".call·.apply·.bind", re.compile(r"(?<![\w$.])%s\s*\.\s*(?:call|apply|bind)\b" % _NATIVE_NAMES)),
)
_NATIVE_DIALOG_KEY = re.compile(r"\b%s\s*(?:\?\.\s*)?\[\s*([\"'`])%s\1\s*\]" % (_NATIVE_GLOBALS, _NATIVE_NAMES))


def _native_dialog_hits(src):
    """JS 원문에서 브라우저 기본 창으로 가는 곳 [(규칙, 찾은 글)] — 주석·글자열은 빼고 본다(대괄호 이름만 글자열을 남겨서)."""
    code = _js_code(src)
    hits = [(name, m.group(0)) for name, pattern in _NATIVE_DIALOG_PATTERNS for m in pattern.finditer(code)]
    hits += [("대괄호로 꺼내기", m.group(0)) for m in _NATIVE_DIALOG_KEY.finditer(_js_code(src, keep_strings=True))]
    return hits


# 검토(계획 6 Task 7)가 찾아낸, 예전 게이트(정규식을 차례로 돌린 주석·글자열 걷기 + "window." 하나)를 비켜 간 꼴 — 이제 모두 잡는다
NATIVE_DIALOG_BYPASSES = {
    "window.confirm": 'if (!window.confirm("x")) return;',
    "그냥 alert": 'alert ("x");',
    "globalThis.confirm": 'if (!globalThis.confirm("x")) return;',
    "self.alert": 'self.alert("x");',
    "top.prompt": 'const v = top.prompt("x");',
    "parent.confirm": "parent.confirm('x');",
    "window['confirm']": 'if (!window["confirm"]("x")) return;',
    "window?.['alert']": "window?.['alert']('x');",
    "꺼내 두기": 'const ask = window.confirm; if (!ask("x")) return;',
    "그냥 이름 꺼내 두기": "const ask = confirm;\nask('x');",
    "구조 분해": 'const { confirm: ask } = window; ask("x");',
    "구조 분해(같은 이름)": "const { alert } = globalThis;",
    "템플릿 식": 'const s = `${confirm("x") ? 1 : 0}`;',
    "옵셔널 부르기": 'confirm?.("x");',
    "window?.confirm": 'window?.confirm("x");',
    "쉼표 부르기": '(0, window.confirm)("x");',
    "window.confirm.call": 'window.confirm.call(window, "x");',
    "prompt.apply": 'prompt.apply(null, ["x"]);',
    "// 든 글자열 뒤": 'const u = "a//b"; if (!confirm("x")) return;',
    "/* 든 글자열 뒤": 'const g = "src/*.js"; if (!confirm("x")) return; const h = "*/";',
    "// 든 정규식 뒤": 'const re = /https?:\\/\\//; if (!confirm("x")) return;',
    "따옴표 든 주석 뒤": "// it's\nconfirm(\"x\");",
}
# 기본 창이 아닌 것 — 창 글의 버튼 이름(confirm: 키)·다른 객체의 같은 이름·패널 안 창·글자열과 주석·dialog.js의 입력 창 여부 이름(prompt)
NATIVE_DIALOG_LOOKALIKES = {
    "창 글의 버튼 이름": 'return { title: t("x"), confirm: t("삭제"), cancel: t("취소"), danger: true };',
    "다른 객체의 같은 이름": "spec.confirm(); this.prompt(x); const p = entry.prompt;",
    "패널 안 창": "if (!(await confirmDialog(xDialog()))) return; const v = await promptDialog(yDialog());",
    "글자열·주석": '// confirm("x")\n/* alert("y") */ const s = "prompt(z)"; const u = `alert(1)`; const k = obj["confirm"];',
    "입력 창 여부 이름": "function show(spec, prompt) { const value = prompt ? 1 : 0; if (prompt) { input.focus(); } enqueue(spec, prompt); }",
    "역할 이름": 'box.setAttribute("role", prompt ? "dialog" : "alertdialog");',
    "나누기와 정규식": "const half = total / 2; const re = /[/]confirm\\(/g; const r = a / b / c;",
}


def test_native_dialog_gate_catches_every_known_bypass():
    """브라우저 기본 창 게이트(아래 test_no_native_browser_dialogs_left)의 힘을 고정한다 — 검토가 찾아낸 우회(전역 객체·대괄호·꺼내 두기·구조
    분해·템플릿 식·옵셔널 부르기·.call, 글자열의 "//"·"/*"나 정규식의 "//" 뒤에 숨기)는 모두 잡고, 기본 창이 아닌 같은 낱말(창 글의 confirm: 키·
    다른 객체의 메서드·패널 안 창·글자열·주석·dialog.js의 prompt 이름)은 잡지 않는다."""
    missed = [name for name, src in NATIVE_DIALOG_BYPASSES.items() if not _native_dialog_hits(src)]
    assert not missed, f"게이트가 비켜 간 꼴: {missed}"
    wrong = {name: _native_dialog_hits(src) for name, src in NATIVE_DIALOG_LOOKALIKES.items() if _native_dialog_hits(src)}
    assert not wrong, f"기본 창이 아닌데 잡았다: {wrong}"
    # 한 번에 읽는지 — 템플릿 ${…} 식은 코드로 남고, 글자열 안의 "/*"는 주석을 열지 않는다
    assert _js_code('const a = `x ${f("y")} z`; g("/*"); h();') == 'const a = `${f("")}`; g(""); h();'
    assert _js_code("const re = /a\\/\\/b/g; k(); // c") == "const re = /r/; k(); "


def test_no_native_browser_dialogs_left():
    """스펙 2026-10-13 control-panel-ui §9-2 — 브라우저 기본 창 0건: Ui/web/js 어디에도 confirm·prompt·alert로 가는 길이 없다(부르기·전역 객체로
    꺼내기·대괄호·구조 분해·다른 이름에 두기·.call — 위 test_native_dialog_gate_catches_every_known_bypass가 고정한 규칙, 주석·글자열은 빼고 본다).
    확인·입력은 패널 안 창(dialog.js confirmDialog·promptDialog)이고, 페이지를 떠날 때의 브라우저 자체 경고(beforeunload)는 그대로다(main.js —
    브라우저가 띄우는 창이라 대신할 수 없다). dialog.js 머리 주석의 "confirm·prompt·alert"는 주석이라 빠진다."""
    found = [f"{rel}: [{name}] {text}" for rel in _web_js_files() for name, text in _native_dialog_hits(_read(rel))]
    assert not found, "브라우저 기본 창이 남았다 — dialog.js의 패널 안 창으로:\n" + "\n".join(found)
    assert "confirm·prompt·alert" in _read("dialog.js"), "주석에 적힌 이름은 게이트가 걸지 않는다(위 검사가 통과한 까닭)"
    main = _read("main.js")
    assert 'window.addEventListener("beforeunload", (e) => {' in main and 'e.returnValue = "";' in main, "떠날 때 경고는 브라우저 것 그대로"


def test_every_dialog_site_is_counted_and_every_builder_used():
    """패널 안 창을 여는 곳은 파일마다 위 표(DIALOG_SITES)만큼 — 다른 파일에 새 창이 생기거나 수가 바뀌면 여기서 알고 실측 점검표(DIALOG_CHECKLIST)·
    문구 게이트를 함께 본다. 여는 곳은 주석·글자열을 걷어낸 코드의 confirmDialog(·promptDialog( 전부(await 꼴이 아니어도 — .then·return으로
    넘겨도 센다). 창 글 만들기 함수(…Dialog)는 파일마다 본다(검토 수정 — 이름으로 모으면 다른 파일의 같은 이름이 쓰이지 않는 창 글을 가렸다):
    그 파일에서 모두 창으로 열리고, 그 파일의 창은 모두 그 파일의 창 글 만들기 함수를 연다."""
    counts, problems = {}, []
    for rel in _web_js_files():
        if rel == "dialog.js":
            continue
        src = _read(rel)
        code = _js_code(src)
        calls = len(re.findall(r"\b(?:confirmDialog|promptDialog)\s*\(", code))
        if calls:
            counts[rel] = calls
        opened = set(re.findall(r"\b(?:confirmDialog|promptDialog)\s*\(\s*(\w+)\s*\(", code))
        defined = set(re.findall(r"^(?:export )?function (\w+Dialog)\(", src, re.M))
        problems += [f"{rel}: {name}()을 여는 곳이 없다(쓰이지 않는 창 글)" for name in sorted(defined - opened)]
        problems += [f"{rel}: {name}() — 이 파일의 창 글 만들기 함수가 아니다" for name in sorted(opened - defined)]
    total = sum(DIALOG_SITES.values())
    assert counts == DIALOG_SITES, (f"창을 여는 곳이 바뀌었다(표 {total}곳 → 지금 {sum(counts.values())}곳) — {counts}\n"
                                    f"DIALOG_SITES와 {DIALOG_CHECKLIST}를 함께 고친다")
    assert not problems, "\n".join(problems)


def test_second_step_of_a_two_step_confirm_goes_to_the_front_of_the_queue():
    """두 번 묻는 창의 둘째 창은 줄 맨 앞에 선다(검토 수정 — 첫 창이 떠 있는 동안 줄을 선 다른 창, 예: 저장이 끝나 묻는 다시 시작이 첫 창과
    둘째 창 사이에 끼었다). 같은 함수 안에서 창을 연 바로 다음(그 사이 다른 await 없이) 또 창을 여는 곳을 모두 찾아, 둘째 창 글 만들기 함수가
    followUp: true를 단다 — 첫 창은 달지 않는다. dialog.js는 followUp이면 줄 맨 앞(unshift)에 세우고, 창이 닫히면 다음 창을 한 박자 뒤
    (setTimeout 0)에 연다 — 답을 받은 쪽이 곧바로 여는 둘째 창이 그 사이 줄을 설 틈."""
    pairs = []
    for rel in _web_js_files():
        if rel == "dialog.js":
            continue
        src = _read(rel)
        code = _js_code(src)
        calls = list(re.finditer(r"\bawait\s+(?:confirmDialog|promptDialog)\s*\(\s*(\w+)\s*\(", code))
        for a, b in zip(calls, calls[1:]):
            between = code[a.end():b.start()]
            depth, left = 0, False                           # 첫 창을 연 블록을 벗어났는가(다른 처리기·함수의 창)
            for ch in between:
                depth += (ch == "{") - (ch == "}")
                left = left or depth < 0
            if "await" in between or left:
                continue                                     # 사이에 다른 기다림이 있거나 다른 처리기 — 두 번 묻는 창이 아니다
            pairs.append((rel, a.group(1), b.group(1)))
            # 창 글 만들기 함수의 코드만 본다(_fn_body 끝에 붙는 다음 함수의 머리 주석은 빼고)
            assert "followUp: true" in _js_code(_fn_body(src, f"function {b.group(1)}(")), f"{rel}: {b.group(1)}() — 둘째 창은 followUp: true"
            assert "followUp" not in _js_code(_fn_body(src, f"function {a.group(1)}(")), f"{rel}: {a.group(1)}() — 첫 창은 줄 끝에 선다"
    assert sorted(pairs) == [("tabs/memory.js", "clearUserDialog", "clearUserFinalDialog"),
                             ("tabs/sql.js", "clearLogsDialog", "clearLogsFinalDialog"),
                             ("tabs/sql.js", "resetSettingsDialog", "resetSettingsFinalDialog")], pairs
    dialog = _read("dialog.js")
    enqueue = _fn_body(dialog, "function enqueue(")
    assert "if (spec && spec.followUp) waiting.unshift(entry);\n    else waiting.push(entry);" in enqueue
    assert "if (!turning) {\n      turning = true;\n      Promise.resolve().then(openNext);" in enqueue, "줄이 비어 있으면 다음 마이크로태스크에 연다"
    nxt = _fn_body(dialog, "function openNext(")
    assert "const entry = waiting.shift();" in nxt and "turning = false;" in nxt
    assert "show(entry.spec, entry.prompt).then(entry.resolve, entry.reject).finally(() => setTimeout(openNext, 0));" in nxt, \
        "답을 넘긴 뒤 다음 창은 한 박자 뒤 — 창이 오류로 끝나도 줄은 이어진다"
    assert "followUp?" in dialog[:dialog.index("// ──", 10)], "머리 주석의 spec 목록에 followUp"


def test_file_picker_keeps_its_list_and_focus_when_a_folder_cannot_be_opened():
    """파일 고르기 창(filepicker.js — 계획 6 Task 7 검토 수정): 열 수 없는 폴더에 들어가면 예전에는 서버 원문("불러올 수 없습니다: not a
    directory")을 목록 자리에 두고 목록을 지워 그 안의 포커스가 body로 떨어졌다. 이제 목록 아래 알림 줄(role="status")에 쉬운 한 줄과 할 일 —
    서버 404 본문의 쉬운 사유(detail_i18n — routes/system.py, 원문은 tech라 이 창에는 내지 않는다)나 관리 패널과 끊긴 공용 한 줄, 그 밖에는 같은
    문장의 고정 글. 지금 목록·위치·포커스는 그대로 두고 드라이브 표시는 지금 위치로 되돌린다. 들어가면 알림 줄을 거두고, 빈 폴더라 고를 것이
    없는데 포커스가 창 밖이면 위치 칸으로."""
    fp = _read("filepicker.js")
    assert '<p id="fp-msg" class="fp-msg" role="status"></p>' in fp
    assert 'const OPEN_FAILED = "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요"; // loc-key' in fp
    load = fp[fp.index("async function load(dir)"):fp.index("function makeDirItem(")]
    failed = load[load.index("} catch (err) {"):load.index("if (closed) return;\n\n")]
    order = ["if (closed) return;", "showMessage(err && (err.network || Array.isArray(err.detailI18n)) ? tErr(err) : t(OPEN_FAILED));",
             "selectRootOf(cur);", 'if (dir && !cur) load("");\n        return;']
    assert [failed.index(x) for x in order] == sorted(failed.index(x) for x in order), "쉬운 한 줄 → 드라이브 표시 되돌리기 → (처음이면) 루트로"
    assert "innerHTML" not in failed and "fp-list" not in failed, "실패해도 목록은 그대로(그 안의 포커스가 남는다)"
    entered = ["cur = out.path;", 'showMessage("");', 'list.innerHTML = "";', 'if (document.activeElement === $("#fp-roots")) return;',
               "if (first) first.focus();", 'else if (!root.contains(document.activeElement)) $("#fp-path").focus();']
    assert [load.index(x) for x in entered] == sorted(load.index(x) for x in entered), "들어가면 알림 줄을 거두고, 포커스는 첫 항목이나 위치 칸"
    show = fp[fp.index("function showMessage(text)"):]
    show = show[:show.index("\n    }") + 6]
    assert 'const msg = $("#fp-msg");' in show and "fp-list" not in show, "알림은 목록 아래 줄에만"
    assert "불러올 수 없습니다" not in fp and "tech" not in _js_code(fp), "서버 원문은 이 창에 내지 않는다"
    css = _read_css("style.css")
    assert ".fp-msg:empty { display: none; }" in css
    route = _read_core("manager/routes/system.py")
    api_browse = route[route.index("async def api_browse("):route.index("# ── LLM 모델 목록")]
    assert 'ui_msgs([ui_fields("msg", "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요")]), **tech_value(e)' in api_browse
    assert "JSONResponse(status_code=404" in api_browse and "not a directory" not in api_browse


def test_other_panel_windows_lock_the_page_and_give_focus_back():
    """다른 패널 안 창 — 진단 묶음 미리보기(modal.js)·파일 고르기(filepicker.js) — 도 확인·입력 창(dialog.js)과 같은 접근성 규칙이다(계획 6
    마무리 — 계획 6이 후속으로 미뤄 둔 것). 공용 도우미 panel_window.js를 함께 쓴다:
    · role="dialog"·aria-modal="true"·aria-labelledby(창 제목 — 파일 고르기 창은 '파일 고르기'·'폴더 고르기' 제목을 새로 단다).
    · 열면 포커스는 창 안으로(미리보기는 첫 버튼, 파일 고르기는 곧바로 창 틀 — 목록을 받으면 첫 항목), 창이 떠 있는 동안 바탕(앱·배너)은 inert —
      창 틀과 그 위에 뜨는 확인 창 틀(#dialog-root)은 빼고. Tab·Shift+Tab은 창 안에서만 돈다. 창 글을 눌러도 포커스는 창 틀(tabindex -1).
    · 닫으면 키 처리기 떼기 → 바탕 풀기 → 창 비우기 → 연 자리로 포커스(사라졌으면 같은 행·fallback·카드 제목·탭 제목·사이드바 버튼 — body로
      떨어지지 않는다) → 그다음에 onClose·고른 경로. 연 자리는 틀을 그리기 전에 기억한다.
    · 키는 이미 처리된 것(defaultPrevented)과 위에 확인 창이 떠 있는 동안의 것(dialogIsOpen)을 건너뛴다 — 확인 창의 Esc가 아래 창까지 닫거나, 확인
      창 안의 Tab을 아래 창이 끌어가지 않게.
    · 바탕 잠그기는 겹쳐 뜬 창마다 세어 마지막 창이 닫힐 때만 푼다(미리보기를 받는 사이 확인 창이 먼저 떴어도 확인 창이 닫힐 때 바탕이 풀리지 않게).
    · 진단 묶음의 두 버튼([진단 묶음 저장]·창 [저장])은 disabled가 아니라 바쁨(busy.js) — 포커스가 남고(예전에는 창이 body를 연 자리로 기억했고
      [저장] 실패 뒤 포커스가 창 밖 body에 남았다), [저장] 실패는 창 안 알림 줄과 System 로그에만(6단계 최종 검토 — 사용자 대신 정한 결정: 바탕의
      사이드바 알림은 inert라 화면 낭독기가 읽지 못하고, 같은 실패가 보이는 두 곳에 겹쳐 떴다. 받는 사이 창을 닫았으면 결과 한 줄로). 미리보기는
      누른 버튼을 fallback으로 받는다 — 확인 창이 떠 있는 동안 늦게 열리면 연 자리가 그 확인 창의 버튼이라 닫을 때 사이드바로 갔다."""
    pw = _read("panel_window.js")
    assert 'import { rememberFocus, restoreFocus } from "./row_focus.js";' in pw and pw.count("\nimport ") == 1, "row_focus.js만 import한다"
    for name in ("lockBackground(keep)", "unlockBackground(quiet)", "tabStops(box)", "trapTab(e, box, stops)", "dialogIsOpen()",
                 "focusedElement()", "rememberOpener(fallback = null)", "focusBack(at)", "announce(el, text, open)",
                 "cancelOnBackdrop(backdrop, cancel)", "freshPress(box)"):
        assert f"export function {name} {{" in pw, f"panel_window.js: export function {name} 누락"
    lock = _fn_body(pw, "export function lockBackground(")
    assert lock.index("if (!held && el.inert) continue;") < lock.index("locks.set(el, held + 1);") < lock.index("el.inert = true;"), \
        "남이 잠근 것은 건드리지 않고, 이 모듈이 잠근 것은 잠근 창 수를 센다"
    unlock = _fn_body(pw, "export function unlockBackground(")
    assert "if (held > 0) {\n      locks.set(el, held);\n    } else {\n      locks.delete(el);\n      el.inert = false;" in unlock, \
        "다른 창도 잠가 둔 요소는 그 창이 닫힐 때까지 그대로"
    stops = _fn_body(pw, "export function tabStops(")
    assert "summary" in stops and '[tabindex="0"]' in stops and ".filter((el) => !el.disabled && el.checkVisibility());" in stops, \
        "펼침 제목·굴려 읽는 글 칸도 Tab 자리, 꺼지거나 숨은 것(접힌 칸 안)은 뺀다"
    assert 'const root = document.getElementById("dialog-root");' in _fn_body(pw, "export function dialogIsOpen(")
    for rel, frame, title_sets, close_head, answer in (
            ("modal.js", '<div class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">',
             'root.querySelector("#modal-title").textContent = title;', "function close() {", "if (onClose) onClose();"),
            ("filepicker.js", '<div class="modal" role="dialog" aria-modal="true" aria-labelledby="fp-title">',
             '$("#fp-title").textContent = mode === "dir" ? t("폴더 고르기") : t("파일 고르기");', "const done = (v) => {", "resolve(v);")):
        src = _read(rel)
        imported = re.search(r'^import \{([^}]*)\}\s*from "\./panel_window\.js";', src, re.M)
        assert imported, f"{rel}: 공용 도우미(panel_window.js)를 가져온다"
        names = {n.strip() for n in imported.group(1).split(",")}
        assert names >= {"announce", "cancelOnBackdrop", "dialogIsOpen", "focusBack", "lockBackground", "rememberOpener", "tabStops",
                         "trapTab", "unlockBackground"}, f"{rel}: 공용 도우미 — {sorted(names)}"
        assert frame in src and title_sets in src, f"{rel}: role·aria-modal·aria-labelledby(제목)"
        assert "box.tabIndex = -1;" in src, f"{rel}: 창 글을 누르면 포커스는 창 틀로"
        assert src.index("= rememberOpener(") < src.index("root.innerHTML = `"), f"{rel}: 연 자리는 틀을 그리기 전에 기억한다"
        key = src[src.index("const onKey = (e) => {"):]
        key = key[:key.index("};")]
        assert key.index("if (e.defaultPrevented || dialogIsOpen()) return;") < key.index('if (e.key === "Escape") {') \
            < key.index('} else if (e.key === "Tab") {') < key.index("trapTab(e, box, tabStops(box));"), \
            f"{rel}: 처리된 키·위에 뜬 확인 창의 키는 건너뛰고, Esc는 닫기, Tab은 창 안에서"
        closing = src[src.index(close_head):]
        closing = closing[:closing.index(answer) + len(answer)]
        order = ['document.removeEventListener("keydown", onKey);', "unlockBackground(quiet);", 'root.innerHTML = "";', "focusBack(at);", answer]
        assert [closing.index(x) for x in order] == sorted(closing.index(x) for x in order), \
            f"{rel}: 닫는 순서 — 키 떼기 → 바탕 풀기 → 비우기 → 포커스 돌려주기 → 답"
        assert 'quiet = lockBackground([root, document.getElementById("dialog-root")]);' in src, \
            f"{rel}: 바탕 잠그기 — 이 창 틀과 그 위에 뜨는 확인 창 틀은 빼고"
    modal = _read("modal.js")
    assert modal.index("quiet = lockBackground(") < modal.index("if (first) first.focus();"), "잠근 뒤 첫 버튼에 포커스"
    assert '<p class="modal-msg" role="status"></p>' in modal and "a.onClick(close, b, say)" in modal, "창 안 알림 줄(say)"
    assert "announce(msg, text, () => !closed)" in modal
    head = modal[modal.index("export function openModal("):]
    assert "fallback = null })" in head[:head.index("{\n")], "연 요소가 사라졌을 때 받을 자리(fallback)를 넘길 수 있다"
    fp = _read("filepicker.js")
    tail = fp[fp.index("quiet = lockBackground("):]
    assert tail.index("quiet = lockBackground(") < tail.index("box.focus();") < tail.index("load(start);"), \
        "파일 고르기 — 목록을 받기 전에도 포커스는 창 안(창 틀), 받으면 첫 항목으로"
    assert "announce(msg, text, () => !closed);" in fp[fp.index("function showMessage(text)"):]
    # 진단 묶음 — disabled 대신 바쁨, 또 누른 것은 무시, [저장] 실패는 창 안 알림 줄과 System 로그에만(창이 떠 있으면), 포커스는 [저장]에 남는다
    bundle = _read("tabs/monitoring/diag_bundle.js")
    assert ".disabled" not in _js_code(bundle), "diag_bundle.js: disabled는 포커스를 body로 떨어뜨린다 — 바쁨(setBusy)으로"
    assert 'import { isBusy, setBusy } from "../../busy.js";' in bundle
    preview = _fn_body(bundle, "export async function openBundlePreview(")
    assert preview.index("if (isBusy(button)) return;") < preview.index("setBusy(button, true);") < preview.index("await api.get(")
    assert "onClick: (close, b, say) => saveBundle(close, b, say, report, log)" in preview
    assert 'const log = typeof opts.log === "function" ? opts.log : () => {};' in preview
    assert preview.index("openModal({") < preview.index("fallback: button,"), "연 자리를 기억하지 못한 창도 닫으면 누른 버튼으로"
    save = _fn_body(bundle, "async function saveBundle(")
    order = ["if (isBusy(button)) return;", "setBusy(button, true);", 'say("");', "await fetchFile(", "close();", "} catch (err) {",
             "setBusy(button, false);", "if (button.isConnected) {", "say(line);", 'log(line, "log-error");', "} else {",
             'report(line, "log-error");']
    assert [save.index(x) for x in order] == sorted(save.index(x) for x in order), \
        "[저장] — 바쁨 → 받기 → 닫기, 실패면 바쁨을 풀고 창이 떠 있으면 창 안 줄과 System 로그에만, 받는 사이 닫았으면 결과 한 줄"
    assert save.count("report(") == 2, "결과 한 줄(사이드바 알림)은 저장했을 때와 창을 닫은 뒤의 실패에만"
    mon = _read("tabs/monitoring.js")
    assert mon.count("diagBundle.openBundlePreview({ report, log: logOnly") == 2, "두 길([진단 묶음 저장]·'기록·진단' 탭) 모두 System 로그 전용 줄을 넘긴다"
    only = _fn_body(mon, "function logOnly(")
    assert 'appendLog({ channel: "system", css, message });' in only and "notify(" not in only
    css = _read_css("style.css")
    for rule in ("#modal-root .modal:focus { outline: none; }", "#modal-root .modal-msg:empty { display: none; }"):
        assert rule in css, rule


def test_other_panel_windows_ignore_input_not_meant_for_them():
    """다른 패널 안 창도 창에 온 것이 아닌 누름을 답으로 받지 않는다 — 확인 창(dialog.js)과 같은 규칙(6단계 최종 검토, 브라우저로 재현한 것들):
    · 진단 묶음 미리보기(modal.js): [진단 묶음 저장]을 진짜로 두 번 누르면 둘째 누름이 막 뜬 창의 바탕에 떨어져 창이 번쩍 닫혔고, 창 글에서
      시작한 글 고르기가 바탕에서 끝나도 닫혔다. 바깥 누르기는 바탕에서 눌렀다 바탕에서 뗀 것만·둘째 누름(click.detail 2 이상)은 아님·바탕을
      눌러도 포커스는 창에 — 공용 도우미 cancelOnBackdrop(dialog.js에서 옮긴 그 규칙). [✕]·하는 일 버튼도 둘째 누름은 받지 않는다. [진단 묶음
      저장]에서 누르고 있던 Enter의 반복은 첫 버튼 [저장]을 누르지 않는다(읽기도 전에 저장했다 — Space의 반복은 굴려 읽는 글 칸 몫이라 둔다).
    · 파일 고르기(filepicker.js): [찾기]를 두 번 누르면 둘째 누름(detail 2)과 dblclick이 막 뜬 창의 그 자리 목록 항목에 떨어져 파일을 골라
      닫거나 폴더로 들어갔다 — 두 번 누르기와 파일 한 번 누르기는 창이 열린 뒤 창 안에서 새로(detail 1) 누른 적이 있을 때만(freshPress — 창 안에서
      파일을 두 번 눌러 고르기는 그대로). [찾기]에서 누르고 있던 Enter의 반복(e.repeat)은 목록 항목을 누르지 않는다(첫 파일을 골라 닫았다).
      [선택]·[취소]는 둘째 누름을 받지 않는다. 바깥 누르기는 다른 두 창과 같은 규칙으로 취소다(사용자 대신 정한 결정 — 세 창이 같게, 예전에는
      바탕을 눌러도 아무 일이 없고 포커스만 body로 떨어졌다)."""
    pw = _read("panel_window.js")
    fresh = _fn_body(pw, "export function freshPress(")
    assert 'box.addEventListener("mousedown", (e) => { if (e.detail <= 1) pressed = true; }, true);' in fresh, \
        "창 안에서 새로 누른 것(detail 1 이하)만 센다 — 잡기 단계라 항목의 처리기보다 먼저"
    assert "return (e) => e.detail <= 1 || pressed;" in fresh, "한 번 누른 것·키보드로 누른 것은 늘 받는다"
    modal = _read("modal.js")
    assert "cancelOnBackdrop(backdrop, close);" in modal and 'backdrop.addEventListener("click"' not in modal, "바깥 누르기는 공용 규칙으로만"
    assert 'root.querySelector(".modal-close").addEventListener("click", (e) => { if (e.detail > 1) return; close(); });' in modal
    actions = modal[modal.index("for (const a of actions) {"):modal.index("bar.appendChild(b);")]
    assert actions.index('b.addEventListener("click", (e) => {') < actions.index("if (e.detail > 1) return;") \
        < actions.index("if (a.onClick) a.onClick(close, b, say);") < actions.index("else close();"), "하는 일 버튼도 둘째 누름은 받지 않는다"
    key = modal[modal.index("const onKey = (e) => {"):]
    key = key[:key.index("};")]
    order = ["if (e.defaultPrevented || dialogIsOpen()) return;",
             'if (e.repeat && (e.key === "Enter" || e.key === "Escape")) {\n      e.preventDefault();', '} else if (e.key === "Escape") {']
    assert [key.index(x) for x in order] == sorted(key.index(x) for x in order), \
        "누르고 있던 Enter의 반복은 버튼을 누르지 않고, Esc의 반복은 이 창을 닫지 않는다(위 확인 창을 닫은 Esc — 8단계 검토)"
    assert 'e.key === " "' not in key, "Space의 반복은 막지 않는다(굴려 읽는 글 칸 — 버튼은 Space를 뗄 때 한 번만 눌린다)"
    fp = _read("filepicker.js")
    fp_key = fp[fp.index("const onKey = (e) => {"):]
    fp_key = fp_key[:fp_key.index("};")]
    assert 'if (e.key === "Escape") {\n        e.preventDefault();\n        if (!e.repeat) done(null);' in fp_key, \
        "누르고 있던 Esc의 반복은 파일 고르기 창을 닫지 않는다(8단계 검토)"
    assert fp.index("const fresh = freshPress(box);") < fp.index("function makeDirItem(")
    for needle in ('$("#fp-cancel").onclick = (e) => { if (e.detail > 1) return; done(null); };',
                   '$("#fp-ok").onclick = (e) => { if (e.detail > 1) return; done(mode === "dir" ? (cur || null) : selected); };',
                   '$("#fp-up").onclick = (e) => { if (fresh(e) && parent) load(parent); };',
                   'cancelOnBackdrop($(".modal-backdrop"), () => done(null));'):
        assert needle in fp, f"filepicker.js: {needle} 누락"
    dir_item = fp[fp.index("function makeDirItem("):fp.index("function makeFileItem(")]
    assert 'li.addEventListener("dblclick", (e) => { if (fresh(e)) load(join(cur, name, sep)); });' in dir_item
    assert ('if (e.key === "Enter" || e.key === " ") {\n          e.preventDefault();\n          if (!e.repeat) load(join(cur, name, sep));'
            in dir_item), "폴더 — 누르고 있던 키의 반복은 막기만 한다"
    file_item = fp[fp.index("function makeFileItem("):fp.index("function fillRoots(")]
    for needle in ('li.addEventListener("click", (e) => { if (fresh(e)) pick(); });',
                   'li.addEventListener("dblclick", (e) => { if (fresh(e)) done(join(cur, name, sep)); });',
                   'if (e.key !== " " && e.key !== "Enter") return;\n        e.preventDefault();\n        if (e.repeat) return;'):
        assert needle in file_item, f"filepicker.js makeFileItem: {needle} 누락"
    assert file_item.index("if (e.repeat) return;") < file_item.index('if (e.key === " ") pick();') \
        < file_item.index('else if (e.key === "Enter") done(join(cur, name, sep));')
    code = _js_code(fp, keep_strings=True)
    assert not re.search(r'addEventListener\("(?:dblclick|click)", (?:pick|\(\) =>)', code), "목록 항목의 누름은 모두 freshPress를 거친다"
    assert len(re.findall(r'addEventListener\("(?:dblclick|click)"', code)) == 3 and code.count("fresh(e)") == 4, \
        "폴더 dblclick·파일 click·dblclick(그리고 [위로]) — 모두 창 안에서 새로 누른 것만"


def test_api_key_is_saved_by_apply_settings():
    """계획 7 Task 2 — API 키는 [설정 적용] 때 다른 설정과 함께 저장한다(스펙 2026-10-13 control-panel-ui §5-2): [키 저장]은 없고, 키 칸에 글이
    있으면 collect()가 API_KEY로 내어 미적용 표시가 켜지며(탭 점·[설정 적용] — 키는 재시작이 필요 없어 서버가 panel_only_keys에 싣는다),
    저장되면 보낸 키 그대로인 칸만 비우고 힌트를 단다(main.js가 보낸 설정을 onSaved에 넘긴다). 키는 다른 요청(그래픽카드 메모리 예상)에
    싣지 않고, [연결 확인]은 넣은 키로 확인한다(서버는 저장하지 않는다). 홈 상태 카드의 키·주소 안내는 [설정 적용]까지 말한다."""
    api = _read("tabs/llm/api_view.js")
    assert 'id="api-key-save"' not in api and 't("키 저장")' not in api and "function saveKey(" not in api
    assert 'api.put("/api/llm/api-key"' not in api, "키는 [설정 적용](PUT /api/config)으로만 저장한다 — [삭제]만 즉시"
    assert 'aria-describedby="api-key-hint"' in api and 't("키를 넣으면 [설정 적용] 때 저장됩니다")' in api
    assert 't("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다")' in _fn_body(api, "async function refreshKeyHint(")
    assert "API 키를 넣은 뒤 [연결 확인]으로" in _fn_body(api, "export function html(")
    assert "if (typedKey()) out.API_KEY = typedKey();" in _fn_body(api, "export function collect(")
    assert 'return input ? input.value.trim() : "";' in _fn_body(api, "function typedKey(")
    assert "...(typedKey() ? { key: typedKey() } : {})," in _fn_body(api, "async function testConnection(")
    llm = _read("tabs/llm.js")
    est = _fn_body(llm, "async function refreshEstimate(")
    assert est.index("delete body.API_KEY;") < est.index('api.post("/api/llm/vram-estimate", body)'), "키를 예상 요청에 싣지 않는다"
    saved = _fn_body(llm, "export function onSaved(")
    assert saved.startswith("export function onSaved(result, sentAll) {") and "apiView.keySaved(result, sentAll);" in saved
    # 매개변수 이름이 몸통의 const와 겹치면(숫자 저장값 줄이 쓰는 const sent) 부를 때 ReferenceError(TDZ)로 저장 뒤 처리가 멈춘다. 저장값은 보낸 폼
    # (7단계 최종 검토 — 화면을 다시 읽지 않는다, 보낸 폼이 없을 때만 대신)
    assert "const sentAll" not in saved and "let sentAll" not in saved and "const sent = sentAll || collectConfig();" in saved
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    # 보낸 폼은 try 안에서 한 번 모은다(모으다 실패해도 알린다 — 계획 7 검토 수정) — 그 합이 PUT 본문이고 onSaved가 받고, 저장 뒤 기준선이다
    order = ["try {\n    snap = dirty.capture();", '"/api/config", snap.config);', "const sent = snap.config;",
             "mod.onSaved(result, sent);", "dirty.rebase(snap);"]
    assert [apply.index(x) for x in order] == sorted(apply.index(x) for x in order)
    assert "collectAll()" not in apply
    sc = _read("tabs/monitoring/status_card.js")
    for line in ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요",
                 "API 키가 거부됐습니다 — 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요",
                 "서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣고 [설정 적용]을 누르세요"):
        assert f't("{line}")' in sc, line


def test_apply_button_is_unavailable_while_nothing_changed_and_keeps_focus():
    """계획 7 Task 3 — 스펙 2026-10-13 control-panel-ui §5-2: 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(서버만 다시 시작하려면 홈의 [다시 시작] —
    풍선이 그 길을 말한다). 누를 수 없는 동안(바뀐 것 없음 — 막힘, 저장·다시 시작하는 동안 — 바쁨)은 disabled가 아니라 aria-disabled(공용
    busy.js setBlocked·setBusy)라 방금 누른 키보드 사용자의 포커스가 버튼에 남는다(예전에는 저장하는 동안 disabled가 되어 body로 떨어졌다).
    그동안의 누름은 처리기가 맨 먼저 무시한다."""
    main = _read("main.js")
    assert 'import { setBlocked, setBusy } from "./busy.js";' in main
    upd = _fn_body(main, "function updateApplyButton(")
    assert "btn.disabled" not in upd and ".disabled = " not in upd, "disabled는 누른 버튼의 포커스를 body로 떨어뜨린다"
    assert 'const busy = applying || overall === "restarting";' in upd
    assert upd.index("setBusy(btn, busy);") < upd.index("setBlocked(btn, !busy && !isDirty);"), "바쁨 먼저 — 바쁜 동안 막힘을 풀어도 aria-disabled가 남는다"
    assert 't("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요")' in upd
    assert 'btn.removeAttribute("title");' in upd and 'btn.classList.toggle("dirty", isDirty && !busy);' in upd
    assert "if (revert) revert.hidden = !isDirty || busy;" in upd
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    assert click.index('if (applying || overall === "restarting" || !dirty.isDirty()) return;') < click.index("blockedByInvalidFields()")
    assert "main.js([설정 적용]" in _read("busy.js"), "busy.js 머리의 부르는 곳"


def test_provider_mode_is_saved_by_apply_after_a_dialog():
    """계획 7 Task 3 — 스펙 2026-10-13 control-panel-ui §5-2: 처리 방식(로컬/외부 서비스)은 고르기만 하고 [설정 적용]이 저장한다 — 그때 바뀌는
    결과(대화가 그 서비스로 나감·요금·리얼톡 요금, 이 컴퓨터면 대화가 밖으로 나가지 않음)와 다시 시작 여부를 창으로 알린다(modeDialog — 버튼은
    저장·저장하고 다시 시작). 외부 서비스인데 모델을 고르지 않았으면 창을 띄우기 전에 막고 [연결 확인](받은 목록이 있으면 모델 칸)으로 옮긴다.
    결과 줄은 합니다체("설정을 저장했습니다 — …")이고 'API 모드'·'모델 로딩' 같은 말을 쓰지 않는다."""
    main = _read("main.js")
    mode = _fn_body(main, "function modeDialog(")
    for needle in ('t("OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.", llm.apiModelId())',
                   't("대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다).")',
                   "toApi && t(\"목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.\")",
                   't("저장하면 서버를 다시 시작합니다.")', "running && restartCostText(mode),", 't("다음에 서버를 켤 때부터 적용됩니다.")'):
        assert needle in mode, f"modeDialog: {needle} 누락"
    llm = _read("tabs/llm.js")
    check = _fn_body(llm, "export function validateConfig(")
    assert check.index('if (providerMode() === "api" && !apiView.modelId()) {') < check.index("for (const f of sentFields())")
    assert 't("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요")' in check and "reveal: apiView.revealModelPick" in check
    reveal = _fn_body(_read("tabs/llm/api_view.js"), "export function revealModelPick(")
    assert 'document.getElementById(modelList.length ? "api-model-pick" : "api-test")' in reveal and "target.focus();" in reveal
    apply = _fn_body(main, "async function applyConfig(")
    texts = [s for s in _t_literals(apply) if s.startswith("설정")]
    # 머리만("설정을 저장했습니다")은 첫 경고를 붙일 때 — 경고 글의 대시와 겹치지 않게 저장 줄의 꼬리를 뺀다(계획 8)
    assert texts and all(s == "설정을 저장했습니다" or s.startswith(("설정을 저장했습니다 — ", "설정을 저장하지 못했습니다"))
                         for s in texts), texts
    assert not [s for s in _t_literals(main) if "API 모드" in s or "로딩" in s or s.startswith("설정 저장됨")]
    pm = _read("tabs/llm/provider_mode.js")
    assert "동작은 그대로다" not in pm and "저장은\n// [설정 적용]이 한다" in pm


def test_hidden_advanced_field_that_blocks_apply_offers_to_show_it():
    """계획 7 Task 4 — '고급 설정 보기'가 꺼져 숨은 고급 칸의 값이 [설정 적용]을 막으면, 기본 화면 알림은 그 칸의 이름표(기술 용어 — '컨텍스트'
    등) 대신 숨긴 값 알림과 같은 쉬운 이름으로 말하고, 고급을 켜면 보이는 칸이면 '고급 설정 보기'를 켜고 그 칸으로 갈지 창으로 묻는다(켜기는
    바로 저장되는 일이라 묻지 않고 켜지 않는다 — 2단계 재검증 결정). [켜고 그 칸으로 가기]는 고급을 켜고(이미 켜져 있으면 다시 저장하지 않는다)
    그 칸으로 옮긴다. 다른 처리 방식 화면의 칸은 켜도 보이지 않아 묻지 않는다. 기록(System 로그)에는 칸 이름표 그대로.
    계획 7 검토 수정 — 창은 무엇이 맞지 않는지(칸의 사유 — 넣을 수 있는 범위)까지 말하고, 켜고 가면 알림은 옮겨 간 칸의 이름표와 쉬운 이름을 함께
    말한다. 켜기를 저장하지 못해 다시 꺼지면(view.js) 칸이 다시 숨으므로 포커스를 [설정 적용]으로 돌리고 그 일을 알린다. 다른 처리 방식 화면의
    칸은 그 화면으로 가는 길(맨 위 카드의 버튼)과 돌아오는 길을 알린다."""
    main = _read("main.js")
    assert 'import { levelOf } from "./levels.js";' in main
    block = _fn_body(main, "async function blockedByInvalidFields(")
    # 알림은 칸의 쉬운 이름으로 — 창에서 켜고 왔으면 고친 뒤 다시 누르라고, 아니면 '고급 설정 보기'를 켜는 길부터('고급 설정' 단독은 쓰지 않는다)
    order = ['t("설정 적용 막힘: {0}", p.message)', "const plain = hiddenFieldName(first);", "if (!plain) {",
             'const otherView = Boolean(first.input.closest("[hidden]"));', "if (!showTab(navOf(name)) || otherView) {",
             "notify(otherView ? otherViewNotice(plain, first.view)",
             "if (!(await confirmDialog(hiddenFieldDialog(plain, first.reason)))) {",
             't("설정을 적용하지 않았습니다 — \'고급 설정 보기\'를 켜고 \'{0}\' 칸의 값을 고치세요", plain), "log-error");\n      return true;\n    }\n    // 창이 열린 동안',
             "const saving = view.isAdvanced() ? null : view.setAdvanced(true);",
             "if (showTab(navOf(name)) && first.reveal) first.reveal();\n    if (saving) await saving;",
             "if (!view.isAdvanced()) {", 'const btn = document.getElementById("apply-btn");', "if (btn) btn.focus();",
             't("설정을 적용하지 않았습니다 — \'고급 설정 보기\'를 켜지 못했습니다. 사이드바 맨 아래에서 다시 켠 뒤 \'{0}\' 칸의 값을 고치세요", plain)',
             'notifyBlocked(t("설정을 적용하지 않았습니다 — \'{0}\' 칸({1})의 값을 고친 뒤 [설정 적용]을 다시 누르세요", first.label || plain, plain), first)']
    assert [block.index(x) for x in order] == sorted(block.index(x) for x in order)
    assert "problems[0].where" not in block, "다른 처리 방식 화면의 칸은 화면 이름만이 아니라 가는 길까지(otherViewNotice)"
    other = _fn_body(main, "function otherViewNotice(")
    # 한 줄에 '—'는 하나 — 돌아오는 길은 새 문장(7단계 최종 검토). 두 버튼은 알림이 뜰 때 이 탭 맨 위에 함께 보인다(대괄호)
    for needle in ("이 탭 맨 위에서 [외부 서비스 (API)]를 누르고 '고급 설정 보기'를 켜면 보입니다. 고친 뒤에는 [이 컴퓨터 (그래픽카드)]로 돌아오세요",
                   "이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르고 '고급 설정 보기'를 켜면 보입니다. 고친 뒤에는 [외부 서비스 (API)]로 돌아오세요"):
        assert needle in other, f"otherViewNotice: {needle} 누락"
    for ko in _t_literals(other):
        assert ko.count("—") == 1, f"otherViewNotice: '—'는 한 줄에 하나 — {ko!r}"
    # 맨 위 카드의 버튼 이름이 그대로다(provider_mode.js)
    pm = _read("tabs/llm/provider_mode.js")
    assert '${t("이 컴퓨터 (그래픽카드)")}' in pm and '${t("외부 서비스 (API)")}' in pm
    name = _fn_body(main, "function hiddenFieldName(")
    for needle in ("view.isAdvanced()", 'levelOf(p.key) !== "advanced"', "hiddenValues.NOTICE_NAMES[p.key]", "t(name)"):
        assert needle in name, f"hiddenFieldName: {needle} 누락"
    ask = _fn_body(main, "function hiddenFieldDialog(")
    assert ask.startswith("function hiddenFieldDialog(name, reason) {")
    assert 'title: t("\'고급 설정 보기\'를 켜고 그 칸으로 갈까요?")' in ask and 'confirm: t("켜고 그 칸으로 가기")' in ask
    assert 'reason ? t("숨겨 둔 칸 \'{0}\'의 값이 맞지 않아 설정을 적용하지 않았습니다 — {1}.", name, reason)' in ask
    assert "danger" not in ask and "컨텍스트" not in ask
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    assert "if (await blockedByInvalidFields()) return;" in click[:click.index("\n});")]
    llm = _read("tabs/llm.js")
    assert ("key: f.key, input, label: t(f.label), reason: problem, view: f.view,\n                    where, reveal: () => revealField(input)"
            in _fn_body(llm, "export function validateConfig("))
    assert "main.js가 '고급 설정 보기'를 켜고 그 칸으로 갈지 먼저" in _read("num_field.js")
    # view.setAdvanced는 저장이 끝나는(실패하면 되돌린 뒤) 약속을 돌려준다 — 위 await이 그 뒤의 화면을 본다
    view_js = _fn_body(_read("view.js"), "export function setAdvanced(")
    assert "if (pinned) return Promise.resolve();" in view_js and "return queue;" in view_js and "advanced = saved;" in view_js


def test_voice_preview_failure_details_and_row_warnings():
    """계획 7 Task 5 — 미리 듣기 실패의 원문(받은 경로·합성 실패 "HTTP 500" — 서버 tech)은 상태 줄 아래 '▸ 자세히'에만(공용 details.js), 상태 줄·
    알림은 서버의 쉬운 사유. download.js도 api.js처럼 오류 본문의 tech·tech_i18n을 옮긴다. 저장 경고·거부는 서버의 새 틀("'{0}' 목소리 파일:
    {1}" — 감정 키는 args[2])로 그 감정 줄 옆에 단다(템플릿이 아닌 글은 건너뛴다)."""
    pv = _read("tabs/ttsfilter/preview.js")
    assert 'import { fillMore, moreHtml } from "../../details.js";' in pv
    listen = _fn_body(pv, "export function listenHtml(")
    assert listen.index('id="tf-preview-status"') < listen.index('${moreHtml("tf-preview-more")}')
    play = _fn_body(pv, "export async function playPreview(")
    assert play.index('fillMore("tf-preview-more", []);') < play.index("await fetchFile(")
    # 원문은 '▸ 자세히'와 System 로그 줄 끝에만 — 상태 줄은 다음 미리 듣기가 덮으므로 원인을 로그에서 찾을 수 있게(계획 7 검토 수정), 알림은 쉬운 한 줄
    order = ['const tech = tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech");', "setStatus(tErr(err), css);",
             'fillMore("tf-preview-more", [tech]);', 'logLine(t("미리 듣기: {0}", tErr(err)), css, tech);']
    assert [play.index(x) for x in order] == sorted(play.index(x) for x in order)
    log_line = _fn_body(pv, "function logLine(")
    assert log_line.startswith('function logLine(message, css = "log-info", tech = "") {')
    assert 'appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });' in log_line
    # 결과는 카드의 상태 줄 한 곳 — 사이드바 알림까지 내면 화면 낭독기가 두 번 읽는다(관리 패널 5a 최종 검토 — 계획 8)
    assert "notify(" not in pv and "notice.js" not in pv
    assert "tabs/ttsfilter/preview.js(미리 듣기 실패" in _read("details.js"), "details.js 머리의 부르는 곳"
    dl = _fn_body(_read("download.js"), "export async function fetchFile(")
    assert 'err.tech = body && typeof body.tech === "string" ? body.tech : "";' in dl and "err.techI18n = " in dl
    ra = _read("tabs/ttsfilter/ref_audio.js")
    warn = _fn_body(ra, "export function showRefWarnings(")
    assert "add(String(part.args[2]), part === w ? text : t(w.tpl, text));" in warn and "re.exec(" not in warn and "참조 음성" not in warn


def test_unsaved_input_marks_its_tab_and_asks_before_leaving():
    """계획 7 Task 6 — 스펙 2026-10-13 control-panel-ui §5-2·공통 설계 §6-1: 설정이 아닌 데이터 편집(기억 탭 '직접 남기는 기억'에 쓰던 글·고치던
    기억, 캐릭터 탭에 적던 프로필 이름)을 저장하지 않았으면 그 탭 버튼에 점, 사이드바 탭 버튼으로 그 탭을 떠나기 전에 묻는 창(빨강 아님 —
    쓰던 글은 탭을 옮겨도 그 탭에 남는다). 판정은 탭이 등록한 순수 함수(js/unsaved.js — 입력 이벤트·1초 폴링으로 다시 본다), 프로그램이
    옮기는 길(바로 가기·새로 읽은 뒤 복귀·막힌 칸)은 묻지 않는다."""
    un = _read("unsaved.js")
    for needle in ("export function register(tab, check)", "export function items(tab = null)", "export function any()",
                   "export function names(tab = null)", "export function onChange(fn)", "export function recheck()",
                   "export function install()", "export function release()", "if (released) return [];",
                   "if (e.isTrusted) recheck();", "if (!document.hidden) recheck();"):
        assert needle in un, f"unsaved.js: {needle} 누락"
    assert not re.search(r'from "\./tabs/', un), "탭 모듈을 import하지 않는다(탭이 이 모듈을 import해 등록한다)"
    mem = _read("tabs/memory.js")
    assert 'import * as unsaved from "../unsaved.js";' in mem and 'unsaved.register("memory", unsavedInputs);' in mem
    check = _fn_body(mem, "function unsavedInputs(")
    # 고치는 줄은 열 때의 칸 값(data-orig)과 비교한다 — 한 줄 칸이 여러 줄 기억의 줄바꿈을 지우고 모르는 분류를 '기타'로 고르므로 원래 기억과 바로
    # 비교하면 열어만 둬도 점이 생겼다(계획 7 검토 수정)
    for needle in ("note.value !== noteLoaded", 't("기억 탭의 \'직접 남기는 기억\'에 쓰던 글")',
                   "input.value !== input.dataset.orig || sel.value !== sel.dataset.orig", 't("기억 탭에서 고치던 기억")'):
        assert needle in check, f"unsavedInputs: {needle} 누락"
    assert "fact.content" not in check
    edit = _fn_body(mem, "function editRow(")
    order = ["input.value = f.content;", "sel.innerHTML = categoryOptions(f.category);", "input.dataset.orig = input.value;",
             "sel.dataset.orig = sel.value;"]
    assert [edit.index(x) for x in order] == sorted(edit.index(x) for x in order), "값을 넣은 뒤의 칸 값을 적어 둔다"
    # 메모는 보낸 글이 기준 — 저장하는 동안 더 쓴 글은 저장하지 않은 입력으로 남고 되읽기가 덮지 않는다(계획 7 검토 수정)
    note = _fn_body(mem, "async function saveNote(")
    order = ["const sent = note.value;", 'await api.put("/api/memory/note", { note: sent });', "noteLoaded = sent;", "await loadNote();"]
    assert [note.index(x) for x in order] == sorted(note.index(x) for x in order)
    assert "noteLoaded = note.value" not in note
    assert "unsaved.recheck();" in _fn_body(mem, "function renderGrid(") and "unsaved.recheck();" in _fn_body(mem, "async function loadNote(")
    pf = _read("tabs/character/profiles.js")
    assert 'unsaved.register("character", () => {' in _fn_body(pf, "export function init(")
    assert 't("캐릭터 탭에 적던 프로필 이름")' in pf
    save = _fn_body(pf, "async function saveProfile(")
    # 저장한 이름이 그대로일 때만 비운다 — 기다리는 사이 새로 적은 이름은 남는다(계획 7 검토 수정)
    assert 'if (input.value.trim() === name) input.value = "";' in save
    assert save.index('if (input.value.trim() === name) input.value = "";') < save.index("unsaved.recheck();")
    assert save.count('input.value = "";') == 1
    main = _read("main.js")
    assert 'import * as unsaved from "./unsaved.js";' in main
    assert 'btn.addEventListener("click", () => leaveTabTo(btn.dataset.tab));' in main
    leave = _fn_body(main, "async function leaveTabTo(")
    order = ["const from = activeTab();", "unsaved.names(from)", "await confirmDialog(leaveTabDialog(inputs))", "// 창이 열린 동안",
             "showTab(name);"]
    assert [leave.index(x) for x in order] == sorted(leave.index(x) for x in order)
    ask = _fn_body(main, "function leaveTabDialog(")
    for needle in ('title: t("저장하지 않은 입력을 두고 다른 탭으로 갈까요?")', 't("저장하지 않은 것: {0}", inputs)',
                   'confirm: t("다른 탭으로 가기")', 'cancel: t("이 탭에 머물기")'):
        assert needle in ask, f"leaveTabDialog: {needle} 누락"
    assert "danger" not in ask
    marks = _fn_body(main, "function renderTabMarks(")
    for needle in ('btn.classList.toggle("dirty", on);', 'btn.classList.toggle("unsaved", typed);',
                   't("적용하지 않은 변경과 저장하지 않은 입력이 있습니다")', 't("저장하지 않은 입력이 있습니다")',
                   "if (on) labels.push(btn.textContent.trim());"):
        assert needle in marks, f"renderTabMarks: {needle} 누락"
    assert "unsaved.onChange((tabs) => {" in main
    boot = main[main.index("async function boot()"):]
    assert boot.index("mod.init(state)") < boot.index("unsaved.install();"), "탭이 init에서 등록한 뒤에 켠다"
    css = _read_css("style.css")
    assert ".nav-btn.dirty::after,\n.nav-btn.unsaved::after {" in css
    # 점의 대체 글은 빈 글 — 화면 낭독기가 탭 이름을 '기억•'로 읽지 않는다(무엇인지는 title이 설명). 대체 글 문법을 모르는 엔진용 첫 선언도(계획 7
    # 검토 수정). 역슬래시는 하나(\2022 — 글머리 점)
    dot = css[css.index(".nav-btn.dirty::after,\n.nav-btn.unsaved::after {"):]
    dot = dot[:dot.index("}")]
    assert 'content: "\\2022";\n  content: "\\2022" / "";' in dot, dot
    assert "\\\\2022" not in dot


def test_closing_or_reloading_names_unsaved_input():
    """계획 7 Task 7 — 스펙 2026-10-13 control-panel-ui §5-2: 저장하지 않은 입력(js/unsaved.js)은 닫거나 페이지를 새로 읽을 때도 말한다 — 브라우저의
    떠날 때 경고(beforeunload)·[프로그램 종료] 창(이름까지)·네이티브 창 X 확인(관리 서버에 알린 값 — POST /api/ui/dirty의 unsaved), 페이지를 새로
    읽는 창(변경 취소·언어·프로필 불러오기·백업에서 되돌리기·서버 설정 처음으로·설정 칸 저장 — reload.js reloadLossLines·inputLossLine, 있는 것만)과
    [지금 업데이트] 창. 떠나기로 했으면(새로 읽기·종료) unsaved.release()로 경고를 끈다. 옛 문장 '저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)'은
    무엇인지 말하지 않아 없앴다. 종료 창의 '저장하지 않은 입력' 줄이 네이티브 창과 같은 문장인지는 한국어·영어 모두
    test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages가 본다."""
    main = _read("main.js")
    unload = main[main.index('window.addEventListener("beforeunload"'):]
    assert "if (!dirty.isDirty() && !unsaved.any()) return;" in unload[:unload.index("});")]
    report = _fn_body(main, "function reportDirty(")
    assert 'api.post("/api/ui/dirty", { dirty: dirty.isDirty(), unsaved: unsaved.any() })' in report
    assert "unsaved.onChange(reportDirty);" in main
    reasons = _fn_body(main, "function exitReasons()")
    assert "const inputs = unsaved.names();" in reasons and 't("저장하지 않은 것: {0}", inputs)' in reasons
    start = main.index('getElementById("exit-btn")')
    handler = main[start:main.index("});", start)]
    order = ["await confirmDialog(exitDialog())", "dirty.release();", "unsaved.release();", '"/api/shutdown"']
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order), "묻고, 경고를 끄고, 종료한다"
    reload_js = _read("reload.js")
    page = _fn_body(reload_js, "export function reloadPage(")
    assert page.index("dirty.release();") < page.index("unsaved.release();") < page.index("location.reload();")
    lines = _fn_body(reload_js, "export function reloadLossLines(")
    assert lines.startswith("export function reloadLossLines(opts = {}) {")
    assert 't("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in lines and "inputLossLine(opts)]" in lines
    line = _fn_body(reload_js, "export function inputLossLine(")
    assert line.startswith("export function inputLossLine({ keepHint = true } = {}) {")
    assert "const inputs = unsaved.names();" in line
    assert 't("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.", inputs)' in line
    # 남기는 길이 맞지 않는 새로 읽기(백업에서 되돌리기 — 데이터 파일을 통째로 바꿔 먼저 저장한 입력도 사라진다)는 그 길 없이(계획 7 검토 수정)
    assert 'keepHint ? t(' in line and ': t("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다.", inputs);' in line
    restore = _fn_body(_read("tabs/sql.js"), "function restoreBackupDialog(")
    assert "...reloadLossLines({ keepHint: false })" in restore
    for rel, fn in (("tabs/sql.js", "function resetSettingsDialog("), ("tabs/character/profiles.js", "function loadDialog("),
                    ("tabs/sql/browser.js", "function settingsCellDialog(")):
        assert "...reloadLossLines()" in _fn_body(_read(rel), fn), f"{rel} {fn}: 먼저 저장한 입력이 남는 새로 읽기 — 남기는 길까지"
    assert not re.search(r'from "\./tabs/', reload_js), "reload.js는 탭 모듈을 import하지 않는다"
    ask = _fn_body(main, "function languageDialog(")
    assert 't("언어를 바꾸면 페이지를 새로 읽습니다.")' in ask and "dirty.isDirty() && t(" in ask and "inputLossLine()" in ask
    browser = _read("tabs/sql/browser.js")
    assert "if (gridTable === SETTINGS_TABLE && (dirty.isDirty() || unsaved.any())) {" in _fn_body(browser, "function beginEdit(")
    assert "...reloadLossLines()" in _fn_body(browser, "function settingsCellDialog(")
    upd = _fn_body(_read("tabs/update.js"), "function applyDialog()")
    assert "const inputs = unsaved.names();" in upd
    assert 'inputs && t("저장하지 않은 입력({0})도 사라집니다 — 남기려면 먼저 저장하세요.", inputs)' in upd
    # 같은 사실은 같은 말로 — 설정 변경 줄은 새로 읽는 창·언어 창과 같은 '[설정 적용]을 누르지 않은 설정 변경'(6단계 검토 후속)
    assert 'dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요.")' in upd
    assert "dirtyLossNote" not in _read("tabs/sql.js")
    for rel in ("main.js", "tabs/character/profiles.js", "tabs/sql.js", "tabs/sql/browser.js", "tabs/update.js"):
        assert "저장하지 않은 다른 입력" not in _read(rel), f"{rel}: 무엇인지 말하지 않는 옛 문장"


def test_instant_save_badges_on_every_instant_save_field():
    """계획 7 Task 8 — 스펙 2026-10-13 control-panel-ui §5-2: '바로 저장' 칸(자동 시작 두 칸·진단 로그 파일·자동 백업 두 칸·'고급 설정 보기')에는
    '바로 저장' 표시가 있다. 자동 시작·자동 백업은 카드 제목 옆(5c·5d), 진단 로그 파일은 그 칸 바로 뒤(칸과 한 덩어리 — 옆 칸과 떨어져 보이게),
    '고급 설정 보기'는 버튼 둘째 줄(사이드바 폭에 한 줄로는 안 들어간다 — 버튼 이름은 '고급 설정 보기'로만 읽히게 aria-hidden)."""
    badge = '<span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span>'
    for rel in ("tabs/monitoring/panel_prefs.js", "tabs/sql/auto_backup.js", "tabs/logs/diag_log.js"):
        assert badge in _read(rel), f"{rel}: '바로 저장' 표시 누락"
    toggle = _fn_body(_read("tabs/logs/diag_log.js"), "export function toggleHtml(")
    assert 'return `<span class="save-pair"><label id="mon-diag-log-label"' in toggle and "</span></span>`;\n}" in toggle, \
        "칸과 표시를 한 덩어리로"
    assert toggle.index("</label>") < toggle.index('class="save-badge"'), "칸 바로 뒤"
    html = _index_html()
    start = html.index('id="view-btn"')
    btn = html[start:html.index("</button>", start)]
    assert '고급 설정 보기<span class="save-badge" aria-hidden="true">바로 저장</span>' in btn
    css = _read_css("style.css")
    assert ".view-toggle { flex-wrap: wrap; row-gap: 4px; }" in css and ".view-toggle .save-badge { margin-left: 34px; }" in css
    assert ".save-pair { margin-right: 8px; }" in css and ".save-pair .save-badge { margin-left: 4px; }" in css


# ── 계획 7 검토 수정(저장 방식) ─────────────────────────────────────────────────────────────────────────────────────────────
def test_dirty_baseline_is_the_sent_form_and_never_holds_the_typed_key():
    """계획 7 검토 수정 — 저장 뒤 기준선은 다시 읽은 폼이 아니라 보낸 폼이다(dirty.capture → PUT 본문 → dirty.rebase(보낸 것)): 저장하는 동안 고친
    칸(두 번째로 넣은 키 등)은 미적용으로 남아 [설정 적용]을 다시 누를 수 있다(예전에는 그 편집을 기준선에 삼켜 "바뀐 설정이 없습니다"로 막혔다).
    API 키 칸(API_KEY)은 저장된 상태에 없는 키라 기준선(전체·키별·탭별)에 넣지 않는다 — 칸에 글이 있으면 늘 미적용, 저장되며 칸이 비면 깨끗하다.
    rebase는 기준선을 잡은 뒤 다시 판정하고(recheck), 페이지를 떠날 때(새로 읽기·종료)는 release로 판정을 끈다(떠날 때 경고 없음)."""
    src = _read("dirty.js")
    for needle in ("export function install(collect, keys = []) {", "neverSaved = new Set(keys);", "export function capture() {",
                   "return { config: collectAll ? collectAll() : {}, tabs: collectTabs ? collectTabs() : {} };",
                   "export function rebase(sent = null) {", "export function release() {"):
        assert needle in src, f"dirty.js: {needle} 누락"
    saved = _fn_body(src, "function savedPart(")
    assert "const out = { ...obj };" in saved and "for (const k of neverSaved) delete out[k];" in saved
    rebase = _fn_body(src, "export function rebase(")
    order = ["const config = sent ? sent.config : collectNow();", "const m = measureOf(savedPart(config));", "baseline = m.full;",
             "keyBaseline = m.keys;", "const tabs = sent ? sent.tabs : collectTabsNow();", "if (tabs) tabBaseline = tabStrings(tabs, true);",
             "recheck();"]
    assert [rebase.index(x) for x in order] == sorted(rebase.index(x) for x in order)
    assert "setDirty(false)" not in rebase, "기준선과 다른 폼(저장하는 동안 고친 칸·키 칸의 글)은 미적용으로 남는다 — 깨끗하다고 덮지 않는다"
    # 지금 폼(판정 쪽)은 키를 빼지 않는다 — 키 칸에 글이 있으면 기준선과 달라 미적용
    assert "return obj ? measureOf(obj) : null;" in _fn_body(src, "function measure(")
    assert "return tabs ? tabStrings(tabs) : tabBaseline;" in _fn_body(src, "function tabSnapshot(")
    assert "canonical(forBaseline ? savedPart(obj) : obj)" in _fn_body(src, "function tabStrings(")
    assert "tabBaseline = tabs ? tabStrings(tabs, true) : {};" in _fn_body(src, "export function trackTabs(")
    check = _fn_body(src, "export function recheck(")
    assert check.index("if (released) return;") < check.index("const m = measure();"), "떠나기로 했으면 다시 판정하지 않는다"
    release = _fn_body(src, "export function release(")
    assert all(x in release for x in ("released = true;", "setDirty(false);", "setDirtyKeys([]);", "setDirtyTabs([]);"))
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert boot.index('dirty.install(collectAll, ["API_KEY"]);') < boot.index("dirty.trackTabs(collectByTab);") < boot.index("dirty.rebase();")
    apply = _fn_body(main, "async function applyConfig(")
    # 폼을 모으다 실패하면(예전에는 try 밖이라 처리되지 않은 예외) 아무것도 보내지 않고 쉬운 한 줄 — 원문은 System 로그 줄 끝에만
    order = ["let snap = null;", "try {\n    snap = dirty.capture();", "} catch (err) {\n    if (!snap) {",
             'report(t("설정을 저장하지 못했습니다 — 화면의 설정을 읽지 못했습니다. 페이지를 새로 읽은 뒤 다시 누르세요"), "log-error",\n             String((err && err.message) || err));\n      return;\n    }',
             'report(t("설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");', "mod.onSaved({ ok: false"]
    assert [apply.index(x) for x in order] == sorted(apply.index(x) for x in order)
    report = _fn_body(main, "function report(")
    assert report.startswith('function report(message, css = "log-info", tech = "") {')
    assert 'logs.appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });' in report
    assert "notify(message, css);" in report


def test_api_key_result_line_names_the_service_and_a_new_key_clears_the_check():
    """계획 7 검토 수정 — [설정 적용]이 키를 저장하면 결과 줄이 어느 서비스 자리에 저장했는지와 끝 4자를 말한다(키를 넣은 뒤 서비스를 바꾸면 그
    서비스의 키가 조용히 바뀌었다 — 서버 힌트만, 키는 페이지로 오지 않는다). 키 칸의 글을 바꾸면 앞 [연결 확인]의 결과·모델 목록을 지우고 늦게
    온 답은 요청 번호로 버린다(다른 키로 받은 목록)."""
    api = _read("tabs/llm/api_view.js")
    text = _fn_body(api, "export function keySavedText(")
    assert "if (!result || !result.ok || !result.api_key_saved || !sent || !sent.API_KEY) return \"\";" in text
    assert 'return t("{0} API 키를 저장했습니다({1})", presetName(sent.API_PRESET), result.api_key_hint || "");' in text
    wire = _fn_body(api, "export async function wire(")
    assert 'document.getElementById("api-key").addEventListener("input", resetCheck);' in wire
    reset = _fn_body(api, "function resetCheck(")
    assert "testSeq += 1;" in reset and "modelList = [];" in reset
    llm = _read("tabs/llm.js")
    assert "return apiView.keySavedText(result, sent);" in _fn_body(llm, "export function apiKeySavedText(")
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    order = ["const sent = snap.config;", "const keyLine = llm.apiKeySavedText(result, sent);",
             "if (keyLine) saved = `${saved} · ${keyLine}`;", 'logs.appendLog({ channel: "system", css: "log-success", message: saved });',
             "else notify(saved, \"log-success\");"]
    assert [apply.index(x) for x in order] == sorted(apply.index(x) for x in order), "결과 줄(로그·알림)에 붙인다"


def test_apply_tooltip_names_restart_only_when_home_shows_it():
    """계획 7 검토 수정 — 바뀐 것이 없을 때 [설정 적용] 풍선은 홈의 [다시 시작]을 그 버튼이 보일 때만(서버가 켜져 있을 때 — status_card.js
    renderButtons의 조건) 가리키고, 아니면 버튼 이름 없이 언제 누를 수 있는지만 말한다(꺼진 서버의 홈에는 [다시 시작]이 없다).
    7단계 최종 검토 — 두 곳이 공용 판정 하나(service_state.restartShown)를 쓴다: 풍선이 오류 표시(error_hint — 켜지 못함·멈춤인데 메인이 아직
    살아 있다)를 보지 않아 홈이 숨긴 [다시 시작]을 가리켰다. main.js는 상태 프레임(WS status)과 부팅 /api/state.status를 그대로 들고 있다."""
    state = _read("service_state.js")
    shown = _fn_body(state, "export function restartShown(")
    for needle in ("Boolean(st.running)", "!st.error_hint", '(st.overall === "running(process)" || st.overall === "running(ready)")'):
        assert needle in shown, f"restartShown: {needle} 누락"
    main = _read("main.js")
    assert 'import { restartShown } from "./service_state.js";' in main
    upd = _fn_body(main, "function updateApplyButton(")
    assert "const homeRestart = restartShown(lastStatus);" in upd and "overall === \"running(ready)\"" not in upd
    order = ["const tip = !busy && !isDirty", '? (homeRestart ? t("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요")',
             ': t("바뀐 설정이 없습니다 — 설정을 바꾸면 누를 수 있습니다"))']
    assert [upd.index(x) for x in order] == sorted(upd.index(x) for x in order)
    status = main[main.index('on("status", (s) => {'):]
    assert "lastStatus = s || {};" in status[:status.index("\n});")]
    boot = main[main.index("async function boot()"):]
    assert boot.index("lastStatus = state.status || {};") < boot.index("updateApplyButton();"), "첫 프레임 전에도 부팅 스냅샷으로"
    card = _fn_body(_read("tabs/monitoring/status_card.js"), "function renderButtons(")
    assert "const hideRestart = !restartShown(s);" in card and "restart.hidden = hideRestart;" in card


def test_review_fixed_comments_stay_true():
    """계획 7 검토 수정 — 머리 주석이 코드와 맞다: unsaved.js의 쓰는 곳(reload.js·update.js·browser.js까지), 데이터 표 편집 주석의 끊긴 줄,
    네이티브 창 X 확인이 묻는 것(저장하지 않은 입력까지)."""
    un = _read("unsaved.js")
    head = un[:un.index("// ─────", 10)]
    for name in ("main.js", "reload.js", "tabs/update.js", "tabs/sql/browser.js", "tabs/memory.js", "tabs/character/profiles.js"):
        assert name in head, f"unsaved.js 머리: {name} 누락"
    browser = _read("tabs/sql/browser.js")
    assert "데이터 탭\n//     '초기화' 카드" not in browser and "읽었거나\n//     되돌리기가" not in browser, "끊긴 주석 줄"
    with open(os.path.join(os.path.dirname(__file__), "..", "..", "openmascotai.py"), encoding="utf-8") as f:
        entry = f.read()
    assert "창 X는 서버 실행 중·다운로드 중·미적용 변경·저장하지 않은 입력이 있으면 먼저 묻는다" in entry
    assert "창 X 확인(보고서 U2) — 서버 실행 중·다운로드 중·미적용 변경·저장하지 않은 입력이 있으면 묻는다." in entry


# ── 7단계 최종 검토 수정 ─────────────────────────────────────────────────────────────────────────────────────────────────────
def test_save_hooks_take_saved_values_from_the_sent_form():
    """7단계 최종 검토 — 탭의 저장 결과 훅(onSaved)은 '저장된 값' 기록(바꾼 값만 검사하는 규칙의 기준·저장된 켜짐/꺼짐·모델 폴백 선택)을 지금
    화면이 아니라 보낸 폼(main.js가 넘기는 sent — PUT 본문)에서 옮긴다. 저장하는 동안 고친 칸은 미적용으로 남는데(기준선도 보낸 폼), 훅이 화면을
    다시 읽으면 그 칸이 저장값이 되어 다음 [설정 적용]의 검사를 비켜 갔다(브라우저 재현 — 저장하는 동안 넣은 컨텍스트 999999·받을 주소
    'bad host!'가 다음 [설정 적용]에 그대로 실렸다). 설정을 모으는 탭(collectConfig)의 onSaved는 모두 보낸 폼을 받는다(새 탭도 이 규칙)."""
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    assert "const sent = snap.config;" in apply and "if (mod.onSaved) mod.onSaved(result, sent);" in apply
    hooks = []
    for rel in _web_js_files():
        src = _read(rel)
        if not rel.startswith("tabs/") or "export function onSaved(" not in src or "export function collectConfig(" not in src:
            continue
        head = _fn_body(src, "export function onSaved(").split("\n", 1)[0]
        assert re.match(r"export function onSaved\(result, sent(?:All)?\) \{$", head), f"{rel}: onSaved는 보낸 폼을 받는다 — {head}"
        hooks.append(rel)
    assert {"tabs/llm.js", "tabs/ttsfilter.js", "tabs/asr.js", "tabs/devices.js"} <= set(hooks), hooks
    llm = _fn_body(_read("tabs/llm.js"), "export function onSaved(")
    for needle in ("const sent = sentAll || collectConfig();", "modelSelect.markSaved(sent);",
                   "for (const f of localFields().concat(apiView.numFields())) if (sent[f.key] !== undefined) savedNums[f.key] = sent[f.key];",
                   "if (threads.value === String(sent.CPU_THREADS)) applyThreads(sent.CPU_THREADS);"):
        assert needle in llm, f"llm.js onSaved: {needle} 누락"
    assert "sentFields()" not in llm, "숫자 저장값은 키마다 보낸 값 — 지금 처리 방식으로 고르지 않는다(저장하는 동안 다시 골랐어도)"
    mark = _fn_body(_read("tabs/llm/model_select.js"), "export function markSaved(")
    assert mark.startswith("export function markSaved(sent) {")
    assert mark.index('last[k] = k === "MTP_ENABLED" ? truthy(sent[k]) : sent[k];') < mark.index("last = { ...collect() };"), \
        "보낸 폼이 먼저 — 지금 선택은 보낸 폼이 없을 때(옛 호출)만"
    remote = _fn_body(_read("tabs/devices/remote.js"), "export function onSaved(")
    for needle in ("export function onSaved(result, sent) {", "const form = sent || collect();",
                   "savedHosts[h.key] = String(form[h.key]).trim();", 'if (typeof form.ALLOW_REMOTE === "boolean") savedAllow = form.ALLOW_REMOTE;'):
        assert needle in remote, f"remote.js onSaved: {needle} 누락"
    assert "getElementById" not in remote, "저장값을 칸에서 다시 읽지 않는다"
    asr = _fn_body(_read("tabs/asr.js"), "export function onSaved(")
    assert "savedAsrOn = truthy((sent || collectConfig()).ASR_ENABLED);" in asr and "getRadio(" not in asr
    assert "preview.markSpeedSaved(sent && sent.TTS_SPEED);" in _fn_body(_read("tabs/ttsfilter.js"), "export function onSaved(")
    speed = _fn_body(_read("tabs/ttsfilter/preview.js"), "export function markSpeedSaved(")
    assert speed.startswith("export function markSpeedSaved(value) {")
    assert 'savedSpeed = typeof value === "number" && Number.isFinite(value) ? value : collectSpeed();' in speed


def test_bind_address_rule_matches_the_server():
    """받을 주소 칸의 모양 규칙은 웹(tabs/devices/remote.js hostProblem — 바꾼 칸만 막는다)과 관리 서버(config_service.host_issue — PUT /api/config가
    바꾼 값을 400으로 거부)가 같다(7단계 최종 검토 — 웹만 보던 규칙이라 웹 검사를 비켜 간 'bad host!'를 서버가 그대로 저장해 다음 기동에서 서버가
    뜨지 못했다). 정규식·마디·길이를 대조하고(파이썬 \\d는 전각 숫자까지 받아 [0-9]로 — 웹 \\d는 ASCII뿐), 서버는 토글을 반영한 뒤·숫자 검사 전에
    본다."""
    from Core.manager import config_service
    remote = _read("tabs/devices/remote.js")
    web = _fn_body(remote, "function hostProblem(")
    for needle in ('const inner = v.startsWith("[") && v.endsWith("]") ? v.slice(1, -1) : v;', 'inner.includes(":")',
                   'inner.split(":").length >= 3 && /^[0-9A-Fa-f:.]+(%[0-9A-Za-z]+)?$/.test(inner)', "/^[\\d.]+$/.test(v)",
                   'v.split(".").length === 4 && v.split(".").every((p) => /^\\d{1,3}$/.test(p) && Number(p) <= 255)',
                   "const label = /^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$/;",
                   'v.length <= 253 && v.split(".").every((p) => label.test(p))'):
        assert needle in web, f"remote.js hostProblem: {needle} 누락 — 서버 config_service.host_issue도 함께 고친다"
    assert config_service._HOST_IPV6_RE.pattern == "[0-9A-Fa-f:.]+(?:%[0-9A-Za-z]+)?"
    assert config_service._HOST_DIGITS_RE.pattern == "[0-9.]+" and config_service._HOST_OCTET_RE.pattern == "[0-9]{1,3}"
    assert config_service._HOST_LABEL_RE.pattern == "[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?"
    assert config_service._HOST_MAX_CHARS == 253
    hosts = re.search(r"const HOSTS = \[([\s\S]*?)\n\];", remote).group(1)
    assert tuple(re.findall(r'key: "([A-Z_]+)"', hosts)) == config_service.BIND_HOST_KEYS
    route = _read_core(os.path.join("manager", "routes", "config.py"))
    order = ["config_service.apply_allow_remote(data, merged)", "config_service.validate_hosts(data, merged)",
             "config_service.validate_numbers(data, merged)", "server_config._apply(merged)"]
    assert [route.index(x) for x in order] == sorted(route.index(x) for x in order)


def test_leave_tab_rechecks_unsaved_input_after_the_dialog():
    """7단계 최종 검토 — 떠나기 창이 열린 동안 그 입력의 [저장](누르고 기다리던 기억 메모·프로필 이름)이 끝날 수 있다(예전 주석은 창이 열린 동안
    바뀌는 것이 없다고 했다). 답을 받은 뒤 저장하지 않은 입력을 다시 보고, 이제 없으면 [이 탭에 머물기]여도 누른 탭으로 간다(물은 까닭이 없다)."""
    leave = _fn_body(_read("main.js"), "async function leaveTabTo(")
    order = ['const inputs = from === name ? "" : unsaved.names(from);', "const go = await confirmDialog(leaveTabDialog(inputs));",
             "// 창이 열린 동안", "if (!go && unsaved.names(from)) return;", "showTab(name);"]
    assert [leave.index(x) for x in order] == sorted(leave.index(x) for x in order)
    assert "바뀌는 것 없음" not in leave, "창이 열린 동안 [저장]이 끝날 수 있다 — 바뀌는 것이 없다는 옛 주석"


def test_failure_card_retry_asks_before_losing_changes():
    """7단계 최종 검토(6단계에서 넘어온 것) — 실패 카드의 [다시 시도]는 location.reload()로 바로 새로 읽지 않는다: 탭 하나만 실패해 나머지 탭을
    쓰던 중이면 적용하지 않은 설정 변경·저장하지 않은 입력이 있을 수 있다 — 있으면 사라지는 것을 패널 안 창으로 먼저 묻고(reload.js reloadLossLines —
    새로 읽는 다른 창과 같은 줄, 빨강), 새로 읽기는 reloadPage(떠날 때 경고를 끄고 보던 탭으로 돌아온다)로 한다. [설정 적용]이 저장하는 동안은
    새로 읽지 않고 한 줄로 알린다(저장 결과 처리가 끊긴다)."""
    main = _read("main.js")
    assert "location.reload(" not in _js_code(main), "새로 읽기는 reload.js reloadPage 하나로(주석·글자열은 빼고 본다)"
    assert 'import { inputLossLine, reloadLossLines, reloadPage, reloadState } from "./reload.js";' in main
    assert 'retry.addEventListener("click", retryLoad);' in _fn_body(main, "function failureCard(")
    retry = _fn_body(main, "async function retryLoad(")
    order = ["if (applying) {", 't("설정을 저장하는 중입니다 — 저장이 끝난 뒤 [다시 시도]를 누르세요")', "if (dirty.isDirty() || unsaved.any()) {",
             "if (!(await confirmDialog(retryDialog()))) return;", "// 창이 열린 동안", "reloadPage({ tab: activeTab() });"]
    assert [retry.index(x) for x in order] == sorted(retry.index(x) for x in order)
    ask = _fn_body(main, "function retryDialog(")
    for needle in ('title: t("페이지를 새로 읽을까요?")', "...reloadLossLines()", 'confirm: t("새로 읽기")', "danger: true"):
        assert needle in ask, f"retryDialog: {needle} 누락"


def test_turning_advanced_off_rewrites_a_blocked_notice_with_an_advanced_label():
    """7단계 최종 검토(넘어온 것) — [설정 적용]을 막은 고급 칸의 알림 중 칸 이름표(고급 화면용 기술 용어 — '컨텍스트')가 든 것([켜고 그 칸으로 가기]
    뒤의 알림, 고급 화면에서 막힌 알림)이 '고급 설정 보기'를 끈 뒤에도 기본 화면에 남았다 — 끌 때 아직 떠 있으면 쉬운 이름의 같은 알림(창에서
    [취소]를 골랐을 때와 같은 글, 다른 처리 방식 화면의 칸이면 그 화면으로 가는 길)으로 바꿔 쓴다. 다른 알림으로 바뀌었거나 닫혔으면 그대로 둔다."""
    main = _read("main.js")
    assert 'import { notify, rewriteNotice } from "./notice.js";' in main
    block = _fn_body(main, "async function blockedByInvalidFields(")
    assert block.count("notifyBlocked(") == 2 and 'notify(t("설정을 적용하지 않았습니다 — {0}", first.message)' not in block
    keep = _fn_body(main, "function notifyBlocked(")
    assert 'notify(text, "log-error");' in keep and 'levelOf(problem.key) === "advanced" ? { text, problem } : null' in keep
    plain = _fn_body(main, "function plainBlockNotice(")
    assert 'p.input && p.input.closest("[hidden]") ? otherViewNotice(plain, p.view)' in plain
    assert 't("설정을 적용하지 않았습니다 — \'고급 설정 보기\'를 켜고 \'{0}\' 칸의 값을 고치세요", plain)' in plain
    start = main.index('window.addEventListener("oma:view-changed", () => {\n  if (view.isAdvanced() || !labelNotice) return;')
    handler = main[start:main.index("\n});", start)]
    order = ["const { text, problem } = labelNotice;", "labelNotice = null;", "const plain = hiddenFieldName(problem);",
             "if (plain) rewriteNotice(text, plainBlockNotice(problem, plain));"]
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order)
    body = _fn_body(_read("notice.js"), "export function rewriteNotice(")
    assert "p.box.hidden" in body and "p.msg.textContent !== String(from)" in body and "p.msg.textContent = text;" in body


def test_key_hint_follows_the_picked_service():
    """계획 8 — 서비스를 바꾸면(저장 전) 그 서비스에 저장된 키의 힌트·[삭제]를 바로 보인다: 서버가 서비스마다 힌트를 싣고(GET /api/config의
    API_KEY_HINTS), refreshKeyHint가 답이 온 때 고른 서비스로 고른다. 그 표가 없는 옛 서버면 예전처럼 저장된 서비스만 안다."""
    refresh = _fn_body(_read("tabs/llm/api_view.js"), "async function refreshKeyHint(")
    assert "const hints = cfg.API_KEY_HINTS;" in refresh
    assert "Object.prototype.hasOwnProperty.call(hints, sel.value)" in refresh
    assert "setKeyState(Boolean(hints[sel.value]), hints[sel.value]);" in refresh
    assert refresh.index("cfg.API_KEY_HINTS") < refresh.index("cfg.API_PRESET === sel.value"), "서비스별 힌트가 먼저 — 옛 서버만 저장된 서비스로"
    assert 't("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다")' in refresh


def test_boot_reconnect_and_reload_never_leave_the_user_lost():
    """계획 8 — 부팅·다시 연결·새로 읽기의 마무리(관리 패널 1단계·5b·5d·7단계 후속):
    · 부팅 실패 카드는 쉬운 한 줄과 '▸ 자세히'(원문) — "사유: <원문>"·'관리 서버'·프로그램 파일 이름을 기본 화면에 내지 않는다.
    · 한 탭을 둘이 나눠 그리는 모듈(목소리·음성 인식)의 실패는 "이 탭"이 아니라 그 부분 이름으로.
    · 사유 없는 응답(본문 없는 500)은 tErr가 쉬운 한 줄로 — "POST /api/… → 500" 요청 원문은 기본 화면에 나오지 않는다.
    · 새로 읽은 뒤 포커스는 body가 아니라 넘겨받은 자리(언어 버튼·프로필 카드 제목) 또는 지금 탭 버튼.
    · 다시 붙으면 저장하지 않은 입력·미적용 여부를 다시 알리고(관리 패널이 다시 켜졌을 수 있다), 받는 중 목록을 /api/state로 다시 맞춘다.
    · 로그창이 생기기 전에 온 줄은 받아 두었다가 붙이고, '고급 설정 보기' 배선은 한 번만."""
    main = _read("main.js")
    card = _fn_body(main, "function failureCard(")
    assert card.startswith("function failureCard(id, title, reason) {"), "쓰지 않는 매개변수(안내 줄·원문)는 없다 — 원문은 prependFailure가 채운다"
    assert 'card.insertAdjacentHTML("beforeend", moreHtml(`${id}-more`));' in card
    assert "fillMore(`${card.id}-more`, tech);" in _fn_body(main, "function prependFailure(")
    boot_fail = _fn_body(main, "function showBootFailure(")
    assert 't("사유: {0}"' not in main, "원문은 '▸ 자세히'에만"
    assert ('t("관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요")' in boot_fail)
    # '▸ 자세히'는 원문(서버 tech — 번역 틀이 있으면 옮긴다)과 서버 사유 괄호를 뗀 요청 줄 — 닿지 못했으면 요청 줄 없이(8단계 검토: 영어 화면에도
    # 한국어 사유가 원문 그대로 나왔다)
    assert ('const tech = err ? [tMsg({ tech: err.tech || "", tech_i18n: err.techI18n }, "tech"), !err.network && requestLine(err)] : [];'
            in boot_fail)
    assert "err && err.message" not in boot_fail, "요청 줄은 requestLine으로만(서버 사유 괄호를 뗀다)"
    line = _fn_body(main, "function requestLine(")
    assert "err.detail && message.endsWith(` (${err.detail})`) ? message.slice(0, -(err.detail.length + 3)) : message" in line
    assert "boot().catch((err) => showBootFailure(err));" in main
    # 부분 이름은 화면에 보이는 카드 제목 그대로('듣기' — 8단계 검토)
    assert re.search(r'const PART_NAMES = \{\n  ttsfilter: "목소리", // loc-key\n  asr: "듣기", // loc-key\n\};', main)
    tab_fail = _fn_body(main, "function showTabFailure(")
    assert 't("이 탭의 {0} 부분을 불러오지 못했습니다", part)' in tab_fail
    assert ('t("{0} 탭의 {1} 부분을 불러오지 못해 그 설정은 저장에서 뺍니다(저장된 값은 그대로입니다) — 그 탭에서 [다시 시도]를 눌러 보세요"'
            in main)
    i18n = _read("i18n.js")
    t_err = _fn_body(i18n, "export function tErr(")
    assert "if (err && !err.detail && err.status) return t(NO_REASON);" in t_err
    assert (t_err.index("return err.detailI18n.map(") < t_err.index("return t(NO_REASON);")
            < t_err.index("return t((err && (err.detail || err.message))")), "서버 사유가 먼저, 원문 폴백은 끝"
    assert 'import { api, NO_REASON } from "./api.js";' in i18n
    assert ('export const NO_REASON = "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key'
            in _read("api.js"))
    # 새로 읽은 뒤 포커스
    focus = _fn_body(main, "function focusAfterReload(")
    for needle in ("el.getClientRects().length", 'el.setAttribute("tabindex", "-1");', "document.activeElement === el",
                   'document.querySelector(".nav-btn.active")', "btn.focus();"):
        assert needle in focus, needle
    boot = main[main.index("async function boot()"):]
    assert boot.index("if (back && back.tab) showTab(back.tab);") < boot.index("if (back) focusAfterReload(back.focus);") < \
        boot.index("connect();")
    assert 'reloadPage({ tab: activeTab(), focus: "lang-btn" });' in main
    assert 'reloadPage({ tab: "character", focus: "ch-profiles-title",' in _read("tabs/character/profiles.js")
    assert 'id="ch-profiles-title"' in _read("tabs/character/profiles.js")
    assert "focus?" in _read("reload.js")
    # 다시 붙을 때 — 받는 중 목록은 부팅 때 읽은 /api/state로 채워 두고, 첫 연결은 그 사이 받는 중이던 것이 있을 때만·다시 붙으면 늘 다시 맞춘다.
    # 다운로드 탭(library.js refreshState)과 같은 두 가드 — 늦게 온 옛 응답은 버리고, 요청 뒤 진행 메시지를 받은 키는 덮지 않는다(8단계 검토)
    assert 'on("reconnect", reportDirty);' in main
    assert 'on("open", onSocketOpen);' in main and 'on("open", resyncDownloads);' not in main
    opened = _fn_body(main, "function onSocketOpen(")
    assert "if (first && !runningDownloads.size) return;" in opened and "resyncDownloads();" in opened
    boot = main[main.index("async function boot()"):]
    assert boot.index("for (const p of Object.values(state.downloads || {})) trackDownload(p);") < boot.index("connect();"), \
        "부팅 때 읽은 목록으로 먼저 채운다"
    resync = _fn_body(main, "async function resyncDownloads(")
    for needle in ("const seq = ++resyncSeq;", "const since = progressSeq;", 'api.get("/api/state")', "if (seq !== resyncSeq || !state) return;",
                   "if ((downloadSeen.get(key) || 0) > since) continue;"):
        assert needle in resync, f"resyncDownloads: {needle} 누락"
    assert "runningDownloads.clear();" not in resync, "요청 뒤 진행 메시지를 받은 키까지 지우지 않는다"
    progress = main[main.index('on("download_progress", (p) => {'):]
    assert "downloadSeen.set(p.key, ++progressSeq);" in progress[:progress.index("});")]
    # 로그창 전의 줄·스위치 배선 한 번
    logs = _read("tabs/logs.js")
    append_log = _fn_body(logs, "export function appendLog(")
    assert "if (early.length < EARLY_MAX) early.push(p);" in append_log
    assert "for (const p of early.splice(0)) appendLog(p);" in _fn_body(logs, "export function init(")
    install = _fn_body(_read("view.js"), "export function install(")
    assert install.index("if (installed) return;") < install.index("installed = true;") < install.index("addEventListener")


def test_voice_file_warnings_point_at_the_marked_rows():
    """계획 8 — 한 알림에 긴 경고를 이어 붙이지 않는다(관리 패널 7단계 후속: 목소리 파일 경고·프로필 불러오기 경고의 대시·구분자 쌓임).
    [설정 적용]의 목소리 파일 경고와 프로필 불러오기의 목소리 파일 경고는 "목소리 파일 N개를 확인하세요(목소리·듣기 탭에 표시했습니다)"로 짧게
    알리고, 목소리·듣기 탭이 그 줄에 단다 — 프로필 불러오기는 페이지를 새로 읽으므로 경고를 넘겨(reload.js refWarnings) 기본 목소리 정보를 받은
    뒤(줄을 다시 그린 뒤) 단다. 그 밖의 [설정 적용] 경고는 저장 줄의 머리와 첫 경고만(한 줄에 대시 하나). 감정 키·틀은 공용 voice_file_notes.js."""
    notes = _read("voice_file_notes.js")
    assert 'export const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}"; // loc-ignore' in notes
    part = _fn_body(notes, "export function refPart(")
    assert "meta.tpl === REF_MSG_TPL ? meta : meta.args[0]" in part and "return part.args[2] ? part : null;" in part
    assert 't("목소리 파일 {0}개를 확인하세요(목소리·듣기 탭에 표시했습니다)", n)' in _fn_body(notes, "export function refWarningPointer(")
    # 수는 목소리 파일 수 — 같은 감정 키(args[2])의 경고 여럿은 한 파일(8단계 검토 — 한 파일에 경고가 둘이면 "2개"라고 했다)
    assert ("return new Set((items || []).map((m) => refPart(m)).filter(Boolean).map((part) => String(part.args[2]))).size;"
            in _fn_body(notes, "export function refWarningCount("))
    assert not re.search(r'from "\./tabs/', notes), "공용 모듈 — 탭을 import하지 않는다"
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    for needle in ("const refWarned = refWarningCount((result && result.warnings_i18n) || []);",
                   'if (refWarned) notify(`${saved} · ${refWarningPointer(refWarned)}`, "log-warning");',
                   'else if (warned.length) notify(`${t("설정을 저장했습니다")} · ${warned[0]}`, "log-warning");'):
        assert needle in apply, needle
    assert 'notify(saved + " · " + warned[0]' not in apply
    pf = _read("tabs/character/profiles.js")
    load = _fn_body(pf, "async function loadProfile(")
    for needle in ("const refWarnings = metas.filter((m) => refPart(m));",
                   "const notes = warningTexts(out).filter((_, i) => !refPart(metas[i]));",
                   "if (refWarnings.length) parts.push(refWarningPointer(refWarningCount(refWarnings)));",
                   'notice: parts.join(" · "), refWarnings,'):
        assert needle in load, needle
    tf = _read("tabs/ttsfilter.js")
    assert "refAudio.loadRefDefaults().then(() => {" in tf
    assert "if (back && Array.isArray(back.refWarnings) && back.refWarnings.length) refAudio.showRefWarnings(back.refWarnings);" in tf
    assert "refWarnings?" in _read("reload.js")
    assert 'import { refPart } from "../../voice_file_notes.js";' in _read("tabs/ttsfilter/ref_audio.js")
    pv = _read("tabs/ttsfilter/preview.js")
    play = _fn_body(pv, "export async function playPreview(")
    assert play.index('logLine(t("미리 듣기: {0}", tErr(err)), css, tech);') < play.index('line.scrollIntoView({ block: "nearest" });')


def test_log_cards_and_advanced_labels_use_plain_names():
    """계획 8 — 기록·진단 탭의 두 로그 카드는 스펙 이름(control-panel-ui §2 표 — '서버 기록'·'대화 모델 기록', 진단 글이 이미 "서버 기록"이라
    부른다). 고급 칸의 이름표(기술 용어 그대로)에는 숨긴 값 알림이 쓰는 쉬운 이름을 괄호로 덧붙인다(둘이 서로를 품으면 덧붙이지 않는다 —
    "빠른 생성 (MTP)"·"빠른 생성") — 알림의 [보기]로 옮겨 간 칸이 알림이 말한 칸인지 이을 수 있게(관리 패널 7단계 후속). 홈 '연결된 캐릭터 앱'
    풍선은 오늘의 이름 규칙(이름을 보내지 않은 기기 — '이 컴퓨터'·'안경'·주소, 이 컴퓨터의 기기는 풍선에 주소 없음)대로."""
    logs = _read("tabs/logs.js")
    assert '<h3>${t("서버 기록")}</h3>' in logs and '<h3>${t("대화 모델 기록")}</h3>' in logs
    old = re.compile(r'\bt\("[^"]*(?:System 로그|LLM 로그)')
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                with open(os.path.join(root, n), encoding="utf-8") as f:
                    assert not old.search(f.read()), f"{n}: 옛 로그 카드 이름이 화면 글에"
    hv = _read("hidden_values.js")
    plain = _fn_body(hv, "export function labelPlainNames(")
    for needle in ("document.querySelectorAll('[data-setting][data-level=\"advanced\"]')",
                   'el.matches("fieldset") ? el.querySelector(":scope > legend") : el.querySelector("label, legend")',
                   'if (!label || label.querySelector(".plain-name")) continue;',
                   "if (!own || own.includes(plain) || plain.includes(own)) continue;",
                   'span.className = "plain-name muted";', "span.textContent = ` (${name})`;"):
        assert needle in plain, needle
    assert "innerHTML" not in plain
    main = _read("main.js")
    assert main.index("markPanelOnlyFields();       //") < main.index("hiddenValues.labelPlainNames();") \
        < main.index("hiddenValues.install();")
    assert ".plain-name { font-weight: normal; }" in _read_css("style.css")
    mon = _read("tabs/monitoring.js")
    assert "(없으면 주소)" not in mon and "보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다" in mon


def test_presses_right_after_a_press_neither_double_nor_vanish():
    """계획 8 — 누른 뒤 바로 일어나는 일(관리 패널 5c·5d·6·7단계 후속):
    기억 고치는 줄의 [저장]이 도는 동안 더 친 글은 버리지 않는다(줄을 연 채, 기준은 보낸 값 — 다시 그려도 친 글을 옮긴다). 데이터 탭에서 같은
    카드의 진행 줄("백업 파일을 만드는 중…")을 다른 버튼의 거절 문장이 덮지 않고, 파일을 고르는 사이 서버가 켜졌거나 다른 작업이 시작됐으면
    말없이 끝나지 않는다. 홈 [다시 시작]은 '다시 시작하는 중' 프레임(또는 5초)까지 바쁨 — 빠른 두 번째 누름이 다시 시작을 두 번 돌리지 않는다.
    [컨셉 만들기]의 첫 단계 줄은 0.3초 뒤 — 바로 거절되면 "불러오는 중…"이 번쩍이지 않는다. 패널 안 창을 닫은 Enter를 누르고 있어도 그 반복이
    연 버튼을 다시 눌러 창을 또 열지 않는다(scripts/ui/check_panel_behavior.py의 파일 고르기 점검)."""
    mem = _read("tabs/memory.js")
    typed = _fn_body(mem, "function typedInRow(")
    assert 'if (!row || row.dataset.row !== String(id)) return null;' in typed
    grid = _fn_body(mem, "function renderGrid(")
    assert grid.index("const carry = editingId === null ? null : typedInRow(editingId);") < grid.index("grid.replaceChildren(table);")
    assert "editRow(f, carry)" in grid
    row = _fn_body(mem, "function editRow(")
    assert row.startswith("function editRow(f, carry = null) {")
    assert row.index("sel.dataset.orig = sel.value;") < row.index("input.value = carry.content;"), "기준은 저장된 값, 칸에는 친 글"
    save = _fn_body(mem, "function onSave(")
    for needle in ("const typed = typedInRow(id);",
                   "const more = Boolean(typed) && (typed.content.trim() !== cleaned || typed.category !== category);",
                   "if (!more) editingId = null;",
                   't("고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요")'):
        assert needle in save, needle
    assert "editingId = null;\n      say(" not in save
    sql = _read("tabs/sql.js")
    assert 'if (line !== busyLine) say(line, t(OTHER_JOB), "log-warning", [], { log: false });' in _fn_body(sql, "function refuseWhileBusy(")
    refuse = _fn_body(sql, "function refuseImport(")
    assert refuse.index('if (refuseWhileBusy(importBtn, "sql-backup")) return true;') < refuse.index("if (!isBlocked(importBtn)) return false;") \
        < refuse.index('say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });')
    for fn, line in (("async function onExport()", "sql-backup"), ("async function onImportFile(ev)", "sql-backup"),
                     ("async function onClearLogs()", "sql-reset"), ("async function onResetSettings()", "sql-reset")):
        body = _fn_body(sql, fn)
        assert f'busy = true;\n  busyLine = "{line}";' in body and 'busy = false;\n    busyLine = "";' in body, fn
    assert _fn_body(sql, "async function onImportFile(ev)").count("if (refuseImport(importBtn)) return;") == 2
    mon = _read("tabs/monitoring.js")
    assert 'import { isBusy, setBusy } from "../busy.js";' in mon and "const RESTART_HOLD_MS = 5000;" in mon
    for needle in ("if (isBusy(restartBtn)) return;", "holdRestart(true);",
                   'if (!(await callServerApi("/api/server/restart", RESTART_FAILED))) holdRestart(false);'):
        assert needle in mon, needle
    hold = _fn_body(mon, "function holdRestart(")
    assert "restartHold = on ? setTimeout(() => holdRestart(false), RESTART_HOLD_MS) : null;" in hold and "setBusy(btn, on);" in hold
    status = _fn_body(mon, "function applyStatus(")
    assert status.index('if (restartHold && s && s.overall === "restarting") holdRestart(false);') < status.index("running = statusCard.active(s);")
    call = _fn_body(mon, "async function callServerApi(")
    assert "return true;" in call and "return false;" in call
    ch = _read("tabs/character.js")
    assert "const FIRST_STAGE_DELAY_MS = 300;" in ch
    click = ch[ch.index('btn.addEventListener("click", async () => {'):]
    click = click[:click.index("\n  });")]
    assert click.index("firstStageTimer = setTimeout(() => {") < click.index('say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));') \
        < click.index("}, FIRST_STAGE_DELAY_MS);") < click.index('await api.post("/api/character/generate"')
    assert click.index("} finally {") < click.rindex("clearTimeout(firstStageTimer);")
    progress = ch[ch.index('on("concept_gen"'):]
    progress = progress[:progress.index("});")]
    assert progress.index("clearTimeout(firstStageTimer);") < progress.index("say(t(STAGE_TEXT[p.stage]));")
    pw = _read("panel_window.js")
    hold = _fn_body(pw, "function holdEnterRepeats(")
    for needle in ('if (e.key === "Enter" && e.repeat) {', "e.preventDefault();", "e.stopImmediatePropagation();",
                   "} else if (!e.repeat) {", 'const onUp = (e) => { if (e.key === "Enter") off(); };',
                   'document.addEventListener("keydown", onDown, true);', 'document.addEventListener("keyup", onUp, true);'):
        assert needle in hold, needle
    assert _fn_body(pw, "export function focusBack(").startswith("export function focusBack(at) {\n  holdEnterRepeats();")


def test_small_accessibility_and_look_fixes():
    """계획 8 — 작은 접근성·모양(관리 패널 3a·5b·5c·5d 후속): 사용량을 잴 수 없는 그래픽카드는 막대를 숨긴다(빈 막대는 "0% 사용"으로 읽혔다 —
    오른쪽 글이 모른다고 말한다). 켜진 세그먼트 버튼의 포커스 테두리는 어두운 글자색(파란 바탕과 2.3:1 → 약 5.8:1). API 사용량 [오늘]/[이달]도
    이름 있는 묶음·aria-pressed(다른 세그먼트 토글과 같다). 기기 연결 탭의 "지금은 이 컴퓨터만…"은 다음 할 일이라 노란 경고 모양이 아니다.
    연결 끊김 배너(role=status)는 패널 안 창이 떠 있어도 inert로 잠그지 않는다 — 창이 닫힌 뒤에야 끊김을 알렸다. 캐릭터 탭의 값이 든 접기는
    펼친다. 홈 '처음 설정' ③은 비어 있는 칸(이름이나 컨셉)으로 간다."""
    meter = _read("gpu_meter.js")
    assert "row.bar.hidden = value === null;" in meter and "if (value !== null) row.bar.value = value;" in meter
    assert "value === null ? 0 : value" not in meter
    css = _read_css("style.css")
    assert ".seg button.active:focus-visible { outline-color: #0d1220; }" in css
    usage = _read("tabs/logs/usage.js")
    for needle in ('<div class="seg" id="mon-usage-range" role="group" aria-label="${t("사용량 기간")}">',
                   '<button type="button" data-range="today" class="active" aria-pressed="true">',
                   '<button type="button" data-range="month" aria-pressed="false">',
                   'b.setAttribute("aria-pressed", String(b === btn));'):
        assert needle in usage, needle
    assert 'id="dev-address-off" class="card-note" hidden' in _read("tabs/devices/remote.js")
    pw = _read("panel_window.js")
    assert 'const NEVER_LOCKED = ["conn-banner"];' in pw
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        html = f.read()
    assert '\n<div id="conn-banner"' in html, "배너는 body의 직접 자식(앱 밖, 들여쓰기 없음) — 잠그기는 body의 자식만 본다"
    ch = _read("tabs/character.js")
    fold = _fn_body(ch, "function openFoldWithValues(")
    assert 'some((el) => el.value !== "")) fold.open = true;' in fold and "fold.open = false" not in fold
    assert 'for (const id of ["ch-user-more", "ch-material-more"]) openFoldWithValues(id);' in _fn_body(ch, "export function applyConfig(")
    card = _read("tabs/monitoring/setup_card.js")
    assert 'key: ch.ok ? "" : ch.name === true ? "CHARACTER_CONCEPT" : "CHARACTER_NAME" },' in card
    paint = _fn_body(card, "function paintStep(")
    assert paint.index("if (stepSigs.get(s.id) === sig) return;") < paint.index('if (go) go.dataset.key = step.key || "";')
    assert 'step.text, step.key || ""]);' in paint
    assert 'if (go) goTab(go.dataset.go, go.dataset.key || "");' in card


def test_contract_needles_left_from_phase_2():
    """관리 패널 2단계 마무리에서 남긴 바늘 둘(계획 8): 사이드바는 업데이트 배너가 나타나거나 커져도 지금 탭 버튼을 보이게 둔다(main.js —
    ResizeObserver가 탭 목록과 배너를 함께 본다), '기록·진단' 탭의 API 사용량 주기 조회는 하나다(타이머가 늘어 같은 요청이 겹치지 않게)."""
    main = _read("main.js")
    assert "observer.observe(list);" in main and "if (banner) observer.observe(banner);" in main
    assert _read("tabs/logs/usage.js").count("setInterval(") == 1


def test_exit_dialog_names_a_running_merge_and_concept_like_the_native_close_confirm():
    """점검 2026-11-17 S-14: [프로그램 종료] 창도 합친 모델 만들기·컨셉 만들기가 도는 중이면 그 줄을 보인다 — 종료하면 그 작업이 그 자리에서
    버려진다. 문장은 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS의 merge·concept)과 같고, 진행 여부는 ws lora_merge(running)·concept_gen
    (단계 — done·error면 끝)으로 안다."""
    import openmascotai
    main = _read("main.js")
    body = _fn_body(main, "function exitReasons()")
    for reason, flag in (("merge", "mergeRunning"), ("concept", "conceptRunning")):
        ko = openmascotai.CLOSE_TEXTS["ko"][reason].removeprefix("· ")
        assert f'if ({flag}) lines.push(t("{ko}"));' in body, f"{reason}: 네이티브 확인창과 같은 문장이어야 한다"
    assert 'on("lora_merge", (p) => { mergeRunning = Boolean(p && p.running); });' in main
    assert 'on("concept_gen", (p) => { conceptRunning = Boolean(p && p.stage && p.stage !== "done" && p.stage !== "error"); });' in main
