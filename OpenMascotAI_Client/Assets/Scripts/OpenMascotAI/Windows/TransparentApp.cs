using System;
using System.Runtime.InteropServices;
using UnityEngine;
using OpenMascotAI.GUI;
using OpenMascotAI.Status;
using UnityEngine.SceneManagement;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Windows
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
            else if (S.Current.misc.debug)
                Debug.Log($"[TransparentApp] 캡처 포함 = {visible}");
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

        private TextManager _textManager;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            try
            {
                _textManager = GameManager.Instance.TextManager;
            }
            catch (Exception e)
            {
                var scene = SceneManager.GetActiveScene();
                // IntroScene엔 GameManager가 없어 항상 이 경로다 — Awake 단계라 설정이 아직
                // 로드되기 전일 수 있으므로 Initialized로 가드한다 (Task 16 리뷰 I1).
                if(OpenMascotAI.Settings.SettingsService.Initialized && S.Current.misc.debug)
                    Debug.Log(scene.name == "IntroScene" ? $"[TransparentApp] IntroScene 예외 (무시 가능): {e.Message}" : e.StackTrace);
            }
        }

#if !UNITY_EDITOR
        void Start()
        {
            Application.runInBackground = true;
        
            _hWnd = GetActiveWindow();

            // 앱 창(아바타 + 오버레이)을 모든 화면 캡처에서 제외한다.
            // 사용자에게는 정상적으로 보이지만, BitBlt/DXGI/Graphics Capture 결과에는 빠진다.
            // 저장된 설정에 따라 캡처 제외 여부를 정한다 (6차) — 기본은 보임.
            // IntroScene에는 GameManager가 없고 설정 로드는 IntroFlowController.Run의 FadeIn 뒤에야
            // 일어나므로, 프레임 0의 이 Start가 먼저 돈다 — 초기화를 자체 보증하지 않으면
            // Current==null NRE로 아래 창 스타일 블록(레이어드·최상위·전체화면)이 통째로 빠진다.
            S.EnsureInitialized();
            ApplyCaptureVisibility(S.Current.desktop.captureVisible);

            // 창 속성을 변경하기 전에 원래 상태 백업
            _originalStyle = GetWindowLong(_hWnd, GwlExstyle);

            int screenWidth = Display.main.systemWidth; 
            int screenHeight = Display.main.systemHeight;

            Margins margins = new Margins { LeftWidth = -1 };
            DwmExtendFrameIntoClientArea(_hWnd, ref margins);
            
            // 기동 순서 주의: 설치기(EnableToolWindow)가 Start보다 먼저 돌면
            // _toolWindow만 세워져 있으므로 여기서 합류한다.
            SetWindowLong(_hWnd, GwlExstyle, WsExLayered | ToolWindowFlag);

            SetWindowPos(_hWnd, HwndTopmost, 0, 0, screenWidth, screenHeight, 0);

            Screen.SetResolution(screenWidth, screenHeight, FullScreenMode.FullScreenWindow);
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
            SetWindowPos(_hWnd, HwndTopmost, 0, 0, 0, 0, SwpNosize);

            uint flags = (_toggle ? WsExLayered : (WsExLayered | WsExTransparent)) | ToolWindowFlag;
            SetWindowLong(_hWnd, GwlExstyle, flags);

            if (SceneManager.GetActiveScene().name != "IntroScene" && _textManager != null)
            {
                string statusText = _toggle ? "프로그램 집중 모드" : "윈도우 집중 모드";
                if (_textManager.Texts != null && _textManager.Texts.Count > (int)UISettingEnums.TextsEnum.DebugText)
                {
                    _textManager.Texts[(int)UISettingEnums.TextsEnum.DebugText].text = statusText;
                }
            }
        }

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