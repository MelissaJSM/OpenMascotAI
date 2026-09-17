// ──────────────────────────────────────────────────────────────────────────────
// GUI/InputHandler.cs
// TMP_InputField 묶음(UISettingEnums.InputEnum 인덱스)의 입력 처리 — 채팅 전송(엔터 원시 폴링 + onEndEdit),
// 비밀번호/서버 설정 그룹의 Tab 이동, 잠금 입력창의 한글·공백 차단, IME 잠금(LateUpdate).
// 씬 UnityEvent(OnClickSendButton·LockOfKorean·IMEController)와 GameManager.InputHandler로 진입한다.
// 서버 IP/포트 표시 갱신(SetserverIP/SetserverPort)은 SaveController 로드 경로가 부른다.
// EN: Handles the scene's TMP_InputFields — chat submit (raw Enter polling + onEndEdit), Tab focus
//     cycling within password/server groups, Korean/space blocking for password fields, and IME lock.
//     Entered from scene UnityEvents and GameManager.InputHandler.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using System.Text.RegularExpressions;
using OpenMascotAI.Live2D;
using TMPro;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Lock;
namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 사용자 입력(InputField)을 관리하고 처리하는 핸들러 클래스입니다.
    /// 텍스트 입력, 포커스 관리, IME 제어, 서버 설정 값 반영 등을 담당합니다.
    /// </summary>
    public class InputHandler : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>InputEnum 인덱스 순서의 입력 필드 배열. 결번 슬롯(8·13)은 null이므로 소비자는 널 가드 필수.</summary>
        [Tooltip("관리할 TMP_InputField 리스트 (UISettingEnums.InputEnum 순서와 일치해야 함)")]
        [SerializeField] private List<TMP_InputField> inputs; 
        /// <summary>입력 필드 목록(InputEnum 인덱스).</summary>
        public List<TMP_InputField> Inputs => inputs;

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 현재 텍스트 입력 중인지 여부 (포커스 상태이거나 텍스트가 있는 경우)
        /// </summary>
        public bool IsInputText { get; private set; }

        /// <summary>
        /// IME(입력기) 잠금 여부 설정
        /// </summary>
        public bool IsLockIME
        {
            set => _isLockIme = value;
        }

        #endregion

        #region Private Fields (비공개 필드)

        private bool _isFocused;          // 채팅 입력창 포커스 여부(onSelect/onDeselect)
        private string _currentText = ""; // 채팅 입력창 현재 텍스트(onValueChanged 미러)
        private bool _isLockIme;          // true면 LateUpdate가 IME를 Off로 강제(비밀번호 입력창)

        // 정규식 (한글, 공백)
        private static readonly Regex KoreanRegex = new Regex(@"[가-힣ㄱ-ㅎㅏ-ㅣ]", RegexOptions.Compiled);   // loc-ignore — 한글 입력 감지 정규식
        private static readonly Regex SpaceRegex = new Regex(@"\s");
        
        // Enum 범위 캐싱 (탭 이동 로직용)
        private readonly int _pStart = (int)UISettingEnums.InputEnum.OldPassword;
        private readonly int _pEnd   = (int)UISettingEnums.InputEnum.NewPasswordCheck; 
        private readonly int _sStart = (int)UISettingEnums.InputEnum.ServerIP;
        private readonly int _sEnd   = (int)UISettingEnums.InputEnum.SqlPort;          

        // 매니저 참조 (Awake에서 GameManager.Instance로 취득 — _inputHandler는 씬에 배선된 자기 자신)
        private InputHandler _inputHandler;
        private SettingController _settingController;
        private ServerClient _serverClient;
        private PanelManager _panelManager;
        private LockController _lockController;

        private EmotialController _emotialController;
        // RAG 관련 필드 제거됨
        // private KeywordExtractorOnnx _keywordExtractorOnnx;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager(실행 순서 -1000)의 Awake가 끝난 뒤 매니저 참조를 캐시한다.</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _inputHandler = GameManager.Instance.InputHandler;
            _settingController = GameManager.Instance.SettingController;
            _serverClient = GameManager.Instance.ServerClient;
            _panelManager = GameManager.Instance.PanelManager;
            _lockController = GameManager.Instance.LockController;
            _emotialController = GameManager.Instance.EmotialController;
            // RAG 관련 필드 제거됨
            // _keywordExtractorOnnx = GameManager.Instance.KeywordExtractorOnnx;
        }

        /// <summary>모든 입력 필드의 onEndEdit에 HandleInput을, 채팅 입력창에는 포커스/텍스트 변경 리스너를 붙인다(자기 리스너만 갈아 끼움).</summary>
        private void Start()
        {
            // 모든 InputField에 엔터키 이벤트 연결
            foreach (var field in _inputHandler.Inputs)
            {
                if (field != null)
                {
                    // 설정 재구축(Stage 3): RemoveAllListeners는 **런타임 리스너 전부**를 지운다 —
                    // GameManager(실행 순서 -1000).Start가 부트스트랩에서 설정 바인딩을 이미
                    // 달아둔 뒤라, 통째로 지우면 UserName·서버IP/포트 바인딩이 죽는다.
                    // 중복 등록 방지라는 원래 목적은 자기 리스너만 떼면 충분하다.
                    field.onEndEdit.RemoveListener(HandleInput);
                    field.onEndEdit.AddListener(HandleInput);
                }
            }       
            
            // 메인 채팅 입력창 이벤트 연결
            var input = _inputHandler.Inputs[(int)UISettingEnums.InputEnum.InputField];
            input.onSelect.AddListener(OnFocusIn);
            input.onDeselect.AddListener(OnFocusOut);
            input.onValueChanged.AddListener(OnTextChanged);

            // RAG 버튼 초기화 (삭제됨)
            // _settingController.OnClickRAG(false);
        }

        /// <summary>
        /// 매 프레임 키 폴링(Input System): Tab이면 비밀번호/서버 그룹 안에서 다음 필드로 포커스 이동,
        /// Enter이면 채팅 입력창이 선택돼 있을 때 원시 경로로 전송한다(IME 조합 중 onEndEdit 누락 보완).
        /// </summary>
        private void Update()
        {
            // 탭 키를 이용한 InputField 포커스 이동 처리
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                var inputField = EventSystem.current.currentSelectedGameObject?.GetComponent<TMP_InputField>();
                if (inputField == null) return;
                int index = inputs.IndexOf(inputField);
                
                // 비밀번호 입력 그룹 또는 서버 설정 그룹 내에서 탭 이동
                if (InRangeTab(index, _pStart, _pEnd) || InRangeTab(index, _sStart, _sEnd))
                {
                    int next = index + 1;
                    if (next >= _inputHandler.inputs.Count) return; 

                    var nextField = _inputHandler.inputs[next];
                    if (nextField != null)
                    {
                        nextField.Select();
                        nextField.ActivateInputField();
                    }
                }
            }
            else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DebugLog.Verbose($"esc 키 감지");
            }

            // 채팅 입력창에서 엔터키가 눌렸을 때 처리 — 메인 엔터도 원시 폴링으로 잡는다.
            // TMP의 submit(onEndEdit) 경로는 한글 IME 조합 중이면 엔터가 조합 확정에
            // 소비되어 도달하지 않는다. 원시 키 상태는 IME와 무관하게 감지되고,
            // TMP 경로와 같은 프레임에 겹쳐도 ProcessInput이 입력창을 비우고 포커스를
            // 해제하므로(빈 문자열은 미전송) 이중 전송은 없다 — 숫자패드 엔터와 동일 구조.
            if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                var currentObj = EventSystem.current.currentSelectedGameObject;
                var chatInput = inputs[(int)UISettingEnums.InputEnum.InputField];

                if (chatInput != null && currentObj == chatInput.gameObject)
                {
                    GameManager.Instance.StreamingSampleMic?.SuppressListening();
                    ProcessInput(chatInput.text);
                }
            }
        }
        
        /// <summary>IME 잠금 상태를 엔진 IME 모드에 강제한다 — TMP가 포커스 전환 때 되돌린 값도 다음 프레임에 다시 잡는다.</summary>
        void LateUpdate()
        {
            // IME 모드 제어 (Legacy Input System 사용)
            // _isLockIme가 true이면 IME를 꺼서 한글 입력을 막거나 영문 전용으로 설정.
            // 엔진의 현재값과 다를 때만 대입 — 매 프레임 네이티브 setter 호출 제거. "마지막 대입값"이 아니라
            // 현재값과 비교하는 이유: TMP_InputField가 포커스 진입/해제 시 On/Auto로 되돌리므로(ActivateInputField/
            // DeactivateInputField) 그 경우에도 잠금 모드가 다시 강제되어야 기존 동작과 같다.
            var want = _isLockIme ? IMECompositionMode.Off : IMECompositionMode.On;
            if (Input.imeCompositionMode != want) Input.imeCompositionMode = want;
        }

        /// <summary>채팅 입력창 리스너를 떼고 IME 모드를 Auto로 되돌린다(씬 전환·종료).</summary>
        private void OnDestroy()
        {
            // 이벤트 리스너 해제 및 리소스 정리
            var input = _inputHandler.Inputs[(int)UISettingEnums.InputEnum.InputField];

            if (input != null)
            {
                input.onEndEdit.RemoveAllListeners();
                input.onSelect.RemoveListener(OnFocusIn);
                input.onDeselect.RemoveListener(OnFocusOut);
                input.onValueChanged.RemoveListener(OnTextChanged);
            }
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)

            _isLockIme = false;
            Input.imeCompositionMode = IMECompositionMode.Auto;
        }

        #endregion

        #region Input Handling (입력 처리)
        
        
        /// <summary>
        /// 채팅을 수동으로 버튼전송할때 사용합니다.
        /// </summary>
        // 버튼 클릭 시 호출할 함수 (인스펙터 연결용)
        public void OnClickSendButton()
        {
            // 1. 우리가 관리하는 InputField 리스트에서 '채팅 입력창'을 가져옵니다.
            // (UISettingEnums.InputEnum.InputField는 0번 인덱스일 것입니다.)
            var chatInput = inputs[(int)UISettingEnums.InputEnum.InputField];

            // 2. 그 입력창의 현재 텍스트(.text)를 직접 꺼내옵니다.
            string textToSend = chatInput.text;

            // 3. 기존에 있던 전송 로직(ProcessInput)에 텍스트를 넘겨줍니다.
            ProcessInput(textToSend);
    
            // (선택사항) 전송 후 채팅창 비우기 등을 원하면 여기서 추가 처리
            // ProcessInput 내부에서 이미 초기화 로직이 있다면 생략 가능
        }
        
        

        /// <summary>
        /// InputField 입력 종료(엔터키 등) 시 호출되는 메서드입니다.
        /// 각 입력 필드의 역할에 따라 적절한 로직을 수행합니다.
        /// </summary>
        private void HandleInput(string inputValue)
        {
            var inputField = EventSystem.current.currentSelectedGameObject?.GetComponent<TMP_InputField>();
            if (inputField == null) return;
            int index = Inputs.IndexOf(inputField);
            
            // 엔터키 입력 시에만 동작
            if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                if (index == (int)UISettingEnums.InputEnum.LockPasswordInput)
                {
                    _lockController.UnlockController(); // 잠금 해제 시도
                }
                else if (index == (int)UISettingEnums.InputEnum.InputField)
                {
                    GameManager.Instance.StreamingSampleMic?.SuppressListening(); // 음성 인식 일시 중지
                    ProcessInput(inputValue);       // 채팅 메시지 전송
                }
                else if (InRangeEnter(index, UISettingEnums.InputEnum.OldPassword, UISettingEnums.InputEnum.NewPasswordCheck))
                {
                    _lockController.LockPasswordChanger(); // 비밀번호 변경 시도
                }
            }
        }

        /// <summary>
        /// 채팅 입력값을 처리하여 서버로 전송합니다.
        /// RAG 기능이 서버 내부 로직으로 통합되어, 이제는 단순히 메시지만 전송합니다.
        /// </summary>
        public void ProcessInput(string input)
        {
            // 안전성 체크
            if (this == null || gameObject == null) return;
            if (_settingController == null || _panelManager == null || _serverClient == null) return;

            // 잠금 화면이 아니고 설정창이 닫혀있을 때만 처리
            var lockPanel = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel];
            if (lockPanel == null || lockPanel.gameObject == null) return;

            if (!_settingController.SettingsOpen && !lockPanel.gameObject.activeSelf)
            {
                DebugLog.Verbose($"처리된 값: {input}");

                // 자비스 확인 대기 중 "응/아니" 같은 짧은 답은 채팅이 아니라 확인 응답으로 소비한다(스펙 §5).
                var jarvis = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
                if (jarvis != null && jarvis.TryAnswerPendingConfirm(input)) { ClearInputField(); return; }

                if (!string.IsNullOrEmpty(input))
                {
                    // RAG 분기 로직 제거됨 -> 무조건 일반 메시지 전송
                    _serverClient.SendMessageToServer(input, RuntimeState.IsThink);
                }
            }

            ClearInputField();
        }

        /// <summary>채팅 입력 필드를 비우고 포커스를 해제합니다.</summary>
        private void ClearInputField()
        {
            // 입력 필드 초기화
            if (_inputHandler != null && _inputHandler.Inputs is { Count: > (int)UISettingEnums.InputEnum.InputField })
            {
                var inputField = _inputHandler.Inputs[(int)UISettingEnums.InputEnum.InputField];
                if (inputField != null)
                {
                    inputField.text = null;
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }
        }

        #endregion

        #region Focus & Condition Checks (포커스 및 상태 확인)

        /// <summary>채팅 입력창 onSelect — 포커스 표식을 켜고 IsInputText를 다시 판정한다.</summary>
        private void OnFocusIn(string _)
        {
            _isFocused = true;
            CheckConditions();
        }

        /// <summary>채팅 입력창 onDeselect — 포커스 표식을 끄고 IsInputText를 다시 판정한다.</summary>
        private void OnFocusOut(string _)
        {
            _isFocused = false;
            CheckConditions();
        }

        /// <summary>채팅 입력창 onValueChanged — 현재 텍스트를 미러하고 IsInputText를 다시 판정한다.</summary>
        void OnTextChanged(string text)
        {
            _currentText = text;
            CheckConditions();
        }

        /// <summary>
        /// 현재 입력 상태(IsInputText)를 갱신합니다.
        /// </summary>
        void CheckConditions()
        {
            bool hasText = !string.IsNullOrEmpty(_currentText);
            bool next = _isFocused || hasText;
            // 키 입력마다 호출되므로 상태가 실제로 바뀔 때만 기록한다(디버그 버퍼 도배 방지)
            if (next != IsInputText)
                DebugLog.Verbose(_isFocused
                    ? (hasText ? "포커스 O + 텍스트 있음" : "포커스 O + 텍스트 없음")
                    : (hasText ? "포커스 X + 텍스트 있음" : "포커스 없음"));
            IsInputText = next;
        }

        #endregion

        #region Setting Data Binding (설정 데이터 바인딩)

        // 각 설정 항목별 UI 값 적용 및 로드 메서드들

        // 설정 재구축(Stage 4): 저장 방향(isApply=true)은 ServerIP/ServerPort/UserName 바인딩이
        // onEndEdit에서 이미 Draft(SettingsService.Active)에 직접 쓰므로 여기서의 재기록은 완전히
        // 중복이다 — 제거했다. 표시 갱신(isApply=false, Current → 입력창 반영)만 남긴다.
        // 값 확정(Draft→Current 승격 + 저장)은 SettingController.ServerSettingApply(true)가 재접속
        // 직전에 수행한다 — ServerClient가 Current.server를 읽으므로, 이 승격 없이는
        // '서버 적용' 버튼이 옛 주소로 조용히 재접속하는 결함이 생긴다.

        /// <summary>서버 IP 입력창 표시 갱신(isApply=false일 때 Current → 입력창). 저장 방향은 바인딩이 맡으므로 isApply=true는 no-op.</summary>
        public void SetserverIP(bool isApply)
        {
            if (!isApply)
            {
                _inputHandler.Inputs[(int)UISettingEnums.InputEnum.ServerIP].text = S.Current.server.ip;
            }
        }

        // MySQL 접속 정보 setter 5종(SetMysqlIP/SetdatabaseName/SetsqlUserName/SetsqlPassword/SetsqlPort)은
        // MySQL 직접 접근 제거(2026-08-07)로 삭제됨 — 설정 화면 UI 오브젝트는 방치, 기능 배선만 소멸

        /// <summary>서버 포트 입력창 표시 갱신(isApply=false일 때 Current → 입력창). isApply=true는 no-op(바인딩이 저장).</summary>
        public void SetserverPort(bool isApply)
        {
            if (!isApply)
            {
                _inputHandler.Inputs[(int)UISettingEnums.InputEnum.ServerPort].text = S.Current.server.port;
            }
        }


        
        #endregion

        #region Input Validation & Control (입력 검증 및 제어)

        /// <summary>
        /// 한글 입력 및 공백 입력을 제어합니다. (비밀번호 입력창 등에서 사용)
        /// </summary>
        public void LockOfKorean(TMP_InputField inputField)
        {
            string inputText = inputField.text;

            // 공백 제거 처리
            SpaceLock(inputField);

            // 한글이나 공백이 없고 엔터키가 눌리지 않은 경우 경고 메시지 숨김
            if (!KoreanRegex.IsMatch(inputText) && !SpaceRegex.IsMatch(inputText) && !(Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)))
            {
                if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].activeSelf)
                {
                    _lockController.UnlockAnnouncementObject.SetActive(false);
                    _lockController.UnlockAnnouncementObject.GetComponent<TMP_Text>().text = null;
                }
                else
                {
                    _lockController.PasswordCheckAnnouncement.SetActive(false);
                    _lockController.PasswordCheckAnnouncement.GetComponent<TMP_Text>().text = null;
                }
            }
        }

        /// <summary>
        /// 입력 필드에서 공백을 제거합니다.
        /// </summary>
        public void SpaceLock(TMP_InputField inputField)
        {
            string inputText = inputField.text;
            if (SpaceRegex.IsMatch(inputText))
            {
                if (inputField.text == " ")
                {
                    DebugLog.Verbose("공백상태에서 띄어쓰기가 입력됨");
                    inputField.SetTextWithoutNotify(null);
                }
                else
                {
                    DebugLog.Verbose("텍스트 입력 상태에서 띄어쓰기가 입력됨");
                    inputField.SetTextWithoutNotify(SpaceRegex.Replace(inputText, ""));
                }
            }
        }

        /// <summary>
        /// 포커스 여부에 따라 IME 모드를 제어합니다.
        /// </summary>
        public void IMEController(bool isFocused)
        {
            DebugLog.Verbose($"ime 차단 시작 : {isFocused}");
            _isLockIme = isFocused;
        }

        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>인덱스가 [start, endExclusive) 안인지 — Tab 이동 그룹 판정용(마지막 필드에서는 다음으로 넘어가지 않는다).</summary>
        private bool InRangeTab(int i, int start, int endExclusive) => i >= start && i < endExclusive;
        
        /// <summary>인덱스가 enum 범위 [start, endExclusive) 안인지 — 엔터 처리 그룹 판정용.</summary>
        private bool InRangeEnter(int value, UISettingEnums.InputEnum start, UISettingEnums.InputEnum endExclusive)
        {
            return value >= (int)start && value < (int)endExclusive;
        }

        #endregion
    }
}