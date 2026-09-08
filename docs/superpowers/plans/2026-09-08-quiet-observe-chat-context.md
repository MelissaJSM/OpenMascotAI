# 조용히 보고 기억하기 — 타임라인 채팅 주입·말 안 함 단계 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관찰 타임라인을 서버 수명 저장소로 옮겨 클라 재접속을 넘기고, 채팅 프롬프트의 마지막 user 메시지에 `[최근 화면 활동]` 블록을 넣어 캐릭터가 최근 활동을 참고하게 하며, 발화 적극성에 네 번째 단계 "말 안 함"(`silent`)을 추가한다.

**Architecture:** `Core/server/observe_timeline.py`에 `TimelineStore`(client_id → Timeline, LRU 50, 서버 수명)와 `recent_block`(3시간·8개·한국어 activity)을 둔다. 관찰 핸들러는 저장소에서 타임라인을 얻고, 채팅 핸들러는 라우트가 넘긴 `client_id`로 블록을 한 번 만들어 레거시·스트리밍·자비스 세 경로의 프롬프트 빌더에 `activity_block` 인자로 통과시킨다. system에는 고정 지침 한 줄(KV 프리픽스 유지), 블록은 `[참고 정보]` 뒤. `silent`는 관찰 핸들러가 발화 호출을 건너뛰는 단계이고 클라 드롭다운 옵션 하나가 늘어난다.

**Tech Stack:** Python 3 (FastAPI WebSocket, llama-server), pytest; Unity 6 C# (EditMode NUnit, Editor 베이커).

**스펙:** `docs/superpowers/specs/2026-09-08-quiet-observe-chat-context-design.md`

**작업 규칙**
- 서버 작업 디렉터리 `OpenMascotAI_Server/`, 테스트 `venv/Scripts/python.exe -m pytest <경로> -q -p no:cacheprovider`. 브랜치 `feature/quiet-observe-context`.
- 파일 수정은 Read/Edit로. `handlers/observe.py`의 `r'[^\u0000-\uFFFF]'` 줄은 절대 Write로 덮지 않는다. 커밋 전 NUL 검사 `python -c "print(b'\x00' in open('<file>','rb').read())"`.
- 커밋은 태스크 파일만 `git add`(작업 트리에 무관한 미커밋 변경이 있다). 메시지 끝에 빈 줄 후:
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01CpMpLTPyDqGwe7boJ79Lq7
  ```
- 서버 전체 테스트는 llama-server가 꺼진 상태에서(3982 열림 → supervisor 2건 환경 실패).
- 클라 검증: EditMode 배치(`-quit` 금지), 기준선 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`)만, `error CS` 0. 베이커는 `-executeMethod OpenMascotAI.EditorTools.SpeakLevelRowBaker.Bake -quit`. Unity 배치 명령은 PowerShell 도구나 슬래시 경로로(Git Bash가 백슬래시를 먹는다). 에디터가 프로젝트를 열고 있으면 실패.
- 기존 테스트의 가짜 LLM 함수(`fake_stream`, `fake_llm` 등)는 새 kwarg `activity_block`을 받아야 한다 — 시그니처에 `activity_block=""` 또는 `**kw`를 더한다(Task 2·4에서 grep으로 전부 찾는다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/server/observe_timeline.py` | `ACTIVITY_KO`, `format_segment_ko`, `TimelineStore`(`get`/`peek`/`recent_block`), 전역 `timeline_store` |
| `Core/ai/llm_prompts.py` | `_build_chat_messages(..., activity_block="")`, system 고정 지침 `ACTIVITY_SYSTEM_LINE`, 웹·자비스 빌더 통과, `SPEAK_LEVELS`에 `silent` |
| `Core/ai/llm_handler.py` | `generate_llm_response(..., activity_block="")`(CHAT 분기), `generate_chat_response_stream(..., activity_block="")` |
| `Core/server/handlers/observe.py` | `timeline_store.get(client_id)`, `silent` 갈래 |
| `Core/server/handlers/chat.py` | `handle_chat(..., client_id="")`, `_activity_block`, 세 경로 통과, `_prepare_tool_context(..., activity_block="")` |
| `Core/server/ws_loop.py` | chat 라우트에 `client_id=conn.client_id` |
| `tests/server/test_observe_timeline.py` | 저장소·블록 |
| `tests/ai/test_llm_prompts.py`·`test_llm_prompts_observe.py`·`test_llm_handler.py`·`test_llm_stream.py` | 빌더·핸들러 통과 |
| `tests/server/test_ws_observe.py` | 저장소 사용·silent·연결 종료 후 유지 |
| `tests/server/test_ws_chat_stream.py`·`test_ws_chat_web_tools.py`·`test_ws_chat_jarvis*.py` | 가짜 시그니처 갱신 + 블록 주입 테스트 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs` | `Silent = 3` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs` | 옵션 4개 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 가이드 문구 |
| `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` | 재베이크 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakLevelModelTests.cs` | 3·silent·clamp |

---

### Task 0: 브랜치

- [ ] `git checkout -b feature/quiet-observe-context main` (main HEAD ≥ c859081).

---

### Task 1: `TimelineStore`·`recent_block`·activity 한국어

**Files:** Modify `Core/server/observe_timeline.py`; Test `tests/server/test_observe_timeline.py`

- [ ] **Step 1: 실패 테스트** — `tests/server/test_observe_timeline.py` import에 `ACTIVITY_KO, TimelineStore, format_segment_ko`를 더하고 끝에 추가:
```python
# ── 저장소·채팅 블록 (스펙 2026-09-08 quiet-observe §3-1) ─────────────────────

def _seg_obs(activity, subject, same=False):
    return verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": activity, "subject": subject,
         "confidence": "high", "same_as_previous": same}), CODE)


def test_store_get_returns_same_timeline_and_peek_does_not_create():
    store = TimelineStore(now_fn=Clock())
    assert store.peek("c1") is None
    tl = store.get("c1")
    assert store.get("c1") is tl and store.peek("c1") is tl
    assert store.peek("c2") is None


def test_store_is_lru_capped_at_50():
    store = TimelineStore(now_fn=Clock())
    for i in range(50):
        store.get(f"c{i}")
    store.get("c0")                     # 최근 사용으로 갱신
    store.get("c50")                    # 51번째 → 가장 오래된 c1이 밀린다
    assert store.peek("c0") is not None and store.peek("c1") is None and store.peek("c50") is not None


def test_activity_ko_covers_all_activities():
    from Core.ai.llm_prompts import OBSERVE_ACTIVITIES
    assert set(ACTIVITY_KO) == set(OBSERVE_ACTIVITIES)
    assert ACTIVITY_KO["coding"] == "코딩" and ACTIVITY_KO["video"] == "영상 시청" and ACTIVITY_KO["idle"] == "자리 비움"


def test_format_segment_ko_current_and_closed_and_unknown_subject():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_seg_obs("coding", "observe.py"), CODE)
    clock.advance(23 * 60)
    tl.apply(_seg_obs("coding", "observe.py", same=True), CODE)
    assert format_segment_ko(tl.current(), current=False) == "14:02~14:25 코딩 — observe.py"
    assert format_segment_ko(tl.current(), current=True) == "14:02~ 코딩 — observe.py (지금)"
    tl.apply(_seg_obs("browsing", "unknown"), CODE)
    assert format_segment_ko(tl.current(), current=True) == "14:25~ 웹 탐색 (지금)"


def test_recent_block_orders_oldest_first_and_marks_current():
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    tl = store.get("c1")
    tl.apply(_seg_obs("coding", "observe.py"), CODE)
    clock.advance(10 * 60)
    tl.apply(_seg_obs("video", "YouTube Shorts"), CODE)
    clock.advance(5 * 60)
    tl.apply(_seg_obs("coding", "diff 검토"), CODE)
    block = store.recent_block("c1", now=clock())
    assert block == ("14:02~14:02 코딩 — observe.py\n"
                     "14:12~14:12 영상 시청 — YouTube Shorts\n"
                     "14:17~ 코딩 — diff 검토 (지금)")


def test_recent_block_window_and_limit():
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    tl = store.get("c1")
    tl.apply(_seg_obs("coding", "old"), CODE)          # 14:02 — 4시간 전이 될 구간
    clock.advance(4 * 3600)
    for i in range(10):                                  # 18:02.. 10개 새 구간(1분 간격)
        tl.apply(_seg_obs("coding", f"s{i}"), CODE)
        clock.advance(60)
    block = store.recent_block("c1", now=clock())
    lines = block.split("\n")
    assert len(lines) == 8                               # 상한 8
    assert "old" not in block                            # 3시간 창 밖
    assert lines[0].endswith("s2") and lines[-1].endswith("s9 (지금)")


def test_recent_block_always_includes_current_even_outside_window():
    clock = Clock()
    store = TimelineStore(now_fn=clock)
    store.get("c1").apply(_seg_obs("coding", "stale"), CODE)
    clock.advance(5 * 3600)
    assert store.recent_block("c1", now=clock()) == "14:02~ 코딩 — stale (지금)"


def test_recent_block_empty_cases_and_truncation():
    store = TimelineStore(now_fn=Clock())
    assert store.recent_block("nobody") == ""
    store.get("c1")
    assert store.recent_block("c1") == ""
    tl = store.get("c2")
    tl.apply(_seg_obs("document", "가" * 300), CODE)
    line = store.recent_block("c2")
    assert len(line) == 120 and line.startswith("14:02~ 문서 작업 — ")
```

- [ ] **Step 2**: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q` → ImportError.

- [ ] **Step 3: 구현** — `Core/server/observe_timeline.py`에 추가(`OrderedDict`, `timedelta` import):
```python
# activity 한국어 표기(스펙 2026-09-08 quiet-observe §3-1) — 채팅 [최근 화면 활동] 블록용
ACTIVITY_KO = {
    "coding": "코딩", "document": "문서 작업", "browsing": "웹 탐색", "video": "영상 시청",
    "game": "게임", "chat": "메신저", "media_edit": "편집 작업", "terminal": "터미널",
    "idle": "자리 비움", "unknown": "(알 수 없음)",
}
_BLOCK_LINE_MAX = 120
_MAX_CLIENTS = 50


def format_segment_ko(seg: Segment, current: bool) -> str:
    """채팅 블록 한 줄. 현재 구간은 종료 시각 대신 '(지금)'. subject가 unknown이면 대상을 생략."""
    act = ACTIVITY_KO.get(seg.activity, ACTIVITY_KO["unknown"])
    subj = "" if seg.subject == UNKNOWN else f" — {seg.subject}"
    if current:
        line = f"{seg.started_at:%H:%M}~ {act}{subj} (지금)"
    else:
        line = f"{seg.started_at:%H:%M}~{seg.updated_at:%H:%M} {act}{subj}"
    return line[:_BLOCK_LINE_MAX]


class TimelineStore:
    """client_id → Timeline. 서버 프로세스 수명 동안 유지되어 클라 재접속을 넘긴다(스펙 quiet-observe §2).
    client_states와 달리 연결 종료 시 지우지 않는다. LRU 50."""

    def __init__(self, now_fn: Callable[[], datetime] = datetime.now):
        self._now = now_fn
        self._timelines: "OrderedDict[str, Timeline]" = OrderedDict()

    def peek(self, client_id: str) -> Optional[Timeline]:
        return self._timelines.get(client_id)

    def get(self, client_id: str) -> Timeline:
        tl = self._timelines.get(client_id)
        if tl is None:
            tl = Timeline(now_fn=self._now)
            self._timelines[client_id] = tl
            while len(self._timelines) > _MAX_CLIENTS:
                self._timelines.popitem(last=False)
        else:
            self._timelines.move_to_end(client_id)
        return tl

    def recent_block(self, client_id: str, now: Optional[datetime] = None,
                     window_sec: int = 10800, limit: int = 8) -> str:
        """[최근 화면 활동] 블록 본문. updated_at이 창 안인 구간을 시간순으로 최대 limit개. 현재 구간은 항상 포함.
        없거나 비면 빈 문자열(호출자는 블록을 넣지 않는다)."""
        tl = self._timelines.get(client_id)
        if tl is None or not tl.segments:
            return ""
        now = now or self._now()
        cutoff = now - timedelta(seconds=window_sec)
        cur = tl.current()
        closed = [s for s in tl.segments[:-1] if s.updated_at >= cutoff]
        chosen = (closed + [cur])[-limit:]
        return "\n".join(format_segment_ko(s, current=(s is cur)) for s in chosen)


timeline_store = TimelineStore()     # 모듈 전역 — 서버 프로세스 수명
```

- [ ] **Step 4**: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q` → 전부 PASS (32 + 8).

- [ ] **Step 5: 커밋** — `git add Core/server/observe_timeline.py tests/server/test_observe_timeline.py`, 메시지 `feat(observe): TimelineStore(서버 수명·LRU 50)·recent_block·activity 한국어 (스펙 2026-09-08 quiet-observe §3-1)`.

---

### Task 2: 프롬프트·핸들러 통과 — `activity_block`, system 지침, `silent`

**Files:** Modify `Core/ai/llm_prompts.py`, `Core/ai/llm_handler.py`; Test `tests/ai/test_llm_prompts.py`, `tests/ai/test_llm_prompts_observe.py`, `tests/ai/test_llm_handler.py`, `tests/ai/test_llm_stream.py`

- [ ] **Step 1: 실패 테스트** — `tests/ai/test_llm_prompts.py`에 추가(기존 `_set_persona`류 헬퍼가 있으면 사용, 없으면 `monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")`):
```python
# ── 최근 화면 활동 블록 (스펙 2026-09-08 quiet-observe §3-2) ──────────────────

def test_activity_block_goes_after_reference_info_and_before_user_message(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    msgs = llm_prompts._build_chat_messages("안녕", [], "", activity_block="14:02~ 코딩 — a.py (지금)")
    u = msgs[-1]["content"]
    assert u.index("[참고 정보]") < u.index("[최근 화면 활동]\n14:02~ 코딩 — a.py (지금)") < u.index("[사용자 메시지]\n안녕")


def test_empty_activity_block_leaves_user_message_unchanged(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    with_block = llm_prompts._build_chat_messages("안녕", [], "", activity_block="")
    assert "[최근 화면 활동]" not in with_block[-1]["content"]


def test_activity_system_line_is_constant_regardless_of_block(monkeypatch):
    """system은 블록 유무와 무관하게 같아야 KV 프리픽스가 유지된다."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    a = llm_prompts._build_chat_messages("x", [], "", activity_block="")[0]["content"]
    b = llm_prompts._build_chat_messages("x", [], "", activity_block="14:02~ 코딩 (지금)")[0]["content"]
    assert a == b and llm_prompts.ACTIVITY_SYSTEM_LINE in a
    assert "감시하듯" in llm_prompts.ACTIVITY_SYSTEM_LINE


def test_web_and_jarvis_builders_pass_activity_block(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    for builder in (llm_prompts.build_web_chat_messages, llm_prompts.build_jarvis_chat_messages):
        msgs = builder("x", [], "", activity_block="14:02~ 코딩 (지금)")
        assert "[최근 화면 활동]\n14:02~ 코딩 (지금)" in msgs[-1]["content"]
```
`tests/ai/test_llm_prompts_observe.py`의 `test_speak_levels_constant`를 `("quiet", "normal", "active", "silent")`로 바꾸고, `set(SPEAK_LEVELS) - {"silent"} == set(_SPEAK_LEVEL_LINES)`로 갱신. 새 테스트 `test_speak_prompt_treats_silent_as_normal`: `level="silent"` → "보통 모드" 포함.
`tests/ai/test_llm_handler.py`에 추가:
```python
def test_chat_request_carries_activity_block(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch, "응답")
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "",
                                      activity_block="14:02~ 코딩 (지금)")
    assert "[최근 화면 활동]\n14:02~ 코딩 (지금)" in captured["req"]["messages"][-1]["content"]
```
`tests/ai/test_llm_stream.py`에 같은 취지로 `generate_chat_response_stream(..., activity_block=...)`가 마지막 user 메시지에 블록을 넣는지 확인하는 테스트 1개(기존 스트림 테스트의 payload 캡처 방식을 따른다).

- [ ] **Step 2**: `venv/Scripts/python.exe -m pytest tests/ai -q -k "activity or speak_levels or silent"` → FAIL.

- [ ] **Step 3: 구현**

`Core/ai/llm_prompts.py`:
```python
# 채팅 system 고정 지침(스펙 2026-09-08 quiet-observe §3-2) — 블록 유무와 무관하게 항상 넣어 KV 프리픽스를 지킨다.
ACTIVITY_SYSTEM_LINE = ("[최근 화면 활동]이 주어지면 당신이 옆에서 본 사용자의 활동 기록입니다. "
                        "대화와 관련 있을 때만 자연스럽게 참고하고, 나열하거나 감시하듯 말하지 않습니다.")
```
`_build_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="", activity_block="")`:
- `final_system_content = f"{base_system_content}\n\n{ACTIVITY_SYSTEM_LINE}{user_info_str}"`.
- 마지막 user 조립:
```python
    activity_part = f"[최근 화면 활동]\n{activity_block}\n\n" if activity_block else ""
    final_user_content = f"[참고 정보]\n{dynamic_notes}\n\n{activity_part}[사용자 메시지]\n{user_input}"
```
- `build_web_chat_messages`·`build_jarvis_chat_messages`에 `activity_block=""` 인자 추가·통과.
- `SPEAK_LEVELS = ("quiet", "normal", "active", "silent")`; `_SPEAK_LEVEL_LINES`는 그대로(silent 없음 → `.get` 폴백으로 normal).

`Core/ai/llm_handler.py`: `generate_llm_response(..., speak_level="normal", activity_block="")`, CHAT 분기 `_build_chat_messages(..., memory_block=memory_block, activity_block=activity_block)`; `generate_chat_response_stream(..., memory_block="", cancel=None, activity_block="")` 같은 통과.

기존 테스트 중 `_build_chat_messages`·`generate_chat_response_stream`를 가짜로 바꾸는 곳은 없는지 `grep -rn "def fake_stream\|def fake_llm\|_build_chat_messages" tests/ai`로 확인하고 kwarg를 받도록 고친다.

- [ ] **Step 4**: `venv/Scripts/python.exe -m pytest tests/ai -q -p no:cacheprovider` → 전부 PASS.

- [ ] **Step 5: 커밋** — 파일: `Core/ai/llm_prompts.py Core/ai/llm_handler.py tests/ai/test_llm_prompts.py tests/ai/test_llm_prompts_observe.py tests/ai/test_llm_handler.py tests/ai/test_llm_stream.py`, 메시지 `feat(chat): [최근 화면 활동] 블록·system 고정 지침·activity_block 통과·SPEAK_LEVELS silent (스펙 2026-09-08 quiet-observe §3-2·§3-4)`.

---

### Task 3: 관찰 핸들러 — 저장소 사용·`silent` 갈래

**Files:** Modify `Core/server/handlers/observe.py`; Test `tests/server/test_ws_observe.py`

- [ ] **Step 1: 실패 테스트** — `tests/server/test_ws_observe.py`:
- import에 `from Core.server.observe_timeline import Timeline, timeline_store`; autouse 픽스처에 `timeline_store._timelines.clear()`(테스트 전후).
- 추가:
```python
def test_timeline_survives_disconnect_via_store(observe_env, monkeypatch):
    """연결 종료로 client_states가 지워져도 타임라인은 저장소에 남아 다음 접속이 잇는다(스펙 quiet-observe §2)."""
    _two_stage_llm(monkeypatch)
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert timeline_store.peek("c1").current().activity == "coding"
    handlers.client_states.pop("c1")                       # ConnectionManager.disconnect가 하는 일
    _write_changed_frame(observe_env.image_path)
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "chrome", "title": "b"})
    tl = timeline_store.peek("c1")
    assert len(tl.segments) == 2 and handlers.client_states["c1"]["timeline"] is tl


def test_silent_level_records_segment_but_never_asks(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a", "speak_level": "silent"})
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "silent"
    assert state["timeline"].current() is not None
    assert state["speak_stats"] == {"asked": 0, "declined": 0, "spoken": 0}
    assert "level=silent" in caplog.text and "speak=silent" in caplog.text
```
- `test_speak_level_defaults_to_normal`의 파라미터에 `"silent"`가 들어 있지 않은지 확인(들어 있으면 제거).
- `_fresh_state`는 그대로 `"timeline": Timeline()`을 심어도 된다(핸들러는 `state["timeline"]`을 먼저 본다).

- [ ] **Step 2**: `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py -q` → 2 FAIL.

- [ ] **Step 3: 구현** — `Core/server/handlers/observe.py`:
- import: `from Core.server.observe_timeline import (UNKNOWN, Observation, Timeline, normalize_observation, verify_observation, timeline_store)`.
- `_get_state`: `if "timeline" not in state: state["timeline"] = timeline_store.get(client_id)` (주석: 저장소가 서버 수명·클라 재접속을 잇는다, 스펙 quiet-observe §3-1).
- `activity == UNKNOWN` 갈래 다음에:
```python
        if level == "silent":
            # 말 안 함 단계(스펙 2026-09-08 quiet-observe §3-4): 기록만 하고 캐릭터에게 묻지 않는다
            log("silent", llm_ms=llm_ms, speak="silent")
            await reply_noop("silent")
            return
```
- 머리 주석에 `silent` 갈래·저장소 한 줄.

- [ ] **Step 4**: `venv/Scripts/python.exe -m pytest tests/server -q -p no:cacheprovider` → 전부 PASS.

- [ ] **Step 5: 커밋** — `git add Core/server/handlers/observe.py tests/server/test_ws_observe.py`, 메시지 `feat(observe): 타임라인을 서버 수명 저장소에서 얻고 silent 단계는 발화 호출 생략 (스펙 2026-09-08 quiet-observe §3-1·§3-4)`.

---

### Task 4: 채팅 핸들러 — `client_id`·`_activity_block`·세 경로 통과

**Files:** Modify `Core/server/handlers/chat.py`, `Core/server/ws_loop.py`; Test `tests/server/test_ws_chat_stream.py`, `tests/server/test_ws_chat_web_tools.py`, `tests/server/test_ws_chat_jarvis.py`, `tests/server/test_ws_chat_jarvis_stream.py`

- [ ] **Step 1: 가짜 시그니처 갱신 + 실패 테스트**
- `grep -rn "def fake_stream\|def fake_llm\|generate_chat_response_stream\|generate_llm_response\|_prepare_tool_context\|run_jarvis_turn\|stream_jarvis_turn" tests/server/test_ws_chat*.py`로 가짜 함수를 전부 찾아 `activity_block=""` kwarg(또는 `**kw`)를 받게 한다.
- `tests/server/test_ws_chat_stream.py`에 추가(픽스처 `env`가 `pieces`·`logged`·가짜 `fake_stream`을 제공 — `fake_stream`이 받은 `user_input`을 기록하도록 `env.inputs` 리스트를 추가):
```python
def test_activity_block_from_store_goes_into_prompt_but_not_log(env, monkeypatch):
    """저장소에 구간이 있으면 LLM 입력에 [최근 화면 활동]이 붙고, DB 로그에는 원문만(스펙 quiet-observe §3-3)."""
    from Core.server.observe_timeline import timeline_store
    from Core.server.observe_gate import FrameMeta
    from Core.server.observe_timeline import normalize_observation, verify_observation
    timeline_store._timelines.clear()
    meta = FrameMeta("Code", "a")
    timeline_store.get("c1").apply(verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": "coding", "subject": "a.py", "confidence": "high",
         "same_as_previous": False}), meta), meta)
    env.pieces.extend(["안녕하세요."])
    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "나 아까 뭐 했지?"}, conn_key="c1:k", client_id="c1"))
    assert "[최근 화면 활동]\n" in env.inputs[0] and "코딩 — a.py (지금)" in env.inputs[0]
    assert env.logged[0][0] == "나 아까 뭐 했지?"
    timeline_store._timelines.clear()


def test_no_client_id_or_empty_store_means_no_block(env):
    env.pieces.extend(["응."])
    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "x"}, conn_key="c9:k"))
    assert "[최근 화면 활동]" not in env.inputs[0]


def test_store_failure_does_not_break_chat(env, monkeypatch):
    from Core.server.observe_timeline import timeline_store
    monkeypatch.setattr(timeline_store, "recent_block", lambda *a, **k: (_ for _ in ()).throw(RuntimeError("boom")))
    env.pieces.extend(["응."])
    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "x"}, conn_key="c1:k", client_id="c1"))
    assert ws.frames("chat_end") and "[최근 화면 활동]" not in env.inputs[0]
```
(`env`가 `SimpleNamespace`가 아니면 픽스처 반환 객체에 `inputs`·`pieces`·`logged`를 노출하도록 픽스처를 최소 수정한다.)
- `tests/server/test_ws_chat_web_tools.py`에 자비스/웹 경로용 테스트 1개: 저장소에 구간을 넣고 `handle_chat(..., client_id="c1")` → `_prepare_tool_context`가 만든 `ctx.messages[-1]["content"]`(가짜 `run_jarvis_turn`/`stream_jarvis_turn`이 받은 messages)에 블록이 있는지.

- [ ] **Step 2**: `venv/Scripts/python.exe -m pytest tests/server/test_ws_chat_stream.py -q` → FAIL(`client_id` kwarg 없음).

- [ ] **Step 3: 구현**

`Core/server/ws_loop.py` 라우트: `"chat": lambda ws, conn, data: handle_chat(ws, data, conn_key=conn.waiter_key, client_id=conn.client_id)`.

`Core/server/handlers/chat.py`:
```python
from Core.server.observe_timeline import timeline_store


def _activity_block(client_id: str) -> str:
    """[최근 화면 활동] 블록(스펙 2026-09-08 quiet-observe §3-3). 클라 식별이 없거나 저장소가 실패하면 빈 문자열 — 채팅이 관찰 때문에 실패하지 않는다."""
    if not client_id:
        return ""
    try:
        block = timeline_store.recent_block(client_id)
    except Exception as e:
        logger.warning(f"⚠️ Chat: 최근 활동 블록 생성 실패 — 블록 없이 진행 ({e})")
        return ""
    if block:
        logger.info(f"💬 Chat[{client_id}]: activity_block lines={block.count(chr(10)) + 1}")
    return block
```
- `handle_chat(websocket, data, conn_key=None, client_id: str = "")` → `activity_block = _activity_block(client_id)`를 만들어 `_handle_chat_body(..., activity_block=activity_block)`.
- `_handle_chat_body(..., activity_block: str = "")`: 자비스/웹 경로 `_run_jarvis_chat(..., activity_block=activity_block)`·`_run_jarvis_chat_streaming(..., activity_block=activity_block)`; 레거시 `generate_llm_response(..., memory_block=memory_block, activity_block=activity_block)`; 스트리밍 `_handle_chat_streaming(..., activity_block=activity_block)`.
- `_handle_chat_streaming(..., req_id="", activity_block="")`: `generate_chat_response_stream(..., cancel=cancel_ev, activity_block=activity_block)`.
- `_run_jarvis_chat`·`_run_jarvis_chat_streaming`에 `activity_block=""` 추가 → `_prepare_tool_context(..., activity_block=activity_block)`.
- `_prepare_tool_context(..., web_only=False, activity_block="")`: `functools.partial(builder, has_image=..., memory_block=memory_block, activity_block=activity_block)`.
- `record_log` 호출은 그대로(원문 `text`).

- [ ] **Step 4**: `venv/Scripts/python.exe -m pytest tests/server -q -p no:cacheprovider` → 전부 PASS. `venv/Scripts/python.exe -c "import Core.server.app"` OK.

- [ ] **Step 5: 커밋** — 파일: `Core/server/handlers/chat.py Core/server/ws_loop.py` + 바뀐 테스트 4파일, 메시지 `feat(chat): 채팅 프롬프트에 [최근 화면 활동] 주입 — 라우트 client_id·세 경로 통과·로그 원문 유지 (스펙 2026-09-08 quiet-observe §3-3)`.

---

### Task 5: 클라 — `Silent` 단계·옵션 4개·가이드·재베이크

**Files:** Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs`, `Editor/SpeakLevelRowBaker.cs`, `GUI/GuideViewer.cs`, `Assets/Scenes/MainScene.unity`; Test `Assets/Tests/EditMode/Settings/SpeakLevelModelTests.cs`

- [ ] **Step 1: 테스트** — `SpeakLevelModelTests.cs`: `Constants_AreDropdownIndices`에 `Assert.AreEqual(3, SpeakLevelModel.Silent);`; `ToWire` 케이스에 `[TestCase(3, "silent")]`; `ToWire_OutOfRange_IsNormal`의 `[TestCase(3)]`을 `[TestCase(4)]`로; `Clamp` 테스트에 `Assert.AreEqual(3, SpeakLevelModel.Clamp(3)); Assert.AreEqual(1, SpeakLevelModel.Clamp(4));`.

- [ ] **Step 2: 구현**
- `SpeakLevelModel.cs`: `public const int Silent = 3;`, `Clamp`는 `v < Quiet || v > Silent`, `ToWire`에 `case Silent: return "silent";`, 주석에 "3 말 안 함(보기만)".
- `SpeakLevelRowBaker.cs`: `Options = { "조용히", "보통", "적극적", "말 안 함" }`(SelfCheck의 `Options.Length`·`Options[2]` 단언은 그대로 유효; `Options[3] == "말 안 함"` 단언 추가).
- `GuideViewer.cs` 발화 적극성 줄: `"…(조용히/보통/적극적/말 안 함, 기본 보통). 말 안 함은 말을 걸지 않고 보기만 하며, 본 것은 대화에 참고합니다."`
- 재베이크(PowerShell): `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -executeMethod OpenMascotAI.EditorTools.SpeakLevelRowBaker.Bake -quit -logFile OpenMascotAI_Client/Logs/bake-speak-level-silent.log` → `OK` 로그, 씬에 옵션 4개(카드 순서 불변: 실시간 대화 설정 바로 아래).

- [ ] **Step 3: EditMode 전체** → 기준선 실패 1건만, `error CS` 0.

- [ ] **Step 4: 커밋** — 파일 5개(+`.unity`), 메시지 `feat(client): 발화 적극성 4단계 '말 안 함'(silent)·재베이크·가이드 (스펙 2026-09-08 quiet-observe §4)`.

---

### Task 6: 마무리

- [ ] 서버 전체(llama-server 꺼진 상태) 전부 PASS, 수 기록.
- [ ] 스펙 머리에 `> 구현 완료 <날짜> (브랜치, 서버 N tests, EditMode 기준선). 남은 것 = §6 수동 실측 5항목.` 추가; speak-level 스펙 §2 "적극성 단계" 행에 "+ 말 안 함(quiet-observe 스펙)" 한 줄.
- [ ] 커밋 `docs(spec): 조용히 보고 기억하기 구현 메모`.
- [ ] 메모리 갱신(`observe-pipeline-v2-2026-09-08.md`·`MEMORY.md`).

---

## 자체 검토 메모
- 스펙 §3-1 → Task 1·3, §3-2 → Task 2, §3-3 → Task 4, §3-4 → Task 2(SPEAK_LEVELS)·3(갈래), §4 → Task 5, §5 오류 처리 → Task 4 `_activity_block` try/except + Task 1 빈 문자열, §6 → 각 태스크 테스트.
- `activity_block` kwarg 이름은 Task 2(빌더·핸들러)와 Task 4(채팅 핸들러)에서 동일. `timeline_store`는 Task 1에서 정의되고 3·4가 import.
- `format_segment_ko(seg, current)` 출력은 Task 1 테스트 문자열이 계약이고 Task 4 테스트가 `"코딩 — a.py (지금)"` 부분 문자열로 같은 형식을 기대한다.
