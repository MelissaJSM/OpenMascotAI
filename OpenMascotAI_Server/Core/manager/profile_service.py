# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/profile_service.py
# 캐릭터 프로필(보고서 F16 1단계) — 지금 저장된 설정 중 캐릭터 몫(캐릭터 이름·컨셉·컨셉 생성 재료·사용자 호칭·감정별 참조 음성·
# LoRA)을 이름 붙여 저장하고, 불러오면 그 값을 설정에 덮는다. 참조 음성은 경로·대사·언어만 저장한다(파일 복사 없음).
# 불러오기는 쓸 수 없는 값을 건너뛴다: 없는 LoRA 파일이면 LoRA는 그대로 두고, 파일이 없거나 읽을 수 없는 감정의 참조 음성은
# 빼서(그 감정은 기본 목소리) 경고로 알린다 — 그대로 덮으면 다음 [설정 적용]이 참조 음성 검증에서 막히거나 서버가 LoRA 파일
# 검증에서 못 뜬다. 없는 LoRA의 경고(기본 화면 — 사이드바 알림)에는 확장자를 뺀 파일 이름만, 전체 경로는 System 로그에 남긴다.
# API 키·접속 토큰은 설정 스냅샷에 없으므로 프로필에도 들어가지 않는다.
# 부르는 곳: Core/manager/routes/character.py(목록·저장·불러오기·삭제 API). DB는 Core/db/sql_profiles(DatabaseManager 믹스인).
# 전부 동기 함수 — 라우트가 asyncio.to_thread로 부른다(DB·디스크).
# EN: Character profiles — save the character-related part of the saved settings under a name and load it back
#     onto the settings. Reference audio is stored as path/text/lang only. Loading skips a missing LoRA file and
#     unusable reference-audio entries with warnings. Used by routes/character.py; storage is Core/db/sql_profiles.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os
import re

import Core.runtime.server_config as server_config
from Core.db.sql_profiles import JSON_FIELDS, PROFILE_FIELDS
from Core.manager import config_service
from Core.runtime.ui_text import ui_fields, ui_of

logger = logging.getLogger("system.manager.profiles")

PROFILE_NAME_MAX = 40          # 프로필 이름 글자 수 상한(앞뒤 공백 제외)
CONCEPT_PREVIEW_CHARS = 80     # 목록에 보일 컨셉 앞부분 글자 수


def lora_file_label(path: str) -> str:
    """캐릭터 말투(LoRA) 경로 → 화면에 보일 파일 이름 — 폴더를 떼고(/·\\ 둘 다) 확장자(.lora.gguf, 아니면 마지막 확장자)를 뺀다.
    웹 js/lora_names.js가 직접 넣은 파일에 쓰는 이름과 같은 꼴이다. 전체 경로는 기본 화면에 내지 않는다."""
    name = re.split(r"[\\/]", str(path or "").strip())[-1]
    if name.lower().endswith(".lora.gguf"):
        return name[:-len(".lora.gguf")]
    return os.path.splitext(name)[0] or name


def clean_name(raw):
    """요청의 프로필 이름 → (앞뒤 공백을 뗀 이름, None) 또는 (None, 거부 사유 ui_fields("msg", …)).
    문자열·1~40자·제어 문자(줄바꿈·탭 등) 없음."""
    if not isinstance(raw, str) or not raw.strip():
        return None, ui_fields("msg", "프로필 이름을 적어 주세요")
    name = raw.strip()
    if len(name) > PROFILE_NAME_MAX:
        return None, ui_fields("msg", "프로필 이름은 {0}자까지 쓸 수 있습니다", PROFILE_NAME_MAX)
    if any(ord(ch) < 32 or ord(ch) == 127 for ch in name):
        return None, ui_fields("msg", "프로필 이름에 줄바꿈·탭 같은 제어 문자는 쓸 수 없습니다")
    return name, None


def capture(snapshot: dict) -> dict:
    """설정 스냅샷 → 프로필 저장 칸 값(PROFILE_FIELDS 칸 → 값). JSON 칸은 문자열로, 나머지는 문자열로 맞춘다."""
    out = {}
    for column, key in PROFILE_FIELDS.items():
        value = snapshot.get(key)
        if column in JSON_FIELDS:
            out[column] = json.dumps(value if isinstance(value, dict) else {}, ensure_ascii=False)
        else:
            out[column] = "" if value is None else str(value)
    return out


def to_settings(row: dict) -> dict:
    """프로필 행 → 설정 키 dict. JSON 칸이 깨졌으면 빈 객체, 참조 음성은 감정 키·항목 형식을 정규화한다."""
    out = {}
    for column, key in PROFILE_FIELDS.items():
        raw = row.get(column)
        if column in JSON_FIELDS:
            try:
                value = json.loads(raw) if isinstance(raw, str) and raw.strip() else {}
            except ValueError:
                value = {}
            out[key] = value if isinstance(value, dict) else {}
        else:
            out[key] = "" if raw is None else str(raw)
    out["TTS_REF_AUDIO_OVERRIDES"] = server_config.parse_ref_audio_overrides(out["TTS_REF_AUDIO_OVERRIDES"])
    return out


def summary(row: dict, current: dict) -> dict:
    """목록에 보일 프로필 요약 — 이름·캐릭터 이름·사용자 호칭·컨셉 앞부분과 글자 수·참조 음성을 바꾼 감정·LoRA 경로·저장 시각,
    그리고 지금 설정과 같은지(current — 웹이 '사용 중' 표시에 쓴다)."""
    values = to_settings(row)
    concept = values["CHARACTER_CONCEPT"]
    preview = concept if len(concept) <= CONCEPT_PREVIEW_CHARS else concept[:CONCEPT_PREVIEW_CHARS] + "…"
    now = {key: current.get(key) for key in values}
    return {
        "name": row.get("name") or "",
        "character_name": values["CHARACTER_NAME"],
        "user_name": values["USER_NAME"],
        "concept_preview": preview,
        "concept_chars": len(concept),
        "ref_audio": [key for key in server_config.TTS_EMOTION_KEYS if key in values["TTS_REF_AUDIO_OVERRIDES"]],
        "lora_path": values["LORA_PATH"],
        "saved_at": row.get("saved_at") or "",
        "current": not config_service.changed_settings(values, now),
    }


def load_changes(row: dict):
    """불러올 프로필 → (설정에 덮을 값, 경고 목록 ui_fields("msg", …)). 디스크를 본다(스레드에서 부른다).

    LoRA: 경로가 있는데 파일이 없으면 LoRA 설정은 바꾸지 않는다(서버가 LoRA 파일 검증에서 못 뜨지 않게). 경고에는 확장자를 뺀
    파일 이름(lora_file_label)만 싣고 전체 경로는 System 로그에 남긴다.
    참조 음성: 감정마다 config_service.validate_ref_audio로 본다 — 오류(파일 없음·WAV 아님 등)인 감정은 빼서 기본 목소리로
    두고 알린다(그대로 두면 다음 [설정 적용]이 400으로 막힌다). 경고(길이·대사 비어 있음)는 그대로 전한다."""
    data = to_settings(row)
    warnings = []
    lora = data["LORA_PATH"].strip()
    if lora and not os.path.isfile(lora):
        data.pop("LORA_PATH")
        logger.warning(f"[프로필 불러오기] 캐릭터 말투(LoRA) 파일이 없어 건너뜀: {lora}")   # loc-ignore — System 로그(전체 경로)
        warnings.append(ui_fields("msg", "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}", lora_file_label(lora)))
    kept = {}
    for key, item in data["TTS_REF_AUDIO_OVERRIDES"].items():
        errors, notes = config_service.validate_ref_audio({key: item})
        if errors:
            warnings.extend(ui_fields("msg", "{0} — 이 감정은 기본 목소리를 씁니다", ui_of(err, "msg")) for err in errors)
            continue
        kept[key] = item
        warnings.extend(notes)
    data["TTS_REF_AUDIO_OVERRIDES"] = kept
    return data, warnings


# ── DB 접근(동기) — DatabaseManager는 함수 안에서 가져온다(DB 없는 환경에서도 앱이 뜨게, db_service와 같은 관례) ──
def list_profiles(current: dict):
    """프로필 요약 목록(이름 순) 또는 None(DB를 열 수 없음)."""
    from Core.db.sql import DatabaseManager
    rows = DatabaseManager().list_character_profiles()
    return None if rows is None else [summary(row, current) for row in rows]


def get_profile(name: str):
    """(조회 성공 여부, 프로필 행 또는 None) — 없는 이름은 (True, None), DB 실패는 (False, None)."""
    from Core.db.sql import DatabaseManager
    return DatabaseManager().get_character_profile(name)


def save_profile(name: str, snapshot: dict, overwrite: bool):
    """지금 설정(snapshot)의 캐릭터 몫을 name으로 저장 → (결과, 저장된 행 또는 None).
    결과는 "created"·"updated"·"exists"·"full" 또는 None(DB 실패)."""
    from Core.db.sql import DatabaseManager
    result = DatabaseManager().save_character_profile(name, capture(snapshot), overwrite)
    if result not in ("created", "updated"):
        return result, None
    ok, row = DatabaseManager().get_character_profile(name)
    return (result, row) if ok and row is not None else (None, None)


def delete_profile(name: str):
    """프로필 삭제 → True(지움)·False(없는 이름)·None(DB 실패)."""
    from Core.db.sql import DatabaseManager
    return DatabaseManager().delete_character_profile(name)
