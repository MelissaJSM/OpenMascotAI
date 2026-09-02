# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/memory.py
# 토큰 예산 기반 대화 윈도우 관리 + 롤링 요약(장기기억) + 항목별 사실 기억(memoryFacts)
#
# DB 커넥션(DatabaseManager), 토크나이저, LLM 호출 함수는 전부 인자로 주입받는다.
# Core.ai.llm_handler를 임포트하지 않으므로 순환 참조가 없고, 테스트에서 fake로
# 대체할 수 있다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import re
import threading
from datetime import datetime
import Core.runtime.server_config as server_config
from Core.ai.jarvis_tools import TOOL_SUMMARY_PREFIX

# 토크나이저 미로드 시 근사치 (한국어 기준 대략 2.5글자 = 1토큰, 보수적으로 잡음)
CHARS_PER_TOKEN = 2.5

# 중단된 스트리밍 턴의 로그 표식 접두 — 서버(handlers/chat.py)가 로그 맨 끝 줄로 붙인다.
# DB·로그 창에는 남기고(중단 턴의 부분 로그가 "잘림"으로 보이던 문제, 2026-09-01 제보),
# 프롬프트로 나가는 뷰에서는 도구 요약 줄과 같은 이유로 걷어낸다(형식 모방 방지).
CANCELLED_MARKER_PREFIX = "[중단됨]"

# 관찰·알림이 먼저 건넨 말은 user 칸에 이 문자열로 기록된다(handlers/observe.py·notification.py).
# 클라 ChatLogFilter.BackgroundEventUser와 글자 단위로 같아야 한다 — 로그 창 필터의 계약.
BACKGROUND_EVENT_USER = "System:BackgroundEvent"
# 프롬프트 히스토리에서 그 user 칸을 대신하는 고정 문구 — 모델이 "사용자가 System:BackgroundEvent라고
# 말했다"는 가짜 대화를 보지 않게 하되, 캐릭터의 선제 발화와 그 뒤 사용자 응답의 흐름은 살린다.
BACKGROUND_EVENT_NOTE = "(사용자 발화 없음 — 캐릭터가 먼저 건넨 말)"

# 요약 1회당 처리할 최대 대화 쌍 수 — 밀린 백로그를 청크 단위로 나눠 따라잡는다.
# (한 번에 전부 보내면 검증 상한을 영원히 넘겨 진행이 막힐 수 있다)
SUMMARY_MAX_PAIRS = 20

# 요약은 프로세스 내에서 동시에 하나만 실행한다 (중복 실행 시 lost-update 방지)
_summary_lock = threading.Lock()

SUMMARY_SYSTEM_PROMPT = (
    "[시스템: 대화 기록 요약 엔진]\n"
    "당신은 캐릭터 자아를 버리고 오직 대화 기록을 요약하는 엔진입니다.\n\n"
    "[절대 규칙]\n"
    "1. 반드시 '- '로 시작하는 개조식 불릿 목록만 출력하십시오.\n"
    "2. 3인칭 사실 서술만 사용하십시오. 감상, 인사말, 캐릭터 말투를 절대 포함하지 마십시오.\n"
    "3. [기존 요약]의 내용에 [새로 밀려난 대화]의 내용을 병합해 갱신된 요약 하나를 출력하십시오.\n"
    "4. 사용자의 인적 사항, 취향, 약속, 중요한 사건은 반드시 유지하고, 사소한 잡담은 버리십시오.\n"
    "5. 요약문 외에는 어떠한 텍스트도 출력하지 마십시오.\n"
)

# 요약 결과에 남은 대화체 잔재 감지 (줄 시작의 user:/assistant:, 불릿으로 감싼 경우 포함)
_DIALOG_REMNANT_PATTERN = re.compile(r"^\s*(?:-\s*)?(user|assistant)\s*:", re.IGNORECASE | re.MULTILINE)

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
# 추출 프롬프트의 기억 목록에서 직접 작성(origin=user) 항목에 붙는 표식. 모델이 update content에
# 그대로 복사해 넣는 경우가 있어 sanitize_fact_content가 걷어낸다.
USER_WRITTEN_MARK = "[직접 작성]"
# 추출 프롬프트 날짜 구분선의 요일 (datetime.weekday: 월=0)
_WEEKDAY_KO = ("월", "화", "수", "목", "금", "토", "일")

# 추출은 프로세스 내에서 동시에 하나만 실행한다 (중복 실행 시 lost-update 방지)
_extract_lock = threading.Lock()
# 배치 시작 log id → 연속 실패 횟수. 동시에 한 배치만 추적한다(새 키로 시작할 때 다른 키는 지운다).
# 프로세스 메모리 — 재시작이면 0부터(무해).
_batch_failures = {}
# format_memory_block이 마지막으로 제외한 건수 — 매 턴 같은 경고를 찍지 않기 위한 기억.
_last_dropped_count = 0

# llama-server json_schema 파라미터로 전달 — 출력이 문법 수준에서 강제된다(관찰 모드와 같은 경로).
EXTRACT_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "add": {"type": "array", "items": {
            "type": "object",
            "properties": {"content": {"type": "string"},
                           "category": {"type": "string", "enum": list(FACT_CATEGORIES)}},
            "required": ["content", "category"], "additionalProperties": False}},
        "update": {"type": "array", "items": {
            "type": "object",
            "properties": {"id": {"type": "integer"}, "content": {"type": "string"}},
            "required": ["id", "content"], "additionalProperties": False}},
        "delete": {"type": "array", "items": {"type": "integer"}},
    },
    "required": ["add", "update", "delete"],
    "additionalProperties": False,
}

EXTRACT_SYSTEM_PROMPT = (
    "[시스템: 대화 기억 추출 엔진]\n"
    "당신은 캐릭터 자아를 버리고 대화에서 오래 기억할 사실만 골라내는 엔진입니다.\n\n"
    "[규칙]\n"
    "1. 사용자의 인적 사항(profile), 취향(preference), 관계·가족·친구·반려동물(relationship), "
    "약속·일정(plan), 중요한 사건(event)만 기억합니다. 인사·잡담·일회성 감상·캐릭터의 말은 기억하지 않습니다. "
    "\"assistant:\" 줄은 캐릭터의 말입니다.\n"
    "2. 각 사실은 3인칭 한 문장(120자 이하)으로 씁니다. \"사용자는 …\" 형태.\n"
    "3. 시점이 중요한 사실(약속·일정·사건)은 그 대화의 날짜를 기준으로 절대 날짜(YYYY-MM-DD)를 내용에 "
    "포함합니다. \"내일\"·\"다음주\" 같은 상대 표현은 절대 날짜로 바꿉니다.\n"
    "4. [현재 기억 목록]과 겹치면 add하지 말고, 바뀐 내용이면 그 id로 update합니다. 더는 사실이 아니게 된 "
    "항목은 delete합니다. 단, 표시가 [직접 작성]인 항목은 delete하지 마십시오.\n"
    "5. 기억 목록이 상한에 가까우면 비슷한 항목을 update로 합치고 사소한 항목을 delete하십시오.\n"
    "6. 새로 기억할 것이 없으면 세 배열을 모두 비워 둡니다.\n"
    "7. JSON 외에는 어떠한 텍스트도 출력하지 마십시오.\n"
)

_WS_RUN = re.compile(r"\s+")


def _category_rank(category) -> int:
    return FACT_CATEGORIES.index(category) if category in FACT_CATEGORIES else len(FACT_CATEGORIES)


def _category_label(category) -> str:
    return FACT_CATEGORY_LABELS.get(category, FACT_CATEGORY_LABELS["other"])


def _is_fact_id(value) -> bool:
    # bool은 int의 하위형이라 True가 id 1로 통과한다 — 명시적으로 배제
    return isinstance(value, int) and not isinstance(value, bool)


def _date_label(date) -> str:
    """추출 프롬프트 구분선 라벨 — "YYYY-MM-DD (요일)". 파싱 실패(빈 값 포함)는 "날짜 미상"."""
    try:
        parsed = datetime.strptime(date, "%Y-%m-%d")
    except (TypeError, ValueError):
        return "날짜 미상"
    return f"{date} ({_WEEKDAY_KO[parsed.weekday()]})"


def select_visible_facts(facts, window_start_log_id):
    """프롬프트에 노출할 사실 — 직접 작성(user)이거나, 출처가 없거나, 출처 로그가 전부 윈도우 밖.

    아직 윈도우 안에 원문이 있는 사실은 숨긴다: 원문과 중복이고, 매 턴 system이 바뀌면
    llama.cpp KV 캐시 프리픽스가 깨진다. 트리밍(경계 전진) 시점에만 노출 집합이 바뀐다.
    정렬은 분류 순서(FACT_CATEGORIES) → id 오름차순.
    """
    visible = []
    for f in facts:
        sources = f.get("sources") or []
        if f.get("origin") == "user" or not sources or max(sources) <= window_start_log_id:
            visible.append(f)
    return sorted(visible, key=lambda f: (_category_rank(f.get("category")), f["id"]))


def _fact_line(fact) -> str:
    return f"- ({_category_label(fact.get('category'))}) {fact['content']}"


def format_memory_block(facts, tokenizer, max_tokens) -> str:
    """[기억하고 있는 사실] 블록. 상한을 넘으면 updated_at이 오래된 것부터 뺀다(남은 순서는 유지).

    상한 초과 경고는 매 턴 반복되므로 제외 건수가 바뀔 때만 찍는다(_last_dropped_count).
    """
    global _last_dropped_count
    if not facts:
        return ""
    kept = list(facts)

    def render(items):
        return MEMORY_BLOCK_HEADER + "\n" + "\n".join(_fact_line(f) for f in items)

    if estimate_tokens(render(kept), tokenizer) > max_tokens:
        by_age = sorted(kept, key=lambda f: (f.get("updated_at") or "", f["id"]))
        while len(kept) > 1 and estimate_tokens(render(kept), tokenizer) > max_tokens:
            dropped = by_age.pop(0)
            kept = [f for f in kept if f["id"] != dropped["id"]]
    dropped_count = len(facts) - len(kept)
    if dropped_count != _last_dropped_count:
        _last_dropped_count = dropped_count
        if dropped_count:
            print(f"⚠️ [기억] 프롬프트 상한 {max_tokens}토큰 초과 — 오래된 {dropped_count}건 제외")
    return render(kept)


def build_extract_messages(facts, pairs):
    """현재 기억 목록(id 포함) + 새 대화(날짜·요일 구분선)로 추출 요청 메시지를 만든다.

    user 칸은 원문 그대로 쓴다 — 관찰·알림 행(BACKGROUND_EVENT_USER)은 run_pending_extraction이
    미리 걸러내므로 여기까지 오지 않는다. assistant는 도구 요약 줄을 걷어낸다(strip_tool_summary).
    """
    if facts:
        lines = []
        for f in facts:
            mark = f" {USER_WRITTEN_MARK}" if f.get("origin") == "user" else ""
            lines.append(f"#{f['id']} ({_category_label(f.get('category'))}){mark} {f['content']}")
        fact_text = "\n".join(lines)
    else:
        fact_text = "(없음)"

    dialog, last_label = [], None
    for p in pairs:
        label = _date_label((p.get("userTime") or "")[:10])
        if label != last_label:
            dialog.append(f"--- {label} ---")
            last_label = label
        dialog.append(f"user: {p['user']}")
        dialog.append(f"assistant: {strip_tool_summary(p['assistant'])}")

    max_count = server_config.LLM.MEMORY_FACTS_MAX_COUNT
    user_content = (
        f"[현재 기억 목록] ({len(facts)}/{max_count}건)\n{fact_text}\n\n"
        f"[새 대화]\n" + "\n".join(dialog)
    )
    return [
        {"role": "system", "content": EXTRACT_SYSTEM_PROMPT},
        {"role": "user", "content": user_content},
    ]


def sanitize_fact_content(text, max_chars):
    """사실 한 줄 정제 — [직접 작성] 표식 제거·공백 접기·strip·길이 자르기.
    빈 값·대화체 잔재·서버 표식은 None."""
    if not isinstance(text, str):
        return None
    s = _WS_RUN.sub(" ", text.replace(USER_WRITTEN_MARK, " ")).strip()
    if not s or _DIALOG_REMNANT_PATTERN.search(s):
        return None
    if s.startswith(TOOL_SUMMARY_PREFIX) or s.startswith(CANCELLED_MARKER_PREFIX):
        return None
    return s[:max_chars].rstrip()


def validate_patch(raw, facts, max_count, max_chars) -> dict:
    """모델 패치를 정제한다 — 없는 id·직접 작성 삭제·중복·빈 내용·상한 초과를 걸러낸 add/update/delete.

    delete를 먼저 확정한 뒤 "남는 사실"의 내용으로 중복을 검사한다 — 모델이 "delete #3 + 같은 내용 add"로
    항목을 교체하는 패턴이 중복으로 버려져 사실이 사라지지 않게. update는 같은 id의 첫 채택 항목만 받고,
    다른 사실과 같은 내용으로의 갱신(자기 내용 그대로 포함)은 무시한다.
    """
    patch = {"add": [], "update": [], "delete": []}
    if not isinstance(raw, dict):
        return patch
    by_id = {f["id"]: f for f in facts}

    for fid in raw.get("delete") or []:
        if not _is_fact_id(fid) or fid not in by_id:
            continue
        if by_id[fid].get("origin") == "user":
            print(f"⚠️ [기억] 직접 작성 항목 #{fid} 삭제 요청 무시")
            continue
        patch["delete"].append(fid)
    deleted = set(patch["delete"])
    existing = {f["content"] for f in facts if f["id"] not in deleted}

    seen_update_ids = set()
    for item in raw.get("update") or []:
        if not isinstance(item, dict):
            continue
        fid = item.get("id")
        if not _is_fact_id(fid) or fid not in by_id or fid in deleted or fid in seen_update_ids:
            continue
        content = sanitize_fact_content(item.get("content"), max_chars)
        if content is None or content in existing:
            continue
        seen_update_ids.add(fid)
        patch["update"].append({"id": fid, "content": content})
        existing.add(content)

    count = len(facts) - len(deleted)
    for item in raw.get("add") or []:
        if not isinstance(item, dict):
            continue
        content = sanitize_fact_content(item.get("content"), max_chars)
        if content is None or content in existing:
            continue
        if count >= max_count:
            print(f"⚠️ [기억] 상한 {max_count}건 도달 — 추가 무시: {content[:40]}")
            continue
        category = item.get("category")
        if category not in FACT_CATEGORIES:
            category = "other"
        patch["add"].append({"content": content, "category": category})
        existing.add(content)
        count += 1
    return patch


def _note_batch_failure(db, batch_key, watermark, reason) -> None:
    """배치 실패 회계 — 연속 실패가 상한에 이르면 워터마크를 전진해 그 배치를 건너뛴다.

    동시에 한 배치만 추적한다: 카운트를 올리기 전에 다른 키를 지운다(워터마크가 이미 전진했으니
    그 배치는 끝난 것). 상한 도달 시 키를 남기지 않는다.
    """
    n = _batch_failures.get(batch_key, 0) + 1
    _batch_failures.clear()
    limit = server_config.LLM.MEMORY_BATCH_MAX_FAILURES
    if n >= limit:
        print(f"⚠️ [기억] 배치(log {batch_key}~{watermark}) {n}회 연속 실패 — 건너뜀: {reason}")
        db.advance_fact_watermark(watermark)
    else:
        _batch_failures[batch_key] = n
        print(f"⚠️ [기억] {reason} ({n}/{limit}, 다음 턴 재시도)")


def run_pending_extraction(db, llm_call) -> bool:
    """워터마크 이후의 새 대화 쌍에서 사실 패치를 추출해 반영한다.

    채팅 응답 전송 후 백그라운드(memory_worker)에서 호출된다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_for_extraction/fetch_facts/
            apply_fact_patch/advance_fact_watermark 제공)
        llm_call: callable(messages) -> str(JSON) | None — None은 양보(취소)로, 상태를 바꾸지 않고
            실패로도 세지 않는다.
    Returns:
        bool: 패치가 반영되었는지
    """
    cfg = server_config.LLM
    if not cfg.MEMORY_ENABLE:
        return False
    if not _extract_lock.acquire(blocking=False):
        return False  # 이미 다른 추출이 진행 중 — 다음 기회에 처리
    try:
        state = db.fetch_memory_state()
        rows = db.fetch_logs_for_extraction(state["last_fact_log_id"], cfg.MEMORY_EXTRACT_MAX_PAIRS)
        if not rows:
            return False
        watermark = rows[-1]["id"]
        pairs = [r for r in rows if r["user"] != BACKGROUND_EVENT_USER]
        if not pairs:
            # 관찰·알림 발화만 있는 구간 — LLM 없이 워터마크만 전진해 같은 행을 다시 읽지 않는다
            db.advance_fact_watermark(watermark)
            return False

        facts = db.fetch_facts()
        messages = build_extract_messages(facts, pairs)
        batch_key = rows[0]["id"]
        try:
            raw = llm_call(messages)
            if raw is None:
                return False
            parsed = json.loads(raw)
        except Exception as e:
            _note_batch_failure(db, batch_key, watermark, f"추출 실패: {e}")
            return False

        patch = validate_patch(parsed, facts, cfg.MEMORY_FACTS_MAX_COUNT, cfg.MEMORY_FACT_MAX_CHARS)
        if not db.apply_fact_patch(patch, [p["id"] for p in pairs], watermark):
            # 적용 실패도 같은 회계를 탄다 — 아니면 워터마크가 멈춘 채 매 턴 같은 배치로 LLM을 부른다
            _note_batch_failure(db, batch_key, watermark, "패치 적용 실패")
            return False
        _batch_failures.pop(batch_key, None)
        print(f"🧠 [기억 갱신] +{len(patch['add'])} ~{len(patch['update'])} -{len(patch['delete'])} "
              f"(log id {watermark}까지)")
        return True
    finally:
        _extract_lock.release()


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
    - 텍스트 **끝**에서부터 빈 줄과 `TOOL_SUMMARY_PREFIX`(또는 `CANCELLED_MARKER_PREFIX`)로
      **줄이 시작하는** 줄만 걷어낸다.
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
                or line.startswith(CANCELLED_MARKER_PREFIX)):
            end -= 1
            continue
        break
    return "\n".join(lines[:end]).rstrip()


def _user_view(text):
    """프롬프트로 나가는 user 칸 — 관찰·알림 표식은 고정 문구로 바꾼다(정확 일치만)."""
    return BACKGROUND_EVENT_NOTE if text == BACKGROUND_EVENT_USER else (text or "")


def _pair_tokens(pair, tokenizer=None) -> int:
    # 프롬프트에 실제로 들어가는 형태(user 치환·assistant 도구 요약 줄 제거 후)로 센다 —
    # 예산 계산과 전송 내용이 어긋나지 않게.
    return (estimate_tokens(_user_view(pair.get("user")), tokenizer)
            + estimate_tokens(strip_tool_summary(pair.get("assistant") or ""), tokenizer))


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


def pairs_to_messages(pairs):
    """로그 쌍 목록을 role이 분리된 메시지 배열로 변환한다.

    user가 BACKGROUND_EVENT_USER면 BACKGROUND_EVENT_NOTE로 바꾸고, assistant에서는 도구 요약 줄을
    걷어낸다(strip_tool_summary 참고). DB 원문은 그대로 두고 **프롬프트로 나가는 뷰만** 거른다.
    요약 줄이 내용의 전부였던 턴도 빈 content로 메시지를 남겨 user/assistant 교대를 깨지 않는다.
    """
    messages = []
    for p in pairs:
        messages.append({"role": "user", "content": _user_view(p["user"])})
        messages.append({"role": "assistant", "content": strip_tool_summary(p["assistant"])})
    return messages


def build_summary_messages(old_summary, pairs):
    """기존 요약과 밀려난 대화 쌍으로 요약 갱신 요청 메시지를 만든다.

    여기서도 도구 요약 줄을 걷어낸다 — 이 텍스트는 모델에게 그대로 읽히고,
    요약문은 이후 모든 채팅 프롬프트에 실려 다시 돌아온다. 거르지 않으면
    같은 형식이 장기기억을 통해 영구히 살아남는다.
    """
    lines = []
    for p in pairs:
        lines.append(f"user: {_user_view(p['user'])}")
        lines.append(f"assistant: {strip_tool_summary(p['assistant'])}")
    user_content = (
        f"[기존 요약]\n{(old_summary or '').strip() or '(없음)'}\n\n"
        f"[새로 밀려난 대화]\n" + "\n".join(lines)
    )
    return [
        {"role": "system", "content": SUMMARY_SYSTEM_PROMPT},
        {"role": "user", "content": user_content},
    ]


def validate_summary(text, max_tokens, tokenizer=None) -> bool:
    """요약 결과가 반영할 만한지 검증한다. 탈락 시 기존 요약을 유지해야 한다."""
    if not text or not text.strip():
        return False
    if estimate_tokens(text, tokenizer) > max_tokens * 1.2:  # 약간의 여유 허용
        return False
    # 개조식 불릿 강제: 모든 비어있지 않은 줄이 '- '로 시작해야 한다 (페르소나 산문 누출 차단)
    lines = [l for l in text.strip().splitlines() if l.strip()]
    if not all(l.strip().startswith("- ") for l in lines):
        return False
    if _DIALOG_REMNANT_PATTERN.search(text):
        return False
    return True


def fetch_chat_context(db, tokenizer, context_tokens):
    """채팅에 넣을 (히스토리 메시지, 요약문)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다.
    장기기억이 꺼져 있으면 요약문은 빈 문자열이다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_after/update_memory_window_start 제공)
        tokenizer: transformers 토크나이저 또는 None
        context_tokens: 모델 컨텍스트 길이
    """
    state = db.fetch_memory_state()
    pairs = db.fetch_logs_after(state["window_start_log_id"])
    budget = int(context_tokens * server_config.LLM.HISTORY_BUDGET_RATIO)

    kept, new_start = trim_window(pairs, budget, tokenizer)
    if new_start is not None:
        db.update_memory_window_start(new_start)
        print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    summary = (state.get("summary") or "").strip()
    if not server_config.LLM.MEMORY_ENABLE:
        summary = ""
    return pairs_to_messages(kept), summary


def run_pending_summary(db, tokenizer, llm_call):
    """윈도우에서 밀려났지만 아직 요약에 반영 안 된 로그를 요약해 상태를 갱신한다.

    채팅 응답 전송 후 백그라운드 스레드에서 호출된다. 실패해도 기존 요약과
    last_summary_log_id가 유지되어 다음 트리밍 때 자동 재시도된다.

    Args:
        llm_call: callable(messages, max_tokens) -> str
    Returns:
        bool: 요약이 갱신되었는지
    """
    if not server_config.LLM.MEMORY_ENABLE:
        return False

    if not _summary_lock.acquire(blocking=False):
        return False  # 이미 다른 요약이 진행 중 — 다음 기회에 처리
    try:
        state = db.fetch_memory_state()
        start = state["last_summary_log_id"]
        end = state["window_start_log_id"]
        if end <= start:
            return False

        pairs = db.fetch_logs_between(start, end)
        if not pairs:
            # 해당 구간에 요약할 로그가 없으면 경계만 맞춰 재시도 루프를 막는다.
            db.update_memory_summary(state.get("summary") or "", end)
            return False

        # 백로그가 커도 한 번에 청크만큼만 처리한다. 성공 시 경계가
        # pairs[-1]["id"]로 전진하므로 다음 호출에서 자연히 이어서 따라잡는다.
        pairs = pairs[:SUMMARY_MAX_PAIRS]

        messages = build_summary_messages(state.get("summary") or "", pairs)
        max_tokens = server_config.LLM.SUMMARY_MAX_TOKENS
        try:
            result = llm_call(messages, max_tokens)
        except Exception as e:
            print(f"⚠️ 요약 생성 실패(다음 기회에 재시도): {e}")
            return False

        if not validate_summary(result, max_tokens, tokenizer):
            print("⚠️ 요약 검증 탈락(기존 요약 유지, 다음 기회에 재시도)")
            return False

        db.update_memory_summary(result.strip(), pairs[-1]["id"])
        print(f"🧠 [장기기억 갱신] log id {pairs[-1]['id']}까지 요약 반영 완료")
        return True
    finally:
        _summary_lock.release()
