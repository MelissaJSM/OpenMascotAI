# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/readiness.py
# 서버를 띄울 준비 점검 — 필수 파일 수·대화 모델·캐릭터(저장된 설정 기준, GPU를 다시 열거하지 않는다).
# 부르는 곳: routes/system.py(GET /api/setup-check — 모니터링 탭 시작하기 카드·[시작] 확인창, 보고서 U8)와
# autostart.py(관리 패널을 켤 때 서버 자동 시작 — 준비가 덜 됐으면 시작하지 않는다, 보고서 F11). 둘이 같은 판정을 쓰도록
# 라우트 모듈에서 이리로 옮겼다. 전부 동기 함수(디스크를 본다) — 부르는 쪽이 스레드에서 부른다.
# EN: Readiness check shared by GET /api/setup-check (first-run card, [Start] confirm) and the panel's auto-start —
#     essential files, chat model and character, from the saved settings without re-enumerating GPUs.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config
from Core.LlamaCpp.autoselect import describe_model_folder
from Core.llm.providers import presets
from Core.runtime import secrets
from Core.runtime.essential_check import check_essential_files
from Core.runtime.ui_text import ui_str, ui_value


def model_readiness() -> dict:
    """대화 모델 준비 여부(첫 실행 카드 ②) — {"ok", "mode", "name", "problem", "problem_i18n"}. 저장된 설정 기준이다.
    로컬: 모델 폴더가 정해졌고 코어·mmproj GGUF가 있다. API: 모델 ID가 있고(사용자 정의가 아니면) 키가 저장돼 있다."""
    mode = server_config.normalize_provider_mode(server_config.LLM.PROVIDER_MODE)
    if mode == "api":
        preset = server_config.normalize_api_preset(server_config.API.PRESET)
        model = str(server_config.API.MODEL or "").strip()
        has_key = preset == "custom" or bool(secrets.key_hint(presets.key_preset_for(preset)))
        if not model:
            problem = ui_str("API 모델 ID가 정해지지 않았습니다")
        elif not has_key:
            problem = ui_str("API 키가 저장돼 있지 않습니다")
        else:
            problem = None
        return {"ok": problem is None, "mode": mode, "name": model or None, **ui_value("problem", problem)}
    location = str(server_config.LLM.LOCATION or "").strip()
    if not location:
        return {"ok": False, "mode": mode, "name": None,
                **ui_value("problem", ui_str("대화 모델 폴더가 정해지지 않았습니다"))}
    entry = describe_model_folder(location)
    ok = entry["status"] == "ok"
    return {"ok": ok, "mode": mode, "name": entry["id"] or None, **ui_value("problem", None if ok else entry["problem"])}


def setup_check(downloads) -> dict:
    """첫 실행 카드·[시작] 확인창의 준비 점검(웹 U8) — {"essentials", "model", "character", "ready"}. 디스크만 본다.

    필수 파일은 기동 때 한 번 열거한 GPU로 만든 downloads.essential_items를 그대로 점검한다 — GPU를 다시 열거하지 않는다
    (CUDA 같은 선택 항목은 기동 점검처럼 건너뛴 것으로 세지 않는다). ready = 필수 파일과 대화 모델이 갖춰짐(캐릭터는 권장).
    """
    results = check_essential_files(downloads.essential_items)
    checked = [r for r in results if r.status != "skipped"]
    missing = [r.key for r in checked if r.status != "ok"]
    essentials = {"ok": len(checked) - len(missing), "total": len(checked), "missing": missing}
    model = model_readiness()
    name = bool(str(server_config.LLM.LLM_CHARACTER_NAME or "").strip())
    concept = bool(str(server_config.LLM.LLM_CHAT_FORMAT or "").strip())
    return {"essentials": essentials, "model": model,
            "character": {"ok": name and concept, "name": name, "concept": concept},
            "ready": not missing and model["ok"]}
