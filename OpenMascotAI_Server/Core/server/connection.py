# ──────────────────────────────────────────────────────────────────────────────
# Core/server/connection.py
# WebSocket 연결 수명 관리(등록/해제/하트비트)와 클라이언트별 관찰 상태 저장소.
# 접속별 정보(기기 이름·종류·접속 IP·접속 시각)도 여기 둔다 — /hb/state clients → 관리 패널 홈의 "연결된 캐릭터 앱:" 줄·
# '기기 연결' 탭(스펙 2026-10-13 §5).
# app.websocket_endpoint가 manager.connect, ws_loop.run_connection의 finally가 manager.disconnect를 부른다.
# heartbeat_loop는 app.lifespan이 태스크로 띄운다. client_states는 Core/observe/handler가 읽고 쓴다.
# EN: ConnectionManager (accept/register/close + 1 Hz server_ping heartbeat with a 60 s timeout), per-connection info
#     (name/kind/remote host/connected-at — exposed by snapshot() as /hb/state "clients") and the per-client observe-state
#     dict. Used by app.py, ws_loop.py and the observe handler.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import re
import time
from typing import Any, Dict

from fastapi import WebSocket

from Core.runtime import access_guard

logger = logging.getLogger("server.connection")

# server_ping 주기(초)와 마지막 수신 뒤 연결을 끊는 한도(초). 클라는 어떤 프레임이든 보내면 mark_seen된다.
HEARTBEAT_INTERVAL = 1.0
HEARTBEAT_TIMEOUT = 60.0

# [STATE STORE] 클라이언트별 화면 관찰 상태 저장소
client_states: Dict[str, Dict[str, Any]] = {}


# [CLIENT INFO] 접속별 정보 정리 규칙(스펙 2026-10-13 §5-2) — 이름은 기기가 보낸 값이라 여기서 다듬고, 종류는 폴백까지 정한다.
NAME_MAX_LEN = 40
KNOWN_KINDS = ("pc", "glass")
_WS_RUN = re.compile(r"\s+")


def clean_name(name) -> str:
    """기기가 보낸 이름 정리 — 제어문자(코드 32 미만·127) 제거 → 연속 공백 한 칸 → 앞뒤 공백 제거 → 40자 제한 → 끝 공백 제거. 비면 ""."""
    s = "".join(ch for ch in str(name or "") if ord(ch) >= 32 and ord(ch) != 127)
    return _WS_RUN.sub(" ", s).strip()[:NAME_MAX_LEN].rstrip()


def resolve_kind(kind, client_id: str) -> str:
    """종류 판정 — "pc"·"glass"만 받고, 그 밖(없음 포함)은 client_id가 glass-로 시작하면 glass, 아니면 pc(옛 클라·글래스 폴백)."""
    k = str(kind or "").strip().lower()
    if k in KNOWN_KINDS:
        return k
    return "glass" if str(client_id or "").startswith("glass-") else "pc"


def is_loopback(host) -> bool:
    """접속 IP가 이 컴퓨터인지 — 접속 토큰 면제와 같은 판정(access_guard.is_loopback: 127.x·::1·IPv4 사상 ::ffff:127.x)에
    스펙 §5-2의 localhost만 더한다. 두 정의가 갈라지면 '이 컴퓨터'로 보이는데 토큰을 요구하는 식의 어긋남이 생긴다."""
    h = str(host or "").strip().lower()
    return h == "localhost" or access_guard.is_loopback(h)


def _remote_host(websocket) -> str:
    """Starlette WebSocket.client(Address)의 host — 속성이 없거나(테스트 FakeWS) None이면 ""."""
    client = getattr(websocket, "client", None)
    return str(getattr(client, "host", "") or "") if client is not None else ""


class ConnectionManager:
    """client_id → 활성 WebSocket 등록부. 단일 이벤트 루프에서만 만진다(락 없음).
    같은 client_id의 재접속은 옛 소켓을 닫고 새 소켓으로 교체한다."""

    def __init__(self):
        """활성 소켓·마지막 수신 시각·접속별 정보를 client_id별로 비워 둔다."""
        self.active: Dict[str, WebSocket] = {}
        self.last_seen: Dict[str, float] = {}
        self.info: Dict[str, Dict[str, Any]] = {}     # client_id → {"name", "kind", "host", "connected_at"}

    async def connect(self, websocket: WebSocket, client_id: str, *, name: str = "", kind: str = ""):
        """accept → 등록 → {op:"hello"} 전송. 같은 client_id가 이미 있으면 옛 소켓을 먼저 닫는다.
        name·kind는 클라가 접속 URL에 실은 기기 이름·종류(없으면 "") — 정리·폴백은 clean_name·resolve_kind."""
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
        now = time.time()
        self.active[client_id] = websocket
        self.last_seen[client_id] = now
        # 재접속은 새 정보로 교체(접속 시각도 새로). 로그에는 이름·주소를 찍지 않는다 — 진단 묶음에 System 로그가 들어간다.
        self.info[client_id] = {"name": clean_name(name), "kind": resolve_kind(kind, client_id),
                                "host": _remote_host(websocket), "connected_at": now}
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
        self.info.pop(client_id, None)
        logger.info(f"[WS] disconnected: {client_id}")
        client_states.pop(client_id, None)

    def snapshot(self) -> list:
        """접속 순 목록 [{client_id, name, kind, host, local, connected_at, age_sec}] — /hb/state clients.
        순수 딕셔너리 순회라 이벤트 루프에서 바로 부른다(스레드 불필요)."""
        now = time.time()
        items = []
        for cid in self.active:
            i = self.info.get(cid) or {}
            at = float(i.get("connected_at") or now)
            items.append({"client_id": cid, "name": i.get("name", ""), "kind": i.get("kind") or resolve_kind("", cid),
                          "host": i.get("host", ""), "local": is_loopback(i.get("host", "")),
                          "connected_at": at, "age_sec": max(0, int(now - at))})
        items.sort(key=lambda x: x["connected_at"])
        return items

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
