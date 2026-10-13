# ──────────────────────────────────────────────────────────────────────────────
# Core/server/app.py
# Lucia 메인 FastAPI 서버. uvicorn 진입점: "Core.server.app:app" (cwd=프로젝트 루트)
# 역할: 기동 워밍업·준비 판정(/health — 외부 전송 표시 llm_mode·api_preset·web_tools·tts_enabled 포함, 보고서 F5),
# HTTP 라우트(/hb/state — 대화·합성 진행 표시 turn_active·tts_busy 포함(F18 미리듣기 거절용)·/restart·/upload/image·/asr·
# 화자 등록·외부 트리거 /notify(F23)),
# WebSocket /ws 수락 → Core/server/ws_loop.run_connection에 위임. Core/manager/supervisor가 자식 프로세스로 띄운다.
# 브라우저 경유 요청 방어: 쓰기 요청·/ws 수락은 Origin이 있으면 관리 패널 오리진만(Origin 없는 Unity 클라·글래스 앱은
# 그대로), CORS 허용 헤더는 내지 않는다(보안 부록 S2 1단계, Core/runtime/origin_guard). 업로드 상한은 upload_limits.
# 선택형 접속 토큰(보안 S2 2단계, Core/runtime/access_guard)은 가장 바깥 미들웨어 — 켜져 있으면 다른 기기의 요청은 토큰이
# 맞아야 하고(이 컴퓨터는 면제), 쿼리의 token=은 어떤 로그보다 먼저 지운다.
# EN: Main FastAPI app (uvicorn entry "Core.server.app:app"). Owns startup warm-up and the readiness gate,
#     the HTTP endpoints (health incl. outbound-status fields, ASR + speaker enrollment, image upload, the external
#     trigger /notify) and the /ws endpoint, which hands each accepted socket to ws_loop.run_connection().
#     Launched by Core/manager/supervisor. Browser writes and /ws handshakes carrying a non-panel Origin are
#     refused; Origin-less clients are unaffected. The optional access token gates non-loopback requests.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
import logging
import math
import os
import sys
import threading
import time
import uuid
from contextlib import asynccontextmanager
from typing import List, Optional


# --- FastAPI / WebSocket
from fastapi import (
    BackgroundTasks, FastAPI, File, Form, HTTPException, Request, UploadFile,
    WebSocket, status,
)
from fastapi.responses import JSONResponse

# --- Core 모듈
import Core.runtime.server_config as server_config
from Core.__version__ import __version__
import Core.speech.asr as asr_core
import Core.speech.speaker as speaker_core
from Core.speech import speaker_store
from Core.db.sql import DatabaseManager
from Core.llm.handler import init_tokenizer, check_llm_backend_status, warmup_llm
from Core.llm import usage_ledger
from Core.emotion.analyzer import analyze_emotion
from Core.observe import handler as observe_handler
from Core.speech import tts_client
from Core.speech.tts_client import text_to_speech
from Core.runtime import access_guard, origin_guard
from Core.runtime.runtime_control import restart_auto
from Core.server import prefix_warmup, turn_activity
from Core.server.gpu_report import gpu_report
from Core.runtime.process_utils import probe_host

import Core.speech.audio_store as audio_store
from Core.speech.audio_store import (
    FILE_SERVER_PORT,
    cleanup_audio_files, cleanup_temp_images_dir, audio_cleanup_loop, start_file_server,
)
from Core.server import notify_trigger, upload_limits, ws_loop
from Core.server.connection import manager, heartbeat_loop
from Core.server.ws_loop import run_connection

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

# 준비 게이트 — run_startup_warmup이 코어 워밍업을 마치면 True. /health·/hb/state가 503↔200을 가른다.
SERVER_IS_READY = False
TTS_WARMUP_THREAD: Optional[threading.Thread] = None  # 백그라운드 TTS 워밍업(진단·테스트용 핸들)
PREFIX_WARMUP_THREAD: Optional[threading.Thread] = None  # 백그라운드 프리픽스 워밍업(보고서 P2, 진단·테스트용 핸들)

# 화자 등록에 요구하는 낭독 샘플 수 — 클라 등록 카드의 문장 수와 같아야 한다(다르면 code=count로 거부).
# 업로드 본문 상한(등록은 이 수만큼의 음성 몫)에도 쓰여 여기 둔다.
SPEAKER_ENROLL_COUNT = 5

# 업로드 라우트별 본문 상한(보안 부록 S11) — 파일 상한 + 멀티파트 몫. 파일 한 개 상한은 라우트가 따로 본다.
UPLOAD_BODY_LIMITS = {
    "/upload/image": upload_limits.IMAGE_MAX_BYTES + upload_limits.MULTIPART_SLACK,
    "/asr": upload_limits.AUDIO_MAX_BYTES + upload_limits.MULTIPART_SLACK,
    "/asr/speaker/calibrate": upload_limits.AUDIO_MAX_BYTES + upload_limits.MULTIPART_SLACK,
    "/asr/speaker/enroll": SPEAKER_ENROLL_COUNT * upload_limits.AUDIO_MAX_BYTES + upload_limits.MULTIPART_SLACK,
    "/notify": notify_trigger.NOTIFY_BODY_MAX_BYTES,       # 외부 트리거(보고서 F23) — 2,000자 알림 본문 몫
}


# ──────────────────────────────────────────────────────────────────────────────
# Service Check Helpers
# ──────────────────────────────────────────────────────────────────────────────

async def check_port_open(host: str, port: int) -> bool:
    """TCP 접속이 0.5초 안에 되면 True — 보조 서비스(TTS·파일 서버)가 떠 있는지의 가장 싼 판정."""
    try:
        future = asyncio.open_connection(host, port)
        reader, writer = await asyncio.wait_for(future, timeout=0.5)
        writer.close()
        await writer.wait_closed()
        return True
    except (OSError, asyncio.TimeoutError):
        return False


async def check_llm_ready() -> bool:
    """로컬: llama-server는 모델 로딩 전에 포트부터 열므로 /health 200일 때만 준비. API 모드: 게이트 없음 —
    키가 틀려도 WS는 받고 채팅에서 "API 키를 확인하세요"로 알린다(스펙 2026-09-10 §6)."""
    from Core.llm.providers import registry
    if not registry.active().capabilities.gate_on_health:
        return True
    status = await asyncio.to_thread(check_llm_backend_status)
    return status.get("status") == "ok"


async def wait_for_services(timeout: int = 60) -> bool:
    """LLM 준비(check_llm_ready)·TTS 포트(켜져 있을 때만)·오디오 파일 서버 포트가 모두 열릴 때까지 1초 간격으로
    최대 timeout초 기다린다. 기동 워밍업과 /ws 수락 양쪽이 쓴다."""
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
    """기동 시 DB의 memory_enable을 server_config에 반영한다(나머지 설정은 supervisor가 환경으로 넘긴다). 실패는 무시."""
    try:
        db = DatabaseManager()
        try:
            settings = db.fetch_server_settings()
            if settings:
                server_config.LLM.MEMORY_ENABLE = bool(int(settings.get("memory_enable", 1)))
        finally:
            db.close()
    except Exception:
        pass


def _warmup_core() -> None:
    """준비 판정 전에 끝내야 하는 워밍업 — 토크나이저·감정분석기·LLM. API 모드는 감정분석기와 프로바이더 SDK 적재."""
    from Core.llm.providers import registry
    provider = registry.active()
    caps = provider.capabilities
    # 1. 토크나이저 초기화 (llm_handler.py 쪽에 fix_mistral_regex=True 필요) — 로컬 GGUF 전용
    if caps.local_tokenizer:
        init_tokenizer()

    # 2. 감정 분석기 워밍업
    try:
        analyze_emotion("테스트")
    except Exception:
        pass

    # 3. LLM 워밍업 — 텍스트(채팅 슬롯 0) + 이미지(관찰 슬롯 1). 이미지 첫 요청의
    #    비전 경로 초기화(셰이더 캐시 없을 때 실측 최대 19s)를 여기서 흡수한다. API 모드엔 없다.
    #    실패는 llm_handler가 경고로 삼킨다.
    if caps.warmup:
        warmup_llm()

    # 4. 프로바이더 SDK 미리 적재 — API 모드 Anthropic은 첫 요청에서 SDK를 지연 import해 첫 채팅에 1.3~2.1초가
    #    얹혔다(보고서 A1 #14). 로컬·OpenAI 호환은 할 일이 없다. 실패해도 기동은 계속 — 첫 요청이 다시 시도한다.
    try:
        provider.preload_sdk()
    except Exception as e:
        logger.warning(f"⚠️ LLM SDK 미리 불러오기 실패(첫 요청에서 다시 시도합니다): {e}")


# neutral 뒤에 한 번씩 데울 나머지 감정 참조 음성(보고서 P8) — TTS 서버가 참조 음성을 경로별로 캐시하므로,
# 안 데우면 감정이 처음 바뀌는 문장마다 참조 인코딩이 끼어든다. 키 순서는 server_config.TTS_EMOTION_KEYS가 진본.
_WARMUP_EXTRA_EMOTIONS = tuple(k for k in server_config.TTS_EMOTION_KEYS if k != "neutral")


def _warmup_synth(emotion: str) -> Optional[str]:
    """워밍업 합성 1회 — 실패 사유(성공이면 None). tts_client는 연결·HTTP 실패 때 예외 대신 None을 돌려주고 오류는
    자기가 print로 남기므로, None도 실패로 본다 — 예전엔 TTS 서버가 없어도 '워밍업 완료'가 찍혔다(S2 검토 실측)."""
    try:
        if text_to_speech("아", emotion) is None:
            return "TTS 서버가 음성을 돌려주지 않음"   # loc-ignore — 로그 사유
    except Exception as e:
        return str(e)
    return None


def _warmup_tts() -> None:
    """TTS 첫 합성 비용(WebGPU 셰이더·참조 인코딩, 콜드 실측 5~11s) 흡수.
    준비 판정을 붙잡지 않도록 백그라운드 스레드에서 돈다 — 그 사이 들어온 대화는
    TTS 서버에서 워밍업 뒤에 줄을 설 뿐 워밍업이 없을 때보다 나빠지지 않는다.
    neutral이 끝나면 나머지 감정 참조 음성도 데운다(_warmup_tts_emotions). neutral부터 실패하면(None 포함) 그만둔다."""
    t0 = time.perf_counter()
    err = _warmup_synth("Neutral")
    if err is not None:
        logger.warning(f"⚠️ TTS 워밍업 실패({time.perf_counter() - t0:.1f}s): {err}")
        return
    logger.info(f"TTS 워밍업 완료 ({time.perf_counter() - t0:.1f}s)")
    _warmup_tts_emotions()


def _warmup_tts_emotions() -> None:
    """나머지 감정(happy·sad·angry·surprise) 참조 음성을 한 번씩 합성한다(보고서 P8). 합성 사이마다 채팅 활동
    (turn_activity)을 보고 대화가 대기·진행 중이면 남은 워밍업을 그만둔다 — 합성이 tts_lock을 쥐는 동안 그 대화의
    TTS가 기다리기 때문이다. 실패하면(None 포함, _warmup_synth) 경고 한 줄로 남은 감정까지 그만두고 완료 로그는 없다."""
    t0 = time.perf_counter()
    for i, emotion in enumerate(_WARMUP_EXTRA_EMOTIONS):
        if turn_activity.active():
            logger.info(f"TTS 감정 워밍업 중단 — 대화 우선 (남은 감정: {', '.join(_WARMUP_EXTRA_EMOTIONS[i:])})")
            return
        err = _warmup_synth(emotion)
        if err is not None:
            logger.warning(f"⚠️ TTS 감정 워밍업 실패({emotion}): {err}")
            return
    logger.info(f"TTS 감정 워밍업 완료 ({len(_WARMUP_EXTRA_EMOTIONS)}종, {time.perf_counter() - t0:.1f}s)")


def _start_tts_warmup_thread() -> Optional[threading.Thread]:
    """TTS가 켜져 있으면 _warmup_tts를 데몬 스레드로 띄우고 핸들을 돌려준다. 꺼져 있으면 None."""
    if server_config.TTS.TTS_MODE == 0:
        return None
    t = threading.Thread(target=_warmup_tts, name="tts-warmup", daemon=True)
    t.start()
    return t


def _warmup_prefix() -> None:
    """프리픽스 워밍업 스레드 본체 — 어떤 예외도 스레드 밖으로 내보내지 않는다(경고만)."""
    try:
        prefix_warmup.run()
    except Exception as e:      # noqa: BLE001 — 워밍업 실패가 서버를 흔들면 안 된다
        logger.warning(f"⚠️ 프리픽스 워밍업 실패: {e}")


def _start_prefix_warmup_thread() -> threading.Thread:
    """실제 첫 턴의 프롬프트 앞부분(system·도구 정의·히스토리)을 슬롯 0에 데우는 스레드를 띄운다(보고서 P2).
    로컬 모드가 아니면 prefix_warmup.run이 바로 돌아온다. 사용자 chat이 오면 스스로 그만둔다(turn_activity)."""
    t = threading.Thread(target=_warmup_prefix, name="prefix-warmup", daemon=True)
    t.start()
    return t


async def run_startup_warmup() -> None:
    """기동 워밍업. 코어(토크나이저·감정·LLM)가 끝나면 즉시 준비 완료로 올리고,
    TTS 워밍업과 프리픽스 워밍업(보고서 P2)은 백그라운드로 넘긴다. 코어가 실패하면 둘 다 시도하지 않는다."""
    global SERVER_IS_READY, TTS_WARMUP_THREAD, PREFIX_WARMUP_THREAD
    is_ready = await wait_for_services(timeout=120)
    core_ok = False
    if is_ready:
        try:
            await asyncio.to_thread(_warmup_core)
            core_ok = True
        except Exception as e:
            logger.warning(f"⚠️ Warm-up Failed: {e}")

    SERVER_IS_READY = True
    if core_ok:
        TTS_WARMUP_THREAD = _start_tts_warmup_thread()
        PREFIX_WARMUP_THREAD = _start_prefix_warmup_thread()


@asynccontextmanager
async def lifespan(app: FastAPI):
    """앱 수명 훅. 기동: 설정 반영·지난 세션 임시 파일 정리·파일 서버 스레드·워밍업/하트비트/오디오 정리 태스크·
    (API 모드) 사용량 원장 flush 스레드. 종료: 태스크 cancel과 원장 마지막 flush."""
    init_server_settings()
    cleanup_audio_files(0)  # 지난 세션에서 남은 음성 파일 전체 정리
    cleanup_temp_images_dir(0)  # 지난 세션에서 취소·크래시로 남은 캡처 파일 전체 정리
    file_server_thread = threading.Thread(target=start_file_server, daemon=True)
    file_server_thread.start()

    asyncio.create_task(run_startup_warmup())
    hb_task = asyncio.create_task(heartbeat_loop())
    audio_cleanup_task = asyncio.create_task(audio_cleanup_loop())
    # 사용량 원장 주기 flush(스펙 3차 §2-1) — API 모드일 때만 기록이 생기므로 그때만 스레드를 띄운다.
    if server_config.is_api_mode():
        usage_ledger.start_background_flush()
    try:
        yield
    finally:
        hb_task.cancel()
        audio_cleanup_task.cancel()
        usage_ledger.stop_background_flush()      # 마지막 flush 포함 — 남은 누적을 잃지 않는다


# ──────────────────────────────────────────────────────────────────────────────
# FastAPI Endpoints
# ──────────────────────────────────────────────────────────────────────────────

app = FastAPI(title="OpenMascotAI WS Server", lifespan=lifespan)
app.add_middleware(upload_limits.BodyLimitMiddleware, limits=UPLOAD_BODY_LIMITS)
# 마지막에 단 미들웨어가 가장 바깥이다 — 교차 출처 요청은 본문을 받기 전에 거절한다.
# 관리 패널 웹 UI는 이 서버를 직접 부르지 않지만, 쓰게 되더라도 패널 오리진(3990~4009)만 통과한다.
app.add_middleware(origin_guard.OriginGuardMiddleware, logger=logger, ports=origin_guard.PANEL_PORTS)
# 선택형 접속 토큰(보안 S2 2단계)은 그보다도 바깥 — 쿼리의 token=을 어떤 층의 로그보다 먼저 지우고, 켜져 있으면 다른 기기의
# 요청을 Origin 판정 전에 거른다. Origin 가드를 대신하지 않는다(둘 다 통과해야 한다). 루프백은 면제.
app.add_middleware(access_guard.AccessTokenMiddleware)


def _outbound_status() -> dict:
    """외부 전송 표시(보고서 F5) — 클라 서버 탭 상태 줄과 '외부 전송' 표시가 읽는다(추가 필드라 구 클라는 무시한다).
    llm_mode: local|api, api_preset: API 모드일 때만 프리셋 이름(로컬이면 ""), web_tools: 일반 채팅 웹 검색 사용
    (자비스 모드는 이 값과 무관하게 웹 검색을 쓴다), tts_enabled: 서버 TTS 켜짐(클라 mascot_status M13이 3상태로 읽는다)."""
    api = server_config.is_api_mode()
    return {
        "llm_mode": "api" if api else "local",
        "api_preset": server_config.API.PRESET if api else "",
        "web_tools": bool(server_config.LLM.CHAT_WEB_TOOLS),
        "tts_enabled": server_config.TTS.TTS_MODE != 0,
    }


@app.get("/health")
async def health():
    """준비 판정 — 워밍업 전 503 warming_up, 이후 200 + 버전·모델·캐릭터 이름 + 외부 전송 표시(_outbound_status).
    supervisor와 클라가 폴링한다."""
    if not SERVER_IS_READY:
        return JSONResponse(status_code=503, content={"status": "warming_up"})

    # 순수 텍스트 대신 JSON 형태로 응답
    return JSONResponse(content={
        "status": "ok",
        "version": __version__,
        "model_name": server_config.LLM.LOCATION_MODEL,
        "character_name": server_config.LLM.LLM_CHARACTER_NAME,
        **_outbound_status(),
    })

@app.get("/hb/state")
async def hb_state(gpu: int = 0):
    """기본 응답: ok/active_count/clients/observe_guard/turn_active/tts_busy. ?gpu=1일 때만 gpus·auto_roles를 스레드에서 계산해 추가한다.
    turn_active(채팅 턴이 큐에 있거나 처리 중)·tts_busy(지금 합성 중)는 관리 패널의 참조 음성 미리듣기(보고서 F18)가 대화와
    겹치지 않게 409로 거절할 때 읽는다(추가 필드)."""
    if not SERVER_IS_READY: return JSONResponse(status_code=503, content={"ok": False})
    # observe_guard: 관리 서버 /api/usage가 그대로 전달하는 관찰 비용 가드 상태(스펙 3차 §2-2·§3).
    # 로컬 모드는 가드가 놀고 UI도 카드를 숨기므로 null — 원장(DB)도 건드리지 않는다.
    # snapshot()은 캐시 미스 때 원장 sqlite를 연다(타임아웃 5초) — 이벤트 루프를 막지 않게 스레드에서(보고서 A1 #14).
    guard = (await asyncio.to_thread(observe_handler.API_GUARD.snapshot)) if server_config.is_api_mode() else None
    # clients: 접속별 기기 정보(이름·종류·접속 IP·접속 시간, 스펙 2026-10-13 §6) — 관리 서버 /api/server/runtime이 client_list로 전달.
    body = {"ok": True, "active_count": len(manager.active), "clients": manager.snapshot(), "observe_guard": guard,
            "turn_active": turn_activity.active(), "tts_busy": tts_client.tts_lock.locked()}
    # gpu_report는 아무도 상시 폴링하는 /hb/state(1Hz)에서 읽지 않는다(GPU 카드는 monitoring op을
    # 따로 쓴다) — 요청 시(?gpu=1)에만, 이벤트 루프를 막지 않도록 스레드에서 계산한다.
    if gpu == 1:
        body.update(await asyncio.to_thread(gpu_report))
    return JSONResponse(body)


@app.post("/restart")
async def restart(request: Request, bg: BackgroundTasks):
    """응답을 먼저 돌려준 뒤 백그라운드에서 restart_auto를 실행한다 — 관리 패널 감독자 아래면 RESTART_EXIT_CODE로
    끝나 감독자가 전체를 다시 띄우고, 단독 실행이면 같은 명령줄로 자신을 다시 띄운다(runtime_control)."""
    bg.add_task(restart_auto)
    return JSONResponse({"ok": True})


@app.post("/notify")
async def notify(request: Request):
    """외부 트리거(보고서 F23) — 본문 {"text", "app"?}을 연결된 클라이언트마다 알림 발화(op notify, source="notify")로
    연결별 큐에 넣는다(진행 중인 턴 뒤에, 사용자 chat이 오면 시작 전에 양보). 규칙은 notify_trigger.
    부르는 쪽: 이 컴퓨터만, 접속 토큰이 켜져 있으면 다른 기기도(토큰은 바깥 미들웨어가 확인). 응답:
    202 {ok:true, queued:연결 수} / 400 bad_request·empty_text·text_too_long / 403 loopback_only / 409 no_client(연결 없음)
    / 429 rate_limited(Retry-After) / 413(본문 바이트 상한, 미들웨어). 알림 본문은 로그에 남기지 않는다(길이만)."""
    client = request.client.host if request.client else None
    if not notify_trigger.caller_allowed(client):
        return JSONResponse(status_code=403, content={"ok": False, "error": "loopback_only"})
    wait = notify_trigger.rate.admit()
    if wait > 0:
        return JSONResponse(status_code=429, content={"ok": False, "error": "rate_limited"},
                            headers={"Retry-After": str(max(1, math.ceil(wait)))})
    try:
        body = await request.json()
    except Exception:       # 깨진 JSON·빈 본문
        body = None
    data, error = notify_trigger.parse_body(body)
    if error:
        return JSONResponse(status_code=400, content={"ok": False, "error": error})
    queued = ws_loop.enqueue_server_op("notify", data)
    if queued == 0:
        return JSONResponse(status_code=409, content={"ok": False, "error": "no_client"})
    logger.info(f"🔔 외부 트리거 — 연결 {queued}개에 알림 발화를 넣었습니다 (앱 {data['app_name']}, {len(data['content'])}자)")
    return JSONResponse(status_code=202, content={"ok": True, "queued": queued})


@app.post("/upload/image")
async def upload_image(file: UploadFile = File(...)):
    """클라 캡처/첨부 이미지를 TEMP_IMAGE_PATH에 uuid 이름으로 저장하고 image_id를 돌려준다.
    chat/observe op이 image_ids로 참조하며, 사용 후 핸들러가 cleanup_temp_images로 지운다.
    확장자는 허용 목록(.jpg .jpeg .png .webp, 없으면 .jpg)만 — 그 밖은 415. 20MB를 넘으면 413(쓰던 파일은 지운다)."""
    ext = upload_limits.image_extension(file.filename)
    if ext is None:
        raise HTTPException(415, "unsupported image type")
    image_id = f"{uuid.uuid4()}{ext}"
    path = os.path.join(audio_store.TEMP_IMAGE_PATH, image_id)
    try:
        await upload_limits.save_capped(file, path, upload_limits.IMAGE_MAX_BYTES)
    except upload_limits.BodyTooLarge:
        raise HTTPException(413, "image too large")
    except Exception as e:
        raise HTTPException(500, str(e))
    return {"ok": True, "image_id": image_id}


async def _read_audio_upload(upload: UploadFile) -> bytes:
    """음성 업로드 한 개를 상한(upload_limits.AUDIO_MAX_BYTES)까지 읽는다 — 넘으면 413."""
    try:
        return await upload_limits.read_capped(upload, upload_limits.AUDIO_MAX_BYTES)
    except upload_limits.BodyTooLarge:
        raise HTTPException(413, "audio file too large")


@app.get("/asr/status")
async def asr_status():
    """클라 마이크 시작 게이트용 — 설정 켜짐 + 인스턴스 준비 여부 + 화자 등록 상태."""
    enabled = bool(server_config.ASR.ASR_ENABLED)
    ready = False
    if enabled:
        ready = await asyncio.to_thread(asr_core.is_ready)
    out = {"enabled": enabled, "ready": ready}
    out.update(await asyncio.to_thread(speaker_store.status))
    return out


async def _speaker_judge(wav_bytes: bytes, threshold: float):
    """등록 화자 판정. (거부 코드 또는 None, 유사도 또는 None).

    등록이 없거나 stale이면 판정하지 않는다(None, None). 포맷·모델 실패는 닫힘 실패다 —
    조용히 통과시키면 '내 목소리만' 보장이 깨진다(스펙 §5).
    """
    # 클라 초기화 실수(0.0)·NaN·음수로 게이트가 조용히 열리지 않게 서버가 범위를 강제한다(닫힘 실패 원칙).
    if not math.isfinite(threshold):
        threshold = speaker_core.THRESHOLD_DEFAULT
    threshold = min(max(threshold, speaker_core.THRESHOLD_MIN), speaker_core.THRESHOLD_MAX)

    profile = await asyncio.to_thread(speaker_store.active_profile)
    if profile is None:
        return None, None
    try:
        # VAD 프리롤·후행 무음을 먼저 잘라낸다 — 1초 발화에서는 그 무음이 절반이라
        # 임베딩이 목소리보다 방 소리를 담아 유사도가 무너진다(2026-09-02 실측).
        samples = speaker_core.trim_silence(speaker_core.decode_wav(wav_bytes))
        emb = await asyncio.to_thread(speaker_core.embed, samples)
    except speaker_core.SpeakerFormatError as e:
        logger.warning(f"⚠️ 화자 판정 포맷 거부: {e}")
        return "bad_format", None
    except speaker_core.SpeakerModelError as e:
        logger.warning(f"⚠️ 화자 모델 오류: {e}")
        return "speaker_error", None
    try:
        sim = speaker_core.score_against(emb, speaker_core.profile_refs(profile))
    except (ValueError, TypeError) as e:
        # 등록 당시와 다른 차원(모델 교체 등)의 임베딩 비교 — 500으로 새게 두면 안 된다.
        logger.warning(f"⚠️ 화자 비교 차원 불일치: {e}")
        return "speaker_error", None
    dur = speaker_core.duration_seconds(samples)      # 배터리 실측 근거 — 길이 의존성을 로그로 본다
    if sim < threshold:
        logger.info(f"화자 거부 sim={sim:.2f} thr={threshold:.2f} len={dur:.1f}s")
        return "not_owner", sim
    logger.info(f"화자 통과 sim={sim:.2f} thr={threshold:.2f} len={dur:.1f}s")
    return None, sim


@app.post("/asr")
async def asr_transcribe(file: UploadFile = File(...),
                         speaker_threshold: Optional[float] = Form(None)):
    """발화 WAV → 인식 텍스트. 판정 순서: disabled → not_ready → [화자] → 전사.

    모든 거부/무음도 HTTP 200 + code 필드다 — 클라가 코드로 분기한다. .wav가 아닌 이름은 bad_format.
    (HTTP 오류는 전송 실패와 판정 거부를 구분 못 하게 만들므로 쓰지 않는다 — 예외는 음성 상한을 넘은 본문의 413)
    speaker_threshold(폼)가 오고 등록이 있으면 전사 전에 화자 판정을 하고,
    판정한 경우 응답 코드와 무관하게 similarity를 싣는다(스펙 §3-5).
    """
    if not server_config.ASR.ASR_ENABLED:
        return {"ok": False, "code": "disabled"}
    if not await asyncio.to_thread(asr_core.is_ready):
        return {"ok": False, "code": "not_ready"}
    if not upload_limits.is_wav_name(file.filename):
        return {"ok": False, "code": "bad_format"}

    wav_bytes = await _read_audio_upload(file)
    extra = {}
    if speaker_threshold is not None:
        code, sim = await _speaker_judge(wav_bytes, float(speaker_threshold))
        if sim is not None:
            extra["similarity"] = round(sim, 4)
        if code is not None:
            return {"ok": False, "code": code, **extra}

    try:
        content = await asyncio.to_thread(asr_core.transcribe, wav_bytes)
        language, text = asr_core.parse_asr_output(content)
    except Exception as e:
        logger.warning(f"⚠️ ASR 호출 실패: {e}")
        return {"ok": False, "code": "error", **extra}

    if not text:
        return {"ok": True, "code": "silent", **extra}
    if language != "Korean":
        return {"ok": False, "code": "non_korean", "language": language, **extra}
    return {"ok": True, "code": "ok", "text": text, **extra}


# ──────────────────────────────────────────────────────────────────────────────
# 화자 등록·보정·삭제 (스펙 §3-5) — 클라 음성 탭 카드가 호출한다. 샘플 수는 위 SPEAKER_ENROLL_COUNT.
# ──────────────────────────────────────────────────────────────────────────────


async def _decode_sample(data: bytes, index: int):
    """등록/보정 샘플 공통 검사. (samples, None) 또는 (None, 거부 응답)."""
    try:
        samples = speaker_core.decode_wav(data)
    except speaker_core.SpeakerFormatError as e:
        logger.warning(f"⚠️ 화자 샘플 포맷 거부[{index}]: {e}")
        return None, {"ok": False, "code": "bad_format", "index": index}
    if speaker_core.duration_seconds(samples) < speaker_core.MIN_SAMPLE_SECONDS:
        return None, {"ok": False, "code": "too_short", "index": index}
    return samples, None


@app.post("/asr/speaker/enroll")
async def speaker_enroll(files: List[UploadFile] = File(default=[])):
    """WAV 5개 → 임베딩 5개·평균 저장. 실패 코드: count / bad_format(+index, .wav가 아닌 이름 포함) / too_short(+index)
    / inconsistent(+index) / speaker_error / error. 파일 하나라도 음성 상한을 넘으면 413."""
    if len(files) != SPEAKER_ENROLL_COUNT:
        return {"ok": False, "code": "count", "expected": SPEAKER_ENROLL_COUNT, "received": len(files)}
    # 업로드 모양(이름 .wav·파일당 상한)을 먼저 전부 본다 — 하나라도 어긋나면 디코딩·임베딩 전에 끝낸다.
    datas = []
    for i, f in enumerate(files):
        if not upload_limits.is_wav_name(f.filename):
            return {"ok": False, "code": "bad_format", "index": i}
        datas.append(await _read_audio_upload(f))
    embs, waves, window_embs = [], [], []
    probe_embs = []   # 1초 탐침 창 — 추천 임계값 근거(짧은 발화 흉내)
    for i, data in enumerate(datas):
        samples, rejected = await _decode_sample(data, i)
        if rejected:
            return rejected
        samples = speaker_core.trim_silence(samples)   # 길이 검사는 원본 기준, 임베딩은 발화 구간만
        waves.append(samples)
        try:
            embs.append(await asyncio.to_thread(speaker_core.embed, samples))
            window_embs.append(await asyncio.to_thread(speaker_core.window_embeddings, samples))
            probe_embs.append(await asyncio.to_thread(
                speaker_core.window_embeddings, samples,
                None, speaker_core.PROBE_WINDOW_SECONDS, speaker_core.PROBE_HOP_SECONDS))
        except speaker_core.SpeakerModelError as e:
            logger.warning(f"⚠️ 화자 등록 모델 오류: {e}")
            return {"ok": False, "code": "speaker_error"}
    bad = speaker_core.check_consistency(embs)
    if bad is not None:
        return {"ok": False, "code": "inconsistent", "index": bad}
    # 참조 = 낭독 전체 임베딩 + 2초 창 임베딩. 실사용 발화는 1~2초라 낭독 평균 하나와만 비교하면
    # 같은 사람도 0.5대로 떨어진다 — 비슷한 길이의 창과 맞대야 통과한다(2026-09-02 실측).
    refs = embs + [w for wins in window_embs for w in wins]
    profile = speaker_core.build_profile(embs, server_config.SPEAKER.MODEL_FILE, ref_embs=refs)
    if not await asyncio.to_thread(speaker_store.save, profile):
        return {"ok": False, "code": "error"}
    # 추천 임계값도 판정과 같은 채점으로 뽑되, 자기 샘플의 창은 참조에서 뺀다(자기 참조 = 1.0 부풀림).
    suggested = speaker_core.suggest_threshold(
        speaker_core.windowed_loo_scores(waves, embs, window_embs, sample_probe_embs=probe_embs))
    logger.info(f"화자 등록 완료 — 샘플 {len(embs)}개, 참조 {len(refs)}개, "
                f"자기유사도 {profile['self_similarity']}, 추천 임계값 {suggested}")
    return {"ok": True, "code": "ok", "sample_count": len(embs),
            "self_similarity": profile["self_similarity"], "suggested_threshold": suggested}


@app.post("/asr/speaker/calibrate")
async def speaker_calibrate(file: UploadFile = File(...)):
    """현재 환경에서 읽은 한 문장으로 추천 임계값. similarity = 창별 유사도 평균, 추천 = 최솟값 - 여유."""
    profile = await asyncio.to_thread(speaker_store.active_profile)
    if profile is None:
        return {"ok": False, "code": "not_enrolled"}
    if not upload_limits.is_wav_name(file.filename):
        return {"ok": False, "code": "bad_format"}
    samples, rejected = await _decode_sample(await _read_audio_upload(file), 0)
    if rejected:
        rejected.pop("index", None)
        return rejected
    samples = speaker_core.trim_silence(samples)
    try:
        # 보정도 1초 탐침 창으로 — 실제 짧은 발화와 같은 단위로 통과선을 잰다
        win_embs = await asyncio.to_thread(
            speaker_core.window_embeddings, samples,
            None, speaker_core.PROBE_WINDOW_SECONDS, speaker_core.PROBE_HOP_SECONDS)
        refs = speaker_core.profile_refs(profile)
        sims = [speaker_core.score_against(e, refs) for e in win_embs]
    except speaker_core.SpeakerModelError as e:
        logger.warning(f"⚠️ 화자 보정 모델 오류: {e}")
        return {"ok": False, "code": "speaker_error"}
    except (ValueError, TypeError) as e:
        logger.warning(f"⚠️ 화자 보정 차원 불일치: {e}")
        return {"ok": False, "code": "speaker_error"}
    suggested = speaker_core.suggest_threshold(sims)
    logger.info(f"화자 보정 — 창 {len(sims)}개 min={min(sims):.2f} mean={sum(sims)/len(sims):.2f} 추천 {suggested}")
    return {"ok": True, "code": "ok", "similarity": round(sum(sims) / len(sims), 4),
            "suggested_threshold": suggested}


@app.delete("/asr/speaker")
async def speaker_delete():
    """화자 등록을 지운다 — 이후 /asr는 화자 판정 없이 모든 목소리를 전사한다."""
    ok = await asyncio.to_thread(speaker_store.clear)
    if not ok:
        return {"ok": False, "code": "error"}
    logger.info("화자 등록 삭제 — 모든 목소리에 반응")
    return {"ok": True}


# ──────────────────────────────────────────────────────────────────────────────
# WebSocket Endpoint
# ──────────────────────────────────────────────────────────────────────────────

@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket):
    """클라 WS 진입점. 보조 서비스가 준비될 때까지(최대 120s) 기다렸다가 accept — 안 되면 1013으로 거절.
    client_id는 쿼리스트링(재접속에도 같은 값), 없으면 임의 생성. name·kind(기기 이름·종류)도 쿼리에서 꺼내 등록부에 넘긴다 — 정리는
    connection.clean_name·resolve_kind(스펙 2026-10-13 §5-4). name은 accept 전에 scope 쿼리에서 지운다(uvicorn 접근 로그에 남지
    않게 — 토큰과 같은 처리). 이후 수명은 ws_loop.run_connection이 맡는다.
    교차 출처 핸드셰이크는 여기까지 오기 전에 OriginGuardMiddleware가 1008로 닫는다(대기 없이)."""
    logger.info("⏳ Waiting for internal services to be ready before accepting WS...")
    is_ready = await wait_for_services(timeout=120)

    if not is_ready:
        logger.warning("⚠️ Connection rejected: Internal services not ready.")
        await websocket.close(code=status.WS_1013_TRY_AGAIN_LATER)
        return

    client_id = websocket.query_params.get("client_id") or f"client-{uuid.uuid4().hex[:8]}"
    name = websocket.query_params.get("name") or ""
    kind = websocket.query_params.get("kind") or ""
    # 기기 이름은 uvicorn 접근 로그('"WebSocket /ws?…" [accepted]'가 scope 쿼리를 그대로 찍는다)에 남지 않게 accept 전에 지운다 —
    # 접속 토큰과 같은 처리. System 로그 끝 300줄이 진단 묶음에 들어가므로 이름을 로그에 남기지 않는다(스펙 2026-10-13 §3·§5-4).
    _, rest = access_guard.strip_query_key(websocket.scope.get("query_string") or b"", "name")
    websocket.scope["query_string"] = rest
    await manager.connect(websocket, client_id, name=name, kind=kind)
    await run_connection(websocket, client_id)
