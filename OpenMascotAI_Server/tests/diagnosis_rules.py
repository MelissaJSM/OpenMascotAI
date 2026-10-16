# ──────────────────────────────────────────────────────────────────────────────
# tests/diagnosis_rules.py
# 진단 목록 도우미(테스트 공용 — tests/wavgen.py처럼 `from diagnosis_rules import …`로 부른다). Core/runtime/failure_diagnosis.py가 낼 수
# 있는 진단을 한 곳에 모은다 — 규칙 표 전부(table_rules), 기동 진단 공장 함수의 변형별 진단(launch_diagnoses), 파이썬 패키지 누락·예외까지
# 더한 전부(every_diagnosis), 그리고 소스가 단 진단 이름 전부(produced_codes — 표의 이름 + 소스의 _Rule("…")·공장 함수의 code="…").
# 쓰는 곳: tests/runtime/test_failure_diagnosis.py(규칙·문구 규칙), tests/manager/test_basic_view_copy.py(기본 화면 금지어 게이트 — 게이트가
# 모든 진단 이름을 보는지도). 예전에는 두 파일이 같은 목록을 손으로 따로 적어, 한쪽에만 더한 진단이 게이트를 비켜 갔다(관리 패널 3a 후속, 계획 8).
# EN: Shared diagnosis lists for the tests — every rule-table entry, one launch diagnosis per variant, the package-missing and
#     Python-exception diagnoses, and every diagnosis code the module can produce (read from its source).
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path
from types import SimpleNamespace

import Core.runtime.failure_diagnosis as fd
from Core.runtime import process_utils
from Core.runtime.failure_diagnosis import diagnose


def table_rules() -> tuple:
    """규칙 표 전부 — llama.cpp 인자 거절·줄 규칙·종료 코드·폴백."""
    return (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)


def launch_diagnoses() -> list:
    """기동 진단 전부 — 이름을 아는·모르는 포트 점유와 합친 모델의 세 상태까지 변형별로 하나씩. 프로그램 이름(foo.exe)은 표본 값이다."""
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]
    unnamed = [SimpleNamespace(name=process_utils.UNKNOWN_PROCESS_NAME, pid=77)]
    return [fd.port_held(3545, holders), fd.port_held(3545, unnamed), fd.port_stuck(3545), fd.port_stuck(None),
            fd.engine_unavailable("x"), fd.asr_engine_unavailable("y"), fd.model_files_invalid("z"),
            fd.asr_model_missing("C:/m.gguf"), fd.spawn_failed("LLM", "OSError: boom"),
            *(fd.merged_model_needed(s, "a.lora.gguf", "m.gguf") for s in ("missing", "stale", "broken"))]


def every_diagnosis() -> list:
    """규칙 표·기동 진단에 파이썬 패키지 누락(서버·목소리 엔진)·파이썬 예외까지 — 문구 규칙·금지어 검사용."""
    built = [diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("Main", 1, ["Traceback (most recent call last):", "RuntimeError: boom"])]
    return [*table_rules(), *launch_diagnoses(), *built]


def source_codes(src: str) -> set:
    """소스 글에 적힌 진단 이름 — 규칙을 만드는 _Rule("…")(이름을 다음 줄에 써도)과 공장 함수가 단 code="…". 규칙 표에 넣지 않고 따로 쓰는
    규칙(_MTP_RULE처럼 상수로 둔 것)을 표에 더하는 것을 잊어도 이름은 여기서 잡힌다(8단계 검토)."""
    return set(re.findall(r'\b_Rule\(\s*"(\w+)"', src)) | set(re.findall(r'\bcode="(\w+)"', src))


def produced_codes() -> set:
    """failure_diagnosis가 낼 수 있는 진단 이름 전부 — 규칙 표의 code와 소스에 적힌 이름(source_codes — _Rule("…")·code="…")."""
    src = Path(fd.__file__).read_text(encoding="utf-8")
    return {r.code for r in table_rules()} | source_codes(src)
