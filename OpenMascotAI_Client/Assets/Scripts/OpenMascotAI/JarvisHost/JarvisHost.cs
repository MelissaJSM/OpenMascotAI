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
        /// <summary>세션 되돌리기 저널(스펙 2026-09-11 §3) — 디스패처가 채우고 undo_last가 꺼낸다. 재시작하면 비어 있다.</summary>
        public JarvisUndoJournal UndoJournal { get; } = new JarvisUndoJournal(20);
        /// <summary>세션 최근 실행 기록 — "방금 한 것들을 루틴으로 저장"의 원천(루틴 스펙 §3.2).</summary>
        public JarvisRecentCalls RecentCalls { get; } = new JarvisRecentCalls(20);
        /// <summary>"다시 묻지 않기"로 기억한 허용(DataDir/confirm_allow.json) — 디스패처가 확인 생략·추가에 쓰고, 설정 탭이 건수·지우기를 보인다.</summary>
        public JarvisConfirmAllow ConfirmAllow { get; private set; }
        OpenMascotAI.Jarvis.Tools.RoutineStore _routines;
        /// <summary>사용자 별칭 이름(chat 페이로드용) — sites=true면 URL 별칭, false면 앱 별칭.</summary>
        public string[] AliasNames(bool sites)
        {
            try { return OpenMascotAI.Jarvis.Tools.UserAliases.Names(sites).ToArray(); }
            catch (Exception) { return new string[0]; }
        }

        /// <summary>저장된 루틴 이름(chat 페이로드용) — 저장소가 아직 없으면 빈 배열.</summary>
        public string[] RoutineNames
        {
            get
            {
                try
                {
                    var all = _routines?.All;
                    if (all == null || all.Count == 0) return new string[0];
                    var names = new string[all.Count];
                    for (int i = 0; i < all.Count; i++) names[i] = all[i].Name;
                    return names;
                }
                catch (Exception) { return new string[0]; }
            }
        }
        JarvisDispatcher _dispatcher;
        JarvisConfirmPanel _confirm;
        ServerClient _server;
        /// <summary>메인스레드 작업 큐 — 종료(OnDestroy) 때 남은 항목을 실행 대신 취소로 정리하려고 짝을 함께 담는다.</summary>
        readonly ConcurrentQueue<(Action run, Action cancel)> _main = new ConcurrentQueue<(Action, Action)>();
        /// <summary>Update 예외를 종류당 한 번만 남기기 위한 집합(매 프레임 같은 줄로 로그를 채우지 않는다).</summary>
        readonly HashSet<string> _loggedUpdateErrors = new HashSet<string>();
        readonly Queue<(ToolRequestMsg req, Action<ToolResultPayload> done)> _pending = new Queue<(ToolRequestMsg, Action<ToolResultPayload>)>();
        CancellationTokenSource _currentCts; bool _busy;
        readonly Queue<(string label, float until)> _announce = new Queue<(string, float)>();
        string _dataDir;
        /// <summary>타이머·메모 영속 저장소 — Bind에서 만들고 도구들이 게터로 집어 간다(Update가 타이머 만료를 본다).</summary>
        OpenMascotAI.Jarvis.Tools.TimerTools.Service _timers;
        OpenMascotAI.Jarvis.Tools.NotesStore _notes;
        int _mainThreadId;
        bool _confirmAvailable;
        /// <summary>confirm 패널이 떴지만 한마디 오디오가 아직 재생 중 — 재생이 끝난 뒤 마이크를 되살린다(자기 목소리 에코 방지, 스펙 2026-09-02 §5-5).</summary>
        bool _confirmMicPending;
        /// <summary>confirm 대기 중 현재 마이크를 열어 둔 상태 — 다음 문장이 재생되면(StreamPlaybackLoop이 Suppress) 다시 닫힌 것으로 보고, 끝나면 또 연다.</summary>
        bool _confirmMicOpen;
        bool _shutdown;
        /// <summary>`mascot quit`/`restart` 예약 — 도구는 예약만 하고 곧바로 결과를 돌려준다(앱이 죽으면 보고할 수단이 없다).</summary>
        readonly JarvisShutdownSchedule _exit = new JarvisShutdownSchedule();

        /// <summary>
        /// 실제 종료·재시작 경로 — 트레이 메뉴의 액션을 그대로 꽂아 쓴다(UiRuntimeBootstrap.InstallTray가 등록).
        /// 종료 절차(재시작 시 새 프로세스 기동 성공 확인 → ProgramShutdown.QuitGame(true) → 창 스타일 복원)를
        /// 여기서 다시 구현하면 두 경로가 갈라진다. 등록이 없으면(에디터·트레이 미설치) 예약하지 않고 null을
        /// 돌려줘 도구가 not_supported로 보고한다 — 되는 척하지 않는다.
        /// </summary>
        static Action s_restartHook, s_quitHook;

        /// <summary>트레이 배선이 설치 시 1회 등록한다. 씬 재로드(재부팅)로 다시 불려도 최신 델리게이트로 덮어쓴다.</summary>
        public static void SetShutdownHooks(Action restart, Action quit) { s_restartHook = restart; s_quitHook = quit; }

        public JarvisSettings Settings => S.Current != null ? S.Current.jarvis : null;
        public string DataDir => _dataDir;
        public bool HasPendingConfirm => _confirm != null && _confirm.IsOpen;
        public bool IsBusy => _busy;

        public void Bind(ServerClient server, Transform dimmers)
        {
            if (_dispatcher != null) { Debug.LogWarning("[JarvisHost] Bind 중복 호출 무시"); return; }
            _server = server;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            var root = Path.GetDirectoryName(S.FilePath ?? SettingsPaths.ResolveDefault()) ?? Application.persistentDataPath;
            _dataDir = Path.Combine(root, "Jarvis");
            try { Directory.CreateDirectory(_dataDir); } catch (Exception e) { Debug.LogWarning("[JarvisHost] 데이터 폴더 생성 실패: " + e.Message); }
            // 확인 기억 목록은 디스패처 생성자 인자라 데이터 폴더 다음, 디스패처 전에 만든다.
            try { ConfirmAllow = new JarvisConfirmAllow(Path.Combine(_dataDir, "confirm_allow.json")); }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 확인 기억 목록 준비 실패: " + e.Message); ConfirmAllow = null; }
            _dispatcher = new JarvisDispatcher(Registry, this, ExecutionLog, UndoJournal, RecentCalls, ConfirmAllow);
            _confirm = gameObject.AddComponent<JarvisConfirmPanel>();
            _confirmAvailable = _confirm.Build(dimmers);
            // 사용자 별칭(aliases.txt) — 도구 등록 전에 초기화해야 첫 tool_request부터 반영된다
            OpenMascotAI.Jarvis.Tools.UserAliases.Initialize(_dataDir);

            // 저장소는 도구 등록보다 먼저 — 등록 직후 첫 tool_request가 들어와도 not_ready가 나오지 않게.
            try
            {
                _timers = new OpenMascotAI.Jarvis.Tools.TimerTools.Service(_dataDir);
                _notes = new OpenMascotAI.Jarvis.Tools.NotesStore(Path.Combine(_dataDir, "Notes"));
                _routines = new OpenMascotAI.Jarvis.Tools.RoutineStore(Path.Combine(_dataDir, "routines.json"));
            }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 타이머·메모 저장소 준비 실패: " + e.Message); }

            Registry.RegisterAll(OpenMascotAI.Jarvis.Tools.JarvisToolSet.CreateAll(JarvisPaths.Default(), () => _timers, () => _notes, () => UndoJournal,
                                                                                    () => _routines, () => RecentCalls, () => _dispatcher, () => Registry));
            Debug.Log($"[JarvisHost] 도구 {Registry.Count}개 등록");

            ApplyFileIndexSettings();   // 파일 이름 색인 — 설정(범위·감시)대로 기동
        }

        // 마지막으로 적용한 색인 설정 — 설정 확인 커밋 때 바뀐 경우에만 재기동한다(색인 재구축은 무겁다).
        (bool on, bool drives, bool watch)? _fileIndexApplied;

        /// <summary>
        /// 파일 색인을 현재 설정(jarvis.fileIndex*)대로 (재)기동 — Bind와 설정 커밋
        /// (UiRuntimeBootstrap.WireJarvis가 SettingsCommitted에 연결)에서 부른다.
        /// 기본 범위 = 내 폴더(프로필) 전체, 토글 시 모든 드라이브(범위 2단 단순화 — 2026-08-28 피드백).
        /// </summary>
        public void ApplyFileIndexSettings()
        {
            var j = Settings; if (j == null) return;
            var key = (j.fileIndexOn, j.fileIndexAllDrives, j.fileIndexWatch);
            if (_fileIndexApplied == key) return;
            _fileIndexApplied = key;
            if (!j.fileIndexOn)
            {
                OpenMascotAI.Jarvis.Tools.FileIndex.Start(null);   // 중지 + 비활성(검색은 실시간 열거 폴백)
                Debug.Log("[JarvisHost] 파일 색인 꺼짐 — find_files는 실시간 열거만 사용");
                return;
            }
            var roots = j.fileIndexAllDrives
                ? OpenMascotAI.Jarvis.Tools.FileIndex.DriveRoots()
                : OpenMascotAI.Jarvis.Tools.FileIndex.ProfileRoots();
            OpenMascotAI.Jarvis.Tools.FileIndex.Start(_dataDir, roots, Debug.Log, watch: j.fileIndexWatch);
        }

        void OnDestroy()
        {
            OpenMascotAI.Jarvis.Tools.FileIndex.Stop();   // 감시 해제 + 미저장 색인 캐시 저장
            _shutdown = true;
            _exit.Cancel();          // 예약된 종료는 이 호스트와 함께 사라진다(씬 재로드 뒤 뒤늦게 터지지 않게)
            CancelPending("shutdown");
            // 큐에 남은 메인스레드 작업은 다시 실행될 기회가 없다 — 기다리는 쪽(TaskCompletionSource)을
            // 전부 풀어 주지 않으면 await가 영원히 매달린다.
            while (_main.TryDequeue(out var item)) { try { item.cancel?.Invoke(); } catch (Exception) { } }
            try { _currentCts?.Dispose(); } catch (Exception) { }
            _currentCts = null;
        }

        /// <summary>메인스레드 큐에 넣기 — cancel은 종료 때 run 대신 불린다(대기 중인 TCS 해제용).</summary>
        void Post(Action run, Action cancel = null) => _main.Enqueue((run, cancel));

        void Update()
        {
            while (_main.TryDequeue(out var item)) { try { item.run(); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] " + e); } }
            // 타이머 만료·알림 펌프가 한 번 던졌다고 Update 전체가 멈추면 안 된다(같은 예외는 한 번만 기록).
            // 게임 시간 배속·일시정지와 무관하게 실제 시간으로 세야 한다.
            try { _timers?.Tick(Time.unscaledDeltaTime, this); } catch (Exception e) { LogUpdateError("timer", e); }
            try { PumpConfirmMic(); } catch (Exception e) { LogUpdateError("confirm-mic", e); }
            try { PumpAnnounce(); } catch (Exception e) { LogUpdateError("announce", e); }
            try { PumpShutdown(); } catch (Exception e) { LogUpdateError("shutdown", e); }
        }

        void LogUpdateError(string where, Exception e)
        {
            var key = where + ":" + e.GetType().FullName;
            if (_loggedUpdateErrors.Add(key)) DebugLog.Verbose($"[JarvisHost] Update({where}) 예외: {e}");
        }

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
            Post(() => { try { tcs.TrySetResult(fn()); } catch (Exception e) { tcs.TrySetException(e); } },
                 () => tcs.TrySetCanceled());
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
            Post(() =>
            {
                if (_confirm == null) { tcs.TrySetResult(false); return; }
                // mascot hide로 창이 숨겨져 있으면 확인 패널도 안 보인다 — 물어보기 전에 창을 되살린다.
                EnsureWindowVisible();
                GameManager.Instance?.PanelManager?.ShowTransientStatus(req.Message);     // 다음 문장이 오면 교체되는 일시 상태 (C2)
                // 스펙 §5 — 음성으로 "응/아니"에 답할 수 있어야 한다. 단, 도구 호출 전 한마디가 아직 재생 중이면
                // 자기 목소리가 마이크로 들어가 일반 채팅으로 전송돼 이 턴을 스스로 취소한다(C3) —
                // 재생이 끝난 뒤에 되살린다(PumpConfirmMic).
                _confirmMicPending = true;
                _confirm.Show(req, yes =>
                {
                    _confirmMicPending = false;
                    _confirmMicOpen = false;
                    SuppressMicAfterConfirm();
                    tcs.TrySetResult(yes);
                });
            }, () => tcs.TrySetResult(false));
            ct.Register(() => { Post(() => _confirm?.Answer(false)); tcs.TrySetCanceled(); });
            // 워치독 — 패널이 어떤 이유로든(코루틴 중단·오브젝트 비활성) 카운트다운을 끝내지 못해도
            // 대기 시간 + 5초면 아니오로 닫는다. 도구 하나가 턴을 영원히 잡고 있으면 안 된다.
            _ = ConfirmWatchdog(tcs, req, Mathf.Max(1, req.WaitSec), ct);
            return tcs.Task;
        }

        /// <summary>
        /// 확인 대기 감시 — 대기 시간 + 5초가 지나도 답이 없으면 패널을 닫고 아니오로 끝낸다.
        /// 사용자가 거부한 것이 아니라 시간이 초과된 것이므로 ConfirmRequest.TimedOut을 세워
        /// 디스패처가 denied_by_user 대신 confirm_timeout으로 보고하게 한다(패널 자체 카운트다운과 같은 결론).
        /// 플래그는 tcs를 끝내기 전에 직접 세운다 — Post는 다음 Update라 디스패처가 먼저 읽을 수 있다.
        /// </summary>
        async Task ConfirmWatchdog(TaskCompletionSource<bool> tcs, ConfirmRequest req, int waitSec, CancellationToken ct)
        {
            try { await Task.Delay((waitSec + 5) * 1000, ct).ConfigureAwait(false); }
            catch (Exception) { return; }   // 취소(인터럽트)는 ct.Register가 이미 처리한다
            if (tcs.Task.IsCompleted) return;
            if (req != null) req.TimedOut = true;
            Post(() => _confirm?.AnswerTimeout());
            tcs.TrySetResult(false);
        }

        /// <summary>숨김(mascot hide) 상태면 창을 다시 보이게 한다 — 보이지 않는 확인 패널에는 답할 수 없다.</summary>
        static void EnsureWindowVisible()
        {
            try
            {
                var app = GameManager.Instance != null ? GameManager.Instance.TransparentApp : null;
                var hwnd = app != null ? app.HWnd : IntPtr.Zero;
                if (hwnd == IntPtr.Zero || Win32.IsWindowVisible(hwnd)) return;
                Win32.ShowWindow(hwnd, Win32.SW_SHOW);
                Win32.SetForegroundWindow(hwnd);
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 전 창 복구 실패: " + e.Message); }
        }

        /// <summary>confirm 대기 중 마이크 부활 — 스피커에서 한마디가 끝난 뒤 1회. 패널이 닫혔으면 취소.</summary>
        void PumpConfirmMic()
        {
            if (!_confirmMicPending) return;
            if (!HasPendingConfirm) { _confirmMicPending = false; _confirmMicOpen = false; return; }
            var src = GameManager.Instance != null ? GameManager.Instance.AudioSource : null;
            bool playing = src != null && src.isPlaying;
            if (playing) { _confirmMicOpen = false; return; }   // 말하는 중 — 재생 시작 시 StreamPlaybackLoop이 이미 Suppress했다(에코 방지)
            if (_confirmMicOpen) return;
            // 문장 사이 공백·재생 종료마다 다시 연다 — 도구 호출 전 한마디가 여러 문장이어도 음성 "응/아니"가 계속 통한다(리뷰 2026-09-02)
            _confirmMicOpen = true;
            ResumeMicForConfirm();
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

        /// <summary>캡처 이미지 긴 변 상한 — 서버 비전 모델이 보기에 충분하고, 업로드·인코딩도 가볍다.</summary>
        const int CaptureMaxSide = 1280;
        const int CaptureJpegQuality = 80;

        public async Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            var jpeg = await CaptureScreenJpegAsync(monitor, windowTitle, ct).ConfigureAwait(false);
            if (jpeg == null || jpeg.Length == 0 || _server == null || _shutdown) return null;
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (ct.Register(() => tcs.TrySetResult(null)))
            {
                // 업로드는 코루틴(UnityWebRequest)이라 메인스레드에서 시작해야 한다.
                Post(() =>
                {
                    try { _server.UploadImage(jpeg, id => tcs.TrySetResult(id)); }
                    catch (Exception e) { DebugLog.Verbose("[JarvisHost] 화면 업로드 시작 실패: " + e.Message); tcs.TrySetResult(null); }
                }, () => tcs.TrySetResult(null));
                return await tcs.Task.ConfigureAwait(false);
            }
        }

        /// <summary>창을 앞으로 꺼낸 뒤 복원 애니메이션·리페인트가 끝나길 기다리는 시간(ms).</summary>
        const int WindowSettleMs = 300;

        public async Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            IntPtr previousFront = IntPtr.Zero;
            if (!string.IsNullOrWhiteSpace(windowTitle))
            {
                // 최소화·뒤에 가린 창을 그대로 BitBlt하면 반쯤 그려진 화면이나 다른 창이 찍힌다 —
                // 복원·전면화 뒤 잠깐 기다렸다가 찍는다. 남의 창을 앞으로 꺼냈으니 찍고 나서 되돌린다.
                previousFront = await RunOnMainAsync(() => SafeForegroundWindow()).ConfigureAwait(false);
                if (!await RunOnMainAsync(() => BringWindowToFront(windowTitle)).ConfigureAwait(false)) return null;
                try { await Task.Delay(WindowSettleMs, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { RestoreForeground(previousFront); return null; }
            }
            var jpeg = await RunOnMainAsync(() => CaptureJpeg(monitor, windowTitle)).ConfigureAwait(false);
            RestoreForeground(previousFront);
            return jpeg;
        }

        static IntPtr SafeForegroundWindow()
        {
            try { return Win32.GetForegroundWindow(); } catch (Exception) { return IntPtr.Zero; }
        }

        /// <summary>캡처 때문에 앞으로 꺼낸 창을 원래 앞창으로 되돌린다(원래 창이 없거나 사라졌으면 아무것도 안 한다).</summary>
        void RestoreForeground(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || _shutdown) return;
            Post(() =>
            {
                try { if (Win32.IsWindowVisible(hwnd)) Win32.SetForegroundWindow(hwnd); }
                catch (Exception e) { DebugLog.Verbose("[JarvisHost] 캡처 후 앞창 복구 실패: " + e.Message); }
            });
        }

        /// <summary>메인스레드 전용 — 캡처 대상 창을 복원·전면화한다. 창을 못 찾으면 false.</summary>
        static bool BringWindowToFront(string windowTitle)
        {
            try
            {
                var w = OpenMascotAI.Jarvis.Tools.WindowQuery.Match(OpenMascotAI.Jarvis.Tools.WindowQuery.Live(), windowTitle);
                if (w == null) return false;
                if (w.Minimized) Win32.ShowWindow(w.Handle, Win32.SW_RESTORE);
                Win32.SetForegroundWindow(w.Handle);
                return true;
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 캡처 대상 창 전면화 실패: " + e.Message); return false; }
        }

        /// <summary>메인스레드 전용 — 창/모니터/주 화면을 GDI로 찍어 축소 후 JPEG 인코딩. 실패는 null.</summary>
        static byte[] CaptureJpeg(int monitor, string windowTitle)
        {
            Texture2D shot = null, scaled = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(windowTitle))
                {
                    var w = OpenMascotAI.Jarvis.Tools.WindowQuery.Match(OpenMascotAI.Jarvis.Tools.WindowQuery.Live(), windowTitle);
                    if (w == null) return null;
                    // 복원·전면화(BringWindowToFront) 뒤라 좌표가 달라졌을 수 있다 — 지금 좌표를 다시 읽는다.
                    var r = w.Rect;
                    if (Win32.GetWindowRect(w.Handle, out var live) && live.W > 0 && live.H > 0) r = live;
                    if (r.W <= 0 || r.H <= 0) return null;
                    shot = DesktopCapture.CaptureRegion(r.Left, r.Top, r.W, r.H);
                }
                else if (monitor >= 2)
                {
                    var mons = Win32.ListMonitors();
                    if (monitor > mons.Count) return null;
                    var b = mons[monitor - 1].Bounds;
                    shot = DesktopCapture.CaptureRegion(b.Left, b.Top, b.W, b.H);
                }
                else shot = DesktopCapture.CaptureFullPrimaryDisplay();

                if (shot == null) return null;
                var source = shot;
                if (Mathf.Max(shot.width, shot.height) > CaptureMaxSide)
                {
                    scaled = Downscale(shot, CaptureMaxSide);
                    if (scaled != null) source = scaled;
                }
                return source.EncodeToJPG(CaptureJpegQuality);
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 화면 캡처 실패: " + e.Message); return null; }
            finally
            {
                if (shot != null) Destroy(shot);
                if (scaled != null) Destroy(scaled);
            }
        }

        /// <summary>긴 변이 maxSide가 되도록 GPU에서 축소(Blit → ReadPixels). 실패하면 null(원본 그대로 쓴다).</summary>
        static Texture2D Downscale(Texture2D src, int maxSide)
        {
            float scale = (float)maxSide / Mathf.Max(src.width, src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(src.height * scale));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Texture2D dst = null;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                dst = new Texture2D(w, h, TextureFormat.RGB24, false);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                dst.Apply();
                return dst;
            }
            catch (Exception e)
            {
                // ReadPixels·Apply가 던지면 반쯤 만든 텍스처가 남는다 — 원본으로 되돌아가기 전에 지운다.
                if (dst != null) Destroy(dst);
                DebugLog.Verbose("[JarvisHost] 캡처 축소 실패: " + e.Message);
                return null;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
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

        // ── self 카테고리(SelfTools) — 전부 메인스레드에서 호출된다 ────────────
        /// <summary>마스코트 자기 제어. 모르는 action이면 null(도구가 NotSupported로 바꾼다).</summary>
        public string MascotCommand(string action, string value)
        {
            // 종료·재시작은 GameManager가 아니라 트레이 종료 경로를 쓴다 — 창·컨트롤러가 없어도 성립하므로 먼저 본다.
            var exitKind = JarvisShutdownSchedule.Parse(action);
            if (exitKind != JarvisShutdownKind.None) return ScheduleShutdown(exitKind);

            var gm = GameManager.Instance;
            if (gm == null) return null;
            var act = (action ?? "").Trim().ToLowerInvariant();
            try
            {
                switch (act)
                {
                    case "open_settings":
                        if (gm.SettingController == null) return null;
                        gm.SettingController.OnSettings();
                        return "설정 창을 열었어요";   // loc-ignore 도구 결과(LLM 전용)

                    case "open_tab":
                    {
                        if (gm.SettingController == null) return null;
                        if (!TryParseTab(value, out var tab)) return null;
                        gm.SettingController.OpenAtTab((int)tab);
                        return $"설정 창 '{tab}' 탭을 열었어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "open_log":
                        if (gm.LogController == null) return null;
                        gm.LogController.OnLogs();
                        return "로그 창을 열었어요";   // loc-ignore 도구 결과(LLM 전용)

                    case "toggle_observe":
                    {
                        if (gm.SettingController == null) return null;
                        bool want = WantOn(value, RuntimeState.IsRealTalk);
                        if (RuntimeState.IsRealTalk != want) gm.SettingController.OnClickRealTalk();
                        return "리얼톡(관찰) 모드를 " + (want ? "켰어요" : "껐어요");   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "toggle_think":
                    {
                        if (gm.ToggleManager == null) return null;
                        bool want = WantOn(value, RuntimeState.IsThink);
                        if (RuntimeState.IsThink != want) gm.ToggleManager.IsThink();
                        return "생각 모드를 " + (want ? "켰어요" : "껐어요");   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "hide":
                    case "show":
                    {
                        var hwnd = gm.TransparentApp != null ? gm.TransparentApp.HWnd : IntPtr.Zero;
                        if (hwnd == IntPtr.Zero) return null;
                        bool hide = act == "hide";
                        Win32.ShowWindow(hwnd, hide ? Win32.SW_HIDE : Win32.SW_SHOW);
                        return hide
                            ? "잠깐 숨을게요 — '보여줘'/'나와'라고 말하거나 트레이 메뉴의 '마스코트 보이기'로 다시 부르시면 돼요"   // loc-ignore 도구 결과(LLM 전용)
                            : "다시 나왔어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "set_character":
                        return SwitchCharacter(gm, value);

                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"[JarvisHost] mascot({act}) 실패: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// 종료·재시작 예약. 앱이 죽으면 도구 결과를 보고할 수 없으므로 **예약만 하고 즉시** 문장을 돌려준다 —
        /// 모델은 이 말을 받아 작별 인사를 하고, 실제 종료는 그 인사가 나간 뒤 Update(PumpShutdown)가 실행한다.
        /// 이미 예약돼 있으면 다시 예약하지 않는다(같은 턴에 두 번 부르면 종료가 앞당겨질 뿐이다).
        /// </summary>
        string ScheduleShutdown(JarvisShutdownKind kind)
        {
            var hook = kind == JarvisShutdownKind.Restart ? s_restartHook : s_quitHook;
            if (hook == null) return null;                    // 트레이 미설치 — 도구가 not_supported로 보고한다
            if (_exit.IsPending) return JarvisShutdownSchedule.AlreadyReply;
            if (!_exit.Schedule(kind, Time.unscaledTime)) return JarvisShutdownSchedule.AlreadyReply;
            return JarvisShutdownSchedule.ReplyFor(kind);
        }

        public string MascotStatus()
        {
            var gm = GameManager.Instance;
            string character = gm != null && gm.CharacterHost != null && gm.CharacterHost.Current != null
                ? gm.CharacterHost.Current.Id : "(없음)";   // loc-ignore 도구 결과(LLM 전용)
            bool connected = _server != null && _server.IsConnected;
            return $"리얼톡(관찰): {(RuntimeState.IsRealTalk ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"생각 모드: {(RuntimeState.IsThink ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"캐릭터: {character}, 서버: {(connected ? "연결됨" : "끊김")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"도구: {Registry.Count}개";   // loc-ignore 도구 결과(LLM 전용)
        }

        /// <summary>"on"/"true"/"켜기" 등은 켜기, "off"/"false"/"끄기"는 끄기, 값이 없으면 현재 상태를 뒤집는다.</summary>
        static bool WantOn(string value, bool current)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            if (v.Length == 0) return !current;
            if (v == "on" || v == "true" || v == "1" || v == "yes" || v.StartsWith("켜")) return true;   // loc-ignore 입력 값 매칭
            if (v == "off" || v == "false" || v == "0" || v == "no" || v.StartsWith("끄") || v.StartsWith("꺼")) return false;   // loc-ignore 입력 값 매칭
            return !current;
        }

        static bool TryParseTab(string value, out UISettingEnums.TabsEnum tab)
        {
            tab = default;
            var v = (value ?? "").Trim();
            if (v.Length == 0) return false;
            if (!Enum.TryParse(v, true, out tab)) return false;
            return Enum.IsDefined(typeof(UISettingEnums.TabsEnum), tab);   // 범위 밖 숫자 거부
        }

        /// <summary>id 또는 표시 이름으로 캐릭터를 찾아 전환(비동기 — 결과는 로그). 못 찾으면 후보를 알려준다.</summary>
        static string SwitchCharacter(GameManager gm, string value)
        {
            var host = gm.CharacterHost;
            if (host == null || host.Library == null) return null;
            var key = (value ?? "").Trim();
            if (key.Length == 0) return null;
            var entries = host.Library.Scan();
            OpenMascotAI.Characters.CharacterEntry found = null;
            foreach (var e in entries)
                if (string.Equals(e.Id, key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.DisplayName, key, StringComparison.OrdinalIgnoreCase)) { found = e; break; }
            if (found == null)
            {
                var names = new List<string>();
                foreach (var e in entries) names.Add(e.DisplayName);
                return $"'{key}' 캐릭터가 없어요 — 있는 캐릭터: {(names.Count > 0 ? string.Join(", ", names) : "(없음)")}";   // loc-ignore 도구 결과(LLM 전용)
            }
            var id = found.Id;
            host.SwitchTo(id, (ok, err) => DebugLog.Verbose(ok ? $"[JARVIS] 캐릭터 전환: {id}" : $"[JARVIS] 캐릭터 전환 실패: {err}"));
            return $"'{found.DisplayName}'(으)로 바꾸고 있어요";   // loc-ignore 도구 결과(LLM 전용)
        }
    }
}
