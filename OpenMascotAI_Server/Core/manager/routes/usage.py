# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/usage.py
# GET /api/usage?range=today|month — apiUsage 집계 + 단가 기반 추정 금액 + 메인 서버 관찰 가드 상태(스펙 3차 §2-2).
# 관리 프로세스는 Core.llm.handler를 절대 import하지 않는다 — 원장 테이블을 sqlite3로 직접(읽기 전용) 읽고,
# 가드 상태는 메인 서버 /hb/state에서 가져온다(꺼져 있거나 실패하면 null).
# DB 파일이 없거나(첫 기동 전) 구 DB라 apiUsage 테이블이 없으면 빈 결과 — 파일을 만들지 않는다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 공용 조회 usage_summary.js — '기록·진단' 탭 사용량 표
# (tabs/logs/usage.js)와 홈 상태 카드의 요금 한 줄(tabs/monitoring/resources.js).
# 원장을 쓰는 쪽은 메인 서버 Core/llm/usage_ledger(프로바이더 호출마다 upsert) — 여기서는 집계만 한다.
# EN: GET /api/usage — read-only aggregation of the apiUsage ledger (per preset/model/purpose) with
#     price-based cost estimates, plus the main server's observe-guard state fetched from /hb/state.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import sqlite3
from datetime import date
from pathlib import Path
from typing import Optional, Tuple

from fastapi import APIRouter, HTTPException, Query
from fastapi.responses import JSONResponse

import Core.runtime.server_config as server_config
from Core.manager.context import ManagerContext
from Core.runtime import access_guard
from Core.runtime.process_utils import probe_host
from Core.runtime.ui_text import ui_str

Prices = Tuple[float, float, float]        # (입력, 출력, 캐시 읽기) — 100만 토큰당 USD
# 합산 대상 열 — apiUsage의 SUM 열 이름이자 응답 rows/totals의 키(정수로 강제 변환).
_KEYS = ("prompt_tokens", "completion_tokens", "cache_read_tokens", "cache_write_tokens", "calls")
# 캐시 쓰기 단가 = 입력 단가 × 이 배수(Anthropic 5분 TTL 쓰기 과금, 보고서 D9) — 단가 칸을 따로 두지 않는다.
CACHE_WRITE_PRICE_FACTOR = 1.25


def _today() -> str:
    """오늘(YYYY-MM-DD) — 라우트의 today·month 시작 계산 단일 출처(테스트가 고정 날짜로 바꿔 끼운다)."""
    return date.today().isoformat()


def _cost_for(prompt: int, completion: int, cache: int, prices: Prices, cache_write: int = 0) -> Optional[float]:
    """입력·출력 단가 중 하나라도 0이면 추정하지 않는다(null). 캐시 토큰이 있는데 캐시 단가가 0이면
    과소 추정이 되므로 역시 null — 캐시 토큰이 0이면 캐시 단가 없이도 계산한다.
    캐시 쓰기 토큰은 입력 단가 × CACHE_WRITE_PRICE_FACTOR로 더한다(prompt_tokens에 들지 않는 몫, 보고서 D9)."""
    pi, po, pc = prices
    if pi <= 0 or po <= 0 or (cache > 0 and pc <= 0):
        return None
    return round((prompt * pi + cache_write * pi * CACHE_WRITE_PRICE_FACTOR + completion * po + cache * pc)
                 / 1_000_000, 6)


def _empty(prices: Prices) -> dict:
    """빈 집계 응답 — DB 파일·테이블이 없을 때. 단가는 그대로 실어 UI가 열 제목을 그릴 수 있게 한다."""
    return {"rows": [], "totals": {k: 0 for k in _KEYS},
            "cost": {"input_per_m": prices[0], "output_per_m": prices[1], "cache_per_m": prices[2],
                     "estimated_usd": None}}


def aggregate(db_path: str, since: str, prices: Prices) -> dict:
    """since(YYYY-MM-DD) 이후 apiUsage를 (프리셋, 모델, 용도)별로 합산한다. 스레드에서 돈다.
    읽기 전용 URI로 열어 파일을 만들거나 잠그지 않는다."""
    if not os.path.isfile(db_path):
        return _empty(prices)
    # as_uri()가 #·%·공백을 퍼센트 인코딩한다 — f"file:{path}"는 #에서 ?mode=ro가 잘리고 %가 디코딩된다.
    conn = sqlite3.connect(Path(db_path).as_uri() + "?mode=ro", uri=True, timeout=5.0)
    conn.row_factory = sqlite3.Row
    try:
        # 메인 서버가 아직 스키마를 보강하지 않은 구 apiUsage에는 캐시 쓰기 열이 없다 — 읽기 전용이라 열을 만들지
        # 않고 0으로 읽는다(테이블 자체가 없으면 PRAGMA는 빈 결과, 아래 SELECT가 no such table로 떨어진다).
        has_write = any(r[1] == "cache_write_tokens" for r in conn.execute("PRAGMA table_info(apiUsage)"))
        write_sql = "SUM(cache_write_tokens)" if has_write else "0"
        rows = [dict(r) for r in conn.execute(
            "SELECT preset, model, purpose, SUM(prompt_tokens) AS prompt_tokens, "
            "SUM(completion_tokens) AS completion_tokens, SUM(cache_read_tokens) AS cache_read_tokens, "
            f"{write_sql} AS cache_write_tokens, "
            "SUM(calls) AS calls FROM apiUsage WHERE date >= ? "
            "GROUP BY preset, model, purpose ORDER BY preset, model, purpose", (since,))]
    except sqlite3.OperationalError as e:
        if "no such table" in str(e).lower():       # 구 DB — 메인 서버가 한 번 떠야 apiUsage가 생긴다
            return _empty(prices)
        raise
    finally:
        conn.close()
    for r in rows:
        for k in _KEYS:
            r[k] = int(r[k] or 0)
        r["estimated_usd"] = _cost_for(r["prompt_tokens"], r["completion_tokens"], r["cache_read_tokens"], prices,
                                       r["cache_write_tokens"])
    totals = {k: sum(r[k] for r in rows) for k in _KEYS}
    total_cost = (_cost_for(totals["prompt_tokens"], totals["completion_tokens"], totals["cache_read_tokens"], prices,
                            totals["cache_write_tokens"])
                  if rows else None)
    return {"rows": rows, "totals": totals,
            "cost": {"input_per_m": prices[0], "output_per_m": prices[1], "cache_per_m": prices[2],
                     "estimated_usd": total_cost}}


async def _fetch_json(url: str) -> Optional[dict]:
    """메인 서버 /hb/state 한 번 읽기 — 실패·비200은 None. (테스트가 바꿔 끼운다)
    접속 토큰이 켜져 있으면 싣는다(보안 S2 2단계 — 바인드가 LAN 주소면 이 조회도 루프백이 아니다)."""
    import httpx
    try:
        async with httpx.AsyncClient(timeout=1.0) as client:
            r = await client.get(url, headers=access_guard.auth_headers())
            if r.status_code == 200:
                return r.json()
    except Exception:       # noqa: BLE001 — 가드 상태는 곁가지, 조회 실패로 사용량 응답을 깨지 않는다
        pass
    return None


def build_router(ctx: ManagerContext) -> APIRouter:
    """사용량 라우터를 만든다. ctx.supervisor로 메인 서버 생존 여부를 보고 가드 상태 조회를 건너뛴다."""
    router = APIRouter()

    @router.get("/api/usage")
    async def get_usage(range_: str = Query("today", alias="range")):
        """?range=today|month 집계 + 추정 금액 + observe_guard(메인 서버가 떠 있을 때만, 실패면 null).

        반환: {"range", "rows", "totals", "cost", "observe_guard"}. sqlite 오류만 500(사유를 detail에).
        """
        if range_ not in ("today", "month"):
            raise HTTPException(400, ui_str("range는 today 또는 month"))
        today = _today()
        since = today if range_ == "today" else today[:8] + "01"
        prices: Prices = (float(server_config.API.PRICE_INPUT or 0), float(server_config.API.PRICE_OUTPUT or 0),
                          float(server_config.API.PRICE_CACHE or 0))
        try:
            data = await asyncio.to_thread(aggregate, server_config.DB_PATH, since, prices)
        except sqlite3.Error as e:
            # 사유만 보낸다 — 웹 '기록·진단' 탭(tabs/logs/usage.js)이 "사용량 조회 실패: {0}"를 앞에 붙인다(접두어 중복 방지)
            return JSONResponse(status_code=500, content={"detail": str(e) or type(e).__name__})
        guard = None
        if ctx.supervisor.procs["main"].alive:
            host = probe_host(server_config.PORTS.MAIN_SERVER_HOST)
            body = await _fetch_json(f"http://{host}:{server_config.PORTS.MAIN_SERVER_PORT}/hb/state")
            if isinstance(body, dict):
                guard = body.get("observe_guard")
        return {"range": range_, **data, "observe_guard": guard}

    return router
