// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/LockController.Panels.cs
// LockController의 패널/UI 헬퍼 조각 — 잠금 메뉴 디머·비밀번호 변경 팝업·알림 디머의 표시/숨김(씬 UnityEvent와 트레이 팝업
// ✕가 부른다)과 InputHandler.Inputs 기반 입력칸 헬퍼(포커스·읽기·비우기).
// EN: Panel/UI helper partial of LockController — show/hide for the lock dimmers and password-change popup, plus
//     small input-field helpers over InputHandler.Inputs.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>LockController의 패널/UI 헬퍼 부분(partial).</summary>
    public partial class LockController
    {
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

        #region UI Helpers (UI 보조 메서드)

        /// <summary>null 안전 SetActive — 이미 같은 상태면 건드리지 않는다(OnEnable/OnDisable 재발화 방지).</summary>
        private void SetActiveSafe(GameObject go, bool active)
        {
            if (go && go.activeSelf != active) go.SetActive(active);
        }

        /// <summary>비밀번호 변경 팝업의 결과 문구를 바꾸고 보이게 한다.</summary>
        private void ShowPasswordCheckMsg(string msg)
        {
            if (_passwordCheckLabel) _passwordCheckLabel.text = msg;
            SetActiveSafe(passwordCheckAnnouncement, true);
        }

        /// <summary>입력칸 선택 + 활성화(커서·IME 입력 시작).</summary>
        private void FocusInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input)
            {
                input.Select();
                input.ActivateInputField();
            }
        }

        /// <summary>입력칸 텍스트(없으면 빈 문자열, null 반환 없음).</summary>
        private string GetInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            return input ? input.text ?? string.Empty : string.Empty;
        }

        /// <summary>입력칸 비우기(onValueChanged 발화 포함).</summary>
        private void ClearInput(UISettingEnums.InputEnum idx)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input) input.text = string.Empty;
        }

        /// <summary>입력칸 텍스트를 이벤트 없이 대입 — 잠금 해제 직후 비울 때 onValueChanged 재진입을 피한다.</summary>
        private void SetTextWithoutNotify(UISettingEnums.InputEnum idx, string value)
        {
            var input = _inputHandler.Inputs[(int)idx];
            if (input) input.SetTextWithoutNotify(value);
        }

        #endregion
    }
}
