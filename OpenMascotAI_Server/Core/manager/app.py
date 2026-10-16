# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/app.py
# 관리용 FastAPI 앱 — 앱 조립·수명주기·WS 이벤트 채널·정적 UI 서빙. REST 라우트는 routes/ 패키지.
# 메인 Lucia 서버(Core/server/app.py)와 별개로, UI와 수명을 같이한다.
# 무거운 동기 작업(파일 IO/DB/GPU 조회)은 전부 asyncio.to_thread로 밀어
# 이벤트 루프(=WS 이벤트 스트림)가 멈추지 않게 한다.
# 진입점: openmascotai.py(관리 패널 런처)가 create_app()을 불러 uvicorn에 넘긴다.
# 브라우저 경유 요청 방어(Core/runtime/origin_guard): 모든 HTTP 요청은 Host가 루프백 이름이어야 하고(보안 부록 S8),
# 쓰기 요청·/ws는 Origin이 있으면 루프백 오리진만 통과한다.
# 기동 때 저장된 진단 로그 파일 설정을 적용하고(보고서 D18), lifespan이 하루 1회 DB 자동 백업과 지난 실행의
# DB 임시 파일 정리를 백그라운드 스레드로 돌린다(D19/F4·조사 A2 #16). 기동 점검 스레드는 필수 파일 점검 뒤 서버 자동
# 시작(F11 — 켜져 있고 준비됐으면 메인 서버 시작을 루프에 맡긴다, autostart.maybe_auto_start)을 거쳐 업데이트를 확인한다.
# EN: Management-panel FastAPI app factory. create_app() wires EventBus, Supervisor, DownloadManager and
#     UpdateService into app.state, runs one-time DB/config migrations, mounts routes/ builders, serves
#     the /ws event channel and static Ui/web. Entered from openmascotai.py. Every HTTP request must carry a
#     loopback Host; writes and /ws must carry no Origin or a loopback one. At startup it applies the saved
#     diagnostic-log choice and, in the background, takes the daily DB auto-backup and removes stale DB temp files;
#     after the essential-file check it starts the main server when "start with the panel" is on.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import contextlib
import json
import logging
import os
import threading
from contextlib import asynccontextmanager

from fastapi import FastAPI, WebSocket, WebSocketDisconnect
from fastapi.staticfiles import StaticFiles

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.__version__ import __version__
from Core.db import auto_backup
from Core.db.sql_schema import DEFAULT_SLOT_CONTEXT, LEGACY_SLOT_CONTEXT, PREV_SLOT_CONTEXT
from Core.manager import autostart, db_backup, db_service, diag_log, routes, startup_checks
from Core.manager.context import ManagerContext
from Core.manager.downloads import DownloadManager
from Core.manager.event_bus import EventBus
from Core.manager.log_bus import setup_manager_loggers
from Core.manager.lora_merge_service import LoraMergeService
from Core.manager.supervisor import Supervisor
from Core.manager.update.service import UpdateService
from Core.runtime import origin_guard
from Core.runtime.ui_text import ui_text, ui_value

logger = logging.getLogger("system")
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WEB_DIR = os.path.join(PROJECT_ROOT, "Ui", "web")

GPU_POLL_INTERVAL = 1.0     # GPU 사용량 발행 주기 (초)


def _as_int(value, default: int = 0) -> int:
    """설정 값(문자열일 수 있다)을 int로 — 못 읽으면 default."""
    try:
        return int(value)
    except (TypeError, ValueError):
        return default


def _update_gpu_snapshot(snapshot: dict, infos: list, status: str | None) -> None:
    """GPU 루프 틱 결과를 스냅샷(snapshot["list"])에 반영한다 — _gpu_payload와 같은 기준.
    get_all_vram_info()는 예외를 삼키고 []를 돌려주므로, 비었는데 status(조회 실패 사유)가 있으면
    실패 틱 — 이전 목록을 유지한다(라우트 vram-estimate가 GPU 0개로 오판하지 않게). 사유 없는 []는
    진짜 GPU 0개라 그대로 반영."""
    if infos or not status:
        snapshot["list"] = list(infos)


def _apply_db_migrations() -> None:
    """DB 스키마·값 마이그레이션을 기동 시 1회 적용하고 전역 설정을 다시 읽는다.

    server_config는 import 시점에 raw sqlite3로 DB를 한 번 읽는다(모듈 말미 reload()).
    그 시점은 ensure_schema(= 값 마이그레이션이 도는 곳)보다 앞설 수 있으므로, 연결을
    한 번 열어 마이그레이션을 확정한 뒤 전역을 다시 읽어야 이번 기동부터 새 기본값이
    llama-server 인자(-c)와 컨텍스트 예산에 반영된다.

    어떤 실패도 기동을 막지 않는다 — 경고만 남기고 기존 전역값으로 뜬다.
    """
    from Core.db.sql import DatabaseManager   # DB 없는 환경에서도 앱이 뜨게 (db_service와 같은 관례)
    try:
        db = DatabaseManager()
        try:
            if not db.connect():
                logger.warning("DB 마이그레이션 확인 실패 — 기존 설정값으로 기동합니다")
                return
        finally:
            db.close()
    except Exception as e:
        logger.warning(f"DB 마이그레이션 확인 실패(무시하고 기동): {e}")
        return
    server_config.reload()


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
        # 파일 값이 DB 값을 이긴다 — 그래서 구버전 config.json에 남아 있는 슬롯당
        # 컨텍스트(10,240)가 새 기본값을 다시 덮어쓰지 못하게 여기서 같은 규칙을 적용한다
        # (DB 쪽 상향은 sql_schema.VALUE_MIGRATIONS가 담당).
        if _as_int(merged.get("CONTEXT")) in (LEGACY_SLOT_CONTEXT, PREV_SLOT_CONTEXT):
            merged["CONTEXT"] = DEFAULT_SLOT_CONTEXT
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
        run_startup_checks: 기동 점검(필수 파일·업데이트)과 DB 유지 작업(하루 1회 자동 백업·임시 파일 정리)을
            백그라운드로 돌릴지 — 실제 기동은 True, 테스트 앱은 False
    """
    bus = EventBus()
    setup_manager_loggers(bus)
    diag_log.apply_saved()                 # 진단 로그 파일(기본 꺼짐) — 켜 두었으면 기동 로그부터 남긴다
    _migrate_legacy_config(config_path or server_config.DEFAULT_CFG)
    _apply_db_migrations()
    save_dir = os.path.normpath(save_dir or os.path.join(PROJECT_ROOT, "Models"))
    os.makedirs(save_dir, exist_ok=True)
    server_config.DOWNLOAD_DIR = save_dir

    supervisor = Supervisor(bus, workdir=PROJECT_ROOT)
    # GPU 열거는 여기서 단 한 번, 이벤트 루프가 뜨기 전(단일 스레드)에 한다.
    # gpu_info는 단일 스레드 계약이라 _gpu_loop(asyncio.to_thread)와 기동 점검
    # 스레드가 동시에 열거하면 안 된다 — 그 결과를 기동 점검과
    # 다운로드 매니저(llama.cpp CUDA 항목 활성 판정)에 넘겨 쓴다.
    startup_gpus = gpu_info.get_all_vram_info()
    downloads = DownloadManager(bus, save_dir=save_dir, gpus=startup_gpus)
    # LLM 탭 "LoRA 합치기"(텐서 병렬용 합친 모델) — 한 번에 하나, 진행은 WS "lora_merge"(routes/lora_merge.py)
    lora_merge = LoraMergeService(bus)
    # 마지막 열거 결과 스냅샷 — _gpu_loop가 갱신하고 라우트(vram-estimate)가 ctx.latest_gpus로 읽는다.
    # 이벤트 버스는 gpu를 재생하지 않으므로(REPLAY_TYPES) 버스 대신 여기 보관한다.
    gpu_snapshot: dict = {"list": list(startup_gpus)}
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
            """완료 콜백 — 강참조를 풀고, 취소가 아닌 예외는 system 로거로 남긴다."""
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
        """stage 준비 완료 뒤 루프에서 실행 — 서버 정지 → 적용기 기동 → 관리 패널 종료 신호(shutdown_event).

        적용기 기동 실패면 멈춘 서버를 다시 띄우고 패널은 유지한다.
        """
        try:
            await supervisor.stop()
            if not update_service.launch_applier():
                # 적용기를 못 띄웠다 — 멈춘 서버를 되살리고 관리 패널은 그대로 둔다
                _fire(supervisor.start(), "적용 실패 후 서버 재시작")   # loc-ignore — 백그라운드 작업 이름(로그)
                return
        except Exception:
            logger.exception("[업데이트] 적용 준비 중 오류")
            update_service.mark_failed(ui_text("적용 준비 중 오류"))
            return
        shutdown_event.set()

    def _on_staged():
        """UpdateService.on_staged 훅 — 잡(워커) 스레드에서 불리므로 _finish_update_apply를 루프 스레드로 넘긴다."""
        # 잡 스레드에서 호출된다 — 코루틴은 반드시 루프 스레드에서 스케줄해야 한다(create_task는 스레드 안전하지 않다).
        loop = bus.loop
        if loop is None or loop.is_closed():
            logger.error("[업데이트] 이벤트 루프 없음 — 적용을 시작할 수 없습니다")
            update_service.mark_failed(ui_text("이벤트 루프 없음"))
            return
        coro = _finish_update_apply()
        try:
            loop.call_soon_threadsafe(_fire, coro, "서버 업데이트 적용")   # loc-ignore — 백그라운드 작업 이름(로그)
        except RuntimeError:
            # is_closed() 검사와 스케줄 사이에 루프가 닫힌 경우(TOCTOU) — 코루틴을 닫아 경고를 남기지 않는다
            coro.close()
            logger.error("[업데이트] 이벤트 루프 닫힘 — 적용을 시작할 수 없습니다")
            update_service.mark_failed(ui_text("이벤트 루프 닫힘"))
    update_service.on_staged = _on_staged

    # ── 수명 주기 ────────────────────────────────────────────────
    def _gpu_payload(infos: list) -> dict:
        """GPU 목록 + (비었을 때만) 조회 실패 사유.

        프런트는 error로 'GPU 없음'과 'Vulkan 조회 실패'를 구분한다 — 실패 틱에서
        빈 목록을 그대로 반영하면 사용자의 GPU 선택/비율이 지워지기 때문이다.
        get_gpu_status()는 None을 돌려줄 수 있어 여기서 빈 문자열로 정규화한다.
        """
        return {"list": infos,     # error_i18n — 웹 GPU 카드·슬롯 라벨이 tMsg로 번역
                **ui_value("error", (gpu_info.get_gpu_status() or "") if not infos else "")}

    async def _gpu_loop():
        """GPU_POLL_INTERVAL마다 VRAM 목록을 스레드에서 조회해 스냅샷 갱신 + gpu 이벤트 발행(취소될 때까지).

        받을 사람(WS 구독자)이 없으면 열거를 쉰다 — 패널을 닫아 둔 브라우저 폴백에서도 1초마다 Vulkan·NVML을
        부르지 않게(보고서 U16). 접속하면 다음 틱부터 다시 열거한다. 스냅샷은 마지막 값을 유지한다.
        """
        while True:
            if bus.subscriber_count() == 0:
                await asyncio.sleep(GPU_POLL_INTERVAL)
                continue
            try:
                infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
                payload = _gpu_payload(infos)
                _update_gpu_snapshot(gpu_snapshot, infos, payload["error"])
                bus.publish("gpu", payload)
            except asyncio.CancelledError:
                raise
            except Exception as e:
                logger.warning(f"GPU 모니터링 오류: {e}")
            await asyncio.sleep(GPU_POLL_INTERVAL)

    def _schedule_auto_start(start_fn) -> None:
        """서버 자동 시작(F11) — 워커 스레드에서 받은 코루틴 함수(supervisor.start)를 이벤트 루프 스레드에서 만들어 _fire로
        띄운다(create_task는 스레드 안전하지 않다). 루프가 없거나 닫혔으면 경고만 — 사용자가 [시작]을 누르면 된다."""
        loop = bus.loop
        what = "서버 자동 시작"   # loc-ignore — 백그라운드 작업 이름(로그)
        if loop is None or loop.is_closed():
            logger.warning("[자동 시작] 이벤트 루프가 없어 서버를 시작하지 못했습니다 — [시작]을 누르세요")
            return
        try:
            loop.call_soon_threadsafe(lambda: _fire(start_fn(), what))
        except RuntimeError:
            logger.warning("[자동 시작] 이벤트 루프가 닫혀 서버를 시작하지 못했습니다 — [시작]을 누르세요")

    def _startup_checks():
        """기동 점검(필수 파일 → 서버 자동 시작 → llama.cpp 갱신·서버 업데이트)을 데몬 스레드에서 한 번 돌려 로그로 알린다.
        자동 시작은 필수 파일 점검 뒤 — 켜져 있고 준비됐으면(autostart.maybe_auto_start) 업데이트 확인(네트워크)을 기다리지
        않고 메인 서버를 띄운다. 판정이 터져도 업데이트 확인은 계속한다."""
        startup_checks.log_essential_check(gpus=startup_gpus)
        try:
            autostart.maybe_auto_start(supervisor, downloads, _schedule_auto_start)
        except Exception:
            logger.exception("[자동 시작] 판정 중 오류 — 서버는 홈의 [시작]으로 켜세요")
        # 찾은 최신 릴리스는 다운로드 매니저가 기억한다 — 다운로드 탭 대화 엔진 줄의 '새 버전 있음'(/api/state.llama_update)
        downloads.remember_llama_latest(startup_checks.log_llamacpp_update_check())
        startup_checks.log_server_update_check(update_service)

    def _startup_maintenance():
        """DB 유지 작업(데몬 스레드, 기동 때 한 번) — 지난 실행이 남긴 내보내기·가져오기 임시 파일 정리(조사 A2 #16)와
        하루 1회 DB 자동 백업(보고서 D19/F4, 기본 켜짐·7개 보관). 둘 다 실패해도 경고만 남긴다."""
        for step, what in ((db_backup.cleanup_stale_temp_files, "DB 임시 파일 정리"),   # loc-ignore — 로그용 작업 이름
                           (auto_backup.daily_snapshot, "DB 자동 백업")):   # loc-ignore — 로그용 작업 이름
            try:
                step()
            except Exception as e:
                logger.warning(f"{what} 실패(무시): {e}")

    @asynccontextmanager
    async def lifespan(app: FastAPI):
        """앱 수명주기 — 시작 시 버스를 루프에 묶고 GPU 루프·기동 점검·DB 유지 작업을 띄우며, 종료 시 자식 프로세스까지 정리한다."""
        bus.bind_loop(asyncio.get_running_loop())
        gpu_task = asyncio.create_task(_gpu_loop())
        if run_startup_checks:
            # DB 유지 작업도 기동 점검과 같은 게이트 — 실제 기동(openmascotai.py)은 둘 다 돌고, 점검을 끈 테스트 앱은
            # 스레드가 늦게 돌아 패치가 풀린 뒤 실제 data/(ui_prefs.json·backups)에 닿는 일이 없다.
            threading.Thread(target=_startup_maintenance, daemon=True,
                             name="manager-db-maintenance").start()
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
                lora_merge.cancel()          # 돌던 합치기는 다음 텐서 경계에서 멈추고 .part를 지운다
            except Exception:
                logger.exception("LoRA 합치기 취소 중 오류")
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
    app.state.gpu_snapshot = gpu_snapshot
    app.state.lora_merge = lora_merge

    # 관리 서버는 루프백 전용이다 — Host가 루프백 이름이 아닌 요청은 메서드와 무관하게 403, 쓰기 요청·WS는 Origin이
    # 있으면 루프백 오리진만 통과(아니면 403, WS는 1008).
    # 패널 웹 UI는 http://127.0.0.1:<포트>에서 열리므로 Origin·Host가 모두 루프백이다.
    app.add_middleware(origin_guard.OriginGuardMiddleware, logger=logger, check_host=True)

    ctx = ManagerContext(bus=bus, supervisor=supervisor, downloads=downloads,
                         update_service=update_service, shutdown_event=shutdown_event,
                         fire=_fire, gpu_payload=_gpu_payload,
                         latest_gpus=lambda: list(gpu_snapshot["list"]), lora_merge=lora_merge)
    app.state.panel_dirty = ctx.panel_dirty     # 네이티브 창 X 확인(openmascotai.close_reasons)이 읽는다
    app.state.panel_unsaved = ctx.panel_unsaved  # 저장하지 않은 입력 — 위와 같다(계획 7)
    for build in routes.ALL_BUILDERS:
        app.include_router(build(ctx))

    # ── WebSocket ───────────────────────────────────────────────
    @app.websocket("/ws")
    async def ws_endpoint(ws: WebSocket):
        """이벤트 채널 — 접속 직후 status 스냅샷을 보내고, 버스 구독 큐의 이벤트를 끊길 때까지 그대로 중계한다.
        교차 출처 핸드셰이크는 OriginGuardMiddleware가 수락 전에 닫는다(1008)."""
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

    # 정적 서빙은 맨 마지막 (API 경로 우선).
    if os.path.isdir(WEB_DIR):
        app.mount("/", StaticFiles(directory=WEB_DIR, html=True), name="web")

    return app
