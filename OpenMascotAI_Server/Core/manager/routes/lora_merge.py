# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/lora_merge.py
# /api/llm/lora-merge/* — LLM 탭 "LoRA 합치기"(텐서 병렬용 합친 모델)의 상태 조회·시작·취소·삭제.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 tabs/llm/model_select.js. 잡은 ctx.lora_merge
# (Core/manager/lora_merge_service.py), 진행은 WS "lora_merge"로 흐른다. 경로 허용 범위는 /api/models/open-folder와 같다
# (Models/LLM 루트 하위 또는 현재 설정 LOCATION), LoRA는 그 모델 폴더 안의 파일만. 지우지 못한 합친 모델(텐서 병렬로 켠 서버가 열어 둔
# 파일 — Windows는 열린 파일을 지우지 못한다)은 500이 아니라 409 — 쉬운 사유·할 일과 원문(tech, 웹 '▸ 자세히')을 나눠 싣는다.
# EN: REST routes for the LoRA merge job — status (merge_state + size estimate), start (plan → 409 if busy), cancel, delete
#     (a merged file that cannot be removed — e.g. held open by a running tensor-parallel server — answers 409 with a plain
#     reason and the raw error in tech).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

from fastapi import APIRouter, HTTPException
from fastapi.responses import JSONResponse

import Core.runtime.server_config as server_config
from Core.LlamaCpp import lora_merge
from Core.LlamaCpp.autoselect import is_under
from Core.LlamaCpp.lora_merge import LoraMergeError, human_bytes
from Core.LlamaCpp.server_args import LORA_SCALE
from Core.manager.context import ManagerContext
from Core.runtime import fs_retry
from Core.runtime.ui_text import tech_value, ui_fields, ui_msgs, ui_str, ui_value

logger = logging.getLogger("system")


def _same(a: str, b: str) -> bool:
    """두 경로가 같은 실제 파일/폴더인가 — realpath·normcase."""
    return os.path.normcase(os.path.realpath(a)) == os.path.normcase(os.path.realpath(b))


def resolve_request(folder, model_file, lora_path) -> tuple[str, str]:
    """요청의 (모델 폴더, 코어 파일명, LoRA 경로)를 검증해 (베이스 절대경로, LoRA 절대경로)로. 위반은 HTTPException(400)."""
    folder = str(folder or "").strip()
    model_file = str(model_file or "").strip()
    lora_path = str(lora_path or "").strip()
    if not folder or not model_file or not lora_path:
        raise HTTPException(400, ui_str("모델 폴더·코어 파일·LoRA가 모두 필요합니다"))
    root = os.path.join(server_config.DOWNLOAD_DIR, "LLM")
    location = str(server_config.LLM.LOCATION or "").strip()
    if not (is_under(folder, root) or (location and _same(folder, location))):
        raise HTTPException(400, ui_str("모델 폴더(Models/LLM 하위)나 현재 설정 경로만 쓸 수 있습니다"))
    if os.path.basename(model_file) != model_file:
        raise HTTPException(400, ui_str("코어 파일은 파일명만 넘깁니다"))
    if not is_under(lora_path, folder):
        raise HTTPException(400, ui_str("LoRA는 모델 폴더 안의 파일이어야 합니다"))
    return os.path.join(folder, model_file), lora_path


def _bad_request(detail) -> JSONResponse:
    """400 {"detail", "detail_i18n"} — LoraMergeError.detail(ui_text)의 템플릿을 함께 실어 웹 tErr가 번역한다."""
    return JSONResponse(status_code=400, content=ui_msgs([ui_value("msg", detail)]))


def _llm_alive(ctx: ManagerContext) -> bool:
    """대화 모델 프로세스(llama-server)가 떠 있는가 — 텐서 병렬이면 합친 모델 파일을 열어 두고 쓴다."""
    mp = ctx.supervisor.procs.get("llm")
    return bool(mp is not None and mp.alive)


def _delete_failed(e: OSError, llm_alive: bool) -> JSONResponse:
    """합친 모델을 지우지 못함 → 409 {detail·detail_i18n(쉬운 사유와 할 일), code, tech·tech_i18n(원문 — 웹 '▸ 자세히')}. 대화 모델이 떠
    있으면 그 서버가 이 파일을 열어 두었다(code "in_use" — 홈 [중지] 뒤 다시), 아니면 다른 프로그램이 열어 두었거나 지울 수 없는 파일
    (code "delete_failed")."""
    if llm_alive:
        problem, code = ui_fields("msg", "서버가 합친 모델을 쓰고 있어 지우지 못했습니다 — 홈에서 [중지]를 누른 뒤 다시 지우세요"), "in_use"
    else:
        problem, code = ui_fields("msg", "합친 모델 파일을 지우지 못했습니다 — 그 파일을 연 프로그램이 있으면 닫은 뒤 다시 지우세요"), "delete_failed"
    return JSONResponse(status_code=409, content={**ui_msgs([problem]), "code": code, **tech_value(e)})


def build_router(ctx: ManagerContext) -> APIRouter:
    """LoRA 합치기 라우터 — ctx.lora_merge(잡)·ctx.fire(백그라운드 실행)를 쓴다."""
    router = APIRouter()
    svc = ctx.lora_merge

    @router.get("/api/llm/lora-merge/status")
    async def lora_merge_status(folder: str = "", model_file: str = "", lora_path: str = ""):
        """합친 모델 상태 — state(missing/ok/stale/broken)·파일·크기·만들면 예상 크기(estimate)·잡 스냅샷. 디스크를 만지므로 스레드."""
        base, lora = resolve_request(folder, model_file, lora_path)

        def scan():
            """merge_state + (없으면) plan_merge로 예상 크기·Q8_0 승격 수."""
            st = lora_merge.merge_state(base, lora, LORA_SCALE)
            out = {"state": st.status, "path": st.path, "size_bytes": st.size_bytes or None,
                   "size_text": human_bytes(st.size_bytes) if st.size_bytes else "",
                   "created": st.info.created if st.info else "", "scale": LORA_SCALE,
                   "estimate_bytes": None, "estimate_text": "", "targets": None, "upgraded": None,
                   "error": None, "error_i18n": None, "error_code": None}
            if st.status != "ok":
                try:
                    plan = lora_merge.plan_merge(base, lora, LORA_SCALE)
                    out.update(estimate_bytes=plan.out_bytes, estimate_text=human_bytes(plan.out_bytes),
                               targets=len(plan.targets), upgraded=plan.upgraded)
                except LoraMergeError as e:
                    out.update(**ui_value("error", e.detail), error_code=e.code)
            return out

        data = await asyncio.to_thread(scan)
        data["job"] = svc.snapshot()
        return data

    @router.post("/api/llm/lora-merge/start")
    async def lora_merge_start(body: dict | None = None):
        """합치기 시작 — 계획(검증)이 통과하면 잡을 백그라운드 스레드로 띄운다. 실행 중이면 409, 검증 실패는 400(detail·detail_i18n)."""
        b = body or {}
        base, lora = resolve_request(b.get("folder"), b.get("model_file"), b.get("lora_path"))
        if not os.path.isfile(base) or not os.path.isfile(lora):
            raise HTTPException(404, ui_str("모델 또는 LoRA 파일이 없습니다"))
        try:
            plan = await asyncio.to_thread(lora_merge.plan_merge, base, lora, LORA_SCALE)
        except LoraMergeError as e:
            return _bad_request(e.detail)
        if not svc.start(base, lora, LORA_SCALE):
            raise HTTPException(409, ui_str("이미 합치는 중입니다 — 끝나거나 취소한 뒤 다시 시도하세요"))
        ctx.fire(asyncio.to_thread(svc.run), "LoRA 합치기")   # loc-ignore — 백그라운드 작업 이름(로그)
        logger.info(f"[LoRA 합치기] 시작 — {os.path.basename(base)} + {os.path.basename(lora)} → "
                    f"{os.path.basename(plan_path := lora_merge.merged_path(base, lora))} "
                    f"(대상 {len(plan.targets)}개, 예상 {human_bytes(plan.out_bytes)})")
        return {"ok": True, "path": plan_path, "estimate_bytes": plan.out_bytes,
                "estimate_text": human_bytes(plan.out_bytes), "targets": len(plan.targets), "upgraded": plan.upgraded}

    @router.post("/api/llm/lora-merge/cancel")
    async def lora_merge_cancel():
        """취소 요청 — 실제 중단은 잡 스레드가 다음 텐서 경계에서(.part 삭제)."""
        svc.cancel()
        return {"ok": True}

    @router.post("/api/llm/lora-merge/delete")
    async def lora_merge_delete(body: dict | None = None):
        """합친 파일 삭제(남은 .part 포함). 같은 파일을 만드는 중이면 409. 지우지 못하면(텐서 병렬로 켠 서버가 연 파일 등 — fs_retry가 잠깐의
        잠금은 다시 시도한 뒤) 409 — 쉬운 사유와 할 일, 원문은 tech(_delete_failed)."""
        b = body or {}
        base, lora = resolve_request(b.get("folder"), b.get("model_file"), b.get("lora_path"))
        path = lora_merge.merged_path(base, lora)
        job = svc.snapshot()
        if job.get("running") and job.get("path") and _same(str(job["path"]), path):
            raise HTTPException(409, ui_str("합치는 중인 파일은 지울 수 없습니다 — 먼저 취소하세요"))

        def remove():
            """최종 파일·.part를 지운다 — 백신이 잠깐 잡아도 fs_retry가 재시도한다."""
            deleted = False
            for p in (path, path + ".part"):
                if os.path.isfile(p):
                    fs_retry.remove(p)
                    deleted = deleted or p == path
            return deleted

        try:
            deleted = await asyncio.to_thread(remove)
        except OSError as e:
            logger.warning(f"[LoRA 합치기] 합친 모델을 지우지 못함 — {os.path.basename(path)}: {e}")
            return _delete_failed(e, _llm_alive(ctx))
        if deleted:
            logger.info(f"[LoRA 합치기] 합친 모델 삭제 — {os.path.basename(path)}")
        message = ui_fields("message", "합친 모델을 지웠습니다") if deleted else ui_fields("message", "지울 파일이 없습니다")
        return {"ok": True, "deleted": deleted, **message}

    return router
