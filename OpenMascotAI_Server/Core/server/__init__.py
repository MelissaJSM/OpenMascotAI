# ──────────────────────────────────────────────────────────────────────────────
# Core/server/
# 메인 서버(FastAPI WebSocket) — app(진입점·라우트)·handlers(op 핸들러)·connection·audio_store·frame_gate.
# (audio_store는 Core/speech/, frame_gate는 Core/observe/로 옮겨졌다.) 이 패키지의 나머지:
# ws_loop(연결당 리더/디스패처 루프)·stream_session(턴 취소 레지스트리)·gpu_report(monitoring 응답)·
# turn_activity(대기·진행 중인 chat 턴 수 — 기억 추출·TTS 워밍업이 양보하는 기준).
# 기동은 Core/manager/supervisor가 uvicorn "Core.server.app:app"으로 띄운다.
# EN: Main FastAPI/WebSocket server package. app.py is the uvicorn entry point; ws_loop drives one
#     connection (reader + dispatcher tasks); handlers/ implement the WS ops; connection/stream_session
#     hold per-connection state and cancel tokens; turn_activity counts queued/running chat turns.
# ──────────────────────────────────────────────────────────────────────────────
