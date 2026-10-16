# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/context.py
# 관리 서버 라우터들이 공유하는 런타임 객체 묶음 — create_app이 만들어 각 routes 모듈의
# build_router(ctx)에 넘긴다. 라우터는 이 객체만 보고 FastAPI 앱에는 의존하지 않는다.
# EN: Runtime-object bundle shared by the management-server routers. Built once in app.create_app()
#     and handed to every routes/*.build_router(ctx) so routers never depend on the FastAPI app itself.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from dataclasses import dataclass, field
from typing import Any, Callable, Coroutine

from Core.manager.downloads import DownloadManager
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor
from Core.manager.update.service import UpdateService


@dataclass
class ManagerContext:
    """라우터에 주입되는 공유 런타임 객체 묶음.

    필드는 전부 create_app()이 한 번 채우고 이후 바꾸지 않는다. 라우트는 콜백(fire·gpu_payload·
    latest_gpus)을 통해서만 app 내부에 접근한다 — app 모듈을 직접 import하지 않기 위해서다.
    """
    bus: EventBus
    supervisor: Supervisor
    downloads: DownloadManager
    update_service: UpdateService
    shutdown_event: threading.Event
    fire: Callable[[Coroutine[Any, Any, Any], str], asyncio.Task]   # 응답을 붙잡지 않는 백그라운드 실행 (app._fire)
    gpu_payload: Callable[[list], dict]               # GPU 목록 + 실패 사유 (app._gpu_payload)
    # 관리 서버 GPU 루프(app._gpu_loop)가 마지막으로 열거한 목록의 스냅샷. gpu_info는 프로세스당 단일 스레드
    # 계약이라 라우트가 요청마다 직접 열거하면 루프와 겹친다 — 라우트는 이 스냅샷만 쓴다(기동 시 1회 열거로
    # 늘 채워지고, 조회 실패 틱에는 이전 값 유지 — app._update_gpu_snapshot).
    latest_gpus: Callable[[], list] = lambda: []
    # 웹 패널이 알려 준 "미적용 설정 변경 있음"(POST /api/ui/dirty) — 파이썬은 폼을 모르므로 페이지가 알려 둔다.
    # 네이티브 창 X 확인(openmascotai.close_reasons)이 읽는다(보고서 U2). 메모리에만 두고, 패널을 다시 열면 기본 꺼짐.
    panel_dirty: threading.Event = field(default_factory=threading.Event)
    # 웹 패널이 알려 준 "저장하지 않은 입력 있음"(POST /api/ui/dirty의 unsaved — 기억 메모·고치던 기억·적던 프로필 이름, 계획 7). 위와 같다.
    panel_unsaved: threading.Event = field(default_factory=threading.Event)
    # LLM 탭 "LoRA 합치기"(텐서 병렬용 합친 모델) 잡 — Core/manager/lora_merge_service.LoraMergeService. create_app이 채운다
    # (기본 None은 라우터를 따로 만드는 테스트용). routes/lora_merge.py만 쓴다.
    lora_merge: Any = None
