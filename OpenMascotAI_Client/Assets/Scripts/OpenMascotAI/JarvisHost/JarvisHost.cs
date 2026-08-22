using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.JarvisHost
{
    /// <summary>
    /// IJarvisHost 구현(Assembly-CSharp 글루). ServerClient가 넘긴 tool_request를 디스패처로 돌리고 결과를 콜백한다.
    /// - 턴당 순차: 진행 중인 요청이 있으면 큐에 넣는다(서버도 한 번에 하나만 보낸다 — 이중 방어).
    /// - 새 채팅 인터럽트(ServerClient.ForceStopResponse) → CancelPending("superseded"): 확인 패널 닫고 대기 호출 취소.
    /// - 입력창/음성 "응/아니"(InputHandler) → TryAnswerPendingConfirm.
    /// - 타이머 알림은 ServerClient가 바쁘면 버리므로 idle까지 재시도 큐(1s, 최대 5분).
    /// 도구는 Bind에서 JarvisToolSet.CreateAll이 만든 목록을 레지스트리에 등록한다(등록 전 요청은 not_implemented).
    /// </summary>
    public sealed class JarvisHost : MonoBehaviour, IJarvisHost
    {
        public JarvisToolRegistry Registry { get; } = new JarvisToolRegistry();
        public JarvisExecutionLog ExecutionLog { get; } = new JarvisExecutionLog(20);
        JarvisDispatcher _dispatcher;
        JarvisConfirmPanel _confirm;
        ServerClient _server;
        readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        readonly Queue<(ToolRequestMsg req, Action<ToolResultPayload> done)> _pending = new Queue<(ToolRequestMsg, Action<ToolResultPayload>)>();
        CancellationTokenSource _currentCts; bool _busy;
        readonly Queue<(string label, float until)> _announce = new Queue<(string, float)>();
        string _dataDir;
        /// <summary>타이머·메모 영속 저장소 — Bind에서 만들고 도구들이 게터로 집어 간다(Update가 타이머 만료를 본다).</summary>
        OpenMascotAI.Jarvis.Tools.TimerTools.Service _timers;
        OpenMascotAI.Jarvis.Tools.NotesStore _notes;
        int _mainThreadId;
        bool _confirmAvailable;
        bool _shutdown;

        public JarvisSettings Settings => S.Current != null ? S.Current.jarvis : null;
        public string DataDir => _dataDir;
        public bool HasPendingConfirm => _confirm != null && _confirm.IsOpen;
        public bool IsBusy => _busy;

        public void Bind(ServerClient server, Transform dimmers)
        {
            if (_dispatcher != null) { Debug.LogWarning("[JarvisHost] Bind 중복 호출 무시"); return; }
            _server = server;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            _dispatcher = new JarvisDispatcher(Registry, this, ExecutionLog);
            _confirm = gameObject.AddComponent<JarvisConfirmPanel>();
            _confirmAvailable = _confirm.Build(dimmers);
            var root = Path.GetDirectoryName(S.FilePath ?? SettingsPaths.ResolveDefault()) ?? Application.persistentDataPath;
            _dataDir = Path.Combine(root, "Jarvis");
            try { Directory.CreateDirectory(_dataDir); } catch (Exception e) { Debug.LogWarning("[JarvisHost] 데이터 폴더 생성 실패: " + e.Message); }

            // 저장소는 도구 등록보다 먼저 — 등록 직후 첫 tool_request가 들어와도 not_ready가 나오지 않게.
            try
            {
                _timers = new OpenMascotAI.Jarvis.Tools.TimerTools.Service(_dataDir);
                _notes = new OpenMascotAI.Jarvis.Tools.NotesStore(Path.Combine(_dataDir, "Notes"));
            }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 타이머·메모 저장소 준비 실패: " + e.Message); }

            Registry.RegisterAll(OpenMascotAI.Jarvis.Tools.JarvisToolSet.CreateAll(JarvisPaths.Default(), () => _timers, () => _notes));
            Debug.Log($"[JarvisHost] 도구 {Registry.Count}개 등록");
        }

        void OnDestroy()
        {
            _shutdown = true;
            CancelPending("shutdown");
        }

        void Update()
        {
            while (_main.TryDequeue(out var a)) { try { a(); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] " + e); } }
            // 게임 시간 배속·일시정지와 무관하게 실제 시간으로 세야 한다.
            _timers?.Tick(Time.unscaledDeltaTime, this);
            PumpAnnounce();
        }

        // ── tool_request 처리 ────────────────────────────────────────────────
        public void HandleToolRequest(ToolRequestMsg req, Action<ToolResultPayload> done)
        {
            if (_dispatcher == null) { done(ToolResultPayload.Failure(req.call_id, "client_not_ready")); return; }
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
            _main.Enqueue(() =>
            {
                _busy = false;
                if (_currentCts == cts) _currentCts = null;
                cts.Dispose();
                try { done(result); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] done 콜백 실패: " + e.Message); }
                PumpPending();
            });
        }

        /// <summary>새 채팅 인터럽트 — 확인 패널 닫기 + 진행 중/대기 중 요청 전부 superseded.</summary>
        public void CancelPending(string reason)
        {
            // _currentCts를 먼저 취소해야 진행 중 작업의 결과가 "superseded"로 결정적으로 끝난다(ConfirmAsync 콜백보다 먼저).
            try { _currentCts?.Cancel(); } catch { }
            if (_confirm != null && _confirm.IsOpen) _confirm.Answer(false);
            while (_pending.Count > 0)
            {
                var (req, done) = _pending.Dequeue();
                try { done(ToolResultPayload.Failure(req.call_id, reason)); } catch { }
            }
        }

        /// <summary>입력창/음성 텍스트가 대기 중 확인의 답이면 소비하고 true.</summary>
        public bool TryAnswerPendingConfirm(string text)
        {
            if (_confirm == null || !_confirm.IsOpen) return false;
            var s = Settings; if (s == null || !s.textConfirm) return false;
            if (JarvisRiskPolicy.IsNegative(text)) { _confirm.Answer(false); return true; }
            if (JarvisRiskPolicy.IsAffirmative(text)) { _confirm.Answer(true); return true; }
            return false;
        }

        // ── IJarvisHost ──────────────────────────────────────────────────────
        public Task<T> RunOnMainAsync<T>(Func<T> fn)
        {
            if (_shutdown) return Task.FromCanceled<T>(new CancellationToken(true));
            // 이미 메인스레드면 곧바로 실행한다 — 큐에 넣으면 다음 Update까지 기다리게 되고,
            // 메인스레드가 결과를 블로킹 대기하는 경로에선 그대로 교착이다.
            if (Thread.CurrentThread.ManagedThreadId == _mainThreadId)
            {
                try { return Task.FromResult(fn()); } catch (Exception e) { return Task.FromException<T>(e); }
            }
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _main.Enqueue(() => { try { tcs.SetResult(fn()); } catch (Exception e) { tcs.SetException(e); } });
            return tcs.Task;
        }

        public Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct)
        {
            if (_shutdown) return Task.FromResult(false);
            if (!_confirmAvailable)
            {
                DebugLog.Verbose("[JARVIS] 확인 패널 없음 — 위험 작업 거부");
                return Task.FromResult(false);
            }
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _main.Enqueue(() =>
            {
                if (_confirm == null) { tcs.TrySetResult(false); return; }
                GameManager.Instance?.PanelManager?.ResponseTextProcess(req.Message, true);
                // 스펙 §5 — 음성으로 "응/아니"에 답할 수 있어야 한다. 한 턴 동안 마이크는 계속 눌려 있다
                // (InputHandler·StreamingSampleMic가 전송 직전 SuppressListening → PanelManager.ResponseTextEnd(true)에서만 Resume).
                // 확인 패널이 떠 있는 동안만 마이크를 되살리고, 답이 오면 곧바로 다시 눌러 턴의 나머지는 원래대로 둔다.
                ResumeMicForConfirm();
                _confirm.Show(req, yes =>
                {
                    SuppressMicAfterConfirm();
                    tcs.TrySetResult(yes);
                });
            });
            ct.Register(() => { _main.Enqueue(() => _confirm?.Answer(false)); tcs.TrySetCanceled(); });
            return tcs.Task;
        }

        /// <summary>확인 패널이 뜬 동안만 음성 인식을 되살린다(스펙 §5 — 음성 "응/아니"). 마이크가 꺼져 있으면 무해한 no-op.</summary>
        static void ResumeMicForConfirm()
        {
            try { GameManager.Instance?.StreamingSampleMic?.ResumeListening(); }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 중 마이크 복구 실패: " + e.Message); }
        }

        /// <summary>확인이 끝나면 턴의 나머지는 원래대로 억제 상태로 되돌린다(ResponseTextEnd(true)가 최종 해제).</summary>
        static void SuppressMicAfterConfirm()
        {
            try { GameManager.Instance?.StreamingSampleMic?.SuppressListening(); }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 후 마이크 억제 실패: " + e.Message); }
        }

        public void Log(string line)
        {
            var s = Settings;
            // "숨김"은 정말로 출력 없음을 뜻한다 — Debug.Log도 로그 창 훅에 걸리므로 else 분기에서 호출하면 안 됨.
            if (s == null || s.showInLog) DebugLog.Verbose(line);
        }

        public Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct)
            => Task.FromResult<string>(null);   // 플랜 ③(ScreenTools)에서 채운다

        public void ShowToast(string title, string text) { /* 플랜 ③ TrayIconService.ShowBalloon */ }

        public void AnnounceTimer(string label)
        {
            _main.Enqueue(() => _announce.Enqueue((label, Time.unscaledTime + 300f)));
        }

        void PumpAnnounce()
        {
            if (_announce.Count == 0 || _server == null) return;
            var (label, until) = _announce.Peek();
            if (Time.unscaledTime > until) { _announce.Dequeue(); return; }
            if (_server.IsBusyForNotification || HasPendingConfirm || _busy) return;
            _announce.Dequeue();
            _server.SendNotificationAlert("타이머", $"'{label}' 시간이 됐어요", null);
        }

        // Unity의 클립보드 API는 메인스레드 전용이다 — 클립보드 도구가 NeedsMainThread=true라 그대로 부를 수 있다.
        public string ClipboardGet()
        {
            try { return GUIUtility.systemCopyBuffer ?? ""; }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 클립보드 읽기 실패: " + e.Message); return ""; }
        }

        public void ClipboardSet(string text)
        {
            try { GUIUtility.systemCopyBuffer = text ?? ""; }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 클립보드 쓰기 실패: " + e.Message); }
        }

        public string MascotCommand(string action, string value) => null;   // 플랜 ③ SelfTools
        public string MascotStatus() => "";                                  // 플랜 ③
    }
}
