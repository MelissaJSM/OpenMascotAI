// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.Pump.cs — JarvisHost의 요청 큐·펌프 조각.
// ServerClient.Jarvis → HandleToolRequest로 들어온 tool_request를 한 번에 하나씩 디스패처에 돌리고(PumpPending/RunOne — 서버 대기를 넘긴 요청은
// 실행하지 않고 timeout으로 닫는다, JarvisToolRequestQueue),
// 새 채팅 인터럽트(CancelPending), IJarvisHost.Log/ShowToast/AnnounceTimer, Update에서 도는 타이머 알림·예약 종료 펌프.
// EN: JarvisHost partial: the per-turn tool_request queue and its cancellation, log/toast/timer-announce host
//     services, and the Update-driven pumps for deferred announcements and scheduled quit/restart.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Capture;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Native;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Tray;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.JarvisHost
{
    /// <summary>JarvisHost의 대기열·알림 pump 부분(partial, 2026-09-17 T6) — tool_request 처리 큐(HandleToolRequest/PumpPending/RunOne/CancelPending), 로그, 트레이 알림·타이머 알림·예약 종료 pump.</summary>
    public sealed partial class JarvisHost
    {
        // ── tool_request 처리 ────────────────────────────────────────────────
        /// <summary>
        /// 서버 tool_request 진입점(메인스레드, ServerClient.Jarvis가 부른다). 큐에 넣고 비어 있으면 곧바로 돌린다.
        /// done은 반드시 한 번 메인스레드에서 불린다 — 호스트 미준비·자비스 OFF면 즉시 실패 결과로.
        /// </summary>
        public void HandleToolRequest(ToolRequestMsg req, Action<ToolResultPayload> done)
        {
            if (_dispatcher == null) { done(ToolResultPayload.Failure(req.call_id, "client_not_ready")); return; }
            // 자비스가 꺼져 있으면 큐에 넣지도 않는다(디스패처도 한 번 더 본다 — 이중 방어).
            var s0 = Settings;
            if (s0 == null || !s0.enabled) { done(ToolResultPayload.Failure(req.call_id, "jarvis_disabled", "자비스 모드가 꺼져 있어요")); return; }   // loc-ignore 도구 결과(LLM 전용)
            _pending.Add(req, done, Time.unscaledTime);   // 받은 시각 — 앞의 일이 길어져 서버 대기를 넘기면 실행하지 않는다(K10 검토 1)
            PumpPending();
        }

        /// <summary>
        /// 진행 중인 요청이 없으면 큐에서 하나 꺼내 시작한다(메인스레드). 요청마다 새 CTS를 만들어 인터럽트가 그 건만 취소하게 한다.
        /// 앞의 일(예약 루틴·긴 도구) 뒤에 쌓여 서버 대기 시간을 넘긴 요청은 실행하지 않고 timeout으로 닫는다 — 서버는 이미 "실패"로 보고 턴을 이어 갔으므로
        /// 뒤늦게 실행하면 모델이 실패라고 말한 동작이 턴 뒤에 일어난다(부록 S14 ①, K10 검토 1).
        /// </summary>
        void PumpPending()
        {
            if (_busy || _pending.Count == 0) return;
            if (!_pending.TryTake(Time.unscaledTime, Settings, out var req, out var done,
                    (r, waited) => Log($"[JARVIS] 서버가 기다리는 시간을 넘긴 요청이라 실행하지 않음: {r?.name} ({waited:0}초 대기)"))) return;   // loc-ignore 진단 로그
            _busy = true;
            _currentCts = new CancellationTokenSource();
            var cts = _currentCts;
            _ = RunOne(req, done, cts);
        }

        /// <summary>요청 1건을 디스패처에 돌리고, 결과 콜백·busy 해제·다음 건 펌프를 메인스레드로 되돌려 처리한다. 종료 중이면 CTS만 정리.</summary>
        async Task RunOne(ToolRequestMsg req, Action<ToolResultPayload> done, CancellationTokenSource cts)
        {
            ToolResultPayload result;
            try { result = await _dispatcher.HandleAsync(req, cts.Token).ConfigureAwait(false); }
            catch (Exception e) { result = ToolResultPayload.Failure(req.call_id, "exception: " + e.Message); }
            Post(() =>
            {
                _busy = false;
                if (_currentCts == cts) _currentCts = null;
                cts.Dispose();
                try { done(result); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] done 콜백 실패: " + e.Message); }
                PumpPending();
            }, () => { try { cts.Dispose(); } catch (Exception) { } });
        }

        /// <summary>새 채팅 인터럽트 — 확인 패널 닫기 + 진행 중/대기 중 요청 전부 superseded.</summary>
        public void CancelPending(string reason)
        {
            _confirmMicPending = false;
            _confirmMicOpen = false;
            _dispatcher?.ResetTurnGuards();   // 새 채팅·취소 — 읽기→반출 턴 표식 초기화(부록 S13)
            // _currentCts를 먼저 취소해야 진행 중 작업의 결과가 "superseded"로 결정적으로 끝난다(ConfirmAsync 콜백보다 먼저).
            try { _currentCts?.Cancel(); } catch { }
            if (_confirm != null && _confirm.IsOpen) _confirm.Answer(false);
            _pending.FailAll(reason);
        }

        /// <summary>IJarvisHost.Log — 설정 showInLog가 켜져 있을 때만 로그창에 남긴다(메인스레드 전용).</summary>
        public void Log(string line)
        {
            var s = Settings;
            // "숨김"은 정말로 출력 없음을 뜻한다 — Debug.Log도 로그 창 훅에 걸리므로 else 분기에서 호출하면 안 됨.
            if (s == null || s.showInLog) DebugLog.Verbose(line);
        }

        /// <summary>IJarvisHost.ShowToast — 트레이 풍선으로 띄운다(트레이가 없는 에디터에서는 로그로 대신). 실패해도 던지지 않는다.</summary>
        public void ShowToast(string title, string text)
        {
            try
            {
                // 트레이 서비스는 같은 호스트 오브젝트에 붙어 있다(UiRuntimeBootstrap.Tray) — 없으면 씬에서 한 번 찾는다.
                var tray = GetComponent<OpenMascotAI.Windows.Tray.TrayIconService>()
                           ?? FindFirstObjectByType<OpenMascotAI.Windows.Tray.TrayIconService>();
                if (tray != null) tray.ShowBalloon(title, text);
                else DebugLog.Verbose($"[JARVIS] 알림: {title} — {text}");   // 트레이 미설치(에디터)
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 알림 실패: " + e.Message); }
        }

        /// <summary>IJarvisHost.AnnounceTimer — 완성된 통보 문구를 재시도 큐에 넣는다(어느 스레드든). 5분 안에 서버가 한가해지지 않으면 버린다.</summary>
        public void AnnounceTimer(string text)
        {
            Post(() => _announce.Enqueue((text, Time.unscaledTime + 300f)));
        }

        /// <summary>Update마다 큐 머리를 본다 — 만료면 버리고, 서버·확인·도구가 모두 한가할 때만 하나를 notification 경로로 보낸다.</summary>
        void PumpAnnounce()
        {
            if (_announce.Count == 0 || _server == null) return;
            var (text, until) = _announce.Peek();
            if (Time.unscaledTime > until) { _announce.Dequeue(); return; }
            if (_server.IsBusyForNotification || HasPendingConfirm || _busy) return;
            _announce.Dequeue();
            // 문구는 TimerStore.DueAnnouncement가 이미 완성해 뒀다 — 여기서 다시 감싸지 않는다.
            _server.SendNotificationAlert("타이머", text, null);   // loc-ignore 서버(LLM)로 보내는 알림 필드
        }

        /// <summary>예약된 종료·재시작 실행 — 작별 인사가 나가기 시작한 뒤(또는 30초 상한).</summary>
        void PumpShutdown()
        {
            if (_shutdown || !_exit.IsPending) return;
            bool serverBusy = _server != null && _server.IsBusyForNotification;
            if (!_exit.ShouldFire(Time.unscaledTime, serverBusy, HasPendingConfirm, _busy)) return;
            var kind = _exit.Take();
            var hook = kind == JarvisShutdownKind.Restart ? s_restartHook : s_quitHook;
            Debug.Log($"[JarvisHost] 자비스 요청으로 {(kind == JarvisShutdownKind.Restart ? "재시작" : "종료")} 실행");
            try { hook?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 종료 경로 실패: " + e.Message); }
        }
    }
}
