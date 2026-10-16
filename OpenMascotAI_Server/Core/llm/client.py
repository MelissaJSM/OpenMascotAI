# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/client.py — llama-server/API HTTP 호출·SSE 스트림·재시도·취소
# 로컬 llama-server와 OpenAI 호환 API를 같은 함수로 부른다 — 활성 프로바이더(providers/registry.active())가 URL·헤더·
# 재시도 페이로드·전송 방식(own_transport)을 정하고, 여기서는 POST·SSE 파싱·429/5xx 재시도·취소(소켓 detach)·usage 로그를 맡는다.
# 로컬 llama-server 응답의 timings는 호출마다 "[LLM 토큰] 용도=… 평가 N(재사용 M) Xms 생성 K" 한 줄로 남긴다(_log_timings, 보고서 P10).
# 호출처: handler.py(_execute_llm_request·스트리밍 제너레이터)·payload.py(워밍업)·context_guard.py(URL·헤더).
# 계약: 호출자는 _execution_lock()(로컬이면 model_lock)을 잡은 채로 부른다 — 단일 GPU 직렬화. 이 파일은 잠그지 않는다.
# EN: HTTP/SSE transport for LLM calls — posts to the active provider's chat endpoint, reassembles SSE deltas and
#     tool_calls, retries 429/5xx in API mode, and wakes a blocked read on cancel by detaching the socket (Windows).
#     Logs one per-call token line from llama-server timings. Callers hold model_lock; entered from handler.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import time
import json
import logging
import threading
import socket
import requests
import contextlib

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import ui_text

logger = logging.getLogger("server.llm")

# 로컬 llama-server 주소·모델 별칭 — supervisor가 기동 시 환경변수로 넘긴다(없으면 기본 포트 3982).
# 로컬 전용 엔드포인트(/health·/lora-adapters·/apply-template·/tokenize)는 이 URL을 직접 쓴다.
LLAMA_SERVER_URL = os.environ.get("LLAMA_SERVER_URL", "http://127.0.0.1:3982")
LLAMA_SERVER_MODEL = os.environ.get("LLAMA_SERVER_MODEL", "lucia_gemma-4_31b_8_0")

# 로컬 LLM 호출 직렬화 락 — 단일 GPU에 채팅·관찰·기억 추출이 겹치지 않게. 스트리밍 제너레이터는 소진/close까지 보유한다.
model_lock = threading.Lock()


def _llm_auth_headers() -> dict:
    """서버가 --api-key로 기동된 경우(server_control이 기동마다 랜덤 생성해
    LLAMA_API_KEY 환경변수로 전달) Authorization 헤더를 구성한다."""
    api_key = os.environ.get("LLAMA_API_KEY", "")
    return {"Authorization": f"Bearer {api_key}"} if api_key else {}


def _provider():
    """활성 프로바이더(로컬 llama-server 또는 OpenAI 호환 API). 지연 import — providers는 이 모듈을
    톱레벨에서 import하지 않고, 이 모듈도 providers를 톱레벨에서 부르지 않는다(순환 방지)."""
    from Core.llm.providers import registry
    return registry.active()


def _chat_url() -> str:
    """활성 프로바이더의 chat/completions URL(테스트·재수출 호환용 얇은 래퍼)."""
    return _provider().chat_url()


def _request_headers() -> dict:
    """활성 프로바이더의 요청 헤더(Authorization 등 — 테스트·재수출 호환용 얇은 래퍼)."""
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
        write = u.get("cache_write_tokens")           # Anthropic 캐시 쓰기 — prompt_tokens에 들지 않는다(보고서 D9)
        print(f"📈 [usage] prompt={u.get('prompt_tokens')} completion={u.get('completion_tokens')}"
              + (f" cache={cache}" if cache else "") + (f" cache_write={write}" if write else ""))
        p = _provider()
        if not p.capabilities.count_tokens:                 # API 모드만 원장에 기록(스펙 3차 §2-1)
            try:
                from Core.llm import usage_ledger
                usage_ledger.record(server_config.API.PRESET, p.model_name(), purpose,
                                    u.get("prompt_tokens"), u.get("completion_tokens"), cache, write)
            except Exception as e:      # noqa: BLE001 — 집계 실패가 응답을 막으면 안 된다
                print(f"⚠️ 사용량 기록 실패: {e}")


def _log_timings(obj, purpose: str = "llm") -> None:
    """llama-server 응답의 timings를 용도와 함께 한 줄 남긴다(보고서 P10) — 평가 토큰(prompt_n)·KV 캐시 재사용
    (cache_n)·평가 시간(prompt_ms)·생성 토큰(predicted_n). 프리픽스가 어긋나 매 턴 전체를 다시 평가하는지가
    평소 로그에서 보이게 한다. obj는 스트림 마지막 청크 또는 단발 응답 본문. timings가 없으면(API 모드·옛 빌드)
    아무것도 찍지 않고, 값이 이상해도 조용히 넘어간다(로그가 응답을 막으면 안 된다).
    문구는 관리 로그창 필터(output_pipeline.NOISY_KEYWORDS)의 "Prompt Tokens:" 등과 겹치지 않게 둔다."""
    t = obj.get("timings") if isinstance(obj, dict) else None
    if not isinstance(t, dict):
        return
    try:
        prompt_n, cache_n = int(t.get("prompt_n") or 0), int(t.get("cache_n") or 0)
        prompt_ms, predicted_n = float(t.get("prompt_ms") or 0.0), int(t.get("predicted_n") or 0)
    except (TypeError, ValueError):
        return
    logger.info(f"[LLM 토큰] 용도={purpose} 평가 {prompt_n}(재사용 {cache_n}) {prompt_ms:.0f}ms 생성 {predicted_n}")   # loc-ignore — 로그


# 429·5xx·연결 오류 재시도 전 대기(초) — 항목 수 + 1이 총 시도 횟수(API 모드만, 로컬은 1회).
_RETRY_DELAYS = (1.0, 3.0)
_PROVIDER_RETRY_MAX = 3          # 프로바이더가 페이로드를 고쳐 주는 재시도 상한(요청당)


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
# 로컬 llama-server: 연결 10s·읽기 600s(보고서 P9). 읽기 타임아웃은 첫 바이트까지(=프롬프트 평가 시간)를 포함해,
# 예전 120s 하나로는 평가가 느린 PC에서 히스토리가 찬 자비스 턴이 Read timed out으로 끊겼다.
# 대가: 취소 워처(소켓 끊기)는 응답 헤더를 받은 뒤에야 뜬다(_stream_llm_sse_deltas) — 헤더 전 프롬프트 평가 구간은
# 사용자 중단·선점이 끊지 못하므로(검증 보고서 4번, 헤더 전송 시점 미실측) llama-server가 그 구간에서 멈추면 모델 락을
# 최대 600초 쥘 수 있다. 헤더 뒤에는 워처가 소켓을 끊고, 끊긴 llama-server는 1~2초 안에 평가를 멈춘다(실측).
_LOCAL_TIMEOUT = (10, 600)


def _post_checked(payload: dict, stream: bool, cancel=None):
    """POST /chat/completions — 프로바이더가 http_retry면 429/5xx/연결 오류를 최대 2회 재시도하고,
    401/403은 재시도 없이 LLMUnauthorized(외부 서비스는 403이면 권한 문구 — base.key_refused, 상태 번호는 기록에만). 오류 응답은 예외를
    던지기 전에 닫는다(재시도 중 스트리밍 소켓이 살아 있지 않도록). cancel이 있으면 백오프 대기 중 취소를 인지해 재시도를 접는다.
    프로바이더가 requires_key()인데 Authorization 헤더가 없으면(API 키 미설정) HTTP 없이 LLMUnauthorized.
    타임아웃은 API 모드(http_retry) _API_TIMEOUT, 로컬은 _LOCAL_TIMEOUT(연결·읽기 분리).
    반환값은 raise_for_status를 통과한 Response."""
    from Core.llm.providers.base import LLMUnauthorized, key_refused
    p = _provider()                      # 한 호출 안에서는 같은 프로바이더만 쓴다(설정 변경 경합 방지)
    headers = p.headers()
    if p.requires_key() and not headers.get("Authorization"):
        raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
    api_mode = p.capabilities.http_retry
    timeout = _API_TIMEOUT if api_mode else _LOCAL_TIMEOUT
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
            # 이 글은 캐릭터 앱 말풍선까지 간다(서버 오류 프레임) — 상태 번호는 빼고 할 일을 말한다(403은 키는 맞고 모델 권한이 없다 — 권한 문구).
            # 번호는 서버 기록에(key_refused·아래 줄 — 키는 싣지 않는다), 외부 서비스의 키 거부 번호는 홈 '대화 모델' 이유 줄의 '▸ 자세히'(프로바이더
            # health "API 키 거부(HTTP …)")에도 있다
            if api_mode:
                raise key_refused(code)
            logger.warning(f"[LLM] 대화 엔진이 서버의 내부 키를 거부했습니다 (HTTP {code})")
            raise LLMUnauthorized(ui_text("대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요"))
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
    """비스트리밍 chat/completions 1회 — OpenAI 모양 응답 dict를 돌려준다. 취소 불가(cancel이 있으면
    _call_llama_server_cancellable을 쓴다). HTTP 오류는 requests.HTTPError로 올라가 호출자의 재시도 훅이 받는다."""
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
    _log_timings(data, payload.get("_purpose", "llm"))        # 로컬 llama-server는 본문에 timings를 싣는다(보고서 P10)
    return data


class LLMCancelled(Exception):
    """cancel 이벤트로 중단된 LLM 호출 — 호출자는 결과 없이 조용히 끝낸다(관찰·알림·기억 추출). 스펙 2026-09-02 §4-3."""


class _ToolCallAssembler:
    """delta.tool_calls 조각(index 기반)을 OpenAI message.tool_calls 형식으로 조립한다.
    id/type/name은 최초 델타에서 오고(name은 분할 대비 이어붙임), arguments는 문자열 누적."""

    def __init__(self):
        """index → 조립 중인 tool_call 슬롯. 스트림 하나당 인스턴스 하나(단일 스레드)."""
        self._by_index = {}

    def feed(self, deltas: list) -> None:
        """delta.tool_calls 목록을 받아 index별 슬롯에 id/type/name/arguments를 누적한다. dict가 아닌 항목은 무시."""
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
        """index 순으로 정렬한 message.tool_calls 리스트(없으면 빈 리스트)."""
        return [self._by_index[i] for i in sorted(self._by_index)]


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
    last_timings = None          # timings가 실린 마지막 청크(로컬 llama-server는 종료 청크) — 끝날 때 토큰 한 줄(P10)
    with _post_checked(payload, stream=True, cancel=cancel) as resp:

        watch_done = threading.Event()
        if cancel is not None:
            def _watch_cancel():
                """취소 워처 스레드 본체 — cancel이 세트되면 소켓을 끊어 iter_content의 블로킹 read를 깨운다."""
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
                    if isinstance(obj, dict) and isinstance(obj.get("timings"), dict):
                        last_timings = obj      # timings_per_token이면 청크마다 오지만 마지막 값만 찍는다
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
            if last_timings is not None:
                _log_timings(last_timings, payload.get("_purpose", "llm"))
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
    from Core.llm.providers.base import LLMSwitchTransport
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
