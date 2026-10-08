# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/facts.py
# 토큰 예산 기반 대화 윈도우 관리 + 항목별 사실 기억(스펙 2026-09-03)
#
# DB 커넥션(DatabaseManager), 토크나이저, LLM 호출 함수는 전부 인자로 주입받는다.
# Core.llm.handler를 임포트하지 않으므로 순환 참조가 없고, 테스트에서 fake로
# 대체할 수 있다.
# 진입점: 채팅 턴(handlers/chat.py·jarvis/turn.py)과 기동 프리픽스 워밍업(server/prefix_warmup.py, 읽기 전용)의
# fetch_chat_context, 리얼톡 발화(handlers/observe.py)의
# fetch_background_memory_block, 관리 API(memory/service.py)의 select_visible_facts. 쓰기 쪽은 extract.py.
# 자비스 턴(replay_tools=True)은 로그 행의 toolTurn(memory/tool_turn.py)을 되살려 이전 명령을 학습 데이터와 같은
# user → assistant(tool_calls) → tool → assistant 구조로 보여 준다(스펙 2026-09-24 jarvis-history-replay §4).
# 도구 정의만큼 줄인 프롬프트 뷰는 모드(도구 구성)·세션별 시작점을 프로세스 메모리에 고정해 이어 쓴다(보고서 P1) — 매 턴 시작점이
# 밀려 KV 프리픽스가 깨지던 문제. 컨텍스트 가드(llm/context_guard)가 더 떨군 몫은 note_guard_drop으로 반영된다.
# 대화 세션(스펙 2026-10-08 chat-sessions §4-4): 히스토리는 현재 세션만 읽고, 사실은 출처가 현재 세션 창 안에 있을 때만 숨긴다.
# EN: Read side of fact memory — chunked history trimming that keeps the llama.cpp KV-cache prefix
#     stable, the "[기억하고 있는 사실]" prompt block with visibility rules, and the prompt-only view
#     that strips tool-summary/cancel marker lines (and, for Jarvis turns, replays stored tool round-trips).
#     The reduced prompt view keeps a per-mode, per-session pinned start in process memory and only jumps (to 75% of
#     its budget, VIEW_CHUNK_RATIO) on overflow or when the context guard drops more. History comes from the current
#     conversation session only, and a fact is hidden only while a source log sits inside that session's window.
#     All DB/tokenizer dependencies are injected.
# ──────────────────────────────────────────────────────────────────────────────

import os
import threading
from collections import OrderedDict
from dataclasses import dataclass, replace
from datetime import datetime
import Core.runtime.server_config as server_config
import Core.memory.tool_turn as tool_turn
from Core.jarvis import EMPTY_FINAL_DONE, TOOL_SUMMARY_PREFIX, claims
from Core.jarvis.done_guard import NOT_EXECUTED_NOTE

# 토크나이저 미로드 시 근사치 (한국어 기준 대략 2.5글자 = 1토큰, 보수적으로 잡음)
CHARS_PER_TOKEN = 2.5

# 중단된 스트리밍 턴의 로그 표식 접두 — 서버(handlers/chat.py·jarvis/turn.py 양쪽)가 로그 맨 끝 줄로 붙인다.
# DB·로그 창에는 남기고(중단 턴의 부분 로그가 "잘림"으로 보이던 문제, 2026-09-01 제보),
# 프롬프트로 나가는 뷰에서는 도구 요약 줄과 같은 이유로 걷어낸다(형식 모방 방지).
CANCELLED_MARKER_PREFIX = "[중단됨]"

# 관찰·알림이 먼저 건넨 말은 user 칸에 이 문자열로 기록된다(handlers/observe.py·notification.py).
# 클라 ChatLogFilter.BackgroundEventUser와 글자 단위로 같아야 한다 — 로그 창 필터의 계약.
BACKGROUND_EVENT_USER = "System:BackgroundEvent"
# 프롬프트 히스토리에서 그 user 칸을 대신하는 고정 문구 — 모델이 "사용자가 System:BackgroundEvent라고
# 말했다"는 가짜 대화를 보지 않게 하되, 캐릭터의 선제 발화와 그 뒤 사용자 응답의 흐름은 살린다.
BACKGROUND_EVENT_NOTE = "(사용자 발화 없음 — 캐릭터가 먼저 건넨 말)"

# ──────────────────────────────────────────────────────────────────────────────
# 항목별 사실 기억 (스펙 2026-09-03)
# ──────────────────────────────────────────────────────────────────────────────
FACT_CATEGORIES = ("profile", "preference", "relationship", "plan", "event", "other")
FACT_CATEGORY_LABELS = {
    "profile": "인적사항", "preference": "취향", "relationship": "관계",
    "plan": "약속·일정", "event": "사건", "other": "기타",
}

MEMORY_BLOCK_HEADER = (
    "[기억하고 있는 사실]\n"
    "사용자에 대해 기억하고 있는 사실입니다. 자연스럽게 참고하되, 목록을 읽어주듯 나열하지 마십시오."
)
# 사용자가 기억 탭에 직접 적은 메모(memoryState.user_note) 블록 — 사실 블록 앞에 놓인다(스펙 2026-09-03 user-note).
USER_NOTE_BLOCK_HEADER = (
    "[사용자가 직접 남긴 기억]\n"
    "아래는 사용자가 직접 적어 둔, 반드시 기억해야 할 사실입니다. 원문 그대로 신뢰하십시오."
)
# 추출 프롬프트의 기억 목록에서 직접 작성(origin=user) 항목에 붙는 표식. 모델이 update content에
# 그대로 복사해 넣는 경우가 있어 sanitize_fact_content가 걷어낸다.
USER_WRITTEN_MARK = "[직접 작성]"
# 추출 프롬프트 날짜 구분선의 요일 (datetime.weekday: 월=0)
_WEEKDAY_KO = ("월", "화", "수", "목", "금", "토", "일")

# 추출기 lead-in(스펙 2026-09-11 observe-memory §3-4): 사용자 대답 바로 앞의 관찰·알림 발화를 맥락으로 붙이는
# 최대 간격. 그보다 오래된 발화는 그 대답과 무관하다고 본다.
LEAD_IN_MAX_GAP_SEC = 1800
LEAD_IN_LABEL = "assistant(먼저 건넨 말):"

# format_memory_block이 마지막으로 제외한 건수 — 매 턴 같은 경고를 찍지 않기 위한 기억.
_last_dropped_count = 0


def _category_rank(category) -> int:
    """정렬용 분류 순위 — FACT_CATEGORIES 순서, 모르는 분류는 맨 뒤."""
    return FACT_CATEGORIES.index(category) if category in FACT_CATEGORIES else len(FACT_CATEGORIES)


def _category_label(category) -> str:
    """프롬프트에 찍는 한국어 분류 라벨. 모르는 분류는 "기타"."""
    return FACT_CATEGORY_LABELS.get(category, FACT_CATEGORY_LABELS["other"])


def _is_fact_id(value) -> bool:
    """모델 패치의 id 값이 진짜 정수인지(update/delete 검증용)."""
    # bool은 int의 하위형이라 True가 id 1로 통과한다 — 명시적으로 배제
    return isinstance(value, int) and not isinstance(value, bool)


def _date_label(date) -> str:
    """추출 프롬프트 구분선 라벨 — "YYYY-MM-DD (요일)". 파싱 실패(빈 값 포함)는 "날짜 미상"."""
    try:
        parsed = datetime.strptime(date, "%Y-%m-%d")
    except (TypeError, ValueError):
        return "날짜 미상"
    return f"{date} ({_WEEKDAY_KO[parsed.weekday()]})"


def select_visible_facts(facts, window_start_log_id, window_log_ids=None):
    """프롬프트에 노출할 사실 — 직접 작성(user)이거나, 출처가 없거나, 출처 로그가 전부 창 밖.

    아직 창 안에 원문이 있는 사실은 숨긴다: 원문과 중복이고, 매 턴 system이 바뀌면 llama.cpp KV 캐시 프리픽스가 깨진다.
    window_log_ids(스펙 2026-10-08 chat-sessions §4-4): 현재 세션 창 안 로그 id 집합 — 주어지면 출처가 경계 뒤이면서 이 집합에
    든 사실만 숨긴다(다른 세션의 원문은 창에 없으니 노출). None이면 종전 규칙(모든 로그를 한 줄기로 본다).
    정렬은 분류 순서(FACT_CATEGORIES) → id 오름차순.
    """
    visible = []
    for f in facts:
        sources = f.get("sources") or []
        if f.get("origin") == "user" or not sources:
            visible.append(f)
            continue
        if window_log_ids is None:
            hidden = max(sources) > window_start_log_id
        else:
            hidden = any(s > window_start_log_id and s in window_log_ids for s in sources)
        if not hidden:
            visible.append(f)
    return sorted(visible, key=lambda f: (_category_rank(f.get("category")), f["id"]))


def _fact_line(fact) -> str:
    """기억 블록의 한 줄 — "- (분류) 내용"."""
    return f"- ({_category_label(fact.get('category'))}) {fact['content']}"


def format_memory_block(facts, tokenizer, max_tokens) -> str:
    """[기억하고 있는 사실] 블록. 상한을 넘으면 **추출 항목만** updated_at이 오래된 것부터 뺀다(남은 순서는 유지).

    직접 작성·편집한 항목(origin=user)은 사용자가 명시적으로 남긴 것이라 상한과 무관하게 항상 싣는다
    (2026-09-07 결정 — 메모 블록과 같은 보장). 상한 초과 경고는 매 턴 반복되므로 제외 건수가 바뀔 때만
    찍는다(_last_dropped_count).
    """
    global _last_dropped_count
    if not facts:
        return ""
    kept = list(facts)

    def render(items):
        """헤더 + 사실 줄들 — 토큰 측정과 최종 출력이 같은 문자열을 쓰도록 한 곳에서 만든다."""
        return MEMORY_BLOCK_HEADER + "\n" + "\n".join(_fact_line(f) for f in items)

    if estimate_tokens(render(kept), tokenizer) > max_tokens:
        by_age = sorted((f for f in kept if f.get("origin") != "user"),
                        key=lambda f: (f.get("updated_at") or "", f["id"]))
        while by_age and len(kept) > 1 and estimate_tokens(render(kept), tokenizer) > max_tokens:
            dropped = by_age.pop(0)
            kept = [f for f in kept if f["id"] != dropped["id"]]
    dropped_count = len(facts) - len(kept)
    if dropped_count != _last_dropped_count:
        _last_dropped_count = dropped_count
        if dropped_count:
            print(f"⚠️ [기억] 프롬프트 상한 {max_tokens}토큰 초과 — 오래된 {dropped_count}건 제외")
    return render(kept)


def format_user_note_block(note) -> str:
    """직접 남긴 기억 블록 — 비어 있으면 빈 문자열. 원문을 그대로 싣는다(정제·절단 없음, 상한은 저장 시 검사)."""
    text = (note or "").strip()
    return f"{USER_NOTE_BLOCK_HEADER}\n{text}" if text else ""


def estimate_tokens(text, tokenizer=None) -> int:
    """텍스트의 토큰 수를 추정한다. 토크나이저가 없으면 글자수 근사치 폴백."""
    if not text:
        return 0
    if tokenizer is not None:
        try:
            return len(tokenizer.encode(text))
        except Exception:
            pass
    return int(len(text) / CHARS_PER_TOKEN) + 1


def strip_tool_summary(text):
    """저장된 assistant 텍스트에서 **끝에 붙은** 도구 요약 줄을 걷어낸다.

    자비스 턴은 `_finalize_chat(extra_log_line=...)`이 대화 로그에 응답 본문 다음 줄로
    `[도구] set_volume(level=30) ok`를 붙여 저장한다. DB에는 그대로 두어야 하지만
    (로그 창 표시·summarize_calls 동작 불변), 그 문자열이 다음 턴 프롬프트에
    **모델 자신의 발화(assistant)로** 되돌아오는 것이 문제다. 모델은 그 형식을
    자기 출력으로 흉내 내, 도구를 한 번도 부르지 않은 채 `[도구] 이름(인자) ok`를
    위조하고 완료를 보고한다(2차 재학습 LoRA 실측 = 164턴 중 17턴 허위 완료 보고,
    그중 13턴이 마커 위조 — 스펙 부록 I.4·I.11). 학습 데이터에는 이 문자열이
    한 건도 없었다(도구 4,695행·대화 9,742행에 0건) — 프롬프트 히스토리를 보고
    따라 한 in-context 모방이다. 그래서 프롬프트에서 형식 자체를 없앤다.

    **정보를 다른 형식으로 되살리지 않는다.** 모델의 본문 응답이 이미 자연어로
    같은 내용을 담고 있어("볼륨 30으로 맞췄어요") 맥락은 그대로 살아 있고,
    새 주석 형식을 넣으면 흉내 낼 대상이 하나 더 생길 뿐이다.

    규칙(의도적으로 보수적):
    - 텍스트 **끝**에서부터 빈 줄과 `TOOL_SUMMARY_PREFIX`(또는 `CANCELLED_MARKER_PREFIX`, 허위 완료 가드 표시
      `NOT_EXECUTED_NOTE` — 묶음 S12)로 **줄이 시작하는** 줄만 걷어낸다.
      들여쓴 줄·따옴표로 감싼 줄·문장 중간의 같은 문자열은 건드리지 않는다
      (사용자가 이 형식을 인용해 이야기하는 산문을 살려 두기 위한 안전한 쪽 선택).
    - 중간에 낀 줄은 남긴다 — 서버가 붙이는 위치는 언제나 맨 끝이다.
    - 결과는 rstrip한다. 요약 줄이 내용의 전부였다면 빈 문자열이 된다.
    """
    if not text:
        return ""
    lines = text.splitlines()
    end = len(lines)
    while end > 0:
        line = lines[end - 1]
        if (not line.strip() or line.startswith(TOOL_SUMMARY_PREFIX)
                or line.startswith(CANCELLED_MARKER_PREFIX) or line.startswith(NOT_EXECUTED_NOTE)):
            end -= 1
            continue
        break
    return "\n".join(lines[:end]).rstrip()


def _user_view(text):
    """프롬프트로 나가는 user 칸 — 관찰·알림 표식은 고정 문구로 바꾼다(정확 일치만)."""
    return BACKGROUND_EVENT_NOTE if text == BACKGROUND_EVENT_USER else (text or "")


def _pair_tokens(pair, tokenizer=None, replay_tools=False) -> int:
    """대화 쌍 1건이 프롬프트에서 차지할 토큰 수 — trim_window/trim_view의 예산 계산 단위.

    replay_tools=True(자비스 뷰)면 toolTurn을 되살린 크기(한마디·툴콜·결과·본문)로 센다 — 뷰 축소가 실제로
    보내는 내용과 어긋나지 않게. 되살릴 toolTurn이 없으면 평문 쌍과 같다."""
    # 프롬프트에 실제로 들어가는 형태(user 치환·assistant 도구 요약 줄 제거 후)로 센다 —
    # 예산 계산과 전송 내용이 어긋나지 않게.
    user_tokens = estimate_tokens(_user_view(pair.get("user")), tokenizer)
    body = strip_tool_summary(pair.get("assistant") or "")
    if replay_tools:
        replay = tool_turn.replay_tokens(pair.get("toolTurn"), tokenizer, fallback_final=body)
        if replay:
            return user_tokens + replay
    return user_tokens + estimate_tokens(body, tokenizer)


def trim_window(pairs, budget_tokens, tokenizer=None):
    """예산 초과 시 오래된 쌍부터 잘라 예산의 절반 이하로 줄인다.

    한 번에 여러 쌍을 잘라내므로 다음 오버플로까지 윈도우 시작점이 고정되어
    llama.cpp의 KV 캐시 프리픽스 재사용이 유지된다. (매 턴 1쌍씩 미는
    슬라이딩 방식은 매 턴 캐시를 깨뜨린다.)

    Args:
        pairs: [{"id": int, "user": str, "assistant": str}] — id 오름차순
        budget_tokens: 히스토리에 허용된 토큰 예산
    Returns:
        (남길 pairs, 새 window_start_log_id 또는 None(변경 없음))
        새 경계는 "마지막으로 버려진 쌍의 id"이다. (id > 경계 가 곧 윈도우)
    """
    if not pairs:
        return [], None

    total = sum(_pair_tokens(p, tokenizer) for p in pairs)
    if total <= budget_tokens:
        return pairs, None

    target = budget_tokens // 2
    kept = list(pairs)
    last_dropped_id = None
    while len(kept) > 1 and total > target:
        dropped = kept.pop(0)
        last_dropped_id = dropped["id"]
        total -= _pair_tokens(dropped, tokenizer)
    return kept, last_dropped_id


def trim_view(pairs, budget_tokens, tokenizer=None, replay_tools=False):
    """프롬프트 뷰 전용 축소 한 번 — budget_tokens 이하가 될 때까지 오래된 쌍부터 뺀다.

    자비스 턴처럼 tools 정의만큼 히스토리를 더 줄여야 할 때 쓴다. DB 경계(window_start)는
    건드리지 않는다 — 그 몫은 trim_window. 최소 1쌍은 남긴다(스펙 2026-09-07 §2-8).
    얼마까지 줄일지는 호출자가 정한다 — fetch_chat_context는 뷰가 예산을 넘을 때만 예산의 VIEW_CHUNK_RATIO를 넘긴다
    (시작점 고정, 보고서 P1). replay_tools=True면 쌍 크기를 도구 왕복을 되살린 뷰 기준으로 센다(_pair_tokens 참고).

    Returns:
        (남길 pairs, 마지막으로 뺀 쌍의 id 또는 None(변경 없음))
    """
    if not pairs:
        return [], None
    total = sum(_pair_tokens(p, tokenizer, replay_tools) for p in pairs)
    kept = list(pairs)
    last_dropped_id = None
    while len(kept) > 1 and total > budget_tokens:
        dropped = kept.pop(0)
        last_dropped_id = dropped["id"]
        total -= _pair_tokens(dropped, tokenizer, replay_tools)
    return kept, last_dropped_id


# ──────────────────────────────────────────────────────────────────────────────
# 자비스 뷰 정리(묶음 S12, 글래스 실측 2026-10-02)
# ──────────────────────────────────────────────────────────────────────────────
# 복원 뷰는 기록을 모델 자신의 지난 행동으로 보여 준다 — 이번 턴과 어긋난 쌍은 그대로 본보기가 된다. 실측(history_replay_probe):
# 지난 "웹 검색 도구가 없어요" 답이 남은 채 web을 켜면 9번 중 3번 같은 거절을 되풀이했고(2회 실행 12/18), 안경 프로필(도구 38개)의
# 기록에 PC 왕복(launch_app 등)이 있으면 "크롬 닫아줘"에 power(lock)·turn_off_display처럼 목록 안의 엉뚱한 도구를 3/3 불렀다.
# 학습 데이터 멀티턴 446행은 지난 툴콜이 전부 그 행의 도구 목록 안에 있고(목록 밖 0건), 지난 거절 뒤 재시도 행도 없다.
# 그래서 아래 쌍은 자비스 뷰에서 뺀다(새 표식으로 바꿔 넣지 않는다 — 부록 I.11: 새 형식은 흉내 낼 대상이 된다):
#   이번 턴 도구 목록에 없는 도구를 부른 왕복 · 기기에서 안 돼 실패만 한 왕복(_UNAVAILABLE_ERRORS) · 요약 줄만 있는 옛 형식 자비스 턴
#   (toolTurn 이전 — 뷰에서 "명령 → 했어요" 평문이 된다, 스펙 2026-09-24 §1) · 도구 없이 완료만 말한 쌍 · 지난 "도구가 없어요" 답 ·
#   배경 발화(관찰·알림이 먼저 건넨 말 — 학습 0건이고 "타이머 끝났어요"를 흉내 낸다, 파인튜닝 점검 H3).
# 묶음 S13: 허위 완료 가드가 꼬리(NOT_EXECUTED_NOTE)를 붙인 턴 · 행동 요청에 조회 도구만 돌거나 실패하고 완료를 말한 왕복(가드의 도구
#   뒤 2차 검사와 같은 기준, claims.false_done_after_tools)도 뺀다. 다른 기기의 거절("이 기기에서는 … 수 없어요. PC에서 말하면 돼요")은
#   지난 거절 답처럼 다루되, 지금 목록에도 대상 도구가 없으면(같은 안경) 지금도 맞는 답이라 남긴다.
# 묶음 S13 후속: 마무리 답이 비어 서버가 대신 "요청하신 작업을 처리했어요."(say.EMPTY_FINAL_DONE)라고 남긴 왕복은 성공한 행동 도구가
#   없으면(전부 실패·조회만) 요청 판정과 무관하게 뺀다 — 그 전 서버는 도구가 전부 실패해도 이 말을 남겼다.
# 정리한 뒤 자비스 뷰는 쌍 수 상한(server_config.LLM.JARVIS_HISTORY_MAX_PAIRS)도 따른다(_pinned_view — 넘칠 때만 한 번에 줄여 고정).
# 일반 채팅 뷰와 DB 경계·사실 노출 규칙은 바뀌지 않는다.
_UNAVAILABLE_ERRORS = frozenset({"unsupported", "not_implemented", "tool_not_available", "category_disabled",
                                 "jarvis_disabled", "client_not_ready"})


def _has_tool_summary(text) -> bool:
    """로그 assistant 칸에 서버가 붙인 [도구] 요약 줄이 있는가(자비스 턴이었다는 표지)."""
    return any(line.startswith(TOOL_SUMMARY_PREFIX) for line in str(text or "").splitlines())


def _has_not_executed_note(text) -> bool:
    """로그 assistant 칸에 허위 완료 가드의 표시 줄(NOT_EXECUTED_NOTE)이 따로 있는가 — 가드가 실행되지 않은 완료로 본 턴."""
    return any(line.strip().startswith(NOT_EXECUTED_NOTE) for line in str(text or "").splitlines())


def _server_done_without_action(final, results) -> bool:
    """서버가 대신 남긴 완료 문구(EMPTY_FINAL_DONE)가 마무리 본문인데 성공한 행동 도구가 하나도 없는 왕복인가(묶음 S13 후속).
    results: tool_turn.call_results의 [(도구 이름, 성공)]."""
    if str(final or "").strip() != EMPTY_FINAL_DONE:
        return False
    return not any(ok and not claims.is_query_tool(name) for name, ok in results)


def _refusal_still_valid(user, tool_names) -> bool:
    """지난 거절 답이 지금 도구 목록에서도 맞는가 — 요청 대상 도구(정보 질문이면 web_search)가 지금 목록에 하나도 없을 때만.
    목록이나 대상을 모르면 아니라고 본다(종전처럼 뺀다)."""
    if tool_names is None:
        return False
    targets = set(claims.target_tools(user))
    if claims.info_question(user):
        targets.add("web_search")
    return bool(targets) and not (targets & set(tool_names))


def replay_keep(pair, tool_names=None) -> bool:
    """자비스 복원 뷰에 이 쌍을 실을까(위 규칙). tool_names는 이번 턴 도구 이름 집합 — None이면 목록 규칙은 건너뛴다."""
    assistant = pair.get("assistant") or ""
    user = pair.get("user")
    if _has_not_executed_note(assistant):
        return False
    data = tool_turn.deserialize_tool_turn(pair.get("toolTurn"))
    if data is not None:
        if tool_names is not None and any(n not in tool_names for n in tool_turn.call_names(data)):
            return False
        errors = tool_turn.failure_errors(data)
        if errors and all(e in _UNAVAILABLE_ERRORS for e in errors):
            return False
        final = data["final"] or strip_tool_summary(assistant)
        results = tool_turn.call_results(data)
        if _server_done_without_action(final, results):
            return False
        return not claims.false_done_after_tools(user, final, results)
    if _has_tool_summary(assistant) or user == BACKGROUND_EVENT_USER:
        return False
    body = strip_tool_summary(assistant)
    if claims.is_false_done(user, body):
        return False
    # "못 해요" 꼴이라도 도구 요청·검색할 정보 질문에 대한 답일 때만 뺀다 — 잡담·역할극 쌍은 남긴다(묶음 S12 검토). 지금 목록에도
    # 대상 도구가 없으면 그 거절은 지금도 맞는 답이라 남긴다(묶음 S13 — 같은 안경에서 쌓인 "이 기기에서는 못 해요").
    asked = bool(claims.request_categories(user)) or claims.info_question(user)
    if asked and claims.claims_unable(body):
        return _refusal_still_valid(user, tool_names)
    return True


def pairs_to_messages(pairs, replay_tools=False):
    """로그 쌍 목록을 role이 분리된 메시지 배열로 변환한다.

    user가 BACKGROUND_EVENT_USER면 BACKGROUND_EVENT_NOTE로 바꾸고, assistant에서는 도구 요약 줄을
    걷어낸다(strip_tool_summary 참고). DB 원문은 그대로 두고 **프롬프트로 나가는 뷰만** 거른다.
    요약 줄이 내용의 전부였던 턴도 빈 content로 메시지를 남겨 user/assistant 교대를 깨지 않는다.

    replay_tools=True(자비스 턴 전용, 스펙 2026-09-24 §4): 쌍에 toolTurn이 있으면 assistant 한 건 대신
    assistant(tool_calls) → tool → … → assistant(본문)으로 되살린다 — 학습 데이터의 멀티턴 구조와 같다.
    toolTurn이 없거나 손상됐으면 평문 쌍 그대로다. 일반 채팅(web_only·순수 대화)은 False — 클라 실행
    도구가 프롬프트에 없는 턴에 그 툴콜을 보여 주지 않는다.
    """
    messages = []
    for p in pairs:
        messages.append({"role": "user", "content": _user_view(p["user"])})
        body = strip_tool_summary(p["assistant"])
        tail = tool_turn.replay_messages(p.get("toolTurn"), body) if replay_tools else None
        if tail is None:
            messages.append({"role": "assistant", "content": body})
        else:
            messages.extend(tail)
    return messages


# ──────────────────────────────────────────────────────────────────────────────
# 프롬프트 뷰 시작점 고정(보고서 P1)
# ──────────────────────────────────────────────────────────────────────────────
# 자비스 뷰는 매 턴 "예산 안에 드는 가장 긴 꼬리"를 새로 구해 첫 메시지가 턴마다 바뀌었다 — llama-server KV 프리픽스가
# 깨져 히스토리 90쌍에서 매 턴 약 3,200토큰을 다시 평가했다(4.2~4.4초). 모드(도구 구성)별 시작점을 기억해 이어 쓰다가,
# 뷰가 예산을 넘을 때만 예산의 이 비율까지 한 번에 줄여 옮긴다(trim_window의 절반 규칙과 같은 취지) — 유효 히스토리는 예산의
# 이 비율~100%를 오간다. 0.6이면 옮긴 직후 기본 설정 자비스 예산(3,222)의 약 1,930토큰으로 슬롯 컨텍스트를 올리기 전 문제
# 수준(1,851)과 비슷해 0.75로 올렸다(사용자 결정 G19 — 하한 약 2,420, 대가는 옮기는 빈도 약 2배·옮길 때마다 약 3k 재평가 1회).
VIEW_CHUNK_RATIO = 0.75
# 평문 뷰(일반 채팅 웹 도구 2개)는 DB 예산과 뷰 예산의 차가 DB 예산의 이 비율보다 작으면 줄이지 않는다 — 그 좁은
# 띠(약 186토큰) 때문에 시작점이 밀리던 턴(시뮬레이션 4%)을 없앤다. 실제로 넘치면 컨텍스트 가드가 잡는다.
VIEW_SKIP_BAND_RATIO = 0.05
# 기억할 시작점 수 — 넘치면 가장 오래 안 쓴 것부터 버린다. 세션 × 모드(평문·복원·예약 토큰)별 키라 세션을 서너 개 오가도
# 시작점이 밀려나지 않게 16(스펙 2026-10-08 chat-sessions §4-4).
VIEW_ANCHOR_SLOTS = 16


@dataclass(frozen=True)
class _ViewAnchor:
    """한 모드의 뷰 시작점 — 뷰 = DB 창 안에서 id > boundary인 쌍."""
    db_path: str           # 어느 DB의 시작점인지(실측 사본·테스트 DB와 섞이지 않게)
    window_start: int      # 고정할 때의 DB 경계 — 뒤로 가면(복원·초기화) 무효
    boundary: int          # 뷰가 시작하는 경계(이 id 다음 쌍부터)
    ids: tuple             # 마지막으로 만든 뷰의 쌍 id — 이번 뷰 앞부분과 다르면(로그 삭제) 무효, 가드 반영의 기준


_view_anchors: "OrderedDict[str, _ViewAnchor]" = OrderedDict()
_view_lock = threading.Lock()      # 채팅 턴 스레드들(연결이 여럿일 수 있다)과 기동 워밍업이 함께 읽고 쓴다


def reset_view_anchors() -> None:
    """기억한 뷰 시작점을 모두 지운다(테스트·진단용) — 다음 턴은 처음 기동한 것처럼 계산한다."""
    with _view_lock:
        _view_anchors.clear()


def _anchor_valid(anchor, db_path, kept, window_start) -> bool:
    """시작점을 이번 턴에도 그대로 써도 되는가.

    무효: 다른 DB, DB 경계가 뒤로 감(복원·초기화), DB 경계가 시작점을 지나 앞으로 감(뷰가 창 밖을 가리킨다),
    시작점 뒤의 로그가 사라짐(지난 뷰의 id가 이번 뷰의 앞부분이 아니다). 경계가 시작점 앞에서만 움직였으면 뷰는 그대로라
    유지한다 — DB 트리밍 턴에도 프리픽스가 깨지지 않는다.
    """
    if anchor.db_path != db_path or window_start < anchor.window_start or window_start > anchor.boundary:
        return False
    ids = tuple(p["id"] for p in kept if p["id"] > anchor.boundary)
    return ids[:len(anchor.ids)] == anchor.ids


def _pinned_view(key, db_path, kept, window_start, limit, tokenizer, replay_tools, max_pairs=None):
    """고정된 시작점으로 뷰를 만든다 → (뷰 쌍, 시작 경계 id, 쌍별 토큰).

    시작점이 없거나 무효면 DB 경계에서 시작한다. 뷰가 limit을 넘을 때만 limit×VIEW_CHUNK_RATIO까지 한 번에 줄여 시작점을
    옮긴다. limit이 None이면(평문 뷰의 좁은 띠) 줄이지 않고 가드가 옮겨 둔 시작점만 따른다. 결과를 key로 기억한다.
    key에는 세션 id가 들어 있어(fetch_chat_context) 세션이 바뀌면 새 시작점을 잡는다 — 지난 세션의 시작점은 LRU
    (VIEW_ANCHOR_SLOTS)에 남았다가 밀려난다(스펙 2026-10-08 chat-sessions §4-4).
    max_pairs(자비스 뷰 쌍 수 상한, 묶음 S12)가 있으면 쌍 수가 넘칠 때도 같은 식으로 max_pairs×VIEW_CHUNK_RATIO쌍까지 한 번에 줄인다.
    """
    with _view_lock:
        anchor = _view_anchors.get(key)
        if anchor is not None and not _anchor_valid(anchor, db_path, kept, window_start):
            anchor = None
        boundary = anchor.boundary if anchor is not None else window_start
        view = [p for p in kept if p["id"] > boundary]
        sizes = [_pair_tokens(p, tokenizer, replay_tools) for p in view]
        if limit is not None and sum(sizes) > limit:
            trimmed, dropped = trim_view(view, int(limit * VIEW_CHUNK_RATIO), tokenizer, replay_tools=replay_tools)
            if dropped is not None:
                sizes = sizes[len(view) - len(trimmed):]
                view, boundary = trimmed, dropped
        if max_pairs is not None and len(view) > max_pairs:
            keep = max(1, int(max_pairs * VIEW_CHUNK_RATIO))
            boundary = view[len(view) - keep - 1]["id"]
            view, sizes = view[-keep:], sizes[-keep:]
        _view_anchors[key] = _ViewAnchor(db_path, window_start, boundary, tuple(p["id"] for p in view))
        _view_anchors.move_to_end(key)
        while len(_view_anchors) > VIEW_ANCHOR_SLOTS:
            _view_anchors.popitem(last=False)
    return view, boundary, sizes


def note_guard_drop(view_info, dropped, chunk=True) -> int:
    """컨텍스트 가드가 뷰 앞쪽 dropped블록(블록 = 쌍 하나)을 떨궜을 때 부른다 — 지금 프롬프트에서 더 뺄 블록 수를 돌려준다.

    시작점을 떨군 자리 뒤로 옮기면서 남은 뷰를 VIEW_CHUNK_RATIO까지 한 번 더 줄인다 — 가드가 매 턴 조금씩 떨궈 시작점이
    매 턴 밀리던 것을 막고(보고서 P1·P3), 다음 턴은 이번 프롬프트와 같은 자리에서 시작한다. chunk=False면 더 줄이지 않고
    떨군 블록 수만큼만 옮긴다(이미 줄인 뒤 system이 커져 가드가 한 번 더 떨군 몫 — 그때는 0을 돌려준다).
    view_info는 fetch_chat_context가 채운 것(key·ids·sizes·memory_block_for). 비었거나(스텁 경로) 그사이 다른 턴이 같은
    모드의 뷰를 새로 만들었으면(ids 불일치) 아무것도 하지 않고 0. 반영하면 view_info도 남은 뷰로 바꾸고, 옮긴 시작점 기준
    기억 블록을 view_info["memory_block"]에 넣는다 — 가드가 같은 턴의 system을 그 블록으로 고쳐 다음 턴과 같게 한다.
    """
    info = view_info or {}
    key, ids, sizes = info.get("key"), list(info.get("ids") or []), list(info.get("sizes") or [])
    if not key or dropped <= 0 or dropped > len(ids) or len(sizes) != len(ids):
        return 0
    rest = sizes[dropped:]
    extra = 0
    if chunk:
        total, target = sum(rest), int(sum(rest) * VIEW_CHUNK_RATIO)
        while extra < len(rest) - 1 and total > target:
            total -= rest[extra]
            extra += 1
    cut = dropped + extra
    with _view_lock:
        anchor = _view_anchors.get(key)
        if anchor is None or anchor.ids != tuple(ids):
            return 0
        _view_anchors[key] = replace(anchor, boundary=ids[cut - 1], ids=tuple(ids[cut:]))
    view_info.update(ids=ids[cut:], sizes=sizes[cut:], boundary=ids[cut - 1])
    make_block = info.get("memory_block_for")
    if callable(make_block):
        view_info["memory_block"] = make_block(ids[cut - 1])
    return extra


def history_block_sizes(messages) -> list:
    """히스토리 메시지 배열을 '대화 블록'(user로 시작해 다음 user 직전까지)별 메시지 수로. 평문 쌍은 2,
    도구 왕복을 되살린 쌍은 2 + 툴콜/결과 메시지 수. 컨텍스트 가드가 블록째 떨구는 단위(스펙 2026-09-24 §4)."""
    sizes = []
    for m in messages:
        if m.get("role") == "user" or not sizes:
            sizes.append(1)
        else:
            sizes[-1] += 1
    return sizes


def fetch_chat_context(db, tokenizer, context_tokens, *, view_reserve_tokens=0, replay_tools=False,
                       replay_names=None, view_key="", persist=True, view_info=None):
    """채팅에 넣을 (히스토리 메시지, 기억 블록)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다. 기억 블록은 사용자 메모 블록(user_note) 뒤에
    **그 턴의 유효 경계** 기준으로 노출 사실을 골라 조립한다(select_visible_facts). 장기기억이 꺼져 있으면
    메모까지 포함해 빈 문자열이다.

    히스토리는 현재 세션(state["current_session_id"])만 읽고, 그 id를 view_info["session_id"]로 돌려준다 — 턴은 그 id로
    record_log한다(스펙 2026-10-08 §4-2). 뷰 시작점 키와 사실 노출 집합도 세션별이다 — 사실은 출처가 현재 세션 창 안에
    있을 때만 숨기므로 다른 세션에서 뽑힌 사실은 보인다(§4-4).

    메모 블록과 사실 블록은 system에 들어가므로 그 토큰만큼 히스토리 예산을 줄인다(하한 = 원 예산의 절반).
    사실 블록은 현 경계 기준으로 먼저 조립해 차감하고, 트리밍으로 경계가 전진하면 새 경계로 다시 조립한다
    (스펙 2026-09-07 §2-1 — 재조립로 늘어난 몫은 컨텍스트 가드가 흡수). 메모는 저장 시에만, 사실은
    추출·편집 시에만 바뀌므로 트리밍 경계 안정성(KV 캐시 프리픽스)에는 영향이 없다.

    view_reserve_tokens(자비스 tools 추정 토큰): 같은 예산식을 `context_tokens - reserve`로 다시 계산한 뷰 예산으로
    **프롬프트 뷰만** 추가 축소한다. DB 경계는 모드와 무관하게 DB 예산으로만 움직인다(스펙 §2-8). 뷰는 모드별로 시작점을
    기억해 이어 쓰고, 예산을 넘을 때만 예산의 VIEW_CHUNK_RATIO까지 한 번에 줄여 옮긴다(보고서 P1, _pinned_view). 평문 뷰는
    두 예산 차가 좁으면(VIEW_SKIP_BAND_RATIO 미만) 줄이지 않는다. 사실 노출 기준(유효 경계)은 고정된 시작점이다(§2-9) —
    시작점이 그대로인 턴에는 기억 블록도 같다.

    replay_tools(자비스 턴, 스펙 2026-09-24 §4): 히스토리를 도구 왕복 복원 뷰(pairs_to_messages(replay_tools=True))로
    만들고, 뷰 축소도 그 크기로 센다 — DB 트리밍(trim_window)은 여전히 평문 크기 기준이라 경계는 모드와 무관하다.
    복원 뷰는 뷰 시작점을 잡기 전에 replay_keep으로 정리한다(묶음 S12) — replay_names(이번 턴 도구 이름 집합)가 있으면 목록 밖
    도구의 왕복도 뺀다. 뷰 시작점 장부(view_info ids)·가드가 떨굴 블록이 정리된 쌍과 1:1이 되게 정리가 먼저다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_after/update_memory_window_start/fetch_facts/
            fetch_user_note 제공)
        tokenizer: transformers 토크나이저 또는 None
        context_tokens: 모델 컨텍스트 길이
        view_reserve_tokens: 프롬프트에서 tools 정의 등이 미리 차지하는 토큰(뷰 예산 계산에만 반영)
        replay_tools: 자비스 턴 — 로그 행의 toolTurn을 되살린 뷰를 돌려준다
        replay_names: 자비스 턴의 도구 이름 집합(tool_turn_settings.tool_names) — 복원 뷰에서 목록 밖 도구의 왕복을 뺀다
        view_key: 뷰 시작점을 따로 기억할 모드 구분(도구 구성 서명) — 예약 토큰·replay와 함께 키가 된다
        persist: False면 DB 경계를 옮기지 않는다(기동 프리픽스 워밍업의 읽기 전용 경로, 보고서 P2) — 계산 결과는 같다
        view_info: dict를 주면 이번 뷰의 key·ids·sizes·boundary를 채운다 — 컨텍스트 가드가 더 떨구면 note_guard_drop에 넘긴다.
            window_pairs에는 기록 위생(replay_keep) 전의 DB 창 쌍을 넣는다 — 허위 완료 가드가 재시도 말의 대상을 잇는다(G47).
            session_id에는 히스토리를 읽은 세션 id를 넣는다(턴이 기록까지 들고 간다, §4-2)
    """
    state = db.fetch_memory_state()
    session_id = int(state.get("current_session_id") or 0)
    pairs = db.fetch_logs_after(state["window_start_log_id"], session_id or None)
    window_ids = {p["id"] for p in pairs}        # 현재 세션 창 안 로그 — 사실 노출 판정(스펙 2026-10-08 §4-4), 추가 조회 없음
    note_block = ""
    facts = []
    deduction = 0
    if server_config.LLM.MEMORY_ENABLE:
        note_block = format_user_note_block(db.fetch_user_note())
        facts = db.fetch_facts()
        facts_pre = format_memory_block(select_visible_facts(facts, state["window_start_log_id"], window_ids),
                                        tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS)
        deduction = estimate_tokens(note_block, tokenizer) + estimate_tokens(facts_pre, tokenizer)

    def _budget(ctx):
        """컨텍스트 ctx 토큰에서 히스토리에 허용할 예산 — 비율 적용 후 메모·사실 블록 몫을 빼되 원 예산의 절반은 보장."""
        base = int(ctx * server_config.LLM.HISTORY_BUDGET_RATIO)
        return max(base // 2, base - deduction)

    budget = _budget(context_tokens)
    kept, new_start = trim_window(pairs, budget, tokenizer)
    window_start = state["window_start_log_id"]
    if new_start is not None:
        window_start = new_start
        if persist:
            db.update_memory_window_start(new_start, session_id or None)
            print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    effective_start = window_start
    if view_info is not None:
        # 정리 전 DB 창의 쌍 — 허위 완료 가드가 대상 없는 재시도 말("다시 해 줘")의 대상을 여기서 잇는다(G47). 뷰는 메시지 꼴이라 앞
        # 발화를 읽을 수 없고, 기록 위생이 지금 쓸 수 있는 도구의 평문 거절 쌍을 빼면 앞 요청이 뷰에서 사라진다(실서버 F 재측정).
        view_info["window_pairs"] = list(kept)
        view_info["session_id"] = session_id     # 턴이 기록까지 들고 가는 세션(스펙 2026-10-08 §4-2)
    if replay_tools:
        kept = [p for p in kept if replay_keep(p, replay_names)]
    if view_reserve_tokens > 0 or replay_tools:
        view_budget = _budget(max(0, context_tokens - view_reserve_tokens))
        # 복원 뷰는 평문보다 크므로 뷰 예산이 DB 예산과 같아도 다시 잰다. 평문 뷰는 두 예산 차가 좁으면 줄이지 않는다.
        wide_band = budget - view_budget >= budget * VIEW_SKIP_BAND_RATIO
        limit = view_budget if (replay_tools or wide_band) else None
        key = f"{'replay' if replay_tools else 'plain'}:{int(view_reserve_tokens)}:{view_key}:s{session_id}"
        max_pairs = getattr(server_config.LLM, "JARVIS_HISTORY_MAX_PAIRS", None) if replay_tools else None
        kept, effective_start, sizes = _pinned_view(key, os.path.abspath(server_config.DB_PATH), kept,
                                                    window_start, limit, tokenizer, replay_tools, max_pairs=max_pairs)
        if view_info is not None:
            view_info.update(key=key, ids=[p["id"] for p in kept], sizes=sizes, boundary=effective_start)

    memory_block = _assemble_memory_block(note_block, facts, effective_start, tokenizer, window_ids)
    if view_info is not None and "key" in view_info:
        # 컨텍스트 가드가 시작점을 옮기면(note_guard_drop) 그 기준 블록으로 같은 턴의 system을 고친다 — 다음 턴에야 사실
        # 노출이 바뀌어 system부터(자비스는 도구 정의까지) 다시 평가하는 일이 없게(S6 검토).
        view_info["memory_block"] = memory_block
        view_info["memory_block_for"] = lambda start: _assemble_memory_block(note_block, facts, start, tokenizer, window_ids)
    return pairs_to_messages(kept, replay_tools=replay_tools), memory_block


def _assemble_memory_block(note_block, facts, start, tokenizer, window_log_ids=None) -> str:
    """기억 블록 — 사용자 메모 블록이 앞, start 기준 노출 사실 블록이 뒤(빈 블록은 뺀다, 둘 다 비면 ""). 장기기억이 꺼져
    있으면 "". window_log_ids는 현재 세션 창 안 로그 id(select_visible_facts). fetch_chat_context와 note_guard_drop(시작점을
    옮긴 같은 턴)이 같은 함수로 만들어 바이트 단위로 같다."""
    if not server_config.LLM.MEMORY_ENABLE:
        return ""
    visible = select_visible_facts(facts, start, window_log_ids)
    blocks = (note_block, format_memory_block(visible, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
    return "\n\n".join(b for b in blocks if b)


def fetch_background_memory_block(db, tokenizer) -> str:
    """리얼톡(관찰 발화) 호출에 넣을 기억 블록 — 메모 블록 + **전체** 사실 블록(스펙 2026-09-11 observe-memory §3-1).

    채팅과 달리 발화 호출에는 히스토리가 없으므로 창 안에 원문이 있는 사실도 숨기지 않는다(정렬은
    select_visible_facts와 같다). 경계·워터마크는 읽지도 쓰지도 않는 순수 조회다. 장기기억이 꺼져 있으면 "".
    """
    if not server_config.LLM.MEMORY_ENABLE:
        return ""
    note_block = format_user_note_block(db.fetch_user_note())
    facts = sorted(db.fetch_facts(), key=lambda f: (_category_rank(f.get("category")), f["id"]))
    blocks = (note_block,
              format_memory_block(facts, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
    return "\n\n".join(b for b in blocks if b)
