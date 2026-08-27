# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_concept_gen.py
# 캐릭터 컨셉 자동 생성 — 프롬프트 빌더(순수)·게이트 테스트. llama-server는 띄우지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

import pytest

from Core.manager import concept_gen


def test_build_messages_includes_only_filled_fields():
    msgs = concept_gen.build_messages(
        "루시아", "멜리사",
        {"traits": "다정함", "speech": "반말", "job": "", "likes": None})
    assert msgs[0]["role"] == "system"
    user = msgs[1]["content"]
    assert "캐릭터 이름: 루시아" in user
    assert "사용자 이름: 멜리사" in user
    assert "성격·특성: 다정함" in user
    assert "말투: 반말" in user
    assert "직업" not in user            # 빈 값 생략
    assert "좋아하는 것" not in user     # None 생략


def test_build_messages_forbids_placeholders_in_instruction():
    msgs = concept_gen.build_messages("루시아", "", {})
    assert "변수" in msgs[0]["content"] or "플레이스홀더" in msgs[0]["content"]
    assert "사용자 이름" not in msgs[1]["content"]   # 유저 이름 비면 생략


class _Proc:
    def __init__(self, alive): self.alive = alive


class _Sup:
    def __init__(self, alive): self.procs = {"main": _Proc(alive), "llm": _Proc(False)}


def test_generate_rejects_while_server_running():
    with pytest.raises(concept_gen.ConceptGenBusy):
        asyncio.run(concept_gen.generate({}, _Sup(alive=True), bus=None))


def test_generate_rejects_when_model_unset(monkeypatch):
    import Core.runtime.server_config as sc
    monkeypatch.setattr(sc.LLM, "LOCATION", "")
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "")
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus=None))
