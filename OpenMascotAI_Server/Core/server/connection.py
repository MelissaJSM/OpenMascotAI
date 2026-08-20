# ──────────────────────────────────────────────────────────────────────────────
# Core/server/connection.py
# WebSocket 연결 수명 관리(등록/해제/하트비트)와 클라이언트별 관찰 상태 저장소.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import time
from typing import Any, Dict

from fastapi import WebSocket

logger = logging.getLogger("server.connection")

HEARTBEAT_INTERVAL = 1.0
HEARTBEAT_TIMEOUT = 60.0

# [STATE STORE] 클라이언트별 화면 관찰 상태 저장소
client_states: Dict[str, Dict[str, Any]] = {}


class ConnectionManager:
    def __init__(self):
        self.active: Dict[str, WebSocket] = {}
        self.last_seen: Dict[str, float] = {}

    async def connect(self, websocket: WebSocket, client_id: str):
        await websocket.accept()
        self.active[client_id] = websocket
        self.last_seen[client_id] = time.time()
        logger.info(f"[WS] connected: {client_id}")
        try:
            await websocket.send_json({"op": "hello", "client_id": client_id})
        except Exception:
            pass

    def disconnect(self, client_id: str):
        if client_id in self.active:
            del self.active[client_id]
            del self.last_seen[client_id]
            logger.info(f"[WS] disconnected: {client_id}")
            client_states.pop(client_id, None)

    def mark_seen(self, client_id: str):
        if client_id in self.active: self.last_seen[client_id] = time.time()

    async def heartbeat_tick(self):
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
    while True:
        await manager.heartbeat_tick()
        await asyncio.sleep(HEARTBEAT_INTERVAL)
