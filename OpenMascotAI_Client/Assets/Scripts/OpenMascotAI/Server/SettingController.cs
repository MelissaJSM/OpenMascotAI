using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking; 
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using OpenMascotAI.Layout;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Live2D;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Settings;
using OpenMascotAI.Status;
using OpenMascotAI.Windows;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Server
{
    /// <summary>
    /// 설정(Settings) UI의 전반적인 동작을 제어하는 컨트롤러입니다.
    /// 패널 전환, 설정 값 적용/취소, 서버 연결 설정, RealTalk 모드 전환 등을 관리합니다.
    /// </summary>
    public class SettingController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("UI Components")]
        // 구 guiCanvas(+GuiCanvas)는 5차 T10에서 제거 — 소비자 0건.
        // 캔버스가 필요한 곳은 PanelManager.CanvasRect를 쓴다.

        [Tooltip("포스트 프로세싱 레이어")]
        [SerializeField] private PostProcessLayer postProcessLayer;   // GraphicsPanelController 생성에만 사용(외부 공개 불필요)

        [Tooltip("VRAM 상태 표시 UI 프리팹")]
        [SerializeField] private GameObject vramStatus;
        public GameObject VramStatus => vramStatus;

        [Tooltip("GPU 정보 UI가 생성될 부모 Transform")]
        [SerializeField] private Transform gpuInfoParent;
        public Transform GpuInfoParent => gpuInfoParent;

        // RAG 관련 UI 오브젝트 삭제됨
        
        [Header("Buttons")]
        [Tooltip("설정 적용(확인) 버튼")]
        [SerializeField] private Button rightButton;
        public Button RightButton => rightButton;

        [Tooltip("설정 취소 버튼")]
        [SerializeField] private Button cancelButton;
        public Button CancelButton => cancelButton;

        [Tooltip("시스템 종료 버튼")]
        [SerializeField] private Button shutdownButton;
        public Button ShutDownButton => shutdownButton;

        [Tooltip("추론 버튼")]
        [SerializeField] private Button instructionButton;
        public Button InstructionButton
        {
            get => instructionButton;
            set => instructionButton = value;
        }

        [Tooltip("잠금 버튼")]
        [SerializeField] private Button lockButton;
        public Button  LockButton => lockButton;

        [Tooltip("메인 UI 버튼 리스트")]
        [SerializeField] private List<Button> mainUiButtons;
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

        [Tooltip("설정 탭 버튼 리스트")]
        [SerializeField] private List<Button> tabButtons;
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

        [Tooltip("Dimmer 처리할 UI 오브젝트 리스트")]
        [SerializeField] private List<GameObject> dimmables;

        [Header("State")]
        [Tooltip("설정창 열림 상태")]
        [SerializeField] private bool settingsOpen;
        public bool SettingsOpen => settingsOpen;

        /// <summary>설정창 수명 알림 — 설정창 안에서 편집되지만 Draft를 거치지 않는 값이
        /// 확인/취소를 따라가도록 구독자가 스스로 되돌릴 수 있게 한다(3D 뷰 회전·조명).
        /// 취소 이벤트는 크롬 ✕ 닫기 경로도 포함한다.</summary>
        public event System.Action SettingsOpened, SettingsCommitted, SettingsReverted;

        [Header("RealTalk UI")]
        [Tooltip("RealTalk 모드 버튼")]
        [SerializeField] private Button realTalkButton;
        
        [SerializeField] private Image realTalkImage;
        
        // RAG 관련 필드 삭제됨

        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Normal)")]
        [SerializeField] private List<Sprite> realTalkImageList;
        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Highlighted)")]
        [SerializeField] private List<Sprite> realTalkImageFocusList;
        [Tooltip("RealTalk 버튼 스프라이트 리스트 (Pressed)")]
        [SerializeField] private List<Sprite> realTalkImageClickList;

        // RAG 관련 스프라이트 리스트 삭제됨
        
        [Header("Other UI")]
        [Tooltip("폰트 크기 조절 UI 오브젝트")]
        [SerializeField] private GameObject fontSizeObject;
        public GameObject FontSizeObject => fontSizeObject;

        /// <summary>생년월일 입력(년·월·일 드롭다운). 부트스트랩이 배선한다 —
        /// 옛 달력 위젯을 대체하면서 씬 참조가 아니라 런타임 배선으로 바뀌었다.</summary>
        public OpenMascotAI.GUI.BirthDateField BirthDateField;

        #endregion

        #region Public Properties & Enums (공개 속성 및 열거형)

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

        private bool _isRecordingMemory;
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

        public void Update()
        {
            // 다운로드 중 UI 잠금 처리
            _panelManager?.DataDownLoadLock(true);
        }

        private void OnDestroy()
        {
            OnStopServerStatus();
            Resources.UnloadUnusedAssets();
        }

        #endregion

        #region Settings Panel Control (설정창 제어)

        /// <summary>
        /// 설정창을 열거나 닫습니다.
        /// </summary>
        public void OnSettings()
        {
            settingsOpen = !settingsOpen;

            if (settingsOpen)
            {
                // 로그 창은 그대로 둔다 — 설정과 로그는 각자 독립된 창이라 동시에 열린다.
                PauseVoiceForWindow();

                // 설정창 열기 및 초기화
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].SetActive(true);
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

                // 대화 및 모션 중단
                _serverClient.ForceStopResponse();
                _actionManager.StopIdleMotion();
                _emotialController.StopMotion();

                CheckDimmer();
                _actionManager.AnnounceCharacterAction(0); // 설정 진입 모션
            }
            else
            {
                // 설정창 닫기 (저장 안 함)
                CloseSettingPanel();
                // 미리보기가 Draft를 편집 — 취소 시 Current 무손상 (Task 9 리뷰 C1)
                OpenMascotAI.Settings.SettingsService.CancelDraft();
                RestoreFromCurrent(); // 미리보기 원복
                // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작
                SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.LogsButton, true);

                if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf)
                {
                    _panelManager.ResponseTextEnd(true);
                }

                ResumeVoiceIfNoWindowLeft(); // 로그 창이 남아 있으면 멈춘 채로 둔다
                OnStopServerStatus();
                _actionManager.AnnounceCharacterAction(2); // 설정 취소 모션
            }
        }

        /// <summary>
        /// 설정을 적용하고 창을 닫습니다.
        /// </summary>
        public void OnSettingsApply()
        {
            settingsOpen = false;
            CloseSettingPanel();
            // 설정 재구축(Stage 3): 위젯 값은 바인딩이 이미 Draft에 써 두었다 —
            // 확인은 "Draft를 Current로 승격 + 저장 + 미러 동기화 + 부수효과"뿐이다.
            var cur = OpenMascotAI.Settings.SettingsService.Current;
            var draft = OpenMascotAI.Settings.SettingsService.Draft;

            // 재접속 판정을 위해 승격 '전'의 서버 접속 정보를 기억해 둔다.
            string prevIp = cur != null ? cur.server.ip : null;
            string prevPort = cur != null ? cur.server.port : null;

            // 설정창 밖(바인딩 미경유)에서 Current에 직접 기록되는 필드(트레이 도킹·서버 캐릭터명·잠금·
            // 창 목록·캐릭터 위치/스케일)는 Draft에 이월 후 커밋 — 목록은 SettingsService.CarryOverExternalFields
            // 한 곳(+회귀 테스트)에서 관리한다 (Task 11 리뷰 I1, Task 13, Task 14, 최종 리뷰 I3).
            OpenMascotAI.Settings.SettingsService.CarryOverExternalFields(cur, draft);

            // CommitDraft는 Draft가 있을 때만 저장까지 수행한다 — 백스톱 저장 여부 판정용.
            bool committed = draft != null;
            OpenMascotAI.Settings.SettingsService.CommitDraft();
            if (!committed) _saveController.SaveSettings();   // Draft 부재(비정상 진입) 백스톱
            RunCommitSideEffects(prevIp, prevPort);
            OnStopServerStatus();
            // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작
            SetMainUiInteractable(UISettingEnums.MainUiButtonEnum.LogsButton, true);
            ResumeVoiceIfNoWindowLeft();
            if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf)
            {
                _panelManager.ResponseTextEnd(true);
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

            if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf)
            {
                _panelManager.ResponseTextEnd(true);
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
        private void RunCommitSideEffects(string prevIp, string prevPort)
        {
            var s = OpenMascotAI.Settings.SettingsService.Current;

            // 서버 접속 정보 적용 + 재접속 (구 ServerSettingApply(true)의 적용 반쪽.
            // 입력창 → 설정값 반영은 ServerIP/ServerPort 바인딩이 이미 끝냈다.)
            // **바뀌었을 때만** 부른다 — 이 메서드는 웹소켓을 강제로 끊으므로, 무조건 부르면
            // 설정창을 확인으로 닫을 때마다 대화 중 연결이 끊긴다(구 동작은 '서버 적용'
            // 버튼에서만 재접속했다).
            if (_serverClient != null && s != null
                && (s.server.ip != prevIp || s.server.port != prevPort))
                _serverClient.ApplyServerSettingsAndReconnect();

            // 리얼톡 픽셀 — 구 SetRealtimePixel(true)의 즉시 갱신
            var observer = FindFirstObjectByType<DesktopObserver>();
            if (observer != null) observer.UpdateRealtimePixelSetting();

            // 대기 모션 상태 재판정 + 위젯 재동기화 (구 IsIdleMotion*Controller(false) 후처리).
            // 미러가 갱신된 뒤라 IdleCharacterAction이 확정값으로 코루틴을 다시 건다.
            if (_gameManager != null && _gameManager.SettingsBindings != null)
                _gameManager.SettingsBindings.LoadAll(_gameManager);

            // 마이크 녹음 중이면 재시작 (구 후처리)
            if (_microphoneRecord != null && _microphoneRecord.isRecording && _streamingSampleMic != null)
                _streamingSampleMic.OnRestart();
        }

        // 구 CallSettingData(위젯 ↔ 전역 상태 수동 복사 + isClick 패턴)는
        // 설정 재구축 Stage 3에서 삭제됐다 — 저장은 바인딩이 Draft에 직접 쓰고,
        // 확정/취소는 SettingsService.CommitDraft/CancelDraft가 담당한다.


        #endregion

        #region Tab Control (탭 제어)

        public void OnTabLive2D()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Live2D);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Live2D);
        }

        public void OnTabGrapic()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Graphic);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Graphic);
        }

        public void OnTabServer()
        {
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Server);

            if (!_monitoringScheduled)
            {
                _monitoringScheduled = true;
                InvokeRepeating(nameof(SendMonitoringRequest), 0f, 5f);
            }

            cycleStatus = true;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Server);
        }

        public void OnTabVoice()
        {
            OnStopServerStatus();

            // 구 GPU 매칭 게이트(로컬 전사 모델의 VRAM 검사 전제)는 서버 ASR 전환으로 삭제 —
            // 음성 탭은 항상 열리고 VAD 모델 유무만 분기한다.
            _audioModelDownloader.VoiceList.SetActive(true);
            _audioModelDownloader.VadDownloadScreen.SetActive(!RuntimeState.IsExistedVad);
            _audioModelDownloader.VadDownloadStatus.SetActive(RuntimeState.IsExistedVad);

            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Voice);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Voice);
        }

        public void OnTabEtc()
        {
            OnStopServerStatus();
            // RAG 관련 다운로드 화면 로직 삭제됨 (키워드 모델 상태 필드도 함께 사라졌다)

            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Etc);
            cycleStatus = false;


            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Etc);
        }

        /// <summary>
        /// 항목별 탭 전환 (6차) — 잠금/비밀번호/가이드/About/초기화.
        /// 이 탭들은 폴링·다운로드 같은 탭 고유 부수효과가 없어 OnTab* 5종을 따로 두는 대신
        /// 인덱스 하나로 처리한다(구조는 OnTabEtc와 동일: 서버 상태 폴링 중단 후 전환).
        /// </summary>
        public void OnTabSimple(int tabIndex)
        {
            OnStopServerStatus();

            _panelManager.TabUpdate(tabIndex);
            cycleStatus = false;

            OkButton(!cycleStatus);
            TabInteractable(tabIndex);
        }

        /// <summary>설정창을 연 뒤 특정 탭으로 이동 (트레이 진입점 — 6차).
        /// 팝업 내용이 탭으로 옮겨가면서 트레이는 '창 열고 해당 탭 선택'으로 동작한다.
        /// 이미 열려 있으면 탭만 바꾼다(토글식 OnSettings를 그대로 쓰면 닫혀버린다).</summary>
        public void OpenAtTab(int tabIndex)
        {
            if (!SettingsOpen) OnSettings();
            OnTabSimple(tabIndex);
        }

        #endregion

        #region Helper Methods (보조 메서드)

        public void SendMonitoringRequest()
        {
            _serverClient.SendMonitoringToServer();
        }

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
            var panel = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel];
            if (panel == null) return;
            var animator = panel.GetComponent<WindowAnimator>();
            if (animator != null) animator.Hide();
            else panel.SetActive(false);
        }

        private void TabInteractable(int value)
        {
            if(S.Current.misc.debug) Debug.Log($"탭 밸류값 : {value}");
            var list = TabButtons;
            for (int i = 0, n = list.Count; i < n; i++)
            {
                list[i].interactable = i != value;
            }
            TabSelected?.Invoke(value); // NavRail 선택 마커 동기화 (W2)
        }

        // ── 창과 음성 녹음 ───────────────────────────────────────────────────────
        //
        // 설정·로그는 각자 독립된 창이라 동시에 열린다. 그래서 "열면 멈추고 닫으면 재개"를
        // 창마다 그대로 부르면 어긋난다 — 판정은 WindowVoiceGate에 맡기고 여기서는
        // 남은 창이 있는지만 알려준다.

        readonly WindowVoiceGate _voiceGate = new WindowVoiceGate();

        /// <summary>
        /// 설정·로그 창이 하나라도 열려 있는지 — 잠금 화면도 '열린 창'으로 센다.
        /// activeSelf가 아니라 플래그로 본다 — 닫기 애니메이션이 도는 동안 오브젝트는
        /// 아직 켜져 있어서, activeSelf로 판단하면 마지막 창을 닫아도 재개되지 않는다.
        /// 잠금도 같은 이유로 패널이 아니라 locking.lockingOn 플래그를 본다 — LockController는
        /// 잠글 때 플래그를 먼저 올리고(설정창 닫기의 재개 판정이 잠금을 보도록), 풀 때
        /// 플래그를 내린 뒤 재개를 부른다.
        /// </summary>
        bool AnyWindowOpen() =>
            settingsOpen
            || (_logController != null && _logController.LogsOpen)
            || (S.Initialized && S.Current.locking.lockingOn);

        /// <summary>창이 열릴 때 — 이미 다른 창 때문에 멈춰 있으면 아무것도 하지 않는다.</summary>
        public void PauseVoiceForWindow()
        {
            if (_voiceGate.OnWindowOpened()) VoiceRecordChecking(true);
        }

        /// <summary>창이 닫힐 때 — 남은 창이 없을 때만 재개한다. 호출부는 창 플래그를
        /// 내린 **뒤에** 부른다.</summary>
        public void ResumeVoiceIfNoWindowLeft()
        {
            if (_voiceGate.OnWindowClosed(AnyWindowOpen())) VoiceRecordChecking(false);
        }

        public void VoiceRecordChecking(bool isOpening)
        {
            if (isOpening)
            {
                if (_microphoneRecord.isRecording)
                {
                    _isRecordingMemory = true;
                    _streamingSampleMic.OnButtonPressed(); 
                }
                else
                {
                    _isRecordingMemory = false; 
                }
            }
            else
            {
                if (_isRecordingMemory)
                {
                    _streamingSampleMic.OnButtonPressed(); 
                    _isRecordingMemory = false; 
                }
            }
        }

        // 구 클라 전사 모델 조회(모델 파일 스캔)는 서버 ASR 전환으로 삭제됨

        public void OnClickMyIP(bool isServer)
        {
            StartCoroutine(CoFetchPublicIp(isServer));
        }

        private IEnumerator CoFetchPublicIp(bool isServer)
        {
            TMP_InputField inputIP = isServer
                ? _inputHandler.Inputs[(int)UISettingEnums.InputEnum.ServerIP]
                : _inputHandler.Inputs[(int)UISettingEnums.InputEnum.SqlIP];

            inputIP.text = "조회중..";

            using var req = UnityWebRequest.Get("https://api.ipify.org");
            req.timeout = 5; 
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                inputIP.text = "조회실패";   // 표시만 — Draft에는 흘리지 않는다
                yield break;
            }

            var ip = req.downloadHandler.text.Trim();
            inputIP.text = ip;
            // TMP_InputField.text 대입은 onValueChanged만 발화하고 onEndEdit은 발화하지 않는데,
            // 서버 IP 바인딩(InputWidget)은 onEndEdit에만 걸려 있어 조회값이 Draft에 반영되지
            // 않았다 — 이후 '서버 적용'/'확인'이 옛 주소로 재접속·저장하는 회귀(감사 D1).
            // 사용자가 직접 입력을 마친 것과 같은 경로로 흘려 바인딩이 Active.server.ip를 갱신하게 한다.
            // (InputHandler.HandleInput은 선택 오브젝트가 입력창이 아니면 즉시 반환하므로 무해.)
            inputIP.onEndEdit.Invoke(ip);
        }

        public void OnClickViewPassword()
        {
            // MySQL 직접 접근 제거(2026-08-07)로 SQL 비밀번호 표시 토글 배선 제거 —
            // 씬(버튼 onClick)에서 참조 중이므로 메서드 자체는 no-op으로 유지 (씬 정리는 사용자가 추후 에디터에서)
        }

        // OnClickRAG 메서드 삭제됨

        public void OnClickRealTalk()
        {
            RuntimeState.IsRealTalk = !RuntimeState.IsRealTalk;
            bool isReal = RuntimeState.IsRealTalk;

            if(S.Current.misc.debug) Debug.Log($"리얼톡 모드 {(isReal ? "활성화" : "비활성화")}");

            int index = isReal ? 1 : 0;

            // 액션 아이콘 퇴역(5차) — realTalkButton은 OptionPanel의 RealTalkButton
            // (mainUiButtons[3]과 동일 오브젝트)이라 베이크 후 참조가 빈다. 참조가 비어도
            // 정상 동작해야 한다(진입점은 트레이 '리얼톡'이 대체).
            // MicrophoneRecord.vadButton을 다루는 StreamingSampleMic:419와 같은 패턴.
            // realTalkImage(StatusPanel/RealDetector)는 생존하므로 가드 밖에서 항상 갱신.
            realTalkImage.sprite = realTalkImageList[index];

            if (realTalkButton != null)
            {
                realTalkButton.image.sprite = realTalkImageList[index];

                SpriteState newSpriteState = realTalkButton.spriteState;
                newSpriteState.highlightedSprite = realTalkImageFocusList[index];
                newSpriteState.pressedSprite = realTalkImageClickList[index];

                realTalkButton.spriteState = newSpriteState;
            }
        }

        public void OnStopServerStatus()
        {
            if (_monitoringScheduled)
            {
                CancelInvoke(nameof(SendMonitoringRequest));
                _monitoringScheduled = false;
                if (S.Current.misc.debug) Debug.Log("모니터링 반복작업 종료");
            }
        }

        public void MySqlApplySettings(bool isApply)
        {
            // MySQL 직접 접근 제거(2026-08-07)로 5필드 배선 제거 —
            // 씬(버튼 onClick)에서 참조 중이므로 메서드 자체는 no-op으로 유지 (씬 정리는 사용자가 추후 에디터에서)
        }
        
        public void ServerSettingApply(bool isApply)
        {
            _inputHandler.SetserverIP(isApply);
            _inputHandler.SetserverPort(isApply);
            if (isApply)
            {
                // '서버 적용'은 즉시 확정 경로(구 동작: SetserverIP(true)가 미러+PlayerPrefs에 즉시 기록,
                // 취소와 무관하게 유지) — 입력 바인딩이 Draft(Active)에 써 둔 값을 Current로 승격·저장한
                // 뒤 재접속한다. ServerClient.BuildUrlsFromSettings는 Current.server를 읽으므로,
                // 승격을 건너뛰면 설정창이 열려 있는 동안 입력한 새 주소가 아니라 옛 주소로
                // 조용히 재접속하는 결함이 생긴다.
                // 부수효과: OnSettingsApply의 재접속 게이트(prevIp 비교)가 같은 값을 보게 되어
                // '서버 적용' 후 확인 시 이중 재접속(Task 11 리뷰 M2)도 함께 해소된다.
                var active = OpenMascotAI.Settings.SettingsService.Active;
                var cur = OpenMascotAI.Settings.SettingsService.Current;
                cur.server.ip = active.server.ip;
                cur.server.port = active.server.port;
                OpenMascotAI.Settings.SettingsService.Save();

                _serverClient.ApplyServerSettingsAndReconnect();
            }
        }

        public void ServerLlmSettingApply()
        {
            _serverClient.SendRestartingToServer();
        }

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