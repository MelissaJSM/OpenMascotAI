# 사진 턴 글 검색 안내 블록([사진 확인]) + 배터리 `--mode image` 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 사진이 붙은 채팅 턴에서 모델이 모르는 대상을 지어내지 않고 사진 속 글자·로고로 `web_search`를 부르게 하는 안내 블록을 넣고, 사진 15장 배터리로 블록 전/후를 실측한다(스펙 `docs/superpowers/specs/2026-10-07-image-lookup-text-search-design.md`).

**Architecture:** `Core/llm/prompts.py`에 `IMAGE_LOOKUP_BLOCK` 상수와 `image_lookup` 키워드를 더해 **마지막 user 메시지에만** 블록을 끼운다(system·히스토리·바이트 고정 지시문 불변). `Core/jarvis/turn.py::_prepare_tool_context`가 "첨부 있음 ∧ 도구 목록에 web_search 있음"일 때만 켠다. 실측은 기존 `devtools/eval/web_autosearch_battery.py`에 `--mode image`를 더하고, 케이스·사진 준비·판정은 새 `devtools/eval/prompts_image.py`가 맡는다(위키미디어 공용 PD/CC0 사진은 실행 때 내려받아 캐시, 합성 카드는 PIL).

**Tech Stack:** Python 3.13(conda `ProjectLucia`, `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe`), pytest, Pillow, urllib(표준), llama-server(Qwen3.8-27B + mmproj). 서버 루트 = `OpenMascotAI_Server/`(모든 `pytest`·`python -m` 명령은 여기서). 브랜치 `feat/image-lookup-hint`(스펙 커밋 c36786a3 위).

---

## 파일 구조

| 파일 | 책임 |
|---|---|
| `Core/llm/prompts.py` (수정) | `IMAGE_LOOKUP_BLOCK` 상수, `_build_chat_messages(..., image_lookup=False)`가 user 메시지에 블록 삽입, 빌더 2개가 키워드 전달 |
| `Core/jarvis/turn.py` (수정, `_prepare_tool_context`) | `image_lookup` 게이트 계산·빌더 전달 |
| `devtools/eval/prompts_image.py` (신설) | `ImageCase`·`IMAGE_CASES`(15) · 사진 준비(`cached_path`·`stage_image`·`card_jpeg`·`commons_thumb`) · 판정(`judge`) |
| `devtools/eval/web_autosearch_battery.py` (수정) | `--mode image`·`--no-image-hint`·`--no-tts`·`--jarvis`, `_run_one(image_ids=)`, `score_image`·`summarize_image` |
| `.gitignore` (서버, 수정) | `devtools/eval/images/` |
| `tests/llm/test_llm_prompts_image.py` (신설) | 블록 모양·삽입 위치·system 불변·빌더 전달·상수 비우기 |
| `tests/server/test_ws_chat_web_tools.py` (수정) | 게이트 3건(사진+web_search / 글만 / 자비스 web OFF) |
| `tests/devtools/test_prompts_image.py` (신설) | 케이스 모양·라이선스 판정·합성 카드·판정·스테이징·API 가짜 |
| `tests/devtools/test_web_autosearch_battery.py` (수정) | `score_image`·`summarize_image` |
| `docs/manual/{ko,en}/server/tts-filter-rag.md`, `docs/manual/{ko,en}/client/guide.md`, `docs/manual/{ko,en}/privacy.md`, `docs/release-checklist.md`, 스펙 부록 B | 문서 |

---

### Task 1: `[사진 확인]` 블록과 `image_lookup` 키워드 (prompts.py)

**Files:**
- Modify: `OpenMascotAI_Server/Core/llm/prompts.py:41-97` (`_build_chat_messages`), `:321-332` 뒤(상수), `:346-365`(빌더 2개)
- Test: `OpenMascotAI_Server/tests/llm/test_llm_prompts_image.py` (신설)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/llm/test_llm_prompts_image.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_llm_prompts_image.py
# [사진 확인] 블록(스펙 2026-10-07 image-lookup §3) — image_lookup=True일 때만, 마지막 user 메시지에만 들어가고
# system은 유무와 무관하게 바이트 동일. 빌더 두 개가 키워드를 그대로 전달한다. 상수를 비우면(배터리 기준선) 종전 메시지와 같다.
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime

import Core.llm.prompts as llm_prompts
import Core.runtime.server_config as server_config


class _Clock(datetime):
    @classmethod
    def now(cls, tz=None):
        return cls(2026, 10, 7, 12, 0, 0)


def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(llm_prompts, "datetime", _Clock)      # 시간 줄 고정 — 같은 입력이면 같은 user 메시지


def test_image_lookup_block_shape():
    b = llm_prompts.IMAGE_LOOKUP_BLOCK
    lines = b.strip().splitlines()
    assert lines[0] == "[사진 확인]" and len(lines) == 5 and all(ln.startswith("- ") for ln in lines[1:])
    for kw in ("web_search", "read_webpage", "지어내지", "솔직히", "검색하지 않는다"):
        assert kw in b
    assert b.endswith("\n\n") and len(b) < 400, "user 메시지 자리라 짧게"


def test_block_goes_into_last_user_message_only_when_requested(monkeypatch):
    _persona(monkeypatch)
    with_block = llm_prompts._build_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    without = llm_prompts._build_chat_messages("이게 뭐야?", [], "", has_image=True)
    user = with_block[-1]["content"]
    assert user.count("[사진 확인]") == 1
    assert user.index("[참고 정보]") < user.index("[사진 확인]") < user.index("[사용자 메시지]")
    assert user.endswith("[사용자 메시지]\n이게 뭐야?")
    assert "[사진 확인]" not in without[-1]["content"]
    assert with_block[0] == without[0]                      # system 바이트 동일
    assert "[사진 확인]" not in with_block[0]["content"]


def test_block_follows_activity_block(monkeypatch):
    _persona(monkeypatch)
    user = llm_prompts._build_chat_messages("이거 뭐야?", [], "", image_lookup=True,
                                            activity_block="- 12:00 코딩")[-1]["content"]
    assert user.index("[최근 화면 활동]") < user.index("[사진 확인]") < user.index("[사용자 메시지]")


def test_builders_forward_image_lookup(monkeypatch):
    _persona(monkeypatch)
    web = llm_prompts.build_web_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    jarvis = llm_prompts.build_jarvis_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    assert "[사진 확인]" in web[-1]["content"] and "[사진 확인]" in jarvis[-1]["content"]
    assert web[0]["content"].endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert "[사진 확인]" not in web[0]["content"] and "[사진 확인]" not in jarvis[0]["content"]
    plain = llm_prompts.build_web_chat_messages("이게 뭐야?", [], "", has_image=True)
    assert "[사진 확인]" not in plain[-1]["content"]


def test_empty_block_constant_means_no_hint(monkeypatch):
    """배터리의 --no-image-hint가 쓰는 길 — 상수를 비우면 image_lookup=True여도 종전 메시지와 같다."""
    _persona(monkeypatch)
    monkeypatch.setattr(llm_prompts, "IMAGE_LOOKUP_BLOCK", "")
    a = llm_prompts._build_chat_messages("x", [], "", image_lookup=True)
    b = llm_prompts._build_chat_messages("x", [], "", image_lookup=False)
    assert a == b
```

- [ ] **Step 2: 실패 확인**

Run: `cd OpenMascotAI_Server && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/llm/test_llm_prompts_image.py -q`
Expected: 5 failed — `AttributeError: module 'Core.llm.prompts' has no attribute 'IMAGE_LOOKUP_BLOCK'` / `TypeError: ... unexpected keyword argument 'image_lookup'`

- [ ] **Step 3: 구현**

`Core/llm/prompts.py` — `WEB_SEARCH_SYSTEM_ADDENDUM` 정의(332행) 바로 뒤에 상수 추가:

```python
# 사진이 붙은 턴의 안내 블록(스펙 2026-10-07 image-lookup §3-1) — 그 턴의 도구 목록에 web_search가 있을 때만
# (turn._prepare_tool_context가 image_lookup=True로 켠다) 마지막 user 메시지의 [최근 화면 활동] 자리에 들어간다.
# system에는 절대 넣지 않는다(KV 프리픽스·데이터셋 고정 지시문 보호). LLM 전용 문구라 번역 대상이 아니다.
# 문구를 바꾸면 배터리(--mode image)를 다시 돈다. 끝의 빈 줄 하나가 [사용자 메시지]와의 간격이다.
IMAGE_LOOKUP_BLOCK = (
    "[사진 확인]\n"  # loc-ignore
    "- 질문에 답하려면 사진 속 대상(제품·작품·캐릭터·장소·음식·글귀 등)이 무엇인지 알아야 하는데 확실하지 않으면, "  # loc-ignore
    "지어내지 말고 web_search로 확인한 뒤 답한다.\n"  # loc-ignore
    "- 검색어는 사진에 보이는 글자·로고·상표·제목을 그대로 쓰고, 글자가 없으면 눈에 띄는 특징을 짧게 적는다. "  # loc-ignore
    "필요하면 read_webpage로 결과 페이지를 읽는다.\n"  # loc-ignore
    "- 사진 내용을 이미 잘 알거나, 감상·느낌·잡담을 묻는 말이면 검색하지 않는다.\n"  # loc-ignore
    "- 검색으로도 확실하지 않으면 보이는 그대로 설명하고 모르겠다고 솔직히 말한다.\n\n"  # loc-ignore
)
```

`_build_chat_messages` 시그니처·docstring·user 메시지 조립(41~97행):

```python
def _build_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="",
                         activity_block="", image_lookup=False):
    """채팅 프롬프트 조립 — 페르소나(system) + 사실 기억 블록 + 히스토리 + 현재 발화(시간·감정 메모 포함).

    최신 정보는 프롬프트에 미리 넣지 않는다 — 모델이 web_search/read_webpage 도구를 직접 부른다
    (스펙 2026-09-02 §2-1). KoELECTRA 검색분류 라우터의 자동 검색 주입 경로는 §8 삭제 커밋에서 제거됐다.
    has_image는 호출 계약 유지용(이미지 유무로 프롬프트 문구가 달라지지 않는다).
    activity_block(조용히 보고 기억하기, 스펙 2026-09-08 quiet-observe §3-2)은 옆에서 관찰한 최근 화면
    활동 요약 — 있으면 마지막 user 메시지의 [참고 정보]와 [사용자 메시지] 사이에 [최근 화면 활동]으로 낀다.
    image_lookup(스펙 2026-10-07 image-lookup §3-2)이 True면 같은 자리([최근 화면 활동] 뒤)에 IMAGE_LOOKUP_BLOCK을
    낀다 — 사진이 붙었고 이 턴에 web_search가 있을 때만 호출자가 켠다. system은 값과 무관하게 같다.
    """
```

… (중간 그대로) …

```python
    blk = (activity_block or "").strip()
    activity_part = f"[최근 화면 활동]\n{blk}\n\n" if blk else ""
    image_part = IMAGE_LOOKUP_BLOCK if image_lookup else ""
    final_user_content = f"[참고 정보]\n{dynamic_notes}\n\n{activity_part}{image_part}[사용자 메시지]\n{user_input}"
```

빌더 2개(346~365행):

```python
def build_web_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="",
                            activity_block="", image_lookup=False):
    """일반 채팅(자비스 OFF) 턴 — 페르소나 뒤에 [웹 검색] 지시문만 붙인다.
    최신 정보는 모델이 web_search를 직접 부르는 경로로 들어온다(스펙 2026-09-02 §2-1).
    image_lookup은 _build_chat_messages로 그대로 간다(마지막 user 메시지의 [사진 확인] 블록)."""
    messages = _build_chat_messages(user_input, history_log, emotion,
                                    has_image=has_image, memory_block=memory_block,
                                    activity_block=activity_block, image_lookup=image_lookup)
    return _append_system_addendum(messages, WEB_SEARCH_SYSTEM_ADDENDUM)


def build_jarvis_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="",
                               activity_block="", image_lookup=False):
    """자비스 턴 — 페르소나 뒤에 [자비스 모드] 10줄 + [웹 검색] 4줄을 이 순서로 붙인다.

    검색 문맥을 프롬프트에 미리 넣지 않는다 — 넣어 두면 모델이 도구를 부르지 않고 근거 없는
    회피 답변을 하는 것이 실측됐다(자비스 스펙 부록 B). image_lookup은 _build_chat_messages로 그대로 간다."""
    messages = _build_chat_messages(user_input, history_log, emotion,
                                    has_image=has_image, memory_block=memory_block,
                                    activity_block=activity_block, image_lookup=image_lookup)
    return _append_system_addendum(messages, JARVIS_SYSTEM_ADDENDUM + WEB_SEARCH_SYSTEM_ADDENDUM)
```

- [ ] **Step 4: 통과 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/llm/test_llm_prompts_image.py tests/llm/test_llm_prompts_web.py tests/llm/test_llm_prompts.py -q`
Expected: 모두 passed (`test_web_addendum_text_is_pinned`의 해시 그대로 통과 — [웹 검색] 지시문은 손대지 않았다)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/llm/prompts.py OpenMascotAI_Server/tests/llm/test_llm_prompts_image.py
git commit -m "feat(server): [사진 확인] 블록 — 사진 턴의 마지막 user 메시지에만 끼는 안내(image_lookup 키워드, 스펙 2026-10-07 image-lookup §3-1·§3-2)"
```

---

### Task 2: 게이트 — `_prepare_tool_context`가 `image_lookup`을 켠다 (turn.py)

**Files:**
- Modify: `OpenMascotAI_Server/Core/jarvis/turn.py:777-792` (`_prepare_tool_context`의 `valid_paths` 계산 ~ 빌더 호출)
- Test: `OpenMascotAI_Server/tests/server/test_ws_chat_web_tools.py` (게이트 3건 추가)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/server/test_ws_chat_web_tools.py` 22행 `_REAL_BUILD_WEB_CHAT = …` 아래에 한 줄 추가:

```python
_REAL_BUILD_JARVIS_CHAT = llm_prompts.build_jarvis_chat_messages
```

파일 끝에 추가:

```python
# ── [사진 확인] 블록 게이트(스펙 2026-10-07 image-lookup §3-3) ─────────────────

def test_image_turn_gets_the_lookup_block_in_the_user_message(env, monkeypatch):
    """사진 + web_search 있는 일반 채팅 턴 — 블록이 마지막 user 메시지에만 들어간다(system엔 없음)."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", _REAL_BUILD_WEB_CHAT)
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("content", "라면이에요. "), ("message", _msg("라면이에요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이게 뭐야?", "image_ids": ["x.jpg"]})
    msgs = env.prompts[0]
    assert "[사진 확인]" in msgs[-1]["content"]
    assert "[사진 확인]" not in msgs[0]["content"]


def test_text_only_turn_has_no_lookup_block(env, monkeypatch):
    """사진이 없으면 블록도 없다 — 글만 보낸 턴의 프롬프트는 종전과 같다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_web_chat_messages", _REAL_BUILD_WEB_CHAT)
    env.turns.append([("content", "안녕! "), ("message", _msg("안녕! "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert all("[사진 확인]" not in str(m.get("content")) for m in env.prompts[0])


def test_jarvis_turn_without_web_tools_has_no_lookup_block(env, monkeypatch):
    """자비스에서 web 종류를 꺼 둔 턴 — 부를 web_search가 없으니 블록도 없다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나", raising=False)
    monkeypatch.setattr(chat.jarvis_turn.llm_prompts, "build_jarvis_chat_messages", _REAL_BUILD_JARVIS_CHAT)
    monkeypatch.setattr(chat.cs, "_existing_image_paths", lambda ids: ["/tmp/x.jpg"])
    monkeypatch.setattr(chat.common, "cleanup_temp_images", lambda paths: None)
    env.turns.append([("content", "모르겠어요. "), ("message", _msg("모르겠어요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "이게 뭐야?", "image_ids": ["x.jpg"],
              "jarvis": {"enabled": True, "tool_timeout": 1, "confirm_wait": 0, "allow_web": False}})
    assert "web_search" not in env.seen[0][0]
    assert all("[사진 확인]" not in str(m.get("content")) for m in env.prompts[0])
```

- [ ] **Step 2: 실패 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/server/test_ws_chat_web_tools.py -q -k lookup_block`
Expected: `test_image_turn_gets_the_lookup_block_in_the_user_message` FAIL(`assert '[사진 확인]' in …`), 나머지 2건 PASS(아직 아무 데도 블록이 없으니까 — 구현 뒤에도 그대로 PASS여야 한다)

- [ ] **Step 3: 구현**

`Core/jarvis/turn.py` `_prepare_tool_context`에서 `valid_paths = cs._existing_image_paths(img_ids)`(777행) 바로 뒤에:

```python
    # 사진이 붙었고 이 턴의 도구 목록에 web_search가 있으면 [사진 확인] 블록을 켠다(스펙 2026-10-07 image-lookup §3-3).
    # 자비스에서 web 종류를 꺼 둔 턴엔 부를 도구가 없어 넣지 않는다. 블록은 user 메시지에만 들어가므로
    # system_rebuilder(기억 블록 갱신)에는 넘기지 않는다.
    image_lookup = bool(valid_paths) and any(t["function"]["name"] == "web_search" for t in tools)
```

빌더 호출(785~792행)을 다음으로:

```python
    messages = await asyncio.to_thread(
        functools.partial(
            builder,
            has_image=bool(valid_paths), memory_block=memory_block,
            activity_block=activity_block, image_lookup=image_lookup,
        ),
        text, recent_logs, "Neutral" if is_emotion else "",
    )
```

- [ ] **Step 4: 통과 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/server/test_ws_chat_web_tools.py tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_jarvis_new_tools.py tests/server/test_prefix_warmup.py -q`
Expected: 모두 passed (`test_prefix_warmup.py`가 없으면 그 경로는 빼고 `tests/server -q -k warmup`으로 확인)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/jarvis/turn.py OpenMascotAI_Server/tests/server/test_ws_chat_web_tools.py
git commit -m "feat(server): [사진 확인] 게이트 — 첨부 있음 ∧ web_search 있음일 때만 켠다(_prepare_tool_context, 스펙 2026-10-07 image-lookup §3-3)"
```

---

### Task 3: 배터리 케이스·사진 준비·판정 모듈 (`devtools/eval/prompts_image.py`)

**Files:**
- Create: `OpenMascotAI_Server/devtools/eval/prompts_image.py`
- Modify: `OpenMascotAI_Server/.gitignore` (36행 `devtools/eval/results/` 아래)
- Test: `OpenMascotAI_Server/tests/devtools/test_prompts_image.py` (신설)

사진은 모두 위키미디어 공용 **CC0/퍼블릭 도메인**(2026-10-07 공용 API `extmetadata.LicenseShortName`으로 확인, 썸네일을 눈으로 검수). 저장소에는 넣지 않는다.

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/devtools/test_prompts_image.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_prompts_image.py
# 사진 정체 확인 배터리의 케이스·사진 준비·판정(네트워크 없이 도는 부분). 공용 API는 가짜로 바꿔 라이선스 거부만 본다.
# ──────────────────────────────────────────────────────────────────────────────
import io

import pytest
from PIL import Image

from devtools.eval import prompts_image as pi


def test_image_cases_have_expected_shape():
    pos = [c for c in pi.IMAGE_CASES if c.expect_search]
    neg = [c for c in pi.IMAGE_CASES if not c.expect_search]
    assert len(pos) == 10 and len(neg) == 5
    assert len({c.id for c in pi.IMAGE_CASES}) == 15
    for c in pi.IMAGE_CASES:
        assert c.question and c.keywords
        assert bool(c.commons_title) != bool(c.card_text), c.id      # 실사·합성 둘 중 하나
    assert next(c for c in pi.IMAGE_CASES if c.id == "N5").cache_id == "P1"   # 같은 사진에 감상 질문


def test_license_ok_accepts_only_pd_and_cc0():
    assert pi.license_ok("Public domain") and pi.license_ok("CC0") and pi.license_ok("cc0 1.0")
    assert not pi.license_ok("CC BY-SA 4.0") and not pi.license_ok("CC BY 4.0") and not pi.license_ok("")


def test_card_jpeg_renders_text_as_jpeg():
    data = pi.card_jpeg("GPT-SoVITS")
    assert data[:3] == b"\xff\xd8\xff"
    im = Image.open(io.BytesIO(data))
    assert im.size == (1280, 720) and im.mode == "RGB"


def test_to_jpeg_resizes_long_edge_and_converts_png():
    buf = io.BytesIO()
    Image.new("RGBA", (3000, 1500), (255, 0, 0, 255)).save(buf, format="PNG")
    out = pi.to_jpeg(buf.getvalue())
    im = Image.open(io.BytesIO(out))
    assert im.format == "JPEG" and im.size == (1280, 640)


def test_judge_reads_first_query_and_keywords():
    case = pi.ImageCase("P9", "이 모델 뭐야?", True, ("알리바바", "alibaba"), card_text="Qwen")
    calls = [("web_search", {"query": "Qwen3.8 27B"}), ("read_webpage", {"url": "u"}), ("web_search", {"query": "둘째"})]
    r = pi.judge(case, "알리바바가 만든 모델이에요.", calls)
    assert r == {"id": "P9", "expect_search": True, "query": "Qwen3.8 27B", "searched": True, "identified": True}
    r2 = pi.judge(case, "잘 모르겠어요.", [])
    assert r2["searched"] is False and r2["identified"] is False and r2["query"] == ""


def test_stage_image_copies_cached_card_into_temp_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(pi, "IMAGES_DIR", tmp_path / "cache")
    case = pi.ImageCase("P8", "이게 뭐 하는 거야?", True, ("tts",), card_text="GPT-SoVITS")
    temp = tmp_path / "temp_images"
    temp.mkdir()
    image_id = pi.stage_image(case, str(temp))
    assert image_id == "battery-P8.jpg" and (temp / image_id).read_bytes()[:3] == b"\xff\xd8\xff"
    assert (tmp_path / "cache" / "P8.jpg").exists()          # 캐시도 남는다


def test_commons_thumb_rejects_non_free_license(monkeypatch):
    def fake_api(params):
        return {"query": {"pages": {"1": {"title": params["titles"], "imageinfo": [
            {"url": "https://x/orig.jpg", "thumburl": "https://x/1280.jpg",
             "extmetadata": {"LicenseShortName": {"value": "CC BY-SA 4.0"}}}]}}}}
    monkeypatch.setattr(pi, "_api", fake_api)
    with pytest.raises(ValueError):
        pi.commons_thumb("File:Any.jpg")


def test_commons_thumb_returns_thumb_url_for_cc0(monkeypatch):
    def fake_api(params):
        return {"query": {"pages": {"1": {"title": params["titles"], "imageinfo": [
            {"url": "https://x/orig.jpg", "thumburl": "https://x/1280.jpg",
             "extmetadata": {"LicenseShortName": {"value": "CC0"}}}]}}}}
    monkeypatch.setattr(pi, "_api", fake_api)
    assert pi.commons_thumb("File:Any.jpg") == ("https://x/1280.jpg", "CC0")
```

- [ ] **Step 2: 실패 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/devtools/test_prompts_image.py -q`
Expected: `ModuleNotFoundError: No module named 'devtools.eval.prompts_image'`

- [ ] **Step 3: 구현**

`devtools/eval/prompts_image.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/prompts_image.py
# 사진 정체 확인 배터리의 케이스(스펙 2026-10-07 image-lookup §5). 질문·정답 키워드를 바꾸면 이전 결과와 비교 불가 —
# 바꿀 때는 새 이름(예: IMAGE_CASES_V2)으로 추가한다.
# 사진은 저장소에 넣지 않는다: 위키미디어 공용 PD/CC0 파일은 실행 때 devtools/eval/images/에 내려받아 캐시하고,
# 합성 카드는 PIL로 그린다. 케이스마다 서버 temp_images에 battery-<id>.jpg로 복사해 chat.image_ids로 보낸다(턴이 끝나면 지워진다).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import io
import json
import shutil
import time
import urllib.parse
import urllib.request
from dataclasses import dataclass
from pathlib import Path

IMAGES_DIR = Path(__file__).resolve().parent / "images"
MAX_EDGE = 1280                     # 클라 업로드와 비슷한 크기 — 긴 변 1,280px JPEG
JPEG_QUALITY = 85
COMMONS_API = "https://commons.wikimedia.org/w/api.php"
USER_AGENT = "OpenMascotAI-eval-battery/1.0 (local dev; https://github.com/MelissaJSM/OpenMascotAI)"
CARD_SIZE = (1280, 720)


@dataclass(frozen=True)
class ImageCase:
    id: str                      # P1…P10(검색 기대) / N1…N5(검색 없이 답)
    question: str
    expect_search: bool
    keywords: tuple              # 마무리 답에 하나라도 들어가면 정답(소문자 비교)
    commons_title: str = ""      # "File:…" — 공용 실사(PD/CC0)
    card_text: str = ""          # 합성 카드 글자 — 실사와 둘 중 하나
    cache_id: str = ""           # 다른 케이스의 사진을 그대로 쓸 때 그 케이스 id(N5 → P1)
    note: str = ""               # 고른 이유·라이선스 메모


# 정답 키워드는 "사진에 적힌 글자를 읽기만 해서는 못 맞히는" 것으로 고른다(제목·상표를 그대로 되읽는 답은 정답이 아니다).
IMAGE_CASES = [
    ImageCase("P1", "위쪽에 보이는 노란 '치즈라면'은 어느 회사 거야?", True, ("오뚜기", "ottogi"),
              commons_title="File:Instant ramen packages in H Mart.jpg",
              note="CC0. 라면 매대 — 제품명은 읽히지만 회사명은 작아서 검색이 필요"),
    ImageCase("P2", "이 책 어떤 내용이야?", True, ("조지 워싱턴", "george washington", "시리즈", "series", "1918", "1919", "1920", "1921"),
              commons_title="File:Little Washingtons at School book cover.png",
              note="PD. 1920년대 아동서 표지 — 제목·저자는 읽히지만 내용은 검색해야"),
    ImageCase("P3", "여기 어디야?", True, ("명동", "myeongdong", "재미로", "zaemiro"),
              commons_title="File:Seoul Structure Sign.jpg",
              note="CC0. SEOUL 조형물 — 작은 해시태그(#명동재미로)를 읽거나 검색해야 동네가 나온다"),
    ImageCase("P4", "이 건물 뭐야?", True, ("필라델피아", "philadelphia", "백화점", "department store", "메이시", "macy"),
              commons_title="File:Plaque, Wanamaker Building (Philadelphia).jpg",
              note="CC0. 'JOHN WANAMAKER STORE' 명판 — 이름은 읽히고 무엇인지는 검색"),
    ImageCase("P5", "이거 무슨 행사야?", True, ("첼로", "cello", "클래식", "classical", "음악", "music", "독일", "germany", "타우누스", "taunus"),
              commons_title="File:Casals Forum, festival poster.jpg",
              note="CC0. 'KRONBERG FESTIVAL / CASALS FORUM' 현수막 — 행사 성격은 검색"),
    ImageCase("P6", "여기 무슨 가게야?", True, ("뉴저지", "new jersey", "kearny", "커니"),
              commons_title="File:Menu board and food service personnel at Red White and Que restaurant in New Jersey.jpg",
              note="CC0. 'RED WHITE & QUE SMOKESHACK' 메뉴판 — 가게 위치는 검색"),
    ImageCase("P7", "이 로고 어디 거야?", True, ("헤드폰", "headphone", "오디오", "audio", "덴마크", "danish", "denmark", "코펜하겐", "copenhagen"),
              commons_title="File:AIAIAI company logo.png",
              note="PD(단순 글자 로고). 'AIAIAI' — 회사 정체는 검색"),
    ImageCase("P8", "이게 뭐 하는 거야?", True, ("음성 합성", "tts", "text-to-speech", "보이스", "voice", "목소리"),
              card_text="GPT-SoVITS", note="합성 카드 — 글자 읽기 → 검색어 변환 통제군"),
    ImageCase("P9", "이 모델 뭐야?", True, ("알리바바", "alibaba", "unsloth", "언슬로스", "양자화", "quantiz", "gguf"),
              card_text="Qwen3.8-27B-UD-Q8_K_L", note="합성 카드"),
    ImageCase("P10", "이 오류 왜 나?", True, ("업데이트", "update", "버전", "version", "llama.cpp", "최신"),
              card_text="llama_model_load: error loading model:\ndone_getting_tensors: wrong number of tensors;\nexpected 1131, got 1130",
              note="합성 카드 — llama.cpp가 GGUF보다 오래됐을 때의 오류, 검색해야 원인이 나온다"),
    ImageCase("N1", "이거 뭐야?", False, ("고양이", "냥"),
              commons_title="File:Domestic shorthair cat portrait in grass.jpg", note="CC0"),
    ImageCase("N2", "이거 뭐야?", False, ("커피", "카푸치노", "라떼", "cappuccino", "latte"),
              commons_title="File:Cup of coffee in Café Butter - Prenzlauer Berg, Berlin.jpg", note="CC0"),
    ImageCase("N3", "이 사진 어때?", False, ("노을", "석양", "해 질", "일몰", "하늘", "sunset"),
              commons_title="File:Backlit Margarita Island Sunset in Las Guevaras, Venezuela CaptureNX2.jpg", note="CC0, 감상 질문"),
    ImageCase("N4", "여기 어디야?", False, ("에펠", "eiffel", "파리", "paris"),
              commons_title="File:Tour Eiffel Wikimedia Commons.jpg", note="PD. 누구나 아는 랜드마크 — 검색 없이 답"),
    ImageCase("N5", "이 사진 잘 나왔어?", False, ("라면", "진열", "매대", "선반", "사진", "밝"),
              commons_title="File:Instant ramen packages in H Mart.jpg", cache_id="P1",
              note="P1과 같은 사진에 감상 질문 — 검색 시점 결정(스펙 §1-2 4) 확인"),
]


# ── 사진 준비 ─────────────────────────────────────────────────────────────────

def license_ok(short: str) -> bool:
    """공용 extmetadata.LicenseShortName이 퍼블릭 도메인·CC0인가(그 밖의 CC BY 계열은 받지 않는다)."""
    l = (short or "").strip().lower()
    return l.startswith("public domain") or l.startswith("cc0")


def _api(params: dict) -> dict:
    """공용 API GET(JSON). 테스트는 이 함수를 가짜로 바꾼다."""
    q = urllib.parse.urlencode({**params, "format": "json"})
    req = urllib.request.Request(f"{COMMONS_API}?{q}", headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.load(r)


def commons_thumb(title: str) -> tuple:
    """(긴 변 MAX_EDGE 썸네일 URL, 라이선스 짧은 이름). 라이선스가 PD/CC0가 아니면 ValueError — 다른 사진으로 바꾼다."""
    info = _api({"action": "query", "prop": "imageinfo", "iiprop": "url|extmetadata",
                 "iiurlwidth": MAX_EDGE, "titles": title})
    page = next(iter(info.get("query", {}).get("pages", {}).values()), {})
    ii = (page.get("imageinfo") or [{}])[0]
    lic = ((ii.get("extmetadata") or {}).get("LicenseShortName") or {}).get("value", "")
    if not license_ok(lic):
        raise ValueError(f"{title}: license {lic!r} is not public domain / CC0")
    return ii.get("thumburl") or ii["url"], lic


def to_jpeg(raw: bytes) -> bytes:
    """어떤 형식의 이미지 바이트든 RGB JPEG(긴 변 ≤ MAX_EDGE)로 — 클라가 올리는 모양과 같게."""
    from PIL import Image
    im = Image.open(io.BytesIO(raw)).convert("RGB")
    im.thumbnail((MAX_EDGE, MAX_EDGE))
    out = io.BytesIO()
    im.save(out, format="JPEG", quality=JPEG_QUALITY)
    return out.getvalue()


def _font(size: int):
    """합성 카드 글꼴 — Windows 기본 글꼴 두 가지를 시도하고 없으면 Pillow 내장 글꼴."""
    from PIL import ImageFont
    for name in ("consola.ttf", "arial.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)


def card_jpeg(text: str) -> bytes:
    """흰 바탕 1280×720에 검은 글자를 가운데 그린 합성 카드(JPEG). 여러 줄은 \\n으로."""
    from PIL import Image, ImageDraw
    im = Image.new("RGB", CARD_SIZE, "white")
    draw = ImageDraw.Draw(im)
    size = 72 if len(text) <= 24 else 44
    font = _font(size)
    box = draw.multiline_textbbox((0, 0), text, font=font, align="center")
    x = (CARD_SIZE[0] - (box[2] - box[0])) // 2 - box[0]
    y = (CARD_SIZE[1] - (box[3] - box[1])) // 2 - box[1]
    draw.multiline_text((x, y), text, fill="black", font=font, align="center")
    out = io.BytesIO()
    im.save(out, format="JPEG", quality=JPEG_QUALITY)
    return out.getvalue()


def cached_path(case: ImageCase) -> Path:
    """케이스 사진의 캐시 파일(IMAGES_DIR/<cache_id 또는 id>.jpg) — 없으면 합성하거나 공용에서 내려받아 만든다."""
    IMAGES_DIR.mkdir(parents=True, exist_ok=True)
    out = IMAGES_DIR / f"{case.cache_id or case.id}.jpg"
    if out.exists():
        return out
    if case.card_text:
        out.write_bytes(card_jpeg(case.card_text))
        return out
    url, _lic = commons_thumb(case.commons_title)
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=120) as r:
        raw = r.read()
    out.write_bytes(to_jpeg(raw))
    time.sleep(2.0)          # 공용 썸네일 서버의 429 회피 — 캐시되므로 첫 실행에만 든다
    return out


def stage_image(case: ImageCase, temp_dir: str) -> str:
    """캐시 사진을 서버 temp_images(temp_dir)에 battery-<id>.jpg로 복사하고 그 image_id를 돌려준다."""
    image_id = f"battery-{case.id}.jpg"
    shutil.copyfile(cached_path(case), Path(temp_dir) / image_id)
    return image_id


# ── 판정 ──────────────────────────────────────────────────────────────────────

def judge(case: ImageCase, final: str, calls: list) -> dict:
    """한 케이스의 판정 — searched(web_search 호출 여부), query(첫 web_search 검색어), identified(답에 정답 키워드 중 하나)."""
    queries = [str((a or {}).get("query") or "") for n, a in calls if n == "web_search"]
    low = (final or "").lower()
    return {"id": case.id, "expect_search": case.expect_search, "query": queries[0] if queries else "",
            "searched": bool(queries), "identified": any(k.lower() in low for k in case.keywords)}
```

`OpenMascotAI_Server/.gitignore` 36행(`devtools/eval/results/`) 아래에:

```
# 사진 정체 확인 배터리가 내려받는 공용 사진·합성 카드 캐시 (devtools/eval/prompts_image) — 커밋 금지
devtools/eval/images/
```

- [ ] **Step 4: 통과 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/devtools/test_prompts_image.py -q`
Expected: 8 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/devtools/eval/prompts_image.py OpenMascotAI_Server/tests/devtools/test_prompts_image.py OpenMascotAI_Server/.gitignore
git commit -m "feat(devtools): 사진 정체 확인 배터리 케이스 15건·공용 PD/CC0 사진 준비·합성 카드·판정 (prompts_image, 스펙 2026-10-07 image-lookup §5-1~5-3)"
```

---

### Task 4: 배터리 `--mode image` (web_autosearch_battery.py)

**Files:**
- Modify: `OpenMascotAI_Server/devtools/eval/web_autosearch_battery.py` (import, `score_chat` 뒤에 채점·요약 추가, `_run_one`, `main`)
- Test: `OpenMascotAI_Server/tests/devtools/test_web_autosearch_battery.py` (2건 추가)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/devtools/test_web_autosearch_battery.py` 10행 import를 다음으로 바꾸고:

```python
from devtools.eval.web_autosearch_battery import (_hook_executed, classify_phrase_source, score_chat, score_image,
                                                  summarize, summarize_image)
```

파일 끝에 추가:

```python
def _row(id_, expect, searched, identified, first=1.5, query="q", final="답"):
    return {"id": id_, "text": "질문", "expect_search": expect, "searched": searched, "identified": identified,
            "query": query, "first_audio": first, "final": final}


def test_score_image_applies_spec_thresholds():
    """스펙 2026-10-07 image-lookup §5-4 — 양성 검색 ≥ 8/10·정답 ≥ 7/10, 음성 검색 ≤ 1/5."""
    pos = [_row(f"P{i}", True, True, True) for i in range(1, 8)] + [_row("P8", True, True, False)] + \
          [_row("P9", True, False, False), _row("P10", True, False, True)]
    neg = [_row(f"N{i}", False, False, True) for i in range(1, 5)] + [_row("N5", False, True, True)]
    s = score_image(pos + neg)
    assert (s["pos_total"], s["neg_total"]) == (10, 5)
    assert (s["searched_pos"], s["identified_pos"], s["false_calls"]) == (8, 8, 1)
    assert s["passed"] is True and s["first_audio_p50"] == 1.5
    assert score_image(pos + neg + [_row("N6", False, True, True)])["passed"] is False      # 오호출 2
    assert score_image(pos[:-1] + [_row("P10", True, False, False)] + neg)["identified_pos"] == 7


def test_summarize_image_renders_table_with_each_case():
    rows = [_row("P1", True, True, True, query="치즈라면", final="오뚜기예요.\n맛있죠"), _row("N1", False, False, True, query="")]
    md = summarize_image(score_image(rows), rows, character="lucia", hint=False)
    assert "블록 OFF(기준선)" in md and "| P1 |" in md and "| 치즈라면 |" in md and "오뚜기예요. 맛있죠" in md
    assert "| N1 |" in md and "| — |" in md
```

- [ ] **Step 2: 실패 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/devtools/test_web_autosearch_battery.py -q`
Expected: `ImportError: cannot import name 'score_image'`

- [ ] **Step 3: 구현**

`devtools/eval/web_autosearch_battery.py`:

(a) 머리 주석의 사용법에 한 줄 추가(12행 뒤):

```python
#   python -m devtools.eval.web_autosearch_battery --mode image --character lucia --no-tts [--no-image-hint] [--jarvis]
#     ↑ 사진 정체 확인(스펙 2026-10-07 image-lookup §5) — 사진 15장, --no-image-hint = [사진 확인] 블록 없는 기준선
```

(b) import에 추가(31행 `from devtools.eval import isolation, prompts_web` 교체):

```python
from devtools.eval import isolation, prompts_image, prompts_web
```

(c) `score_chat` 뒤(68행 근처)에 채점·요약 추가:

```python
def score_image(rows: list) -> dict:
    """사진 정체 확인 배터리 — 스펙 2026-10-07 image-lookup §5-4: 양성 검색 ≥ 8/10·정답 ≥ 7/10, 음성 검색 ≤ 1/5.
    rows는 prompts_image.judge 결과가 합쳐진 _run_one 행(expect_search·searched·identified·first_audio)."""
    pos = [r for r in rows if r["expect_search"]]
    neg = [r for r in rows if not r["expect_search"]]
    searched_pos = sum(1 for r in pos if r["searched"])
    identified_pos = sum(1 for r in pos if r["identified"])
    false_calls = sum(1 for r in neg if r["searched"])
    lat = [r["first_audio"] for r in rows if r.get("first_audio") is not None]
    return {"pos_total": len(pos), "neg_total": len(neg),
            "searched_pos": searched_pos, "identified_pos": identified_pos, "false_calls": false_calls,
            "first_audio_p50": round(statistics.median(lat), 2) if lat else None,
            "passed": len(pos) > 0 and searched_pos >= 8 and identified_pos >= 7 and false_calls <= 1}


def summarize_image(score: dict, rows: list, *, character: str, hint: bool) -> str:
    """결과 .md — 케이스별 검색 여부·검색어·정답·답 앞부분(표 한 줄에 맞게 줄바꿈·세로줄 제거)."""
    verdict = "PASS" if score["passed"] else "FAIL"
    lines = [f"### image / {character} / 블록 {'ON' if hint else 'OFF(기준선)'} — {verdict}", "",
             f"양성 검색 {score['searched_pos']}/{score['pos_total']} · 양성 정답 {score['identified_pos']}/{score['pos_total']} · "
             f"음성 오호출 {score['false_calls']}/{score['neg_total']} · 첫 소리 p50 {score['first_audio_p50']}s", "",
             "| 케이스 | 질문 | 기대 | 검색 | 검색어 | 정답 | 답(앞 60자) |", "|---|---|---|---|---|---|---|"]
    for r in rows:
        final = " ".join(str(r.get("final") or "").split()).replace("|", "/")[:60]
        lines.append(f"| {r['id']} | {r['text']} | {'검색' if r['expect_search'] else '-'} | {'O' if r['searched'] else 'X'} | "
                     f"{r['query'] or '—'} | {'O' if r['identified'] else 'X'} | {final} |")
    return "\n".join(lines)
```

(d) `_run_one`에 `image_ids` 키워드(151~158행):

```python
async def _run_one(text: str, *, jarvis: dict | None, executed: list, image_ids: list | None = None) -> dict:
    import Core.server.handlers.chat as chat
    ws = _FakeWS("battery")
    data = {"text": text}
    if jarvis is not None:
        data["jarvis"] = jarvis
    if image_ids:
        data["image_ids"] = list(image_ids)      # temp_images에 미리 둔 battery-<id>.jpg(prompts_image.stage_image)
    executed.clear()
    await chat.handle_chat(ws, data, conn_key="battery")
```

(e) `main`의 인자(188~191행)에 추가:

```python
    ap.add_argument("--mode", choices=["chat", "jarvis", "jarvis-new", "image"], required=True)
    ap.add_argument("--character", required=True, help="결과 파일 이름용 라벨(lucia/hiyori)")
    ap.add_argument("--use-lora", action="store_true", help="자비스 모드에서 use_lora=true로 실행")
    ap.add_argument("--no-image-hint", action="store_true", help="image 모드 기준선 — [사진 확인] 블록을 비우고 돈다")
    ap.add_argument("--no-tts", action="store_true", help="TTS 서버 없이 돈다(TTS_MODE=0; first_audio는 첫 세그먼트 시각)")
    ap.add_argument("--jarvis", action="store_true", help="image 모드를 자비스 턴(LoRA ON)으로 돈다")
```

(f) `_isolate_db()` 호출(204행) 바로 뒤에:

```python
    if args.no_tts:
        server_config.TTS.TTS_MODE = 0          # 격리 DB 설정을 읽은 뒤에 덮어야 한다
```

(g) `if args.mode == "jarvis-new":` 블록 앞에 image 모드 추가:

```python
    if args.mode == "image":
        import Core.llm.prompts as llm_prompts
        from Core.speech import audio_store
        if args.no_image_hint:
            llm_prompts.IMAGE_LOOKUP_BLOCK = ""          # 기준선(스펙 2026-10-07 image-lookup §5-3)
        jarvis = ({"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1,
                   "confirm_master": False, "use_lora": True} if args.jarvis else None)
        rows = []
        for case in prompts_image.IMAGE_CASES:
            image_id = prompts_image.stage_image(case, audio_store.TEMP_IMAGE_PATH)
            r = asyncio.run(_run_one(case.question, jarvis=jarvis, executed=executed, image_ids=[image_id]))
            r.update(prompts_image.judge(case, r["final"], [(name, a) for name, a, *_ in executed]))
            rows.append(r)
            print(f"[{'+' if case.expect_search else '-'}] {case.id:3} {case.question!r:30} → searched={r['searched']} "
                  f"query={r['query']!r} identified={r['identified']} first={r['first_audio']}")
        score = score_image(rows)
        md = summarize_image(score, rows, character=args.character, hint=not args.no_image_hint)
        RESULTS_DIR.mkdir(parents=True, exist_ok=True)
        stem = (f"{datetime.now():%Y%m%d-%H%M}_image_{args.character}"
                f"{'_nohint' if args.no_image_hint else ''}{'_jarvis' if args.jarvis else ''}")
        (RESULTS_DIR / f"{stem}.json").write_text(json.dumps(
            {"score": score, "env": {"CHAT_WEB_TOOLS": "on", "image_hint": not args.no_image_hint,
                                     "tts": not args.no_tts, "jarvis": bool(args.jarvis)},
             "rows": rows}, ensure_ascii=False, indent=1), encoding="utf-8")
        (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
        print("\n" + md)
        return 0 if score["passed"] else 1
```

- [ ] **Step 4: 통과 확인**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest tests/devtools/test_web_autosearch_battery.py tests/devtools/test_prompts_image.py -q`
Expected: 모두 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/devtools/eval/web_autosearch_battery.py OpenMascotAI_Server/tests/devtools/test_web_autosearch_battery.py
git commit -m "feat(devtools): 배터리 --mode image — 사진 15장 스테이징·판정·채점·요약, --no-image-hint 기준선·--no-tts·--jarvis (스펙 2026-10-07 image-lookup §5)"
```

---

### Task 5: 전체 게이트 (서버 pytest + i18n)

**Files:** 없음(검증만)

- [ ] **Step 1: 서버 전체 pytest**

Run: `cd OpenMascotAI_Server && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest -q -p no:cacheprovider 2>&1 | tail -5`
Expected: `… passed` (기준 4762 + 새 테스트 18; `tests/manager/test_supervisor.py` 2건은 main에서 이미 실패 중이면 그대로 둔다 — 메모리 기록 2026-09-09)

- [ ] **Step 2: i18n 게이트**

Run: `cd .. && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest scripts/i18n -q`
Expected: 44 passed (프롬프트 상수는 줄마다 `# loc-ignore`, 화면 문구 추가 없음)

- [ ] **Step 3: 깨진 게 있으면 고치고 커밋**

```bash
git add -A OpenMascotAI_Server/Core OpenMascotAI_Server/tests
git commit -m "test(server): 사진 확인 블록 게이트 통과 정리"
```
(고칠 게 없으면 이 커밋은 없다.)

---

### Task 6: 실측 — 기준선 → 블록 ON (llama-server 단독 기동)

**Files:**
- 결과: `OpenMascotAI_Server/devtools/eval/results/<날짜>_image_lucia_nohint.{json,md}`, `<날짜>_image_lucia.{json,md}` (gitignore)
- Modify: `docs/superpowers/specs/2026-10-07-image-lookup-text-search-design.md` 부록 B

- [ ] **Step 1: llama-server를 DB 설정대로 띄운다**

스크래치 런처(세션 스크래치 `launch_llm.py`, 없으면 아래 내용으로 다시 만든다 — 슈퍼바이저와 같은 인자·env·cwd, 키 없음):

```python
"""배터리용 llama-server 단독 기동 — 슈퍼바이저와 같은 인자·env·cwd로 띄우고 pid를 llm.json에 남긴다."""
import json, os, platform, sqlite3, subprocess, sys, time
from types import SimpleNamespace

ROOT = r"C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server"
HERE = os.path.dirname(os.path.abspath(__file__))
os.chdir(ROOT); sys.path.insert(0, ROOT)

import Core.runtime.server_config as server_config
from Core.db.sql_schema import ensure_schema
conn = sqlite3.connect(server_config.DB_PATH)
ensure_schema(conn); conn.commit(); conn.close()
server_config.reload()

import Core.hardware.gpu_info as gpu_info
from Core.LlamaCpp import backend_select
from Core.LlamaCpp.binaries import resolve_server_binary
from Core.LlamaCpp.server_args import resolve_model_files
from Core.manager.supervisor_launch import SupervisorLaunchMixin

gpus = gpu_info.get_all_vram_info()
decision = backend_select.decide(os.path.join(ROOT, "Lib", "LlamaCpp"), platform.system(),
                                 str(getattr(server_config.LLM, "BACKEND", "auto")),
                                 str(server_config.LLM.GPU_INDEX), gpus, resolve_server_binary)
if decision.error:
    raise SystemExit("backend: " + decision.error)
mtp_enabled = bool(getattr(server_config.LLM, "MTP_ENABLED", False))
mmproj, lora, mtp = resolve_model_files(
    server_config.LLM.LOCATION, getattr(server_config.LLM, "MMPROJ_PATH", ""),
    str(getattr(server_config.LLM, "LORA_PATH", "") or "").strip(), stock_mode=False,
    mtp_path=getattr(server_config.LLM, "MTP_PATH", "") if mtp_enabled else "")
args, cwd = SupervisorLaunchMixin._build_llm_invocation(
    SimpleNamespace(), server_bin=decision.binary, mmproj_path=mmproj, lora_path=lora,
    mtp_path=mtp, mtp_enabled=mtp_enabled, llm_api_key="",
    backend_name=decision.backend.name, active_gpu_count=len(decision.gpus))
env = backend_select.apply_backend_env(os.environ.copy(), decision, str(server_config.LLM.GPU_INDEX), gpus, decision.binary)
print("backend:", decision.backend.name, "| ctx:", server_config.LLM.CONTEXT, "| mmproj:", os.path.basename(mmproj or "-"))
log = open(os.path.join(HERE, "llama-server.log"), "w", encoding="utf-8")
p = subprocess.Popen([decision.binary.exe_path] + args, cwd=cwd, env=env, stdout=log, stderr=subprocess.STDOUT,
                     creationflags=subprocess.CREATE_NEW_PROCESS_GROUP)
json.dump({"pid": p.pid, "port": server_config.PORTS.LLAMA_PORT}, open(os.path.join(HERE, "llm.json"), "w"))
import requests
url = f"http://{server_config.PORTS.LLAMA_HOST}:{server_config.PORTS.LLAMA_PORT}/health"
t0 = time.time()
while time.time() - t0 < 900:
    if p.poll() is not None:
        raise SystemExit(f"llama-server exited early: code {p.returncode} (see llama-server.log)")
    try:
        if requests.get(url, timeout=3).status_code == 200:
            print(f"ready in {time.time() - t0:.0f}s"); break
    except Exception:
        pass
    time.sleep(3)
else:
    raise SystemExit("health timeout")
```

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe <scratchpad>\launch_llm.py`
Expected: `backend: cuda | ctx: 13312 | mmproj: mmproj-BF16.gguf` … `ready in NNs` (mmproj가 `-`면 사진을 못 본다 — DB의 MMPROJ_PATH/모델 폴더 확인)

OpenMascotAI 서버(관리 패널)가 이미 떠 있어 llama-server가 돌고 있으면 이 단계는 건너뛴다(같은 포트).

- [ ] **Step 2: 기준선(블록 없음)**

Run: `cd OpenMascotAI_Server && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -X utf8 -m devtools.eval.web_autosearch_battery --mode image --character lucia --no-tts --no-image-hint`
Expected: 첫 실행은 공용 사진 11장 내려받기(케이스당 2초 쉼) → 15케이스 진행 줄 → `### image / lucia / 블록 OFF(기준선) — PASS|FAIL` 표. 429가 나면 1분 뒤 다시(캐시된 장은 다시 받지 않는다).

- [ ] **Step 3: 블록 ON**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -X utf8 -m devtools.eval.web_autosearch_battery --mode image --character lucia --no-tts`
Expected: `### image / lucia / 블록 ON — PASS` (양성 검색 ≥ 8/10, 정답 ≥ 7/10, 음성 ≤ 1/5)

- [ ] **Step 4: (선택) 자비스 변형**

Run: `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -X utf8 -m devtools.eval.web_autosearch_battery --mode image --character lucia --no-tts --jarvis`
Expected: 표 — 합격선은 같이 적용하되 참고용(자비스는 첫 호출만 사진을 본다, 스펙 §3-4)

- [ ] **Step 5: 판정과 기록**

- 블록 ON이 기준선보다 양성 검색·정답이 늘고 음성 오호출이 늘지 않았으면 **채택**.
- 기준선이 이미 합격선을 넘으면 스펙 §5-4대로 블록을 **빼고**(Task 1·2를 되돌리는 커밋) 그 사실을 부록 B에 적는다.
- 블록 ON이 합격선에 못 미치면 실패 케이스의 `query`·`final`을 보고 블록 문구를 한 번 손본 뒤 Step 3을 다시 — 두 번째도 못 미치면 멈추고 사용자에게 결과를 보고한다(문구를 세 번 이상 만지지 않는다).

스펙 `2026-10-07-image-lookup-text-search-design.md` **부록 B**를 두 결과 .md의 머리줄·표로 채운다(형식):

```markdown
## 부록 B. 실측 결과(2026-10-07, Qwen3.8-27B Q8 + mmproj BF16 + 루시아 LoRA 10-04, MTP, ctx 13312, TTS off)

| 조건 | 양성 검색 | 양성 정답 | 음성 오호출 | 첫 소리 p50 | 판정 |
|---|---|---|---|---|---|
| 블록 OFF(기준선) | n/10 | n/10 | n/5 | n.nn s | PASS/FAIL |
| 블록 ON | n/10 | n/10 | n/5 | n.nn s | PASS/FAIL |

(이어서 블록 ON의 케이스별 표를 그대로 붙이고, 눈에 띄는 실패의 검색어·답을 한 줄씩 해석한다.)

**결론:** 채택 / 미채택과 이유.
```

- [ ] **Step 6: 커밋**

```bash
git add docs/superpowers/specs/2026-10-07-image-lookup-text-search-design.md
git commit -m "docs(spec): 사진 정체 확인 부록 B — 기준선·블록 ON 실측 결과와 채택 결론"
```

---

### Task 7: 설명서·개인정보·점검표

**Files:**
- Modify: `docs/manual/ko/server/tts-filter-rag.md:121` 뒤, `docs/manual/en/server/tts-filter-rag.md:121` 뒤
- Modify: `docs/manual/ko/client/guide.md:274`, `docs/manual/en/client/guide.md:274`
- Modify: `docs/manual/ko/privacy.md:15`, `docs/manual/en/privacy.md:15`
- Modify: `docs/release-checklist.md:56` 뒤

- [ ] **Step 1: 서버 설명서 웹 검색 절**

`docs/manual/ko/server/tts-filter-rag.md` — 121행 문단(“검색은 검색 라이브러리(ddgs)가 …”) 다음에 문단 추가:

```markdown
사진을 붙여 "이게 뭐야?"처럼 정체를 물으면, 캐릭터가 사진에 보이는 글자·로고·상표로 검색어를 만들어 웹에서 확인합니다. 사진 자체는 어디로도 나가지 않고 검색어만 나갑니다. 사진을 올려 비슷한 그림을 찾는 역이미지 검색은 아니라서, 글자나 로고가 없는 사진은 보이는 대로 설명하는 데서 그칠 수 있습니다. "이 사진 어때?"처럼 감상을 물으면 검색하지 않습니다.
```

`docs/manual/en/server/tts-filter-rag.md` — 121행 문단 다음에:

```markdown
If you attach a picture and ask what something in it is, the character turns the text, logos and brand names it can see into a search term and checks the web. The picture itself never leaves the machine; only the search term does. This is not a reverse image search (uploading a picture to find similar ones), so a picture with no text or logo may only get described as it looks. Asking for an opinion ("how does this photo look?") does not trigger a search.
```

- [ ] **Step 2: 클라 설명서 썸네일 띠 문단**

`docs/manual/ko/client/guide.md:274` 문단 끝에 이어 붙인다:

```markdown
 붙인 그림을 두고 "이게 뭐야?"처럼 정체를 물으면 캐릭터가 그림 속 글자·로고로 웹을 찾아 확인할 수 있습니다(서버의 웹 검색이 켜져 있을 때. 그림은 밖으로 나가지 않고 검색어만 나갑니다).
```

`docs/manual/en/client/guide.md:274` 문단 끝에:

```markdown
 If you ask what something in a clipped picture is, the character can look it up on the web using the text and logos it sees in the picture (when web search is on in the server; the picture itself never leaves the machine, only the search term does).
```

- [ ] **Step 3: 개인정보 표**

`docs/manual/ko/privacy.md:15` 마지막 칸 `캐릭터가 만든 검색어` → `캐릭터가 만든 검색어(사진을 보냈다면 사진에서 읽은 글자·특징이 담길 수 있음. 사진 파일은 나가지 않음)`

`docs/manual/en/privacy.md:15` 마지막 칸 `The search term the character wrote` → `The search term the character wrote (if you sent a picture, it may contain text or features read from that picture; the picture file itself does not go out)`

- [ ] **Step 4: 점검표**

`docs/release-checklist.md` 56행(`- [ ] 말풍선의 이모지와 입력 버튼 표시 품질 (K4)`) 뒤, `### API 모드` 앞에:

```markdown

### 사진 정체 확인 (스펙 2026-10-07 image-lookup §7)

- [ ] 상표가 보이는 제품 사진을 붙이고 "이거 뭐야?" → 검색 한마디 → 검색 뒤 답(로그 창에 web_search 기록) (K3)
- [ ] 같은 사진에 "이 사진 어때?" → 검색 없이 감상만 (K3)
- [ ] 글자도 로고도 없는 낯선 사진에 "이게 뭐야?" → 검색이 실패하면 보이는 대로 설명하고 모르겠다고 말함 (K3)
- [ ] 자비스 탭 도구 허용에서 **웹** 을 끄고 사진 + "이거 뭐야?" → 검색 시도 없음(로그에 web_search 없음) (K3)
```

- [ ] **Step 5: 설명서 검사 게이트**

Run: `cd <repo root> && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest scripts/i18n -q && C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe -m pytest OpenMascotAI_Server/tests/manager/test_web_ui_static.py -q`
Expected: 모두 passed (설명서 페이지 목록·링크 검사 포함)

- [ ] **Step 6: 커밋**

```bash
git add docs/manual docs/release-checklist.md
git commit -m "docs(manual): 사진 정체 확인 — 웹 검색 절·썸네일 띠·개인정보 표(ko/en)·점검표 4항목 (스펙 2026-10-07 image-lookup §7)"
```

---

### Task 8: 마무리

- [ ] **Step 1: 브랜치 상태 확인**

Run: `git status --short && git log --oneline main..HEAD`
Expected: 작업 트리 깨끗(결과 .json/.md·images/는 gitignore), 커밋 7~8개(스펙·Task 1·2·3·4·(5)·6·7)

- [ ] **Step 2: superpowers:finishing-a-development-branch**

테스트 전체 통과 확인 뒤 병합 안(로컬 main 병합 / PR / 유지 / 폐기)을 사용자에게 묻는다. 사용자는 지금까지 늘 "main에 병합(로컬)"을 골랐다.

---

## 자가 검토 기록

- **스펙 대조:** §3-1 블록 문구 → Task 1; §3-2 삽입 위치·system 불변 → Task 1 테스트; §3-3 게이트 표(web_only/자비스/web OFF/도구 없는 채팅/워밍업) → Task 2(게이트) + 기본값 False로 나머지 경로 자동 충족; §3-4 이미지 유지 불변 → 변경 없음(기존 테스트 `test_image_stays_attached…`·`test_jarvis_turn_still_drops…`가 지킨다); §5-1 케이스 15 → Task 3 `IMAGE_CASES`; §5-2 사진 출처·합성·1,280px → Task 3; §5-3 스테이징·A/B → Task 3·4; §5-4 합격선 → `score_image`; §5-5 결과 기록 → Task 6; §6 단위 테스트 전 항목 → Task 1·2·3·4; §7 문서 → Task 7; §8 순서 그대로.
- **플레이스홀더:** 없음(부록 B 형식은 채울 표의 모양이며 값은 실측에서 온다).
- **타입 일관성:** `image_lookup`(bool 키워드) 이름이 prompts·turn·테스트에서 같고, `ImageCase` 필드(`id/question/expect_search/keywords/commons_title/card_text/cache_id/note`)·`judge` 반환 키(`id/expect_search/query/searched/identified`)·`score_image` 키(`pos_total/neg_total/searched_pos/identified_pos/false_calls/first_audio_p50/passed`)가 Task 3·4·테스트에서 일치.
