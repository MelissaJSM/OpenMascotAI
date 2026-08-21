"""수동 실행 스크립트: llama-server가 json_schema(구조화 출력)를 존중하는지 확인.

사용법 (LLM 서버가 떠 있는 상태에서, 프로젝트 루트 기준):
    python tests/manual_observe_schema_check.py                # 텍스트만
    python tests/manual_observe_schema_check.py 스크린샷.jpg    # 이미지 포함 (실전과 동일 경로)

성공 기준: RAW 출력이 곧바로 json.loads 가능하고 observation/speak 키가 있어야 한다.
실패 시: 계획 Task 6 Step 3의 grammar 폴백을 Core/LlamaCpp/server_args.py에 적용한다.
"""
import base64
import json
import sys

import requests

URL = "http://127.0.0.1:3982/v1/chat/completions"

# Core/ai/llm_prompts.OBSERVE_JSON_SCHEMA와 동기 유지 (standalone 스크립트라 import 대신 사본 사용)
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

messages = [
    {"role": "system", "content": "화면을 관찰하고 JSON으로만 응답하십시오."},
    {"role": "user", "content": "[지금까지의 관찰 메모]\n없음\n\n현재 상황을 관찰해 JSON으로 응답하십시오."},
]

# 이미지 첨부: Core/ai/llm_handler.py의 _attach_images와 동일하게 마지막 user 메시지의
# content를 [이미지 parts..., 텍스트 part]로 바꾼다 (base64 data URI 인라인).
if len(sys.argv) > 1:
    image_path = sys.argv[1]
    with open(image_path, "rb") as f:
        b64 = base64.b64encode(f.read()).decode("utf-8")
    image_part = {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}}
    for i in range(len(messages) - 1, -1, -1):
        if messages[i]["role"] == "user":
            messages[i]["content"] = [image_part, {"type": "text", "text": messages[i]["content"]}]
            break

payload = {
    "model": "manual-check",
    "messages": messages,
    "max_tokens": 256,
    "chat_template_kwargs": {"enable_thinking": False},
    "json_schema": OBSERVE_JSON_SCHEMA,
}

resp = requests.post(URL, json=payload, timeout=120)
resp.raise_for_status()
content = resp.json()["choices"][0]["message"]["content"]
print("RAW:", content)
parsed = json.loads(content)  # 여기서 예외가 나면 json_schema 미존중
assert "observation" in parsed and "speak" in parsed
print("✅ json_schema 존중 확인:", parsed)
