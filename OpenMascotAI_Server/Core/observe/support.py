# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/support.py
# handle_observe 안팎에서 쓰는 순수 보조 함수 — lookup 캐시 조회·<pass> 후처리·
# 발화 호출용 기억 블록 조회·경과 시간 표기. handler.py는 support.xxx(...)로 부른다.
# EN: Pure helpers for observe/handler.py — lookup-cache probe, <pass> sentinel scrubbing for streamed
#     speech, long-term memory block fetch for the speak call, and "N seconds ago" formatting.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re

import Core.llm.payload as llm_payload
import Core.memory.facts as memory
from Core.llm.prompts import SPEAK_PASS, PASS_LSTRIP_CHARS
from Core.llm.sentence_splitter import SENTENCE_ENDERS
from Core.db.sql import DatabaseManager
from Core.observe.lookup import lookup_cache

logger = logging.getLogger("server.handlers")


def _lookup_cached(search_q: str):
    """이미 캐시에 있는 메모인지(로그 note=cached 판정용). 키는 힌트가 붙은 검색어(search_query). 없으면
    None — 검색 자체는 run_lookup이 한다."""
    return lookup_cache.get(search_q)


def _scrub_pass(sentence: str) -> str:
    """스트리밍 발화 문장 후처리 — 문법(SPEAK_GRAMMAR)은 앞머리 `<`만 막으므로 뒤쪽에 붙은 센티널(<pass>)은
    여기서 걸러야 그대로 읽히지 않는다.
    - 문장이 센티널로 끝나면("음… <pass>") 모델이 군말 뒤 참기로 결론낸 것 — 문장 전체를 버린다("").
    - 중간에 낀 센티널("그렇군요 <pass> 응원할게요.")은 지우고 공백을 하나로 정리해 나머지를 말한다.
    빈 문자열은 stream_plain_turn이 방출하지 않는다(전부 그러면 declined)."""
    if SPEAK_PASS not in sentence:
        return sentence
    if sentence.rstrip(PASS_LSTRIP_CHARS + SENTENCE_ENDERS).endswith(SPEAK_PASS):
        return ""
    return re.sub(r"[ \t]{2,}", " ", sentence.replace(SPEAK_PASS, "")).strip()


def _fetch_speak_memory_block() -> str:
    """발화 호출용 장기 기억 블록(스펙 2026-09-11 observe-memory §3-3). 동기 — 호출자가 스레드로 넘긴다.

    DatabaseManager 메서드는 호출마다 연결을 열고 닫으므로 따로 닫지 않는다. 조회 실패는 경고 뒤 "" —
    기억 때문에 발화가 막히면 안 된다."""
    try:
        return memory.fetch_background_memory_block(DatabaseManager(), llm_payload.GLOBAL_TOKENIZER)
    except Exception as e:
        logger.warning(f"⚠️ Observe 기억 블록 조회 실패(기억 없이 진행): {e}")
        return ""


def _since_text(seconds: float) -> str:
    """[마지막 발화] 경과 표기 — 60초 미만 'N초 전', 그 외 'M분 S초 전'."""
    s = int(seconds)
    return f"{s}초 전" if s < 60 else f"{s // 60}분 {s % 60}초 전"
