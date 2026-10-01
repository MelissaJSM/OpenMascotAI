// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.Routines.cs — JarvisHost의 예약 루틴 조각(보고서 F20 클라 몫, 조정자 결정 G20).
// ① chat 페이로드 jarvis.routine_defs — 저장 루틴 전부와 루틴별 needs_confirm(RoutineTools.NeedsConfirm, 실행 경로와 같은 사전 판정)을 만든다(RoutineDefs).
//    자비스가 꺼져 있으면 빈 목록(서버가 도구를 붙이지 않는다). ServerClient.SendChatPacket이 chat마다 읽는다.
// ② 알람·리마인더 만료(TimerTools.Service.RoutineDue)를 대기열(ScheduledRoutineQueue)에 넣고, 시작 조건(ScheduledRoutineQueue.CanStart — 도구 요청·
//    확인 패널이 없고 대화 턴 중이 아님, K10 검토 1)이 될 때 하나씩 RoutineTools.RunScheduledAsync로 돌린다. 도는 동안은 다른 도구 요청을 기다리게 한다
//    (_busy — 턴당 순차와 같은 규칙, 그 사이 서버 대기를 넘긴 요청은 JarvisToolRequestQueue가 실행하지 않고 닫는다). 5분 안에 시작하지 못했거나·
//    확인이 필요한 단계가 생겼거나·루틴이 없거나·자비스가 꺼졌거나·한 단계도 성공하지 못했으면 안내 말풍선(RoutineTools.ScheduledNotice →
//    PendingNoticeRunner, 사람 이름 없는 시스템 안내). 앱이 꺼져 있던 동안 지난 알람(만료 뒤 10분 넘음, RoutineMissed — G21)은 돌리지 않고 안내만.
//    결과는 로그창에도 한 줄.
// EN: Scheduled-routine slice of JarvisHost — builds jarvis.routine_defs for chat payloads, and runs routines attached to expired
//     alarms/reminders through RoutineTools.RunScheduledAsync once no tool call or confirm panel is active, with a notice bubble when skipped.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using UnityEngine;

namespace OpenMascotAI.JarvisHost
{
    /// <summary>JarvisHost의 예약 루틴 부분(partial, K10) — routine_defs 페이로드와 만료된 예약의 루틴 실행 대기열.</summary>
    public sealed partial class JarvisHost
    {
        /// <summary>실행을 기다리는 예약 루틴(최대 ScheduledRoutineQueue.WaitSec = 5분). 메인스레드에서만 만진다.</summary>
        readonly ScheduledRoutineQueue _scheduledRoutines = new ScheduledRoutineQueue();
        /// <summary>예약 루틴 하나가 도는 중인가(한 번에 하나).</summary>
        bool _scheduledRunning;
        /// <summary>예약 루틴 실행의 취소 — 종료(OnDestroy) 때만 취소한다(새 채팅은 예약 루틴을 끊지 않는다).</summary>
        readonly CancellationTokenSource _scheduledCts = new CancellationTokenSource();
        /// <summary>routine_defs 상한 로그를 같은 내용으로 chat마다 반복하지 않게 이미 남긴 줄을 기억한다(손으로 고친 routines.json에서만 생긴다).</summary>
        readonly HashSet<string> _routineDefsNotes = new HashSet<string>();

        /// <summary>
        /// chat 페이로드 jarvis.routine_defs(F20) — 저장 루틴 전부(상한 JarvisRoutineDefs.MaxRoutines·MaxSteps)와 루틴별 needs_confirm.
        /// 자비스가 꺼져 있거나 저장소가 없으면 빈 배열. 메인스레드(chat 전송)에서 부른다 — 판정은 위험 그룹 계산뿐이라 가볍다.
        /// </summary>
        public RoutineDefWire[] RoutineDefs
        {
            get
            {
                var s = Settings;
                if (s == null || !s.enabled || _routines == null) return new RoutineDefWire[0];
                try
                {
                    return JarvisRoutineDefs.Build(_routines.All, r => RoutineTools.NeedsConfirm(r, this, _dispatcher, Registry), line =>
                    {
                        if (_routineDefsNotes.Add(line)) DebugLog.Verbose(line);
                    });
                }
                catch (Exception e)
                {
                    DebugLog.Verbose("[JARVIS] 루틴 정의를 만들지 못함 — 빈 목록으로 보냄(서버가 예약을 거부한다): " + e.Message);   // loc-ignore 진단 로그
                    return new RoutineDefWire[0];
                }
            }
        }

        /// <summary>TimerTools.Service.RoutineDue — 만료된 예약의 루틴 이름을 대기열에 넣는다(메인스레드 Tick에서 온다).</summary>
        void OnRoutineDue(string name)
        {
            if (_shutdown) return;
            _scheduledRoutines.Add(name, Time.unscaledTime);
        }

        /// <summary>
        /// TimerTools.Service.RoutineMissed — 앱이 꺼져 있던 동안 지난 알람(만료 뒤 10분 넘음, G21)이라 루틴은 돌리지 않고 안내 말풍선만 띄운다.
        /// 알람 토스트·캐릭터 통보는 만료 감시가 이미 했다.
        /// </summary>
        void OnRoutineMissed(string name)
        {
            if (_shutdown || string.IsNullOrWhiteSpace(name)) return;
            var label = name.Trim();
            ReportScheduledRoutine(new ScheduledRoutineResult { Kind = ScheduledRoutineKind.Missed, Name = label,
                Report = $"'{label}' — 앱이 꺼져 있던 동안 지난 알람이라 실행하지 않음" });   // loc-ignore 진단 로그
        }

        /// <summary>
        /// Update마다 대기열 머리를 본다 — 시작 조건(ScheduledRoutineQueue.CanStart): 실행기 준비·도구 요청이 돌지 않음·확인 패널 없음·대화 턴 중이 아님
        /// (서버 응답을 기다리거나 말하는 중이면 미룬다 — 대화 도중 끼어 돌면 그 턴의 tool_request가 루틴 뒤에 쌓여 서버가 timeout으로 넘어간다, K10 검토 1.
        /// 연결이 없으면 막지 않는다). 5분 안에 시작하지 못하면 실행하지 않고 안내 말풍선. 도는 동안 _busy를 세워 들어오는 도구 요청이 그 뒤를 기다리게 한다.
        /// </summary>
        void PumpScheduledRoutines()
        {
            if (_scheduledRoutines.Count == 0 || _shutdown || _scheduledRunning) return;
            bool connected = _server != null && _server.IsConnected;
            bool canStart = ScheduledRoutineQueue.CanStart(ready: _dispatcher != null, toolBusy: _busy, confirmOpen: HasPendingConfirm,
                                                           serverConnected: connected, serverSpeakingOrWaiting: connected && _server.IsSpeakingOrWaiting);
            var pick = _scheduledRoutines.Next(Time.unscaledTime, canStart);
            if (pick.Kind == ScheduledPickKind.Expired)
            {
                ReportScheduledRoutine(new ScheduledRoutineResult { Kind = ScheduledRoutineKind.Expired, Name = pick.Name,
                    Report = $"'{pick.Name}' — 대화나 다른 작업이 5분 넘게 이어져 실행하지 않음" });   // loc-ignore 진단 로그
                return;
            }
            if (pick.Kind != ScheduledPickKind.Start) return;
            _scheduledRunning = true;
            _busy = true;
            _ = RunScheduledRoutine(pick.Name);
        }

        /// <summary>예약 루틴 하나를 돌리고, 결과 보고·busy 해제·다음 도구 요청 펌프를 메인스레드로 되돌려 처리한다.</summary>
        async Task RunScheduledRoutine(string name)
        {
            ScheduledRoutineResult result;
            try { result = await RoutineTools.RunScheduledAsync(name, this, _scheduledCts.Token, _routines, _dispatcher, Registry).ConfigureAwait(false); }
            catch (OperationCanceledException) { result = null; }   // 종료 중
            catch (Exception e)
            {
                result = new ScheduledRoutineResult { Kind = ScheduledRoutineKind.NotReady, Name = name, Report = $"'{name}' 실행 중 예외: {e.Message}" };   // loc-ignore 진단 로그
            }
            Post(() =>
            {
                _scheduledRunning = false;
                _busy = false;
                if (result != null) ReportScheduledRoutine(result);
                PumpPending();
            });
        }

        /// <summary>결과를 로그창에 한 줄 남기고(자비스 실행 로그 표시 설정을 따른다), 돌리지 못했으면 안내 말풍선을 대기열에 넣는다.</summary>
        void ReportScheduledRoutine(ScheduledRoutineResult r)
        {
            Log("[JARVIS] 예약 루틴 " + r.Report);   // loc-ignore 진단 로그
            var notice = RoutineTools.ScheduledNotice(r);
            if (notice != null) OpenMascotAI.GUI.Widgets.PendingNoticeRunner.Queue.EnqueueRepeatable(notice);
        }
    }
}
