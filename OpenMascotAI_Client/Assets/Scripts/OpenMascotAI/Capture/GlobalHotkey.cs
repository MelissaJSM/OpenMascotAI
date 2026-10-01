// ──────────────────────────────────────────────────────────────────────────────
// Capture/GlobalHotkey.cs
// 전역 핫키(보고서 F8/C9 — 화면 캡처·영역 캡처·마이크 켜기·끄기·말 멈추기·입력창 열기)를 전용 스레드의 Win32 메시지 루프(RegisterHotKey + GetMessage)로
// 받아 눌림 버퍼(Settings.HotkeyPressBuffer)에 넣고, 메인 스레드 Update가 꺼내 HotkeyActionRouter(GUI/Widgets — 트레이·말풍선 ✕·캡처와 같은 경로)로
// 보낸다. 창에 포커스가 없어도 동작한다. 표는 settings.json의 hotkeys(기본 영역 캡처 Pause · 화면 캡처 Shift+Pause = 예전 고정 키)이고, 설정창 확인
// (SettingsCommitted → ApplyFromSettings)·소프트 재시작 때 바뀌었거나 실패가 남아 있으면 스레드를 다시 띄워 다시 등록한다. 동작마다 등록 결과를 남기고
// (설정 행 문구·상태등이 읽는다) 실패한 조합은 말풍선으로 한 번 알린다(D28). 설정창에서 키를 입력받는 동안(Suspended)과 메인 씬 준비 전에 눌린 것은 버린다.
// 트레이 '화면 캡처'도 같은 버퍼로 들어와 같은 판정을 탄다(RequestAfter — 메뉴가 사라진 뒤 찍는다). MainScene에 붙어 있고 DontDestroyOnLoad.
// EN: Global hotkeys (screen/region capture, mic toggle, stop speaking, open input) registered from settings on a dedicated Win32
//     message-pump thread; presses go into a lock-free buffer that Update drains into HotkeyActionRouter. Re-registers when the
//     saved table changes, records per-action results and announces failures once. Presses are dropped while a settings row is
//     capturing keys and before the main scene is ready. The tray "Screen capture" item feeds the same buffer.
// ──────────────────────────────────────────────────────────────────────────────
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using UnityEngine;
// ReSharper disable InconsistentNaming

namespace OpenMascotAI.Capture
{
    /// <summary>
    /// Windows 전역 핫키(Global Hotkey) 등록·수신. 별도 스레드가 Win32 메시지 루프를 돌며 WM_HOTKEY를 받고, 메인 스레드가 동작으로 보낸다.
    /// 등록하는 조합은 설정(hotkeys)을 따르며 동작마다 결과를 남긴다.
    /// </summary>
    public class GlobalHotkey : MonoBehaviour
    {
        #region Static State (정적 상태)

        /// <summary>눌린 동작 — 핫키 스레드가 넣고 메인 스레드 Update가 꺼낸다. 트레이 '화면 캡처'도 여기로 넣는다(같은 경로).</summary>
        static readonly HotkeyPressBuffer s_presses = new HotkeyPressBuffer();

        /// <summary>늦춘 요청(메인 스레드 전용) — 트레이 메뉴가 사라지는 효과가 화면 캡처에 찍히지 않게 잠깐 뒤에 넣는다.</summary>
        static readonly List<(HotkeyAction action, float at)> s_delayed = new List<(HotkeyAction, float)>();

        /// <summary>마지막 등록 결과(동작 순서, HotkeyRules.Actions) — 등록 전에는 빈 배열.</summary>
        static HotkeyRegistration[] s_results = new HotkeyRegistration[0];

        /// <summary>
        /// 설정창 단축키 행이 키를 입력받는 중 — 그동안 눌린 핫키는 버린다(바꾸려고 누른 조합이 지금 등록된 동작을 일으키지 않게).
        /// 행 컨트롤러(GUI/SettingsUi/HotkeyRowsController)가 켜고 끈다(그 행이 꺼지거나 파괴되면 끈다).
        /// </summary>
        public static bool Suspended;

        /// <summary>마지막 등록 결과(동작 순서) — 설정 행 상태 줄(HotkeyRules.RowStatus)·상태등이 읽는다.</summary>
        public static IReadOnlyList<HotkeyRegistration> Registrations => s_results;

        /// <summary>등록 결과를 안 적이 있는가(스레드를 한 번이라도 띄웠다) — 모르면 설정 행이 상태를 적지 않는다.</summary>
        public static bool HasRegistrations => s_results.Length > 0;

        /// <summary>조합이 있는데 등록하지 못한 동작 수 — 상태등(서버 등 라벨)의 단축키 줄.</summary>
        public static int FailedCount { get; private set; }



        /// <summary>delaySec 뒤에 요청한다(메인 스레드 전용) — 트레이 '화면 캡처'가 메뉴가 사라진 뒤에 찍도록.</summary>
        public static void RequestAfter(HotkeyAction action, float delaySec) => s_delayed.Add((action, Time.unscaledTime + Mathf.Max(0f, delaySec)));

        /// <summary>설정창 확인(SettingsCommitted) 뒤 — 저장된 표로 다시 등록한다(바뀌었거나 실패가 남아 있을 때만). 인스턴스가 없으면 아무것도 안 한다.</summary>
        public static void ApplyFromSettings()
        {
            if (s_instance != null) s_instance.ApplySettings();
        }

        #endregion

        #region Win32 Constants & Structures (Win32 상수 및 구조체)

        const uint WM_HOTKEY = 0x0312;   // 등록한 핫키가 눌리면 스레드 큐에 오는 메시지(wParam = 핫키 id)
        const uint WM_QUIT   = 0x0012;   // GetMessage 루프를 끝내는 메시지(StopHotkeyThread가 보낸다)
        const uint WM_USER   = 0x0400;   // 메시지 큐를 만들 때 PeekMessage 거름 범위(아무 메시지도 꺼내지 않는다)
        const uint PM_NOREMOVE = 0x0000; // PeekMessage — 꺼내지 않고 들여다보기만

        /// <summary>스레드를 멈출 때 기다리는 최대 시간(ms) — 옛 스레드가 등록을 풀기 전에 새 스레드가 같은 조합을 등록하면 1409로 실패한다.</summary>
        const int StopJoinMs = 1000;
        /// <summary>새 스레드의 등록 완료를 기다리는 최대 시간(ms).</summary>
        const int ReadyTimeoutMs = 2000;

        /// <summary>Win32 MSG — GetMessage가 채우는 메시지 구조체.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct MSG
        {
            public IntPtr hwnd;
            public uint   message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint   time;
            public POINT  pt;
        }

        /// <summary>Win32 POINT — MSG.pt(커서 위치) 필드용.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct POINT
        {
            public int x;
            public int y;
        }

        #endregion

        #region Win32 P/Invoke Declarations (Win32 API 선언)

        /// <summary>전역 핫키 등록. hWnd = 0이면 부른 스레드의 메시지 큐로 WM_HOTKEY가 온다.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        /// <summary>핫키 등록 해제(등록한 스레드에서).</summary>
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>스레드 메시지 큐에서 하나를 블로킹으로 꺼낸다. 0 = WM_QUIT, -1 = 오류.</summary>
        [DllImport("user32.dll")]
        static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        /// <summary>스레드 메시지 큐를 들여다본다 — 스레드 큐는 메시지 함수를 처음 부를 때 생기므로, 등록 전에 PM_NOREMOVE로 불러 큐부터 만든다.</summary>
        [DllImport("user32.dll")]
        static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        /// <summary>표준 메시지 펌프 절차(키 → 문자 변환).</summary>
        [DllImport("user32.dll")]
        static extern bool TranslateMessage(ref MSG lpMsg);

        /// <summary>표준 메시지 펌프 절차(창 프로시저로 전달).</summary>
        [DllImport("user32.dll")]
        static extern IntPtr DispatchMessage(ref MSG lpMsg);

        /// <summary>핫키 스레드의 id — PostThreadMessage로 WM_QUIT을 보낼 때 쓴다.</summary>
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        /// <summary>다른 스레드의 메시지 큐에 메시지를 넣는다(GetMessage를 깨움).</summary>
        [DllImport("user32.dll")]
        static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

        #endregion

        #region Private Fields (비공개 필드)

        /// <summary>핫키 감지를 위한 백그라운드 스레드.</summary>
        Thread _hotkeyThread;

        /// <summary>스레드 실행 여부 플래그.</summary>
        volatile bool _running;

        /// <summary>생성된 스레드의 ID (메시지 전송용).</summary>
        uint _threadId;

        /// <summary>스레드가 등록을 마치고 결과를 남겼다는 신호.</summary>
        readonly AutoResetEvent _threadReady = new AutoResetEvent(false);

        /// <summary>스레드에 넘길 표(띄우기 전에 채운다)와 스레드가 채우는 결과(_threadReady 전에 쓴다).</summary>
        HotkeyCombo[] _pendingTable;
        HotkeyRegistration[] _threadResults;

        /// <summary>지금 등록된 표(메인 스레드 사본) — 다시 등록할지 비교한다. 띄운 적이 없으면 null.</summary>
        HotkeyCombo[] _registered;

        /// <summary>살아 있는 유일한 인스턴스 — 소프트 재시작으로 MainScene이 다시 올라와도 새 오브젝트는 스스로 파괴한다(D28).</summary>
        static GlobalHotkey s_instance;
        /// <summary>이 오브젝트가 중복으로 생겨 파괴 대기 중인가 — OnEnable/OnDisable이 스레드를 건드리지 않게.</summary>
        bool _duplicate;

        /// <summary>등록 실패 안내를 아직 못 띄운 조합 표기와 실패 코드 — 잠금·발화 중이면 미뤘다가 다음 기회에 한 번 띄운다(1409만 "다른 프로그램이 쓰는 중").</summary>
        readonly List<(string combo, int error)> _noticeFailures = new List<(string, int)>();
        /// <summary>이미 말풍선으로 알린 실패 조합 — 계속 실패하는 동안은 다시 알리지 않는다.</summary>
        readonly HashSet<string> _announcedFailures = new HashSet<string>();
        float _lastNoticeTry = float.NegativeInfinity;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>루트 GO로 떼어 DontDestroyOnLoad — 씬이 바뀌어도 핫키 스레드가 살아 있게. 이미 하나 살아 있으면 이 오브젝트는 스스로 파괴하고,
        /// 그 인스턴스가 저장된 표를 다시 맞춘다(설정 초기화·언어 변경의 소프트 재시작으로 hotkeys가 바뀌었을 수 있다).</summary>
        void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                _duplicate = true;
                s_instance.ApplySettings();
                Destroy(gameObject);
                return;
            }
            s_instance = this;
            // 부모가 있다면 해제하여 루트 오브젝트로 만듦 (DontDestroyOnLoad 경고 방지)
            if (transform.parent != null)
            {
                transform.SetParent(null);
            }
            // 씬 전환 시에도 파괴되지 않도록 설정
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>저장된 표로 핫키 스레드를 띄우고 등록이 끝날 때까지(_threadReady) 기다린다 — 그래야 OnDisable이 바로 WM_QUIT을 보낼 수 있고,
        /// 등록 실패(다른 프로그램이 같은 조합을 이미 등록)를 바로 알 수 있다.</summary>
        void OnEnable()
        {
            if (_duplicate) return;
            // 이미 스레드가 실행 중이면 중복 실행 방지
            if (_hotkeyThread is { IsAlive: true })
                return;
            StartWith(CurrentTable());
        }

        /// <summary>
        /// 매 프레임: 늦춘 요청을 때가 되면 버퍼로 옮기고, 눌린 동작을 HotkeyActionRouter로 보낸다 — 설정창이 키를 입력받는 중이거나(Suspended)
        /// 라우터가 아직 없으면(메인 씬 준비 전·인트로) 버린다(뒤늦은 발동 방지, D28). 등록 실패 안내가 남아 있으면 띄울 수 있을 때 한 번 띄운다.
        /// </summary>
        void Update()
        {
            if (_duplicate) return;
            PumpDelayed();
            if (s_presses.Any)
            {
                var router = OpenMascotAI.GUI.Widgets.HotkeyActionRouter.Current;
                if (Suspended || router == null || RuntimeState.IsStartMode)
                {
                    s_presses.Clear();
                }
                else
                {
                    foreach (var action in HotkeyRules.Actions)
                    {
                        if (!s_presses.Take(action)) continue;
                        try { router.Route(action); }
                        catch (Exception e) { Debug.LogError("[GlobalHotkey] '" + action + "' 처리 예외: " + e); }
                    }
                }
            }
            NoticeFailures();
        }

        /// <summary>비활성화 시 스레드 종료(핫키 등록도 함께 풀린다).</summary>
        void OnDisable()
        {
            if (_duplicate) return;
            StopHotkeyThread();
        }

        /// <summary>앱 종료 시 스레드 종료 — OS에 핫키 등록을 남기지 않는다.</summary>
        void OnApplicationQuit()
        {
            if (_duplicate) return;
            StopHotkeyThread();
        }

        /// <summary>파괴 — 유일 인스턴스였으면 자리를 비우고, 키 입력받기 표식도 푼다(남아 있으면 다음 인스턴스가 모든 눌림을 버린다).</summary>
        void OnDestroy()
        {
            if (s_instance != this) return;
            s_instance = null;
            Suspended = false;
        }

        #endregion

        #region Registration (등록)

        /// <summary>저장된 표(설정 hotkeys를 정화한 값)가 지금 등록된 것과 다르거나 실패가 남아 있으면 스레드를 다시 띄워 다시 등록한다.</summary>
        void ApplySettings()
        {
            var table = CurrentTable();
            if (_registered != null && SameTable(table, _registered) && FailedCount == 0 && _hotkeyThread is { IsAlive: true }) return;
            StopHotkeyThread();
            StartWith(table);
        }

        /// <summary>설정의 hotkeys → 동작 순서 표(정화 — 손으로 고친 파일이 타이핑을 막지 않게). 설정이 없으면 기본값(예전 고정 키).</summary>
        static HotkeyCombo[] CurrentTable()
        {
            SettingsService.EnsureInitialized();
            var h = SettingsService.Current != null && SettingsService.Current.hotkeys != null ? SettingsService.Current.hotkeys : new HotkeySettings();
            var table = new HotkeyCombo[HotkeyRules.Actions.Length];
            for (int i = 0; i < table.Length; i++) table[i] = HotkeyRules.Sanitize(h.Get(HotkeyRules.Actions[i]));
            return table;
        }

        /// <summary>두 표가 같은가.</summary>
        static bool SameTable(HotkeyCombo[] a, HotkeyCombo[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>표로 스레드를 띄우고 등록 결과를 받는다(블로킹 — 등록은 금방 끝난다). 실패한 조합은 로그와 함께 안내 대기열에 둔다(앞선 안내는 바꾼다).</summary>
        void StartWith(HotkeyCombo[] table)
        {
            _pendingTable = table;
            _threadResults = null;
            _threadReady.Reset();   // 앞 스레드가 늦게 남긴 신호를 이번 등록 완료로 오인하지 않게
            _running = true;
            _hotkeyThread = new Thread(HotkeyLoop)
            {
                IsBackground = true,   // 메인 프로세스 종료 시 함께 종료되도록 설정
                Name = "OpenMascotAI Hotkeys",
            };
            _hotkeyThread.Start();

            // 스레드에서 등록·threadId 세팅할 때까지 대기 (동기화) — 등록은 금방 끝난다. 스레드가 시작조차 못 하는 이상 상태에서 메인 스레드가
            // 영영 멈추지 않게 상한을 둔다(그때는 결과를 모르는 채로 둔다).
            if (!_threadReady.WaitOne(ReadyTimeoutMs))
                Debug.LogError("[GlobalHotkey] 핫키 스레드가 " + ReadyTimeoutMs + "ms 안에 등록을 마치지 못함 — 결과를 모르는 채로 계속");

            _registered = table;
            s_results = _threadResults ?? new HotkeyRegistration[0];
            _noticeFailures.Clear();
            var failedNow = new HashSet<string>();
            foreach (var r in s_results)
            {
                if (!r.Failed) continue;
                string combo = HotkeyRules.Format(r.Combo);
                failedNow.Add(combo);
                // 같은 조합을 다른 프로그램(화면 캡처 도구 등)이나 윈도우가 먼저 등록했다 — 조용히 안 되는 대신 한 번 알린다(D28).
                // 이미 말풍선으로 알린 조합은 다시 띄우지 않는다(설정창 확인마다 다시 등록해 보므로 같은 안내가 되풀이되지 않게). 설정 행·상태등에는 계속 보인다.
                if (!_announcedFailures.Contains(combo)) _noticeFailures.Add((combo, r.Error));
                Debug.LogWarning($"[GlobalHotkey] 핫키 등록 실패 — {r.Action} {combo} (Win32 {r.Error})");
            }
            _announcedFailures.IntersectWith(failedNow);   // 풀렸다가 다시 실패하면 다시 알린다
            FailedCount = failedNow.Count;
        }

        #endregion

        #region Thread Management (스레드 관리)

        /// <summary>핫키 감지 스레드를 안전하게 종료합니다(등록은 스레드가 끝나며 푼다).</summary>
        void StopHotkeyThread()
        {
            _running = false;

            if (_threadId != 0)
            {
                // GetMessage 루프를 깨우기 위해 WM_QUIT 메시지 전송
                PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            }

            try
            {
                // 다시 등록할 때 옛 등록이 풀려 있어야 한다 — 최대 StopJoinMs까지 기다린다(못 끝나면 남겨 둔 채 알린다: 다시 등록이 1409로 실패할 수 있다).
                if (_hotkeyThread is { IsAlive: true } && !_hotkeyThread.Join(StopJoinMs))
                    Debug.LogWarning("[GlobalHotkey] 핫키 스레드가 " + StopJoinMs + "ms 안에 끝나지 않음 — 옛 등록이 남아 다시 등록이 실패할 수 있다");
            }
            catch (Exception)
            {
                // 스레드 종료 중 예외 발생 시 무시
            }

            _threadId = 0;
            _hotkeyThread = null;
        }

        /// <summary>
        /// 별도 스레드에서 실행되는 핫키 감지 루프 — 표의 조합을 동작마다 등록하고(id = 동작 + 1, MOD_NOREPEAT) 결과를 남긴 뒤 신호를 보내고,
        /// WM_HOTKEY를 받으면 그 동작을 눌림 버퍼에 넣는다. 끝나면 등록한 것만 푼다.
        /// </summary>
        void HotkeyLoop()
        {
            // 현재 스레드 ID 저장 (종료 시 메시지 전송용)
            _threadId = GetCurrentThreadId();

            // 메시지 큐부터 만든다 — 스레드 큐는 메시지 함수를 처음 부를 때 생긴다. 등록할 조합이 하나도 없으면(전부 끔) 큐 없이 준비 신호를 보내게 되어,
            // 곧바로 온 StopHotkeyThread의 WM_QUIT(PostThreadMessage)이 닿지 못하고 스레드가 GetMessage에서 멈춘 채 남았다(K9 검토). PostThreadMessage 문서의 권장 방식.
            PeekMessage(out _, IntPtr.Zero, WM_USER, WM_USER, PM_NOREMOVE);

            // 주의: Unity API는 메인 스레드가 아니므로 여기서 호출 불가 (Debug.Log 등 사용 금지)
            var table = _pendingTable ?? new HotkeyCombo[0];
            var results = new HotkeyRegistration[table.Length];
            for (int i = 0; i < table.Length && i < HotkeyRules.Actions.Length; i++)
            {
                var action = HotkeyRules.Actions[i];
                var combo = table[i];
                if (combo.IsEmpty) { results[i] = new HotkeyRegistration(action, combo, false, 0); continue; }
                // 다른 프로그램이 같은 조합을 먼저 등록했으면 실패한다(ERROR_HOTKEY_ALREADY_REGISTERED = 1409).
                bool ok = RegisterHotKey(IntPtr.Zero, IdOf(action), (uint)HotkeyRules.NativeModifiers(combo), (uint)combo.key);
                results[i] = new HotkeyRegistration(action, combo, ok, ok ? 0 : Marshal.GetLastWin32Error());
            }
            _threadResults = results;

            // 메인 스레드에 초기화 완료 신호 전송
            _threadReady.Set();

            try
            {
                while (true)
                {
                    // 메시지 대기 (블로킹)
                    int ret = GetMessage(out var msg, IntPtr.Zero, 0, 0);

                    // WM_QUIT 수신 또는 에러 시 루프 종료
                    if (ret == 0 || ret == -1 || msg.message == WM_QUIT)
                    {
                        break;
                    }

                    if (!_running)
                        continue;

                    // 핫키 메시지 처리
                    if (msg.message == WM_HOTKEY)
                    {
                        int index = msg.wParam.ToInt32() - 1;
                        if (index >= 0 && index < HotkeyRules.Actions.Length) s_presses.Request(HotkeyRules.Actions[index]);
                    }

                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            }
            finally
            {
                // 루프 종료 시 핫키 등록 해제
                foreach (var r in results)
                    if (r.Ok) UnregisterHotKey(IntPtr.Zero, IdOf(r.Action));
            }
        }

        /// <summary>동작의 RegisterHotKey id(0은 쓰지 않는다).</summary>
        static int IdOf(HotkeyAction action) => (int)action + 1;

        #endregion

        #region Delayed Requests & Notices (늦춘 요청·안내)

        /// <summary>때가 된 늦춘 요청을 눌림 버퍼로 옮긴다.</summary>
        static void PumpDelayed()
        {
            if (s_delayed.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = s_delayed.Count - 1; i >= 0; i--)
            {
                if (now < s_delayed[i].at) continue;
                s_presses.Request(s_delayed[i].action);
                s_delayed.RemoveAt(i);
            }
        }

        /// <summary>등록 실패 안내가 남아 있으면 띄울 수 있을 때(메인 씬 준비·부팅 끝) 한 번 띄운다 — 잠금·발화 중이라 생략되면 조금 뒤 다시 본다.</summary>
        void NoticeFailures()
        {
            if (_noticeFailures.Count == 0) return;
            float now = Time.unscaledTime;
            if (!CaptureHotkeyRules.ShouldNotice(now, _lastNoticeTry)) return;
            _lastNoticeTry = now;
            var gm = OpenMascotAI.GUI.GameManager.Instance;
            if (gm == null || gm.ActionManager == null || RuntimeState.IsStartMode) return;
            if (gm.ActionManager.AnnounceText(CaptureHotkeyRules.RegisterFailedText(_noticeFailures)))
            {
                foreach (var f in _noticeFailures) _announcedFailures.Add(f.combo);
                _noticeFailures.Clear();
            }
        }

        #endregion
    }
}
#endif
