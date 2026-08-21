# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/app.py
# 관리용 FastAPI 앱 — 정적 UI 서빙 + REST + WebSocket 이벤트 채널.
# 메인 Lucia 서버(Core/server/app.py)와 별개로, UI와 수명을 같이한다.
# 무거운 동기 작업(파일 IO/DB/GPU 조회)은 전부 asyncio.to_thread로 밀어
# 이벤트 루프(=WS 이벤트 스트림)가 멈추지 않게 한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import contextlib
import json
import logging
import os
import platform
import threading
from contextlib import asynccontextmanager
from urllib.parse import urlparse

from fastapi import (FastAPI, HTTPException, Request, UploadFile, WebSocket,
                     WebSocketDisconnect)
from fastapi.responses import FileResponse, JSONResponse
from fastapi.staticfiles import StaticFiles
from starlette.background import BackgroundTask

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.__version__ import __version__
from Core.manager import browse, config_service, db_service, startup_checks
from Core.manager.downloads import DownloadManager
from Core.manager.event_bus import EventBus
from Core.manager.log_bus import setup_manager_loggers
from Core.manager.supervisor import Supervisor
from Core.manager.update.service import UpdateService

logger = logging.getLogger("system")
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WEB_DIR = os.path.join(PROJECT_ROOT, "Ui", "web")

GPU_POLL_INTERVAL = 1.0     # GPU 사용량 발행 주기 (초)

# 상태를 바꾸는 메서드 — Origin 검사 대상
_WRITE_METHODS = frozenset({"POST", "PUT", "PATCH", "DELETE"})
# 관리 서버는 루프백 전용이다. 브라우저가 붙인 Origin이 루프백이 아니면
# 외부 페이지가 사용자의 브라우저를 빌려 관리 API를 때리는 것이므로 막는다.
_LOOPBACK_HOSTS = frozenset({"127.0.0.1", "localhost", "::1", "[::1]"})


def origin_allowed(origin: str | None) -> bool:
    """Origin이 없으면(비브라우저 curl 등) 허용, 있으면 루프백 오리진만 허용한다.

    CSRF 방어 목적 — 브라우저는 교차 출처 요청에 Origin을 반드시 붙이므로,
    "없음"은 브라우저가 아니라는 뜻이고 "다른 호스트"는 남의 페이지라는 뜻이다.
    """
    if not origin:
        return True
    try:
        host = urlparse(origin).hostname
    except ValueError:
        return False
    return host in _LOOPBACK_HOSTS


def _migrate_legacy_config(path: str) -> bool:
    """구버전 config.json 1회 이관 — DB(serverSettings)로 흡수하고 .migrated로 개명.

    설정 단일화(2026-08-07) 이후 설정의 단일 출처는 DB다. 기존 사용자의
    config.json이 남아 있으면 기동 시 한 번만: 현 전역 스냅샷 위에 파일 값을
    머지해 _apply → save_command로 DB upsert → 파일을 config.json.migrated로
    개명한다 (재이관 방지 + 수동 복구 보존). 어떤 실패(깨진 json·DB 오류)도
    기동을 막지 않는다 — 경고만 남기고 파일은 그대로 둬 다음 기동에서
    재시도(또는 수동 복구)하게 한다.

    Returns:
        bool: 이관을 완료(개명까지)했으면 True
    """
    if not path or not os.path.isfile(path):
        return False
    try:
        with open(path, "r", encoding="utf-8") as f:
            legacy = json.load(f)
        merged = server_config.snapshot()
        if "TTS_MODE" not in legacy and "TTS_ENABLE" in legacy:
            # 아주 구버전(bool TTS_ENABLE만 존재): 스냅샷의 TTS_MODE가 항상
            # 우선돼 버리므로 빼서 _apply의 TTS_ENABLE 폴백이 살아나게 한다
            merged.pop("TTS_MODE", None)
        merged.update(legacy)
        server_config._apply(merged)
        if not db_service.save_command():
            logger.warning(f"config.json 이관 중 DB 저장 실패 — "
                           f"다음 기동에서 재시도합니다: {path}")
            return False
        os.replace(path, path + ".migrated")
        logger.info(f"config.json 설정을 DB로 이관했습니다 — "
                    f"{os.path.basename(path)}.migrated로 개명 (설정은 이제 DB에만 저장)")
        return True
    except Exception as e:
        logger.warning(f"config.json 이관 실패(무시하고 기동): {e}")
        return False


def create_app(config_path: str | None = None, save_dir: str | None = None,
               run_startup_checks: bool = True) -> FastAPI:
    """관리 FastAPI 앱을 만든다.

    Args:
        config_path: 구버전 config.json 이관 훅이 살펴볼 경로
            (기본: 프로젝트 루트의 config.json). 설정 자체는 DB에서 읽는다 —
            이 파일이 존재하면 기동 시 1회 DB로 흡수 후 .migrated로 개명한다.
        save_dir: 모델 다운로드 폴더 (기본: 프로젝트 루트/Models)
        run_startup_checks: 기동 점검(필수 파일·업데이트) 백그라운드 실행 여부
    """
    bus = EventBus()
    setup_manager_loggers(bus)
    _migrate_legacy_config(config_path or server_config.DEFAULT_CFG)
    save_dir = os.path.normpath(save_dir or os.path.join(PROJECT_ROOT, "Models"))
    os.makedirs(save_dir, exist_ok=True)
    server_config.DOWNLOAD_DIR = save_dir

    supervisor = Supervisor(bus, workdir=PROJECT_ROOT)
    downloads = DownloadManager(bus, save_dir=save_dir)
    shutdown_event = threading.Event()
    background: set[asyncio.Task] = set()

    def _fire(coro, what: str) -> asyncio.Task:
        """응답을 붙잡지 않는 작업을 띄운다.

        create_task의 반환값을 버리면 (1) GC가 태스크를 거둬가 취소될 수 있고
        (2) 예외가 아무 데도 안 남는다. 강참조를 보관하고 완료 콜백에서 예외를
        system 로거로 흘려 웹 로그창에 보이게 한다.
        """
        task = asyncio.create_task(coro)
        background.add(task)

        def _done(t: asyncio.Task):
            background.discard(t)
            if t.cancelled():
                return
            exc = t.exception()
            if exc is not None:
                logger.error(f"{what} 실패: {exc!r}", exc_info=exc)

        task.add_done_callback(_done)
        return task

    # ── 서버 자체 업데이트 ───────────────────────────────────────
    # ArchiveJob(key=ServerUpdate)을 downloads.jobs에 끼워 넣으므로 진행률·취소는
    # 기존 /api/downloads/* 경로를 그대로 쓴다. stage 준비가 끝나면(잡 스레드)
    # on_staged → 루프에서 Supervisor.stop → 적용기 기동 → 관리 패널 종료.
    update_service = UpdateService(bus, PROJECT_ROOT, downloads, current_version=__version__)
    update_service.cleanup_leftovers()     # 직전 업데이트의 _update/ → update-last.log

    async def _finish_update_apply():
        try:
            await supervisor.stop()
            if not update_service.launch_applier():
                # 적용기를 못 띄웠다 — 멈춘 서버를 되살리고 관리 패널은 그대로 둔다
                _fire(supervisor.start(), "적용 실패 후 서버 재시작")
                return
        except Exception:
            logger.exception("[업데이트] 적용 준비 중 오류")
            update_service.mark_failed("적용 준비 중 오류")
            return
        shutdown_event.set()

    def _on_staged():
        # 잡 스레드에서 호출된다 — 코루틴은 반드시 루프 스레드에서 스케줄해야 한다(create_task는 스레드 안전하지 않다).
        loop = bus.loop
        if loop is None or loop.is_closed():
            logger.error("[업데이트] 이벤트 루프 없음 — 적용을 시작할 수 없습니다")
            update_service.mark_failed("이벤트 루프 없음")
            return
        coro = _finish_update_apply()
        try:
            loop.call_soon_threadsafe(_fire, coro, "서버 업데이트 적용")
        except RuntimeError:
            # is_closed() 검사와 스케줄 사이에 루프가 닫힌 경우(TOCTOU) — 코루틴을 닫아 경고를 남기지 않는다
            coro.close()
            logger.error("[업데이트] 이벤트 루프 닫힘 — 적용을 시작할 수 없습니다")
            update_service.mark_failed("이벤트 루프 닫힘")
    update_service.on_staged = _on_staged

    # ── 수명 주기 ────────────────────────────────────────────────
    def _gpu_payload(infos: list) -> dict:
        """GPU 목록 + (비었을 때만) 조회 실패 사유.

        프런트는 error로 'GPU 없음'과 'Vulkan 조회 실패'를 구분한다 — 실패 틱에서
        빈 목록을 그대로 반영하면 사용자의 GPU 선택/비율이 지워지기 때문이다.
        get_gpu_status()는 None을 돌려줄 수 있어 여기서 빈 문자열로 정규화한다.
        """
        return {"list": infos,
                "error": (gpu_info.get_gpu_status() or "") if not infos else ""}

    async def _gpu_loop():
        while True:
            try:
                infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
                bus.publish("gpu", _gpu_payload(infos))
            except asyncio.CancelledError:
                raise
            except Exception as e:
                logger.warning(f"GPU 모니터링 오류: {e}")
            await asyncio.sleep(GPU_POLL_INTERVAL)

    def _startup_checks():
        startup_checks.log_essential_check()
        startup_checks.log_llamacpp_update_check()
        startup_checks.log_server_update_check(update_service)

    @asynccontextmanager
    async def lifespan(app: FastAPI):
        bus.bind_loop(asyncio.get_running_loop())
        gpu_task = asyncio.create_task(_gpu_loop())
        if run_startup_checks:
            threading.Thread(target=_startup_checks, daemon=True,
                             name="manager-startup-checks").start()
        logger.info(f"관리 서버 초기화 완료 (DOWNLOAD_DIR={save_dir})")
        try:
            yield
        finally:
            # 정리는 단계별 best-effort — 한 단계가 터져도 다음 단계는 반드시 돈다.
            # 여기서 예외가 새면 ASGI shutdown이 실패로 끝나면서 자식 프로세스
            # (llama-server/TTS)가 살아남는다.
            try:
                gpu_task.cancel()
                with contextlib.suppress(asyncio.CancelledError):
                    await gpu_task
            except Exception:
                logger.exception("GPU 모니터링 종료 중 오류")
            try:
                downloads.cancel_all()
            except Exception:
                logger.exception("다운로드 취소 중 오류")
            try:
                await supervisor.stop()
            except Exception:
                logger.exception("서버 정지 중 오류")

    app = FastAPI(title="OpenMascotAI Manager", lifespan=lifespan)
    app.state.bus = bus
    app.state.supervisor = supervisor
    app.state.downloads = downloads
    app.state.shutdown_event = shutdown_event
    app.state.update_service = update_service

    @app.middleware("http")
    async def guard_origin(request: Request, call_next):
        if (request.method in _WRITE_METHODS
                and not origin_allowed(request.headers.get("origin"))):
            logger.warning(f"교차 출처 요청 차단: {request.headers.get('origin')} "
                           f"→ {request.method} {request.url.path}")
            return JSONResponse({"detail": "cross-origin request rejected"},
                                status_code=403)
        return await call_next(request)

    # ── 상태 / 서버 제어 ─────────────────────────────────────────
    @app.get("/api/state")
    async def get_state():
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        build = await asyncio.to_thread(downloads.llama_installed_build)
        return {
            "status": supervisor.snapshot(),
            "downloads": downloads.snapshot(),
            "gpu": _gpu_payload(infos),
            "llama_installed_build": build,
            "cpu_count": os.cpu_count(),
            "platform": platform.system(),
            "version": __version__,
            "update": update_service.snapshot(),
        }

    # start/restart는 수십 초가 걸리므로 응답을 붙잡지 않는다. 진행 상황은 WS의
    # status/log 이벤트로 흐르고, 중복 호출은 Supervisor의 락이 직렬화한다.
    @app.post("/api/server/start")
    async def server_start():
        _fire(supervisor.start(), "서버 시작")
        return {"ok": True}

    @app.post("/api/server/stop")
    async def server_stop():
        await supervisor.stop()
        return {"ok": True}

    @app.post("/api/server/restart")
    async def server_restart():
        _fire(supervisor.restart(), "서버 재시작")
        return {"ok": True}

    # ── 설정 ─────────────────────────────────────────────────────
    # 단일 출처는 DB(serverSettings)다. server_config 전역은 항상 DB와 동기
    # (PUT/이관 훅이 _apply+save_command로 보장)이므로 GET은 전역 스냅샷을 쓴다.
    @app.get("/api/config")
    async def get_config():
        data = server_config.snapshot()
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {"config": data,
                "gpu_valid": config_service.validate_gpu_config(
                    data.get("GPU_DEVICES", []), current)}

    @app.put("/api/config")
    async def put_config(data: dict):
        # 참조 음성 덮어쓰기는 저장 전에 검증한다 — 원본(data) 기준으로 검사해야
        # parse가 조용히 버리는 미지 감정 키도 거부할 수 있다. 거부면 전역·DB 불변.
        warnings: list[str] = []
        if "TTS_REF_AUDIO_OVERRIDES" in data:
            errors, warnings = await asyncio.to_thread(
                config_service.validate_ref_audio, data["TTS_REF_AUDIO_OVERRIDES"])
            if errors:
                raise HTTPException(400, " / ".join(errors))
        # 현 스냅샷 위에 얕은 머지 — 프런트가 전체 스냅샷을 보내는 정상 경로에서는
        # 결과가 같고, 일부 키만 담긴 요청이 와도 무관한 기존 설정이 통째로
        # 날아가지 않는다. 저장 경로는 save_command 하나 — config.json 접근 없음.
        merged = server_config.snapshot()
        merged.update(data)
        server_config._apply(merged)
        db_saved = await asyncio.to_thread(db_service.save_command)
        restarted = False
        if supervisor.procs["main"].alive:
            _fire(supervisor.restart(), "설정 변경 후 재시작")
            restarted = True
        return {"ok": True, "restarted": restarted, "db_saved": db_saved,
                "warnings": warnings}

    @app.get("/api/tts/ref-audio/defaults")
    async def tts_ref_audio_defaults():
        """감정 5종의 내장 참조 음성 기본값 — UI가 '기본' 행을 그릴 때 쓴다.
        tts_client는 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙)."""
        from Core.ai import tts_client
        return {
            "emotions": [
                {"key": key, "label": tts_client.EMOTION_LABELS[key],
                 **tts_client.default_ref_audio(key)}
                for key in server_config.TTS_EMOTION_KEYS
            ],
            "langs": list(server_config.TTS_PROMPT_LANGS),
        }

    # ── RAG 진단 (SQL 탭) ────────────────────────────────────────
    @app.post("/api/rag/test")
    async def rag_test():
        """ddgs 웹 검색 1회 실행 — 검색 차단 환경 진단용.

        rag_search(ddgs)는 지연 import — 관리 서버 기동 경로에 ddgs 비용을
        얹지 않는다 (기동 지연 로딩 원칙). 실패는 500이 아니라 ok=False.
        """
        def probe():
            import time as _time
            from Core.ai import rag_search
            t0 = _time.perf_counter()
            docs = rag_search.run_ddgs_search("오늘 날씨", "text", 3)
            elapsed = int((_time.perf_counter() - t0) * 1000)
            return docs, elapsed

        try:
            docs, elapsed = await asyncio.wait_for(asyncio.to_thread(probe), timeout=20.0)
        except asyncio.TimeoutError:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": None, "error": "20초 안에 응답이 없습니다 — 네트워크/방화벽을 확인하세요"}
        except Exception as e:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": None, "error": str(e)}
        if not docs:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": elapsed, "error": "검색 결과 0건 — 네트워크 또는 검색 엔진 차단 가능성"}
        return {"ok": True, "count": len(docs),
                "first_title": (docs[0].get("title") or "")[:80],
                "elapsed_ms": elapsed, "error": None}

    # ── DB 상태·로그 초기화 (SQL 탭) ────────────────────────────
    @app.get("/api/db/status")
    async def db_status():
        return await asyncio.to_thread(db_service.status)

    @app.post("/api/db/clear-logs")
    async def db_clear_logs():
        return await asyncio.to_thread(db_service.clear_logs)

    @app.post("/api/db/reset-settings")
    async def db_reset_settings():
        """설정을 스키마 기본값으로 초기화. 메인 서버 실행 중이면 재시작으로 반영
        (PUT /api/config의 설정 변경 후 재시작과 동일 패턴)."""
        result = await asyncio.to_thread(db_service.reset_settings)
        restarted = False
        if result.get("ok") and supervisor.procs["main"].alive:
            _fire(supervisor.restart(), "설정 초기화 후 재시작")
            restarted = True
        return {**result, "restarted": restarted}

    # ── DB 브라우저 (SQL 탭 구조화 뷰어) ─────────────────────────
    # 안전 규칙(식별자 실존 검증·PK 편집 거부·삭제 화이트리스트)은 전부
    # db_service.browse_*가 수행한다 — 라우트는 배선만.
    @app.get("/api/db/browse/tables")
    async def db_browse_tables():
        return await asyncio.to_thread(db_service.browse_tables)

    @app.get("/api/db/browse/rows")
    async def db_browse_rows(table: str = "", limit: int = 50, offset: int = 0):
        return await asyncio.to_thread(db_service.browse_rows, table, limit, offset)

    @app.post("/api/db/browse/update")
    async def db_browse_update(body: dict):
        return await asyncio.to_thread(
            db_service.browse_update, body.get("table", ""), body.get("pk"),
            body.get("column", ""), body.get("value"))

    @app.post("/api/db/browse/delete-row")
    async def db_browse_delete_row(body: dict):
        return await asyncio.to_thread(
            db_service.browse_delete_row, body.get("table", ""), body.get("pk"))

    # ── DB 백업(내보내기)·복원(가져오기) (SQL 탭) ────────────────
    @app.get("/api/db/export")
    async def db_export():
        # 스냅샷(backup API)이라 메인 서버 실행 중에도 안전 — 상태 검사 없음
        out = await asyncio.to_thread(db_service.export_snapshot)
        if not out["ok"]:
            # 실패는 JSON — 프런트가 Content-Type으로 파일/오류를 구분한다
            return {"ok": False, "error": out["error"]}
        # 임시 파일은 전송 완료 후 BackgroundTask가 지운다 (export_snapshot 계약)
        return FileResponse(out["path"], filename=out["filename"],
                            media_type="application/octet-stream",
                            background=BackgroundTask(os.remove, out["path"]))

    @app.post("/api/db/import")
    async def db_import(file: UploadFile):
        # 실행 중 프로세스가 열고 있는 DB는 교체 금지 (스펙 1단계 — 라우트 담당)
        if supervisor.snapshot()["overall"] != "stopped":
            return {"ok": False,
                    "error": "서버를 먼저 중지하세요 — 실행 중에는 DB를 교체할 수 없습니다"}
        data = await file.read()
        return await asyncio.to_thread(db_service.import_db, data)

    # ── 다운로드 ────────────────────────────────────────────────
    # 잡 단일 기동은 BaseJob.run()의 락 가드가 보장한다 — 아래 running 검사는
    # 불필요한 스레드 생성을 줄이려는 것일 뿐 경합 방어가 아니다.
    @app.post("/api/downloads/{key}/start")
    async def download_start(key: str):
        job = _require_job(key)
        if not job.running:
            _fire(asyncio.to_thread(job.run), f"다운로드 '{key}'")
        return {"ok": True}

    @app.post("/api/downloads/{key}/cancel")
    async def download_cancel(key: str):
        _require_job(key)
        downloads.cancel(key)
        return {"ok": True}

    @app.post("/api/downloads/essentials")
    async def download_essentials():
        async def run_all():
            for key in downloads.essential_keys():   # 순차 — 기존 일괄 버튼과 동일
                job = downloads.get(key)
                if job and not job.running:
                    logger.info(f"[다운로드] 일괄: '{key}' 시작")
                    await asyncio.to_thread(job.run)
        _fire(run_all(), "필수 파일 일괄 다운로드")
        return {"ok": True}

    def _require_job(key: str):
        job = downloads.get(key)
        if job is None:
            raise HTTPException(404, f"unknown download key: {key}")
        return job

    # ── 서버 자체 업데이트 ───────────────────────────────────────
    @app.post("/api/update/check")
    async def update_check():
        return await asyncio.to_thread(update_service.check)

    @app.post("/api/update/apply")
    async def update_apply():
        ok, reason = await asyncio.to_thread(update_service.start_apply)
        if not ok:
            raise HTTPException(409, reason)
        _fire(asyncio.to_thread(update_service.run_job), "서버 업데이트 다운로드")
        return {"ok": True}

    @app.get("/api/update/last-log")
    async def update_last_log():
        return {"text": update_service.read_last_log()}

    # ── 파일 선택기 / 자동 선택 ──────────────────────────────────
    @app.get("/api/browse")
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

    @app.post("/api/models/autoselect")
    async def models_autoselect(body: dict):
        from Core.LlamaCpp.autoselect import resolve_model_folder
        return await asyncio.to_thread(resolve_model_folder, body.get("folder", ""))

    # ── 종료 ────────────────────────────────────────────────────
    @app.post("/api/shutdown")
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
            shutdown_event.set()
        return {"ok": True}

    # ── WebSocket ───────────────────────────────────────────────
    @app.websocket("/ws")
    async def ws_endpoint(ws: WebSocket):
        # HTTP 미들웨어는 WS 핸드셰이크를 타지 않으므로 여기서 같은 검사를 한다
        if not origin_allowed(ws.headers.get("origin")):
            logger.warning(f"교차 출처 WS 접속 차단: {ws.headers.get('origin')}")
            await ws.close(code=1008)
            return
        await ws.accept()
        # 구독은 반드시 accept 직후 — 스냅샷 전송 중에 발생한 이벤트도 큐에 담기게
        # 한다. subscribe()가 log 재생 버퍼를 미리 채워 주므로 접속 이전 로그도 온다.
        q = bus.subscribe()
        try:
            await ws.send_json({"type": "status", "payload": supervisor.snapshot()})
            while True:
                await ws.send_json(await q.get())
        except WebSocketDisconnect:
            pass
        finally:
            bus.unsubscribe(q)

    # 정적 서빙은 맨 마지막 (API 경로 우선). Ui/web는 Task 12에서 생성된다.
    if os.path.isdir(WEB_DIR):
        app.mount("/", StaticFiles(directory=WEB_DIR, html=True), name="web")

    return app
