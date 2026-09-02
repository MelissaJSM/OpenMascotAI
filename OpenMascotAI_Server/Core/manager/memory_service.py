# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/memory_service.py
# 관리 앱의 사실 기억(memoryFacts) 동기 작업 — 목록(노출 여부 포함)·추가·수정·삭제·전체 초기화.
# 스펙 2026-09-03 §9. 전부 워커 스레드(asyncio.to_thread)에서 불린다. 라우트(routes/memory.py)는 배선만.
# DatabaseManager는 함수 안에서 임포트한다 — DB 없는 환경에서도 앱이 뜨게(db_service와 같은 관례).
# 메인 서버는 매 턴 DB를 다시 읽으므로 여기서의 편집은 재시작 없이 다음 턴부터 반영된다.
# 실패는 500이 아니라 {ok:false, error}.
# ──────────────────────────────────────────────────────────────────────────────
import logging

import Core.ai.memory as memory
import Core.runtime.server_config as server_config

logger = logging.getLogger("system.manager.memory")


def _fail(error: str, **extra) -> dict:
    return {"ok": False, "error": error, **extra}


def list_facts() -> dict:
    from Core.db.sql import DatabaseManager
    cfg = server_config.LLM
    try:
        db = DatabaseManager()
        state = db.fetch_memory_state()
        facts = db.fetch_facts()
        # 노출 여부는 메인 서버가 프롬프트를 만들 때 쓰는 함수와 같은 것으로 판정한다
        visible = {f["id"] for f in memory.select_visible_facts(facts, state["window_start_log_id"])}
        for f in facts:
            f["visible"] = f["id"] in visible
        return {"ok": True, "error": None, "enabled": bool(cfg.MEMORY_ENABLE),
                "count": len(facts), "max": cfg.MEMORY_FACTS_MAX_COUNT,
                "window_start_log_id": state["window_start_log_id"],
                "last_fact_log_id": state["last_fact_log_id"], "facts": facts}
    except Exception as e:
        logger.exception("기억 목록 조회 중 오류")
        return _fail(str(e), enabled=bool(cfg.MEMORY_ENABLE), count=0,
                     max=cfg.MEMORY_FACTS_MAX_COUNT, facts=[])


def _clean(content, category):
    """추출기와 같은 정제 규칙(memory.sanitize_fact_content·분류 폴백). content가 None이면 (None, category)."""
    cleaned = None
    if content is not None:
        cleaned = memory.sanitize_fact_content(content, server_config.LLM.MEMORY_FACT_MAX_CHARS)
    if category is not None and category not in memory.FACT_CATEGORIES:
        category = "other"
    return cleaned, category


def add_fact(content: str, category: str) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        cleaned, category = _clean(content, category or "other")
        if cleaned is None:
            return _fail("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다")
        db = DatabaseManager()
        if len(db.fetch_facts()) >= server_config.LLM.MEMORY_FACTS_MAX_COUNT:
            return _fail(f"기억 상한({server_config.LLM.MEMORY_FACTS_MAX_COUNT}건)에 도달했습니다 — 먼저 정리하세요")
        fact_id = db.insert_fact(cleaned, category)
        if fact_id is None:
            return _fail("기억 추가 실패")
        logger.info(f"기억 추가: #{fact_id} ({category}) {cleaned[:40]}")
        return {"ok": True, "error": None, "id": fact_id}
    except Exception as e:
        logger.exception("기억 추가 중 오류")
        return _fail(str(e))


def update_fact(fact_id: int, content=None, category=None) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        cleaned, category = _clean(content, category)
        if content is not None and cleaned is None:
            return _fail("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다")
        if cleaned is None and category is None:
            return _fail("바꿀 내용이 없습니다")
        ok = DatabaseManager().update_fact(int(fact_id), content=cleaned, category=category)
        if not ok:
            return _fail(f"해당 기억이 없습니다 (id={fact_id})")
        logger.info(f"기억 수정: #{fact_id}")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("기억 수정 중 오류")
        return _fail(str(e))


def delete_fact(fact_id: int) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        if not DatabaseManager().delete_fact(int(fact_id)):
            return _fail(f"해당 기억이 없습니다 (id={fact_id})")
        logger.info(f"기억 삭제: #{fact_id}")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("기억 삭제 중 오류")
        return _fail(str(e))


def clear_facts() -> dict:
    """전부 삭제 — 직접 작성 포함(로그 초기화와 달리 이 버튼만 user 사실을 지운다)."""
    from Core.db.sql import DatabaseManager
    try:
        n = DatabaseManager().clear_facts(extracted_only=False)
        if n < 0:
            return _fail("기억 초기화 실패", deleted=0)
        logger.info(f"기억 전체 초기화: {n}건")
        return {"ok": True, "error": None, "deleted": n}
    except Exception as e:
        logger.exception("기억 초기화 중 오류")
        return _fail(str(e), deleted=0)
