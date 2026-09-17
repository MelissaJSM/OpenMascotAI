# ──────────────────────────────────────────────────────────────────────────────
# Core/server/connection.py
# WebSocket 연결 수명 관리(등록/해제/하트비트)와 클라이언트별 관찰 상태 저장소.
# app.websocket_endpoint가 manager.connect, ws_loop.run_connection의 finally가 manager.disconnect를 부른다.
# heartbeat_loop는 app.lifespan이 태스크로 띄운다. client_states는 Core/observe/handler가 읽고 쓴다.
# EN: ConnectionManager (accept/register/close + 1 Hz server_ping heartbeat with a 60 s timeout) and the
#     per-client observe-state dict. Used by app.py, ws_loop.py and the observe handler.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import time
from typing import Any, Dict

from fastapi import WebSocket

logger = logging.getLogger("server.connection")

# server_ping 주기(초)와 마지막 수신 뒤 연결을 끊는 한도(초). 클라는 어떤 프레임이든 보내면 mark_seen된다.
HEARTBEAT_INTERVAL = 1.0
HEARTBEAT_TIMEOUT = 60.0

# [STATE STORE] 클라이언트별 화면 관찰 상태 저장소
client_states: Dict[str, Dict[str, Any]] = {}


class ConnectionManager:
    """client_id → 활성 WebSocket 등록부. 단일 이벤트 루프에서만 만진다(락 없음).
    같은 client_id의 재접속은 옛 소켓을 닫고 새 소켓으로 교체한다."""

    def __init__(self):
        """활성 소켓과 마지막 수신 시각을 client_id별로 비워 둔다."""
        self.active: Dict[str, WebSocket] = {}
        self.last_seen: Dict[str, float] = {}

    async def connect(self, websocket: WebSocket, client_id: str):
        """accept → 등록 → {op:"hello"} 전송. 같은 client_id가 이미 있으면 옛 소켓을 먼저 닫는다."""
        await websocket.accept()
        old = self.active.get(client_id)
        if old is not None and old is not websocket:
            # 같은 client_id 재접속(순단·앱 재시작) — 옛 소켓을 먼저 닫아 두 연결이 겹치지 않게 한다.
            # client_states(관찰 메모)는 같은 클라의 것이므로 지우지 않고 잇는다. 스펙 2026-09-02 §4-5.
            try:
                await old.close()
            except Exception:
                pass
            logger.info(f"[WS] duplicate client_id — old socket closed: {client_id}")
        self.active[client_id] = websocket
        self.last_seen[client_id] = time.time()
        logger.info(f"[WS] connected: {client_id}")
        try:
            await websocket.send_json({"op": "hello", "client_id": client_id})
        except Exception:
            pass

    def disconnect(self, client_id: str, websocket: WebSocket = None):
        """등록 해제. websocket을 넘기면 **그 소켓이 현재 등록분일 때만** 지운다 — 재접속으로
        새 소켓이 이미 등록된 뒤 옛 run_connection의 finally가 새 등록을 지우는 레이스 방어."""
        cur = self.active.get(client_id)
        if cur is None:
            return
        if websocket is not None and cur is not websocket:
            logger.info(f"[WS] stale disconnect ignored: {client_id}")
            return
        del self.active[client_id]
        self.last_seen.pop(client_id, None)
        logger.info(f"[WS] disconnected: {client_id}")
        client_states.pop(client_id, None)

    def mark_seen(self, client_id: str):
        """수신 프레임마다 ws_loop._reader가 부른다 — 하트비트 타임아웃 기준 시각 갱신."""
        if client_id in self.active: self.last_seen[client_id] = time.time()

    async def heartbeat_tick(self):
        """1회 점검: HEARTBEAT_TIMEOUT을 넘긴 연결은 닫고 해제, 나머지에는 server_ping을 보낸다(전송 실패도 해제)."""
        now = time.time()
        for cid in list(self.active.keys()):
            if (now - self.last_seen.get(cid, 0)) > HEARTBEAT_TIMEOUT:
                try:
                    await self.active[cid].close()
                except Exception:
                    pass
                self.disconnect(cid)
            else:
                try:
                    await self.active[cid].send_json({"op": "server_ping", "ts": now})
                except Exception:
                    self.disconnect(cid)


manager = ConnectionManager()


async def heartbeat_loop():
    """서버 수명 동안 HEARTBEAT_INTERVAL마다 heartbeat_tick — app.lifespan이 태스크로 띄우고 종료 시 cancel한다."""
    while True:
        await manager.heartbeat_tick()
        await asyncio.sleep(HEARTBEAT_INTERVAL)
