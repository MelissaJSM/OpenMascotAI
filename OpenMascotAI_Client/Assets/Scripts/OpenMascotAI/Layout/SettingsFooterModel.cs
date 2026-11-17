// ──────────────────────────────────────────────────────────────────────────────
// Layout/SettingsFooterModel.cs
// 설정창 하단 줄(확인·취소 버튼과 그 옆 상태 문구)의 순수 판정 — 저장 규칙은 하나다: 설정 창에서 고친 것은 [확인]으로 저장하고 [취소]는 되돌린다
// (스펙 2026-10-16 character-app-ui §9-1, 캐릭터 앱 C5). 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과 인라인 확인 카드가 펼쳐진 동안은 버튼을
// 숨기고(확인 카드에 [취소]가 따로 있어 두 벌로 보이던 것 — §9-1 ⑥⑩), 미저장 변경이 있으면 확인을 강조하고 "저장하지 않은 변경이 있어요"를 띄운다(C3).
// 서버 연결 탭도 [확인]으로 저장하고 다시 연결한다 — 옛 '[서버 설정 적용]으로 저장' 갈래(확인 잠금·안내 줄)는 없앴다(§9-1 ⑤). 언어를 바꾸는 [확인]이 앱을
// 다시 시작해 먼저 묻는지(NeedsLanguageRestartConfirm, §9-2 — 커밋 뒤 다시 시작하는 판정도 이것 하나)와 ✕·Esc로 닫으려 할 때의 다음 걸음(CloseStep — Esc는 펼친 인라인
// 확인 카드를 먼저 접는다, C5·C6 검토 후속 I2)도 여기서 정한다. GUI/SettingsUi/SettingsSaveStatusView·SettingController가 부른다.
// EN: Pure decision for the settings window footer under one save rule (OK saves, Cancel reverts): buttons hide on tabs with nothing
//     to save and while an inline confirm card is open, OK is highlighted with an "unsaved changes" note when the draft differs, and an
//     OK that changes the UI language asks first because the app restarts. The server tab has no separate apply path any more.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>하단 상태 문구 종류 — 없음 / 저장하지 않은 변경이 있다.</summary>
    public enum SettingsFooterStatus { None, Unsaved }

    /// <summary>
    /// 설정창 닫기 요청(✕·Esc)의 다음 걸음(SettingsFooterModel.CloseStep) — Continue는 미저장 변경 확인으로 넘어간다(있으면 묻고, 없으면 닫는다).
    /// HideAlert = 떠 있는 닫기 확인·언어 바꾸기 카드를 접는다(계속 편집), KeepAlert = 그 카드를 그대로 둔다, FoldConfirm = 펼친 인라인 확인 카드만 접는다(창은 남는다).
    /// </summary>
    public enum SettingsCloseStep { Continue, HideAlert, KeepAlert, FoldConfirm }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
    public readonly struct SettingsFooterState
    {
        /// <summary>확인·취소 버튼을 보일지 — 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)이거나 인라인 확인 카드가 펼쳐져 있으면 숨긴다.</summary>
        public readonly bool ShowButtons;
        /// <summary>확인을 누를 수 있는지 — 버튼을 보일 때만(숨길 때는 잠가 둔다).</summary>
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
        /// [확인]으로 저장할 것이 없는 탭 — GUI/UISettingEnums.TabsEnum의 이름(이 어셈블리는 GUI를 모른다 — 부르는 쪽이 이름을 넘긴다). 잠금(잠그기·켤 때 잠그기·
        /// 비밀번호 바꾸기 — 모두 바로 저장)·도움말·정보·개발자 도구(스펙 §2-2·§9-1 ⑥). 기동 자가 점검(SettingsLayoutCheck)이 이 이름들이 탭 목록에 있는지 본다.
        /// </summary>
        public static readonly IReadOnlyList<string> NoSaveTabNames = new[] { "Lock", "Guide", "About", "Debug" };

        /// <summary>그 탭(TabsEnum 이름)에 [확인]으로 저장할 것이 없는가 — 이름은 대소문자까지 같아야 한다.</summary>
        public static bool IsNoSaveTab(string tabName)
        {
            if (string.IsNullOrEmpty(tabName)) return false;
            foreach (var name in NoSaveTabNames)
                if (string.Equals(name, tabName, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>NoSaveTabNames 가운데 지금 탭 목록(tabNames — TabsEnum 이름들)에 없는 이름(빈 목록 = 일치). 탭 이름을 바꾸고 표를 그대로 두면 하단 줄이 조용히 남는다.</summary>
        public static List<string> MissingNoSaveTabs(IEnumerable<string> tabNames)
        {
            var known = new HashSet<string>(tabNames ?? Array.Empty<string>(), StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var name in NoSaveTabNames)
                if (!known.Contains(name)) missing.Add(name);
            return missing;
        }

        /// <summary>
        /// noSaveTab: 지금 탭에 [확인]으로 저장할 것이 없는가(NoSaveTabNames). confirmOpen: 그 탭에 인라인 확인 카드(설정 초기화·잠그기·서버 다시 시작·내 목소리 등록
        /// 지우기·자비스 허용 모두 지우기)가 펼쳐져 있는가 — 카드에 [취소]가 따로 있다. dirty: 설정창에 저장되지 않은 변경이 있는가(어느 탭에서 바꿨든).
        /// 버튼을 숨겨도 다른 탭에서 바꾼 것이 남아 있으면 "저장하지 않은 변경이 있어요"는 보인다 — 버튼이 없어도 닫으면 묻는다는 것을 미리 알린다.
        /// </summary>
        public static SettingsFooterState Decide(bool noSaveTab, bool confirmOpen, bool dirty)
        {
            var status = dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None;
            if (noSaveTab || confirmOpen)
                return new SettingsFooterState(false, false, false, status);
            return new SettingsFooterState(true, true, dirty, status);
        }

        /// <summary>상태 문구(번역 적용) — None이면 빈 문자열.</summary>
        public static string StatusText(SettingsFooterStatus status)
            => status == SettingsFooterStatus.Unsaved ? Loc.T("저장하지 않은 변경이 있어요") : "";

        /// <summary>[확인]이 설정 파일에 쓰지 못했을 때 하단 줄에 남기는 글(번역 적용 — 점검 2026-11-17 K-10). 창은 닫히지 않는다.</summary>
        public static string SaveFailedText => Loc.T("설정을 저장하지 못했어요");

        /// <summary>그때 말풍선으로 한 번 알리는 글(번역 적용) — 무슨 일 + 할 일.</summary>
        public static string SaveFailedNotice => Loc.T("설정을 저장하지 못했어요. 잠시 뒤 [확인]을 다시 눌러 주세요.");

        /// <summary>
        /// [확인]이 화면 언어를 바꿔 앱을 다시 시작하는가 — 그때만 먼저 묻는다(스펙 §9-2, 확인 글은 Settings/ConfirmText.Language). committedLanguage = 지금 저장된
        /// 언어(Current), draftLanguage = [확인]이 저장할 언어(Draft). 둘 다 있고 다르면 true — SettingController가 커밋 뒤 다시 시작을 정하는 판정과 같다
        /// (저장된 언어가 없거나 고칠 판이 없으면 다시 시작하지 않는다).
        /// </summary>
        public static bool NeedsLanguageRestartConfirm(string committedLanguage, string draftLanguage)
            => committedLanguage != null && draftLanguage != null && !string.Equals(committedLanguage, draftLanguage, StringComparison.Ordinal);

        /// <summary>
        /// 닫기 요청(✕·Esc)의 다음 걸음 — 닫기 확인·언어 바꾸기 카드가 떠 있으면(alertVisible) Esc는 그 카드를 접고 ✕는 그대로 둔다. 인라인 확인 카드(설정 초기화·잠그기·
        /// 서버 다시 시작·내 목소리 등록 지우기·자비스 허용 모두 지우기)가 지금 탭에 펼쳐져 있으면(confirmOpen) Esc는 그 카드만 접는다 — 창은 남고 다음 Esc가 닫는다(C5·C6
        /// 검토 후속 I2). 그 밖(✕, 아무것도 떠 있지 않음)은 Continue — ✕는 펼친 카드가 있어도 지금처럼 닫으러 간다(펼쳐 둔 카드는 창을 다시 열 때 접는다).
        /// </summary>
        public static SettingsCloseStep CloseStep(bool alertVisible, bool confirmOpen, bool fromEscape)
        {
            if (alertVisible) return fromEscape ? SettingsCloseStep.HideAlert : SettingsCloseStep.KeepAlert;
            if (fromEscape && confirmOpen) return SettingsCloseStep.FoldConfirm;
            return SettingsCloseStep.Continue;
        }
    }
}
