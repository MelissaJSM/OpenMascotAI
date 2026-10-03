# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/done_guard.py
# 허위 완료 가드(묶음 S12, 글래스 실측 2026-10-02 · 묶음 S13 보강 2026-10-03) — 자비스 턴의 첫 LLM 호출이 도구 없이
# "맞춰놨어요·맞춰 둘게요"(완료·약속)나 지금 있는 도구를 두고 "도구가 없어요"(거절)로 끝나면, 그 답을 말로 내보내기 전에 버리고
# 도구 호출을 강제해(tool_choice required) 한 번만 다시 부른다. 다시 불러도 도구 없이 완료를 말하면 답 끝에 NOT_EXECUTED_NOTE를
# 붙여 사용자에게 알린다. 본문에 글자로 쓴 툴콜을 파싱하지 못한 경우(XML 폴백도 실패한 꼴)도 같은 재시도 대상이다 — 이때는
# 앞부분이 이미 말로 나갔어도 한마디로 남기고 다시 부른다.
# 묶음 S13: 강제 재시도로 나온 호출은 요청 대상 도구(claims.target_tools)여야 받고, 행동 요청에 조회 도구만 왔으면 받지 않는다(받지
# 않으면 첫 답 + 꼬리). 클라가 supported_tools를 보냈는데 대상 도구가 하나도 이번 목록에 없으면(안경의 "다크 모드 켜줘") 도구를
# 강제하지 않고, 거짓 완료·약속이면 기기 거절 답(device_refusal)으로 바꾼다. 도구가 돈 뒤 마무리 답이 행동 없이(조회만·실패) 완료를
# 말하면 꼬리를 붙인다(false_after_tools — 재시도는 없다, 루프 방지). 기기가 대상 도구를 갖지 않는 턴에 모델이 클라 도구를 부르면
# (강제가 아닌 첫 호출이라도 — "다크 모드 켜줘"에 set_mute) 그 도구는 실행하지 않고 기기 거절 답으로 끝낸다(blocks_calls, 리뷰 S13).
# G47: 수용된 강제 재시도의 한마디는 정화해(태그 조각·실행 전 완료 주장을 뺀다 — retry_say) 내보내고, 뒤 마무리 답이 그 한마디를
# 되풀이한 문장은 다시 내보내지 않는다(EchoFilter·drop_echoes).
# G49: 재시도 말("다시 해 줘")이 앞 요청을 이었는데 강제가 아닌 첫 호출이 그 대상 밖의 클라 도구만 부르면(off_target) 실행하지 않고
# 강제 재시도로 간다. 앞 요청이 프롬프트에 없으면 턴 루프가 재시도 호출에 직전 요청을 알린다(RETRY_REQUEST_HINT). 한마디는 동작과
# 이어지는 첫 문장 하나다.
# 쓰는 곳: Core/jarvis/turn.py(스트리밍·비스트리밍 도구 루프). 판정 패턴은 Core/jarvis/claims.py.
# 첫 답을 붙잡는 것은 무장했을 때(이번 턴 도구로 할 수 있는 요청·기기가 못 하는 요청이거나, web_search가 있을 때의 정보 질문)만,
# 그리고 첫 문장까지다(묶음 S13 후속 — HOLD_MIN_CHARS·HOLD_MAX_CHARS). 첫 문장이 완료·약속·거절이면 답 끝까지 붙잡아 위 재시도로
# 가고, 아니면 그 자리에서 내보내 흘린다. 내보낸 뒤 긴 답 끝에서 도구 없이 완료를 말했으면 되돌릴 수 없으니 꼬리만 붙인다(spoken_false).
# EN: False-completion guard for Jarvis turns — holds the first reply of an armed turn; if it claims done/promises/refuses
#     without a tool call, discards it and retries once with tool_choice="required" (accepting only the request's target
#     tools), answers with a device refusal when this client lacks every target tool, and marks a still-false answer.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import re
from typing import Iterable, List, Optional

from collections import Counter

from Core.jarvis import claims
from Core.jarvis.catalog import get_tool
from Core.llm.sentence_splitter import SentenceSplitter

# 다시 불러도 도구 없이 완료를 말했을 때 답 끝(한 줄 따로)에 붙여 사용자에게 알리는 문장 — 로그에는 남고 프롬프트 히스토리 뷰에서는
# memory.strip_tool_summary가 [도구] 줄처럼 걷어낸다(형식 모방 방지).
NOT_EXECUTED_NOTE = "(실제로 실행되지 않았어요)"  # loc-ignore — 캐릭터 말풍선·음성 문장(서버가 대신 붙이는 말)

# 이 기기(클라)가 요청 대상 도구를 하나도 갖지 않을 때 서버가 대신 하는 답 — 안경 학습 데이터의 거절 답과 같은 결
# ("이 기기에서는 … 수 없어요. PC에서 말하면 돼요"). {target}은 claims.target_label("다크 모드 전환은"), 모르면 "그건".
DEVICE_REFUSAL = "이 기기에서는 {target} 할 수 없어요. PC에서 말하면 돼요."  # loc-ignore — 캐릭터 말풍선·음성 문장(서버가 대신 하는 말)
_DEVICE_TARGET_FALLBACK = "그건"  # loc-ignore — DEVICE_REFUSAL의 대상 말(모를 때)

# 강제 재시도에 붙이는 직전 요청 안내(G49) — 재시도 말이 이은 앞 요청이 프롬프트에 없을 때(평문 거절 쌍을 기록 위생이 뺐거나 뷰 밖)
# 턴 루프가 이번 사용자 메시지의 [참고 정보]에 넣는다. 모델에게만 보이고 기록(toolTurn·로그)에는 남지 않는다.
RETRY_REQUEST_HINT = "사용자의 직전 요청: '{request}'. 이번 턴은 그 요청을 수행하는 도구를 호출해야 합니다."  # loc-ignore — LLM 프롬프트

# 첫 답 판정 창(묶음 S13 후속) — 첫 문장(문장 끝 .!?…。 또는 줄바꿈, SentenceSplitter 경계)이 오면 판정한다. 첫 문장이 HOLD_MIN_CHARS자보다
# 짧으면("응, 오빠!"·"알겠어요!"처럼 감탄·호칭만) 다음 문장까지 붙여 본다 — 그 짧은 첫 문장만 보고 내보내면 바로 뒤의 "볼륨 40%로
# 바꿨어!"를 놓친다. 판정하는 글은 앞 HOLD_MAX_CHARS자까지. 옛 규칙(80자까지 붙잡고 넘으면 흘림)은 그보다 긴 허위 완료를 놓쳤다(재검토 D
# sim1). 데이터셋 v2 마무리 답 17,782개: 첫 문장 중앙값 23자·95% 52자, 판정 창 31자·56자(옛 규칙의 보류량 46자·96자).
HOLD_MAX_CHARS = 160
HOLD_MIN_CHARS = 20

# 강제 재시도가 정보 질문에 부를 수 있는 도구 — 웹 검색 둘뿐이다.
_INFO_TOOLS = frozenset({"web_search", "read_webpage"})


def device_refusal(user_text) -> str:
    """요청 대상 도구가 이 기기에 없을 때의 거절 답 — 대상 말은 claims.target_label."""
    return DEVICE_REFUSAL.format(target=claims.target_label(user_text) or _DEVICE_TARGET_FALLBACK)


class DoneGuard:
    """한 자비스 턴의 가드 상태 — 무장 여부, 재시도 판정(한 번만), 강제 재시도 결과 수용, 기기 거절, 재시도·도구 뒤 표시 판정."""

    def __init__(self, user_text, tools: Iterable[dict], enabled: bool = True, supported=None, history=()):
        """user_text: 사용자 발화 원문. tools: 이번 턴에 실은 OpenAI tools. enabled=False면 무장하지 않는다(web_only 턴).
        supported: 클라가 보낸 jarvis.supported_tools 집합(schema.supported_client_tools) — 있으면 기기 거절 판정을 켠다.
        history: 뷰의 앞 사용자 발화(최근 것부터 — 글자 또는 (글자, 그 왕복에 성공한 행동 도구가 있었나)) — 대상 없는 재시도 말("다시
        해 줘")이면 가장 최근 요청의 대상을 잇는다(G41). 이은 요청이 이미 성공했으면 같은 작업 반복 요청이라, 앞서 한 일을 되풀이 말하는
        문장("맞춰 뒀다고 했어요")은 완료 주장으로 보지 않는다(G43 — 강제 재시도가 같은 일을 또 하지 않게)."""
        names = frozenset(t["function"]["name"] for t in tools or [])
        self._user, self._repeat = claims.inherited_request(user_text, history)
        # 재시도 말이 이은 앞 요청(G49) — 이었으면 그 글, 아니면 ""
        self.inherited_request = self._user if self._user != str(user_text or "") else ""
        self._enabled = bool(enabled)
        self._categories = {get_tool(n).category for n in names if get_tool(n) is not None}
        self._web = "web_search" in names
        self._targets = claims.target_tools(self._user)
        self._requested = claims.request_categories(self._user) & self._categories
        self._info = self._web and claims.info_question(self._user)
        self._action = claims.action_request(self._user)
        # 이번 턴 도구로 할 수 있는 요청인가 — 대상 도구를 알면 그 도구가 목록에 있는지, 모르면 카테고리로(묶음 S12 규칙)
        self._can_do = bool(self._targets & names) if self._targets else bool(self._requested)
        # 클라가 실행하는 도구 목록(supported_tools)을 보냈는데 대상 클라 도구를 하나도 실행하지 못한다 — 도구를 강제하면 엉뚱한 도구가
        # 불린다(안경 실측). 사용자가 카테고리를 꺼서 목록에 없는 것(설정)·서버 실행 도구만 대상인 요청은 기기 탓이 아니라 뺀다.
        client_targets = {n for n in self._targets if get_tool(n) is not None and not get_tool(n).server_side}
        self.device_blocked = (self._enabled and supported is not None and bool(client_targets)
                               and not (client_targets & set(supported)) and not (self._targets & names))
        self.armed = self._enabled and (self._can_do or self._info or self.device_blocked)
        self.retried = False
        self.retry_capped = False       # 강제 재시도가 도구 없이 끝나 첫 답 + 꼬리로 마무리했다(G44 — 프로브가 센다)

    def _judged(self, text) -> str:
        """판정할 답 — 성공한 일의 반복 요청이면 앞서 한 일을 되풀이 말하는 문장은 뺀다(G43)."""
        text = str(text or "")
        return claims.strip_restated(text) if self._repeat else text

    def _false_claim(self, text) -> bool:
        """도구 없이 완료·약속을 말했는가 — 이은 요청이 있는 턴은 대상 낱말 없는 막연한 약속("네, 다시 시도해 볼게요!")도 본다(G50,
        실서버 G49 실측 1/6). 상속 없는 턴은 종전대로다."""
        judged = self._judged(text)
        if claims.is_false_done(self._user, judged, None):
            return True
        return bool(self.inherited_request) and claims.vague_promise(judged)

    def _false_done(self, text) -> bool:
        """할 수 있는 요청에 도구 없이 완료·약속을 말했는가."""
        return self._can_do and self._false_claim(text)

    def should_retry(self, reply_text, held: bool) -> bool:
        """도구 호출 없이 끝난 답을 버리고 도구를 강제해 다시 부를까 — 한 번만. held=False(이미 말로 나감)면 글자 툴콜만 본다.
        기기가 대상 도구를 갖지 않으면(device_blocked) 다시 부르지 않는다 — device_reply가 맡는다."""
        if self.retried or self.device_blocked:
            return False
        text = str(reply_text or "")
        if claims.has_text_tool_call(text):
            return True
        if not (self.armed and held):
            return False
        if self._false_done(text):
            return True
        return claims.claims_unable(text)

    def device_reply(self, reply_text, held: bool) -> Optional[str]:
        """기기가 대상 도구를 갖지 않는 요청의 첫 답 — 거짓 완료·약속·글자 툴콜이면 바꿔 말할 기기 거절 답, 아니면 None.
        맞는 거절("이 기기에서는 못 해요")·되묻는 답은 캐릭터 말 그대로 둔다. 이미 말로 나간 답(held=False)은 바꾸지 않는다.
        턴 루프가 첫 호출 끝에 한 번 부르는 결정 지점이다(프로브가 이것으로 기기 거절을 센다 — 판정 창은 _device_replacement)."""
        if not (self.device_blocked and held) or self.retried:
            return None
        return self._device_replacement(str(reply_text or ""))

    def _device_replacement(self, text: str) -> Optional[str]:
        """기기 막힘 턴의 답을 기기 거절 답으로 바꿀까(held·retried는 부르는 쪽이 본다) — 바꿀 답이면 그 문장, 아니면 None."""
        wrong_mode = claims.asks_jarvis_mode(text)      # "자비스 모드를 켜 주시면" — 이미 자비스 턴이라 틀린 거절이다
        if claims.claims_unable(text) and not wrong_mode:
            return None
        if wrong_mode or claims.has_text_tool_call(text) or self._false_claim(text):
            return device_refusal(self._user)
        return None

    def blocked_calls(self, calls, runs_on_server) -> list:
        """기기에 대상 도구가 없는 턴(device_blocked)에서 막을 클라 도구 호출(리뷰 S13·G41) — 강제가 아닌 첫 호출이라도, 그 도구의 트리거
        낱말(claims.tool_triggered — 대상 표 역방향)이 요청(재시도 말이면 이은 요청)에 하나도 없으면 요청을 해낼 수 없는 엉뚱한 도구다
        ("다크 모드 켜줘"에 set_mute). 트리거가 있으면 막지 않는다(대상 판정이 놓친 복합 요청의 기기 안 부분 — "소리 … 크롬 꺼줘"의
        set_volume). 기기 막힘이 아니면 빈 목록. runs_on_server: 호출 하나가 서버에서 실행되는지(turn._runs_on_server)."""
        if not self.device_blocked:
            return []
        return [call for call in calls or () if not runs_on_server(call) and not claims.tool_triggered(call.name, self._user)]

    def blocks_calls(self, calls, runs_on_server) -> bool:
        """부른 클라 도구가 전부 막을 호출인가(blocked_calls) — 그러면 턴 루프는 클라 도구를 실행하지 않고 서버 실행 호출만 돌린 뒤 기기
        거절 답으로 끝낸다. 일부만 막을 호출이면 그것만 tool_not_available로 되돌리고 나머지는 실행한다(턴 루프)."""
        client = [call for call in calls or () if not runs_on_server(call)]
        return bool(client) and len(self.blocked_calls(client, runs_on_server)) == len(client)

    def off_target(self, calls, runs_on_server) -> bool:
        """재시도 말이 앞 요청을 이었는데(inherited_request) 강제가 아닌 첫 호출이 그 대상 밖의 클라 도구만 불렀는가(G49) — 트리거
        낱말(claims.tool_triggered)도 이은 요청에 없으면, 앞 턴을 못 본 모델이 엉뚱한 도구를 고른 것이다(실서버: 평문 거절 쌍이 뷰에서
        빠져 "설정에서 허용했어. 다시 해 줘"에 list_timers 6/6). 참이면 턴 루프는 실행하지 않고 도구를 강제해 다시 부른다. 대상 도구나
        서버 실행 호출이 섞인 배치, 대상을 모르는 요청, 기기 막힘 턴(blocks_calls가 맡는다), 재시도 뒤는 아니다."""
        if not self.inherited_request or not self._targets or not self._can_do or self.device_blocked or self.retried:
            return False
        calls = list(calls or ())
        if not calls or any(runs_on_server(call) for call in calls):
            return False
        return all(call.name not in self._targets and not claims.tool_triggered(call.name, self._user) for call in calls)

    def suspicious(self, text) -> bool:
        """붙잡은 첫 문장을 답 끝까지 계속 붙잡을까(HoldingEmitter의 judge) — 다시 부를 답(should_retry)이거나 기기 거절 답으로 바꿀
        답이면 참. 기기가 대상 도구를 갖지 않는 턴의 거절 첫 문장도 참이다 — 맞는 거절("이 기기에서는 못 해요")인지 틀린
        거절("지금 모드에서는 … 수가 없어요. 자비스 모드를 켜 주시면")인지는 뒤 문장까지 봐야 알아서, device_reply가 답 전체로 가린다(안경
        실측 꼴). 아니면 붙잡은 것을 그 자리에서 내보낸다. 결정 지점(device_reply)은 부르지 않는다 — 판정 창 한 번 더 세지 않게."""
        text = str(text or "")
        if self.should_retry(text, held=True):
            return True
        if not self.device_blocked or self.retried:
            return False
        return self._device_replacement(text) is not None or claims.claims_unable(text)

    def mark_retried(self) -> None:
        self.retried = True

    def mark_retry_capped(self) -> None:
        """강제 재시도가 도구 없이 끝났다(생성 상한·같은 문장 반복으로 끊김 포함, G44) — 턴 루프가 재시도 결과를 버리고 첫 답으로 마무리할 때."""
        self.retry_capped = True

    def accepts(self, calls) -> bool:
        """강제 재시도로 나온 호출을 실행해도 되는가 — 전부 요청 대상 도구(대상을 모르면 요청 카테고리, 정보 질문이면 웹 검색)
        안이어야 하고, 행동 요청에 조회 도구만 왔으면 받지 않는다(묶음 S13 — "타이머 맞춰줘"에 list_timers만 부르고 "맞춰놨어요").
        다만 조회부터 하는 게 자연스러운 요청("타이머 취소"·"볼륨 확인하고 맞춰줘" — claims.lookup_first)은 조회 도구만 와도 받는다
        (학습 데이터의 올바른 첫 호출이 list_timers·list_windows·get_volume인 교환, 묶음 S13 측정). 받지 않으면 첫 답으로 되돌린다.
        무장하지 않은 재시도(읽지 못한 글자 툴콜)는 모델이 원래 부르려던 것이라 받는다."""
        if not self.armed:
            return True
        names = [call.name for call in calls]
        for name in names:
            if self._info and name in _INFO_TOOLS:
                continue
            if self._targets:
                if name not in self._targets:
                    return False
            else:
                spec = get_tool(name)
                if spec is None or spec.category not in self._requested:
                    return False
        lookups_only = bool(names) and all(claims.is_query_tool(n) for n in names)
        return not (self._action and lookups_only and not claims.lookup_first(self._user))

    def note_on_restore(self, first_reply) -> bool:
        """강제 재시도 결과를 받지 않아 첫 답으로 되돌릴 때 꼬리(NOT_EXECUTED_NOTE)를 붙일까 — 첫 답이 완료·약속이었거나 글자 툴콜이었다."""
        text = str(first_reply or "")
        return claims.has_text_tool_call(text) or self._false_claim(text)

    def still_false(self, reply_text) -> bool:
        """재시도한 뒤에도 도구 없이 완료·약속을 말했거나 또 읽지 못한 툴콜 글자로 끝났는가 — 그러면 답에 NOT_EXECUTED_NOTE를 붙인다."""
        return self.retried and (self._false_done(reply_text) or claims.has_text_tool_call(reply_text))

    def spoken_false(self, reply_text, held: bool) -> bool:
        """첫 문장이 멀쩡해 이미 말로 내보낸 답(held=False)이 뒤에서 도구 없이 완료·약속을 말했는가 — 되돌릴 수 없으니 다시 부르지 않고
        꼬리(NOT_EXECUTED_NOTE)만 붙인다(묶음 S13 후속, 재검토 D sim1). 끝까지 붙잡은 답은 should_retry·device_reply가 맡는다."""
        if held or self.retried or not self.armed:
            return False
        if self.device_blocked:
            return self._false_claim(reply_text)
        return self._false_done(reply_text)

    def false_after_tools(self, reply_text, executed) -> bool:
        """도구가 돈 뒤의 마무리 답 — 행동 요청인데 성공한 행동 도구가 없고(조회만·실패) 완료·약속을 말했는가(묶음 S13 2차 검사).
        executed: turn의 [(name, args, ok, error)]. 재시도는 하지 않는다(루프 방지) — 꼬리만 붙인다."""
        if not self._enabled:
            return False
        results = [(name, bool(ok)) for name, _args, ok, _error in executed or ()]
        return claims.false_done_after_tools(self._user, self._judged(reply_text), results)


# 강제 재시도에서 같은 문장이 이만큼 나오면 생성을 일찍 끊는다(G44 — required에서 도구 없이 되풀이하는 꼴)
RETRY_REPEAT_LIMIT = 3

# 수용된 강제 재시도의 한마디 정화(G47, 실서버 "계산기 켜줘" — 한마디에 </think>·</invoke> 조각과 도구 실행 전 "실행했어요"가 그대로
# 나가고 마무리 답이 같은 말을 또 했다, 11세그먼트). 생각·XML 툴콜 꼴의 여닫는 태그 조각(</think>·<invoke name="…">·</parameter>)
_TAG_RE = re.compile(r"</?[A-Za-z][\w:.-]*(?:\s[^<>]*)?/?>")
# 본문에 글자로 새어 든 툴콜의 시작 표지(claims.has_text_tool_call·turn._TEXT_CALL_TAGS와 같은 값) — 그 뒤는 한마디가 아니다
_TEXT_CALL_RE = re.compile(r"<tool_call|<function=")
_WORD_RE = re.compile(r"[0-9A-Za-z가-힣]")  # loc-ignore — 정규식의 한글 글자 범위(사람이 보는 말이 아니다)
# 한마디에서 빼는 물음 문장("제가 꺼둘까요?·뭘 할까요" — 실행 전에 묻는 말, G49)
_QUESTION_RE = re.compile(r"\?|까요?[\s.!~]*$|나요[\s.!~]*$")  # loc-ignore — 정규식(물음 어미)
# 동작을 하겠다는 두루뭉술한 약속("바로 할게요·해 드릴게요·해 볼게요") — claims.claims_promise의 어간 표 밖이라 따로 본다(G49)
_GENERIC_PROMISE_RE = re.compile(r"(할|해\s?드릴|해\s?볼|해\s?줄|해\s?둘)\s?게")  # loc-ignore — 정규식(약속 어미)


def _speakable(sentence) -> str:
    """한마디로 낼 글 — 태그 조각을 걷고 공백을 모은다. 말할 글자(한글·영숫자)가 없으면 ""."""
    text = " ".join(_TAG_RE.sub(" ", str(sentence or "")).split())
    return text if _WORD_RE.search(text) else ""


def _about_the_action(sentence: str, names) -> bool:
    """한마디로 낼 만한 문장인가(G49) — 실행 전 완료 주장·물음은 아니고, 동작을 하겠다는 약속이거나 부른 도구의 트리거 낱말이 있다."""
    if claims.claims_done(sentence) or _QUESTION_RE.search(sentence):
        return False
    return (claims.claims_promise(sentence) or bool(_GENERIC_PROMISE_RE.search(sentence))
            or any(claims.tool_triggered(name, sentence) for name in names or ()))


def retry_say(sentences, names=()) -> List[str]:
    """수용된 강제 재시도가 도구 앞에서 말할 문장 — 태그 조각을 걷고(G47), 동작과 이어지는 첫 문장 하나만(G49 — 실서버 최종 실측에서
    한마디가 7문장까지 나가고 "제가 꺼둘까요?·뭘 할까요?" 같은 물음이 실행 전에 나갔다). 아직 도구를 실행하기 전이라 완료 주장
    문장("계산기 실행했어요")·물음·동작과 무관한 문장은 버린다. names는 부른 도구 이름. 글자로 쓴 툴콜이 시작되면 그 앞까지만 본다.
    없으면 [] — 턴 루프는 모델이 한마디를 안 낸 것처럼(say None — 기본 문구) 실행한다."""
    for sentence in sentences or ():
        text = str(sentence or "")
        call = _TEXT_CALL_RE.search(text)
        spoken = _speakable(text[:call.start()] if call else text)
        if spoken and _about_the_action(spoken, names):
            return [spoken]
        if call:
            break
    return []


def sentences_of(text) -> List[str]:
    """글 전체를 스트리밍과 같은 문장 경계(SentenceSplitter)로 나눈다 — 비스트리밍 경로가 한마디·마무리 답을 문장으로 본다."""
    splitter = SentenceSplitter()
    out = splitter.feed(str(text or ""))
    tail = splitter.flush()
    return out + [tail] if tail else out


def _echo_key(sentence) -> str:
    """되풀이 판정 글자 — 한글·영숫자만 남기고(공백·문장부호를 뺀다) 끝 어미 "요"도 뗀다("바로 해 드릴게요!" = "바로 해 드릴게")."""
    key = "".join(_WORD_RE.findall(str(sentence or "")))
    return key[:-1] if key.endswith("요") else key  # loc-ignore — 끝 어미 글자(사람이 보는 말이 아니다)


def _echoes(sentence, said) -> bool:
    """마무리 답의 문장이 이미 한마디로 말한 문장(said)의 되풀이인가 — 정규화한 글자(_echo_key)가 같을 때만(G48: 비슷한 문장까지 보던
    G47 기준은 "알겠어요, 바로 해 드릴게요."와 "알겠어요, 바로 확인해 드릴게요."를 되풀이로 지웠다). 실행 뒤의 완료 문장은 남긴다."""
    key = _echo_key(sentence)
    if not key or claims.claims_done(sentence):
        return False
    return any(key == _echo_key(prev) for prev in said or ())


def drop_echoes(text, said) -> str:
    """비스트리밍 마무리 답에서 한마디(said)의 되풀이 문장을 뺀다(G47). 뺄 것이 없거나, 빼면 마무리 답이 비면 원문 그대로(G48 — 비면
    서버가 대신 하는 말로 바뀐다)."""
    if not said:
        return text
    sentences = sentences_of(text)
    kept = [x for x in sentences if not _echoes(x, said)]
    return text if not kept or len(kept) == len(sentences) else " ".join(kept)


class EchoFilter:
    """수용된 강제 재시도 뒤 호출들의 방출기 대역(G47) — SegmentEmitter.emit과 같은 모양. 이미 한마디로 말한 문장(said)의 되풀이는
    내보내지 않고 건너뛴다(dropped에 순서대로 모은다). 나머지는 그대로 emitter로. 마무리 답이 전부 되풀이라 비게 되면 턴 루프가
    restore로 건너뛴 문장을 그대로 낸다(G48)."""

    def __init__(self, emitter, said):
        self._emitter = emitter
        self._said = list(said or ())
        self.dropped: List[str] = []

    async def emit(self, sentence: str) -> bool:
        if _echoes(sentence, self._said):
            self.dropped.append(sentence)
            return True
        return await self._emitter.emit(sentence)

    async def restore(self, since: int = 0) -> bool:
        """since번째 뒤로 건너뛴 문장을 순서대로 내보낸다(dropped에서 뺀다) — 하나라도 실패(취소)하면 False."""
        held, self.dropped = self.dropped[since:], self.dropped[:since]
        ok = True
        for s in held:
            ok = await self._emitter.emit(s) and ok
        return ok


class RetryBuffer:
    """강제 재시도 호출의 문장을 내보내지 않고 모으는 방출기 대역(G44) — SegmentEmitter.emit과 같은 모양. 툴콜이 나오면 턴 루프가
    release로 한마디를 내보내고, 툴콜 없이 끝나면 버린다(첫 답 + 꼬리). 같은 문장(공백 무시)이 RETRY_REPEAT_LIMIT번 나오면 stop을 세워
    생성을 일찍 끊는다(stop: threading.Event — _consume_jarvis_stream의 프로듀서가 본다)."""

    def __init__(self, stop, limit: int = RETRY_REPEAT_LIMIT):
        self._stop = stop
        self._limit = limit
        self._counts: Counter = Counter()
        self.sentences: List[str] = []
        self.repeated = False
        self.said: List[str] = []       # release가 정화해 내보낸 한마디(G47)
        self.dropped = 0                # 정화로 뺀 문장 수(태그 조각·실행 전 완료 주장)

    async def emit(self, sentence: str) -> bool:
        self.sentences.append(sentence)
        key = " ".join(str(sentence or "").split())
        self._counts[key] += 1
        if key and self._counts[key] >= self._limit and not self.repeated:
            self.repeated = True
            self._stop.set()
        return True

    async def release(self, emitter, names=()) -> bool:
        """툴콜이 나왔을 때의 한마디 — 모은 문장을 정화해(retry_say: 태그 조각을 걷고 동작과 이어지는 첫 문장 하나만, G47·G49) emitter로
        내보낸다. names는 부른 도구 이름. 내보낸 문장은 said, 뺀 문장 수는 dropped. 하나라도 실패(취소)하면 False."""
        held, self.sentences = self.sentences, []
        self.said = retry_say(held, names)
        self.dropped = len(held) - len(self.said)
        ok = True
        for s in self.said:
            ok = await emitter.emit(s) and ok
        return ok


class HoldingEmitter:
    """첫 LLM 호출의 첫 문장을 붙잡아 판정하는 방출기 래퍼 — SegmentEmitter.emit과 같은 모양. release()가 내보내고 discard()가 버린다.
    붙잡은 문장이 min_chars자 이상이 되는 문장 경계에서 앞 window자를 judge로 본다: 참이면(다시 부를 답·기기 거절로 바꿀 답) 이 호출이
    끝날 때까지 뒤 문장도 전부 붙잡고(suspicious=True), 거짓이면 그때까지를 내보내고 그 뒤로는 바로 흘린다(holding=False). judge가
    없으면 거짓으로 본다. 답이 min_chars자가 되기 전에 끝나면 끝까지 붙잡힌 채다(호출자가 답 전체로 판정한다)."""

    def __init__(self, emitter, judge=None, *, window: int = HOLD_MAX_CHARS, min_chars: int = HOLD_MIN_CHARS):
        self._emitter = emitter
        self._judge = judge
        self._window = window
        self._min = min_chars
        self._held: List[str] = []
        self.holding = True
        self.suspicious = False

    @property
    def text(self) -> str:
        """붙잡은 문장들을 이은 글."""
        return " ".join(self._held)

    async def emit(self, sentence: str) -> bool:
        if not self.holding:
            return await self._emitter.emit(sentence)
        self._held.append(sentence)
        if self.suspicious:
            return True
        head = self.text
        if len(head) < self._min:
            return True
        if self._judge is not None and self._judge(head[:self._window]):
            self.suspicious = True
            return True
        self.holding = False
        return await self.release()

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
