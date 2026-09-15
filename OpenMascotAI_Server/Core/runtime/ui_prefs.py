# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/ui_prefs.py
# 관리 패널(웹 UI) 언어 — DB 파일 옆 작은 JSON(data/ui_prefs.json). 스펙 2026-09-15 ui-i18n §5-4.
# serverSettings(설정 적용·재시작 흐름, 3중 드리프트 가드)와 분리해 언어 변경이 메인 서버 재시작을 부르지 않게 하고,
# 창 제목(openmascotai.py)이 DB 초기화 없이 읽을 수 있게 한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import tempfile
import threading

import Core.runtime.server_config as server_config

LANGUAGES = ("ko", "en")
_lock = threading.Lock()


def prefs_path() -> str:
    return os.path.join(os.path.dirname(server_config.DB_PATH), "ui_prefs.json")


def get_language() -> str:
    """"ko"·"en" 또는 ""(미정·파일 없음·손상·알 수 없는 값)."""
    try:
        with open(prefs_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return ""
    lang = data.get("language") if isinstance(data, dict) else None
    return lang if lang in LANGUAGES else ""


def effective_language() -> str:
    """화면에 적용할 언어. 저장값이 있으면 그것, 없으면 기존 설치는 "ko"·새 설치는 ""(브라우저 언어가 정한다).

    기존 설치 판정 = DB 파일이 이미 있다(스펙 2026-09-15 ui-i18n §9). 지금까지 한국어 패널을 써 온 설치본이
    업데이트만으로 영어로 바뀌면 안 되고, 진짜 첫 설치에서만 브라우저 언어가 정하게 한다.
    """
    lang = get_language()
    if lang:
        return lang
    return "ko" if os.path.exists(server_config.DB_PATH) else ""


def set_language(lang: str) -> None:
    """원자적 교체(임시 파일 → os.replace). 알 수 없는 값은 ValueError."""
    if lang not in LANGUAGES:
        raise ValueError(f"unknown ui language: {lang!r}")
    path = prefs_path()
    folder = os.path.dirname(path)
    with _lock:
        os.makedirs(folder, exist_ok=True)
        fd, tmp = tempfile.mkstemp(dir=folder, prefix=".ui_prefs.", suffix=".tmp")
        try:
            with os.fdopen(fd, "w", encoding="utf-8") as f:
                json.dump({"language": lang}, f)
            os.replace(tmp, path)
        except BaseException:
            try:
                os.unlink(tmp)
            except OSError:
                pass
            raise
