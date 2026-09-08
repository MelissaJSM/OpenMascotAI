# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_timeline.py
# 관찰 호출 JSON의 정규화·메타데이터 검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# 순수 파이썬: I/O·asyncio·LLM 의존 없음. 시간은 now_fn으로 주입한다(테스트).
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from datetime import datetime
from typing import Callable, List, Optional

from Core.ai.llm_prompts import OBSERVE_ACTIVITIES as ACTIVITIES, OBSERVE_CONFIDENCES as CONFIDENCES
from Core.server.observe_gate import FrameMeta

UNKNOWN = "unknown"

_MAX_EVIDENCE = 300
_MAX_APP = 100
_MAX_SUBJECT = 200
MAX_SEGMENTS = 20


@dataclass(frozen=True)
class Observation:
    """관찰 호출이 낸 JSON 한 건(정규화 후). 필드 순서 = 스키마 순서."""
    evidence: str
    app: str
    activity: str
    subject: str
    confidence: str
    same_as_previous: bool


def _text(value, limit: int) -> str:
    s = str(value or "").strip()
    return s[:limit] if s else UNKNOWN


def normalize_observation(res: dict) -> Observation:
    """스키마가 강제되지만 방어적으로 — enum 밖 값은 unknown/low, 빈 문자열은 unknown, 길이 상한."""
    activity = str(res.get("activity") or "")
    confidence = str(res.get("confidence") or "")
    return Observation(
        evidence=_text(res.get("evidence"), _MAX_EVIDENCE),
        app=_text(res.get("app"), _MAX_APP),
        activity=activity if activity in ACTIVITIES else UNKNOWN,
        subject=_text(res.get("subject"), _MAX_SUBJECT),
        confidence=confidence if confidence in CONFIDENCES else "low",
        same_as_previous=bool(res.get("same_as_previous")),
    )


def verify_observation(obs: Observation, meta: FrameMeta) -> Observation:
    """서버 검증(LLM 없음): 프로세스명이 있으면 app을 덮어쓰고, confidence가 low면 subject를 unknown으로."""
    app = meta.process if meta.process else obs.app
    subject = UNKNOWN if obs.confidence == "low" else obs.subject
    return Observation(obs.evidence, app, obs.activity, subject, obs.confidence, obs.same_as_previous)
