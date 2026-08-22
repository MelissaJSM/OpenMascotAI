using System.Diagnostics;
using System.Threading.Tasks;
using OpenMascotAI.Capture;
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using S = OpenMascotAI.Settings.SettingsService;
using UnityEngine;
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

        /// <summary>워커 스레드 결과 — 픽셀 + 크기 + 측정값(PerfProbe 계측: 동작에는 영향 없음).</summary>
        readonly struct WorkerResult
        {
            public readonly Color32[] Pixels; public readonly int W, H;
            public readonly double GrabMs, ConvertMs; public readonly long BufferBytes;
            public WorkerResult(Color32[] px, int w, int h, double grabMs, double convertMs, long bufferBytes)
            { Pixels = px; W = w; H = h; GrabMs = grabMs; ConvertMs = convertMs; BufferBytes = bufferBytes; }
        }

        /// <summary>
        /// 화면을 캡처하고 서버로 전송하는 비동기 메서드입니다.
        /// 변화 여부 판단은 서버에서 수행합니다.
        /// 측정(PerfProbe.LastCapture): grab=Raw 캡처, convert=bgrx→Color32+리사이즈(워커), main-thread=Texture2D 생성~EncodeToJPG, encode=EncodeToJPG만.
        /// alloc은 **버퍼 합 근사**(raw bgrx + Color32 전체 + 저해상도 Color32 + JPG 바이트) — 워커 스레드 할당은 GC 스레드 카운터로 잴 수 없고,
        /// 이 합이 곧 다음 최적화(복사 제거)가 줄일 대상이라 그대로 쓴다. UploadMs는 ServerClient.ProcessObserveRoutine이 채운다.
        /// </summary>
        async void CaptureAndSend()
        {
            _isProcessing = true;

            // 비동기 작업 시작 (캡처, 리사이징 모두 백그라운드 스레드에서 수행)
            await Task.Run(() =>
            {
                // 1. 화면 캡처 (백그라운드 스레드에서 실행 가능한 Raw 캡처 사용)
                var sw = Stopwatch.StartNew();
                int width, height;
                byte[] rawBytes = DesktopCapture.CaptureFullPrimaryDisplayRaw(out width, out height);
                double grabMs = sw.Elapsed.TotalMilliseconds;

                if (rawBytes == null)
                {
                    return new WorkerResult(null, 0, 0, grabMs, 0, 0);
                }

                sw.Restart();
                // 2. Raw Byte Array -> Color32[] 변환 (리사이징을 위해)
                Color32[] rawPixels = new Color32[width * height];
                for (int i = 0; i < rawPixels.Length; i++)
                {
                    int idx = i * 4;
                    rawPixels[i] = new Color32(rawBytes[idx], rawBytes[idx + 1], rawBytes[idx + 2], rawBytes[idx + 3]);
                }

                // 3. 리사이징 (비동기)
                float aspectRatio = (float)width / height;
                int targetHeight = _lowResSize; // 세로를 드롭다운 설정값으로 고정
                int targetWidth = Mathf.RoundToInt(_lowResSize * aspectRatio); // 가로를 비율에 맞춰 계산

                Color32[] currentLowRes = ResizeToLowRes(rawPixels, width, height, targetWidth, targetHeight);
                double convertMs = sw.Elapsed.TotalMilliseconds;
                long bufferBytes = (long)rawBytes.Length + (long)rawPixels.Length * 4 + (long)currentLowRes.Length * 4;

                return new WorkerResult(currentLowRes, targetWidth, targetHeight, grabMs, convertMs, bufferBytes);

            }).ContinueWith(task =>
            {
                var r = task.Result;
                var currentLowRes = r.Pixels; int targetW = r.W, targetH = r.H;

                if (currentLowRes == null)
                {
                    // 캡처 실패
                    if (showDebugLog) DebugLog.Verbose("[Observer] 캡쳐 실패");
                    _isProcessing = false;
                    return;
                }

                var swMain = Stopwatch.StartNew();
                // 리사이징된 데이터를 사용하여 텍스처 생성 및 JPG 인코딩
                Texture2D tex = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
                tex.SetPixels32(currentLowRes);
                tex.Apply();

                var swEncode = Stopwatch.StartNew();
                byte[] imageData = tex.EncodeToJPG(75);
                double encodeMs = swEncode.Elapsed.TotalMilliseconds;
                double mainMs = swMain.Elapsed.TotalMilliseconds;

                Destroy(tex); // 메모리 해제

                PerfProbe.LastCapture = new PerfProbe.CaptureSample
                {
                    GrabMs = r.GrabMs, ConvertMs = r.ConvertMs, EncodeMs = encodeMs, MainThreadMs = mainMs,
                    Bytes = imageData.Length, AllocBytes = r.BufferBytes + imageData.Length,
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

        #region Helper Methods (보조 메서드)

        /// <summary>
        /// 픽셀 배열을 저해상도로 리사이징합니다. (Nearest Neighbor 방식)
        /// </summary>
        Color32[] ResizeToLowRes(Color32[] originalPixels, int srcW, int srcH, int targetW, int targetH)
        {
            Color32[] resultPixels = new Color32[targetW * targetH];

            float xStride = (float)srcW / targetW;
            float yStride = (float)srcH / targetH;

            for (int y = 0; y < targetH; y++)
            {
                for (int x = 0; x < targetW; x++)
                {
                    int px = Mathf.FloorToInt(x * xStride);
                    int py = Mathf.FloorToInt(y * yStride);

                    int index = py * srcW + px;
                    if (index < originalPixels.Length)
                    {
                        resultPixels[y * targetW + x] = originalPixels[index];
                    }
                }
            }
            return resultPixels;
        }

        #endregion
    }
}
