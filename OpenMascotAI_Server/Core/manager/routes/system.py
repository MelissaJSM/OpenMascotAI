# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/system.py
# 상태 조회·서버 제어·파일 선택기·자동 선택·종료 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform

from fastapi import APIRouter, HTTPException

import Core.hardware.gpu_info as gpu_info
from Core.__version__ import __version__
from Core.manager import browse, concept_gen
from Core.manager.context import ManagerContext

logger = logging.getLogger("system")


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()
    supervisor, downloads, update_service = ctx.supervisor, ctx.downloads, ctx.update_service

    # ── 상태 / 서버 제어 ─────────────────────────────────────────
    @router.get("/api/state")
    async def get_state():
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        build = await asyncio.to_thread(downloads.llama_installed_build)
        return {
            "status": supervisor.snapshot(),
            "downloads": downloads.snapshot(),
            "gpu": ctx.gpu_payload(infos),
            "llama_installed_build": build,
            "cpu_count": os.cpu_count(),
            "platform": platform.system(),
            "version": __version__,
            "update": update_service.snapshot(),
        }

    # start/restart는 수십 초가 걸리므로 응답을 붙잡지 않는다. 진행 상황은 WS의
    # status/log 이벤트로 흐르고, 중복 호출은 Supervisor의 락이 직렬화한다.
    @router.post("/api/server/start")
    async def server_start():
        if concept_gen.is_running():
            raise HTTPException(409, "컨셉 생성이 진행 중입니다 — 끝난 뒤 서버를 시작하세요")
        ctx.fire(supervisor.start(), "서버 시작")
        return {"ok": True}

    @router.post("/api/server/stop")
    async def server_stop():
        await supervisor.stop()
        return {"ok": True}

    @router.post("/api/server/restart")
    async def server_restart():
        ctx.fire(supervisor.restart(), "서버 재시작")
        return {"ok": True}

    # ── 파일 선택기 / 자동 선택 ──────────────────────────────────
    @router.get("/api/browse")
    async def api_browse(dir: str | None = None, exts: str | None = None):
        roots = await asyncio.to_thread(browse.list_roots)
        if not dir:
            return {"roots": roots, "path": "", "parent": "",
                    "dirs": [], "files": [], "sep": os.sep}
        try:
            # NotADirectoryError뿐 아니라 끊긴 네트워크 드라이브 등 OSError 전반을
            # 404로 바꾼다 — 사용자 입력이 원인인 실패를 500으로 노출하지 않는다.
            out = await asyncio.to_thread(browse.list_dir, dir,
                                          exts.split(",") if exts else None)
        except OSError:
            raise HTTPException(404, "not a directory")
        out["roots"] = roots
        return out

    @router.post("/api/models/autoselect")
    async def models_autoselect(body: dict):
        from Core.LlamaCpp.autoselect import resolve_model_folder
        return await asyncio.to_thread(resolve_model_folder, body.get("folder", ""))

    # ── 종료 ────────────────────────────────────────────────────
    @router.post("/api/shutdown")
    async def api_shutdown():
        logger.info("종료 요청 수신")
        # 정리 중 무엇이 터지든 종료 이벤트는 반드시 세운다 — 여기서 새면
        # 기동 스크립트가 앱을 영영 못 닫는다 (원본 graceful_shutdown과 같은 취지).
        try:
            downloads.cancel_all()
            await supervisor.stop()
        except Exception:
            logger.exception("종료 정리 중 오류 — 종료는 계속합니다")
        finally:
            ctx.shutdown_event.set()
        return {"ok": True}

    return router
