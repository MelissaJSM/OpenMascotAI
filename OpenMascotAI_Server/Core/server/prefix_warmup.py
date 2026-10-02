# ──────────────────────────────────────────────────────────────────────────────
# Core/server/prefix_warmup.py
# 기동 프리픽스 워밍업(보고서 P2) — 서버가 준비된 뒤 백그라운드에서 실제 첫 채팅 턴과 같은 프롬프트 앞부분(system·기억 블록·
# 도구 정의·히스토리, 빈 사용자 메시지)을 max_tokens 1로 llama-server 슬롯 0에 한 번 평가해 둔다. 예전 워밍업은 "ping" 한
# 단어라 기동 뒤 첫 턴이 프롬프트 전체를 다시 평가했다(2026-10-01 실측: 자비스 8,583토큰 10.3초, 일반 채팅 1,288토큰 2.0초).
# 마지막 자비스 설정(도구 목록을 만드는 입력 — 카테고리 토글·루틴·별칭·LoRA, 비밀값 없음)은 DB 폴더의 warm_cache.json에
# 남겨 두었다가 다음 기동 때 자비스 프리픽스도 데운다. 마지막으로 쓴 모드를 나중에 데워 슬롯 0에 남기고, 다른 모드는
# llama-server의 호스트 메모리 프롬프트 캐시가 되살린다. 사용자 대화가 대기·진행 중이면(turn_activity) 곧바로 그만둔다 —
# 평가 도중이면 스트림 취소로 llama-server가 1~2초 안에 멈춘다(보고서 A.4).
# DB는 읽기만 한다(fetch_chat_context persist=False — 경계 이동은 첫 실제 턴 몫). 도구 구성·LoRA·뷰 시작점은 실제 턴과 같은
# 함수(jarvis/turn.tool_turn_settings·memory.fetch_chat_context·context_guard)로 만들어 프리픽스가 바이트 단위로 같게 한다.
# 하루 첫 인사·외부 트리거(슬롯 1 발화)도 채팅 활동으로 세어 워밍업이 양보하므로, 그 발화가 끝나고 그사이 채팅이 없었으면
# 한 번 다시 데운다(resume_if_cut — 한 번에 하나, 채팅 턴의 remember_turn이 표시를 지운다, S7 검토).
# 부르는 곳: server/app.run_startup_warmup(로컬 모드, 스레드) · handlers/chat._handle_chat_body(remember_turn — 턴마다) ·
# server/ws_loop 디스패처(resume_if_cut — 인사·외부 트리거가 끝난 뒤).
# EN: Startup prefix warm-up — once the server is ready, evaluates the real first-turn prompt prefix (system, memory block,
#     tool definitions, history; empty user message) with max_tokens 1 on llama-server slot 0 so the first chat reuses the
#     KV cache. The last Jarvis tool-list inputs (no secrets) persist in warm_cache.json beside the DB so the Jarvis prefix
#     is warmed too; the last-used mode goes last. Read-only on the DB, yields immediately to user chats. A warm-up cut short
#     by a greeting or external notify (slot-1 speech) is re-run once afterwards unless a chat turn happened in between.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os
import threading
import time

import Core.llm.context_guard as context_guard
import Core.llm.handler as llm_handler
import Core.llm.payload as llm_payload
import Core.llm.prompts as llm_prompts
import Core.llm.web_tools as web_tools
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.llm.client import LLMCancelled
from Core.server import turn_activity

logger = logging.getLogger("server.prefix_warmup")

WARM_CACHE_NAME = "warm_cache.json"        # DB 파일과 같은 폴더(data/) — 사용자 설정이 아닌 다시 만들 수 있는 캐시
MODE_CHAT, MODE_JARVIS = "chat", "jarvis"
# 남길 자비스 설정 — 도구 목록(jarvis.schema.build_tools)과 페이로드 LoRA를 정하는 입력만. allow_* 토글은 접두로 고른다.
_LIST_KEYS = ("routines", "app_aliases", "site_aliases")
# 클라가 실제로 실행하는 도구 이름 목록(jarvis.supported_tools, 묶음 S12) — 빈 목록도 뜻이 있어(클라 도구 없음) 그대로 저장한다.
_SUPPORTED_KEY = "supported_tools"
_SUPPORTED_MAX_ITEMS = 200
_SUPPORTED_ITEM_MAX_CHARS = 64
_LIST_MAX_ITEMS = 50                       # 이름 목록 상한(파일 크기 보호 — 프롬프트에는 schema가 10개·200자까지만 싣는다)
# 이름 하나의 상한 — schema._names_from은 합계가 200자를 넘는 이름에서 멈추므로 200자보다 긴 이름은 잘라도 결과가 같다
_LIST_ITEM_MAX_CHARS = 1000

_lock = threading.Lock()
# 마지막으로 쓰거나 읽은 (파일 경로, 내용) — 같으면 파일을 다시 쓰지 않는다(턴마다 디스크 쓰기 방지). 경로가 바뀌면(실측
# 사본·테스트의 DB 교체) 다시 읽는다.
_saved = (None, None)
_warned = False          # 저장 실패 경고는 한 번만

# 끊긴 워밍업 다시 데우기(S7 검토) — 하루 첫 인사·외부 트리거처럼 채팅이 아닌 발화도 채팅 활동으로 세므로 그 사이 워밍업은
# 양보하고 끝난다. 그 발화들은 슬롯 1(SLOT_MISC)이라 슬롯 0은 그대로이니, 끝난 뒤 그사이 채팅이 없었으면 한 번 다시 데운다
# (resume_if_cut — ws_loop 디스패처가 그 발화가 끝나고 채팅 활동이 0일 때 부른다). 채팅 턴은 자기 프리픽스를 직접 평가하므로
# remember_turn(채팅 턴마다)이 표시를 지운다. 순번으로 비교해 "끊김을 적기 전에 채팅 턴이 시작된" 순서 경합도 막는다.
_resume_lock = threading.Lock()
_chat_seq = 0            # remember_turn이 올리는 채팅 턴 순번
_cut_seq = None          # 워밍업이 채팅 활동에 끊긴 때의 순번 — None이면 다시 데울 것이 없다
_rewarm_running = False  # 다시 데우는 스레드가 도는 중(한 번에 하나)


def warm_cache_path() -> str:
    """warm_cache.json 경로 — DB 파일과 같은 폴더. 매번 계산해 실측 사본·테스트의 DB_PATH 교체를 따라간다."""
    return os.path.join(os.path.dirname(os.path.abspath(server_config.DB_PATH)), WARM_CACHE_NAME)


def reset_for_tests(keep_file: bool = False) -> None:
    """테스트용 — 메모리에 든 캐시 내용과 다시 데우기 표시를 지운다(keep_file=False면 파일도 지워 새 설치처럼)."""
    global _saved, _warned, _chat_seq, _cut_seq, _rewarm_running
    with _resume_lock:
        _chat_seq, _cut_seq, _rewarm_running = 0, None, False
    with _lock:
        _saved = (None, None)
        _warned = False
        if not keep_file:
            try:
                os.remove(warm_cache_path())
            except OSError:
                pass


def _current_locked() -> dict:
    """(잠금 안에서) 지금 경로의 캐시 내용 — 메모리에 같은 경로 것이 있으면 그것, 없으면 파일에서 읽는다."""
    global _saved
    path = warm_cache_path()
    if _saved[0] != path:
        _saved = (path, _read_cache())
    return _saved[1]


def _sanitize_jarvis(jarvis) -> dict:
    """클라 jarvis 페이로드에서 도구 목록·LoRA를 정하는 값만 고른다 — enabled·use_lora·allow_*·루틴/별칭 이름 목록·supported_tools.
    allow_* 값은 실제 턴(schema._allowed_categories)처럼 bool()로 읽어 둔다 — 다시 만든 tools가 실제 턴과 같아야 한다."""
    if not isinstance(jarvis, dict):
        return {}
    out = {"enabled": bool(jarvis.get("enabled")), "use_lora": bool(jarvis.get("use_lora", False))}
    for key, value in jarvis.items():
        if isinstance(key, str) and key.startswith("allow_"):
            out[key] = bool(value)
    for key in _LIST_KEYS:
        items = jarvis.get(key)
        if isinstance(items, list):
            names = [s[:_LIST_ITEM_MAX_CHARS] for s in items if isinstance(s, str)][:_LIST_MAX_ITEMS]
            if names:
                out[key] = names
    supported = jarvis.get(_SUPPORTED_KEY)
    if isinstance(supported, list):
        out[_SUPPORTED_KEY] = [s[:_SUPPORTED_ITEM_MAX_CHARS] for s in supported if isinstance(s, str)][:_SUPPORTED_MAX_ITEMS]
    return out


def _read_cache() -> dict:
    """파일을 읽어 검증한 내용 — 없거나 깨졌으면 {}."""
    try:
        with open(warm_cache_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return {}
    if not isinstance(data, dict) or data.get("last_mode") not in (MODE_CHAT, MODE_JARVIS):
        return {}
    out = {"last_mode": data["last_mode"]}
    jarvis = _sanitize_jarvis(data.get("jarvis"))
    if jarvis.get("enabled"):
        out["jarvis"] = jarvis
    return out


def load_cache() -> dict:
    """{"last_mode": "chat"|"jarvis", "jarvis"?: 저장된 자비스 설정} — 없거나 깨졌으면 {}."""
    with _lock:
        return dict(_current_locked())


def _write_cache(data: dict) -> None:
    """원자적으로 쓴다(임시 파일 → 교체). 실패하면 OSError — remember_turn이 받아 경고 한 번만 남긴다."""
    path = warm_cache_path()
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    os.replace(tmp, path)


def remember_turn(jarvis) -> None:
    """채팅 턴마다 부른다 — 이번 턴의 모드(자비스 켬/끔)와 자비스 설정을 기억한다. 내용이 바뀔 때만 파일에 쓴다.
    자비스를 끈 턴은 모드만 바꾸고 마지막 자비스 설정은 그대로 둔다(다음 기동에 자비스 프리픽스도 데우도록).
    채팅 턴이 왔으니 끊긴 워밍업을 다시 데울 필요도 없다 — 그 표시를 지운다(_note_chat_turn).
    어떤 실패도 밖으로 내보내지 않는다(경고 한 번) — 워밍업 캐시가 채팅을 막으면 안 된다."""
    global _saved, _warned
    _note_chat_turn()
    on = isinstance(jarvis, dict) and bool(jarvis.get("enabled"))
    with _lock:
        try:
            current = _current_locked()
            new = {"last_mode": MODE_JARVIS if on else MODE_CHAT}
            saved_jarvis = _sanitize_jarvis(jarvis) if on else current.get("jarvis")
            if saved_jarvis:
                new["jarvis"] = saved_jarvis
            if new == current:
                return
            _write_cache(new)
            _saved = (warm_cache_path(), new)
        except Exception as e:      # noqa: BLE001 — 저장 실패는 다음 기동의 자비스 워밍업만 빠질 뿐이다
            if not _warned:
                _warned = True
                logger.warning(f"⚠️ 워밍업 캐시를 저장하지 못했습니다(다음 기동의 자비스 워밍업만 빠집니다): {e}")


class _YieldToChat:
    """LLM 호출에 넘기는 취소 표시 — 사용자 chat이 대기·진행 중이면 세트된 것으로 본다(client의 스트림 워처가 0.1초마다
    is_set()을 보고 연결을 끊는다). stop은 호출자가 워밍업 자체를 그만두게 할 때."""

    def __init__(self, stop=None):
        """stop: 추가로 볼 threading.Event(없으면 채팅 활동만)."""
        self._stop = stop

    def is_set(self) -> bool:
        """사용자 턴이 있거나 stop이 세트됐으면 True."""
        return turn_activity.active() or (self._stop is not None and self._stop.is_set())


def _fetch_view(**kw):
    """실제 턴과 같은 히스토리·기억 블록 — 읽기 전용(DB 경계를 옮기지 않는다). 뷰 시작점은 메모리에 고정돼 첫 턴이 이어 쓴다."""
    db = DatabaseManager()
    try:
        return memory.fetch_chat_context(db, llm_payload.GLOBAL_TOKENIZER, server_config.llm_context_tokens(),
                                         persist=False, **kw)
    finally:
        db.close()


def _warm_plain_chat(cancel) -> None:
    """웹 도구를 끈 순수 대화 경로(handlers/chat.py → generate_chat_response_stream)의 프리픽스 — 도구·뷰 축소 없음."""
    history, memory_block = _fetch_view()
    messages = llm_prompts._build_chat_messages("", history, "", memory_block=memory_block)
    llm_handler._execute_llm_request(messages, None, use_think=False, id_slot=llm_payload.SLOT_CHAT,
                                     max_response_tokens=1, cancel=cancel, purpose="warmup")


def _warm_tool_turn(jarvis, web_only, cancel) -> None:
    """도구 루프 턴(자비스·웹 도구 일반 채팅)의 프리픽스 — 실제 턴(jarvis/turn._prepare_tool_context·_guard_context·
    stream_jarvis_turn)과 같은 tools·LoRA·뷰·컨텍스트 가드로 만들고 응답 상한만 1로 보낸다."""
    from Core.jarvis import turn as jarvis_turn          # 지연 import — 이 모듈은 server/app이 기동 때 부른다
    mode = jarvis_turn.tool_turn_settings(jarvis, web_only=web_only)
    view_info = {}
    history, memory_block = _fetch_view(view_reserve_tokens=mode.tools_tokens, replay_tools=not web_only,
                                        replay_names=mode.replay_names, view_key=mode.view_key, view_info=view_info)
    messages = mode.builder("", history, "", has_image=False, memory_block=memory_block, activity_block="")
    view_info["rebuild_system"] = jarvis_turn.system_rebuilder(mode.builder, "", False, "")
    messages, _, measured = context_guard.fit_messages_to_context(
        messages, memory.history_block_sizes(history), tools=mode.tools, use_think=False,
        context_tokens=server_config.llm_context_tokens(), tokenizer=llm_payload.GLOBAL_TOKENIZER, view_info=view_info)
    llm_handler._execute_llm_request(messages, None, use_think=False, id_slot=llm_payload.SLOT_CHAT,
                                     tools=mode.tools, raw_message=True, extra_prompt_tokens=mode.tools_tokens,
                                     jarvis_turn=True, use_lora=mode.use_lora, max_response_tokens=1,
                                     cancel=cancel, measured_prompt_tokens=measured, purpose="warmup")


def _warm(mode: str, jarvis, cancel) -> None:
    """모드 하나를 데운다 — 일반 채팅은 '웹 검색 사용' 설정에 따라 도구 루프(web_only) 또는 순수 대화 경로."""
    if mode == MODE_JARVIS:
        _warm_tool_turn(jarvis, False, cancel)
    elif web_tools.chat_web_tools_enabled():
        _warm_tool_turn({}, True, cancel)
    else:
        _warm_plain_chat(cancel)


def run(stop=None) -> list:
    """기동 프리픽스 워밍업 본체(스레드에서 부른다) — 데운 모드 목록을 돌려준다.

    로컬 llama-server 모드에서만 돈다(API 모드는 프롬프트 캐시를 서버가 관리한다). 일반 채팅은 늘 데우고, 저장된 자비스
    설정이 있으면 자비스도 데운다 — 마지막으로 쓴 모드를 나중에 데워 슬롯 0에 남긴다. 사용자 chat이 오면(또는 stop) 남은
    워밍업을 그만둔다. 채팅 활동에 끊기면 그 표시를 남겨(_note_cut) 채팅이 아닌 발화가 끝난 뒤 resume_if_cut이 다시 데운다.
    끝까지 돌면 표시를 지운다. 실패는 경고만 남긴다(기동·채팅을 막지 않는다).
    """
    from Core.llm.providers import registry
    if not registry.active().capabilities.warmup:
        return []
    with _resume_lock:
        seq0 = _chat_seq                     # 이 워밍업이 시작할 때까지 돈 채팅 턴 순번
    cache = load_cache()
    jarvis = cache.get("jarvis")
    order = [MODE_CHAT]
    if jarvis:
        order = [MODE_CHAT, MODE_JARVIS] if cache.get("last_mode") == MODE_JARVIS else [MODE_JARVIS, MODE_CHAT]
    cancel = _YieldToChat(stop)
    warmed = []
    started = time.perf_counter()
    for i, mode in enumerate(order):
        if cancel.is_set():
            logger.info(f"프리픽스 워밍업 중단 — 대화 우선 (남은 모드: {', '.join(order[i:])})")
            _note_cut(seq0)
            return warmed
        t0 = time.perf_counter()
        try:
            _warm(mode, jarvis, cancel)
        except LLMCancelled:
            logger.info(f"프리픽스 워밍업 중단 — 대화 우선 (남은 모드: {', '.join(order[i:])})")
            _note_cut(seq0)
            return warmed
        except Exception as e:      # noqa: BLE001 — 워밍업 실패가 기동을 막으면 안 된다
            logger.warning(f"⚠️ 프리픽스 워밍업 실패({mode}, {time.perf_counter() - t0:.1f}s): {e}")
            continue
        warmed.append(mode)
        logger.info(f"프리픽스 워밍업 완료({mode}, {time.perf_counter() - t0:.1f}s)")
    _clear_cut()
    if warmed:
        logger.info(f"프리픽스 워밍업 끝 — {', '.join(warmed)} ({time.perf_counter() - started:.1f}s)")
    return warmed


# ── 끊긴 워밍업 다시 데우기(S7 검토) ─────────────────────────────────────────

def _note_chat_turn() -> None:
    """채팅 턴이 시작됐다(remember_turn) — 순번을 올리고 다시 데우기 표시를 지운다(그 턴이 프리픽스를 직접 평가한다)."""
    global _chat_seq, _cut_seq
    with _resume_lock:
        _chat_seq += 1
        _cut_seq = None


def _note_cut(seq0: int) -> None:
    """워밍업이 끊겼다 — 채팅 활동 때문이고(stop이 아니고) 이 워밍업이 시작한 뒤 채팅 턴이 없었을 때만 다시 데우기 표시를 남긴다.
    채팅 턴이 먼저 시작했으면(순번이 바뀌었으면) 표시를 지운다 — 그 턴이 슬롯 0을 채운다."""
    global _cut_seq
    with _resume_lock:
        _cut_seq = seq0 if (turn_activity.active() and _chat_seq == seq0) else None


def _clear_cut() -> None:
    """워밍업이 끝까지 돌았다 — 다시 데울 것이 없다."""
    global _cut_seq
    with _resume_lock:
        _cut_seq = None


def resume_if_cut():
    """하루 첫 인사·외부 트리거가 끝나 채팅 활동이 0이 됐을 때 ws_loop 디스패처가 부른다 — 워밍업이 그 발화에 끊긴 채 그 뒤
    채팅이 없었으면 다시 데우는 스레드를 하나 띄우고 돌려준다. 다시 데울 것이 없거나, 이미 도는 중이거나, 로컬 모드가 아니면
    None(바로 돌아온다). 다시 데우는 동안에도 같은 취소 표시(_YieldToChat)로 채팅에 양보한다. 어떤 예외도 밖으로 내보내지
    않는다 — 디스패처를 깨면 안 된다."""
    global _rewarm_running
    claimed = False             # 이 호출이 도는 중 표시를 올렸는가 — 실패해도 다른 스레드의 표시는 내리지 않는다
    try:
        with _resume_lock:
            if _rewarm_running or _cut_seq is None or _cut_seq != _chat_seq:
                return None
        from Core.llm.providers import registry
        if not registry.active().capabilities.warmup:
            return None
        with _resume_lock:
            if _rewarm_running:
                return None
            _rewarm_running = claimed = True
        thread = threading.Thread(target=_rewarm, name="prefix-rewarm", daemon=True)
        thread.start()
        return thread
    except Exception as e:      # noqa: BLE001 — 다시 데우기는 곁가지다
        if claimed:
            with _resume_lock:
                _rewarm_running = False
        logger.warning(f"⚠️ 프리픽스 워밍업 다시 시작 실패: {e}")
        return None


def _rewarm() -> None:
    """다시 데우는 스레드 본체 — run()을 한 번 돌리고(끊기면 다시 표시가 남는다) 도는 중 표시를 내린다."""
    global _rewarm_running
    try:
        logger.info("프리픽스 워밍업 다시 시작 — 채팅이 아닌 발화가 끝났다")
        run()
    except Exception as e:      # noqa: BLE001 — 워밍업 실패가 서버를 흔들면 안 된다
        logger.warning(f"⚠️ 프리픽스 워밍업 다시 시작 실패: {e}")
    finally:
        with _resume_lock:
            _rewarm_running = False
