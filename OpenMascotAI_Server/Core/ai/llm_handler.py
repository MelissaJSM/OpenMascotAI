# Core/ai/llm_handler.py
import os
import time
import base64
import threading
import requests
import re
from datetime import datetime
from typing import List, Optional
from enum import IntEnum
import pytz

from Core.ai.rag_search import preprocess_webrag
from Core.ai import intent_router
from Core.db.sql import DatabaseManager
from transformers import AutoTokenizer
import Core.runtime.server_config as server_config

LLAMA_SERVER_URL = os.environ.get("LLAMA_SERVER_URL", "http://127.0.0.1:3982")
LLAMA_SERVER_MODEL = os.environ.get("LLAMA_SERVER_MODEL", "lucia_gemma-4_31b_8_0")

# 일반 응답/요약 요청 공통 stop 토큰. 모델 스페셜 토큰이 그대로 새어나오는 것을 막는다.
LLM_STOP_TOKENS = ["<end_of_turn>", "<eos>", "<|endoftext|>", "user:", "<turn|>", "<|turn>", "<|/think|>", "<|tool_response>"]

# llama-server KV 슬롯 고정 (요청 payload의 id_slot). 슬롯을 지정하지 않으면 서버가
# "앞부분이 가장 비슷한 슬롯"을 고르는데, 관찰 프롬프트는 채팅과 페르소나를 공유해
# 채팅 슬롯을 재사용하며 히스토리 KV를 덮어썼다 (실측 2026-08-21: 채팅 +2.3~3.0s,
# 관찰 +2.2~2.7s). 채팅은 슬롯 0 단독, 나머지는 슬롯 1 공유 — 슬롯별 독립 KV
# (--no-kv-unified, server_args)라야 보존된다. 상한은 server_args.LLM_N_SLOTS(-np).
SLOT_CHAT = 0      # 채팅 단독 — 프롬프트가 가장 길어 캐시 가치 최대
SLOT_OBSERVE = 1   # 화면 관찰(이미지 포함)
SLOT_SUMMARY = 1   # 롤링 요약(백그라운드, 드묾) — 관찰과 공유
SLOT_MISC = 1      # 알림·피드백(드물고 짧음) — 관찰과 공유

model_lock = threading.Lock()
db_manager = DatabaseManager()


class InputTypeValue(IntEnum):
    CHAT = 0
    FEEDBACK = 3
    OBSERVE = 4  
    NOTIFICATION = 5  # 🔔 알림 반응 모드 (웹 검색/RAG 강제 스킵용) 추가!


GLOBAL_TOKENIZER = None


def init_tokenizer():
    global GLOBAL_TOKENIZER
    if GLOBAL_TOKENIZER is None:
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


def _call_llama_server(payload: dict) -> dict:
    url = LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"
    timeout = getattr(server_config.LLM, "TIMEOUT", 120)
    resp = requests.post(url, json=payload, headers=_llm_auth_headers(), timeout=timeout)
    resp.raise_for_status()
    return resp.json()


def check_llm_backend_status() -> dict:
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


def _build_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, summary=""):

    tz = pytz.timezone("Asia/Seoul")
    now = datetime.now(tz).strftime("%Y-%m-%d %H:%M:%S")

    rag_context = ""
    # 검색 여부/카테고리는 KoELECTRA 라우터가 단독 판정한다 (키워드 필터 없음).
    # 라우터는 텍스트 전용 모델이므로 이미지 입력 시에는 태우지 않고 검색을 생략한다.
    if not has_image:
        route = intent_router.classify(user_input)
        label = route.get("label", "chat")
        if label != "chat":
            search_result = preprocess_webrag(
                question=user_input,
                search_query=user_input,
                category=label,
                max_results_search=3,
            )
            rag_context = search_result.get("best_text", "")

    if emotion and emotion.strip():
        emotion_prompt = f" 현재 대화하는 사람의 감정 상태는 {emotion} 입니다. 이를 고려하여 반응하세요."
    else:
        emotion_prompt = ""
        
    time_prompt = f"현재 시간은 {now} 입니다. 시간 정보가 필요하면 이 시간을 참고해서 대화 하십시오."
    
    user_info_str = ""
    if user_info:
        user_name = user_info.get("name", server_config.LLM.LLM_USER_NAME)
        user_gender = "남성" if user_info.get("gender") == "Man" else "여성"
        user_birthday = user_info.get("birth_date", "비공개")

        user_info_str = f"""
    ### [대화 하고있는 상대방 {server_config.LLM.LLM_USER_NAME}님에 대한 인적 정보]
    - **성함(혹은 닉네임):** {user_name}
    - **성별:** {user_gender}
    - **생년월일:** {user_birthday}
    \n\n"""

    # 1. 루시아의 기본 자아(페르소나) 호출
    base_system_content = server_config.LLM.LLM_CHAT_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)

    # 2. 시스템 프롬프트는 턴이 바뀌어도 내용이 그대로인 부분만 남긴다.
    #    llama.cpp(llama-server)는 이전 호출과 겹치는 프리픽스만큼 KV 캐시를 재사용하는데,
    #    시간/감정/RAG처럼 매 턴 값이 바뀌는 내용이 맨 앞 system 메시지에 섞여 있으면
    #    첫 메시지부터 프리픽스가 어긋나 history를 포함한 프롬프트 전체가 매번
    #    재계산된다. 그래서 이 값들은 아래에서 마지막 user 메시지 쪽으로 옮기고,
    #    system과 history는 턴이 바뀌어도 그대로 유지되도록 한다.
    final_system_content = f"{base_system_content}{user_info_str}"

    # 장기기억(롤링 요약) 주입: 요약은 트리밍 턴에만 바뀌므로 system에 넣어도
    # 평상시 턴에는 KV 캐시 프리픽스가 유지된다.
    if summary:
        final_system_content += f"\n\n[과거 대화 요약]\n{summary}"

    # 3. 최종 시스템 메시지 생성
    messages = [{"role": "system", "content": final_system_content}]

    # 4. 과거 대화 기록 삽입
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    elif isinstance(history_log, str) and history_log:
        messages.append({"role": "user", "content": f"[과거 대화 요약]\n{history_log}"})

    # 5. 턴마다 바뀌는 정보(시간/감정/RAG)는 system이 아니라 현재 사용자 메시지에 붙인다.
    dynamic_notes = f"{time_prompt}{emotion_prompt}"
    if rag_context and "검색 결과가 없습니다" not in rag_context:
        # 검색 지시문(포맷)을 불러옵니다.
        rag_instruction = server_config.LLM.LLM_RAG_SEARCH_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
        # 💡 중요: 지시문(rag_instruction)뿐만 아니라 실제 검색 데이터(rag_context)도 함께 넣어주어야 합니다!
        dynamic_notes += f"\n\n[실시간 네트워크 참고 정보]\n{rag_context}\n\n[검색 관련 지시사항]\n{rag_instruction}"
        print(f"🔍 [RAG 모드] 기본 페르소나 + 검색 데이터({len(rag_context)} chars) 적용 완료")
    else:
        print(f"💬 [일반 모드] 순수 기본 페르소나 적용 (검색 결과 없음)")

    final_user_content = f"[참고 정보]\n{dynamic_notes}\n\n[사용자 메시지]\n{user_input}"

    # 6. 현재 사용자 질문 추가
    messages.append({"role": "user", "content": final_user_content})

    return messages
    

def _build_feedback_messages(feedback_input, log_id):
    feedback_data = db_manager.feedback_call(log_id)
    formatted_input = f"질문: {feedback_data['user']}\n모델의 응답 : {feedback_data['assistant']}\n피드백: {feedback_input}"
    system_content = server_config.LLM.LLM_FEEDBACK_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
    
    return [{"role": "system", "content": system_content}, {"role": "user", "content": formatted_input}]


# 관찰 모드 구조화 출력 스키마: llama-server의 json_schema 파라미터로 전달되어
# grammar 변환을 거쳐 출력이 문법 수준에서 강제된다.
OBSERVE_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "observation": {"type": "string"},
        "speak": {"type": "boolean"},
        "utterance": {"type": "string"},
    },
    "required": ["observation", "speak"],
    "additionalProperties": False,
}


def _build_observe_messages(user_input, history_log=None):
    """관찰 모드: 페르소나를 유지한 채 단일 호출로 관찰 메모 갱신 + 발화 판단 + 대사
    생성을 모두 처리한다. history_log에는 캐릭터의 최근 관찰 발화가 assistant 턴으로
    들어와, 반복 회피가 외부 카운터가 아닌 자연스러운 대화 맥락으로 동작한다."""
    persona = server_config.LLM.LLM_CHAT_FORMAT.format(
        userName=server_config.LLM.LLM_USER_NAME,
        characterName=server_config.LLM.LLM_CHARACTER_NAME,
    )
    observe_instruction = (
        "\n\n[관찰 모드 지침]\n"
        f"당신은 지금 {server_config.LLM.LLM_USER_NAME}님의 컴퓨터 화면을 옆에서 지켜보고 있습니다.\n"
        "1. 첨부된 스크린샷과 [지금까지의 관찰 메모]를 비교해, 다음 관찰 때 맥락이 이어지도록 "
        "현재 상황을 'observation'에 한두 문장으로 갱신해 서술하십시오. "
        "화면에 실제로 보이는 것만 서술하고, 명확히 보이지 않는 프로그램 이름·작업 종류·상황은 "
        "추측해서 지어내지 마십시오. 무엇인지 불분명하면 단정하지 말고 보이는 그대로만 "
        "(예: '코드 편집기와 터미널 로그가 보임') 적으십시오.\n"
        "2. 말을 걸 가치가 있는 새로운 변화나 흥미로운 상황일 때만 'speak'를 true로 하십시오. "
        "사소한 변화라면 false입니다.\n"
        "3. 'speak'가 true면 'utterance'에 캐릭터로서 할 말을 한국어 한 문장으로 쓰십시오.\n"
        "4. 대화 기록에 있는 당신의 최근 발언과 의미가 겹치는 말은 하지 마십시오. "
        "겹치면 'speak'를 false로 하십시오.\n"
        "5. 다음 JSON 필드를 채우십시오: observation(문자열), speak(불리언), utterance(문자열, speak=true일 때만).\n"
    )
    messages = [{"role": "system", "content": persona + observe_instruction}]
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    messages.append({"role": "user", "content": user_input})
    return messages


# 🔔 새로 추가된 알림 전용 메시지 빌더 (RAG 스킵)
def _build_notification_messages(user_input, emotion, user_info=None):
    tz = pytz.timezone("Asia/Seoul")
    now = datetime.now(tz).strftime("%Y-%m-%d %H:%M:%S")

    user_info_str = ""
    if user_info:
        # 각 정보가 없을 경우를 대비해 기본값(Default)을 설정해두면 더 안전해요!
        user_name = user_info.get("name", server_config.LLM.LLM_USER_NAME)
        user_gender = "남성" if user_info.get("gender") == "Man" else "여성"
        user_birthday = user_info.get("birth_date", "비공개")

        # 루시아의 시스템 프롬프트에 들어갈 서사적인 문구로 구성
        user_info_str = f"""
    ### [대화 하고있는 상대방  {server_config.LLM.LLM_USER_NAME}님에 대한 인적 정보 (상대방이 누군지 반드시 인지해주세요!)]
    - **성함(혹은 닉네임):** {user_name}
    - **성별:** {user_gender}
    - **생년월일:** {user_birthday}
    \n\n"""

    # RAG 검색 결과를 넣지 않고 페르소나만 깔끔하게 넣습니다.
    base_system_content = server_config.LLM.LLM_CHAT_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
    final_system_content = f"{user_info_str}{base_system_content}"

    return [{"role": "system", "content": final_system_content}, {"role": "user", "content": user_input}]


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


def _encode_image_part(path: str) -> dict:
    """이미지 파일을 OpenAI content part(base64 data URI)로 변환한다."""
    with open(path, "rb") as f:
        b64 = base64.b64encode(f.read()).decode("utf-8")
    return {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}}


def _attach_images(messages: list, image_paths: List[str]) -> list:
    """마지막 user 메시지의 content를 [이미지 parts..., 텍스트 part]로 바꾼다.

    구 FastAPI 서버가 하던 multipart→content parts 변환을 클라이언트로 이관한 것.
    유효한 이미지가 하나도 없으면 메시지를 그대로 돌려준다(텍스트 전용 요청).
    """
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


def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None, id_slot: int = SLOT_CHAT):
    try:
        base_context = int(getattr(server_config.LLM, "CONTEXT", 4096))
    except (ValueError, TypeError):
        base_context = 4096

    aligned_context = ((base_context + 255) // 256) * 256
    MIN_RESPONSE_TOKENS = 256

    # 토큰 계산은 이미지 인라인 전(문자열 content 상태)에 수행한다
    if GLOBAL_TOKENIZER:
        prompt_text = " ".join([m["content"] for m in messages])
        prompt_tokens = len(GLOBAL_TOKENIZER.encode(prompt_text))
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
        dynamic_max_tokens = int(aligned_context * (0.3 if image_paths else 0.7))
        dynamic_max_tokens = max(dynamic_max_tokens, MIN_RESPONSE_TOKENS)
        print(f"📊 [토크나이저 미탑재 폴백] 응답 한도: {dynamic_max_tokens}")

    if image_paths:
        messages = _attach_images(messages, image_paths)

    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": dynamic_max_tokens,
        "chat_template_kwargs": {"enable_thinking": use_think},
        "stop": LLM_STOP_TOKENS,
        "id_slot": id_slot,   # 종류별 KV 슬롯 고정 (SLOT_*)
    }

    if json_schema:
        payload["json_schema"] = json_schema

    # temperature 미지정(None) 시에는 키를 넣지 않아 llama-server 기동 기본값을 그대로 쓴다.
    # 관찰 모드는 낮은 온도를 명시적으로 넘겨 화면에 없는 디테일 작화를 억제한다.
    if temperature is not None:
        payload["temperature"] = temperature

    print(f"🚀 LLM 요청 시작 (Model: {LLAMA_SERVER_MODEL} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    try:
        with model_lock:
            response = _call_llama_server(payload)

        choice = response["choices"][0]
        message = choice["message"]
        result = (message.get("content") or "").strip()
        if not result:
            # Gemma4는 reasoning이 max_tokens를 먼저 소진해 content가 빌 수 있다
            print(f"⚠️ content가 비어 있습니다 (finish_reason={choice.get('finish_reason')}) "
                  f"— reasoning이 응답 토큰을 소진했을 수 있습니다.")
        result = _strip_reasoning_tags(result)
        print(f"🔹 LLM 응답: {result}")
        return result

    except (KeyError, IndexError, TypeError) as e:
        print(f"❌ LLM 응답 파싱 오류: {e}")
        if 'response' in locals(): print(f"Raw Response: {response}")
        raise


def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, user_info: dict = None, use_think: bool = False, summary: str = ""):
    
    # 🟢 [1] 관찰 모드: 페르소나 단일 호출 + grammar 강제 JSON
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE)

    # 🟡 [2] 채팅 모드 (RAG 포함)
    elif inputType == InputTypeValue.CHAT:
        has_image = bool(image_paths)
        messages = _build_chat_messages(user_input, recent_conversation, emotion, user_info, has_image=has_image, summary=summary)
        print("💬 일반 대화 처리 (Legacy RAG 결합)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT)

    # 🔵 [3] 피드백 모드
    elif inputType == InputTypeValue.FEEDBACK:
        messages = _build_feedback_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC)

    # 🟠 [4] 알림 모드 (새로 추가)
    elif inputType == InputTypeValue.NOTIFICATION:
        messages = _build_notification_messages(user_input, emotion, user_info)
        print("🔔 알림 반응 처리 (웹 검색 스킵 적용됨)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC)

    else:
        print(f"❌ 알 수 없는 inputType: {inputType}")
        return None


def run_summary_request(messages, max_tokens: int) -> str:
    """롤링 요약 전용 LLM 호출. 페르소나 억제를 위해 think 끔 + 낮은 temperature."""
    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": int(max_tokens),
        "temperature": 0.2,
        "chat_template_kwargs": {"enable_thinking": False},
        "stop": LLM_STOP_TOKENS,
        "id_slot": SLOT_SUMMARY,
    }
    with model_lock:
        response = _call_llama_server(payload)
    content = (response["choices"][0]["message"].get("content") or "").strip()
    return _strip_reasoning_tags(content)