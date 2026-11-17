# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/readiness.py
# 서버를 띄울 준비 점검 — 필수 파일 수·대화 모델·캐릭터(저장된 설정 기준, GPU를 다시 열거하지 않는다).
# 부르는 곳: routes/system.py(GET /api/setup-check — 홈 '처음 설정'·[시작] 확인 창, 보고서 U8)와
# autostart.py(관리 패널을 켤 때 서버 자동 시작 — 준비가 덜 됐으면 시작하지 않는다, 보고서 F11). 둘이 같은 판정을 쓰도록
# 라우트 모듈에서 이리로 옮겼다. 전부 동기 함수(디스크를 본다) — 부르는 쪽이 스레드에서 부른다.
# 필수 파일 판정은 모드를 가린다(묶음 S10, 조사 A8 #20 API 모드 최소 설치): 로컬은 필수 파일 전부에서 꺼 둔 기능(목소리·
# 음성 인식)만 쓰는 파일을 뺀 것(unused_essentials, 점검 2026-11-17 S-7), API는 감정분석 모델과
# 켠 기능의 엔진 파일만(TTS → GptSoVits, 음성인식 → llama.cpp·음성인식 모델 — required_essentials).
# EN: Readiness check shared by GET /api/setup-check (first-run card, [Start] confirm) and the panel's auto-start —
#     essential files, chat model and character, from the saved settings without re-enumerating GPUs. Local mode needs
#     every essential file; API mode only the emotion model plus the engine files of the features turned on.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config
from Core.LlamaCpp.autoselect import describe_model_folder
from Core.llm.providers import presets
from Core.runtime import secrets
from Core.runtime.essential_check import check_essential_files
from Core.runtime.ui_text import ui_str, ui_value

# API 모드가 준비 판정에 넣는 필수 파일 키(묶음 S10) — 대화는 외부 서비스가 하므로 llama.cpp는 음성인식을 켰을 때만, GptSoVits는
# TTS를 켰을 때만 본다(꺼진 기능의 엔진은 서버가 띄우지 않는다). 감정분석은 모드와 상관없이 답마다 쓴다. FFmpeg(말 속도)·
# 화자 인식(내 목소리만 듣기)은 없어도 서버가 뜨므로 API 모드 판정에서는 뺀다.
API_ALWAYS = ("Emotion",)
API_WITH_TTS = ("GptSoVits",)
API_WITH_ASR = ("LlamaCpp", "Asr")
# 로컬 모드('이 컴퓨터로 대화')에서 그 기능을 꺼 두면 준비 판정에서 빼는 필수 파일(점검 2026-11-17 S-7) — 꺼진 기능의 엔진은
# 서버가 띄우지 않는데도 받아야 '준비됨'이 됐고, 안 받으면 [시작]마다 확인 창이 떴다. 목소리(TTS)만 쓰는 것: 목소리 엔진·
# 소리 변환 도구(말 속도). 음성 인식만 쓰는 것: 음성 인식 모델·화자 인식(내 목소리만 듣기). 켜면 예전처럼 모두 센다.
LOCAL_TTS_ONLY = ("GptSoVits", "Ffmpeg")
LOCAL_ASR_ONLY = ("Asr", "Speaker")


def model_readiness() -> dict:
    """대화 모델 준비 여부('처음 설정' ②) — {"ok", "mode", "name", "problem", "problem_i18n", "tech", "tech_i18n"}. 저장된
    설정 기준이다. 로컬: 모델 폴더가 정해졌고 코어·mmproj GGUF가 있다. API: 모델 ID가 있고(사용자 정의가 아니면) 키가 저장돼
    있다. problem은 쉬운 말, tech는 모델 폴더 판정 사유 원문(웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2)."""
    mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE)
    no_tech = {"tech": None, "tech_i18n": None}
    if mode == "api":
        preset = server_config.normalize_api_preset(server_config.API.PRESET)
        model = str(server_config.API.MODEL or "").strip()
        has_key = preset == "custom" or bool(secrets.key_hint(presets.key_preset_for(preset)))
        if not model:
            problem = ui_str("외부 서비스의 모델을 고르지 않았습니다")
        elif not has_key:
            problem = ui_str("외부 서비스의 API 키가 저장돼 있지 않습니다")
        else:
            problem = None
        return {"ok": problem is None, "mode": mode, "name": model or None, **ui_value("problem", problem), **no_tech}
    location = str(server_config.LLM.LOCATION or "").strip()
    if not location:
        return {"ok": False, "mode": mode, "name": None,
                **ui_value("problem", ui_str("대화 모델을 고르지 않았습니다")), **no_tech}
    entry = describe_model_folder(location)
    if entry["status"] == "ok":
        return {"ok": True, "mode": mode, "name": entry["id"] or None, **ui_value("problem", None), **no_tech}
    return {"ok": False, "mode": mode, "name": entry["id"] or None,
            **ui_value("problem", ui_str("고른 대화 모델 폴더에 필요한 파일이 없습니다")),
            **ui_value("tech", entry["problem"])}


def required_essentials(mode: str) -> set[str] | None:
    """준비 판정에 넣을 필수 파일 키 — 로컬은 None(필수 파일 전부), API는 감정분석 + 켠 기능의 엔진 파일 집합.
    저장된 설정(TTS_MODE·ASR_ENABLED) 기준이다 — 미적용 폼 변경은 [설정 적용] 뒤에 반영된다."""
    if mode != "api":
        return None
    keys = set(API_ALWAYS)
    if int(getattr(server_config.TTS, "TTS_MODE", 0) or 0) != 0:
        keys.update(API_WITH_TTS)
    if bool(getattr(server_config.ASR, "ASR_ENABLED", False)):
        keys.update(API_WITH_ASR)
    return keys


def unused_essentials(mode: str) -> set[str]:
    """로컬 모드에서 꺼 둔 기능(목소리·음성 인식)만 쓰는 필수 파일 키 — 준비 판정에서 뺀다(점검 2026-11-17 S-7).
    저장된 설정(TTS_MODE·ASR_ENABLED) 기준이다. API 모드는 required_essentials가 켠 기능만 고르므로 빈 집합."""
    if mode == "api":
        return set()
    keys: set[str] = set()
    if int(getattr(server_config.TTS, "TTS_MODE", 0) or 0) == 0:
        keys.update(LOCAL_TTS_ONLY)
    if not bool(getattr(server_config.ASR, "ASR_ENABLED", False)):
        keys.update(LOCAL_ASR_ONLY)
    return keys


def setup_check(downloads) -> dict:
    """첫 실행 카드·[시작] 확인창의 준비 점검(웹 U8) — {"essentials", "model", "character", "ready"}. 디스크만 본다.

    필수 파일은 기동 때 한 번 열거한 GPU로 만든 downloads.essential_items를 그대로 점검한다 — GPU를 다시 열거하지 않는다
    (CUDA 같은 선택 항목은 기동 점검처럼 건너뛴 것으로 세지 않는다). API 모드는 required_essentials의 항목만 점검·센다.
    로컬 모드는 꺼 둔 기능만 쓰는 파일(unused_essentials)을 빼고 센다.
    ready = 필수 파일과 대화 모델이 갖춰짐(캐릭터는 권장).
    """
    model = model_readiness()
    needed = required_essentials(model["mode"])
    unused = unused_essentials(model["mode"])
    items = [i for i in downloads.essential_items if (needed is None or i.key in needed) and i.key not in unused]
    results = check_essential_files(items)
    checked = [r for r in results if r.status != "skipped"]
    missing = [r.key for r in checked if r.status != "ok"]
    essentials = {"ok": len(checked) - len(missing), "total": len(checked), "missing": missing}
    name = bool(str(server_config.LLM.LLM_CHARACTER_NAME or "").strip())
    concept = bool(str(server_config.LLM.LLM_CHAT_FORMAT or "").strip())
    return {"essentials": essentials, "model": model,
            "character": {"ok": name and concept, "name": name, "concept": concept},
            "ready": not missing and model["ok"]}
