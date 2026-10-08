# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/extract.py
# 항목별 사실 기억 추출(쓰기) — 대화에서 사실 패치(add/update/delete)를 LLM에 요청하고 검증해 반영한다.
# 상수·읽기 쪽 조회·블록 조립은 facts.py. 여기 함수들은 워커(memory/worker.py)에서 호출된다.
# sanitize_fact_content는 관리 API(memory/service.py)도 같은 규칙으로 쓴다. DB·LLM 호출은 인자로 주입된다.
# 배치는 세션이 바뀌는 지점에서 자르고, 근거 로그가 그사이 지워진(세션 삭제) 패치는 버린다(스펙 2026-10-08 chat-sessions §4-4).
# EN: Write side of fact memory — builds the extraction prompt from new chat pairs, validates the
#     model's JSON patch (unknown ids, duplicates, user-written items, count cap) and applies it with
#     a watermark CAS. Batches stop where the conversation session changes, and a patch whose source logs were
#     deleted meanwhile (session delete) is dropped. Called from memory/worker.py; sanitize_fact_content is shared
#     with service.py.
# ──────────────────────────────────────────────────────────────────────────────

import json
import re
import threading
from datetime import datetime

import Core.runtime.server_config as server_config
import Core.memory.facts as memory

# 추출된 사실에 남은 대화체 잔재 감지 (줄 시작의 user:/assistant:, 불릿으로 감싼 경우 포함)
_DIALOG_REMNANT_PATTERN = re.compile(r"^\s*(?:-\s*)?(user|assistant)\s*:", re.IGNORECASE | re.MULTILINE)

# 추출은 프로세스 내에서 동시에 하나만 실행한다 (중복 실행 시 lost-update 방지)
_extract_lock = threading.Lock()

# 관찰·알림 발화만인 배치를 연속으로 건너뛸 때의 반복 상한(배치 10개 기준 관찰 발화 2,000건).
# 배치마다 DB 연결을 열고 닫으므로 무한정 돌지 않게 막는다 — 상한에 닿으면 다음 호출에서 이어간다.
MEMORY_SKIP_BATCH_LIMIT = 200

# 배치 시작 log id → 연속 실패 횟수. 동시에 한 배치만 추적한다(새 키로 시작할 때 다른 키는 지운다).
# 프로세스 메모리 — 재시작이면 0부터(무해).
_batch_failures = {}

# llama-server json_schema 파라미터로 전달 — 출력이 문법 수준에서 강제된다(관찰 모드와 같은 경로).
EXTRACT_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "add": {"type": "array", "items": {
            "type": "object",
            "properties": {"content": {"type": "string"},
                           "category": {"type": "string", "enum": list(memory.FACT_CATEGORIES)}},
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

# 추출 LLM의 system 프롬프트 — 규칙 번호는 validate_patch·build_extract_messages의 주석이 참조한다.
# 규칙 4의 [직접 작성] 표식은 facts.USER_WRITTEN_MARK, "assistant(먼저 건넨 말):"은 facts.LEAD_IN_LABEL과 같아야 한다.
EXTRACT_SYSTEM_PROMPT = (
    "[시스템: 대화 기억 추출 엔진]\n"
    "당신은 캐릭터 자아를 버리고 대화에서 오래 기억할 사실만 골라내는 엔진입니다.\n\n"
    "[규칙]\n"
    "1. 사용자의 인적 사항(profile), 취향(preference), 관계·가족·친구·반려동물(relationship), "
    "약속·일정(plan), 중요한 사건(event)만 기억합니다. 인사·잡담·일회성 감상·캐릭터의 말은 기억하지 않습니다. "
    "\"assistant:\" 줄은 캐릭터의 말입니다. \"assistant(먼저 건넨 말):\" 줄은 캐릭터가 화면이나 알림을 보고 먼저 건넨 "
    "말입니다. 바로 다음 user 대답의 뜻을 이해하는 데만 쓰고, 그 줄에서 사실을 뽑지 않습니다. 사용자가 "
    "무엇을 보고 있었는지는 기억하지 않습니다.\n"
    "2. 각 사실은 3인칭 한 문장(120자 이하)으로 씁니다. \"사용자는 …\" 형태.\n"
    "3. 시점이 중요한 사실(약속·일정·사건)은 그 대화의 날짜를 기준으로 절대 날짜(YYYY-MM-DD)를 내용에 "
    "포함합니다. \"내일\"·\"다음주\" 같은 상대 표현은 절대 날짜로 바꿉니다.\n"
    "4. [현재 기억 목록]과 겹치면 add하지 말고, 바뀐 내용이면 그 id로 update합니다. 더는 사실이 아니게 된 "
    "항목은 delete합니다. 단, 표시가 [직접 작성]인 항목은 update·delete 모두 하지 마십시오. "
    "[사용자가 직접 남긴 기억]에 이미 있는 내용은 add하지 않습니다.\n"
    "5. 기억 목록이 상한에 가까우면 비슷한 항목을 update로 합치고 사소한 항목을 delete하십시오.\n"
    "6. 새로 기억할 것이 없으면 세 배열을 모두 비워 둡니다.\n"
    "7. JSON 외에는 어떠한 텍스트도 출력하지 마십시오.\n"
)

# 연속 공백(줄바꿈 포함)을 한 칸으로 접는 데 쓴다 — 사실 한 줄은 항상 단일 행이어야 한다.
_WS_RUN = re.compile(r"\s+")


def build_extract_messages(facts, pairs, user_note=""):
    """현재 기억 목록(id 포함) + 새 대화(날짜·요일 구분선)로 추출 요청 메시지를 만든다.

    user_note(사용자 메모)가 있으면 기억 목록 앞에 읽기 전용 절로 넣는다 — 모델이 같은 내용을 add하거나
    고치려 들지 않게. 메모 자체는 패치 대상이 아니다(id가 없다).
    user 칸은 원문 그대로 쓴다 — 관찰·알림 행(BACKGROUND_EVENT_USER)은 run_pending_extraction이
    미리 걸러내므로 여기까지 오지 않는다. 다만 쌍에 lead_in이 있으면 user 줄 앞에 LEAD_IN_LABEL 줄로
    싣는다(_attach_lead_ins, 스펙 2026-09-11 observe-memory §3-4). assistant는 도구 요약 줄을 걷어낸다(strip_tool_summary).
    """
    if facts:
        lines = []
        for f in facts:
            mark = f" {memory.USER_WRITTEN_MARK}" if f.get("origin") == "user" else ""
            lines.append(f"#{f['id']} ({memory._category_label(f.get('category'))}){mark} {f['content']}")
        fact_text = "\n".join(lines)
    else:
        fact_text = "(없음)"

    dialog, last_label = [], None
    for p in pairs:
        label = memory._date_label((p.get("userTime") or "")[:10])
        if label != last_label:
            dialog.append(f"--- {label} ---")
            last_label = label
        lead_in = p.get("lead_in")
        if lead_in:
            dialog.append(f"{memory.LEAD_IN_LABEL} {lead_in}")
        dialog.append(f"user: {p['user']}")
        dialog.append(f"assistant: {memory.strip_tool_summary(p['assistant'])}")

    max_count = server_config.LLM.MEMORY_FACTS_MAX_COUNT
    note = (user_note or "").strip()
    note_text = f"[사용자가 직접 남긴 기억 — 편집 불가, 같은 내용을 add하지 마십시오]\n{note}\n\n" if note else ""
    user_content = (
        f"{note_text}"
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
    s = _WS_RUN.sub(" ", text.replace(memory.USER_WRITTEN_MARK, " ")).strip()
    if not s or _DIALOG_REMNANT_PATTERN.search(s):
        return None
    if s.startswith(memory.TOOL_SUMMARY_PREFIX) or s.startswith(memory.CANCELLED_MARKER_PREFIX):
        return None
    return s[:max_chars].rstrip()


def validate_patch(raw, facts, max_count, max_chars, user_note="") -> dict:
    """모델 패치를 정제한다 — 없는 id·직접 작성 삭제/갱신·중복·빈 내용·상한 초과를 걸러낸 add/update/delete.

    user_note(사용자 메모)가 있으면 줄 단위로 정제한 내용도 "이미 있는 사실"로 쳐서 **완전 일치** add를
    무시한다(근사 일치는 범위 밖 — 프롬프트 규칙 4가 맡는다). delete 검사에는 관여하지 않는다(update가 메모와 같은 내용이 되는 것도 기존 중복 검사로 무시된다).

    delete를 먼저 확정한 뒤 "남는 사실"의 내용으로 중복을 검사한다 — 모델이 "delete #3 + 같은 내용 add"로
    항목을 교체하는 패턴이 중복으로 버려져 사실이 사라지지 않게. update는 같은 id의 첫 채택 항목만 받고,
    다른 사실과 같은 내용으로의 갱신(자기 내용 그대로 포함)은 무시한다.
    """
    patch = {"add": [], "update": [], "delete": []}
    if not isinstance(raw, dict):
        return patch
    by_id = {f["id"]: f for f in facts}

    for fid in raw.get("delete") or []:
        if not memory._is_fact_id(fid) or fid not in by_id:
            continue
        if by_id[fid].get("origin") == "user":
            print(f"⚠️ [기억] 직접 작성 항목 #{fid} 삭제 요청 무시")
            continue
        patch["delete"].append(fid)
    deleted = set(patch["delete"])
    existing = {f["content"] for f in facts if f["id"] not in deleted}
    for line in (user_note or "").splitlines():
        note_line = sanitize_fact_content(line, max_chars)
        if note_line is not None:
            existing.add(note_line)

    seen_update_ids = set()
    for item in raw.get("update") or []:
        if not isinstance(item, dict):
            continue
        fid = item.get("id")
        if not memory._is_fact_id(fid) or fid not in by_id or fid in deleted or fid in seen_update_ids:
            continue
        if by_id[fid].get("origin") == "user":
            print(f"⚠️ [기억] 직접 작성 항목 #{fid} 갱신 요청 무시")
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
        if category not in memory.FACT_CATEGORIES:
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


def _parse_log_time(value):
    """로그 시각("YYYY-MM-DD HH:MM:SS") → datetime. 파싱 실패(빈 값 포함)는 None."""
    try:
        return datetime.strptime((value or "")[:19], "%Y-%m-%d %H:%M:%S")
    except (TypeError, ValueError):
        return None


def _same_session_prefix(rows):
    """배치를 첫 행의 세션이 바뀌는 지점에서 자른다(스펙 2026-10-08 chat-sessions §4-4) — 한 배치의 쌍은 한 대화여야 LLM이
    흐름을 한 흐름으로 읽는다. 나머지 세션의 행은 다음 배치가 이어서 본다."""
    if not rows:
        return rows
    first = rows[0].get("sessionId")
    for i, row in enumerate(rows):
        if row.get("sessionId") != first:
            return rows[:i]
    return rows


def _attach_lead_ins(db, rows) -> None:
    """사용자 쌍 바로 앞 행이 관찰·알림 발화이고 LEAD_IN_MAX_GAP_SEC 이내면 그 발화를 쌍의 lead_in으로 붙인다.

    배치 첫 행이 사용자 쌍이면 직전 행을 DB에서 따로 찾는다(워터마크 이전이어도 된다 — 관찰 행만 쌓인 배치를
    건너뛴 직후나, 직전 추출이 그 관찰 행까지 워터마크를 옮긴 경우). 같은 세션 안에서만 찾는다 — 다른 대화의 발화는 그 대답의
    맥락이 아니다(스펙 2026-10-08 chat-sessions §4-4). lead_in 행은 사실의 출처가 아니다 —
    호출자는 여전히 사용자 쌍 id만 출처로 넘긴다(스펙 2026-09-11 observe-memory §3-4).
    """
    prev = None
    for i, row in enumerate(rows):
        if row["user"] == memory.BACKGROUND_EVENT_USER:
            prev = row
            continue
        if i == 0:
            prev = db.fetch_log_before(row["id"], row.get("sessionId"))
        if prev is not None and prev.get("user") == memory.BACKGROUND_EVENT_USER:
            text = memory.strip_tool_summary(prev.get("assistant") or "").strip()
            t_bg, t_user = _parse_log_time(prev.get("userTime")), _parse_log_time(row.get("userTime"))
            if text and t_bg and t_user and 0 <= (t_user - t_bg).total_seconds() <= memory.LEAD_IN_MAX_GAP_SEC:
                row["lead_in"] = text
        prev = row


def run_pending_extraction(db, llm_call, min_pairs: int = 1, meta=None) -> bool:
    """워터마크 이후의 새 대화 쌍에서 사실 패치를 추출해 반영한다.

    채팅 응답 전송 후 백그라운드(memory_worker)에서 호출된다. 관찰·알림 발화(BackgroundEvent)만으로
    이루어진 배치는 LLM 없이 워터마크만 전진하며 연속으로 건너뛰어, 한 번의 호출로 실제 대화가 있는
    배치까지 도달한다(호출당 LLM 호출은 최대 1회). 배치는 첫 행의 세션이 바뀌는 지점에서 자른다(_same_session_prefix,
    스펙 2026-10-08 chat-sessions §4-4) — 다른 세션의 쌍은 다음 배치가 이어서 본다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_for_extraction/fetch_log_before/fetch_facts/
            fetch_user_note/apply_fact_patch/advance_fact_watermark/logs_exist 제공)
        llm_call: callable(messages) -> str(JSON) | None — None은 양보(취소)로, 상태를 바꾸지 않고
            실패로도 세지 않는다.
        min_pairs: 이 배치의 사용자 쌍이 이만큼 모였을 때만 LLM을 부른다(API 모드 묶음 추출, 보고서 P4 —
            워커가 정한다, 기본 1 = 턴마다). 배치 창(MEMORY_EXTRACT_MAX_PAIRS)이 꽉 찼거나 세션이 바뀌어 잘렸으면
            모자라도 부른다 — 창 밖·다른 세션의 쌍은 이 배치에 들어올 수 없어 기다려도 늘지 않는다.
        meta: dict를 주면 쌍이 모자라 미뤘을 때 meta["deferred"] = True를 남긴다(워커가 다시 예약할 근거).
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
        after_id = state["last_fact_log_id"]
        pairs = []
        batch_closed = False
        for _ in range(MEMORY_SKIP_BATCH_LIMIT):
            raw_rows = db.fetch_logs_for_extraction(after_id, cfg.MEMORY_EXTRACT_MAX_PAIRS)
            if not raw_rows:
                return False
            rows = _same_session_prefix(raw_rows)
            # 창이 꽉 찼거나 세션이 바뀌어 잘렸으면 이 배치는 더 커질 수 없다 — 묶음 추출(min_pairs)도 기다리지 않는다
            batch_closed = len(raw_rows) >= cfg.MEMORY_EXTRACT_MAX_PAIRS or len(rows) < len(raw_rows)
            watermark = rows[-1]["id"]
            pairs = [r for r in rows if r["user"] != memory.BACKGROUND_EVENT_USER]
            if pairs:
                break
            # 관찰·알림 발화만 있는 구간 — LLM 없이 워터마크만 전진하고 다음 구간을 이어서 본다
            if not db.advance_fact_watermark(watermark):
                return False
            after_id = watermark
        if not pairs:
            # 상한 도달(연결 open/close 반복 방어) — 워터마크는 전진해 두었으니 다음 호출에서 이어간다
            print(f"⚠️ [기억 갱신] 관찰 발화만인 배치를 {MEMORY_SKIP_BATCH_LIMIT}회 건너뛰어 중단 "
                  f"(log id {after_id}까지 전진)")
            return False
        if len(pairs) < min_pairs and not batch_closed:
            # 묶음 추출(보고서 P4) — 쌍이 더 모이거나 조용한 시간이 지날 때까지 미룬다. 상태는 건드리지 않는다.
            if meta is not None:
                meta["deferred"] = True
            return False

        _attach_lead_ins(db, rows)          # rows의 dict에 붙으므로 pairs 원소에도 반영된다
        facts = db.fetch_facts()
        user_note = db.fetch_user_note()
        messages = build_extract_messages(facts, pairs, user_note=user_note)
        batch_key = rows[0]["id"]
        try:
            raw = llm_call(messages)
            if raw is None:
                return False
            parsed = json.loads(raw)
        except Exception as e:
            _note_batch_failure(db, batch_key, watermark, f"추출 실패: {e}")
            return False

        patch = validate_patch(parsed, facts, cfg.MEMORY_FACTS_MAX_COUNT, cfg.MEMORY_FACT_MAX_CHARS,
                               user_note=user_note)
        # after_id = 이 배치를 가져올 때의 워터마크(건너뛰기 루프가 전진시킨 최종값). LLM 호출 동안 그대로일 때만
        # 적용한다(CAS) — 그 사이 로그 전체 삭제가 0으로 되돌렸으면 패치는 지워진 로그 기반이다. 그 사이 세션 삭제로 근거
        # 로그만 사라졌으면(워터마크는 그대로) apply_fact_patch의 출처 가드가 막는다(§4-4).
        if not db.apply_fact_patch(patch, [p["id"] for p in pairs], watermark, expected_watermark=after_id):
            if (db.fetch_memory_state()["last_fact_log_id"] != after_id
                    or not db.logs_exist([p["id"] for p in pairs])):
                # CAS 미스(로그 전체 삭제 등)거나 근거 로그가 지워졌다(세션 삭제) — 모델 결함이 아니므로 실패로 세지 않는다
                print(f"⚠️ [기억] 워터마크가 바뀌었거나 근거 로그가 지워짐 — 이번 패치 폐기 (기준 log id {after_id})")
                return False
            # 적용 실패도 같은 회계를 탄다 — 아니면 워터마크가 멈춘 채 매 턴 같은 배치로 LLM을 부른다
            _note_batch_failure(db, batch_key, watermark, "패치 적용 실패")
            return False
        _batch_failures.pop(batch_key, None)
        print(f"🧠 [기억 갱신] +{len(patch['add'])} ~{len(patch['update'])} -{len(patch['delete'])} "
              f"(log id {watermark}까지)")
        return True
    finally:
        _extract_lock.release()
