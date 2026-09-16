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

        [StructLayout(LayoutKind.Sequential)]
        public struct Margins
        {
            public int LeftWidth;
            public int RightWidth;
            public int TopHeight;
            public int BottomHeight;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);

        [DllImport("user32.dll")]
        public static extern int BringWindowToTop(IntPtr hwnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("Dwmapi.dll")]
        public static extern uint DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

        [DllImport("Dwmapi.dll")]
        static extern int DwmIsCompositionEnabled(out bool enabled);

        // 🔥 [핵심 추가] 창을 숨기기 위한 ShowWindow API
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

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
        /// (Start가 실빌드 전용이라 잡지 않는다).
        /// </summary>
        public static IntPtr MainWindowHandle { get; private set; }

        private const uint SwpNosize = 0x0001;
        private const uint SwpNomove = 0x0002;
        private const uint SwpFramechanged = 0x0020; // 스타일 변경을 셸에 통지
        public const int GwlExstyle = -20;
        public const uint WsExLayered = 0x00080000;
        public const uint WsExTransparent = 0x00000020;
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

        /// <summary>디버그 탭 표시용: true면 "프로그램 집중 모드"(클릭 가능), false면 "윈도우 집중 모드"(클릭 투과).</summary>
        public bool IsProgramFocus => _toggle;

        /// <summary>기동 자가 점검 결과(TransparentWindowRules.SelfCheck) — 에디터에선 null. 디버그 탭·로그용.</summary>
        public static string SelfCheckReport { get; private set; }
        public static bool SelfCheckOk { get; private set; }

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        // 구 Awake(TextManager 획득 → DebugText 갱신용)는 디버그 탭 전환으로 제거 — 표시는 IsProgramFocus로 읽는다.

#if !UNITY_EDITOR
        void Start()
        {
            Application.runInBackground = true;
        
            _hWnd = GetActiveWindow();
            MainWindowHandle = _hWnd;

            // 앱 창(아바타 + 오버레이)을 모든 화면 캡처에서 제외한다.
            // 사용자에게는 정상적으로 보이지만, BitBlt/DXGI/Graphics Capture 결과에는 빠진다.
            // 저장된 설정에 따라 캡처 제외 여부를 정한다 (6차) — 기본은 보임.
            // IntroScene에는 GameManager가 없고 설정 로드는 IntroFlowController.Run의 FadeIn 뒤에야
            // 일어나므로, 프레임 0의 이 Start가 먼저 돈다 — 초기화를 자체 보증하지 않으면
            // Current==null NRE로 아래 창 스타일 블록(레이어드·최상위·전체화면)이 통째로 빠진다.
            S.EnsureInitialized();
            ApplyCaptureVisibility(S.Current.desktop.captureVisible);

            // 자동 시작 값 갱신 — 업데이트·폴더 이동으로 exe 경로가 바뀌어도 유지. 토글 OFF면 손대지 않는다.
            if (S.Current.misc.launchOnStartup) StartupRegistrar.Sync(true);

            // 창 속성을 변경하기 전에 원래 상태 백업
            _originalStyle = GetWindowLong(_hWnd, GwlExstyle);

            int screenWidth = UnityEngine.Display.main.systemWidth;
            int screenHeight = UnityEngine.Display.main.systemHeight;

            Margins margins = new Margins { LeftWidth = -1 };
            int dwmHr = unchecked((int)DwmExtendFrameIntoClientArea(_hWnd, ref margins));
            
            // 기동 순서 주의: 설치기(EnableToolWindow)가 Start보다 먼저 돌면
            // _toolWindow만 세워져 있으므로 여기서 합류한다.
            SetWindowLong(_hWnd, GwlExstyle, WsExLayered | ToolWindowFlag);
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
        }

        /// <summary>
        /// 투명 창 전제 자가 점검(2026-09-10 투명화 검토): D3D11 · DWM 확장 프레임 성공 · DWM 합성 켜짐 · WS_EX_LAYERED 적용.
        /// 실패해도 기동은 계속한다 — 검은 전체화면 창이 "왜" 떴는지 로그·디버그 탭에서 알 수 있게만 한다.
        /// 플립 모델 스왑체인 ON은 런타임에서 직접 못 읽지만(빌드 가드가 막는다) 그 경우 DWM이 알파를 무시하므로 증상은 같다.
        /// </summary>
        void RunSelfCheck(int dwmHr)
        {
            bool composition = false;
            try { if (DwmIsCompositionEnabled(out var e) == 0) composition = e; } catch (Exception) { composition = false; }
            uint ex = GetWindowLong(_hWnd, GwlExstyle);
            SelfCheckOk = OpenMascotAI.Settings.TransparentWindowRules.SelfCheck(
                (int)SystemInfo.graphicsDeviceType, dwmHr, composition, ex, out var report);
            SelfCheckReport = report;
            if (SelfCheckOk) DebugLog.Verbose("[TransparentApp] " + report);
            else Debug.LogWarning("[TransparentApp] " + report + " — 투명화가 안 되면 Player Settings(D3D11 단독·DXGI 플립 모델 OFF)부터 확인");
        }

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

        public void SetWindows()
        {
            BringWindowToTop(_hWnd);
            // SWP_NOMOVE 필수 — 없으면 (0,0)=주 모니터로 끌려가 표시 모니터 이동이 첫 전환에 풀린다
            SetWindowPos(_hWnd, HwndTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove);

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
            SetWindowPos(_hWnd, HwndTopmost, 0, 0, 0, 0, SwpNosize | SwpNomove | SwpFramechanged);
#endif
        }

        public void RestoreWindowSettings()
        {
#if !UNITY_EDITOR
            SetWindows();
#endif
        }

        #endregion
    }
}