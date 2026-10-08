// ──────────────────────────────────────────────────────────────────────────────
// GUI/InputHandler.cs
// TMP_InputField 묶음(UISettingEnums.InputEnum 인덱스)의 입력 처리 — 채팅 전송(엔터 원시 폴링 + onEndEdit, 판정은 Layout/ChatSendRules:
// 보내지 못하면 글을 남기고 사유를 안내, C2), 채팅 입력창 안내 문구(placeholder) 런타임 생성,
// 보낸 다음 프레임에 입력창 다시 켜기·↑/↓로 보낸 글 불러오기·Esc가 쓰던 글을 지우지 않게(C13 — 판정은 Layout/ChatInputActivity·ChatInputHistory),
// 비밀번호/서버 설정 그룹의 Tab 이동·Enter 제출(묶음 판정은 Layout/FieldGroupKeys), 잠금 입력창의 한글·공백 차단, IME 잠금(LateUpdate).
// 씬 UnityEvent(OnClickSendButton·LockOfKorean·IMEController)와 GameManager.InputHandler로 진입한다.
// 서버 IP/포트 표시 갱신(SetserverIP/SetserverPort)은 SaveController 로드 경로가 부른다.
// EN: Handles the scene's TMP_InputFields — chat submit (raw Enter polling + onEndEdit; refused sends keep the text and
//     explain why), the runtime chat placeholder, Tab focus cycling within password/server groups, Korean/space blocking
//     for password fields, and IME lock.
//     Entered from scene UnityEvents and GameManager.InputHandler.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using System.Text.RegularExpressions;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using TMPro;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Localization;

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
        /// 입력창을 "조작 중"인가 — 글(조합 중 글자 포함)이 있거나, 포커스가 있고 마지막 입력 뒤 10초 안(C13, Layout/ChatInputActivity).
        /// 보낸 뒤에도 입력창에 포커스를 남기므로 포커스만으로 판정하면 리얼톡 관찰(DesktopObserver)이 계속 쉬고 입력창 자동 숨김이 풀린다.
        /// </summary>
        public bool IsInputText => ChatInputActivity.IsActive(_isFocused, HasChatText(), Time.unscaledTime - _lastEditTime);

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
        private int _typedSubmitFrame = -1; // 키보드 전송을 마지막으로 처리한 프레임 — 같은 Enter가 두 경로로 들어와도 한 번만(K6 검토)
        private float _lastEditTime = float.NegativeInfinity;   // 채팅 입력창에 마지막으로 입력(글자·포커스 진입·불러오기)한 시각 — 조작 중 판정(C13)
        private readonly ChatInputHistory _history = new ChatInputHistory();   // ↑/↓로 불러올 보낸 글(최근 20개, 메모리만 — C13)
        private int _historyKey;            // 이번 프레임에 누른 ↑(-1)/↓(+1) — LateUpdate가 TMP의 캐럿 이동 뒤에 글을 바꾼다
        private bool _applyingHistory;      // 불러온 글을 넣는 중 — onValueChanged가 "사용자가 고치기 시작함"으로 보지 않게
        private Coroutine _reactivate;      // 보낸 다음 프레임에 입력창을 다시 켜는 코루틴(중복 방지)

        // 정규식 (한글, 공백)
        private static readonly Regex KoreanRegex = new Regex(@"[가-힣ㄱ-ㅎㅏ-ㅣ]", RegexOptions.Compiled);   // loc-ignore — 한글 입력 감지 정규식
        private static readonly Regex SpaceRegex = new Regex(@"\s");
        
        // 입력칸 묶음의 두 끝 인덱스(둘 다 묶음 안) — Tab 이동·Enter 제출 판정(FieldGroupKeys)용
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
            EnsureChatPlaceholder(input);
            // Esc는 창·말풍선을 닫는 키다(C13, EscapeKeyRouter) — TMP 기본값(Esc = 포커스를 얻을 때의 글로 되돌림)이면 쓰던 글이 지워진다.
            input.restoreOriginalTextOnEscape = false;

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
                
                // 비밀번호 입력 그룹 또는 서버 설정 그룹 내에서 탭 이동(각 묶음의 마지막 칸에서는 멈춘다)
                if (FieldGroupKeys.TabMovesNext(index, _pStart, _pEnd) || FieldGroupKeys.TabMovesNext(index, _sStart, _sEnd))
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
                DebugLog.Verbose($"esc 키 감지");   // 창·말풍선 닫기는 GUI/Widgets/EscapeKeyRouter(C13)
            }

            // ↑/↓ — 채팅 입력창에 포커스가 있을 때 보낸 글 불러오기(C13). 한 줄 입력창이라 TMP에서는 캐럿을 처음/끝으로 옮길 뿐이다 —
            // 그 이동이 끝난 뒤(LateUpdate) 글을 바꾸고 캐럿을 끝에 둔다.
            if (Keyboard.current != null)
            {
                var chat = inputs[(int)UISettingEnums.InputEnum.InputField];
                if (chat != null && chat.isFocused)
                {
                    if (Keyboard.current.upArrowKey.wasPressedThisFrame) _historyKey = -1;
                    else if (Keyboard.current.downArrowKey.wasPressedThisFrame) _historyKey = 1;
                }
            }

            // 채팅 입력창에서 엔터키가 눌렸을 때 처리 — 메인 엔터도 원시 폴링으로 잡는다.
            // TMP의 submit(onEndEdit) 경로는 한글 IME 조합 중이면 엔터가 조합 확정에
            // 소비되어 도달하지 않는다. 원시 키 상태는 IME와 무관하게 감지된다 — 숫자패드 엔터와 동일 구조.
            // 같은 Enter가 TMP 경로(HandleInput)로도 같은 프레임에 들어올 수 있다. 막힌 전송은 글이 입력창에 남아
            // 두 번째 호출이 같은 안내를 또 띄웠으므로, ProcessInput이 키보드 입력을 프레임당 한 번만 처리한다(K6 검토).
            if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                var currentObj = EventSystem.current.currentSelectedGameObject;
                var chatInput = inputs[(int)UISettingEnums.InputEnum.InputField];

                // 마이크 억제는 실제로 보낼 때만 한다(ProcessInput 안) — 빈 Enter·막힌 전송이 마이크를 억제한 채 묶어 두지 않게(C2).
                if (chatInput != null && currentObj == chatInput.gameObject)
                    ProcessInput(chatInput.text);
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

            if (_historyKey != 0) ApplyHistoryKey();
        }

        /// <summary>
        /// ↑/↓로 보낸 글 불러오기(C13) — ↑는 한 칸 더 옛 글(처음 누를 때 쓰던 글을 기억), ↓는 한 칸 더 최근 글, 최근을 지나면 쓰던 글로 돌아온다.
        /// 글을 넣는 동안은 onValueChanged가 탐색을 끝내지 않게 막고, 캐럿을 글 끝에 둔다. 기록이 없으면 아무것도 바꾸지 않는다.
        /// </summary>
        void ApplyHistoryKey()
        {
            int key = _historyKey;
            _historyKey = 0;
            var chat = inputs[(int)UISettingEnums.InputEnum.InputField];
            if (chat == null || !chat.isFocused) return;
            var text = key < 0 ? _history.Older(chat.text) : _history.Newer();
            if (text == null) return;
            _applyingHistory = true;
            try { chat.text = text; }
            finally { _applyingHistory = false; }
            chat.MoveTextEnd(false);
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
                    ProcessInput(inputValue);       // 채팅 메시지 전송(음성 인식 억제는 실제로 보낼 때 ProcessInput이 한다)
                }
                else if (FieldGroupKeys.EnterSubmits(index, _pStart, _pEnd))
                {
                    // 마지막 칸("새 비밀번호 확인") 포함 — Tab 판정과 같은 "끝 제외" 범위를 쓰던 때는 그 칸의 Enter가 죽어 있었다(D35).
                    _lockController.LockPasswordChanger(); // 비밀번호 변경 시도
                }
            }
        }

        /// <summary>
        /// 채팅 입력값을 처리하여 서버로 전송합니다.
        /// RAG 기능이 서버 내부 로직으로 통합되어, 이제는 단순히 메시지만 전송합니다.
        /// </summary>
        public void ProcessInput(string input) => ProcessInput(input, false);

        /// <summary>
        /// fromVoice=true면 음성 인식으로 들어온 발화 — 자비스 고위험 확인의 음성 답 제한(부록 S6)에 쓰인다.
        /// 판정은 ChatSendRules(빈 글 &gt; 입력창 숨김 &gt; 잠금 &gt; 설정창 &gt; 미연결). 보내지 못하면 입력창의 글을 그대로 두고 사유를 안내한다(C2) —
        /// 전에는 잠금·설정창·미연결이어도 입력창을 무조건 비워 쓴 글이 사라졌다. 입력창은 실제로 보냈거나 확인 답으로 쓰였을 때만 비우고,
        /// 음성 발화(fromVoice)는 입력창에서 온 글이 아니라 입력창을 건드리지 않는다(쓰던 글이 지워지지 않게).
        /// </summary>
        public void ProcessInput(string input, bool fromVoice)
        {
            // 안전성 체크
            if (this == null || gameObject == null) return;
            if (_settingController == null || _panelManager == null || _serverClient == null) return;

            var lockPanel = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel];
            if (lockPanel == null || lockPanel.gameObject == null) return;

            var verdict = ChatSendRules.Decide(input, fromVoice,
                inputHidden: S.Current != null && ChatInputModeModel.IsHidden(S.Current.chat.iconFade),
                locked: lockPanel.gameObject.activeSelf,
                settingsOpen: _settingController.SettingsOpen,
                connected: _serverClient.IsConnected);

            // 키보드 입력은 프레임당 한 번 — 같은 Enter가 원시 키 폴링(Update)과 TMP onEndEdit(HandleInput)로 두 번 들어온다.
            // 보낸 경우엔 입력창이 비워져 두 번째가 빈 글로 끝났지만, 막힌 전송은 글이 남아 안내가 두 번 떴다(K6 검토).
            // 빈 글은 아무 일도 하지 않으므로 세지 않는다(같은 프레임의 다른 경로가 글을 들고 오면 그쪽이 처리한다).
            if (!fromVoice && verdict != ChatSendVerdict.Empty)
            {
                if (Time.frameCount == _typedSubmitFrame) return;
                _typedSubmitFrame = Time.frameCount;
            }

            // 빈 글·입력창 숨김·잠금·설정창 — 자비스 확인 답으로도 쓰지 않는다(기존과 같다). 글은 남긴다.
            if (verdict == ChatSendVerdict.Empty || verdict == ChatSendVerdict.InputHidden
                || verdict == ChatSendVerdict.Locked || verdict == ChatSendVerdict.SettingsOpen)
            {
                RefuseSend(verdict, fromVoice);
                return;
            }

            DebugLog.Verbose($"처리된 값: {input}");

            // 자비스 확인 대기 중 "응/아니" 같은 짧은 답은 채팅이 아니라 확인 응답으로 소비한다(스펙 §5) — 확인은 연결 중에만 떠 있다.
            var jarvis = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
            if (jarvis != null && jarvis.TryAnswerPendingConfirm(input, fromVoice))
            {
                SuppressMicForTyped(fromVoice);
                if (!fromVoice) ClearInputField();
                return;
            }

            if (verdict == ChatSendVerdict.Offline)
            {
                RefuseSend(verdict, fromVoice);
                return;
            }

            // 보낸다 — 키보드 전송은 응답을 듣지 않게 바로 앞에서 억제한다(음성 발화는 파이프라인이 이미 억제했다).
            SuppressMicForTyped(fromVoice);
            _serverClient.SendMessageToServer(input, RuntimeState.IsThink);
            if (!fromVoice) _history.Push(input);   // ↑로 다시 불러올 수 있게(C13) — 음성 발화는 입력창에서 온 글이 아니라 넣지 않는다
            if (!fromVoice && ChatSendRules.ClearsInput(verdict)) ClearInputField();
        }

        /// <summary>키보드로 보낸 글이면 음성 인식을 억제한다 — 응답(목소리)을 다시 듣지 않게. 음성 발화는 파이프라인이 전송 직전에 이미 억제했다.</summary>
        private static void SuppressMicForTyped(bool fromVoice)
        {
            if (!fromVoice) GameManager.Instance?.StreamingSampleMic?.SuppressListening();
        }

        /// <summary>
        /// 보내지 못한 전송 — 글은 입력창에 남기고 사유를 알린다(C2). 잠금 중이면 말풍선이 잠금 화면 아래라 잠금 화면의 안내 줄에,
        /// 그 밖은 짧은 말풍선(AnnounceText — 말하는 중이면 생략)으로. 음성 발화였으면 파이프라인이 걸어 둔 억제를 풀어 다음 말을 듣게 한다.
        /// </summary>
        private void RefuseSend(ChatSendVerdict verdict, bool fromVoice)
        {
            if (fromVoice) GameManager.Instance?.StreamingSampleMic?.ResumeListening();
            var notice = ChatSendRules.Notice(verdict);
            if (string.IsNullOrEmpty(notice)) return;
            DebugLog.Verbose($"[Input] 전송 안 함({verdict}) — 글은 입력창에 남김");
            if (verdict == ChatSendVerdict.Locked)
            {
                if (_lockController != null) _lockController.ShowLockNotice(notice);
                return;
            }
            var am = GameManager.Instance != null ? GameManager.Instance.ActionManager : null;
            if (am != null) am.AnnounceText(notice);
        }

        /// <summary>
        /// 채팅 입력 필드를 비우고 포커스를 해제한 뒤 다음 프레임에 다시 켠다 — 실제로 보냈거나 확인 답으로 쓰였을 때만 부른다.
        /// 예전엔 보낼 때마다 포커스가 풀려 한 마디마다 입력창을 다시 눌러야 했다(C13). 다시 켠 입력창은 비어 있으므로 10초 뒤에는
        /// "조작 중"이 아니게 된다(IsInputText — 리얼톡 관찰·입력창 자동 숨김이 막히지 않는다).
        /// </summary>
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
                    if (_reactivate != null) StopCoroutine(_reactivate);
                    _reactivate = StartCoroutine(ReactivateNextFrame(inputField));
                }
            }
        }

        /// <summary>
        /// 다음 프레임에 입력창을 다시 선택·활성화한다 — TMP가 Enter를 처리하며 입력창을 끄는 일이 이번 프레임에 끝난 뒤여야 다시 켜진다.
        /// 입력창이 꺼졌거나(입력창 숨김) 잠금·설정창이 그사이 열렸으면 켜지 않는다.
        /// </summary>
        private System.Collections.IEnumerator ReactivateNextFrame(TMP_InputField inputField)
        {
            yield return null;
            _reactivate = null;
            if (inputField == null || !inputField.gameObject.activeInHierarchy || !inputField.interactable) yield break;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            if (lockPanel != null && lockPanel.activeSelf) yield break;
            if (_settingController != null && _settingController.SettingsOpen) yield break;
            inputField.Select();
            inputField.ActivateInputField();
        }

        /// <summary>채팅 입력창 안내 문구 오브젝트 이름(런타임 생성).</summary>
        private const string ChatPlaceholderName = "Placeholder";

        /// <summary>
        /// 채팅 입력창 안내 문구(placeholder)를 런타임에 만든다(C2) — 씬의 입력창은 placeholder가 비어 있어(m_Placeholder 0) 처음 보는 사람에게
        /// 빈 검은 상자였다. 입력 글자(Text)와 같은 영역(Text Area, RectMask2D 안)에 반투명 보조색 TMP를 두고 TMP_InputField.placeholder로 건다 —
        /// 표시·숨김은 TMP가 입력 글(조합 중 글자 포함)이 비었는지로 정한다. placeholder는 TMP_InputField.text에 들어가지 않으므로
        /// "글자가 있으면 입력창을 숨기지 않는" 판정(IconVisibilityController.HoldInput)에 끼지 않는다. 클릭을 막지 않게 raycastTarget은 끈다.
        /// 이미 있으면(재기동·베이크) 건드리지 않는다.
        /// </summary>
        private static void EnsureChatPlaceholder(TMP_InputField input)
        {
            if (input == null || input.placeholder != null) return;
            var text = input.textComponent;
            if (text == null || text.rectTransform.parent == null) return;

            var go = new GameObject(ChatPlaceholderName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            var src = text.rectTransform;
            rt.SetParent(src.parent, false);
            rt.SetSiblingIndex(src.GetSiblingIndex());   // 입력 글자보다 먼저 그린다(겹쳐도 글자가 위)
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = src.pivot;
            rt.offsetMin = src.offsetMin;
            rt.offsetMax = src.offsetMax;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = text.font;
            tmp.fontSharedMaterial = text.fontSharedMaterial;
            tmp.fontSize = UiTheme.FontBody;
            var hint = UiTheme.TextSecondary;
            hint.a = 0.75f;
            tmp.color = hint;
            tmp.alignment = TextAlignmentOptions.Left;   // 입력 글자와 같은 세로 가운데·왼쪽
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.text = Loc.T("메시지 입력 · Enter로 전송");
            input.placeholder = tmp;
            input.ForceLabelUpdate();   // 이미 글이 있으면 바로 숨긴다 — 표시 여부는 TMP가 입력 글로 정한다
        }

        #endregion

        #region Focus & Condition Checks (포커스 및 상태 확인)

        /// <summary>채팅 입력창 onSelect — 포커스 표식을 켜고 입력 시각을 갱신한다(포커스 진입도 "입력"이다 — C13).</summary>
        private void OnFocusIn(string _)
        {
            _isFocused = true;
            _lastEditTime = Time.unscaledTime;
            CheckConditions();
        }

        /// <summary>채팅 입력창 onDeselect — 포커스 표식을 끄고 IsInputText를 다시 판정한다.</summary>
        private void OnFocusOut(string _)
        {
            _isFocused = false;
            CheckConditions();
        }

        /// <summary>채팅 입력창 onValueChanged — 현재 텍스트를 미러하고 입력 시각을 갱신한다. 사용자가 고친 것이면 ↑/↓ 탐색을 끝낸다(C13).</summary>
        void OnTextChanged(string text)
        {
            _currentText = text;
            _lastEditTime = Time.unscaledTime;
            if (!_applyingHistory) _history.ResetBrowse();
            CheckConditions();
        }

        /// <summary>입력창에 글이 있는가 — 한글 조합 중인 글자(아직 text에 들어가지 않은 것)도 친다.</summary>
        bool HasChatText()
            => !string.IsNullOrEmpty(_currentText) || (_isFocused && !string.IsNullOrEmpty(Input.compositionString));

        // 직전에 기록한 포커스·글 상태 — 바뀔 때만 디버그 로그를 남긴다(키 입력마다 불린다).
        bool _loggedFocus, _loggedText;

        /// <summary>포커스·글 상태가 바뀌면 디버그 로그를 남긴다(판정 자체는 IsInputText가 그때그때 한다).</summary>
        void CheckConditions()
        {
            bool hasText = !string.IsNullOrEmpty(_currentText);
            if (hasText == _loggedText && _isFocused == _loggedFocus) return;
            _loggedText = hasText;
            _loggedFocus = _isFocused;
            DebugLog.Verbose(_isFocused
                ? (hasText ? "포커스 O + 텍스트 있음" : "포커스 O + 텍스트 없음")
                : (hasText ? "포커스 X + 텍스트 있음" : "포커스 없음"));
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

        // 묶음 범위 판정(Tab: 마지막 칸 제외 · Enter: 마지막 칸 포함)은 Layout/FieldGroupKeys(순수, EditMode 테스트)로 옮겼다.
    }
}