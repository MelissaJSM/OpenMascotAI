// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingController.cs — SettingController 본체(partial 원 파일: 직렬화 필드·수명·창 열기/확인/취소)
// 설정창 열기(OnSettings, Draft 시작)·확인(OnSettingsApply, CommitDraft + 부수효과)·취소(OnSettingsCancel, CancelDraft + 복원)·
// 닫기 애니메이션(CloseSettingPanel). 탭 전환은 .Tabs.cs, 음성·리얼톡은 .Voice.cs, 서버 탭은 .ServerTab.cs,
// 닫기 전 미저장 확인·하단 줄(C3)은 .Close.cs.
// 진입점: 씬 버튼 onClick(확인/취소)·트레이·WindowChrome ✕·LockController.
// EN: Main part of SettingController (serialized fields, lifecycle, open/apply/cancel of the settings window with the
//     Draft → Current commit model). Tab switching, voice gating and the server tab live in the sibling partial files.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Windows;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Process;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Watchers;
namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정(Settings) UI의 전반적인 동작을 제어하는 컨트롤러입니다.
    /// 패널 전환, 설정 값 적용/취소, 서버 연결 설정, RealTalk 모드 전환 등을 관리합니다.
    /// 탭 전환은 .Tabs.cs, 음성·리얼톡은 .Voice.cs, 서버 탭은 .ServerTab.cs로 분할(partial).
    /// </summary>
    public partial class SettingController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("UI Components")]
        // 구 guiCanvas(+GuiCanvas)는 5차 T10에서 제거 — 소비자 0건.
        // 캔버스가 필요한 곳은 PanelManager.CanvasRect를 쓴다.

        /// <summary>그래픽 탭 미리보기 대상 PostProcessLayer — GraphicsPanelController 생성에만 쓴다.</summary>
        [Tooltip("포스트 프로세싱 레이어")]
        [SerializeField] private PostProcessLayer postProcessLayer;   // GraphicsPanelController 생성에만 사용(외부 공개 불필요)

        /// <summary>서버 GPU 카드 행 프리팹(Vram.prefab) — SaveController.OnMonitoringGuiServer가 풀링해 복제한다.</summary>
        [Tooltip("VRAM 상태 표시 UI 프리팹")]
        [SerializeField] private GameObject vramStatus;
        /// <summary>GPU 행 프리팹(읽기 전용).</summary>
        public GameObject VramStatus => vramStatus;

        /// <summary>GPU 행이 쌓이는 부모(서버 카드 안 GpuList).</summary>
        [Tooltip("GPU 정보 UI가 생성될 부모 Transform")]
        [SerializeField] private Transform gpuInfoParent;
        /// <summary>GPU 행 부모(읽기 전용).</summary>
        public Transform GpuInfoParent => gpuInfoParent;

        /// <summary>GPU 카드 안내 줄 — 자동 선택 역할 표시 또는 "서버 연결 후 표시됩니다".</summary>
        [Tooltip("서버 그래픽카드 카드의 안내 줄(자동 선택 역할 / 서버 연결 대기) — ServerGpuCardBaker가 배선")]
        [SerializeField] private TMPro.TMP_Text gpuAutoNote;
        /// <summary>GPU 카드 안내 줄(읽기 전용).</summary>
        public TMPro.TMP_Text GpuAutoNote => gpuAutoNote;

        // RAG 관련 UI 오브젝트 삭제됨
        
        [Header("Buttons")]
        /// <summary>확인 버튼(씬 onClick=OnSettingsApply) — 저장할 것이 없는 탭과 인라인 확인 카드가 펼쳐진 동안은 숨는다(SettingsSaveStatusView, 캐릭터 앱 C5).</summary>
        [Tooltip("설정 적용(확인) 버튼")]
        [SerializeField] private Button rightButton;
        /// <summary>확인 버튼(읽기 전용).</summary>
        public Button RightButton => rightButton;

        /// <summary>취소 버튼(씬 onClick=OnSettingsCancel).</summary>
        [Tooltip("설정 취소 버튼")]
        [SerializeField] private Button cancelButton;
        /// <summary>취소 버튼(읽기 전용).</summary>
        public Button CancelButton => cancelButton;

        /// <summary>프로그램 종료 버튼.</summary>
        [Tooltip("시스템 종료 버튼")]
        [SerializeField] private Button shutdownButton;
        /// <summary>종료 버튼(읽기 전용).</summary>
        public Button ShutDownButton => shutdownButton;

        /// <summary>추론(생각) 버튼 — 외부에서 교체할 수 있게 setter를 연다.</summary>
        [Tooltip("추론 버튼")]
        [SerializeField] private Button instructionButton;
        /// <summary>추론 버튼(읽기/쓰기).</summary>
        public Button InstructionButton
        {
            get => instructionButton;
            set => instructionButton = value;
        }

        /// <summary>잠금 버튼.</summary>
        [Tooltip("잠금 버튼")]
        [SerializeField] private Button lockButton;
        /// <summary>잠금 버튼(읽기 전용).</summary>
        public Button  LockButton => lockButton;

        /// <summary>구 OptionPanel 액션 아이콘 리스트 — 트레이로 퇴역해 슬롯이 비어 있을 수 있다(MainUiButton으로 안전 접근).</summary>
        [Tooltip("메인 UI 버튼 리스트")]
        [SerializeField] private List<Button> mainUiButtons;
        /// <summary>메인 UI 버튼 리스트(읽기 전용, 슬롯이 null일 수 있다).</summary>
        public List<Button> MainUiButtons => mainUiButtons;

        /// <summary>
        /// 메인 UI 버튼 안전 접근 (5차 공사). 액션 아이콘 5개(OptionPanel)가 트레이 메뉴로
        /// 퇴역해 씬에서 삭제되면 이 리스트의 슬롯이 전부 빈다 — 인덱스 범위와 null을 함께
        /// 검사해 참조가 비어도 정상 동작하게 한다(기능은 트레이가 대체).
        /// </summary>
        public Button MainUiButton(UISettingEnums.MainUiButtonEnum which)
        {
            int index = (int)which;
            if (mainUiButtons == null || index < 0 || index >= mainUiButtons.Count) return null;
            return mainUiButtons[index];
        }

        /// <summary>메인 UI 버튼 interactable 안전 설정 — 참조가 비면 조용히 무시.
        /// 외부 소비자(ServerClient 등)도 이 경로를 쓴다.</summary>
        public void SetMainUiInteractable(UISettingEnums.MainUiButtonEnum which, bool value)
        {
            var button = MainUiButton(which);
            if (button != null) button.interactable = value;
        }

        /// <summary>탭 버튼 리스트 — NavRail 생성 버튼으로 ReplaceTabButtons가 교체한다. 잠금·다운로드 잠금·TabInteractable이 이 리스트를 본다.</summary>
        [Tooltip("설정 탭 버튼 리스트")]
        [SerializeField] private List<Button> tabButtons;
        /// <summary>탭 버튼 리스트(읽기 전용).</summary>
        public List<Button> TabButtons => tabButtons;

        /// <summary>
        /// 3차 공사(W2): NavRail이 코드 생성한 새 카테고리 버튼으로 탭 버튼 리스트를 교체.
        /// 소비자(LockOfPanel/DataDownLoadLock/TabInteractable)는 전부 이 리스트를 통해
        /// 접근하므로 교체만으로 새 버튼이 잠금·다운로드 잠금 정책에 편입된다.
        /// </summary>
        public void ReplaceTabButtons(List<Button> buttons)
        {
            tabButtons = buttons;
        }

        /// <summary>설정창을 열 때 CheckDimmer가 꺼 주는 오브젝트들.</summary>
        [Tooltip("Dimmer 처리할 UI 오브젝트 리스트")]
        [SerializeField] private List<GameObject> dimmables;

        [Header("State")]
        /// <summary>설정창 열림 플래그 — activeSelf가 아니라 이 값이 기준(닫기 애니메이션 중에도 false).</summary>
        [Tooltip("설정창 열림 상태")]
        [SerializeField] private bool settingsOpen;
        /// <summary>설정창이 열려 있는지(읽기 전용).</summary>
        public bool SettingsOpen => settingsOpen;

        /// <summary>설정창 수명 알림 — 설정창 안에서 편집되지만 Draft를 거치지 않는 값이
        /// 확인/취소를 따라가도록 구독자가 스스로 되돌릴 수 있게 한다(3D 뷰 회전·조명).
        /// 취소 이벤트는 크롬 ✕ 닫기 경로도 포함한다.</summary>
        public event System.Action SettingsOpened, SettingsCommitted, SettingsReverted;

        /// <summary>설정창이 **닫히기 직전** 알림 — 세 닫기 경로가 모두 지나는 CloseSettingPanel 첫 줄에서 발화한다.
        /// 설정창 안에서 마이크를 잡고 있던 쪽(화자 등록·보정 녹음)이 <see cref="ResumeVoiceIfNoWindowLeft"/>로
        /// 메인 마이크가 재개되기 **전에** 장치를 놓게 하려는 것이다 — 페이드가 끝난 뒤(페이지 OnDisable)에
        /// 취소하면 Microphone.End가 방금 재개된 메인 마이크 클립을 끊는다.</summary>
        public event System.Action SettingsClosing;

        [Header("RealTalk UI")]
        /// <summary>구 리얼톡 버튼 — 베이크 후 참조가 비어 있을 수 있다(OnClickRealTalk가 null 허용).</summary>
        [Tooltip("RealTalk 모드 버튼")]
        [SerializeField] private Button realTalkButton;
        
        /// <summary>구 리얼톡 버튼 이미지 — 현재 코드에서는 쓰지 않는다(직렬화 참조 보존).</summary>
        [SerializeField] private Image realTalkImage;
        
        // RAG 관련 필드 삭제됨

        /// <summary>리얼톡 OFF/ON 스프라이트(인덱스 0/1) — 기본 상태.</summary>
        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Normal)")]
        [SerializeField] private List<Sprite> realTalkImageList;
        /// <summary>리얼톡 OFF/ON 스프라이트(인덱스 0/1) — 마우스 오버.</summary>
        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Highlighted)")]
        [SerializeField] private List<Sprite> realTalkImageFocusList;
        /// <summary>리얼톡 OFF/ON 스프라이트(인덱스 0/1) — 눌림.</summary>
        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Pressed)")]
        [SerializeField] private List<Sprite> realTalkImageClickList;

        // RAG 관련 스프라이트 리스트 삭제됨
        
        [Header("Other UI")]
        /// <summary>말풍선 폰트 크기 조절 행 — 말풍선 드롭다운이 '없음'이면 숨긴다(SettingsBindingInstaller).</summary>
        [Tooltip("폰트 크기 조절 UI 오브젝트")]
        [SerializeField] private GameObject fontSizeObject;
        /// <summary>폰트 크기 조절 행(읽기 전용).</summary>
        public GameObject FontSizeObject => fontSizeObject;

        #endregion

        #region Public Properties & Enums (공개 속성 및 열거형)

        /// <summary>
        /// 옛 서버 탭 확인 잠금 표시 — OnTab*가 갱신하고 OkButton(!cycleStatus)로 반영한다. 서버 연결 탭도 [확인]으로 저장하게 되어(캐릭터 앱 C5 — [서버 설정 적용]
        /// 숨김) 늘 false다. 씬에 직렬화된 공개 칸이라 이름은 그대로 둔다.
        /// </summary>
        public bool cycleStatus;

        /// <summary>
        /// 3차 공사(W2): 탭 확정 통지(TabsEnum 인덱스) — NavRail 선택 마커가 구독.
        /// 발화점은 TabInteractable(모든 OnTab* 5종 + OnSettings 초기화의 공통 경유점)이라
        /// 프로그램적 탭 전환에도 마커가 따라온다.
        /// </summary>
        public Action<int> TabSelected;

        // RAGEnum 및 SetRAG 삭제됨

        #endregion

        #region Private Fields (비공개 필드)

        // 창을 열 때 녹음 중이었는지(재개 기억)는 WindowVoiceGate가 들고 있다(_voiceGate, SettingController.Voice — K2 검토 후속)
        // 서버 상태 InvokeRepeating이 걸려 있는지(중복 예약 방지)
        private bool _monitoringScheduled;

        // 매니저 참조
        private PanelManager _panelManager;
        private LogController _logController;
        private SaveController _saveController;
        private SideBarManager _sideBarManager;
        private ToggleManager _toggleManager;
        private DropdownManager _dropdownManager;
        private MicrophoneRecord _microphoneRecord;
        private StreamingSampleMic _streamingSampleMic;
        private ServerClient _serverClient;
        private AudioModelDownloader _audioModelDownloader;
        private InputHandler _inputHandler;
        // 설정 재구축(Stage 3): 소비자가 없던 _textManager 참조 제거(미사용 필드 경고 정리).
        private ActionManager _actionManager;
        private EmotialController _emotialController;
        // 설정 재구축(Stage 3): 바인딩 설치기 접근용 — 커밋 후처리에서 LoadAll을 부른다.
        private GameManager _gameManager;
        // RAG 관련 필드 삭제됨
        // private KeywordModelDownloader _keywordModelDownloader;

        // 설정 재구축(Stage 2): 그래픽 탭 오케스트레이션 — OnGraphic switch 대체
        private GraphicsPanelController _graphicsPanel;
        /// <summary>그래픽 탭 컨트롤러(지연 생성) — 위젯 매니저 리스트·메인 카메라·PostProcessLayer를 묶고 값 라벨 갱신 훅을 SideBarManager에 잇는다.</summary>
        public GraphicsPanelController GraphicsPanel
        {
            get
            {
                if (_graphicsPanel == null)
                {
                    _graphicsPanel = new GraphicsPanelController(
                        _dropdownManager.Dropdowns, _toggleManager.Toggles,
                        _sideBarManager.Scrollbars, _dropdownManager.AntiPanels,
                        Camera.main, postProcessLayer);
                    // 값 표시 텍스트 갱신 책임을 패널 컨트롤러로 이관 (Stage 3) —
                    // 프리셋 변경/로드 경로마다 호출부가 5줄씩 복사하던 코드를 없앤다.
                    _graphicsPanel.ValueLabelsChanged = _sideBarManager.RefreshGraphicsValueLabels;
                }
                return _graphicsPanel;
            }
        }

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 협력 매니저 참조를 모아 둔다(GameManager.Instance가 먼저 준비돼 있어야 한다).</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _panelManager = GameManager.Instance.PanelManager;
            _logController = GameManager.Instance.LogController;
            _saveController = GameManager.Instance.SaveController;
            _sideBarManager = GameManager.Instance.SideBarManager;
            _toggleManager = GameManager.Instance.ToggleManager;
            _dropdownManager = GameManager.Instance.DropdownManager;
            _microphoneRecord = GameManager.Instance.MicrophoneRecord;
            _streamingSampleMic = GameManager.Instance.StreamingSampleMic;
            _serverClient = GameManager.Instance.ServerClient;
            _audioModelDownloader = GameManager.Instance.AudioModelDownloader;
            _inputHandler = GameManager.Instance.InputHandler;
            _actionManager = GameManager.Instance.ActionManager;
            _emotialController = GameManager.Instance.EmotialController;
            _gameManager = GameManager.Instance;
        }

        /// <summary>부팅 시 다운로드 중 UI 잠금 초기 판정 1회.</summary>
        private void Start()
        {
            // 다운로드 중 UI 잠금 — 구 Update의 매 프레임 폴링(DataDownLoadLock은 내부에서 상태 불변이면 return)을
            // 다운로드 busy 전이 이벤트 1회 + 부팅 시 초기 판정 1회로 대체. 판정·적용 로직(PanelManager)은 불변.
            if (_audioModelDownloader == null)
                Debug.LogWarning("[SettingController] AudioModelDownloader 없음 — 다운로드 중 UI 잠금(DataDownLoadLock) 전이 이벤트를 받지 못한다");
            _panelManager?.DataDownLoadLock(true);
        }

        // 구독은 OnEnable/OnDisable 대칭 — 호스트가 비활성→재활성되어도 전이 이벤트가 끊기지 않게(-= 후 += 로 멱등).
        /// <summary>다운로드 busy 전이 구독(멱등).</summary>
        private void OnEnable()
        {
            if (_audioModelDownloader == null) return;
            _audioModelDownloader.DownloadBusyChanged -= OnDownloadBusyChanged;
            _audioModelDownloader.DownloadBusyChanged += OnDownloadBusyChanged;
        }

        /// <summary>다운로드 busy 전이 → PanelManager가 잠금 상태를 재판정한다.</summary>
        private void OnDownloadBusyChanged(bool busy) => _panelManager?.DataDownLoadLock(true);

        // 종료 시퀀스(OnDisable → OnDestroy)에서 PanelManager가 먼저 파괴된 뒤 busy 전이가 오면 MissingReference — OnDisable에서도 끊는다(중복 해제는 무해).
        /// <summary>busy 전이 구독 해제.</summary>
        private void OnDisable()
        {
            if (_audioModelDownloader != null) _audioModelDownloader.DownloadBusyChanged -= OnDownloadBusyChanged;
        }

        /// <summary>구독 해제 + 서버 폴링 정지.</summary>
        private void OnDestroy()
        {
            if (_audioModelDownloader != null) _audioModelDownloader.DownloadBusyChanged -= OnDownloadBusyChanged;
            OnStopServerStatus();
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)
        }

        #endregion

        #region Settings Panel Control (설정창 제어)

        // settings.json을 못 읽고 기본값으로 뜬 세션(폴백)의 안내를 이미 띄웠는가 — 설정창을 처음 열 때 한 번만(K2 검토 후속)
        static bool s_fallbackNoticeShown;

        /// <summary>
        /// 설정창을 열거나 닫습니다(토글 — 에디터 F9가 쓴다). 닫을 때는 ✕와 같은 관문(ConfirmCloseAllowed — 미저장 변경이 있으면 확인 카드)을
        /// 지나 취소 경로(OnSettingsCancel)로 닫는다 — 예전 이 분기는 3D 뷰를 되돌리지 않는(SettingsReverted 누락) 별도 닫기였다(C3).
        /// 트레이·캐릭터 메뉴의 '설정'은 토글이 아니라 OpenOrFocus(열려 있으면 앞으로 가져오기만)를 쓴다.
        /// </summary>
        public void OnSettings()
        {
            if (settingsOpen)
            {
                if (ConfirmCloseAllowed(false)) OnSettingsCancel();
                return;
            }
            settingsOpen = true;

            // 로그 창은 그대로 둔다 — 설정과 로그는 각자 독립된 창이라 동시에 열린다.
            PauseVoiceForWindow();

            // 설정창 열기 및 초기화
            _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].SetActive(true);
            GameManager.Instance?.ClickThrough?.RequestReevaluate(); // 마우스가 멈춰 있어도 다음 프레임에 창 영역을 인터랙티브로
            // 미리보기가 Draft를 편집 — 취소 시 Current 무손상 (Task 9 리뷰 C1)
            OpenMascotAI.Settings.SettingsService.BeginDraft();
            SettingsOpened?.Invoke();
            // LoadSettings가 바인딩 LoadAll(위젯 전체 동기화) + 바인딩 밖 적용을 수행한다
            // (설정 재구축 Stage 3 — 구 OnLive2DGUI/OnVoice/OnServer/OnEtc 대체).
            _saveController.LoadSettings();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Live2D);
            
            // mainUiButtons[(int)UISettingEnums.MainUiButtonEnum.LogsButton].interactable = false;
            RightButton.interactable = true;
            TabInteractable((int)UISettingEnums.TabsEnum.Live2D);
            // 캐릭터 블록은 Draft 대상이 아니라 즉시 반영이라 LoadSettings가 손대지 않는다 —
            // 창을 열 때 폴더 실측(목록·현재 선택·품질)을 다시 읽는다.
            GameManager.Instance?.CharacterCard?.Refresh();

            // 모션만 멈춘다(설정창 캐릭터 미리보기). 응답은 끊지 않는다 — 로그창과 같은 동작이며,
            // 카드는 창이 열린 동안 게이트가 가리고 닫으면 돌아온다(스펙 2026-09-16 표시 소유권 §2.4).
            _actionManager.StopIdleMotion();
            _emotialController.StopMotion();

            CheckDimmer();
            // 폴백 세션이면 처음 열 때 한 번, 평소 진입 안내 대신 "기본 설정으로 시작했고 저장하면 원본은 .bak으로 남는다"를 알린다 —
            // 전에는 로그로만 남아 사용자는 설정이 왜 비었는지 몰랐다(K2 검토 후속). 말하는 중이라 생략되면 다음에 열 때 다시 본다.
            if (OpenMascotAI.Settings.SettingsService.LoadedFromFallback && !s_fallbackNoticeShown
                && _actionManager.AnnounceText(OpenMascotAI.Localization.Loc.T(OpenMascotAI.Settings.SettingsService.FallbackSessionNotice), 6f))
                s_fallbackNoticeShown = true;
            else
                _actionManager.AnnounceCharacterAction(0); // 설정 진입 모션

            // 하단 줄(확인 강조·저장하지 않은 변경·저장할 것이 없는 탭의 버튼 숨김)과 닫기 확인 카드·펼쳐 둔 인라인 확인 카드 초기화 — 지난번에 떠 있던 카드가
            // 남지 않게(C3, C5·C6 검토 후속 I2·M4)
            if (_saveStatus != null) _saveStatus.OnOpened();
        }

        /// <summary>
        /// [확인] — 설정을 저장하고 창을 닫는다. 고친 화면 언어가 지금과 다르면 저장 뒤 앱이 다시 시작되므로 먼저 묻는다(언어 바꾸기 카드 — [저장하고 다시 시작]이
        /// ConfirmLanguageRestart로 이어 저장하고, [취소]는 창에 그대로 남는다 — 스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C5). 닫기 확인 카드의
        /// [저장하고 닫기](SaveAndClose)도 이 길이라 같은 질문을 지난다. 카드 껍데기가 없는 씬이면 묻지 않고 저장한다(예전 동작).
        /// </summary>
        public void OnSettingsApply()
        {
            if (settingsOpen && _saveStatus != null
                && OpenMascotAI.Layout.SettingsFooterModel.NeedsLanguageRestartConfirm(
                    OpenMascotAI.Settings.SettingsService.Current?.misc.uiLanguage, OpenMascotAI.Settings.SettingsService.Draft?.misc.uiLanguage)
                && _saveStatus.ShowLanguageRestart())
                return;
            CommitAndClose();
        }

        /// <summary>
        /// 설정을 저장하고 창을 닫는다([확인]·언어 바꾸기 카드의 [저장하고 다시 시작]) — Draft를 Current로 올려 저장하고 부수효과(서버 칸이 바뀌었으면 다시 연결,
        /// 언어가 바뀌었으면 다시 시작 등)를 돈다.
        /// </summary>
        void CommitAndClose()
        {
            // 설정 재구축(Stage 3): 위젯 값은 바인딩이 이미 Draft에 써 두었다 —
            // 확인은 "Draft를 Current로 승격 + 저장 + 미러 동기화 + 부수효과"뿐이다.
            var cur = OpenMascotAI.Settings.SettingsService.Current;
            var draft = OpenMascotAI.Settings.SettingsService.Draft;

            // 재접속 판정을 위해 승격 '전'의 서버 접속 정보를 기억해 둔다.
            string prevIp = cur != null ? cur.server.ip : null;
            string prevPort = cur != null ? cur.server.port : null;
            string prevToken = cur != null ? cur.server.accessToken : null;
            string prevMonitor = cur != null ? cur.desktop.targetMonitor : null;
            string prevLanguage = cur != null ? cur.misc.uiLanguage : null;

            // 설정창 밖(바인딩 미경유)에서 Current에 직접 기록되는 필드(트레이 도킹·서버 캐릭터명·잠금·
            // 창 목록·캐릭터 위치/스케일)는 Draft에 이월 후 커밋 — 목록은 SettingsService.CarryOverExternalFields
            // 한 곳(+회귀 테스트)에서 관리한다 (Task 11 리뷰 I1, Task 13, Task 14, 최종 리뷰 I3).
            OpenMascotAI.Settings.SettingsService.CarryOverExternalFields(cur, draft);

            // 저장부터 한다 — 파일에 쓰지 못하면(다른 프로그램이 잡고 있음·쓰기 금지·디스크 가득) 창을 닫지 않고 알린다(점검 2026-11-17 K-10 — 전에는
            // 창을 먼저 닫고 저장 결과를 버려, 못 썼는데도 "설정을 저장했어요"가 나갔다). 실패하면 Current·Draft가 그대로라 고친 값이 창에 남는다 — 다시 [확인]하거나 [취소].
            if (draft != null)
            {
                if (!OpenMascotAI.Settings.SettingsService.TryCommitDraft())
                {
                    if (_saveStatus != null) _saveStatus.ShowSaveFailed();
                    _actionManager.ErrorText(OpenMascotAI.Layout.SettingsFooterModel.SaveFailedNotice, 6f);
                    return;
                }
            }
            else _saveController.SaveSettings();   // Draft 부재(비정상 진입) 백스톱
            settingsOpen = false;
            CloseSettingPanel();
            RunCommitSideEffects(prevIp, prevPort, prevToken, prevMonitor);

            // UI 언어가 바뀌었으면 소프트 리부트 — 텍스트는 씬 로드 때 한 번만 채운다(스펙 2026-09-15 ui-i18n §4-4).
            // 판정을 마이크 재개보다 먼저 끝내 둔다 — 리부트 직전에 마이크를 되살렸다가 한 프레임 뒤
            // 씬 재로드로 바로 파기되는 일을 막기 위해서다(리뷰 반영, 2026-09-15).
            // 다시 시작 판정은 [확인] 앞의 질문(OnSettingsApply)과 같은 규칙 하나 — SettingsFooterModel.NeedsLanguageRestartConfirm(C5·C6 검토 후속 M3): 저장 전 언어와
            // 저장된 언어가 둘 다 있고 다를 때만. 저장된 언어가 비면(null) 다시 시작하지 않는다(전에는 다시 시작했다 — 묻지 않은 다시 시작이 남지 않게 질문과 맞췄다).
            var committedLanguage = OpenMascotAI.Settings.SettingsService.Current?.misc.uiLanguage;
            bool languageChanged = OpenMascotAI.Layout.SettingsFooterModel.NeedsLanguageRestartConfirm(prevLanguage, committedLanguage);
            if (languageChanged)
            {
                var rebooter = GameManager.Instance != null ? GameManager.Instance.ProgramRebooter : null;
                if (rebooter != null)
                {
                    // 설정은 이미 커밋·저장 완료 — 리부트 전 최소한만 수행하고 마이크 재개·말풍선
                    // 처리·완료 모션은 건너뛴다(어차피 곧 파기될 세션이라 새로 띄우지 않는다).
                    OnStopServerStatus();
                    SettingsCommitted?.Invoke(); // 구독자(자비스 파일 색인 등)가 리부트 전 커밋된 설정을 반영
                    rebooter.OnReboot();
                    return;
                }
                Debug.LogWarning("[Setting] ProgramRebooter 없음 — UI 언어는 다음 실행부터 적용");
            }

            OnStopServerStatus();
            // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작
            SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.LogsButton, true);
            ResumeVoiceIfNoWindowLeft();
            // 발화 중이면 말풍선을 보존한다. 아니면 안내 문구만 닫는다 — isTalk=false: 마이크는
            // ResumeVoiceIfNoWindowLeft가 소유하므로 여기서 되살리지 않는다 (스펙 2026-09-02 §5-5, C7)
            if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf && !_serverClient.HasActiveAnswer)
            {
                _panelManager.ResponseTextEnd(false);
            }
            SettingsCommitted?.Invoke();
            _actionManager.AnnounceCharacterAction(1); // 설정 완료 모션
        }

        /// <summary>
        /// 설정을 취소하고 창을 닫습니다.
        /// </summary>
        public void OnSettingsCancel()
        {
            settingsOpen = false;
            CloseSettingPanel();
            // 미리보기가 Draft를 편집 — 취소 시 Current 무손상 (Task 9 리뷰 C1)
            OpenMascotAI.Settings.SettingsService.CancelDraft();
            RestoreFromCurrent(); // 미리보기 원복
            SettingsReverted?.Invoke();   // Draft 밖 값(3D 뷰) 원복
            OnStopServerStatus();
            // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작 (크롬 ✕ 닫기 경로 포함)
            SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.LogsButton, true);
            ResumeVoiceIfNoWindowLeft();

            // 발화 중이면 말풍선을 보존한다. 아니면 안내 문구만 닫는다 — isTalk=false: 마이크는
            // ResumeVoiceIfNoWindowLeft가 소유하므로 여기서 되살리지 않는다 (스펙 2026-09-02 §5-5, C7)
            if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf && !_serverClient.HasActiveAnswer)
            {
                _panelManager.ResponseTextEnd(false);
            }

            if (!_panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].gameObject.activeSelf)
            {
                _actionManager.AnnounceCharacterAction(2); // 설정 취소 모션
            }
        }

        #endregion

        #region Data Management (데이터 관리)

        /// <summary>
        /// 취소·닫기 공통: 확정본(Current)을 위젯·엔진에 되돌린다.
        /// 실제 복원은 LoadSettings 단일 출처(바인딩 LoadAll + 바인딩 밖 적용 항목).
        /// </summary>
        private void RestoreFromCurrent()
        {
            _saveController.LoadSettings();
        }

        /// <summary>확인 버튼 커밋 후 부수효과 — 구 CallSettingData(true) 후처리 이관.</summary>
        /// <param name="prevIp">승격 전 서버 IP (변경 여부 판정용)</param>
        /// <param name="prevPort">승격 전 서버 포트</param>
        /// <param name="prevToken">승격 전 접속 토큰(보안 S2 2단계 — 바뀌었으면 새 토큰으로 다시 붙는다)</param>
        /// <param name="prevMonitor">승격 전 표시 모니터 라벨 (변경 여부 판정용)</param>
        private void RunCommitSideEffects(string prevIp, string prevPort, string prevToken, string prevMonitor)
        {
            var s = OpenMascotAI.Settings.SettingsService.Current;

            // 서버 접속 정보 적용 + 재접속 (구 ServerSettingApply(true)의 적용 반쪽.
            // 입력창 → 설정값 반영은 ServerIP/ServerPort/접속 토큰 바인딩이 이미 끝냈다.)
            // **바뀌었을 때만** 부른다 — 이 메서드는 웹소켓을 강제로 끊으므로, 무조건 부르면
            // 설정창을 확인으로 닫을 때마다 대화 중 연결이 끊긴다(구 동작은 '서버 적용'
            // 버튼에서만 재접속했다).
            if (_serverClient != null && s != null
                && (s.server.ip != prevIp || s.server.port != prevPort || s.server.accessToken != prevToken))
                _serverClient.ApplyServerSettingsAndReconnect();

            // 리얼톡 픽셀 — 구 SetRealtimePixel(true)의 즉시 갱신
            var observer = FindFirstObjectByType<DesktopObserver>();
            if (observer != null) observer.UpdateRealtimePixelSetting();

            // 표시 모니터 — 바뀌었을 때만 창 이동(이동은 화면이 출렁이므로 무조건 부르지 않는다)
            if (s != null && s.desktop.targetMonitor != prevMonitor)
            {
                var app = FindFirstObjectByType<OpenMascotAI.Windows.Display.TransparentApp>();
                if (app != null) app.ApplyMonitorSelection();
                else Debug.LogWarning("[Setting] TransparentApp 미발견 — 모니터 이동 생략(에디터에선 정상)");
            }

            // 윈도우 시작 시 자동 실행 — 멱등 동기화(ON=현재 exe 경로 기록, OFF=값 삭제). 에디터 no-op.
            if (s != null) OpenMascotAI.Windows.Process.StartupRegistrar.Sync(s.misc.launchOnStartup);

            // 대기 모션 상태 재판정 + 위젯 재동기화 (구 IsIdleMotion*Controller(false) 후처리).
            // 미러가 갱신된 뒤라 IdleCharacterAction이 확정값으로 코루틴을 다시 건다.
            if (_gameManager != null && _gameManager.SettingsBindings != null)
                _gameManager.SettingsBindings.LoadAll(_gameManager);

            // 마이크 장치 — 드롭다운은 Draft만 바꾼다. 확정값을 녹음 장치로 올린 뒤 아래 재시작이 새 장치로 연다(스펙 2026-09-14 sound-settings §4-7)
            if (_microphoneRecord != null && s != null) _microphoneRecord.ApplySavedDevice(s.voice.micDevice);

            // 마이크 녹음 중이면 재시작 (구 후처리)
            if (_microphoneRecord != null && _microphoneRecord.isRecording && _streamingSampleMic != null)
                _streamingSampleMic.OnRestart();
        }

        // 구 CallSettingData(위젯 ↔ 전역 상태 수동 복사 + isClick 패턴)는
        // 설정 재구축 Stage 3에서 삭제됐다 — 저장은 바인딩이 Draft에 직접 쓰고,
        // 확정/취소는 SettingsService.CommitDraft/CancelDraft가 담당한다.


        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>확인 버튼 활성/비활성 — 탭을 바꿀 때 켠다(숨김·잠금은 하단 줄 표시기가 정한다).</summary>
        private void OkButton(bool result)
        {
            // 3차 공사(W2): Ok 버튼이 BottomBar로 재부모화되어 경로 Find("Ok")가 깨짐 —
            // rightButton이 같은 오브젝트(씬 실측: onClick=OnSettingsApply)라 직접 참조로 교체.
            if (rightButton != null) rightButton.interactable = result;
        }

        /// <summary>
        /// 설정창을 퇴장 애니메이션과 함께 닫는다 (6차 F12).
        /// 크롬 ✕는 WindowChrome이 WindowAnimator.Hide를 거쳐 페이드·축소가 걸렸는데,
        /// 확인/취소는 SetActive(false)로 즉시 사라져 같은 창인데 닫는 방식이 달랐다.
        /// 애니메이터가 없거나 이미 비활성이면 Hide가 알아서 즉시 처리한다(폴백 포함).
        /// </summary>
        private void CloseSettingPanel()
        {
            // 마이크를 놓는 일은 페이드보다, 그리고 ResumeVoiceIfNoWindowLeft보다 먼저다(위 이벤트 주석).
            SettingsClosing?.Invoke();
            if (_saveStatus != null) _saveStatus.OnClosed();   // 닫기 확인 카드가 떠 있었으면 접는다(확인·취소·잠금 경로 공통)
            var panel = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel];
            if (panel == null) return;
            var animator = panel.GetComponent<WindowAnimator>();
            // 대기 모션 복구는 **완전히 숨겨진 뒤**에 해야 한다 — 아래 주석 참조.
            if (animator != null) animator.Hide(RearmIdleMotion);
            else { panel.SetActive(false); RearmIdleMotion(); }
            GameManager.Instance?.ClickThrough?.RequestReevaluate(); // 닫힘 직후 클릭스루 복귀(페이드 중엔 alpha<0.5부터 통과)
        }

        /// <summary>
        /// 설정창이 닫힌 뒤 대기 모션 코루틴을 다시 건다. 세 닫기 경로(확인·취소·설정 버튼 재클릭)가
        /// 모두 CloseSettingPanel을 지나므로 여기 한 곳이면 충분하다.
        ///
        /// **왜 Hide의 콜백이어야 하나**: OnSettings가 창을 열 때 StopIdleMotion으로 코루틴을 멈추고,
        /// IdleCharacterAction은 "설정창이 떠 있으면 시작 안 함"을 SettingPanel.activeSelf로 판정한다.
        /// 그런데 WindowAnimator.Hide는 페이드가 끝나야 SetActive(false)를 하므로, 닫기 직후에 부르면
        /// activeSelf가 아직 true라 조기 반환한다 — 확인으로 닫는 경로의 LoadAll → IdleCharacterAction이
        /// 바로 그래서 no-op이었고, 설정창을 한 번 열면 대기 모션이 영영 돌아오지 않았다(2026-08-26).
        /// IdleCharacterAction은 멱등이라 확인 경로에서 LoadAll과 겹쳐 불려도 코루틴이 늘지 않는다.
        /// </summary>
        private void RearmIdleMotion()
        {
            if (_actionManager != null) _actionManager.IdleCharacterAction();
        }

        /// <summary>구 SQL 비밀번호 표시 토글 — 지금은 no-op(씬 onClick 참조 유지용).</summary>
        public void OnClickViewPassword()
        {
            // MySQL 직접 접근 제거(2026-08-07)로 SQL 비밀번호 표시 토글 배선 제거 —
            // 씬(버튼 onClick)에서 참조 중이므로 메서드 자체는 no-op으로 유지 (씬 정리는 사용자가 추후 에디터에서)
        }

        // OnClickRAG 메서드 삭제됨

        /// <summary>설정창을 열 때 dimmables에 등록된 오브젝트를 끈다(LogController도 로그창 열기 때 부른다).</summary>
        public void CheckDimmer()
        {
            if (dimmables == null) return;
            foreach (var obj in dimmables)
            {
                if (obj != null && obj.activeSelf)
                {
                    obj.SetActive(false);
                }
            }
        }

        /// <summary>잠금 진입/해제(LockController)에 따라 메인 UI 버튼 전체를 잠그거나 푼다.</summary>
        public void CheckMainUiButton(bool isLocked)
        {
            // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작 (잠금 진입/해제 경로)
            if (mainUiButtons == null) return;
            foreach (var uiData in mainUiButtons)
            {
                if (uiData == null) continue;
                uiData.interactable = !isLocked;
            }
        }

        #endregion
    }
}