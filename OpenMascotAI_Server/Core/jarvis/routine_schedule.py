# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/routine_schedule.py
# 예약 루틴(보고서 F20) 관문 — set_alarm·add_reminder에 routine(저장 루틴 이름)이 실리면 클라로 보내기 전에 서버가 판정한다.
# 루틴은 그 시각에 사람 없이 돌 수 있으므로 확인이 필요한 단계가 하나라도 있으면 예약하지 않는다. 판정은 루틴 정의로 한다 —
# 클라(K10~)가 chat 페이로드 jarvis.routine_defs에 [{name, steps:[{tool, args_json}], needs_confirm}]를 싣고(JsonUtility로 쓸 수
# 있는 꼴, args 객체도 받는다), 단계마다 서버 risk_for(카탈로그·risk.py, 페이로드 확인 토글)로 본다. 별칭 등록(alias_register)은
# 클라 AppSettings.ShouldConfirm처럼 마스터 토글과 무관하게 늘 확인이다. needs_confirm(bool, 선택)은 클라 StepNeedsConfirm의 루틴
# 판정 결과다 — 서버 판정과 클라 판정 중 하나라도 확인이면 거부한다. 앱 별칭·시작 메뉴 이름(launch_app의 name_or_path, open_with의
# app)은 클라만 실제 대상으로 풀므로(AppAliases.ResolveTarget), needs_confirm이 없을 때 절대 경로가 아니면 판정 불가로 거부한다.
# 정의가 없거나(구 클라) 모르는 도구·인자 오류처럼 판정할 수 없어도 거부한다. 실행 때 건너뛰는 단계(꺼진 카테고리·루틴 금지 도구
# self·screen)는 판정에서 뺀다(클라 RoutineTools.Run과 같다). 통과하면 routine을 저장된 이름으로 바꿔 보낸다(RoutineStore.Find 규칙).
# 만료 때 실행은 클라 타이머 몫이다(조정자 결정 G20 — 서버는 예약 판정·이름 치환까지).
# 진입점: Core/jarvis/turn._precheck. 결과는 거부면 {ok:false, error, output(모델이 읽는 사람 말)}, 통과면 None.
# EN: Gate for scheduled routines on set_alarm/add_reminder. Resolves the routine like the client store, judges each step
#     with the server risk_for using the payload's routine_defs and confirm toggles (alias registration always confirms),
#     ORs in the client's own per-routine needs_confirm, and refuses when any runnable step needs confirmation or cannot
#     be judged (no definitions, unknown tool, bad args, or an app alias the server cannot resolve without the client's
#     verdict). Returns a failure dict or None.
# ──────────────────────────────────────────────────────────────────────────────
import json
import re

from Core.jarvis.catalog import ROUTINE_MAX_STEPS, get_tool
from Core.jarvis.schema import category_allowed, risk_for, validate_args

# routine 인자를 받는 도구.
SCHEDULE_TOOLS = frozenset({"set_alarm", "add_reminder"})
# 루틴에 넣을 수 없는 카테고리 — 클라 RoutineTools.Forbidden과 같다(실행 때도 건너뛴다).
_FORBIDDEN_CATEGORIES = frozenset({"self", "screen"})
_MAX_ROUTINES = 30          # 클라 RoutineStore.MaxRoutines — 더 오면 앞의 것만 본다
_MAX_LISTED = 5             # 후보·저장 이름을 안내에 싣는 상한
# 마스터 토글과 무관하게 늘 확인하는 그룹 — 클라 AppSettings.ShouldConfirm(별칭 등록은 전용 토글 없이 항상 확인)과 같다.
_ALWAYS_CONFIRM_GROUPS = frozenset({"alias_register"})
# 클라만 실제 대상으로 푸는 인자(앱 별칭·시작 메뉴 이름 → AppAliases.ResolveTarget) — 도구 → 인자 이름.
_CLIENT_RESOLVED_ARGS = {"launch_app": "name_or_path", "open_with": "app"}
# 서버가 글자만으로 판정할 수 있는 절대 경로 — 드라이브 루트(C:\…) 또는 UNC(\\서버\…).
_ABSOLUTE_PATH = re.compile(r"^(?:[A-Za-z]:[\\/]|[\\/]{2})")


def _fail(error: str, output: str) -> dict:
    """거부 결과 — error는 짧은 코드, output은 모델에게 보여 줄 사람 말."""
    return {"ok": False, "error": error, "output": output}


def _names(items) -> str:
    """이름 목록 안내(상한 _MAX_LISTED)."""
    names = list(items)
    shown = ", ".join(names[:_MAX_LISTED])
    return shown + (f" 외 {len(names) - _MAX_LISTED}개" if len(names) > _MAX_LISTED else "")  # loc-ignore


def _definitions(settings) -> list | None:
    """페이로드의 루틴 정의 → [(이름, 단계 목록 또는 None, 클라 판정 needs_confirm 또는 None)].
    routine_defs가 목록이 아니면(구 클라) None. needs_confirm이 진짜 bool이 아니면 없는 것으로 본다."""
    raw = (settings or {}).get("routine_defs")
    if not isinstance(raw, list):
        return None
    out = []
    for item in raw[:_MAX_ROUTINES]:
        if not isinstance(item, dict):
            continue
        name = str(item.get("name") or "").strip()
        if name:
            steps = item.get("steps")
            flag = item.get("needs_confirm")
            out.append((name, steps if isinstance(steps, list) else None, flag if isinstance(flag, bool) else None))
    return out


def _find(defs: list, query: str) -> tuple:
    """클라 RoutineStore.Find와 같은 찾기 — 대소문자 무시 완전 일치 우선, 없으면 부분 일치가 하나일 때만.
    → (찾은 (이름, 단계, needs_confirm) 또는 None, 부분 일치 이름 목록)."""
    q = query.casefold()
    for d in defs:
        if d[0].casefold() == q:
            return d, []
    partial = [d for d in defs if q in d[0].casefold()]
    if len(partial) == 1:
        return partial[0], []
    return None, [d[0] for d in partial]


def _step(step) -> tuple:
    """단계 하나 → (도구 이름, 인자 dict). 모양이 틀리면 (이름 또는 None, None).
    args_json이 없거나 빈 글이면 인자 없음({}) — JsonUtility는 비운 문자열 필드를 ""로 쓴다."""
    if not isinstance(step, dict):
        return None, None
    tool = str(step.get("tool") or "").strip() or None
    args = step.get("args")
    if not isinstance(args, dict):
        raw = step.get("args_json")
        if raw is None or (isinstance(raw, str) and not raw.strip()):
            args = {}
        else:
            try:
                args = json.loads(raw) if isinstance(raw, str) else None
            except ValueError:
                args = None
    return tool, (args if isinstance(args, dict) else None)


def _is_absolute_path(value) -> bool:
    """감싼 따옴표를 벗긴 글이 드라이브 루트·UNC로 시작하는 절대 경로인가(글자만 본다)."""
    return bool(_ABSOLUTE_PATH.match(str(value or "").strip().strip('"').strip("'")))


def _needs_client_resolution(tool: str, args: dict) -> bool:
    """서버가 대상을 풀 수 없는 단계인가 — 앱 별칭·시작 메뉴 이름(절대 경로가 아닌 launch_app·open_with 대상)."""
    key = _CLIENT_RESOLVED_ARGS.get(tool)
    return key is not None and not _is_absolute_path(args.get(key))


def _step_needs_confirm(spec, tool: str, args: dict, settings) -> bool:
    """서버 판정 — 늘 확인 그룹(별칭 등록)이거나 risk_for가 confirm이면 참."""
    group = (spec.dynamic_risk(args) if spec.dynamic_risk is not None else None) or spec.risk_group
    return group in _ALWAYS_CONFIRM_GROUPS or risk_for(tool, args, settings) == "confirm"


def _judge(name: str, steps, settings, client_needs_confirm=None) -> dict | None:
    """단계들을 판정한다 — 판정할 수 없는 단계가 있으면 unverifiable, 서버 판정이나 클라 판정(client_needs_confirm)에서
    확인이 필요하면 needs_confirm, 아니면 None. 클라 판정이 없으면 서버가 풀 수 없는 앱 별칭 단계는 판정 불가다."""
    if not steps or len(steps) > ROUTINE_MAX_STEPS:
        return _fail("routine_unverifiable", f"'{name}' 루틴의 단계를 확인할 수 없어 예약하지 않았어요.")  # loc-ignore
    confirm = []
    for i, step in enumerate(steps, 1):
        tool, args = _step(step)
        spec = get_tool(tool) if tool else None
        if spec is None or args is None:
            return _fail("routine_unverifiable",
                         f"'{name}' 루틴의 {i}번째 단계({tool or '?'})를 확인할 수 없어 예약하지 않았어요.")  # loc-ignore
        if spec.category in _FORBIDDEN_CATEGORIES or not category_allowed(tool, settings):
            continue                    # 실행 때 건너뛰는 단계 — 클라 러너도 확인 대상에서 뺀다
        if validate_args(tool, args):
            return _fail("routine_unverifiable",
                         f"'{name}' 루틴의 {i}번째 단계({tool}) 인자를 확인할 수 없어 예약하지 않았어요.")  # loc-ignore
        if client_needs_confirm is None and _needs_client_resolution(tool, args):
            return _fail("routine_unverifiable",
                         f"'{name}' 루틴의 {i}번째 단계({tool})는 앱 별칭·시작 메뉴 이름이라 서버가 확인할 수 없어 "  # loc-ignore
                         "예약하지 않았어요.")  # loc-ignore
        if _step_needs_confirm(spec, tool, args, settings):
            confirm.append(tool)
    if confirm or client_needs_confirm:
        which = f"({_names(dict.fromkeys(confirm))})" if confirm else ""
        return _fail("routine_needs_confirm",
                     f"'{name}' 루틴에는 확인이 필요한 단계{which}가 있어서 예약 실행은 할 수 "  # loc-ignore
                     "없어요. 알람만 맞추거나, 그 시각에 루틴을 직접 실행해 달라고 해 주세요.")  # loc-ignore
    return None


def check(name: str, args: dict, settings: dict) -> dict | None:
    """set_alarm·add_reminder 호출의 routine을 판정한다 → 거부면 결과 dict, 통과면 None.

    통과하면 args["routine"]을 저장된 이름으로 바꾼다(빈 routine은 지운다) — 클라는 그 이름으로 루틴을 찾아 그 시각에 돌린다."""
    if name not in SCHEDULE_TOOLS or not isinstance(args, dict) or args.get("routine") is None:
        return None
    query = str(args.get("routine")).strip()
    if not query:
        args.pop("routine", None)
        return None
    defs = _definitions(settings)
    if defs is None:
        return _fail("routine_unsupported", "이 버전의 클라이언트는 루틴 예약을 지원하지 않아요. "  # loc-ignore
                                            "알람만 맞추려면 routine 없이 다시 부르세요.")  # loc-ignore
    found, partial = _find(defs, query)
    if found is None:
        if len(partial) > 1:
            return _fail("routine_ambiguous", f"'{query}'에 맞는 루틴이 여럿이에요: {_names(partial)} — 어느 것인지 물어보세요.")  # loc-ignore
        saved = f" 저장된 루틴: {_names(d[0] for d in defs)}" if defs else ""  # loc-ignore
        return _fail("routine_not_found", f"'{query}' 루틴이 없어요.{saved}")  # loc-ignore
    routine_name, steps, client_needs_confirm = found
    verdict = _judge(routine_name, steps, settings, client_needs_confirm)
    if verdict is not None:
        return verdict
    args["routine"] = routine_name
    return None
