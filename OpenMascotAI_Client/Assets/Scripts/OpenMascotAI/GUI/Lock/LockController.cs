// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/LockController.cs
// 화면 잠금 컨트롤러 본체 조각 — 잠금 켜기/끄기(LockManagement, 잠글 때 설정·로그·매핑 창 닫기)·부팅 잠금 토글·
// 비밀번호 변경/검증(성공 문구 포함)·구 PlayerPrefs 키 재이관.
// 씬 MonoBehaviour(GameManager.LockController). GameManager.Awake가 저장된 잠금/부팅 잠금 상태로 LockManagement를 부르고,
// 트레이 '잠금'(UiRuntimeBootstrap.Tabs)과 잠금 패널의 UnityEvent가 나머지 진입점이다. 해시 계산은 Settings/LockPasswordHasher.
// 짝 파일: LockController.Panels(디머/팝업 표시·입력칸 헬퍼), LockController.Recovery(잠금 화면 [비밀번호를 잊었나요?]).
// EN: Main partial of the screen-lock controller — lock/unlock with voice-gate coordination (locking also closes the
//     log and mapping windows), boot-lock toggle, salted-hash password change/verify with a success notice, and
//     one-time migration of legacy PlayerPrefs keys.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// 시스템 잠금 기능을 제어하는 컨트롤러입니다.
    /// 비밀번호 설정, 잠금 화면 표시, 비밀번호 검증 및 변경 기능을 담당합니다.
    /// 보안을 위해 비밀번호는 해시(Hash)와 솔트(Salt)를 사용하여 저장됩니다.
    /// 설정 재구축(Stage 4): 상태 저장소는 PlayerPrefs가 아니라
    /// SettingsService.Current.locking(settings.json의 Lock 섹션)이다.
    /// </summary>
    public partial class LockController : MonoBehaviour
    {
        #region Constants & Keys (상수 및 키)

        // 구 PlayerPrefs 저장 키 — 병존기 재이관(ReconcileLegacyLockKeys)에서만 쓴다.
        private const string KeyIsLockingOn     = "IsLockingOn";
        private const string KeyIsBootingLocked = "IsBootingLocked";
        private const string KeyPwHash          = "LockPasswordHash";
        private const string KeyPwSalt          = "LockPasswordSalt";

        #endregion

        #region Settings Access (설정 접근)

        /// <summary>잠금 설정 섹션 — 사용자가 바꾼 값(부팅 잠금 토글·비밀번호 변경)은 SettingsService.Save()로, 쓰다 보면 생기는 기록
        /// (잠금·해제 상태, 옛 PlayerPrefs 흡수, 기본 비밀번호 채우기)은 SettingsService.SaveAuto()로 저장한다(D22).</summary>
        private static LockSettings Lock => SettingsService.Current.locking;

        /// <summary>
        /// 병존기 재이관 — 최초 마이그레이션 스냅숏 이후 PlayerPrefs로 갱신된 잠금 상태를
        /// 신 상태로 흡수 후 키 제거 (Task 10 리뷰 I2/I3 이월).
        /// GameManager.Awake가 설정 초기화 직후·잠금 판정 전에 1회 호출한다.
        /// 멱등: 4키가 모두 없으면 아무 것도 하지 않는다.
        /// </summary>
        public static void ReconcileLegacyLockKeys()
        {
            if (!SettingsService.Initialized) return;

            bool any = PlayerPrefs.HasKey(KeyIsLockingOn) || PlayerPrefs.HasKey(KeyIsBootingLocked)
                    || PlayerPrefs.HasKey(KeyPwHash)      || PlayerPrefs.HasKey(KeyPwSalt);
            if (!any) return;

            var locking = SettingsService.Current.locking;
            // 있는 키만 흡수 — 없는 키는 신 상태 값을 그대로 둔다.
            if (PlayerPrefs.HasKey(KeyIsLockingOn))     locking.lockingOn     = PlayerPrefs.GetInt(KeyIsLockingOn, 0) == 1;
            if (PlayerPrefs.HasKey(KeyIsBootingLocked)) locking.bootingLocked = PlayerPrefs.GetInt(KeyIsBootingLocked, 0) == 1;
            if (PlayerPrefs.HasKey(KeyPwHash))          locking.pwHash        = PlayerPrefs.GetString(KeyPwHash, "");
            if (PlayerPrefs.HasKey(KeyPwSalt))          locking.pwSalt        = PlayerPrefs.GetString(KeyPwSalt, "");
            // 저장이 실제로 성사됐을 때만 구 키 삭제 — 실패 시 키를 보존해 다음 부팅에서 재시도한다
            // (SettingsService.Init의 마이그레이션과 동일 패턴, 데이터 유실 창 봉쇄). 부팅 자동 저장이라 SaveAuto —
            // settings.json을 못 읽은 세션이면 건너뛰어(false) 실파일을 기본값으로 덮지 않고 키도 다음 부팅까지 남는다(D22).
            if (!SettingsService.SaveAuto()) return;

            PlayerPrefs.DeleteKey(KeyIsLockingOn);
            PlayerPrefs.DeleteKey(KeyIsBootingLocked);
            PlayerPrefs.DeleteKey(KeyPwHash);
            PlayerPrefs.DeleteKey(KeyPwSalt);
            PlayerPrefs.Save();
        }

        #endregion

        #region Inspector Fields (인스펙터 설정)

        /// <summary>잠금 메뉴 디머(트레이 '잠금'이 여는 메뉴) — On/OffLockDimmer.</summary>
        [Header("UI Panels")]
        [Tooltip("잠금 화면 배경 디머(Dimmer) 패널")]
        [SerializeField] private GameObject lockDimmer;

        /// <summary>비밀번호 변경 팝업 — On/OffLockPasswordChange.</summary>
        [Tooltip("비밀번호 변경 팝업 패널")]
        [SerializeField] private GameObject lockPasswordChange;

        /// <summary>잠금 알림 디머 — 잠금 켤 때 OffLockAlertDimmer로 반드시 내린다.</summary>
        [Tooltip("잠금 알림 디머 패널")]
        [SerializeField] private GameObject lockAlertDimmer;

        /// <summary>잠금 화면 상단 문구(일반 잠금 / 잠긴 채 재기동 구분).</summary>
        [Header("UI Texts & Labels")]
        [Tooltip("잠금 상태 메시지를 표시하는 텍스트")]
        [SerializeField] private TMP_Text lockToggleText;

        /// <summary>비밀번호 변경 결과 문구 오브젝트(자식 TMP_Text는 Awake에서 캐시).</summary>
        [Tooltip("비밀번호 확인 결과 메시지를 표시하는 오브젝트 (내부에 Text 포함)")]
        [SerializeField] private GameObject passwordCheckAnnouncement; 
        /// <summary>비밀번호 변경 결과 문구 오브젝트의 공개 접근자(외부 재배선용 — 현재 코드에서 호출처 없음).</summary>
        public GameObject PasswordCheckAnnouncement { get => passwordCheckAnnouncement; set => passwordCheckAnnouncement = value; }

        /// <summary>잠금 화면 메시지 텍스트(씬 직렬화 참조 — 현재 코드에서는 쓰지 않는다).</summary>
        [Tooltip("잠금 화면 메시지 텍스트")]
        [SerializeField] private TMP_Text lockMessageText;

        /// <summary>부팅 잠금 토글 버튼 라벨 — UpdateBootLockButtonLabel이 갱신.</summary>
        [Tooltip("부팅 잠금 설정 버튼 텍스트")]
        [SerializeField] private TMP_Text bootLockButtonText;

        /// <summary>잠금 해제 실패 문구 오브젝트(자식 TMP_Text는 Awake에서 캐시).</summary>
        [Tooltip("잠금 해제 실패 시 알림 메시지를 표시하는 오브젝트")]
        [SerializeField] private GameObject unlockAnnouncementObject; 
        /// <summary>잠금 해제 실패 문구 오브젝트의 공개 접근자(외부 재배선용 — 현재 코드에서 호출처 없음).</summary>
        public GameObject UnlockAnnouncementObject { get => unlockAnnouncementObject; set => unlockAnnouncementObject = value; }

        #endregion

        #region Private Fields (비공개 필드)

        // 캐싱된 텍스트 컴포넌트
        private TMP_Text _passwordCheckLabel;
        private TMP_Text _unlockAnnounceLabel;
        // 비밀번호 탭 결과 문구의 씬 색(오류 = 빨강) — 성공 문구는 강조색으로 바꿨다가 오류 때 이 색으로 되돌린다
        private Color _passwordMsgErrorColor = Color.red;
        // 성공 문구를 잠시 뒤 숨기는 코루틴(새 문구가 나오면 취소)
        private Coroutine _passwordMsgHide;

        // 매니저 참조
        private SettingController _settingController;
        private PanelManager _panelManager;
        private InputHandler _inputHandler;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>매니저 참조·문구 TMP 캐시, 비밀번호 저장소 기본값 보장, 부팅 잠금 라벨 초기화. GameManager가 먼저 초기화돼 있어야 한다.</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _settingController = GameManager.Instance.SettingController;
            _panelManager      = GameManager.Instance.PanelManager;
            _inputHandler      = GameManager.Instance.InputHandler;

            // 텍스트 컴포넌트 캐싱 (Null 체크 포함)
            _passwordCheckLabel  = passwordCheckAnnouncement ? passwordCheckAnnouncement.GetComponent<TMP_Text>() : null;
            _unlockAnnounceLabel = unlockAnnouncementObject ? unlockAnnouncementObject.GetComponent<TMP_Text>() : null;
            if (_passwordCheckLabel) _passwordMsgErrorColor = _passwordCheckLabel.color;

            // 비밀번호 저장소 초기화 (해시·솔트가 비어 있으면 기본값 생성)
            EnsurePasswordInitialized();

            // 부팅 잠금 버튼 텍스트 초기화
            UpdateBootLockButtonLabel();
        }

        #endregion

        #region Lock State Management (잠금 상태 관리)

        /// <summary>
        /// 시스템 잠금 상태를 설정합니다.
        /// </summary>
        /// <param name="isLocked">잠금 활성화 여부</param>
        public void LockManagement(bool isLocked)
        {
            // 값이 실제로 바뀔 때만 저장 — 부팅마다(잠금 꺼짐 상태) 무변경 파일 쓰기를 없앤다.
            // UI 갱신·포커스는 변경 여부와 무관하게 그대로 수행한다.
            bool changed = Lock.lockingOn != isLocked;

            if (isLocked)
            {
                // 잠금 활성화: 패널 표시, 설정창 닫기, 입력 포커스 이동
                // 플래그를 먼저 올린다 — 아래 OnSettingsCancel의 녹음 재개 판정(AnyWindowOpen)이
                // 잠금을 '열린 창'으로 보게 하기 위해. 설정창에서 잠금을 걸 때 재개(비동기 시작)
                // 직후 PauseVoiceForWindow가 "아직 녹음 전"으로 보고 못 멈추는 레이스를 막는다.
                bool wasLocked = Lock.lockingOn;
                Lock.lockingOn = true;
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].gameObject.SetActive(true);
                // Hide 페이드아웃 중 재잠금이면 SetActive(true)가 no-op — Show()가 경합을 닫는다 (현재 알파에서 이어 등장)
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].gameObject
                    .GetComponent<WindowAnimator>()?.Show();
                ShowLockView();   // 지난 잠금에서 열어 둔 초기화 확인 보기가 남아 있지 않게(Recovery 조각)
                OffLockAlertDimmer();
                _settingController.OnSettingsCancel();
                // 로그창·캐릭터 매핑 창도 닫는다(R8) — 설정창만 닫던 때는 대화 기록이 잠금 딤(70%) 뒤에 비쳐 보였다.
                // 잠금 플래그를 이미 올렸으므로 로그창 닫기 안의 녹음 재개 판정(ResumeVoiceIfNoWindowLeft)이 잠금을 '열린 창'으로 본다.
                CloseSideWindowsForLock();
                // 잠금은 '열린 창'으로 취급해 음성 녹음을 멈춘다(WindowVoiceGate) — 잠긴 채로
                // 마이크가 돌면 남의 말이 STT로 흘러 들어간다(전송은 ProcessInput이 막지만
                // 녹음 자체가 잠금 의도에 어긋난다). 설정창 때문에 이미 멈춰 있으면 no-op.
                _settingController.PauseVoiceForWindow();
                UpdateLockToggleMessage(wasLocked);

                FocusInput(UISettingEnums.InputEnum.LockPasswordInput);
            }
            else
            {
                // 잠금 해제: 페이드아웃 후 숨김 (애니메이터 없으면 즉시 — 방어적 폴백)
                var lockPanelGo = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].gameObject;
                var lockAnim = lockPanelGo.GetComponent<WindowAnimator>();
                if (lockAnim != null) lockAnim.Hide();
                else lockPanelGo.SetActive(false);
                Lock.lockingOn = false;
                // 잠금 해제 = 창 닫힘. 남은 창(로그 등)이 없을 때만 녹음이 재개된다.
                _settingController.ResumeVoiceIfNoWindowLeft();
            }

            // 잠금/해제는 설정을 바꾸는 조작이 아니라 상태 기록(부팅 판정·잠금 버튼·비밀번호 해제가 부른다) — 자동 저장(SaveAuto, D22):
            // settings.json을 못 읽은 세션이면 실파일(사용자 비밀번호 해시 포함)을 기본값 기반 값으로 덮지 않는다.
            if (changed) SettingsService.SaveAuto();
            _settingController.CheckMainUiButton(isLocked);
        }

        /// <summary>
        /// 잠글 때 설정창 말고 남은 창(로그창·캐릭터 매핑 창)을 닫는다(R8). 로그창 닫기는 토글(OnLogs)이라 열려 있을 때만 부른다 —
        /// 닫힌 채 부르면 도리어 열린다. 호출부(LockManagement)는 잠금 플래그를 먼저 올린 뒤 부른다(녹음 재개 판정 순서).
        /// 매핑 창은 상태 없는 패널이라 끄기만 한다(OnDisable이 고르기 대기·미리보기를 정리).
        /// </summary>
        void CloseSideWindowsForLock()
        {
            var log = GameManager.Instance != null ? GameManager.Instance.LogController : null;
            if (log != null && log.LogsOpen) log.OnLogs();
            var mapping = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.CharacterMappingPanel];
            if (mapping != null && mapping.activeSelf) mapping.SetActive(false);
        }

        /// <summary>
        /// 잠금 상태 메시지를 업데이트합니다. (부팅 잠금 여부에 따라 메시지 변경)
        /// </summary>
        /// <param name="wasLocked">이번 잠금 '전'에 이미 잠금 플래그가 켜져 있었는가
        /// (= 잠긴 채 재기동). 호출부(LockManagement)가 플래그를 올리기 전에 읽어 넘긴다.</param>
        private void UpdateLockToggleMessage(bool wasLocked)
        {
            if (!lockToggleText) return;

            bool bootLocked = wasLocked;
            lockToggleText.text = bootLocked
                ? Loc.T("잠긴 상태로 강제 재시작 되었습니다\n암호를 입력해 주세요")
                : Loc.T("시스템이 잠겨있습니다.\n암호를 입력해 주세요.");
        }

        /// <summary>
        /// 부팅 시 자동 잠금 기능을 토글합니다.
        /// </summary>
        /// <param name="isClick">UI 클릭 여부 (true: 값 변경, false: UI 갱신만)</param>
        public void LockBootController(bool isClick)
        {
            if (isClick)
            {
                Lock.bootingLocked = !Lock.bootingLocked;
                SettingsService.Save();
            }

            UpdateBootLockButtonLabel();
        }

        /// <summary>
        /// 부팅 잠금 버튼의 텍스트를 현재 설정에 맞게 업데이트합니다.
        /// </summary>
        private void UpdateBootLockButtonLabel()
        {
            if (!bootLockButtonText) return;

            bool on = Lock.bootingLocked;
            bootLockButtonText.text = on ? Loc.T("부팅 잠금 해제") : Loc.T("부팅 잠금 설정");
        }

        #endregion

        #region Password Operations (비밀번호 관리)

        /// <summary>
        /// 비밀번호 변경을 시도합니다.
        /// 기존 비밀번호 확인 및 새 비밀번호 일치 여부를 검사합니다.
        /// </summary>
        public void LockPasswordChanger()
        {
            string oldPw = GetInput(UISettingEnums.InputEnum.OldPassword);
            string newPw = GetInput(UISettingEnums.InputEnum.NewPassword);
            string newPwCheck = GetInput(UISettingEnums.InputEnum.NewPasswordCheck);

            if (string.IsNullOrWhiteSpace(oldPw) ||
                string.IsNullOrWhiteSpace(newPw) ||
                string.IsNullOrWhiteSpace(newPwCheck))
            {
                ShowPasswordCheckMsg(Loc.T("입력칸은 비어있으면 안됩니다."));
                return;
            }

            if (!VerifyPassword(oldPw.Trim()))
            {
                ShowPasswordCheckMsg(Loc.T("비밀번호가 틀렸습니다."));
                return;
            }

            if (!string.Equals(newPw.Trim(), newPwCheck.Trim(), StringComparison.Ordinal))
            {
                ShowPasswordCheckMsg(Loc.T("확인용 비밀번호가 일치하지 않습니다."));
                return;
            }

            // 새 비밀번호 저장 (해시 및 솔트 재생성)
            SavePassword(newPw.Trim());
            OffLockPasswordChange();
            // 성공도 알린다(R8) — 전에는 입력칸만 비워 바뀌었는지 알 수 없었다. 잠시 보였다가 사라진다.
            ShowPasswordCheckMsg(Loc.T("비밀번호를 변경했습니다."), success: true);
        }

        /// <summary>
        /// 잠금 화면의 안내 줄(비밀번호 오류 문구 자리)에 문구를 띄운다 — 잠긴 채 보내려던 채팅의 안내(C2: "잠금을 푼 뒤에 보내 주세요").
        /// 말풍선은 잠금 화면 아래라 보이지 않는다. 다음 비밀번호 입력(LockOfKorean)·해제가 평소처럼 지운다.
        /// </summary>
        public void ShowLockNotice(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_unlockAnnounceLabel) _unlockAnnounceLabel.text = text;
            SetActiveSafe(unlockAnnouncementObject, true);
        }

        /// <summary>
        /// 잠금 해제를 시도합니다.
        /// 입력된 비밀번호를 검증하고 성공 시 잠금을 해제합니다.
        /// </summary>
        public void UnlockController()
        {
            string tryPw = GetInput(UISettingEnums.InputEnum.LockPasswordInput).Trim();

            if (VerifyPassword(tryPw))
            {
                LockManagement(false);
                // 페이드아웃 0.3초간 Enter 재타로 빈 비밀번호 재검증되는 것 방지
                _inputHandler.Inputs[(int)UISettingEnums.InputEnum.LockPasswordInput]?.DeactivateInputField();
                SetActiveSafe(unlockAnnouncementObject, false);
                _inputHandler.IsLockIME = false;
            }
            else
            {
                if (_unlockAnnounceLabel) _unlockAnnounceLabel.text = Loc.T("비밀번호가 틀렸습니다.");
                SetActiveSafe(unlockAnnouncementObject, true);

                FocusInput(UISettingEnums.InputEnum.LockPasswordInput);
            }

            SetTextWithoutNotify(UISettingEnums.InputEnum.LockPasswordInput, string.Empty);
        }

        #endregion

        #region Security Helpers (보안 보조 메서드 — 해시/솔트 계산은 Settings/LockPasswordHasher)

        /// <summary>
        /// 비밀번호 저장소가 초기화되어 있는지 확인하고, 없으면 기본값으로 초기화합니다.
        /// 구 평문 키(LockPassword) 이관 분기는 삭제 — 마이그레이션이 키를 지웠다.
        /// </summary>
        private void EnsurePasswordInitialized()
        {
            // 이미 해시/솔트가 있으면 통과
            if (!string.IsNullOrEmpty(Lock.pwHash) && !string.IsNullOrEmpty(Lock.pwSalt))
            {
                return;
            }

            // 저장된 비밀번호가 없으면 기본값으로 초기화 — 부팅 자동 기록이라 SaveAuto(못 읽은 세션이면 메모리에만 두고 실파일은 그대로, D22)
            SavePassword(LockPasswordHasher.DefaultPassword, auto: true);
        }

        /// <summary>
        /// 비밀번호를 해시화하여 저장합니다. (Salt 사용)
        /// auto=true는 부팅 기본값 채우기 — SettingsService.SaveAuto로 저장해 settings.json을 못 읽은 세션이 실파일을 덮지 않게 한다.
        /// 사용자의 비밀번호 변경은 명시적 저장(Save)이다.
        /// </summary>
        private void SavePassword(string plainPassword, bool auto = false)
        {
            var salt = LockPasswordHasher.GenerateSalt(16); // 128bit Salt 생성
            var hash = LockPasswordHasher.ComputeHash(plainPassword, salt);

            Lock.pwSalt = Convert.ToBase64String(salt);
            Lock.pwHash = Convert.ToBase64String(hash);
            if (auto) SettingsService.SaveAuto();
            else SettingsService.Save();
        }

        /// <summary>
        /// 입력된 비밀번호가 저장된 해시와 일치하는지 검증합니다.
        /// </summary>
        private bool VerifyPassword(string plainPassword)
        {
            var salt64 = Lock.pwSalt;
            var hash64 = Lock.pwHash;

            // 해시 데이터가 없으면 기본 비밀번호로 검증 (구 코드의 레거시 폴백 —
            // 평문 키가 삭제된 지금은 GetString의 기본값 DefaultPassword만 남은 경로다)
            if (string.IsNullOrEmpty(salt64) || string.IsNullOrEmpty(hash64))
            {
                return string.Equals(LockPasswordHasher.DefaultPassword, plainPassword, StringComparison.Ordinal);
            }

            // Base64 복호 → SHA256(salt‖pw) → 상수 시간 비교 (손상된 저장값은 false)
            return LockPasswordHasher.Verify(plainPassword, salt64, hash64);
        }

        #endregion
    }
}
