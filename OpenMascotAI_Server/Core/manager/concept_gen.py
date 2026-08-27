# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/concept_gen.py
# 캐릭터 컨셉 자동 생성 — 서버(Supervisor) 정지 상태에서만 순정(LoRA 없음)
# llama-server를 임시 기동해 1회 생성하고 종료한다. 진행 상태는 이벤트 버스
# type="concept_gen" {stage}로 흐른다. (스펙 2026-08-27)
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.concept_gen")


class ConceptGenError(Exception):
    """생성 불가(모델 미설정·기동 실패·타임아웃) — 사용자에게 그대로 보여줄 메시지."""


class ConceptGenBusy(ConceptGenError):
    """지금은 생성할 수 없음(서버 구동 중 / 이미 생성 중)."""


# 입력 필드 → 한국어 라벨. 순서 = 프롬프트에 나열되는 순서.
# 웹 UI(Ui/web/js/tabs/character.js)의 PROFILE_FIELDS와 키·순서가 1:1이어야 한다.
FIELD_LABELS = (
    ("gender", "성별"), ("birth", "생년월일"), ("traits", "성격·특성"),
    ("speech", "말투"), ("relation", "사용자와의 관계·호칭"), ("job", "직업·배경"),
    ("likes", "좋아하는 것"), ("dislikes", "싫어하는 것"), ("taboo", "금지사항"),
    ("first_person", "1인칭"),
)

_SYSTEM_PROMPT = (
    "당신은 캐릭터 페르소나 작가입니다. 아래 정보로 데스크톱 마스코트 AI의 "
    "시스템 프롬프트(캐릭터 컨셉)를 한국어로 작성하십시오.\n"
    "- 캐릭터 이름과 사용자 이름은 주어진 실명 그대로 쓰고, {characterName} 같은 "
    "변수·플레이스홀더는 절대 쓰지 마십시오.\n"
    "- 캐릭터에게 지시하는 2인칭 서술('당신은 …입니다')로 쓰십시오.\n"
    "- 성격·말투·관계·금지사항이 실제 대화에서 드러나도록 구체적으로 쓰되, 700자 이내로 쓰십시오.\n"
    "- 컨셉 본문만 출력하고 제목·머리말·설명을 붙이지 마십시오."
)

GEN_TEMPERATURE = 0.7
GEN_MAX_TOKENS = 1024
LOAD_TIMEOUT_S = 300      # 모델 로드 대기 상한 (대형 모델 + 첫 압축 해제 여유)
COMPLETE_TIMEOUT_S = 180  # 생성 자체의 상한

_lock = asyncio.Lock()


def is_running() -> bool:
    """생성 진행 중 여부 — /api/server/start 가드가 소비한다."""
    return _lock.locked()


def build_messages(character_name: str, user_name: str, profile: dict) -> list:
    """생성용 채팅 메시지(순수). 빈 필드는 생략한다."""
    lines = [f"캐릭터 이름: {str(character_name or '').strip() or '(미정)'}"]
    user_name = str(user_name or "").strip()
    if user_name:
        lines.append(f"사용자 이름: {user_name}")
    profile = profile if isinstance(profile, dict) else {}
    for key, label in FIELD_LABELS:
        value = str(profile.get(key) or "").strip()
        if value:
            lines.append(f"{label}: {value}")
    return [{"role": "system", "content": _SYSTEM_PROMPT},
            {"role": "user", "content": "\n".join(lines)}]


def _publish(bus, stage: str, detail: str = ""):
    if bus is not None:
        bus.publish("concept_gen", {"stage": stage, "detail": detail})


async def generate(fields: dict, supervisor, bus) -> str:
    """게이트 검사 후 임시 llama-server로 컨셉 1회 생성. 결과 텍스트를 돌려준다."""
    if any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요")
    if _lock.locked():
        raise ConceptGenBusy("이미 컨셉 생성이 진행 중입니다")
    async with _lock:
        model_dir = str(server_config.LLM.LOCATION or "").strip()
        model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
        if not model_dir or not model_file:
            raise ConceptGenError("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요")
        fields = fields if isinstance(fields, dict) else {}
        messages = build_messages(
            fields.get("character_name", server_config.LLM.LLM_CHARACTER_NAME),
            fields.get("user_name", server_config.LLM.LLM_USER_NAME),
            fields.get("profile", server_config.LLM.CHARACTER_PROFILE),
        )
        return await _run_generation(messages, bus)


async def _run_generation(messages: list, bus) -> str:
    raise ConceptGenError("생성 실행부 미구현")   # Task 6에서 교체
