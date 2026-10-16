# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/system.py
# 상태 조회·서버 제어·파일 선택기·LLM 모델 목록·미적용 변경·저장하지 않은 입력 보고·종료 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. /api/state는 웹 첫 로드·재연결 시 한 번 읽는 전체 스냅샷
# (이후 갱신은 WS status/download_progress/update_status로), start/stop/restart는 헤더 버튼(start·restart는 로컬 모드 컨셉 생성이 도는
# 중이면 409 — 임시 llama-server가 같은 포트를 쥐고 있다. API 모드 생성은 그 포트를 쓰지 않아 막지 않는다), shutdown은 기동 스크립트가
# ctx.shutdown_event로 앱을 닫게 하는 유일한 경로. /api/state는 다운로드 탭 행별 설치 여부·용량(downloads[*].installed·
# size_bytes·available)·대화 엔진 새 버전(llama_update)과 DB 열기 실패 사유(db_error — 원문은 db_error_tech)·포트 충돌(port_conflicts)·
# 자비스 컨텍스트 하한(jarvis_context)도 싣는다.
# 모니터링 탭이 자주 부르는 가벼운 조회 둘 — /api/setup-check(첫 실행 카드·[시작] 확인창의 준비 점검, GPU 재열거 없음)와
# /api/server/runtime(클라이언트 연결 수·올라간 모델·컨텍스트·포트 충돌, GPU·디스크를 만지지 않는다).
# EN: /api/state (full snapshot for the web UI incl. per-row install state, the chat engine's "update available" state
#     (llama_update — from the startup check's latest release), the DB open-failure reason, port conflicts and the
#     Jarvis context floor), main-server start/stop/restart, the readiness check for the first-run
#     card, the lightweight runtime info (clients/model/context), the reference-audio file browser, LLM model folder
#     listing/opening, the panel's unapplied-changes / unsaved-input report (/api/ui/dirty) and /api/shutdown.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform

from fastapi import APIRouter, HTTPException
from fastapi.responses import JSONResponse

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.hardware import nvidia_driver
from Core.__version__ import __version__
from Core.LlamaCpp.autoselect import describe_model_folder, is_under, list_model_folders
from Core.manager import browse, concept_gen, config_service, db_service, readiness
from Core.manager.context import ManagerContext
from Core.manager.registry import lora_items_payload
from Core.runtime import access_guard, process_utils
from Core.runtime.process_utils import probe_host
from Core.runtime.ui_text import UiText, tech_value, ui_fields, ui_join, ui_msgs, ui_str, ui_text, ui_value

logger = logging.getLogger("system")


async def _get_json(url: str):
    """메인 서버 엔드포인트 한 번 읽기(1초 제한) — 실패·비200은 None. 테스트가 바꿔 끼운다.
    접속 토큰이 켜져 있으면 싣는다(보안 S2 2단계 — 바인드가 LAN 주소면 이 조회도 루프백이 아니다)."""
    import httpx
    try:
        async with httpx.AsyncClient(timeout=1.0) as client:
            r = await client.get(url, headers=access_guard.auth_headers())
            if r.status_code == 200:
                return r.json()
    except Exception:       # noqa: BLE001 — 실행 정보는 곁가지, 조회 실패로 응답을 깨지 않는다
        pass
    return None


def _port_conflict_items() -> list:
    """기록된 포트 충돌 → [{"port", "holders": [{"name", "pid"}], "text", "text_i18n"}] (포트 순) — 웹 [진단] 줄·진단 정보.
    프로그램 이름은 값이라 그대로 싣되 중첩 템플릿으로 넘겨 "알 수 없는 프로그램"만 웹이 번역하게 한다."""
    items = []
    for port, holders in sorted(process_utils.port_conflicts().items()):
        names = ui_join(", ", [ui_text("{0}(PID {1})", UiText(h.name), h.pid) for h in holders])
        items.append({"port": port, "holders": [{"name": h.name, "pid": h.pid} for h in holders],
                      **ui_fields("text", "포트 {0}를 다른 프로그램이 쓰고 있습니다 — {1}", port, names)})
    return items


def build_router(ctx: ManagerContext) -> APIRouter:
    """시스템 라우터를 만든다. ctx의 supervisor·downloads·update_service·gpu_payload·shutdown_event를 쓴다."""
    router = APIRouter()
    supervisor, downloads, update_service = ctx.supervisor, ctx.downloads, ctx.update_service

    # ── 상태 / 서버 제어 ─────────────────────────────────────────
    @router.get("/api/state")
    async def get_state():
        """웹 UI가 초기 렌더에 쓰는 전체 스냅샷 — 프로세스 상태·다운로드·GPU·llama 빌드·CUDA·버전·업데이트·LoRA.

        GPU 열거와 빌드 검사는 디스크·드라이버를 만지므로 스레드로 뺀다. 각 키의 소비처는 아래 주석 참조.
        """
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        builds = await asyncio.to_thread(downloads.llama_installed_builds)
        # 행별 설치 여부·용량(installed·size_bytes)을 파일 시스템으로 다시 본다 — 라이브러리 탭(웹 U5)
        rows = await asyncio.to_thread(downloads.snapshot, True)
        # DB 열기·설정 읽기 실패 사유(조사 A2 #16) — 웹 W2가 카드로 보이고 DB 탭 [복원]을 안내한다
        db_problem = await asyncio.to_thread(db_service.db_problem)
        avail = nvidia_driver.cuda_availability(infos)
        return {
            "status": supervisor.snapshot(),
            "downloads": rows,
            **(ui_value("db_error", db_problem.message) if db_problem else {"db_error": None, "db_error_i18n": None}),
            # 원문(예외 이름·메시지) — 웹 '▸ 자세히'. 다른 tech 칸처럼 _i18n을 짝으로 싣는다(평문 원문이면 None)
            **(ui_value("db_error_tech", db_problem.tech) if db_problem
               else {"db_error_tech": None, "db_error_tech_i18n": None}),
            "gpu": ctx.gpu_payload(infos),
            "llama_installed_build": builds["vulkan"],     # 기존 호환 (Vulkan)
            "llama_installed_builds": builds,
            # 기동 점검이 찾은 llama.cpp 최신 빌드와 줄별 '새 버전 있음' — 다운로드 탭 대화 엔진 두 줄(스펙 2026-10-13 control-panel-ui §4-3)
            "llama_update": downloads.llama_update_payload(builds),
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
            # 남의 프로그램이 쥔 포트(S4a 후속) — 모니터링 [진단] 줄·진단 정보. 자비스 하한 — LLM 탭 컨텍스트 경고(U7)
            "port_conflicts": _port_conflict_items(),
            "jarvis_context": await asyncio.to_thread(config_service.jarvis_context_hint),
        }

    @router.get("/api/setup-check")
    async def setup_check():
        """첫 실행 카드·[시작] 확인창의 준비 점검(웹 U8) — {"essentials", "model", "character", "ready"}.
        파일 확인은 디스크를 만지므로 스레드로 뺀다. GPU는 다시 열거하지 않는다(기동 때 만든 필수 항목 재사용).
        판정은 readiness.setup_check — 관리 패널을 켤 때의 서버 자동 시작(F11)도 같은 판정을 쓴다."""
        return await asyncio.to_thread(readiness.setup_check, downloads)

    @router.get("/api/server/runtime")
    async def server_runtime():
        """모니터링 실행 정보(웹 U20) — {"running", "clients", "client_list", "model", "context", "mode", "port_conflicts"}.

        메인 서버가 꺼져 있으면 프로브 없이 꺼짐만. 켜져 있으면 /hb/state(클라이언트 연결 수·접속 기기 목록)·/health(올라간 모델 파일, 로컬
        모드만)를 1초 제한으로 읽는다(워밍업·조회 실패면 연결 수는 None, 모델은 저장된 설정으로). 컨텍스트는 실행에 쓴 설정
        값(로컬: 슬롯당, API: 컨텍스트 크기).
        GPU·디스크를 만지지 않아 웹이 몇 초마다 불러도 된다.
        """
        api_mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE) == "api"
        out = {"running": False, "clients": None, "client_list": [], "model": None, "context": None,
               "mode": "api" if api_mode else "local", "port_conflicts": _port_conflict_items()}
        if not supervisor.procs["main"].alive:
            return out
        host = probe_host(server_config.PORTS.MAIN_SERVER_HOST)
        base = f"http://{host}:{server_config.PORTS.MAIN_SERVER_PORT}"
        if api_mode:            # API 모드는 llama-server가 없다 — 모델·컨텍스트는 API 설정이라 /health를 부르지 않는다
            hb, health = await _get_json(f"{base}/hb/state"), None
        else:
            hb, health = await asyncio.gather(_get_json(f"{base}/hb/state"), _get_json(f"{base}/health"))
        out["running"] = True
        if isinstance(hb, dict) and hb.get("active_count") is not None:
            try:
                out["clients"] = int(hb["active_count"])
            except (TypeError, ValueError):
                pass
        # 접속 기기 목록(스펙 2026-10-13 §6) — 메인 서버 등록부 스냅샷을 그대로(dict 항목만). 없거나 형식이 다르면 [].
        # hb 본문은 로그에 남기지 않는다(이름·LAN 주소가 들어 있고, 관리 패널 System 로그는 진단 묶음에 들어간다).
        if isinstance(hb, dict) and isinstance(hb.get("clients"), list):
            out["client_list"] = [c for c in hb["clients"] if isinstance(c, dict)]
        if api_mode:
            out["model"] = str(server_config.API.MODEL or "") or None
            out["context"] = server_config.API.CONTEXT_TOKENS
        else:
            loaded = health.get("model_name") if isinstance(health, dict) else None
            out["model"] = str(loaded or server_config.LLM.LOCATION_MODEL or "") or None
            out["context"] = server_config.LLM.CONTEXT
        return out

    def refuse_while_generating():
        """로컬 모드 컨셉 생성(임시 llama-server)이 도는 중이면 409 — 서버 시작·다시 시작이 같은 LLAMA_PORT를 두고 임시 서버와 겹치지
        않게 한다. API 모드 생성은 그 포트를 쓰지 않으므로 막지 않는다(concept_gen.local_running). 문구는 시작·다시 시작 어느 쪽이든
        맞게 쓴다. 반대쪽 — 다시 시작의 정지와 기동 사이(프로세스가 하나도 없는 틈)에 들어온 컨셉 생성 — 은 concept_gen.generate가
        Supervisor.lifecycle_busy로 거절한다."""
        if concept_gen.local_running():
            raise HTTPException(409, ui_str("컨셉을 만드는 중입니다 — 끝난 뒤 다시 해 보세요"))

    # start/restart는 수십 초가 걸리므로 응답을 붙잡지 않는다. 진행 상황은 WS의
    # status/log 이벤트로 흐르고, 중복 호출은 Supervisor의 락이 직렬화한다.
    @router.post("/api/server/start")
    async def server_start():
        """메인 서버 기동을 백그라운드로 예약한다. 로컬 모드 컨셉 생성(임시 llama-server)이 도는 중이면 409."""
        refuse_while_generating()
        ctx.fire(supervisor.start(), "서버 시작")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.post("/api/server/stop")
    async def server_stop():
        """메인 서버를 멈추고 완료까지 기다린다(start/restart와 달리 동기 — 정지는 짧다)."""
        await supervisor.stop()
        return {"ok": True}

    @router.post("/api/server/restart")
    async def server_restart():
        """메인 서버 재시작을 백그라운드로 예약한다. 로컬 모드 컨셉 생성(임시 llama-server)이 도는 중이면 409 — 시작과 같은 가드."""
        refuse_while_generating()
        ctx.fire(supervisor.restart(), "서버 재시작")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    # ── 파일 선택기(참조 음성 탭) ──────────────────────────────────
    @router.get("/api/browse")
    async def api_browse(dir: str | None = None, exts: str | None = None):
        """참조 음성 파일 선택기용 디렉터리 나열.

        dir 없음: 루트(드라이브) 목록과 사용자 폴더(home — 선택기가 처음 여는 곳, 미리 들을 수 있는 파일이 있는 곳)만.
        dir 있음: 그 폴더의 dirs/files(+roots). 경로는 긴 이름으로 준다(8.3 짧은 이름은 미리듣기 허용 폴더 판정에서 거부된다).
        exts: 쉼표로 이은 확장자 필터(예 "wav,mp3"). 없는 폴더·접근 불가는 404. 네트워크(UNC)·장치 경로도 파일 시스템을
        건드리지 않고 404(browse.list_dir가 글자로 거부 — 원격 SMB 접속 차단, 검토 W3 #1). 404 본문은 쉬운 사유와 할 일(detail·
        detail_i18n — 선택기 창이 그대로 보인다)과 원문(tech·tech_i18n — 화면에는 내지 않는다)을 나눠 싣는다.
        """
        roots = await asyncio.to_thread(browse.list_roots)
        if not dir:
            return {"roots": roots, "home": await asyncio.to_thread(browse.home_dir), "path": "", "parent": "",
                    "dirs": [], "files": [], "sep": os.sep}
        try:
            # NotADirectoryError뿐 아니라 끊긴 네트워크 드라이브 등 OSError 전반을
            # 404로 바꾼다 — 사용자 입력이 원인인 실패를 500으로 노출하지 않는다.
            out = await asyncio.to_thread(browse.list_dir, dir,
                                          exts.split(",") if exts else None)
        except OSError as e:
            logger.info(f"[파일 선택기] 폴더를 열 수 없음: {type(e).__name__}")
            return JSONResponse(status_code=404, content={
                **ui_msgs([ui_fields("msg", "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요")]), **tech_value(e)})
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
            """워커 스레드에서 폴더 스캔 + 외부 모델 판정 — {"root", "models", "external"}."""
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
            """두 경로가 같은 실제 폴더인가 — realpath로 심볼릭 링크·상대 경로를, normcase로 대소문자를 흡수."""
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
    @router.post("/api/ui/dirty")
    async def ui_dirty(body: dict | None = None):
        """웹 패널의 미적용 변경·저장하지 않은 입력 여부 보고 — body {"dirty": bool, "unsaved": bool}. 각각 불리언 true만 켜고 나머지(없는
        값 포함)는 끈다(메모리 보관, 저장하지 않음).

        파이썬은 폼 상태를 모르므로 페이지(main.js)가 둘 중 하나가 바뀔 때마다 둘 다 알려 둔다. 네이티브 창 X 확인
        (openmascotai.close_reasons)이 이 값을 읽는다(보고서 U2 — 저장하지 않은 입력은 계획 7, 스펙 2026-10-13 control-panel-ui §5-2).
        """
        body = body or {}
        for key, flag in (("dirty", ctx.panel_dirty), ("unsaved", ctx.panel_unsaved)):
            if body.get(key) is True:
                flag.set()
            else:
                flag.clear()
        return {"ok": True}

    @router.post("/api/shutdown")
    async def api_shutdown():
        """관리 패널 종료 — 다운로드 취소·메인 서버 정지 뒤 ctx.shutdown_event를 세운다(기동 스크립트가 이를 기다린다).

        업데이트 적용 경로(app.py _finish_update_apply)는 이 라우트를 거치지 않고 같은 이벤트를 직접 세운다.
        """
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
