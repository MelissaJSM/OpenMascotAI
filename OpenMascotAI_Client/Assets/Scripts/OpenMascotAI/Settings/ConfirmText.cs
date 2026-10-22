// ──────────────────────────────────────────────────────────────────────────────
// Settings/ConfirmText.cs
// 새로 붙이는 확인 창의 문구(순수 — 스펙 2026-10-16 character-app-ui §9-2, 공통 설계 §5-4: 제목은 하려는 일, 본문은 무엇이 바뀌거나 지워지는지와 되돌릴 수
// 있는지, 버튼은 동사). 캐릭터 앱 C5 — 일반 탭 언어 바꾸기([확인]이 앱을 다시 시작한다 — 묻는 판정은 Layout/SettingsFooterModel.NeedsLanguageRestartConfirm).
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView(설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 언어 바꾸기 카드).
// EditMode ConfirmTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Copy for the new confirmations (spec §9-2) — the title says what is about to happen, the body what changes or goes and whether it
//     can be undone, the buttons are verbs. C5: changing the UI language (OK restarts the app).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>확인 창 문구(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class ConfirmText
    {
        /// <summary>확인 창의 [취소] — 아무것도 하지 않고 접는다.</summary>
        public static string Cancel => Loc.T("취소");

        // ── 일반 탭 · 언어 바꾸기([확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만) ──
        /// <summary>카드 머리 — 하려는 일.</summary>
        public static string LanguageTitle => Loc.T("언어 바꾸기");
        /// <summary>본문 — 바꾸면 앱이 다시 시작된다.</summary>
        public static string Language => Loc.T("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?");
        /// <summary>확인 버튼 — 저장하고 다시 시작한다([취소]는 설정 창에 그대로 남는다).</summary>
        public static string LanguageOk => Loc.T("저장하고 다시 시작");
    }
}
