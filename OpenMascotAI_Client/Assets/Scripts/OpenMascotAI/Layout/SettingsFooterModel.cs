// ──────────────────────────────────────────────────────────────────────────────
// Layout/SettingsFooterModel.cs
// 설정창 하단 줄(확인·취소 버튼과 그 옆 상태 문구)의 순수 판정 — 저장할 것이 없는 탭은 버튼을 숨기고(C16), 서버 탭은 확인을 잠근 이유를
// 보이며, 미저장 변경이 있으면 확인을 강조하고 "저장 안 된 변경 있음"을 띄운다(C3). GUI/SettingsUi/SettingsSaveStatusView가 부른다.
// EN: Pure decision for the settings window footer (OK/Cancel visibility, OK lock/highlight and the status line next to them):
//     hidden on tabs with nothing to save, OK locked with a reason on the server tab, highlighted with an "unsaved changes" note
//     when the draft differs. Driven by SettingsSaveStatusView.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>하단 상태 문구 종류 — 없음 / 저장 안 된 변경 있음 / 서버 탭은 '서버 설정 적용'으로 저장.</summary>
    public enum SettingsFooterStatus { None, Unsaved, ServerApplyOnly }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
    public readonly struct SettingsFooterState
    {
        /// <summary>확인·취소 버튼을 보일지 — 저장할 것이 없는 탭(가이드·About·디버그·초기화)이면 숨긴다.</summary>
        public readonly bool ShowButtons;
        /// <summary>확인을 누를 수 있는지 — 서버 탭은 잠근다(확정 경로가 '서버 설정 적용').</summary>
        public readonly bool OkInteractable;
        /// <summary>확인을 강조할지 — 미저장 변경이 있고 누를 수 있을 때만.</summary>
        public readonly bool OkHighlighted;
        /// <summary>버튼 옆 상태 문구 종류.</summary>
        public readonly SettingsFooterStatus Status;

        /// <summary>필드를 그대로 채운다.</summary>
        public SettingsFooterState(bool showButtons, bool okInteractable, bool okHighlighted, SettingsFooterStatus status)
        {
            ShowButtons = showButtons;
            OkInteractable = okInteractable;
            OkHighlighted = okHighlighted;
            Status = status;
        }
    }

    /// <summary>설정창 하단 줄 판정(순수, EditMode 테스트 대상).</summary>
    public static class SettingsFooterModel
    {
        /// <summary>
        /// noSaveTab: 지금 탭에 확인으로 저장할 것이 없는가(가이드·About·디버그·초기화). serverTab: 서버 탭인가.
        /// dirty: 설정창에 저장되지 않은 변경이 있는가(어느 탭에서 바꿨든). 저장할 것이 없는 탭에서도 다른 탭에서 바꾼 것이
        /// 남아 있으면 "저장 안 된 변경 있음"은 보인다 — 버튼이 없어도 닫으면 묻는다는 것을 미리 알린다.
        /// </summary>
        public static SettingsFooterState Decide(bool noSaveTab, bool serverTab, bool dirty)
        {
            if (noSaveTab)
                return new SettingsFooterState(false, false, false, dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None);
            if (serverTab)
                return new SettingsFooterState(true, false, false, SettingsFooterStatus.ServerApplyOnly);
            return new SettingsFooterState(true, true, dirty, dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None);
        }

        /// <summary>상태 문구(번역 적용) — None이면 빈 문자열.</summary>
        public static string StatusText(SettingsFooterStatus status)
        {
            switch (status)
            {
                case SettingsFooterStatus.Unsaved: return Loc.T("저장 안 된 변경 있음");
                case SettingsFooterStatus.ServerApplyOnly: return Loc.T("'서버 연결' 탭은 [서버 설정 적용]으로 저장해요");   // 탭 이름(C2)·버튼 이름 대괄호 — 줄째 없애는 것은 C5
                default: return "";
            }
        }
    }
}
