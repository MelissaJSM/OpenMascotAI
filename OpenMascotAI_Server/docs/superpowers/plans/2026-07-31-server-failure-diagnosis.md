# 서버 구동 오류 진단 로그 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버(Main/LLM/TTS) 비정상 종료 시 원인·해결·근거를 담은 `[진단]` 블록을 로그창에 ERROR로 남기고, 흐르는 출력의 오류성 줄을 실시간 강조한다. 원시 로그는 보존.

**Architecture:** Qt 무관 순수 모듈 `Core/failure_diagnosis.py`(시그니처 테이블 기반 `classify_line`/`diagnose`)를 신설하고, `Ui/server_control.py`는 프로세스별 200줄 링버퍼를 유지하다 비정상 종료 시 진단을 호출한다. 진단 경로의 어떤 실패도 기존 동작을 방해하지 않는다.

**Tech Stack:** Python 표준(re/collections/dataclasses/logging), pytest(파라미터라이즈/caplog), 기존 qapp 픽스처 관례

**스펙:** `docs/superpowers/specs/2026-07-31-server-failure-diagnosis-design.md`

**주의(리포 특성):** 홈 디렉터리가 리포 루트라 git이 느릴 수 있다(타임아웃 시 `git log --oneline -1`로 확인). `git add`는 cwd 기준 상대 경로만. 브랜치 `ui-layout-rebuild`. 테스트는 리포 루트에서 `python -m pytest tests/<파일> -v`.

---

### Task 1: `Core/failure_diagnosis.py` — 순수 진단 모듈

**Files:**
- Create: `Core/failure_diagnosis.py`
- Create: `tests/test_failure_diagnosis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_failure_diagnosis.py` 신규 작성:

```python
# Core/failure_diagnosis.py 커버: 실시간 오류 줄 분류(classify_line)와
# 비정상 종료 진단(diagnose)의 시그니처 매칭·우선순위·폴백.
import logging

import pytest

from Core.failure_diagnosis import Diagnosis, classify_line, diagnose


# ── diagnose: 시그니처별 진단 ─────────────────────────────────────────

@pytest.mark.parametrize("line,summary_part,advice_part", [
    ("mysql.connector.errors.DatabaseError: 2003: Can't connect to MySQL server",
     "MySQL", "설정 탭"),
    ("1045 (28000): Access denied for user 'lucia'@'localhost'",
     "MySQL", "설정 탭"),
    ("[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)",
     "포트 충돌", "다른 프로그램"),
    ("OSError: [Errno 98] Address already in use",
     "포트 충돌", "다른 프로그램"),
    ("ggml_vulkan: failed to allocate device memory",
     "메모리 부족", "양자화"),
    ("torch.cuda.OutOfMemoryError: CUDA out of memory",
     "메모리 부족", "양자화"),
    ("llama_model_load: error loading model: failed to load model",
     "모델 로드 실패", "다시 다운로드"),
    ("gguf_init_from_file: invalid magic characters",
     "모델 로드 실패", "다시 다운로드"),
    ("ggml_vulkan: vk::PhysicalDevice error: ErrorInitializationFailed",
     "Vulkan", "드라이버"),
    ("FileNotFoundError: [Errno 2] No such file or directory: 'Models/LLM/x.gguf'",
     "파일 누락", "필수 파일"),
    ("PermissionError: [WinError 5] Access is denied",
     "권한", "관리자"),
])
def test_diagnose_matches_signatures(line, summary_part, advice_part):
    d = diagnose("LLM", 1, ["시작 로그", line, "종료 로그"])
    assert summary_part in d.summary
    assert advice_part in d.advice
    assert any(line in ev for ev in d.evidence)


def test_diagnose_extracts_missing_module_name():
    d = diagnose("Main", 1, ["ModuleNotFoundError: No module named 'fastapi'"])
    assert "fastapi" in d.summary
    assert "pip install fastapi" in d.advice


def test_diagnose_traceback_fallback_uses_last_exception_line():
    """알려진 시그니처가 없는 traceback은 마지막 예외 줄을 요약으로 쓴다."""
    lines = [
        "Traceback (most recent call last):",
        '  File "Core/server/app.py", line 10, in boot',
        "    do_thing()",
        "RuntimeError: something exploded badly",
    ]
    d = diagnose("Main", 1, lines)
    assert "RuntimeError: something exploded badly" in d.summary
    assert any("RuntimeError" in ev for ev in d.evidence)


def test_diagnose_priority_known_signature_beats_generic_traceback():
    """traceback 안에 MySQL 에러가 있으면 일반 traceback이 아니라 MySQL 진단이 나온다."""
    lines = [
        "Traceback (most recent call last):",
        "mysql.connector.errors.DatabaseError: Can't connect to MySQL server on 'localhost'",
    ]
    d = diagnose("Main", 1, lines)
    assert "MySQL" in d.summary


def test_diagnose_exit_code_dll_missing_signed_and_unsigned():
    """QProcess는 NTSTATUS를 음수로 줄 수 있다 — 부호 정규화 확인."""
    for code in (0xC0000135, -1073741515):
        d = diagnose("LLM", code, [])
        assert "DLL" in d.summary
        assert "0xC0000135" in d.summary


def test_diagnose_exit_code_access_violation():
    d = diagnose("LLM", -1073741819, [])  # 0xC0000005
    assert "크래시" in d.summary or "접근 위반" in d.summary


def test_diagnose_fallback_collects_recent_error_lines():
    lines = ["normal line", "some FATAL thing happened", "another normal"]
    d = diagnose("TTS", 1, lines)
    assert "특정하지 못했습니다" in d.summary
    assert any("FATAL" in ev for ev in d.evidence)


def test_diagnose_fallback_without_any_error_lines():
    d = diagnose("TTS", 1, ["quiet line one", "quiet line two"])
    assert "특정하지 못했습니다" in d.summary
    assert d.advice  # 안내는 항상 존재


def test_diagnose_never_raises_on_weird_input():
    assert isinstance(diagnose("X", 0, []), Diagnosis)
    assert isinstance(diagnose("X", None if False else 999999, ["\x00\x01", " "]), Diagnosis)


# ── classify_line: 실시간 분류 ────────────────────────────────────────

@pytest.mark.parametrize("line", [
    "Traceback (most recent call last):",
    "RuntimeError: boom",
    "mysql.connector.errors.DatabaseError: Can't connect to MySQL server",
    "ModuleNotFoundError: No module named 'x'",
    "ggml_vulkan: failed to allocate device memory",
    "llama_model_load: error loading model: failed to load model",
    "OSError: [Errno 98] Address already in use",
    "CRITICAL: server crashed",
])
def test_classify_error_lines(line):
    assert classify_line(line) == logging.ERROR


def test_classify_warning_lines():
    assert classify_line("ggml_vulkan: Warning: device memory low") == logging.WARNING


@pytest.mark.parametrize("line", [
    # llama-server(b10186)·uvicorn·TTS의 정상 출력 대표 샘플 — 오탐 금지 회귀
    "llama_model_loader: loaded meta data with 38 key-value pairs",
    "print_info: n_ctx = 1024",
    "main: server is listening on http://127.0.0.1:8000 - starting the main loop",
    "srv  update_slots: all slots are idle",
    "INFO:     Uvicorn running on http://0.0.0.0:3545 (Press CTRL+C to quit)",
    "INFO:     Application startup complete.",
    "load_model: loading model 'Models/LLM/model.gguf'",
    "TTS 모델 로드 완료",
    "",
])
def test_classify_normal_lines_stay_none(line):
    assert classify_line(line) is None


def test_classify_never_raises():
    assert classify_line("\x00" * 10) in (None, logging.ERROR, logging.WARNING)
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_failure_diagnosis.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.failure_diagnosis'`

- [ ] **Step 3: 구현**

`Core/failure_diagnosis.py` 신규 작성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/failure_diagnosis.py
# 서버(Main/LLM/TTS) 출력에서 오류를 사람이 이해할 수 있는 진단으로 바꾼다.
#  - classify_line: 실시간 출력 줄의 오류성 판정 (로그창 색상 강조용)
#  - diagnose: 비정상 종료 시 최근 출력 → 원인/해결/근거 (시그니처 테이블 기반)
# Qt 무관 순수 모듈. 어떤 입력에도 예외를 던지지 않는 것이 계약이다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re
from dataclasses import dataclass, field
from typing import List, Optional, Tuple


@dataclass(frozen=True)
class Diagnosis:
    summary: str                              # 원인 한 줄 요약
    advice: str                               # 해결 안내 한 줄
    evidence: List[str] = field(default_factory=list)  # 근거 원시 줄 (최대 3개)


# ──────────────────────────────────────────────────────────────
# 시그니처 테이블 (위에서부터 첫 매칭 승리)
# ──────────────────────────────────────────────────────────────
def _rx(*patterns: str) -> Tuple[re.Pattern, ...]:
    return tuple(re.compile(p, re.IGNORECASE) for p in patterns)


_MODULE_RE = re.compile(r"ModuleNotFoundError: No module named '([^']+)'")
_TRACEBACK_RE = re.compile(r"Traceback \(most recent call last\)")
_EXCEPTION_LINE_RE = re.compile(r"^\s*[\w.]*(?:Error|Exception)\b.*:.*|^\s*[\w.]*(?:Error|Exception)\s*$")

# (패턴들, 원인 요약, 해결 안내) — 스펙의 1~8번
_RULES = (
    (_rx(r"can't connect to mysql", r"access denied for user", r"unknown database"),
     "MySQL 접속 실패",
     "설정 탭의 DB 주소·계정·비밀번호를 확인하고 MySQL 서버가 켜져 있는지 확인하세요"),
    (_rx(r"address already in use", r"error while attempting to bind", r"bind on address",
         r"\[winerror 10048\]", r"errno 10048"),
     "포트 충돌 (다른 프로그램이 포트를 점유 중)",
     "포트(3545/3546/8000/9880)를 쓰는 다른 프로그램을 종료한 뒤 다시 시작하세요"),
    (_rx(r"out of memory", r"failed to allocate", r"erroroutofdevicememory", r"memoryerror"),
     "GPU/메모리 부족",
     "GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 사용하세요"),
    (_rx(r"failed to load model", r"gguf_init_from_file", r"invalid magic",
         r"failed to open gguf"),
     "LLM 모델 로드 실패",
     "LLM 탭의 모델 경로를 확인하고, 파일이 손상됐다면 다시 다운로드하세요"),
    (_rx(r"vk::.*error", r"vulkan.*(failed|error|no device)", r"errorinitializationfailed"),
     "Vulkan GPU 초기화 실패",
     "그래픽 드라이버를 최신으로 업데이트하고 GPU 인덱스 설정을 확인하세요"),
    (_rx(r"filenotfounderror", r"no such file or directory", r"cannot find the file",
         r"지정된 파일을 찾을 수 없습니다"),
     "필요한 파일 누락",
     "근거의 경로를 확인하세요. 필수 파일이면 라이브러리 탭 → 필수 파일에서 다시 다운로드하세요"),
    (_rx(r"permissionerror", r"access is denied", r"액세스가 거부"),
     "파일 접근 권한 문제",
     "해당 파일을 쓰는 다른 프로그램(백신 포함)을 확인하거나 관리자 권한으로 실행해 보세요"),
)

# Windows NTSTATUS 종료 코드 해석 (부호 정규화 후 비교)
_EXIT_CODES = {
    0xC0000135: ("필요한 DLL 누락",
                 "VC++ 재배포 패키지를 설치하거나 필수 파일을 다시 다운로드하세요"),
    0xC0000005: ("메모리 접근 위반 (프로그램 크래시)",
                 "그래픽 드라이버와 모델 파일 상태를 확인하세요"),
    0xC000013A: ("외부에서 강제 종료됨",
                 "작업 관리자나 백신이 프로세스를 종료했는지 확인하세요"),
}

# classify_line용 오류/경고 시그니처 (보수적 — 오탐이 누락보다 나쁘다)
_LINE_ERROR_PATTERNS = _rx(
    r"Traceback \(most recent call last\)",
    r"^\s*[\w.]*(?:Error|Exception)\b\s*:",   # 예외 줄 (RuntimeError: ... 형태)
    r"\bCRITICAL\b", r"\bFATAL\b",
    r"failed to load", r"failed to allocate", r"failed to open",
    r"address already in use", r"modulenotfounderror",
    r"can't connect to mysql", r"access denied for user",
)
_LINE_WARNING_RE = re.compile(r"\bwarning\b", re.IGNORECASE)


# ──────────────────────────────────────────────────────────────
# 공개 API
# ──────────────────────────────────────────────────────────────
def classify_line(line: str) -> Optional[int]:
    """실시간 출력 줄의 오류성 판정. logging.ERROR/WARNING 또는 None(평상)."""
    try:
        if any(p.search(line) for p in _LINE_ERROR_PATTERNS):
            return logging.ERROR
        if _LINE_WARNING_RE.search(line):
            return logging.WARNING
        return None
    except Exception:
        return None


def diagnose(server_name: str, exit_code: int, recent_lines: List[str]) -> Diagnosis:
    """비정상 종료의 원인을 최근 출력에서 진단한다. 항상 Diagnosis를 돌려준다."""
    try:
        return _diagnose(server_name, exit_code, list(recent_lines))
    except Exception:
        return Diagnosis(
            summary="원인을 자동 특정하지 못했습니다",
            advice="위쪽 원시 로그의 마지막 오류 부분을 확인하세요",
        )


# ──────────────────────────────────────────────────────────────
# 내부 구현
# ──────────────────────────────────────────────────────────────
def _diagnose(server_name: str, exit_code: int, lines: List[str]) -> Diagnosis:
    # 3. 패키지 누락 — 모듈명 추출이 필요해 별도 처리 (우선순위는 표 순서대로:
    #    1 MySQL, 2 포트 다음이지만 두 규칙과 겹칠 일이 없어 앞뒤 어디든 결과 동일)
    for line in reversed(lines):
        m = _MODULE_RE.search(line)
        if m:
            module = m.group(1)
            return Diagnosis(
                summary=f"파이썬 패키지 누락: {module}",
                advice=f"pip install {module} 후 다시 시작하세요",
                evidence=[line.strip()],
            )

    # 1~2, 4~8. 일반 시그니처 (최근 줄 우선)
    for patterns, summary, advice in _RULES:
        for line in reversed(lines):
            if any(p.search(line) for p in patterns):
                return Diagnosis(summary=summary, advice=advice, evidence=[line.strip()])

    # 9. 일반 traceback — 마지막 예외 줄을 요약으로
    if any(_TRACEBACK_RE.search(line) for line in lines):
        exc_line = next(
            (line.strip() for line in reversed(lines) if _EXCEPTION_LINE_RE.match(line)),
            "",
        )
        if exc_line:
            return Diagnosis(
                summary=f"파이썬 예외 발생: {exc_line}",
                advice="근거의 예외 메시지를 확인하세요 (traceback 마지막 줄이 실제 원인입니다)",
                evidence=[exc_line],
            )

    # 10. 종료 코드 해석
    code32 = exit_code & 0xFFFFFFFF if isinstance(exit_code, int) else 0
    if code32 in _EXIT_CODES:
        summary, advice = _EXIT_CODES[code32]
        return Diagnosis(summary=f"{summary} (exit code=0x{code32:08X})", advice=advice)

    # 11. 폴백 — 마지막 오류성 줄 최대 3개를 근거로
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return Diagnosis(
        summary="원인을 자동 특정하지 못했습니다",
        advice="위쪽 원시 로그의 마지막 오류 부분을 확인하세요",
        evidence=error_lines[-3:],
    )
```

**주의**: 위 코드에서 폴백의 오류성 줄 수집은 `classify_line`을 재사용한다. 테스트
`test_diagnose_fallback_collects_recent_error_lines`의 "some FATAL thing happened"가
`\bFATAL\b`에 걸리는지 확인하라 (걸린다). `test_classify_normal_lines_stay_none`의
정상 샘플이 오탐되면 시그니처를 좁혀라 — 샘플이 정답이고 시그니처가 틀린 것이다.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_failure_diagnosis.py -v`
Expected: 전부 PASS (약 32개 — 파라미터라이즈 포함)

전체 회귀: `python -m pytest tests/ -q` → 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/failure_diagnosis.py tests/test_failure_diagnosis.py
git commit -m "feat: 서버 오류 진단 모듈 — 시그니처 테이블 기반 원인/해결/근거 + 실시간 줄 분류

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: `ServerControl` 배선 — 링버퍼·실시간 강조·종료 진단

**Files:**
- Modify: `Ui/server_control.py`
- Test: `tests/test_server_control.py` (기존 파일에 추가)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_control.py`에 추가 (파일의 기존 import에 `logging` 추가 필요):

```python
def test_recent_output_buffers_exist_per_process(control):
    """프로세스별 최근 출력 링버퍼(200줄)가 있어야 종료 진단이 가능하다."""
    for proc in (control.proc, control.proc_llm, control.proc_tts):
        assert proc in control._recent_output
        assert control._recent_output[proc].maxlen == 200


def test_failure_diagnosis_logged_on_abnormal_exit(control, caplog):
    """비정상 종료 시 링버퍼 내용으로 [진단] 블록이 ERROR로 남는다."""
    control._recent_output[control.proc_llm].extend([
        "llama_model_loader: loaded meta data",
        "ggml_vulkan: failed to allocate device memory",
    ])
    caplog.set_level(logging.ERROR, logger="system.server_control")

    control._log_failure_diagnosis("LLM", control.proc_llm, 1)

    msgs = [r.message for r in caplog.records]
    assert any("[진단] 원인:" in m and "메모리 부족" in m for m in msgs)
    assert any("[진단] 해결:" in m for m in msgs)
    assert any("[진단] 근거:" in m and "failed to allocate" in m for m in msgs)


def test_failure_diagnosis_swallows_internal_errors(control, caplog, monkeypatch):
    """진단 자체가 죽어도 예외가 전파되지 않는다 (기동/종료 무방해 계약)."""
    def _boom(name, code, lines):
        raise RuntimeError("diagnosis exploded")
    monkeypatch.setattr(server_control_module, "diagnose", _boom)
    caplog.set_level(logging.ERROR, logger="system.server_control")

    control._log_failure_diagnosis("LLM", control.proc_llm, 1)  # 예외 없이 반환

    assert any("원인 분석 실패" in r.message for r in caplog.records)


def test_start_clears_recent_buffers_and_reports_binary_failure(control, caplog, monkeypatch):
    """start()는 링버퍼를 비우고(이전 세션 오염 방지), 바이너리 준비 실패를
    [진단] 형식으로 남긴다."""
    control._recent_output[control.proc_llm].append("이전 세션 잔재")
    monkeypatch.setattr(control, "_check_and_free_startup_ports", lambda: True)

    def _fail(base_dir):
        raise FileNotFoundError("llama-b10186-bin-win-vulkan-x64.zip 없음")
    monkeypatch.setattr(server_control_module, "resolve_server_binary", _fail)
    caplog.set_level(logging.ERROR, logger="system.server_control")

    control.start()

    assert len(control._recent_output[control.proc_llm]) == 0
    msgs = [r.message for r in caplog.records]
    assert any("[진단] 원인:" in m and "바이너리 준비 실패" in m for m in msgs)
    assert any("[진단] 해결:" in m and "필수 파일" in m for m in msgs)
```

**주의**: 로거 이름은 실측 확인 완료 — `Ui/server_control.py:30`의
`logging.getLogger("system.server_control")` (LLM 전용은 `llm.server_control`).
위 테스트의 `caplog.set_level` 로거 이름과 일치한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_control.py -v -k "recent_output or failure_diagnosis or clears_recent"`
Expected: FAIL — `_recent_output`/`_log_failure_diagnosis` 부재(AttributeError)

- [ ] **Step 3: 구현**

`Ui/server_control.py` 수정:

(a) import 추가:

```python
from collections import deque

from Core.failure_diagnosis import classify_line, diagnose
```

(b) `__init__`의 프로세스 시그널 연결 블록 뒤에:

```python
        # 프로세스별 최근 출력 링버퍼 — 비정상 종료 시 원인 진단에 쓴다
        self._recent_output = {
            p: deque(maxlen=200) for p in (self.proc, self.proc_llm, self.proc_tts)
        }
```

(c) `start()`의 `self._intentional_stop = False` 직후에:

```python
        # 이전 세션 출력이 새 진단을 오염시키지 않게 링버퍼 초기화
        for buf in self._recent_output.values():
            buf.clear()
```

(d) `start()`의 llama-server 바이너리 준비 실패 분기(`except Exception as e:`)를:

```python
        except Exception as e:
            logger.error("❌ LLM 서버 시작 실패")
            logger.error(f"[진단] 원인: llama-server 바이너리 준비 실패 — {e}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 다시 다운로드하세요")
            self.view.mark_error_hint(self._status)
            self._set_status("오류 발생")
            return
```

(e) `start()`의 모델 검증 실패 분기(`except ValueError as e:`)를:

```python
        except ValueError as e:
            logger.error("❌ LLM 서버 시작 실패")
            logger.error(f"[진단] 원인: 모델 파일 검증 실패 — {e}")
            logger.error("[진단] 해결: LLM 탭에서 모델 파일을 다시 지정하세요")
            self.view.mark_error_hint(self._status)
            self._set_status("오류 발생")
            return
```

(f) `start()`의 포트 정리 실패 분기(`if not self._check_and_free_startup_ports():`)에
상태 설정 전 두 줄 추가:

```python
        if not self._check_and_free_startup_ports():
            logger.error("[진단] 원인: 포트 충돌 — 다른 프로그램이 서버 포트를 계속 점유하고 있습니다")
            logger.error("[진단] 해결: 해당 포트를 쓰는 프로그램을 종료하거나 PC를 재부팅한 뒤 다시 시작하세요")
            self.view.mark_error_hint(self._status)
            self._set_status("오류 발생")
            return
```

(g) `_on_output`의 줄 처리에 링버퍼 저장(NOISY 필터 **앞**) + 실시간 레벨 적용:

```python
        for line in data.splitlines():
            if not line.strip():
                continue

            # 진단용 링버퍼에는 노이즈 필터와 무관하게 원본을 저장한다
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

(`import logging`이 파일에 이미 있는지 확인 — 없으면 추가.)

(h) 진단 헬퍼 추가 (`_handle_unexpected_exit` 근처):

```python
    def _log_failure_diagnosis(self, name: str, process, exit_code: int):
        """비정상 종료 원인을 진단해 [진단] 블록으로 남긴다. 실패해도 조용히 넘어간다."""
        try:
            lines = list(self._recent_output.get(process, ()))
            d = diagnose(name, exit_code, lines)
            logger.error(f"[진단] 원인: {d.summary}")
            logger.error(f"[진단] 해결: {d.advice}")
            for ev in d.evidence:
                logger.error(f"[진단] 근거: {ev}")
        except Exception:
            logger.exception("[진단] 원인 분석 실패")
```

(i) `_on_finished`의 비정상 분기를 진단 호출로 확장:

```python
        if not self._intentional_stop:
            # 비정상 종료 처리
            if sender == self.proc_llm:
                logger.error(f"❌ LLM 서버 비정상 종료 (exit code={code})")
                self._log_failure_diagnosis("LLM", sender, code)
                self.view.update_status_llm("error")
                self._handle_unexpected_exit()
            elif sender == self.proc_tts:
                logger.error(f"❌ TTS 서버 비정상 종료 (exit code={code})")
                self._log_failure_diagnosis("TTS", sender, code)
                self.view.update_status_tts("error")
                self._handle_unexpected_exit()
            elif sender == self.proc:
                if code != 0 or status == QProcess.CrashExit:
                    logger.error(f"❌ Main 서버 비정상 종료 (exit code={code})")
                    self._log_failure_diagnosis("Main", sender, code)
                if self._pending_restart:
                    self._set_status("restarting")
                    self._restart_after_stop()
                else:
                    self._set_status("stopped")
                    self.view.update_status_in("stopped")
                    self.view.update_status_out("stopped")
                    self.view.update_status_audio("stopped")
```

(기존 "❌ LLM 서버 비정상 종료"/"❌ TTS 서버 비정상 종료" 단순 로그는 위 형식으로 대체.
Main의 상태 전이 로직은 그대로 유지 — 진단 로그만 추가.)

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_control.py -v`
Expected: 기존 + 신규 4개 전부 PASS

전체 회귀: `python -m pytest tests/ -q` → 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/server_control.py tests/test_server_control.py
git commit -m "feat: 서버 비정상 종료 시 [진단] 원인/해결/근거 로그 + 오류성 출력 실시간 강조

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: 마무리 검증

- [ ] **Step 1: 전체 테스트 최종 실행**

Run: `python -m pytest tests/ -q`
Expected: 전부 PASS (315 + Task1 ~32 + Task2 4)

- [ ] **Step 2: 수동 확인 안내 (자동화 대상 아님)**

구현 완료 보고 시 명시:
- 실제 오류 유발 스모크 1회: LLM 탭 모델 경로를 존재하지 않는 파일로 지정 후 Start →
  로그창에 빨간 `[진단] 원인: 모델 파일 검증 실패...` 확인
- MySQL을 끈 상태로 Start → Main 서버 진단에 MySQL 안내가 나오는지 확인
- 정상 기동 시 오탐(정상 출력이 빨강으로 표시)이 없는지 로그창 훑어보기 —
  오탐 발견 시 해당 줄을 `test_classify_normal_lines_stay_none`에 추가하고 시그니처 조정
