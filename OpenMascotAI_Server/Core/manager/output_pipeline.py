# ──────────────────────────────────────────────────────────────────────────────
# 자식 프로세스 출력 바이트를 줄 단위로 재조립해 정화(NUL/ANSI)·분류·기록한다.
# Ui/server_control.py의 _ingest_output/_emit_output_chunk 로직 포팅 (순수 로직).
# 진단 링버퍼(recent)에는 표시 필터와 무관하게 정화된 전 줄이 보존된다.
# managed_process.ManagedProcess가 프로세스마다 하나씩 들고 리더 태스크에서 feed()/flush()를 부른다.
# 링버퍼(recent)는 supervisor가 기동 실패 진단(failure_diagnosis)에 쓴다.
# EN: Reassembles child-process stdout bytes into lines, sanitizes (NUL/ANSI), filters known noise,
#     routes LLM-tagged lines to the "llm" logger and keeps a diagnostic ring buffer of every line.
#     Owned per process by ManagedProcess; fed from its reader task on the event loop.
# ──────────────────────────────────────────────────────────────────────────────
import logging
from collections import deque
from datetime import datetime

import pytz

from Core.runtime.failure_diagnosis import classify_line
from Core.runtime.process_utils import sanitize_process_output

# 로그 필터링 키워드 (불필요한 로그 제외 — 진단 링버퍼에는 원본이 보존된다)
NOISY_KEYWORDS = (
    "GET /health",
    "GET /hb/state",
    "200 OK",
    "🤖 생성 완료:",   # loc-ignore — 메인 서버 로그 줄 매칭 키워드
    "📝 Prompt Tokens:",
    # 알려진 무해 소음 — 표시만 숨긴다 (스펙 2026-08-03-log-noise-cleanup)
    "normal during memory fitting",    # llama-server 메모리 피팅 예정 실패의 자기식별 문구 (llama.cpp #24343)
    "[spec] failed to measure",        # 위 실패의 직접 결과 — draft/MTP 메모리 측정 건너뜀
    "VerifyEachNodeIsAssignedToAnEp",  # onnxruntime의 의도된 EP 배정 안내
    "control-looking token",           # Gemma 토크나이저 메타데이터 소음
    "special_eog_ids contains",        # 〃
    "artificially reduced",            # Dawn(onnxruntime WebGPU EP)의 한도 클램프 안내 — 실패가 아님
)
# ※ 진단 제외 목록(Core/runtime/failure_diagnosis._BENIGN_LINE_RE)과 취지를 같이한다 — 수정 시 함께 검토

# pytz.timezone은 tz 데이터 파일을 읽어 모듈 import를 ~40ms 늦춘다 — 첫 사용
# 시점(자식 프로세스 출력 도착)에 만들어 캐시한다. pytz 자체가 결과를 캐시하므로
# 드물게 경합해도 같은 객체를 받는다.
_TZ = None


def _tz():
    """Asia/Seoul 타임존 객체 — 첫 호출에 만들어 캐시한다(로그 줄 타임스탬프용)."""
    global _TZ
    if _TZ is None:
        _TZ = pytz.timezone("Asia/Seoul")
    return _TZ


PENDING_MAX = 65536  # 줄 경계 없이 이 크기를 넘으면 병리적 출력으로 보고 통째로 밀어낸다

# 새 로그 레코드의 시작으로 보는 줄머리 — 로거 형식("[name] msg")·uvicorn 레벨·트레이스백.
# 서드파티(Dawn 등)는 "Warning:"처럼 대소문자를 섞어 쓰므로 그 형태도 포함한다 —
# 빠지면 직전 LLM 줄의 연속으로 오인돼 LLM 로그창에 엉뚱한 줄이 붙는다.
# 이 밖의 줄은 직전 레코드의 이어지는 줄(여러 줄 print의 2행 이후)로 본다.
_RECORD_PREFIXES = ("[", "INFO", "WARNING", "ERROR", "DEBUG", "CRITICAL", "Traceback",
                    "Warning", "Error", "Debug", "Critical")


def _is_llm_marker(line: str) -> bool:
    """LLM 채널로 보낼 줄인지 — 메인 서버가 LLM 로그에 붙이는 🔸/🔹 이모지 또는 [llm] 접두어로 판정한다."""
    return "🔸" in line or "🔹" in line or line.startswith(("[llm]", "[LLM]"))


def _starts_with_emoji(line: str) -> bool:
    """메인 서버의 print 관례("✅ …", "⚠️ …", "🎵 …")처럼 이모지로 시작하면 새 레코드다.
    한글·JSON 기호로 시작하는 줄은 여러 줄 응답의 본문일 수 있어 여기 들지 않는다."""
    ch = line[:1]
    if not ch:
        return False
    cp = ord(ch)
    return (0x1F000 <= cp <= 0x1FAFF) or (0x2600 <= cp <= 0x27BF) or (0x2B00 <= cp <= 0x2BFF)


def _starts_new_record(line: str) -> bool:
    """새 로그 레코드의 첫 줄인지 — 로거 접두어·레벨·트레이스백·LLM 마커·이모지 중 하나로 시작하면 참.
    거짓이면 직전 레코드의 이어지는 줄로 취급돼 같은 채널(system/llm)을 유지한다."""
    return line.startswith(_RECORD_PREFIXES) or _is_llm_marker(line) or _starts_with_emoji(line)


class OutputPipeline:
    """feed/flush/reset은 동일 이벤트 루프의 단일 태스크에서만 호출해야 한다.
    reset() 전에 이전 리더 태스크를 취소·완료(await)해야 stale flush가 새
    세션 링버퍼를 오염시키지 않는다."""

    def __init__(self, prefix: str, logger: logging.Logger,
                 logger_llm: logging.Logger, ring_maxlen: int = 200):
        """prefix: system 로그 줄 앞에 붙는 프로세스 표시. logger/logger_llm: 일반·LLM 채널 로거.
        ring_maxlen: 진단 링버퍼에 보존할 최근 줄 수."""
        self.prefix = prefix         # "[main]" / "[llm-proc]" / "[tts-proc]"
        self.logger = logger
        self.logger_llm = logger_llm
        self.pending = b""            # 개행으로 끝나지 않은 출력 꼬리
        # recent 스냅샷(list(recent))은 동기 컨텍스트에서 떠라 — to_thread 안에서
        # 순회 금지 (deque mutated during iteration).
        self.recent: deque[str] = deque(maxlen=ring_maxlen)  # 진단용 링버퍼
        # 직전 표시 줄이 LLM 채널이었는가 — 여러 줄 LLM 응답(JSON 등)의 2행 이후는
        # 마커가 없어도 같은 채널로 보낸다 (2026-09-07: "{"에서 끊겨 보이던 문제)
        self._llm_continuation = False

    def reset(self):
        """새 기동 전 호출 — 이전 세션 출력이 새 진단을 오염시키지 않게 한다."""
        self.pending = b""
        self.recent.clear()
        self._llm_continuation = False

    def feed(self, raw: bytes) -> None:
        """프로세스 출력 바이트를 줄 단위로 모아 정화·기록한다.

        읽기 청크가 줄 중간에서 끊기면 ANSI 시퀀스·멀티바이트 문자가 쪼개져
        정화가 실패하므로, 개행으로 끝나지 않은 꼬리는 버퍼에 두었다가 다음
        청크와 이어붙인다."""
        buf = self.pending + raw
        self.pending = b""
        # \n뿐 아니라 \r(CR-only 진행률 갱신)도 줄 경계로 본다 — ANSI 시퀀스는
        # 줄 경계를 넘지 않으므로 청크 재조립 목적은 유지된다
        nl = max(buf.rfind(b"\n"), buf.rfind(b"\r"))
        if nl < 0:
            if len(buf) > PENDING_MAX:
                # 줄 경계 없이 64KB 초과 — 병리적 출력으로 보고 통째로 밀어내 누적을 막는다
                self._emit(buf)
                return
            self.pending = buf
            return
        self.pending = buf[nl + 1:]
        self._emit(buf[:nl + 1])

    def flush(self) -> None:
        """종료 직전 개행 없이 남은 마지막 조각을 밀어낸다 — 크래시 메시지 보존."""
        tail, self.pending = self.pending, b""
        if tail.strip():
            self._emit(tail)

    def _emit(self, chunk: bytes) -> None:
        """정화(NUL/ANSI 제거)는 진단 링버퍼 저장 전에 적용한다 — 색상 코드는
        내용이 아니고, 제거된 줄이 진단 정규식 매칭에도 유리하다. 줄 자체는
        표시 필터(NOISY_KEYWORDS)와 무관하게 전부 링버퍼에 보존된다."""
        data = sanitize_process_output(chunk)
        if not data.strip():
            return

        for line in data.splitlines():
            if not line.strip():
                continue

            # 진단용 링버퍼에는 노이즈 필터와 무관하게 (정화된) 줄을 저장한다
            self.recent.append(line)

            if any(k in line for k in NOISY_KEYWORDS):
                continue

            now = datetime.now(_tz()).strftime("[%Y-%m-%d %H:%M:%S] ")

            # 오류성 줄은 ERROR/WARNING으로 남겨 로그창에서 색으로 강조된다
            level = classify_line(line) or logging.INFO

            # LLM 관련 로그는 별도 로거 사용. 마커 없는 줄이라도 직전 줄이 LLM 채널이고
            # 새 레코드 시작(로거 접두어·레벨·트레이스백·이모지)이 아니면 같은 응답의
            # 이어지는 줄로 보고 LLM 채널을 유지한다.
            to_llm = _is_llm_marker(line) or (self._llm_continuation and not _starts_new_record(line))
            self._llm_continuation = to_llm
            if to_llm:
                self.logger_llm.log(level, now + line)
            else:
                self.logger.log(level, f"{now}{self.prefix} {line}")
