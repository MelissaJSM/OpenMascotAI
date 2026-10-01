// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/StreamingSampleMic.cs
// StreamingSampleMic의 원본 조각 — 직렬화 필드·상태 플래그·Unity 생명주기(Awake/Update/OnApplicationQuit/OnDestroy).
// 시작/중지·버튼은 .Capture.cs, VAD 억제·전사·전송은 .Pipeline.cs. 씬의 GameManager 곁에 붙어 있고
// 트레이 메뉴(UiRuntimeBootstrap.Tray)·설정창 음성 탭·서버 asr 상태 변화(ServerClient.Transport)가 OnButtonPressed/OnRestart를 부른다.
// EN: Root partial of the voice-input orchestrator (mic → VAD pipeline → server ASR → InputHandler): serialized fields,
//     state flags and Unity lifecycle. Start/stop lives in .Capture.cs, suppression/transcription in .Pipeline.cs.
// ──────────────────────────────────────────────────────────────────────────────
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

        /// <summary>오디오 블록을 공급하는 마이크 컴포넌트(같은 GO). 버튼 스프라이트·VAD 파라미터도 여기서 읽는다.</summary>
        [Header("References (참조)")]
        [Tooltip("마이크 캡처")]
        public MicrophoneRecord microphoneRecord;

        // 구 전사 텍스트 표시용 text(TMP_InputField) 슬롯은 소비처 0건이라 삭제됨.

        #endregion

        #region Private Fields

        // 장치 이중 점유 거부 사유 — SafeStartAsync가 이 문구로 던지고, 두 catch가 이 문구로 2006을 가려낸다.
        private const string MicBusyMessage = "마이크 장치 사용 중";   // loc-ignore 예외 식별 문구(화면엔 2006 안내가 뜬다)

        // 한 세션의 부품 셋 — SafeStartAsync가 만들고 DisposePipeline이 함께 버린다(부분 초기화 실패도 같은 경로).
        private VoicePipeline _pipeline;
        private VoicePipelineWorker _worker;
        private SileroVadModelAdapter _vadModel;
        private readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();   // 워커 스레드 발화 결과를 메인으로 옮긴다
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);   // 시작/중지/정리를 직렬화 — async void 진입점이 겹쳐도 한 번에 하나만

        // 상태 플래그. _isRunning만 volatile — 외부(트레이·상태등)가 다른 시점에 읽는다. 나머지는 메인 스레드 전용.
        private volatile bool _isRunning;
        private bool _isStarting;     // SafeStartAsync 재진입 방지(await 중에는 _isRunning이 아직 false)
        private bool _isStopping;     // SafeStopAsync 재진입 방지
        private bool _isDestroyed;    // OnDestroy 뒤 늦게 깨어난 await가 파괴된 컴포넌트를 만지지 않게
        private bool _isAppQuitting;  // 종료 중엔 비동기 정리 대신 OnApplicationQuit의 동기 정리만 한다

        private ActionManager _actionManager;
        private ServerClient _serverClient;
        private InputHandler _inputHandler;

        /// <summary>마이크 스트림이 켜져 있는가(트레이 메뉴 체크·상태등이 읽는다). setter는 외부 강제 동기화용.</summary>
        public bool IsRunning
        {
            get => _isRunning;
            set => _isRunning = value;
        }

        #endregion

        #region Unity Lifecycle

        /// <summary>GameManager에서 협력자(ActionManager·ServerClient·InputHandler)를 캐시한다. 지난 씬의 마이크 고장 표식은 지운다(새 세션 — 켤 때 다시 판정한다).</summary>
        private void Awake()
        {
            _actionManager = GameManager.Instance.ActionManager;
            _serverClient  = GameManager.Instance.ServerClient;
            _inputHandler  = GameManager.Instance.InputHandler;
            RuntimeState.MicFault = false;
        }

        /// <summary>워커 스레드가 넘긴 발화 콜백(TranscribeAsync 시작)을 메인 스레드에서 비운다.</summary>
        private void Update()
        {
            _dispatcher.Update();
        }

        /// <summary>앱 종료 — 게이트를 기다리지 않고 마이크·파이프라인을 즉시 동기 정리한다(비동기 정리는 종료 중 완료를 보장 못 함).</summary>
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

        /// <summary>컴포넌트 파괴 — 종료 중이 아니면 게이트를 잡고 정상 중지 절차(CleanupAsync)를 밟는다.</summary>
        private void OnDestroy()
        {
            _isDestroyed = true;
            if (_isAppQuitting) return;
            _ = CleanupAsync();
        }

        #endregion

    }
}
