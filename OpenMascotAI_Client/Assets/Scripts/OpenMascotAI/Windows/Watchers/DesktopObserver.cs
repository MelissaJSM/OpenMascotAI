// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/DesktopObserver.cs
// 리얼톡(관찰) 화면 캡처 루프 — 리얼톡 ON일 때 주기적으로 캡처 모니터를 GDI로 떠서 저해상 JPG로 줄이고 활성 창 메타와 함께
// OnScreenChanged로 넘긴다. 구독자는 ServerClient(관찰 업로드). 캡처 게이트 판정은 ObserveSendPolicy(순수), 유휴 초는 ForegroundProbe.
// 방해 금지(F13, DoNotDisturbGate) 중에는 찍지도 보내지도 않는다.
// EN: Real-talk screen capture loop. While real-talk is on, grabs the capture monitor via GDI on a worker,
//     downsamples to a small JPG and raises OnScreenChanged (consumed by ServerClient). Gating lives in
//     ObserveSendPolicy; idle seconds and foreground-window meta come from ForegroundProbe.
// ──────────────────────────────────────────────────────────────────────────────
using System.Diagnostics;
using System.Threading.Tasks;
using OpenMascotAI.Capture;
using OpenMascotAI.Capture.Sampling;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using S = OpenMascotAI.Settings.SettingsService;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>
    /// 캡처한 화면 이미지와 캡처 시점의 활성 창 정보를 전송하는 이벤트 델리게이트입니다.
    /// </summary>
    /// <param name="imageBytes">JPG로 인코딩된 이미지 데이터</param>
    /// <param name="meta">활성 창 프로세스명·제목(조회 실패 시 빈 값)</param>
    public delegate void ScreenChangedHandler(byte[] imageBytes, ScreenMeta meta);

    /// <summary>
    /// 데스크톱 화면을 주기적으로 캡처하여 서버로 전송하는 클래스입니다.
    /// 화면 변화 감지는 서버에서 수행하므로, 클라이언트는 캡처와 전송만 담당합니다.
    /// 캡처마다 활성 창 프로세스명·제목을 함께 보내고, 사용자 입력이 idleStopSeconds 이상 없으면 캡처를 멈춘다(스펙 2026-09-02).
    /// </summary>
    public class DesktopObserver : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>캡처·전송·실패 로그를 DebugLog.Verbose로 남길지.</summary>
        [Header("Capture Settings (캡처 설정)")]
        [Tooltip("디버그 로그 출력 여부")]
        public bool showDebugLog = true;

        /// <summary>전송(또는 실패 백오프) 후 다음 캡처까지 최소 간격(초).</summary>
        [Header("Timing Logic (타이밍 로직)")]
        [Tooltip("전송 후 다음 전송까지의 최소 대기 시간 (초)")]
        public float minSendInterval = 5.0f;

        /// <summary>유휴 정지 임계(초) — ForegroundProbe.IdleSeconds가 이 값을 넘으면 캡처하지 않는다. 0이면 끔.</summary>
        [Tooltip("마지막 키보드·마우스 입력 후 이 시간(초)이 지나면 캡처를 멈춘다. 0이면 유휴 정지 없음")]
        public float idleStopSeconds = 300f;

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

        // 매 프레임 델리게이트를 새로 만들지 않게 캐시 — C# 9는 정적 메서드 그룹 변환을 캐시하지 않는다(리뷰 2026-09-02)
        static readonly System.Func<double> s_idleProvider = ForegroundProbe.IdleSeconds;

        // 매니저 참조
        private InputHandler _inputHandler;
        private SettingController _settingController;
        private LogController _logController;
        private ServerClient _serverClient;
        private ActionManager _actionManager;

        // 유휴 재확인 스로틀 상태(A3) — 매 프레임 같은 인스턴스로 불러야 하므로 인스턴스 필드.
        private readonly ObserveSendPolicy _sendPolicy = new ObserveSendPolicy();

        // Awake에서 1회만 판정 — Update가 리얼톡 ON일 때 매 프레임 Scene.name을 다시 읽어 문자열을 할당하지 않게 캐시(A2, 2026-09-17).
        private bool _isIntroScene;

        // 리얼톡이 켜진 적이 있는지 — 꺼지는 순간(엣지)에만 캡처 버퍼를 놓아준다(매 유휴 프레임 검사하지 않는다).
        private bool _realTalkWasOn;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>씬 판정을 캐시하고(IntroScene이면 여기서 끝) GameManager의 매니저 참조와 전송 해상도를 잡는다.</summary>
        private void Awake()
        {
            // SceneManager.GetActiveScene() 대신 이 오브젝트가 속한 씬을 직접 본다 — 활성 씬 조회(전역 상태) 없이도 판정된다(M5, 리뷰 반영).
            _isIntroScene = gameObject.scene.name == "IntroScene";
            if (_isIntroScene)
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

        /// <summary>매 프레임 캡처 게이트 — 리얼톡 OFF/채팅 중이면 즉시 반환(OFF 엣지에서 버퍼 해제), 아니면 ObserveSendPolicy 판정 뒤 CaptureAndSend.</summary>
        void Update()
        {
            // 가장 싼 게이트를 먼저 — 리얼톡 OFF가 기본 상태라 유휴 프레임 비용이 0이어야 한다.
            // (정책 함수가 같은 값을 다시 보지만, 판정의 단일 출처는 여전히 ObserveSendPolicy다.)
            if (!RuntimeState.IsRealTalk || isChatting)
            {
                // 리얼톡이 꺼지는 엣지에서만(켜진 적이 있었는데 지금은 꺼짐) 4K 캡처 버퍼(LOH, ~33MB)를 놓아준다 —
                // isChatting으로 인한 일시 정지는 대상이 아니다(RuntimeState.IsRealTalk 자체는 켜진 상태이므로).
                // 캡처 워커가 그 버퍼를 쓰는 중(_isProcessing)이면 이번 프레임은 건너뛴다 — 플래그는 켜진 채로 두어
                // 다음 프레임(워커 완료 후)에 다시 시도한다(백그라운드 스레드와의 경합 방지).
                if (_realTalkWasOn && !RuntimeState.IsRealTalk && !_isProcessing)
                {
                    _realTalkWasOn = false;
                    ReleaseCaptureBuffers();
                }
                return;
            }
            _realTalkWasOn = true;

            // IntroScene에서는 Awake가 매니저 참조를 잡지 않으므로 아래 역참조 전에 걸러야 한다(Awake에서 캐시한 값 — A2)
            if (_isIntroScene)
                return;

            // UI 조작 중·잠금 패널 = uiBusy. 판정은 순수 함수(ObserveSendPolicy)가 하고, 유휴 초(P/Invoke)는
            // 싼 조건을 다 통과했을 때만 조회된다. 입력창은 글이 있거나 포커스 + 마지막 입력 10초 안일 때만 조작 중이다
            // (C13 — 보낸 뒤에도 포커스가 남으므로 포커스만으로 쉬면 관찰이 영영 멈춘다, Layout/ChatInputActivity).
            bool uiBusy = _inputHandler.IsInputText || _settingController.SettingsOpen || _logController.LogsOpen
                          || _actionManager.IsLockedPanelActive();
            bool answering = _serverClient != null && _serverClient.HasActiveAnswer;

            if (!_sendPolicy.ShouldCapture(
                    RuntimeState.IsRealTalk, isChatting, uiBusy, answering, _isProcessing,
                    Time.time - _lastSentTime, minSendInterval,
                    s_idleProvider, idleStopSeconds, Time.time))
                return;

            // 방해 금지(F13) — 시간대·앞 창 프로그램·트레이 "30분·1시간 조용히" 중이면 찍지도 보내지도 않는다(선톡이 막힌 동안 observe 없음).
            // 판정은 싼 게이트를 다 지난 이 자리에서만 하고(앞 창 조회는 목록이 있을 때만), 막혔으면 전송 간격만큼 쉬었다 다시 본다.
            if (DoNotDisturbGate.Now() != OpenMascotAI.Notifications.DndReason.None)
            {
                _lastSentTime = Time.time;
                return;
            }

            CaptureAndSend();
        }

        /// <summary>컴포넌트가 비활성화되면(설정창에서 끄기·씬 전환 등) 캡처 버퍼도 함께 놓아준다.
        /// 캡처 워커가 도는 중이면 건드리지 않는다(경합 방지) — 그 경우는 오브젝트 파괴와 함께 GC가 정리한다.</summary>
        void OnDisable()
        {
            if (_realTalkWasOn && !_isProcessing) { _realTalkWasOn = false; ReleaseCaptureBuffers(); }
        }

        /// <summary>리얼톡 OFF(또는 비활성화) 시 4K BGRX·저해상 RGBA 재사용 버퍼를 해제한다(누수 #5, 2026-09-17).
        /// null로 되돌리는 것만으로 충분 — 다음 캡처 시 CaptureRegionBgrx/샘플링이 크기 불일치를 보고 다시 할당한다
        /// (DesktopCapture.CaptureRegionBgrx의 buffer==null 처리, 위 CaptureAndSend의 _lowRgba 길이 비교 참조).</summary>
        void ReleaseCaptureBuffers()
        {
            _bgrx = null;
            _lowRgba = null;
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
                _lowResSize = (int)UISettingEnums.RealtimePixelEnums.High; // 기본값 (스펙 2026-09-08 §7: Low·Medium은 판독 불가 수준)
            }

            if (showDebugLog)
                DebugLog.Verbose($"[Observer] 해상도 비교 사이즈 변경됨: {_lowResSize}");
        }

        #endregion

        #region Screen Capture & Send (화면 캡처 및 전송)

        /// <summary>워커 스레드 결과 — JPG 바이트 + 측정값(PerfProbe 계측: 동작에는 영향 없음).
        /// CaptureOk == false면 GDI 캡처 실패. CaptureOk인데 Jpeg가 null/빈 배열이면 워커 인코딩을 건너뛰었거나(s_encodeOnMain) 실패한 것(EncodeError) — 메인이 _lowRgba를 다시 인코딩한다.</summary>
        readonly struct WorkerResult
        {
            public readonly bool CaptureOk;         // GDI 캡처 성공 여부
            public readonly byte[] Jpeg;            // 워커에서 인코딩된 JPG(미지원/실패면 null)
            public readonly int Width, Height;      // 저해상 크기(메인 폴백 인코딩 인자)
            public readonly double GrabMs, ConvertMs, EncodeMs; public readonly long AllocBytes;
            public readonly string EncodeError;     // 워커 EncodeArrayToJPG 예외 메시지(없으면 null)
            public WorkerResult(bool captureOk, byte[] jpeg, int width, int height, double grabMs, double convertMs, double encodeMs, long allocBytes, string encodeError)
            {
                CaptureOk = captureOk; Jpeg = jpeg; Width = width; Height = height;
                GrabMs = grabMs; ConvertMs = convertMs; EncodeMs = encodeMs; AllocBytes = allocBytes; EncodeError = encodeError;
            }
        }

        // 재사용 버퍼. 캡처는 _isProcessing 가드로 1회씩 직렬이라 워커가 쓰는 동안 메인이 읽는 구간은 없다(메인 폴백 인코딩은 Task 완료 후 continuation에서 _lowRgba를 읽는다).
        // _bgrx는 화면 해상도가 바뀔 때만, _lowRgba는 전송 해상도(_lowResSize)·종횡비가 바뀔 때만 재할당.
        private byte[] _bgrx;     // GDI 원본 32bpp BGRX bottom-up (w*h*4)
        private byte[] _lowRgba;  // 저해상 RGBA bottom-up (targetW*targetH*4) — EncodeArrayToJPG 입력

        // 인코딩 입력 포맷 = sRGB. 구 경로는 new Texture2D(w,h,TextureFormat.RGBA32,false)(= sRGB 텍스처)에 SetPixels32→EncodeToJPG였으므로
        // 같은 바이트를 같은 해석(sRGB)으로 넘겨야 톤이 같다(프로젝트는 Linear 컬러스페이스라 UNorm(선형)으로 넘기면 인코더가 감마 변환을 적용할 수 있다).
        const GraphicsFormat JpegInputFormat = GraphicsFormat.R8G8B8A8_SRGB;
        const int JpegQuality = 75;

        // 워커 인코딩 지원 여부 — 이 Unity 버전의 ImageConversion에는 스레드 안전(IsThreadSafe) 바인딩 근거가 없어, 워커에서 EncodeArrayToJPG가 예외/null을 내면
        // 그 캡처는 메인에서 다시 인코딩하고 이후 캡처는 바로 메인에서 인코딩한다(매번 워커 예외를 내지 않게). 경고 로그는 1회. 정적: 프로세스 수명 동안 유지.
        private static bool s_encodeOnMain;

        // 저장된 캡처 디스플레이를 못 찾았을 때 경고를 저장값당 1회만 남기기 위한 마지막 경고 대상
        private string _missingMonitorWarnedFor;

        /// <summary>
        /// 리얼톡 캡처 영역 — 캡처 디스플레이 설정(스펙 2026-09-13 realtalk-capture-monitor §4-6).
        /// 기본값("")이면 열거 없이 캐릭터 모니터(모르면 주 모니터). 고른 모니터는 캡처마다 다시 열거한다 —
        /// 캐시하면 모니터 분리를 놓쳐 화면 밖 영역(검은 화면)을 보낼 수 있다. 못 찾으면 캐릭터 모니터로 폴백, 설정은 보존.
        /// </summary>
        CaptureMonitorModel.Region ResolveCaptureRegion()
        {
            string saved = S.Current.desktop.captureMonitor;
            var monitors = string.IsNullOrEmpty(saved) ? null : MonitorInterop.ListMonitors();
            CaptureMonitorModel.Region? character = null;
            if (DesktopCapture.TryGetTargetMonitorRect(out int left, out int top, out int w, out int h))
                character = new CaptureMonitorModel.Region(left, top, w, h);
            var primary = new CaptureMonitorModel.Region(0, 0, DesktopCapture.PrimaryWidth, DesktopCapture.PrimaryHeight);

            var region = CaptureMonitorModel.Choose(saved, monitors, character, primary, out bool missing);
            if (!missing) _missingMonitorWarnedFor = null;
            else if (_missingMonitorWarnedFor != saved)
            {
                _missingMonitorWarnedFor = saved;
                UnityEngine.Debug.LogWarning($"[Observer] 캡처 디스플레이 '{saved}' 미발견 — 캐릭터가 있는 화면으로 폴백 (설정은 보존)");
            }
            return region;
        }

        /// <summary>
        /// 화면을 캡처하고 서버로 전송하는 비동기 메서드입니다.
        /// 변화 여부 판단은 서버에서 수행합니다.
        /// 워커(Task.Run): GDI 캡처(bgrx 재사용 버퍼) → PixelSampler로 저해상 RGBA 직접 샘플링(전화면 변환 없음) → (지원되면) ImageConversion.EncodeArrayToJPG(75).
        /// 메인(ContinueWith): (워커 인코딩 실패/미지원 시 메인 인코딩 폴백) + 측정값 기록 + OnScreenChanged 호출(Texture2D 생성 없음).
        /// 방향 규약: GetDIBits(양수 높이) = bottom-up, 샘플러 출력도 bottom-up(row 0 = 아래) = Unity 텍스처 원시 데이터 규약 → EncodeArrayToJPG 결과는
        /// 기존 SetPixels32+EncodeToJPG 경로와 같은(화면과 같은) 방향이다.
        /// 측정(PerfProbe.LastCapture): grab=GDI 캡처, convert=샘플링만, encode=JPG 인코딩만(워커 또는 메인), main-thread=메인 구간(메인 폴백 인코딩 포함, 측정값 기록 전까지),
        /// encode@worker|main=인코딩이 어느 스레드에서 됐는지, alloc=**이번 캡처에서 실제 새로 할당된 바이트**(재사용 버퍼가 재할당된 경우 그 크기 + JPG 바이트; 보통은 JPG 바이트만).
        /// UploadMs는 ServerClient.ProcessObserveRoutine이 채운다.
        /// 실패 경로(워커 예외·캡처 실패·인코딩 null)는 모두 _lastSentTime을 갱신해 minSendInterval만큼 백오프한다(매 프레임 전체 화면 GDI 캡처 폭주 방지).
        /// </summary>
        async void CaptureAndSend()
        {
            _isProcessing = true;

            // 캡처 영역과 활성 창 정보는 캡처와 같은 시점에 메인 스레드에서 정한다(워커가 캡처하는 동안 창이 바뀔 수 있으니 먼저).
            // 창 정보는 캡처 모니터 위의 창일 때만 채운다(스펙 2026-09-13 realtalk-capture-monitor §4-7).
            var region = ResolveCaptureRegion();
            var meta = ForegroundProbe.Query(region);

            // 비동기 작업 시작 (캡처, 샘플링, (가능하면) JPG 인코딩을 백그라운드 스레드에서 수행)
            await Task.Run(() =>
            {
                // 1. 화면 캡처 (GDI 원본 BGRX를 재사용 버퍼에)
                var sw = Stopwatch.StartNew();
                int width = region.Width, height = region.Height;
                bool ok = DesktopCapture.CaptureRegionBgrx(region.Left, region.Top, width, height, ref _bgrx, out bool bgrxRealloc);
                double grabMs = sw.Elapsed.TotalMilliseconds;

                if (!ok)
                {
                    return new WorkerResult(false, null, 0, 0, grabMs, 0, 0, 0, null);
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
                double convertMs = sw.Elapsed.TotalMilliseconds; // 샘플링만(인코딩 제외)

                // 4. JPG 인코딩 시도 (워커 지원이 확인되지 않았으면 건너뛰고 메인이 인코딩)
                byte[] imageData = null;
                double encodeMs = 0;
                string encodeError = null;
                if (!s_encodeOnMain)
                {
                    var swEncode = Stopwatch.StartNew();
                    try
                    {
                        imageData = ImageConversion.EncodeArrayToJPG(_lowRgba, JpegInputFormat, (uint)targetWidth, (uint)targetHeight, 0, JpegQuality);
                    }
                    catch (System.Exception e)
                    {
                        imageData = null;
                        encodeError = e.GetType().Name + ": " + e.Message;
                    }
                    encodeMs = swEncode.Elapsed.TotalMilliseconds;
                    if (imageData != null) allocBytes += imageData.Length;
                }

                return new WorkerResult(true, imageData, targetWidth, targetHeight, grabMs, convertMs, encodeMs, allocBytes, encodeError);

            }).ContinueWith(task =>
            {
                try
                {
                    if (task.IsFaulted)
                    {
                        // 워커 예외(캡처·샘플러 인자 오류 등) — 백오프 후 로그만 남긴다
                        DebugLog.Verbose($"[Observer] 캡처 워커 예외: {task.Exception?.GetBaseException().Message}");
                        _lastSentTime = Time.time;
                        return;
                    }

                    var swMain = Stopwatch.StartNew();
                    var r = task.Result;

                    if (!r.CaptureOk)
                    {
                        if (showDebugLog) DebugLog.Verbose("[Observer] 캡쳐 실패");
                        _lastSentTime = Time.time;
                        return;
                    }

                    byte[] imageData = r.Jpeg;
                    bool encodeOnWorker = imageData != null && imageData.Length > 0;
                    double encodeMs = r.EncodeMs;
                    long allocBytes = r.AllocBytes;

                    if (!encodeOnWorker)
                    {
                        // 워커 인코딩 실패/미지원 → 메인 스레드 인코딩 폴백(같은 버퍼·같은 포맷; 메인 호출은 확실히 지원). 이후 캡처는 바로 메인에서 인코딩.
                        if (!s_encodeOnMain)
                        {
                            s_encodeOnMain = true;
                            UnityEngine.Debug.LogWarning("[Observer] 워커 스레드 JPG 인코딩 실패 — 이후 캡처는 메인 스레드에서 인코딩합니다. "
                                + (r.EncodeError ?? "EncodeArrayToJPG가 null/빈 배열을 반환"));
                        }

                        var swEncode = Stopwatch.StartNew();
                        imageData = ImageConversion.EncodeArrayToJPG(_lowRgba, JpegInputFormat, (uint)r.Width, (uint)r.Height, 0, JpegQuality);
                        encodeMs = swEncode.Elapsed.TotalMilliseconds;

                        if (imageData == null || imageData.Length == 0)
                        {
                            if (showDebugLog) DebugLog.Verbose("[Observer] JPG 인코딩 실패(메인)");
                            _lastSentTime = Time.time;
                            return;
                        }
                        allocBytes += imageData.Length;
                    }

                    PerfProbe.LastCapture = new PerfProbe.CaptureSample
                    {
                        GrabMs = r.GrabMs, ConvertMs = r.ConvertMs, EncodeMs = encodeMs, MainThreadMs = swMain.Elapsed.TotalMilliseconds,
                        Bytes = imageData.Length, AllocBytes = allocBytes, EncodeOnWorker = encodeOnWorker,
                        ImageRef = imageData
                    };

                    if (!isChatting)
                    {
                        if (showDebugLog) DebugLog.Verbose("<color=green>[Observer] 화면 캡처 -> 전송!</color>");

                        // 이벤트 발생 (이미지 전송)
                        OnScreenChanged?.Invoke(imageData, meta);

                        _lastSentTime = Time.time;
                    }
                }
                finally
                {
                    // 구독자 예외 등 어떤 경로에서도 플래그가 영영 true로 남지 않게
                    _isProcessing = false;
                }

            }, TaskScheduler.FromCurrentSynchronizationContext()); // 메인 스레드 복귀
        }

        #endregion
    }
}
