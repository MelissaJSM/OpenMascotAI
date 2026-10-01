# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/asr.py
# 음성인식(Qwen3-ASR) 모델 레지스트리 · llama-server 호출 · 출력 파서.
# 인스턴스 기동은 Core/manager/supervisor_launch.py(_start_asr), HTTP 판정은
# Core/server/app.py(/asr)가 담당한다 — 이 모듈은 순수 유틸만 둔다.
# ASR llama-server는 기동마다 감독자가 만든 키(--api-key)를 요구한다 — 메인 env의 ASR_API_KEY를 Bearer 헤더로 보낸다.
# EN: Qwen3-ASR helpers — HF repo/file registry, model paths, the HTTP transcribe call to the ASR
#     llama-server, readiness probe and output parser. Launched by manager/supervisor_launch.py,
#     used by the /asr route in server/app.py. Requests carry the per-launch ASR_API_KEY as a Bearer token.
# ──────────────────────────────────────────────────────────────────────────────
import base64
import os
import re

import requests

import Core.runtime.server_config as server_config

# HF 리포 및 파일명 — 스모크 테스트(2026-08-13)에서 실측 검증된 조합
ASR_REPOS = {
    "0.6b": "ggml-org/Qwen3-ASR-0.6B-GGUF",
    "1.7b": "ggml-org/Qwen3-ASR-1.7B-GGUF",
}
_MODEL_FILES = {
    "0.6b": ("Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf"),
    "1.7b": ("Qwen3-ASR-1.7B-Q8_0.gguf", "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf"),
}

# 출력 형식: "language Korean<asr_text>텍스트" — 태그 앞뒤 공백 허용, 본문은 개행 포함
_OUTPUT_RE = re.compile(r"language\s+(\w+)\s*<asr_text>(.*)", re.DOTALL)

TRANSCRIBE_TIMEOUT = 15  # 초 — 스펙 확정값

# 감독자가 기동마다 넘기는 ASR 키의 env 이름(Core/manager/supervisor_launch.ASR_KEY_ENV와 같다)
KEY_ENV = "ASR_API_KEY"

# 전사 토큰 상한 — 30초 발화의 정상 전사는 수백 토큰이면 충분하다.
# 모델이 반복 루프(환각)에 빠졌을 때 15초 타임아웃까지 GPU를 태우지 않고
# 즉시 잘라내는 백스톱. 잘린 반복 텍스트는 하류 판정/필터가 걸러낸다.
TRANSCRIBE_MAX_TOKENS = 512


def model_files(model: str) -> tuple:
    """(model_gguf, mmproj_gguf) 파일명. 미지원 모델명은 0.6b로 폴백."""
    return _MODEL_FILES.get(model, _MODEL_FILES["0.6b"])


def model_dir(model: str) -> str:
    """모델 저장 폴더: Models/Asr/<model>"""
    return os.path.join(server_config.DOWNLOAD_DIR, "Asr", model)


def model_paths(model: str) -> tuple:
    """(모델 절대경로, mmproj 절대경로)"""
    d = model_dir(model)
    m, mm = model_files(model)
    return os.path.join(d, m), os.path.join(d, mm)


def parse_asr_output(content: str) -> tuple:
    """(감지 언어, 텍스트). 형식 이탈·빈 입력은 ("", "") — 호출부가 무음 취급한다."""
    if not content:
        return "", ""
    match = _OUTPUT_RE.search(content)
    if not match:
        return "", ""
    return match.group(1), match.group(2).strip()


def _auth_headers() -> dict:
    """기동 키(ASR_API_KEY env)를 Authorization: Bearer 헤더로 — 키가 없으면(감독자 밖) 빈 dict."""
    key = os.environ.get(KEY_ENV, "")
    return {"Authorization": f"Bearer {key}"} if key else {}


def transcribe(wav_bytes: bytes) -> str:
    """ASR llama-server에 WAV를 보내고 원문 content를 돌려준다. 실패는 예외 전파."""
    b64 = base64.b64encode(wav_bytes).decode("ascii")
    url = (f"http://{server_config.PORTS.ASR_HOST}:"
           f"{server_config.PORTS.ASR_PORT}/v1/chat/completions")
    resp = requests.post(url, json={
        "messages": [{"role": "user", "content": [
            {"type": "input_audio",
             "input_audio": {"data": b64, "format": "wav"}},
        ]}],
        "temperature": 0,
        "max_tokens": TRANSCRIBE_MAX_TOKENS,
    }, timeout=TRANSCRIBE_TIMEOUT, headers=_auth_headers())
    resp.raise_for_status()
    return resp.json()["choices"][0]["message"]["content"]


def is_ready() -> bool:
    """ASR llama-server /health 200 여부 (모델 로드 완료 판정). /health는 키 없이도 답하지만 키를 같이 보낸다."""
    try:
        r = requests.get(
            f"http://{server_config.PORTS.ASR_HOST}:"
            f"{server_config.PORTS.ASR_PORT}/health", timeout=2, headers=_auth_headers())
        return r.status_code == 200
    except requests.RequestException:
        return False
