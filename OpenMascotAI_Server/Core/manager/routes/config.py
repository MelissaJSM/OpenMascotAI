# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/config.py
# 설정 조회·저장, TTS 참조 음성 기본값, RAG 진단 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.ai.providers import presets
from Core.manager import config_service, db_service
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    # ── 설정 ─────────────────────────────────────────────────────
    # 단일 출처는 DB(serverSettings)다. server_config 전역은 항상 DB와 동기
    # (PUT/이관 훅이 _apply+save_command로 보장)이므로 GET은 전역 스냅샷을 쓴다.
    @router.get("/api/config")
    async def get_config():
        from Core.runtime import secrets
        data = server_config.snapshot()
        # API 키는 스냅샷에 없다(secrets.py) — 유무·힌트만 얹는다(스펙 §3-2). PUT은 이 두 키를 무시한다.
        # 복호화 1회로 유무·힌트 둘 다 — 키 위치는 표의 key_preset(openai_responses → openai 키 공유)
        hint = secrets.key_hint(presets.key_preset_for(server_config.API.PRESET))
        data["API_KEY_SET"] = bool(hint)
        data["API_KEY_HINT"] = hint
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {"config": data,
                "gpu_valid": config_service.validate_gpu_config(
                    data.get("GPU_DEVICES", []), current)}

    @router.put("/api/config")
    async def put_config(data: dict):
        # 참조 음성 덮어쓰기는 저장 전에 검증한다 — 원본(data) 기준으로 검사해야
        # parse가 조용히 버리는 미지 감정 키도 거부할 수 있다. 거부면 전역·DB 불변.
        warnings: list[str] = []
        if "TTS_REF_AUDIO_OVERRIDES" in data:
            errors, warnings = await asyncio.to_thread(
                config_service.validate_ref_audio, data["TTS_REF_AUDIO_OVERRIDES"])
            if errors:
                raise HTTPException(400, " / ".join(errors))
        # 현 스냅샷 위에 얕은 머지 — 프런트가 전체 스냅샷을 보내는 정상 경로에서는
        # 결과가 같고, 일부 키만 담긴 요청이 와도 무관한 기존 설정이 통째로
        # 날아가지 않는다. 저장 경로는 save_command 하나 — config.json 접근 없음.
        data.pop("API_KEY_SET", None)
        data.pop("API_KEY_HINT", None)
        merged = server_config.snapshot()
        merged.update(data)
        # API 모드 설정 검증(스펙 §8) — 거부면 전역·DB 불변. 로컬 모드면 검사하지 않는다.
        api_errors = config_service.validate_api_settings(merged)
        if api_errors:
            raise HTTPException(400, " / ".join(api_errors))
        server_config._apply(merged)
        db_saved = await asyncio.to_thread(db_service.save_command)
        restarted = False
        if ctx.supervisor.procs["main"].alive:
            ctx.fire(ctx.supervisor.restart(), "설정 변경 후 재시작")
            restarted = True
        else:
            # 재시작이 없으면 status 프레임이 안 나간다 — 저장된 provider_mode·llm_backend 라벨을
            # 즉시 발행해 UI 토글(저장된 status를 따른다)이 옛 모드에 머물지 않게 한다.
            ctx.supervisor._publish()
        return {"ok": True, "restarted": restarted, "db_saved": db_saved,
                "warnings": warnings}

    @router.get("/api/tts/ref-audio/defaults")
    async def tts_ref_audio_defaults():
        """감정 5종의 내장 참조 음성 기본값 — UI가 '기본' 행을 그릴 때 쓴다.
        tts_client는 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙)."""
        from Core.ai import tts_client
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
            import time as _time
            from Core.ai import rag_search
            t0 = _time.perf_counter()
            docs = rag_search.run_ddgs_search("오늘 날씨", "text", 3)
            elapsed = int((_time.perf_counter() - t0) * 1000)
            return docs, elapsed

        try:
            docs, elapsed = await asyncio.wait_for(asyncio.to_thread(probe), timeout=20.0)
        except asyncio.TimeoutError:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": None, "error": "20초 안에 응답이 없습니다 — 네트워크/방화벽을 확인하세요"}
        except Exception as e:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": None, "error": str(e)}
        if not docs:
            return {"ok": False, "count": 0, "first_title": None,
                    "elapsed_ms": elapsed, "error": "검색 결과 0건 — 네트워크 또는 검색 엔진 차단 가능성"}
        return {"ok": True, "count": len(docs),
                "first_title": (docs[0].get("title") or "")[:80],
                "elapsed_ms": elapsed, "error": None}

    return router
