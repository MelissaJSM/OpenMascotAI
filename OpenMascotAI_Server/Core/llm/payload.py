# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/payload.py — LLM 요청 payload 조립·이미지 첨부·LoRA 해제·토크나이저·워밍업
# handler.py의 _execute_llm_request·스트리밍 제너레이터가 _prepare_llm_payload를 부르고, Core/server/app.py가
# 기동 시 init_tokenizer·warmup_llm을 부른다. client.py(전송)와 짝 — 이 파일은 와이어에 실을 dict를 만들 뿐이다.
# EN: Builds the chat/completions request dict — response-token budget, image inlining, stop tokens, KV slot pin,
#     json_schema/grammar/tools and the per-request LoRA scale-0 override — then hands it to the provider's
#     transform_payload. Also owns the optional tokenizer and the startup warmup. Called from handler.py / app.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import time
import base64
import json
import re
import requests
from typing import List, Optional
from enum import IntEnum

import Core.runtime.server_config as server_config
from Core.llm import client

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


class InputTypeValue(IntEnum):
    """generate_llm_response의 호출 종류 — 프롬프트 빌더·슬롯·LoRA·스키마 선택을 가른다.
    값은 클라이언트 프로토콜과 공유하는 wire 값이라 바꾸지 않는다(비어 있는 번호도 재사용하지 않는다)."""
    CHAT = 0
    OBSERVE = 4
    NOTIFICATION = 5  # 🔔 알림 반응 모드 (웹 검색/RAG 강제 스킵용) 추가!
    OBSERVE_SPEAK = 6  # 관찰 발화 — 새 구간이 열렸을 때 페르소나로 한마디(스펙 2026-09-08 §6)
    OBSERVE_LOOKUP = 7  # 관찰 lookup 요약(스펙 2026-09-08 observe-lookup §3-2)


# init_tokenizer가 채우는 transformers 토크나이저(없으면 None → 문자 수 휴리스틱). 반드시 Core.llm.payload.GLOBAL_TOKENIZER로
# 읽는다 — from-import로 복사하면 기동 시점 None에 고정된다(handler.py 재수출 주석 참고).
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
    """기동 시 1회(Core/server/app.py) — GGUF 내장 토크나이저를 GLOBAL_TOKENIZER에 올린다.
    transformers 미설치·아키텍처 미지원·torch 없음이면 None으로 남기고 로그만 남긴다(휴리스틱 폴백). 재호출은 무시."""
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


def reset_lora_override_cache() -> None:
    """캐시된 LoRA 어댑터 목록을 지운다 — llama-server 재기동·테스트용."""
    global _lora_off_override
    _lora_off_override = None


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
        url = client.LLAMA_SERVER_URL.rstrip("/") + "/lora-adapters"
        resp = requests.get(url, headers=client._llm_auth_headers(), timeout=5)
        resp.raise_for_status()
        ids = [a["id"] for a in resp.json() if isinstance(a, dict) and "id" in a]
    except Exception as e:
        ids = _configured_lora_ids()
        print(f"⚠️ LoRA 어댑터 목록 조회 실패 — 기동 설정으로 폴백합니다(ids={ids}): {e}")
    _lora_off_override = [{"id": int(i), "scale": 0.0} for i in ids]
    if _lora_off_override:
        print(f"🧩 LoRA 해제 대상 어댑터(자비스 턴·관찰 호출): {[o['id'] for o in _lora_off_override]}")
    return _lora_off_override


# Gemma 계열 think 모드의 사고 블록(<|channel>thought … <channel|>) — 내용째 제거 대상
_REASONING_BLOCK_PATTERN = re.compile(r"<\|channel>thought.*?<channel\|>", re.DOTALL)

# 블록 밖에 홀로 새어 나온 스페셜 토큰 — 응답 텍스트에서 그냥 지운다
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
        """enabled=False면 무동작 필터(조각을 그대로 통과). 스트림 하나당 인스턴스 하나."""
        self._thinking = bool(enabled)
        self._held = ""

    def feed(self, piece: str):
        """조각을 넣고 방출 가능한 문자열을 돌려준다 — 사고 블록이 닫히기 전에는 None(보류), 닫힌 뒤에는 그대로 통과."""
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
        """스트림 종료 — 끝내 닫히지 않은 사고 블록을 _strip_reasoning_tags로 벗겨 잔여를 돌려준다(없으면 None)."""
        if self._thinking and self._held:
            return _strip_reasoning_tags(self._held) or None
        return None


# 모델에 붙일 수 있는 이미지 형식 — 바이트 머리(매직 넘버) → MIME. 이름·확장자가 아니라 실제 내용으로 고른다(.jpg 이름의 PNG도
# PNG로 보낸다 — Anthropic은 media_type과 실제 형식이 다르면 요청을 거부한다). GIF·WebP 등 그 밖은 붙이지 않는다(보고서 S9 후속).
_IMAGE_MAGIC = ((b"\xff\xd8\xff", "image/jpeg"), (b"\x89PNG", "image/png"))
# 붙이지 못한 이미지가 있을 때 마지막 user 메시지 끝에 싣는 안내 — 모델이 사용자에게 다시 보내 달라고 전한다(LLM 전용).
UNSUPPORTED_IMAGE_NOTE = ("(첨부 안내: 그림 {count}장은 PNG·JPG가 아니라서 볼 수 없었어요. "  # loc-ignore
                          "사용자에게 PNG나 JPG로 다시 보내 달라고 알려 주세요.)")  # loc-ignore


class UnsupportedImage(ValueError):
    """모델에 붙일 수 없는 이미지 형식(JPEG·PNG가 아님)."""


def image_mime(data: bytes):
    """이미지 바이트의 실제 형식 → "image/jpeg"·"image/png", 그 밖(GIF·WebP·알 수 없음·빈 값)은 None."""
    for magic, mime in _IMAGE_MAGIC:
        if data.startswith(magic):
            return mime
    return None


def _image_part(data: bytes, mime: str) -> dict:
    """이미지 바이트를 OpenAI content part(base64 data URI)로 변환한다."""
    b64 = base64.b64encode(data).decode("utf-8")
    return {"type": "image_url", "image_url": {"url": f"data:{mime};base64,{b64}"}}


def _jpeg_image_part(data: bytes) -> dict:
    """JPEG 바이트를 OpenAI content part로 — 워밍업 이미지처럼 형식을 아는 바이트 전용."""
    return _image_part(data, "image/jpeg")


def _encode_image_part(path: str) -> dict:
    """이미지 파일을 OpenAI content part(base64 data URI)로 변환한다 — MIME은 바이트 머리로 판별(image_mime).
    JPEG·PNG가 아니면 UnsupportedImage."""
    with open(path, "rb") as f:
        data = f.read()
    mime = image_mime(data)
    if mime is None:
        raise UnsupportedImage(path)
    return _image_part(data, mime)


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
    JPEG·PNG가 아닌 이미지(WebP·GIF 등 — 채팅 업로드는 받는다)는 붙이지 않고, 그 수를 UNSUPPORTED_IMAGE_NOTE로
    메시지 끝에 알려 모델이 사용자에게 다시 보내 달라고 하게 한다.

    호출자의 리스트는 절대 건드리지 않는다(항상 사본 반환) — 자비스 루프는 같은
    messages 리스트를 턴마다 재사용하므로, 여기서 제자리 치환하면 한 번 붙인 이미지가
    다음 턴에도 계속 따라가 토큰 여유 계산까지 어긋난다.
    """
    messages = list(messages)
    parts = []
    refused = 0
    for path in image_paths:
        if not os.path.exists(path):
            print(f"⚠️ 이미지 파일 없음: {path}")
            continue
        try:
            parts.append(_encode_image_part(path))
            print(f"📷 [이미지 첨부] {path}")
        except UnsupportedImage:
            refused += 1
            print(f"⚠️ 이미지 형식이 JPEG·PNG가 아니라 붙이지 않음: {path}")
        except Exception as e:
            print(f"⚠️ 이미지 파일 열기 실패 ({path}): {e}")
    if not parts and not refused:
        return messages
    note = UNSUPPORTED_IMAGE_NOTE.format(count=refused) if refused else ""
    for i in range(len(messages) - 1, -1, -1):
        if messages[i]["role"] == "user":
            messages[i] = dict(messages[i])
            text = messages[i]["content"]
            if parts:
                tail = [{"type": "text", "text": note}] if note else []
                messages[i]["content"] = parts + [{"type": "text", "text": text}] + tail
            else:
                messages[i]["content"] = f"{text}\n\n{note}" if text else note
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
    # _purpose는 호출별 토큰 로그의 용도 표시(보고서 P10) — 와이어로 나갈 때 _post_checked가 뺀다.
    return {"model": client.LLAMA_SERVER_MODEL, "messages": [{"role": "user", "content": content}],
            "stream": False, "max_tokens": 1, "id_slot": slot,
            "chat_template_kwargs": {"enable_thinking": False}, "_purpose": "warmup"}


def warmup_llm() -> None:
    """텍스트(슬롯 0) → 이미지(슬롯 1) 순서로 워밍업. 실패는 경고만 — 기동을 막지 않는다."""
    if not client._provider().capabilities.warmup:
        print("🔥 LLM 워밍업 생략 (API 모드)")
        return
    for with_image in (False, True):
        label = "이미지" if with_image else "텍스트"
        started = time.perf_counter()
        try:
            with client._execution_lock():
                client._call_llama_server(build_warmup_payload(with_image))
            print(f"🔥 LLM 워밍업 완료 ({label}, {time.perf_counter() - started:.1f}s)")
        except Exception as e:
            print(f"⚠️ LLM 워밍업 실패 ({label}, {time.perf_counter() - started:.1f}s): {e}")


def _resolve_max_tokens(p, messages, image_paths: Optional[List[str]], extra_prompt_tokens: int,
                        measured_prompt_tokens: Optional[int], max_response_tokens: Optional[int]) -> int:
    """응답 토큰 상한(max_tokens) 계산 — 컨텍스트 예산에서 프롬프트 몫을 빼고 남는 자리.
    실측(컨텍스트 가드) → 토크나이저 → 문자 수 휴리스틱(자비스/일반) 순으로 폴백한다.
    이미지 인라인 전(문자열 content 상태)에 수행한다."""
    try:
        base_context = int(p.context_tokens())
    except (ValueError, TypeError):
        base_context = 4096

    aligned_context = ((base_context + 255) // 256) * 256
    MIN_RESPONSE_TOKENS = 256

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

    return dynamic_max_tokens


def _finalize_messages(messages, image_paths: Optional[List[str]]) -> list:
    """마지막 user 메시지에 이미지를 인라인한다(있으면). 없으면 messages를 그대로 돌려준다."""
    if image_paths:
        messages = _attach_images(messages, image_paths)
    return messages


def _build_base_payload(p, messages: list, dynamic_max_tokens: int, use_think: bool, id_slot: int,
                        tools: Optional[list], jarvis_turn: bool, json_schema: Optional[dict],
                        grammar: Optional[str]) -> dict:
    """model·messages·stream·max_tokens·chat_template_kwargs·stop·id_slot 기본 7개 키만 담은 payload."""
    return {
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


def _apply_tools_and_grammar(payload: dict, tools: Optional[list], json_schema: Optional[dict],
                             grammar: Optional[str], tool_choice: str = "auto") -> None:
    """json_schema·grammar·tools(+tool_choice)를 payload에 제자리로 얹는다(순서 유지). tool_choice는 보통 auto — 자비스 허위 완료
    가드의 재시도만 required(도구를 부르게 민다, 묶음 S12)."""
    if json_schema:
        payload["json_schema"] = json_schema

    if grammar and not client._grammar_unsupported:
        # llama-server가 grammar를 거부한 뒤(_grammar_unsupported)에는 싣지 않는다 — stop 토큰 선택은 그대로.
        payload["grammar"] = grammar

    if tools:
        payload["tools"] = tools
        payload["tool_choice"] = tool_choice or "auto"


def _apply_lora_fields(payload: dict, p, jarvis_turn: bool, use_lora: bool, lora_off: bool) -> None:
    """자비스 턴·lora_off 요청에 페르소나 LoRA를 scale 0으로 내리는 lora 필드를 얹는다."""
    if ((jarvis_turn and not use_lora) or lora_off) and p.capabilities.lora_toggle:
        # 페르소나 LoRA를 이 요청에만 끈다 — 자비스 턴(부록 A: LoRA 8.0에서는 도구 호출 0/20)과
        # 관찰 호출(스펙 2026-09-08 부록 A: LoRA 8이 저해상도에서 창작을 유발).
        lora_override = _lora_off_adapters()
        if lora_override:
            payload["lora"] = lora_override


def _prepare_llm_payload(messages, image_paths: Optional[List[str]] = None, use_think: bool = False,
                         json_schema: Optional[dict] = None, temperature: Optional[float] = None,
                         id_slot: int = SLOT_CHAT, tools: Optional[list] = None,
                         extra_prompt_tokens: int = 0, jarvis_turn: bool = False,
                         use_lora: bool = False,
                         lora_off: bool = False,  # 요청 단위 강제 해제 — jarvis_turn/use_lora 조합과 무관하게 항상 끈다
                         max_response_tokens: Optional[int] = None,
                         measured_prompt_tokens: Optional[int] = None,
                         grammar: Optional[str] = None,
                         purpose: str = "chat",
                         tool_choice: str = "auto") -> dict:
    """요청 payload 조립 — 컨텍스트 예산·max_tokens 계산·이미지 인라인 포함.
    _execute_llm_request(비스트리밍)와 generate_chat_response_stream(스트리밍)이 공유한다.
    payload는 "stream": False를 기본 포함한다 — 스트리밍 호출자는 이 키를 True로 덮어쓴다.
    purpose(providers.base.PURPOSE_*)는 프로바이더의 transform_payload에 전달된다 — 로컬은 무변환.

    단계: ①_resolve_max_tokens(응답 한도) ②_finalize_messages(이미지 인라인)
    ③_build_base_payload(기본 7키) ④_apply_tools_and_grammar ⑤_apply_lora_fields — 각 단계 사이에
    넘어가는 값은 dynamic_max_tokens·messages·payload 중 1개씩뿐이다."""
    p = client._provider()                      # 한 호출 안에서는 같은 프로바이더만 쓴다(설정 변경 경합 방지)

    dynamic_max_tokens = _resolve_max_tokens(p, messages, image_paths, extra_prompt_tokens,
                                             measured_prompt_tokens, max_response_tokens)
    messages = _finalize_messages(messages, image_paths)
    payload = _build_base_payload(p, messages, dynamic_max_tokens, use_think, id_slot, tools,
                                  jarvis_turn, json_schema, grammar)
    _apply_tools_and_grammar(payload, tools, json_schema, grammar, tool_choice)
    _apply_lora_fields(payload, p, jarvis_turn, use_lora, lora_off)

    # temperature 미지정(None) 시에는 키를 넣지 않아 llama-server 기동 기본값을 그대로 쓴다.
    # 관찰 모드는 낮은 온도를 명시적으로 넘겨 화면에 없는 디테일 작화를 억제한다.
    if temperature is not None:
        payload["temperature"] = temperature

    out = p.transform_payload(payload, purpose)
    # _purpose는 내부 표식 — own_transport의 complete/stream(기본 무변환 transform을 써도 purpose를 되찾는 안전판)과
    # 사용량 원장·호출별 토큰 로그(client._log_timings, 보고서 P10)가 읽는다. 로컬도 싣는다 — 와이어로 나갈 때는
    # _post_checked가 빼므로 llama-server가 받는 본문은 그대로다.
    return {**out, "_purpose": purpose}
