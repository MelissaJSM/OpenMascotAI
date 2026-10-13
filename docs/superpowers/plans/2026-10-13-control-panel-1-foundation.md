# 관리 패널 사용자 중심 UI 1단계 — 기반(고급 스위치·분류 표·주소창 옵션·수집기) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널에 '고급 설정 보기' 스위치(바로 저장, 처음엔 꺼짐)와 그 스위치가 숨길 대상을 표시하는 규칙(`data-level="advanced"`), 서버 설정 키 66개의 화면 단계 표, 검사·촬영용 주소창 옵션(`?view=`·`?lang=`), 기본 화면 글 수집기를 만든다. 탭 내용은 아직 바꾸지 않는다(2~6단계).

**Architecture:** 서버는 `data/ui_prefs.json`에 `show_advanced` 키 하나를 더하고(`Core/runtime/ui_prefs.py`) `GET/PUT /api/ui-view`로 읽고 쓴다(`Core/manager/routes/ui_language.py`). 웹은 새 모듈 `js/view.js`가 저장값(또는 주소창 `?view=`)으로 `<body>`에 `show-advanced`를 붙이고 떼며, CSS 한 줄이 스위치가 꺼졌을 때 `[data-level="advanced"]`를 숨긴다. 새 모듈 `js/levels.js`는 설정 키 → 기본/고급/내부 표의 단일 출처이고 웹 계약 테스트가 서버 `SETTING_APPLY`와 대조한다. `js/i18n.js`는 주소창 `?lang=`을 저장 없이 따른다. 수집기 `scripts/ui/collect_panel.py`는 playwright로 `?view=simple&lang=ko|en` 화면의 보이는 글을 모아 덩어리 0의 `scripts/ui/check_simple_view.py`로 검사한다. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §7·§9-1·§12-1, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4-2.

**Tech Stack:** Python 3.13(FastAPI·pytest), 바닐라 ES 모듈 JS, CSS, playwright(`uv run --with playwright`).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`(이미 있다 — 스펙 커밋 0ff1e926까지).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다.
- 서버 테스트는 `OpenMascotAI_Server` 폴더에서 `$PY -m pytest <파일> -q`, 스크립트 테스트는 저장소 루트에서 `$PY -m pytest scripts/ui -q`.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싼다. index.html의 한국어 글·`title`은 번역 표(`Ui/web/i18n/en.json`)에 영어가 있어야 하고, 저장소 루트에서 `$PY -m pytest scripts/i18n -q`가 통과해야 한다.
- 한국어가 든 파일은 heredoc 대신 Write/Edit 도구로 쓴다. 이 환경의 Write/Edit는 `\uXXXX` 같은 이스케이프를 풀어 저장한 사고가 있었다 — JS·JSON에 `\u`를 쓰지 않는다.
- 웹 JS는 Node 없이 정적 계약 테스트(`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`)로만 지킨다. 새 모듈은 그 파일의 괄호 균형 목록(`test_js_modules_have_balanced_brackets`)에 넣는다.
- 커밋 메시지 끝에 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` 한 줄. 구현자는 각 Task 끝의 커밋을 그대로 한다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/runtime/ui_prefs.py` | `show_advanced()`·`set_show_advanced()` 추가(기본 False) |
| `OpenMascotAI_Server/Core/manager/routes/ui_language.py` | `GET/PUT /api/ui-view` 추가 |
| `OpenMascotAI_Server/tests/runtime/test_ui_prefs.py` | 새 값 테스트 3개 |
| `OpenMascotAI_Server/tests/manager/test_routes_ui_language.py` | 새 API 테스트 6개 |
| `OpenMascotAI_Server/Ui/web/js/levels.js` (새) | 설정 키 66개 → `basic`/`advanced`/`internal` 표, `levelOf(key)` |
| `OpenMascotAI_Server/Ui/web/js/view.js` (새) | '고급 설정 보기' 상태·저장·주소창 옵션·`oma:view-changed` |
| `OpenMascotAI_Server/Ui/web/js/i18n.js` | `langFromQuery()` + `loadI18n()`이 주소창 `?lang=`을 저장 없이 따름 |
| `OpenMascotAI_Server/Ui/web/js/main.js` | `view.install()`·`view.load()` 부팅 배선, 스위치를 끄면 숨은 탭에서 첫 탭으로 |
| `OpenMascotAI_Server/Ui/web/index.html` | 사이드바 아래 묶음에 `#view-btn`(언어 토글 바로 위) |
| `OpenMascotAI_Server/Ui/web/css/style.css` | `.view-toggle` 스위치 모양 + `body:not(.show-advanced) [data-level="advanced"]` 숨김 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 한국어 문구 3개의 영어 |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 계약 테스트 3개 + 괄호 균형 목록에 새 모듈 2개 |
| `scripts/ui/collect_panel.py` (새) | 기본 화면 글 수집기(playwright, 순수 함수 + `collect()` + 명령줄) |
| `scripts/ui/test_collect_panel.py` (새) | 수집기 순수 함수 테스트 6개 |

---

### Task 1: 서버 — `ui_prefs`에 '고급 설정 보기' 값

**Files:**
- Modify: `OpenMascotAI_Server/Core/runtime/ui_prefs.py` (머리 주석 + 파일 끝)
- Test: `OpenMascotAI_Server/tests/runtime/test_ui_prefs.py` (파일 끝)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_ui_prefs.py` 끝에 덧붙인다(Edit 도구).

```python


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) ─────────────────────
def test_show_advanced_defaults_off_and_roundtrips():
    assert ui_prefs.show_advanced() is False
    ui_prefs.set_show_advanced(True)
    assert ui_prefs.show_advanced() is True
    ui_prefs.set_show_advanced(False)
    assert ui_prefs.show_advanced() is False


@pytest.mark.parametrize("value", [1, "true", None])
def test_set_show_advanced_rejects_non_bool(value):
    with pytest.raises(ValueError):
        ui_prefs.set_show_advanced(value)
    assert ui_prefs.show_advanced() is False


def test_show_advanced_keeps_other_prefs():
    ui_prefs.set_language("en")
    ui_prefs.set_show_advanced(True)
    with open(ui_prefs.prefs_path(), encoding="utf-8") as f:
        assert json.load(f) == {"language": "en", "show_advanced": True}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_ui_prefs.py -q`
Expected: FAIL — `AttributeError: module 'Core.runtime.ui_prefs' has no attribute 'show_advanced'`

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/runtime/ui_prefs.py` 머리 주석의 아래 줄을 Edit로 바꾼다.

바꾸기 전:
```python
# 관리 패널을 켤 때 서버 자동 시작(F11, 기본 꺼짐 — 결정 G10. 이 PC의 설치에 딸린 값이라 DB 백업·복원을 따라가지 않는다).
```
바꾼 뒤:
```python
# 관리 패널을 켤 때 서버 자동 시작(F11, 기본 꺼짐 — 결정 G10. 이 PC의 설치에 딸린 값이라 DB 백업·복원을 따라가지 않는다),
# '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7, 기본 꺼짐 — 화면 표시만 바꾼다).
```

같은 파일 머리의 EN 줄을 바꾼다.

바꾸기 전:
```python
#     log file (default off) and starting the main server with the panel (default off). Every write merges into the
```
바꾼 뒤:
```python
#     log file (default off), starting the main server with the panel (default off) and "show advanced settings"
#     (default off, display only). Every write merges into the
```

파일 끝에 덧붙인다.

```python


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7, 공통 설계 §4-2) ───────────
def show_advanced() -> bool:
    """관리 패널이 고급 항목(세부 조정·기록·진단·데이터 표 편집)을 보이는가 — 기본 꺼짐. 화면 표시만 바꾸고 설정값은 그대로다."""
    return _read_all().get("show_advanced") is True


def set_show_advanced(enabled: bool) -> None:
    """'고급 설정 보기' 켜기·끄기 저장(다른 설정은 그대로). bool이 아니면 ValueError."""
    if not isinstance(enabled, bool):
        raise ValueError(f"show advanced must be bool: {enabled!r}")
    _update(show_advanced=enabled)
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `$PY -m pytest tests/runtime/test_ui_prefs.py -q`
Expected: PASS — 새 테스트 5개(매개변수화 3 포함)를 포함해 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/ui_prefs.py OpenMascotAI_Server/tests/runtime/test_ui_prefs.py
git commit -m "feat(server): ui_prefs에 '고급 설정 보기'(show_advanced, 기본 꺼짐) — 관리 패널 화면 표시용(스펙 2026-10-13 control-panel-ui §7)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: 서버 — `GET/PUT /api/ui-view`

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/routes/ui_language.py`
- Test: `OpenMascotAI_Server/tests/manager/test_routes_ui_language.py` (파일 끝)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_routes_ui_language.py` 끝에 덧붙인다(Edit 도구).

```python


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) ─────────────────────
def test_ui_view_defaults_off(client):
    r = client.get("/api/ui-view")
    assert r.status_code == 200 and r.json() == {"advanced": False}


def test_ui_view_put_then_get_roundtrip(client):
    r = client.put("/api/ui-view", json={"advanced": True})
    assert r.status_code == 200 and r.json() == {"ok": True, "advanced": True}
    assert client.get("/api/ui-view").json() == {"advanced": True}
    assert ui_prefs.show_advanced() is True


@pytest.mark.parametrize("body", [{"advanced": 1}, {"advanced": "yes"}, {}])
def test_ui_view_rejects_non_bool(client, body):
    assert client.put("/api/ui-view", json=body).status_code == 400
    assert ui_prefs.show_advanced() is False


def test_ui_view_does_not_touch_language(client):
    client.put("/api/ui-language", json={"language": "en"})
    client.put("/api/ui-view", json={"advanced": True})
    assert client.get("/api/ui-language").json() == {"language": "en"}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_ui_language.py -q`
Expected: FAIL — 새 테스트들이 `404`(라우트 없음)로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/routes/ui_language.py`의 머리 주석 첫 두 줄을 Edit로 바꾼다.

바꾸기 전:
```python
# Core/manager/routes/ui_language.py
# GET/PUT /api/ui-language — 관리 패널 UI 언어(스펙 2026-09-15 ui-i18n §5-4). 설정 적용 흐름과 무관 — 재시작 없음.
```
바꾼 뒤:
```python
# Core/manager/routes/ui_language.py
# GET/PUT /api/ui-language — 관리 패널 UI 언어(스펙 2026-09-15 ui-i18n §5-4). 설정 적용 흐름과 무관 — 재시작 없음.
# GET/PUT /api/ui-view — '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7). 화면 표시만 바꾸고 바로 저장한다.
```

같은 파일의 EN 줄을 바꾼다.

바꾸기 전:
```python
# EN: Read/write the web panel's UI language ("ko"/"en") via ui_prefs. Independent of server settings
#     and of the desktop client's language; no restart involved.
```
바꾼 뒤:
```python
# EN: Read/write the web panel's UI language ("ko"/"en") and its "show advanced settings" switch via ui_prefs.
#     Independent of server settings and of the desktop client; no restart involved.
```

`return router` 바로 위(언어 PUT 핸들러 다음)에 덧붙인다.

```python
    @router.get("/api/ui-view")
    async def get_ui_view():
        """'고급 설정 보기' {"advanced": bool} — 저장값이 없으면 꺼짐(공통 설계 §4-2)."""
        return {"advanced": await asyncio.to_thread(ui_prefs.show_advanced)}

    @router.put("/api/ui-view")
    async def put_ui_view(data: dict):
        """'고급 설정 보기' 저장 — body {"advanced": bool}. bool이 아니면 400(개발자용 영문 문구, 화면에 안 보임)."""
        advanced = data.get("advanced")
        if not isinstance(advanced, bool):
            raise HTTPException(400, "advanced must be true or false")
        await asyncio.to_thread(ui_prefs.set_show_advanced, advanced)
        return {"ok": True, "advanced": advanced}

```

`build_router`의 docstring을 바꾼다.

바꾸기 전:
```python
    """UI 언어 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
```
바꾼 뒤:
```python
    """UI 언어·'고급 설정 보기' 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `$PY -m pytest tests/manager/test_routes_ui_language.py tests/runtime/test_ui_prefs.py -q`
Expected: PASS — 전부 통과(새 API 테스트 6개 포함)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/routes/ui_language.py OpenMascotAI_Server/tests/manager/test_routes_ui_language.py
git commit -m "feat(manager): GET/PUT /api/ui-view — '고급 설정 보기' 읽기·바로 저장(bool 아니면 400)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 웹 — 설정 키 단계 표 `levels.js`

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/levels.js`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_levels_cover_every_setting_key():
    """설정 키마다 화면 단계(basic·advanced·internal)가 꼭 하나 — 새 설정을 넣고 분류를 빼먹으면 실패한다
    (스펙 2026-10-13 control-panel-ui §7·§9-2). 단계 값이 셋 밖이면 정규식에 안 잡혀 '빠짐'으로 보인다."""
    from Core.manager import config_service
    src = _read("levels.js")
    m = re.search(r"export const LEVELS = \{(.*?)\n\};", src, flags=re.S)
    assert m, "LEVELS 표를 찾을 수 없음"
    body = re.sub(r"//[^\n]*", "", m.group(1))
    keys = re.findall(r"([A-Z][A-Z0-9_]*)\s*:\s*\"(?:basic|advanced|internal)\"", body)
    assert len(keys) == len(set(keys)), "LEVELS에 같은 키가 두 번 있음"
    expected = set(config_service.SETTING_APPLY)
    assert set(keys) == expected, (f"빠짐 {sorted(expected - set(keys))} / 남음 {sorted(set(keys) - expected)}")
```

같은 파일의 괄호 균형 목록에 새 모듈 `levels.js`를 Edit로 넣는다(`view.js`는 Task 4에서 넣는다).

바꾸기 전:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js",
```
바꾼 뒤:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js",
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k "levels or balanced"`
Expected: FAIL — `FileNotFoundError` (`levels.js` 없음)

- [ ] **Step 3: `levels.js` 작성**

`OpenMascotAI_Server/Ui/web/js/levels.js`를 아래 내용으로 만든다(Write 도구).

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/levels.js
// 서버 설정 키의 화면 단계(스펙 2026-10-13 control-panel-ui §7) — "basic"(기본 화면에서 고친다)·"advanced"('고급 설정 보기'를
// 켜야 보이는 칸이거나 데이터 표에서만 고치는 값)·"internal"(프로그램이 스스로 기록하는 값, 화면에 칸이 없다).
// 키는 Core/manager/config_service.py의 SETTING_APPLY와 1:1이다 — 웹 계약 테스트 test_levels_cover_every_setting_key가
// 대조하므로 새 설정을 넣으면 여기에도 단계를 넣는다. 카드·칸을 숨기는 일은 이 표가 아니라 DOM의 data-level="advanced"와
// CSS(body.show-advanced, view.js)가 맡는다. 이 표는 숨긴 값 알림(같은 스펙 §7)과 분류 누락 검사의 단일 출처다.
// EN: Display level of every server setting key (basic / advanced / internal), mirrored 1:1 with
//     config_service.SETTING_APPLY by a static test. Hiding is done by data-level attributes plus CSS; this table feeds
//     the hidden-values notice and the classification check.
// ──────────────────────────────────────────────────────────────────────────────

export const LEVELS = {
  // 받는 주소 — '다른 기기에서 접속 허용' 스위치(기본 화면)가 127.0.0.1·0.0.0.0을 바꿔 쓴다. 포트·내부 서버 주소는 데이터 표에서만
  MAIN_SERVER_HOST: "basic", AUDIO_SERVER_HOST: "basic",
  LLAMA_HOST: "advanced", LLAMA_PORT: "advanced", TTS_HOST: "advanced", TTS_PORT: "advanced",
  AUDIO_SERVER_PORT: "advanced", MAIN_SERVER_PORT: "advanced",
  // 대화 모델 — 폴더를 고르면 본체·mmproj·MTP 파일이 함께 정해진다
  LOCATION: "basic", LOCATION_MODEL: "basic", MMPROJ_PATH: "basic", MTP_PATH: "basic", LORA_PATH: "basic",
  MTP_ENABLED: "advanced", SWA_FULL: "advanced", BACKEND: "advanced", SPLIT_MODE: "advanced", CACHE_QUANT: "advanced",
  GPU_INDEX: "advanced", GPU_SPLIT: "advanced", GPU_LAYERS: "advanced", CPU_THREADS: "advanced", CONTEXT: "advanced",
  GPU_DEVICES: "internal",
  // 샘플링
  LLM_TEMPERATURE: "advanced", LLM_TOP_K: "advanced", LLM_TOP_P: "advanced", LLM_MIN_P: "advanced",
  LLM_REPETITION_PENALTY: "advanced", LLM_PRESENCE_PENALTY: "advanced", LLM_FREQUENCY_PENALTY: "advanced",
  // 캐릭터·사용자·기억·웹 검색
  CHARACTER_NAME: "basic", CHARACTER_CONCEPT: "basic", CHARACTER_PROFILE: "basic",
  USER_NAME: "basic", USER_GENDER: "basic", USER_BIRTH: "basic",
  MEMORY_ENABLE: "basic", CHAT_WEB_TOOLS: "basic",
  // 외부 서비스(API)
  LLM_PROVIDER_MODE: "basic", API_PRESET: "basic", API_MODEL: "basic",
  API_BASE_URL: "advanced", API_CONTEXT_TOKENS: "advanced", API_PRICE_INPUT: "advanced", API_PRICE_OUTPUT: "advanced",
  API_PRICE_CACHE: "advanced", API_DAILY_TOKEN_BUDGET: "advanced",
  // 화면 관찰(리얼톡) 조정값 — 데이터 표에서만 고친다
  OBSERVE_API_CALLS_PER_HOUR: "advanced", OBSERVE_HASH_THRESHOLD: "advanced", OBSERVE_TEMPERATURE: "advanced",
  OBSERVE_SPEAK_COOLDOWN_SEC: "advanced", OBSERVE_SPEAK_MAX_PER_HOUR: "advanced", OBSERVE_DYNAMIC_PASS_COUNT: "advanced",
  OBSERVE_DYNAMIC_COOLDOWN_SEC: "advanced",
  // 감정 분석·목소리·음성 인식
  FILTER_USE_GPU: "advanced", FILTER_GPU_INDEX: "advanced",
  TTS_MODE: "basic", TTS_LANGUAGE: "basic", TTS_REF_AUDIO_OVERRIDES: "basic", TTS_SPEED: "basic", TTS_GPU_INDEX: "advanced",
  ASR_ENABLED: "basic", ASR_MODEL: "advanced", ASR_GPU_INDEX: "advanced", ASR_PORT: "advanced",
};

/** key의 화면 단계 — 표에 없으면 "advanced"(모르는 칸은 기본 화면에 내지 않는다). */
export function levelOf(key) {
  return LEVELS[key] || "advanced";
}
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — 전부 통과(`test_levels_cover_every_setting_key`·괄호 균형 포함)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/levels.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): levels.js — 서버 설정 키 66개의 화면 단계(기본·고급·내부) 단일 출처 + SETTING_APPLY 대조 테스트

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 웹 — '고급 설정 보기' 스위치(`view.js`·사이드바·CSS·부팅)

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/view.js`
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (사이드바 아래 묶음)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.lang-toggle span.on` 줄 뒤)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import·탭 전환 배선·boot)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_view_switch_contract():
    """'고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) — 스위치는 언어 토글 바로 위, 바로 저장(/api/ui-view),
    주소창 ?view= 지정 창은 저장하지 않음, 꺼져 있으면 CSS가 data-level="advanced"를 숨김, 부팅은 번역 표 다음."""
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        html = f.read()
    assert html.index('id="view-btn"') < html.index('id="lang-btn"'), "스위치는 언어 토글 바로 위"
    assert "고급 설정 보기" in html
    view = _read("view.js")
    for needle in ('"/api/ui-view"', "export function viewFromQuery", '"show-advanced"', '"oma:view-changed"',
                   "if (pinned) return;", "export async function load", "export function install"):
        assert needle in view, f"view.js에 {needle} 누락"
    css = _read_css("style.css")
    assert re.search(r'body:not\(\.show-advanced\)\s*\[data-level="advanced"\]\s*\{\s*display:\s*none\s*!important;', css), \
        "고급 항목 숨김 CSS 누락"
    main = _read("main.js")
    assert 'import * as view from "./view.js";' in main
    assert main.index("await loadI18n()") < main.index("await view.load()"), "번역 표가 먼저"
    assert "view.install()" in main and '"oma:view-changed"' in main
```

같은 파일의 괄호 균형 목록에 `view.js`를 Edit로 넣는다.

바꾸기 전:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js",
```
바꾼 뒤:
```python
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js", "view.js",
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k "view_switch or balanced"`
Expected: FAIL — `view-btn`·`view.js` 없음(`ValueError: substring not found` 또는 `FileNotFoundError`)

- [ ] **Step 3: `view.js` 작성**

`OpenMascotAI_Server/Ui/web/js/view.js`를 아래 내용으로 만든다(Write 도구).

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/view.js
// '고급 설정 보기' 스위치(스펙 2026-10-13 control-panel-ui §7, 공통 설계 §4-2) — 켜면 <body>에 show-advanced가 붙어
// data-level="advanced" 요소가 보이고, 끄면 CSS(style.css)가 숨긴다. 값은 GET/PUT /api/ui-view(data/ui_prefs.json)에 바로
// 저장한다(설정 적용과 무관 — '바로 저장'). 주소창 ?view=simple|advanced는 그 창에서만 보기를 정하고 저장하지 않는다
// (검사·촬영용 — scripts/ui/collect_panel.py). 바뀌면 window에 oma:view-changed {advanced}를 쏜다.
// 부르는 곳: main.js boot(install → load), 사이드바 #view-btn.
// EN: "Show advanced settings" switch — toggles body.show-advanced (CSS hides [data-level="advanced"] otherwise),
//     persists immediately via /api/ui-view, honours a non-persisting ?view=simple|advanced override for tests and
//     screenshots, and dispatches oma:view-changed.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t, tErr } from "./i18n.js";
import { notify } from "./notice.js";

let advanced = false;      // 지금 고급 항목을 보이는가
let pinned = false;        // 주소창 ?view=로 정해진 창인가 — 그 창에서는 저장하지 않는다

/** 주소창 ?view= 값 — "simple"이면 false, "advanced"이면 true, 그 밖(없음 포함)이면 null. */
export function viewFromQuery(search) {
  const v = new URLSearchParams(search || "").get("view");
  if (v === "simple") return false;
  if (v === "advanced") return true;
  return null;
}

/** 지금 고급 항목을 보이는가. */
export function isAdvanced() {
  return advanced;
}

/** <body> 클래스와 사이드바 스위치 표시를 지금 값에 맞춘다. */
function render() {
  document.body.classList.toggle("show-advanced", advanced);
  const btn = document.getElementById("view-btn");
  if (btn) {
    btn.classList.toggle("on", advanced);
    btn.setAttribute("aria-pressed", advanced ? "true" : "false");
  }
}

/** 바뀐 값을 알린다 — 고급 전용 탭을 보던 중이었으면 main.js가 첫 탭으로 옮긴다. */
function announce() {
  window.dispatchEvent(new CustomEvent("oma:view-changed", { detail: { advanced } }));
}

/** 부팅(main.js) — 주소창 지정이 있으면 그것(저장 안 함), 없으면 저장값(GET /api/ui-view, 실패하면 꺼짐). */
export async function load() {
  const fromQuery = viewFromQuery(location.search);
  if (fromQuery !== null) {
    advanced = fromQuery;
    pinned = true;
  } else {
    try {
      advanced = Boolean((await api.get("/api/ui-view")).advanced);
    } catch (_) {
      advanced = false;      // 옛 서버·네트워크 — 기본 화면으로
    }
  }
  render();
}

/** 스위치를 켜고 끈다 — 화면을 먼저 바꾸고 저장한다. 주소창 지정 창은 저장하지 않는다. 저장에 실패하면 되돌리고 알린다. */
export async function setAdvanced(on) {
  const prev = advanced;
  advanced = Boolean(on);
  render();
  announce();
  if (pinned) return;
  try {
    await api.put("/api/ui-view", { advanced });
  } catch (err) {
    advanced = prev;
    render();
    announce();
    notify(t("'고급 설정 보기'를 저장하지 못했습니다: {0}", tErr(err)), "log-error");
  }
}

/** 부팅에서 한 번 — 사이드바 스위치를 누르면 켜고 끈다. */
export function install() {
  const btn = document.getElementById("view-btn");
  if (btn) btn.addEventListener("click", () => setAdvanced(!advanced));
  render();
}
```

- [ ] **Step 4: 사이드바 스위치 넣기**

`OpenMascotAI_Server/Ui/web/index.html`에서 아래 줄 바로 위에 스위치를 Edit로 넣는다.

찾을 줄:
```html
      <button id="lang-btn" class="lang-toggle" title="Language / 언어"><span data-lang="ko">한국어</span> / <span data-lang="en">English</span></button>
```
그 위에 넣을 내용(찾을 줄은 그대로 둔다):
```html
      <!-- '고급 설정 보기'(js/view.js, 스펙 2026-10-13 control-panel-ui §7) — 누르는 즉시 저장. 켜면 data-level="advanced" 칸이 보인다 -->
      <button id="view-btn" class="view-toggle" type="button" aria-pressed="false"
              title="세부 조정·기록·진단 같은 고급 항목을 보이거나 숨깁니다. 누르면 바로 저장됩니다"><span class="view-switch" aria-hidden="true"></span>고급 설정 보기</button>
```

- [ ] **Step 5: CSS 넣기**

`OpenMascotAI_Server/Ui/web/css/style.css`에서 아래 줄 바로 뒤에 Edit로 덧붙인다.

찾을 줄:
```css
.lang-toggle span.on { color: var(--text); font-weight: 600; }
```
그 뒤에 넣을 내용:
```css

/* '고급 설정 보기'(js/view.js) — 언어 토글과 같은 톤의 줄 + 작은 스위치. 켜짐은 .on(aria-pressed="true") */
.view-toggle {
  width: 100%;
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 8px;
  padding: 7px 12px;
  text-align: left;
  background: transparent;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  color: var(--muted);
  font-size: 12px;
}
.view-toggle:hover { background: var(--panel-hi); color: var(--text); }
.view-toggle .view-switch {
  position: relative;
  flex: 0 0 auto;
  width: 26px;
  height: 14px;
  border-radius: 7px;
  background: var(--panel-hi);
  border: 1px solid var(--border);
}
.view-toggle .view-switch::after {
  content: "";
  position: absolute;
  top: 1px;
  left: 1px;
  width: 10px;
  height: 10px;
  border-radius: 50%;
  background: var(--muted);
}
.view-toggle.on { color: var(--text); }
.view-toggle.on .view-switch { background: var(--accent); border-color: var(--accent); }
.view-toggle.on .view-switch::after { left: 13px; background: #fff; }

/* 고급 항목 — '고급 설정 보기'가 꺼져 있으면 숨긴다(공통 설계 §4-2). 탭 버튼·카드·칸 어디에나 data-level="advanced"를 붙인다 */
body:not(.show-advanced) [data-level="advanced"] { display: none !important; }
```

- [ ] **Step 6: `main.js` 배선**

`OpenMascotAI_Server/Ui/web/js/main.js`에 Edit 세 번.

(1) import — 바꾸기 전:
```js
import * as docs from "./docs.js";
```
바꾼 뒤:
```js
import * as docs from "./docs.js";
import * as view from "./view.js";
```

(2) 탭 전환 배선 뒤 — 찾을 블록:
```js
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => showTab(btn.dataset.tab));
});
```
그 뒤에 덧붙일 내용(찾을 블록은 그대로 둔다):
```js

// '고급 설정 보기'를 끄면 고급 전용 탭 버튼이 사라진다 — 그 탭을 보던 중이었으면 첫 탭으로 옮긴다(스펙 2026-10-13 control-panel-ui §7).
window.addEventListener("oma:view-changed", () => {
  const btn = document.querySelector(".nav-btn.active");
  if (btn && btn.getClientRects().length === 0) showTab("monitoring");
});
```

(3) boot — 바꾸기 전:
```js
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
```
바꾼 뒤:
```js
  await loadI18n();            // 탭 DOM이 그려지기 전에 표를 올린다(스펙 §5-3)
  docs.install();              // 탭별 설명서 링크 — 언어만 있으면 되므로 설정 조회보다 먼저(조회 실패에도 링크는 산다)
  view.install();              // '고급 설정 보기' 스위치(스펙 2026-10-13 control-panel-ui §7) — 누르면 바로 저장
  await view.load();           // 저장값(또는 주소창 ?view=)으로 <body>.show-advanced를 맞춘다 — 탭을 그리기 전에
```

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run: `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — 전부 통과(`test_view_switch_contract`·`test_levels_cover_every_setting_key`·괄호 균형·상대 import 포함)

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/view.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): '고급 설정 보기' 스위치 — view.js(바로 저장·?view= 저장 안 함·oma:view-changed)·사이드바 버튼·data-level 숨김 CSS·부팅 배선

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 웹 — 주소창 `?lang=`을 저장 없이 따르기

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/i18n.js` (`loadI18n` 앞뒤)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_lang_query_override_does_not_save():
    """주소창 ?lang=ko|en은 그 창에서만 — 저장값 조회·저장(/api/ui-language)은 지정이 없을 때만
    (스펙 2026-10-13 control-panel-ui §7, 검사·촬영용)."""
    src = _read("i18n.js")
    assert "export function langFromQuery" in src
    body = src[src.index("export async function loadI18n"):]
    assert body.index("langFromQuery(location.search)") < body.index('api.get("/api/ui-language")')
    assert "if (!pref) {" in body
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -k lang_query`
Expected: FAIL — `AssertionError`(`langFromQuery` 없음)

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Ui/web/js/i18n.js`에 Edit 두 번.

(1) 바꾸기 전:
```js
// 부팅(main.js boot) — 저장된 언어(없으면 브라우저 언어로 정해 저장) → 영어면 표 로드 → 정적 HTML·제목 번역.
// 어느 단계가 실패해도 한국어로 계속 부팅한다.
```
바꾼 뒤:
```js
/** 주소창 ?lang= 값 — "ko"·"en"이면 그 값, 그 밖(없음 포함)이면 "". 그 창에서만 쓰고 저장하지 않는다
 *  (스펙 2026-10-13 control-panel-ui §7 — 검사·촬영용. 지정 창에서 언어 토글을 누르면 저장값만 바뀌고 주소창 지정이 이긴다). */
export function langFromQuery(search) {
  const v = new URLSearchParams(search || "").get("lang");
  return v === "ko" || v === "en" ? v : "";
}

// 부팅(main.js boot) — 주소창 ?lang=(저장 안 함) 또는 저장된 언어(없으면 브라우저 언어로 정해 저장) → 영어면 표 로드 →
// 정적 HTML·제목 번역. 어느 단계가 실패해도 한국어로 계속 부팅한다.
```

(2) 바꾸기 전:
```js
export async function loadI18n() {
  let pref = "";
  try { pref = (await api.get("/api/ui-language")).language || ""; } catch (_) { /* 구 서버·네트워크 — 한국어 */ }
  if (pref !== "ko" && pref !== "en") {
    pref = (navigator.language || "").toLowerCase().startsWith("ko") ? "ko" : "en";
    try { await api.put("/api/ui-language", { language: pref }); } catch (_) { /* 저장 실패해도 이번 세션은 적용 */ }
  }
```
바꾼 뒤:
```js
export async function loadI18n() {
  let pref = langFromQuery(location.search);   // 주소창 지정 — 그 창에서만, 저장하지 않는다
  if (!pref) {
    try { pref = (await api.get("/api/ui-language")).language || ""; } catch (_) { /* 구 서버·네트워크 — 한국어 */ }
    if (pref !== "ko" && pref !== "en") {
      pref = (navigator.language || "").toLowerCase().startsWith("ko") ? "ko" : "en";
      try { await api.put("/api/ui-language", { language: pref }); } catch (_) { /* 저장 실패해도 이번 세션은 적용 */ }
    }
  }
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run: `$PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: PASS — 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/i18n.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 주소창 ?lang=ko|en을 그 창에서만 따른다(저장 안 함) — 기본 화면 검사·촬영용

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: 번역 표에 새 문구 영어 넣기

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구가 고친다)

새 한국어 문구는 셋이다: index.html의 `고급 설정 보기`(글)와 스위치 `title`, view.js의 `'고급 설정 보기'를 저장하지 못했습니다: {0}`.

- [ ] **Step 1: 번역 게이트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: FAIL — `test_required_keys_are_translated[web]`가 새 문구 3개를 누락으로 보고

- [ ] **Step 2: 표에 키를 넣고 번역을 채운다**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 파일 `fill_view.json`을 Write 도구로 만든다(경로는 아무 데나 — 저장소 밖 권장).

```json
{
  "고급 설정 보기": "Show advanced settings",
  "세부 조정·기록·진단 같은 고급 항목을 보이거나 숨깁니다. 누르면 바로 저장됩니다": "Shows or hides advanced items such as fine-tuning, logs and diagnostics. Saved as soon as you click",
  "'고급 설정 보기'를 저장하지 못했습니다: {0}": "Could not save 'Show advanced settings': {0}"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`(빈 배열)

- [ ] **Step 3: 번역 게이트가 통과하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/i18n -q`
Expected: PASS — `44 passed`

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "i18n(web): '고급 설정 보기' 스위치 글·풍선·저장 실패 문구 영어

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: 기본 화면 글 수집기 `collect_panel.py`

**Files:**
- Create: `scripts/ui/collect_panel.py`
- Test: `scripts/ui/test_collect_panel.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`scripts/ui/test_collect_panel.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_collect_panel.py
# 관리 패널 기본 화면 글 수집기의 순수 함수 테스트 — 주소 만들기·항목 만들기·수집 스크립트 계약·검사기 연결.
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
# EN: Pure-function tests for the control-panel simple-view collector (URL, items, collect-script contract, checker hook).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import check_simple_view as c
import collect_panel as cp


def test_page_url_adds_view_and_lang():
    assert cp.page_url("http://127.0.0.1:3990/", "en") == "http://127.0.0.1:3990/?view=simple&lang=en"
    assert cp.page_url("http://127.0.0.1:3990", "ko", "advanced") == "http://127.0.0.1:3990/?view=advanced&lang=ko"


@pytest.mark.parametrize("lang, view", [("jp", "simple"), ("ko", "expert")])
def test_page_url_rejects_unknown(lang, view):
    with pytest.raises(ValueError):
        cp.page_url("http://127.0.0.1:3990", lang, view)


def test_to_items_dedupes_and_drops_blank():
    items = cp.to_items("tab/monitoring", "ko", ["준비됨", "  ", "준비됨", "시작", None])
    assert items == [{"lang": "ko", "where": "tab/monitoring", "text": "준비됨"},
                     {"lang": "ko", "where": "tab/monitoring", "text": "시작"}]


def test_items_feed_the_checker():
    items = cp.to_items("tab/llm", "ko", ["컨텍스트 13312", "대화 모델"])
    got = [(v.where, v.rule_id) for v in c.check_items(items, c.load_terms())]
    assert got == [("tab/llm", "context-ko")]


def test_visible_text_script_skips_user_data_details_and_hidden():
    # 사용자 데이터·'▸ 자세히'·글 상자·선택지 목록은 빼고, 안내 글·고른 선택지는 넣고, 숨은 요소는 뺀다는 계약
    js = cp.VISIBLE_TEXTS_JS
    for needle in ("[data-user-text]", "[data-detail]", "textarea", "select", "placeholder", "selectedIndex",
                   "getClientRects", "display"):
        assert needle in js, needle
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'collect_panel'`

- [ ] **Step 3: 구현**

`scripts/ui/collect_panel.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/collect_panel.py
# 관리 패널 기본 화면 글 모으기 — 사용자 중심 UI 덩어리 1 검증(스펙 2026-10-13 control-panel-ui §9-1).
# 관리 서버(scripts/docs/run_manager.py)를 playwright 창으로 ?view=simple&lang=ko|en 주소로 열고, 사이드바와 보이는 탭마다
# 화면에 보이는 글·입력칸 안내 글·고른 선택지를 모아 check_simple_view.py 형식([{"lang", "where", "text"}])으로 저장한 뒤
# 검사한다. 사용자 데이터는 바꾸지 않는다 — [설정 적용]을 누르지 않고, 주소창 옵션은 저장되지 않는다. '▸ 자세히'(data-detail)·
# 사용자 데이터 칸(data-user-text)·글 상자 내용·펼치지 않은 선택지는 모으지 않는다.
# 판정 로직은 순수 함수로 두고 playwright는 collect() 안에서만 지연 import 한다(conda 환경의 pytest에는 playwright가 없다).
#
#   uv run --with playwright python scripts/ui/collect_panel.py --out collected.json   # 모은 뒤 검사(위반 있으면 1)
#   python scripts/ui/check_simple_view.py collected.json                             # 모은 파일만 다시 검사
# EN: Collects the control panel's simple-view text (sidebar + every visible tab, ko/en) with playwright into the
#     check_simple_view.py input format without touching user data, then runs the checker.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
from pathlib import Path
from urllib.parse import urlencode

LANGS = ("ko", "en")
VIEWS = ("simple", "advanced")

# 화면에 보이는 글을 모으는 스크립트(인자: CSS 선택자). 숨은 요소(display:none·접힌 details 안 — 렌더 상자가 없다)와
# 사용자 데이터(data-user-text)·'▸ 자세히'(data-detail)·글 상자·선택지 목록(select·textarea 안 글)은 뺀다.
# 입력칸 안내 글(placeholder)과 고른 선택지 하나는 넣는다.
VISIBLE_TEXTS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return [];
  const SKIP = '[data-user-text], [data-detail], script, style, template, textarea, select';
  const QUIET = '[data-user-text], [data-detail]';
  const shown = (el) => {
    const s = getComputedStyle(el);
    return s.display !== 'none' && s.visibility !== 'hidden' && el.getClientRects().length > 0;
  };
  const out = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const el = node.parentElement;
    const text = (node.nodeValue || '').trim();
    if (!text || !el || el.closest(SKIP) || !shown(el)) continue;
    out.push(text);
  }
  for (const el of root.querySelectorAll('input[placeholder], textarea[placeholder]')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    if (el.placeholder.trim()) out.push(el.placeholder.trim());
  }
  for (const el of root.querySelectorAll('select')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    const opt = el.options[el.selectedIndex];
    if (opt && opt.text.trim()) out.push(opt.text.trim());
  }
  return out;
}"""

# 지금 보이는 사이드바 탭 이름 — 고급 전용 탭은 기본 화면에서 숨어 있어 빠진다.
VISIBLE_TABS_JS = """() => Array.from(document.querySelectorAll('#sidebar .nav-btn'))
  .filter((b) => getComputedStyle(b).display !== 'none' && b.getClientRects().length > 0)
  .map((b) => b.dataset.tab)"""


def page_url(base_url: str, lang: str, view: str = "simple") -> str:
    """검사할 관리 패널 주소 — 그 창에서만 쓰는 보기·언어 옵션을 붙인다(저장되지 않는다)."""
    if lang not in LANGS:
        raise ValueError(f"lang must be one of {LANGS}: {lang!r}")
    if view not in VIEWS:
        raise ValueError(f"view must be one of {VIEWS}: {view!r}")
    return base_url.rstrip("/") + "/?" + urlencode({"view": view, "lang": lang})


def to_items(where: str, lang: str, texts) -> list:
    """모은 글 목록 → 검사기 입력 항목. 같은 자리의 같은 글은 한 번만(처음 순서 유지), 빈 글은 뺀다."""
    seen = set()
    items = []
    for text in texts:
        text = (text or "").strip()
        if not text or text in seen:
            continue
        seen.add(text)
        items.append({"lang": lang, "where": where, "text": text})
    return items


def collect(base_url: str, langs=LANGS, wait_ms: int = 700) -> list:
    """playwright로 기본 화면을 돌며 글을 모은다 — 언어마다 사이드바 한 번 + 보이는 탭마다. 사용자 데이터는 바꾸지 않는다."""
    from playwright.sync_api import sync_playwright

    items = []
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page(viewport={"width": 1440, "height": 960})
            for lang in langs:
                page.goto(page_url(base_url, lang), wait_until="networkidle")
                page.wait_for_selector("#sidebar .nav-btn.active")
                page.wait_for_timeout(wait_ms)
                items += to_items("sidebar", lang, page.evaluate(VISIBLE_TEXTS_JS, "#sidebar"))
                for tab in page.evaluate(VISIBLE_TABS_JS):
                    page.click(f'#sidebar .nav-btn[data-tab="{tab}"]')
                    page.wait_for_timeout(wait_ms)
                    items += to_items(f"tab/{tab}", lang, page.evaluate(VISIBLE_TEXTS_JS, f"#tab-{tab}"))
        finally:
            browser.close()
    return items


def main(argv=None) -> int:
    """명령줄 — 모아서 저장하고(--no-check가 아니면) 검사한다. 검사기의 종료 코드(0/1/2)를 그대로 돌려준다."""
    parser = argparse.ArgumentParser(description="관리 패널 기본 화면 글 모으기 + 금지어 검사 — 스펙 2026-10-13 control-panel-ui §9-1")
    parser.add_argument("--base-url", default="http://127.0.0.1:3990", help="관리 서버 주소(scripts/docs/run_manager.py)")
    parser.add_argument("--lang", choices=LANGS, action="append", help="모을 언어(여러 번 줄 수 있다, 기본 ko·en 둘 다)")
    parser.add_argument("--out", required=True, help="모은 글을 저장할 JSON 파일")
    parser.add_argument("--no-check", action="store_true", help="모으기만 하고 검사는 하지 않는다")
    args = parser.parse_args(argv)
    items = collect(args.base_url, tuple(args.lang or LANGS))
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"모은 글 {len(items)}개 → {out}")
    if args.no_check:
        return 0
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    return check_simple_view.main([str(out)])


if __name__ == "__main__":
    raise SystemExit(main())
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui -q`
Expected: PASS — `88 passed`(덩어리 0의 82 + 이번 6)

- [ ] **Step 5: 커밋**

```bash
git add scripts/ui/collect_panel.py scripts/ui/test_collect_panel.py
git commit -m "feat(ui-gate): collect_panel.py — 관리 패널 기본 화면 글 수집기(?view=simple&lang=ko|en, 사용자 데이터·자세히·숨은 요소 제외) + 순수 함수 테스트

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: 전체 확인과 기준치 측정

**Files:** (코드 변경 없음 — 결과는 보고만, 수집 결과 파일은 커밋하지 않는다)

- [ ] **Step 1: 서버 테스트 전체**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest -q -p no:cacheprovider`
Expected: PASS — 실패 0(메모리에 기록된 대로 실제 서버가 3545·3982에 떠 있으면 `test_supervisor` 2건이 포트 때문에 실패할 수 있다 — 그때는 서버를 끄고 다시 돌린다)

- [ ] **Step 2: 스크립트 게이트**

Run(저장소 루트): `$PY -m pytest scripts/ui scripts/docs scripts/i18n -q`
Expected: PASS — `154 passed`(scripts/ui 88 + scripts/docs 22 + scripts/i18n 44)

- [ ] **Step 3: 관리 서버를 새 코드로 띄우고 스위치를 손으로 확인**

관리 서버가 3990에 떠 있으면 먼저 끈다(이 계획을 실행하는 조정자가 촬영용으로 띄워 둔 `scripts/docs/run_manager.py`일 수 있다 — 그 프로세스만 끈다). 그다음 백그라운드로 띄운다.

Run(저장소 루트, 백그라운드): `$PY scripts/docs/run_manager.py --port 3990`

확인(브라우저 또는 curl):
- `curl -s http://127.0.0.1:3990/api/ui-view` → `{"advanced":false}`
- `http://127.0.0.1:3990/?view=advanced` 를 열면 사이드바 스위치가 켜져 보이고, `curl -s http://127.0.0.1:3990/api/ui-view`는 여전히 `{"advanced":false}`(저장 안 함)

- [ ] **Step 4: 기준치 측정(정보용)**

Run(저장소 루트):
`uv run --quiet --with playwright python scripts/ui/collect_panel.py --out .superpowers/ui-audit/baseline-phase1.json`
(uv는 `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv` — PATH에 없으면 이 경로로)

Expected: 종료 코드 1(위반 있음 — 탭 내용은 2~6단계에서 바뀐다). 마지막 줄 `검사 N개 · 위반 M건`과, 위반을 `where`·규칙별로 센 표를 보고에 적는다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/baseline-phase1.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); print(collections.Counter(v.where for v in vs).most_common()); print(collections.Counter(v.rule_id for v in vs).most_common(15))"`

- [ ] **Step 5: 관리 서버 끄기**

Step 3에서 띄운 관리 서버를 끈다. 창 없이 띄운 `run_manager.py`는 `/api/shutdown`에 `{"ok":true}`로 답하고도 프로세스가 남는다
(종료를 받아 줄 창이 없다) — 그 프로세스를 직접 끈다. PowerShell:
`Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*run_manager.py*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }`
그 뒤 3990 포트가 비었는지 확인한다(`Get-NetTCPConnection -LocalPort 3990 -State Listen` 결과 없음).

---

## 이 단계가 하지 않는 것(다음 단계)

- 탭 이름·묶음·탭 이동·홈(2단계), 탭별 기본 화면과 `data-level`·`data-user-text` 표시 붙이기(3단계), 저장 방식·패널 안 확인 창(`js/dialog.js`)·위험 동작(4단계), 서버 문구·새 읽기 전용 정보·숨긴 값 알림(5단계), 상태별 가짜 응답 수집·번역·캡처 검토(6단계).
- 이 단계 뒤에도 스위치를 켜고 끄면 보이는 것이 거의 같다 — 아직 `data-level="advanced"`를 붙인 요소가 없어서다(3단계부터 붙는다).
