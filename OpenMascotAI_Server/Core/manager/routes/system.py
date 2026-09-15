# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/system.py
# 상태 조회·서버 제어·파일 선택기·LLM 모델 목록·종료 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform

from fastapi import APIRouter, HTTPException

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.hardware import nvidia_driver
from Core.__version__ import __version__
from Core.LlamaCpp.autoselect import describe_model_folder, is_under, list_model_folders
from Core.manager import browse, concept_gen
from Core.manager.context import ManagerContext
from Core.manager.registry import lora_items_payload
from Core.runtime.ui_text import ui_fields, ui_str, ui_value

logger = logging.getLogger("system")


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()
    supervisor, downloads, update_service = ctx.supervisor, ctx.downloads, ctx.update_service

    # ── 상태 / 서버 제어 ─────────────────────────────────────────
    @router.get("/api/state")
    async def get_state():
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        builds = await asyncio.to_thread(downloads.llama_installed_builds)
        avail = nvidia_driver.cuda_availability(infos)
        return {
            "status": supervisor.snapshot(),
            "downloads": downloads.snapshot(),
            "gpu": ctx.gpu_payload(infos),
            "llama_installed_build": builds["vulkan"],     # 기존 호환 (Vulkan)
            "llama_installed_builds": builds,
            # cuda_supported/cuda_availability/llama_installed_builds는 LLM 탭 백엔드
            # 드롭다운과 라이브러리 탭 CUDA 행 표시용 (스펙 2026-09-07 §5-2·§5-3).
            "cuda_supported": platform.system() == "Windows",
            "cuda_availability": {"version": avail.version, **ui_value("reason", avail.reason)},
            # cuda_item은 라이브러리 탭 CUDA 행 전용 — 위 cuda_availability는 요청마다
            # 다시 열거한 값이라, 기동 때 열거가 일시적으로 실패했으면 실제 행(잡 구성)과
            # 어긋난다. 행 제목은 잡을 만든 근거와 같은 값을 봐야 한다 (스펙 §5-3).
            "cuda_item": downloads.cuda_item_payload(),
            "cpu_count": os.cpu_count(),
            "platform": platform.system(),
            "version": __version__,
            "update": update_service.snapshot(),
            "lora_items": lora_items_payload(),
        }

    # start/restart는 수십 초가 걸리므로 응답을 붙잡지 않는다. 진행 상황은 WS의
    # status/log 이벤트로 흐르고, 중복 호출은 Supervisor의 락이 직렬화한다.
    @router.post("/api/server/start")
    async def server_start():
        if concept_gen.is_running():
            raise HTTPException(409, ui_str("컨셉 생성이 진행 중입니다 — 끝난 뒤 서버를 시작하세요"))
        ctx.fire(supervisor.start(), "서버 시작")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.post("/api/server/stop")
    async def server_stop():
        await supervisor.stop()
        return {"ok": True}

    @router.post("/api/server/restart")
    async def server_restart():
        ctx.fire(supervisor.restart(), "서버 재시작")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    # ── 파일 선택기(참조 음성 탭) ──────────────────────────────────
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

    # ── LLM 모델 목록 (LLM 탭 드롭다운, 스펙 2026-09-02 llm-model-dropdown §2-1) ──
    @router.get("/api/models/llm")
    async def models_llm():
        """Models/LLM/ 하위 폴더 나열 + 현재 설정이 그 밖이면 '(외부)' 항목.
        스캔(autoselect)도 외부 판정(realpath)도 디스크를 만지므로 통째로 스레드에 넘긴다 —
        LOCATION이 죽은 네트워크 경로면 이벤트 루프가 멎는다. 루트·LOCATION도 같은 스레드에서 읽어
        PUT /api/config와 겹쳐도 한 스냅샷으로 판정한다."""
        def scan():
            # 다운로드 저장 레이아웃(download_jobs.HfRepoJob: <save_dir>/LLM/<키>)과 같은 루트
            root = os.path.join(server_config.DOWNLOAD_DIR, "LLM")
            models = list_model_folders(root)
            external = None
            location = str(server_config.LLM.LOCATION or "").strip()
            if location and not is_under(location, root):
                external = describe_model_folder(location)
                external.update(ui_fields("id", "(외부) {0}", external["id"]))     # 표시 이름(id_i18n) — model_select.js
            return {"root": root, "models": models, "external": external}

        return await asyncio.to_thread(scan)

    @router.post("/api/models/open-folder")
    async def models_open_folder(body: dict | None = None):
        """LLM 탭 "폴더 열기" — 선택한 모델 폴더(LoRA도 여기 넣는다)나 Models/LLM 루트를 탐색기로 연다.
        허용 범위: 루트 자신·루트 하위·현재 설정 LOCATION(외부 모델)뿐 — 임의 경로 열기는 400."""
        root = os.path.join(server_config.DOWNLOAD_DIR, "LLM")
        folder = str((body or {}).get("folder") or "").strip() or root

        def same(a, b):
            return os.path.normcase(os.path.realpath(a)) == os.path.normcase(os.path.realpath(b))

        location = str(server_config.LLM.LOCATION or "").strip()
        if not (same(folder, root) or is_under(folder, root) or (location and same(folder, location))):
            raise HTTPException(400, ui_str("모델 폴더(Models/LLM 하위)나 현재 설정 경로만 열 수 있습니다"))
        if same(folder, root):
            os.makedirs(root, exist_ok=True)   # 신규 설치 — 폴더를 넣을 곳을 만들어서 보여준다
            folder = root
        if not os.path.isdir(folder):
            raise HTTPException(404, ui_str("폴더가 없습니다"))
        await asyncio.to_thread(browse.open_folder, folder)
        return {"ok": True, "folder": folder}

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
