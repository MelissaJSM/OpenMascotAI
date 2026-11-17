# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/downloads.py
# 모델·런타임 다운로드 시작/취소·필수 파일 일괄 다운로드 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 라이브러리 탭(tabs/library.js).
# 잡 객체·키 목록은 ctx.downloads(Core/manager/downloads.py), 진행률은 WS download_progress로 흐른다.
# 일괄 다운로드는 끝나면 실패한 항목과 사유를 한 줄로 요약해 로그창에 남긴다(보고서 D17 ⑤).
# EN: /api/downloads/* — start/cancel one download job by key, or run all "essential" jobs sequentially
#     in the background and log a one-line failure summary at the end. Jobs live in ctx.downloads; progress is
#     pushed over the WS bus.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
from concurrent.futures import ThreadPoolExecutor

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext

logger = logging.getLogger("system")

# 실패 코드(download_http.ERROR_CODES) → 요약 로그의 짧은 사유. 로그 전용이라 번역하지 않는다.
_SUMMARY_REASON = {
    "network": "연결 실패",   # loc-ignore — 로그 요약
    "timeout": "시간 초과",   # loc-ignore — 로그 요약
    "disk_full": "저장 공간 부족",   # loc-ignore — 로그 요약
    "permission": "권한 없음",   # loc-ignore — 로그 요약
    "not_found": "파일 없음",   # loc-ignore — 로그 요약
    "verify_failed": "검증 실패",   # loc-ignore — 로그 요약
    "unknown": "알 수 없는 오류",   # loc-ignore — 로그 요약
    "incomplete": "끝나지 않음 — 취소·최신 버전 확인 실패 등",   # loc-ignore — 로그 요약
}


def batch_outcome(job) -> str | None:
    """일괄 다운로드에서 잡 하나의 결과 — None이면 완료, 아니면 요약 사유 코드.

    오류가 있으면 그 코드(error_code), 오류 없이 done이 아니면 incomplete(취소·"최신 버전 확인 실패"처럼 조용히 끝남).
    """
    last = job.last
    if last.get("error"):
        return last.get("error_code") or "unknown"
    return None if last.get("done") else "incomplete"


def log_batch_summary(results: list) -> None:
    """일괄 다운로드 결과 [(키, 실패 코드|None)]를 한 줄로 남긴다 — 실패가 있으면 경고(키(사유) 나열), 없으면 완료 안내."""
    failed = [(key, code) for key, code in results if code]
    if not failed:
        logger.info(f"[다운로드] 일괄 다운로드 끝 — 모두 완료 ({len(results)}건)")
        return
    listing = ", ".join(f"{key}({_SUMMARY_REASON.get(code, _SUMMARY_REASON['unknown'])})" for key, code in failed)
    logger.warning(f"[다운로드] 일괄 다운로드 끝 — 실패 {len(failed)}/{len(results)}건: {listing} "
                   f"— 다운로드 탭에서 [다시 시도]를 누르세요")


def build_router(ctx: ManagerContext) -> APIRouter:
    """다운로드 라우터를 만든다. ctx.downloads(잡 레지스트리)와 ctx.fire(백그라운드 실행)를 쓴다."""
    router = APIRouter()
    downloads = ctx.downloads

    # 다운로드 전용 스레드 풀 — 잡 하나가 몇 분~몇 시간 스레드를 쥔다. 공용 풀(asyncio.to_thread — CPU 수+4개, 최대 32개)에
    # 태우면 줄마다 따로 여러 개를 받는 동안 /api/state·그래픽카드 조회 같은 패널의 다른 스레드 작업이 줄을 서 화면이 멎는다
    # (점검 2026-11-17 S-22). 자리는 잡 수만큼(+나중에 끼우는 서버 업데이트 잡·일괄 받기 여유) — 기다리는 잡이 없게 하고,
    # 스레드는 쓸 때만 생긴다.
    pool = ThreadPoolExecutor(max_workers=len(downloads.jobs) + 4, thread_name_prefix="download")

    async def _run_job(job):
        """잡의 run()을 다운로드 전용 풀에서 돌리고 끝나기를 기다린다."""
        await asyncio.get_running_loop().run_in_executor(pool, job.run)

    # ── 다운로드 ────────────────────────────────────────────────
    # 잡 단일 기동은 BaseJob.run()의 락 가드가 보장한다 — 아래 running 검사는
    # 불필요한 스레드 생성을 줄이려는 것일 뿐 경합 방어가 아니다.
    @router.post("/api/downloads/{key}/start")
    async def download_start(key: str):
        """키의 다운로드 잡을 백그라운드 스레드로 시작한다(이미 실행 중이면 아무것도 안 함). 모르는 키는 404."""
        job = _require_job(key)
        if not job.running:
            ctx.fire(_run_job(job), f"다운로드 '{key}'")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.post("/api/downloads/{key}/cancel")
    async def download_cancel(key: str):
        """키의 다운로드 잡에 취소를 요청한다(실제 중단은 잡 스레드가 다음 청크에서). 모르는 키는 404."""
        _require_job(key)
        downloads.cancel(key)
        return {"ok": True}

    @router.post("/api/downloads/essentials")
    async def download_essentials():
        """필수 파일(essential_keys) 잡을 순서대로 하나씩 백그라운드에서 돌린다. 응답은 즉시 {"ok": True}."""
        async def run_all():
            """잡을 하나씩 스레드에 넘겨 완료를 기다린다 — 동시 다운로드로 대역폭·디스크를 나누지 않는다.
            끝나면 실패한 항목과 사유를 한 줄로 요약한다(이미 다른 곳에서 돌던 잡은 요약에서 뺀다)."""
            results = []
            for key in downloads.essential_keys():   # 순차 — 기존 일괄 버튼과 동일
                job = downloads.get(key)
                if job and not job.running:
                    logger.info(f"[다운로드] 일괄: '{key}' 시작")
                    await _run_job(job)
                    results.append((key, batch_outcome(job)))
            log_batch_summary(results)
        ctx.fire(run_all(), "필수 파일 일괄 다운로드")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    def _require_job(key: str):
        """키에 해당하는 잡을 돌려주고, 없으면 HTTPException(404)을 던진다."""
        job = downloads.get(key)
        if job is None:
            raise HTTPException(404, f"unknown download key: {key}")
        return job

    return router
