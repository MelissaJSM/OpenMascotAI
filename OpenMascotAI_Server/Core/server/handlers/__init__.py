# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/
# WebSocket op 핸들러 패키지 — op별 모듈(observe / notification / chat / logs)의 공개
# 함수를 한 이름공간으로 모은다. Core/server/app.py는 여기서만 import한다.
# 무거운 LLM/TTS/DB 호출은 각 모듈이 asyncio.to_thread로 이벤트 루프 밖에서 실행한다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.connection import client_states  # 관찰 상태 저장소 (테스트·진단 공용)
from Core.server.handlers.common import ws_error
from Core.server.handlers.chat import handle_chat
from Core.server.handlers.logs import (
    handle_log_query, handle_log_delete, handle_log_delete_all,
)

# handle_observe/handle_notification은 여기서 재수출하지 않는다 — Core.observe가 이 패키지의
# common/segment_stream을 쓰므로 재수출하면 순환 import가 된다(Core.observe.handler를 단독
# import하면 부분초기화 ImportError). ws_loop.py가 Core.observe.handler/notification에서 직접
# import한다.
__all__ = [
    "client_states",
    "ws_error",
    "handle_chat",
    "handle_log_query",
    "handle_log_delete",
    "handle_log_delete_all",
]
