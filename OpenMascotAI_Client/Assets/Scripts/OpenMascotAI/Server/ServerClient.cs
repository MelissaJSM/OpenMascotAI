// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.cs
// 클라이언트↔서버 통신 허브(MonoBehaviour)의 본체 조각 — 인스펙터 엔드포인트 필드·매니저 참조·상태 플래그,
// chat 송신(SendMessageToServer → 캡처 첨부면 /upload/image 업로드 → SendChatPacket, 보내자마자 "생각 중…" 말풍선 — ✕로 취소, C1),
// 사용자 중단(ForceStopResponse), 상태 줄 갱신. GameManager가 들고 있고 PanelManager(입력창)·ActionManager·설정창·JarvisHost가 부른다.
// 다른 조각: Transport(ws 연결·수신·송신 펌프·/health) · Protocol(수신 op 분기) · Streaming(chat_segment/chat_end) ·
// LogRpc(log_query/log_delete/log_delete_all) · SessionRpc(session_list/session_switch/session_rename/session_delete) ·
// Media(/asr·/asr/speaker·오디오 재생) · Observe(observe/notification) ·
// Jarvis(tool_request/tool_result) · Restore(끊긴 턴의 마이크 억제 해제·재접속/시작 복원) · Access(접속 토큰 머리글·쿼리·거부 판정) ·
// Features(외부 전송 표시·조용한 모드·하루 첫 인사·새 대화 시작·선톡 미루기, K8) · Cause(끊긴 원인 — 상태 줄·상태등 풍선 한 줄, 캐릭터 앱 C3).
// 스레드: WS 프레임은 ReceiveLoop(async 루프 — await 재개 지점을 메인 스레드로 가정하지 않는다)에서 HandleIncoming으로
// op만 가르고, 상태를 바꾸는 처리는 전부 _main 큐에 넣어 Update(메인 스레드)에서 실행한다. 공개 메서드는 메인 스레드 전용.
// EN: Core partial of the client's server hub: endpoint fields, manager refs, chat send (with capture upload),
//     ForceStopResponse and status-line updates. Other partials own transport, op dispatch, streaming, log/session RPC,
//     media, observe/notification and Jarvis tool round-trips. WS frames are received on an async loop and
//     marshalled to the main thread through the _main queue drained in Update; public APIs are main-thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using OpenMascotAI.Capture;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;

// 프로젝트 매니저들
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using OpenMascotAI.Live2D;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Watchers;
using OpenMascotAI.Windows.Display;
// ReSharper disable EmptyGeneralCatchClause
// ReSharper disable InconsistentNaming
// ReSharper disable AsyncVoidMethod

namespace OpenMascotAI.Server
{
    /// <summary>
    /// 서버와의 통신(WebSocket, HTTP)을 담당하는 클라이언트 클래스입니다.
    /// 채팅, 오디오 재생, 화면 관찰(Observer) 및 알림(Notification) 기능을 통합 관리합니다.
    /// (partial: Transport=연결/수신/송신, Protocol=수신 op 분기, LogRpc=로그 RPC, Media=ASR·오디오 재생, Observe=관찰·알림, Restore=끊긴 턴 정리·복원,
    ///  Access=접속 토큰, Features=외부 전송 표시·조용한 모드·하루 첫 인사·새 대화 시작·선톡 미루기)
    /// </summary>
    public partial class ServerClient : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        // 아래 Endpoints 그룹은 인스펙터 값이 아니라 BuildUrlsFromSettings가 ServerUrls.Build 결과로 매번 덮어쓴다(인스펙터는 확인용).
        /// <summary>WebSocket 주소(ws://ip:port/ws?client_id=…&amp;kind=pc&amp;name=컴퓨터 이름). ConnectOnce가 쓴다.</summary>
        [Header("Endpoints (자동 설정됨)")]
        [Tooltip("웹소켓 연결 URL")]
        [SerializeField] private string wsUrl;
        /// <summary>TTS 결과 WAV를 받는 기본 URL(포트+1의 /audio/). 뒤에 audio_filename을 이어 붙인다.</summary>
        [Tooltip("오디오 파일 다운로드 기본 URL")]
        [SerializeField] private string httpAudioBase;
        /// <summary>POST /restart — SendRestartingToServer가 쓴다.</summary>
        [Tooltip("서버 재시작 요청 URL")]
        [SerializeField] private string httpRestartUrl;
        /// <summary>GET /health — 접속 직후 CheckHealthAndLog가 모델·캐릭터·버전을 읽는다.</summary>
        [Tooltip("서버 상태 확인(Health Check) URL")]
        [SerializeField] private string healthUrl;
        /// <summary>POST /upload/image — 채팅 첨부·관찰 캡처·알림 이미지·자비스 capture_screen이 공용으로 쓴다.</summary>
        [Tooltip("이미지 업로드 URL")]
        [SerializeField] private string uploadImageUrl;
        /// <summary>POST /asr — 발화 WAV 판정(Media 조각).</summary>
        [Tooltip("발화 오디오 ASR 업로드 URL")]
        [SerializeField] private string asrUrl;
        /// <summary>GET /asr/status — 마이크 시작 게이트·음성 탭 카드(Media 조각).</summary>
        [Tooltip("ASR 설정/준비 상태 조회 URL")]
        [SerializeField] private string asrStatusUrl;
        /// <summary>POST /asr/speaker/enroll(Media 조각).</summary>
        [Tooltip("화자 등록(샘플 5개 업로드) URL")]
        [SerializeField] private string speakerEnrollUrl;
        /// <summary>POST /asr/speaker/calibrate(Media 조각).</summary>
        [Tooltip("화자 보정(샘플 1개 업로드) URL")]
        [SerializeField] private string speakerCalibrateUrl;
        /// <summary>DELETE /asr/speaker(Media 조각).</summary>
        [Tooltip("화자 등록 삭제 URL")]
        [SerializeField] private string speakerDeleteUrl;

        /// <summary>ConnectAsync 상한(초) — 넘기면 ConnectLoop가 백오프 뒤 재시도한다.</summary>
        [Header("WebSocket Configuration")]
        [Tooltip("연결 타임아웃 (초)")]
        [SerializeField] private int connectTimeout = 120;
        /// <summary>server_ping이 이 시간(초) 이상 끊기면 WatchdogLoop가 연결을 끊고 재접속을 유도한다.</summary>
        [Tooltip("하트비트(Ping) 응답 대기 시간 (초)")]
        [SerializeField] private float heartbeatGrace = 60f;
        /// <summary>false면 첫 연결 실패에서 ConnectLoop가 멈춘다(재시도 없음).</summary>
        [Tooltip("자동 재연결 활성화 여부")]
        [SerializeField] private bool autoReconnect = true;
        /// <summary>재연결 백오프 시작값(초) — 실패마다 2배, 성공하면 이 값으로 복귀.</summary>
        [Tooltip("재연결 시도 초기 지연 시간 (초)")]
        [SerializeField] private float reconnectInitialDelay = 1f;
        /// <summary>재연결 백오프 상한(초).</summary>
        [Tooltip("재연결 시도 최대 지연 시간 (초)")]
        [SerializeField] private float reconnectMaxDelay = 20f;

        /// <summary>이미지 업로드류 UnityWebRequest의 timeout(초). 오디오 다운로드·헬스체크는 각자 짧은 값을 쓴다.
        /// 실제로 쓰는 값은 UploadTimeoutSec(최대 30초 — 관찰·알림·자비스 캡처)과 AttachmentUploadTimeoutSec(크기 비례, 최대 120초 — 채팅 첨부) —
        /// 씬에 직렬화된 옛 값(600초)이 커도 상한을 넘기지 않는다(D26).</summary>
        [Header("HTTP Configuration")]
        [Tooltip("HTTP 요청 타임아웃 (초)")]
        [SerializeField] private int requestTimeout = 30;

        /// <summary>연결 상태등 이미지(씬 배선 보존용 — 실제 색칠은 StatusLights가 IsConnected로 한다).</summary>
        [Header("UI References")]
        [Tooltip("웹소켓 연결 상태를 표시할 이미지")]
        [SerializeField] private Image wsDetect;

        // 구 wsLoading은 5차 T10에서 제거 — 소비자 0건("연결 중" 상태 표시가 없어졌다).
        // 형제 wsDetect/wsConnect/wsError는 실사용 중이라 유지.
        /// <summary>연결 성공 스프라이트(씬 배선 보존).</summary>
        [Tooltip("연결 성공 상태 스프라이트")]
        [SerializeField] private Sprite wsConnect;
        /// <summary>연결 실패 스프라이트(씬 배선 보존).</summary>
        [Tooltip("연결 실패/에러 상태 스프라이트")]
        [SerializeField] private Sprite wsError;

        /// <summary>화면 캡처 감시자 — OnScreenChanged를 구독해 관찰 업로드를 시작하고, isChatting(IsUserTyping)을 공유한다.</summary>
        [Header("Observer Integration")]
        [Tooltip("화면 관찰 기능을 담당하는 DesktopObserver 참조")]
        public DesktopObserver desktopObserver;

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 현재 서버가 응답(오디오 재생 또는 텍스트 출력) 중인지 여부
        /// </summary>
        public bool HasActiveAnswer => _hasActiveAnswer;

        /// <summary>발화 중이거나 채팅 응답을 기다리는 중 — 시스템 안내(ActionManager)가 말풍선·표정을 건드리지 않아야 하는 상태(스펙 2026-09-02 §5-3).</summary>
        public bool IsSpeakingOrWaiting => _hasActiveAnswer || _isWaitingForChatResult;

        /// <summary>
        /// 캐릭터가 대화 중인가(응답 대기·발화, 선톡 포함) — 대기 모션·터치 반응이 쉬어야 하는 상태(2026-10-07).
        /// 대화 중에 대기 모션이나 터치 모션이 끼어들면 립싱크·감정 반응 모션 위에 겹쳐 어색하다.
        /// 끊김 직후 대기 회계가 남아 있어도 캐릭터가 영영 반응하지 않게 되지 않도록 연결이 살아 있을 때만 참(SuppressAnnouncement와 같은 규칙).
        /// </summary>
        public bool IsInConversation => IsConnected && IsSpeakingOrWaiting;

        #endregion

        #region Private Fields (비공개 필드)

        // 웹소켓 및 통신 관련
        private ClientWebSocket _ws;                    // 현재 연결(ConnectOnce가 만들고 ResetTransport가 버린다). 루프들은 시작 시점의 참조를 붙잡는다.
        private CancellationTokenSource _cts;           // 현재 연결의 취소 토큰 — ResetTransport가 취소해 옛 수신/송신 루프를 끝낸다.
        // 수신 루프·async 콜백 → 메인 스레드 마샬링 큐. Update가 매 프레임 비운다. 상태(플래그·UI·코루틴)를 만지는 일은 전부 여기로.
        private readonly ConcurrentQueue<Action> _main = new();
        // 송신 직렬화(스펙 2026-09-02 C8) — ClientWebSocket은 SendAsync 동시 호출을 허용하지 않는 구현이 있고,
        // chat_cancel → chat 순서가 뒤집히면 안 된다. 큐 + 단일 펌프로 순서·단일성을 보장한다.
        private readonly ConcurrentQueue<byte[]> _sendQueue = new();
        private int _sendPumpRunning;       // 0/1 (Interlocked)
        private string _clientId;                       // ws URL의 client_id — deviceUniqueIdentifier(없으면 랜덤). 서버가 연결별 상태를 구분하는 키. 접속 URL에는 kind=pc·name=컴퓨터 이름도 싣는다(스펙 2026-10-13).
        private float _lastServerPingAt = -999f;        // 마지막 server_ping 수신 시각(realtimeSinceStartup). -999 = 아직 없음(WatchdogLoop가 판정 보류).
        private bool _connecting;                       // ConnectOnce 진행 중 — ConnectLoop 재진입 방지.
        private bool _closing;                          // Close 진행 중 — 수신·감시·송신 루프의 동시 Close 요청 무시.
        private bool _run = true;                       // false면 ConnectLoop·헬스체크 루프가 종료된다(OnApplicationQuit/OnDestroy).
        private Coroutine _audioWaitCo;                 // 레거시(비스트리밍) 재생 대기 코루틴 — WaitForAudioEndRoutine/WaitForTextReadRoutine.

        // 서버 버전 호환(스펙 서버 업데이트 §4) — /health.version으로 판정, 상태 줄 꼬리·로그로만 안내(부팅은 막지 않음).
        // _healthChecked: 헬스체크가 한 번이라도 성공했는지. false면 연결 직후 Unknown 꼬리가 잠깐 붙는 것을 막는다.
        private OpenMascotAI.Intro.VersionCompatLevel _serverCompat = OpenMascotAI.Intro.VersionCompatLevel.Unknown;
        private bool _healthChecked;
        
        // 🔥 추가: 진행 중인 다운로드를 추적하기 위한 변수
        private Coroutine _downloadAudioCo;             // 레거시 경로의 DownloadAndPlayAudio 코루틴 — ForceStopResponse가 멈춘다.
        private UnityWebRequest _activeAudioReq;        // 레거시 경로에서 진행 중인 오디오 GET — 중단 시 Abort.
        // 레거시(비스트리밍) 재생 경로가 _audioSource.clip에 할당한 클립 — 이 필드가 가리키는 클립만 이 경로가 파괴한다.
        // 스트리밍 경로(_streamSegments)도 같은 _audioSource.clip을 쓰므로, 소유권 구분 없이 "clip이 있으면 파괴"하면
        // 스트리밍이 방금 재생 중인 클립을 레거시 코드가 파괴해버릴 수 있었다(리뷰 I2).
        private AudioClip _legacyClip;

        // UI 및 상태 제어
        private bool _hasActiveAnswer;                  // 캐릭터가 말하는 중(자막·오디오 재생) — 관찰·알림·선톡 승격을 막는 1순위 잠금.
        // 전송 직후 띄운 "생각 중…" 말풍선의 세대 토큰(C1) — 그 말풍선이 아직 그대로일 때만(다른 글이 인수하지 않았을 때만) 닫는다. -1 = 없음.
        private int _thinkingBubbleGen = -1;

        // 락(Lock) 제어 변수들
        // [1순위] 유저 채팅 결과를 기다리는 중인지 — 종결 프레임을 못 받은 chat(req_id)이 있거나 캡처 업로드가 진행 중
        private bool _isWaitingForChatResult => _ledger.IsWaiting || _uploadChatCo != null;
        private Coroutine _uploadChatCo;              // 캡처 첨부 채팅의 업로드 코루틴 — ForceStopResponse·끊김에서 멈춘다 (C5)
        private List<Texture2D> _uploadTextures;      // 업로드 중인 스냅샷 텍스처 — 완료·취소 양쪽에서 Destroy
        private UnityWebRequest _activeUploadReq;     // 진행 중인 캡처 업로드 요청 — StopChatUpload에서 Abort (코루틴 중단만으로는 요청이 살아남는다)
        private bool _isObservingBusy;        // [2순위] 관찰 또는 알림 처리를 기다리는 중인지 여부 (이미지 처리 중 중복 방지)
        private Coroutine _observeTimeoutCo;  // 관찰/알림 타임아웃 코루틴 참조 (안전 해제용)
        private int _observeLockGen;          // 관찰 잠금 세대 — 걸 때·풀 때마다 올린다. 예외로 끝난 코루틴의 finally가 남이 다시 건 잠금을 풀지 않게(D26)

        /// <summary>이미지 업로드 timeout 상한(초) — 업로드가 멈추면 관찰 잠금도 그만큼 걸려 있었다(전에는 600초, D26).</summary>
        private const int UploadTimeoutCapSec = 30;
        /// <summary>이미지 업로드에 실제로 쓰는 timeout(초) — 씬 값(requestTimeout)과 상한 중 작은 쪽(0 이하면 상한).</summary>
        private int UploadTimeoutSec => requestTimeout > 0 ? Mathf.Min(requestTimeout, UploadTimeoutCapSec) : UploadTimeoutCapSec;

        /// <summary>
        /// 채팅 첨부 한 장의 timeout(초) — 크기에 비례(Protocol.UploadTimeouts: 기본 30초 + MB당 10초, 최대 120초). 고정 30초는 원격 서버·느린 회선에서
        /// 큰 캡처가 잘렸다(K2 검토 후속). 관찰·알림 업로드는 관찰 잠금이 걸려 있어 UploadTimeoutSec(30초)을 그대로 쓴다. 씬 값이 더 작으면 그쪽.
        /// </summary>
        private int AttachmentUploadTimeoutSec(long bytes)
        {
            int scaled = OpenMascotAI.Server.Protocol.UploadTimeouts.ForAttachment(bytes);
            return requestTimeout > 0 ? Mathf.Min(requestTimeout, scaled) : scaled;
        }

        // 외부 입력(InputField 등) 감지용 프로퍼티
        /// <summary>사용자가 채팅을 입력·전송 중인가 — DesktopObserver.isChatting을 그대로 비춘다(관찰 캡처 억제와 같은 플래그).
        /// SendMessageToServer가 true로, 패킷이 나가면 false로 되돌린다.</summary>
        private bool IsUserTyping
        {
            get => desktopObserver != null && desktopObserver.isChatting;
            set { if (desktopObserver != null) desktopObserver.isChatting = value; }
        }

        // 로그용
        /// <summary>사용자 입력 시각 문자열 — SendMessageToServer가 찍고 ChatPayload.user_time으로 실어 보낸 뒤 null로 되돌린다(서버 로그의 userTime).</summary>
        [HideInInspector] public string userDateTime;
        /// <summary>서버 로그와 같은 "yyyy-MM-dd HH:mm:ss" 형식의 현재 시각.</summary>
        private string NowString() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        // 로그·세션 RPC 요청-응답 상관: request_id → 성공(raw json) / 타임아웃 콜백
        // 수신 스레드(ReceiveLoop)와 메인 스레드 양쪽에서 접근하므로 반드시 lock(_pendingLogOps)으로 보호합니다.
        private readonly Dictionary<string, Action<string>> _pendingLogOps = new();
        private readonly Dictionary<string, Action> _pendingLogTimeouts = new();
        private const float LogOpTimeoutSec = 10f;      // 로그·세션 RPC 응답 대기 상한(초) — 넘기면 빈 목록/false(세션은 TimedOut 응답)로 실패 처리.

        // 매니저 참조
        private TextManager _textManager;
        private SaveController _saveController;
        private AudioSource _audioSource;
        private PanelManager _panelManager;
        private ActionManager _actionManager;
        private EmotialController _emotialController;
        private CaptureGalleryManager _captureGalleryManager;
        private SettingController _settingController;
        private ToggleManager _toggleManager;
        private StreamingSampleMic _streamingSampleMic;

        // 최적화: WaitForSeconds 캐싱
        private readonly WaitForSeconds _wait2Sec = new WaitForSeconds(2f);

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 매니저 참조를 모은다. IntroScene에는 GameManager가 없어 예외를 삼킨다(그 씬에서는 헬스체크·업로드만 쓴다).</summary>
        private void Awake()
        {
            try
            {
                _textManager = GameManager.Instance.TextManager;
                _saveController = GameManager.Instance.SaveController;
                _audioSource = GameManager.Instance.AudioSource;
                _panelManager = GameManager.Instance.PanelManager;
                _actionManager = GameManager.Instance.ActionManager;
                _emotialController = GameManager.Instance.EmotialController;
                _captureGalleryManager = GameManager.Instance.CaptureGalleryManager;
                _settingController = GameManager.Instance.SettingController;
                _toggleManager = GameManager.Instance.ToggleManager;
                _streamingSampleMic = GameManager.Instance.StreamingSampleMic;
            }
            catch { /* IntroScene 방어 */ }
        }

        /// <summary>URL 조립·DesktopObserver 구독 뒤 메인 씬에서만 ConnectLoop를 띄운다(인트로 씬은 연결하지 않는다).</summary>
        private void Start()
        {
            BuildUrlsFromSettings();

            // DesktopObserver 이벤트 구독 — 명명 메서드라야 OnDestroy에서 구독 해제가 가능하다(A10, 2026-09-17).
            if (desktopObserver != null)
                desktopObserver.OnScreenChanged += HandleScreenChanged;

            if (IsIntroScene()) return;

            // 서버 연결 탭 상태 줄 — 첫 시도 결과가 나올 때까지 "확인 중…"(씬에 구운 글은 옛 말투 — 스펙 2026-10-16 character-app-ui §3-5, 캐릭터 앱 C3)
            SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.CheckingLine, Color.yellow);

            // 캡처 가능 여부는 이 씬의 연결이 헬스 OK를 받은 뒤에 정한다 — 소프트 재시작(씬 재로드) 뒤 정적 값이 남아
            // 연결 전에 캡처가 허용되지 않게(D28). 첫 기동은 원래 false다.
            RuntimeState.CanPressedPicture = false;
            // "시작할 때 마지막 상태로 켜기" — 저장된 마지막 마이크·리얼톡 상태를 첫 헬스 OK 때 켜도록 채운다(D27).
            SeedStartupRestore();

            _ = ConnectLoop();
        }

        /// <summary>메인 스레드 펌프 — _main 큐에 쌓인 수신 처리·콜백을 전부 실행하고(하나가 던져도 나머지는 계속) 대기 회계 TTL을 돌린다.
        /// TTL로 지운 chat이 있으면 남은 대기·재생이 없을 때 마이크 억제·로딩 표정을 푼다(D26).</summary>
        private void Update()
        {
            while (_main.TryDequeue(out var a)) { try { a?.Invoke(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); } }
            _ledger.Expire(Time.realtimeSinceStartup);   // 서버가 종결 프레임을 못 보낸 chat이 관찰·안내 게이트를 영구히 막지 않게
            if (_ledger.TakeExpired()) OnPendingTurnExpired();
            TickFeatures();   // 새 대화 시간 초과·잠금 뒤 인사·미룬 선톡(K8, Features 조각)
        }

        /// <summary>DesktopObserver.OnScreenChanged 구독 핸들러(A10) — 이벤트는 메인 스레드(ContinueWith + 동기화 컨텍스트)에서
        /// 오지만, 캡처 continuation 안에서 코루틴을 시작하지 않도록 다음 프레임으로 넘긴다.</summary>
        private void HandleScreenChanged(byte[] imageBytes, ScreenMeta meta)
        {
            _main.Enqueue(() =>
            {
                // 연결 상태이고, 인트로 씬이 아닐 때만 처리
                if (IsOpen && !IsIntroScene())
                {
                    StartCoroutine(ProcessObserveRoutine(imageBytes, meta));
                }
            });
        }

        /// <summary>종료 — 루프 정지 플래그를 내리고 소켓을 즉시 끊는다.</summary>
        private async void OnApplicationQuit() { _run = false; WakeReconnect(); await Close("quit", hard: true); }

        /// <summary>파괴 — 이벤트 구독 해제·취소 토큰·진행 중 응답 정리 뒤 소켓을 끊는다. 길게 기다리던 재접속(토큰 거부 뒤)도 깨워 끝낸다.</summary>
        private async void OnDestroy()
        {
            _run = false;
            WakeReconnect();
            if (desktopObserver != null) desktopObserver.OnScreenChanged -= HandleScreenChanged;   // 익명 람다는 해제 불가했다(A10)
            try { _cts?.Cancel(); } catch { }
            if (!IsIntroScene()) ForceStopResponse();
            await Close("destroy", hard: true);
        }

        #endregion

        #region Initialization (초기화)

        /// <summary>
        /// 지금 URL 묶음이 가리키는 서버 주소(설정 server.ip, 빈 값이면 기본 localhost) — 연결 대상이 바뀌면(서버 설정 적용) 함께 바뀐다.
        /// 자비스가 "다른 기기 서버 + 세션 동의 없음"을 판정할 때 쓴다(부록 S14 ④·검토 3). 아직 만들기 전이면 빈 문자열.
        /// </summary>
        public string ConnectedHost { get; private set; } = "";

        /// <summary>
        /// 저장 설정(server.ip/port)을 바탕으로 서버 URL들을 구성합니다.
        /// </summary>
        public void BuildUrlsFromSettings()
        {
            _clientId = SystemInfo.deviceUniqueIdentifier ?? ("client-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            ConnectedHost = (S.Current.server.ip ?? "").Trim();   // 이 URL 묶음이 가리키는 서버 주소 — 자비스 원격 동의 판정 기준(검토 3)
            // 접속 토큰(보안 S2 2단계) — URL 묶음에는 넣지 않고(인스펙터·로그에 남는다) 요청마다 머리글·쿼리로 싣는다(Access 조각).
            _accessToken = AccessTokenRules.Normalize(S.Current.server.accessToken);
            // 머리글에 실을 수 없는 글자(한글 등)가 든 접속 코드 — 머리글에는 싣지 않고(ServerUrls.BearerHeader가 걸러 요청이 예외로 죽지 않는다)
            // 한 번 알린다(점검 2026-11-17 K-7). 같은 문구는 실행 동안 한 번만 뜬다(NoticeQueue).
            if (!AccessTokenRules.IsHeaderSafe(_accessToken))
            {
                DebugLog.Verbose("[WS] 접속 코드에 머리글에 실을 수 없는 글자가 있음 — Authorization 머리글 없이 보낸다");
                PendingNoticeRunner.Queue.Enqueue(AccessTokenRules.UnusableNotice);
            }
            // 관리 패널 모니터링 탭 "접속:" 줄에 보일 기기 종류·이름(스펙 2026-10-13 §4-2). 컴퓨터 이름은 비밀값이 아니라
            // 접속 토큰과 달리 URL 묶음에 실어도 된다. 빈 값·unsupportedIdentifier면 생략(서버가 접속 주소로 메운다).
            var deviceName = SystemInfo.deviceName;
            if (string.IsNullOrWhiteSpace(deviceName) || deviceName == SystemInfo.unsupportedIdentifier) deviceName = null;
            var u = ServerUrls.Build(S.Current.server.ip, S.Current.server.port, _clientId, "pc", deviceName);
            wsUrl = u.Ws;
            httpAudioBase = u.AudioBase;
            httpRestartUrl = u.Restart;
            healthUrl = u.Health;
            uploadImageUrl = u.UploadImage;
            asrUrl = u.Asr;
            asrStatusUrl = u.AsrStatus;
            speakerEnrollUrl = u.SpeakerEnroll;
            speakerCalibrateUrl = u.SpeakerCalibrate;
            speakerDeleteUrl = u.SpeakerDelete;
        }

        #endregion

        #region Public API (공개 메서드)

        /// <summary>
        /// 채팅 메시지를 서버로 전송합니다. (이미지 포함 가능) - [우선순위 1순위]
        /// </summary>
        public void SendMessageToServer(string message, bool useThink = false)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. Message ignored.");
                _actionManager.ErrorCharacterAction(1,false);
                // 입력창·음성 파이프라인이 전송 직전에 마이크를 억제했다 — 이 턴은 시작도 못 했으니 억제만 푼다(오류 안내는 그대로, D26).
                ReleaseMicSuppressionIfIdle("offline send");
                return;
            }

            // 자비스: 새 채팅은 서버가 진행 중 도구 턴을 선점한다(ws_loop) — 확인 패널·대기 호출도 함께 정리(스펙 §10 #7).
            GameManager.Instance?.JarvisHost?.CancelPending("superseded");

            // [1순위 인터럽트] 말하는 중·관찰/알림 분석 중·**응답 생성 중(첫 문장 전)**이면 즉시 끊는다 (스펙 2026-09-02 C4)
            if (_hasActiveAnswer || _isObservingBusy || _isWaitingForChatResult)
            {
                DebugLog.Verbose("[우선순위] 유저 채팅 감지! 진행 중인 대화 및 백그라운 작업을 강제 중단합니다.");
                ForceStopResponse();
            }

            IsUserTyping = true;

            DebugLog.Verbose("Sending message to server : " + message);
            userDateTime = NowString();
            _actionManager.LoadingCharacterAction(3545);
            // 첫 문장 전에도 말풍선 ✕(ForceStopResponse)로 응답 생성을 끊을 수 있게 "생각 중…"을 띄운다(C1). 일시 상태라 첫 문장·자비스 say·
            // "…작업 중"이 오면 누적되지 않고 교체된다. 말풍선 표시가 '제거'·'알림만'이면 어시스턴트 발화처럼 띄우지 않는다(기존 동작).
            ShowThinkingBubble();

            // 캡처 갤러리 이미지 확인 — 스냅샷 직후 갤러리를 비워 연타 시 같은 이미지가 다시 붙지 않게 한다 (C5)
            var captured = _captureGalleryManager != null ? _captureGalleryManager.GetAllTextures() : null;
            if (captured is { Count: > 0 })
            {
                _uploadTextures = new List<Texture2D>(captured);
                _captureGalleryManager.ClearAll();          // GameObject만 파괴 — 텍스처는 _uploadTextures가 소유
                _uploadChatCo = StartCoroutine(UploadImagesAndSendChat(message, _uploadTextures, useThink));
            }
            else
                SendChatPacket(message, null, useThink);
        }

        /// <summary>
        /// 서버 모니터링 요청을 전송합니다.
        /// </summary>
        public void SendMonitoringToServer()
        {
            var pkt = new Packet<EmptyPayload> { op = "monitoring", data = new EmptyPayload() };
            SendJson(pkt);
        }

        /// <summary>
        /// 서버 재시작 요청을 전송합니다.
        /// </summary>
        public void SendRestartingToServer() => StartCoroutine(PostRestart());

        /// <summary>
        /// 현재 진행 중인 응답(오디오, 텍스트 등)과 백그라운드 작업을 강제로 중단합니다.
        /// </summary>
        public void ForceStopResponse()
        {
            // 스트리밍 턴 정리 + 서버 스트림 중단 요청 (스펙 §3-2 — 사용자 중단·새 메시지·종료 공통)
            ResetStreamingState(sendCancel: true);

            // 기존 오디오 재생 중지 — 멈춘 뒤 레거시 재생 클립을 파괴한다(A7). 스트리밍 클립은 위 ResetStreamingState가 이미 처리.
            if (_audioWaitCo != null)
            {
                StopCoroutine(_audioWaitCo);
                _audioSource.Stop();
                // 레거시 재생 클립만 파괴한다 — 스트리밍 클립(_streamSegments 소유)은 여기서 손대지 않는다(I2, 리뷰 반영).
                if (_legacyClip != null)
                {
                    Destroy(_legacyClip);
                    if (_audioSource.clip == _legacyClip) _audioSource.clip = null;
                    _legacyClip = null;
                }
                _audioWaitCo = null;
            }
            
            // 🔥 통신 추적: 진행중인 다운로드 코루틴 및 웹 통신 강제 취소
            if (_downloadAudioCo != null) { StopCoroutine(_downloadAudioCo); _downloadAudioCo = null; }
            if (_activeAudioReq != null) { _activeAudioReq.Abort(); _activeAudioReq = null; }

            StopBubbleLinger();   // 목소리 없는 턴이 남겨 둔 말풍선 타이머(K-3) — 아래 ResponseTextEnd가 말풍선을 바로 닫는다
            _actionManager.ActionCoroutineCheck();
            _panelManager.ResponseTextEnd(true);
            SetLive2DIdle();

            // 강제 중단 시 관찰/알림 타임아웃 코루틴 정리 + 관찰 잠금 해제
            ReleaseObserveBusy();

            // 자비스: 확인 패널 닫기 + 대기 중 도구 호출 superseded (스펙 충돌 #7)
            GameManager.Instance?.JarvisHost?.CancelPending("superseded");

            // 캡처 첨부 업로드 중이면 chat이 나가기 전에 멈춘다 — 서버 GPU 낭비·stale 답변 방지 (C5)
            StopChatUpload();

            // 모든 락(Lock) 초기화 — 대기 회계(pending req_id)는 지우지 않는다: 서버가 종결 프레임
            // (chat_end superseded/cancelled·error)을 반드시 보내므로 그때 지운다 (스펙 2026-09-02 §2)
            _hasActiveAnswer = false;
            IsUserTyping = false;
            _ledger.CancelCurrentTurn();
        }

        /// <summary>"생각 중…" 일시 말풍선을 띄우고 그 세대를 기억한다 — 설정으로 표시되지 않았으면 기억하지 않는다(-1).</summary>
        private void ShowThinkingBubble()
        {
            if (_panelManager == null) { _thinkingBubbleGen = -1; return; }
            int before = _panelManager.TextGen;
            int gen = _panelManager.ShowTransientStatus(ChatTurnNotices.Thinking);
            _thinkingBubbleGen = gen != before ? gen : -1;
        }

        /// <summary>"생각 중…" 말풍선이 아직 그대로 떠 있으면 닫는다 — 답 없이 끝난 턴(대기 회계 TTL 만료·끊김)에 남지 않게.
        /// 그 사이 다른 글(답·오류 안내)이 말풍선을 인수했으면(세대 변경) 건드리지 않는다.</summary>
        private void CloseThinkingBubbleIfShown()
        {
            if (_panelManager != null && _thinkingBubbleGen >= 0 && _panelManager.TextGen == _thinkingBubbleGen)
                _panelManager.CloseBubble();
            _thinkingBubbleGen = -1;
        }

        /// <summary>진행 중 캡처 업로드 코루틴 중단 + 스냅샷 텍스처 해제.</summary>
        private void StopChatUpload()
        {
            if (_uploadChatCo != null) { StopCoroutine(_uploadChatCo); _uploadChatCo = null; }
            if (_activeUploadReq != null) { _activeUploadReq.Abort(); _activeUploadReq = null; }
            DestroyUploadTextures();
        }

        /// <summary>채팅 첨부용으로 갤러리에서 넘겨받은 스냅샷 텍스처를 파괴한다 — 업로드 완료·취소 양쪽에서 한 번.</summary>
        private void DestroyUploadTextures()
        {
            if (_uploadTextures == null) return;
            foreach (var t in _uploadTextures) if (t != null) Destroy(t);
            _uploadTextures = null;
        }

        #endregion

        #region Private Helpers (내부 헬퍼)

        /// <summary>캡처 첨부 채팅 — 스냅샷을 JPG로 /upload/image에 차례로 올려 image_id를 모은 뒤 chat 패킷을 보낸다.
        /// 업로드 실패한 장은 빼고 보내되 몇 장이 빠졌는지 말풍선으로 알린다(점검 2026-11-17 K-19 — 전에는 조용히 빠져 캐릭터가 그림을 못 본 채
        /// 답했다). StopChatUpload가 중간에 끊을 수 있다(그때 chat은 나가지 않는다).</summary>
        private IEnumerator UploadImagesAndSendChat(string message, List<Texture2D> images, bool useThink)
        {
            var uploadedIds = new List<string>();
            int failed = 0;
            foreach (var img in images)
            {
                if (img == null) continue;
                byte[] bytes = img.EncodeToJPG();
                WWWForm form = new WWWForm();
                form.AddBinaryData("file", bytes, "image.jpg", "image/jpeg");

                using UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form);
                Authorize(www);
                www.timeout = AttachmentUploadTimeoutSec(bytes.Length);
                _activeUploadReq = www;
                yield return www.SendWebRequest();
                _activeUploadReq = null;
                bool uploaded = false;
                if (www.result == UnityWebRequest.Result.Success)
                {
                    UploadImageResponse res = null;
                    try { res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text); }
                    catch (Exception e) { DebugLog.Verbose("[Upload] 응답 해석 실패: " + e.Message); }
                    if (res is { ok: true }) { uploadedIds.Add(res.image_id); uploaded = true; }
                }
                if (!uploaded)
                {
                    failed++;
                    DebugLog.Verbose($"[Upload] 캡처 첨부 업로드 실패 ({www.responseCode}): {www.error}");
                }
            }
            _uploadChatCo = null;
            DestroyUploadTextures();            // 갤러리는 전송 시점에 이미 비웠다 — 텍스처 수명은 여기서 끝난다

            // 빠진 그림이 있으면 알린다 — 답하는 동안에는 말풍선이 바빠 답이 끝난 뒤에 뜬다(PendingNoticeRunner가 다시 시도한다).
            if (failed > 0)
                PendingNoticeRunner.Queue.EnqueueRepeatable(
                    Loc.F("캡처한 그림 {0}장을 서버에 올리지 못해 빼고 보냈어요. 서버 연결을 확인한 뒤 다시 보내 주세요.", failed));

            SendChatPacket(message, uploadedIds, useThink);
        }

        /// <summary>chat 프레임 조립·송신 — req_id를 대기 회계(_ledger)에 등록하고 감정 옵션·think·user_time·자비스 설정을 함께 싣는다.</summary>
        private void SendChatPacket(string message, List<string> imageIds, bool useThink)
        {
            // 실제 송신 시점에 등록한다 — 업로드 중 취소된 chat은 대기 자격을 남기지 않는다 (스펙 2026-09-02 §5-1)
            var reqId = _ledger.Register(Time.realtimeSinceStartup);
            var pkt = new Packet<ChatPayload>
            {
                op = "chat",
                data = new ChatPayload
                {
                    text = message,
                    emotion = S.Current.misc.emotion,
                    image_ids = imageIds,
                    think = useThink,
                    user_time = userDateTime, // 서버가 로그 기록 시 사용 (없으면 수신 시각 폴백)
                    jarvis = OpenMascotAI.Jarvis.JarvisChatPayload.From(S.Current.jarvis, GameManager.Instance?.JarvisHost?.RoutineNames,
                                                                        GameManager.Instance?.JarvisHost?.AliasNames(false), GameManager.Instance?.JarvisHost?.AliasNames(true),
                                                                        GameManager.Instance?.JarvisHost?.RoutineDefs),   // 예약 루틴 판정용 정의(F20)
                    req_id = reqId,
                    tts = TtsWanted   // 조용한 모드(F10)면 false — 서버가 이 턴의 목소리를 만들지 않는다
                }
            };
            SendJson(pkt);

            // 전송 완료 후 입력 시각 리셋 (구 InsertLogData가 하던 역할)
            userDateTime = null;

            // 전송 완료 후 타이핑 종료 (응답 대기 상태는 _ledger.IsWaiting이 나타낸다)
            IsUserTyping = false;
        }

        #endregion

        #region Utils (유틸리티)

        /// <summary>POST /restart — 성공하면 상태 줄을 "다시 시작하는 중…"으로, 실패하면 "서버를 다시 시작하지 못했어요"(응답 코드는 '▸ 자세히' — StatusDetail)와
        /// 오류 표정·말풍선 한 줄. 응답 코드별 말풍선 대사는 없앴다(2026-10-25 — 코드는 '▸ 자세히'가 맡는다).</summary>
        private IEnumerator PostRestart()
        {
            using var req = new UnityWebRequest(httpRestartUrl, UnityWebRequest.kHttpVerbPOST);
            Authorize(req);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 60; // 모델 리로드 시간 고려
            _restartDetail = "";
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                _actionManager.LoadingCharacterAction(0);
                SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.RestartingLine, Color.yellow);
            }
            else
            {
                _actionManager.ErrorText(Loc.T("서버를 다시 시작하지 못했어요. 관리 패널에서 서버 상태를 확인해 주세요."));
                _restartDetail = OpenMascotAI.Intro.ServerCauseModel.RestartDetail(req.responseCode, req.error);   // 서버 연결 탭 '▸ 자세히'(Cause 조각)
                SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.RestartFailedLine, Color.red);
            }
        }

        /// <summary>인트로 씬인가 — 그 씬에는 캐릭터·말풍선·매니저가 없어 수신 처리 대부분을 건너뛴다.</summary>
        private bool IsIntroScene() => SceneManager.GetActiveScene().name == "IntroScene";

        /// <summary>발화가 끝났을 때 표정을 기본으로 되돌린다.</summary>
        private void SetLive2DIdle()
        {
            // 캐릭터 교체 시스템(3단계): 모델 컴포넌트 직접 접근 대신 파사드로 위임 —
            // 교체 중/캐릭터 없음 상태도 EmotialController가 흡수한다.
            GameManager.Instance?.EmotialController?.ClearExpression();
        }
        
        /// <summary>설정창 "서버 상태" 줄의 문구·색을 바꾼다(TextManager가 없는 인트로 씬에서는 무시).</summary>
        private void SetServerStatusText(string text, Color color)
        {
            if (_textManager == null) return;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.ServerStatusText].text = text;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.ServerStatusText].color = color;
        }

        /// <summary>"연결됨" 상태 줄(옛 "정상", 스펙 2026-10-16 character-app-ui §3-5) — 서버 버전 불일치면 꼬리를 붙이고 노란색(스펙 서버 업데이트 §4). 서버가 알려 준
        /// 외부 전송(외부 서비스·웹 검색)도 꼬리로 붙인다(F5, 구 서버는 없음). 헬스체크 전(_healthChecked=false)에는 Unknown이라도 꼬리를 붙이지 않는다 — 연결 직후
        /// "버전을 알 수 없어요"가 잠깐 비치는 것 방지.</summary>
        private void SetConnectedStatus()
        {
            string suffix = _healthChecked
                ? OpenMascotAI.Intro.VersionCompat.StatusSuffix(_serverCompat, Application.version, RuntimeState.ServerVersion)
                  + _outbound.StatusTail()
                : "";
            bool warn = _healthChecked && _serverCompat == OpenMascotAI.Intro.VersionCompatLevel.Mismatch;
            SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.ConnectedLine + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
        }

        /// <summary>
        /// 로그 저장소(서버 내장 DB) 상태 텍스트를 갱신합니다. (구 MySQL 1초 폴링 대체 — WS 연결 상태 기반, 같은 Text 슬롯 재사용)
        /// </summary>
        private void SetDbStatusText(string text, Color color)
        {
            if (_textManager == null) return;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.MySqlStatusText].text = text;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.MySqlStatusText].color = color;
        }

        #endregion
    }
}