# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/replay_store.py
# assistant 왕복 표(스펙 2차 §2-1). 자비스 루프는 이전 assistant 턴을 content·tool_calls만으로 재구성하는데
# (Core/jarvis/turn.py _assistant_tool_calls_message), Claude는 thinking 블록을, OpenAI Responses는 reasoning 항목을 다음
# 요청에 그대로 되돌려야 한다(빠지면 400). 어댑터가 툴콜 id → 원본 출력(블록/항목 목록)을 여기 기억해 두고,
# 메시지를 변환할 때 id가 있으면 재구성 대신 원본을 쓴다. 프로세스 수명·인스턴스 귀속(프리셋·모델이 바뀌면
# registry가 새 인스턴스를 만들며 비워진다). Core/jarvis/turn.py는 손대지 않는다.
# 용량은 툴콜 id 단위(한 턴에 id가 n개면 n칸)이고 blocks는 참조로 저장한다 — 어댑터는 돌려받은 목록을 수정하면 안 된다.
# 채팅·관찰·기억 워커가 다른 스레드에서 같은 인스턴스를 건드리므로 remember/lookup은 잠금으로 감싼다.
# 사용처: anthropic_native(thinking 블록)·openai_responses(reasoning 항목)가 인스턴스마다 하나씩 갖는다.
# EN: Thread-safe LRU map from tool_call id to the provider's original assistant output (thinking/reasoning
#     included) so the next request can replay it verbatim. Owned per adapter instance by anthropic_native
#     and openai_responses.
# ──────────────────────────────────────────────────────────────────────────────
import threading
from collections import OrderedDict
from typing import Any, Iterable, Optional


class ReplayStore:
    """툴콜 id → 원본 출력 목록의 LRU 표(잠금 보호). 한 턴의 id 여러 개가 같은 목록 객체를 참조한다."""

    def __init__(self, max_entries: int = 64):
        """max_entries: 툴콜 id 기준 보관 상한 — 넘치면 가장 오래된 id부터 버린다(자비스 루프 몇 턴 분량이면 충분)."""
        self._max = int(max_entries)
        self._by_id: "OrderedDict[str, Any]" = OrderedDict()
        self._lock = threading.Lock()

    def remember(self, tool_call_ids: Optional[Iterable[str]], blocks: Any) -> None:
        """이 턴의 툴콜 id 전부를 blocks(원본 출력 목록, 참조 저장)에 매핑한다. 이미 있는 id는 최신으로 올린다.
        id가 없으면(도구 호출 없는 턴) 아무것도 하지 않는다."""
        ids = [str(i) for i in (tool_call_ids or []) if i]
        if not ids:
            return
        with self._lock:
            for i in ids:
                self._by_id.pop(i, None)
                self._by_id[i] = blocks
            while len(self._by_id) > self._max:
                self._by_id.popitem(last=False)

    def lookup(self, tool_call_ids: Optional[Iterable[str]]) -> Optional[Any]:
        """id 중 하나라도 기억돼 있으면 그 원본 목록(같은 턴이면 전부 같은 객체). 없으면 None — 호출자는 재구성 경로로.
        돌려준 목록은 수정 금지(참조 공유)."""
        with self._lock:
            for i in tool_call_ids or []:
                hit = self._by_id.get(str(i))
                if hit is not None:
                    return hit
        return None

    def __len__(self) -> int:
        """보관 중인 툴콜 id 개수(테스트·진단용)."""
        with self._lock:
            return len(self._by_id)
