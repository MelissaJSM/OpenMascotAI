# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/export.py
# 대화 내보내기 API(보고서 F9) — GET /api/logs/export?format=md|txt|json&from=&to=&lang=.
# from·to는 날짜(YYYY-MM-DD) 또는 로그 번호(양끝 포함, 둘 다 없으면 전체). 파일 다운로드 응답(Content-Disposition: attachment,
# 파일 이름에 내보낸 날짜·시각)이고, 본문은 chat_export.stream이 DB를 쪽 단위로 읽어 흘려보낸다(큰 기록도 메모리에 다 올리지
# 않는다). 형식·기간이 잘못되면 400, DB를 열 수 없으면 503 — 둘 다 {"detail", "detail_i18n", "code"}.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면([대화 내보내기] 버튼)은 웹 W3 몫.
# EN: GET /api/logs/export — streams the conversation log as Markdown, plain text or JSON (plain-language markers,
#     optional date / log-id range, file-download headers). 400 for a bad format or range, 503 when the DB cannot
#     be opened. Mounted by app.py through ALL_BUILDERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import datetime as dt

from fastapi import APIRouter, Query
from fastapi.responses import JSONResponse, StreamingResponse

from Core.manager import chat_export
from Core.runtime import ui_prefs
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value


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


def build_router(ctx) -> APIRouter:
    """대화 내보내기 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/logs/export")
    async def export_logs(format: str = "md", from_: str | None = Query(None, alias="from"),
                          to: str | None = None, lang: str | None = None):
        """대화 기록 파일을 내려보낸다.

        format: md(기본)·txt·json. from·to: 날짜(YYYY-MM-DD) 또는 로그 번호 — 각각 생략 가능, 양끝 포함, 날짜와 번호를 섞어도
        된다. lang: ko·en(파일 문구 언어 — 웹은 지금 화면 언어를 보낸다. 없거나 모르는 값이면 저장된 패널 언어, 그것도
        없으면 ko). 오류: 400 code bad_format·bad_range,
        503 code db_error. 성공: 200 + Content-Disposition: attachment; filename="openmascotai-chat-YYYYMMDD-HHMMSS.확장자".
        """
        fmt = str(format or "").strip().lower()
        if fmt not in chat_export.FORMATS:
            return _error(400, "bad_format", [ui_fields("msg", "내보내기 형식은 md·txt·json 중 하나입니다")])
        try:
            rng = chat_export.parse_range(from_, to)
        except chat_export.RangeError as e:
            return _error(400, "bad_range", [ui_value("msg", exc_text(e))])
        if lang not in chat_export.LANGUAGES:
            # 저장된 패널 언어 — 새 설치는 저장값이 없어 ""(브라우저가 정한다)일 수 있다: 그때는 한국어
            lang = (await asyncio.to_thread(ui_prefs.effective_language)) or "ko"
        if not await asyncio.to_thread(_db_opens):
            return _error(503, "db_error", [ui_fields("msg", "DB를 열 수 없어 대화를 내보내지 못했습니다")])
        now = dt.datetime.now()
        media_type = chat_export.FORMATS[fmt][0]
        return StreamingResponse(
            chat_export.stream(fmt, rng, lang, now), media_type=media_type,
            headers={"Content-Disposition": f'attachment; filename="{chat_export.filename(fmt, now)}"',
                     "Cache-Control": "no-store"})

    return router
