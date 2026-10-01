// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingController.Close.cs — SettingController의 닫기 확인·하단 줄 조각(partial, C3·C16)
// 닫기 요청(✕·Esc·에디터 F9)이 미저장 변경을 만나면 확인 카드를 띄우고(ConfirmCloseAllowed), 카드의 [저장하고 닫기]/[버리기]를
// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(가이드·About·디버그·초기화)을 정하고, 탭 전환·창 열기/닫기를 하단 줄
// (SettingsSaveStatusView — 확인 강조·"저장 안 된 변경 있음"·서버 탭 잠금 이유)에 알린다.
// EN: SettingController partial for close confirmation and the footer: close requests (✕, Esc, editor F9) with unsaved changes
//     show a confirm card wired to the existing apply/cancel paths; defines the tabs with nothing to save and forwards tab and
//     open/close events to SettingsSaveStatusView.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>SettingController의 닫기 확인·하단 줄 연동 부분(partial).</summary>
    public partial class SettingController
    {
        // 하단 줄·닫기 확인 카드 표시기 — UiRuntimeBootstrap.Windows가 붙여 AttachSaveStatus로 넘긴다(없으면 확인 없이 닫는다).
        SettingsSaveStatusView _saveStatus;

        /// <summary>지금 선택된 탭(TabsEnum 인덱스) — TabInteractable이 갱신한다. 하단 줄 판정에 쓴다.</summary>
        public int CurrentTab { get; private set; }

        /// <summary>하단 줄 표시기를 연결한다(부트스트랩 1회).</summary>
        public void AttachSaveStatus(SettingsSaveStatusView view) => _saveStatus = view;

        /// <summary>
        /// 확인으로 저장할 것이 없는 탭인가(C16) — 가이드·About·디버그·초기화는 하단 확인·취소를 숨긴다(초기화 탭은 자기 확인 카드에 취소가 따로 있어
        /// 취소 버튼이 두 개로 보였다). 잠금·비밀번호도 즉시 적용뿐이지만 점검 보고서가 꼽은 네 탭만 숨긴다.
        /// </summary>
        public static bool IsNoSaveTab(int tab)
        {
            switch ((UISettingEnums.TabsEnum)tab)
            {
                case UISettingEnums.TabsEnum.Guide:
                case UISettingEnums.TabsEnum.About:
                case UISettingEnums.TabsEnum.Debug:
                case UISettingEnums.TabsEnum.Reset:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 설정창을 지금 닫아도 되는가(C3) — 미저장 변경이 있으면 확인 카드("저장하지 않고 닫을까요?")를 띄우고 false.
        /// fromEscape: Esc로 닫으려는가 — 카드가 이미 떠 있으면 Esc는 카드만 접는다(= 계속 편집). ✕를 다시 누르면 카드를 그대로 둔다.
        /// 창 크롬 ✕(WindowChrome.BeforeClose)·Esc·에디터 F9가 지나는 관문이다. 확인·취소 버튼과 잠금은 이 관문을 지나지 않는다(명시적 선택).
        /// </summary>
        public bool ConfirmCloseAllowed(bool fromEscape)
        {
            if (!settingsOpen) return true;
            return _saveStatus == null || _saveStatus.AllowClose(fromEscape);
        }

        /// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은 경로(서버 탭이어서 확인이 잠겨 있어도 커밋한다 — 서버 주소 변경은 커밋 부수효과가 재접속한다).</summary>
        public void SaveAndClose()
        {
            if (settingsOpen) OnSettingsApply();
        }

        /// <summary>확인 카드 [버리기] — 취소 버튼과 같은 경로(3D 뷰 원복 포함).</summary>
        public void DiscardAndClose()
        {
            if (settingsOpen) OnSettingsCancel();
        }

        /// <summary>하단 줄을 지금 상태로 다시 그린다 — 탭 전환·창 열기 직후, 설정창 밖에서 값이 바뀐 직후에 부른다.</summary>
        public void RefreshSaveStatus()
        {
            if (_saveStatus != null) _saveStatus.Refresh();
        }
    }
}
