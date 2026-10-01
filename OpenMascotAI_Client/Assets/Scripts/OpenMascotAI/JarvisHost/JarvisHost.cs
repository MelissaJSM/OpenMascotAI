// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.cs — JarvisHost(MonoBehaviour, IJarvisHost)의 본체 조각: 상태 필드·Bind(협력자 생성·도구 등록·파일 색인)·
// Update(메인스레드 큐 소화 + 타이머/확인 마이크/알림/예약 루틴/종료 펌프)·OnDestroy. 다른 조각: .Confirm / .Pump / .Tools / .Routines(예약 루틴, K10).
// UiRuntimeBootstrap.Jarvis가 AddComponent 뒤 Bind(ServerClient, Dimmers)를 부르고, 설정 탭은 ExecutionLog·ConfirmAllow를 바인딩한다.
// EN: Main partial of the Unity-side Jarvis host: owns registry/log/undo/recent/allow-list, builds the dispatcher and
//     confirm panel in Bind, pumps the main-thread queue and periodic services in Update. Created by UiRuntimeBootstrap.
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
    /// <summary>
    /// IJarvisHost 구현(Assembly-CSharp 글루). ServerClient가 넘긴 tool_request를 디스패처로 돌리고 결과를 콜백한다.
    /// - 턴당 순차: 진행 중인 요청이 있으면 큐에 넣는다(서버도 한 번에 하나만 보낸다 — 이중 방어).
    /// - 새 채팅 인터럽트(ServerClient.ForceStopResponse) → CancelPending("superseded"): 확인 패널 닫고 대기 호출 취소.
    /// - 입력창/음성 "응/아니"(InputHandler) → TryAnswerPendingConfirm.
    /// - 타이머 알림은 ServerClient가 바쁘면 버리므로 idle까지 재시도 큐(1s, 최대 5분).
    /// 도구는 Bind에서 JarvisToolSet.CreateAll이 만든 목록을 레지스트리에 등록한다(등록 전 요청은 not_implemented).
    /// </summary>
    public sealed partial class JarvisHost : MonoBehaviour, IJarvisHost
    {
        /// <summary>이름 → 도구 조회표. Bind에서 JarvisToolSet.CreateAll 결과로 채운다.</summary>
        public JarvisToolRegistry Registry { get; } = new JarvisToolRegistry();
        /// <summary>최근 20건 실행 기록 — 설정 자비스 탭이 바인딩한다(메인스레드 전용).</summary>
        public JarvisExecutionLog ExecutionLog { get; } = new JarvisExecutionLog(20);
        /// <summary>세션 되돌리기 저널(스펙 2026-09-11 §3) — 디스패처가 채우고 undo_last가 꺼낸다. 재시작하면 비어 있다.</summary>
        public JarvisUndoJournal UndoJournal { get; } = new JarvisUndoJournal(20);
        /// <summary>세션 최근 실행 기록 — "방금 한 것들을 루틴으로 저장"의 원천(루틴 스펙 §3.2).</summary>
        public JarvisRecentCalls RecentCalls { get; } = new JarvisRecentCalls(20);
        /// <summary>"다시 묻지 않기"로 기억한 허용(DataDir/confirm_allow.json) — 디스패처가 확인 생략·추가에 쓰고, 설정 탭이 건수·지우기를 보인다.</summary>
        public JarvisConfirmAllow ConfirmAllow { get; private set; }

        /// <summary>
        /// 설정 초기화가 부른다(C14) — "다시 묻지 않기" 목록을 비운다. 목록을 준비하지 못한 세션(파일 잠김 등)이면 파일을 직접 지운다
        /// (다음 기동이 빈 목록으로 시작). 메모·타이머·루틴·별칭은 건드리지 않는다.
        /// </summary>
        public void ClearRememberedConfirmations()
        {
            try
            {
                if (ConfirmAllow != null) { ConfirmAllow.Clear(); return; }
                if (string.IsNullOrEmpty(_dataDir)) return;
                var file = Path.Combine(_dataDir, "confirm_allow.json");
                if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[JarvisHost] 초기화 중 확인 기억 목록을 비우지 못함: " + e.Message);
            }
        }
        /// <summary>저장된 루틴(DataDir/routines.json) — 루틴 도구가 게터로 집어 가고 RoutineNames가 이름을 뽑는다.</summary>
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
        /// <summary>Bind에서 만드는 협력자 — 디스패처(null이면 아직 미준비), 확인 패널, 서버 클라(업로드·알림·바쁨 판정).</summary>
        JarvisDispatcher _dispatcher;
        JarvisConfirmPanel _confirm;
        ServerClient _server;
        /// <summary>메인스레드 작업 큐 — 종료(OnDestroy) 때 남은 항목을 실행 대신 취소로 정리하려고 짝을 함께 담는다.</summary>
        readonly ConcurrentQueue<(Action run, Action cancel)> _main = new ConcurrentQueue<(Action, Action)>();
        /// <summary>Update 예외를 종류당 한 번만 남기기 위한 집합(매 프레임 같은 줄로 로그를 채우지 않는다).</summary>
        readonly HashSet<string> _loggedUpdateErrors = new HashSet<string>();
        /// <summary>
        /// 아직 시작하지 않은 tool_request(턴당 순차 — 메인스레드에서만 만진다). 받은 시각을 함께 들고, 앞의 일(예약 루틴·긴 도구)이 길어져 서버가 이미
        /// 기다리기를 그만뒀을 요청은 실행하지 않고 timeout으로 닫는다(JarvisToolRequestQueue, K10 검토 1).
        /// </summary>
        readonly JarvisToolRequestQueue _pending = new JarvisToolRequestQueue();
        /// <summary>진행 중인 요청의 취소 소스(인터럽트가 Cancel)와 진행 중 플래그.</summary>
        CancellationTokenSource _currentCts; bool _busy;
        /// <summary>타이머 통보 재시도 큐 — (문구, 포기 시각). 서버가 한가할 때 PumpAnnounce가 하나씩 보낸다.</summary>
        readonly Queue<(string label, float until)> _announce = new Queue<(string, float)>();
        /// <summary>settings.json 옆 Jarvis/ 폴더(타이머·메모·루틴·확인 기억 영속).</summary>
        string _dataDir;
        /// <summary>타이머·메모 영속 저장소 — Bind에서 만들고 도구들이 게터로 집어 간다(Update가 타이머 만료를 본다).</summary>
        OpenMascotAI.Jarvis.Tools.TimerTools.Service _timers;
        OpenMascotAI.Jarvis.Tools.NotesStore _notes;
        /// <summary>Bind를 부른 스레드 id — RunOnMainAsync가 "이미 메인스레드인가"를 판정하는 기준.</summary>
        int _mainThreadId;
        /// <summary>확인 패널 Build 성공 여부 — false면 위험 작업은 전부 거부된다.</summary>
        bool _confirmAvailable;
        /// <summary>confirm 패널이 떴지만 한마디 오디오가 아직 재생 중 — 재생이 끝난 뒤 마이크를 되살린다(자기 목소리 에코 방지, 스펙 2026-09-02 §5-5).</summary>
        bool _confirmMicPending;
        /// <summary>confirm 대기 중 현재 마이크를 열어 둔 상태 — 다음 문장이 재생되면(StreamPlaybackLoop이 Suppress) 다시 닫힌 것으로 보고, 끝나면 또 연다.</summary>
        bool _confirmMicOpen;
        /// <summary>OnDestroy 이후 — 새 메인스레드 작업·확인을 받지 않고 취소로 답한다.</summary>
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

        /// <summary>IJarvisHost — 현재 자비스 설정(설정 미로드면 null).</summary>
        public JarvisSettings Settings => S.Current != null ? S.Current.jarvis : null;
        /// <summary>IJarvisHost — 영속 데이터 폴더(Bind 전에는 null).</summary>
        public string DataDir => _dataDir;
        /// <summary>확인 패널이 떠 있는가 — 알림·종료 펌프와 ServerClient가 본다.</summary>
        public bool HasPendingConfirm => _confirm != null && _confirm.IsOpen;
        /// <summary>확인 패널을 띄울 수 있는가(패널 복제 성공·종료 중 아님) — 설정 탭의 원격 동의가 fail-closed 판정에 쓴다(검토 1).</summary>
        public bool CanConfirm => _confirmAvailable && !_shutdown && _confirm != null;

        /// <summary>지금 연결 대상 서버 주소 — ServerClient가 URL을 만든 주소(없으면 설정값). 원격 동의 판정 기준(검토 3).</summary>
        string CurrentServerHost()
            => _server != null ? (_server.ConnectedHost ?? "") : (S.Current != null && S.Current.server != null ? S.Current.server.ip ?? "" : "");
        /// <summary>도구 요청을 처리하는 중인가.</summary>
        public bool IsBusy => _busy;

        /// <summary>예약 저장소(timers.json) — 설정창 자비스 탭 목록(F15)이 읽고 지운다. Bind 전·준비 실패면 null.</summary>
        public OpenMascotAI.Jarvis.Tools.TimerStore Timers => _timers?.Store;
        /// <summary>메모·할 일 저장소(Notes/) — 설정창 자비스 탭 목록(F15). Bind 전·준비 실패면 null.</summary>
        public OpenMascotAI.Jarvis.Tools.NotesStore Notes => _notes;
        /// <summary>루틴 저장소(routines.json) — 설정창 자비스 탭 목록(F15). Bind 전·준비 실패면 null.</summary>
        public OpenMascotAI.Jarvis.Tools.RoutineStore Routines => _routines;

        /// <summary>
        /// 1회 초기화(메인스레드, UiRuntimeBootstrap.Jarvis): 데이터 폴더 → 확인 기억 → 디스패처 → 확인 패널 복제 →
        /// 별칭·타이머·메모·루틴 저장소 → 도구 등록 → 파일 색인. 순서는 "첫 tool_request가 와도 not_ready가 없도록" 정한 것.
        /// 두 번 부르면 경고만 하고 무시한다.
        /// </summary>
        public void Bind(ServerClient server, Transform dimmers)
        {
            if (_dispatcher != null) { Debug.LogWarning("[JarvisHost] Bind 중복 호출 무시"); return; }
            _server = server;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            var settingsFile = S.FilePath ?? SettingsPaths.ResolveDefault();
            var root = Path.GetDirectoryName(settingsFile) ?? Application.persistentDataPath;
            _dataDir = Path.Combine(root, "Jarvis");
            try { Directory.CreateDirectory(_dataDir); } catch (Exception e) { Debug.LogWarning("[JarvisHost] 데이터 폴더 생성 실패: " + e.Message); }
            // 확인 기억 목록은 디스패처 생성자 인자라 데이터 폴더 다음, 디스패처 전에 만든다.
            try { ConfirmAllow = new JarvisConfirmAllow(Path.Combine(_dataDir, "confirm_allow.json")); }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 확인 기억 목록 준비 실패: " + e.Message); ConfirmAllow = null; }
            _dispatcher = new JarvisDispatcher(Registry, this, ExecutionLog, UndoJournal, RecentCalls, ConfirmAllow);
            // 검토 3 — 서버가 다른 기기이고 이 세션에 그 주소 동의가 없으면 도구 실행 전에 한 번 묻는다(동의는 RuntimeState, 저장 안 함).
            _dispatcher.RemoteConsentHost = () =>
            {
                var ip = CurrentServerHost();
                return OpenMascotAI.Server.Protocol.RemoteJarvisConsent.NeedsConsent(ip, RuntimeState.JarvisRemoteConsentHost)
                    ? OpenMascotAI.Server.Protocol.RemoteJarvisConsent.NormalizeHost(ip) : null;
            };
            _dispatcher.RemoteConsentGranted = h => RuntimeState.JarvisRemoteConsentHost = h;
            _confirm = gameObject.AddComponent<JarvisConfirmPanel>();
            _confirmAvailable = _confirm.Build(dimmers);
            // 사용자 별칭(aliases.txt) — 도구 등록 전에 초기화해야 첫 tool_request부터 반영된다
            OpenMascotAI.Jarvis.Tools.UserAliases.Initialize(_dataDir);

            // 저장소는 도구 등록보다 먼저 — 등록 직후 첫 tool_request가 들어와도 not_ready가 나오지 않게.
            try
            {
                _timers = new OpenMascotAI.Jarvis.Tools.TimerTools.Service(_dataDir);
                _timers.RoutineDue += OnRoutineDue;         // 예약 루틴(F20) — 만료 때 대기열에 넣고 한가할 때 돌린다(.Routines)
                _timers.RoutineMissed += OnRoutineMissed;   // 앱이 꺼져 있던 동안 지난 알람(G21) — 루틴은 돌리지 않고 안내만(.Routines)
                _notes = new OpenMascotAI.Jarvis.Tools.NotesStore(Path.Combine(_dataDir, "Notes"));
                _routines = new OpenMascotAI.Jarvis.Tools.RoutineStore(Path.Combine(_dataDir, "routines.json"));
            }
            catch (Exception e) { Debug.LogWarning("[JarvisHost] 타이머·메모 저장소 준비 실패: " + e.Message); }

            // 민감 쓰기 위치(부록 S4) — Jarvis 데이터 폴더·settings.json·persistentDataPath는 쓰기·이름변경 시 확인을 받는다(시작프로그램 폴더는 Default가 넣는다).
            var sensitive = new[] { _dataDir, settingsFile, Application.persistentDataPath };
            Registry.RegisterAll(OpenMascotAI.Jarvis.Tools.JarvisToolSet.CreateAll(JarvisPaths.Default(sensitive), () => _timers, () => _notes, () => UndoJournal,
                                                                                    () => _routines, () => RecentCalls, () => _dispatcher, () => Registry));
            Debug.Log($"[JarvisHost] 도구 {Registry.Count}개 등록");

            ApplyFileIndexSettings();   // 파일 이름 색인 — 자비스 모드·설정(범위·감시)대로 기동하거나 멈춘다
        }

        // 마지막으로 적용한 색인 판정 키(FileIndex.PlanFor) — 바뀐 경우에만 재기동한다(색인 재구축은 무겁다).
        (bool run, bool allDrives, bool watch)? _fileIndexApplied;

        /// <summary>
        /// 파일 색인을 현재 설정대로 (재)기동하거나 멈춘다 — Bind, 설정 커밋(UiRuntimeBootstrap.WireJarvis가 SettingsCommitted에 연결),
        /// 자비스 마스터 토글(설정 탭·트레이/우클릭 — 커밋 없이 즉시 저장이라 커밋 이벤트가 오지 않는다)에서 부른다.
        /// 자비스 모드가 꺼져 있으면 색인을 멈춘다(P25, 판정은 FileIndex.PlanFor) — 꺼진 기본값에서도 사용자 폴더 전체를 훑고 감시하던 문제.
        /// 기본 범위 = 내 폴더(프로필) 전체, 토글 시 모든 드라이브(범위 2단 단순화 — 2026-08-28 피드백).
        /// </summary>
        public void ApplyFileIndexSettings()
        {
            var j = Settings; if (j == null) return;
            var plan = OpenMascotAI.Jarvis.Tools.FileIndex.PlanFor(j);
            if (_fileIndexApplied == plan) return;
            _fileIndexApplied = plan;
            if (!plan.run)
            {
                OpenMascotAI.Jarvis.Tools.FileIndex.Start(null);   // 중지 + 비활성(검색은 실시간 열거 폴백)
                Debug.Log(j.enabled ? "[JarvisHost] 파일 색인 꺼짐 — find_files는 실시간 열거만 사용"
                                    : "[JarvisHost] 자비스 모드 꺼짐 — 파일 색인 정지");
                return;
            }
            var roots = plan.allDrives
                ? OpenMascotAI.Jarvis.Tools.FileIndex.DriveRoots()
                : OpenMascotAI.Jarvis.Tools.FileIndex.ProfileRoots();
            OpenMascotAI.Jarvis.Tools.FileIndex.Start(_dataDir, roots, Debug.Log, watch: plan.watch);
        }

        /// <summary>종료 정리 — 색인 중지·예약 종료 취소·대기 요청 전부 shutdown 실패로 응답·메인스레드 큐의 대기자 해제.</summary>
        void OnDestroy()
        {
            OpenMascotAI.Jarvis.Tools.FileIndex.Stop();   // 감시 해제 + 미저장 색인 캐시 저장
            _shutdown = true;
            _exit.Cancel();          // 예약된 종료는 이 호스트와 함께 사라진다(씬 재로드 뒤 뒤늦게 터지지 않게)
            try { _scheduledCts.Cancel(); } catch (Exception) { }   // 도는 예약 루틴은 다음 단계 전에 멈춘다(.Routines)
            _scheduledRoutines.Clear();
            CancelPending("shutdown");
            // 큐에 남은 메인스레드 작업은 다시 실행될 기회가 없다 — 기다리는 쪽(TaskCompletionSource)을
            // 전부 풀어 주지 않으면 await가 영원히 매달린다.
            while (_main.TryDequeue(out var item)) { try { item.cancel?.Invoke(); } catch (Exception) { } }
            try { _currentCts?.Dispose(); } catch (Exception) { }
            _currentCts = null;
        }

        /// <summary>메인스레드 큐에 넣기 — cancel은 종료 때 run 대신 불린다(대기 중인 TCS 해제용).</summary>
        void Post(Action run, Action cancel = null) => _main.Enqueue((run, cancel));

        /// <summary>매 프레임: 메인스레드 큐를 비운 뒤 타이머 만료·확인 중 마이크·타이머 통보·예약 종료 펌프를 각각 격리해 돌린다.</summary>
        void Update()
        {
            while (_main.TryDequeue(out var item)) { try { item.run(); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] " + e); } }
            // 타이머 만료·알림 펌프가 한 번 던졌다고 Update 전체가 멈추면 안 된다(같은 예외는 한 번만 기록).
            // 게임 시간 배속·일시정지와 무관하게 실제 시간으로 세야 한다.
            try { _timers?.Tick(Time.unscaledDeltaTime, this); } catch (Exception e) { LogUpdateError("timer", e); }
            try { PumpConfirmMic(); } catch (Exception e) { LogUpdateError("confirm-mic", e); }
            try { PumpAnnounce(); } catch (Exception e) { LogUpdateError("announce", e); }
            try { PumpScheduledRoutines(); } catch (Exception e) { LogUpdateError("scheduled-routine", e); }
            try { PumpShutdown(); } catch (Exception e) { LogUpdateError("shutdown", e); }
        }

        /// <summary>Update 펌프 예외를 (구역, 예외 타입)당 한 번만 기록한다.</summary>
        void LogUpdateError(string where, Exception e)
        {
            var key = where + ":" + e.GetType().FullName;
            if (_loggedUpdateErrors.Add(key)) DebugLog.Verbose($"[JarvisHost] Update({where}) 예외: {e}");
        }

    }
}
