# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/usage.py
# GET /api/usage?range=today|month — apiUsage 집계 + 단가 기반 추정 금액 + 메인 서버 관찰 가드 상태(스펙 3차 §2-2).
# 관리 프로세스는 Core.ai.llm_handler를 절대 import하지 않는다 — 원장 테이블을 sqlite3로 직접 읽고,
# 가드 상태는 메인 서버 /hb/state에서 가져온다(꺼져 있거나 실패하면 null).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from datetime import date
from typing import Optional, Tuple

from fastapi import APIRouter, HTTPException

import Core.runtime.server_config as server_config
from Core.manager.context import ManagerContext
from Core.runtime.process_utils import probe_host

Prices = Tuple[float, float, float]        # (입력, 출력, 캐시 읽기) — 100만 토큰당 USD


def _cost_for(prompt: int, completion: int, cache: int, prices: Prices) -> Optional[float]:
    """단가가 없으면 추정하지 않는다(null). 캐시 토큰이 있는데 캐시 단가가 0이면 과소 추정이 되므로 역시 null."""
    pi, po, pc = prices
    if pi <= 0 or po <= 0 or (cache > 0 and pc <= 0):
        return None
    return (prompt * pi + completion * po + cache * pc) / 1_000_000


def aggregate(db_path: str, since: str, prices: Prices) -> dict:
    """since(YYYY-MM-DD) 이후 apiUsage를 (프리셋, 모델, 용도)별로 합산한다. 스레드에서 돈다."""
    conn = sqlite3.connect(db_path)
    conn.row_factory = sqlite3.Row
    try:
        rows = [dict(r) for r in conn.execute(
            "SELECT preset, model, purpose, SUM(prompt_tokens) AS prompt_tokens, "
            "SUM(completion_tokens) AS completion_tokens, SUM(cache_read_tokens) AS cache_read_tokens, "
            "SUM(calls) AS calls FROM apiUsage WHERE date >= ? "
            "GROUP BY preset, model, purpose ORDER BY preset, model, purpose", (since,))]
    finally:
        conn.close()
    keys = ("prompt_tokens", "completion_tokens", "cache_read_tokens", "calls")
    for r in rows:
        for k in keys:
            r[k] = int(r[k] or 0)
        r["estimated_usd"] = _cost_for(r["prompt_tokens"], r["completion_tokens"], r["cache_read_tokens"], prices)
    totals = {k: sum(r[k] for r in rows) for k in keys}
    total_cost = (_cost_for(totals["prompt_tokens"], totals["completion_tokens"], totals["cache_read_tokens"], prices)
                  if rows else None)
    return {"rows": rows, "totals": totals,
            "cost": {"input_per_m": prices[0], "output_per_m": prices[1], "cache_per_m": prices[2],
                     "estimated_usd": total_cost}}


async def _fetch_json(url: str) -> Optional[dict]:
    """메인 서버 /hb/state 한 번 읽기 — 실패·비200은 None. (테스트가 바꿔 끼운다)"""
    import httpx
    try:
        async with httpx.AsyncClient(timeout=1.0) as client:
            r = await client.get(url)
            if r.status_code == 200:
                return r.json()
    except Exception:       # noqa: BLE001 — 가드 상태는 곁가지, 조회 실패로 사용량 응답을 깨지 않는다
        pass
    return None


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/usage")
    async def get_usage(range: str = "today"):
        if range not in ("today", "month"):
            raise HTTPException(400, "range는 today 또는 month")
        today = date.today().isoformat()
        since = today if range == "today" else today[:8] + "01"
        prices: Prices = (float(server_config.API.PRICE_INPUT or 0), float(server_config.API.PRICE_OUTPUT or 0),
                          float(server_config.API.PRICE_CACHE or 0))
        try:
            data = await asyncio.to_thread(aggregate, server_config.DB_PATH, since, prices)
        except sqlite3.Error as e:
            raise HTTPException(500, f"사용량 조회 실패: {e}")
        guard = None
        if ctx.supervisor.procs["main"].alive:
            host = probe_host(server_config.PORTS.MAIN_SERVER_HOST)
            body = await _fetch_json(f"http://{host}:{server_config.PORTS.MAIN_SERVER_PORT}/hb/state")
            if isinstance(body, dict):
                guard = body.get("observe_guard")
        return {"range": range, **data, "observe_guard": guard}

    return router
