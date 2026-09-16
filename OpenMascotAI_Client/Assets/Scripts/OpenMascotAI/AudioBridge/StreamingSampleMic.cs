using System;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Audio;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using OpenMascotAI.Live2D;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 음성 입력 오케스트레이터. 마이크 → VoicePipeline(VAD) → 발화 단위 서버 ASR 전사
    /// → 웨이크워드/필터 → InputHandler 전달까지의 생명주기와 UI를 관리한다.
    /// </summary>
    public partial class StreamingSampleMic : MonoBehaviour
    {
        #region Inspector Fields

        [Header("References (참조)")]
        [Tooltip("마이크 캡처")]
        public MicrophoneRecord microphoneRecord;

        // 구 전사 텍스트 표시용 text(TMP_InputField) 슬롯은 소비처 0건이라 삭제됨.

        #endregion

        #region Private Fields

        // 장치 이중 점유 거부 사유 — SafeStartAsync가 이 문구로 던지고, 두 catch가 이 문구로 2006을 가려낸다.
        private const string MicBusyMessage = "마이크 장치 사용 중";   // loc-ignore 예외 식별 문구(화면엔 2006 안내가 뜬다)

        private VoicePipeline _pipeline;
        private VoicePipelineWorker _worker;
        private SileroVadModelAdapter _vadModel;
        private readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        private volatile bool _isRunning;
        private bool _isStarting;
        private bool _isStopping;
        private bool _isDestroyed;
        private bool _isAppQuitting;

        private ActionManager _actionManager;
        private ServerClient _serverClient;
        private InputHandler _inputHandler;

        public bool IsRunning
        {
            get => _isRunning;
            set => _isRunning = value;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _actionManager = GameManager.Instance.ActionManager;
            _serverClient  = GameManager.Instance.ServerClient;
            _inputHandler  = GameManager.Instance.InputHandler;
        }

        private void Update()
        {
            _dispatcher.Update();
        }

        private void OnApplicationQuit()
        {
            _isAppQuitting = true;

            if (microphoneRecord != null)
            {
                try { microphoneRecord.StopRecord(); }
                catch { /* ignored */ }
            }

            DisposePipeline();
        }

        private void OnDestroy()
        {
            _isDestroyed = true;
            if (_isAppQuitting) return;
            _ = CleanupAsync();
        }

        #endregion

    }
}
