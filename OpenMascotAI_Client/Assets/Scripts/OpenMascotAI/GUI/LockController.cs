using System;
using System.Security.Cryptography;
using System.Text;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Status;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 시스템 잠금 기능을 제어하는 컨트롤러입니다.
    /// 비밀번호 설정, 잠금 화면 표시, 비밀번호 검증 및 변경 기능을 담당합니다.
    /// 보안을 위해 비밀번호는 해시(Hash)와 솔트(Salt)를 사용하여 저장됩니다.
    /// 설정 재구축(Stage 4): 상태 저장소는 PlayerPrefs가 아니라
    /// SettingsService.Current.locking(settings.json의 Lock 섹션)이다.
    /// </summary>
    public class LockController : MonoBehaviour
    {
        #region Constants & Keys (상수 및 키)

        // 구 PlayerPrefs 저장 키 — 병존기 재이관(ReconcileLegacyLockKeys)에서만 쓴다.
        private const string KeyIsLockingOn     = "IsLockingOn";
        private const string KeyIsBootingLocked = "IsBootingLocked";
        private const string KeyPwHash          = "LockPasswordHash";
        private const string KeyPwSalt          = "LockPasswordSalt";

        // 초기 비밀번호
        private const string DefaultPassword = "3545";

        #endregion

        #region Settings Access (설정 접근)

        /// <summary>잠금 설정 섹션 — 저장은 SettingsService.Save()로 확정한다.</summary>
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
            // (SettingsService.Init의 마이그레이션과 동일 패턴, 데이터 유실 창 봉쇄)
            if (!SettingsService.Save()) return;

            PlayerPrefs.DeleteKey(KeyIsLockingOn);
            PlayerPrefs.DeleteKey(KeyIsBootingLocked);
            PlayerPrefs.DeleteKey(KeyPwHash);
            PlayerPrefs.DeleteKey(KeyPwSalt);
            PlayerPrefs.Save();
        }

        #endregion

        #region Inspector Fields (인스펙터 설정)

        [Header("UI Panels")]
        [Tooltip("잠금 화면 배경 디머(Dimmer) 패널")]
        [SerializeField] private GameObject lockDimmer;

        [Tooltip("비밀번호 변경 팝업 패널")]
        [SerializeField] private GameObject lockPasswordChange;

        [Tooltip("잠금 알림 디머 패널")]
        [SerializeField] private GameObject lockAlertDimmer;

        [Header("UI Texts & Labels")]
        [Tooltip("잠금 상태 메시지를 표시하는 텍스트")]
        [SerializeField] private TMP_Text lockToggleText;

        [Tooltip("비밀번호 확인 결과 메시지를 표시하는 오브젝트 (내부에 Text 포함)")]
        [SerializeField] private GameObject passwordCheckAnnouncement; 
        public GameObject PasswordCheckAnnouncement { get => passwordCheckAnnouncement; set => passwordCheckAnnouncement = value; }

        [Tooltip("잠금 화면 메시지 텍스트")]
        [SerializeField] private TMP_Text lockMessageText;

        [Tooltip("부팅 잠금 설정 버튼 텍스트")]
        [SerializeField] private TMP_Text bootLockButtonText;

        [Tooltip("잠금 해제 실패 시 알림 메시지를 표시하는 오브젝트")]
        [SerializeField] private GameObject unlockAnnouncementObject; 
        public GameObject UnlockAnnouncementObject { get => unlockAnnouncementObject; set => unlockAnnouncementObject = value; }

        #endregion

        #region Private Fields (비공개 필드)

        // 캐싱된 텍스트 컴포넌트
        private TMP_Text _passwordCheckLabel;
        private TMP_Text _unlockAnnounceLabel;

        // 매니저 참조
        private SettingController _settingController;
        private PanelManager _panelManager;
        private InputHandler _inputHandler;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        private void Awake()
        {
            // 매니저 참조 가져오기
            _settingController = GameManager.Instance.SettingController;
            _panelManager      = GameManager.Instance.PanelManager;
            _inputHandler      = GameManager.Instance.InputHandler;

            // 텍스트 컴포넌트 캐싱 (Null 체크 포함)
            _passwordCheckLabel  = passwordCheckAnnouncement ? passwordCheckAnnouncement.GetComponent<TMP_Text>() : null;
            _unlockAnnounceLabel = unlockAnnouncementObject ? unlockAnnouncementObject.GetComponent<TMP_Text>() : null;

            // 비밀번호 저장소 초기화 (해시·솔트가 비어 있으면 기본값 생성)
            EnsurePasswordInitialized();

            // 부팅 잠금 버튼 텍스트 초기화
            UpdateBootLockButtonLabel();
        }

        #endregion

        #region Panel Control (패널 제어)

        /// <summary>
        /// 잠금 화면 디머를 활성화합니다.
        /// </summary>
        public void OnLockDimmer()      => SetActiveSafe(lockDimmer, true);

        /// <summary>
        /// 잠금 화면 디머를 비활성화합니다.
        /// </summary>
        public void OffLockDimmer()     => SetActiveSafe(lockDimmer, false);

        /// <summary>
        /// 비밀번호 변경 팝업을 엽니다.
        /// </summary>
        public void OnLockPasswordChange()
        {
            OffLockDimmer();
            SetActiveSafe(lockPasswordChange, true);
        }

        /// <summary>
        /// 비밀번호 변경 팝업의 입력 3종·오류 문구·IME 상태만 정리합니다.
        /// 팝업 표시 상태는 건드리지 않음 — 트레이 독립 팝업의 ✕ 닫기(4차 F3)가
        /// OffLockPasswordChange의 잠금 메뉴 재표시(OnLockDimmer) 없이 쓰는 경로.
        /// </summary>
        public void ClearPasswordChangeInputs()
        {
            SetActiveSafe(passwordCheckAnnouncement, false);
            _inputHandler.IsLockIME = false;
            ClearInput(UISettingEnums.InputEnum.OldPassword);
            ClearInput(UISettingEnums.InputEnum.NewPassword);
            ClearInput(UISettingEnums.InputEnum.NewPasswordCheck);
        }

        /// <summary>
        /// 비밀번호 변경 팝업을 닫고 입력 필드를 초기화합니다.
        /// 최종 리뷰(4차): 구 OnLockDimmer 재표시 제거 — 변경 성공/취소가 ✕와 동일하게
        /// 팝업만 닫는다. 잠금 메뉴(LockDimmer)의 정식 진입점은 트레이 '잠금' 항목.
        /// </summary>
        public void OffLockPasswordChange()
        {
            ClearPasswordChangeInputs();
            SetActiveSafe(lockPasswordChange, false);
        }

        /// <summary>
        /// 잠금 알림 디머를 활성화합니다.
        /// </summary>
        public void OnLockAlertDimmer()
        {
            OffLockDimmer();
            SetActiveSafe(lockAlertDimmer, true);
        }

        /// <summary>
        /// 잠금 알림 디머를 비활성화합니다.
        /// 최종 리뷰(4차): "잠금 패널이 닫혀있으면 기본 디머 재표시" 구 흐름 제거 —
        /// OnLockDimmer 재표시는 어디서도 자동 발화하지 않는다 (트레이 '잠금'이 진입점).
        /// </summary>
        public void OffLockAlertDimmer()
        {
            SetActiveSafe(lockAlertDimmer, false);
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
                OffLockAlertDimmer();
                _settingController.OnSettingsCancel();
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

            if (changed) SettingsService.Save();
            _settingController.CheckMainUiButton(isLocked);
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
                ? "잠긴 상태로 강제 재시작 되었습니다\n암호를 입력해 주세요"
                : "시스템이 잠겨있습니다.\n암호를 입력해 주세요.";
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
            bootLockButtonText.text = on ? "부팅 잠금 해제" : "부팅 잠금 설정";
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
                ShowPasswordCheckMsg("입력칸은 비어있으면 안됩니다.");
                return;
            }

            if (!VerifyPassword(oldPw.Trim()))
            {
                ShowPasswordCheckMsg("비밀번호가 틀렸습니다.");
                return;
            }

            if (!string.Equals(newPw.Trim(), newPwCheck.Trim(), StringComparison.Ordinal))
            {
                ShowPasswordCheckMsg("확인용 비밀번호가 일치하지 않습니다.");
                return;
            }

            // 새 비밀번호 저장 (해시 및 솔트 재생성)
            SavePassword(newPw.Trim());
            OffLockPasswordChange();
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
                if (_unlockAnnounceLabel) _unlockAnnounceLabel.text = "비밀번호가 틀렸습니다.";
                SetActiveSafe(unlockAnnouncementObject, true);

                FocusInput(UISettingEnums.InputEnum.LockPasswordInput);
            }

            SetTextWithoutNotify(UISettingEnums.InputEnum.LockPasswordInput, string.Empty);
        }

        #endregion

        #region UI Helpers (UI 보조 메서드)

        private void SetActiveSafe(GameObject go, bool active)
        {
            if (go && go.activeSelf != active) go.SetActive(active);
        }

        private void ShowPasswordCheckMsg(string msg)
        {
            if (_passwordCheckLabel) _passwordCheckLabel.text = msg;
            SetActiveSafe(passwordCheckAnnouncement, true);
        }

        private void FocusInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input)
            {
                input.Select();
                input.ActivateInputField();
            }
        }

        private string GetInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            return input ? input.text ?? string.Empty : string.Empty;
        }

        private void ClearInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input) input.text = string.Empty;
        }

        private void SetTextWithoutNotify(UISettingEnums.InputEnum idx, string value)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input) input.SetTextWithoutNotify(value);
        }

        #endregion

        #region Security Helpers (보안 보조 메서드)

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

            // 저장된 비밀번호가 없으면 기본값으로 초기화
            SavePassword(DefaultPassword);
        }

        /// <summary>
        /// 비밀번호를 해시화하여 저장합니다. (Salt 사용)
        /// </summary>
        private void SavePassword(string plainPassword)
        {
            var salt = GenerateSalt(16); // 128bit Salt 생성
            var hash = ComputeHash(plainPassword, salt);

            Lock.pwSalt = Convert.ToBase64String(salt);
            Lock.pwHash = Convert.ToBase64String(hash);
            SettingsService.Save();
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
                return string.Equals(DefaultPassword, plainPassword, StringComparison.Ordinal);
            }

            try
            {
                var salt = Convert.FromBase64String(salt64);
                var storedHash = Convert.FromBase64String(hash64);
                var computed = ComputeHash(plainPassword, salt);

                // 타이밍 공격 방지를 위한 상수 시간 비교
                return FixedTimeEquals(storedHash, computed);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 암호화용 무작위 Salt를 생성합니다.
        /// </summary>
        private static byte[] GenerateSalt(int size)
        {
            var salt = new byte[size];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(salt);
            return salt;
        }

        /// <summary>
        /// 비밀번호와 Salt를 조합하여 SHA256 해시를 생성합니다.
        /// </summary>
        private static byte[] ComputeHash(string password, byte[] salt)
        {
            using var sha = SHA256.Create();
            var pwBytes = Encoding.UTF8.GetBytes(password);
            var buffer = new byte[salt.Length + pwBytes.Length];
            
            Buffer.BlockCopy(salt, 0, buffer, 0, salt.Length);
            Buffer.BlockCopy(pwBytes, 0, buffer, salt.Length, pwBytes.Length);
            
            return sha.ComputeHash(buffer);
        }

        /// <summary>
        /// 두 바이트 배열을 상수 시간(Constant Time)에 비교합니다.
        /// </summary>
        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        #endregion
    }
}
