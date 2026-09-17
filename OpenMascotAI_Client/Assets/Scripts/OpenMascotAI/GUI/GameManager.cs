// ──────────────────────────────────────────────────────────────────────────────
// GUI/GameManager.cs
// MainScene의 앱 수명 중심 — 씬 매니저/컨트롤러 참조 허브(싱글톤)이자 부팅 순서의 출발점.
//
// 기동 순서(IntroScene → MainScene 로드 뒤):
//   Awake([DefaultExecutionOrder(-1000)]이라 다른 모든 매니저보다 먼저)
//     1) SettingsService.EnsureInitialized — settings.json 로드(+1회 마이그레이션)
//     2) LocBootstrap.Sync — UI 언어 확정(에디터에서 MainScene 직접 실행 대비)
//     3) LockController.ReconcileLegacyLockKeys — 구 PlayerPrefs 잠금 키 흡수
//     4) 싱글톤 확정 → CharacterHost를 이 GO에 AddComponent + 동기 캐릭터 로드
//   (다른 매니저들의 Awake — InputHandler/PanelManager/SideBarManager 등이 GameManager.Instance로 참조를 얻는다)
//   Start
//     5) IsStartMode=true → VAD 모델 확인 → SaveController.LoadSettings → 마이크 장치 적용 → 캐릭터 위치 복원
//     6) UiRuntimeBootstrap.Install(this) — 런타임 컨트롤러 설치·비직렬화 배선·SettingsBindings 1회 LoadAll
//     7) 잠금 판정(LockManagement) → IsStartMode=false
//
// 소유 관계: [SerializeField] 필드는 씬이 배선한 컴포넌트(이 클래스는 참조만 보유, 수명은 씬).
// set 가능한 프로퍼티(CharacterHost·SettingsBindings·CharacterCard·ClickThrough·JarvisHost·JarvisTab)는
// 부트스트랩이 런타임에 만들어 대입하므로 Install 이전엔 null — 소비자는 널 가드 필수.
// OnDestroy는 씬 전환 시 미사용 에셋 회수를 한 곳에서 1회만 한다.
// EN: Singleton hub of MainScene — holds scene-wired manager references and drives boot order:
//     Awake (runs first via DefaultExecutionOrder) loads settings/locale/legacy lock keys and creates
//     CharacterHost; Start loads saved settings, then UiRuntimeBootstrap.Install wires runtime controllers.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>런타임 로드 캐릭터가 붙는 씬 앵커. Awake에서 CharacterHost의 LoaderContext.Parent로 넘긴다.</summary>
        [Tooltip("런타임 로드 캐릭터의 부모(씬 'Live2D Character')")]
        [SerializeField] private Transform live2DParent;
        /// <summary>캐릭터 부모 앵커(씬 'Live2D Character').</summary>
        public Transform Live2DParent => live2DParent;
        /// <summary>캐릭터 로드/교체 호스트 — Awake에서 이 GO에 AddComponent 하고 동기 초기화한다. 캐릭터 교체 알림은 CharacterHost.CharacterChanged.</summary>
        public OpenMascotAI.Characters.CharacterHost CharacterHost { get; private set; }
        /// <summary>현재 캐릭터 루트(교체 시 바뀐다). 소비자는 매 호출 읽거나 CharacterHost.CharacterChanged를 구독.</summary>
        public GameObject Live2DGameObject => CharacterHost != null && CharacterHost.Current != null ? CharacterHost.Current.Root : null;

        // 구 cubismLookTarget은 5차 T10에서 제거 — 소비자 0건. 시선 추적 컴포넌트
        // 자체는 씬에 살아 있고 자기 Update로 동작한다(참조 보유자가 없었을 뿐).

        /// <summary>감정 표정·모션·감정 카드 재생 컨트롤러(씬 배선).</summary>
        [Tooltip("Live2D 감정 및 모션 제어 컨트롤러")]
        [SerializeField] private EmotialController emotialController;
        /// <summary>감정/모션 컨트롤러.</summary>
        public EmotialController EmotialController => emotialController;

        // 구 live2DButtonPosition 필드는 5차 T9에서 제거 — 스텁이라 씬 값도 None이었고
        // 바운드 계산은 CharacterBoundsUtil이, 히트/드래그는 CharacterHitService·
        // CharacterDragController가 승계했다.

        // 구 Live2DOriginalScale은 캐릭터 교체 시스템에서 제거 — 기준 배율의 원본은
        // 로더가 정규화하며 계산한 LoadedCharacter.BaseScale이다(스펙 §2).

        #endregion

        #region UI & Input Components (UI 및 입력 관련 컴포넌트)

        [Header("UI & Input Controllers")]
        /// <summary>채팅 입력창·설정 입력 필드 핸들러(씬 배선).</summary>
        [Tooltip("사용자 입력을 처리하는 핸들러")]
        [SerializeField] InputHandler inputHandler;
        /// <summary>입력 필드 핸들러.</summary>
        public InputHandler InputHandler => inputHandler;

        /// <summary>페이드 래퍼(씬 배선) — IconVisibilityController가 입력창 페이드에 쓴다.</summary>
        [Tooltip("UI 페이드 효과를 쉽게 사용하기 위한 래퍼 클래스")]
        [SerializeField] private FadeControllerUser fadeControllerUser;
        /// <summary>페이드 래퍼.</summary>
        public FadeControllerUser FadeControllerUser => fadeControllerUser;

        /// <summary>페이드 코루틴 본체(씬 배선).</summary>
        [Tooltip("UI 페이드 효과를 제어하는 핵심 컨트롤러")]
        [SerializeField] private FadeController fadeController;
        /// <summary>페이드 컨트롤러.</summary>
        public FadeController FadeController => fadeController;

        /// <summary>슬라이더 값 라벨·캐릭터 크기 슬라이더 매니저(씬 배선).</summary>
        [Tooltip("사이드바 UI 관리자")]
        [SerializeField] private SideBarManager sideBarManager;
        /// <summary>사이드바(슬라이더) 매니저.</summary>
        public SideBarManager SideBarManager => sideBarManager;

        /// <summary>패널/탭/말풍선 매니저(씬 배선) — 부트스트랩은 여기의 CanvasRect·Panels로 창을 찾는다.</summary>
        [Tooltip("패널 UI 관리자")]
        [SerializeField] PanelManager panelManager;
        /// <summary>패널 매니저.</summary>
        public PanelManager PanelManager => panelManager;

        /// <summary>TMP_Text 참조 보관소(씬 배선).</summary>
        [Tooltip("텍스트 UI 관리자")]
        [SerializeField] TextManager textManager;
        /// <summary>텍스트 참조 보관소.</summary>
        public TextManager TextManager => textManager;

        /// <summary>토글·메인 버튼(마이크/리얼톡/생각 모드) 매니저(씬 배선).</summary>
        [Tooltip("토글 UI 관리자")]
        [SerializeField] ToggleManager toggleManager;
        /// <summary>토글 매니저.</summary>
        public ToggleManager ToggleManager => toggleManager;

        /// <summary>드롭다운 참조·옵션 매니저(씬 배선).</summary>
        [Tooltip("드롭다운 UI 관리자")]
        [SerializeField] private DropdownManager dropdownManager;
        /// <summary>드롭다운 매니저.</summary>
        public DropdownManager DropdownManager => dropdownManager;

        /// <summary>설정창 열기/닫기·탭 전환·Draft 확인/취소 컨트롤러(씬 배선).</summary>
        [Tooltip("전반적인 설정 UI 컨트롤러")]
        [SerializeField] private SettingController settingController;
        /// <summary>설정창 컨트롤러.</summary>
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
        /// <summary>투명 창·클릭스루·표시 모니터 이동을 담당하는 Win32 창 래퍼(씬 배선). 에디터에선 null일 수 있다.</summary>
        [Tooltip("윈도우 투명화 및 창 관리")]
        [SerializeField] TransparentApp transparentApp;
        /// <summary>투명 창 래퍼.</summary>
        public TransparentApp TransparentApp => transparentApp;

        /// <summary>서버 웹소켓 클라이언트(씬 배선) — 채팅 전송·op 수신.</summary>
        [Tooltip("서버 통신 클라이언트")]
        [SerializeField] private ServerClient serverClient;
        /// <summary>서버 클라이언트.</summary>
        public ServerClient ServerClient => serverClient;

        /// <summary>서버 로그 조회/삭제 RPC 프록시(씬 배선). 구 이름 mySQLManager는 FormerlySerializedAs로 호환.</summary>
        [Tooltip("서버 로그 RPC 프록시")]
        [SerializeField, FormerlySerializedAs("mySQLManager")] private LogRpcClient logRpcClient;
        /// <summary>로그 RPC 프록시.</summary>
        public LogRpcClient LogRpcClient => logRpcClient;

        /// <summary>서버 응답을 표정·말풍선·TTS 재생으로 푸는 행동 매니저(씬 배선).</summary>
        [Tooltip("캐릭터 행동 및 상태 메시지 관리자")]
        [SerializeField] private ActionManager actionManager;
        /// <summary>행동 매니저.</summary>
        public ActionManager ActionManager => actionManager;

        /// <summary>설정 로드/캐릭터 위치 저장·복원 컨트롤러(씬 배선) — Start의 LoadSettings/LoadLive2DLocation 진입점.</summary>
        [Tooltip("설정 저장 및 로드 컨트롤러")]
        [SerializeField] private SaveController saveController;
        /// <summary>설정 저장/로드 컨트롤러.</summary>
        public SaveController SaveController => saveController;

        /// <summary>TTS 재생용 AudioSource(씬 배선) — 캐릭터 로더의 립싱크 입력(LoaderContext.AudioInput)으로도 넘긴다.</summary>
        [Tooltip("오디오 소스 컴포넌트")]
        [SerializeField] private AudioSource audioSource;
        /// <summary>TTS 재생 AudioSource.</summary>
        public AudioSource AudioSource => audioSource;

        /// <summary>로그창(채팅 뷰) 컨트롤러(씬 배선).</summary>
        [Tooltip("로그 기록 및 관리 컨트롤러")]
        [SerializeField] private LogController logController;
        /// <summary>로그창 컨트롤러.</summary>
        public LogController LogController => logController;

        // 구 powerController는 5차 T10에서 제거 — 소비자 0건(공개 프로퍼티조차 없었다).
        // 컴포넌트는 Windows/PowerController GO에 살아 있고 씬 UnityEvent가 직접
        // 참조하므로 전원 버튼 동작은 이 필드와 무관하다.

        /// <summary>종료 절차(QuitGame)(씬 배선) — 트레이 종료/재시작·자비스 mascot quit이 공유한다.</summary>
        [Tooltip("프로그램 종료 관리자")]
        [SerializeField] private ProgramShutdown programShutdown;
        /// <summary>종료 관리자.</summary>
        public ProgramShutdown ProgramShutdown => programShutdown;

        /// <summary>설정 초기화 + IntroScene 재시작(씬 배선) — 초기화 탭이 부른다.</summary>
        [Tooltip("프로그램 재부팅 관리자")]
        [SerializeField] private ProgramRebooter programRebooter;
        /// <summary>재부팅 관리자.</summary>
        public ProgramRebooter ProgramRebooter => programRebooter;

        // 구 systemInformation(GPU 매칭)은 서버 ASR 전환으로 제거 — 클라 GPU는 음성인식과 무관.

        // 구 instructionController는 5차 T10에서 제거 — 소비자 0건. 부트스트랩이
        // FindFirstObjectByType<InstructionController>()로 직접 획득한다
        // (UiRuntimeBootstrap: 가이드 뷰어·About 배선).

        /// <summary>잠금 화면·비밀번호 컨트롤러(씬 배선) — Start 끝에 LockManagement로 부팅 잠금을 판정한다.</summary>
        [Tooltip("잠금 화면 및 보안 관리자")]
        [SerializeField] LockController lockController;
        /// <summary>잠금 컨트롤러.</summary>
        public LockController LockController => lockController;

        /// <summary>Windows 알림 감시 워처(씬 배선).</summary>
        [Tooltip("알림 감시 (내부 워처)")] [SerializeField] private NotificationManager notificationManager;
        /// <summary>알림 감시 매니저.</summary>
        public NotificationManager NotificationManager => notificationManager;

        #endregion

        #region AI & Voice Components (AI 및 음성 관련 컴포넌트)

        [Header("AI & Voice Recognition")]
        /// <summary>VAD 모델 다운로더(씬 배선) — 다운로드 중 PanelManager.DataDownLoadLock이 UI를 잠근다.</summary>
        [Tooltip("오디오 모델 다운로더")]
        [SerializeField] private AudioModelDownloader audioModelDownloader;
        /// <summary>오디오 모델 다운로더.</summary>
        public AudioModelDownloader AudioModelDownloader => audioModelDownloader;

        /// <summary>마이크 녹음·VAD(씬 배선) — Start에서 CheckVadModel·ApplySavedDevice를 부른다.</summary>
        [Tooltip("마이크 녹음 및 VAD 처리")]
        [SerializeField] private MicrophoneRecord microphoneRecord;
        /// <summary>마이크 녹음/VAD.</summary>
        public MicrophoneRecord MicrophoneRecord => microphoneRecord;

        /// <summary>음성 인식 스트리밍(씬 배선) — 채팅 전송 시 SuppressListening/ResumeListening으로 듣기를 잠시 멈춘다.</summary>
        [Tooltip("실시간 스트리밍 마이크 샘플 처리")]
        [SerializeField] private StreamingSampleMic streamingSampleMic;
        /// <summary>스트리밍 마이크.</summary>
        public StreamingSampleMic StreamingSampleMic => streamingSampleMic;
        
        
        #endregion

        #region Capture Components (캡처 관련 컴포넌트)

        [Header("Screen Capture")]
        /// <summary>영역 캡처 오버레이(씬 배선) — 클릭스루가 overlayRoot를 인터랙티브 영역으로 등록한다.</summary>
        [Tooltip("화면 캡처 오버레이 및 영역 선택")]
        [SerializeField] SnippingOverlay snippingOverlay;
        /// <summary>캡처 오버레이.</summary>
        public SnippingOverlay SnippingOverlay => snippingOverlay;

        /// <summary>캡처 갤러리(씬 배선).</summary>
        [Tooltip("캡처된 이미지 갤러리 관리자")]
        [SerializeField] CaptureGalleryManager captureGalleryManager;
        /// <summary>캡처 갤러리 매니저.</summary>
        public CaptureGalleryManager CaptureGalleryManager => captureGalleryManager;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>
        /// 부팅 1단계(다른 매니저의 Awake보다 먼저): 설정 로드·UI 언어·구 잠금 키 흡수 → 싱글톤 확정 →
        /// CharacterHost 생성 + 동기 캐릭터 로드. 중복 인스턴스는 자기 GO를 파괴하고 끝낸다.
        /// </summary>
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

        /// <summary>
        /// 부팅 2단계: RuntimeState.IsStartMode를 켠 채 저장 설정·마이크·캐릭터 위치를 복원하고
        /// UiRuntimeBootstrap.Install로 런타임 배선을 끝낸 뒤 잠금 판정을 한다. 이 안에서 도는 위젯
        /// 콜백은 IsStartMode로 "부팅 중 적용"임을 구분한다.
        /// </summary>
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
        /// <summary>앱 종료 표식을 세운다 — 뒤따르는 OnDestroy가 씬 전환과 종료를 구분하는 근거.</summary>
        private void OnApplicationQuit() => s_quitting = true;

        /// <summary>씬 전환(재시작/초기화) 때만 미사용 에셋을 1회 회수한다. 중복 인스턴스·앱 종료 중에는 아무것도 하지 않는다.</summary>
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
