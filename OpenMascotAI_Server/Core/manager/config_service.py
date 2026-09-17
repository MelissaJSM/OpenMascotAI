# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/config_service.py
# GPU 구성 검증 (GET /api/config의 gpu_valid 판정).
# 설정 단일화(2026-08-07): config.json 입출력(load_config/save_config)은 S2에서,
# DB 행 정규화(normalize_db_row·DB_TO_CONFIG)는 fetch 라우트와 함께 S3에서 소멸 —
# 저장은 sql_settings.save_command, 로드는 server_config가 DB에서 직접 한다
# (DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나).
# 지금 남은 것은 검증 3종 — GPU 구성(validate_gpu_config)·TTS 참조 음성(validate_ref_audio)·
# API 모드 설정(validate_api_settings). 전부 routes/config.py의 GET/PUT /api/config가 부른다.
# EN: Validation helpers for the config routes — saved-vs-current GPU layout, per-emotion TTS
#     reference audio (wav length/language/text), and API-mode settings. Called from routes/config.py;
#     config load/save itself lives in server_config and db_service.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os
import wave

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import ui_fields, ui_text

logger = logging.getLogger("system.manager.config")


def validate_gpu_config(saved_gpus: list, current_gpus: list) -> bool:
    """저장된 GPU 구성과 현재 시스템이 일치하는지 (Ui/config_binding.py 줄 79~91 이식)."""
    if not saved_gpus or len(saved_gpus) != len(current_gpus):
        return False
    for i, saved in enumerate(saved_gpus):
        current = current_gpus[i]
        if (saved.get("name") != current["gpu_name"]
                or saved.get("total_mb") != current["gpu_total"]
                or saved.get("index") != current["gpu_id"]):
            logger.warning(f"GPU 변경 감지: 저장됨={saved.get('name')}, 현재={current['gpu_name']}")
            return False
    return True


# ── TTS 감정별 참조 음성 검증 (PUT /api/config 전처리) ──────────────────────
REF_AUDIO_MIN_SEC = 3.0     # GPT-SoVITS 권장 참조 길이 하한
REF_AUDIO_MAX_SEC = 10.0    # 상한 — 벗어나면 거부가 아니라 경고


def _wav_duration(path: str):
    """WAV 길이(초). 읽지 못하면 None.

    venv에 soundfile이 있으면 그걸 쓴다(float/확장 포맷도 읽음). 없으면 표준 wave.
    """
    try:
        import soundfile  # 선택 의존 — Lib/GptSoVits 환경에는 있고 최소 설치엔 없을 수 있다
    except Exception:     # ImportError 또는 libsndfile 로드 실패(OSError) — wave로 폴백
        soundfile = None
    if soundfile is not None:
        try:
            info = soundfile.info(path)
            return float(info.duration) if info.samplerate else None
        except Exception:
            return None
    try:
        with wave.open(path, "rb") as w:
            rate = w.getframerate()
            return (w.getnframes() / rate) if rate else None
    except (wave.Error, EOFError, OSError):
        return None


def _ref_msg(key, reason) -> dict:
    """"참조 음성[감정키]: 사유" 한 건 — 사유는 중첩 템플릿(웹 ref_audio.js가 args[0]으로 행을 찾고 args[1]을 번역)."""
    return ui_fields("msg", "참조 음성[{0}]: {1}", key, reason)


def validate_ref_audio(overrides) -> tuple[list[dict], list[dict]]:
    """감정별 참조 음성 덮어쓰기 검증 → (errors, warnings). 각 원소는 ui_fields("msg", …) 딕셔너리.

    errors가 하나라도 있으면 호출부는 저장을 거부한다(400). warnings는 저장은 하되
    사용자에게 알린다. 메시지는 전부 "참조 음성[감정키]: 사유" 형식 — UI가 감정키로
    행을 찾아 옆에 표시한다(템플릿이 있으면 msg_i18n args로, 구 응답은 원문 파싱).
    """
    errors, warnings = [], []
    if isinstance(overrides, str):          # DB 저장 형태(JSON 문자열)도 받는다 — _apply와 동일
        try:
            overrides = json.loads(overrides) if overrides.strip() else {}
        except ValueError:
            return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES: JSON을 해석할 수 없습니다")], []
    if not isinstance(overrides, dict):
        return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다")], []
    for key, item in overrides.items():
        if key not in server_config.TTS_EMOTION_KEYS:
            errors.append(_ref_msg(key, ui_text("알 수 없는 감정 키입니다")))
            continue
        if not isinstance(item, dict):
            errors.append(_ref_msg(key, ui_text("항목 형식이 잘못되었습니다")))
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(_ref_msg(key, ui_text("지원하지 않는 대사 언어 '{0}' (ko/ja/en/zh)", lang)))
        path = str(item.get("path") or "")
        if not path:
            errors.append(_ref_msg(key, ui_text("파일 경로가 비어 있습니다")))
            continue
        if not os.path.isfile(path):
            errors.append(_ref_msg(key, ui_text("파일이 없습니다 — {0}", path)))
            continue
        if not path.lower().endswith(".wav"):
            errors.append(_ref_msg(key, ui_text(".wav 파일만 지원합니다 — {0}", os.path.basename(path))))
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(_ref_msg(key, ui_text("WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}",
                                                os.path.basename(path))))
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(_ref_msg(key, ui_text("길이 {0}초 — 권장 {1}~{2}초를 벗어나 품질이 떨어질 수 있습니다",
                                                  f"{duration:.1f}", f"{REF_AUDIO_MIN_SEC:.0f}",
                                                  f"{REF_AUDIO_MAX_SEC:.0f}")))
        if not str(item.get("text") or "").strip():
            warnings.append(_ref_msg(key, ui_text("대사가 비어 있습니다 — 참조 음성의 대사를 넣어야 억양·품질이 좋아집니다")))
    return errors, warnings


def validate_api_settings(merged: dict) -> list[dict]:
    """API 모드 설정 검증(스펙 §8) — 머지된 전체 스냅샷을 받는다. 로컬 모드면 검사하지 않는다.
    errors(ui_fields("msg", …) 딕셔너리)가 하나라도 있으면 호출부는 저장을 거부한다(400, 전역·DB 불변)."""
    if server_config.normalize_provider_mode(merged.get("LLM_PROVIDER_MODE")) != "api":
        return []
    errors: list[dict] = []
    preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
    base_url = str(merged.get("API_BASE_URL") or "").strip()
    if preset == "custom" and not base_url:
        errors.append(ui_fields("msg", "API 설정: 사용자 정의 프리셋은 base_url이 필요합니다"))
    if base_url and not (base_url.startswith("http://") or base_url.startswith("https://")):
        errors.append(ui_fields("msg", "API 설정: base_url은 http:// 또는 https://로 시작해야 합니다"))
    if not str(merged.get("API_MODEL") or "").strip():
        errors.append(ui_fields("msg", "API 설정: 모델 ID가 비어 있습니다 — 연결 테스트 뒤 모델을 고르세요"))
    return errors
