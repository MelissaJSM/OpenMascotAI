# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/config.py
# 설정 조회·저장, TTS 참조 음성 기본값, RAG 진단 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 설정 적용 흐름(main.js가 각 탭의 collectConfig를 모아 PUT)·
# 참조 음성 탭·SQL 탭 RAG 진단 버튼. 검증·저장 규칙은 config_service·db_service, 라우트는 배선과 응답 형태만.
# 숫자 설정은 숫자로 못 읽거나 범위 밖이면 400(사유는 ui_fields 템플릿), 저장값을 그대로 다시 보낸 경우는 경고만(보고서 U7).
# 다른 기기 접속(보안 S2 2단계): GET이 ALLOW_REMOTE(메인·음성 파일 서버 바인드 중 하나라도 다른 기기를 받는가)와 접속 토큰의
# 설정 여부·끝 4자를 싣고, PUT의 ALLOW_REMOTE는 바뀐 경우에만 두 바인드를 함께 0.0.0.0/127.0.0.1로 바꾼다. 바꾼 바인드 주소가 IP·컴퓨터
# 이름 모양이 아니면 400(웹 '받을 주소' 칸과 같은 규칙 — config_service.validate_hosts, 7단계 최종 검토). 토큰은
# PUT/DELETE /api/access-token으로만 쓴다(재시작 없음 — 메인 서버가 요청마다 secrets.json을 본다) — PUT /api/config에 토큰 값
# (SERVER_ACCESS_TOKEN)이 오면 400으로 거부한다. 웹 화면은 W3 몫.
# 재시작이 필요 없는 설정(보고서 F17): PUT은 저장 전후 스냅샷을 config_service.restart_plan으로 비교해 바뀐 키가 전부 관리
# 패널 전용이면 재시작하지 않고, 응답에 restart_required·restart_keys·changed_keys를 싣는다. GET은 panel_only_keys를 준다.
# 웹은 관리 전용 값만 바뀐 것 같으면 재시작을 묻지 않고 ?defer_restart=1로 저장한다(W3) — 그래도 재시작이 필요하면(기동 시점
# 설정과 다른 키·폼 표기 차이) 멋대로 재시작하지 않고 restart_deferred로 알려, 웹이 물은 뒤 POST /api/server/restart로 띄운다.
# API 키(스펙 2026-10-13 control-panel-ui §5-2): [설정 적용]이 키 칸의 글을 API_KEY로 함께 보낸다 — PUT이 꺼내 모양을 보고(400) 다른 검증을
# 모두 통과한 뒤 지금 저장하는 서비스의 키 자리(secrets.json)에 쓴다(쓰지 못하면 500 — 다른 설정도 저장하지 않는다, 쉬운 사유와 원문 tech).
# 응답은 힌트(끝 4자)뿐이고, 재시작이 필요 없어 GET의 panel_only_keys에 함께 싣는다 — 키를 보낸 저장은 바뀐 설정이 없으면 재시작으로 보지 않는다.
# EN: GET/PUT /api/config (validate incl. numeric type/range → merge → apply → save → restart main server only when a
#     restart-requiring key changed, or report restart_deferred when the panel asked to confirm first), TTS
#     reference-audio defaults, the ALLOW_REMOTE bind toggle, PUT/DELETE /api/access-token (masked hint only), and a
#     one-shot ddgs search probe. Mounted by app.py through ALL_BUILDERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import APIRouter
from fastapi.responses import JSONResponse

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.llm.key_safety import key_safe_tech
from Core.llm.providers import presets
from Core.manager import config_service, db_service
from Core.manager.context import ManagerContext
from Core.runtime import lan_addresses
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_value

logger = logging.getLogger("system.manager.config")

# GET이 config 밖 최상위에 싣는 읽기 전용 표(서버 설정 기본값·비교에서 뺄 키) — PUT에 섞여 와도 설정이 아니다
_READ_ONLY_TABLES = ("defaults", "defaults_ignore")


def _setting_defaults_or_empty() -> dict:
    """서버 설정 기본값(config_service.setting_defaults — 스키마 DDL을 읽는다). 스키마 표 실수로 실패해도 GET /api/config 전체가
    깨지지 않게 로그를 남기고 {}를 준다 — 숨긴 값 알림만 빠지고 설정 화면은 그대로 뜬다(워커 스레드에서 부른다)."""
    try:
        return config_service.setting_defaults()
    except Exception:       # noqa: BLE001 — 곁가지 표 하나 때문에 설정 응답 전체를 실패로 만들지 않는다
        logger.exception("서버 설정 기본값을 만들지 못했습니다 — 숨긴 값 알림 없이 설정을 보냅니다")
        return {}


def _secrets_write_failed(tech) -> JSONResponse:
    """접속 토큰을 키 파일(data/secrets.json)에 쓰지 못했다 — 500과 쉬운 사유·할 일(웹이 "접속 코드를 만들지/끄지 못했습니다: …" 뒤에
    붙인다), 원문은 tech('▸ 자세히')와 System 로그에만(점검 2026-11-17 S-11). tech는 key_safe_tech가 걸러 준 것 — 토큰이 없다."""
    logger.warning(f"접속 토큰을 키 파일에 쓰지 못했습니다: {tech}")   # loc-ignore — System 로그(원문)
    return JSONResponse(status_code=500, content={
        **ui_msgs([ui_fields("msg", "파일에 쓰지 못했습니다 — 잠시 뒤 다시 눌러 보세요. 계속되면 저장 공간이 남아 있는지 확인하세요")]),
        **ui_value("tech", tech)})


def build_router(ctx: ManagerContext) -> APIRouter:
    """설정 관련 라우터를 만든다. ctx.supervisor(재시작·status 발행)와 ctx.fire(백그라운드 재시작)를 쓴다."""
    router = APIRouter()

    # ── 설정 ─────────────────────────────────────────────────────
    # 단일 출처는 DB(serverSettings)다. server_config 전역은 항상 DB와 동기
    # (PUT/이관 훅이 _apply+save_command로 보장)이므로 GET은 전역 스냅샷을 쓴다.
    @router.get("/api/config")
    async def get_config():
        """현재 설정 스냅샷 + API 키 유무/힌트 + GPU 설정 유효성 + 관리 패널 전용 키 목록을 돌려준다.

        반환: {"config": 스냅샷(API_KEY_SET·API_KEY_HINT·API_KEY_HINTS·LAN_ADDRESSES 포함), "gpu_valid": bool, "panel_only_keys": [키…],
        "defaults": {키: 기본값}, "defaults_ignore": [키…]}. defaults·defaults_ignore는 숨긴 값 알림용(스펙 2026-10-13 §7) —
        기본값 표를 만들지 못하면 defaults는 {}(로그만 남기고 응답은 그대로 준다).
        panel_only_keys(보고서 F17)는 바뀌어도 재시작이 필요 없는 설정 키 — 웹이 [설정 적용] 전에 재시작 여부를 미리 안다.
        GPU 열거는 디스크·드라이버를 만지므로 스레드로 뺀다.
        """
        from Core.runtime import secrets
        data = server_config.snapshot()
        # API 키는 스냅샷에 없다(secrets.py) — 유무·힌트만 얹는다(스펙 §3-2). PUT은 이 두 키를 무시한다.
        # 복호화 1회로 유무·힌트 둘 다 — 키 위치는 표의 key_preset(openai_responses → openai 키 공유)
        hint = secrets.key_hint(presets.key_preset_for(server_config.API.PRESET))
        data["API_KEY_SET"] = bool(hint)
        data["API_KEY_HINT"] = hint
        # 서비스마다 저장된 키의 힌트(없으면 "") — 대화 모델 탭에서 서비스를 바꾸면(저장 전) 그 서비스에 키가 있는지 바로 보인다(계획 8 —
        # 예전에는 저장한 서비스의 키만 알려 다른 서비스를 고르면 "키를 넣고 [설정 적용]을 누르면 …"만 보였다). 읽기 전용 — PUT은 버린다
        data["API_KEY_HINTS"] = {p: secrets.key_hint(presets.key_preset_for(p)) for p in server_config.API_PRESETS}
        # 다른 기기 접속(보안 S2 2단계): 메인·음성 파일 서버 바인드 중 하나라도 다른 기기를 받는가, 접속 토큰은 설정 여부와
        # 끝 4자만(토큰 원문은 싣지 않는다). 항목은 있는데 풀 수 없는 토큰은 SET=true·HINT="" — 메인 서버는 이때 다른 기기를
        # 모두 거부한다(access_guard).
        data["ALLOW_REMOTE"] = config_service.allows_remote(data)
        data["SERVER_ACCESS_TOKEN_SET"] = bool(secrets.access_token_status()[0])
        data["SERVER_ACCESS_TOKEN_HINT"] = secrets.access_token_hint()
        # 이 PC의 사설 IPv4 — '기기 연결'의 "캐릭터 앱에 넣을 주소"(스펙 2026-10-13 control-panel-ui §8, 읽기 전용 — PUT은 버린다)
        data["LAN_ADDRESSES"] = await asyncio.to_thread(lan_addresses.private_ipv4_addresses)
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {"config": data,
                "gpu_valid": config_service.validate_gpu_config(
                    data.get("GPU_DEVICES", []), current),
                # API 키 칸도 재시작이 필요 없다(메인 서버가 요청마다 secrets.json을 읽는다 — 설정 키가 아니라 표 밖, 스펙 §5-2)
                "panel_only_keys": sorted(config_service.PANEL_ONLY_KEYS | {config_service.API_KEY_FIELD}),
                # 서버 설정 기본값과 비교에서 뺄 키 — 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7, 읽기 전용)
                "defaults": await asyncio.to_thread(_setting_defaults_or_empty),
                "defaults_ignore": list(config_service.DEFAULTS_IGNORE)}

    @router.put("/api/config")
    async def put_config(data: dict, defer_restart: bool = False):
        """설정을 검증·머지·적용·DB 저장하고, 재시작이 필요한 키가 바뀌었고 메인 서버가 떠 있으면 백그라운드로 재시작한다.

        순서: 참조 음성 검증(400) → API_KEY_* 제거·API 키 칸 꺼내기(모양 400) → 접속 토큰 값 거부(400)·마스킹 필드·GET의 읽기 전용 값
        (LAN_ADDRESSES·defaults·defaults_ignore) 제거 → 다른 기기 접속 허용 반영(400) → 바꾼 받을 주소의 모양(400 — 웹 '받을 주소' 칸과 같은 규칙)
        → 숫자 설정 검증(400) → 현 스냅샷 위 얕은 머지 → API base_url 검사·정규화
        → API 모드 검증(400) → API 키 저장(secrets) → server_config._apply → 재시작 계획 → db_service.save_command → 재시작 또는 status 재발행.
        거부(400)는 전역·DB를 건드리지 않는다. 응답 restarted는 재시작을 "예약"했다는 뜻이며 완료를 기다리지 않는다.
        API base_url(보안 부록 S10): 바뀐 값만 거부하고, 기존 저장값과 같은 base_url이 규칙에 걸리면 경고만 남기고 저장은
        진행한다(계획 §1.1 "기존 동작 유지" — 무관한 TTS·GPU 설정까지 막지 않는다). 통과한 새 값은 정규화해 저장한다.
        숫자 설정(보고서 U7): 숫자로 못 읽거나 범위 밖이면 거부하되, 저장값을 그대로 다시 보낸 경우는 같은 규칙으로 경고만.
        재시작(보고서 F17): 바뀐 키가 전부 관리 패널 전용(config_service.PANEL_ONLY_KEYS)이면 재시작하지 않는다 — 관리 패널은
        저장 즉시 새 값을 쓴다. 메인 서버가 떠 있으면 재시작 키는 그 서버를 띄울 때의 설정(Supervisor.launch_settings)과
        비교한다 — 프로필을 불러오고 미뤄 둔 재시작이 관리 전용 키 저장에 묻히지 않게(검토 S8 #5). 바뀐 키가 하나도 없으면
        예전처럼 재시작한다(웹 확인창이 이미 재시작을 물었다).
        defer_restart(쿼리, W3): 웹이 재시작을 묻지 않고 저장한 경우(관리 전용 값만 바뀐 것 같을 때) — 재시작이 필요해도 띄우지
        않고 restart_deferred=true로 알린다. 웹이 물은 뒤 POST /api/server/restart로 재시작한다(저장은 이미 끝났다). 이때는 바뀐
        키가 없어도 재시작으로 보지 않는다(묻지 않은 저장에 "예전처럼 재시작"을 걸면 쓸데없는 질문이 뜬다).
        API 키 칸(API_KEY, 스펙 2026-10-13 control-panel-ui §5-2): 웹이 키 칸의 글을 다른 설정과 함께 보낸다 — 설정이 아니라 지금 저장하는
        서비스(머지한 API_PRESET)의 키 자리(data/secrets.json)에 쓰고, 재시작 계획에 들지 않는다(메인 서버가 요청마다 읽는다 — 키를 보낸 저장은
        바뀐 설정이 없어도 재시작으로 보지 않는다). 키 파일에 쓰지 못하면(OSError) 500 {"detail", "detail_i18n", "tech", "tech_i18n"} — 다른 설정도
        저장하지 않는다. 키는 응답·로그·tech에 싣지 않는다 — api_key_hint(끝 4자)만.
        DB 저장 실패(점검 2026-11-17 S-8): 500 {"detail", "detail_i18n"} — 전역을 저장 전 값으로 되돌리고 재시작하지 않는다
        (이미 쓴 API 키는 그대로다 — 다시 눌러도 같은 키를 쓴다). 성공 응답의 db_saved는 늘 참이다(옛 소비자 호환으로 남긴다).
        반환: {"ok", "restarted", "restart_deferred", "restart_required", "restart_keys", "changed_keys", "db_saved",
        "api_key_saved", "api_key_hint", "warnings"(문자열), "warnings_i18n"(같은 순서의 템플릿)}. restart_required는 서버가 꺼져 있어도 "다음 시작 때 반영되는
        변경이 있다"는 뜻으로 싣는다(restarted는 지금 재시작을 예약했는지, restart_deferred는 떠 있는 서버의 재시작을 웹에
        맡겼는지).
        """
        # 참조 음성 덮어쓰기는 저장 전에 검증한다 — 원본(data) 기준으로 검사해야
        # parse가 조용히 버리는 미지 감정 키도 거부할 수 있다. 거부면 전역·DB 불변.
        warnings: list[dict] = []
        if "TTS_REF_AUDIO_OVERRIDES" in data:
            errors, warnings = await asyncio.to_thread(
                config_service.validate_ref_audio, data["TTS_REF_AUDIO_OVERRIDES"])
            if errors:
                # {"detail": " / "로 이은 문구, "detail_i18n": [조각별 템플릿]} — HTTPException(400)과 같은 detail
                return JSONResponse(status_code=400, content=ui_msgs(errors))
        # 현 스냅샷 위에 얕은 머지 — 프런트가 전체 스냅샷을 보내는 정상 경로에서는
        # 결과가 같고, 일부 키만 담긴 요청이 와도 무관한 기존 설정이 통째로
        # 날아가지 않는다. 저장 경로는 save_command 하나 — config.json 접근 없음.
        data.pop("API_KEY_SET", None)
        data.pop("API_KEY_HINT", None)
        data.pop("API_KEY_HINTS", None)          # GET이 실은 서비스별 키 힌트(읽기 전용) — 설정이 아니다
        # API 키 칸(스펙 §5-2) — 설정이 아니라 secrets.json으로 간다. 꺼내서 모양만 먼저 보고(문제면 400 — 전역·DB·키 불변), 다른 검증을
        # 모두 통과한 뒤 아래에서 저장한다
        api_key = data.pop(config_service.API_KEY_FIELD, None)
        key_problem = config_service.api_key_problem(api_key)
        if key_problem:
            return JSONResponse(status_code=400, content=ui_msgs([key_problem]))
        api_key = api_key.strip() if isinstance(api_key, str) else ""
        # 접속 토큰은 이 경로로 쓰지 않는다(PUT/DELETE /api/access-token). 토큰 값이 오면 조용히 버리지 않고 거부한다(화면 실수
        # 방지 — 전역·DB 불변), GET이 실은 마스킹 필드가 돌아온 것은 버린다(API 키 마스킹 필드와 같은 규칙).
        if "SERVER_ACCESS_TOKEN" in data:
            return JSONResponse(status_code=400, content=ui_msgs(
                [ui_fields("msg", "접속 토큰은 /api/access-token으로 저장합니다")]))
        data.pop("SERVER_ACCESS_TOKEN_SET", None)
        data.pop("SERVER_ACCESS_TOKEN_HINT", None)
        data.pop("LAN_ADDRESSES", None)          # GET이 실은 읽기 전용 주소 목록(스펙 2026-10-13 §8) — 설정이 아니다
        for table in _READ_ONLY_TABLES:          # GET이 config 밖에 싣는 기본값 표(스펙 2026-10-13 §7) — 섞여 와도 버린다
            data.pop(table, None)
        before = server_config.snapshot()        # 재시작 계획의 기준(F17) — merged는 아래에서 고쳐지므로 따로 뜬다
        merged = server_config.snapshot()
        # 다른 기기에서 접속 허용(보안 S2 2단계) — 바뀐 경우에만 두 바인드 주소를 바꾼다. 참·거짓이 아니면 거부(전역·DB 불변).
        remote_problem = config_service.apply_allow_remote(data, merged)
        if remote_problem:
            return JSONResponse(status_code=400, content=ui_msgs([remote_problem]))
        # 받을 주소(바인드) — 바꾼 값이 IP·컴퓨터 이름 모양이 아니면 거부(전역·DB 불변, 7단계 최종 검토 — 웹만 보던 규칙이라 모양이 틀린 주소가
        # 저장되면 다음 기동에서 서버가 뜨지 못했다). 토글이 채운 주소도 이 검사를 지난다
        host_errors = config_service.validate_hosts(data, merged)
        if host_errors:
            return JSONResponse(status_code=400, content=ui_msgs(host_errors))
        # 숫자 설정 — 바뀐 값의 형·범위 문제는 거부(전역·DB 불변), 저장돼 있던 값을 그대로 보낸 경우는 경고만(보고서 U7)
        num_errors, num_warnings = config_service.validate_numbers(data, merged)
        if num_errors:
            return JSONResponse(status_code=400, content=ui_msgs(num_errors))
        warnings.extend(num_warnings)
        config_service.normalize_numbers(data)   # "4096.0" → 4096 — 숫자 문자열은 숫자로 저장(W2 검토 후속)
        old_mode = server_config.normalize_provider_mode(merged.get("LLM_PROVIDER_MODE"))
        old_preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
        old_base = str(merged.get("API_BASE_URL") or "").strip()
        merged.update(data)
        # API base_url(보안 부록 S10) — 바뀐 값만 거부, 직전에도 API 모드로 쓰던 같은 값(기존 저장값)이면 경고만
        # (무관한 설정까지 막지 않게). 로컬 모드에서는 검사 없이 저장되므로 API로 바꾸는 저장에서는 기존값으로 보지 않는다.
        # 정규화 문자열은 base_url이 바뀐 경우에만 저장한다(계획 §1.1 기존 저장값 불변).
        # 호스트 이름을 풀어 보므로(블로킹) 스레드에서 부른다.
        if server_config.normalize_provider_mode(merged.get("LLM_PROVIDER_MODE")) == "api":
            preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
            new_base = str(merged.get("API_BASE_URL") or "").strip()
            problem, normalized = await asyncio.to_thread(
                config_service.check_api_base_url, preset, new_base)
            kept = old_mode == "api" and preset == old_preset and new_base == old_base
            if problem:
                if kept:
                    warnings.append(problem)          # 기존 저장값 — 경고만 남기고 저장은 진행
                else:
                    return JSONResponse(status_code=400, content=ui_msgs([problem]))
            elif new_base != old_base and normalized is not None and normalized != new_base:
                merged["API_BASE_URL"] = normalized   # 바뀐 값만 정규화해 저장(requests가 보는 호스트와 일치)
        # API 모드의 나머지 검증(모델 ID 등) — 거부면 전역·DB 불변. 로컬 모드면 검사하지 않는다.
        api_errors = config_service.validate_api_settings(merged)
        if api_errors:
            return JSONResponse(status_code=400, content=ui_msgs(api_errors))
        # API 키 — 검증을 모두 통과한 뒤 지금 저장하는 서비스의 키 자리(표의 key_preset — openai_responses는 openai 키를 쓴다)에 쓴다.
        # 응답에는 힌트(끝 4자)만 싣는다. 키 파일(data/secrets.json)에 쓰지 못하면(다른 프로그램이 잡고 있음·저장 공간·권한) 다른 설정도
        # 저장하지 않고(아래 _apply·DB 저장 전이다) 쉬운 사유로 답한다 — 원문은 tech('▸ 자세히')와 System 로그에만, 키는 어디에도 싣지 않는다
        key_hint = ""
        if api_key:
            from Core.runtime import secrets
            preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
            try:
                await asyncio.to_thread(secrets.set_api_key, presets.key_preset_for(preset), api_key)
            except OSError as e:
                tech = key_safe_tech(e, api_key)
                logger.warning(f"API 키를 저장하지 못해 설정을 저장하지 않았습니다: {tech}")   # loc-ignore — System 로그(원문)
                return JSONResponse(status_code=500, content={
                    **ui_msgs([ui_fields("msg", "API 설정: API 키를 저장하지 못했습니다 — 잠시 뒤 [설정 적용]을 다시 누르세요. 계속되면 "
                                                "저장 공간이 남아 있는지 확인하세요")]),
                    **ui_value("tech", tech)})
            key_hint = secrets.mask(api_key)
        server_config._apply(merged)
        # 바뀐 키가 전부 관리 패널 전용이면 재시작하지 않는다(F17) — 비교는 _apply가 정규화한 뒤의 스냅샷끼리. 메인 서버가 떠
        # 있으면 재시작 키는 그 서버를 띄울 때의 설정과 비교한다(불러오고 미뤄 둔 재시작도 잡는다, 검토 S8 #5).
        # "바뀐 것이 없어도 예전처럼 재시작"은 웹이 미리 재시작을 물은 저장에만 — 묻지 않은 저장(defer_restart)에서 바뀐 키가
        # 없으면 재시작을 맡기지 않는다(쓸데없는 재시작 질문, 검토 W3 #2). API 키를 함께 보낸 저장도 마찬가지다 — 키는 재시작 없이 반영되므로
        # (메인 서버가 요청마다 secrets.json을 읽는다) 꺼진 서버에 키만 저장해도 "다음에 켤 때 반영"이 아니다(웹 버튼은 "(재시작 없음)"이었다)
        plan = config_service.restart_plan(before, server_config.snapshot(),
                                           restart_if_unchanged=not defer_restart and not api_key,
                                           running=config_service.running_settings(ctx.supervisor))
        db_saved = await asyncio.to_thread(db_service.save_command)
        if not db_saved:
            # 데이터 파일에 쓰지 못했다(점검 2026-11-17 S-8) — 예전에는 200(ok, db_saved=false)이라 웹이 "설정을 저장했습니다"라고
            # 했고, 메인 서버는 다시 시작하면 DB의 옛 설정으로 떴다. 관리 패널 전역을 저장 전 값으로 되돌려 화면·DB·전역이
            # 같은 값을 보게 하고, 재시작하지 않고 실패로 답한다(웹은 칸의 '저장 안 됨' 표시를 그대로 둔다). 원문은 System 로그.
            server_config._apply(before)
            return JSONResponse(status_code=500, content=ui_msgs([ui_fields(
                "msg", "데이터 파일에 쓰지 못했습니다 — 잠시 뒤 [설정 적용]을 다시 누르세요. 계속되면 "
                       "저장 공간이 남아 있는지 확인하세요")]))
        restarted = deferred = False
        if plan["restart_required"] and ctx.supervisor.procs["main"].alive and not defer_restart:
            ctx.fire(ctx.supervisor.restart(), "설정 변경 후 재시작")   # loc-ignore — 백그라운드 작업 이름(로그)
            restarted = True
        else:
            # 재시작을 웹이 묻지 않았다면(defer_restart) 떠 있는 서버는 그대로 두고 알리기만 한다 — 웹이 물은 뒤 재시작한다
            deferred = plan["restart_required"] and ctx.supervisor.procs["main"].alive
            # 재시작이 없으면 status 프레임이 안 나간다 — 저장된 provider_mode·llm_backend 라벨을
            # 즉시 발행해 UI 토글(저장된 status를 따른다)이 옛 모드에 머물지 않게 한다.
            ctx.supervisor._publish()
        # warnings는 문자열 목록 그대로(기존 소비자), warnings_i18n은 같은 순서의 {tpl, args}(main.js·ttsfilter 번역)
        return {"ok": True, "restarted": restarted, "restart_deferred": deferred, **plan, "db_saved": db_saved,
                "api_key_saved": bool(key_hint), "api_key_hint": key_hint,
                "warnings": [w["msg"] for w in warnings],
                "warnings_i18n": ui_msgs(warnings, out_field="warnings")["warnings_i18n"]}

    # ── 접속 토큰(보안 S2 2단계) — 켜기·바꾸기·끄기. 메인 서버가 요청마다 secrets.json에서 읽으므로 재시작하지 않는다 ──
    @router.put("/api/access-token")
    async def put_access_token(data: dict):
        """접속 토큰을 저장한다 — body {"token"}. 길이·문자 집합이 어긋나면 400(저장 안 함). 응답은 끝 4자 힌트뿐이다.
        키 파일(data/secrets.json)에 쓰지 못하면(OSError) 500 {"detail", "detail_i18n", "tech", "tech_i18n"} — API 키 저장 실패와 같은
        모양(예전에는 사유 없는 500이었다, 점검 2026-11-17 S-11). 토큰은 응답·로그·tech에 싣지 않는다."""
        from Core.runtime import secrets
        token = (data or {}).get("token")
        problem = config_service.access_token_problem(token)
        if problem:
            return JSONResponse(status_code=400, content=ui_msgs([problem]))
        try:
            await asyncio.to_thread(secrets.set_access_token, token)
        except OSError as e:
            return _secrets_write_failed(key_safe_tech(e, token))
        return {"ok": True, "hint": secrets.mask(token)}

    @router.delete("/api/access-token")
    async def delete_access_token():
        """접속 토큰을 지운다(끄기) — 다른 기기의 요청도 토큰 없이 받는다(바인드가 열려 있을 때). 키 파일에 쓰지 못하면 저장과 같은 500."""
        from Core.runtime import secrets
        try:
            await asyncio.to_thread(secrets.delete_access_token)
        except OSError as e:
            return _secrets_write_failed(key_safe_tech(e))
        return {"ok": True}

    @router.get("/api/tts/ref-audio/defaults")
    async def tts_ref_audio_defaults():
        """감정 5종의 내장 참조 음성 기본값 — UI가 '기본' 행을 그릴 때 쓴다.
        tts_client는 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙)."""
        from Core.speech import tts_client
        return {
            "emotions": [
                {"key": key, "label": tts_client.EMOTION_LABELS[key],
                 **tts_client.default_ref_audio(key)}
                for key in server_config.TTS_EMOTION_KEYS
            ],
            "langs": list(server_config.TTS_PROMPT_LANGS),
        }

    # ── RAG 진단 (SQL 탭) ────────────────────────────────────────
    @router.post("/api/rag/test")
    async def rag_test():
        """ddgs 웹 검색 1회 실행 — 검색 차단 환경 진단용.

        rag_search(ddgs)는 지연 import — 관리 서버 기동 경로에 ddgs 비용을
        얹지 않는다 (기동 지연 로딩 원칙). 실패는 500이 아니라 ok=False.
        """
        def probe():
            """워커 스레드에서 ddgs 검색 1회 — (문서 목록, 소요 ms)를 돌려준다. 예외는 호출부가 ok=False로 바꾼다."""
            import time as _time
            from Core.llm import rag_search
            t0 = _time.perf_counter()
            docs = rag_search.run_ddgs_search("오늘 날씨", "text", 3)   # loc-ignore — 검색 엔진에 보내는 진단 질의
            elapsed = int((_time.perf_counter() - t0) * 1000)
            return docs, elapsed

        try:
            docs, elapsed = await asyncio.wait_for(asyncio.to_thread(probe), timeout=20.0)
        except asyncio.TimeoutError:
            return {"ok": False, "count": 0, "first_title": None, "elapsed_ms": None,
                    **ui_fields("error", "{0}초 안에 응답이 없습니다 — 네트워크/방화벽을 확인하세요", 20)}
        except Exception as e:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": None, **ui_value("error", exc_text(e))}
        if not docs:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": elapsed, **ui_fields("error", "검색 결과 0건 — 네트워크 또는 검색 엔진 차단 가능성")}
        return {"ok": True, "count": len(docs),
                "first_title": (docs[0].get("title") or "")[:80],
                "elapsed_ms": elapsed, "error": None, "error_i18n": None}

    return router
