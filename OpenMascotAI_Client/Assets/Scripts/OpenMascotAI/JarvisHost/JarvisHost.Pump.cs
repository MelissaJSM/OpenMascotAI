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
    public sealed partial class JarvisHost : MonoBehaviour, IJarvisHost
    {
        // ── tool_request 처리 ────────────────────────────────────────────────
        public void HandleToolRequest(ToolRequestMsg req, Action<ToolResultPayload> done)
        {
            if (_dispatcher == null) { done(ToolResultPayload.Failure(req.call_id, "client_not_ready")); return; }
            // 자비스가 꺼져 있으면 큐에 넣지도 않는다(디스패처도 한 번 더 본다 — 이중 방어).
            var s0 = Settings;
            if (s0 == null || !s0.enabled) { done(ToolResultPayload.Failure(req.call_id, "jarvis_disabled", "자비스 모드가 꺼져 있어요")); return; }   // loc-ignore 도구 결과(LLM 전용)
            _pending.Enqueue((req, done));
            PumpPending();
        }

        void PumpPending()
        {
            if (_busy || _pending.Count == 0) return;
            var (req, done) = _pending.Dequeue();
            _busy = true;
            _currentCts = new CancellationTokenSource();
            var cts = _currentCts;
            _ = RunOne(req, done, cts);
        }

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
            // _currentCts를 먼저 취소해야 진행 중 작업의 결과가 "superseded"로 결정적으로 끝난다(ConfirmAsync 콜백보다 먼저).
            try { _currentCts?.Cancel(); } catch { }
            if (_confirm != null && _confirm.IsOpen) _confirm.Answer(false);
            while (_pending.Count > 0)
            {
                var (req, done) = _pending.Dequeue();
                try { done(ToolResultPayload.Failure(req.call_id, reason)); } catch { }
            }
        }

        public void Log(string line)
        {
            var s = Settings;
            // "숨김"은 정말로 출력 없음을 뜻한다 — Debug.Log도 로그 창 훅에 걸리므로 else 분기에서 호출하면 안 됨.
            if (s == null || s.showInLog) DebugLog.Verbose(line);
        }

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

        public void AnnounceTimer(string text)
        {
            Post(() => _announce.Enqueue((text, Time.unscaledTime + 300f)));
        }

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
