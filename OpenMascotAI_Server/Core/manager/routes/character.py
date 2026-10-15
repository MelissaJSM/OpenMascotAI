# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/character.py
# 캐릭터 탭 API — 컨셉 자동 생성과 캐릭터 프로필(보고서 F16 1단계).
# 컨셉 생성: 로컬 모드는 서버 정지 상태 전용(임시 llama-server 1회 기동), API 모드는 활성 프로바이더 1회 호출(서버 실행 중에도
# 가능). 모드 분기는 concept_gen.generate가 한다.
# 프로필: 목록·저장(지금 저장된 설정의 캐릭터 몫을 이름으로 — 같은 이름은 overwrite 확인)·불러오기(설정에 덮고 DB 저장, 재시작은
# 하지 않고 restart_required로 알린다)·삭제. 규칙은 profile_service, 재시작 판정은 config_service.restart_plan(F17)과 같다.
# 오류는 {"detail", "detail_i18n", "code"} — code로 웹(W3)이 덮어쓰기 확인·없는 이름·DB 오류를 가른다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 캐릭터 탭(character.js — 프로필 화면은 W3).
# EN: Character-tab API — POST /api/character/generate (concept generation) and the character-profile endpoints
#     (list, save current settings under a name with overwrite confirmation, load onto the settings without
#     restarting — the response says whether a restart is needed — and delete). Mounted by app.py via ALL_BUILDERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter
from fastapi.responses import JSONResponse

import Core.runtime.server_config as server_config
from Core.db import sql_profiles
from Core.manager import concept_gen, config_service, db_service, profile_service
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value


def _error(status: int, code: str, problems: list) -> JSONResponse:
    """오류 응답 — {"detail", "detail_i18n"}(웹 api.js·tErr) + 기계가 읽는 code."""
    return JSONResponse(status_code=status, content={**ui_msgs(problems), "code": code})


def _db_error() -> JSONResponse:
    """DB를 열 수 없을 때(503) — 홈의 데이터 파일 카드가 같은 사유를 따로 보인다. 문구는 기본 화면(캐릭터 탭 '저장해 둔 캐릭터'의
    목록 줄·사이드바 알림)에 그대로 보이므로 쉬운 말로('DB' 대신 '데이터 파일', 스펙 2026-10-13 control-panel-ui §4-5·§6)."""
    return _error(503, "db_error", [ui_fields("msg", "데이터 파일을 열지 못해 저장해 둔 캐릭터를 다루지 못했습니다 — 잠시 뒤 다시 해 보세요")])


def _not_found(name: str) -> JSONResponse:
    """없는 프로필 이름(404)."""
    return _error(404, "not_found", [ui_fields("msg", "'{0}' 프로필이 없습니다", name)])


def build_router(ctx: ManagerContext) -> APIRouter:
    """캐릭터 탭 라우터를 만든다. 컨셉 생성은 ctx.supervisor(로컬 모드 임시 기동)·bus(진행 이벤트)를, 프로필 불러오기는
    ctx.supervisor.procs["main"].alive(응답의 running)를 쓴다."""
    router = APIRouter()

    @router.post("/api/character/generate")
    async def character_generate(data: dict):
        """현재 폼 값(캐릭터 이름·유저 이름·profile)으로 컨셉을 생성해 돌려준다.

        요청 본문: {"character_name": str, "user_name": str, "profile": {...}}
        저장은 하지 않는다 — 결과는 UI가 컨셉 칸에 채우고 사용자가 검토 후 저장한다.
        실패: 400 {detail, detail_i18n(쉬운 문구), tech, tech_i18n('▸ 자세히' 원문)}, 409는 같은 모양 + code
        ("server_running": 서버가 켜져 있다 — 웹이 [서버 잠시 멈추기]를 붙인다, "busy": 이미 만드는 중).
        """
        try:
            result = await concept_gen.generate(data or {}, ctx.supervisor, ctx.bus)
        except concept_gen.ConceptGenBusy as e:
            # {"detail", "detail_i18n"} — HTTPException과 같은 detail에 템플릿을 덧붙인다(웹 tErr가 번역). code는 웹이 바로 가기를
            # 고르는 값(server_running → [서버 잠시 멈추기]), tech(+tech_i18n)는 '▸ 자세히' 원문(스펙 2026-10-13
            # control-panel-ui §4-5)
            return JSONResponse(status_code=409, content={**ui_msgs([ui_value("msg", exc_text(e))]), "code": e.code,
                                                          **ui_value("tech", e.tech)})
        except concept_gen.ConceptGenError as e:
            return JSONResponse(status_code=400, content={**ui_msgs([ui_value("msg", exc_text(e))]),
                                                          **ui_value("tech", e.tech)})
        return {"ok": True, **result}

    # ── 캐릭터 프로필 (보고서 F16 1단계) ─────────────────────────────────
    @router.get("/api/character-profiles")
    async def list_profiles():
        """프로필 요약 목록 — {"profiles": [{name, character_name, user_name, concept_preview, concept_chars, ref_audio,
        lora_path, saved_at, current}], "max": 저장 상한}. DB를 열 수 없으면 503."""
        profiles = await asyncio.to_thread(profile_service.list_profiles, server_config.snapshot())
        if profiles is None:
            return _db_error()
        return {"profiles": profiles, "max": sql_profiles.PROFILES_MAX}

    @router.post("/api/character-profiles")
    async def save_profile(data: dict):
        """지금 저장된 설정의 캐릭터 몫을 이름으로 저장 — body {"name", "overwrite"?: bool}.

        적용하지 않은 폼 변경은 들어가지 않는다(저장된 설정 기준 — 웹이 먼저 [설정 적용]을 안내한다). 같은 이름이 있으면
        overwrite가 참일 때만 덮는다(아니면 409 code "exists" — 웹이 확인 뒤 overwrite: true로 다시 보낸다).
        반환: {"ok", "created"(새로 만들었는가), "profile"(요약)}. 오류: 400 이름·overwrite 형식, 409 exists·full, 503 db_error."""
        data = data or {}
        name, problem = profile_service.clean_name(data.get("name"))
        if problem:
            return _error(400, "bad_name", [problem])
        overwrite = data.get("overwrite", False)
        if not isinstance(overwrite, bool):
            return _error(400, "bad_request", [ui_fields("msg", "덮어쓰기 값은 참·거짓이어야 합니다")])
        snapshot = server_config.snapshot()
        result, row = await asyncio.to_thread(profile_service.save_profile, name, snapshot, overwrite)
        if result == "exists":
            return _error(409, "exists", [ui_fields("msg", "'{0}' 프로필이 이미 있습니다 — 덮어쓸까요?", name)])
        if result == "full":
            return _error(409, "full", [ui_fields("msg", "프로필은 {0}개까지 저장할 수 있습니다 — 안 쓰는 프로필을 지운 뒤 "
                                                         "저장하세요", sql_profiles.PROFILES_MAX)])
        if row is None:
            return _db_error()
        return {"ok": True, "created": result == "created", "profile": profile_service.summary(row, snapshot)}

    @router.post("/api/character-profiles/load")
    async def load_profile(data: dict):
        """프로필을 설정에 덮고 DB에 저장한다 — body {"name"}. 메인 서버는 다시 띄우지 않는다.

        반환: {"ok", "restart_required", "restart_keys", "changed_keys", "running"(메인 서버 실행 중), "db_saved",
        "warnings", "warnings_i18n"}. restart_required가 참이고 running이면 웹이 재시작을 권한다(POST /api/server/restart).
        없는 LoRA 파일·쓸 수 없는 참조 음성은 건너뛰고 warnings로 알린다. 웹은 불러온 뒤 설정을 다시 읽는다.
        오류: 400 이름, 404 not_found, 503 db_error."""
        name, problem = profile_service.clean_name((data or {}).get("name"))
        if problem:
            return _error(400, "bad_name", [problem])
        ok, row = await asyncio.to_thread(profile_service.get_profile, name)
        if not ok:
            return _db_error()
        if row is None:
            return _not_found(name)
        changes, warnings = await asyncio.to_thread(profile_service.load_changes, row)
        before = server_config.snapshot()
        server_config._apply({**before, **changes})
        # 재시작 필요 여부는 메인 서버가 떠 있으면 그 서버를 띄울 때의 설정과 비교한다(검토 S8 #5)
        plan = config_service.restart_plan(before, server_config.snapshot(),
                                           running=config_service.running_settings(ctx.supervisor))
        db_saved = await asyncio.to_thread(db_service.save_command)
        return {"ok": True, **plan, "running": bool(ctx.supervisor.procs["main"].alive), "db_saved": db_saved,
                "warnings": [w["msg"] for w in warnings],
                "warnings_i18n": ui_msgs(warnings, out_field="warnings")["warnings_i18n"]}

    @router.delete("/api/character-profiles")
    async def delete_profile(name: str = ""):
        """프로필 삭제 — 쿼리 ?name=. 반환 {"ok": true}. 오류: 400 이름, 404 not_found, 503 db_error."""
        clean, problem = profile_service.clean_name(name)
        if problem:
            return _error(400, "bad_name", [problem])
        deleted = await asyncio.to_thread(profile_service.delete_profile, clean)
        if deleted is None:
            return _db_error()
        if not deleted:
            return _not_found(clean)
        return {"ok": True}

    return router
