# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/
# WebSocket op 핸들러 패키지 — op별 모듈(observe / notification / chat / logs / conversation / sessions)을 담는다.
# (observe·notification 핸들러는 이후 Core/observe/handler·notification으로 옮겨졌고, 여기엔 chat·logs·
# conversation(새 대화 시작)·sessions(대화 세션 op)와 공용부 common·chat_support·segment_stream이 남아 있다.
# 배선은 Core/server/ws_loop.HANDLERS.)
# EN: WS op handlers (chat, log_query/log_delete/log_delete_all, new_conversation, session_list/switch/rename/delete)
#     plus shared helpers. Nothing is re-exported here to avoid an import cycle with Core.jarvis.turn — import each
#     module directly.
# 여기서는 아무것도 재수출하지 않는다: chat.py가 Core.jarvis.turn을 import하고 turn.py는
# 이 패키지의 chat_support/common/segment_stream을 쓰는데, __init__.py가 handle_chat을
# 재수출하면 Core.jarvis.turn → Core.server.handlers(__init__) → chat.py → Core.jarvis.turn으로
# 순환 import가 된다(부분초기화 ImportError). observe/notification도 같은 이유로 이미
# 재수출하지 않는다(commit 16bc6411). 호출자는 각 모듈에서 직접 import한다:
#   Core.server.handlers.chat.handle_chat
#   Core.server.handlers.logs.handle_log_query / handle_log_delete / handle_log_delete_all
#   Core.server.handlers.conversation.handle_new_conversation
#   Core.server.handlers.sessions.handle_session_list / handle_session_switch / handle_session_rename / handle_session_delete
#   Core.server.handlers.common.ws_error
#   Core.server.connection.client_states
# 무거운 LLM/TTS/DB 호출은 각 모듈이 asyncio.to_thread로 이벤트 루프 밖에서 실행한다.
# ──────────────────────────────────────────────────────────────────────────────
__all__: list = []
