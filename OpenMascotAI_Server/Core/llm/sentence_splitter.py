# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/sentence_splitter.py
# LLM 토큰 스트림을 문장 단위로 자르는 증분 분리기 (순수 로직 — I/O 없음).
# 채팅 스트리밍 파이프라인(스펙 2026-08-31 §3-1)용: 델타 조각을 feed()로 넣으면
# 완성된 문장 목록을 돌려주고, 스트림이 끝나면 flush()로 잔여 버퍼를 회수한다.
# 호출처: Core/server/handlers/chat.py·segment_stream.py(채팅·선톡 문장별 TTS)·Core/jarvis/turn.py(자비스 스트리밍 턴).
# Core/observe/support.py는 SENTENCE_ENDERS만 가져다 <pass> 센티널 판정에 쓴다.
# EN: Incremental sentence splitter for LLM token streams (pure logic, no I/O): feed() returns completed
#     sentences, flush() the remainder. Used by the chat/segment streaming handlers and the Jarvis streaming turn.
# ──────────────────────────────────────────────────────────────────────────────

# 문장 경계로 보는 종결 부호(한·영·전각 포함). 줄바꿈은 _find_boundary에서 별도로 항상 경계 취급.
SENTENCE_ENDERS = ".!?…。！？"
# 경계 부호 뒤에 붙어 문장에 함께 딸려가는 닫힘 문자(따옴표·괄호)
TRAILING_CLOSERS = "\"'”’」』)]}"
# 경계 앞 누적이 이보다 짧으면 문장으로 확정하지 않고 다음 경계까지 미룬다 ("네." 등)
MIN_SENTENCE_CHARS = 5


class SentenceSplitter:
    """feed(델타)→[완성 문장...], flush()→잔여 문장 or None.

    스트림 하나당 인스턴스 하나. 단일 스레드(제너레이터를 소비하는 쪽)에서만 쓴다 — 락 없음.
    """

    def __init__(self):
        """빈 누적 버퍼로 시작한다."""
        self._buf = ""

    def feed(self, piece: str) -> list:
        """델타 조각을 버퍼에 붙이고, 확정 가능한 문장을 앞에서부터 모두 잘라 돌려준다(없으면 빈 리스트).
        경계가 버퍼 끝에 걸린 문장은 다음 feed까지 보류된다."""
        self._buf += piece
        out = []
        while True:
            cut = self._find_boundary()
            if cut is None:
                break
            sent = self._buf[:cut].strip()
            self._buf = self._buf[cut:]
            if sent:
                out.append(sent)
        return out

    def flush(self):
        """스트림 종료 시 남은 버퍼를 문장으로 내보내고 비운다. 공백뿐이면 None."""
        tail = self._buf.strip()
        self._buf = ""
        return tail or None

    def _find_boundary(self):
        """확정 가능한 첫 문장 경계(경계 문자열 다음 인덱스)를 찾는다.

        - 경계 문자가 버퍼 마지막이면 보류한다 — 다음 델타에 연속 부호·닫힘 문자가
          올 수 있다(None 반환, 다음 feed에서 재시도).
        - 숫자.숫자(소수점)는 경계가 아니다.
        - 점 바로 뒤가 영문·숫자면 경계가 아니다 — 파일 이름·주소("backup.zip", "히요리.png", "naver.com"). 자르면 TTS가
          "backup."에서 끊기고 자비스 허위 완료 가드의 첫 문장 판정이 완료 주장 앞에서 끊긴다(묶음 S13 후속).
        - 경계 앞 누적(strip)이 MIN_SENTENCE_CHARS 미만이면 그 경계는 건너뛴다.
        - 줄바꿈은 길이와 무관하게 항상 경계다.
        """
        i = 0
        n = len(self._buf)
        while i < n:
            ch = self._buf[i]
            if ch == "\n":
                return i + 1
            if ch in SENTENCE_ENDERS:
                if (ch == "." and 0 < i < n - 1
                        and self._buf[i - 1].isdigit() and self._buf[i + 1].isdigit()):
                    i += 1
                    continue
                if ch == "." and i < n - 1 and self._buf[i + 1].isascii() and self._buf[i + 1].isalnum():
                    i += 1
                    continue
                j = i + 1
                while j < n and (self._buf[j] in SENTENCE_ENDERS
                                 or self._buf[j] in TRAILING_CLOSERS):
                    j += 1
                if j >= n:
                    return None     # 버퍼 끝에 걸림 — 다음 델타를 기다린다
                if len(self._buf[:j].strip()) < MIN_SENTENCE_CHARS:
                    i = j
                    continue
                return j
            i += 1
        return None
