# 캐릭터 컨셉 자동 생성 + 유저 프로필 서버 이관 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 유저 프로필(이름·성별·생일)을 서버 설정으로 이관하고, 캐릭터 특성 입력 → 서버 정지 상태에서 순정(LoRA 없음) llama-server를 임시 기동해 컨셉을 자동 생성하는 기능을 만든다. `{characterName}`/`{userName}` 변수 체계는 완전 폐기한다.

**Architecture:** serverSettings에 user_*·character_profile 컬럼 추가 → 프롬프트 조립이 페이로드 대신 설정을 읽음 → 매니저에 `Core/manager/concept_gen.py`(게이트·임시 기동·1회 생성) + `routes/character.py` 신설 → 웹 UI 캐릭터 탭 개편 → 클라이언트에서 사용자 정보 UI·페이로드 제거.

**Tech Stack:** Python(FastAPI·pytest·sqlite3·requests), llama-server(프리빌드), Vanilla JS 웹 UI, Unity C#(EditMode 테스트·배치 모드).

**스펙:** `docs/superpowers/specs/2026-08-27-character-concept-autogen-design.md`

**검증 명령(서버):** `cd OpenMascotAI_Server && ./venv/Scripts/python.exe -m pytest tests -q`
**리포 루트:** `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI` (모노리포 — 커밋은 루트에서)

---

## 파일 지도

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/runtime/server_config.py` | USER_*·CHARACTER_PROFILE 왕복(_apply/snapshot/DB_TO_APPLY) |
| `OpenMascotAI_Server/Core/db/sql_schema.py` | serverSettings 컬럼 4종 추가 |
| `OpenMascotAI_Server/Core/db/sql_settings.py` | SAVE_COLUMNS·save_command 값 추가 |
| `OpenMascotAI_Server/Core/ai/llm_prompts.py` | 인적 정보 블록 설정 기반 + `.format()` 폐기 + user_info 파라미터 제거 |
| `OpenMascotAI_Server/Core/ai/llm_handler.py` | generate_llm_response user_info 파라미터 제거 |
| `OpenMascotAI_Server/Core/server/handlers/{chat,observe,notification}.py` | user_info 구성·LLM_USER_NAME 갱신 제거 |
| `OpenMascotAI_Server/Core/manager/concept_gen.py` | **신규** — 프롬프트 빌더(순수) + 게이트/락 + 임시 llama-server 실행 |
| `OpenMascotAI_Server/Core/manager/routes/character.py` | **신규** — POST /api/character/generate |
| `OpenMascotAI_Server/Core/manager/routes/__init__.py` | 라우터 등록 |
| `OpenMascotAI_Server/Core/manager/routes/system.py` | /api/server/start에 생성 중 가드 |
| `OpenMascotAI_Server/Ui/web/js/tabs/character.js` | 캐릭터 탭 개편(사용자 정보·특성 입력·생성 버튼) |
| `OpenMascotAI_Client/...` | 사용자 정보 UI·페이로드·설정 필드 제거 (Task 9~12) |

---

### Task 1: server_config — USER_*·CHARACTER_PROFILE 왕복

**Files:**
- Modify: `OpenMascotAI_Server/Core/runtime/server_config.py`
- Test: `OpenMascotAI_Server/tests/runtime/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/runtime/test_server_config.py` 끝에:

```python
def test_user_profile_and_character_profile_roundtrip():
    """유저 프로필 이관(2026-08-27) — USER_*·CHARACTER_PROFILE이 _apply/snapshot을 왕복한다."""
    import Core.runtime.server_config as sc
    data = sc.snapshot()
    data.update({"USER_NAME": "멜리사", "USER_GENDER": "여성", "USER_BIRTH": "1993-06-02",
                 "CHARACTER_PROFILE": {"traits": "다정하고 장난기 많음", "speech": "반말"}})
    sc._apply(data)
    snap = sc.snapshot()
    assert snap["USER_NAME"] == "멜리사"
    assert snap["USER_GENDER"] == "여성"
    assert snap["USER_BIRTH"] == "1993-06-02"
    assert snap["CHARACTER_PROFILE"] == {"traits": "다정하고 장난기 많음", "speech": "반말"}
    assert sc.LLM.LLM_USER_NAME == "멜리사"          # 프롬프트 소비 지점과 동기
    sc._apply(snap)
    assert sc.snapshot() == snap                     # 라운드트립 안정


def test_character_profile_parses_db_json_string():
    """DB에는 JSON 문자열로 저장된다 — 문자열/깨진 JSON/비객체는 {}로 정규화."""
    import Core.runtime.server_config as sc
    base = sc.snapshot()
    base["CHARACTER_PROFILE"] = '{"traits": "츤데레"}'
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {"traits": "츤데레"}
    base["CHARACTER_PROFILE"] = "깨진 json"
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {}
```

- [ ] **Step 2: 실패 확인**

Run: `cd OpenMascotAI_Server && ./venv/Scripts/python.exe -m pytest tests/runtime/test_server_config.py -q -k "user_profile or character_profile"`
Expected: FAIL (KeyError "USER_NAME")

- [ ] **Step 3: 구현** — `server_config.py`:

LLM 클래스(90행 부근, LLM_USER_NAME 아래)에 추가:

```python
    USER_GENDER: str = ""     # 유저 성별 (프롬프트 인적 정보용, 자유 문자열)
    USER_BIRTH: str = ""      # 유저 생년월일 yyyy-MM-dd
    CHARACTER_PROFILE: dict = {}   # 컨셉 생성 재료 (gender/birth/traits/speech/relation/job/likes/dislikes/taboo/first_person)
```

DB_TO_APPLY(195행 부근 "command_search" 줄 근처)에 추가:

```python
    "user_name": "USER_NAME", "user_gender": "USER_GENDER",
    "user_birth": "USER_BIRTH", "character_profile": "CHARACTER_PROFILE",
```

`_apply()`의 CHARACTER 블록(261행 부근) 아래에 추가 — CHARACTER_PROFILE은 GPU_DEVICES와 같은 방식으로 JSON 문자열을 dict로 정규화:

```python
    LLM.LLM_USER_NAME = data.get("USER_NAME", "")
    LLM.USER_GENDER = data.get("USER_GENDER", "")
    LLM.USER_BIRTH = data.get("USER_BIRTH", "")
    profile = data.get("CHARACTER_PROFILE", {})
    if isinstance(profile, str):
        try:
            profile = json.loads(profile) if profile.strip() else {}
        except ValueError:
            profile = {}
    LLM.CHARACTER_PROFILE = profile if isinstance(profile, dict) else {}
```

`snapshot()`(328행 부근 CHARACTER_NAME 근처)에 추가:

```python
        "USER_NAME": LLM.LLM_USER_NAME, "USER_GENDER": LLM.USER_GENDER,
        "USER_BIRTH": LLM.USER_BIRTH,
        "CHARACTER_PROFILE": dict(LLM.CHARACTER_PROFILE),
```

- [ ] **Step 4: 통과 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/runtime/test_server_config.py -q`
Expected: PASS (기존 전수 라운드트립 테스트 포함)

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/runtime/server_config.py OpenMascotAI_Server/tests/runtime/test_server_config.py
git commit -m "feat(server): server_config에 유저 프로필·캐릭터 특성(CHARACTER_PROFILE) 왕복 추가"
```

---

### Task 2: DB — serverSettings 컬럼 + 저장 경로

**Files:**
- Modify: `OpenMascotAI_Server/Core/db/sql_schema.py`, `OpenMascotAI_Server/Core/db/sql_settings.py`
- Test: `OpenMascotAI_Server/tests/db/test_sql_register.py` (드리프트 가드가 자동 강제)

- [ ] **Step 1: 실패하는 테스트** — `test_sql_register.py`의 `test_expected_schema_covers_all_code_columns`의 `required` 집합에 추가:

```python
        # 유저 프로필 이관 + 컨셉 생성 재료 (2026-08-27)
        "user_name", "user_gender", "user_birth", "character_profile",
```

- [ ] **Step 2: 실패 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/db/test_sql_register.py -q`
Expected: FAIL "누락: {...}"

- [ ] **Step 3: 구현**

`sql_schema.py` serverSettings columns의 `"command_search"` 줄 아래에:

```python
            # 유저 프로필 이관 + 컨셉 생성 재료 (2026-08-27) — 기존 값은 재입력 정책
            "user_name": "TEXT DEFAULT ''",
            "user_gender": "TEXT DEFAULT ''",
            "user_birth": "TEXT DEFAULT ''",
            "character_profile": "TEXT DEFAULT '{}'",
```

`sql_settings.py` SAVE_COLUMNS의 `"command_search",` 뒤에:

```python
    "user_name", "user_gender", "user_birth", "character_profile",
```

`save_command()` values 튜플의 `server_config.LLM.LLM_RAG_SEARCH_FORMAT,` 바로 뒤(순서가 SAVE_COLUMNS와 1:1)에:

```python
            server_config.LLM.LLM_USER_NAME,
            server_config.LLM.USER_GENDER,
            server_config.LLM.USER_BIRTH,
            json.dumps(server_config.LLM.CHARACTER_PROFILE or {}, ensure_ascii=False),
```

- [ ] **Step 4: 통과 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/db tests/runtime -q`
Expected: PASS (SAVE_COLUMNS↔DB_TO_APPLY 드리프트 가드 포함)

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/db/sql_schema.py OpenMascotAI_Server/Core/db/sql_settings.py OpenMascotAI_Server/tests/db/test_sql_register.py
git commit -m "feat(server): serverSettings에 user_*·character_profile 컬럼·저장 경로 추가"
```

> 구현 노트(2026-08-27): 삽입 위치는 지시(command_search 뒤)와 달리 파일 관례에 따라
> 세 목록 모두 꼬리(tts_ref_audio 뒤)에 배치했다. 위치 전치 방지용 raw SELECT
> 라운드트립 테스트(test_save_command_persists_user_profile_columns)를 리뷰 반영으로 추가.

---

### Task 3: 프롬프트 — 설정 기반 인적 정보 + 변수 체계 폐기

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_prompts.py`, `OpenMascotAI_Server/Core/ai/llm_handler.py`
- Test: `OpenMascotAI_Server/tests/ai/test_llm_prompts.py`, `tests/ai/test_llm_handler.py`, `tests/ai/test_llm_prompts_jarvis.py`

- [ ] **Step 1: 실패하는 테스트** — `tests/ai/test_llm_prompts.py`에 추가:

```python
def test_concept_is_used_verbatim_no_format(monkeypatch):
    """변수 체계 폐기(2026-08-27) — 컨셉은 치환 없이 그대로 쓰이고 {중괄호}도 안전하다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "당신은 루시아입니다. {이런 중괄호}도 문제없다.")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "USER_GENDER", "여성")
    monkeypatch.setattr(server_config.LLM, "USER_BIRTH", "1993-06-02")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    system = msgs[0]["content"]
    assert "당신은 루시아입니다. {이런 중괄호}도 문제없다." in system
    assert "멜리사" in system and "여성" in system and "1993-06-02" in system


def test_user_info_block_omitted_when_name_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "컨셉")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(llm_prompts.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    msgs = llm_prompts._build_chat_messages("안녕", [], "")
    assert "인적 정보" not in msgs[0]["content"]
```

- [ ] **Step 2: 실패 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts.py -q`
Expected: FAIL (`_build_chat_messages`가 user_info 인자를 요구하거나 format 치환)

- [ ] **Step 3: 구현** — `llm_prompts.py`:

새 헬퍼(파일 상단 `_build_chat_messages` 위):

```python
def _user_info_block() -> str:
    """설정 기반 인적 정보 블록 — 이름이 비면 통째로 생략(유저 프로필 이관 2026-08-27)."""
    name = str(server_config.LLM.LLM_USER_NAME or "").strip()
    if not name:
        return ""
    lines = [f"- **성함(혹은 닉네임):** {name}"]
    gender = str(getattr(server_config.LLM, "USER_GENDER", "") or "").strip()
    if gender:
        lines.append(f"- **성별:** {gender}")
    birth = str(getattr(server_config.LLM, "USER_BIRTH", "") or "").strip()
    if birth:
        lines.append(f"- **생년월일:** {birth}")
    body = "\n    ".join(lines)
    return f"""
    ### [대화 하고있는 상대방 {name}님에 대한 인적 정보]
    {body}
    \n\n"""
```

변경 사항:
1. `_build_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, ...)`
   → **user_info 파라미터 삭제**. 본문의 `user_info_str = ...` if 블록(50~61행)을
   `user_info_str = _user_info_block()`으로 교체.
2. 64행 `base_system_content = server_config.LLM.LLM_CHAT_FORMAT.format(...)`
   → `base_system_content = server_config.LLM.LLM_CHAT_FORMAT` (치환 폐기).
3. 93행 `rag_instruction = server_config.LLM.LLM_RAG_SEARCH_FORMAT.format(...)`
   → `rag_instruction = server_config.LLM.LLM_RAG_SEARCH_FORMAT`.
4. `_build_observe_messages`의 persona(145행) — `.format(...)` 제거, 151행의
   `{server_config.LLM.LLM_USER_NAME}` f-string은
   `{server_config.LLM.LLM_USER_NAME or '사용자'}`로 (빈 이름 안전).
5. `_build_notification_messages(user_input, emotion, user_info=None)` → user_info 삭제,
   블록을 `_user_info_block()`으로, 192행 `.format(...)` 제거.
6. `build_jarvis_chat_messages`의 `user_info` 파라미터도 같은 방식으로 삭제
   (내부에서 `_build_chat_messages` 또는 인적 블록을 쓰는 부분을 실코드 확인 후 동일 치환).

`llm_handler.py`:
- `generate_llm_response(..., user_info: dict = None, ...)` → **user_info 파라미터 삭제**,
  내부에서 `_build_chat_messages(user_input, recent_conversation, emotion, has_image=..., summary=...)` 등
  호출부에서 user_info 인자 제거.

- [ ] **Step 4: 기존 테스트 갱신**

- `tests/ai/test_llm_prompts.py`·`test_llm_handler.py`·`test_llm_prompts_jarvis.py`에서
  `user_info=` 인자를 넘기는 호출 전부에서 해당 인자 삭제
  (예: `test_llm_prompts_jarvis.py:16` `user_info=None` 제거).
- `.format` 치환 결과("멜리사"가 컨셉 치환으로 들어감)를 검증하던 단언이 있으면
  "컨셉 원문 그대로 + 인적 블록에 이름" 검증으로 바꾼다.

Run: `./venv/Scripts/python.exe -m pytest tests/ai -q`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/ai OpenMascotAI_Server/tests/ai
git commit -m "feat(server): 프롬프트 인적 정보를 설정 기반으로 — {characterName}/{userName} 변수 체계 폐기"
```

---

### Task 4: 핸들러 — 페이로드 유저 정보 소비 제거

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py`, `observe.py`, `notification.py`
- Test: `OpenMascotAI_Server/tests/server/` (기존 스위트가 회귀 가드)

- [ ] **Step 1: 구현**

`chat.py`:
- 42~48행 `user_info = {...}` / `server_config.LLM.LLM_USER_NAME = user_info["name"]` 삭제.
- 80행 `user_info=user_info,` 삭제. 56행 `_run_jarvis_chat(..., user_info, ...)` 인자와
  426행 시그니처·471행 `user_info=user_info,`도 삭제.

`observe.py` 30행 부근 `server_config.LLM.LLM_USER_NAME = user_name` 및 payload에서
user_name을 꺼내는 줄 삭제. `notification.py` 26행 동일.

구버전 클라이언트가 보내는 `user_name` 등은 `data.get()`을 안 하므로 자연 무시된다.

- [ ] **Step 2: 서버 전체 테스트**

Run: `./venv/Scripts/python.exe -m pytest tests -q`
Expected: 전부 PASS (user_info 인자를 쓰는 테스트는 Task 3에서 이미 정리됨 —
실패가 남으면 해당 테스트에서 user_name 페이로드 검증만 제거)

- [ ] **Step 3: Commit**

```bash
git add OpenMascotAI_Server/Core/server OpenMascotAI_Server/tests
git commit -m "feat(server): chat/observe/notification의 페이로드 유저 정보 소비 제거"
```

---

### Task 5: concept_gen — 프롬프트 빌더(순수) + 게이트

**Files:**
- Create: `OpenMascotAI_Server/Core/manager/concept_gen.py`
- Test: `OpenMascotAI_Server/tests/manager/test_concept_gen.py` (신규)

- [ ] **Step 1: 실패하는 테스트** — `tests/manager/test_concept_gen.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_concept_gen.py
# 캐릭터 컨셉 자동 생성 — 프롬프트 빌더(순수)·게이트 테스트. llama-server는 띄우지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

import pytest

from Core.manager import concept_gen


def test_build_messages_includes_only_filled_fields():
    msgs = concept_gen.build_messages(
        "루시아", "멜리사",
        {"traits": "다정함", "speech": "반말", "job": "", "likes": None})
    assert msgs[0]["role"] == "system"
    user = msgs[1]["content"]
    assert "캐릭터 이름: 루시아" in user
    assert "사용자 이름: 멜리사" in user
    assert "성격·특성: 다정함" in user
    assert "말투: 반말" in user
    assert "직업" not in user            # 빈 값 생략
    assert "좋아하는 것" not in user     # None 생략


def test_build_messages_forbids_placeholders_in_instruction():
    msgs = concept_gen.build_messages("루시아", "", {})
    assert "변수" in msgs[0]["content"] or "플레이스홀더" in msgs[0]["content"]
    assert "사용자 이름" not in msgs[1]["content"]   # 유저 이름 비면 생략


class _Proc:
    def __init__(self, alive): self.alive = alive


class _Sup:
    def __init__(self, alive): self.procs = {"main": _Proc(alive), "llm": _Proc(False)}


def test_generate_rejects_while_server_running():
    with pytest.raises(concept_gen.ConceptGenBusy):
        asyncio.run(concept_gen.generate({}, _Sup(alive=True), bus=None))


def test_generate_rejects_when_model_unset(monkeypatch):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", "")
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "")
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus=None))
```

- [ ] **Step 2: 실패 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/manager/test_concept_gen.py -q`
Expected: FAIL (ModuleNotFoundError)

- [ ] **Step 3: 구현** — `Core/manager/concept_gen.py` (실행부는 Task 6에서 채운다):

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/concept_gen.py
# 캐릭터 컨셉 자동 생성 — 서버(Supervisor) 정지 상태에서만 순정(LoRA 없음)
# llama-server를 임시 기동해 1회 생성하고 종료한다. 진행 상태는 이벤트 버스
# type="concept_gen" {stage}로 흐른다. (스펙 2026-08-27)
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.concept_gen")


class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — 사용자에게 그대로 보여줄 메시지."""


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음(서버 구동 중 / 이미 생성 중)."""


# 입력 필드 → 한국어 라벨. 순서 = 프롬프트에 나열되는 순서.
FIELD_LABELS = (
    ("gender", "성별"), ("birth", "생년월일"), ("traits", "성격·특성"),
    ("speech", "말투"), ("relation", "사용자와의 관계·호칭"), ("job", "직업·배경"),
    ("likes", "좋아하는 것"), ("dislikes", "싫어하는 것"), ("taboo", "금지사항"),
    ("first_person", "1인칭"),
)

_SYSTEM_PROMPT = (
    "당신은 캐릭터 페르소나 작가입니다. 아래 정보로 데스크톱 마스코트 AI의 "
    "시스템 프롬프트(캐릭터 컨셉)를 한국어로 작성하십시오.\n"
    "- 캐릭터 이름과 사용자 이름은 주어진 실명 그대로 쓰고, {characterName} 같은 "
    "변수·플레이스홀더는 절대 쓰지 마십시오.\n"
    "- 캐릭터에게 지시하는 2인칭 서술('당신은 …입니다')로 쓰십시오.\n"
    "- 성격·말투·관계·금지사항이 실제 대화에서 드러나도록 구체적으로 쓰되, 700자 이내로 쓰십시오.\n"
    "- 컨셉 본문만 출력하고 제목·머리말·설명을 붙이지 마십시오."
)

GEN_TEMPERATURE = 0.7
GEN_MAX_TOKENS = 1024
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
COMPLETE_TIMEOUT_S = 180  # 생성 자체의 상한

_lock = asyncio.Lock()


def is_running() -> bool:
    """생성 진행 중 여부 — /api/server/start 가드가 소비한다."""
    return _lock.locked()


def build_messages(character_name: str, user_name: str, profile: dict) -> list:
    """생성용 채팅 메시지(순수). 빈 필드는 생략한다."""
    lines = [f"캐릭터 이름: {str(character_name or '').strip() or '(미정)'}"]
    user_name = str(user_name or "").strip()
    if user_name:
        lines.append(f"사용자 이름: {user_name}")
    profile = profile if isinstance(profile, dict) else {}
    for key, label in FIELD_LABELS:
        value = str(profile.get(key) or "").strip()
        if value:
            lines.append(f"{label}: {value}")
    return [{"role": "system", "content": _SYSTEM_PROMPT},
            {"role": "user", "content": "\n".join(lines)}]


def _publish(bus, stage: str, detail: str = ""):
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, "detail": detail})


async def generate(fields: dict, supervisor, bus) -> str:
    """게이트 검사 후 임시 llama-server로 컨셉 1회 생성. 결과 텍스트를 돌려준다."""
    if any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요")
    if _lock.locked():
        raise ConceptGenBusy("이미 컨셉 생성이 진행 중입니다")
    async with _lock:
        model_dir = str(server_config.LLM.LOCATION or "").strip()
        model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
        if not model_dir or not model_file:
            raise ConceptGenError("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요")
        fields = fields if isinstance(fields, dict) else {}
        messages = build_messages(
            fields.get("character_name", server_config.LLM.LLM_CHARACTER_NAME),
            fields.get("user_name", server_config.LLM.LLM_USER_NAME),
            fields.get("profile", server_config.LLM.CHARACTER_PROFILE),
        )
        return await _run_generation(messages, bus)
```

`_run_generation`은 이 시점에는 자리만 둔다(Task 6에서 구현):

```python
async def _run_generation(messages: list, bus) -> str:
    raise ConceptGenError("생성 실행부 미구현")   # Task 6에서 교체
```

- [ ] **Step 4: 통과 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/manager/test_concept_gen.py -q`
Expected: PASS 4건

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/tests/manager/test_concept_gen.py
git commit -m "feat(server): 컨셉 생성 프롬프트 빌더·게이트 (concept_gen 뼈대)"
```

---

### Task 6: concept_gen — 임시 llama-server 실행부

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/concept_gen.py`
- Test: `OpenMascotAI_Server/tests/manager/test_concept_gen.py`

- [ ] **Step 1: 실패하는 테스트 추가** — 실행부를 몽키패치로 검증:

```python
class _Bus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


def test_generate_success_path_spawns_and_cleans_up(monkeypatch, tmp_path):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(sc.LLM, "LLM_CHARACTER_NAME", "루시아")

    killed = {"n": 0}

    class _FakeProc:
        returncode = None
        def terminate(self): killed["n"] += 1
        def kill(self): killed["n"] += 1
        async def wait(self): return 0

    async def fake_spawn(messages, bus):
        return _FakeProc()

    async def fake_wait_ready(proc, bus):
        return None

    def fake_complete(messages):
        return "당신은 루시아입니다."

    monkeypatch.setattr(concept_gen, "_spawn_llama", fake_spawn)
    monkeypatch.setattr(concept_gen, "_wait_ready", fake_wait_ready)
    monkeypatch.setattr(concept_gen, "_request_completion", fake_complete)

    bus = _Bus()
    out = asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert out == "당신은 루시아입니다."
    assert killed["n"] >= 1                              # 임시 프로세스 정리 보장
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[0] == "loading" and "generating" in stages and stages[-1] == "done"


def test_generate_failure_still_cleans_up(monkeypatch, tmp_path):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")

    killed = {"n": 0}

    class _FakeProc:
        returncode = None
        def terminate(self): killed["n"] += 1
        def kill(self): killed["n"] += 1
        async def wait(self): return 0

    async def fake_spawn(messages, bus): return _FakeProc()
    async def fake_wait_ready(proc, bus):
        raise concept_gen.ConceptGenError("로드 실패")

    monkeypatch.setattr(concept_gen, "_spawn_llama", fake_spawn)
    monkeypatch.setattr(concept_gen, "_wait_ready", fake_wait_ready)

    bus = _Bus()
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert killed["n"] >= 1
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[-1] == "error"
```

- [ ] **Step 2: 실패 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/manager/test_concept_gen.py -q`
Expected: 신규 2건 FAIL (`_spawn_llama` 없음)

- [ ] **Step 3: 구현** — `concept_gen.py`의 자리 함수를 실제 구현으로 교체:

```python
async def _run_generation(messages: list, bus) -> str:
    """임시 llama-server 기동 → 준비 대기 → 1회 completion → 무조건 종료."""
    _publish(bus, "loading", "모델 로드 중")
    proc = await _spawn_llama(messages, bus)
    try:
        await _wait_ready(proc, bus)
        _publish(bus, "generating", "컨셉 생성 중")
        text = await asyncio.wait_for(
            asyncio.to_thread(_request_completion, messages), COMPLETE_TIMEOUT_S)
        _publish(bus, "done", "")
        return text
    except asyncio.TimeoutError:
        _publish(bus, "error", "생성 시간 초과")
        raise ConceptGenError(f"생성이 {COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")
    except ConceptGenError as e:
        _publish(bus, "error", str(e))
        raise
    finally:
        try:
            proc.terminate()
        except ProcessLookupError:
            pass
        try:
            await asyncio.wait_for(proc.wait(), 10)
        except (asyncio.TimeoutError, ProcessLookupError):
            try:
                proc.kill()
            except ProcessLookupError:
                pass


async def _spawn_llama(messages: list, bus):
    """LoRA 없는 최소 구성으로 llama-server 서브프로세스를 띄운다."""
    # 무거운 의존은 지연 import — 관리 서버 기동 경로에 얹지 않는다.
    from Core.LlamaCpp.binaries import resolve_server_binary
    from Core.LlamaCpp.server_args import build_server_args, resolve_model_files
    from Core.runtime.process_utils import force_free_port, is_port_free

    workdir = os.getcwd()
    try:
        server_bin = await asyncio.to_thread(
            resolve_server_binary, os.path.join(workdir, "Lib", "LlamaCpp"))
    except Exception as e:
        raise ConceptGenError(f"llama-server 바이너리 준비 실패 — {e}")

    try:
        # stock_mode=True 강제: 컨셉 생성은 항상 순정(LoRA 제외)으로 (스펙 §2)
        mmproj_path, _lora, _mtp = resolve_model_files(
            server_config.LLM.LOCATION,
            getattr(server_config.LLM, "MMPROJ_PATH", ""), "", True, "")
    except ValueError as e:
        raise ConceptGenError(f"모델 파일 검증 실패 — {e}")

    host = server_config.PORTS.LLAMA_HOST
    port = int(server_config.PORTS.LLAMA_PORT)
    if not is_port_free(host, port) and not force_free_port(port, retries=3):
        raise ConceptGenError(f"LLM 포트 {port}를 확보할 수 없습니다")

    args = build_server_args(
        model_path=f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}",
        mmproj_path=mmproj_path, host=host, port=port,
        n_ctx=4096, n_gpu_layers=int(getattr(server_config.LLM, "GPU_LAYERS", -1)),
        split_mode="layer",
        n_threads=int(server_config.LLM.CPU_THREADS) if str(server_config.LLM.CPU_THREADS).isdigit() else 1,
        cache_type="f16",
        gen_params={"temperature": GEN_TEMPERATURE, "top_k": 40, "top_p": 0.9,
                    "min_p": 0.05, "repetition_penalty": 1.05,
                    "presence_penalty": 0, "frequency_penalty": 0},
        tensor_split="", lora_filename="", mtp_enabled=False, mtp_path="",
        swa_full=False, api_key="")

    env = dict(os.environ)
    if server_config.LLM.GPU_INDEX:
        env["GGML_VK_VISIBLE_DEVICES"] = str(server_config.LLM.GPU_INDEX)
    for key, value in server_bin.env.items():
        prev = env.get(key, "")
        env[key] = value + (os.pathsep + prev if prev else "")

    logger.info(f"컨셉 생성용 llama-server 임시 기동: {server_bin.exe_path}")
    try:
        return await asyncio.create_subprocess_exec(
            server_bin.exe_path, *args, cwd=server_bin.bin_dir, env=env,
            stdout=asyncio.subprocess.DEVNULL, stderr=asyncio.subprocess.DEVNULL)
    except OSError as e:
        raise ConceptGenError(f"llama-server 기동 실패 — {e}")


async def _wait_ready(proc, bus):
    """/health 200까지 폴링. 프로세스가 먼저 죽거나 시간 초과면 실패."""
    import requests
    url = (f"http://{server_config.PORTS.LLAMA_HOST}:"
           f"{server_config.PORTS.LLAMA_PORT}/health")
    deadline = asyncio.get_event_loop().time() + LOAD_TIMEOUT_S
    while asyncio.get_event_loop().time() < deadline:
        if proc.returncode is not None:
            raise ConceptGenError("llama-server가 로드 중 종료됐습니다 — 모델·VRAM을 확인하세요")
        ok = await asyncio.to_thread(_health_ok, requests, url)
        if ok:
            return
        await asyncio.sleep(1.0)
    raise ConceptGenError(f"모델 로드가 {LOAD_TIMEOUT_S}초 안에 끝나지 않았습니다")


def _health_ok(requests, url) -> bool:
    try:
        return requests.get(url, timeout=2).status_code == 200
    except requests.RequestException:
        return False


def _request_completion(messages: list) -> str:
    """1회 chat completion — 워커 스레드에서 실행된다."""
    import requests
    url = (f"http://{server_config.PORTS.LLAMA_HOST}:"
           f"{server_config.PORTS.LLAMA_PORT}/v1/chat/completions")
    payload = {"messages": messages, "stream": False,
               "max_tokens": GEN_MAX_TOKENS, "temperature": GEN_TEMPERATURE,
               "chat_template_kwargs": {"enable_thinking": False}}
    try:
        res = requests.post(url, json=payload, timeout=COMPLETE_TIMEOUT_S)
        res.raise_for_status()
        text = (res.json()["choices"][0]["message"].get("content") or "").strip()
    except (requests.RequestException, KeyError, IndexError, ValueError) as e:
        raise ConceptGenError(f"생성 요청 실패 — {e}")
    if not text:
        raise ConceptGenError("모델이 빈 응답을 돌려줬습니다 — 다시 시도해 보세요")
    return text
```

- [ ] **Step 4: 통과 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/manager/test_concept_gen.py -q`
Expected: PASS 6건

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/tests/manager/test_concept_gen.py
git commit -m "feat(server): 컨셉 생성 실행부 — 순정 llama-server 임시 기동·정리 보장"
```

---

### Task 7: 라우트 — /api/character/generate + 시작버튼 가드

**Files:**
- Create: `OpenMascotAI_Server/Core/manager/routes/character.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/__init__.py`, `routes/system.py`
- Test: `OpenMascotAI_Server/tests/manager/test_concept_gen.py`에 라우트 테스트 추가

- [ ] **Step 1: 실패하는 테스트** (FastAPI TestClient — 기존 manager 라우트 테스트의 픽스처 패턴이 있으면 그걸 따른다. 없으면 아래처럼 라우터 단독 검증):

```python
def test_generate_route_maps_errors(monkeypatch):
    from fastapi import FastAPI
    from fastapi.testclient import TestClient
    from types import SimpleNamespace
    from Core.manager.routes import character as character_routes

    async def busy(fields, supervisor, bus):
        raise concept_gen.ConceptGenBusy("서버 구동 중")
    monkeypatch.setattr(character_routes.concept_gen, "generate", busy)

    app = FastAPI()
    ctx = SimpleNamespace(supervisor=_Sup(alive=True), bus=_Bus())
    app.include_router(character_routes.build_router(ctx))
    client = TestClient(app)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 409

    async def ok(fields, supervisor, bus):
        return "당신은 루시아입니다."
    monkeypatch.setattr(character_routes.concept_gen, "generate", ok)
    res = client.post("/api/character/generate", json={"profile": {}})
    assert res.status_code == 200 and res.json() == {"ok": True, "concept": "당신은 루시아입니다."}
```

- [ ] **Step 2: 실패 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/manager/test_concept_gen.py -q`
Expected: FAIL (routes.character 없음)

- [ ] **Step 3: 구현**

`Core/manager/routes/character.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/character.py
# 캐릭터 컨셉 자동 생성 API — 서버 정지 상태 전용, 임시 llama-server 1회 기동.
# ──────────────────────────────────────────────────────────────────────────────
from fastapi import APIRouter, HTTPException

from Core.manager import concept_gen
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.post("/api/character/generate")
    async def character_generate(data: dict):
        """현재 폼 값(캐릭터 이름·유저 이름·profile)으로 컨셉을 생성해 돌려준다.

        요청 본문: {"character_name": str, "user_name": str, "profile": {...}}
        저장은 하지 않는다 — 결과는 UI가 컨셉 칸에 채우고 사용자가 검토 후 저장한다.
        """
        try:
            text = await concept_gen.generate(data or {}, ctx.supervisor, ctx.bus)
        except concept_gen.ConceptGenBusy as e:
            raise HTTPException(409, str(e))
        except concept_gen.ConceptGenError as e:
            raise HTTPException(400, str(e))
        return {"ok": True, "concept": text}

    return router
```

`routes/__init__.py`:

```python
from Core.manager.routes import character, config, db, downloads, system, update

ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router, character.build_router)
```

`routes/system.py`의 `/api/server/start` 핸들러 첫 줄에 가드 (파일 상단에
`from Core.manager import concept_gen` 추가, HTTPException import 확인):

```python
    @router.post("/api/server/start")
    async def server_start():
        if concept_gen.is_running():
            raise HTTPException(409, "컨셉 생성이 진행 중입니다 — 끝난 뒤 서버를 시작하세요")
        ctx.fire(supervisor.start(), "서버 시작")
        return {"ok": True}
```

- [ ] **Step 4: 서버 전체 테스트**

Run: `./venv/Scripts/python.exe -m pytest tests -q`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add OpenMascotAI_Server/Core/manager/routes OpenMascotAI_Server/tests/manager/test_concept_gen.py
git commit -m "feat(server): POST /api/character/generate + 서버 시작버튼 생성 중 가드"
```

---

### Task 8: 웹 UI — 캐릭터 탭 개편

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js`
- Test: `./venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py -q` + 수동

- [ ] **Step 1: character.js 전면 교체**

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/character.js
// 캐릭터 탭 — 사용자 정보(서버 이관) + 캐릭터 특성 입력 + 컨셉 자동 생성.
//   · 생성은 서버(Supervisor) 정지 상태에서만 — 버튼 활성은 WS status로 따라간다
//   · 생성 결과는 컨셉 textarea에 채우기만 한다(저장은 상단 '적용' 버튼)
//   · {characterName}/{userName} 변수 체계는 폐기 — 실명이 그대로 들어간다
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";

// 사용자 정보(설정 키 1:1)
const USER_FIELDS = [
  { key: "USER_NAME", id: "user-name", label: "사용자 이름", type: "text" },
  { key: "USER_GENDER", id: "user-gender", label: "사용자 성별", type: "select",
    options: ["", "남성", "여성"] },
  { key: "USER_BIRTH", id: "user-birth", label: "사용자 생년월일", type: "date" },
];

// 캐릭터 특성(CHARACTER_PROFILE JSON 키 1:1 — 서버 concept_gen.FIELD_LABELS와 동일 순서)
const PROFILE_FIELDS = [
  { key: "gender", label: "성별", type: "text" },
  { key: "birth", label: "생년월일", type: "date" },
  { key: "traits", label: "성격·특성", type: "textarea" },
  { key: "speech", label: "말투", type: "text" },
  { key: "relation", label: "사용자와의 관계·호칭", type: "text" },
  { key: "job", label: "직업·배경", type: "text" },
  { key: "likes", label: "좋아하는 것", type: "text" },
  { key: "dislikes", label: "싫어하는 것", type: "text" },
  { key: "taboo", label: "금지사항", type: "text" },
  { key: "first_person", label: "1인칭", type: "text" },
];

let serverRunning = false;   // WS status.running — 생성 버튼 게이트 표시용

function inputHtml(f, idPrefix) {
  const id = `${idPrefix}${f.id || f.key}`;
  if (f.type === "select")
    return `<select id="${id}">` +
      f.options.map((o) => `<option value="${o}">${o || "선택 안 함"}</option>`).join("") +
      `</select>`;
  if (f.type === "textarea") return `<textarea id="${id}" class="grow" rows="4"></textarea>`;
  return `<input type="${f.type}" id="${id}" class="grow">`;
}

function rowHtml(f, idPrefix) {
  return `<div class="row"><span style="min-width:160px">${f.label}</span>${inputHtml(f, idPrefix)}</div>`;
}

export function init(_state) {
  document.getElementById("tab-character").innerHTML = `
    <div class="card">
      <div class="row"><h3>사용자 정보</h3>
        <span class="spacer"></span>
        <span class="muted">클라이언트에서 이관됨 — 여기서 입력합니다</span></div>
      ${USER_FIELDS.map((f) => rowHtml(f, "ch-")).join("")}
    </div>
    <div class="card">
      <div class="row"><h3>캐릭터 이름</h3></div>
      <div class="row">
        <input type="text" id="ch-name" class="grow"
               placeholder="원하시는 캐릭터의 이름을 입력 해 주세요">
      </div>
    </div>
    <div class="card">
      <div class="row"><h3>캐릭터 정보</h3>
        <span class="spacer"></span>
        <span class="muted">빈 칸은 생성에서 생략됩니다</span></div>
      ${PROFILE_FIELDS.map((f) => rowHtml(f, "cp-")).join("")}
      <div class="row">
        <button id="ch-generate">컨셉 생성</button>
        <span id="ch-generate-status" class="muted"></span>
      </div>
    </div>
    <div class="card">
      <div class="row"><h3>캐릭터 컨셉</h3>
        <span class="spacer"></span>
        <span class="muted">생성 결과를 검토·수정한 뒤 상단 '적용'으로 저장하세요</span></div>
      <div class="row"><textarea id="ch-concept" class="grow" rows="10"></textarea></div>
    </div>
    <div class="card">
      <div class="row"><h3>검색 지시어</h3></div>
      <div class="row"><textarea id="ch-search" class="grow" rows="6"></textarea></div>
    </div>`;

  const btn = document.getElementById("ch-generate");
  const status = document.getElementById("ch-generate-status");

  const refreshGate = () => {
    btn.disabled = serverRunning;
    if (serverRunning) status.textContent = "서버 구동 중에는 생성할 수 없습니다 — 서버 정지 후 사용";
    else if (!btn.dataset.busy) status.textContent = "";
  };
  on("status", (payload) => { serverRunning = !!payload.running; refreshGate(); });

  const STAGE_TEXT = { loading: "모델 로드 중…(수십 초 걸릴 수 있습니다)",
                       generating: "컨셉 생성 중…", done: "완료", error: "실패" };
  on("concept_gen", (p) => {
    status.textContent = `${STAGE_TEXT[p.stage] || p.stage}${p.detail ? ` — ${p.detail}` : ""}`;
  });

  btn.addEventListener("click", async () => {
    btn.disabled = true; btn.dataset.busy = "1";
    status.textContent = "요청 중…";
    try {
      const res = await api.post("/api/character/generate", {
        character_name: document.getElementById("ch-name").value,
        user_name: document.getElementById("ch-user-name").value,
        profile: collectProfile(),
      });
      document.getElementById("ch-concept").value = res.concept;
      status.textContent = "완료 — 내용을 확인하고 '적용'으로 저장하세요";
    } catch (err) {
      status.textContent = `실패: ${err.message}`;
    } finally {
      delete btn.dataset.busy;
      btn.disabled = serverRunning;
    }
  });
  refreshGate();
}

function collectProfile() {
  const out = {};
  for (const f of PROFILE_FIELDS) out[f.key] = document.getElementById(`cp-${f.key}`).value;
  return out;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
export function applyConfig(data) {
  if (!data) return;
  const setVal = (id, v) => { if (v !== undefined && v !== null) document.getElementById(id).value = String(v); };
  setVal("ch-name", data.CHARACTER_NAME);
  setVal("ch-concept", data.CHARACTER_CONCEPT);
  setVal("ch-search", data.COMMAND_SEARCH);
  for (const f of USER_FIELDS) setVal(`ch-${f.id}`, data[f.key]);
  const profile = data.CHARACTER_PROFILE;
  if (profile && typeof profile === "object")
    for (const f of PROFILE_FIELDS) setVal(`cp-${f.key}`, profile[f.key] ?? "");
}

export function collectConfig() {
  const out = {
    CHARACTER_NAME: document.getElementById("ch-name").value,
    CHARACTER_CONCEPT: document.getElementById("ch-concept").value,
    COMMAND_SEARCH: document.getElementById("ch-search").value,
    CHARACTER_PROFILE: collectProfile(),
  };
  for (const f of USER_FIELDS) out[f.key] = document.getElementById(`ch-${f.id}`).value;
  return out;
}
```

주의: 기존 DOM id 계약(`ch-name`/`ch-concept`/`ch-search`)을 유지한다 — 다른 코드가 참조하면 깨지지 않게. `VARS_HINT`는 폐기.

- [ ] **Step 2: 정적 테스트 + 수동 확인**

Run: `./venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py tests -q`
Expected: PASS. 이어서 관리 서버를 띄워 캐릭터 탭 렌더·저장 왕복(적용 → 새로고침 → 값 유지)을 수동 확인.

- [ ] **Step 3: Commit**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/character.js
git commit -m "feat(server): 웹 UI 캐릭터 탭 개편 — 사용자 정보·특성 입력·컨셉 생성 버튼"
```

---

### Task 9: 클라이언트 — 페이로드·전송 제거

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs:373-378`,
  `Server/ServerClient.Observe.cs:69-72,159-162`, `Server/ServerStatus.cs`

- [ ] **Step 1: 구현**

`ServerClient.cs`의 ChatPayload 생성부(375행 부근)에서 세 줄 삭제:

```csharp
                    user_birth_date = S.Current.profile.birthDate,
                    user_gender = S.Current.profile.gender == 0 ? "Man" : "Woman",
                    user_name = S.Current.profile.userName,
```

`ServerClient.Observe.cs` 71행·161행의 `user_name = S.Current.profile.userName` 줄 삭제(앞 항목 뒤 쉼표 정리).

`ServerStatus.cs`:
- `ChatPayload`에서 `user_birth_date`/`user_gender`/`user_name` 필드(Tooltip 포함) 삭제.
- `ObservePayload.user_name`, `NotificationPayload.user_name` 필드 삭제.

- [ ] **Step 2: Commit** (컴파일 검증은 Task 12에서 일괄)

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server
git commit -m "feat(client): 채팅/관찰/알림 페이로드의 유저 정보 필드 제거 — 서버 설정 이관"
```

---

### Task 10: 클라이언트 — 설정·바인딩·위젯 제거

**Files:**
- Modify: `Settings/AppSettings.cs`, `Settings/LegacyMigration.cs`,
  `GUI/SettingsUi/SettingsBindingInstaller.cs:159-167`, `Server/SaveController.cs:92-94`,
  `GUI/UiRuntimeBootstrap.Tabs.cs`(WireBirthDate), `GUI/UiRuntimeBootstrap.cs`(호출부),
  `Server/SettingController.cs`(BirthDateField 프로퍼티), `GUI/LogController.Rows.cs:119-120`,
  `GUI/UISettingEnums.cs`(UserName=13·UserGender=14 결번)
- Delete: `GUI/BirthDateField.cs`(+.meta), `Layout/BirthDateModel.cs`(+.meta),
  `Assets/Tests/EditMode/Layout/BirthDateModelTests.cs`(+.meta)

- [ ] **Step 1: 구현**

1. `AppSettings.cs` profile에서 `userName`/`birthDate`/`gender` 필드와
   `profile.gender = Mathf.Clamp(...)`(344행) 삭제. profile 클래스에 다른 필드가 남는지
   실코드 확인 — 전부 사라지면 profile 클래스·인스턴스 자체를 삭제하고 참조를 정리한다.
2. `LegacyMigration.cs` 114~116행(userName/birthDate/gender 이관)과 154행 키 목록의
   `"UserBirthDate", "UserGender", "UserName",` 삭제.
   `Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs`에서 해당 단언 삭제.
3. `SettingsBindingInstaller.cs` `── Profile ──` 구획(160~167행) 통째 삭제.
4. `SaveController.cs` 92~94행 BirthDateField 복원 삭제.
5. `UiRuntimeBootstrap.Tabs.cs` `WireBirthDate` 메서드 삭제 +
   `UiRuntimeBootstrap.cs` 330행 부근의 호출(`── 11-5) 생년월일 입력` 구획) 삭제.
6. `SettingController.cs` 138행 부근 `BirthDateField` 프로퍼티 삭제.
7. `LogController.Rows.cs` 119~120행:

```csharp
            string userName = "사용자";   // 유저 프로필 서버 이관(2026-08-27) — 사용자 행은 이름 미표시라 표시 영향 없음
```

8. `UISettingEnums.cs` — `UserName = 13`을 삭제하고 결번 주석, `UserGender = 14`도 동일:

```csharp
            // 13번은 구 사용자 이름 입력 자리 — 유저 프로필 서버 이관으로 결번(inputs[13]은 null).
```
```csharp
            // 14번은 구 사용자 성별 드롭다운 자리 — 유저 프로필 서버 이관으로 결번(dropdowns[14]는 null).
```

9. 파일 삭제(메타 동반):

```bash
cd OpenMascotAI_Client
git rm Assets/Scripts/OpenMascotAI/GUI/BirthDateField.cs Assets/Scripts/OpenMascotAI/GUI/BirthDateField.cs.meta
git rm Assets/Scripts/OpenMascotAI/Layout/BirthDateModel.cs Assets/Scripts/OpenMascotAI/Layout/BirthDateModel.cs.meta
git rm Assets/Tests/EditMode/Layout/BirthDateModelTests.cs Assets/Tests/EditMode/Layout/BirthDateModelTests.cs.meta
```

- [ ] **Step 2: 잔여 참조 검색**

Run: `grep -rn "profile\.\(userName\|gender\|birthDate\)\|BirthDate\|UserGender\|InputEnum.UserName" OpenMascotAI_Client/Assets/Scripts OpenMascotAI_Client/Assets/Tests`
Expected: 결번 주석·CharacterUiBaker(다음 태스크)만 남음

- [ ] **Step 3: Commit**

```bash
git add -A OpenMascotAI_Client/Assets
git commit -m "feat(client): 사용자 정보 설정·바인딩·생년월일 위젯 제거 — 서버 이관"
```

---

### Task 11: 클라이언트 — CharacterUiBaker 템플릿 원천 교체

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs:66-73`

- [ ] **Step 1: 구현**

베이커가 삭제될 '사용자 설정' 카드의 UserGender/UserName 행을 템플릿으로 쓰고 있다.
다른 탭의 동종 행으로 교체한다 (AddDropdownRow/CloneRow가 Normalize를 돌리므로 배치 차이는 무해):

66~73행의

```csharp
            var userCard = CardByHeader("사용자 설정");
            ...
            var dropdownRow = userCard.Find("UserGender") ?? throw new Exception("UserGender 행 없음");
            var inputRow = userCard.Find("UserName") ?? throw new Exception("UserName 행 없음");
```

부분을 다음으로 교체 (`CardByHeader`에서 userCard 줄만 제거, sizeCard/reactionCard 유지):

```csharp
            var sizeCard = CardByHeader("캐릭터 사이즈 설정");
            var reactionCard = CardByHeader("캐릭터 반응 설정");
            // 구 '사용자 설정' 카드는 유저 프로필 서버 이관(2026-08-27)으로 삭제됨 —
            // 드롭다운/입력 행 템플릿은 다른 탭의 동종 행에서 가져온다.
            var dropdownRow = FindDeep(settingPanel, "IconFade") ?? throw new Exception("IconFade 행 없음(드롭다운 템플릿)");
            var inputRow = FindDeep(settingPanel, "ServerIP") ?? throw new Exception("ServerIP 행 없음(입력 템플릿)");
```

파일에 이미 있는 탐색 헬퍼가 없으면 partial 어디든 추가:

```csharp
        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
```

주의(구현 시 실코드 확인): `IconFade` 행이 TMP_Dropdown을, `ServerIP` 행이
TMP_InputField를 실제로 품는지 씬에서 확인하고, 아니면 각각 `Notification` 행·
`ServerPort` 행으로 대체한다. `s_font` 캡처(72행)는 새 dropdownRow 기준으로 그대로 동작.

- [ ] **Step 2: Commit**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs
git commit -m "fix(client): CharacterUiBaker 템플릿을 삭제 예정 '사용자 설정' 카드 밖으로 이전"
```

---

### Task 12: 클라이언트 — 씬 정리(일회성 도구) + 전체 검증

**Files:**
- Create(임시): `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/UserProfileRemovalBaker.cs`
- Modify: `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` (도구가 수정)

- [ ] **Step 1: 일회성 에디터 도구 작성** (FeedbackRemovalBaker와 동일 패턴):

```csharp
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using OpenMascotAI.GUI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>[일회성] 유저 프로필 서버 이관 — 캐릭터 탭의 '사용자 설정' 카드
    /// (UserName·UserGender·BirthYear/Month/Day 행 포함)를 삭제하고
    /// InputHandler.inputs[13]·DropdownManager.dropdowns[14]를 null 결번으로 만든다.
    /// 실행 후 이 파일은 삭제한다.</summary>
    public static class UserProfileRemovalBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";

        [MenuItem("Tools/OpenMascotAI/Remove User Profile UI (one-off)")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // ① '사용자 설정' 카드 삭제 (캐릭터 탭 Content의 CardHeader 텍스트로 특정)
            var content = FindInScene(scene, "GUI/TotalCanvas")
                ?.Find("SettingPanel/ContentArea/Menu/Viewport/Content")
                ?? throw new Exception("캐릭터 탭 Content 없음");
            var userCard = Enumerable.Range(0, content.childCount)
                .Select(i => content.GetChild(i))
                .FirstOrDefault(c => c.name == "Card"
                    && c.Find("CardHeader")?.GetComponent<TMP_Text>()?.text == "사용자 설정");
            if (userCard != null)
            {
                // 생년월일 행이 카드 밖에 있으면 함께 지운다 (실측 후 불필요하면 무해)
                UnityEngine.Object.DestroyImmediate(userCard.gameObject);
                Debug.Log("[UserProfileRemoval] '사용자 설정' 카드 삭제 완료");
            }
            else Debug.Log("[UserProfileRemoval] 카드 이미 없음 — 건너뜀");
            foreach (var name in new[] { "BirthYear", "BirthMonth", "BirthDay", "UserName", "UserGender" })
            {
                var stray = FindDeepInScene(scene, name);
                if (stray != null) { UnityEngine.Object.DestroyImmediate(stray.gameObject); Debug.Log($"[UserProfileRemoval] 잔여 {name} 삭제"); }
            }

            // ② 배열 결번 처리
            NullArraySlot<InputHandler>("inputs", 13);
            NullArraySlot<DropdownManager>("dropdowns", 14);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[UserProfileRemoval] 씬 저장 완료");
        }

        static void NullArraySlot<T>(string field, int index) where T : MonoBehaviour
        {
            var owners = UnityEngine.Object.FindObjectsByType<T>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (owners.Length != 1) throw new Exception($"{typeof(T).Name}가 1개가 아님: {owners.Length}개");
            var so = new SerializedObject(owners[0]);
            var arr = so.FindProperty(field);
            if (arr.arraySize > index)
            {
                arr.GetArrayElementAtIndex(index).objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[UserProfileRemoval] {typeof(T).Name}.{field}[{index}] null 결번");
            }
        }

        static Transform FindInScene(Scene scene, string path)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == path.Split('/')[0])
                    return root.transform.Find(path.Substring(path.IndexOf('/') + 1));
            return null;
        }

        static Transform FindDeepInScene(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }
    }
}
```

- [ ] **Step 2: 배치 실행** (Unity 에디터가 프로젝트를 열고 있으면 실패 — 닫혀 있어야 한다):

```bash
cd OpenMascotAI_Client
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . \
  -executeMethod OpenMascotAI.EditorTools.UserProfileRemovalBaker.Bake -logFile <scratchpad>/userprofile_removal.log
```

Expected: 로그에 "[UserProfileRemoval] … 씬 저장 완료", `error CS` 0건.

- [ ] **Step 3: 도구 삭제 + 씬 잔여 확인**

```bash
rm Assets/Scripts/OpenMascotAI/Editor/UserProfileRemovalBaker.cs Assets/Scripts/OpenMascotAI/Editor/UserProfileRemovalBaker.cs.meta
grep -in "UserGender\|BirthYear\|UserName" Assets/Scenes/MainScene.unity
```

Expected: grep 0건 (또는 무관한 항목만)

- [ ] **Step 4: EditMode 전체 + 배치 빌드**

```bash
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . \
  -runTests -testPlatform EditMode -testResults <scratchpad>/editmode_results.xml -logFile <scratchpad>/editmode.log
```

Expected: 기준선 유지(실패는 기존 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건만).
이어서 `-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <scratchpad>/build`로 빌드 성공 확인.

- [ ] **Step 5: Commit**

```bash
git add -A OpenMascotAI_Client/Assets
git commit -m "feat(client): 사용자 설정 카드 씬 제거 + inputs[13]/dropdowns[14] 결번"
```

---

### Task 13: 마무리 — 서버 전체 검증 + 문서

- [ ] **Step 1: 서버 전체 테스트**

Run: `cd OpenMascotAI_Server && ./venv/Scripts/python.exe -m pytest tests -q`
Expected: 전부 PASS

- [ ] **Step 2: 실측(사용자 협조)** — PlayMode/실기 수동 체크리스트:

1. 관리 UI 캐릭터 탭에서 사용자 정보·캐릭터 정보 입력 → 적용 → 새로고침 후 값 유지
2. 서버 정지 상태에서 [컨셉 생성] → 진행 표시 → 결과가 컨셉 칸에 채워짐 → 적용
3. 서버 구동 중 [컨셉 생성] 버튼 비활성(또는 409 안내), 생성 중 서버 시작 409
4. 서버 시작 → 클라이언트 채팅에서 새 컨셉·유저 이름 반영 확인(인적 정보 블록)
5. 클라이언트 설정창에 사용자 이름/성별/생년월일 UI가 없음을 확인

- [ ] **Step 3: 클라이언트 README 갱신** — `OpenMascotAI_Client/README.md`에서 사용자
  정보 입력 관련 서술이 있으면 서버 웹 UI 안내로 수정.

- [ ] **Step 4: Commit**

```bash
git add -A
git commit -m "docs: 컨셉 자동 생성·유저 프로필 이관 마무리"
```
