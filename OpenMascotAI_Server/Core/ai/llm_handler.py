# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/llm_handler.py
# LLM 호출 게이트웨이 — 프로바이더(로컬 llama-server/OpenAI 호환 API) 경유. 토크나이저·토큰 예산·이미지 첨부·KV 슬롯 고정·사실 기억 추출 호출. 프롬프트 조립은 llm_prompts.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import time
import base64
import json
import threading
import socket
import requests
import re
import contextlib
from typing import List, Optional
from enum import IntEnum

from Core.ai.llm_prompts import (
    OBSERVE_JSON_SCHEMA,
    SPEAK_GRAMMAR,
    LOOKUP_JSON_SCHEMA,
    _build_chat_messages,
    _build_notification_messages,
    _build_observe_messages,
    _build_observe_speak_messages,
    _build_observe_lookup_messages,
)
import Core.runtime.server_config as server_config
import Core.ai.memory as memory

LLAMA_SERVER_URL = os.environ.get("LLAMA_SERVER_URL", "http://127.0.0.1:3982")
LLAMA_SERVER_MODEL = os.environ.get("LLAMA_SERVER_MODEL", "lucia_gemma-4_31b_8_0")

# 일반 응답/기억 추출 요청 공통 stop 토큰. 모델 스페셜 토큰이 그대로 새어나오는 것을 막는다.
LLM_STOP_TOKENS = ["<end_of_turn>", "<eos>", "<|endoftext|>", "user:", "<turn|>", "<|turn>", "<|/think|>", "<|tool_response>"]

# 자비스(tools 포함) 턴 전용 stop — "user:"는 도구 인자(파일 내용 등)에 흔히 등장해 생성을 끊을 수
# 있으므로 제외한다. 나머지(모델 스페셜 토큰)는 유지. 스펙 §10 충돌 #4.
JARVIS_STOP_TOKENS = [t for t in LLM_STOP_TOKENS if t != "user:"]

# 자비스 턴은 기본적으로 페르소나 LoRA를 요청 단위로 내린다(scale 0). 실측(스펙 부록 A):
# LoRA 8.0을 얹은 채로는 도구 의도 20발화 중 **0건**만 호출하고 "실행했어요"라고 거짓
# 보고까지 했는데, 같은 프롬프트·같은 페르소나에서 LoRA만 빼면 20/20 정확히 호출한다.
# llama-server는 요청 payload의 "lora": [{"id": n, "scale": 0.0}]로 어댑터별 스케일을
# 그 요청에만 덮어쓸 수 있어(b10509 실측 확인), 서버를 순정모드로 재기동하지 않고도
# 자비스 턴에서만 페르소나를 내릴 수 있다. 일반 채팅·기억 추출 요청은 손대지 않으므로
# 페르소나는 그대로 유지된다.
# 켜고 끄는 것은 클라 자비스 설정 `use_lora`(기본 False = LoRA 해제)다 — 도구 호출을 섞어
# 재학습한 LoRA가 오면 True로 올려 페르소나를 유지한 채 도구를 쓸 수 있다.
# 관찰(OBSERVE) 호출도 같은 메커니즘으로 페르소나 LoRA를 요청 단위로 끈다 — 단, 자비스 턴과
# 달리 use_lora 설정과 무관하게 항상 끈다(_execute_llm_request의 lora_off=True 인자, 스펙
# 2026-09-08 부록 A: LoRA 8이 저해상도 화면에서 없는 내용을 창작해낸다).

# GET /lora-adapters 결과 캐시(프로세스 수명). llama-server는 supervisor가 메인 서버와
# 함께 기동/재기동하므로 프로세스 수명 캐시로 충분하다 — 테스트용 리셋은 아래 함수.
_lora_off_override = None

# llama-server KV 슬롯 고정 (요청 payload의 id_slot). 슬롯을 지정하지 않으면 서버가
# "앞부분이 가장 비슷한 슬롯"을 고르는데, 관찰 프롬프트는 채팅과 페르소나를 공유해
# 채팅 슬롯을 재사용하며 히스토리 KV를 덮어썼다 (실측 2026-08-21: 채팅 +2.3~3.0s,
# 관찰 +2.2~2.7s). 채팅은 슬롯 0 단독, 나머지는 슬롯 1 공유 — 슬롯별 독립 KV
# (--no-kv-unified, server_args)라야 보존된다. 상한은 server_args.LLM_N_SLOTS(-np).
SLOT_CHAT = 0      # 채팅 단독 — 프롬프트가 가장 길어 캐시 가치 최대
SLOT_OBSERVE = 1   # 화면 관찰(이미지 포함)
SLOT_MEMORY = 1    # 사실 기억 추출(백그라운드, 턴당 1회) — 관찰과 공유
SLOT_MISC = 1      # 알림(드물고 짧음) — 관찰과 공유

model_lock = threading.Lock()


class InputTypeValue(IntEnum):
    CHAT = 0
    OBSERVE = 4
    NOTIFICATION = 5  # 🔔 알림 반응 모드 (웹 검색/RAG 강제 스킵용) 추가!
    OBSERVE_SPEAK = 6  # 관찰 발화 — 새 구간이 열렸을 때 페르소나로 한마디(스펙 2026-09-08 §6)
    OBSERVE_LOOKUP = 7  # 관찰 lookup 요약(스펙 2026-09-08 observe-lookup §3-2)


GLOBAL_TOKENIZER = None


def _auto_tokenizer_cls():
    """transformers.AutoTokenizer를 지연 import한다.

    transformers는 requirements.txt에 없다(2026-09-11 정리) — torch 없는 본 구성에서는
    GGUF 내장 토크나이저 로드가 항상 실패해 GLOBAL_TOKENIZER가 None(휴리스틱 폴백)으로
    남았으므로, 대형 의존성만 끌고 오는 셈이었다. 개발 환경에 별도로 설치돼 있으면
    (devtools/dataset·tests/manual_context_budget_check.py 용) 예전처럼 시도한다.
    """
    from transformers import AutoTokenizer
    return AutoTokenizer


def init_tokenizer():
    global GLOBAL_TOKENIZER
    if GLOBAL_TOKENIZER is None:
        try:
            AutoTokenizer = _auto_tokenizer_cls()
        except ImportError:
            print("ℹ️ transformers 미설치 — 토크나이저 없이 휴리스틱 토큰 추정으로 동작합니다.")
            return
        try:
            # llama.cpp(llama-server) 백엔드에서는 LOCATION_MODEL이 (구 exllama 시절의 HF 모델
            # 디렉토리가 아니라) 단일 .gguf 파일명이므로, 폴더 경로와 gguf_file(파일명)을
            # 분리해서 넘겨야 transformers가 GGUF에 내장된 토크나이저를 찾아낼 수 있다.
            # 단, transformers의 GGUF 변환기가 지원하지 않는 아키텍처(예: gemma4)이거나
            # torch 미설치 환경(GGUF 메타 로딩이 torch를 요구)에서는 로드가 실패하며,
            # 이 경우 GLOBAL_TOKENIZER는 None으로 남고 _execute_llm_request의
            # "토크나이저 미탐지 폴백" 분기가 이를 처리한다 (현 운영 모델도 이 경로).
            model_dir = server_config.LLM.LOCATION
            model_file = server_config.LLM.LOCATION_MODEL
            GLOBAL_TOKENIZER = AutoTokenizer.from_pretrained(model_dir, gguf_file=model_file, fix_mistral_regex=True)
            print(f"✅ Tokenizer 로드 완료: {os.path.join(model_dir, model_file)}")
        except Exception as e:
            print(f"⚠️ Tokenizer 로드 실패: {e}")


def _llm_auth_headers() -> dict:
    """서버가 --api-key로 기동된 경우(server_control이 기동마다 랜덤 생성해
    LLAMA_API_KEY 환경변수로 전달) Authorization 헤더를 구성한다."""
    api_key = os.environ.get("LLAMA_API_KEY", "")
    return {"Authorization": f"Bearer {api_key}"} if api_key else {}


def _provider():
    """활성 프로바이더(로컬 llama-server 또는 OpenAI 호환 API). 지연 import — providers는 이 모듈을
    톱레벨에서 import하지 않고, 이 모듈도 providers를 톱레벨에서 부르지 않는다(순환 방지)."""
    from Core.ai.providers import registry
    return registry.active()


def _chat_url() -> str:
    return _provider().chat_url()


def _request_headers() -> dict:
    return _provider().headers()


def _execution_lock():
    """로컬은 단일 GPU라 전 호출을 model_lock으로 직렬화한다. API 모드는 동시 호출이 가능하므로 잠그지 않는다."""
    return model_lock if _provider().capabilities.serialize else contextlib.nullcontext()


def _log_usage(obj: dict, purpose: str = "chat") -> None:
    """응답의 usage(있을 때만)를 한 줄 남기고, API 모드면 사용량 원장(usage_ledger)에 누적한다(3차 스펙 §2-1).
    호출자는 API 모드(count_tokens 미지원)에서만 부른다 — 로컬 llama-server는 매 응답에 usage를 실어
    보내므로 그대로 찍으면 호출마다 로그가 난다. purpose는 호출 문맥(chat/jarvis/observe/…)."""
    u = obj.get("usage") if isinstance(obj, dict) else None
    if isinstance(u, dict) and (u.get("prompt_tokens") is not None or u.get("completion_tokens") is not None):
        cache = u.get("cache_read_input_tokens")      # Anthropic 프롬프트 캐시 히트(스펙 2차 §4 실측 항목)
        print(f"📈 [usage] prompt={u.get('prompt_tokens')} completion={u.get('completion_tokens')}"
              + (f" cache={cache}" if cache else ""))
        p = _provider()
        if not p.capabilities.count_tokens:                 # API 모드만 원장에 기록(스펙 3차 §2-1)
            try:
                from Core.ai import usage_ledger
                usage_ledger.record(server_config.API.PRESET, p.model_name(), purpose,
                                    u.get("prompt_tokens"), u.get("completion_tokens"), cache)
            except Exception as e:      # noqa: BLE001 — 집계 실패가 응답을 막으면 안 된다
                print(f"⚠️ 사용량 기록 실패: {e}")


_RETRY_DELAYS = (1.0, 3.0)
_PROVIDER_RETRY_MAX = 3          # 프로바이더가 페이로드를 고쳐 주는 재시도 상한(요청당)       # 429·5xx·연결 오류 재시도 간격(API 모드만)


def _close_response(resp) -> None:
    """오류 응답을 즉시 정리한다 — 본문을 읽어 캐시(연결을 풀에 반환, e.response.text 판독 가능)한 뒤 close.
    테스트 fake처럼 content/close가 없는 객체도 허용한다."""
    try:
        resp.content
    except Exception:
        pass
    close = getattr(resp, "close", None)
    if callable(close):
        try:
            close()
        except Exception:
            pass


def _backoff(delay: float, cancel) -> bool:
    """재시도 전 대기. cancel(threading.Event 호환)이 있으면 wait로 기다려 취소 즉시 깨어난다.
    반환값 True면 취소됐으므로 재시도하지 않는다."""
    wait = getattr(cancel, "wait", None) if cancel is not None else None
    if callable(wait):
        wait(delay)
    else:
        time.sleep(delay)
    return cancel is not None and cancel.is_set()


_API_TIMEOUT = (10, 60)          # API 모드: 연결 10s·읽기 60s(스트리밍은 델타 간 60s) — 스펙 §5


def _post_checked(payload: dict, stream: bool, cancel=None):
    """POST /chat/completions — 프로바이더가 http_retry면 429/5xx/연결 오류를 최대 2회 재시도하고,
    401/403은 재시도 없이 LLMUnauthorized. 오류 응답은 예외를 던지기 전에 닫는다(재시도 중 스트리밍
    소켓이 살아 있지 않도록). cancel이 있으면 백오프 대기 중 취소를 인지해 재시도를 접는다.
    프로바이더가 requires_key()인데 Authorization 헤더가 없으면(API 키 미설정) HTTP 없이 LLMUnauthorized.
    타임아웃은 API 모드(http_retry) _API_TIMEOUT, 로컬은 LLM.TIMEOUT.
    반환값은 raise_for_status를 통과한 Response."""
    from Core.ai.providers.base import LLMUnauthorized
    p = _provider()                      # 한 호출 안에서는 같은 프로바이더만 쓴다(설정 변경 경합 방지)
    headers = p.headers()
    if p.requires_key() and not headers.get("Authorization"):
        raise LLMUnauthorized("API 키 미설정 — LLM 탭에서 입력하세요")
    api_mode = p.capabilities.http_retry
    timeout = _API_TIMEOUT if api_mode else getattr(server_config.LLM, "TIMEOUT", 120)
    attempts = len(_RETRY_DELAYS) + 1 if api_mode else 1
    # _purpose는 내부 표식(own_transport 전환 뒤 complete/stream이 꺼내 쓴다) — 와이어에는 싣지 않는다
    body = {k: v for k, v in payload.items() if k != "_purpose"}
    kwargs = {"json": body, "headers": headers, "timeout": timeout}
    if stream:
        kwargs["stream"] = True
    url = p.chat_url()
    for i in range(attempts):
        try:
            resp = requests.post(url, **kwargs)
        except (requests.ConnectionError, requests.Timeout):
            if i + 1 < attempts and not _backoff(_RETRY_DELAYS[i], cancel):
                continue
            raise
        code = getattr(resp, "status_code", 200)
        if code in (401, 403):
            _close_response(resp)
            if api_mode:
                raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
            raise LLMUnauthorized(f"llama-server가 내부 API 키를 거부했습니다(HTTP {code}) — 서버를 재시작하세요")
        if (code == 429 or code >= 500) and i + 1 < attempts:
            _close_response(resp)
            print(f"⚠️ LLM HTTP {code} — {_RETRY_DELAYS[i]}s 뒤 재시도 ({i + 1}/{attempts - 1})")
            if _backoff(_RETRY_DELAYS[i], cancel):
                resp.raise_for_status()          # 취소됨 — 마지막 오류를 그대로 올린다
                raise RuntimeError(f"LLM HTTP {code} — 취소로 재시도 중단")
            continue
        try:
            resp.raise_for_status()
        except requests.HTTPError:
            _close_response(resp)            # 오류 본문을 읽어 캐시 + 연결 반환 — 재시도 요청과 소켓이 겹치지 않게
            raise
        return resp
    raise RuntimeError("unreachable")


def _call_llama_server(payload: dict) -> dict:
    p = _provider()
    if p.capabilities.own_transport:
        # 프로바이더가 전송을 맡는다(Anthropic·OpenAI Responses, 스펙 2차 §2) — 내부 페이로드에 실린 _purpose를
        # 꺼내 넘기고, OpenAI 모양 응답 dict를 그대로 받는다.
        body = dict(payload)
        purpose = body.pop("_purpose", "chat")
        data = p.complete(body, purpose, None)
        _log_usage(data, purpose)
        return data
    data = _post_checked(payload, stream=False).json()
    if not p.capabilities.count_tokens:
        _log_usage(data, payload.get("_purpose", "chat"))    # API 모드만 — 로컬은 매 응답에 usage가 실려 로그가 넘친다
    return data


class LLMCancelled(Exception):
    """cancel 이벤트로 중단된 LLM 호출 — 호출자는 결과 없이 조용히 끝낸다(관찰·알림·기억 추출). 스펙 2026-09-02 §4-3."""


def _call_llama_server_cancellable(payload: dict, cancel) -> dict:
    """비스트리밍 요청을 stream:true로 받아 같은 응답 모양({"choices":[{"message":…}]})으로 조립한다.

    취소는 두 지점에서 관찰된다 — ① 델타 경계(조각 사이, 이 함수의 루프)와
    ② 다음 청크를 기다리며 블록된 동안(프롬프트 평가 구간 — _stream_llm_sse_deltas
    내부 워처 스레드가 응답을 close해 깨운다). 스트림이 [DONE]으로 정상 종료됐다면
    그 이후 cancel이 세트돼 있어도 결과를 그대로 돌려준다 — 조기 종료(취소로 끊긴
    경우)일 때만 LLMCancelled을 던진다. finish_reason은 실제 종료 청크 값을 그대로
    보존한다(관찰 모드의 "reasoning이 토큰 소진" 진단 등 하류 로직이 의존한다).
    관찰·알림·기억 추출처럼 '사용자 chat에 양보'해야 하는 백그라운드 호출 전용 — 채팅 스트리밍은 자기
    제너레이터(generate_chat_response_stream / stream_jarvis_turn)를 쓴다.
    """
    payload = dict(payload)
    payload["stream"] = True
    assembler = _ToolCallAssembler()
    parts = []
    meta = {}
    gen = _stream_llm_sse_deltas(payload, meta=meta, cancel=cancel)
    try:
        for delta in gen:
            if cancel.is_set():
                print("🛑 LLM 호출 취소 — 사용자 chat에 양보")
                raise LLMCancelled()
            if delta.get("tool_calls"):
                assembler.feed(delta["tool_calls"])
            piece = delta.get("content") or ""
            if piece:
                parts.append(piece)
        if cancel.is_set() and not meta.get("finished_normally"):
            print("🛑 LLM 호출 취소 — 사용자 chat에 양보")
            raise LLMCancelled()
    finally:
        try:
            gen.close()
        except Exception:
            pass
    message = {"role": "assistant", "content": "".join(parts)}
    tool_calls = assembler.result()
    if tool_calls:
        message["tool_calls"] = tool_calls
    return {"choices": [{"message": message, "finish_reason": meta.get("finish_reason")}]}


def _abort_response_socket(resp) -> None:
    """블로킹 읽기(iter_content) 중인 응답을 다른 스레드에서 강제로 깨운다.
    Windows에서는 resp.close()·sock.shutdown()이 진행 중인 recv를 깨우지 못한다(실측 2026-09-02:
    서버가 다음 청크를 쓸 때까지 그대로 막힘). 소켓 fd를 떼어내 닫으면 즉시 recv가 실패한다.
    경로 접근이 실패하면(구현 변경) resp.close()로 폴백 — 최선 노력."""
    try:
        sock = resp.raw._fp.fp.raw._sock           # http.client.HTTPResponse → BufferedReader → SocketIO → socket
        fd = sock.detach()
        try:
            socket.socket(fileno=fd).close()
        except OSError as e:
            print(f"⚠️ 취소 워처: 소켓 fd({fd}) 닫기 실패 — 핸들 누수 가능: {e}")
    except Exception:
        try:
            resp.close()
        except Exception:
            pass


def _stream_llm_sse_deltas(payload, meta=None, cancel=None):
    """llama-server SSE에서 delta dict를 순서대로 yield한다(내용 무필터).
    청크 경계가 줄 중간에 걸릴 수 있어 바이트 버퍼로 줄을 복원한다.
    정상 종료는 반드시 `data: [DONE]` 수신으로만 인정한다 — 그 외에 스트림이
    끊기면(서버 조기 종료 등) RuntimeError를 던진다(스펙 §7: 무음 절단 금지) — 단,
    취소로 인한 조기 종료는 예외로 삼지 않는다(아래 참고). 프로바이더가 requires_done=False
    (API 모드)이면 finish_reason을 받은 뒤의 연결 종료도 정상으로 본다.

    meta(dict)를 주면 종료 청크의 finish_reason을 meta["finish_reason"]에,
    [DONE] 정상 종료 여부를 meta["finished_normally"]에 채운다(종료 청크는 delta가
    비어 있어 평소엔 그냥 버려진다 — content 필터로 걸러지기 전에 기록해 둔다).

    cancel(threading.Event 호환 — is_set())을 주면 취소를 두 지점에서 관찰한다 —
    ① 델타 경계(호출자가 다음 값을 요청하기 전, 조각 사이)와
    ② 다음 청크를 기다리며 블록된 동안(프롬프트 평가 구간 — 워처 스레드가 0.1초마다
    cancel을 폴링하다 세트되면 _abort_response_socket으로 iter_content의 블로킹
    read를 깨운다 — resp.close()는 Windows에서 진행 중인 recv를 깨우지 못해 소켓
    fd를 직접 떼어내 닫는다, 실측 2026-09-02).
    취소로 인한 조기 종료(예외로 끊기든 자연 종료든)는 RuntimeError 없이 조용히
    return한다 — 호출자(주로 _call_llama_server_cancellable)가 cancel.is_set()을
    보고 LLMCancelled로 바꾼다.

    프로바이더가 own_transport(스펙 2차 §2)이면 SSE 리더 대신 p.stream()에 위임한다 — 델타는 같은 OpenAI 모양이고,
    마지막 {"finish_reason", "usage"?} 델타는 meta에만 기록하고 yield하지 않는다(종료 청크 취급)."""
    p = _provider()
    if p.capabilities.own_transport:
        body = dict(payload)
        purpose = body.pop("_purpose", "chat")
        for delta in p.stream(body, purpose, cancel):
            if cancel is not None and cancel.is_set():
                return
            if "finish_reason" in delta and not delta.get("content") and not delta.get("tool_calls"):
                if meta is not None:
                    meta["finish_reason"] = delta["finish_reason"]
                    meta["finished_normally"] = True
                if delta.get("usage"):
                    _log_usage({"usage": delta["usage"]}, purpose)
                continue
            yield delta
        if cancel is not None and cancel.is_set():
            return                      # 어댑터가 취소로 조용히 끝냈다 — 정상 종료로 표시하면 잘린 내용이 결과로 새어 나간다
        if meta is not None:
            meta.setdefault("finished_normally", True)
        return
    saw_finish = False
    last_usage = None            # usage가 실린 마지막 청크 — 스트림이 끝날 때 1회만 원장에 기록한다(아래 finally)
    with _post_checked(payload, stream=True, cancel=cancel) as resp:

        watch_done = threading.Event()
        if cancel is not None:
            def _watch_cancel():
                # watch_done을 기다리며 0.1초마다 cancel.is_set()만 본다 — cancel은 is_set()만 있는 덕타입도 허용,
                # 스트림이 끝나면(watch_done) 다음 틱을 기다리지 않고 즉시 나간다.
                try:
                    while not watch_done.wait(0.1):
                        if cancel.is_set():
                            _abort_response_socket(resp)   # 블로킹 read(프롬프트 평가 대기)를 깨운다
                            return
                except Exception as e:
                    print(f"⚠️ 취소 워처 종료: {e}")          # 워처가 죽어도 델타 경계 취소는 그대로 동작한다
            threading.Thread(target=_watch_cancel, daemon=True).start()

        try:
            buf = b""
            for chunk in resp.iter_content(chunk_size=None):
                buf += chunk
                while b"\n" in buf:
                    raw, buf = buf.split(b"\n", 1)
                    line = raw.decode("utf-8", errors="replace").strip()
                    if not line.startswith("data: "):
                        continue
                    body = line[6:].strip()
                    if body == "[DONE]":
                        if meta is not None:
                            meta["finished_normally"] = True
                        return
                    try:
                        obj = json.loads(body)
                        choice = (obj.get("choices") or [{}])[0]
                    except (json.JSONDecodeError, AttributeError, IndexError, TypeError):
                        continue     # 잘못된/예상 밖 페이로드(keep-alive 등)는 건너뛴다
                    if isinstance(obj, dict) and obj.get("usage"):
                        # 청크마다 기록하지 않는다 — OpenAI·OpenRouter는 마지막 청크에만 usage를 싣지만
                        # Gemini OpenAI 호환·vLLM(continuous_usage_stats) 등은 매 청크에 '누적' usage를 실어
                        # 그때마다 record()하면 호출 수·토큰이 부풀고 하루 예산이 조기 소진된다(최종 리뷰 1).
                        # 누적형이든 최종형이든 마지막 값이 그 스트림의 총합이라 마지막 것만 남겨 finally에서 1회 기록.
                        last_usage = obj
                    if meta is not None and choice.get("finish_reason"):
                        meta["finish_reason"] = choice["finish_reason"]
                    if choice.get("finish_reason"):
                        saw_finish = True
                    delta = choice.get("delta") or {}
                    if delta:
                        yield delta
        except Exception:
            if cancel is not None and cancel.is_set():
                return
            raise
        finally:
            watch_done.set()
            # 스트림당 정확히 1회 — [DONE] return·finish_reason 뒤 연결 종료·취소·예외 어느 경로로 빠져도 여기를 지난다.
            # 취소로 끊겼어도 usage를 이미 받았다면 그만큼은 과금됐으므로 기록한다. API 모드만(count_tokens 미지원).
            if last_usage is not None and not _provider().capabilities.count_tokens:
                _log_usage(last_usage, payload.get("_purpose", "chat"))
    if cancel is not None and cancel.is_set():
        return
    if saw_finish and not _provider().capabilities.requires_done:
        # 일부 OpenAI 호환 서비스는 [DONE] 없이 연결을 닫는다 — finish_reason을 받았으면 정상 종료로 본다
        if meta is not None:
            meta["finished_normally"] = True
        return
    raise RuntimeError("LLM SSE 스트림이 [DONE] 없이 끊겼습니다 — 응답이 잘렸을 수 있습니다.")


def _stream_llm_sse(payload, cancel=None):
    """content 델타만 골라 yield하는 얇은 래퍼 — 기존 호출자(채팅 스트리밍) 계약 유지.
    프로바이더 재시도 훅(_stream_llm_sse_deltas_with_retry)을 거친다 — API 모드의 400 폴백
    (추론 모델 프로필·stream_options·스키마 사다리)이 채팅 스트리밍에도 적용되도록."""
    for delta in _stream_llm_sse_deltas_with_retry(payload, cancel=cancel):
        piece = delta.get("content") or ""
        if piece:
            yield piece


def _local_health_status() -> dict:
    """llama-server의 /health를 조회한다. 200=ok, 503=loading(모델 로딩 중), 연결 실패=down."""
    url = LLAMA_SERVER_URL.rstrip("/") + "/health"
    start = time.time()
    try:
        resp = requests.get(url, timeout=5)
        latency_ms = int((time.time() - start) * 1000)
        if resp.status_code == 200:
            return {"status": "ok", "latency_ms": latency_ms}
        if resp.status_code == 503:
            return {"status": "loading", "latency_ms": latency_ms}
        return {"status": "error", "detail": f"HTTP {resp.status_code}", "latency_ms": latency_ms}
    except Exception as e:
        return {"status": "down", "detail": str(e)}


def check_llm_backend_status() -> dict:
    """활성 프로바이더의 도달성 — 로컬은 /health, API는 GET /models."""
    return _provider().health()


def reset_lora_override_cache() -> None:
    """캐시된 LoRA 어댑터 목록을 지운다 — llama-server 재기동·테스트용."""
    global _lora_off_override
    _lora_off_override = None


# llama-server가 `grammar` 필드를 400으로 거부한 적이 있으면 True — 이후 _prepare_llm_payload는 grammar를
# 싣지 않는다(관찰 발화는 <pass> 홀드백만으로 간다, 스펙 2026-09-10 §3-5). 프로세스 수명 동안 유지.
_grammar_unsupported = False


def reset_grammar_support() -> None:
    """grammar 거부 플래그를 지운다 — llama-server 재기동·테스트용."""
    global _grammar_unsupported
    _grammar_unsupported = False


def _grammar_rejected(err: Exception, payload: dict) -> bool:
    """이 오류가 'grammar 포함 요청을 llama-server가 400으로 거부'한 경우인가 — 문법 없는 1회 재시도 조건.
    grammar가 없는 요청의 400(다른 원인)이나 400이 아닌 상태(500 등)는 해당하지 않는다."""
    if "grammar" not in payload or not isinstance(err, requests.HTTPError):
        return False
    return getattr(getattr(err, "response", None), "status_code", None) == 400


def _payload_without_grammar(payload: dict) -> dict:
    """grammar 거부 재시도용 페이로드 — grammar만 뺀 사본. 플래그를 세우고 첫 거부 때 한 번만 알린다."""
    global _grammar_unsupported
    if not _grammar_unsupported:
        _grammar_unsupported = True
        print("⚠️ llama-server가 grammar를 거부 — 이후 요청은 문법 없이(<pass> 홀드백만)")
    retry = dict(payload)
    retry.pop("grammar", None)
    return retry


def _stream_llm_sse_deltas_with_retry(payload: dict, cancel=None):
    """_stream_llm_sse_deltas + 프로바이더 재시도 훅(retry_payload). HTTP 상태는 첫 델타를 요청할 때
    (raise_for_status) 드러나므로 첫 next()에서 HTTPError면 프로바이더에게 재시도 페이로드를 묻고(로컬=grammar
    400 폴백, API=추론 모델 프로필·stream_options·스키마 사다리) 있으면 한 번 다시 연다 — 델타가 하나라도
    나간 뒤에는 재시도하지 않는다. close()는 내부 제너레이터에 전달돼 model_lock·소켓 해제 계약이 그대로 유지된다.
    프로바이더가 LLMSwitchTransport를 던지면(자기 전송으로 전환, 스펙 2차 §3) 재시도 수정 전 페이로드로 같은 요청을 다시 연다."""
    from Core.ai.providers.base import LLMSwitchTransport
    attempt = payload
    gen = _stream_llm_sse_deltas(attempt, cancel=cancel)
    try:
        for _ in range(_PROVIDER_RETRY_MAX + 1):
            try:
                first = next(gen)
            except StopIteration:
                return
            except requests.HTTPError as e:
                try:
                    retry = _provider().retry_payload(e, attempt)
                except LLMSwitchTransport:
                    gen.close()
                    attempt = payload            # 재시도 수정 전 페이로드(_purpose 포함)로 되돌린다 — own_transport가 자기 와이어로 변환
                    gen = _stream_llm_sse_deltas(attempt, cancel=cancel)
                    continue
                if retry is None:
                    raise
                gen.close()
                attempt = retry
                gen = _stream_llm_sse_deltas(attempt, cancel=cancel)
                continue
            yield first
            yield from gen
            return
        raise RuntimeError(f"LLM 스트리밍 요청이 {_PROVIDER_RETRY_MAX}회 재시도 뒤에도 거부됐습니다")
    finally:
        gen.close()


# 옛 이름 — 기존 테스트·패치 호환(동작 동일)
_stream_llm_sse_deltas_grammar_fallback = _stream_llm_sse_deltas_with_retry


def _configured_lora_ids() -> list:
    """llama-server 조회가 실패했을 때의 폴백 — 기동 설정으로 어댑터 수를 추정한다.
    build_server_args는 LoRA를 최대 1개(--lora-scaled)만 붙이므로 id는 0 하나뿐이다.
    LORA_PATH가 비었으면 순정(어댑터 없음)."""
    return [0] if str(getattr(server_config.LLM, "LORA_PATH", "") or "").strip() else []


def _lora_off_adapters() -> list:
    """자비스 턴·관찰 호출이 payload에 넣을 lora 값 — 로드된 어댑터를 전부 scale 0으로 내린다.
    어댑터가 하나도 없으면(순정모드 등) 빈 리스트를 돌려주고 호출자는 키를 넣지 않는다."""
    global _lora_off_override
    if _lora_off_override is not None:
        return _lora_off_override
    try:
        url = LLAMA_SERVER_URL.rstrip("/") + "/lora-adapters"
        resp = requests.get(url, headers=_llm_auth_headers(), timeout=5)
        resp.raise_for_status()
        ids = [a["id"] for a in resp.json() if isinstance(a, dict) and "id" in a]
    except Exception as e:
        ids = _configured_lora_ids()
        print(f"⚠️ LoRA 어댑터 목록 조회 실패 — 기동 설정으로 폴백합니다(ids={ids}): {e}")
    _lora_off_override = [{"id": int(i), "scale": 0.0} for i in ids]
    if _lora_off_override:
        print(f"🧩 LoRA 해제 대상 어댑터(자비스 턴·관찰 호출): {[o['id'] for o in _lora_off_override]}")
    return _lora_off_override


_REASONING_BLOCK_PATTERN = re.compile(r"<\|channel>thought.*?<channel\|>", re.DOTALL)

_STANDALONE_TAGS = [
    "<|channel|>", "<|think|>", "</|think|>", "<bos>", "<eos>",
    "<end_of_turn>", "<turn|>", "<|turn>"
]


def _strip_reasoning_tags(text: str) -> str:
    """think 모드에서 모델이 생성한 <|channel>thought ... <channel|> 사고 블록 전체를
    (구분자뿐 아니라 그 안의 사고 내용까지) 제거하고, 남은 특수 토큰 잔여물도 정리한다."""
    cleaned = _REASONING_BLOCK_PATTERN.sub("", text)
    for tag in _STANDALONE_TAGS:
        cleaned = cleaned.replace(tag, "")
    return cleaned.strip()


class _ThinkFilter:
    """think 모드 사고 블록 보류 필터 — 닫힘 마커(<channel|>)까지 조각을 붙잡고,
    닫히면 블록만 제거한 잔여를 돌려준다(바깥 공백 보존 — 조각 이어붙기 안전).
    feed()는 방출 가능 문자열 또는 None, flush()는 스트림 종료 시 잔여(또는 None)."""

    def __init__(self, enabled: bool):
        self._thinking = bool(enabled)
        self._held = ""

    def feed(self, piece: str):
        if not self._thinking:
            return piece
        self._held += piece
        if "<channel|>" in self._held:
            remainder = _REASONING_BLOCK_PATTERN.sub("", self._held)
            for tag in _STANDALONE_TAGS:
                remainder = remainder.replace(tag, "")
            self._thinking = False
            self._held = ""
            return remainder or None
        return None

    def flush(self):
        if self._thinking and self._held:
            return _strip_reasoning_tags(self._held) or None
        return None


def _jpeg_image_part(data: bytes) -> dict:
    """JPEG 바이트를 OpenAI content part(base64 data URI)로 변환한다 — 실제 첨부·워밍업 공용."""
    b64 = base64.b64encode(data).decode("utf-8")
    return {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}}


def _encode_image_part(path: str) -> dict:
    """이미지 파일을 OpenAI content part(base64 data URI)로 변환한다."""
    with open(path, "rb") as f:
        return _jpeg_image_part(f.read())


def _message_text(m: dict) -> str:
    """토큰 추정용 텍스트. content가 None(tool_calls 메시지)·list(이미지 parts)·str 모두 처리하고,
    assistant의 tool_calls 인자 문자열도 포함한다 — 자비스 루프의 role:tool 메시지에서 " ".join이 깨지던 문제(스펙 §10 충돌 #3)."""
    content = m.get("content")
    if isinstance(content, str):
        text = content
    elif isinstance(content, list):
        text = " ".join(p.get("text", "") for p in content if isinstance(p, dict) and p.get("type") == "text")
    else:
        text = ""
    tool_calls = m.get("tool_calls")
    for tc in tool_calls if isinstance(tool_calls, list) else []:
        if not isinstance(tc, dict):
            continue
        fn = tc.get("function")
        if not isinstance(fn, dict):
            continue
        args = fn.get("arguments")
        text += f" {fn.get('name', '')} {args if isinstance(args, str) else json.dumps(args or {}, ensure_ascii=False)}"
    return text


def _attach_images(messages: list, image_paths: List[str]) -> list:
    """마지막 user 메시지의 content를 [이미지 parts..., 텍스트 part]로 바꾼다.

    구 FastAPI 서버가 하던 multipart→content parts 변환을 클라이언트로 이관한 것.
    유효한 이미지가 하나도 없으면 메시지를 그대로 돌려준다(텍스트 전용 요청).

    호출자의 리스트는 절대 건드리지 않는다(항상 사본 반환) — 자비스 루프는 같은
    messages 리스트를 턴마다 재사용하므로, 여기서 제자리 치환하면 한 번 붙인 이미지가
    다음 턴에도 계속 따라가 토큰 여유 계산까지 어긋난다.
    """
    messages = list(messages)
    parts = []
    for path in image_paths:
        if not os.path.exists(path):
            print(f"⚠️ 이미지 파일 없음: {path}")
            continue
        try:
            parts.append(_encode_image_part(path))
            print(f"📷 [이미지 첨부] {path}")
        except Exception as e:
            print(f"⚠️ 이미지 파일 열기 실패 ({path}): {e}")
    if not parts:
        return messages
    for i in range(len(messages) - 1, -1, -1):
        if messages[i]["role"] == "user":
            messages[i] = dict(messages[i])
            messages[i]["content"] = parts + [{"type": "text", "text": messages[i]["content"]}]
            break
    return messages


def _warmup_jpeg_bytes(size: int = 256) -> bytes:
    """워밍업용 회색 JPEG — 파일 없이 메모리에서 만든다(PIL은 frame_gate가 이미 의존)."""
    import io
    from PIL import Image
    buf = io.BytesIO()
    Image.new("RGB", (size, size), (128, 128, 128)).save(buf, format="JPEG", quality=80)
    return buf.getvalue()


def build_warmup_payload(with_image: bool) -> dict:
    """기동 직후 1회 보내는 최소 요청. 텍스트는 채팅 슬롯, 이미지는 관찰 슬롯을 데운다 —
    이미지 첫 요청의 비전 경로 초기화(셰이더 캐시가 없을 때 실측 최대 19s, 캐시가 있으면 ~2s)를
    사용자 첫 관찰/채팅 이전에 끝낸다. 소요시간은 로그로 남겨 효과를 확인할 수 있게 한다."""
    if with_image:
        content = [_jpeg_image_part(_warmup_jpeg_bytes()),
                   {"type": "text", "text": "warmup"}]
        slot = SLOT_OBSERVE
    else:
        content, slot = "ping", SLOT_CHAT
    return {"model": LLAMA_SERVER_MODEL, "messages": [{"role": "user", "content": content}],
            "stream": False, "max_tokens": 1, "id_slot": slot,
            "chat_template_kwargs": {"enable_thinking": False}}


def warmup_llm() -> None:
    """텍스트(슬롯 0) → 이미지(슬롯 1) 순서로 워밍업. 실패는 경고만 — 기동을 막지 않는다."""
    if not _provider().capabilities.warmup:
        print("🔥 LLM 워밍업 생략 (API 모드)")
        return
    for with_image in (False, True):
        label = "이미지" if with_image else "텍스트"
        started = time.perf_counter()
        try:
            with _execution_lock():
                _call_llama_server(build_warmup_payload(with_image))
            print(f"🔥 LLM 워밍업 완료 ({label}, {time.perf_counter() - started:.1f}s)")
        except Exception as e:
            print(f"⚠️ LLM 워밍업 실패 ({label}, {time.perf_counter() - started:.1f}s): {e}")


def _prepare_llm_payload(messages, image_paths: Optional[List[str]] = None, use_think: bool = False,
                         json_schema: Optional[dict] = None, temperature: Optional[float] = None,
                         id_slot: int = SLOT_CHAT, tools: Optional[list] = None,
                         extra_prompt_tokens: int = 0, jarvis_turn: bool = False,
                         use_lora: bool = False,
                         lora_off: bool = False,  # 요청 단위 강제 해제 — jarvis_turn/use_lora 조합과 무관하게 항상 끈다
                         max_response_tokens: Optional[int] = None,
                         measured_prompt_tokens: Optional[int] = None,
                         grammar: Optional[str] = None,
                         purpose: str = "chat") -> dict:
    """요청 payload 조립 — 컨텍스트 예산·max_tokens 계산·이미지 인라인 포함.
    _execute_llm_request(비스트리밍)와 generate_chat_response_stream(스트리밍)이 공유한다.
    payload는 "stream": False를 기본 포함한다 — 스트리밍 호출자는 이 키를 True로 덮어쓴다.
    purpose(providers.base.PURPOSE_*)는 프로바이더의 transform_payload에 전달된다 — 로컬은 무변환."""
    p = _provider()                      # 한 호출 안에서는 같은 프로바이더만 쓴다(설정 변경 경합 방지)
    try:
        base_context = int(p.context_tokens())
    except (ValueError, TypeError):
        base_context = 4096

    aligned_context = ((base_context + 255) // 256) * 256
    MIN_RESPONSE_TOKENS = 256

    # 토큰 계산은 이미지 인라인 전(문자열 content 상태)에 수행한다
    if measured_prompt_tokens is not None:
        # 컨텍스트 가드가 llama-server로 실측한 프롬프트 길이 — 휴리스틱 대신 그대로 쓴다(스펙 2026-09-07 §2-6).
        available_space = aligned_context - int(measured_prompt_tokens)
        if image_paths:
            available_space -= len(image_paths) * 2048
        dynamic_max_tokens = max(available_space, MIN_RESPONSE_TOKENS)
        print(f"📊 [실측 토큰] 컨텍스트: {aligned_context} / 입력: {measured_prompt_tokens} / 응답 한도: {dynamic_max_tokens}")
    elif GLOBAL_TOKENIZER:
        prompt_text = " ".join(_message_text(m) for m in messages)
        prompt_tokens = len(GLOBAL_TOKENIZER.encode(prompt_text)) + int(extra_prompt_tokens)
        available_space = aligned_context - prompt_tokens

        if image_paths:
            ideal_image_margin = len(image_paths) * 2048
            if available_space - ideal_image_margin < MIN_RESPONSE_TOKENS:
                dynamic_max_tokens = int(available_space * 0.3)
            else:
                dynamic_max_tokens = available_space - ideal_image_margin
        else:
            dynamic_max_tokens = int(available_space * 0.8)

        dynamic_max_tokens = max(dynamic_max_tokens, MIN_RESPONSE_TOKENS)
        print(f"📊 [유연한 토큰 계산] 컨텍스트: {aligned_context} / 입력: {prompt_tokens} / 응답 한도: {dynamic_max_tokens}")
    else:
        if extra_prompt_tokens > 0:
            # 자비스 턴(tools 주입) — 고정 비율 대신 문자 수 기반으로 프롬프트를 추정해 tools 토큰을 뺀다.
            # (3문자≈1토큰 휴리스틱 — jarvis_tools.estimate_tools_tokens와 같은 기준)
            prompt_text = " ".join(_message_text(m) for m in messages)
            est_prompt = len(prompt_text) // 3 + int(extra_prompt_tokens) + (len(image_paths or []) * 2048)
            dynamic_max_tokens = max(int((aligned_context - est_prompt) * 0.8), MIN_RESPONSE_TOKENS)
            if dynamic_max_tokens == MIN_RESPONSE_TOKENS:
                print(f"⚠️ [자비스] 컨텍스트 {aligned_context}에 프롬프트≈{est_prompt}토큰(tools {extra_prompt_tokens} 포함) — "
                      f"응답 한도가 최소치({MIN_RESPONSE_TOKENS})로 잘렸습니다. CONTEXT를 늘리거나 도구 카테고리를 줄이세요.")
            else:
                print(f"📊 [자비스 토큰 추정] 컨텍스트: {aligned_context} / 프롬프트≈{est_prompt} (tools {extra_prompt_tokens}) / 응답 한도: {dynamic_max_tokens}")
        else:
            dynamic_max_tokens = int(aligned_context * (0.3 if image_paths else 0.7))
            dynamic_max_tokens = max(dynamic_max_tokens, MIN_RESPONSE_TOKENS)
            print(f"📊 [토크나이저 미탑재 폴백] 응답 한도: {dynamic_max_tokens}")

    # 경로별 상한(알림 등) — 동적 계산치가 수천이어도 짧아야 하는 응답을 서버에서 강제한다
    # (프롬프트의 "짧게"는 stock 모드에서 무시될 수 있다 — 2026-08-28 알림 2천+ 토큰 실측).
    if max_response_tokens:
        dynamic_max_tokens = min(dynamic_max_tokens, int(max_response_tokens))

    if image_paths:
        messages = _attach_images(messages, image_paths)

    payload = {
        "model": p.model_name(),
        "messages": messages,
        "stream": False,
        "max_tokens": dynamic_max_tokens,
        "chat_template_kwargs": {"enable_thinking": use_think},
        # 문법 강제 JSON(json_schema) 응답에는 "user:" 역할극 가드가 필요 없고, 값 문자열(예: 기억 내용에
        # 인용된 사용자 발화)에 "user:"가 섞이면 JSON이 중간에서 끊겨 파싱 실패가 되므로 자비스 stop을 쓴다.
        "stop": JARVIS_STOP_TOKENS if (tools or jarvis_turn or json_schema or grammar) else LLM_STOP_TOKENS,
        "id_slot": id_slot,   # 종류별 KV 슬롯 고정 (SLOT_*)
    }

    if json_schema:
        payload["json_schema"] = json_schema

    if grammar and not _grammar_unsupported:
        # llama-server가 grammar를 거부한 뒤(_grammar_unsupported)에는 싣지 않는다 — stop 토큰 선택은 그대로.
        payload["grammar"] = grammar

    if tools:
        payload["tools"] = tools
        payload["tool_choice"] = "auto"

    if ((jarvis_turn and not use_lora) or lora_off) and p.capabilities.lora_toggle:
        # 페르소나 LoRA를 이 요청에만 끈다 — 자비스 턴(부록 A: LoRA 8.0에서는 도구 호출 0/20)과
        # 관찰 호출(스펙 2026-09-08 부록 A: LoRA 8이 저해상도에서 창작을 유발).
        lora_override = _lora_off_adapters()
        if lora_override:
            payload["lora"] = lora_override

    # temperature 미지정(None) 시에는 키를 넣지 않아 llama-server 기동 기본값을 그대로 쓴다.
    # 관찰 모드는 낮은 온도를 명시적으로 넘겨 화면에 없는 디테일 작화를 억제한다.
    if temperature is not None:
        payload["temperature"] = temperature

    out = p.transform_payload(payload, purpose)
    if p.capabilities.own_transport:
        # 안전판 — own_transport 프로바이더가 기본(무변환) transform을 쓰더라도 complete/stream이 purpose를 되찾도록
        out = {**out, "_purpose": purpose}
    return out


def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None, id_slot: int = SLOT_CHAT, tools: Optional[list] = None, raw_message: bool = False, extra_prompt_tokens: int = 0, jarvis_turn: bool = False, use_lora: bool = False, lora_off: bool = False, max_response_tokens: Optional[int] = None, cancel=None, measured_prompt_tokens: Optional[int] = None, grammar: Optional[str] = None, purpose: str = "chat"):
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   json_schema=json_schema, temperature=temperature,
                                   id_slot=id_slot, tools=tools,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=jarvis_turn, use_lora=use_lora, lora_off=lora_off,
                                   max_response_tokens=max_response_tokens,
                                   measured_prompt_tokens=measured_prompt_tokens,
                                   grammar=grammar, purpose=purpose)

    print(f"🚀 LLM 요청 시작 (Model: {payload.get('model')} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    try:
        with _execution_lock():
            if cancel is not None and cancel.is_set():
                print("🛑 LLM 호출 취소 — 사용자 chat에 양보")
                raise LLMCancelled()          # 락 대기 중 취소됨 — 요청을 보내지 않는다

            def _send(p):
                return (_call_llama_server_cancellable(p, cancel) if cancel is not None
                        else _call_llama_server(p))

            # 프로바이더 재시도 — 로컬: grammar 400이면 문법 없이(스펙 2026-09-10 §3-5). API: 400의 본문에
            # 따라 페이로드를 고쳐 다시 보낸다(추론 모델 프로필·stream_options·스키마 사다리). 한 요청에서
            # 문제가 여러 개 겹칠 수 있어(max_tokens → 다음 파라미터) 최대 _PROVIDER_RETRY_MAX회 이어 간다
            # (2026-09-10 실측: 1회로는 두 번째 400에서 그 턴이 통째로 실패했다).
            # 프로바이더가 LLMSwitchTransport를 던지면(자기 전송으로 전환, 스펙 2차 §3) 재시도 수정 전 페이로드로 다시 보낸다.
            from Core.ai.providers.base import LLMSwitchTransport
            attempt = payload
            for _ in range(_PROVIDER_RETRY_MAX + 1):
                try:
                    response = _send(attempt)
                    break
                except requests.HTTPError as e:
                    try:
                        retry = _provider().retry_payload(e, attempt)
                    except LLMSwitchTransport:
                        attempt = payload            # 재시도 수정 전 페이로드(_purpose 포함)로 되돌린다 — own_transport가 자기 와이어로 변환
                        continue
                    if retry is None:
                        raise
                    attempt = retry
            else:
                raise RuntimeError(f"LLM 요청이 {_PROVIDER_RETRY_MAX}회 재시도 뒤에도 거부됐습니다")

        choice = response["choices"][0]
        message = choice["message"]
        result = (message.get("content") or "").strip()
        if not result and not message.get("tool_calls"):
            # Gemma4는 reasoning이 max_tokens를 먼저 소진해 content가 빌 수 있다
            print(f"⚠️ content가 비어 있습니다 (finish_reason={choice.get('finish_reason')}) "
                  f"— reasoning이 응답 토큰을 소진했을 수 있습니다.")
        result = _strip_reasoning_tags(result)

        if raw_message:
            out = dict(message)
            out["content"] = result
            print(f"🔹 LLM 응답(raw): content={result[:80]!r} tool_calls={len(message.get('tool_calls') or [])}")
            return out

        print(f"🔹 LLM 응답: {result}")
        return result

    except (KeyError, IndexError, TypeError) as e:
        print(f"❌ LLM 응답 파싱 오류: {e}")
        if 'response' in locals(): print(f"Raw Response: {response}")
        raise


def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, use_think: bool = False, memory_block: str = "", cancel=None, speak_level: str = "normal", activity_block: str = "", lookup_query: str = "", lookup_context: str = "", continued: bool = False):
    # speak_level(quiet|normal|active|silent)은 OBSERVE_SPEAK 전용이다 — 다른 inputType에서는 쓰이지 않는다.
    # continued(이어지는 구간 발화, 스펙 2026-09-12)도 OBSERVE_SPEAK 전용이다.
    # activity_block(quiet-observe §3-2)은 CHAT 전용이다 — 다른 inputType에서는 쓰이지 않는다.
    # lookup_query·lookup_context는 OBSERVE_LOOKUP 전용이다 — user_input에는 검색 결과 텍스트를 넘기는 관례를 따른다.

    # 🟢 [1] 관찰 호출: 페르소나·히스토리 없는 중립 분석기 + grammar 강제 JSON + LoRA 해제(스펙 2026-09-08 §4)
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, lora_off=True, cancel=cancel,
                                    purpose="observe")

    # 🟢 [1-b] 관찰 발화(단발 경로): 페르소나·LoRA 유지, 텍스트 전용, 평문+<pass> 문법(스펙 2026-09-10 §3-4)
    elif inputType == InputTypeValue.OBSERVE_SPEAK:
        messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level,
                                                 memory_block=memory_block, continued=continued)
        return _execute_llm_request(messages, image_paths=None, use_think=False,
                                    grammar=SPEAK_GRAMMAR,
                                    id_slot=SLOT_OBSERVE,
                                    max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
                                    cancel=cancel, purpose="observe_speak")

    # 🟢 [1-c] 관찰 lookup 요약: 중립·LoRA 해제·텍스트 전용·128토큰(스펙 2026-09-08 observe-lookup §3-2)
    elif inputType == InputTypeValue.OBSERVE_LOOKUP:
        messages = _build_observe_lookup_messages(lookup_query, user_input, context=lookup_context)
        return _execute_llm_request(messages, image_paths=None, use_think=False,
                                    json_schema=LOOKUP_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, lora_off=True,
                                    max_response_tokens=server_config.LLM.OBSERVE_LOOKUP_MAX_TOKENS,
                                    cancel=cancel, purpose="observe_lookup")

    # 🟡 [2] 채팅 모드 (RAG 포함)
    elif inputType == InputTypeValue.CHAT:
        has_image = bool(image_paths)
        messages = _build_chat_messages(user_input, recent_conversation, emotion, has_image=has_image,
                                        memory_block=memory_block, activity_block=activity_block)
        print("💬 일반 대화 처리 (Legacy RAG 결합)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT,
                                    purpose="chat")

    # 🟠 [4] 알림 모드 (새로 추가)
    elif inputType == InputTypeValue.NOTIFICATION:
        messages = _build_notification_messages(user_input, emotion)
        print("🔔 알림 반응 처리 (웹 검색 스킵 적용됨)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC,
                                    max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS,
                                    cancel=cancel, purpose="notification")

    else:
        print(f"❌ 알 수 없는 inputType: {inputType}")
        return None


def generate_chat_response_stream(user_input, recent_conversation, emotion,
                                  image_paths: Optional[List[str]] = None,
                                  use_think: bool = False, memory_block: str = "",
                                  cancel=None, activity_block: str = ""):
    """채팅 전용 스트리밍 생성 — 텍스트 조각을 순서대로 yield한다.

    - 프롬프트 조립·RAG·토큰 예산은 비스트리밍 채팅 경로와 동일(_build_chat_messages
      + _prepare_llm_payload, 슬롯 0).
    - cancel(threading.Event)이 세트되면 다음 조각 경계에서 중단한다.
    - use_think=True면 사고 블록이 닫힐 때까지(<channel|>) 방출을 보류하고,
      끝내 닫히지 않으면 종료 시 _strip_reasoning_tags로 벗겨 방출한다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유한다 — 호출자는 반드시
      끝까지 소비하거나 gen.close()를 불러야 한다.
    """
    has_image = bool(image_paths)
    messages = _build_chat_messages(user_input, recent_conversation, emotion,
                                    has_image=has_image, memory_block=memory_block,
                                    activity_block=activity_block)
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT, purpose="chat")
    payload["stream"] = True
    print(f"🚀 LLM 스트리밍 요청 시작 (Model: {payload.get('model')} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    think = _ThinkFilter(use_think)
    with _execution_lock():
        for piece in _stream_llm_sse(payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            out = think.feed(piece)
            if out:
                yield out
    tail = think.flush()
    if tail:
        yield tail


def stream_plain_response(messages, *, id_slot: int, max_response_tokens: int, cancel=None,
                          image_paths: Optional[List[str]] = None, grammar: Optional[str] = None,
                          lora_off: bool = False, purpose: str = "observe_speak"):
    """선톡(관찰 발화·알림) 전용 평문 스트리밍 — content 델타를 순서대로 yield한다(스펙 2026-09-10 §3-4).

    - think는 항상 끔(사고 필터 불필요), json_schema 없음. grammar가 있으면 GBNF로 출력 형태를 강제한다.
      llama-server가 grammar를 400으로 거부하면 문법 없이 1회 재시도하고 이후 요청은 싣지 않는다(§3-5).
    - cancel(threading.Event)은 델타 경계와 프롬프트 평가 대기(SSE 리더 워처) 양쪽에서 본다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유 — 호출자는 반드시 끝까지 소비하거나 close.
    """
    payload = _prepare_llm_payload(messages, image_paths, use_think=False, id_slot=id_slot,
                                   lora_off=lora_off, max_response_tokens=max_response_tokens,
                                   grammar=grammar, purpose=purpose)
    payload["stream"] = True
    print(f"🚀 LLM 평문 스트리밍 요청 시작 (Model: {payload.get('model')} | slot={id_slot})")

    with _execution_lock():
        if cancel is not None and cancel.is_set():
            return
        for delta in _stream_llm_sse_deltas_with_retry(payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            piece = delta.get("content") or ""
            if piece:
                yield piece


def run_memory_request(messages, cancel=None) -> str:
    """사실 기억 추출 전용 호출 — think 끔, temperature 0.2, JSON 스키마 강제(memory.EXTRACT_JSON_SCHEMA),
    응답 상한 MEMORY_EXTRACT_MAX_TOKENS, 기억 슬롯. cancel(워커의 양보 이벤트)이 세트되면 LLMCancelled."""
    return _execute_llm_request(messages, use_think=False, json_schema=memory.EXTRACT_JSON_SCHEMA,
                                temperature=0.2, id_slot=SLOT_MEMORY,
                                max_response_tokens=server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS,
                                cancel=cancel, purpose="memory")


def run_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                    image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0,
                    use_lora: bool = False, measured_prompt_tokens: Optional[int] = None) -> dict:
    """자비스 루프 1스텝 — tools를 포함해 채팅 슬롯으로 호출하고 message dict(content·tool_calls)를 돌려준다.
    tools가 비어 있으면(max_calls 초과 마무리 호출) 일반 채팅과 같은 stop/페이로드를 쓴다.
    use_lora=False(기본)면 로드된 페르소나 LoRA를 이 요청에만 scale 0으로 내린다 — 부록 A.
    measured_prompt_tokens는 컨텍스트 가드의 실측값(있으면 응답 한도 계산에 그대로 쓴다)."""
    return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT,
                                tools=tools or None, raw_message=True,
                                extra_prompt_tokens=extra_prompt_tokens, jarvis_turn=True,
                                use_lora=use_lora, measured_prompt_tokens=measured_prompt_tokens,
                                purpose="jarvis")


class _ToolCallAssembler:
    """delta.tool_calls 조각(index 기반)을 OpenAI message.tool_calls 형식으로 조립한다.
    id/type/name은 최초 델타에서 오고(name은 분할 대비 이어붙임), arguments는 문자열 누적."""

    def __init__(self):
        self._by_index = {}

    def feed(self, deltas: list) -> None:
        for d in deltas or []:
            if not isinstance(d, dict):
                continue
            idx = d.get("index", 0)
            slot = self._by_index.setdefault(
                idx, {"id": "", "type": "function",
                      "function": {"name": "", "arguments": ""}})
            if d.get("id"):
                slot["id"] = str(d["id"])
            if d.get("type"):
                slot["type"] = str(d["type"])
            if isinstance(d.get("extra_content"), dict):
                # Gemini 3(OpenAI 호환)의 thought_signature — 되먹일 때 없으면 400(2026-09-11 실측). 그대로 보존.
                slot["extra_content"] = d["extra_content"]
            fn = d.get("function")
            if isinstance(fn, dict):
                if fn.get("name"):
                    slot["function"]["name"] += str(fn["name"])
                if fn.get("arguments"):
                    slot["function"]["arguments"] += str(fn["arguments"])

    def result(self) -> list:
        return [self._by_index[i] for i in sorted(self._by_index)]


# content 폴백 방어용 감지 문자열 — 서버 파싱 실패 시 content로 새는 <tool_call> 텍스트
_TOOL_CALL_SENTINEL = "<tool_call"


def stream_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                       image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0,
                       use_lora: bool = False, cancel=None,
                       measured_prompt_tokens: Optional[int] = None):
    """자비스 턴 1스텝의 스트리밍판 — 이벤트 튜플을 순서대로 yield한다 (스펙 §3-1).

    ("content", piece): 즉시 방출 가능한 content 조각 (think 필터·<tool_call 방어 통과분)
    ("message", msg):   스트림 종료 — run_jarvis_turn과 동등한 message dict
                        (content=전체 누적 정리본 — 폴백 <tool_call> 포함, tool_calls=조립본[있으면])
    취소(cancel) 시 message 없이 조기 종료한다 — 호출자는 cancel 상태를 확인해야 한다.
    model_lock은 소진/close까지 보유(generate_chat_response_stream과 동일 계약).
    """
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT, tools=tools or None,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=True, use_lora=use_lora,
                                   measured_prompt_tokens=measured_prompt_tokens,
                                   purpose="jarvis")
    payload["stream"] = True
    print(f"🚀 자비스 스트리밍 턴 시작 (tools={len(tools or [])})")

    think = _ThinkFilter(use_think)
    assembler = _ToolCallAssembler()
    content_parts = []      # 방어 이전의 전체 content — message.content 재료(폴백 파서용)
    hold = ""               # <tool_call 부분 걸침 방지 홀드백
    suppress = False        # content에 <tool_call 등장 — 이후 content 이벤트 금지

    with _execution_lock():
        for delta in _stream_llm_sse_deltas_with_retry(payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            if delta.get("tool_calls"):
                assembler.feed(delta["tool_calls"])
            piece = delta.get("content") or ""
            if not piece:
                continue
            piece = think.feed(piece)
            if not piece:
                continue
            content_parts.append(piece)
            if suppress:
                continue
            hold += piece
            cut = hold.find(_TOOL_CALL_SENTINEL)
            if cut != -1:
                suppress = True
                out, hold = hold[:cut], ""
            elif len(hold) > len(_TOOL_CALL_SENTINEL):
                keep = len(_TOOL_CALL_SENTINEL) - 1
                out, hold = hold[:-keep], hold[-keep:]
            else:
                continue
            if out:
                yield ("content", out)

    tail = think.flush()
    if tail:
        content_parts.append(tail)
        if not suppress:
            hold += tail
            # flush 경로도 루프와 동일한 센티널 방어 — 미종결 사고 블록의 tail에
            # <tool_call> 텍스트가 통째로 실려 올 수 있다 (품질 리뷰 재현 2026-08-31).
            cut = hold.find(_TOOL_CALL_SENTINEL)
            if cut != -1:
                suppress = True
                hold = hold[:cut]
    if not suppress and hold:
        yield ("content", hold)

    msg = {"role": "assistant",
           "content": _strip_reasoning_tags("".join(content_parts))}
    tool_calls = assembler.result()
    if tool_calls:
        msg["tool_calls"] = tool_calls
    yield ("message", msg)
