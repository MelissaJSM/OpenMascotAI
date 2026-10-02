# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/done_guard.py
# 허위 완료 가드(묶음 S12, 글래스 실측 2026-10-02) — 자비스 턴의 첫 LLM 호출이 도구 없이 "맞춰놨어요·맞춰 둘게요"(완료·약속)나
# 지금 있는 도구를 두고 "도구가 없어요"(거절)로 끝나면, 그 답을 말로 내보내기 전에 버리고 도구 호출을 강제해(tool_choice
# required) 한 번만 다시 부른다. 다시 불러도 도구 없이 완료를 말하면 답 끝에 NOT_EXECUTED_NOTE를 붙여 사용자에게 알린다.
# 본문에 글자로 쓴 툴콜을 파싱하지 못한 경우(XML 폴백도 실패한 꼴)도 같은 재시도 대상이다 — 이때는 앞부분이 이미 말로 나갔어도
# 한마디로 남기고 다시 부른다.
# 쓰는 곳: Core/jarvis/turn.py(스트리밍·비스트리밍 도구 루프). 판정 패턴은 Core/jarvis/claims.py.
# 첫 답을 붙잡는 것은 무장했을 때(이번 턴 도구로 할 수 있는 요청이거나, web_search가 있을 때의 정보 질문)만, 그리고 짧은
# 답(HOLD_MAX_CHARS)까지만이다 — 설명처럼 긴 답은 그 자리에서 흘려보내 첫 소리 지연을 묶어 둔다.
# EN: False-completion guard for Jarvis turns — holds the first reply of an armed turn; if it claims done/promises/refuses
#     without a tool call, discards it and retries once with tool_choice="required"; marks a still-false answer.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

from typing import Iterable, List

from Core.jarvis import claims
from Core.jarvis.catalog import get_tool

# 다시 불러도 도구 없이 완료를 말했을 때 답 끝(한 줄 따로)에 붙여 사용자에게 알리는 문장 — 로그에는 남고 프롬프트 히스토리 뷰에서는
# memory.strip_tool_summary가 [도구] 줄처럼 걷어낸다(형식 모방 방지).
NOT_EXECUTED_NOTE = "(실제로 실행되지 않았어요)"  # loc-ignore — 캐릭터 말풍선·음성 문장(서버가 대신 붙이는 말)

# 첫 답을 붙잡는 글자 상한 — 허위 완료는 한두 짧은 문장이다. 넘으면 그때까지를 내보내고 그대로 흘린다.
HOLD_MAX_CHARS = 80

# 강제 재시도가 정보 질문에 부를 수 있는 도구 — 웹 검색 둘뿐이다.
_INFO_TOOLS = frozenset({"web_search", "read_webpage"})


class DoneGuard:
    """한 자비스 턴의 가드 상태 — 무장 여부, 재시도 판정(한 번만), 재시도 뒤 표시 판정."""

    def __init__(self, user_text, tools: Iterable[dict], enabled: bool = True):
        """user_text: 사용자 발화 원문. tools: 이번 턴에 실은 OpenAI tools. enabled=False면 무장하지 않는다(web_only 턴)."""
        names = {t["function"]["name"] for t in tools or []}
        self._user = str(user_text or "")
        self._categories = {get_tool(n).category for n in names if get_tool(n) is not None}
        self._web = "web_search" in names
        self._requested = claims.request_categories(self._user) & self._categories
        self._info = self._web and claims.info_question(self._user)
        self.armed = bool(enabled) and bool(self._requested or self._info)
        self.retried = False

    def should_retry(self, reply_text, held: bool) -> bool:
        """도구 호출 없이 끝난 답을 버리고 도구를 강제해 다시 부를까 — 한 번만. held=False(이미 말로 나감)면 글자 툴콜만 본다."""
        if self.retried:
            return False
        text = str(reply_text or "")
        if claims.has_text_tool_call(text):
            return True
        if not (self.armed and held):
            return False
        if claims.is_false_done(self._user, text, self._categories):
            return True
        return claims.claims_unable(text)

    def mark_retried(self) -> None:
        self.retried = True

    def accepts(self, calls) -> bool:
        """강제 재시도로 나온 호출을 실행해도 되는가 — 전부 요청 카테고리(정보 질문이면 웹 검색) 안이어야 한다. 아니면 요청과 무관한
        도구(예: 타이머 요청에 turn_off_display)를 강제로 부른 것이라 실행하지 않고 첫 답으로 되돌린다(묶음 S12 검토).
        무장하지 않은 재시도(읽지 못한 글자 툴콜)는 모델이 원래 부르려던 것이라 받는다."""
        if not self.armed:
            return True
        for call in calls:
            spec = get_tool(call.name)
            in_request = spec is not None and spec.category in self._requested
            if not (in_request or (self._info and call.name in _INFO_TOOLS)):
                return False
        return True

    def still_false(self, reply_text) -> bool:
        """재시도한 뒤에도 도구 없이 완료·약속을 말했는가 — 그러면 답에 NOT_EXECUTED_NOTE를 붙인다."""
        return self.retried and claims.is_false_done(self._user, reply_text, self._categories)


class HoldingEmitter:
    """첫 LLM 호출의 문장을 잠시 붙잡는 방출기 래퍼 — SegmentEmitter.emit과 같은 모양. release()가 내보내고 discard()가 버린다.
    붙잡은 글이 limit을 넘으면 그때까지를 내보내고 그 뒤로는 그대로 흘린다(holding=False)."""

    def __init__(self, emitter, limit: int = HOLD_MAX_CHARS):
        self._emitter = emitter
        self._limit = limit
        self._held: List[str] = []
        self.holding = True

    @property
    def text(self) -> str:
        """붙잡은 문장들을 이은 글."""
        return " ".join(self._held)

    async def emit(self, sentence: str) -> bool:
        if not self.holding:
            return await self._emitter.emit(sentence)
        self._held.append(sentence)
        if sum(len(s) for s in self._held) > self._limit:
            self.holding = False
            return await self.release()
        return True

    async def release(self) -> bool:
        """붙잡은 문장을 순서대로 내보낸다 — 하나라도 실패(취소)하면 False."""
        held, self._held = self._held, []
        ok = True
        for s in held:
            ok = await self._emitter.emit(s) and ok
        return ok

    def discard(self) -> List[str]:
        """붙잡은 문장을 버리고(말로 나가지 않는다) 버린 문장을 돌려준다 — 강제 재시도 결과를 받지 않으면 되돌려 내보낸다."""
        held, self._held = self._held, []
        return held
