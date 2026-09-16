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
    /// (partial: Transport=연결/수신/송신, Protocol=수신 op 분기, LogRpc=로그 RPC, Media=ASR·오디오 재생, Observe=관찰·알림)
    /// </summary>
    public partial class ServerClient : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("Endpoints (자동 설정됨)")]
        [Tooltip("웹소켓 연결 URL")]
        [SerializeField] private string wsUrl;
        [Tooltip("오디오 파일 다운로드 기본 URL")]
        [SerializeField] private string httpAudioBase;
        [Tooltip("서버 재시작 요청 URL")]
        [SerializeField] private string httpRestartUrl;
        [Tooltip("서버 상태 확인(Health Check) URL")]
        [SerializeField] private string healthUrl;
        [Tooltip("이미지 업로드 URL")]
        [SerializeField] private string uploadImageUrl;
        [Tooltip("발화 오디오 ASR 업로드 URL")]
        [SerializeField] private string asrUrl;
        [Tooltip("ASR 설정/준비 상태 조회 URL")]
        [SerializeField] private string asrStatusUrl;
        [Tooltip("화자 등록(샘플 5개 업로드) URL")]
        [SerializeField] private string speakerEnrollUrl;
        [Tooltip("화자 보정(샘플 1개 업로드) URL")]
        [SerializeField] private string speakerCalibrateUrl;
        [Tooltip("화자 등록 삭제 URL")]
        [SerializeField] private string speakerDeleteUrl;

        [Header("WebSocket Configuration")]
        [Tooltip("연결 타임아웃 (초)")]
        [SerializeField] private int connectTimeout = 120;
        [Tooltip("하트비트(Ping) 응답 대기 시간 (초)")]
        [SerializeField] private float heartbeatGrace = 60f;
        [Tooltip("자동 재연결 활성화 여부")]
        [SerializeField] private bool autoReconnect = true;
        [Tooltip("재연결 시도 초기 지연 시간 (초)")]
        [SerializeField] private float reconnectInitialDelay = 1f;
        [Tooltip("재연결 시도 최대 지연 시간 (초)")]
        [SerializeField] private float reconnectMaxDelay = 20f;

        [Header("HTTP Configuration")]
        [Tooltip("HTTP 요청 타임아웃 (초)")]
        [SerializeField] private int requestTimeout = 600;

        [Header("UI References")]
        [Tooltip("웹소켓 연결 상태를 표시할 이미지")]
        [SerializeField] private Image wsDetect;

        // 구 wsLoading은 5차 T10에서 제거 — 소비자 0건("연결 중" 상태 표시가 없어졌다).
        // 형제 wsDetect/wsConnect/wsError는 실사용 중이라 유지.
        [Tooltip("연결 성공 상태 스프라이트")]
        [SerializeField] private Sprite wsConnect;
        [Tooltip("연결 실패/에러 상태 스프라이트")]
        [SerializeField] private Sprite wsError;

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

        #endregion

        #region Private Fields (비공개 필드)

        // 웹소켓 및 통신 관련
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<Action> _main = new();
        // 송신 직렬화(스펙 2026-09-02 C8) — ClientWebSocket은 SendAsync 동시 호출을 허용하지 않는 구현이 있고,
        // chat_cancel → chat 순서가 뒤집히면 안 된다. 큐 + 단일 펌프로 순서·단일성을 보장한다.
        private readonly ConcurrentQueue<byte[]> _sendQueue = new();
        private int _sendPumpRunning;       // 0/1 (Interlocked)
        private string _clientId;
        private float _lastServerPingAt = -999f;
        private bool _connecting;
        private bool _closing;
        private bool _run = true;
        private Coroutine _audioWaitCo;

        // 서버 버전 호환(스펙 서버 업데이트 §4) — /health.version으로 판정, 상태 줄 꼬리·로그로만 안내(부팅은 막지 않음).
        // _healthChecked: 헬스체크가 한 번이라도 성공했는지. false면 연결 직후 Unknown 꼬리가 잠깐 붙는 것을 막는다.
        private OpenMascotAI.Intro.VersionCompatLevel _serverCompat = OpenMascotAI.Intro.VersionCompatLevel.Unknown;
        private bool _healthChecked;
        
        // 🔥 추가: 진행 중인 다운로드를 추적하기 위한 변수
        private Coroutine _downloadAudioCo;
        private UnityWebRequest _activeAudioReq;
        // 레거시(비스트리밍) 재생 경로가 _audioSource.clip에 할당한 클립 — 이 필드가 가리키는 클립만 이 경로가 파괴한다.
        // 스트리밍 경로(_streamSegments)도 같은 _audioSource.clip을 쓰므로, 소유권 구분 없이 "clip이 있으면 파괴"하면
        // 스트리밍이 방금 재생 중인 클립을 레거시 코드가 파괴해버릴 수 있었다(리뷰 I2).
        private AudioClip _legacyClip;

        // UI 및 상태 제어
        private bool _hasActiveAnswer;

        // 락(Lock) 제어 변수들
        // [1순위] 유저 채팅 결과를 기다리는 중인지 — 종결 프레임을 못 받은 chat(req_id)이 있거나 캡처 업로드가 진행 중
        private bool _isWaitingForChatResult => _ledger.IsWaiting || _uploadChatCo != null;
        private Coroutine _uploadChatCo;              // 캡처 첨부 채팅의 업로드 코루틴 — ForceStopResponse·끊김에서 멈춘다 (C5)
        private List<Texture2D> _uploadTextures;      // 업로드 중인 스냅샷 텍스처 — 완료·취소 양쪽에서 Destroy
        private UnityWebRequest _activeUploadReq;     // 진행 중인 캡처 업로드 요청 — StopChatUpload에서 Abort (코루틴 중단만으로는 요청이 살아남는다)
        private bool _isObservingBusy;        // [2순위] 관찰 또는 알림 처리를 기다리는 중인지 여부 (이미지 처리 중 중복 방지)
        private Coroutine _observeTimeoutCo;  // 관찰/알림 타임아웃 코루틴 참조 (안전 해제용)

        // 외부 입력(InputField 등) 감지용 프로퍼티
        private bool IsUserTyping
        {
            get => desktopObserver != null && desktopObserver.isChatting;
            set { if (desktopObserver != null) desktopObserver.isChatting = value; }
        }

        // 로그용
        [HideInInspector] public string userDateTime;
        private string NowString() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        // 로그 RPC 요청-응답 상관: request_id → 성공(raw json) / 타임아웃 콜백
        // 수신 스레드(ReceiveLoop)와 메인 스레드 양쪽에서 접근하므로 반드시 lock(_pendingLogOps)으로 보호합니다.
        private readonly Dictionary<string, Action<string>> _pendingLogOps = new();
        private readonly Dictionary<string, Action> _pendingLogTimeouts = new();
        private const float LogOpTimeoutSec = 10f;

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

        private void Start()
        {
            BuildUrlsFromSettings();

            // DesktopObserver 이벤트 구독 — 명명 메서드라야 OnDestroy에서 구독 해제가 가능하다(A10, 2026-09-17).
            if (desktopObserver != null)
                desktopObserver.OnScreenChanged += HandleScreenChanged;

            if (IsIntroScene()) return;

            _ = ConnectLoop();
        }

        private void Update()
        {
            while (_main.TryDequeue(out var a)) { try { a?.Invoke(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); } }
            _ledger.Expire(Time.realtimeSinceStartup);   // 서버가 종결 프레임을 못 보낸 chat이 관찰·안내 게이트를 영구히 막지 않게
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

        private async void OnApplicationQuit() { _run = false; await Close("quit", hard: true); }

        private async void OnDestroy()
        {
            _run = false;
            if (desktopObserver != null) desktopObserver.OnScreenChanged -= HandleScreenChanged;   // 익명 람다는 해제 불가했다(A10)
            try { _cts?.Cancel(); } catch { }
            if (!IsIntroScene()) ForceStopResponse();
            await Close("destroy", hard: true);
        }

        #endregion

        #region Initialization (초기화)

        /// <summary>
        /// 저장 설정(server.ip/port)을 바탕으로 서버 URL들을 구성합니다.
        /// </summary>
        public void BuildUrlsFromSettings()
        {
            _clientId = SystemInfo.deviceUniqueIdentifier ?? ("client-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var u = ServerUrls.Build(S.Current.server.ip, S.Current.server.port, _clientId);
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

        /// <summary>진행 중 캡처 업로드 코루틴 중단 + 스냅샷 텍스처 해제.</summary>
        private void StopChatUpload()
        {
            if (_uploadChatCo != null) { StopCoroutine(_uploadChatCo); _uploadChatCo = null; }
            if (_activeUploadReq != null) { _activeUploadReq.Abort(); _activeUploadReq = null; }
            DestroyUploadTextures();
        }

        private void DestroyUploadTextures()
        {
            if (_uploadTextures == null) return;
            foreach (var t in _uploadTextures) if (t != null) Destroy(t);
            _uploadTextures = null;
        }

        #endregion

        #region Private Helpers (내부 헬퍼)

        private IEnumerator UploadImagesAndSendChat(string message, List<Texture2D> images, bool useThink)
        {
            var uploadedIds = new List<string>();
            foreach (var img in images)
            {
                if (img == null) continue;
                byte[] bytes = img.EncodeToJPG();
                WWWForm form = new WWWForm();
                form.AddBinaryData("file", bytes, "image.jpg", "image/jpeg");

                using UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form);
                www.timeout = requestTimeout;
                _activeUploadReq = www;
                yield return www.SendWebRequest();
                _activeUploadReq = null;
                if (www.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                    if (res is { ok: true }) uploadedIds.Add(res.image_id);
                }
            }
            _uploadChatCo = null;
            DestroyUploadTextures();            // 갤러리는 전송 시점에 이미 비웠다 — 텍스처 수명은 여기서 끝난다

            SendChatPacket(message, uploadedIds, useThink);
        }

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
                                                                        GameManager.Instance?.JarvisHost?.AliasNames(false), GameManager.Instance?.JarvisHost?.AliasNames(true)),
                    req_id = reqId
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

        private IEnumerator PostRestart()
        {
            using var req = new UnityWebRequest(httpRestartUrl, UnityWebRequest.kHttpVerbPOST);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 60; // 모델 리로드 시간 고려
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                _actionManager.LoadingCharacterAction(0);
                SetServerStatusText(Loc.T("재시작중.."), Color.yellow);
            }
            else
            {
                _actionManager.ErrorCharacterAction((int)req.responseCode, false);
                SetServerStatusText(Loc.T("오류 발생"), Color.red);
            }
        }

        private bool IsIntroScene() => SceneManager.GetActiveScene().name == "IntroScene";
        
        private void SetLive2DIdle()
        {
            // 캐릭터 교체 시스템(3단계): 모델 컴포넌트 직접 접근 대신 파사드로 위임 —
            // 교체 중/캐릭터 없음 상태도 EmotialController가 흡수한다.
            GameManager.Instance?.EmotialController?.ClearExpression();
        }
        
        private void SetServerStatusText(string text, Color color)
        {
            if (_textManager == null) return;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.ServerStatusText].text = text;
            _textManager.Texts[(int)UISettingEnums.TextsEnum.ServerStatusText].color = color;
        }

        /// <summary>"정상" 상태 줄 — 서버 버전 불일치면 꼬리를 붙이고 노란색(스펙 서버 업데이트 §4).
        /// 헬스체크 전(_healthChecked=false)에는 Unknown이라도 꼬리를 붙이지 않는다 — 연결 직후 "확인 불가"가 잠깐 비치는 것 방지.</summary>
        private void SetConnectedStatus()
        {
            string suffix = _healthChecked
                ? OpenMascotAI.Intro.VersionCompat.StatusSuffix(_serverCompat, Application.version, RuntimeState.ServerVersion)
                : "";
            bool warn = _healthChecked && _serverCompat == OpenMascotAI.Intro.VersionCompatLevel.Mismatch;
            SetServerStatusText(Loc.T("정상") + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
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