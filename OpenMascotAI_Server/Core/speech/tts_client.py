# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/tts_client.py
# GPT-SoVITS 서버와 통신하여 텍스트를 음성으로 변환(TTS)하는 클라이언트 모듈입니다.
# text_to_speech는 채팅(handlers/chat_support.py)·관찰·알림 핸들러와 기동 워밍업(app.py)이 부른다.
# 감정별 참조 음성은 내장 기본(DEFAULT_REF_AUDIO)과 사용자 지정(TTS.REF_AUDIO_OVERRIDES)을 resolve_ref_audio가 합친다.
# TTS 서버(Core/speech/tts_launcher)는 기동 키를 요구한다 — 감독자가 메인 env에 넣은 TTS_API_KEY를 Bearer 헤더로 보낸다.
# 받은 WAV에는 말 속도(TTS.TTS_SPEED, 보고서 F24)를 적용한다(Core/speech/tts_speed — 1.0이면 그대로). 요청 본문은
# build_payload 하나로 만든다 — 관리 패널 미리듣기(Core/manager/tts_preview, F18)도 같은 본문을 TTS 서버에 보낸다.
# EN: HTTP client for the local GPT-SoVITS TTS server — picks the per-emotion reference audio (user
#     override → bundled default → neutral) and returns WAV bytes with the speaking-speed setting applied. Serialized
#     by tts_lock; called from the chat/observe/notification handlers and the startup warm-up in server/app.py. Sends
#     the per-launch TTS_API_KEY as a Bearer token (required by tts_launcher). build_payload is shared with the panel's
#     reference-audio preview.
# ──────────────────────────────────────────────────────────────────────────────
import os
import threading
import requests
from typing import Optional

# 프로젝트 설정
from Core.runtime.server_config import TTS
from Core.runtime.ui_text import ui_str
from Core.speech import tts_speed

# ──────────────────────────────────────────────────────────────────────────────
# 설정 및 상수
# ──────────────────────────────────────────────────────────────────────────────

# GPT-SoVITS 서버 URL (환경변수 또는 기본값)
TTS_SERVER_URL = os.environ.get("TTS_SERVER_URL", "http://127.0.0.1:4595")
# 감독자가 기동마다 넘기는 TTS 키의 env 이름(Core/speech/tts_launcher.KEY_ENV와 같다)
KEY_ENV = "TTS_API_KEY"

# TTS 요청 동시성 제어용 락 (Lock)
# GPU 부하를 방지하기 위해 한 번에 하나의 TTS 변환만 수행하도록 제한합니다.
tts_lock = threading.Lock()

# 프로젝트 루트 (OpenMascotAI_Server) — 기본 참조 음성 상대 경로의 기준
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

# 감정 한국어 라벨 — UI 표시용 (키 순서는 server_config.TTS_EMOTION_KEYS가 진본). 값은 한국어 그대로 — 웹 t(label)가 번역
EMOTION_LABELS = {"neutral": ui_str("보통"), "happy": ui_str("기쁨"), "sad": ui_str("슬픔"),
                  "angry": ui_str("분노"), "surprise": ui_str("당황")}
_KO_TO_EN = {label: key for key, label in EMOTION_LABELS.items()}

# 감정별 내장 참조 오디오(원샷 프롬프트) 기본값 — 경로·그 음성의 대사·대사 언어.
# 경로는 프로젝트 루트 기준 상대 경로다 (default_ref_audio가 절대 경로로 바꾼다).
# 사용자 지정은 server_config.TTS.REF_AUDIO_OVERRIDES — resolve_ref_audio가 합친다.
DEFAULT_REF_AUDIO = {
    # 1. 보통 (Neutral) - 기본값
    "neutral": {
        "path": "Lib/GptSoVits/Emotions/neutral.wav",
        "text": "ここから先は結果に応じてボイスを選んでいただきます。",
        "lang": "ja"
    },
    # 2. 기쁨 (Happy)
    "happy": {
        "path": "Lib/GptSoVits/Emotions/happy.wav",
        "text": "ふわふわしっぽの5番生あなたの心の一番星",
        "lang": "ja"
    },
    # 3. 슬픔/상처 (Sad)
    "sad": {
        "path": "Lib/GptSoVits/Emotions/sad.wav",
        "text": "今回は残念でしたね。",
        "lang": "ja"
    },
    # 4. 분노 (Angry) — 불안은 맞는 참조 음성이 없어 neutral로 보낸다(emotion/analyzer, 보고서 D16)
    "angry": {
        "path": "Lib/GptSoVits/Emotions/angry.wav",
        "text": "言ったじゃないですか",
        "lang": "ja"
    },
    # 5. 당황 (Surprise)
    "surprise": {
        "path": "Lib/GptSoVits/Emotions/surprise.wav",
        "text": "あーでも無理はダメです",
        "lang": "ja"
    },
}

# 사라진 사용자 지정 파일 경고는 (감정, 경로)당 1회만 — 발화마다 반복 출력하지 않는다
_warned_missing_override: set = set()


def normalize_emotion(emotion) -> str:
    """감정 키 보정 — 영어 키(대소문자 무시)·한글 라벨을 받고, 모르면 neutral."""
    raw = str(emotion or "").strip()
    key = raw.lower()
    if key in DEFAULT_REF_AUDIO:
        return key
    return _KO_TO_EN.get(raw, "neutral")


def default_ref_audio(emotion_key: str) -> dict:
    """내장 기본 참조 음성 — 절대 경로로 변환한 {"path","text","lang"}."""
    cfg = DEFAULT_REF_AUDIO[emotion_key]
    path = cfg["path"]
    if not os.path.isabs(path):
        path = os.path.join(PROJECT_ROOT, path)
    return {"path": path, "text": cfg["text"], "lang": cfg["lang"]}


def resolve_ref_audio(emotion_key: str) -> dict:
    """감정에 쓸 참조 음성을 고른다 → {"path","text","lang","is_default"}.

    우선순위: 사용자 지정(파일 존재 시) → 같은 감정의 내장 기본(파일 존재 시) → neutral 내장 기본.
    사용자 지정 파일이 사라졌으면 경고 1줄 남기고 기본으로 떨어진다.
    """
    key = normalize_emotion(emotion_key)
    overrides = getattr(TTS, "REF_AUDIO_OVERRIDES", {}) or {}
    custom = overrides.get(key)
    if isinstance(custom, dict):
        path = str(custom.get("path") or "")
        if path and os.path.isfile(path):
            return {"path": path, "text": str(custom.get("text") or ""),
                    "lang": str(custom.get("lang") or "ko"), "is_default": False}
        if (key, path) not in _warned_missing_override:
            _warned_missing_override.add((key, path))
            print(f"⚠️ 경고: 사용자 지정 참조 오디오를 찾을 수 없습니다({key}): {path} — 기본값으로 대체합니다.")

    own = default_ref_audio(key)
    if os.path.isfile(own["path"]):
        return {**own, "is_default": True}
    print(f"⚠️ 경고: 참조 오디오 파일을 찾을 수 없습니다: {own['path']}")
    if key != "neutral":
        print("⚠️ 기본(neutral) 참조 오디오로 대체합니다.")
    return {**default_ref_audio("neutral"), "is_default": True}


# ──────────────────────────────────────────────────────────────────────────────
# TTS 변환 함수
# ──────────────────────────────────────────────────────────────────────────────

def _auth_headers() -> dict:
    """기동 키(TTS_API_KEY env)를 Authorization: Bearer 헤더로 — 키가 없으면(감독자 밖 단독 실행) 빈 dict."""
    key = os.environ.get(KEY_ENV, "")
    return {"Authorization": f"Bearer {key}"} if key else {}


def build_payload(text: str, ref: dict, text_lang: str) -> dict:
    """TTS 서버 /tts 요청 본문 — ONNX TTS 서버가 존중하는 파라미터만 보낸다(샘플링·배치 파라미터는 변환 시 그래프에
    고정되어 서버가 무시한다). ref는 {"path","text","lang"}(resolve_ref_audio 결과나 미리듣기 요청의 참조 음성)."""
    return {
        "text": text,
        "text_lang": text_lang,
        "ref_audio_path": ref["path"],
        "prompt_text": ref["text"],
        "prompt_lang": ref["lang"],
        "text_split_method": TTS.TEXT_SPLIT_METHOD,
        "streaming_mode": False,
        "media_type": "wav",
    }


def text_to_speech(text: str, emotion: str = "neutral") -> Optional[bytes]:
    """
    GPT-SoVITS 서버에 텍스트를 보내 음성 데이터(WAV bytes)를 받아옵니다.
    감정(emotion)에 따라 적절한 참조 오디오를 자동으로 선택합니다.

    Args:
        text (str): 음성으로 변환할 텍스트.
        emotion (str, optional): 감정 키워드 (neutral, happy, sad, angry, surprise). 
                                 기본값은 "neutral".

    Returns:
        Optional[bytes]: 생성된 WAV 오디오 바이너리 데이터(말 속도 적용 뒤). 실패 시 None 반환.
    """
    api_url = f"{TTS_SERVER_URL}/tts"

    emotion_key = normalize_emotion(emotion)
    print(f"🗣️ TTS 요청: '{text}' (감정: {emotion} -> {emotion_key})")

    # 감정에 맞는 참조 오디오 — 사용자 지정 → 내장 기본 → neutral 순 (resolve_ref_audio)
    ref = resolve_ref_audio(emotion_key)
    payload = build_payload(text, ref, TTS.TTS_LANGUAGE)

    try:
        # TTS 요청 시 락을 걸어 동시 실행 방지 (GPU 보호)
        with tts_lock:
            response = requests.post(api_url, json=payload, timeout=60, headers=_auth_headers())

        if response.status_code == 200 and response.headers.get('Content-Type') == 'audio/wav':
            # 성공 시 말 속도(F24)를 적용해 반환 — 락 밖에서 한다(다음 문장 합성과 겹쳐도 된다). 1.0이면 그대로.
            return tts_speed.apply_speed(response.content, TTS.TTS_SPEED)
        else:
            print(f"❌ TTS 서버 오류 ({response.status_code}): {response.text}")
            return None

    except requests.exceptions.RequestException as e:
        print(f"❌ TTS 통신 실패: {e}")
        return None


# ──────────────────────────────────────────────────────────────────────────────
# 테스트 코드 (직접 실행 시)
# ──────────────────────────────────────────────────────────────────────────────
if __name__ == '__main__':
    # 테스트용 텍스트 및 감정
    test_text = "안녕하세요? GPT-SoVITS 테스트입니다. 목소리가 잘 들리시나요?"   # loc-ignore — 직접 실행 테스트 합성 문장
    test_emotion = "happy"

    print(f"🧪 TTS 테스트 시작: '{test_text}' ({test_emotion})")
    wav_bytes = text_to_speech(test_text, test_emotion)

    if wav_bytes:
        output_filename = "tts_test_output.wav"
        print(f"✅ 음성 생성 완료! ({len(wav_bytes)} bytes)")
        with open(output_filename, "wb") as f:
            f.write(wav_bytes)
        print(f"💾 파일 저장됨: {output_filename}")
    else:
        print("❌ 음성 생성 실패.")
