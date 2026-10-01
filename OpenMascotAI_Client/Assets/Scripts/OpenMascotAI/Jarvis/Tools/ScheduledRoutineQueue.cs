// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ScheduledRoutineQueue.cs
// 만료된 알람·리마인더의 루틴(보고서 F20) 실행 대기열과 시작 조건(K10 검토 1) — JarvisHost.Routines가 Update마다 Next로 머리를 본다.
// 시작 조건(CanStart): 실행기 준비 + 도구 요청이 돌지 않음 + 확인 패널 없음 + 대화 턴 중이 아님(서버 응답을 기다리거나 말하는 중 — 연결이 없으면 막지 않는다).
// 대화 턴 도중(도구 호출 사이)에 끼어 돌면 그 턴의 tool_request가 루틴 뒤에 쌓여 서버가 timeout으로 넘어가기 때문이다.
// 시작하지 못한 채 WaitSec(5분 — 타이머 통보 대기열과 같다)을 넘기면 실행하지 않고 꺼내 호스트가 안내 말풍선을 띄운다(Expired). 메인스레드 전용. 순수.
// EN: Queue + start gate for routines attached to expired alarms: waits while a conversation turn, tool call or confirm panel is active
//     (never blocked when disconnected) and gives up after five minutes. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>대기열 머리를 본 결과의 종류.</summary>
    public enum ScheduledPickKind
    {
        /// <summary>비었거나 아직 시작할 수 없다(기다린다).</summary>
        None,
        /// <summary>지금 시작한다.</summary>
        Start,
        /// <summary>기다린 시간이 넘어 실행하지 않고 꺼냈다(안내 말풍선).</summary>
        Expired,
    }

    /// <summary>대기열 머리를 본 결과 — 종류와 루틴 이름.</summary>
    public readonly struct ScheduledPick
    {
        /// <summary>결과 종류.</summary>
        public readonly ScheduledPickKind Kind;
        /// <summary>루틴 이름(None이면 null).</summary>
        public readonly string Name;
        /// <summary>결과 하나.</summary>
        public ScheduledPick(ScheduledPickKind kind, string name) { Kind = kind; Name = name; }
    }

    /// <summary>예약 루틴 대기열(들어온 순서) — (이름, 포기 시각).</summary>
    public sealed class ScheduledRoutineQueue
    {
        /// <summary>시작 기회를 기다리는 최대 시간(초) — 타이머 통보 대기열(JarvisHost.PumpAnnounce)과 같은 5분.</summary>
        public const float WaitSec = 300f;

        readonly Queue<(string name, float until)> _q = new Queue<(string, float)>();

        /// <summary>기다리는 루틴 수.</summary>
        public int Count => _q.Count;

        /// <summary>루틴 이름을 넣는다(앞뒤 공백 제거, 빈 이름은 무시). now는 단조 시각(초).</summary>
        public void Add(string name, float now)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            _q.Enqueue((name.Trim(), now + WaitSec));
        }

        /// <summary>전부 버린다(종료).</summary>
        public void Clear() => _q.Clear();

        /// <summary>
        /// 머리를 본다 — 기다린 시간이 넘었으면 시작 조건과 무관하게 꺼내 Expired, 아니면 시작할 수 있을 때만 꺼내 Start, 그 밖에는 None(그대로 둔다).
        /// </summary>
        public ScheduledPick Next(float now, bool canStart)
        {
            if (_q.Count == 0) return default;
            var (name, until) = _q.Peek();
            if (now > until) { _q.Dequeue(); return new ScheduledPick(ScheduledPickKind.Expired, name); }
            if (!canStart) return default;
            _q.Dequeue();
            return new ScheduledPick(ScheduledPickKind.Start, name);
        }

        /// <summary>
        /// 예약 루틴을 지금 시작해도 되는가 — 실행기 준비, 도구 요청이 돌지 않음, 확인 패널 없음, 대화 턴 중이 아님(서버에 연결돼 있고 응답을 기다리거나
        /// 말하는 중이면 기다린다 — 연결이 없으면 대화가 있을 수 없어 막지 않는다).
        /// </summary>
        public static bool CanStart(bool ready, bool toolBusy, bool confirmOpen, bool serverConnected, bool serverSpeakingOrWaiting)
            => ready && !toolBusy && !confirmOpen && !(serverConnected && serverSpeakingOrWaiting);
    }
}
