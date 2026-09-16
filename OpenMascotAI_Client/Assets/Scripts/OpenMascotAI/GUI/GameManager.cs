using OpenMascotAI.AudioBridge;
using OpenMascotAI.Capture;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.Serialization;

using OpenMascotAI.GUI.Bootstrap;
using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Lock;
using OpenMascotAI.Windows.Process;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Watchers;
namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 게임의 전반적인 상태와 주요 컴포넌트들을 관리하는 싱글톤 매니저 클래스입니다.
    /// 다른 클래스에서 필요한 매니저나 컨트롤러에 접근할 수 있는 중앙 허브 역할을 합니다.
    /// </summary>
    // 설정 재구축(Stage 3): Awake에서 설정 서비스·미러를 초기화하므로 다른 매니저보다
    // 먼저 실행되어야 한다 — 실행 순서를 속성으로 못박는다 (Task 10 리뷰 I1).
    [DefaultExecutionOrder(-1000)]
    public class GameManager : MonoBehaviour
    {
        #region Singleton (싱글톤)

        /// <summary>
        /// GameManager의 싱글톤 인스턴스입니다.
        /// </summary>
        public static GameManager Instance { get; private set; }

        #endregion

        #region Live2D Components (Live2D 관련 컴포넌트)

        [Header("Live2D Objects & Settings")]
        // 구 live2DGameObject(씬 prefab 인스턴스 직참조)는 캐릭터 교체 시스템에서 제거 —
        // 모델은 CharacterHost가 런타임에 만든다. 씬에는 부모 앵커("Live2D Character")만 남는다.
        [Tooltip("런타임 로드 캐릭터의 부모(씬 'Live2D Character')")]
        [SerializeField] private Transform live2DParent;
        public Transform Live2DParent => live2DParent;
        public OpenMascotAI.Characters.CharacterHost CharacterHost { get; private set; }
        /// <summary>현재 캐릭터 루트(교체 시 바뀐다). 소비자는 매 호출 읽거나 CharacterHost.CharacterChanged를 구독.</summary>
        public GameObject Live2DGameObject => CharacterHost != null && CharacterHost.Current != null ? CharacterHost.Current.Root : null;

        // 구 cubismLookTarget은 5차 T10에서 제거 — 소비자 0건. 시선 추적 컴포넌트
        // 자체는 씬에 살아 있고 자기 Update로 동작한다(참조 보유자가 없었을 뿐).

        [Tooltip("Live2D 감정 및 모션 제어 컨트롤러")]
        [SerializeField] private EmotialController emotialController;
        public EmotialController EmotialController => emotialController;

        // 구 live2DButtonPosition 필드는 5차 T9에서 제거 — 스텁이라 씬 값도 None이었고
        // 바운드 계산은 CharacterBoundsUtil이, 히트/드래그는 CharacterHitService·
        // CharacterDragController가 승계했다.

        // 구 Live2DOriginalScale은 캐릭터 교체 시스템에서 제거 — 기준 배율의 원본은
        // 로더가 정규화하며 계산한 LoadedCharacter.BaseScale이다(스펙 §2).

        #endregion

        #region UI & Input Components (UI 및 입력 관련 컴포넌트)

        [Header("UI & Input Controllers")]
        [Tooltip("사용자 입력을 처리하는 핸들러")]
        [SerializeField] InputHandler inputHandler;
        public InputHandler InputHandler => inputHandler;

        [Tooltip("UI 페이드 효과를 쉽게 사용하기 위한 래퍼 클래스")]
        [SerializeField] private FadeControllerUser fadeControllerUser;
        public FadeControllerUser FadeControllerUser => fadeControllerUser;

        [Tooltip("UI 페이드 효과를 제어하는 핵심 컨트롤러")]
        [SerializeField] private FadeController fadeController;
        public FadeController FadeController => fadeController;

        [Tooltip("사이드바 UI 관리자")]
        [SerializeField] private SideBarManager sideBarManager;
        public SideBarManager SideBarManager => sideBarManager;

        [Tooltip("패널 UI 관리자")]
        [SerializeField] PanelManager panelManager;
        public PanelManager PanelManager => panelManager;

        [Tooltip("텍스트 UI 관리자")]
        [SerializeField] TextManager textManager;
        public TextManager TextManager => textManager;

        [Tooltip("토글 UI 관리자")]
        [SerializeField] ToggleManager toggleManager;
        public ToggleManager ToggleManager => toggleManager;

        [Tooltip("드롭다운 UI 관리자")]
        [SerializeField] private DropdownManager dropdownManager;
        public DropdownManager DropdownManager => dropdownManager;

        [Tooltip("전반적인 설정 UI 컨트롤러")]
        [SerializeField] private SettingController settingController;
        public SettingController SettingController => settingController;

        /// <summary>
        /// 설정 재구축(Stage 3): 선언적 위젯 바인딩 묶음. UiRuntimeBootstrap.Install이
        /// **매번 새 인스턴스**를 만들어 대입한다 — 씬 재로드(ProgramRebooter) 후에는
        /// 위젯이 전부 새 인스턴스라 구 BindingSet은 파괴된 참조 뭉치이기 때문이다.
        /// Install 이전(부팅 초기 LoadSettings)에는 null이므로 소비자는 널 가드 필수.
        /// </summary>
        public OpenMascotAI.GUI.SettingsUi.SettingsBindingInstaller SettingsBindings { get; set; }

        /// <summary>
        /// 설정창 캐릭터 탭 "캐릭터" 카드 컨트롤러(UiRuntimeBootstrap이 설치).
        /// 설정창을 열 때 목록/선택/품질을 다시 읽어야 하므로 SettingController가 참조한다.
        /// 베이커 미실행·charHost 결손 시 null이므로 소비자는 널 가드 필수.
        /// </summary>
        public OpenMascotAI.GUI.CharacterUi.CharacterCardController CharacterCard { get; set; }

        /// <summary>클릭스루 판정기(UiRuntimeBootstrap이 설치). 창 열기/닫기 경로가 즉시 재평가(RequestReevaluate)를 요청할 때 쓴다.
        /// 부트스트랩 이전·에디터 결손 시 null — 소비자는 널 가드 필수.</summary>
        public ClickThroughController ClickThrough { get; set; }

        /// <summary>자비스 모드 호스트(UiRuntimeBootstrap.WireJarvis가 설치). tool_request 처리·확인 패널·실행 로그. 부트스트랩 이전엔 null — 널 가드 필수.</summary>
        public OpenMascotAI.JarvisHost.JarvisHost JarvisHost { get; set; }

        /// <summary>설정창 '자비스' 탭 컨트롤러(UiRuntimeBootstrap.WireJarvis가 설치).
        /// 트레이/우클릭 메뉴가 마스터 토글을 바꿨을 때 그 한 줄만 다시 읽히려고 참조한다(RefreshMaster).
        /// 탭 베이크 미실행 시 null — 널 가드 필수.</summary>
        public OpenMascotAI.GUI.SettingsUi.JarvisTabController JarvisTab { get; set; }

        #endregion

        #region System & Network Components (시스템 및 네트워크 관련 컴포넌트)

        [Header("System & Network")]
        [Tooltip("윈도우 투명화 및 창 관리")]
        [SerializeField] TransparentApp transparentApp;
        public TransparentApp TransparentApp => transparentApp;

        [Tooltip("서버 통신 클라이언트")]
        [SerializeField] private ServerClient serverClient;
        public ServerClient ServerClient => serverClient;

        [Tooltip("서버 로그 RPC 프록시")]
        [SerializeField, FormerlySerializedAs("mySQLManager")] private LogRpcClient logRpcClient;
        public LogRpcClient LogRpcClient => logRpcClient;

        [Tooltip("캐릭터 행동 및 상태 메시지 관리자")]
        [SerializeField] private ActionManager actionManager;
        public ActionManager ActionManager => actionManager;

        [Tooltip("설정 저장 및 로드 컨트롤러")]
        [SerializeField] private SaveController saveController;
        public SaveController SaveController => saveController;

        [Tooltip("오디오 소스 컴포넌트")]
        [SerializeField] private AudioSource audioSource;
        public AudioSource AudioSource => audioSource;

        [Tooltip("로그 기록 및 관리 컨트롤러")]
        [SerializeField] private LogController logController;
        public LogController LogController => logController;

        // 구 powerController는 5차 T10에서 제거 — 소비자 0건(공개 프로퍼티조차 없었다).
        // 컴포넌트는 Windows/PowerController GO에 살아 있고 씬 UnityEvent가 직접
        // 참조하므로 전원 버튼 동작은 이 필드와 무관하다.

        [Tooltip("프로그램 종료 관리자")]
        [SerializeField] private ProgramShutdown programShutdown;
        public ProgramShutdown ProgramShutdown => programShutdown;

        [Tooltip("프로그램 재부팅 관리자")]
        [SerializeField] private ProgramRebooter programRebooter;
        public ProgramRebooter ProgramRebooter => programRebooter;

        // 구 systemInformation(GPU 매칭)은 서버 ASR 전환으로 제거 — 클라 GPU는 음성인식과 무관.

        // 구 instructionController는 5차 T10에서 제거 — 소비자 0건. 부트스트랩이
        // FindFirstObjectByType<InstructionController>()로 직접 획득한다
        // (UiRuntimeBootstrap: 가이드 뷰어·About 배선).

        [Tooltip("잠금 화면 및 보안 관리자")]
        [SerializeField] LockController lockController;
        public LockController LockController => lockController;

        [Tooltip("알림 감시 (내부 워처)")] [SerializeField] private NotificationManager notificationManager;
        public NotificationManager NotificationManager => notificationManager;

        #endregion

        #region AI & Voice Components (AI 및 음성 관련 컴포넌트)

        [Header("AI & Voice Recognition")]
        [Tooltip("오디오 모델 다운로더")]
        [SerializeField] private AudioModelDownloader audioModelDownloader;
        public AudioModelDownloader AudioModelDownloader => audioModelDownloader;

        [Tooltip("마이크 녹음 및 VAD 처리")]
        [SerializeField] private MicrophoneRecord microphoneRecord;
        public MicrophoneRecord MicrophoneRecord => microphoneRecord;

        [Tooltip("실시간 스트리밍 마이크 샘플 처리")]
        [SerializeField] private StreamingSampleMic streamingSampleMic;
        public StreamingSampleMic StreamingSampleMic => streamingSampleMic;
        
        
        #endregion

        #region Capture Components (캡처 관련 컴포넌트)

        [Header("Screen Capture")]
        [Tooltip("화면 캡처 오버레이 및 영역 선택")]
        [SerializeField] SnippingOverlay snippingOverlay;
        public SnippingOverlay SnippingOverlay => snippingOverlay;

        [Tooltip("캡처된 이미지 갤러리 관리자")]
        [SerializeField] CaptureGalleryManager captureGalleryManager;
        public CaptureGalleryManager CaptureGalleryManager => captureGalleryManager;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            // 설정 재구축(Stage 3): 부팅 시 settings.json 로드(+1회 마이그레이션).
            // 다른 매니저 Awake보다 앞선다는 보장은 이 클래스에 붙은
            // [DefaultExecutionOrder(-1000)]에서 나온다(멱등이라 중복 호출 무해).
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            // UI 언어도 여기서 맞춘다 — 에디터에서 MainScene을 직접 실행하면 인트로를 거치지 않아, 뒤따르는 Awake/OnEnable의
            // Loc.T가 한국어 기본으로 굳는다(멱등 — SaveController.EnsureSettingsLoaded 등 기존 호출과 중복 무해).
            OpenMascotAI.GUI.Localize.LocBootstrap.Sync();
            // 병존기 재이관(Stage 4) — 잠금 4키가 PlayerPrefs에 남아 있으면 신 상태로 흡수 후 삭제.
            // LockController.Awake(비밀번호 초기화)와 아래 Start의 잠금 판정보다 반드시 앞서야 한다.
            LockController.ReconcileLegacyLockKeys();

            // 싱글톤 패턴 구현
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject); // 중복된 인스턴스 제거
                return;
            }

            Instance = this; // 현재 인스턴스를 싱글톤으로 설정
            s_quitting = false; // 에디터 도메인 리로드 없이 재생을 반복해도 종료 표식이 남지 않게

            // 캐릭터 런타임 로드(동기) — 다른 컴포넌트의 Start보다 앞서야 EmotialController/부트스트랩이 모델을 본다.
            if (live2DParent == null)
                Debug.LogError("[GameManager] live2DParent 미배선 — Task 18 씬 마이그레이션 필요");
            CharacterHost = gameObject.AddComponent<OpenMascotAI.Characters.CharacterHost>();
            CharacterHost.Initialize(new OpenMascotAI.Characters.LoaderContext
            {
                Parent = live2DParent,
                AudioInput = audioSource,
                LookTarget = FindFirstObjectByType<CubismLookTarget>(),
                SortingOrder = 22,
            });
            // DontDestroyOnLoad(gameObject); // 필요 시 주석 해제 (씬 전환 시 유지)
        }

        public void Start()
        {
            // 초기화 시작 플래그 설정
            RuntimeState.IsStartMode = true;

            // VAD 모델 확인 및 초기화
            microphoneRecord.CheckVadModel();

            // 저장된 설정 로드 (UI, 서버 설정 등)
            saveController.LoadSettings();

            // 저장된 마이크를 실제 녹음 장치로 — 전에는 드롭다운을 만져야만 반영돼 재시작하면 기본 장치로 돌아갔다(스펙 2026-09-14 sound-settings §4-7)
            microphoneRecord.ApplySavedDevice(OpenMascotAI.Settings.SettingsService.Current.voice.micDevice);

            // Live2D 위치 로드 및 적용 (화면 밖 복구 포함)
            saveController.LoadLive2DLocation();

            // UI 런타임 부트스트랩 (5차 T8) — 씬은 T6에서 완전 베이크됐으므로 구조 변형은
            // 없다. 컨트롤러 설치 + 비직렬화 배선(리스너·델리게이트) 복구만 수행.
            UiRuntimeBootstrap.Install(this);

            // 잠금 상태 확인 및 적용 (Task 14: Lock 섹션 이관 완료 — 구 PlayerPrefs 키는 Awake에서 흡수됐다)
            // lockingOn: 잠금 기능 활성화 여부, bootingLocked: 부팅 시 잠금 여부
            // 기본값은 둘 다 false: 구 코드의 기본 1은 이 줄만의 예외였고(LockController는 0),
            // 마이그레이션 후 키 부재 시 잠금 오발동을 일으켰다 (Task 10 리뷰 I2')
            var locking = OpenMascotAI.Settings.SettingsService.Current.locking;
            lockController.LockManagement(locking.lockingOn || locking.bootingLocked);

            // 초기화 완료 플래그 해제
            RuntimeState.IsStartMode = false;
        }

        /// <summary>OnApplicationQuit은 모든 OnDestroy보다 앞서 불린다 — 종료 중 표식.</summary>
        static bool s_quitting;
        private void OnApplicationQuit() => s_quitting = true;

        private void OnDestroy()
        {
            if (Instance != this) return;   // Awake가 파괴한 중복 인스턴스
            // 씬 전환(MainScene → IntroScene 재시작/초기화) 때 미사용 에셋 회수 1회. 구 InputHandler/SettingController/
            // LogController/ActionManager/ProgramMonitor/AudioModelDownloader의 OnDestroy가 저마다 부르던
            // Resources.UnloadUnusedAssets(같은 프레임에 연속 6회)를 여기 한 곳으로 통합(Task 17-3).
            // 앱 종료 중에는 프로세스가 곧 사라지므로 회수가 무의미 — 종료 지연만 늘린다 → 생략.
            if (s_quitting) return;
            Resources.UnloadUnusedAssets();
        }

        #endregion
    }
}
