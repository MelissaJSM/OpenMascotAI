# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/diagnostics.py
# 진단 묶음 API(보고서 F12) — GET /api/diagnostics/bundle은 zip 파일 다운로드, /api/diagnostics/bundle/preview는 같은 내용을
# 파일별 글로 돌려준다(웹이 저장 전에 보여 줄 수 있게). 묶음 내용·가리기 규칙은 diag_bundle·redact. zip은 메모리에서 만든다.
# 이벤트 루프가 가진 재료(감독자 상태·GPU 스냅샷·로그 재생 버퍼·이번 기동의 보조 서버 키)를 루프에서 떠 두고, 디스크·DB·비밀값을
# 읽는 나머지는 워커 스레드에서 만든다. 진단 로그 파일 켜기·끄기(/api/diagnostics/log-file)는 routes/maintenance.py.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면([진단 묶음 저장])은 웹 W3 몫.
# EN: GET /api/diagnostics/bundle (zip download built in memory) and /api/diagnostics/bundle/preview (the same files as
#     text) — content and redaction rules live in diag_bundle / redact. Mounted by app.py through ALL_BUILDERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import datetime as dt

from fastapi import APIRouter
from fastapi.responses import Response

from Core.manager import diag_bundle
from Core.manager.context import ManagerContext


def _inputs(ctx: ManagerContext) -> diag_bundle.BundleInputs:
    """이벤트 루프에서 재료를 뜬다 — 감독자 상태·GPU 스냅샷(다시 열거하지 않는다)·로그 재생 버퍼·보조 서버 키·업데이트 상태."""
    gpus = ctx.latest_gpus()
    return diag_bundle.BundleInputs(
        now=dt.datetime.now(), status=ctx.supervisor.snapshot(), gpus=gpus,
        gpu_error=str(ctx.gpu_payload(gpus).get("error") or ""), log_events=ctx.bus.replay_snapshot(),
        runtime_secrets=ctx.supervisor.child_secret_values(), update=ctx.update_service.snapshot(),
        downloads=ctx.downloads)


def build_router(ctx: ManagerContext) -> APIRouter:
    """진단 묶음 라우터를 만든다. ctx의 supervisor·bus·downloads·update_service·latest_gpus·gpu_payload를 읽기만 한다."""
    router = APIRouter()

    @router.get("/api/diagnostics/bundle")
    async def diagnostics_bundle():
        """진단 묶음 zip — Content-Disposition: attachment; filename="openmascotai-diagnostics-YYYYMMDD-HHMMSS.zip".
        파일: README.txt·system.json·settings.json·essential_files.json·diagnosis.txt·panel_log_tail.txt
        (+ 진단 로그 파일을 켜 두었으면 server_log_tail.txt)."""
        inputs = _inputs(ctx)
        files = await asyncio.to_thread(diag_bundle.build_files, inputs)
        data = await asyncio.to_thread(diag_bundle.build_zip, files, inputs.now)
        return Response(content=data, media_type="application/zip",
                        headers={"Content-Disposition": f'attachment; filename="{diag_bundle.filename(inputs.now)}"',
                                 "Cache-Control": "no-store"})

    @router.get("/api/diagnostics/bundle/preview")
    async def diagnostics_bundle_preview():
        """진단 묶음에 들어갈 파일들을 글로 — {"filename", "files": [{"name", "text"}]}(zip과 같은 순서·같은 가리기)."""
        inputs = _inputs(ctx)
        files = await asyncio.to_thread(diag_bundle.build_files, inputs)
        return {"filename": diag_bundle.filename(inputs.now),
                "files": [{"name": name, "text": text} for name, text in files.items()]}

    return router
