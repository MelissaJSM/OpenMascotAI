using System.Diagnostics;
using System.Threading.Tasks;
using OpenMascotAI.Capture;
using OpenMascotAI.Capture.Sampling;
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using S = OpenMascotAI.Settings.SettingsService;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 캡처한 화면 이미지를 전송하는 이벤트 델리게이트입니다.
    /// </summary>
    /// <param name="imageBytes">JPG로 인코딩된 이미지 데이터</param>
    public delegate void ScreenChangedHandler(byte[] imageBytes);

    /// <summary>
    /// 데스크톱 화면을 주기적으로 캡처하여 서버로 전송하는 클래스입니다.
    /// 화면 변화 감지는 서버에서 수행하므로, 클라이언트는 캡처와 전송만 담당합니다.
    /// </summary>
    public class DesktopObserver : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("Capture Settings (캡처 설정)")]
        [Tooltip("디버그 로그 출력 여부")]
        public bool showDebugLog = true;

        [Header("Timing Logic (타이밍 로직)")]
        [Tooltip("전송 후 다음 전송까지의 최소 대기 시간 (초)")]
        public float minSendInterval = 5.0f;

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 현재 사용자가 채팅 중인지 여부 (채팅 중에는 전송 중단)
        /// </summary>
        [HideInInspector] public bool isChatting;

        /// <summary>전송 해상도(세로 px) — 디버그 탭 측정 결과의 관찰 상태 표기용(읽기 전용).</summary>
        public int LowResSize => _lowResSize;

        #endregion

        #region Events (이벤트)

        /// <summary>
        /// 화면 캡처가 완료되어 전송할 준비가 되었을 때 발생하는 이벤트
        /// </summary>
        public event ScreenChangedHandler OnScreenChanged;

        #endregion

        #region Private Fields (비공개 필드)

        // 내부 상태 변수
        private float _lastSentTime = -999f;

        // 전송 해상도 (작을수록 용량 작음)
        private int _lowResSize = 64;

        // 비동기 작업 중복 방지 플래그
        private bool _isProcessing;

        // 매니저 참조
        private InputHandler _inputHandler;
        private SettingController _settingController;
        private LogController _logController;
        private ServerClient _serverClient;
        private ActionManager _actionManager;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "IntroScene")
                return;

            // 매니저 참조 가져오기
            _inputHandler = GameManager.Instance.InputHandler;
            _settingController = GameManager.Instance.SettingController;
            _logController = GameManager.Instance.LogController;
            _serverClient = GameManager.Instance.ServerClient;
            _actionManager = GameManager.Instance.ActionManager;

            // 초기 해상도 설정
            UpdateRealtimePixelSetting();
        }

        void Update()
        {
            // 전송 조건 확인
            if (isChatting || !RuntimeState.IsRealTalk) return;

            // UI 조작 중에는 전송 중단
            if (_inputHandler.IsInputText || _settingController.SettingsOpen || _logController.LogsOpen) return;

            // 서버가 응답 중(말하는 중)이면 전송 중단
            if (_serverClient != null && _serverClient.HasActiveAnswer) return;

            var scene = SceneManager.GetActiveScene();
            if (scene.name == "IntroScene")
                return;

            if (_actionManager.IsLockedPanelActive())
            {
                return;
            }

            // 주기적 캡처 및 전송 (최소 전송 간격 경과 시에만 캡처 수행)
            if (!_isProcessing && Time.time - _lastSentTime >= minSendInterval)
            {
                CaptureAndSend();
            }
        }

        #endregion

        #region Public Methods (공개 메서드)

        /// <summary>
        /// 실시간 해상도 설정이 변경되었을 때 호출하여 _lowResSize를 갱신합니다.
        /// </summary>
        public void UpdateRealtimePixelSetting()
        {
            if (System.Enum.TryParse(S.Current.desktop.realTalkPixel, out UISettingEnums.RealtimePixelEnums result))
            {
                _lowResSize = (int)result;
            }
            else
            {
                _lowResSize = (int)UISettingEnums.RealtimePixelEnums.Low; // 기본값
            }

            if (showDebugLog)
                DebugLog.Verbose($"[Observer] 해상도 비교 사이즈 변경됨: {_lowResSize}");
        }

        #endregion

        #region Screen Capture & Send (화면 캡처 및 전송)

        /// <summary>워커 스레드 결과 — JPG 바이트 + 측정값(PerfProbe 계측: 동작에는 영향 없음). Jpeg == null이면 캡처 실패.</summary>
        readonly struct WorkerResult
        {
            public readonly byte[] Jpeg;
            public readonly double GrabMs, ConvertMs, EncodeMs; public readonly long AllocBytes;
            public WorkerResult(byte[] jpeg, double grabMs, double convertMs, double encodeMs, long allocBytes)
            { Jpeg = jpeg; GrabMs = grabMs; ConvertMs = convertMs; EncodeMs = encodeMs; AllocBytes = allocBytes; }
        }

        // 재사용 버퍼(워커 스레드 전용). 캡처는 _isProcessing 가드로 1회씩 직렬이고, 메인 스레드는 워커가 돌려준 JPG 바이트(새 배열)만 읽으므로
        // 두 버퍼를 워커가 쓰는 동안 메인이 읽는 구간은 없다. _bgrx는 화면 해상도가 바뀔 때만, _lowRgba는 전송 해상도(_lowResSize)·종횡비가 바뀔 때만 재할당.
        private byte[] _bgrx;     // GDI 원본 32bpp BGRX bottom-up (w*h*4)
        private byte[] _lowRgba;  // 저해상 RGBA bottom-up (targetW*targetH*4) — EncodeArrayToJPG 입력

        /// <summary>
        /// 화면을 캡처하고 서버로 전송하는 비동기 메서드입니다.
        /// 변화 여부 판단은 서버에서 수행합니다.
        /// 워커(Task.Run): GDI 캡처(bgrx 재사용 버퍼) → PixelSampler로 저해상 RGBA 직접 샘플링(전화면 변환 없음) → ImageConversion.EncodeArrayToJPG(75).
        /// 메인(ContinueWith): 측정값 기록 + OnScreenChanged 호출만(Texture2D 생성/인코딩 없음).
        /// 방향 규약: GetDIBits(양수 높이) = bottom-up, 샘플러 출력도 bottom-up(row 0 = 아래) = Unity 텍스처 원시 데이터 규약 → EncodeArrayToJPG 결과는
        /// 기존 SetPixels32+EncodeToJPG 경로와 같은(화면과 같은) 방향이다.
        /// 측정(PerfProbe.LastCapture): grab=GDI 캡처, convert=샘플링+JPG 인코딩(워커 합), encode=JPG 인코딩만, main-thread=메인 구간(측정값 기록 전까지; 이제 거의 0),
        /// alloc=**이번 캡처에서 실제 새로 할당된 바이트**(재사용 버퍼가 재할당된 경우 그 크기 + JPG 바이트; 보통은 JPG 바이트만). UploadMs는 ServerClient.ProcessObserveRoutine이 채운다.
        /// </summary>
        async void CaptureAndSend()
        {
            _isProcessing = true;

            // 비동기 작업 시작 (캡처, 샘플링, JPG 인코딩 모두 백그라운드 스레드에서 수행)
            await Task.Run(() =>
            {
                // 1. 화면 캡처 (GDI 원본 BGRX를 재사용 버퍼에)
                var sw = Stopwatch.StartNew();
                bool ok = DesktopCapture.CaptureFullPrimaryDisplayBgrx(ref _bgrx, out int width, out int height, out bool bgrxRealloc);
                double grabMs = sw.Elapsed.TotalMilliseconds;

                if (!ok)
                {
                    return new WorkerResult(null, grabMs, 0, 0, 0);
                }

                sw.Restart();
                // 2. 저해상 크기 계산 (세로 = 드롭다운 설정값, 가로 = 종횡비)
                float aspectRatio = (float)width / height;
                int targetHeight = _lowResSize;
                int targetWidth = Mathf.RoundToInt(_lowResSize * aspectRatio);

                long allocBytes = bgrxRealloc ? (long)_bgrx.Length : 0;
                int lowNeeded = targetWidth * targetHeight * 4;
                if (_lowRgba == null || _lowRgba.Length != lowNeeded)
                {
                    _lowRgba = new byte[lowNeeded]; // 크기가 정확히 맞아야 EncodeArrayToJPG가 배열 길이로 검증을 통과한다
                    allocBytes += lowNeeded;
                }

                // 3. bgrx → 저해상 RGBA 직접 샘플링 (nearest, 채널 변환 포함, 행 순서 bottom-up 유지)
                PixelSampler.SampleBgrxToRgba(_bgrx, width, height, bottomUp: true, targetWidth, targetHeight, _lowRgba);

                // 4. JPG 인코딩 (스레드 안전 API — 메인 스레드 불필요)
                var swEncode = Stopwatch.StartNew();
                byte[] imageData = ImageConversion.EncodeArrayToJPG(_lowRgba, GraphicsFormat.R8G8B8A8_UNorm,
                    (uint)targetWidth, (uint)targetHeight, 0, 75);
                double encodeMs = swEncode.Elapsed.TotalMilliseconds;
                double convertMs = sw.Elapsed.TotalMilliseconds;
                if (imageData != null) allocBytes += imageData.Length;

                return new WorkerResult(imageData, grabMs, convertMs, encodeMs, allocBytes);

            }).ContinueWith(task =>
            {
                if (task.IsFaulted)
                {
                    // 워커 예외(샘플러 인자 오류 등) — 플래그가 영영 true로 남지 않게 풀고 로그만 남긴다
                    DebugLog.Verbose($"[Observer] 캡처 워커 예외: {task.Exception?.GetBaseException().Message}");
                    _isProcessing = false;
                    return;
                }

                var swMain = Stopwatch.StartNew();
                var r = task.Result;
                byte[] imageData = r.Jpeg;

                if (imageData == null || imageData.Length == 0)
                {
                    // 캡처(또는 인코딩) 실패
                    if (showDebugLog) DebugLog.Verbose("[Observer] 캡쳐 실패");
                    _isProcessing = false;
                    return;
                }

                PerfProbe.LastCapture = new PerfProbe.CaptureSample
                {
                    GrabMs = r.GrabMs, ConvertMs = r.ConvertMs, EncodeMs = r.EncodeMs, MainThreadMs = swMain.Elapsed.TotalMilliseconds,
                    Bytes = imageData.Length, AllocBytes = r.AllocBytes,
                    ImageRef = imageData
                };

                if (!isChatting)
                {
                    if (showDebugLog) DebugLog.Verbose("<color=green>[Observer] 화면 캡처 -> 전송!</color>");

                    // 이벤트 발생 (이미지 전송)
                    OnScreenChanged?.Invoke(imageData);

                    _lastSentTime = Time.time;
                }

                _isProcessing = false;

            }, TaskScheduler.FromCurrentSynchronizationContext()); // 메인 스레드 복귀
        }

        #endregion
    }
}
