# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/timeline.py
# 관찰 호출 JSON의 정규화·메타데이터 검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# 순수 파이썬: I/O·asyncio·LLM 호출 없음(스키마 enum 때문에 llm_prompts를 거쳐 server_config를
# 전이 import한다). 시간은 now_fn으로 주입한다(테스트).
# handler.py가 normalize/verify_observation → Timeline.apply를 틱마다 부르고, handlers/chat.py가
# timeline_store.recent_block으로 채팅에 [최근 화면 활동] 블록을 넣는다. lookup.py는 _MAX_NOTE·ACTIVITY_KO를 빌려 쓴다.
# EN: Normalizes/validates the observe-call JSON into an Observation and keeps a per-client activity
#     Timeline of Segments (process-lifetime TimelineStore, survives reconnects). Fed by observe/handler.py;
#     recent_block() renders the "[recent screen activity]" block for chat prompts.
# ──────────────────────────────────────────────────────────────────────────────
import re
from collections import OrderedDict
from dataclasses import dataclass, replace
from datetime import datetime, timedelta
from typing import Callable, List, Optional, Tuple

from Core.llm.prompts import OBSERVE_ACTIVITIES as ACTIVITIES, OBSERVE_CONFIDENCES as CONFIDENCES
from Core.observe.gate import FrameMeta

UNKNOWN = "unknown"
LOW = "low"

_MAX_EVIDENCE = 300
_MAX_APP = 100
_MAX_SUBJECT = 200
_MAX_LOOKUP = 60
_MAX_NOTE = 120
MAX_SEGMENTS = 20


@dataclass(frozen=True)
class Observation:
    """관찰 호출이 낸 JSON 한 건(정규화 후). 필드 순서 = 스키마 순서."""
    evidence: str
    app: str
    activity: str
    subject: str
    confidence: str
    same_as_previous: bool
    lookup: str = ""


def _text(value, limit: int) -> str:
    """관찰 JSON의 텍스트 필드 정규화 — 문자열이 아니거나 비면 unknown, 공백 접기 뒤 limit 자로 자른다."""
    if not isinstance(value, str):
        return UNKNOWN
    # 개행·연속 공백을 한 칸으로 접는다 — 이 값은 다음 프롬프트의 [직전 구간]으로 되먹임되므로
    # 블록 위조·한 줄 계약을 지켜야 한다(핸들러 _frame_meta와 같은 규칙).
    s = re.sub(r"\s+", " ", value).strip()
    return s[:limit] if s else UNKNOWN


def _lookup_text(value) -> str:
    """lookup 검색어: 문자열만, 공백 접기, 60자. 없으면 ''(unknown이 아님 — 검색 안 함)."""
    if not isinstance(value, str):
        return ""
    return re.sub(r"\s+", " ", value).strip()[:_MAX_LOOKUP]


def normalize_observation(res: dict) -> Observation:
    """스키마가 강제되지만 방어적으로 — enum 밖 값은 unknown/low, 빈 문자열은 unknown, 길이 상한."""
    activity = str(res.get("activity") or "")
    confidence = str(res.get("confidence") or "")
    return Observation(
        evidence=_text(res.get("evidence"), _MAX_EVIDENCE),
        app=_text(res.get("app"), _MAX_APP),
        activity=activity if activity in ACTIVITIES else UNKNOWN,
        subject=_text(res.get("subject"), _MAX_SUBJECT),
        confidence=confidence if confidence in CONFIDENCES else LOW,
        same_as_previous=bool(res.get("same_as_previous")),
        lookup=_lookup_text(res.get("lookup")),
    )


def verify_observation(obs: Observation, meta: FrameMeta) -> Observation:
    """서버 검증(LLM 없음): 프로세스명이 있으면 app을 덮어쓰고, confidence가 low면 subject를 unknown으로."""
    process = meta.process.strip()
    app = process if process else obs.app
    subject = UNKNOWN if obs.confidence == LOW else obs.subject
    return replace(obs, app=app, subject=subject)


@dataclass
class Segment:
    """활동 구간 하나(스펙 §5-1). app은 표시용(메타가 있으면 프로세스명, 없으면 모델의 app)."""
    started_at: datetime
    updated_at: datetime
    process: str
    app: str
    title: str          # 지금은 쓰기 전용 — 2·3단계(채팅 주입·웹 검색, 스펙 §10)에서 소비
    activity: str
    subject: str
    evidence: str       # 이어지는 구간 발화의 [지금 화면] 블록으로 나간다(스펙 2026-09-12 §3-3)
    passes: int = 1
    note: str = ""              # 웹 검색 요약(스펙 2026-09-08 observe-lookup §3-3), 구간이 바뀌면 초기화
    lookup_tried: bool = False  # 이 구간에서 검색을 이미 시도했는지(구간당 1회 보장)


# HH:MM만 쓴다 — 한 줄 힌트 용도, 구간은 활동 전환마다 끊기므로 날짜 넘김은 드물다.
def format_segment(seg: Segment, *, with_note: bool = False) -> str:
    """'14:02~14:25 · Code · coding · observe.py' — 관찰·발화 호출에 주는 한 줄.
    with_note=True일 때만 끝에 ' · 메모: …'를 붙인다(스펙 §3-3) — 관찰 호출의 [직전 구간]
    (previous_line)은 화면만 보므로 기본값(메모 없음)을 쓰고, 발화 호출(speak_lines)만 켠다."""
    note = f" · 메모: {seg.note}" if with_note and seg.note else ""
    return (f"{seg.started_at:%H:%M}~{seg.updated_at:%H:%M} · {seg.app} · "
            f"{seg.activity} · {seg.subject}{note}")


class Timeline:
    """클라별 구간 목록. apply는 관찰 호출이 성공한 뒤에만 부른다(취소·타임아웃·JSON 실패는 부르지 않는다).
    current()/previous()가 돌려주는 Segment는 살아 있는 참조 — apply 뒤에는 다시 읽는다."""

    def __init__(self, now_fn: Callable[[], datetime] = datetime.now):
        """now_fn: 구간 시각에 쓰는 시계(테스트에서 주입). 구간 목록은 비어 시작한다."""
        self._now = now_fn
        self.segments: List[Segment] = []

    def current(self) -> Optional[Segment]:
        """마지막(진행 중) 구간. 없으면 None."""
        return self.segments[-1] if self.segments else None

    def previous(self) -> Optional[Segment]:
        """현재 바로 앞 구간. 구간이 둘 미만이면 None."""
        return self.segments[-2] if len(self.segments) >= 2 else None

    @staticmethod
    def _process_changed(cur: Segment, meta: FrameMeta) -> bool:
        """둘 다 프로세스명이 있고 서로 다를 때만(대소문자 무시) — verify_observation과 같은 '프로세스 없음' 기준(strip)."""
        meta_process, cur_process = meta.process.strip(), cur.process.strip()
        if not meta_process or not cur_process:
            return False
        return meta_process.lower() != cur_process.lower()

    def apply(self, obs: Observation, meta: FrameMeta) -> bool:
        """검증된 관찰을 반영한다. True면 새 구간이 열렸다(발화 후보).
        activity가 unknown인 구간(판독 불가)도 기록은 하되, 발화 여부는 호출부가 걸러야 한다."""
        now = self._now()
        cur = self.current()
        if cur is not None and not self._process_changed(cur, meta) and obs.same_as_previous:
            cur.updated_at = now
            cur.title = meta.title or cur.title             # 메타 빠진 프레임이 제목을 지우지 않게
            cur.evidence = obs.evidence
            cur.passes += 1
            # 값이 이미 있으면 바꾸지 않는다(같은 구간 안에서 흔들림 방지) — subject/activity/process·app 모두.
            if cur.subject == UNKNOWN and obs.subject != UNKNOWN:
                cur.subject = obs.subject
            if cur.activity == UNKNOWN and obs.activity != UNKNOWN:
                cur.activity = obs.activity
            if not cur.process and meta.process.strip():
                cur.process = meta.process.strip()
                cur.app = cur.process                        # 메타가 늦게 온 구간은 확인된 프로세스명으로 표시명까지 교체
            return False
        self.segments.append(Segment(
            started_at=now, updated_at=now, process=meta.process, app=obs.app, title=meta.title,
            activity=obs.activity, subject=obs.subject, evidence=obs.evidence,
        ))
        if len(self.segments) > MAX_SEGMENTS:
            del self.segments[:len(self.segments) - MAX_SEGMENTS]
        return True

    def attach_note(self, note: str) -> None:
        """현재 구간에 웹 검색 요약을 붙인다(스펙 §3-3). 공백 접기·120자 절단. 구간이 없거나
        접은 결과가 빈 문자열이면 무시한다(기존 메모 유지)."""
        cur = self.current()
        if cur is None:
            return
        folded = re.sub(r"\s+", " ", note).strip()[:_MAX_NOTE]
        if not folded:
            return
        cur.note = folded

    def mark_lookup_tried(self) -> None:
        """현재 구간에서 검색을 시도했음을 표시한다(구간당 1회 보장). 구간이 없으면 무시."""
        cur = self.current()
        if cur is not None:
            cur.lookup_tried = True

    def previous_line(self) -> str:
        """관찰 호출용 [직전 구간] 한 줄. 이번 프레임은 아직 반영 전이므로 current가 곧 직전이다."""
        cur = self.current()
        return format_segment(cur) if cur is not None else "첫 관찰"

    def speak_lines(self) -> Tuple[str, str]:
        """발화 호출용 ([직전 활동], [지금 활동]) — apply 뒤에 부른다. 메모는 여기서만 붙는다(§3-3)."""
        prev, cur = self.previous(), self.current()
        return (format_segment(prev, with_note=True) if prev is not None else "없음",
                format_segment(cur, with_note=True) if cur is not None else "없음")


# activity 한국어 표기(스펙 2026-09-08 quiet-observe §3-1) — 채팅 [최근 화면 활동] 블록용
ACTIVITY_KO = {
    "coding": "코딩", "document": "문서 작업", "browsing": "웹 탐색", "video": "영상 시청",
    "game": "게임", "chat": "메신저", "media_edit": "편집 작업", "terminal": "터미널",
    "idle": "자리 비움", "unknown": "(알 수 없음)",
}
_BLOCK_LINE_MAX = 160


def format_segment_ko(seg: Segment, current: bool) -> str:
    """채팅 블록 한 줄. 현재 구간은 종료 시각 대신 '(지금)'. subject가 unknown이면 대상을 생략.
    메모가 있으면 subject 뒤에 '(메모: …)'를 붙인다(스펙 2026-09-08 observe-lookup §3-3) — 메모 몫을
    먼저 확보하고 남는 공간을 subject에 준다(메모가 subject보다 최근·구체적인 정보라 우선 보존).
    160자 절단은 subject+메모 부분만 자른다 — 시각·activity(head)와 '(지금)' 접미사(tail)는 항상 보존한다.
    메모 자체가 room을 넘으면 메모를 잘라 '…)'로 닫고 subject는 생략한다."""
    act = ACTIVITY_KO.get(seg.activity, ACTIVITY_KO["unknown"])
    if current:
        head = f"{seg.started_at:%H:%M}~ {act}"
        tail = " (지금)"
    else:
        head = f"{seg.started_at:%H:%M}~{seg.updated_at:%H:%M} {act}"
        tail = ""
    room = _BLOCK_LINE_MAX - len(head) - len(tail)
    if room <= 0:
        return head + tail
    subj = "" if seg.subject == UNKNOWN else f" — {seg.subject}"
    note_part = f" (메모: {seg.note})" if seg.note else ""
    if len(note_part) > room:
        prefix, closer = " (메모: ", "…)"
        if seg.note and room > len(prefix) + len(closer):
            note_part = prefix + seg.note[:room - len(prefix) - len(closer)] + closer
        else:
            note_part = ""
        subj = ""
    else:
        subj = subj[:room - len(note_part)]
    return head + subj + note_part + tail


class TimelineStore:
    """client_id → Timeline. 서버 프로세스 수명 동안 유지되어 클라 재접속을 넘긴다(스펙 quiet-observe §2).
    client_states와 달리 연결 종료 시 지우지 않는다. LRU 50."""

    MAX_CLIENTS = 50
    CURRENT_GRACE_SEC = 300              # 마지막 갱신이 이 안이면 현재 구간을 '(지금)'으로 표기

    def __init__(self, now_fn: Callable[[], datetime] = datetime.now):
        """now_fn: 새로 만드는 Timeline과 recent_block의 기준 시계(테스트에서 주입)."""
        self._now = now_fn
        self._timelines: "OrderedDict[str, Timeline]" = OrderedDict()

    def peek(self, client_id: str) -> Optional[Timeline]:
        """존재하면 돌려주고, 없으면 만들지 않는다 — LRU 갱신도 하지 않는다."""
        return self._timelines.get(client_id)

    def get(self, client_id: str) -> Timeline:
        """클라의 Timeline을 얻는다 — 없으면 새로 만들고, 있으면 LRU 최신으로. MAX_CLIENTS를 넘으면 가장 오래된 클라를 버린다."""
        tl = self._timelines.get(client_id)
        if tl is None:
            tl = Timeline(now_fn=self._now)
            self._timelines[client_id] = tl
            while len(self._timelines) > self.MAX_CLIENTS:
                self._timelines.popitem(last=False)
        else:
            self._timelines.move_to_end(client_id)
        return tl

    def put(self, client_id: str, timeline: Timeline) -> None:
        """이미 있는 Timeline 객체를 이 client_id로 등록한다(LRU 최신으로) — 핸들러가 state에 직접
        심긴 객체(테스트 등)를 저장소와 맞출 때 쓴다. get과 같은 LRU 상한을 지킨다."""
        self._timelines[client_id] = timeline
        self._timelines.move_to_end(client_id)
        while len(self._timelines) > self.MAX_CLIENTS:
            self._timelines.popitem(last=False)

    def clear(self) -> None:
        """테스트용 — 저장된 타임라인을 모두 지운다."""
        self._timelines.clear()

    def recent_block(self, client_id: str, now: Optional[datetime] = None,
                     window_sec: int = 10800, limit: int = 8) -> str:
        """[최근 화면 활동] 블록 본문. updated_at이 창 안인 구간을 시간순으로 최대 limit개(현재 구간도 창 밖이면
        제외 — 리얼톡을 끈 뒤 오래된 활동이 붙지 않게, 최종 리뷰 반영). 현재 구간은 마지막 갱신이
        CURRENT_GRACE_SEC 안일 때만 '(지금)'으로, 그보다 오래됐으면 종료 구간 형식으로 적는다.
        없거나 비면 빈 문자열(호출자는 블록을 넣지 않는다)."""
        tl = self._timelines.get(client_id)
        if tl is None:
            return ""
        segs = list(tl.segments)             # 관찰 스레드가 동시에 append할 수 있어 스냅샷을 뜬다
        if not segs:
            return ""
        now = now or self._now()
        cutoff = now - timedelta(seconds=window_sec)
        cur = segs[-1]
        chosen = [s for s in segs if s.updated_at >= cutoff][-limit:]
        grace = now - timedelta(seconds=self.CURRENT_GRACE_SEC)
        return "\n".join(
            format_segment_ko(s, current=(s is cur and s.updated_at >= grace)) for s in chosen)


timeline_store = TimelineStore()     # 모듈 전역 — 서버 프로세스 수명
