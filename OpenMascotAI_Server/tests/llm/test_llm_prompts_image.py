# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_llm_prompts_image.py
# [사진 확인] 블록(스펙 2026-10-07 image-lookup §3) — image_lookup=True일 때만, 마지막 user 메시지에만 들어가고
# system은 유무와 무관하게 바이트 동일. 빌더 두 개가 키워드를 그대로 전달한다. 상수를 비우면(배터리 기준선) 종전 메시지와 같다.
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime

import Core.llm.prompts as llm_prompts
import Core.runtime.server_config as server_config


class _Clock(datetime):
    @classmethod
    def now(cls, tz=None):
        return cls(2026, 10, 7, 12, 0, 0)


def _persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "")
    monkeypatch.setattr(llm_prompts, "datetime", _Clock)      # 시간 줄 고정 — 같은 입력이면 같은 user 메시지


def test_image_lookup_block_shape():
    b = llm_prompts.IMAGE_LOOKUP_BLOCK
    lines = b.strip().splitlines()
    assert lines[0] == "[사진 확인]" and len(lines) == 5 and all(ln.startswith("- ") for ln in lines[1:])
    for kw in ("web_search", "read_webpage", "지어내지", "솔직히", "검색하지 않는다"):
        assert kw in b
    assert b.endswith("\n\n") and len(b) < 400, "user 메시지 자리라 짧게"


def test_block_goes_into_last_user_message_only_when_requested(monkeypatch):
    _persona(monkeypatch)
    with_block = llm_prompts._build_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    without = llm_prompts._build_chat_messages("이게 뭐야?", [], "", has_image=True)
    user = with_block[-1]["content"]
    assert user.count("[사진 확인]") == 1
    assert user.index("[참고 정보]") < user.index("[사진 확인]") < user.index("[사용자 메시지]")
    assert user.endswith("[사용자 메시지]\n이게 뭐야?")
    assert "[사진 확인]" not in without[-1]["content"]
    assert with_block[0] == without[0]                      # system 바이트 동일
    assert "[사진 확인]" not in with_block[0]["content"]


def test_block_follows_activity_block(monkeypatch):
    _persona(monkeypatch)
    user = llm_prompts._build_chat_messages("이거 뭐야?", [], "", image_lookup=True,
                                            activity_block="- 12:00 코딩")[-1]["content"]
    assert user.index("[최근 화면 활동]") < user.index("[사진 확인]") < user.index("[사용자 메시지]")


def test_builders_forward_image_lookup(monkeypatch):
    _persona(monkeypatch)
    web = llm_prompts.build_web_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    jarvis = llm_prompts.build_jarvis_chat_messages("이게 뭐야?", [], "", has_image=True, image_lookup=True)
    assert "[사진 확인]" in web[-1]["content"] and "[사진 확인]" in jarvis[-1]["content"]
    assert web[0]["content"].endswith(llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert "[사진 확인]" not in web[0]["content"] and "[사진 확인]" not in jarvis[0]["content"]
    plain = llm_prompts.build_web_chat_messages("이게 뭐야?", [], "", has_image=True)
    assert "[사진 확인]" not in plain[-1]["content"]


def test_empty_block_constant_means_no_hint(monkeypatch):
    """배터리의 --no-image-hint가 쓰는 길 — 상수를 비우면 image_lookup=True여도 종전 메시지와 같다."""
    _persona(monkeypatch)
    monkeypatch.setattr(llm_prompts, "IMAGE_LOOKUP_BLOCK", "")
    a = llm_prompts._build_chat_messages("x", [], "", image_lookup=True)
    b = llm_prompts._build_chat_messages("x", [], "", image_lookup=False)
    assert a == b
