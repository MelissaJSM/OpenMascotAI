# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/export.py
# 대화 내보내기 API(보고서 F9) — GET /api/logs/export?format=md|txt|json&from=&to=&lang=&session=.
# from·to는 날짜(YYYY-MM-DD) 또는 로그 번호(양끝 포함, 둘 다 없으면 전체). session은 대화 세션 id(선택 — 주어지면 그 세션만,
# 없으면 전체; 스펙 2026-10-08 chat-sessions §5-2). 파일 다운로드 응답(Content-Disposition: attachment,
# 파일 이름에 내보낸 날짜·시각)이고, 본문은 chat_export.stream이 DB를 쪽 단위로 읽어 흘려보낸다(큰 기록도 메모리에 다 올리지
# 않는다). 형식·기간·세션이 잘못되면 400, 데이터 파일을 열 수 없으면 503 — 둘 다 {"detail", "detail_i18n", "code"}.
# 거절 문구는 데이터 탭 '대화 내보내기' 카드의 결과 줄에 그대로 보인다(기본 화면 — 스펙 2026-10-13 control-panel-ui §4-7·§6-2).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면([대화 내보내기] 버튼)은 웹 tabs/sql/chat_export.js.
# EN: GET /api/logs/export — streams the conversation log as Markdown, plain text or JSON (plain-language markers,
#     optional date / log-id range, optional single conversation session, file-download headers). 400 for a bad
#     format, range or session, 503 when the data file cannot be opened. Mounted by app.py through ALL_BUILDERS;
#     the screen is the Data tab's "Export conversation" card (web tabs/sql/chat_export.js).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import datetime as dt
import re
from dataclasses import replace

from fastapi import APIRouter, Query
from fastapi.responses import JSONResponse, StreamingResponse

from Core.manager import chat_export
from Core.runtime import ui_prefs
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value

# session 인자 — ASCII 숫자 15자리까지. 자릿수 한도(15)는 chat_export._LOG_ID와 같다 — 여기는 ASCII 숫자만(_LOG_ID의 \d는
# "１" 같은 비ASCII 십진 숫자도 받는다). 15자리보다 길면 SQLite 정수 범위를 넘을 수 있어 바인딩이 예외를 내고, str.isdigit은 "²" 같은
# 글자도 숫자로 봐서 int()가 실패하므로 쓰지 않는다 — 어느 쪽이든 500이 아니라 400 bad_session이어야 한다.
_SESSION_ID = re.compile(r"[0-9]{1,15}")


def _error(status: int, code: str, problems: list) -> JSONResponse:
    """오류 응답 — {"detail", "detail_i18n"}(웹 api.js·tErr) + 기계가 읽는 code."""
    return JSONResponse(status_code=status, content={**ui_msgs(problems), "code": code})


def _db_opens() -> bool:
    """DB 파일을 열 수 있는가(스레드에서) — 응답 머리를 보내기 전에 확인한다(흘려보내는 도중에는 상태 코드를 바꿀 수 없다)."""
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    try:
        return bool(db.connect())
    finally:
        db.close()


def _session_exists(session_id: int) -> bool:
    """세션이 실제로 있는가(스레드에서) — 없으면 400 bad_session."""
    from Core.db.sql import DatabaseManager
    return DatabaseManager().session_exists(session_id)


def build_router(ctx) -> APIRouter:
    """대화 내보내기 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/logs/export")
    async def export_logs(format: str = "md", from_: str | None = Query(None, alias="from"),
                          to: str | None = None, lang: str | None = None, session: str | None = None):
        """대화 기록 파일을 내려보낸다.

        format: md(기본)·txt·json. from·to: 날짜(YYYY-MM-DD) 또는 로그 번호 — 각각 생략 가능, 양끝 포함, 날짜와 번호를 섞어도
        된다. lang: ko·en(파일 문구 언어 — 웹은 지금 화면 언어를 보낸다. 없거나 모르는 값이면 저장된 패널 언어, 그것도
        없으면 ko). session: 세션 id(선택) — 그 세션만. 비면 전체. 숫자가 아니거나 없는 세션이면 400 code bad_session.
        오류: 400 code bad_format·bad_range·bad_session,
        503 code db_error. 성공: 200 + Content-Disposition: attachment; filename="openmascotai-chat-YYYYMMDD-HHMMSS.확장자".
        """
        fmt = str(format or "").strip().lower()
        if fmt not in chat_export.FORMATS:
            return _error(400, "bad_format", [ui_fields("msg", "내보내기 형식은 md·txt·json 중 하나입니다")])
        try:
            rng = chat_export.parse_range(from_, to)
        except chat_export.RangeError as e:
            return _error(400, "bad_range", [ui_value("msg", exc_text(e))])
        # 세션 문법 검사는 형식·기간처럼 DB 상태와 무관하게 400 — DB 확인(503)보다 먼저
        session_text = str(session or "").strip()
        if session_text and not _SESSION_ID.fullmatch(session_text):
            return _error(400, "bad_session", [ui_fields("msg", "없는 대화입니다 — {0}", session_text[:16])])
        if lang not in chat_export.LANGUAGES:
            # 저장된 패널 언어 — 새 설치는 저장값이 없어 ""(브라우저가 정한다)일 수 있다: 그때는 한국어
            lang = (await asyncio.to_thread(ui_prefs.effective_language)) or "ko"
        if not await asyncio.to_thread(_db_opens):
            return _error(503, "db_error", [ui_fields("msg", "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 "
                                                             "시도하세요")])
        # 세션 존재 검사만 DB를 열 수 있다고 확인한 뒤에 — 못 열 때 "없는 세션"(400)으로 잘못 알리지 않게
        session_id = int(session_text) if session_text else None
        if session_id is not None and not await asyncio.to_thread(_session_exists, session_id):
            return _error(400, "bad_session", [ui_fields("msg", "없는 대화입니다 — {0}", session_text[:16])])
        rng = replace(rng, session_id=session_id)
        now = dt.datetime.now()
        media_type = chat_export.FORMATS[fmt][0]
        return StreamingResponse(
            chat_export.stream(fmt, rng, lang, now), media_type=media_type,
            headers={"Content-Disposition": f'attachment; filename="{chat_export.filename(fmt, now)}"',
                     "Cache-Control": "no-store"})

    return router
