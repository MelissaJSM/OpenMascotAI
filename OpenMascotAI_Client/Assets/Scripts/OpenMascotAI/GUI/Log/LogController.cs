// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.cs
// 로그창(채팅 뷰) 컨트롤러의 본체 조각 — 직렬화 필드·매니저 참조·열기/닫기 토글(OnLogs)·우클릭 컨텍스트 메뉴(복사·대화 한 건 삭제·위치·크기 초기화, C12)·
// 툴바 검색 칸(BindSearchField·Search — Enter로 서버 log_query에 q, 지우면 전체, C12)·채팅 뷰 재배선(RebindChatView).
// 씬 MonoBehaviour(GameManager.LogController)로, 트레이 '대화 기록'이 OpenOrFocus를 부르고(캐릭터 앱 C9 — 옛 '로그'·토글 OnLogs, C7·C8 검토 후속 M-3·M-11)
// UiRuntimeBootstrap이 RebindChatView/AttachCharacterHost/ResetPlacementAction/BindSearchField를 주입한다.
// 짝 파일: LogController.Rows(행 생성·프로필·대화 경계선)·.Live(재조회·log_added 푸시·안내 행)·.Deletion(삭제)·.Sessions(대화 목록).
// EN: Main partial of the chat-log window controller — inspector fields, open/close toggle, right-click
//     context menu and chat-view rebinding. Row creation, live updates and deletion live in sibling partials.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using OpenMascotAI.Characters;
using OpenMascotAI.Server;
using OpenMascotAI.Live2D;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Log
{
    /// <summary>
    /// 대화 로그(Log) UI를 관리하는 컨트롤러입니다.
    /// 로그 목록 표시, 우클릭 메뉴, 로그 삭제 등의 기능을 담당합니다.
    /// </summary>
    public partial class LogController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>행(LogEntry)·안내 행이 생성되는 부모(ScrollRect Content). 부트스트랩이 RebindChatView로 와이드 셸의 Content로 교체한다.</summary>
        [Header("Prefabs / Containers")]
        [Tooltip("로그 아이템들이 생성될 부모 컨테이너 (Scroll View Content)")]
        [SerializeField] private Transform chatContainer;

        /// <summary>삭제 확인 팝업 — 툴바 [전체 삭제](AlertDisplay)와 우클릭 '대화 한 건 삭제'(DeletePrefabs)가 함께 쓰고 DeleteAllLogs가 끈다(C5).</summary>
        [Header("Alerts & Popups")]
        [Tooltip("전체 로그 삭제 확인 팝업")]
        [SerializeField] private GameObject alertDisplay;


        /// <summary>우클릭 히트 판정용 캔버스 GraphicRaycaster(캔버스 수준 참조라 컨테이너 교체와 무관).</summary>
        [Header("Right-Click (UI Raycast)")]
        [Tooltip("UI 클릭 감지를 위한 GraphicRaycaster")]
        public GraphicRaycaster graphicRaycaster;

        /// <summary>PointerEventData 생성용 EventSystem.</summary>
        [Tooltip("이벤트 시스템 참조")]
        public EventSystem eventSystem;

        /// <summary>로그 목록 ScrollRect — 바닥 고정(PinScrollToBottom)·따라 내려가기 판정에 쓴다. RebindChatView가 교체.</summary>
        [Tooltip("로그 목록 스크롤 뷰")]
        public ScrollRect scrollRect;

        /// <summary>내장 감정별 프로필 스프라이트(슬롯 순) — 캐릭터에 감정 이미지가 없을 때의 폴백(EmotionImageResolver).</summary>
        [Header("Sprites & Resources")]
        [Tooltip("감정별 프로필 스프라이트 리스트")]
        [SerializeField] private List<Sprite> emotionSprite;
        /// <summary>내장 감정 스프라이트 목록 — 감정 카드(EmotialController.Card)·감정 이미지 카드 UI가 같은 폴백으로 읽는다.</summary>
        public List<Sprite> EmotionSprite => emotionSprite;

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 현재 로그 패널이 열려있는지 여부
        /// </summary>
        public bool LogsOpen { get => _logsOpen; set => _logsOpen = value; }

        /// <summary>[4차 F4] 컨텍스트 메뉴 '위치·크기 초기화' 델리게이트 — UiRuntimeBootstrap이
        /// 주입(트레이·캐릭터 우클릭 메뉴와 같은 델리게이트, C12). null이면 항목 자체를 생략.</summary>
        public System.Action ResetPlacementAction { get; set; }

        /// <summary>툴바 검색 칸 오브젝트 이름 — LogToolbarBaker가 굽고 UiRuntimeBootstrap.WireLogWindow가 이 이름으로 찾는다(C12).</summary>
        public const string SearchFieldName = "SearchField";

        /// <summary>지금 검색 중인 말(정리된 검색어) — null이면 전체 보기.</summary>
        public string SearchQuery => _query;

        #endregion

        #region Private Fields (비공개 필드)

        private bool _logsOpen;

        // 삭제 확인 카드 상태(C5) — 한 건/전체 모드와 한 건 대상 id. 카드 문구 TMP는 처음 띄울 때 찾아 둔다.
        private readonly LogDeletePrompt _deletePrompt = new LogDeletePrompt();
        private GameObject _deleteTarget;          // 한 건 삭제로 연 카드의 대상 행(성공 시 Destroy)
        private TMP_Text _deleteMessage;           // AllDeleteAlert/Alert/Main/Text (TMP)
        private TMP_Text _deleteTitle;             // AllDeleteAlert/Alert/Head/Text (TMP) — 카드를 연 버튼·메뉴 이름(캐릭터 앱 C9 — 옛 '알림')

        // 매니저 참조
        private PanelManager _panelManager;
        private SettingController _settingController;
        private LogRpcClient _logRpc;
        private ActionManager _actionManager;

        // 코루틴 추적 (최적화용)
        private Coroutine _createPrefabsCoroutine;
        /// <summary>마지막으로 서버에서 받은 로그 목록 — '대화만 보기' 토글이 서버 재조회 없이 다시 그린다.</summary>
        private List<LogData> _lastLogData;

        // [4차 F4] 코드 생성 행/컨텍스트 메뉴용 폰트 — LOGPanel 기존 TMP에서 1회 차용
        // (런타임 생성 TMP는 기본 폰트라 한글이 없다 — WideWindowBuilder와 동일 기법)
        private TMP_FontAsset _chatFont;

        // 캐릭터 호스트 — 채팅 프로필 이미지를 현재 캐릭터의 감정 이미지로(UiRuntimeBootstrap이 AttachCharacterHost로 주입)
        private CharacterHost _characterHost;

        // 검색(C12) — 툴바 입력칸, 정리된 검색어(null = 전체), 같은 Enter가 두 경로(원시 폴링·onSubmit)로 와도 한 번만
        private TMP_InputField _searchField;
        private string _query;
        private int _searchSubmitFrame = -1;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 매니저 참조를 받아 두고 필수 씬 참조 누락을 로그로 알린다(GameManager 없으면 no-op).</summary>
        private void Awake()
        {
            if (GameManager.Instance == null) return;

            // 매니저 참조 가져오기
            _panelManager          = GameManager.Instance.PanelManager;
            _settingController     = GameManager.Instance.SettingController;
            _logRpc                = GameManager.Instance.LogRpcClient;
            _actionManager         = GameManager.Instance.ActionManager;

            // 필수 컴포넌트 누락 경고
            if (!graphicRaycaster) DebugLog.Verbose("[LogController] GraphicRaycaster가 누락되었습니다.");
            if (!eventSystem)      DebugLog.Verbose("[LogController] EventSystem이 누락되었습니다.");
            if (!chatContainer)    DebugLog.Verbose("[LogController] chatContainer가 누락되었습니다.");
        }

        /// <summary>로그창이 열려 있는 동안 우클릭을 감지해, 최상단 레이캐스트 히트가 왼쪽 대화 목록 행(SessionRowId)이면 세션 메뉴를,
        /// 로그 엔트리(LogID)면 컨텍스트 메뉴를 띄운다. 검색 칸·이름 바꾸기 칸의 원시 Enter도 여기서 본다.</summary>
        private void Update()
        {
            // 로그창이 닫혀있거나, 이미 컨텍스트 메뉴가 떠있으면 패스
            // (구 rightClickAlert.activeSelf 가드는 F4에서 ContextMenu.IsOpen으로 대체 —
            //  RightClickAlert는 비활성 잔존이라 조건이 항상 false였다)
            if (!_logsOpen) return;

            // 캐릭터가 답하는 중이라 못 읽은 목록 — 답이 끝나면 다시 읽는다(LogController.Live, 점검 2026-11-17 K-2)
            if (_reloadWhenIdle) ReloadWhenServerIdle();

            // 검색 칸 Enter — TMP의 제출(onSubmit)은 한글 조합 중이면 Enter가 조합 확정에 먹혀 오지 않는다. 채팅 입력창처럼 원시 키도 본다.
            if (_searchField != null && _searchField.isFocused && Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                SubmitSearch();

            // 이름 바꾸기 입력칸의 Enter — 검색 칸과 같은 이유로 원시 키도 본다(LogController.Sessions).
            if (_renameField != null && _renameField.isFocused && Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                SubmitRename();

            if (OpenMascotAI.GUI.Widgets.ContextMenu.IsOpen) return;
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
                    // 왼쪽 대화 목록의 행이면 세션 메뉴(이름 바꾸기·이 대화 삭제) — 구버전 서버·요청 중에는 띄우지 않는다.
                    var sessionRow = results[0].gameObject.GetComponentInParent<SessionRowId>();
                    if (sessionRow != null)
                    {
                        if (!_sessionsUnsupported && !_paneBusy) ShowSessionContextMenu(sessionRow);
                        return;
                    }

                    // 클릭된 UI에서 LogID 컴포넌트 찾기 (엔트리 루트 — ChatRowBuilder.CreateEntry)
                    var logID = results[0].gameObject.GetComponentInParent<LogID>();
                    if (logID != null)
                    {
                        // 전역 변수에 선택된 로그 정보 저장
                        RightClickVariable.logObject = logID.gameObject;
                        RightClickVariable.logID     = logID.LogIDNumber;

                        // 커서 위치 다크 컨텍스트 메뉴 (4차 F4 — 구 중앙 팝업 대체). 누른 말풍선(행)은 '복사' 대상이다.
                        ShowContextMenu(logID, results[0].gameObject);
                    }
                }
            }
        }

        /// <summary>
        /// [4차 F4] 우클릭 컨텍스트 메뉴 구성·표시 — 복사(누른 말풍선의 원문, C12) · 대화 한 건 삭제 · 위치·크기 초기화.
        /// 본문은 선택할 수 없는 TMP라 캐릭터가 알려 준 주소·문장을 옮길 방법이 없었다. hit는 레이캐스트 최상단 오브젝트(말풍선 Image·본문 TMP).
        /// </summary>
        private void ShowContextMenu(LogID logID, GameObject hit)
        {
            var row = hit != null ? hit.GetComponentInParent<ChatRow>() : null;
            var items = new List<(string label, System.Action run)>();
            if (row != null)
            {
                string copyText = row.RawText ?? "";
                items.Add((OpenMascotAI.Localization.Loc.T("복사"), () => CopyToClipboard(copyText)));
            }
            items.Add((OpenMascotAI.Localization.Loc.T(LogDeletePrompt.OneTitle), (System.Action)DeletePrefabs));   // 확인 카드 머리도 이 이름(캐릭터 앱 C9)
            // 캐릭터 우클릭 메뉴·트레이에도 같은 항목이 있다(C12) — 로그창에서 찾던 사람을 위해 여기도 남긴다.
            if (ResetPlacementAction != null)
                items.Add((OpenMascotAI.Localization.Loc.T("위치·크기 초기화"), ResetPlacementAction));

            var canvasRect = _panelManager != null ? _panelManager.CanvasRect : null;
            OpenMascotAI.GUI.Widgets.ContextMenu.Show(canvasRect, Input.mousePosition, items.ToArray(), ChatFont());
        }

        /// <summary>말풍선 원문을 클립보드에 넣는다(디버그 탭 [복사]와 같은 방식 — 클립보드를 못 열면 조용히 넘어간다).</summary>
        private static void CopyToClipboard(string text)
        {
            try { GUIUtility.systemCopyBuffer = text ?? ""; }
            catch (System.Exception) { /* 클립보드 없음 — 무시 */ }
        }

        /// <summary>캐릭터 호스트 이벤트 해제·행 제거·우클릭 선택 초기화.</summary>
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

                // 로그 데이터 불러오기 및 UI 생성 (서버 WS RPC — 응답은 메인 스레드 콜백).
                // 열어 둔 뒤의 갱신은 LogController.Live(재연결 재조회·log_added 푸시)가 맡는다.
                LoadFromServer();
                LoadSessions();   // 왼쪽 대화 목록(LogController.Sessions) — log_query와 같은 큐를 지나므로 구버전 판정의 기준이 된다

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

                OpenMascotAI.GUI.Widgets.ContextMenu.Close(); // 떠 있던 컨텍스트 메뉴 정리 (창 없는 메뉴 잔존 방지)
                CancelDeleteConfirm();   // 떠 있던 삭제 확인 카드도 닫는다 — 다시 열었을 때 사라진 행을 가리키는 카드가 남지 않게(C5)
                ResetSessionPane();   // 대화 목록·이름 바꾸기·판정 상태 정리
                DeleteAllprefabs();
                _lastLogData = null;
                _truncated = false;
                _windowStart = null;
                _pendingAppends.Clear();
                _reloadWhenIdle = false;   // 답이 끝나기를 기다리던 재조회도 창을 닫으면 끝난다(K-2)
                _sampleMode = false;   // 예시 대화(-logsample)는 창을 닫으면 끝난다 — 다시 열면 서버에서 받는다(캐릭터 앱 C10)
                // 검색은 창을 닫으면 끝난다 — 다시 열면 전체 목록부터(검색 칸도 비운다, C12)
                _query = null;
                if (_searchField != null) _searchField.SetTextWithoutNotify("");
                _settingController.ResumeVoiceIfNoWindowLeft(); // 설정창이 남아 있으면 멈춘 채로
                
                // if (_settingController.MainUiButtons.Count > (int)UISettingEnums.MainUiButtonEnum.LogsButton)
                //    _settingController.MainUiButtons[(int)UISettingEnums.MainUiButtonEnum.LogsButton].interactable = true;
                
                _actionManager.AnnounceCharacterAction(4); // 로그 닫힘 모션
            }

            GameManager.Instance?.ClickThrough?.RequestReevaluate(); // 열기/닫기 직후 클릭스루 즉시 재평가(마우스 정지 중이어도)
        }

        /// <summary>
        /// 로그 창을 열거나, 이미 열려 있으면 닫지 않고 맨 앞으로 가져오기만 한다(자비스 open_log, D32) — 토글식 OnLogs를 그대로 부르면
        /// 열려 있던 창이 닫히는데 자비스는 "열었어요"라고 했다. 새로 열었으면 true, 원래 열려 있었으면 false.
        /// </summary>
        public bool OpenOrFocus()
        {
            if (!_logsOpen) { OnLogs(); return true; }
            var panel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel] : null;
            var win = panel != null ? panel.GetComponent<OpenMascotAI.GUI.Window.DraggableWindow>() : null;
            if (win != null) win.BringToFront();
            return false;
        }

        #endregion

        #region Search (검색, C12)

        /// <summary>
        /// 툴바 검색 칸 배선(부트스트랩 1회) — Enter(원시 키 폴링·onSubmit)로 검색, 글을 다 지우면 전체 목록으로 돌아간다.
        /// 검색어 길이는 LogSearch.MaxQueryLength로 묶는다. Esc는 창 닫기 키라(EscapeKeyRouter) 칸의 글 되돌리기는 쓰지 않는다.
        /// 칸은 서식 해석을 끈다 — 검색어는 글자 그대로 보이고, 결과 강조·안내도 LogSearch가 글자 그대로 감싼다.
        /// </summary>
        public void BindSearchField(TMP_InputField field)
        {
            _searchField = field;
            if (field == null) return;
            field.characterLimit = LogSearch.MaxQueryLength;
            field.restoreOriginalTextOnEscape = false;
            field.richText = false;   // 검색어 "<b>"가 칸 안에서 서식으로 읽히지 않게(베이크에서도 끈다 — 구 씬 대비)
            field.onSubmit.AddListener(_ => SubmitSearch());
            field.onValueChanged.AddListener(OnSearchTextChanged);
        }

        /// <summary>검색 칸의 Enter — 같은 프레임에 두 경로로 와도 한 번만 검색한다.</summary>
        private void SubmitSearch()
        {
            if (_searchField == null || Time.frameCount == _searchSubmitFrame) return;
            _searchSubmitFrame = Time.frameCount;
            Search(_searchField.text);
        }

        /// <summary>검색 칸을 비우면(지우기·전체 선택 후 삭제) 바로 전체 목록으로 — Enter를 누르지 않아도 된다.</summary>
        private void OnSearchTextChanged(string text)
        {
            if (_query != null && LogSearch.Normalize(text) == null) Search(null);
        }

        /// <summary>
        /// 검색어로 다시 조회한다(C12) — 서버 log_query에 q(부분 일치)를 실어 결과만 받고, 받은 목록·실시간 푸시도 같은 규칙으로 거른다
        /// (q를 모르는 구버전 서버여도 결과만 보이게). 결과의 일치 부분은 강조한다. null·빈 말이면 전체 목록. 같은 검색어면 다시 묻지 않는다.
        /// </summary>
        public void Search(string raw)
        {
            var q = LogSearch.Normalize(raw);
            if (q == _query) return;
            _query = q;
            if (_logsOpen) LoadFromServer();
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
        /// 툴바 [전체 삭제] — 확인 카드를 전체 삭제 문구로 띄운다("이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다", C5).
        /// </summary>
        public void AlertDisplay()
        {
            // 캐릭터가 답하는 중이면 카드를 열지 않고 안내만 — 그때 보낸 삭제는 10초 뒤 "지우지 못했어요"가 뜬 다음 서버가 실제로 지웠다(점검 2026-11-17 K-1).
            // 예시 대화(-logsample)는 서버로 가지 않으니 막지 않는다(카드 촬영).
            if (!_sampleMode && RefuseIfServerBusy()) return;
            _deletePrompt.BeginAll();
            _deleteTarget = null;
            ShowDeleteConfirm();
        }

        #endregion
    }
}
