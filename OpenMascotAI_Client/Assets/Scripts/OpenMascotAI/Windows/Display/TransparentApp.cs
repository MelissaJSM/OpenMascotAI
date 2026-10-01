// ──────────────────────────────────────────────────────────────────────────────
// Windows/Display/TransparentApp.cs
// 투명 전체화면 창(MonoBehaviour) — DWM 프레임 확장 + WS_EX_LAYERED로 배경을 투명하게 하고, 클릭 투과(WS_EX_TRANSPARENT)·최상위·
// 캡처 제외(SetWindowDisplayAffinity)·툴 창(작업표시줄 숨김)·표시 모니터 이동을 관리한다. 실빌드 전용(#if !UNITY_EDITOR).
// GameManager가 들고 있고 ClickThroughController(SetWindows로 투과 전환)·설정 커밋(ApplyMonitorSelection)·UI 설치기(EnableToolWindow)·
// 파일 대화상자를 여는 카드 컨트롤러(EnableInteractionForDialog)가 부른다. 메인 창 핸들은 MainWindowLocator로 찾고, 못 찾으면 몇 프레임 다시 찾는다(D20).
// 인트로(IntroFlowController)는 클릭 투과 게이트(SetWindows)와 [변경 내용 보기] 동안의 최상위 해제(Topmost)에 쓴다. 메인 씬은 외부 링크를
// 열 때 같은 Topmost 플래그를 내린다(ExternalLinks, K3 후속). 마스코트 표시 토글(트레이·자비스 hide/show, C10)도 여기서 창을 숨기고 보인다.
// EN: The transparent full-screen host window. Makes the Unity window see-through via DWM frame extension +
//     WS_EX_LAYERED, toggles click-through, topmost, capture exclusion, tool-window style and target-monitor
//     moves. Build-only; driven by GameManager/InputHandler, settings commit and the UI installer.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

using OpenMascotAI.Windows.Process;
namespace OpenMascotAI.Windows.Display
{
    /// <summary>
    /// Windows API를 사용하여 Unity 창을 투명하게 만들고, 마우스 클릭 투과(Click-through) 기능을 제어하는 클래스입니다.
    /// </summary>
    public class TransparentApp : MonoBehaviour
    {
        #region Win32 API Definitions (Win32 API 정의)

        /// <summary>DWM MARGINS — LeftWidth = -1이면 프레임을 클라이언트 전체로 확장(= 창 전체가 알파 합성 대상).</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Margins
        {
            public int LeftWidth;
            public int RightWidth;
            public int TopHeight;
            public int BottomHeight;
        }

        // 메인 창 핸들은 MainWindowLocator(캐시 → 활성 창 → 창 열거)가 찾는다(D20) — 예전의 GetActiveWindow 선언은 없앴다.

        /// <summary>확장 스타일 읽기. GWL_EXSTYLE는 32비트 값이라 x64에서도 Ptr 판 없이 충분하다.</summary>
        [DllImport("user32.dll")]
        public static extern uint GetWindowLong(IntPtr hWnd, int nIndex);

        /// <summary>확장 스타일 쓰기 — 레이어드·투과·툴 창 플래그 조립(SetWindows).</summary>
        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);

        /// <summary>Z순서 맨 위로 — SetWindows에서 최상위 재적용 전에.</summary>
        [DllImport("user32.dll")]
        public static extern int BringWindowToTop(IntPtr hwnd);

        /// <summary>최상위/비최상위 전환·전체화면 배치·SWP_FRAMECHANGED 통지.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        /// <summary>DWM 프레임을 클라이언트 영역으로 확장 — 투명화의 핵심(DWM이 클라이언트 알파를 합성하게 된다). 반환 HRESULT는 자가 점검에 쓴다.</summary>
        [DllImport("Dwmapi.dll")]
        public static extern uint DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

        /// <summary>DWM 합성 켜짐 여부 — 자가 점검(꺼져 있으면 투명화 불가).</summary>
        [DllImport("Dwmapi.dll")]
        static extern int DwmIsCompositionEnabled(out bool enabled);

        /// <summary>창 숨김(SW_HIDE) — 종료 시 스타일 복원 전에 검은 프레임이 보이지 않게.</summary>
        // 🔥 [핵심 추가] 창을 숨기기 위한 ShowWindow API
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        /// <summary>창 표시 어피니티 — WDA_EXCLUDEFROMCAPTURE면 스크린샷·녹화·리얼톡 캡처에 우리 창이 찍히지 않는다.</summary>
        // 창을 모든 화면 캡처에서 제외하기 위한 API (Win10 2004+)
        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        #endregion

        #region Constants & Fields (상수 및 필드)

        // 윈도우 핸들 및 플래그
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private static readonly IntPtr HwndNotTopmost = new IntPtr(-2); // 최상위 해제용 핸들
        private IntPtr _hWnd;
        private uint _originalStyle; // 앱 시작 전의 원래 윈도우 스타일 백업

        /// <summary>
        /// 현재 윈도우 핸들
        /// </summary>
        public IntPtr HWnd
        {
            get => _hWnd;
            set => _hWnd = value;
        }

        /// <summary>
        /// 메인 창 핸들 — WorkAreaProvider 등 정적 소비자용. 에디터에서는 Zero
        /// (Start가 실빌드 전용이라 잡지 않는다). 창 초기화(TryInitializeWindow)가 MainWindowLocator로 찾아 채운다.
        /// </summary>
        public static IntPtr MainWindowHandle { get; private set; }

        private const uint SwpNosize = 0x0001;
        private const uint SwpNomove = 0x0002;
        private const uint SwpFramechanged = 0x0020; // 스타일 변경을 셸에 통지
        private const uint SwpNoactivate = 0x0010;   // 활성화하지 않음 — 최상위만 내릴 때 앞으로 끌어올리지 않게
        /// <summary>GetWindowLong/SetWindowLong 인덱스 — 확장 스타일.</summary>
        public const int GwlExstyle = -20;
        /// <summary>WS_EX_LAYERED — 알파 합성 창(투명화 전제).</summary>
        public const uint WsExLayered = 0x00080000;
        /// <summary>WS_EX_TRANSPARENT — 마우스 입력이 창을 통과해 아래 창으로 간다(클릭 투과 모드).</summary>
        public const uint WsExTransparent = 0x00000020;
        /// <summary>WS_EX_TOOLWINDOW — 작업표시줄/Alt+Tab에서 숨김.</summary>
        public const uint WsExToolWindow = 0x00000080; // 작업표시줄/Alt+Tab에서 숨김

        // 🔥 [핵심 추가] 창 숨김 명령어 상수
        private const int SwHide = 0;

        // 창 표시 어피니티 상수 (SetWindowDisplayAffinity)
        private const uint WdaNone = 0x00000000;
        private const uint WdaExcludeFromCapture = 0x00000011;

        /// <summary>
        /// 스크린샷·화면 녹화에 이 창(캐릭터·UI)을 포함할지 전환한다 (6차).
        ///
        /// 기본은 제외(WDA_EXCLUDEFROMCAPTURE) — 사용자 눈에는 보이지만 BitBlt·DXGI·
        /// Graphics Capture 결과에는 빠진다. 설정에서 켜면 WDA_NONE으로 되돌려 캡처에
        /// 함께 찍힌다. 에디터에서는 창 핸들을 잡지 않으므로 아무 일도 하지 않는다.
        /// </summary>
        public void ApplyCaptureVisibility(bool visible)
        {
            if (_hWnd == IntPtr.Zero) return;
            bool ok = SetWindowDisplayAffinity(_hWnd, visible ? WdaNone : WdaExcludeFromCapture);
            if (!ok)
                Debug.LogWarning("[TransparentApp] SetWindowDisplayAffinity 실패 — " +
                                 "Win10 2004 미만일 수 있다(캡처 제외가 적용되지 않음)");
            else DebugLog.Verbose($"[TransparentApp] 캡처 포함 = {visible}");
        }

        // 상태 변수
        private bool _toggle = true;

        // 최상위(HWND_TOPMOST) 여부 — 기본 true. 인트로가 [변경 내용 보기]로 브라우저를 띄운 동안만 내린다(K3 검토).
        private bool _topmost = true;

        // 작업표시줄 숨김(WS_EX_TOOLWINDOW) 여부 — 트레이 설치 성공 시에만 켜진다
        // (진입점 상실 방지: 트레이 없이 작업표시줄까지 사라지면 조작 불가).
        private bool _toolWindow;

        /// <summary>EXSTYLE 조립 시 합류할 툴윈도우 플래그 (미설정이면 0).</summary>
        private uint ToolWindowFlag => _toolWindow ? WsExToolWindow : 0u;

        /// <summary>
        /// 클릭 투과 여부 (true: 클릭 가능, false: 클릭 투과)
        /// </summary>
        public bool Toggle
        {
            get => _toggle;
            set => _toggle = value;
        }

        /// <summary>
        /// 최상위(HWND_TOPMOST) 여부 — 기본 true. false면 SetWindows가 최상위를 해제만 하고 앞으로 끌어올리지 않는다:
        /// 인트로는 최상위 전체 화면(어둠막)이라 [변경 내용 보기]로 연 브라우저가 그 아래 깔렸다(K3 검토). 바꾼 뒤 SetWindows로 적용한다.
        /// </summary>
        public bool Topmost
        {
            get => _topmost;
            set => _topmost = value;
        }

        /// <summary>디버그 탭 표시용: true면 "프로그램 집중 모드"(클릭 가능), false면 "윈도우 집중 모드"(클릭 투과).</summary>
        public bool IsProgramFocus => _toggle;

        /// <summary>
        /// 마스코트 창이 보이는가(C10) — 트레이·우클릭 '마스코트 표시' 체크와 자비스 'mascot hide/show'가 같은 상태(창의 실제 표시 여부)를 본다.
        /// 창 핸들이 없으면(에디터·초기화 전) 보이는 것으로 친다.
        /// </summary>
        public bool MascotVisible => _hWnd == IntPtr.Zero || OpenMascotAI.Native.Win32.IsWindowVisible(_hWnd);

        /// <summary>
        /// 마스코트 창을 숨기거나 다시 보인다(C10). 보일 때는 앞으로 가져온다 — 숨겨 둔 사이 다른 창이 위에 올라와 있다.
        /// 숨김은 SW_HIDE라 트레이 아이콘·WndProc·Unity 갱신은 그대로 돈다(트레이가 복구 경로). 핸들이 없으면 아무것도 하지 않는다.
        /// </summary>
        public void SetMascotVisible(bool visible)
        {
            if (_hWnd == IntPtr.Zero) return;
            OpenMascotAI.Native.Win32.ShowWindow(_hWnd, visible ? OpenMascotAI.Native.Win32.SW_SHOW : OpenMascotAI.Native.Win32.SW_HIDE);
            if (visible) OpenMascotAI.Native.Win32.SetForegroundWindow(_hWnd);
            DebugLog.Verbose($"[TransparentApp] 마스코트 표시 = {visible}");
        }

        /// <summary>
        /// 창을 앞으로 가져와 키보드 입력을 받게 한다(입력창 열기 핫키, 보고서 F8/C9) — 클릭 투과 여부와 무관하게 키 입력은 포그라운드 창으로 간다.
        /// 핫키를 받은 프로세스라 포그라운드 전환이 허용된다. 숨겨 둔 창(마스코트 표시 끔)은 드러내지 않는다. 핸들이 없으면 아무것도 하지 않는다.
        /// </summary>
        public void FocusForKeyboard()
        {
            if (_hWnd == IntPtr.Zero || !MascotVisible) return;
            OpenMascotAI.Native.Win32.SetForegroundWindow(_hWnd);
        }

        /// <summary>기동 자가 점검 결과(TransparentWindowRules.SelfCheck) — 에디터에선 null. 디버그 탭·로그용.</summary>
        public static string SelfCheckReport { get; private set; }
        public static bool SelfCheckOk { get; private set; }

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        // 구 Awake(TextManager 획득 → DebugText 갱신용)는 디버그 탭 전환으로 제거 — 표시는 IsProgramFocus로 읽는다.

#if !UNITY_EDITOR
        // 메인 창 초기화(투명화·스타일·배치)를 마쳤는가 — 핸들을 못 찾은 채 Start가 끝나면 false로 남고,
        // 재시도 코루틴(RetryInitializeWindow)이나 SetWindows(EnsureWindow)가 다시 찾아 초기화한다(D20).
        bool _windowReady;

        /// <summary>
        /// 실빌드 기동(씬마다 다시 돈다): 자동 시작 동기화 → 메인 창 초기화(TryInitializeWindow). 핸들을 아직 못 찾았으면
        /// 몇 프레임 동안 다시 찾는다(RetryInitializeWindow) — 다른 앱이 전경이면 GetActiveWindow가 NULL이라(D20).
        /// </summary>
        void Start()
        {
            Application.runInBackground = true;

            // IntroScene에는 GameManager가 없고 설정 로드는 IntroFlowController.Run의 FadeIn 뒤에야
            // 일어나므로, 프레임 0의 이 Start가 먼저 돈다 — 초기화를 자체 보증하지 않으면
            // Current==null NRE로 아래 창 스타일 블록(레이어드·최상위·전체화면)이 통째로 빠진다.
            S.EnsureInitialized();

            // 자동 시작 값 갱신 — 업데이트·폴더 이동으로 exe 경로가 바뀌어도 유지. 토글 OFF면 손대지 않는다.
            if (S.Current.misc.launchOnStartup) StartupRegistrar.Sync(true);

            if (!TryInitializeWindow())
            {
                Debug.LogWarning("[TransparentApp] 메인 창 핸들을 아직 찾지 못함 — 몇 프레임 동안 다시 찾는다");
                StartCoroutine(RetryInitializeWindow());
            }
        }

        /// <summary>초기화가 끝났거나 지금 끝낼 수 있으면 true — 핸들이 필요한 공개 동작(SetWindows)이 먼저 부른다.</summary>
        bool EnsureWindow() => _windowReady || TryInitializeWindow();

        /// <summary>
        /// 메인 창을 찾아(MainWindowLocator: 캐시 → 활성 창 → 자기 pid의 UnityWndClass 창 열거) 초기화한다 — 캡처 어피니티 → 원래 스타일 백업
        /// → DWM 프레임 확장 + WS_EX_LAYERED → 자가 점검 → 최상위 전체화면(저장된 표시 모니터가 있으면 좌표 스냅 없이 MoveToDisplay로).
        /// 이미 끝났으면 true, 핸들을 못 찾으면 false(아무것도 바꾸지 않는다).
        /// </summary>
        bool TryInitializeWindow()
        {
            if (_windowReady) return true;
            var h = MainWindowLocator.Find();
            if (h == IntPtr.Zero) return false;
            _hWnd = h;
            MainWindowHandle = h;
            _windowReady = true;

            // 앱 창(아바타 + 오버레이)을 모든 화면 캡처에서 제외한다.
            // 사용자에게는 정상적으로 보이지만, BitBlt/DXGI/Graphics Capture 결과에는 빠진다.
            // 저장된 설정에 따라 캡처 제외 여부를 정한다 (6차) — 기본은 보임.
            ApplyCaptureVisibility(S.Current.desktop.captureVisible);

            // 창 속성을 변경하기 전에 원래 상태 백업
            _originalStyle = GetWindowLong(_hWnd, GwlExstyle);

            int screenWidth = UnityEngine.Display.main.systemWidth;
            int screenHeight = UnityEngine.Display.main.systemHeight;

            Margins margins = new Margins { LeftWidth = -1 };
            int dwmHr = unchecked((int)DwmExtendFrameIntoClientArea(_hWnd, ref margins));

            // 기동 순서 주의: 설치기(EnableToolWindow)가 Start보다 먼저 돌면
            // _toolWindow만 세워져 있으므로 여기서 합류한다. 클릭 투과 여부는 Toggle을 따른다 — 정상 기동에선 아직 기본값(클릭 가능)이고,
            // 핸들을 늦게 찾은 경우엔 그 사이 ClickThroughController가 바꿔 둔 값이 맞다.
            SetWindowLong(_hWnd, GwlExstyle, (_toggle ? WsExLayered : (WsExLayered | WsExTransparent)) | ToolWindowFlag);
            RunSelfCheck(dwmHr);

            bool hasTarget = !string.IsNullOrEmpty(S.Current.desktop.targetMonitor);
            if (hasTarget)
            {
                // 표시 모니터가 저장돼 있으면 주 모니터 좌표로 스냅하지 않는다 — 씬 전환
                // (Intro→Main)마다 Start가 다시 돌므로, 스냅하면 매 기동 주 모니터 왕복
                // 플래시가 보인다(최종 리뷰). 위치·해상도는 MoveToDisplay 코루틴이 잡는다.
                SetWindowPos(_hWnd, HwndTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove);
                ApplyMonitorSelection();
            }
            else
            {
                SetWindowPos(_hWnd, HwndTopmost, 0, 0, screenWidth, screenHeight, 0);
                Screen.SetResolution(screenWidth, screenHeight, FullScreenMode.FullScreenWindow);
            }
            return true;
        }

        /// <summary>
        /// 핸들을 못 찾고 Start가 끝났을 때 — 매 프레임 다시 찾아 초기화한다(다른 경로가 먼저 끝내면 그만둔다). MainWindowLocator.RetryFrames 안에
        /// 끝내 못 찾으면 경고를 남기고 자가 점검에 "창 핸들 0"을 기록한다(디버그 탭에 보인다).
        /// </summary>
        System.Collections.IEnumerator RetryInitializeWindow()
        {
            for (int i = 0; i < MainWindowLocator.RetryFrames; i++)
            {
                yield return null;
                if (_windowReady) yield break;
                if (TryInitializeWindow())
                {
                    DebugLog.Verbose($"[TransparentApp] 메인 창 핸들을 {i + 1}프레임 뒤에 찾음");
                    yield break;
                }
            }
            Debug.LogWarning("[TransparentApp] 메인 창 핸들을 끝내 찾지 못함 — 투명 창·클릭 투과·트레이가 빠진다");
            RunSelfCheck(0);
        }

        /// <summary>
        /// 투명 창 전제 자가 점검(2026-09-10 투명화 검토): 창 핸들 · D3D11 · DWM 확장 프레임 성공 · DWM 합성 켜짐 · WS_EX_LAYERED 적용.
        /// 실패해도 기동은 계속한다 — 검은 전체화면 창이 "왜" 떴는지 로그·디버그 탭에서 알 수 있게만 한다.
        /// 플립 모델 스왑체인 ON은 런타임에서 직접 못 읽지만(빌드 가드가 막는다) 그 경우 DWM이 알파를 무시하므로 증상은 같다.
        /// </summary>
        void RunSelfCheck(int dwmHr)
        {
            bool composition = false;
            try { if (DwmIsCompositionEnabled(out var e) == 0) composition = e; } catch (Exception) { composition = false; }
            bool hasHandle = _hWnd != IntPtr.Zero;
            uint ex = hasHandle ? GetWindowLong(_hWnd, GwlExstyle) : 0u;
            SelfCheckOk = OpenMascotAI.Settings.TransparentWindowRules.SelfCheck(
                (int)SystemInfo.graphicsDeviceType, dwmHr, composition, ex, hasHandle, out var report);
            SelfCheckReport = report;
            if (SelfCheckOk) DebugLog.Verbose("[TransparentApp] " + report);
            else Debug.LogWarning("[TransparentApp] " + report + " — 투명화가 안 되면 Player Settings(D3D11 단독·DXGI 플립 모델 OFF)부터 확인");
        }

        /// <summary>종료 시 창을 숨긴 뒤 확장 스타일·DWM 프레임·최상위를 원래대로 되돌린다(검은 전체화면 깜빡임 방지).</summary>
        // 🔥 [핵심 수정] 앱 종료 시 창을 먼저 숨긴 후 안전하게 스타일 복원
        void OnApplicationQuit()
        {
            if (_hWnd != IntPtr.Zero)
            {
                // 1. 유니티가 꺼지기 전에 화면에서 창을 먼저 지워버림 (검은 화면 깜빡임 차단)
                ShowWindow(_hWnd, SwHide);

                // 2. 보이지 않는 상태에서 안전하게 원래 윈도우 스타일로 복구 (투명 해제)
                SetWindowLong(_hWnd, GwlExstyle, _originalStyle);

                // 3. DWM 확장 프레임 초기화 (전체 영역 확장 취소)
                Margins margins = new Margins { LeftWidth = 0, RightWidth = 0, TopHeight = 0, BottomHeight = 0 };
                DwmExtendFrameIntoClientArea(_hWnd, ref margins);

                // 4. 최상위(Topmost) 속성 해제
                SetWindowPos(_hWnd, HwndNotTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove);
            }
        }
#endif

        #endregion

        #region Window Control (윈도우 제어)

        /// <summary>
        /// 현재 Toggle 값대로 확장 스타일을 재적용하고 Topmost 값대로 Z순서를 맞춘다 — Toggle true면 클릭 가능(LAYERED), false면 클릭 투과(LAYERED|TRANSPARENT).
        /// Topmost면 앞으로 올려 최상위로, 아니면 최상위만 해제한다(활성화·끌어올리기 없음 — 이미 최상위가 아니면 Z순서는 그대로).
        /// ClickThroughController가 집중 모드 전환마다, IntroFlowController가 기동 시·클릭 투과 게이트·최상위 전환 때, 파일 대화상자를 닫은 카드 컨트롤러가
        /// 복원용으로 부른다. 실빌드에서만 의미 있다(핸들 필요).
        /// 실빌드에서 아직 메인 창을 못 찾았으면 먼저 찾아 초기화하고(D20), 그래도 없으면 아무것도 하지 않는다(핸들 0으로 Win32를 부르지 않는다).
        /// </summary>
        public void SetWindows()
        {
#if !UNITY_EDITOR
            if (!EnsureWindow()) return;
#endif
            if (_topmost)
            {
                BringWindowToTop(_hWnd);
                // SWP_NOMOVE 필수 — 없으면 (0,0)=주 모니터로 끌려가 표시 모니터 이동이 첫 전환에 풀린다
                SetWindowPos(_hWnd, HwndTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove);
            }
            else
            {
                // 최상위만 해제한다 — BringWindowToTop·활성화를 하면 브라우저 위로 다시 올라온다(K3 검토)
                SetWindowPos(_hWnd, HwndNotTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove | SwpNoactivate);
            }

            uint flags = (_toggle ? WsExLayered : (WsExLayered | WsExTransparent)) | ToolWindowFlag;
            SetWindowLong(_hWnd, GwlExstyle, flags);
        }

        #endregion

        #region Monitor Selection (표시 모니터)

        /// <summary>
        /// 표시 모니터 이동이 끝나고 해상도가 목표 모니터 크기로 반영된 뒤 발화 — 캐릭터 위치 재검사용
        /// (스펙 2026-09-14 monitor-switch-recenter §4-2). 새 이동 요청으로 중단된 이동은 발화하지 않는다.
        /// 에디터에서는 모니터 이동이 no-op이라 발화하지 않는다.
        /// </summary>
        public event System.Action DisplayMoved;

#if !UNITY_EDITOR
        // 진행 중인 모니터 이동 — 새 요청이 오면 이전 이동을 중단하고 갈아탄다
        // (두 이동이 겹치면 낡은 검증이 새 이동을 실패로 판정해 창모드 폴백으로 떨어뜨린다).
        Coroutine _moveRoutine;
#endif

        /// <summary>
        /// 저장된 표시 모니터(desktop.targetMonitor)로 창을 옮긴다 — 기동 시(Start)와
        /// 설정 확인 커밋 시(RunCommitSideEffects) 호출. 라벨이 현재 목록에 없으면
        /// (모니터 분리·구성 변경) 주 모니터 폴백 — 설정값은 지우지 않는다(재연결 시 복귀).
        /// 에디터에서는 창 핸들이 없어 아무 일도 하지 않는다.
        /// </summary>
        public void ApplyMonitorSelection()
        {
#if !UNITY_EDITOR
            if (_hWnd == IntPtr.Zero) return;
            S.EnsureInitialized();
            string saved = S.Current.desktop.targetMonitor;

            var displays = new System.Collections.Generic.List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            if (displays.Count == 0)
            {
                Debug.LogWarning("[TransparentApp] 디스플레이 목록이 비어 있음 — 모니터 이동 생략");
                return;
            }

            var descs = new System.Collections.Generic.List<Layout.MonitorSelectionModel.MonitorDesc>(displays.Count);
            foreach (var d in displays)
                descs.Add(new Layout.MonitorSelectionModel.MonitorDesc(d.name, d.width, d.height));
            var labels = Layout.MonitorSelectionModel.BuildLabels(descs);

            int idx = Layout.MonitorSelectionModel.ResolveIndex(saved, labels);
            if (idx < 0 && !string.IsNullOrEmpty(saved))
                Debug.LogWarning($"[TransparentApp] 저장된 모니터 '{saved}' 미발견 — 주 모니터 폴백 (설정은 보존)");
            if (_moveRoutine != null) StopCoroutine(_moveRoutine);
            _moveRoutine = StartCoroutine(MoveToDisplay(displays[Mathf.Max(0, idx)]));
#endif
        }

        /// <summary>
        /// 실행 중 디스플레이 구성이 바뀌었다(모니터 연결·분리·해상도 변경 — 트레이 WndProc의 WM_DISPLAYCHANGE, 1초 디바운스, D37).
        /// 표시 모니터 선택을 다시 적용한다 — 지정한 모니터가 사라졌으면 주 모니터로, 해상도가 바뀌었으면 새 크기로 옮기고 캡처 영역도 갱신된다
        /// (진행 중 이동은 끊고 갈아탄다). 이동 뒤 위치 재검사(DisplayMoved → LoadLive2DLocation)는 자동 복구 위치를 저장하지 않는다(스펙 2026-09-14).
        /// 메인 창을 아직 못 찾았으면 MainWindowLocator로 다시 찾아 초기화부터 한다(D20). 에디터에서는 아무것도 하지 않는다.
        /// </summary>
        public void OnDisplayConfigurationChanged()
        {
#if !UNITY_EDITOR
            if (!EnsureWindow()) return;
            if (_hWnd == IntPtr.Zero) return;
            DebugLog.Verbose("[TransparentApp] 디스플레이 구성 변경 — 표시 모니터 다시 적용");
            ApplyMonitorSelection();
#endif
        }

#if !UNITY_EDITOR
        /// <summary>
        /// 이동 → 해상도 재설정 → 캡처 좌표 갱신. FullScreenWindow 상태의 직접 이동이
        /// 무시되는 환경 폴백으로 창모드 경유를 둔다(이동 성공은 HMONITOR 변화 +
        /// 모니터 크기 일치로 판정).
        /// </summary>
        System.Collections.IEnumerator MoveToDisplay(DisplayInfo target)
        {
            IntPtr before = MonitorInterop.MonitorHandleOf(_hWnd);

            var op = Screen.MoveMainWindowTo(in target, Vector2Int.zero);
            while (op != null && !op.isDone) yield return null;
            Screen.SetResolution(target.width, target.height, FullScreenMode.FullScreenWindow);
            yield return null; // 해상도 적용 프레임

            bool moved = MonitorInterop.MonitorHandleOf(_hWnd) != before;
            bool sizeOk = MonitorInterop.TryGetMonitorRects(_hWnd, out var mon, out _)
                          && mon.Right - mon.Left == target.width && mon.Bottom - mon.Top == target.height;
            if (!moved && !sizeOk)
            {
                Debug.LogWarning("[TransparentApp] 전체화면 직접 이동 실패 — 창모드 경유 폴백");
                Screen.SetResolution(Mathf.Min(target.width, 1280), Mathf.Min(target.height, 720), FullScreenMode.Windowed);
                yield return null;
                var op2 = Screen.MoveMainWindowTo(in target, Vector2Int.zero);
                while (op2 != null && !op2.isDone) yield return null;
                Screen.SetResolution(target.width, target.height, FullScreenMode.FullScreenWindow);
                yield return null;
            }

            UpdateCaptureRect();

            // SetResolution은 프레임 지연 반영 — 이전 해상도로 위치를 판정하면 화면 밖인데도 통과한다.
            const int MaxResolutionWaitFrames = 30;
            int waited = 0;
            while (!Layout.PlacementRules.ResolutionApplied(Screen.width, Screen.height, target.width, target.height)
                   && waited < MaxResolutionWaitFrames)
            {
                waited++;
                yield return null;
            }
            if (!Layout.PlacementRules.ResolutionApplied(Screen.width, Screen.height, target.width, target.height))
                Debug.LogWarning($"[TransparentApp] 해상도 반영 대기 초과 — Screen {Screen.width}×{Screen.height}, 목표 {target.width}×{target.height} (위치 재검사는 진행)");

            _moveRoutine = null;
            DisplayMoved?.Invoke();
        }

        /// <summary>창이 실제로 올라간 모니터의 가상 데스크톱 rect를 캡처에 공급한다.</summary>
        void UpdateCaptureRect()
        {
            if (!MonitorInterop.TryGetMonitorRects(_hWnd, out var mon, out _))
            {
                Debug.LogWarning("[TransparentApp] GetMonitorInfo 실패 — 캡처는 주 모니터 유지");
                return;
            }
            Capture.DesktopCapture.SetTargetMonitorRect(
                mon.Left, mon.Top, mon.Right - mon.Left, mon.Bottom - mon.Top);
            DebugLog.Verbose($"[TransparentApp] 캡처 대상 모니터 rc=({mon.Left},{mon.Top})~({mon.Right},{mon.Bottom})");
        }
#endif

        #endregion

        #region Dialog Interaction Helpers (다이얼로그 상호작용 헬퍼)

        /// <summary>네이티브 대화상자(파일 선택 등)를 띄우기 전 — 클릭 투과를 끄고 최상위를 해제해 대화상자가 우리 창 뒤에 깔리지 않게 한다. 끝나면 SetWindows(또는 RestoreWindowSettings)로 복원.</summary>
        public void EnableInteractionForDialog()
        {
#if !UNITY_EDITOR
            SetWindowLong(_hWnd, GwlExstyle, WsExLayered | ToolWindowFlag);
            SetWindowPos(_hWnd, HwndNotTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove);
#endif
        }

        /// <summary>
        /// 작업표시줄 숨김(WS_EX_TOOLWINDOW) 활성화 — 트레이 설치 성공 시에만
        /// 설치기(UiRebuildInstaller)가 호출한다. 이후의 모든 EXSTYLE 조립
        /// (Start/SetWindows/EnableInteractionForDialog)에 플래그가 합류한다.
        /// 한계: 이미 표시 중인 창은 스타일 변경만으로 작업표시줄 버튼이 남을 수 있어
        /// SWP_FRAMECHANGED로 셸에 통지한다 — 잔존 시 Hide/Show 사이클이 필요할 수
        /// 있음(실빌드 스모크에서 확인, P7 체크리스트 2번).
        /// </summary>
        public void EnableToolWindow()
        {
            _toolWindow = true;
#if !UNITY_EDITOR
            if (_hWnd == IntPtr.Zero) return; // Start 이전 — Start의 초기 스타일 설정에 합류
            SetWindows(); // 현재 클릭 투과 상태를 유지한 채 EXSTYLE 재적용
            SetWindowPos(_hWnd, _topmost ? HwndTopmost : HwndNotTopmost, 0, 0, 0, 0,
                         SwpNosize | SwpNomove | SwpFramechanged | (_topmost ? 0u : SwpNoactivate));
#endif
        }

        /// <summary>대화상자가 닫힌 뒤 EnableInteractionForDialog 이전 상태(투과 여부·최상위)로 복귀. 현재 호출처는 없고 카드 컨트롤러는 SetWindows를 직접 부른다.</summary>
        public void RestoreWindowSettings()
        {
#if !UNITY_EDITOR
            SetWindows();
#endif
        }

        #endregion
    }
}