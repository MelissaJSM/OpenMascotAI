# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/tts.py
# 목소리 미리 듣기 API(보고서 F18) — POST /api/tts/preview가 TTS 서버에 직접 합성을 요청해 wav를 돌려준다(말 속도 적용).
# 거절 사유는 관리 패널 '목소리' 카드의 상태 줄에 그대로 보이므로 화면 이름(목소리·목소리 사용·설정 적용)으로 쓴다
# (스펙 2026-10-13 control-panel-ui §4-2 — 옛 'TTS 사용·GPU 모드·CPU 모드' 칸은 없다).
# 거절: 요청 형식 400(bad_request)·참조 파일 400(bad_path), 메인 서버 꺼짐·준비 전 503(server_off·server_not_ready),
# TTS 꺼짐 503(tts_off)·TTS 준비 전 503(tts_not_ready), 대화 중 409(busy_chat)·합성 중 409(busy_tts), TTS 서버 오류 502
# (tts_failed — 서버가 오류로 답했으면 다른 목소리 파일로, 닿지 못했거나 제때 답이 없으면 홈 [다시 시작]으로) — 전부 {"detail", "detail_i18n",
# "code", "tech", "tech_i18n"}: detail은 쉬운 말과 할 일, 원문(받은 경로·형식 이름·합성 실패 사유 — "HTTP 500"·"ConnectError" 등)은 tech(웹
# '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6). 규칙은 Core/manager/tts_preview, 말 속도는 Core/speech/tts_speed.
# 감정별 내장 기본값 조회(GET /api/tts/ref-audio/defaults)는 routes/config.py에 있다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면(목소리 카드 [미리 듣기])은 웹 W3 몫.
# EN: POST /api/tts/preview — synthesizes a preview through the running TTS server with the per-launch key and returns
#     audio/wav (speaking speed applied). 400/409/502/503 carry {"detail", "detail_i18n", "code", "tech", "tech_i18n"} — a plain
#     reason plus the raw cause for the panel's "Details" fold.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter
from fastapi.responses import JSONResponse, Response

import Core.runtime.server_config as server_config
from Core.manager import tts_preview
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import ui_fields, ui_msgs, ui_value
from Core.speech import tts_speed


def _error(status: int, code: str, problem: dict, tech="") -> JSONResponse:
    """오류 응답 — {"detail", "detail_i18n"}(웹 tErr — 쉬운 말) + 기계가 읽는 code + 원문 tech·tech_i18n(웹 '▸ 자세히', 없으면 "")."""
    return JSONResponse(status_code=status, content={**ui_msgs([problem]), "code": code, **ui_value("tech", tech)})


def _unavailable(ctx: ManagerContext):
    """메인 서버·TTS가 미리듣기를 받을 수 없으면 503 응답, 받을 수 있으면 None(감독자 상태만 본다 — 메인 서버는 묻지 않는다)."""
    sup = ctx.supervisor
    if not sup.procs["main"].alive:
        return _error(503, "server_off", ui_fields("msg", "서버가 꺼져 있습니다 — 홈에서 [시작]을 누른 뒤 미리 들어 보세요"))
    if not sup.procs["tts"].alive:
        if int(getattr(server_config.TTS, "TTS_MODE", 0)) == 0:
            return _error(503, "tts_off", ui_fields("msg", "목소리가 꺼져 있습니다 — '목소리 사용'을 '예'로 바꾸고 [설정 적용]을 "
                                                         "누른 뒤 다시 누르세요"))
        return _error(503, "tts_not_ready", ui_fields("msg", "목소리가 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
    if sup.snapshot().get("tts") != "running":
        return _error(503, "tts_not_ready", ui_fields("msg", "목소리가 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
    return None


def build_router(ctx: ManagerContext) -> APIRouter:
    """미리듣기 라우터를 만든다. ctx.supervisor(메인·TTS 생존·TTS 램프·이번 기동의 TTS 키)를 쓴다."""
    router = APIRouter()

    @router.post("/api/tts/preview")
    async def preview(data: dict):
        """목소리 미리 듣기 — body {"emotion", "path"?, "text"?, "lang"?, "sentence"?, "text_lang"?, "speed"?} → audio/wav.

        path를 비우면 그 감정의 내장 기본 목소리. sentence를 비우면 합성 언어별 기본 문장. text_lang·speed를 비우면 저장된 값.
        저장하지 않은 목소리 카드 값을 그대로 들어 볼 수 있다(아무것도 저장하지 않는다)."""
        try:
            req = tts_preview.parse_request(data or {})
            real_path = await asyncio.to_thread(tts_preview.check_ref_path, req.path) if req.path else ""
        except tts_preview.PreviewError as e:
            return _error(e.status, e.code, e.problem, e.tech)
        refused = _unavailable(ctx)
        if refused is not None:
            return refused
        state = await tts_preview.main_state()
        if state is None:
            return _error(503, "server_not_ready", ui_fields("msg", "서버가 아직 준비 중입니다 — 준비가 끝난 뒤 다시 누르세요"))
        if state.get("turn_active"):
            return _error(409, "busy_chat", ui_fields("msg", "캐릭터와 대화하는 중에는 미리 들을 수 없습니다 — 대답이 끝난 뒤 다시 "
                                                             "누르세요"))
        if state.get("tts_busy"):
            return _error(409, "busy_tts", ui_fields("msg", "캐릭터가 말할 목소리를 만드는 중입니다 — 잠시 뒤 다시 누르세요"))
        wav, reason = await tts_preview.post_tts(tts_preview.build_payload(req, real_path), ctx.supervisor.tts_api_key())
        if wav is None:
            # TTS 서버가 답은 했는데 소리를 주지 못했으면("HTTP nnn" — post_tts) 그 목소리 파일 탓일 수 있다. 닿지 못했거나("ConnectError" 같은
            # 예외 이름) 제때 답이 없으면("60s timeout") 파일 탓이 아니다 — 다른 파일 대신 서버를 다시 켜 보라고 한다
            if reason.startswith("HTTP "):
                problem = ui_fields("msg", "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 다른 목소리 파일로 들어 보세요")
            else:
                problem = ui_fields("msg", "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 홈에서 [다시 시작]을 누르세요")
            return _error(502, "tts_failed", problem, reason)
        wav = await asyncio.to_thread(tts_speed.apply_speed, wav, req.speed)
        return Response(content=wav, media_type="audio/wav", headers={"Cache-Control": "no-store"})

    return router
