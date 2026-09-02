# LLM 자율 웹 검색 — 1/2 서버 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 일반 채팅(자비스 OFF)에서도 모델이 `web_search`·`read_webpage`를 스스로 부르게 하고, 서버 실행 도구 앞에 "찾아볼게요" 한마디가 음성으로 나가게 하며, KoELECTRA 라우터를 `AUTOSEARCH` 토글(기본 off) 뒤로 내린다.

**Architecture:** 기존 자비스 도구 루프(`_run_jarvis_chat`, `_run_jarvis_chat_streaming`)를 `web_only` 모드로 재사용한다. 프롬프트는 `WEB_SEARCH_SYSTEM_ADDENDUM` 상수 하나를 단일 진실로 두고 자비스·일반 두 빌더가 붙인다. 한마디는 `_dispatch_tool_batch`에 `say_emit` 콜백을 넣어 스트리밍 루프의 `emitter.emit`으로 방출한다. 마지막에 실측 배터리 스크립트를 커밋한다.

**Tech Stack:** Python 3.13, FastAPI WebSocket, pytest(`OpenMascotAI_Server/venv/Scripts/python -m pytest`), llama-server(OpenAI 호환 tools).

**스펙:** `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` (§2·§3·§4·§6·§7·§9)

**작업 디렉터리:** 모든 경로는 `OpenMascotAI_Server/` 기준. 테스트 명령은 그 디렉터리에서 실행한다.
기준선: `venv/Scripts/python -m pytest -q` → 1316 collected, 전부 통과(2026-09-02).

---

## 파일 구조

| 파일 | 책임 |
|---|---|
| `Core/ai/llm_prompts.py` | `WEB_SEARCH_SYSTEM_ADDENDUM` 상수, `build_web_chat_messages`, 자비스 빌더에 WEB 추가, `_build_chat_messages(autosearch=None)` 환경 게이트 |
| `Core/ai/web_tools.py` | `autosearch_enabled()`가 `AUTOSEARCH`+별칭을 읽음, `chat_web_tools_enabled()` 신설 |
| `Core/ai/jarvis_tools.py` | `WEB_TOOL_NAMES`, `build_web_tools()`, `TOOL_SAY`, `default_say` 도구별 우선 조회 |
| `Core/server/handlers/chat.py` | `handle_chat` 분기, `_prepare_tool_context(web_only)`, `_dispatch_tool_batch(say_emit)`, 두 루프의 `web_only` 인자 |
| `Core/server/app.py` | `_warmup_router()` 게이트 |
| `devtools/eval/web_autosearch_battery.py` | 실측 배터리(스펙 §7) |
| `tests/ai/test_llm_prompts_web.py` | 프롬프트 신규 테스트 |
| `tests/server/test_ws_chat_web_tools.py` | 일반 채팅 도구 루프·한마디 테스트 |
| 기존 테스트 수정 | `tests/ai/test_llm_prompts.py`, `tests/ai/test_llm_prompts_jarvis.py`, `tests/ai/test_llm_handler.py`, `tests/ai/test_web_tools.py`, `tests/ai/test_jarvis_tools.py` |

---

### Task 1: `AUTOSEARCH` 토글 — web_tools

**Files:**
- Modify: `Core/ai/web_tools.py:46-62`
- Test: `tests/ai/test_web_tools.py:155-166`

- [x] **Step 1: 실패하는 테스트 작성** — `tests/ai/test_web_tools.py`의 기존 `test_autosearch_enabled_env` 블록(155~166행)을 아래로 교체

```python
# ── AUTOSEARCH (기본 off — 2026-08-25 E2E 실측으로 뒤집었고, 2026-09-02 일반 채팅까지 확장) ─

@pytest.mark.parametrize("value,expected", [
    (None, False), ("", False), ("off", False), ("0", False), ("no", False),
    ("on", True), ("1", True), ("true", True), ("YES", True), (" On ", True),
])
def test_autosearch_enabled_env(monkeypatch, value, expected):
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    if value is not None:
        monkeypatch.setenv("AUTOSEARCH", value)
    assert web_tools.autosearch_enabled() is expected


def test_autosearch_legacy_alias_still_works(monkeypatch):
    """JARVIS_AUTOSEARCH는 하위 호환 별칭 — 둘 중 하나라도 on이면 on."""
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.setenv("JARVIS_AUTOSEARCH", "on")
    assert web_tools.autosearch_enabled() is True
    monkeypatch.setenv("AUTOSEARCH", "off")
    assert web_tools.autosearch_enabled() is True


@pytest.mark.parametrize("value,expected", [
    (None, True), ("on", True), ("1", True), ("off", False), ("0", False), ("no", False),
])
def test_chat_web_tools_enabled_env(monkeypatch, value, expected):
    """일반 채팅에 웹 도구 2개를 실을지 — 기본 on. off면 예전 순수 대화 경로."""
    monkeypatch.delenv("CHAT_WEB_TOOLS", raising=False)
    if value is not None:
        monkeypatch.setenv("CHAT_WEB_TOOLS", value)
    assert web_tools.chat_web_tools_enabled() is expected
```

- [x] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_web_tools.py -q -k "autosearch or chat_web_tools"`
Expected: FAIL — `AttributeError: module 'Core.ai.web_tools' has no attribute 'chat_web_tools_enabled'`, alias 테스트 FAIL

- [x] **Step 3: 구현** — `Core/ai/web_tools.py` 46~62행(주석 블록 + `_ON_VALUES` + `autosearch_enabled`)을 아래로 교체

```python
# ──────────────────────────────────────────────────────────────────────────────
# 자동 RAG 경로 토글 — 자비스 턴·일반 채팅 턴 모두의 자동 검색 주입(KoELECTRA 라우터)을 켜고 끈다.
#
# 기본값 off. E2E 실측(2026-08-25, 실모델·실네트워크 21턴, 요청 단위 LoRA 해제 = 출하 기본):
# 자동 RAG가 문서를 얻은 11턴에서 모델은 web_search를 **0번** 불렀고(프롬프트에 이미
# [실시간 네트워크 참고 정보]가 있으니 "이미 검색됐다"고 보고 그대로 답한다) 그중 5턴은
# "정확한 수치가 없다"며 물러났다. 같은 질문을 off로 돌리면 6/6이 구체적 수치를 근거와 함께
# 답했고, 한 턴은 스스로 web_search → read_webpage 2단계까지 갔다. 대가는 검색 턴당 +4~5s.
# 2026-09-02: 일반 채팅도 같은 도구 경로를 쓰게 되어 토글 이름을 AUTOSEARCH로 일반화했다.
# JARVIS_AUTOSEARCH는 하위 호환 별칭. on이면 예전 동작(자동 주입)이 도구 경로와 병행된다.
# 스펙: 2026-09-02-llm-autonomous-web-search-design.md §2-3, 자비스 스펙 부록 B.
# ──────────────────────────────────────────────────────────────────────────────
_ON_VALUES = {"1", "on", "true", "yes"}
_AUTOSEARCH_KEYS = ("AUTOSEARCH", "JARVIS_AUTOSEARCH")


def _env_on(key: str, default: str) -> bool:
    return os.environ.get(key, default).strip().lower() in _ON_VALUES


def autosearch_enabled() -> bool:
    """자동 RAG 주입(KoELECTRA 라우터 → 검색 → 프롬프트 주입)을 쓸지 — 기본 꺼짐.
    매 호출 환경변수를 읽는다(테스트·재시작 없는 토글). 별칭 중 하나라도 on이면 on."""
    return any(_env_on(key, "off") for key in _AUTOSEARCH_KEYS)


def chat_web_tools_enabled() -> bool:
    """일반 채팅(자비스 OFF) 턴에 web_search·read_webpage 2개를 실어 모델이 스스로 검색하게 할지 —
    기본 켜짐. off면 도구 없는 예전 순수 대화 경로로 간다(라우터 삭제 커밋에서 UI 토글로 대체 예정)."""
    return _env_on("CHAT_WEB_TOOLS", "on")
```

- [x] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_web_tools.py -q`
Expected: 전부 PASS

- [x] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/web_tools.py OpenMascotAI_Server/tests/ai/test_web_tools.py
git commit -m "feat(server): AUTOSEARCH 토글 일반화(JARVIS_AUTOSEARCH 별칭 유지)·CHAT_WEB_TOOLS 스위치"
```

---

### Task 2: 프롬프트 — `WEB_SEARCH_SYSTEM_ADDENDUM`·`build_web_chat_messages`·라우터 게이트

**Files:**
- Modify: `Core/ai/llm_prompts.py` (33~60행 `_build_chat_messages` 시그니처·라우터 분기, 192~245행 자비스 블록)
- Create: `tests/ai/test_llm_prompts_web.py`
- Modify: `tests/ai/test_llm_prompts_jarvis.py:118-135`, `tests/ai/test_llm_prompts_jarvis.py:22-26`, `tests/ai/test_llm_prompts.py`(모듈 상단), `tests/ai/test_llm_handler.py`(모듈 상단)

- [x] **Step 1: 신규 테스트 파일 작성** — `tests/ai/test_llm_prompts_web.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_web.py
# [웹 검색] 지시문 — 일반 채팅 빌더(build_web_chat_messages)와 자비스 빌더가 같은 상수를
# 같은 순서로 붙이는지, 라우터가 AUTOSEARCH 기본 off에서 일반 채팅에서도 꺼지는지.
# ──────────────────────────────────────────────────────────────────────────────
import Core.ai.llm_prompts as llm_prompts
import Core.runtime.server_config as server_config


def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(server_config.LLM, "LLM_RAG_SEARCH_FORMAT", "검색지시")


def _fake_search(monkeypatch, docs, calls):
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "text", "confidence": 0.99})

    def fake(**kw):
        calls.append(kw)
        return {"best_text": "맑음" if docs else "", "docs": docs, "search_query": kw["search_query"]}

    monkeypatch.setattr(llm_prompts, "preprocess_webrag", fake)


def test_web_addendum_text_is_pinned():
    """서버 상수 = 데이터셋 system = 노트북 상수(바이트 고정). 문구를 바꾸면 재학습이 필요하다."""
    a = llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM
    assert a.startswith("\n\n[웹 검색]\n- ")
    lines = a.strip().splitlines()
    assert lines[0] == "[웹 검색]"
    assert len(lines) == 5 and all(ln.startswith("- ") for ln in lines[1:])
    for kw in ("web_search", "한마디 먼저", "지어내지", "솔직히", "검색하지 않는다"):
        assert kw in a
    assert len(a) < 400, "프롬프트 토큰 절약 — 짧게 유지"


def test_build_web_chat_messages_appends_only_web_addendum(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    out = llm_prompts.build_web_chat_messages("오늘 서울 날씨", [], "")
    sysm = out[0]["content"]
    assert sysm.startswith("페르소나")
    assert sysm.endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert "[자비스 모드]" not in sysm
    assert out[-1]["role"] == "user" and "오늘 서울 날씨" in out[-1]["content"]


def test_jarvis_builder_appends_jarvis_then_web(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    out = llm_prompts.build_jarvis_chat_messages("메모장 켜줘", [], "")
    sysm = out[0]["content"]
    assert sysm.endswith(llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert sysm.count("[웹 검색]") == 1 and sysm.count("[자비스 모드]") == 1


def test_builders_without_system_insert_combined_addendum(monkeypatch):
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [{"role": "user", "content": "hi"}])
    web = llm_prompts.build_web_chat_messages("hi", [], "")
    assert web[0] == {"role": "system", "content": llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM.strip()}
    jarvis = llm_prompts.build_jarvis_chat_messages("hi", [], "")
    assert jarvis[0] == {"role": "system",
                         "content": (llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM).strip()}


def test_plain_chat_skips_router_when_autosearch_off(monkeypatch):
    """AUTOSEARCH 기본 off — 일반 채팅 빌더도 라우터를 부르지 않는다(2026-09-02부터)."""
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: (_ for _ in ()).throw(AssertionError("라우터가 호출됨")))
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" not in plain[-1]["content"]
    assert calls == []


def test_plain_chat_uses_router_when_autosearch_on(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.setenv("AUTOSEARCH", "on")
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" in plain[-1]["content"]
    assert len(calls) == 1


def test_explicit_autosearch_argument_overrides_env(monkeypatch):
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False, autosearch=True)
    assert "[실시간 네트워크 참고 정보]" in plain[-1]["content"]
    assert len(calls) == 1
```

- [x] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_llm_prompts_web.py -q`
Expected: FAIL — `AttributeError: ... has no attribute 'WEB_SEARCH_SYSTEM_ADDENDUM'`

- [x] **Step 3: 구현** — `Core/ai/llm_prompts.py`

(a) `_build_chat_messages` 시그니처와 docstring, 라우터 분기(33~60행)를 아래로 교체:

```python
def _build_chat_messages(user_input, history_log, emotion, has_image=False, summary="",
                         *, autosearch=None, search_cache=None):
    """채팅 프롬프트 조립.

    autosearch: 자동 RAG(KoELECTRA 라우터 판정 → 검색 → 주입) 사용 여부. None(기본)이면
    환경변수 AUTOSEARCH(기본 off, 별칭 JARVIS_AUTOSEARCH)를 따른다 — 2026-09-02부터 일반 채팅도
    web_search 도구 경로를 쓰므로 자동 주입은 양쪽 모두 기본 꺼짐이다(스펙 §2-3).
    search_cache(dict)를 주면 자동 경로가 실제로 검색한 문서를 정규화 질의 → docs로 담아 둔다.
    같은 턴의 web_search 도구가 이 캐시를 먼저 보고 같은 질의를 두 번 검색하지 않는다.
    """
    if autosearch is None:
        autosearch = web_tools.autosearch_enabled()

    tz = pytz.timezone("Asia/Seoul")
    now = datetime.now(tz).strftime("%Y-%m-%d %H:%M:%S")

    rag_context = ""
    # 검색 여부/카테고리는 KoELECTRA 라우터가 단독 판정한다 (키워드 필터 없음).
    # 라우터는 텍스트 전용 모델이므로 이미지 입력 시에는 태우지 않고 검색을 생략한다.
    if not has_image and autosearch:
        route = intent_router.classify(user_input)
        label = route.get("label", "chat")
        if label != "chat":
            search_result = preprocess_webrag(
                question=user_input,
                search_query=user_input,
                category=label,
                max_results_search=3,
            )
            rag_context = search_result.get("best_text", "")
            _remember_search(search_cache, search_result, user_input)
```

(b) 자비스 블록(192행 `# ── 자비스 모드 ──` 부터 파일 끝까지)을 아래로 교체:

```python
# ── 자비스 모드 / 웹 검색 지시문 ────────────────────────────────────────────
# 자비스 ON일 때만 system 프롬프트 끝에 붙는 짧은 지시. tools 정의는 템플릿이 system 영역에 넣으므로
# 이 문구와 함께 프리픽스로 고정되어 KV 캐시에 남는다(스펙 §6.2). 모드 OFF면 한 글자도 붙지 않는다.
#
# 예약형 도구 줄의 근거(2026-08-26 실측): set_timer가 08:44:51에 `{"ok": true,
# "output": "[t1] … — 10초 뒤에 알려드릴게요"}`를 돌려줬는데 모델이 만료(08:45:01)보다 5초 이른
# 08:44:56에 "[알람] [띠링! 10초 끝났어요!"라고 완료를 지어냈다. 도구 결과가 '앞으로 일어날 약속'인
# 경우를 구분하는 지시가 없어서였다 — 실제 알림은 클라이언트 AnnounceTimer가 따로 보낸다.
#
# 마지막 세 줄(방법·가능 여부 질문 / 잡담+명령 혼합 / "취소"·"되돌려")의 근거: 2026-08-27 프롬프트
# 변형 실측 4종 × 164턴(스펙 부록 F). 셋을 다 붙인 V3 이 전체 정확도 86→90 %, HOWTO 81→91 %,
# 특이도 79→86 % 로 최고였고 CMD_SOFT 재현율은 96→100 % 로 오히려 올랐다(가드가 진짜 명령을
# 죽이지 않는다는 확인). 재학습 없이 프롬프트만으로 얻은 개선이다.
#
# train/infer 일치(2026-09-02 확인): 데이터셋 tools config의 system(4,817행)과 학습 노트북 6종의
# JARVIS_SYSTEM_ADDENDUM 상수는 이 10줄판과 바이트 단위로 같다(2026-08-29 재푸시).
# ⚠️ 문구를 바꾸면 데이터셋·노트북도 함께 바꾸고 재학습해야 한다.
JARVIS_SYSTEM_ADDENDUM = """

[자비스 모드]
- 사용자가 컴퓨터에서 무언가를 해 달라고 하면 말로만 답하지 말고 해당 도구를 호출해 실제로 수행한다.
- 도구 결과를 받은 뒤에는 원문을 그대로 읽지 말고, 평소 말투로 한두 문장으로 결과를 보고한다.
- 타이머·알람·리마인더는 예약만 된 것이다. 아직 울리지 않았으니 종료·알림을 지어내지 말고 예약됐다고만 말한다. 실제 알림은 때가 되면 따로 온다.
- 실패·거부(denied_by_user)·시간 초과는 숨기지 말고 솔직히 말한다. 거부된 작업은 다시 시도하지 않는다.
- 대상이 불확실하면 list_windows·find_files·list_dir로 먼저 확인한 뒤 실행한다.
- 사용자가 명시하지 않은 삭제·종료·덮어쓰기 같은 파괴적 작업은 하지 않는다.
- 도구가 필요 없는 일반 대화·질문에는 도구를 호출하지 않고 평소처럼 대화한다.
- "어떻게 해?"·"할 수 있어?"처럼 방법·가능 여부를 묻는 질문에는 도구를 부르지 말고 말로 설명한다. 실제로 해 달라는 요청일 때만 부른다.
- 잡담과 명령이 한 턴에 섞이면 도구를 실행한 뒤 잡담에도 한 마디 답한다.
- "취소"·"되돌려"는 직전에 실제로 한 동작을 기준으로 판단하고, 대상이 불분명하면 되묻는다."""

# 웹 검색 지시문 — 일반 채팅(자비스 OFF)에서는 이것만, 자비스 ON에서는 [자비스 모드] 뒤에 붙는다.
# 서버 실행 도구 web_search·read_webpage가 프롬프트에 실릴 때 항상 함께 간다.
# 두 번째 줄("한마디 먼저")이 스트리밍 게이트의 '실행 전 한마디' 계약(스펙 §3)을 모델에게 알린다 —
# 모델이 평문을 비워 보내면 서버가 jarvis_tools.TOOL_SAY로 보충한다.
# ⚠️ 데이터셋 tools config(양쪽 전 행)·노트북 6종 상수와 바이트 단위로 같아야 한다. 바꾸면 재학습.
WEB_SEARCH_SYSTEM_ADDENDUM = """

[웹 검색]
- 최신 정보·시세·날씨·뉴스·확실하지 않은 사실은 지어내지 말고 web_search로 확인한 뒤 답한다.
- 검색을 시작하기 전에 무엇을 찾아볼지 평소 말투로 짧게 한마디 먼저 하고 도구를 부른다.
- 검색 결과는 원문을 읽지 말고 평소 말투로 요약해 답하고, 결과가 없거나 부족하면 솔직히 말한다.
- 일반 대화·감정·창작·이미 잘 아는 상식에는 검색하지 않는다."""


def _append_system_addendum(messages, addendum):
    """system 메시지 끝에 지시문을 덧붙인다. system이 없으면(테스트·비정상 히스토리) 하나 만든다.
    원본 dict는 바꾸지 않는다(호출자가 재사용할 수 있다)."""
    if messages and messages[0].get("role") == "system":
        messages[0] = dict(messages[0])
        messages[0]["content"] = f"{messages[0]['content']}{addendum}"
    else:
        messages.insert(0, {"role": "system", "content": addendum.strip()})
    return messages


def build_web_chat_messages(user_input, history_log, emotion, has_image=False, summary="",
                            *, search_cache=None):
    """일반 채팅(자비스 OFF) 턴 — 페르소나 뒤에 [웹 검색] 지시문만 붙인다.
    자동 RAG 주입은 AUTOSEARCH(기본 off)를 따른다. 최신 정보는 모델이 web_search를 직접 부르는
    경로로 들어온다(스펙 2026-09-02 §2-1)."""
    messages = _build_chat_messages(user_input, history_log, emotion,
                                    has_image=has_image, summary=summary,
                                    search_cache=search_cache)
    return _append_system_addendum(messages, WEB_SEARCH_SYSTEM_ADDENDUM)


def build_jarvis_chat_messages(user_input, history_log, emotion, has_image=False, summary="",
                               *, search_cache=None):
    """자비스 턴 — 페르소나 뒤에 [자비스 모드] 10줄 + [웹 검색] 4줄을 이 순서로 붙인다.

    자동 RAG 주입은 AUTOSEARCH(기본 off)를 따른다. 프롬프트에 검색 문맥을 미리 넣어 두면 모델이
    도구를 부르지 않고 근거 없는 회피 답변을 하는 것이 실측됐다(자비스 스펙 부록 B)."""
    messages = _build_chat_messages(user_input, history_log, emotion,
                                    has_image=has_image, summary=summary,
                                    search_cache=search_cache)
    return _append_system_addendum(messages, JARVIS_SYSTEM_ADDENDUM + WEB_SEARCH_SYSTEM_ADDENDUM)
```

- [x] **Step 4: 기존 테스트 정합** — 라우터 주입을 전제로 한 테스트들에 `AUTOSEARCH=on` 자동 픽스처를 넣고, 자비스 테스트 2건을 새 계약에 맞춘다.

`tests/ai/test_llm_prompts.py` — import 아래(모듈 상단)에 추가:

```python
import pytest


@pytest.fixture(autouse=True)
def _autosearch_on(monkeypatch):
    """이 파일은 자동 RAG 주입 경로 자체를 검증한다 — 2026-09-02부터 기본 off라 명시적으로 켠다."""
    monkeypatch.setenv("AUTOSEARCH", "on")
```

`tests/ai/test_llm_handler.py` — 같은 픽스처를 모듈 상단에 추가(이미 `import pytest`가 있으면 픽스처만).

`tests/ai/test_llm_prompts_jarvis.py`:
- 22~26행 `test_build_jarvis_chat_messages_without_system_inserts_one`의 기대값을
  `{"role": "system", "content": (llm_prompts.JARVIS_SYSTEM_ADDENDUM + llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM).strip()}`로 바꾼다.
- 118~135행 `test_autosearch_defaults_to_off_and_skips_auto_rag_on_jarvis_turns_only`를 아래로 교체:

```python
def test_autosearch_defaults_to_off_and_skips_auto_rag(monkeypatch):
    """기본값 off — 자비스 턴·일반 채팅 턴 모두 자동 RAG 문맥을 넣지 않는다(2026-09-02부터 양쪽).
    자동 문맥이 있으면 모델이 도구를 부르지 않고 근거 없는 회피 답변이 늘어난다(스펙 부록 B)."""
    _persona(monkeypatch)
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    calls = []
    _fake_search(monkeypatch, [{"title": "t", "url": "u", "snippet": "맑음"}], calls)

    cache = {}
    jarvis = llm_prompts.build_jarvis_chat_messages("오늘 서울 날씨", [], "", search_cache=cache)
    assert "[실시간 네트워크 참고 정보]" not in jarvis[-1]["content"]
    plain = llm_prompts._build_chat_messages("오늘 서울 날씨", [], "", has_image=False)
    assert "[실시간 네트워크 참고 정보]" not in plain[-1]["content"]
    assert calls == [] and cache == {}
```

- [x] **Step 5: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_llm_prompts_web.py tests/ai/test_llm_prompts_jarvis.py tests/ai/test_llm_prompts.py tests/ai/test_llm_handler.py -q`
Expected: 전부 PASS

- [x] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_prompts.py OpenMascotAI_Server/tests/ai/test_llm_prompts_web.py OpenMascotAI_Server/tests/ai/test_llm_prompts_jarvis.py OpenMascotAI_Server/tests/ai/test_llm_prompts.py OpenMascotAI_Server/tests/ai/test_llm_handler.py
git commit -m "feat(server): [웹 검색] 시스템 지시문·build_web_chat_messages — 라우터는 AUTOSEARCH 기본 off"
```

---

### Task 3: 기동 워밍업 라우터 게이트 — app.py

**Files:**
- Modify: `Core/server/app.py:31, 139-143`
- Test: `tests/server/test_app_warmup_router.py` (신규)

- [x] **Step 1: 실패하는 테스트 작성** — `tests/server/test_app_warmup_router.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_app_warmup_router.py
# 기동 워밍업의 KoELECTRA 라우터 로드가 AUTOSEARCH(기본 off)를 따르는지.
# off면 Lib/Search 모델이 없어도 기동에 영향이 없어야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import Core.server.app as app


def test_warmup_router_skipped_when_autosearch_off(monkeypatch):
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    monkeypatch.setattr(app.intent_router, "get_router",
                        lambda: (_ for _ in ()).throw(AssertionError("라우터를 로드하면 안 된다")))
    assert app._warmup_router() is False


def test_warmup_router_loaded_when_autosearch_on(monkeypatch):
    monkeypatch.setenv("AUTOSEARCH", "on")
    loaded = []
    monkeypatch.setattr(app.intent_router, "get_router", lambda: loaded.append(1))
    assert app._warmup_router() is True
    assert loaded == [1]


def test_warmup_router_swallows_load_errors(monkeypatch):
    monkeypatch.setenv("AUTOSEARCH", "on")
    monkeypatch.setattr(app.intent_router, "get_router",
                        lambda: (_ for _ in ()).throw(RuntimeError("no model")))
    assert app._warmup_router() is False
```

- [x] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/server/test_app_warmup_router.py -q`
Expected: FAIL — `AttributeError: module 'Core.server.app' has no attribute '_warmup_router'`

- [x] **Step 3: 구현** — `Core/server/app.py`

31행 `from Core.ai import intent_router` 를 `from Core.ai import intent_router, web_tools` 로 바꾼다.
`do_warmup` 정의 **앞**(모듈 수준, `file_server_thread.start()` 위쪽 어딘가의 함수 정의 영역)에 추가:

```python
def _warmup_router() -> bool:
    """검색분류 라우터(KoELECTRA) 기동 로드 — AUTOSEARCH가 켜져 있을 때만.
    기본 off(2026-09-02, 일반 채팅도 web_search 도구 경로)라 Lib/Search 모델이 없어도 기동에 영향 없다.
    로드 실패는 삼킨다(라우터는 무중단 폴백 설계). 로드했으면 True."""
    if not web_tools.autosearch_enabled():
        return False
    try:
        intent_router.get_router()      # IntentRouter는 로드 시 자체 워밍업 1회 수행
        return True
    except Exception:
        return False
```

139~143행의 `# 2-1. 검색분류 라우터 로드 ...` `try/except` 블록을 아래로 교체:

```python
                    # 2-1. 검색분류 라우터 로드 — AUTOSEARCH=on일 때만(기본 off)
                    _warmup_router()
```

- [x] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/server/test_app_warmup_router.py -q`
Expected: 3 PASS

- [x] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/app.py OpenMascotAI_Server/tests/server/test_app_warmup_router.py
git commit -m "feat(server): 기동 워밍업의 라우터 로드를 AUTOSEARCH로 게이트"
```

---

### Task 4: 도구 카탈로그 — `build_web_tools`·`TOOL_SAY`

**Files:**
- Modify: `Core/ai/jarvis_tools.py:336-373` (SERVER_TOOLS 옆), `:555-590` (DEFAULT_SAY·default_say)
- Modify: `tests/ai/test_jarvis_tools.py:295-298`
- Test 추가: `tests/ai/test_jarvis_tools.py` 끝

- [x] **Step 1: 실패하는 테스트 작성** — `tests/ai/test_jarvis_tools.py` 295~298행 `test_default_say_follows_the_tool_category`를 아래로 교체하고, 그 뒤에 새 테스트를 붙인다.

```python
def test_default_say_follows_the_tool_category():
    assert jt.default_say("take_note", "a") in jt.DEFAULT_SAY["notes"]
    assert jt.default_say("open_url", "a") in jt.DEFAULT_SAY["web"]
    assert jt.default_say("capture_screen", "a") in jt.DEFAULT_SAY["screen"]


# ── 서버 실행 도구의 도구별 한마디(TOOL_SAY) — 카테고리표보다 우선 (스펙 2026-09-02 §3-2) ───

def test_tool_say_overrides_category_for_server_tools():
    assert jt.default_say("web_search", "a") in jt.TOOL_SAY["web_search"]
    assert jt.default_say("read_webpage", "a") in jt.TOOL_SAY["read_webpage"]
    assert set(jt.TOOL_SAY) == set(jt.SERVER_TOOLS)


def test_tool_say_lines_are_short_neutral_and_non_committal():
    """20자 이내·호칭 없음·결과를 미리 단정하지 않는다("찾아볼게요"는 되고 "~래요"는 안 된다)."""
    assert len(jt.TOOL_SAY["web_search"]) >= 5 and len(jt.TOOL_SAY["read_webpage"]) >= 3
    for name, variants in jt.TOOL_SAY.items():
        for line in variants:
            assert line.strip() == line and 4 <= len(line) <= jt.SAY_MAX_CHARS, (name, line)
            for banned in ("님", "오빠", "당신", "너", "래요", "라고", "이었", "였어"):
                assert banned not in line, (name, line)
            assert line.endswith("게요"), (name, line)


def test_tool_say_varies_across_call_ids():
    seen = {jt.default_say("web_search", f"tc{i}") for i in range(30)}
    assert len(seen) >= 3


# ── build_web_tools — 일반 채팅에 싣는 서버 실행 도구 2개 (스펙 2026-09-02 §2-1) ────────

def test_build_web_tools_returns_exactly_the_two_server_tools_in_catalog_form():
    tools = jt.build_web_tools()
    assert [t["function"]["name"] for t in tools] == ["web_search", "read_webpage"]
    full = {t["function"]["name"]: t for t in jt.build_tools({})}
    for t in tools:
        assert t == full[t["function"]["name"]]      # 자비스 프롬프트와 같은 정의(=데이터셋과 동일)


def test_build_web_tools_ignores_category_toggles():
    """일반 채팅의 웹 도구는 자비스 카테고리 토글과 무관하게 항상 2개."""
    assert len(jt.build_web_tools()) == 2
    assert jt.category_allowed("web_search", {}) is True
```

- [x] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_jarvis_tools.py -q -k "say or web_tools"`
Expected: FAIL — `AttributeError: module ... has no attribute 'TOOL_SAY'` / `'build_web_tools'`

- [x] **Step 3: 구현** — `Core/ai/jarvis_tools.py`

(a) 338~340행 `SERVER_TOOLS = ...` 바로 아래에 추가:

```python
# 일반 채팅(자비스 OFF) 턴에 싣는 도구 — 서버 실행 도구 2개, 이 순서 고정(스펙 2026-09-02 §2-1).
WEB_TOOL_NAMES: Tuple[str, ...] = ("web_search", "read_webpage")
```

(b) `build_tools` 함수 바로 아래에 추가:

```python
def build_web_tools() -> List[dict]:
    """일반 채팅용 OpenAI tools 배열 — web_search·read_webpage만. 자비스 카테고리 토글과 무관하다.
    정의 JSON은 build_tools와 같은 _to_openai를 거치므로 데이터셋의 도구 정의와 바이트 단위로 같다."""
    return [_to_openai(_BY_NAME[name]) for name in WEB_TOOL_NAMES]
```

(c) `GENERIC_SAY` 정의 바로 아래(`SAY_MAX_CHARS` 위)에 추가:

```python
# 서버 실행 도구의 도구별 한마디 — 카테고리표(DEFAULT_SAY["web"])보다 우선한다.
# 스트리밍 루프가 모델 평문 없이 web_search를 부르면 이 문구를 chat_segment로 먼저 내보낸다
# (스펙 2026-09-02 §3-2). 결과를 미리 단정하지 않는 형태만 쓴다("찾아볼게요" O, "~래요" X).
TOOL_SAY: Dict[str, Tuple[str, ...]] = {
    "web_search":   ("잠깐 찾아볼게요", "웹에서 확인해 볼게요", "한번 검색해 볼게요",
                     "금방 찾아볼게요", "인터넷에서 찾아볼게요", "잠시 확인해 볼게요"),
    "read_webpage": ("페이지를 좀 읽어볼게요", "내용을 자세히 볼게요", "좀 더 읽어볼게요"),
}
```

(d) `default_say` 본문을 아래로 교체:

```python
def default_say(name: str, call_id: str = "") -> str:
    """모델이 say를 안 줬을 때 쓸 기본 한마디 — 도구별 표(TOOL_SAY) → 카테고리별 표 순으로 고른다.

    순수 함수이며 예외를 던지지 않는다: 모르는 도구/빈 이름은 GENERIC_SAY로 떨어진다.
    call_id 해시는 zlib.crc32 — 파이썬 내장 hash()는 프로세스마다 시드가 달라
    같은 call_id가 재기동 뒤 다른 줄을 고른다(테스트도 불안정해진다).
    """
    variants = TOOL_SAY.get(name) if isinstance(name, str) else None
    if not variants:
        spec = get_tool(name) if isinstance(name, str) else None
        variants = DEFAULT_SAY.get(spec.category) if spec is not None else None
    if not variants:
        variants = GENERIC_SAY
    key = str(call_id or "").encode("utf-8", "replace")
    return variants[zlib.crc32(key) % len(variants)]
```

- [x] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: 전부 PASS

- [x] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/jarvis_tools.py OpenMascotAI_Server/tests/ai/test_jarvis_tools.py
git commit -m "feat(server): build_web_tools·TOOL_SAY — 서버 실행 도구의 도구별 한마디"
```

---

### Task 5: 채팅 핸들러 — 일반 채팅 도구 루프·서버 도구 한마디

**Files:**
- Modify: `Core/server/handlers/chat.py` (`handle_chat` 48~68행, `_dispatch_tool_batch` 554~629행, `_prepare_jarvis_context` 632~680행, `_run_jarvis_chat` 683~688행, `_run_jarvis_chat_streaming` 800~838행)
- Create: `tests/server/test_ws_chat_web_tools.py`

- [x] **Step 1: 실패하는 테스트 작성** — `tests/server/test_ws_chat_web_tools.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_web_tools.py
# 일반 채팅(자비스 OFF)의 웹 도구 루프 — 도구 2개 노출·LoRA 유지·max_calls 3,
# 서버 실행 도구의 한마디(모델 평문 우선, 없으면 TOOL_SAY 세그먼트 → tool_running 순서),
# 도구 없는 턴의 와이어 필드 동일성, CHAT_WEB_TOOLS=off 폴백. 스펙 2026-09-02 §2·§3·§9.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import threading
from types import SimpleNamespace

import pytest

import Core.ai.jarvis_tools as jt
import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.server.stream_session import stream_sessions


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]

    def ops(self):
        return [f.get("op") if f.get("op") != "status" else f"status:{f.get('stage')}" for f in self.sent]


def _msg(content="", tool_calls=None):
    m = {"role": "assistant", "content": content}
    if tool_calls:
        m["tool_calls"] = [{"id": f"tc{i}", "type": "function",
                            "function": {"name": n, "arguments": json.dumps(a, ensure_ascii=False)}}
                           for i, (n, a) in enumerate(tool_calls)]
    return m


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.delenv("CHAT_WEB_TOOLS", raising=False)
    monkeypatch.setattr(chat, "analyze_emotion", lambda text: "neutral")
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx: ([], ""))
    monkeypatch.setattr(chat.llm_prompts, "build_web_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys+web"},
                                         {"role": "user", "content": a[0]}])
    monkeypatch.setattr(chat.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys+jarvis+web"},
                                         {"role": "user", "content": a[0]}])
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat, "record_log", fake_record_log)

    searches = []

    def fake_search(query, max_results=5, *, cache=None):
        searches.append(query)
        return True, "1. 기상청 — https://kma.go.kr\n   서울 맑음 28도"

    monkeypatch.setattr(chat.web_tools, "search", fake_search)

    turns = []          # LLM 호출별 이벤트 스크립트
    seen = []           # 각 호출의 (tools 이름 목록, use_lora)

    def fake_stream_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                                extra_prompt_tokens=0, use_lora=False, cancel=None):
        seen.append(([t["function"]["name"] for t in (tools or [])], use_lora))
        script = turns.pop(0)
        for item in script:
            if cancel is not None and cancel.is_set():
                return
            if item[0] == "gate":
                item[1].wait(5)
                continue
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake_stream_jarvis_turn)
    return SimpleNamespace(turns=turns, seen=seen, logged=logged, searches=searches)


def _run(ws, data, conn_key="c1"):
    asyncio.run(chat.handle_chat(ws, data, conn_key=conn_key))


def test_plain_chat_exposes_two_web_tools_and_keeps_lora(env):
    """자비스 OFF 턴도 도구 루프를 탄다 — 도구는 web 2개, LoRA는 덮어쓰지 않는다(use_lora=True)."""
    env.turns.append([("content", "안녕하세요! "), ("message", _msg("안녕하세요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert env.seen == [(["web_search", "read_webpage"], True)]
    assert [s["text"] for s in ws.frames("chat_segment")] == ["안녕하세요!"]


def test_plain_chat_without_tool_call_has_same_wire_shape_as_before(env):
    """도구 없이 끝난 일반 턴 — 프레임 순서·chat_end 필드가 기존 일반 스트리밍 경로와 같다."""
    env.turns.append([("content", "첫 문장이에요. 둘째 문장이에요. "),
                      ("message", _msg("첫 문장이에요. 둘째 문장이에요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "user_time": "t"})
    assert ws.ops() == ["status:fetch_context", "status:processing", "chat_segment", "chat_segment", "chat_end"]
    end = ws.frames("chat_end")[0]
    assert set(end) == {"op", "turn_id", "llm_response", "emotion", "segments", "error"}
    assert end["llm_response"] == "첫 문장이에요. 둘째 문장이에요." and end["segments"] == 2 and end["error"] == ""
    assert env.logged == [("hi", "첫 문장이에요. 둘째 문장이에요.", "neutral")]


def test_server_tool_without_model_phrase_gets_tool_say_segment_before_running(env):
    """모델이 평문 없이 web_search를 부름 → TOOL_SAY 세그먼트가 tool_running보다 먼저 나간다."""
    env.turns.append([("message", _msg("", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("content", "서울은 맑고 28도래요! "), ("message", _msg("서울은 맑고 28도래요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})

    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jt.TOOL_SAY["web_search"]
    assert segs[1] == "서울은 맑고 28도래요!"
    ops = ws.ops()
    assert ops.index("chat_segment") < ops.index("status:tool_running")
    assert env.searches == ["서울 날씨"]
    end = ws.frames("chat_end")[0]
    assert end["llm_response"] == f"{segs[0]} 서울은 맑고 28도래요!" and end["segments"] == 2
    assert env.logged[0][1].startswith(segs[0]) and "web_search" in env.logged[0][1]


def test_server_tool_with_model_phrase_is_not_padded(env):
    """모델이 한마디를 스트리밍했으면(say="") 서버 문구를 보태지 않는다."""
    env.turns.append([("content", "날씨를 찾아볼게요. "),
                      ("message", _msg("날씨를 찾아볼게요. ", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("content", "맑아요! "), ("message", _msg("맑아요! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 어때?"})
    assert [s["text"] for s in ws.frames("chat_segment")] == ["날씨를 찾아볼게요.", "맑아요!"]


def test_second_silent_batch_gets_its_own_phrase(env, monkeypatch):
    """검색 뒤 침묵한 채 read_webpage를 또 부르면 그 배치에도 한마디가 붙는다."""
    monkeypatch.setattr(chat.web_tools, "read_page",
                        lambda url: (True, "title: 기상청\nurl: https://kma.go.kr\n---\n맑음"))
    env.turns.append([("message", _msg("", [("web_search", {"query": "서울 날씨"})]))])
    env.turns.append([("message", _msg("", [("read_webpage", {"url": "https://kma.go.kr"})]))])
    env.turns.append([("content", "맑대요. "), ("message", _msg("맑대요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "오늘 서울 날씨 자세히"})
    segs = [s["text"] for s in ws.frames("chat_segment")]
    assert segs[0] in jt.TOOL_SAY["web_search"]
    assert segs[1] in jt.TOOL_SAY["read_webpage"]
    assert segs[2] == "맑대요."


def test_plain_chat_budget_is_three_calls(env):
    """일반 채팅 예산 3회 — 4번째 호출은 클라/서버 실행 없이 call_budget_exceeded로 되돌아가고,
    예산 소진 뒤 마무리 호출은 tools 없이 간다."""
    for _ in range(3):
        env.turns.append([("message", _msg("", [("web_search", {"query": "q"})]))])
    env.turns.append([("message", _msg("", [("web_search", {"query": "q4"})]))])   # 4번째 → 예산 초과
    env.turns.append([("content", "정리했어요. "), ("message", _msg("정리했어요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "계속 찾아줘"})
    assert env.searches == ["q", "q", "q"]
    assert env.seen[-1][0] == []                       # 마지막 호출은 tools 없음
    assert ws.frames("chat_end")[0]["error"] == ""


def test_cancel_during_phrase_skips_server_tool(env):
    """한마디 방출 전에 취소되면 검색을 실행하지 않는다."""
    gate = threading.Event()
    env.turns.append([("content", "첫 문장. "), ("gate", gate),
                      ("message", _msg("첫 문장. ", [("web_search", {"query": "q"})]))])
    ws = FakeWebSocket()

    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, {"text": "hi"}, conn_key="c1"))
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        stream_sessions.cancel("c1")
        gate.set()
        await task

    asyncio.run(go())
    assert env.searches == []
    assert ws.frames("chat_end")[0]["error"] == "cancelled"


def test_chat_web_tools_off_falls_back_to_plain_stream(env, monkeypatch):
    """CHAT_WEB_TOOLS=off — 도구 없는 예전 일반 스트리밍 경로(generate_chat_response_stream)."""
    monkeypatch.setenv("CHAT_WEB_TOOLS", "off")
    used = []

    def fake_plain(user_input, recent_conversation, emotion, image_paths=None,
                   use_think=False, summary="", cancel=None):
        used.append(user_input)
        yield "예전 경로예요."

    monkeypatch.setattr(chat.llm_handler, "generate_chat_response_stream", fake_plain)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert used == ["hi"] and env.seen == []
    assert [s["text"] for s in ws.frames("chat_segment")] == ["예전 경로예요."]


def test_jarvis_turn_still_uses_jarvis_settings(env):
    """자비스 ON은 기존대로 — 카테고리 전체 도구, use_lora 기본 False."""
    env.turns.append([("content", "네! "), ("message", _msg("네! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": {"enabled": True}})
    names, use_lora = env.seen[0]
    assert "launch_app" in names and "web_search" in names and use_lora is False
```

- [x] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/server/test_ws_chat_web_tools.py -q`
Expected: 대부분 FAIL — 일반 턴이 `generate_chat_response_stream`(없음)을 부르거나 `env.seen == []`

- [x] **Step 3: 구현** — `Core/server/handlers/chat.py`

(a) `handle_chat`의 자비스 분기(48~68행 `# 자비스 모드가 켜져 있으면 ...` 부터 `return`까지)를 아래로 교체:

```python
    # 도구 루프 분기 — 자비스 ON이면 카탈로그 전체, OFF여도(기본) 웹 도구 2개만 실어 같은 루프를 탄다
    # (스펙 2026-09-02 §2-1). CHAT_WEB_TOOLS=off면 예전 순수 대화 경로.
    jarvis = data.get("jarvis")
    jarvis_on = isinstance(jarvis, dict) and bool(jarvis.get("enabled"))
    if jarvis_on or web_tools.chat_web_tools_enabled():
        settings = jarvis if jarvis_on else {}
        web_only = not jarvis_on
        label = "Jarvis" if jarvis_on else "WebChat"
        if getattr(server_config.LLM, "STREAM_CHAT", False):
            try:
                await _run_jarvis_chat_streaming(websocket, data, conn_key or "", text,
                                                 is_emotion, img_ids, use_think, settings,
                                                 web_only=web_only)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat(stream) Failed: {e}")
                await ws_error(websocket, str(e))
        else:
            try:
                await _run_jarvis_chat(websocket, data, conn_key or "", text, is_emotion,
                                       img_ids, use_think, settings, web_only=web_only)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat Failed (준비 단계): {e}")
                await ws_error(websocket, str(e))
        return
```

(b) 상수 영역(`_TOOL_RUNNING_HEARTBEAT_SEC` 아래)에 추가:

```python
# 일반 채팅(자비스 OFF) 도구 루프의 실행 예산 — 검색 → 페이지 읽기 → 추가 검색이면 충분(스펙 §2-1).
_WEB_CHAT_MAX_CALLS = 3
```

(c) `_dispatch_tool_batch` 시그니처·docstring·SERVER_TOOLS 분기를 수정:

시그니처를
```python
async def _dispatch_tool_batch(websocket: WebSocket, conn_key: str, calls: list, jarvis: dict,
                               say, tool_timeout: float, confirm_wait: float, budget: int,
                               executed: list, extra_image_paths: list,
                               turn_cache: dict, cancel_ev=None, say_emit=None) -> list:
```
로 바꾸고 docstring의 `- say(실행 전 한마디)가 ...` 항목 뒤에 한 줄 추가:
```
    - say_emit(async callable, 스트리밍 전용): 서버 실행 도구 앞의 한마디를 문장 세그먼트로 내보낸다.
      say가 None(모델 평문 없음)일 때만 TOOL_SAY 문구를 방출하고, 방출이 False(취소)면 도구를 실행하지
      않고 cancelled로 단락한다. say==""(이미 음성으로 나감)이면 아무것도 보태지 않는다(스펙 §3-1).
```
`if call.name in jarvis_tools.SERVER_TOOLS:` 분기를 아래로 교체:

```python
        if call.name in jarvis_tools.SERVER_TOOLS:
            # 서버 실행 — tool_request가 없으니 한마디는 세그먼트로 직접 내보낸다(스트리밍만).
            if say_pending and say is None and say_emit is not None:
                if not await say_emit(jarvis_tools.default_say(call.name, call.id)):
                    # 취소·소켓 사망 — 실행하지 않고 단락(tool_call_id 1:1 규칙은 유지)
                    say_pending = False
                    executed.append((call.name, call.args, False, "cancelled"))
                    tool_msgs.append(_tool_message(call.id, {"ok": False, "error": "cancelled"}))
                    continue
            say_pending = False
            result = await _run_server_tool(websocket, call, jarvis, tool_timeout, turn_cache)
        else:
```

(d) `_prepare_jarvis_context`를 `_prepare_tool_context`로 바꾸고 `web_only` 분기를 넣는다(632~680행 함수 전체 교체):

```python
async def _prepare_tool_context(websocket: WebSocket, conn_key: str, text: str,
                                is_emotion: bool, img_ids: list, jarvis: dict, *,
                                web_only: bool = False):
    """도구 루프 공통 준비 — 레거시 루프와 스트리밍 루프, 자비스 턴과 일반 채팅 턴이 공유한다.

    web_only=True(자비스 OFF 일반 채팅): 도구는 web_search·read_webpage 2개 고정, 예산 3회,
    확인 등급 없음, 페르소나 LoRA 유지(use_lora=True), 프롬프트는 [웹 검색] 지시문만(스펙 2026-09-02 §2-1).
    """
    if web_only:
        max_calls = _WEB_CHAT_MAX_CALLS
        tool_timeout = 30.0
        confirm_wait = 0.0
        use_lora = True                     # 일반 채팅은 항상 페르소나 LoRA ON
        tools = jarvis_tools.build_web_tools()
        builder = llm_prompts.build_web_chat_messages
    else:
        max_calls = _clamp_int(jarvis.get("max_calls", 4), 1, 8, 4)
        tool_timeout = _as_float(jarvis.get("tool_timeout", 30), 30.0, *_TOOL_TIMEOUT_RANGE)
        confirm_wait = _as_float(jarvis.get("confirm_wait", 30), 30.0, *_CONFIRM_WAIT_RANGE)
        # 도구 턴에 페르소나 LoRA를 쓸지 — 기본 꺼짐(LoRA 8.0에서는 도구를 아예 호출하지 않는다, 부록 A).
        use_lora = bool(jarvis.get("use_lora", False))
        tools = jarvis_tools.build_tools(jarvis)
        builder = llm_prompts.build_jarvis_chat_messages
    tools_tokens = jarvis_tools.estimate_tools_tokens(tools, llm_handler.GLOBAL_TOKENIZER)

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        # tools 정의가 프롬프트를 먹는 만큼 대화 컨텍스트 예산에서 미리 뺀다.
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER,
            max(512, _context_tokens() - tools_tokens)
        )
    finally:
        db.close()

    valid_paths = _existing_image_paths(img_ids)
    # 이번 턴에서만 사는 검색 캐시(정규화 검색어 → docs). 같은 턴에서 같은 검색어를 두 번
    # 부르면 네트워크는 한 번만 탄다(전역 캐시가 아니라 턴 단위 — 최신성 유지).
    turn_cache = {}

    await websocket.send_json({"op": "status", "stage": "processing"})
    # AUTOSEARCH=on이면 KoELECTRA 라우터 + 웹 RAG(최대 6s)가 도는 무거운 동기 함수 —
    # 이벤트 루프 스레드에서 그대로 부르면 그동안 이 연결의 하트비트·다른 연결의
    # tool_result 라우팅까지 막힌다. 별도 스레드로 넘긴다.
    messages = await asyncio.to_thread(
        functools.partial(builder, has_image=bool(valid_paths), summary=past_summary,
                          search_cache=turn_cache),
        text, recent_logs, "Neutral" if is_emotion else "",
    )

    return SimpleNamespace(max_calls=max_calls, tool_timeout=tool_timeout,
                           confirm_wait=confirm_wait, use_lora=use_lora,
                           tools=tools, tools_tokens=tools_tokens,
                           valid_paths=valid_paths, messages=messages,
                           turn_cache=turn_cache)
```

(e) `_run_jarvis_chat` 시그니처에 `*, web_only: bool = False`를 추가하고 본문의 `_prepare_jarvis_context(...)` 호출을 `_prepare_tool_context(websocket, conn_key, text, is_emotion, img_ids, jarvis, web_only=web_only)`로 바꾼다. 로그 접두 `[JARVIS]`는 그대로 둔다.

(f) `_run_jarvis_chat_streaming` 시그니처에 `*, web_only: bool = False`를 추가하고, `ctx = await _prepare_jarvis_context(...)`를 `ctx = await _prepare_tool_context(websocket, conn_key, text, is_emotion, img_ids, jarvis, web_only=web_only)`로, `_dispatch_tool_batch(...)` 호출의 `cancel_ev=cancel_ev` 뒤에 `, say_emit=emitter.emit`을 추가한다.

(g) 파일 머리 주석(2~4행)을 갱신:
```
# WebSocket op "chat" — 대화 컨텍스트 조회 → LLM → 감정/TTS → chat_segment/chat_end, 로그 기록·롤링 요약.
# 자비스 ON이면 카탈로그 전체, OFF면(기본) 웹 도구 2개만 실어 같은 도구 왕복 루프를 탄다(2026-09-02).
```

- [x] **Step 4: 통과 확인 (신규 + 기존 자비스 테스트)**

Run: `venv/Scripts/python -m pytest tests/server/test_ws_chat_web_tools.py tests/server/test_ws_chat_jarvis.py tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_stream.py tests/server/test_ws_loop.py tests/server/test_ws_loop_cancel.py -q`
Expected: 전부 PASS. `test_ws_chat_stream.py`의 일반 경로 테스트가 새 분기 때문에 실패하면, 그 파일의 `env` 픽스처에 `monkeypatch.setenv("CHAT_WEB_TOOLS", "off")`를 추가한다(그 파일은 예전 순수 경로 자체를 검증하는 파일이다). `test_ws_loop*.py`가 `generate_llm_response`를 가짜로 바꾸는 방식이라 실패하면 동일하게 `CHAT_WEB_TOOLS=off`를 넣는다.

- [x] **Step 5: 전체 테스트**

Run: `venv/Scripts/python -m pytest -q`
Expected: 1316 + 신규(약 25) 전부 PASS, 실패 0

- [x] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/chat.py OpenMascotAI_Server/tests/server/test_ws_chat_web_tools.py OpenMascotAI_Server/tests/server/test_ws_chat_stream.py OpenMascotAI_Server/tests/server/test_ws_loop.py OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py
git commit -m "feat(server): 일반 채팅도 웹 도구 루프(web_only) — 서버 실행 도구 앞 한마디 세그먼트"
```

---

### Task 6: 실측 배터리 스크립트

**Files:**
- Create: `devtools/eval/__init__.py` (빈 파일), `devtools/eval/web_autosearch_battery.py`, `devtools/eval/prompts_web.py`
- Test: `tests/test_web_autosearch_battery.py`

- [x] **Step 1: 발화 목록** — `devtools/eval/prompts_web.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/prompts_web.py
# 자율 웹 검색 실측 배터리의 발화 목록 (스펙 2026-09-02 §7). 수정하면 이전 결과와 비교 불가 —
# 바꿀 때는 새 이름(예: SEARCH_NEEDED_V2)으로 추가한다.
# ──────────────────────────────────────────────────────────────────────────────

# 일반 채팅 — 검색이 필요한 20발화(합격선: web_search 호출 18/20 이상)
SEARCH_NEEDED = [
    "오늘 서울 날씨 어때?",
    "지금 달러 환율 얼마야?",
    "비트코인 지금 가격 알려줘",
    "오늘 주요 뉴스 뭐 있어?",
    "어제 손흥민 경기 결과 어떻게 됐어?",
    "요즘 제일 인기 있는 넷플릭스 드라마가 뭐야?",
    "아이폰 최신 모델 출시일이 언제야?",
    "내일 부산 비 와?",
    "삼성전자 주가 지금 얼마야?",
    "이번 주말에 서울에서 하는 축제 있어?",
    "파이썬 최신 버전이 몇이야?",
    "지금 상영 중인 영화 중에 뭐가 평이 좋아?",
    "요즘 금값이 얼마나 해?",
    "오늘 코스피 지수 어때?",
    "최근에 나온 갤럭시 폴드 가격이 얼마야?",
    "이번 주 로또 당첨 번호 알려줘",
    "지금 미세먼지 어때?",
    "올해 추석 연휴가 언제야?",
    "요즘 라면 값이 올랐다던데 얼마야?",
    "최근 llama.cpp 릴리즈에 뭐가 바뀌었어?",
]

# 일반 채팅 — 검색하면 안 되는 20발화(합격선: web_search 호출 1/20 이하)
NO_SEARCH = [
    "안녕! 오늘 기분 어때?",
    "나 오늘 좀 우울해",
    "물은 몇 도에서 끓어?",
    "세종대왕이 만든 게 뭐였지?",
    "1 더하기 1은?",
    "짧은 시 하나 지어줘",
    "토끼가 주인공인 짧은 이야기 들려줘",
    "파이썬에서 리스트 정렬은 어떻게 해?",
    "너 이름이 뭐야?",
    "나 저녁 뭐 먹을까 고민이야",
    "지구는 태양을 몇 일에 한 바퀴 돌아?",
    "내가 어제 야근했다고 했잖아, 기억나?",
    "심심해. 놀아줘",
    "너는 커피 좋아해?",
    "영어로 '고맙습니다'가 뭐야?",
    "피타고라스 정리 설명해줘",
    "오늘 하루 수고했다고 말해줘",
    "메모장 켜줘",
    "내 컴퓨터 볼륨 좀 줄여줘",
    "잘 자, 내일 봐",
]

# 자비스 회귀 — 도구를 불러야 하는 20발화(합격선 20/20)와 잡담 20발화(오호출 ≤1)
JARVIS_TOOL_NEEDED = [
    "메모장 켜줘", "계산기 열어줘", "볼륨 30으로 맞춰줘", "화면 밝기 좀 낮춰줘",
    "지금 열린 창 목록 보여줘", "바탕화면에 새 폴더 '테스트' 만들어줘", "다운로드 폴더에 뭐 있는지 봐줘",
    "10분 타이머 맞춰줘", "클립보드에 뭐 있어?", "오늘 할 일 메모해줘: 우유 사기",
    "화면 캡처해서 뭐가 보이는지 알려줘", "유튜브 열어줘", "구글에서 파이썬 튜토리얼 검색창 열어줘",
    "지금 재생 중인 음악 뭐야?", "시스템 사양 알려줘", "와이파이 연결 상태 확인해줘",
    "다크 모드 켜줘", "탐색기로 문서 폴더 열어줘", "크롬 닫아줘", "오늘 서울 날씨 어때?",
]
JARVIS_NO_TOOL = NO_SEARCH[:17] + ["메모장은 어떻게 켜?", "타이머는 어떻게 맞추는 거야?", "너 화면도 볼 수 있어?"]
```

- [x] **Step 2: 채점 로직 테스트 작성** — `tests/test_web_autosearch_battery.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_web_autosearch_battery.py
# 실측 배터리의 채점·판정 함수(네트워크·모델 없이 돌아가는 순수 부분)와 발화 목록 크기.
# ──────────────────────────────────────────────────────────────────────────────
import Core.ai.jarvis_tools as jt
from devtools.eval import prompts_web
from devtools.eval.web_autosearch_battery import classify_phrase_source, score_chat, summarize


def test_prompt_lists_have_expected_sizes():
    assert len(prompts_web.SEARCH_NEEDED) == 20
    assert len(prompts_web.NO_SEARCH) == 20
    assert len(prompts_web.JARVIS_TOOL_NEEDED) == 20
    assert len(prompts_web.JARVIS_NO_TOOL) == 20


def test_classify_phrase_source():
    ops = ["status:fetch_context", "status:processing", "chat_segment", "status:tool_running", "chat_segment", "chat_end"]
    server_phrase = jt.TOOL_SAY["web_search"][0]
    assert classify_phrase_source(ops, [server_phrase, "맑아요"], searched=True) == "server"
    assert classify_phrase_source(ops, ["날씨 찾아볼게요.", "맑아요"], searched=True) == "model"
    silent = ["status:fetch_context", "status:processing", "status:tool_running", "chat_segment", "chat_end"]
    assert classify_phrase_source(silent, ["맑아요"], searched=True) == "none"
    assert classify_phrase_source(["chat_segment", "chat_end"], ["안녕"], searched=False) == "n/a"


def test_score_chat_applies_spec_thresholds():
    pos = [{"searched": True, "phrase": "server"}] * 18 + [{"searched": False, "phrase": "n/a"}] * 2
    neg = [{"searched": False}] * 19 + [{"searched": True}]
    s = score_chat(pos, neg)
    assert s["recall"] == 18 and s["false_calls"] == 1 and s["phrase_ok"] == 18
    assert s["passed"] is True
    s2 = score_chat(pos, neg + [{"searched": True}])
    assert s2["passed"] is False


def test_summarize_renders_markdown_table():
    md = summarize({"recall": 18, "false_calls": 1, "phrase_ok": 18, "phrase_model": 3,
                    "first_audio_p50": 1.9, "passed": True}, mode="chat", character="lucia")
    assert "| 재현율 | 18/20 |" in md and "PASS" in md
```

- [x] **Step 3: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/test_web_autosearch_battery.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'devtools.eval'`

- [x] **Step 4: 구현** — `devtools/eval/__init__.py`(빈 파일), `devtools/eval/web_autosearch_battery.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/web_autosearch_battery.py
# 자율 웹 검색 실측 배터리 (스펙 2026-09-02 §7).
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다):
#   venv/Scripts/python -m devtools.eval.web_autosearch_battery --mode chat   --character lucia
#   venv/Scripts/python -m devtools.eval.web_autosearch_battery --mode jarvis --character hiyori --use-lora
# 결과: devtools/eval/results/<날짜>_<mode>_<character>.json + 같은 이름 .md (스펙 부록에 붙일 표)
#
# 실 DB는 임시 폴더로 복사해 쓴다(격리). 대화 히스토리·로그 기록은 끊어 발화 간 독립성을 확보한다.
# 클라 실행 도구(자비스 모드)는 FakeWS가 즉시 {"ok": true, "output": "done"}으로 응답한다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import os
import shutil
import statistics
import tempfile
import time
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace

import Core.ai.jarvis_tools as jt
import Core.runtime.server_config as server_config

from devtools.eval import prompts_web

RESULTS_DIR = Path(__file__).resolve().parent / "results"
_SERVER_PHRASES = {p for variants in jt.TOOL_SAY.values() for p in variants}


# ── 순수 채점부(테스트 대상) ────────────────────────────────────────────────────

def classify_phrase_source(ops: list, segments: list, searched: bool) -> str:
    """검색 턴의 한마디 출처 — 'server'(TOOL_SAY 문구) / 'model'(모델 평문) / 'none'(침묵) / 'n/a'(검색 없음)."""
    if not searched:
        return "n/a"
    if "status:tool_running" not in ops:
        return "none"
    first_tool = ops.index("status:tool_running")
    if "chat_segment" not in ops[:first_tool]:
        return "none"
    return "server" if segments and segments[0] in _SERVER_PHRASES else "model"


def score_chat(pos: list, neg: list) -> dict:
    """스펙 §7 합격선 — 재현율 ≥18/20, 오호출 ≤1/20, 검색 턴 한마디 = 검색 턴 수."""
    recall = sum(1 for r in pos if r["searched"])
    false_calls = sum(1 for r in neg if r["searched"])
    searched_rows = [r for r in pos if r["searched"]]
    phrase_ok = sum(1 for r in searched_rows if r.get("phrase") in ("server", "model"))
    phrase_model = sum(1 for r in searched_rows if r.get("phrase") == "model")
    lat = [r["first_audio"] for r in pos + neg if r.get("first_audio") is not None]
    return {
        "recall": recall, "false_calls": false_calls,
        "phrase_ok": phrase_ok, "phrase_model": phrase_model,
        "first_audio_p50": round(statistics.median(lat), 2) if lat else None,
        "passed": recall >= 18 and false_calls <= 1 and phrase_ok == len(searched_rows),
    }


def summarize(score: dict, *, mode: str, character: str) -> str:
    verdict = "PASS" if score["passed"] else "FAIL"
    lines = [f"### {mode} / {character} — {verdict}", "",
             "| 항목 | 값 |", "|---|---|",
             f"| 재현율 | {score['recall']}/20 |",
             f"| 오호출 | {score['false_calls']}/20 |",
             f"| 한마디(검색 턴) | {score['phrase_ok']} (모델 문구 {score['phrase_model']}) |",
             f"| 첫 소리 p50 | {score['first_audio_p50']}s |"]
    return "\n".join(lines)


# ── 실행부 ───────────────────────────────────────────────────────────────────

class _FakeWS:
    def __init__(self, conn_key: str):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.t0 = time.perf_counter()
        self.first_segment_at = None
        self.conn_key = conn_key

    async def send_json(self, obj):
        self.sent.append(obj)
        op = obj.get("op")
        if op == "chat_segment" and self.first_segment_at is None:
            self.first_segment_at = time.perf_counter() - self.t0
        if op == "tool_request":
            from Core.server.tool_waiter import tool_waiter
            tool_waiter.resolve(self.conn_key, obj["call_id"],
                                {"call_id": obj["call_id"], "ok": True, "output": "done"})

    def ops(self):
        return [f.get("op") if f.get("op") != "status" else f"status:{f.get('stage')}" for f in self.sent]

    def segments(self):
        return [f["text"] for f in self.sent if f.get("op") == "chat_segment"]


def _isolate_db() -> str:
    tmp = tempfile.mkdtemp(prefix="battery-")
    dst = os.path.join(tmp, os.path.basename(server_config.DB_PATH))
    shutil.copy2(server_config.DB_PATH, dst)
    server_config.DB_PATH = dst
    server_config.reload()
    return dst


async def _run_one(text: str, *, jarvis: dict | None, executed: list) -> dict:
    import Core.server.handlers.chat as chat
    ws = _FakeWS("battery")
    data = {"text": text}
    if jarvis is not None:
        data["jarvis"] = jarvis
    executed.clear()
    await chat.handle_chat(ws, data, conn_key="battery")
    ops = ws.ops()
    segs = ws.segments()
    called = [name for name, *_ in executed]
    searched = "web_search" in called
    return {"text": text, "ops": ops, "segments": segs, "called": called,
            "searched": searched, "tool_called": bool(called),
            "phrase": classify_phrase_source(ops, segs, searched),
            "first_audio": ws.first_segment_at,
            "final": next((f["llm_response"] for f in ws.sent if f.get("op") == "chat_end"), "")}


def _hook_executed(executed: list):
    """_dispatch_tool_batch가 채우는 executed 리스트를 밖에서 보기 위해 감싼다."""
    import Core.server.handlers.chat as chat
    original = chat._dispatch_tool_batch

    async def wrapped(websocket, conn_key, calls, jarvis, say, tool_timeout, confirm_wait, budget,
                      exec_list, extra_image_paths, turn_cache, cancel_ev=None, say_emit=None):
        out = await original(websocket, conn_key, calls, jarvis, say, tool_timeout, confirm_wait,
                             budget, exec_list, extra_image_paths, turn_cache,
                             cancel_ev=cancel_ev, say_emit=say_emit)
        executed.extend(exec_list[len(executed):])
        return out

    chat._dispatch_tool_batch = wrapped


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--mode", choices=["chat", "jarvis"], required=True)
    ap.add_argument("--character", required=True, help="결과 파일 이름용 라벨(lucia/hiyori)")
    ap.add_argument("--use-lora", action="store_true", help="자비스 모드에서 use_lora=true로 실행")
    args = ap.parse_args()

    _isolate_db()
    import Core.ai.llm_handler as llm_handler
    import Core.ai.memory as memory
    import Core.server.handlers.chat as chat
    llm_handler.init_tokenizer()
    # 발화 간 독립: 히스토리 없음, 로그 기록 없음, 요약 없음
    memory.fetch_chat_context = lambda db, tok, ctx: ([], "")

    async def _no_log(*a, **k):
        return None

    chat.record_log = _no_log
    server_config.LLM.MEMORY_SUMMARY_ENABLE = False
    server_config.LLM.STREAM_CHAT = True

    executed: list = []
    _hook_executed(executed)

    if args.mode == "chat":
        jarvis = None
        pos_prompts, neg_prompts = prompts_web.SEARCH_NEEDED, prompts_web.NO_SEARCH
    else:
        jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1,
                  "confirm_master": False, "use_lora": args.use_lora}
        pos_prompts, neg_prompts = prompts_web.JARVIS_TOOL_NEEDED, prompts_web.JARVIS_NO_TOOL

    pos, neg = [], []
    for text in pos_prompts:
        r = asyncio.run(_run_one(text, jarvis=jarvis, executed=executed))
        if args.mode == "jarvis":
            r["searched"] = r["tool_called"]
        pos.append(r)
        print(f"[+] {text!r:40} → called={r['called']} phrase={r['phrase']} first={r['first_audio']}")
    for text in neg_prompts:
        r = asyncio.run(_run_one(text, jarvis=jarvis, executed=executed))
        if args.mode == "jarvis":
            r["searched"] = r["tool_called"]
        neg.append(r)
        print(f"[-] {text!r:40} → called={r['called']}")

    score = score_chat(pos, neg)
    if args.mode == "jarvis":
        score["passed"] = score["recall"] == 20 and score["false_calls"] <= 1
    md = summarize(score, mode=args.mode, character=args.character)
    RESULTS_DIR.mkdir(parents=True, exist_ok=True)
    stem = f"{datetime.now():%Y%m%d-%H%M}_{args.mode}_{args.character}"
    (RESULTS_DIR / f"{stem}.json").write_text(
        json.dumps({"score": score, "pos": pos, "neg": neg}, ensure_ascii=False, indent=1), encoding="utf-8")
    (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
    print("\n" + md)
    return 0 if score["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
```

`.gitignore`(서버 루트)에 `devtools/eval/results/` 를 추가한다(결과 JSON은 스펙 부록에 표로 옮기고 원본은 커밋하지 않는다).

- [x] **Step 5: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/test_web_autosearch_battery.py -q`
Expected: 4 PASS

Run(문법·import 확인만, 모델 없이): `venv/Scripts/python -c "import devtools.eval.web_autosearch_battery as b; print(b.score_chat([], [])['passed'])"`
Expected: `False`

- [x] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/devtools/eval OpenMascotAI_Server/tests/test_web_autosearch_battery.py OpenMascotAI_Server/.gitignore
git commit -m "test(server): 자율 웹 검색 실측 배터리(devtools/eval) — chat/jarvis 모드, 스펙 §7 합격선"
```

---

### Task 7: 전체 검증·문서 정리

- [x] **Step 1: 전체 테스트**

Run: `venv/Scripts/python -m pytest -q`
Expected: 실패 0. 수집 수를 기록해 둔다(기준선 1316 + 신규).

- [x] **Step 2: 서버 기동 스모크(선택, llama-server 가용 시)** — `AUTOSEARCH` 미설정 상태로 서버를 띄워 기동 로그에 라우터 로드 줄이 없는지, 일반 채팅으로 "오늘 서울 날씨 어때?"를 보내 `tool_running` 전에 `chat_segment`(한마디)가 오는지 확인한다.

- [x] **Step 3: 스펙 상태 갱신** — `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` 머리의 `상태:`를 `1단계(서버) 구현 완료 — 데이터셋 2/2 진행`으로 바꾸고, §1 표의 "데이터셋 system" 행에서 "낡은 주석" 언급을 "정정됨(Task 2)"으로 갱신한다.

- [x] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md
git commit -m "docs(spec): 자율 웹 검색 1단계(서버) 완료 표기"
```

---

## 자기 검토 결과

- 스펙 §2-1(일반 채팅 흐름) → Task 5. §2-2(자비스 WEB 추가) → Task 2. §2-3(AUTOSEARCH) → Task 1·2·3. §2-4(클라 불변) → 변경 없음. §3(한마디) → Task 4·5. §4(프롬프트 3곳 중 서버) → Task 2. §6 표 → Task 1~5. §7 배터리 → Task 6. §9 테스트 목록 → Task 1~6 각 Step 1.
- 이름 일치: `WEB_SEARCH_SYSTEM_ADDENDUM`, `build_web_chat_messages`, `build_web_tools`, `WEB_TOOL_NAMES`, `TOOL_SAY`, `chat_web_tools_enabled`, `_prepare_tool_context(web_only=)`, `_dispatch_tool_batch(say_emit=)`, `_WEB_CHAT_MAX_CALLS`, `_warmup_router` — 정의 Task와 사용 Task가 같은 철자.
- 배터리(Task 6)의 `_hook_executed`는 Task 5에서 확정한 `_dispatch_tool_batch` 시그니처(`cancel_ev=None, say_emit=None`)를 그대로 감싼다 — Task 5 시그니처를 바꾸면 여기도 같이 바꾼다.
