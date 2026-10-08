# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/service.py
# 관리 앱의 사실 기억(memoryFacts) 동기 작업 — 목록(노출 여부 포함)·추가·수정·삭제·범위별 초기화(추출된 기억 / 직접 작성 항목)·사용자 메모·
# 새 대화 시작(스펙 2026-10-08 — 현재 세션이 비어 있으면 재사용, 아니면 새 세션. 메인 서버 WS op new_conversation도 같은 함수).
# 스펙 2026-09-03 §9. 전부 워커 스레드(asyncio.to_thread)에서 불린다. 라우트(routes/memory.py)는 배선만.
# DatabaseManager는 함수 안에서 임포트한다 — DB 없는 환경에서도 앱이 뜨게(db_service와 같은 관례).
# 메인 서버는 매 턴 DB를 다시 읽으므로 여기서의 편집은 재시작 없이 다음 턴부터 반영된다.
# 실패는 500이 아니라 {ok:false, error}.
# EN: Synchronous backend for the management panel's memory tab (list/add/update/delete/clear facts,
#     get/save the user note, start a new conversation). Called via asyncio.to_thread from manager/routes/memory.py
#     and the main server's new_conversation op; applies the same sanitize rules as the extractor and returns
#     {ok, error[, error_i18n]} dicts, never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging

import Core.memory.extract as extract
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.runtime.ui_text import UiText, ui_str, ui_text

logger = logging.getLogger("system.manager.memory")


def _fail(error: str, **extra) -> dict:
    """실패 응답 — error가 ui_text(값이 끼는 문구)면 error_i18n 템플릿을 덧붙인다(웹 memory.js tMsg)."""
    out = {"ok": False, "error": error, **extra}
    if isinstance(error, UiText):
        out["error"], out["error_i18n"] = str.__str__(error), dict(error.i18n)
    return out


def _list_fail(error: str) -> dict:
    """목록 실패 응답 — 성공 응답과 키 집합을 맞춘다(UI가 키 유무로 분기하지 않게)."""
    cfg = server_config.LLM
    return _fail(error, enabled=bool(cfg.MEMORY_ENABLE), count=0, max=cfg.MEMORY_FACTS_MAX_COUNT,
                 current_session_id=0, window_start_log_id=0, last_fact_log_id=0, facts=[])


def list_facts() -> dict:
    """기억 탭 목록 — 전체 사실에 visible(현재 프롬프트 노출 여부)을 붙이고 상태(상한·현재 세션·경계·워터마크)를 함께 준다.
    visible은 현재 세션 기준이다 — 출처가 현재 세션 창 안에 있는 사실만 숨는다(스펙 2026-10-08 chat-sessions §4-4)."""
    from Core.db.sql import DatabaseManager
    cfg = server_config.LLM
    try:
        db = DatabaseManager()
        # DB 파일을 못 열면 명확한 문구로 보고(db_service.status와 같은 방식).
        # 각 fetch_* 메서드는 스스로 연결하므로 확인용 연결은 바로 닫는다.
        if not db.connect():
            return _list_fail(ui_str("DB 파일을 열 수 없습니다"))
        db.close()
        state = db.fetch_memory_state()
        facts = db.fetch_facts()
        # 노출 여부는 메인 서버가 프롬프트를 만들 때 쓰는 함수·같은 집합(현재 세션 창 안 로그)으로 판정한다
        window_ids = {r["id"] for r in db.fetch_logs_after(state["window_start_log_id"],
                                                             state["current_session_id"] or None)}
        visible = {f["id"] for f in memory.select_visible_facts(facts, state["window_start_log_id"], window_ids)}
        for f in facts:
            f["visible"] = f["id"] in visible
        return {"ok": True, "error": None, "enabled": bool(cfg.MEMORY_ENABLE),
                "count": len(facts), "max": cfg.MEMORY_FACTS_MAX_COUNT,
                "current_session_id": state["current_session_id"],
                "window_start_log_id": state["window_start_log_id"],
                "last_fact_log_id": state["last_fact_log_id"], "facts": facts}
    except Exception as e:
        logger.exception("기억 목록 조회 중 오류")
        return _list_fail(str(e))


_BAD_CATEGORY = object()     # _clean이 "알 수 없는 분류"를 거부했음을 알리는 표식


def _clean(content, category, fallback_category: bool):
    """추출기와 같은 정제 규칙(extract.sanitize_fact_content). content가 None이면 cleaned도 None.
    분류가 FACT_CATEGORIES 밖이면 fallback_category=True일 때 "other"로 폴백(추가),
    False면 _BAD_CATEGORY를 돌려 호출자가 거부하게 한다(수정 — 기존 분류를 몰래 바꾸지 않는다)."""
    cleaned = None
    if content is not None:
        cleaned = extract.sanitize_fact_content(content, server_config.LLM.MEMORY_FACT_MAX_CHARS)
    if category is not None and category not in memory.FACT_CATEGORIES:
        category = "other" if fallback_category else _BAD_CATEGORY
    return cleaned, category


def add_fact(content, category) -> dict:
    """직접 작성 기억 추가(origin=user) — 정제 후 상한 검사, 분류가 이상하면 other로 폴백."""
    from Core.db.sql import DatabaseManager
    try:
        # content는 원값 그대로 정제기에 넘긴다 — 비문자열(숫자·리스트 등)은 sanitize가 None으로 거부
        cleaned, category = _clean(content, category or "other", fallback_category=True)
        if cleaned is None:
            return _fail(ui_str("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다"))
        db = DatabaseManager()
        # 상한 검사와 삽입이 다른 연결이라 동시 요청이면 1~수 건 넘길 수 있다(TOCTOU) —
        # 프롬프트 블록은 토큰 기준으로 절단되므로 실질 피해는 없다.
        if len(db.fetch_facts()) >= server_config.LLM.MEMORY_FACTS_MAX_COUNT:
            return _fail(ui_text("기억 상한({0}건)에 도달했습니다 — 먼저 정리하세요",
                                 server_config.LLM.MEMORY_FACTS_MAX_COUNT))
        fact_id = db.insert_fact(cleaned, category)
        if fact_id is None:
            return _fail(ui_str("기억 추가 실패"))
        logger.info(f"기억 추가: #{fact_id} ({category}) {cleaned[:40]}")
        return {"ok": True, "error": None, "id": fact_id, "content": cleaned}
    except Exception as e:
        logger.exception("기억 추가 중 오류")
        return _fail(str(e))


def update_fact(fact_id: int, content=None, category=None) -> dict:
    """content·category 중 넘어온 것만 바꾼다(origin은 user로, 출처는 DB 계층이 정리).
    동시 추출의 content update가 직접 편집을 덮을 수 있음(스펙 §7 허용) — origin·출처는 보존된다."""
    from Core.db.sql import DatabaseManager
    try:
        cleaned, category = _clean(content, category, fallback_category=False)
        if category is _BAD_CATEGORY:
            return _fail(ui_str("알 수 없는 분류입니다"))
        if content is not None and cleaned is None:
            return _fail(ui_str("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다"))
        if cleaned is None and category is None:
            return _fail(ui_str("바꿀 내용이 없습니다"))
        ok = DatabaseManager().update_fact(int(fact_id), content=cleaned, category=category)
        if not ok:
            return _fail(ui_text("해당 기억이 없습니다 (id={0})", fact_id))
        logger.info(f"기억 수정: #{fact_id}")
        out = {"ok": True, "error": None}
        if cleaned is not None:
            out["content"] = cleaned          # 저장된 최종 내용(정제·절단 후)
        return out
    except Exception as e:
        logger.exception("기억 수정 중 오류")
        return _fail(str(e))


def delete_fact(fact_id: int) -> dict:
    """기억 1건 삭제. 없는 id는 실패 응답(예외 아님)."""
    from Core.db.sql import DatabaseManager
    try:
        if not DatabaseManager().delete_fact(int(fact_id)):
            return _fail(ui_text("해당 기억이 없습니다 (id={0})", fact_id))
        logger.info(f"기억 삭제: #{fact_id}")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("기억 삭제 중 오류")
        return _fail(str(e))


# clear_facts가 받는 초기화 범위 — 웹 memory.js의 두 버튼과 1:1(전체 삭제는 의도적으로 없다, 스펙 b0be565).
CLEAR_SCOPES = ("extracted", "user")


def clear_facts(scope) -> dict:
    """범위별 초기화 — 'extracted'(자동 추출) 또는 'user'(직접 작성·편집)만. 전체 삭제는 없고 메모는 불변."""
    from Core.db.sql import DatabaseManager
    if not isinstance(scope, str) or scope not in CLEAR_SCOPES:
        return _fail(ui_str("초기화 범위는 extracted 또는 user여야 합니다"), deleted=0, scope=scope)
    try:
        n = DatabaseManager().clear_facts(scope)
        if n < 0:
            return _fail(ui_str("기억 초기화 실패"), deleted=0, scope=scope)
        logger.info(f"기억 초기화({scope}): {n}건")
        return {"ok": True, "error": None, "deleted": n, "scope": scope}
    except Exception as e:
        logger.exception(f"기억 초기화({scope}) 중 오류")
        return _fail(str(e), deleted=0, scope=scope)


# ── 새 대화 시작 (보고서 F3) ─────────────────────────────────────────────────

def start_new_conversation() -> dict:
    """현재 세션이 비어 있으면 재사용, 아니면 새 세션(스펙 2026-10-08 §4-1) — {ok, error, session_id, created, boundary_log_id}.
    기록·사실·추출 워터마크는 그대로다.
    관리 API(POST /api/memory/new-conversation, 기억 탭)와 메인 서버 WS op new_conversation(handlers/conversation)이 같이 쓴다.
    메인 서버는 턴마다 현재 세션 포인터를 다시 읽으므로 어느 쪽에서 불러도 다음 턴부터 반영된다."""
    from Core.db.sql import DatabaseManager
    try:
        db = DatabaseManager()
        if not db.connect():
            return _fail(ui_str("DB 파일을 열 수 없습니다"), boundary_log_id=None, session_id=None, created=False)
        db.close()
        result = db.start_new_conversation()
        if result is None:
            return _fail(ui_str("새 대화를 시작하지 못했습니다"), boundary_log_id=None, session_id=None, created=False)
        logger.info(f"새 대화 시작 — 세션 {result['session_id']}({'새로 만듦' if result['created'] else '빈 세션 재사용'}), "
                    f"마지막 로그 id {result['boundary_log_id']}")
        return {"ok": True, "error": None, **result}
    except Exception as e:
        logger.exception("새 대화 시작 중 오류")
        return _fail(str(e), boundary_log_id=None, session_id=None, created=False)


# ── 사용자 메모 (스펙 2026-09-03 user-note §5) ────────────────────────────────

def get_user_note() -> dict:
    """사용자 메모 조회 — 실패 응답에도 note=""·max_chars를 실어 UI가 키 유무로 분기하지 않게 한다."""
    from Core.db.sql import DatabaseManager
    max_chars = server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS
    try:
        db = DatabaseManager()
        # DB 파일을 못 열면 명확한 문구로 보고(list_facts와 같은 방식).
        if not db.connect():
            return _fail(ui_str("DB 파일을 열 수 없습니다"), note="", max_chars=max_chars)
        db.close()
        return {"ok": True, "error": None, "note": db.fetch_user_note(), "max_chars": max_chars}
    except Exception as e:
        logger.exception("사용자 메모 조회 중 오류")
        return _fail(str(e), note="", max_chars=max_chars)


def save_user_note(note) -> dict:
    """앞뒤 공백 strip·CRLF→LF 정규화 후 저장. 비문자열·상한 초과는 거부(절단하지 않는다 — 사용자가 알아야 한다)."""
    from Core.db.sql import DatabaseManager
    try:
        if not isinstance(note, str):
            return _fail(ui_str("메모는 문자열이어야 합니다"))
        text = note.replace("\r\n", "\n").replace("\r", "\n").strip()
        limit = server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS
        if len(text) > limit:
            return _fail(ui_text("메모 상한({0}자)을 넘었습니다 — 현재 {1}자", limit, len(text)))
        if not DatabaseManager().save_user_note(text):
            return _fail(ui_str("메모 저장 실패"))
        logger.info(f"사용자 메모 저장: {len(text)}자")
        return {"ok": True, "error": None, "length": len(text)}
    except Exception as e:
        logger.exception("사용자 메모 저장 중 오류")
        return _fail(str(e))
