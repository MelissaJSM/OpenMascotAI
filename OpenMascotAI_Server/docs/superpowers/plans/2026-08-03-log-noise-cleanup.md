# 서버 로그 소음 정리 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버 로그 창에서 ANSI 깨짐과 알려진 무해 소음 5종을 숨긴다 (진단 링버퍼에는 보존).

**Architecture:** 프로세스 출력 정화는 `Core/process_utils.py`의 순수 함수 `sanitize_process_output`으로 분리하고, `Ui/server_control.py::_on_output`은 Qt 의존부(`sender()`/read)만 남긴 채 바이트 처리부를 `_ingest_output`으로 추출해 테스트 진입점을 만든다. 무해 소음은 기존 `NOISY_KEYWORDS` 표시 필터에 substring 5개를 추가한다 — 필터는 링버퍼 저장 뒤에 있어 진단에 영향이 없다.

**Tech Stack:** Python 3, PyQt5(QProcess), pytest(caplog).

**스펙:** `docs/superpowers/specs/2026-08-03-log-noise-cleanup-design.md`

**중요 — 이 리포의 git 특성:** 리포 루트는 홈 디렉터리다. `git add`는 반드시 상대 경로로. `git add .`/`-A`/절대경로 금지. git 명령이 2분 타임아웃에 걸려도 커밋은 완료됐을 수 있다 — `git log -1 --oneline`로 확인.

**테스트 실행:** `python -m pytest tests/<파일> -v` (전체는 `python -m pytest tests -q`, 현재 556개).

---

### Task 1: sanitize_process_output 순수 함수

**Files:**
- Modify: `Core/process_utils.py` (파일 끝에 함수 추가, 상단 import에 `re` 추가)
- Test: `tests/test_process_utils.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_process_utils.py`의 import를 갱신하고 파일 끝에 추가:

```python
# import 줄 교체:
from Core.process_utils import is_port_free, sanitize_process_output
```

```python
def test_sanitize_strips_ansi_color_codes():
    """ANSI 색상 코드(ESC[0;93m 등)는 로그창에서 해석되지 않고 '←[0;93m'처럼
    그대로 보이므로 제거한다. 종료 시퀀스 ESC[m(파라미터 생략형)도 포함."""
    raw = b"\x1b[0;93m2026-08-03 warning text\x1b[m"
    assert sanitize_process_output(raw) == "2026-08-03 warning text"


def test_sanitize_removes_nul_bytes_from_utf16_mixed_output():
    """onnxruntime(Windows)가 UTF-16 문자열을 섞어 내보내면 UTF-8 디코딩 후
    NUL이 끼어 'w a r n i n g'처럼 글자가 벌어져 보인다 — NUL을 제거한다."""
    raw = "warning".encode("utf-16-le")
    assert sanitize_process_output(raw) == "warning"


def test_sanitize_passes_plain_utf8_through():
    raw = "한글 로그 [main] INFO: 정상 줄".encode("utf-8")
    assert sanitize_process_output(raw) == "한글 로그 [main] INFO: 정상 줄"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_process_utils.py -v`
Expected: FAIL — `ImportError: cannot import name 'sanitize_process_output'`

- [ ] **Step 3: 구현**

`Core/process_utils.py` 상단 import에 `re` 추가 (`import logging` 아래):

```python
import re
```

파일 끝에 추가:

```python
# ANSI CSI 시퀀스 (ESC [ 파라미터 중간바이트 최종바이트) — 색상 코드 등
_ANSI_CSI_RE = re.compile(r"\x1b\[[0-9;?]*[ -/]*[@-~]")


def sanitize_process_output(raw: bytes) -> str:
    """자식 프로세스 출력 바이트를 로그 표시용 텍스트로 정화한다.

    - NUL 제거: 일부 자식 프로세스(Windows의 onnxruntime 등)가 UTF-16 문자열을
      섞어 내보내면 UTF-8 디코딩 후 NUL이 끼어 글자가 벌어져 보인다.
    - ANSI CSI 제거: 색상 코드(ESC[0;93m 등)는 로그창에서 해석되지 않고
      '←[0;93m'처럼 그대로 보이며, 진단 정규식 매칭에도 방해가 된다.
    """
    text = raw.replace(b"\x00", b"").decode("utf-8", errors="ignore")
    return _ANSI_CSI_RE.sub("", text)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_process_utils.py -v`
Expected: 전부 PASS (기존 1 + 신규 3)

- [ ] **Step 5: 커밋**

```bash
git add Core/process_utils.py tests/test_process_utils.py
git commit -m "feat: 프로세스 출력 정화 함수 추가 (NUL·ANSI 제거)"
```

---

### Task 2: _on_output 배선 + NOISY_KEYWORDS 확장

**Files:**
- Modify: `Ui/server_control.py` (import ~28행, NOISY_KEYWORDS ~37-43행, `__init__`의 링버퍼 초기화 ~123-126행, `_on_finished` ~513-514행, `_on_output` ~587-619행)
- Test: `tests/test_server_control.py`

**추가 요구 (Task 1 품질 리뷰에서 이관):** `readAllStandardOutput()` 청크가 줄 중간에서 끊기면 ANSI 시퀀스·멀티바이트 문자가 쪼개져 정화가 실패한다 (실측: 기동 중 약 10% 확률로 깨진 시퀀스 1건 노출). 개행으로 끝나지 않은 꼬리를 다음 청크와 이어붙이는 per-sender 버퍼를 두고, 프로세스 종료 시 flush한다 (크래시 메시지가 개행 없이 끝나도 진단 링버퍼에 들어가야 함).

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_control.py` 끝에 추가 (파일 상단에 이미 `import logging`이 있다):

```python
# ──────────────────────────────────────────────────────────────────────────────
# _ingest_output — 출력 정화·무해 소음 표시 필터 (진단 링버퍼는 보존)
# ──────────────────────────────────────────────────────────────────────────────

def _ingest(control, caplog, raw: bytes):
    """_ingest_output에 개행 종료 바이트를 넣고 system.server_control 로거로
    나간 (levelno, message) 목록을 돌려준다. (개행 없는 조각은 버퍼링되므로
    완성된 줄로 만들어 넣는다 — 청크 경계 동작은 전용 테스트가 따로 있다.)"""
    caplog.set_level(logging.DEBUG, logger="system.server_control")
    caplog.clear()
    control._ingest_output(control.proc_llm, raw + b"\n")
    return [(r.levelno, r.getMessage()) for r in caplog.records
            if r.name == "system.server_control"]


def test_ingest_output_hides_memory_fitting_noise_but_keeps_in_ring_buffer(control, caplog):
    """메모리 피팅의 예정된 실패 줄(llama.cpp #24343)은 로그창에 표시하지 않되,
    비정상 종료 진단용 링버퍼에는 남아야 한다."""
    line = (b"0.01.140.996 E llama_init_from_model: failed to initialize the context: "
            b"Gemma4Assistant requires ctx_other to be set "
            b"(this warning is normal during memory fitting)")

    records = _ingest(control, caplog, line)

    assert records == []
    buffered = list(control._recent_output[control.proc_llm])
    assert any("requires ctx_other" in l for l in buffered)


def test_ingest_output_hides_all_known_benign_noise_lines(control, caplog):
    """스펙의 무해 소음 5종이 전부 표시에서 걸러져야 한다."""
    lines = (
        b"W srv load_model: [spec] failed to measure draft model memory: x",
        b"[W:onnxruntime:, session_state.cc:1367 onnxruntime::VerifyEachNodeIsAssignedToAnEp] Some nodes were not assigned",
        b"W load: control-looking token: 50 '' was not control-type",
        b"W load: special_eog_ids contains '' token",
    )
    for line in lines:
        assert _ingest(control, caplog, line) == [], line


def test_ingest_output_strips_ansi_from_display_and_ring_buffer(control, caplog):
    """ANSI 색상 코드는 표시·링버퍼 양쪽에서 제거된다 (진단 정규식 매칭에 유리)."""
    records = _ingest(control, caplog, b"\x1b[0;93mplain warning text\x1b[m")

    assert len(records) == 1
    assert "\x1b" not in records[0][1]
    assert "plain warning text" in records[0][1]
    buffered = list(control._recent_output[control.proc_llm])
    assert buffered and "\x1b" not in buffered[-1]


def test_ingest_output_real_error_line_still_highlighted(control, caplog):
    """무해 소음 필터가 진짜 오류 줄까지 삼키면 안 된다 — ERROR 강조 유지."""
    records = _ingest(control, caplog, b"RuntimeError: something exploded")

    assert len(records) == 1
    assert records[0][0] == logging.ERROR


def test_ingest_output_reassembles_ansi_split_across_chunks(control, caplog):
    """읽기 청크가 ANSI 시퀀스 중간에서 끊겨도(개행 전) 이어붙여 정화한다.

    회귀 재현: 청크 단위로 정화하면 쪼개진 ESC 시퀀스가 매칭되지 않아
    '←[0;9' 같은 깨진 조각이 로그창에 남는다."""
    caplog.set_level(logging.DEBUG, logger="system.server_control")
    caplog.clear()
    control._ingest_output(control.proc_llm, b"\x1b[0;9")
    assert [r for r in caplog.records if r.name == "system.server_control"] == []
    control._ingest_output(control.proc_llm, b"3mchunked line\x1b[m\n")
    msgs = [r.getMessage() for r in caplog.records if r.name == "system.server_control"]
    assert len(msgs) == 1
    assert "\x1b" not in msgs[0]
    assert "chunked line" in msgs[0]


def test_flush_pending_output_emits_unterminated_tail(control, caplog):
    """개행 없이 끝난 마지막 조각(크래시 메시지 등)은 종료 시 flush로 밀려나
    진단 링버퍼에 남아야 한다."""
    caplog.set_level(logging.DEBUG, logger="system.server_control")
    control._ingest_output(control.proc_llm, b"fatal: last words without newline")
    assert not any("last words" in l for l in control._recent_output[control.proc_llm])
    control._flush_pending_output(control.proc_llm)
    assert any("last words" in l for l in control._recent_output[control.proc_llm])
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_control.py -v -k ingest`
Expected: FAIL — `AttributeError: 'ServerControl' object has no attribute '_ingest_output'`

- [ ] **Step 3: 구현 — import와 NOISY_KEYWORDS**

`Ui/server_control.py`의 import(28행 근처)를 갱신:

```python
from Core.process_utils import (
    is_port_free, terminate_tree, force_free_port, probe_host, sanitize_process_output,
)
```

`NOISY_KEYWORDS`(37-43행 근처)를 다음으로 교체:

```python
# 로그 필터링 키워드 (불필요한 로그 제외 — 진단 링버퍼에는 원본이 보존된다)
NOISY_KEYWORDS = (
    "GET /health",
    "GET /hb/state",
    "200 OK",
    "🤖 생성 완료:",
    "📝 Prompt Tokens:",
    # 알려진 무해 소음 — 표시만 숨긴다 (스펙 2026-08-03-log-noise-cleanup)
    "requires ctx_other to be set",    # llama-server 메모리 피팅 예정 실패 (llama.cpp #24343)
    "[spec] failed to measure",        # 위 실패의 직접 결과 — draft/MTP 메모리 측정 건너뜀
    "VerifyEachNodeIsAssignedToAnEp",  # onnxruntime의 의도된 EP 배정 안내
    "control-looking token",           # Gemma 토크나이저 메타데이터 소음
    "special_eog_ids contains",        # 〃
)
```

- [ ] **Step 4: 구현 — _on_output 분리 + 청크 경계 버퍼**

`Ui/server_control.py`의 `__init__`에서 링버퍼 초기화(123-126행 근처) 바로 아래에 추가:

```python
        # 개행으로 끝나지 않은 출력 꼬리 — 다음 청크와 이어붙인다 (per-sender)
        self._pending_output = {}
```

`_on_finished`(513-514행 근처)의 `sender = self.sender()` 바로 아래에 추가:

```python
        self._flush_pending_output(sender)
```

`_on_output` 메서드(587-619행 근처) 전체를 다음 네 메서드로 교체:

```python
    def _on_output(self):
        """프로세스 표준 출력을 읽어 정화·기록한다."""
        sender = self.sender()
        if not isinstance(sender, QProcess): return
        self._ingest_output(sender, bytes(sender.readAllStandardOutput()))

    def _ingest_output(self, sender, raw: bytes):
        """프로세스 출력 바이트를 줄 단위로 모아 정화·기록한다 (테스트 진입점).

        읽기 청크가 줄 중간에서 끊기면 ANSI 시퀀스·멀티바이트 문자가 쪼개져
        정화가 실패하므로, 개행으로 끝나지 않은 꼬리는 버퍼에 두었다가 다음
        청크와 이어붙인다."""
        buf = self._pending_output.pop(sender, b"") + raw
        nl = buf.rfind(b"\n")
        if nl < 0:
            self._pending_output[sender] = buf
            return
        self._pending_output[sender] = buf[nl + 1:]
        self._log_output_lines(sender, buf[:nl + 1])

    def _flush_pending_output(self, sender):
        """종료 직전 개행 없이 남은 마지막 조각을 로그로 밀어낸다 — 크래시
        메시지가 개행 없이 끝나도 진단 링버퍼에 들어가야 한다."""
        tail = self._pending_output.pop(sender, b"")
        if tail.strip():
            self._log_output_lines(sender, tail)

    def _log_output_lines(self, sender, chunk: bytes):
        """정화(NUL/ANSI 제거)는 진단 링버퍼 저장 전에 적용한다 — 색상 코드는
        내용이 아니고, 제거된 줄이 진단 정규식 매칭에도 유리하다. 줄 자체는
        표시 필터(NOISY_KEYWORDS)와 무관하게 전부 링버퍼에 보존된다."""
        data = sanitize_process_output(chunk)
        if not data.strip(): return

        for line in data.splitlines():
            if not line.strip():
                continue

            # 진단용 링버퍼에는 노이즈 필터와 무관하게 (정화된) 줄을 저장한다
            if sender in self._recent_output:
                self._recent_output[sender].append(line)

            if any(k in line for k in NOISY_KEYWORDS):
                continue

            tz = pytz.timezone("Asia/Seoul")
            now = datetime.now(tz).strftime("[%Y-%m-%d %H:%M:%S] ")

            prefix_map = {self.proc: "[main]", self.proc_llm: "[llm-proc]", self.proc_tts: "[tts-proc]"}
            prefix = prefix_map.get(sender, "[server]")

            # 오류성 줄은 ERROR/WARNING으로 남겨 로그창에서 색으로 강조된다
            level = classify_line(line) or logging.INFO

            # LLM 관련 로그는 별도 로거 사용
            if "🔸" in line or "🔹" in line or line.startswith(("[llm]", "[LLM]")):
                logger_llm.log(level, now + line)
            else:
                logger.log(level, f"{now}{prefix} {line}")
```

(`_log_output_lines`의 내부 루프는 기존 `_on_output` 본문 그대로 — 바뀐 것은 진입 분리, 청크 버퍼, `sanitize_process_output` 적용이다.)

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/test_server_control.py -v`
Expected: 전부 PASS (기존 28 + 신규 6 = 34)

- [ ] **Step 6: 커밋**

```bash
git add Ui/server_control.py tests/test_server_control.py
git commit -m "feat: 로그창 무해 소음 숨김 + 프로세스 출력 NUL·ANSI 정화 배선"
```

---

### Task 3: 전체 검증

- [ ] **Step 1: 전체 테스트**

Run: `python -m pytest tests -q`
Expected: 전부 PASS (566개 예상: 기존 556 + Task 1 신규 4(보강 포함) + Task 2 신규 6)

- [ ] **Step 2: 임포트 스모크**

Run: `python -c "import Ui.server_control, Core.process_utils; print('OK')"`
Expected: `OK`

- [ ] **Step 3: 잔여 확인**

`git status --short`로 이번 작업 파일이 미커밋으로 남지 않았는지 확인 (관련 없는 기존 변경은 건드리지 말 것).

- [ ] **Step 4: 수동 확인 항목 보고**

사용자 실행 필요: 앱 재기동 → 이전에 보이던 5종 소음 줄과 ANSI 깨짐이 로그창에서 사라졌는지, 정상 로그(모델 로딩 진행 등)는 그대로 나오는지 확인.
