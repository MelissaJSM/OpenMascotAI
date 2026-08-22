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
using OpenMascotAI.Server.Protocol;

// 프로젝트 매니저들
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using OpenMascotAI.Live2D;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using S = OpenMascotAI.Settings.SettingsService;

// ReSharper disable EmptyGeneralCatchClause
// ReSharper disable InconsistentNaming
// ReSharper disable AsyncVoidMethod

namespace OpenMascotAI.Server
{
    /// <summary>
    /// 서버와의 통신(WebSocket, HTTP)을 담당하는 클라이언트 클래스입니다.
    /// 채팅, 피드백, 오디오 재생, 화면 관찰(Observer) 및 알림(Notification) 기능을 통합 관리합니다.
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

        #endregion

        #region Private Fields (비공개 필드)

        // 웹소켓 및 통신 관련
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<Action> _main = new();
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

        // UI 및 상태 제어
        private bool _hasActiveAnswer;

        // 락(Lock) 제어 변수들
        private bool _isWaitingForChatResult; // [1순위] 유저 채팅 결과를 기다리는 중인지 여부
        private bool _isObservingBusy;        // [2순위] 관찰 또는 알림 처리를 기다리는 중인지 여부 (이미지 처리 중 중복 방지)
        private Coroutine _observeTimeoutCo;  // 관찰/알림 타임아웃 코루틴 참조 (안전 해제용)

        // 외부 입력(InputField 등) 감지용 프로퍼티
        private bool IsUserTyping
        {
            get => desktopObserver != null && desktopObserver.isChatting;
            set { if (desktopObserver != null) desktopObserver.isChatting = value; }
        }

        // 상태 저장 (피드백용)
        private Action<string> _onFeedbackCompleted;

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

            // DesktopObserver 이벤트 구독
            if (desktopObserver != null)
            {
                desktopObserver.OnScreenChanged += (imageBytes) =>
                {
                    // 백그라운드 스레드에서 이벤트가 발생하므로 메인 스레드 큐로 전달
                    _main.Enqueue(() =>
                    {
                        // 연결 상태이고, 인트로 씬이 아닐 때만 처리
                        if (IsOpen && !IsIntroScene())
                        {
                            StartCoroutine(ProcessObserveRoutine(imageBytes));
                        }
                    });
                };
            }

            if (IsIntroScene()) return;

            _ = ConnectLoop();
        }

        private void Update()
        {
            while (_main.TryDequeue(out var a)) { try { a?.Invoke(); } catch (Exception e) { DebugLog.Verbose(e.ToString()); } }
        }

        private async void OnApplicationQuit() { _run = false; await Close("quit", hard: true); }
        
        private async void OnDestroy()
        {
            _run = false; 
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

            // [1순위 인터럽트] 루시아가 말하고 있거나 관찰/알림 분석 중이면 즉시 끊어버림
            if (_hasActiveAnswer || _isObservingBusy)
            {
                DebugLog.Verbose("[우선순위] 유저 채팅 감지! 진행 중인 대화 및 백그라운 작업을 강제 중단합니다.");
                ForceStopResponse();
            }

            // 채팅 대기 락(Lock) 설정
            IsUserTyping = true; 
            _isWaitingForChatResult = true; 
            
            DebugLog.Verbose("Sending message to server : " + message);
            userDateTime = NowString();
            _actionManager.LoadingCharacterAction(3545);

            // 캡처 갤러리 이미지 확인
            List<Texture2D> imagesToSend = new List<Texture2D>();
            if (_captureGalleryManager != null)
            {
                var captured = _captureGalleryManager.GetAllTextures();
                if (captured is { Count: > 0 }) imagesToSend.AddRange(captured);
            }

            if (imagesToSend.Count > 0)
                StartCoroutine(UploadImagesAndSendChat(message, imagesToSend, useThink));
            else
                SendChatPacket(message, null, useThink);
        }

        /// <summary>
        /// 피드백을 서버로 전송합니다.
        /// </summary>
        public void SendFeedbackToServer(string feedbackMessage, int feedbackID, Action<string> onCompleted = null)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. Feedback ignored.");
                _actionManager.ErrorCharacterAction(1,false);
                return;
            }

            _actionManager.LoadingCharacterAction(10);
            _onFeedbackCompleted = onCompleted;

            var pkt = new Packet<FeedbackPayload>
            {
                op = "feedback",
                data = new FeedbackPayload { feedback = feedbackMessage, number = feedbackID }
            };
            SendJson(pkt);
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
            // 기존 오디오 재생 중지
            if (_audioWaitCo != null) { StopCoroutine(_audioWaitCo); _audioSource.Stop(); _audioWaitCo = null; }
            
            // 🔥 통신 추적: 진행중인 다운로드 코루틴 및 웹 통신 강제 취소
            if (_downloadAudioCo != null) { StopCoroutine(_downloadAudioCo); _downloadAudioCo = null; }
            if (_activeAudioReq != null) { _activeAudioReq.Abort(); _activeAudioReq = null; }

            _actionManager.ActionCoroutineCheck();
            _panelManager.ResponseTextEnd(true);
            SetLive2DIdle();
            
            // 강제 중단 시 관찰/알림 타임아웃 코루틴 정리
            if (_observeTimeoutCo != null)
            {
                StopCoroutine(_observeTimeoutCo);
                _observeTimeoutCo = null;
            }

            // 자비스: 확인 패널 닫기 + 대기 중 도구 호출 superseded (스펙 충돌 #7)
            GameManager.Instance?.JarvisHost?.CancelPending("superseded");

            // 모든 락(Lock) 초기화
            _hasActiveAnswer = false;
            IsUserTyping = false;
            _isObservingBusy = false;
            _isWaitingForChatResult = false;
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
                yield return www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                    if (res is { ok: true }) uploadedIds.Add(res.image_id);
                }
            }
            if (_captureGalleryManager != null) _captureGalleryManager.ClearAll();
            
            SendChatPacket(message, uploadedIds, useThink);
        }

        private void SendChatPacket(string message, List<string> imageIds, bool useThink)
        {
            var pkt = new Packet<ChatPayload>
            {
                op = "chat",
                data = new ChatPayload
                {
                    text = message,
                    emotion = S.Current.misc.emotion,
                    image_ids = imageIds,
                    think = useThink,
                    user_birth_date = S.Current.profile.birthDate,
                    user_gender = S.Current.profile.gender == 0 ? "Man" : "Woman",
                    user_name = S.Current.profile.userName,
                    user_time = userDateTime, // 서버가 로그 기록 시 사용 (없으면 수신 시각 폴백)
                    jarvis = OpenMascotAI.Jarvis.JarvisChatPayload.From(S.Current.jarvis)
                }
            };
            SendJson(pkt);

            // 전송 완료 후 입력 시각 리셋 (구 InsertLogData가 하던 역할)
            userDateTime = null;

            // 전송 완료 후 타이핑 종료 (응답 대기 상태 _isWaitingForChatResult는 유지됨)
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
                SetServerStatusText("재시작중..", Color.yellow);
            }
            else
            {
                _actionManager.ErrorCharacterAction((int)req.responseCode, false);
                SetServerStatusText("오류 발생", Color.red);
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
            SetServerStatusText("정상" + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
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