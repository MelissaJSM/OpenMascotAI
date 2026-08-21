# ──────────────────────────────────────────────────────────────────────────────
# Core/server/app.py
# Lucia 메인 FastAPI 서버. uvicorn 진입점: "Core.server.app:app" (cwd=프로젝트 루트)
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
import json
import logging
import os
import sys
import threading
import time
import uuid
from contextlib import asynccontextmanager

# --- FastAPI / WebSocket
from fastapi import (
    BackgroundTasks, FastAPI, File, HTTPException, Request, UploadFile,
    WebSocket, WebSocketDisconnect, status,
)
from fastapi.responses import JSONResponse
from fastapi.middleware.cors import CORSMiddleware

# --- Core 모듈
import Core.runtime.server_config as server_config
from Core.__version__ import __version__
import Core.ai.asr as asr_core
from Core.db.sql import DatabaseManager
from Core.ai.llm_handler import init_tokenizer, check_llm_backend_status
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai import intent_router
from Core.ai.tts_client import text_to_speech
from Core.runtime.runtime_control import restart_auto
from Core.hardware.gpu_info import get_all_vram_info
from Core.runtime.process_utils import probe_host

from Core.server.audio_store import (
    TEMP_IMAGE_PATH, FILE_SERVER_PORT,
    cleanup_audio_files, audio_cleanup_loop, start_file_server,
)
from Core.server.connection import manager, heartbeat_loop
from Core.server.handlers import (
    handle_observe, handle_notification, handle_chat, handle_feedback,
    handle_log_query, handle_log_delete, handle_log_delete_all,
)

# ── 서버 프로세스 로깅: stdout으로 내보내 부모(Core/manager/supervisor)가 파이프로
#    받아 관리 UI 로그창까지 흘려보내는 캡처 체인을 유지한다.
#    (uvicorn 자체 로거는 propagate=False라 중복 출력되지 않는다)
logging.basicConfig(
    level=logging.INFO,
    stream=sys.stdout,
    format="[%(name)s] %(message)s",
)
logger = logging.getLogger("server.app")

# ──────────────────────────────────────────────────────────────────────────────
# 설정 및 상수
# ──────────────────────────────────────────────────────────────────────────────

SERVER_IS_READY = False


# ──────────────────────────────────────────────────────────────────────────────
# Service Check Helpers
# ──────────────────────────────────────────────────────────────────────────────

async def check_port_open(host: str, port: int) -> bool:
    try:
        future = asyncio.open_connection(host, port)
        reader, writer = await asyncio.wait_for(future, timeout=0.5)
        writer.close()
        await writer.wait_closed()
        return True
    except (OSError, asyncio.TimeoutError):
        return False


async def check_llm_ready() -> bool:
    """llama-server는 모델 로딩 전에 포트부터 열므로 포트 확인으로는 준비 여부를 알 수 없다.
    /health가 200(모델 로드 완료)일 때만 준비된 것으로 판정한다."""
    status = await asyncio.to_thread(check_llm_backend_status)
    return status.get("status") == "ok"


async def wait_for_services(timeout: int = 60) -> bool:
    start_time = time.time()
    while time.time() - start_time < timeout:
        llm_ok = await check_llm_ready()
        tts_ok = True
        if server_config.TTS.TTS_MODE != 0:
            tts_ok = await check_port_open(
                probe_host(server_config.PORTS.TTS_HOST), server_config.PORTS.TTS_PORT)
        audio_ok = await check_port_open(
            probe_host(server_config.PORTS.AUDIO_SERVER_HOST), FILE_SERVER_PORT)
        if llm_ok and tts_ok and audio_ok: return True
        await asyncio.sleep(1.0)
    return False


# ──────────────────────────────────────────────────────────────────────────────
# Init & Lifespan
# ──────────────────────────────────────────────────────────────────────────────

def init_server_settings():
    try:
        db = DatabaseManager()
        try:
            settings = db.fetch_server_settings()
            if settings:
                server_config.LLM.MEMORY_SUMMARY_ENABLE = bool(int(settings.get("memory_summary_enable", 1)))
        finally:
            db.close()
    except Exception:
        pass


@asynccontextmanager
async def lifespan(app: FastAPI):
    init_server_settings()
    cleanup_audio_files(0)  # 지난 세션에서 남은 음성 파일 전체 정리
    file_server_thread = threading.Thread(target=start_file_server, daemon=True)
    file_server_thread.start()

    async def do_warmup():
        global SERVER_IS_READY
        is_ready = await wait_for_services(timeout=120)
        if is_ready:
            try:
                def _run():
                    # 1. 토크나이저 초기화 (llm_handler.py 쪽에 fix_mistral_regex=True 필요)
                    init_tokenizer()

                    # 2. 감정 분석기 워밍업
                    try:
                        analyze_emotion("테스트")
                    except Exception:
                        pass

                    # 2-1. 검색분류 라우터 로드 (IntentRouter는 로드 시 자체 워밍업 1회 수행)
                    try:
                        intent_router.get_router()
                    except Exception:
                        pass

                    # 3. LLM 서버 워밍업 (OpenAI 표준 JSON 계약 — llama-server)
                    try:
                        import requests
                        from Core.ai.llm_handler import _llm_auth_headers
                        requests.post(
                            f"http://{server_config.PORTS.LLAMA_HOST}:{server_config.PORTS.LLAMA_PORT}/v1/chat/completions",
                            json={"messages": [{"role": "user", "content": "ping"}], "max_tokens": 1},
                            headers=_llm_auth_headers(),
                            timeout=30
                        )
                    except Exception as e:
                        logger.warning(f"⚠️ LLM Warm-up Error: {e}")

                    # 4. TTS 서버 워밍업
                    if server_config.TTS.TTS_MODE != 0:
                        try:
                            text_to_speech("아", "Neutral")
                        except Exception:
                            pass

                await asyncio.to_thread(_run)
            except Exception as e:
                logger.warning(f"⚠️ Warm-up Failed: {e}")
                pass

        SERVER_IS_READY = True

    asyncio.create_task(do_warmup())
    hb_task = asyncio.create_task(heartbeat_loop())
    audio_cleanup_task = asyncio.create_task(audio_cleanup_loop())
    try:
        yield
    finally:
        hb_task.cancel()
        audio_cleanup_task.cancel()


# ──────────────────────────────────────────────────────────────────────────────
# FastAPI Endpoints
# ──────────────────────────────────────────────────────────────────────────────

app = FastAPI(title="OpenMascotAI WS Server", lifespan=lifespan)
app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_credentials=True, allow_methods=["*"],
                   allow_headers=["*"])


@app.get("/health")
async def health():
    if not SERVER_IS_READY:
        return JSONResponse(status_code=503, content={"status": "warming_up"})

    # 순수 텍스트 대신 JSON 형태로 응답
    return JSONResponse(content={
        "status": "ok",
        "version": __version__,
        "model_name": server_config.LLM.LOCATION_MODEL,
        "character_name": server_config.LLM.LLM_CHARACTER_NAME
    })

@app.get("/hb/state")
async def hb_state():
    if not SERVER_IS_READY: return JSONResponse(status_code=503, content={"ok": False})
    return JSONResponse({"ok": True, "active_count": len(manager.active), "gpus": get_all_vram_info()})


@app.post("/restart")
async def restart(request: Request, bg: BackgroundTasks):
    bg.add_task(restart_auto)
    return JSONResponse({"ok": True})


@app.post("/upload/image")
async def upload_image(file: UploadFile = File(...)):
    try:
        ext = os.path.splitext(file.filename)[1] or ".jpg"
        image_id = f"{uuid.uuid4()}{ext}"
        path = os.path.join(TEMP_IMAGE_PATH, image_id)
        content = await file.read()
        with open(path, "wb") as f:
            f.write(content)
        return {"ok": True, "image_id": image_id}
    except Exception as e:
        raise HTTPException(500, str(e))


@app.get("/asr/status")
async def asr_status():
    """클라 마이크 시작 게이트용 — 설정 켜짐 + 인스턴스 준비 여부."""
    enabled = bool(server_config.ASR.ASR_ENABLED)
    ready = False
    if enabled:
        ready = await asyncio.to_thread(asr_core.is_ready)
    return {"enabled": enabled, "ready": ready}


@app.post("/asr")
async def asr_transcribe(file: UploadFile = File(...)):
    """발화 WAV → 인식 텍스트. 스펙(2026-08-13)의 판정 순서 그대로.

    모든 거부/무음도 HTTP 200 + code 필드다 — 클라가 코드로 분기한다.
    (HTTP 오류는 전송 실패와 판정 거부를 구분 못 하게 만들므로 쓰지 않는다)
    """
    if not server_config.ASR.ASR_ENABLED:
        return {"ok": False, "code": "disabled"}
    if not await asyncio.to_thread(asr_core.is_ready):
        return {"ok": False, "code": "not_ready"}

    wav_bytes = await file.read()
    try:
        content = await asyncio.to_thread(asr_core.transcribe, wav_bytes)
        language, text = asr_core.parse_asr_output(content)
    except Exception as e:
        logger.warning(f"⚠️ ASR 호출 실패: {e}")
        return {"ok": False, "code": "error"}

    if not text:
        return {"ok": True, "code": "silent"}
    if language != "Korean":
        return {"ok": False, "code": "non_korean", "language": language}
    return {"ok": True, "code": "ok", "text": text}


# ──────────────────────────────────────────────────────────────────────────────
# WebSocket Endpoint
# ──────────────────────────────────────────────────────────────────────────────

@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket):
    logger.info("⏳ Waiting for internal services to be ready before accepting WS...")
    is_ready = await wait_for_services(timeout=120)

    if not is_ready:
        logger.warning("⚠️ Connection rejected: Internal services not ready.")
        await websocket.close(code=status.WS_1013_TRY_AGAIN_LATER)
        return

    client_id = websocket.query_params.get("client_id") or f"client-{uuid.uuid4().hex[:8]}"
    await manager.connect(websocket, client_id)

    try:
        while True:
            try:
                data_str = await websocket.receive_text()
            except WebSocketDisconnect:
                break
            except Exception:
                break

            manager.mark_seen(client_id)

            try:
                obj = json.loads(data_str)
            except Exception:
                continue

            op = obj.get("op", "")
            data = obj.get("data", {})

            if op == "client_pong": continue
            if op == "ping":
                await websocket.send_json({"op": "pong", "ts": time.time()})
                continue
            if op == "monitoring":
                await websocket.send_json({"op": "monitoring", "gpus": get_all_vram_info()})
                continue

            if op == "observe":
                await handle_observe(websocket, client_id, data)
                continue

            if op == "notification":
                await handle_notification(websocket, client_id, data)
                continue

            if op == "chat":
                await handle_chat(websocket, data)
                continue

            if op == "feedback":
                await handle_feedback(websocket, data)
                continue

            if op == "log_query":
                await handle_log_query(websocket, data)
                continue

            if op == "log_delete":
                await handle_log_delete(websocket, data)
                continue

            if op == "log_delete_all":
                await handle_log_delete_all(websocket, data)
                continue

    finally:
        manager.disconnect(client_id)
