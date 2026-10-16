# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/session_service.py
# 대화 세션 서비스(스펙 2026-10-08 chat-sessions §4-3·§4-5) — 제목 규칙(자동 제목 24자·손 제목 1~40자)과 목록·새로·전환·이름·
# 삭제. 메인 서버 WS 핸들러(server/handlers/sessions·conversation)와 관리 라우트(manager/routes/sessions·memory)가 같은 함수를
# 부른다. 전부 동기 함수(asyncio.to_thread로 부른다). memory/service와 같은 관례: 실패는 {ok: False, error[, error_i18n]}(삭제 전 자동
# 백업을 만들지 못해 지우지 않은 것은 code "backup_failed"와 원문 tech도),
# 예외를 내지 않는다, DatabaseManager는 함수 안에서 임포트한다(DB 없는 환경에서도 앱이 뜨게). 메인 서버는 턴마다 DB를 다시
# 읽으므로 어느 쪽에서 불러도 다음 턴부터 반영된다.
# EN: Conversation-session service shared by the WS handlers and the manager routes — title rules (auto title from the
#     first user line, hand-edited title limits) and list/new/switch/rename/delete. Returns {ok, error[, error_i18n]}
#     dicts, never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re

from Core.runtime.ui_text import UiText, tech_value, ui_str, ui_text

logger = logging.getLogger("system.manager.sessions")

TITLE_AUTO_CHARS = 24      # 자동 제목 글자 수 — 첫 사용자 말의 앞부분(스펙 §4-3)
TITLE_MAX_CHARS = 40       # 손 제목 상한(초과는 거부 — 사용자가 알아야 한다)
_WS = re.compile(r"\s+")
_CONTROL = re.compile(r"[\x00-\x08\x0e-\x1f\x7f]")   # 제어 문자(C0·DEL) — 탭·줄바꿈 계열(\x09-\x0d)은 _WS가 공백 하나로 접으므로 뺀다


def _fail(error, **extra) -> dict:
    """실패 응답 — memory/service._fail과 같은 규칙(값이 끼는 문구면 error_i18n 템플릿). service가 이 모듈을 임포트하므로 복제."""
    out = {"ok": False, "error": error, **extra}
    if isinstance(error, UiText):
        out["error"], out["error_i18n"] = str.__str__(error), dict(error.i18n)
    return out


def auto_title(user_text) -> str:
    """첫 사용자 말 → 자동 제목: 제어 문자(C0·DEL)는 지우고, 줄바꿈·연속 공백을 공백 하나로, 앞뒤 공백 제거, 앞 TITLE_AUTO_CHARS자.
    비면 ""(제목을 채우지 않는다). 붙여 넣은 채팅 문장의 제어 문자가 제목에 들어가지 않게 clean_title과 같은 규칙을 쓴다."""
    if not isinstance(user_text, str):
        return ""
    return _WS.sub(" ", _CONTROL.sub("", user_text)).strip()[:TITLE_AUTO_CHARS]


def clean_title(title):
    """손 제목 → 정제된 문자열 또는 None(거부: 비문자열·빈 값·TITLE_MAX_CHARS 초과). 제어 문자(C0·DEL)는 지우고,
    줄바꿈·탭 등 공백류는 공백 하나로 접는다(길이는 정제 뒤 기준)."""
    if not isinstance(title, str):
        return None
    text = _WS.sub(" ", _CONTROL.sub("", title)).strip()
    if not text or len(text) > TITLE_MAX_CHARS:
        return None
    return text


def _as_id(value):
    """세션 id 인자 → 양의 int, 아니면 None(bool·실수·문자열 거부 — 라우트의 int 변환과 WS 페이로드 둘 다 여기서 거른다).
    SQLite INTEGER 범위(64비트) 밖도 거부 — 바인딩에서 OverflowError(sqlite3.Error가 아님)가 나 날 예외 문구가 새기 때문이다."""
    if isinstance(value, bool) or not isinstance(value, int) or value <= 0 or value > 0x7FFF_FFFF_FFFF_FFFF:
        return None
    return value


def _open():
    """연결 가능한 DatabaseManager — DB 파일을 못 열면 None(각 메서드는 스스로 연결하므로 확인용 연결은 바로 닫는다)."""
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    if not db.connect():
        return None
    db.close()
    return db


def list_sessions() -> dict:
    """{ok, error, current_session_id, sessions:[{id, title, created_at, updated_at, count}]} — updated_at 내림차순."""
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), current_session_id=0, sessions=[])
        out = db.list_sessions()
        if out is None:
            return _fail(ui_str("대화 목록을 읽지 못했습니다"), current_session_id=0, sessions=[])
        return {"ok": True, "error": None, **out}
    except Exception as e:
        logger.exception("대화 목록 조회 중 오류")   # loc-ignore
        return _fail(str(e), current_session_id=0, sessions=[])


def new_session() -> dict:
    """새 대화 시작 — 현재 세션이 비어 있으면 재사용(created False), 아니면 새 세션을 현재로. {ok, error, session_id, created,
    boundary_log_id(호환용 — 그 시점 마지막 로그 id)}."""
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), session_id=None, created=False, boundary_log_id=None)
        result = db.start_new_conversation()
        if result is None:
            return _fail(ui_str("새 대화를 시작하지 못했습니다"), session_id=None, created=False, boundary_log_id=None)
        logger.info(f"새 대화 시작 — 세션 {result['session_id']}({'새로 만듦' if result['created'] else '빈 세션 재사용'}), "   # loc-ignore
                    f"마지막 로그 id {result['boundary_log_id']}")   # loc-ignore
        return {"ok": True, "error": None, **result}
    except Exception as e:
        logger.exception("새 대화 시작 중 오류")   # loc-ignore
        return _fail(str(e), session_id=None, created=False, boundary_log_id=None)


def switch_session(session_id) -> dict:
    """현재 세션 전환 — {ok, error, session_id}. 없는 세션·이상한 id는 실패."""
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), session_id=None)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), session_id=None)
        if not db.switch_session(sid):
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), session_id=None)
        logger.info(f"대화 세션 전환 → {sid}")   # loc-ignore
        return {"ok": True, "error": None, "session_id": sid}
    except Exception as e:
        logger.exception("대화 세션 전환 중 오류")   # loc-ignore
        return _fail(str(e), session_id=None)


def rename_session(session_id, title) -> dict:
    """제목 변경 — clean_title로 정제(1~TITLE_MAX_CHARS자). {ok, error, title(저장된 제목)}.
    제목은 사용자 내용이라 로그(패널 로그·진단 파일)에는 본문 대신 글자 수만 남긴다."""
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), title=None)
    cleaned = clean_title(title)
    if cleaned is None:
        return _fail(ui_text("제목은 1~{0}자여야 합니다", TITLE_MAX_CHARS), title=None)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), title=None)
        if not db.rename_session(sid, cleaned):
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), title=None)
        logger.info(f"대화 세션 {sid} 이름 변경({len(cleaned)}자)")   # loc-ignore
        return {"ok": True, "error": None, "title": cleaned}
    except Exception as e:
        logger.exception("대화 세션 이름 변경 중 오류")   # loc-ignore
        return _fail(str(e), title=None)


def delete_session(session_id) -> dict:
    """세션 삭제(그 세션 로그와 거기서 추출된 기억) — {ok, error, current_session_id, deleted_logs, deleted_facts}. 자동 백업이 켜져 있는데
    지우기 전 백업을 만들지 못했으면(Core/db/auto_backup.BackupFailed) 지우지 않고 쉬운 사유와 code "backup_failed"(원문은 tech·로그)."""
    from Core.db.auto_backup import BackupFailed
    empty = {"current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), **empty)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), **empty)
        try:
            out = db.delete_session(sid)
        except BackupFailed as e:
            return _fail(ui_str("지우기 전 백업을 만들지 못해 대화를 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요"), **empty,
                         code="backup_failed", **tech_value(e.cause))
        if out is None:
            return _fail(ui_str("대화를 지우지 못했습니다"), **empty)
        if not out["ok"]:
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), **empty)
        logger.info(f"대화 세션 {sid} 삭제: 로그 {out['deleted_logs']}건·추출 기억 {out['deleted_facts']}건 "   # loc-ignore
                    f"→ 현재 세션 {out['current_session_id']}")   # loc-ignore
        return {"ok": True, "error": None, "current_session_id": out["current_session_id"],
                "deleted_logs": out["deleted_logs"], "deleted_facts": out["deleted_facts"]}
    except Exception as e:
        logger.exception("대화 세션 삭제 중 오류")   # loc-ignore
        return _fail(str(e), **empty)
