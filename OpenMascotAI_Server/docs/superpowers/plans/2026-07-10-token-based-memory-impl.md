# 토큰 기반 대화 기억 관리 + 롤링 요약 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 갯수 기반 대화 히스토리를 토큰 예산 기반 청크 트리밍 + 롤링 요약(장기기억)으로 교체하고, UI 스핀박스를 장기기억 토글로 바꾼다.

**Architecture:** 신규 `Core/memory.py`가 순수 로직(토큰 계산·트리밍·요약 프롬프트·검증)과 오케스트레이션을 담당한다. DB 커넥션·토크나이저·LLM 호출 함수는 전부 인자로 주입받아 순환 임포트가 없고 fake로 테스트한다. 윈도우 경계와 요약문은 MySQL `memoryState` 단일 행 테이블에 영속화된다. 요약은 채팅 응답 전송 후 백그라운드 스레드에서 수행한다.

**Tech Stack:** Python, FastAPI(ws_server), mysql-connector, transformers tokenizer, PyQt(.ui), pytest(monkeypatch)

**Spec:** `docs/superpowers/specs/2026-07-10-token-based-memory-design.md`

**참고 — 캐시 무효화 타이밍:** 트리밍은 턴 T의 요청 처리 중 일어나고(히스토리 프리픽스 변경), 요약 갱신은 턴 T의 응답 후 백그라운드에서 일어나 턴 T+1의 시스템 프롬프트를 바꾼다. 즉 트리밍 이벤트 주변에서 캐시가 T, T+1 두 턴에 걸쳐 깨진다. 이는 의도된 트레이드오프다(요약을 응답 전에 하면 사용자가 기다려야 함). 평상시 턴에는 캐시가 온전히 유지된다.

**중간 상태 주의:** `COMMU_LOG_INTERVAL`과 `fetch_recent_logs`의 **제거는 Task 12**에서 한다. 그 전 태스크들에서는 추가만 하고 기존 코드를 지우지 않는다 — 중간 커밋 상태에서도 서버가 동작해야 하기 때문이다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/memory.py` (신규) | 토큰 추정, 윈도우 트리밍, 요약 프롬프트/검증, 오케스트레이션 (`fetch_chat_context`, `run_pending_summary`) |
| `Core/sql.py` (수정) | `memoryState` 테이블 생성/조회/갱신, `logs` 범위 조회, `serverSettings` 컬럼 교체 |
| `Core/llm_handler.py` (수정) | `_build_chat_messages`에 summary 주입, 요약 전용 LLM 호출 `run_summary_request` |
| `Core/server_config.py` (수정) | `MEMORY_SUMMARY_ENABLE`, `HISTORY_BUDGET_RATIO`, `SUMMARY_MAX_TOKENS` 추가 |
| `Ui/ws_server.py` (수정) | `handle_chat` 배선, `init_server_settings`, 백그라운드 요약 트리거 |
| `Ui/server_control.py` (수정) | `init_server_settings` 설정 키 교체 |
| `Ui/controllers.py` (수정) | 설정 load/save 키 교체 |
| `Ui/untitled.ui`, `Ui/untitled_back.ui` (수정) | 스핀박스 → 장기기억 라디오 교체 |
| `tests/test_memory.py` (신규) | memory.py 단위 테스트 (FakeDB/FakeTokenizer) |
| `tests/test_llm_handler.py` (수정) | summary 주입, run_summary_request 테스트 추가 |
| `tests/manual_summary_check.py` (신규) | 실제 모델로 요약 품질 눈 확인 (pytest 미수집, 수동 실행) |

---

### Task 1: server_config에 기억 설정 추가

**Files:**
- Modify: `Core/server_config.py:61-62` (LLM 클래스), `Core/server_config.py:139` 근처 (`_apply`)
- Test: `tests/test_server_config.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py` 생성:

```python
import Core.server_config as server_config


def test_apply_parses_memory_summary_enable():
    """config.json의 MEMORY_SUMMARY_ENABLE 값이 LLM 설정에 반영되어야 한다."""
    server_config._apply({"MEMORY_SUMMARY_ENABLE": False})
    assert server_config.LLM.MEMORY_SUMMARY_ENABLE is False

    server_config._apply({"MEMORY_SUMMARY_ENABLE": True})
    assert server_config.LLM.MEMORY_SUMMARY_ENABLE is True


def test_apply_defaults_memory_summary_enable_to_true():
    """키가 없으면 장기기억은 기본 켜짐이어야 한다."""
    server_config._apply({})
    assert server_config.LLM.MEMORY_SUMMARY_ENABLE is True


def test_memory_constants_exist():
    """히스토리 예산 비율과 요약 토큰 상한은 코드 상수로 존재해야 한다 (UI 미노출)."""
    assert server_config.LLM.HISTORY_BUDGET_RATIO == 0.5
    assert server_config.LLM.SUMMARY_MAX_TOKENS == 600
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: FAIL — `AttributeError: ... has no attribute 'MEMORY_SUMMARY_ENABLE'`

- [ ] **Step 3: 구현**

`Core/server_config.py`의 LLM 클래스에서 기존 주석/필드(62행 근처) **아래에 추가** (COMMU_LOG_INTERVAL은 아직 지우지 않는다):

```python
    # 대화 로그 설정
    COMMU_LOG_INTERVAL = 10     # (구) 갯수 기반 설정 — Task 12에서 제거 예정

    # 대화 기억 설정
    MEMORY_SUMMARY_ENABLE = True   # 장기기억(롤링 요약) 사용 여부
    HISTORY_BUDGET_RATIO = 0.5     # 컨텍스트 중 히스토리 토큰 예산 비율 (코드 상수, UI 미노출)
    SUMMARY_MAX_TOKENS = 600       # 롤링 요약 최대 토큰 (코드 상수, UI 미노출)
```

`_apply()`의 `LLM.COMMU_LOG_INTERVAL = ...` 줄(139행) 바로 아래에 추가:

```python
    LLM.MEMORY_SUMMARY_ENABLE = bool(data.get("MEMORY_SUMMARY_ENABLE", True))
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 3 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: add memory summary settings to server_config"
```

---

### Task 2: memory.py — 토큰 추정과 윈도우 트리밍

**Files:**
- Create: `Core/memory.py`
- Test: `tests/test_memory.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_memory.py` 생성:

```python
import Core.memory as memory
import Core.server_config as server_config


class FakeTokenizer:
    """1글자 = 1토큰으로 세는 결정적 토크나이저."""
    def encode(self, text):
        return list(text)


def _pairs(n, text="aaaa"):
    """id 1..n, user/assistant 각 text(4글자=4토큰, 쌍당 8토큰)인 로그 쌍 생성."""
    return [{"id": i, "user": text, "assistant": text} for i in range(1, n + 1)]


# ── estimate_tokens ──────────────────────────────────────────────

def test_estimate_tokens_uses_tokenizer_when_available():
    assert memory.estimate_tokens("abcd", FakeTokenizer()) == 4


def test_estimate_tokens_falls_back_to_char_heuristic():
    """토크나이저 미로드 시 글자수/2.5 근사치로 계산해야 한다."""
    assert memory.estimate_tokens("a" * 25, None) == 11  # 25/2.5 + 1


def test_estimate_tokens_empty_text_is_zero():
    assert memory.estimate_tokens("", FakeTokenizer()) == 0
    assert memory.estimate_tokens(None, None) == 0


# ── trim_window ──────────────────────────────────────────────────

def test_trim_window_under_budget_keeps_everything():
    """예산 이내면 경계가 움직이지 않아야 한다 (KV 캐시 안정성의 핵심)."""
    pairs = _pairs(5)  # 총 40토큰
    kept, new_start = memory.trim_window(pairs, budget_tokens=100, tokenizer=FakeTokenizer())
    assert kept == pairs
    assert new_start is None


def test_trim_window_over_budget_cuts_to_half_budget():
    """예산 초과 시 예산의 절반 이하가 될 때까지 오래된 쌍부터 버린다."""
    pairs = _pairs(10)  # 총 80토큰
    kept, new_start = memory.trim_window(pairs, budget_tokens=40, tokenizer=FakeTokenizer())
    # target=20 → 뒤에서 2쌍(16토큰)만 남는다
    assert [p["id"] for p in kept] == [9, 10]
    assert new_start == 8  # 마지막으로 버려진 쌍의 id


def test_trim_window_keeps_at_least_newest_pair():
    """단일 쌍이 예산을 넘는 극단 케이스에도 최소 1쌍은 유지한다."""
    pairs = [{"id": 1, "user": "a" * 100, "assistant": "a" * 100}]
    kept, new_start = memory.trim_window(pairs, budget_tokens=10, tokenizer=FakeTokenizer())
    assert len(kept) == 1
    assert new_start is None


def test_trim_window_empty_pairs():
    kept, new_start = memory.trim_window([], budget_tokens=100, tokenizer=None)
    assert kept == []
    assert new_start is None
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.memory'`

- [ ] **Step 3: 구현**

`Core/memory.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/memory.py
# 토큰 예산 기반 대화 윈도우 관리 + 롤링 요약(장기기억)
#
# DB 커넥션(MySQLManager), 토크나이저, LLM 호출 함수는 전부 인자로 주입받는다.
# Core.llm_handler를 임포트하지 않으므로 순환 참조가 없고, 테스트에서 fake로
# 대체할 수 있다.
# ──────────────────────────────────────────────────────────────────────────────
import re
import Core.server_config as server_config

# 토크나이저 미로드 시 근사치 (한국어 기준 대략 2.5글자 = 1토큰, 보수적으로 잡음)
CHARS_PER_TOKEN = 2.5


def estimate_tokens(text, tokenizer=None) -> int:
    """텍스트의 토큰 수를 추정한다. 토크나이저가 없으면 글자수 근사치 폴백."""
    if not text:
        return 0
    if tokenizer is not None:
        try:
            return len(tokenizer.encode(text))
        except Exception:
            pass
    return int(len(text) / CHARS_PER_TOKEN) + 1


def _pair_tokens(pair, tokenizer=None) -> int:
    return (estimate_tokens(pair.get("user") or "", tokenizer)
            + estimate_tokens(pair.get("assistant") or "", tokenizer))


def trim_window(pairs, budget_tokens, tokenizer=None):
    """예산 초과 시 오래된 쌍부터 잘라 예산의 절반 이하로 줄인다.

    한 번에 여러 쌍을 잘라내므로 다음 오버플로까지 윈도우 시작점이 고정되어
    llama.cpp의 KV 캐시 프리픽스 재사용이 유지된다. (매 턴 1쌍씩 미는
    슬라이딩 방식은 매 턴 캐시를 깨뜨린다.)

    Args:
        pairs: [{"id": int, "user": str, "assistant": str}] — id 오름차순
        budget_tokens: 히스토리에 허용된 토큰 예산
    Returns:
        (남길 pairs, 새 window_start_log_id 또는 None(변경 없음))
        새 경계는 "마지막으로 버려진 쌍의 id"이다. (id > 경계 가 곧 윈도우)
    """
    if not pairs:
        return [], None

    total = sum(_pair_tokens(p, tokenizer) for p in pairs)
    if total <= budget_tokens:
        return pairs, None

    target = budget_tokens // 2
    kept = list(pairs)
    last_dropped_id = None
    while len(kept) > 1 and total > target:
        dropped = kept.pop(0)
        last_dropped_id = dropped["id"]
        total -= _pair_tokens(dropped, tokenizer)
    return kept, last_dropped_id


def pairs_to_messages(pairs):
    """로그 쌍 목록을 role이 분리된 메시지 배열로 변환한다."""
    messages = []
    for p in pairs:
        messages.append({"role": "user", "content": p["user"]})
        messages.append({"role": "assistant", "content": p["assistant"]})
    return messages
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: 8 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/memory.py tests/test_memory.py
git commit -m "feat: add token estimation and chunk-based window trimming"
```

---

### Task 3: memory.py — 요약 프롬프트 빌더와 검증

**Files:**
- Modify: `Core/memory.py`
- Test: `tests/test_memory.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_memory.py`에 추가:

```python
# ── 요약 프롬프트 / 검증 ─────────────────────────────────────────

def test_build_summary_messages_contains_old_summary_and_dialog():
    msgs = memory.build_summary_messages(
        "- 사용자는 고양이를 키운다",
        [{"id": 1, "user": "안녕", "assistant": "반가워요"}],
    )
    assert msgs[0]["role"] == "system"
    assert "캐릭터 자아를 버리고" in msgs[0]["content"]
    assert "[기존 요약]" in msgs[1]["content"]
    assert "- 사용자는 고양이를 키운다" in msgs[1]["content"]
    assert "[새로 밀려난 대화]" in msgs[1]["content"]
    assert "user: 안녕" in msgs[1]["content"]
    assert "assistant: 반가워요" in msgs[1]["content"]


def test_build_summary_messages_handles_empty_old_summary():
    msgs = memory.build_summary_messages("", [{"id": 1, "user": "a", "assistant": "b"}])
    assert "(없음)" in msgs[1]["content"]


def test_validate_summary_rejects_empty():
    assert memory.validate_summary("", 600, None) is False
    assert memory.validate_summary("   ", 600, None) is False
    assert memory.validate_summary(None, 600, None) is False


def test_validate_summary_rejects_over_length():
    """상한(여유 20% 포함)을 넘는 요약은 거부한다."""
    long_text = "가" * 100  # FakeTokenizer 기준 100토큰
    assert memory.validate_summary(long_text, 50, FakeTokenizer()) is False


def test_validate_summary_rejects_dialog_remnants():
    """대화체 잔재(user:/assistant: 줄)가 있으면 요약 실패로 본다."""
    assert memory.validate_summary("- 좋은 요약\nuser: 안녕", 600, None) is False
    assert memory.validate_summary("Assistant: 네네", 600, None) is False


def test_validate_summary_accepts_bullet_summary():
    good = "- 사용자는 고양이를 키운다\n- 사용자의 생일은 6월이다"
    assert memory.validate_summary(good, 600, FakeTokenizer()) is True
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: 새 테스트들 FAIL — `AttributeError: module 'Core.memory' has no attribute 'build_summary_messages'`

- [ ] **Step 3: 구현**

`Core/memory.py`에 추가 (CHARS_PER_TOKEN 아래):

```python
SUMMARY_SYSTEM_PROMPT = (
    "[시스템: 대화 기록 요약 엔진]\n"
    "당신은 캐릭터 자아를 버리고 오직 대화 기록을 요약하는 엔진입니다.\n\n"
    "[절대 규칙]\n"
    "1. 반드시 '- '로 시작하는 개조식 불릿 목록만 출력하십시오.\n"
    "2. 3인칭 사실 서술만 사용하십시오. 감상, 인사말, 캐릭터 말투를 절대 포함하지 마십시오.\n"
    "3. [기존 요약]의 내용에 [새로 밀려난 대화]의 내용을 병합해 갱신된 요약 하나를 출력하십시오.\n"
    "4. 사용자의 인적 사항, 취향, 약속, 중요한 사건은 반드시 유지하고, 사소한 잡담은 버리십시오.\n"
    "5. 요약문 외에는 어떠한 텍스트도 출력하지 마십시오.\n"
)

# 요약 결과에 남은 대화체 잔재 감지 (줄 시작의 user:/assistant:)
_DIALOG_REMNANT_PATTERN = re.compile(r"^\s*(user|assistant)\s*:", re.IGNORECASE | re.MULTILINE)
```

함수 추가 (`pairs_to_messages` 아래):

```python
def build_summary_messages(old_summary, pairs):
    """기존 요약과 밀려난 대화 쌍으로 요약 갱신 요청 메시지를 만든다."""
    lines = []
    for p in pairs:
        lines.append(f"user: {p['user']}")
        lines.append(f"assistant: {p['assistant']}")
    user_content = (
        f"[기존 요약]\n{(old_summary or '').strip() or '(없음)'}\n\n"
        f"[새로 밀려난 대화]\n" + "\n".join(lines)
    )
    return [
        {"role": "system", "content": SUMMARY_SYSTEM_PROMPT},
        {"role": "user", "content": user_content},
    ]


def validate_summary(text, max_tokens, tokenizer=None) -> bool:
    """요약 결과가 반영할 만한지 검증한다. 탈락 시 기존 요약을 유지해야 한다."""
    if not text or not text.strip():
        return False
    if estimate_tokens(text, tokenizer) > max_tokens * 1.2:  # 약간의 여유 허용
        return False
    if _DIALOG_REMNANT_PATTERN.search(text):
        return False
    return True
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/memory.py tests/test_memory.py
git commit -m "feat: add rolling summary prompt builder and validation"
```

---

### Task 4: sql.py — memoryState 테이블과 로그 범위 조회

**Files:**
- Modify: `Core/sql.py` (`MySQLManager` 클래스, `fetch_recent_logs` 아래에 추가)

DB 글루 코드라 단위 테스트는 없다(오케스트레이션은 Task 5에서 FakeDB로 검증). import 가능 여부와 기존 테스트 통과로 확인한다.

- [ ] **Step 1: 구현**

`Core/sql.py`의 `feedback_call` 메서드 **앞**에 추가:

```python
    # ─────────────────────────────────────────────────────────────
    # 대화 기억(memoryState) 관련 메서드
    # ─────────────────────────────────────────────────────────────
    _MEMORY_STATE_DEFAULT = {"window_start_log_id": 0, "summary": "", "last_summary_log_id": 0}

    def ensure_memory_state(self):
        """memoryState 테이블과 기본 행(id=1)을 자동 생성한다. 이미 있으면 무시."""
        cur = self._cursor(dictionary=False)
        if cur is None:
            return
        try:
            cur.execute("""
                CREATE TABLE IF NOT EXISTS memoryState (
                    id INT PRIMARY KEY,
                    window_start_log_id INT DEFAULT 0,
                    summary TEXT,
                    last_summary_log_id INT DEFAULT 0,
                    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                );
            """)
            cur.execute(
                "INSERT IGNORE INTO memoryState (id, window_start_log_id, summary, last_summary_log_id) "
                "VALUES (1, 0, '', 0);"
            )
            self.connection.commit()
            cur.close()
        except Error as e:
            print(f"❌ memoryState 초기화 실패: {e}")
        finally:
            self.close()

    def fetch_memory_state(self):
        """윈도우 경계와 요약 상태를 조회한다. 실패 시 안전한 기본값을 돌려준다."""
        cur = self._cursor(dictionary=True)
        if cur is None:
            return dict(self._MEMORY_STATE_DEFAULT)
        try:
            cur.execute(
                "SELECT window_start_log_id, summary, last_summary_log_id "
                "FROM memoryState WHERE id = 1;"
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            if row:
                return row
        except Error as e:
            print(f"❌ memoryState 조회 실패: {e}")
            self.close()
        return dict(self._MEMORY_STATE_DEFAULT)

    def update_memory_window_start(self, log_id: int):
        cur = self._cursor(dictionary=False)
        if cur is None:
            return
        try:
            cur.execute(
                "UPDATE memoryState SET window_start_log_id = %s WHERE id = 1;",
                (int(log_id),),
            )
            self.connection.commit()
            cur.close()
        except Error as e:
            print(f"❌ memoryState 경계 갱신 실패: {e}")
        finally:
            self.close()

    def update_memory_summary(self, summary: str, last_log_id: int):
        cur = self._cursor(dictionary=False)
        if cur is None:
            return
        try:
            cur.execute(
                "UPDATE memoryState SET summary = %s, last_summary_log_id = %s WHERE id = 1;",
                (summary, int(last_log_id)),
            )
            self.connection.commit()
            cur.close()
        except Error as e:
            print(f"❌ memoryState 요약 갱신 실패: {e}")
        finally:
            self.close()

    def fetch_logs_after(self, log_id: int):
        """id > log_id 인 대화 쌍을 오래된 순으로 가져온다. 응답 없는 행은 제외."""
        cur = self._cursor(dictionary=True)
        if cur is None:
            return []
        try:
            cur.execute("""
                SELECT id, user, assistant FROM logs
                WHERE id > %s AND assistant IS NOT NULL AND assistant != ''
                ORDER BY id ASC;
            """, (int(log_id),))
            rows = cur.fetchall()
            cur.close()
            self.close()
            return rows
        except Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []

    def fetch_logs_between(self, start_exclusive: int, end_inclusive: int):
        """start < id <= end 범위의 대화 쌍(요약 대상)을 오래된 순으로 가져온다."""
        cur = self._cursor(dictionary=True)
        if cur is None:
            return []
        try:
            cur.execute("""
                SELECT id, user, assistant FROM logs
                WHERE id > %s AND id <= %s AND assistant IS NOT NULL AND assistant != ''
                ORDER BY id ASC;
            """, (int(start_exclusive), int(end_inclusive)))
            rows = cur.fetchall()
            cur.close()
            self.close()
            return rows
        except Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []
```

- [ ] **Step 2: import 및 기존 테스트 확인**

Run: `python -c "from Core.sql import MySQLManager; print('ok')"`
Expected: `ok`

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS (기존 테스트 포함)

- [ ] **Step 3: 커밋**

```bash
git add Core/sql.py
git commit -m "feat: add memoryState table and log range queries to MySQLManager"
```

---

### Task 5: memory.py — 오케스트레이션 (fetch_chat_context / run_pending_summary)

**Files:**
- Modify: `Core/memory.py`
- Test: `tests/test_memory.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_memory.py`에 추가:

```python
# ── 오케스트레이션 ───────────────────────────────────────────────

class FakeDB:
    def __init__(self, state=None, logs=None):
        self.state = state or {"window_start_log_id": 0, "summary": "", "last_summary_log_id": 0}
        self.logs = logs or []
        self.window_updates = []
        self.summary_updates = []

    def fetch_memory_state(self):
        return dict(self.state)

    def fetch_logs_after(self, log_id):
        return [dict(l) for l in self.logs if l["id"] > log_id]

    def fetch_logs_between(self, start_exclusive, end_inclusive):
        return [dict(l) for l in self.logs if start_exclusive < l["id"] <= end_inclusive]

    def update_memory_window_start(self, log_id):
        self.window_updates.append(log_id)
        self.state["window_start_log_id"] = log_id

    def update_memory_summary(self, summary, last_log_id):
        self.summary_updates.append((summary, last_log_id))
        self.state["summary"] = summary
        self.state["last_summary_log_id"] = last_log_id


def test_fetch_chat_context_under_budget_keeps_boundary(monkeypatch):
    """예산 이내면 경계 갱신이 없어야 한다 (매 턴 캐시 유지의 핵심)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    db = FakeDB(
        state={"window_start_log_id": 0, "summary": "- 옛 기억", "last_summary_log_id": 0},
        logs=_pairs(3),  # 24토큰 < 예산 100
    )
    messages, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.window_updates == []
    assert len(messages) == 6  # 3쌍 × user/assistant
    assert messages[0] == {"role": "user", "content": "aaaa"}
    assert summary == "- 옛 기억"


def test_fetch_chat_context_over_budget_advances_boundary(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    db = FakeDB(logs=_pairs(10))  # 80토큰 > 예산 40 → target 20 → 2쌍 유지
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.window_updates == [8]
    assert len(messages) == 4


def test_fetch_chat_context_summary_disabled_returns_empty_summary(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    db = FakeDB(state={"window_start_log_id": 0, "summary": "- 기억", "last_summary_log_id": 0},
                logs=_pairs(2))
    _, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert summary == ""


def test_run_pending_summary_updates_on_valid_output(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    db = FakeDB(
        state={"window_start_log_id": 5, "summary": "", "last_summary_log_id": 0},
        logs=_pairs(10),
    )
    calls = {}

    def fake_llm(messages, max_tokens):
        calls["messages"] = messages
        calls["max_tokens"] = max_tokens
        return "- 사용자는 고양이를 키운다"

    ok = memory.run_pending_summary(db, FakeTokenizer(), fake_llm)
    assert ok is True
    assert db.summary_updates == [("- 사용자는 고양이를 키운다", 5)]
    assert calls["max_tokens"] == 600
    assert "[새로 밀려난 대화]" in calls["messages"][1]["content"]


def test_run_pending_summary_keeps_old_summary_on_invalid_output(monkeypatch):
    """검증 탈락 시 last_summary_log_id를 올리지 않아 다음에 재시도된다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    db = FakeDB(state={"window_start_log_id": 5, "summary": "- 옛 기억", "last_summary_log_id": 0},
                logs=_pairs(10))
    ok = memory.run_pending_summary(db, FakeTokenizer(), lambda m, t: "user: 대화체 잔재")
    assert ok is False
    assert db.summary_updates == []


def test_run_pending_summary_noop_when_nothing_pending(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    db = FakeDB(state={"window_start_log_id": 5, "summary": "", "last_summary_log_id": 5})
    called = []
    ok = memory.run_pending_summary(db, None, lambda m, t: called.append(1))
    assert ok is False
    assert called == []


def test_run_pending_summary_noop_when_disabled(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    db = FakeDB(state={"window_start_log_id": 5, "summary": "", "last_summary_log_id": 0},
                logs=_pairs(10))
    ok = memory.run_pending_summary(db, None, lambda m, t: "- 요약")
    assert ok is False
    assert db.summary_updates == []


def test_run_pending_summary_survives_llm_exception(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    db = FakeDB(state={"window_start_log_id": 5, "summary": "", "last_summary_log_id": 0},
                logs=_pairs(10))

    def boom(messages, max_tokens):
        raise RuntimeError("LLM down")

    ok = memory.run_pending_summary(db, None, boom)
    assert ok is False
    assert db.summary_updates == []
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: 새 테스트 FAIL — `AttributeError: ... 'fetch_chat_context'`

- [ ] **Step 3: 구현**

`Core/memory.py` 끝에 추가:

```python
def fetch_chat_context(db, tokenizer, context_tokens):
    """채팅에 넣을 (히스토리 메시지, 요약문)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다.
    장기기억이 꺼져 있으면 요약문은 빈 문자열이다.

    Args:
        db: MySQLManager (fetch_memory_state/fetch_logs_after/update_memory_window_start 제공)
        tokenizer: transformers 토크나이저 또는 None
        context_tokens: 모델 컨텍스트 길이
    """
    state = db.fetch_memory_state()
    pairs = db.fetch_logs_after(state["window_start_log_id"])
    budget = int(context_tokens * server_config.LLM.HISTORY_BUDGET_RATIO)

    kept, new_start = trim_window(pairs, budget, tokenizer)
    if new_start is not None:
        db.update_memory_window_start(new_start)
        print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    summary = (state.get("summary") or "").strip()
    if not server_config.LLM.MEMORY_SUMMARY_ENABLE:
        summary = ""
    return pairs_to_messages(kept), summary


def run_pending_summary(db, tokenizer, llm_call):
    """윈도우에서 밀려났지만 아직 요약에 반영 안 된 로그를 요약해 상태를 갱신한다.

    채팅 응답 전송 후 백그라운드 스레드에서 호출된다. 실패해도 기존 요약과
    last_summary_log_id가 유지되어 다음 트리밍 때 자동 재시도된다.

    Args:
        llm_call: callable(messages, max_tokens) -> str
    Returns:
        bool: 요약이 갱신되었는지
    """
    if not server_config.LLM.MEMORY_SUMMARY_ENABLE:
        return False

    state = db.fetch_memory_state()
    start = state["last_summary_log_id"]
    end = state["window_start_log_id"]
    if end <= start:
        return False

    pairs = db.fetch_logs_between(start, end)
    if not pairs:
        # 해당 구간에 요약할 로그가 없으면 경계만 맞춰 재시도 루프를 막는다.
        db.update_memory_summary(state.get("summary") or "", end)
        return False

    messages = build_summary_messages(state.get("summary") or "", pairs)
    max_tokens = server_config.LLM.SUMMARY_MAX_TOKENS
    try:
        result = llm_call(messages, max_tokens)
    except Exception as e:
        print(f"⚠️ 요약 생성 실패(다음 기회에 재시도): {e}")
        return False

    if not validate_summary(result, max_tokens, tokenizer):
        print("⚠️ 요약 검증 탈락(기존 요약 유지, 다음 기회에 재시도)")
        return False

    db.update_memory_summary(result.strip(), pairs[-1]["id"])
    print(f"🧠 [장기기억 갱신] log id {pairs[-1]['id']}까지 요약 반영 완료")
    return True
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_memory.py -v`
Expected: 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/memory.py tests/test_memory.py
git commit -m "feat: add chat context fetch and background summary orchestration"
```

---

### Task 6: llm_handler — 요약 주입과 요약 전용 LLM 호출

**Files:**
- Modify: `Core/llm_handler.py:76` (`_build_chat_messages`), `:118` (system content), `:298-310` (`generate_llm_response`), 파일 끝 근처에 `run_summary_request` 추가
- Test: `tests/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llm_handler.py`에 추가:

```python
def test_build_chat_messages_injects_summary_into_system(monkeypatch):
    """롤링 요약은 시스템 메시지 끝에 [과거 대화 요약] 블록으로 붙어야 한다.
    (요약은 트리밍 턴에만 바뀌므로 system에 넣어도 평상시 KV 캐시가 유지된다)"""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나 {userName} {characterName}")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")

    # has_image=True 로 RAG(웹 검색) 경로를 우회한다
    messages = llm_handler._build_chat_messages(
        "안녕", [], "", None, has_image=True, summary="- 사용자는 고양이를 키운다"
    )

    system = messages[0]
    assert system["role"] == "system"
    assert "[과거 대화 요약]" in system["content"]
    assert system["content"].rstrip().endswith("- 사용자는 고양이를 키운다")


def test_build_chat_messages_no_summary_block_when_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나 {userName} {characterName}")
    messages = llm_handler._build_chat_messages("안녕", [], "", None, has_image=True, summary="")
    assert "[과거 대화 요약]" not in messages[0]["content"]


def test_run_summary_request_uses_no_think_and_low_temperature(monkeypatch):
    """요약 요청은 think 끔 + 낮은 temperature + 토큰 상한으로 나가야 한다."""
    import json as _json
    captured = {}

    def fake_call(data, files=None):
        captured.update(_json.loads(data["request_json"]))
        return {"choices": [{"message": {"content": "- 요약 결과"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    result = llm_handler.run_summary_request(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}], 600
    )

    assert result == "- 요약 결과"
    assert captured["no_think"] is True
    assert captured["temperature"] == 0.2
    assert captured["max_response_tokens"] == 600
    assert captured["stream"] is False
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 새 테스트 FAIL — `_build_chat_messages() got an unexpected keyword argument 'summary'`

- [ ] **Step 3: 구현**

`Core/llm_handler.py:76` 시그니처 변경:

```python
def _build_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, summary=""):
```

`llm_handler.py:118`의 `final_system_content` 조립 직후에 요약 주입 추가:

```python
    final_system_content = f"{base_system_content}{user_info_str}"

    # 장기기억(롤링 요약) 주입: 요약은 트리밍 턴에만 바뀌므로 system에 넣어도
    # 평상시 턴에는 KV 캐시 프리픽스가 유지된다.
    if summary:
        final_system_content += f"\n\n[과거 대화 요약]\n{summary}"
```

`generate_llm_response`(298행) 시그니처에 `summary: str = ""` 추가:

```python
def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, user_info: dict = None, use_think: bool = False, summary: str = ""):
```

CHAT 분기(308행)의 호출 변경:

```python
        messages = _build_chat_messages(user_input, recent_conversation, emotion, user_info, has_image=has_image, summary=summary)
```

파일 끝(`generate_llm_response` 뒤)에 요약 전용 호출 추가:

```python
def run_summary_request(messages, max_tokens: int) -> str:
    """롤링 요약 전용 LLM 호출. 페르소나 억제를 위해 think 끔 + 낮은 temperature."""
    req_dict = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_response_tokens": int(max_tokens),
        "temperature": 0.2,
        "no_think": True,
        "stop": ["<end_of_turn>", "<eos>", "<|endoftext|>", "user:", "<turn|>", "<|turn>", "<|/think|>", "<|tool_response>"]
    }
    data = {"request_json": json.dumps(req_dict)}
    with model_lock:
        response = _call_llama_server(data)
    return _strip_reasoning_tags(response["choices"][0]["message"]["content"].strip())
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/llm_handler.py tests/test_llm_handler.py
git commit -m "feat: inject rolling summary into system prompt and add summary LLM call"
```

---

### Task 7: sql.py — serverSettings 쿼리를 memory_summary_enable로 교체

**Files:**
- Modify: `Core/sql.py:195` (`fetch_server_settings`), `:233` (`fetch_llm_settings`), `:306-352` (`insert_default_server_settings`), `:382-415` (`_fix_schema`), `:427-509` (`save_command`)

- [ ] **Step 1: fetch_server_settings 교체 (195행)**

```python
            cur.execute("SELECT memory_summary_enable FROM serverSettings LIMIT 1;")
```

- [ ] **Step 2: fetch_llm_settings 쿼리의 `commu_log_interval, \` (233행) 교체**

```python
                    SELECT memory_summary_enable, \
```

- [ ] **Step 3: insert_default_server_settings 교체**

컬럼 목록(308행 근처)에서 `commu_log_interval` → `memory_summary_enable`:

```python
                      INSERT INTO serverSettings \
                      (id, memory_summary_enable, character_concept, command_feedback, command_search, character_name, \
```

values(322행 근처)에서 `server_config.LLM.COMMU_LOG_INTERVAL,` → :

```python
                    1 if server_config.LLM.MEMORY_SUMMARY_ENABLE else 0,
```

에러 재시도 조건(358행 근처) `if e.errno == 1054:` → `if e.errno in (1054, 1364):`
(1364 = Field doesn't have a default value — 컬럼을 INSERT 목록에서 뺐을 때 남은
`commu_log_interval`이 NOT NULL이면 발생할 수 있어 스키마 보정으로 잡는다)

- [ ] **Step 4: _fix_schema에 보정 추가 (tts_enable 보정 아래, 410행 근처)**

```python
            # 3. 장기기억 토글 컬럼 추가 + 구 갯수 컬럼에 기본값 보장
            try:
                cur.execute("ALTER TABLE serverSettings ADD COLUMN memory_summary_enable TINYINT(1) DEFAULT 1;")
            except Exception:
                pass
            try:
                cur.execute("ALTER TABLE serverSettings MODIFY COLUMN commu_log_interval INT DEFAULT 10;")
            except Exception:
                pass
```

- [ ] **Step 5: save_command 교체**

컬럼 목록(429행 근처): `commu_log_interval` → `memory_summary_enable`
UPDATE 절(442행 근처): `commu_log_interval = VALUES(commu_log_interval), \` → `memory_summary_enable = VALUES(memory_summary_enable), \`
values(476행 근처): `server_config.LLM.COMMU_LOG_INTERVAL,` → `1 if server_config.LLM.MEMORY_SUMMARY_ENABLE else 0,`
에러 재시도 errno(519행 근처): `(1265, 1366, 1054)` → `(1265, 1366, 1054, 1364)`

- [ ] **Step 6: 확인 및 커밋**

Run: `python -c "from Core.sql import MySQLManager; print('ok')"` → `ok`
Run: `python -m pytest tests/ -v` → 전체 PASS

```bash
git add Core/sql.py
git commit -m "feat: replace commu_log_interval with memory_summary_enable in serverSettings queries"
```

---

### Task 8: ws_server — handle_chat 배선과 백그라운드 요약

**Files:**
- Modify: `Ui/ws_server.py:36-41` (임포트), `:234-241` (`init_server_settings`), `:692-710` (`handle_chat` 컨텍스트 조회), `:738-750` (응답 후 요약 트리거)

- [ ] **Step 1: 임포트 추가 (38행 근처)**

기존:
```python
from Core.llm_handler import generate_llm_response, InputTypeValue, init_tokenizer
```
아래에 추가:
```python
import Core.llm_handler as llm_handler
import Core.memory as memory
```
(`llm_handler.GLOBAL_TOKENIZER`는 `init_tokenizer()`가 갱신하는 모듈 전역이라 모듈 참조로 읽어야 한다)

- [ ] **Step 2: init_server_settings 교체 (234-241행)**

```python
def init_server_settings():
    try:
        db = MySQLManager()
        settings = db.fetch_server_settings()
        server_config.LLM.MEMORY_SUMMARY_ENABLE = bool(int(settings.get("memory_summary_enable", 1)))
        db.ensure_memory_state()
        db.close()
    except Exception:
        pass
```

- [ ] **Step 3: handle_chat 컨텍스트 조회 교체 (692-694행)**

기존:
```python
    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = MySQLManager()
    recent_logs = await asyncio.to_thread(db.fetch_recent_logs)
```
교체:
```python
    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = MySQLManager()
    try:
        context_tokens = int(getattr(server_config.LLM, "CONTEXT", 4096))
    except (ValueError, TypeError):
        context_tokens = 4096
    recent_logs, past_summary = await asyncio.to_thread(
        memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, context_tokens
    )
```

- [ ] **Step 4: generate_llm_response 호출에 summary 전달 (702-710행)**

`process_chat()` 안의 호출에 `summary=past_summary` 추가:

```python
        llm_out = generate_llm_response(
            user_input=text,
            recent_conversation=recent_logs,
            inputType=InputTypeValue.CHAT,
            emotion="Neutral" if is_emotion else "",
            image_paths=valid_paths,
            user_info=user_info,
            use_think=use_think,
            summary=past_summary
        )
```

- [ ] **Step 5: 응답 전송 후 백그라운드 요약 트리거**

`handle_chat`의 `chat_result` 전송 try/except 블록(738-750행) **바로 뒤**, 바깥 `except Exception as e:` 앞에 추가:

```python
        # 윈도우에서 밀려난 대화가 있으면 백그라운드에서 롤링 요약 갱신
        if server_config.LLM.MEMORY_SUMMARY_ENABLE:
            threading.Thread(
                target=memory.run_pending_summary,
                args=(MySQLManager(), llm_handler.GLOBAL_TOKENIZER, llm_handler.run_summary_request),
                daemon=True,
            ).start()
```

- [ ] **Step 6: 확인 및 커밋**

Run: `python -c "import Ui.ws_server; print('ok')"` → `ok`
Run: `python -m pytest tests/ -v` → 전체 PASS

```bash
git add Ui/ws_server.py
git commit -m "feat: wire token-based memory and background summary into chat flow"
```

---

### Task 9: server_control — 설정 로드 교체

**Files:**
- Modify: `Ui/server_control.py:66-74`

- [ ] **Step 1: init_server_settings 내부 교체**

기존(67-74행):
```python
        settings = db.fetch_server_settings()
        # 통신 로그 관련 설정 반영
        server_config.LLM.COMMU_LOG_TIME = bool(settings.get("commu_log_time", 0))
        server_config.LLM.COMMU_LOG_INTERVAL = int(settings.get("commu_log_interval", 10))

        print(
            f"✅ 서버 설정 로드: commu_log_time={server_config.LLM.COMMU_LOG_TIME}, "
            f"commu_log_interval={server_config.LLM.COMMU_LOG_INTERVAL}"
        )
```
교체:
```python
        settings = db.fetch_server_settings()
        # 장기기억(롤링 요약) 사용 여부 반영
        server_config.LLM.MEMORY_SUMMARY_ENABLE = bool(int(settings.get("memory_summary_enable", 1)))

        print(
            f"✅ 서버 설정 로드: memory_summary_enable={server_config.LLM.MEMORY_SUMMARY_ENABLE}"
        )
```
(`COMMU_LOG_TIME`은 fetch_server_settings가 더 이상 돌려주지 않는 유령 설정이라 함께 제거)

- [ ] **Step 2: 확인 및 커밋**

Run: `python -m pytest tests/test_server_control.py -v` → PASS

```bash
git add Ui/server_control.py
git commit -m "refactor: load memory_summary_enable instead of commu_log settings"
```

---

### Task 10: controllers — 설정 load/save 교체

**Files:**
- Modify: `Ui/controllers.py:727` (load), `:839` (save)

- [ ] **Step 1: load 교체 (727행)**

기존:
```python
        set_spin("CommuLogSpinBox", data.get("COMMU_LOG_INTERVAL", data.get("commu_log_interval")))
```
교체:
```python
        set_radio(("MemorySummaryButtonYes", "MemorySummaryNo"),
                  data.get("MEMORY_SUMMARY_ENABLE", data.get("memory_summary_enable", True)))
```

- [ ] **Step 2: save 교체 (839행)**

기존:
```python
            "COMMU_LOG_INTERVAL": get_spin("CommuLogSpinBox"),
```
교체:
```python
            "MEMORY_SUMMARY_ENABLE": get_radio("MemorySummaryButtonYes", "MemorySummaryNo", True),
```

- [ ] **Step 3: 확인 및 커밋**

Run: `python -m pytest tests/test_controllers.py -v` → PASS

```bash
git add Ui/controllers.py
git commit -m "refactor: replace commu log spinbox binding with memory summary radio"
```

---

### Task 11: .ui 파일 — 스핀박스를 장기기억 라디오로 교체

**Files:**
- Modify: `Ui/untitled.ui:467-511` (레이아웃 스타일), `Ui/untitled_back.ui:615-656` (절대좌표 스타일)

- [ ] **Step 1: untitled.ui 교체**

467-511행의 두 `<item>` 블록(`CommuLogLabel`, `CommuLogSpinBox`)을 통째로 다음으로 교체
(같은 `llmOutputRowLayout` 안, `LLMOutputSpinBox` item 뒤):

```xml
            <item>
<widget class="QLabel" name="MemorySummaryLabel">
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;오래되어 밀려난 대화를 요약해서 기억합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="text">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p align=&quot;center&quot;&gt;&lt;span style=&quot; font-size:11pt;&quot;&gt;장기기억(요약)&lt;/span&gt;&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
            </widget>
</item>
<item>
<widget class="QWidget" name="MemorySummaryGroup" native="true">
             <layout class="QHBoxLayout" name="memorySummaryYesNoLayout">
              <item>
               <widget class="QRadioButton" name="MemorySummaryButtonYes">
                <property name="toolTip">
                 <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;장기기억을 사용합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
                </property>
                <property name="text">
                 <string>네</string>
                </property>
                <property name="checkable">
                 <bool>true</bool>
                </property>
                <property name="checked">
                 <bool>true</bool>
                </property>
               </widget>
              </item>
              <item>
               <widget class="QRadioButton" name="MemorySummaryNo">
                <property name="toolTip">
                 <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;장기기억을 끕니다. 밀려난 대화는 잊습니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
                </property>
                <property name="text">
                 <string>아니오</string>
                </property>
                <property name="checkable">
                 <bool>true</bool>
                </property>
               </widget>
              </item>
             </layout>
</widget>
</item>
```

- [ ] **Step 2: untitled_back.ui 교체**

615-656행의 `CommuLogLabel`(QLabel)과 `CommuLogSpinBox`(QSpinBox) 위젯 블록을 다음으로 교체
(절대좌표 스타일 — 같은 자리 x395/x530, y100 사용, `CommuLogTimeGroup` 라디오 패턴을 따름):

```xml
            <widget class="QLabel" name="MemorySummaryLabel">
             <property name="geometry">
              <rect>
               <x>395</x>
               <y>100</y>
               <width>121</width>
               <height>31</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;오래되어 밀려난 대화를 요약해서 기억합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="text">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p align=&quot;center&quot;&gt;&lt;span style=&quot; font-size:11pt;&quot;&gt;장기기억(요약)&lt;/span&gt;&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
            </widget>
            <widget class="QWidget" name="MemorySummaryGroup" native="true">
             <property name="geometry">
              <rect>
               <x>530</x>
               <y>100</y>
               <width>201</width>
               <height>31</height>
              </rect>
             </property>
             <widget class="QRadioButton" name="MemorySummaryButtonYes">
              <property name="geometry">
               <rect>
                <x>30</x>
                <y>0</y>
                <width>71</width>
                <height>31</height>
               </rect>
              </property>
              <property name="text">
               <string>네</string>
              </property>
              <property name="checkable">
               <bool>true</bool>
              </property>
              <property name="checked">
               <bool>true</bool>
              </property>
             </widget>
             <widget class="QRadioButton" name="MemorySummaryNo">
              <property name="geometry">
               <rect>
                <x>110</x>
                <y>0</y>
                <width>71</width>
                <height>31</height>
               </rect>
              </property>
              <property name="text">
               <string>아니오</string>
              </property>
             </widget>
            </widget>
```

- [ ] **Step 3: UI 로드 확인**

Run: `python -c "from PyQt5 import uic; uic.loadUiType('Ui/untitled.ui'); uic.loadUiType('Ui/untitled_back.ui'); print('ok')"`
Expected: `ok` (XML 파싱/위젯 생성 오류 없음)

- [ ] **Step 4: 커밋**

```bash
git add Ui/untitled.ui Ui/untitled_back.ui
git commit -m "feat: replace commu log spinbox with memory summary toggle in UI"
```

---

### Task 12: 구 코드 제거 (COMMU_LOG_INTERVAL, fetch_recent_logs)

**Files:**
- Modify: `Core/server_config.py` (LLM 클래스와 `_apply`), `Core/sql.py:124-165` (`fetch_recent_logs` 삭제)

- [ ] **Step 1: server_config에서 제거**

LLM 클래스에서 다음 두 줄 삭제:
```python
    # 대화 로그 설정
    COMMU_LOG_INTERVAL = 10     # (구) 갯수 기반 설정 — Task 12에서 제거 예정
```
`_apply()`에서 다음 줄 삭제:
```python
    LLM.COMMU_LOG_INTERVAL = int(data.get("COMMU_LOG_INTERVAL", 10))
```

- [ ] **Step 2: sql.py에서 fetch_recent_logs 메서드 전체 삭제 (124-165행)**

- [ ] **Step 3: 잔재 검색**

Run: `grep -rn "COMMU_LOG_INTERVAL\|fetch_recent_logs\|CommuLogSpinBox" --include="*.py" --include="*.ui" .`
Expected: 매치 없음 (`CommuLogTime` 위젯은 별개 기능이므로 남아 있어도 됨)

- [ ] **Step 4: 전체 테스트**

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py Core/sql.py
git commit -m "refactor: remove count-based history (COMMU_LOG_INTERVAL, fetch_recent_logs)"
```

---

### Task 13: 요약 품질 수동 확인 스크립트

**Files:**
- Create: `tests/manual_summary_check.py` (파일명이 `test_*`가 아니라 pytest에 수집되지 않음)

- [ ] **Step 1: 스크립트 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/manual_summary_check.py
# 실제 llama 서버로 롤링 요약 품질을 눈으로 확인하는 수동 스크립트.
# 사용법: llama 서버 기동 후  python tests/manual_summary_check.py
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys

sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))

import Core.memory as memory
import Core.llm_handler as llm_handler
import Core.server_config as server_config

SAMPLE_PAIRS = [
    {"id": 1, "user": "나 오늘 고양이 데려왔어! 이름은 모카야.",
     "assistant": "우와, 모카라니 너무 귀여운 이름이에요! 무슨 종이에요?"},
    {"id": 2, "user": "코숏이야. 회색 줄무늬. 아 그리고 다음주 화요일에 병원 예약했어.",
     "assistant": "코리안숏헤어 줄무늬라니 최고네요. 화요일 예약 잊지 않게 제가 기억해둘게요!"},
    {"id": 3, "user": "고마워. 참, 요즘 회사에서 파이썬 프로젝트 하고 있는데 스트레스야.",
     "assistant": "헉, 무리하지 마세요. 파이썬 어떤 부분이 힘든지 얘기해줄래요?"},
]

OLD_SUMMARY = "- 사용자는 서울에 산다\n- 사용자의 생일은 6월이다"


def main():
    messages = memory.build_summary_messages(OLD_SUMMARY, SAMPLE_PAIRS)
    print("=== 요약 요청 프롬프트 ===")
    print(messages[1]["content"])
    print("\n=== 모델 응답 ===")
    result = llm_handler.run_summary_request(messages, server_config.LLM.SUMMARY_MAX_TOKENS)
    print(result)
    print("\n=== 검증 결과 ===")
    ok = memory.validate_summary(result, server_config.LLM.SUMMARY_MAX_TOKENS, llm_handler.GLOBAL_TOKENIZER)
    print("PASS ✅" if ok else "FAIL ❌ (기존 요약이 유지되는 케이스)")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: pytest 미수집 확인**

Run: `python -m pytest tests/ --collect-only -q`
Expected: `manual_summary_check` 항목 없음

- [ ] **Step 3: 커밋**

```bash
git add tests/manual_summary_check.py
git commit -m "test: add manual rolling summary quality check script"
```

- [ ] **Step 4: (실서버 확인 — llama 서버가 떠 있을 때)**

Run: `python tests/manual_summary_check.py`
Expected: 개조식 불릿 요약이 출력되고 검증 PASS. 캐릭터 말투가 섞이면 `SUMMARY_SYSTEM_PROMPT`를 강화한다.
