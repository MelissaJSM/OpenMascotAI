using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using OpenMascotAI.Characters;
using OpenMascotAI.Server;
using OpenMascotAI.Live2D;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 대화 로그(Log) UI를 관리하는 컨트롤러입니다.
    /// 로그 목록 표시, 우클릭 메뉴, 피드백 전송, 로그 삭제 등의 기능을 담당합니다.
    /// </summary>
    public partial class LogController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("Prefabs / Containers")]
        [Tooltip("로그 아이템들이 생성될 부모 컨테이너 (Scroll View Content)")]
        [SerializeField] private Transform chatContainer;

        [Header("Alerts & Popups")]
        [Tooltip("전체 로그 삭제 확인 팝업")]
        [SerializeField] private GameObject alertDisplay;

        [Tooltip("피드백 입력을 위한 팝업 패널")]
        [SerializeField] private GameObject feedbackAlert;
        
        [Header("Right-Click (UI Raycast)")]
        [Tooltip("UI 클릭 감지를 위한 GraphicRaycaster")]
        public GraphicRaycaster graphicRaycaster;

        [Tooltip("이벤트 시스템 참조")]
        public EventSystem eventSystem;

        [Tooltip("로그 목록 스크롤 뷰")]
        public ScrollRect scrollRect;

        [Header("Sprites & Resources")]
        [Tooltip("감정별 프로필 스프라이트 리스트")]
        [SerializeField] private List<Sprite> emotionSprite;
        public List<Sprite> EmotionSprite => emotionSprite;
        
        // 구 feedbackPanel(+FeedbackPanel)은 5차 T10에서 제거 — 4차 F4에서 피드백 표시가
        // ChatRowBuilder.MarkFeedback 틴트로 전환된 뒤 소비자 0건으로 남아 있었다.

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 현재 로그 패널이 열려있는지 여부
        /// </summary>
        public bool LogsOpen { get => _logsOpen; set => _logsOpen = value; }

        /// <summary>[4차 F4] 컨텍스트 메뉴 '위치 초기화' 델리게이트 — UiRebuildInstaller가
        /// 주입(구 RightClickAlert 버튼 복제 주입의 대체). null이면 항목 자체를 생략.</summary>
        public System.Action ResetPlacementAction { get; set; }

        #endregion

        #region Private Fields (비공개 필드)

        private bool _logsOpen;

        // 매니저 참조
        private PanelManager _panelManager;
        private SettingController _settingController;
        private MySQLManager _mySQLManager;
        private ServerClient _serverClient;
        private ActionManager _actionManager;
        private InputHandler _inputHandler;

        // 코루틴 추적 (최적화용)
        private Coroutine _createPrefabsCoroutine;

        // [4차 F4] 코드 생성 행/컨텍스트 메뉴용 폰트 — LOGPanel 기존 TMP에서 1회 차용
        // (런타임 생성 TMP는 기본 폰트라 한글이 없다 — WideWindowBuilder와 동일 기법)
        private TMP_FontAsset _chatFont;

        // 캐릭터 호스트 — 채팅 프로필 이미지를 현재 캐릭터의 감정 이미지로(UiRuntimeBootstrap이 AttachCharacterHost로 주입)
        private CharacterHost _characterHost;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            if (GameManager.Instance == null) return;

            // 매니저 참조 가져오기
            _panelManager          = GameManager.Instance.PanelManager;
            _settingController     = GameManager.Instance.SettingController;
            _mySQLManager          = GameManager.Instance.MySQLManager;
            _serverClient          = GameManager.Instance.ServerClient;
            _actionManager         = GameManager.Instance.ActionManager;
            _inputHandler          = GameManager.Instance.InputHandler;

            // 필수 컴포넌트 누락 경고
            if (!graphicRaycaster) DebugLog.Verbose("[LogController] GraphicRaycaster가 누락되었습니다.");
            if (!eventSystem)      DebugLog.Verbose("[LogController] EventSystem이 누락되었습니다.");
            if (!chatContainer)    DebugLog.Verbose("[LogController] chatContainer가 누락되었습니다.");
        }

        private void Update()
        {
            // 로그창이 닫혀있거나, 이미 컨텍스트 메뉴가 떠있으면 패스
            // (구 rightClickAlert.activeSelf 가드는 F4에서 ContextMenu.IsOpen으로 대체 —
            //  RightClickAlert는 비활성 잔존이라 조건이 항상 false였다)
            if (!_logsOpen) return;
            if (ContextMenu.IsOpen) return;
            if (graphicRaycaster == null || eventSystem == null) return;

            // 우클릭 감지 (Legacy Input 사용 - 투명 윈도우 호환성)
            if (Input.GetMouseButtonDown(1))
            {
                var pointerData = new PointerEventData(eventSystem) { position = Input.mousePosition };
                var results = new List<RaycastResult>();
                graphicRaycaster.Raycast(pointerData, results);

                // 최상단 결과에서만 LogID 탐색 (최종 리뷰 — 모달 관통 가드): 잠금 딤·
                // 팝업 딤이 전부 raycastTarget이라 위에 떠 있으면 results[0]이 딤이 되어
                // 자연 차단된다. 전체 순회는 딤 아래 버블을 히트시켜 컨텍스트 메뉴가
                // 잠금/모달 위에 뜨는 우회 경로였다. 정상 경로는 버블 Image/TMP가
                // raycastTarget=true(ChatRowBuilder)라 최상단 히트로 충분.
                if (results.Count > 0)
                {
                    // 클릭된 UI에서 LogID 컴포넌트 찾기 (엔트리 루트 — ChatRowBuilder.CreateEntry)
                    var logID = results[0].gameObject.GetComponentInParent<LogID>();
                    if (logID != null)
                    {
                        // 전역 변수에 선택된 로그 정보 저장
                        RightClickVariable.logObject = logID.gameObject;
                        RightClickVariable.logID     = logID.LogIDNumber;

                        // 커서 위치 다크 컨텍스트 메뉴 (4차 F4 — 구 중앙 팝업 대체)
                        ShowContextMenu(logID);
                    }
                }
            }
        }

        /// <summary>
        /// [4차 F4] 우클릭 컨텍스트 메뉴 구성·표시. 피드백 항목은 어시스턴트 행의
        /// 피드백 미반영 상태에서만 활성(run=null이면 ContextMenu가 회색 비활성 표시 —
        /// 구 CheckFeedbackAvailability의 interactable 게이트와 등가).
        /// </summary>
        private void ShowContextMenu(LogID logID)
        {
            bool canFeedback = false;
            foreach (var row in logID.GetComponentsInChildren<ChatRow>())
            {
                if (row.IsUser) continue;
                canFeedback = !row.FeedbackApplied;
                break;
            }

            var items = new List<(string label, System.Action run)>
            {
                ("대화 삭제", (System.Action)DeletePrefabs),
                ("피드백", canFeedback ? (System.Action)OnFeedbackPanel : null),
            };
            if (ResetPlacementAction != null)
                items.Add(("위치 초기화", ResetPlacementAction));

            var canvasRect = _panelManager != null ? _panelManager.CanvasRect : null;
            ContextMenu.Show(canvasRect, Input.mousePosition, items.ToArray(), ChatFont());
        }

        private void OnDestroy()
        {
            DetachCharacterHost();
            DeleteAllprefabs();
            RightClickVariable.Reset();
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)
        }

        #endregion

        #region Log Panel Control (로그 패널 제어)

        /// <summary>
        /// 로그 패널을 열거나 닫습니다.
        /// </summary>
        public void OnLogs()
        {
            _logsOpen = !_logsOpen;

            if (_logsOpen)
            {
                // [Open] 로그 패널 열기
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].SetActive(true);

                // 설정창은 그대로 둔다 — 각자 독립된 창이라 동시에 열린다.
                _settingController.PauseVoiceForWindow();

                // 로그 데이터 불러오기 및 UI 생성 (서버 WS RPC — 응답은 메인 스레드 콜백)
                DeleteAllprefabs();
                _mySQLManager.InQuiryLogData(0, 0, list =>
                {
                    // 응답 도착 전에 패널이 닫혔으면 무시
                    if (!_logsOpen) return;

                    if (list is { Count: > 0 })
                    {
                        if (_createPrefabsCoroutine != null) StopCoroutine(_createPrefabsCoroutine);
                        _createPrefabsCoroutine = StartCoroutine(CreatePrefabsRoutine(list));
                    }
                    else
                    {
                        DebugLog.Verbose("불러올 로그 데이터가 없습니다.");
                    }
                });

                // 로그 버튼 비활성화 (중복 클릭 방지) - 토글 기능을 위해 제거
                // if (_settingController.MainUiButtons.Count > (int)UISettingEnums.MainUiButtonEnum.LogsButton)
                //    _settingController.MainUiButtons[(int)UISettingEnums.MainUiButtonEnum.LogsButton].interactable = false;
                
                _settingController.CheckDimmer();
                _actionManager.AnnounceCharacterAction(3); // 로그 열림 모션
            }
            else
            {
                // [Close] 로그 패널 닫기
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].SetActive(false);

                ContextMenu.Close(); // 떠 있던 컨텍스트 메뉴 정리 (창 없는 메뉴 잔존 방지)
                DeleteAllprefabs();
                _settingController.ResumeVoiceIfNoWindowLeft(); // 설정창이 남아 있으면 멈춘 채로
                
                // if (_settingController.MainUiButtons.Count > (int)UISettingEnums.MainUiButtonEnum.LogsButton)
                //    _settingController.MainUiButtons[(int)UISettingEnums.MainUiButtonEnum.LogsButton].interactable = true;
                
                _actionManager.AnnounceCharacterAction(4); // 로그 닫힘 모션
            }

            GameManager.Instance?.ClickThrough?.RequestReevaluate(); // 열기/닫기 직후 클릭스루 즉시 재평가(마우스 정지 중이어도)
        }

        #endregion

        #region Chat View Rebinding (채팅 뷰 재배선)

        /// <summary>
        /// [UI 재구축 W4] 채팅 뷰 재배선 — 와이드 셸(WideWindowBuilder.BuildLog)이 만든
        /// 신규 Content/ScrollRect로 교체한다. 기존 chatContainer에 이미 생성된 로그 행이
        /// 있으면(런타임 생성분) 새 컨테이너로 이송해 유실을 방지한다.
        /// graphicRaycaster/eventSystem은 캔버스 수준 참조(우클릭 레이캐스트는 LogID를
        /// GetComponentInParent로 찾음)라 컨테이너 교체와 무관 — 재배선 불요 (실코드 확인).
        /// </summary>
        public void RebindChatView(Transform newChatContainer, ScrollRect newScrollRect)
        {
            if (newChatContainer == null || newScrollRect == null)
            {
                DebugLog.Verbose("[LogController] RebindChatView 인자 누락 — 재배선 생략");
                return;
            }
            if (chatContainer != null && chatContainer != newChatContainer)
            {
                // SetParent가 자식 목록을 흔들므로 참조를 먼저 고정한다.
                var moving = new List<Transform>(chatContainer.childCount);
                foreach (Transform child in chatContainer) moving.Add(child);
                foreach (var child in moving) child.SetParent(newChatContainer, false);
            }
            chatContainer = newChatContainer;
            scrollRect = newScrollRect;
        }

        #endregion

        #region UI Helpers (UI 보조 메서드)

        /// <summary>
        /// 전체 삭제 확인 팝업을 표시합니다.
        /// </summary>
        public void AlertDisplay() => alertDisplay?.SetActive(true);

        /// <summary>
        /// 피드백 입력 패널을 엽니다.
        /// </summary>
        public void OnFeedbackPanel()
        {
            if (feedbackAlert)   feedbackAlert.SetActive(true);
        }

        /// <summary>
        /// 우클릭 메뉴 및 피드백 패널을 닫고 상태를 초기화합니다.
        /// </summary>
        public void EndRightAlertPanel()
        {
            if (feedbackAlert)   feedbackAlert.SetActive(false);

            if (_inputHandler != null && _inputHandler.Inputs.Count > (int)UISettingEnums.InputEnum.Feedback)
            {
                var field = _inputHandler.Inputs[(int)UISettingEnums.InputEnum.Feedback];
                if (field) field.text = "";
            }
        }

        // CheckFeedbackAvailability(구 우클릭 팝업의 피드백 버튼 게이트)는 4차 F4에서
        // ShowContextMenu의 ChatRow.FeedbackApplied 판정으로 대체·삭제됨.

        #endregion
    }
}
