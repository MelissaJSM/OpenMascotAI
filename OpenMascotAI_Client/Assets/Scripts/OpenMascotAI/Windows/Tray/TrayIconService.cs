// ──────────────────────────────────────────────────────────────────────────────
// Windows/Tray/TrayIconService.cs
// 시스템 트레이 아이콘·우클릭 메뉴·풍선 알림의 Win32 어댑터(MonoBehaviour). UiRuntimeBootstrap.InstallTray가 AddComponent 후 Install을
// 부르고, 메뉴 항목 정의는 Layout.TrayMenuModel(순수). 메뉴 선택은 WndProc에서 큐에 넣고 Update(Unity 프레임)에서 실행한다.
// 창 핸들은 TransparentApp과 같은 MainWindowLocator로 찾고, 못 찾으면 몇 프레임 다시 찾아 늦게 설치한다(D20, InstalledLate).
// 풍선(ShowBalloon)은 자비스 notify/타이머가 쓰며 SelfToasts에 기록해 NotificationManager의 되먹임 필터와 대조한다.
// 같은 WndProc에서 WM_DISPLAYCHANGE(모니터 연결·분리·해상도 변경)를 받아 1초 디바운스 뒤 DisplayChanged로 알린다(D37).
// 아이콘 툴팁은 TooltipSource(앱 이름 + 서버 연결 상태, C6)를 1초마다 물어 바뀌었을 때만 갱신한다.
// EN: Win32 adapter for the tray icon, its context menu and balloon notifications. Installed by
//     UiRuntimeBootstrap; menu items come from TrayMenuModel. Commands chosen inside the subclassed WndProc are
//     queued and executed on the Unity frame. Balloons are remembered in SelfToasts for toast-echo suppression.
//     WM_DISPLAYCHANGE seen by the same WndProc is debounced (1 s) into the DisplayChanged event.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Layout;
using OpenMascotAI.Windows.Display;
using UnityEngine;

namespace OpenMascotAI.Windows.Tray
{
    /// <summary>
    /// 시스템 트레이 아이콘 + 네이티브 우클릭 메뉴 (Win32 어댑터).
    /// 메뉴 항목 정의·불변식은 TrayMenuModel(순수, EditMode 테스트 대상)이 담당하고,
    /// 이 클래스는 Shell_NotifyIcon 등록 / WndProc 서브클래싱 / TrackPopupMenu 표출만 한다.
    /// 에디터에서는 비활성(#if !UNITY_EDITOR 게이트 — Installed는 false 유지).
    ///
    /// IL2CPP 제약(빌드 백엔드 실측: ProjectSettings scriptingBackend Standalone=1):
    /// 네이티브→관리 콜백은 인스턴스 메서드 마샬링이 불가하므로 WndProc은
    /// static 메서드 + [AOT.MonoPInvokeCallback]이 필수. 인스턴스 접근은
    /// s_instance 경유, 델리게이트 인스턴스는 static 필드(s_proc)로 GC 보호.
    /// </summary>
    public class TrayIconService : MonoBehaviour
    {
        #region Win32 Definitions

        const int WmTrayIcon = 0x0400 + 1; // WM_USER+1 — 트레이 콜백 메시지
        const uint WmDisplayChange = 0x007E; // 디스플레이 해상도·구성 변경 — 모든 최상위 창에 브로드캐스트된다(서브클래싱한 메인 창도 받는다)
        const int WmRButtonUp = 0x0205;    // 콜백 lParam 하위 워드 — 아이콘 우클릭 뗌
        const int WmLButtonUp = 0x0202;    // 콜백 lParam 하위 워드 — 아이콘 좌클릭 뗌(같은 메뉴)
        const int TrayId = 1;              // NOTIFYICONDATA.uID (콜백 wParam으로 회신됨)

        /// <summary>NOTIFYICONDATAW 표준 전체 필드 — 풍선 알림(NIF_INFO)과
        /// cbSize 정합(셸 버전 판정)을 위해 전체를 선언한다.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NotifyIconData
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uTimeoutOrVersion; // union { uTimeout; uVersion; }
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        /// <summary>Win32 POINT — GetCursorPos 출력(메뉴 표출 위치).</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int X, Y; }

        /// <summary>WndProc 서명 — 서브클래싱으로 Unity 창의 메시지를 가로챈다. 정적 메서드만 마샬 가능(IL2CPP).</summary>
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        /// <summary>트레이 아이콘 등록·갱신·삭제(NIM_*), 풍선(NIF_INFO).</summary>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern bool Shell_NotifyIcon(int msg, ref NotifyIconData data);
        /// <summary>창 프로시저 교체(GWLP_WNDPROC) — 트레이 콜백 메시지를 받으려면 우리 WndProc이 앞에 서야 한다. 이전 프로시저를 돌려준다.</summary>
        // 64비트 전용 배포 — SetWindowLongPtrW 직접 호출 (32비트 폴백 불요)
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr newProc);
        /// <summary>처리하지 않은 메시지를 원래 Unity WndProc으로 넘긴다.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CallWindowProc(IntPtr prevProc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        /// <summary>기본 창 프로시저 — 인스턴스가 사라진 뒤 도착한 메시지의 최후 처리.</summary>
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW", CharSet = CharSet.Unicode)]
        static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        /// <summary>빈 팝업 메뉴 생성 — 클릭마다 새로 만들고 DestroyMenu로 지운다(체크·회색 상태를 매번 반영).</summary>
        [DllImport("user32.dll")]
        static extern IntPtr CreatePopupMenu();
        /// <summary>메뉴 항목 추가(문자열·구분선·체크·회색 플래그).</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool AppendMenu(IntPtr hMenu, int flags, IntPtr idNewItem, string content);
        /// <summary>메뉴를 모달로 띄우고 TPM_RETURNCMD로 선택된 커맨드 id를 돌려준다(0 = 취소). 호출 스레드가 메시지 루프를 돈다.</summary>
        [DllImport("user32.dll")]
        static extern int TrackPopupMenu(IntPtr hMenu, int flags, int x, int y, int reserved, IntPtr hWnd, IntPtr rect);
        /// <summary>메뉴 핸들 해제.</summary>
        [DllImport("user32.dll")]
        static extern bool DestroyMenu(IntPtr hMenu);
        /// <summary>메뉴 소유 창을 전경으로 — 메뉴 밖 클릭으로 닫히게 하는 MSDN 패턴.</summary>
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        /// <summary>커서 화면 좌표 — 메뉴를 커서 위치에 띄운다.</summary>
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Point pt);
        /// <summary>exe에 박힌 아이콘 추출 — 트레이 아이콘. 실패는 Zero 또는 1.</summary>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr ExtractIcon(IntPtr hInst, string file, int index);
        /// <summary>ExtractIcon으로 얻은 아이콘 해제.</summary>
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr hIcon);
        /// <summary>시스템 전역 메시지 id 등록 — "TaskbarCreated"(Explorer 재시작 통지).</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint RegisterWindowMessage(string message);
        /// <summary>메시지 큐에 넣기 — TrackPopupMenu 직후 WM_NULL(포커스 잔류 보정).</summary>
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        const int NimAdd = 0, NimModify = 1, NimDelete = 2;                 // Shell_NotifyIcon 동작
        const int NifMessage = 1, NifIcon = 2, NifTip = 4, NifInfo = 0x10;   // NOTIFYICONDATA.uFlags — 유효 필드 표시
        const int NiifInfo = 1;   // NIIF_INFO — 풍선 아이콘(정보)
        const int GwlpWndProc = -4;                                          // SetWindowLongPtr 인덱스 — 창 프로시저
        const int MfString = 0, MfSeparator = 0x800, MfChecked = 8, MfGrayed = 1;   // AppendMenu 플래그
        const int TpmReturnCmd = 0x100, TpmRightButton = 2;                  // TrackPopupMenu 플래그
        const uint WmNull = 0;

        #endregion

        #region Fields

        // IL2CPP: 콜백은 static — 인스턴스 접근용 단일 참조 + 델리게이트 GC 보호
        static TrayIconService s_instance;
        static WndProcDelegate s_proc;
        // "TaskbarCreated" 등록 메시지 — Explorer 재시작 시 셸이 브로드캐스트.
        // HookProc(static)에서 비교하므로 static 캐시 (Install 시 1회 등록).
        static uint s_taskbarCreatedMsg;

        List<TrayMenuItem> _items;        // 메뉴 정의(TrayMenuModel.Build 결과)
        IntPtr _hWnd;                     // 서브클래싱한 Unity 창
        IntPtr _prevProc;                 // 원래 WndProc(Remove 시 복원)
        IntPtr _icon;                     // ExtractIcon 핸들(DestroyIcon 필요)
        NotifyIconData _data;             // 등록본 — TaskbarCreated 재등록에 그대로 재사용
        bool _menuOpen; // TrackPopupMenu 모달 중 재진입 가드
        readonly Queue<int> _pendingCommands = new Queue<int>();   // WndProc → Update로 넘기는 선택 커맨드(lock으로 보호)
        // WM_DISPLAYCHANGE 디바운스(D37) — WndProc이 Note, Update가 TakeDue. 시각은 Unity API 대신 Stopwatch(WndProc 문맥에서도 안전), lock으로 보호
        readonly DisplayChangeDebounce _displayChange = new DisplayChangeDebounce();
        static readonly System.Diagnostics.Stopwatch s_clock = System.Diagnostics.Stopwatch.StartNew();
#if !UNITY_EDITOR
        string _tooltip;                  // 늦은 설치(창 핸들 재시도)에 쓸 툴팁
        int _installRetryFrames;          // 창 핸들을 못 찾았을 때 남은 재시도 프레임(D20, 처음 값은 MainWindowLocator.RetryFrames) — 0이면 재시도 없음
#endif

        /// <summary>Shell_NotifyIcon 등록에 성공했는가. 에디터·실패 시 false(호출부가 작업표시줄 유지 여부를 이 값으로 정한다).</summary>
        public bool Installed { get; private set; }

#pragma warning disable 0067   // 에디터에서는 설치를 하지 않아 발화하지 않는다
        /// <summary>Install 때 창 핸들이 없어 미뤘던 설치가 재시도로 성공했을 때 한 번 — 호출부가 그때 작업표시줄 숨김을 켠다.</summary>
        public event Action InstalledLate;
#pragma warning restore 0067

        /// <summary>
        /// 트레이 아이콘 툴팁 출처(C6) — "앱 이름 + 서버 연결 상태" 같은 문구를 돌려준다. 설치기가 채우고, Update가 TooltipPollSec마다 물어
        /// 바뀌었을 때만 NIM_MODIFY로 갱신한다. null이면 설치 때의 고정 툴팁 그대로.
        /// </summary>
        public Func<string> TooltipSource;

        /// <summary>툴팁 출처를 묻는 간격(초) — 연결 상태는 초 단위로만 바뀐다(매 프레임 셸 호출 금지).</summary>
        const float TooltipPollSec = 1f;
        float _nextTooltipPoll;           // 다음 툴팁 확인 시각(unscaledTime)

        /// <summary>
        /// 디스플레이 구성이 바뀌었다(WM_DISPLAYCHANGE — 모니터 연결·분리·해상도 변경, D37). 메시지가 몰려 와도 마지막 메시지 1초 뒤에 한 번,
        /// Unity 프레임(Update)에서 발생한다. 호출부가 표시 모니터 선택을 다시 적용한다(TransparentApp.OnDisplayConfigurationChanged).
        /// </summary>
        public event Action DisplayChanged;

        #endregion

        #region Install / Remove

        /// <summary>창 핸들 없이 설치(MainWindowLocator로 찾는다).</summary>
        public void Install(List<TrayMenuItem> items, string tooltip)
            => Install(items, tooltip, IntPtr.Zero);

        /// <summary>
        /// 트레이 설치 — WndProc 서브클래싱 → 아이콘 추출 → Shell_NotifyIcon(NIM_ADD). 어느 단계든 실패하면 되돌리고 Installed=false.
        /// 창 핸들을 아직 못 찾으면 몇 프레임 동안 다시 찾아 설치하고(성공하면 InstalledLate), 끝내 못 찾으면 작업표시줄을 유지한다(D20).
        /// 프로세스당 한 인스턴스만(정적 s_instance); 에디터에서는 no-op.
        /// </summary>
        /// <param name="items">TrayMenuModel.Build 결과 (배선 불변식 검증 완료본)</param>
        /// <param name="tooltip">트레이 아이콘 호버 툴팁 (최대 127자)</param>
        /// <param name="cachedHWnd">TransparentApp이 캐시한 창 핸들 — Zero면 MainWindowLocator(정적 캐시 → 활성 창 → 자기 창 열거)로 찾는다
        /// (메인 씬에서는 GameManager.Start가 TransparentApp.Start보다 먼저라 대개 Zero로 온다)</param>
        public void Install(List<TrayMenuItem> items, string tooltip, IntPtr cachedHWnd)
        {
            _items = items;
#if !UNITY_EDITOR
            if (Installed) return;
            if (s_instance != null && s_instance != this)
            {
                Debug.LogError("[Tray] TrayIconService 중복 설치 시도 — 무시");
                return;
            }

            _tooltip = tooltip;
            var hWnd = cachedHWnd != IntPtr.Zero ? cachedHWnd : MainWindowLocator.Find();
            if (hWnd == IntPtr.Zero)
            {
                Debug.LogWarning("[Tray] 창 핸들을 아직 찾지 못함 — 몇 프레임 동안 다시 찾아 설치한다");
                _installRetryFrames = MainWindowLocator.RetryFrames;
                return;
            }
            InstallOn(hWnd);
#endif
        }

#if !UNITY_EDITOR
        /// <summary>찾은 창에 실제로 설치한다(서브클래싱 → 아이콘 → NIM_ADD). 실패하면 되돌리고 Installed=false.</summary>
        void InstallOn(IntPtr hWnd)
        {
            _hWnd = hWnd;
            s_instance = this;
            if (s_taskbarCreatedMsg == 0)
                s_taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
            if (s_proc == null) s_proc = HookProc;
            _prevProc = SetWindowLongPtr(_hWnd, GwlpWndProc, Marshal.GetFunctionPointerForDelegate(s_proc));
            if (_prevProc == IntPtr.Zero)
            {
                Debug.LogError("[Tray] WndProc 서브클래싱 실패 — 트레이 미설치");
                s_instance = null;
                return;
            }

            // 실행 파일에서 앱 아이콘 추출 — 실패(Zero/1) 시 아이콘 없이 등록
            _icon = ExtractIcon(IntPtr.Zero, ExecutablePath(), 0);
            bool hasIcon = _icon != IntPtr.Zero && _icon != (IntPtr)1;

            _data = new NotifyIconData
            {
                cbSize = Marshal.SizeOf<NotifyIconData>(),
                hWnd = _hWnd,
                uID = TrayId,
                uFlags = NifMessage | NifTip | (hasIcon ? NifIcon : 0),
                uCallbackMessage = WmTrayIcon,
                hIcon = hasIcon ? _icon : IntPtr.Zero,
                szTip = Clamp(_tooltip, 127),   // NOTIFYICONDATA.szTip은 128자(널 포함) — 넘기면 등록이 통째로 실패한다
            };
            Installed = Shell_NotifyIcon(NimAdd, ref _data);
            if (!Installed)
            {
                RestoreWndProc();
                s_instance = null;
                ScheduleAddRetry();
            }
        }

        /// <summary>등록(NIM_ADD)이 실패했을 때 다시 시도하는 횟수와 간격(초) — 합쳐 약 1분.</summary>
        const int AddRetryMax = 30;
        const float AddRetryIntervalSec = 2f;
        int _addRetriesLeft = AddRetryMax;   // 남은 재시도 횟수(이 인스턴스 수명 동안)
        float _nextAddRetryAt = -1f;         // 다음 재시도 시각(unscaledTime) — 음수면 예약 없음

        /// <summary>
        /// 등록 실패 뒤 재시도를 예약한다(점검 2026-11-17 K-22) — 로그인 직후처럼 셸(탐색기)이 아직 알림 영역을 준비하지 못했을 때 NIM_ADD가 실패하는데,
        /// 전에는 한 번 실패하면 서브클래싱까지 되돌려 TaskbarCreated도 받지 못해 그 실행 동안 트레이 아이콘이 없었다. 횟수를 다 쓰면 그만둔다(작업표시줄 유지).
        /// </summary>
        void ScheduleAddRetry()
        {
            if (_addRetriesLeft <= 0)
            {
                _nextAddRetryAt = -1f;
                Debug.LogError("[Tray] 아이콘 등록을 끝내 하지 못함 — 트레이 미설치, 작업표시줄 유지");
                return;
            }
            if (_addRetriesLeft == AddRetryMax)
                Debug.LogError($"[Tray] 아이콘 등록 실패 — 작업표시줄 유지, {AddRetryIntervalSec:0}초 간격으로 {AddRetryMax}번까지 다시 시도");
            _addRetriesLeft--;
            _nextAddRetryAt = Time.unscaledTime + AddRetryIntervalSec;
        }

        /// <summary>예약한 등록 재시도 한 번(Update) — 성공하면 늦은 설치로 알려 호출부가 그때 작업표시줄 숨김을 켠다. 실패하면 InstallOn이 다음 재시도를 예약한다.</summary>
        void RetryAdd()
        {
            _nextAddRetryAt = -1f;
            if (_icon != IntPtr.Zero && _icon != (IntPtr)1) { DestroyIcon(_icon); _icon = IntPtr.Zero; }   // InstallOn이 다시 뽑는다
            InstallOn(_hWnd);
            if (!Installed) return;
            DebugLog.Verbose("[Tray] 아이콘 등록 재시도 성공 — 트레이를 설치했다");
            try { InstalledLate?.Invoke(); }
            catch (Exception e) { Debug.LogError("[Tray] InstalledLate 처리 예외: " + e); }
        }

        /// <summary>
        /// 미뤄 둔 설치의 재시도 한 걸음(Update에서 프레임마다) — 창을 찾으면 설치하고 성공 시 InstalledLate를 한 번 알린다.
        /// 재시도 프레임을 다 쓰면 오류 로그만 남기고 작업표시줄을 유지한다(진입점 상실 방지).
        /// </summary>
        void RetryInstall()
        {
            _installRetryFrames--;
            var hWnd = MainWindowLocator.Find();
            if (hWnd != IntPtr.Zero)
            {
                _installRetryFrames = 0;
                InstallOn(hWnd);
                if (Installed)
                {
                    DebugLog.Verbose("[Tray] 창 핸들을 늦게 찾아 트레이를 설치했다");
                    try { InstalledLate?.Invoke(); }
                    catch (Exception e) { Debug.LogError("[Tray] InstalledLate 처리 예외: " + e); }
                }
                return;
            }
            if (_installRetryFrames == 0)
                Debug.LogError("[Tray] 창 핸들을 끝내 찾지 못함 — 트레이 미설치, 작업표시줄 유지");
        }
#endif

        /// <summary>이 앱이 방금 띄운 풍선 기록 — NotificationManager가 토스트 되먹임을 걸러 낼 때 대조한다.</summary>
        public OpenMascotAI.Notifications.SelfToastFilter SelfToasts { get; } = new OpenMascotAI.Notifications.SelfToastFilter();

        /// <summary>트레이 풍선 알림(자비스 notify/타이머). 미설치(에디터)면 로그만.</summary>
        public void ShowBalloon(string title, string text)
        {
            if (!Installed) { Debug.Log($"[Tray] balloon: {title} — {text}"); return; }
            // 셸이 이 풍선을 토스트로 바꿔 액션 센터에 넣고, 우리 토스트 리스너가 그걸 되잡는다 —
            // 캐릭터가 자기 알림에 반응하지 않도록 내용을 남겨 둔다(SelfToastFilter).
            SelfToasts.Remember(title, text, Time.unscaledTime);
            // 등록본(_data)은 그대로 두고 복사본에만 NIF_INFO를 얹는다 — 다음 NIM_MODIFY(재등록 등)가 풍선을 다시 띄우지 않게.
            var d = _data;
            d.uFlags |= NifInfo;
            d.szInfoTitle = Clamp(title, 63);
            d.szInfo = Clamp(text, 255);
            d.dwInfoFlags = NiifInfo;
            Shell_NotifyIcon(NimModify, ref d);
        }

        /// <summary>
        /// 트레이 아이콘 툴팁을 바꾼다(C6) — 같은 문구면 아무것도 하지 않는다. 설치 전(창 핸들 재시도 중)이면 늦은 설치가 쓸 문구만 바꾼다.
        /// 등록본(_data)을 고쳐 두므로 Explorer 재시작 재등록(TaskbarCreated)에도 최신 문구가 쓰인다. 에디터에서는 no-op.
        /// </summary>
        public void SetTooltip(string tooltip)
        {
#if !UNITY_EDITOR
            tooltip = Clamp(tooltip, 127);
            if (tooltip == _tooltip) return;
            _tooltip = tooltip;
            if (!Installed) return;
            _data.szTip = tooltip;
            if (!Shell_NotifyIcon(NimModify, ref _data)) DebugLog.Verbose("[Tray] 툴팁 갱신 실패");
#endif
        }

        /// <summary>툴팁 출처를 주기적으로 묻고 바뀌었으면 갱신한다 — 출처가 던져도 트레이는 계속 돈다.</summary>
        void PollTooltip()
        {
            if (TooltipSource == null || Time.unscaledTime < _nextTooltipPoll) return;
            _nextTooltipPoll = Time.unscaledTime + TooltipPollSec;
            try { SetTooltip(TooltipSource()); }
            catch (Exception e) { DebugLog.Verbose("[Tray] 툴팁 출처 예외: " + e.Message); }
        }

        /// <summary>ByValTStr 고정 버퍼 길이에 맞춰 자른다(널 자리 하나를 뺀 max).</summary>
        static string Clamp(string s, int max)
        {
            s = s ?? string.Empty;
            return s.Length > max ? s.Substring(0, max) : s;
        }

        /// <summary>종료 시 아이콘 제거(안 지우면 셸에 유령 아이콘이 남는다).</summary>
        void OnApplicationQuit() => Remove();
        /// <summary>파괴 시 아이콘 제거·WndProc 복원.</summary>
        void OnDestroy() => Remove();

        /// <summary>아이콘 삭제 → WndProc 복원 → 아이콘 핸들 해제 → 단일 인스턴스 참조 해제. 여러 번 불러도 안전.</summary>
        void Remove()
        {
#if !UNITY_EDITOR
            if (Installed)
            {
                Shell_NotifyIcon(NimDelete, ref _data);
                Installed = false;
            }
            RestoreWndProc();
            if (_icon != IntPtr.Zero && _icon != (IntPtr)1)
            {
                DestroyIcon(_icon);
                _icon = IntPtr.Zero;
            }
            if (s_instance == this) s_instance = null;
#endif
        }

        /// <summary>원래 Unity WndProc으로 되돌린다 — 이걸 빼먹으면 소멸한 델리게이트로 메시지가 들어와 크래시한다.</summary>
        void RestoreWndProc()
        {
            if (_prevProc != IntPtr.Zero && _hWnd != IntPtr.Zero)
            {
                SetWindowLongPtr(_hWnd, GwlpWndProc, _prevProc);
                _prevProc = IntPtr.Zero;
            }
        }

        /// <summary>빌드 실행 파일 경로 — Application.dataPath("…\App_Data")에서
        /// "_Data"를 떼고 ".exe"를 붙인다. 재시작 액션(설치기)도 이 경로를 쓴다.</summary>
        public static string ExecutablePath()
        {
            var p = Application.dataPath.Replace('/', '\\');
            const string suffix = "_Data";
            return p.EndsWith(suffix, StringComparison.Ordinal)
                ? p.Substring(0, p.Length - suffix.Length) + ".exe"
                : p + ".exe"; // 비표준 배치 폴백 (스탠드얼론 빌드에선 도달 불가)
        }

        #endregion

        #region WndProc / Menu

        /// <summary>
        /// 서브클래싱된 WndProc(네이티브 메시지 루프에서 호출). 트레이 콜백(WM_USER+1)은 클릭이면 메뉴를 띄우고 삼킨다;
        /// TaskbarCreated는 아이콘을 재등록한 뒤 원 프로시저로도 넘긴다; 나머지는 전부 CallWindowProc. 예외는 여기서 막는다(네이티브로 새면 크래시).
        /// </summary>
        [AOT.MonoPInvokeCallback(typeof(WndProcDelegate))]
        static IntPtr HookProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            var self = s_instance;
            if (self == null || self._prevProc == IntPtr.Zero)
                return DefWindowProc(hWnd, msg, wParam, lParam); // 인스턴스 소멸 후 잔여 메시지 방어

            try
            {
                // 디스플레이 변경 — 시각만 적어 두고(디바운스) 원 프로시저로도 넘긴다(Unity도 이 메시지를 처리한다).
                if (msg == WmDisplayChange)
                    lock (self._displayChange) self._displayChange.Note(s_clock.Elapsed.TotalSeconds);
                if (msg == WmTrayIcon && wParam.ToInt64() == TrayId)
                {
                    long ev = lParam.ToInt64() & 0xFFFF;
                    if (ev == WmRButtonUp || ev == WmLButtonUp) self.ShowMenu();
                    return IntPtr.Zero;
                }
                // Explorer 재시작 — 트레이 영역이 새로 생성돼 기존 아이콘이 소실된다.
                // 아이콘 퇴역(P6) 후 트레이가 유일 진입점이므로 재등록은 필수.
                // 처리 후에도 아래 CallWindowProc으로 원 WndProc에 전달(브로드캐스트 관례).
                if (s_taskbarCreatedMsg != 0 && msg == s_taskbarCreatedMsg && self.Installed)
                {
                    // 셸이 기존 등록을 아직 들고 있으면 NIM_ADD가 실패한다(재등록 오탐,
                    // P6 리뷰) — NIM_MODIFY 폴백으로 기존 등록을 갱신하고, 둘 다
                    // 실패했을 때만 진짜 소실로 보고한다.
                    if (!Shell_NotifyIcon(NimAdd, ref self._data) &&
                        !Shell_NotifyIcon(NimModify, ref self._data))
                        Debug.LogError("[Tray] TaskbarCreated 재등록 실패 — 트레이 진입점 소실 위험");
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[Tray] 메뉴 처리 예외: " + e.Message);
            }
            return CallWindowProc(self._prevProc, hWnd, msg, wParam, lParam);
        }

        /// <summary>
        /// 메뉴를 만들어 커서 위치에 모달로 띄우고, 선택된 커맨드를 _pendingCommands에 넣는다(실행은 Update). WndProc 문맥에서 불리므로
        /// 여기서 Unity API를 부르지 않는다. 체크·회색 상태는 띄울 때마다 델리게이트로 다시 묻는다.
        /// </summary>
        void ShowMenu()
        {
            if (_menuOpen) return; // TrackPopupMenu 모달 중 트레이 재클릭 재진입 방지
            var menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;
            _menuOpen = true;
            try
            {
                foreach (var item in _items)
                {
                    if (item == null) continue;   // 배선 실수로 null이 섞여도 메뉴 전체가 죽지 않게
                    if (item.Kind == TrayItemKind.Separator)
                    {
                        AppendMenu(menu, MfSeparator, IntPtr.Zero, null);
                        continue;
                    }
                    int flags = MfString;
                    if (item.Kind == TrayItemKind.Toggle && item.IsChecked != null && item.IsChecked())
                        flags |= MfChecked;
                    // 잠금 중 항목은 회색(선택 불가) — 메뉴가 잠금 우회 통로로 보이지 않게.
                    if (item.IsEnabled != null && !item.IsEnabled())
                        flags |= MfGrayed;
                    // 문구도 띄울 때마다 묻는다 — "먼저 말 걸기 30분 쉬기 (12분 남음)"처럼 바뀌는 항목(F13). Unity API를 부르지 않는 순수 델리게이트다.
                    // Win32 메뉴는 '&'를 단축키 표시로 먹으므로 '&&'로 넣는다(영어 "Lock & password" — 캐릭터 앱 C9, C7·C8 검토 후속 I-3).
                    AppendMenu(menu, flags, (IntPtr)item.CommandId, TrayMenuModel.NativeLabel(item.DisplayLabel));
                }

                // 메뉴 밖 클릭으로 닫히게 하려면 소유 창이 전경이어야 함 (MSDN 권장 패턴)
                SetForegroundWindow(_hWnd);
                GetCursorPos(out var pt);
                // TPM_RETURNCMD — WM_COMMAND 대신 선택 커맨드를 반환값으로 수령
                int cmd = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, 0, _hWnd, IntPtr.Zero);
                // MS 권장 패턴 — TrackPopupMenu 직후 WM_NULL을 소유 창에 던져
                // 메뉴 밖 클릭 시 메뉴가 닫히지 않는 포커스 잔류 문제를 보정.
                PostMessage(_hWnd, WmNull, IntPtr.Zero, IntPtr.Zero);
                if (cmd > 0)
                    lock (_pendingCommands) _pendingCommands.Enqueue(cmd);
            }
            finally
            {
                DestroyMenu(menu);
                _menuOpen = false;
            }
        }

        /// <summary>미뤄 둔 설치가 있으면 한 걸음 재시도한 뒤, 큐에 쌓인 메뉴 커맨드를 메인 스레드에서 실행한다 —
        /// 실행 직전 IsEnabled를 다시 묻고, 한 항목의 예외가 나머지를 막지 않게 한다.</summary>
        void Update()
        {
#if !UNITY_EDITOR
            if (_installRetryFrames > 0 && !Installed) RetryInstall();
            // 등록(NIM_ADD) 실패 뒤의 한정 횟수 재시도(K-22)
            if (_nextAddRetryAt >= 0f && !Installed && Time.unscaledTime >= _nextAddRetryAt) RetryAdd();
#endif
            PollTooltip();   // 연결 상태 툴팁(C6) — 아래 커맨드 루프는 큐가 비면 return하므로 그보다 먼저
            bool displayDue;
            lock (_displayChange) displayDue = _displayChange.TakeDue(s_clock.Elapsed.TotalSeconds);
            if (displayDue)
            {
                DebugLog.Verbose("[Tray] 디스플레이 구성 변경 — 표시 모니터를 다시 적용");
                try { DisplayChanged?.Invoke(); }
                catch (Exception e) { Debug.LogError("[Tray] 디스플레이 변경 처리 예외: " + e); }
            }
            // WndProc(네이티브 재진입 문맥)에서 바로 실행하지 않고 Unity 프레임에서 소비
            while (true)
            {
                int cmd;
                lock (_pendingCommands)
                {
                    if (_pendingCommands.Count == 0) return;
                    cmd = _pendingCommands.Dequeue();
                }
                var item = _items?.Find(i => i.CommandId == cmd);
                if (item?.Execute == null) continue;
                // 메뉴를 띄운 뒤 잠금이 켜졌을 수 있다(큐 소비는 다음 프레임) — 실행 시점에 재판정.
                if (item.IsEnabled != null && !item.IsEnabled()) continue;
                try { item.Execute(); }
                catch (Exception e)
                {
                    // 한 항목의 예외가 남은 큐 소비를 끊으면 안 된다 — 로그 후 계속
                    Debug.LogError($"[Tray] '{item.Label}' 실행 예외: {e}");
                }
            }
        }

        #endregion
    }
}
