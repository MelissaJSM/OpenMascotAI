# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/fact_tools.py
# 자비스 기억 도구의 본체(보고서 F19) — remember_fact("이거 기억해 줘")·forget_fact("그거 잊어 줘").
# 서버 실행 도구라 Core/jarvis/turn._execute_server_tool이 워커 스레드에서 부른다(클라 왕복 없음).
# 저장 규칙: 모델이 쓴 사실은 extracted 출처(출처 로그 없음)로 넣는다 — 추출기가 다음 턴에 고치거나 합칠 수 있고, 관리 패널의
# "추출된 기억 초기화"에도 함께 지워진다. 정제·중복·상한은 추출기와 같은 규칙(extract.sanitize_fact_content·validate_patch).
# 추출 워터마크는 옮기지 않는다 — apply_fact_patch에 지금 값을 그대로 CAS로 넘기고, 그사이 추출기가 옮겼으면 새 값으로 다시
# 시도한다(옛 값으로 되돌리면 같은 로그를 다시 추출해 사실이 겹친다).
# 지우기 규칙: 찾을 말이 한 사실에만 뚜렷이 맞을 때만 지운다(문장 완전 일치가 하나면 그것). 후보가 여럿이거나 낱말 일부만 맞으면
# 지우지 않고 후보를 돌려줘 모델이 사용자에게 되묻게 한다(실수 삭제 방지). 사용자가 직접 적은 기억(origin=user)은 지우지 않고
# 관리 패널로 안내한다. 장기기억이 꺼져 있으면 기억을 대화에 쓰지 않으므로 결과에 저장된 문장을 싣지 않는다 — 뚜렷한 하나만
# 문장 없이 지우고, 나머지는 문장 없이 관리 패널로 안내한다(S9 검토).
# 결과는 {ok, output[, error]} — error는 짧은 코드(로그 요약 줄에 남는다), output은 모델이 읽는 사람 말(LLM 전용 한국어).
# EN: Server-side bodies of the Jarvis memory tools. remember_fact stores the model-written fact as an "extracted" fact
#     without source logs (so the extractor can later fix it) using the extractor's sanitize/dedup/cap rules and a
#     watermark-preserving CAS write (re-checked on every retry); forget_fact deletes only an unambiguous extracted match,
#     returns candidates to ask about otherwise, never deletes user-written facts, and never echoes stored sentences while
#     long-term memory is off. Returns {ok, output[, error]}; never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re

import Core.memory.extract as extract
import Core.runtime.server_config as server_config

logger = logging.getLogger("server.memory")

# 워터마크 CAS 재시도 상한 — 추출기가 한 번 옮기는 사이에 끼면 두 번째에 맞는다. 계속 어긋나면 실패로 돌린다.
_CAS_RETRIES = 3
# 되묻기 후보로 보여 줄 사실 수 상한 — 나머지는 "외 N건"으로 줄인다(도구 결과가 프롬프트를 삼키지 않게).
_MAX_CANDIDATES = 5
# 비교에서 걷어낼 글자(공백·문장부호·밑줄) — 한글·영숫자만 남겨 띄어쓰기·마침표 차이를 무시한다.
_NON_WORD = re.compile(r"[\s\W_]+")


def _fail(error: str, output: str) -> dict:
    """실패 결과 — error는 짧은 코드, output은 모델에게 보여 줄 사람 말."""
    return {"ok": False, "error": error, "output": output}


def _squash(text) -> str:
    """비교용 글 — 공백·문장부호를 걷고 대소문자를 접는다."""
    return _NON_WORD.sub("", str(text or "")).casefold()


def _words(query: str) -> list:
    """찾을 말의 낱말(두 글자 이상) — 한 글자 낱말("내"·"그")은 거의 모든 사실에 걸려 뺀다."""
    return [w.casefold() for w in _NON_WORD.split(query) if len(w) >= 2]


def _word_in(word: str, text: str) -> bool:
    """낱말이 글에 있는가 — 세 글자 이상이면 끝 한 글자(조사·어미)를 뗀 꼴도 본다("생일은" → "생일")."""
    return word in text or (len(word) >= 3 and word[:-1] in text)


def _match(facts: list, query: str) -> tuple:
    """찾을 말에 맞는 사실 → (후보 목록, 뚜렷한가).

    찾을 말과 문장이 완전히 같은(공백·문장부호 무시) 사실이 하나면 그것만 — 되물은 뒤 모델이 후보 문장을 그대로 넘기면 그 문장을
    품은 다른 사실이 있어도 그 하나다. 아니면 찾을 말 전체가 들어 있는 사실들이 후보이고 뚜렷하다. 그것도 없으면 낱말별로 세어
    가장 많이 맞은 사실들이 후보다 — 모든 낱말이 맞았을 때만 뚜렷하다(일부만 맞은 하나는 지우지 않고 확인을 받는다)."""
    whole = _squash(query)
    if whole:
        exact = [f for f in facts if _squash(f.get("content")) == whole]
        if len(exact) == 1:
            return exact, True
        hits = [f for f in facts if whole in _squash(f.get("content"))]
        if hits:
            return hits, True
    words = _words(query)
    if not words:
        return [], False
    scored = [(sum(_word_in(w, _squash(f.get("content"))) for w in words), f) for f in facts]
    best = max((score for score, _ in scored), default=0)
    if best == 0:
        return [], False
    return [f for score, f in scored if score == best], best == len(words)


def _candidates_text(cands: list) -> str:
    """되묻기 안내 — 후보 문장을 줄마다(상한 _MAX_CANDIDATES, 직접 적은 기억은 표시)."""
    lines = ["맞는 기억이 하나로 정해지지 않았어요. 사용자에게 어느 것인지 물어본 뒤, "  # loc-ignore
             "고른 문장을 그대로 forget_fact에 다시 넘기세요:"]  # loc-ignore
    for f in cands[:_MAX_CANDIDATES]:
        mark = " (직접 적은 기억)" if f.get("origin") == "user" else ""  # loc-ignore
        lines.append(f"- {f.get('content')}{mark}")
    if len(cands) > _MAX_CANDIDATES:
        lines.append(f"(외 {len(cands) - _MAX_CANDIDATES}건)")  # loc-ignore
    return "\n".join(lines)


def _apply(db, patch: dict) -> bool:
    """패치를 추출 워터마크를 옮기지 않고 반영한다 — 지금 값을 CAS로 넘기고, 그사이 추출기가 옮겼으면 새 값으로 다시 한다.
    CAS가 아닌 실패(DB 오류 — 다시 읽은 값이 그대로)면 곧바로 False."""
    for _ in range(_CAS_RETRIES):
        mark = db.fetch_memory_state()["last_fact_log_id"]
        if db.apply_fact_patch(patch, [], mark, expected_watermark=mark):
            return True
        if db.fetch_memory_state()["last_fact_log_id"] == mark:
            return False
    return False


def _remember_plan(db, cleaned: str, category) -> dict:
    """지금 DB 기준으로 이번 저장을 정한다 → {"done": 결과} 또는 {"patch": 넣을 패치}. CAS를 다시 시도할 때마다 새로 부른다 —
    그사이 추출기가 같은 사실을 넣었거나 상한이 찼으면 그 결과로 끝난다."""
    cfg = server_config.LLM
    facts = db.fetch_facts()
    note = db.fetch_user_note()
    known = {f["content"] for f in facts}
    known |= {line for line in (extract.sanitize_fact_content(x, cfg.MEMORY_FACT_MAX_CHARS)
                                for x in note.splitlines()) if line}
    already = {"done": {"ok": True, "output": f"이미 기억하고 있어요: {cleaned}"}}  # loc-ignore
    if cleaned in known:
        return already
    if len(facts) >= cfg.MEMORY_FACTS_MAX_COUNT:
        return {"done": _fail("memory_full", f"기억이 상한({cfg.MEMORY_FACTS_MAX_COUNT}건)에 차서 저장하지 못했어요. "  # loc-ignore
                                             "관리 패널 기억 탭에서 정리해 주세요.")}  # loc-ignore
    patch = extract.validate_patch({"add": [{"content": cleaned, "category": category}]},
                                   facts, cfg.MEMORY_FACTS_MAX_COUNT, cfg.MEMORY_FACT_MAX_CHARS, user_note=note)
    return {"patch": patch} if patch["add"] else already


def remember(args: dict) -> dict:
    """remember_fact 본체 — 사실 한 줄을 extracted 출처로 저장한다. 장기 기억이 꺼져 있으면 저장하지 않는다.
    같은 사실(또는 사용자 메모의 같은 줄)이 이미 있으면 새로 넣지 않고 성공으로 알린다. 워터마크 CAS가 어긋나 다시 시도할
    때마다 중복·상한을 새로 본다(_remember_plan)."""
    cfg = server_config.LLM
    if not cfg.MEMORY_ENABLE:
        return _fail("memory_disabled", "장기 기억이 꺼져 있어 저장하지 않았어요. 관리 패널에서 켜면 기억할 수 있어요.")  # loc-ignore
    args = args if isinstance(args, dict) else {}
    cleaned = extract.sanitize_fact_content(args.get("content"), cfg.MEMORY_FACT_MAX_CHARS)
    if cleaned is None:
        return _fail("bad_content", "기억으로 저장할 수 없는 내용이에요. 사실 한 문장으로 다시 적어 주세요.")  # loc-ignore
    from Core.db.sql import DatabaseManager
    try:
        db = DatabaseManager()
        for _ in range(_CAS_RETRIES):
            plan = _remember_plan(db, cleaned, args.get("category"))
            if "done" in plan:
                return plan["done"]
            mark = db.fetch_memory_state()["last_fact_log_id"]
            if db.apply_fact_patch(plan["patch"], [], mark, expected_watermark=mark):
                added = plan["patch"]["add"][0]
                logger.info(f"🧠 [기억 도구] 저장 1건 ({added['category']})")
                return {"ok": True, "output": f"기억했어요: {added['content']}"}  # loc-ignore
            if db.fetch_memory_state()["last_fact_log_id"] == mark:
                break                   # CAS가 아니라 DB 쓰기 자체가 실패했다 — 다시 해도 같다
        return _fail("memory_failed", "기억을 저장하지 못했어요.")  # loc-ignore
    except Exception as e:
        logger.warning(f"⚠️ [기억 도구] 저장 실패: {type(e).__name__}: {e}")
        return _fail("memory_failed", "기억을 저장하지 못했어요.")  # loc-ignore


# 장기기억이 꺼져 있을 때의 안내 — 기억은 대화에 쓰지 않으므로 저장된 문장을 모델에게 돌려주지 않는다(S9 검토).
_PRIVATE_FORGET_HINT = ("장기 기억이 꺼져 있어 기억 내용을 보여 줄 수 없어요. "  # loc-ignore
                        "관리 패널 기억 탭에서 확인하고 지워 주세요.")  # loc-ignore


def forget(args: dict) -> dict:
    """forget_fact 본체 — 찾을 말이 한 추출 사실에만 뚜렷이 맞으면 지운다. 후보가 여럿·일부만 맞음·직접 적은 기억이면
    지우지 않고 그 사정을 사람 말로 돌려준다. 장기 기억이 꺼져 있어도 뚜렷한 하나는 지우되(남은 기억을 지우는 것은 사용자
    보호 쪽) 결과에 저장된 문장을 싣지 않는다 — 나머지 경우는 문장 없이 관리 패널로 안내한다."""
    args = args if isinstance(args, dict) else {}
    query = args.get("query")
    if not isinstance(query, str) or not query.strip():
        return _fail("bad_query", "무엇을 잊을지 찾을 말이 비어 있어요.")  # loc-ignore
    query = query.strip()
    private = not server_config.LLM.MEMORY_ENABLE
    from Core.db.sql import DatabaseManager
    try:
        db = DatabaseManager()
        cands, clear = _match(db.fetch_facts(), query)
        if not cands:
            return _fail("not_found", _PRIVATE_FORGET_HINT if private else f"'{query}'에 맞는 기억이 없어요.")  # loc-ignore
        if len(cands) > 1 or not clear:
            return _fail("ambiguous", _PRIVATE_FORGET_HINT if private else _candidates_text(cands))
        fact = cands[0]
        user_written = _fail("user_written", _PRIVATE_FORGET_HINT if private else
                             f"'{fact['content']}'은(는) 사용자가 직접 적은 기억이라 지우지 않았어요. "  # loc-ignore
                             "직접 적은 기억은 관리 패널 기억 탭에서 지울 수 있어요.")  # loc-ignore
        if fact.get("origin") == "user":
            return user_written
        if not _apply(db, {"add": [], "update": [], "delete": [fact["id"]]}):
            return _fail("memory_failed", "기억을 지우지 못했어요.")  # loc-ignore
        if any(f["id"] == fact["id"] for f in db.fetch_facts()):
            return user_written         # 그사이 관리 패널에서 직접 고쳐(user로 바뀌어) 지우기가 비켜 갔다
        logger.info(f"🧠 [기억 도구] 삭제 1건 (#{fact['id']})")
        if private:
            return {"ok": True, "output": "기억에서 지웠어요."}  # loc-ignore
        return {"ok": True, "output": f"기억에서 지웠어요: {fact['content']}"}  # loc-ignore
    except Exception as e:
        logger.warning(f"⚠️ [기억 도구] 삭제 실패: {type(e).__name__}: {e}")
        return _fail("memory_failed", "기억을 지우지 못했어요.")  # loc-ignore
