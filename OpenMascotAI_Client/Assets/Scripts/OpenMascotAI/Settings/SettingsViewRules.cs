// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsViewRules.cs
// 설정 창 보기 규칙(순수 — 스펙 2026-10-16 character-app-ui §2-2·§4-3, C1 검토 후속 I2·C2 검토 후속 M2): 고급 전용 탭이 지금 보기에서 숨는가, 메뉴 칸
// (NavRail/NavButtons의 직계 자식 — 탭 버튼·구분선)마다 보일지, '고급 설정 보기'를 끈 뒤 옮겨 갈 탭, 기본 카드 안 "고급" 소제목이 보일지(뒤 고급 줄이
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다), 그래픽 탭 '직접 설정' 안내 두 줄이 보일지(캐릭터 앱 C4a),
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(캐릭터 앱 C4b)와 그 카드의 받기 진행 칸을 다시 열 때 보일지(실패·취소 글이 남게 — 캐릭터 앱 C9).
// 씬에서 찾고 SetActive 하는 쪽은 GUI/SettingsUi/SettingsViewFilter·GraphicsCustomNotes·VadCardView. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
// EN: Pure settings-view rules — whether an advanced-only tab is hidden, which nav-rail children (tab buttons and the divider before
//     them) show, which tab to move to after turning advanced off, and whether an "Advanced" sub-heading shows (only while one of its
//     rows is context-visible). Applied by SettingsViewFilter.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 메뉴(NavRail/NavButtons) 직계 자식 한 칸의 종류.</summary>
    public enum NavChildKind
    {
        /// <summary>버튼도 구분선도 아니다 — 건드리지 않는다.</summary>
        Other,
        /// <summary>탭 버튼 — k번째 버튼이 탭 k(SettingTabOrderBaker가 TabsEnum 순서로 굽는다).</summary>
        Button,
        /// <summary>묶음 구분선(이름 앞붙이 "Divider_") — 바로 뒤 버튼과 함께 보이고 숨는다.</summary>
        Divider,
    }

    /// <summary>설정 창 보기 규칙(순수, EditMode SettingsViewRulesTests).</summary>
    public static class SettingsViewRules
    {
        /// <summary>그 페이지(탭의 페이지 오브젝트 이름)가 지금 보기에서 숨는가 — 페이지 통째 단계가 그 보기에서 보이지 않을 때(개발자 도구 = 고급 전용). 이름이 없으면 false.</summary>
        public static bool IsPageHidden(string page, bool advanced)
            => page != null && SettingLevels.TryGetPageLevel(page, out var level) && !SettingLevels.IsShown(level, advanced);

        /// <summary>
        /// 메뉴 칸마다 보일지(kinds와 같은 길이) — 버튼은 숨은 탭이면 false·아니면 true, 버튼 바로 앞 구분선은 그 버튼과 같은 값, 그 밖의 칸(버튼 앞이 아닌 구분선
        /// 포함)은 null(건드리지 않는다). tabHidden(탭 번호)는 숨은 탭인가.
        /// </summary>
        public static bool?[] NavChildVisibility(IReadOnlyList<NavChildKind> kinds, Func<int, bool> tabHidden)
        {
            if (kinds == null) return new bool?[0];
            var result = new bool?[kinds.Count];
            int tab = 0;
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] != NavChildKind.Button) continue;
                bool show = tabHidden == null || !tabHidden(tab);
                tab++;
                result[i] = show;
                if (i > 0 && kinds[i - 1] == NavChildKind.Divider) result[i - 1] = show;
            }
            return result;
        }

        /// <summary>
        /// '고급 설정 보기'를 바꾼 뒤 옮겨 갈 탭(스펙 §2-2) — 끄는데(advancedOn false) 설정 창이 열려 있고 지금 탭이 숨으면 fallbackTab(캐릭터), 아니면 null(그대로).
        /// </summary>
        public static int? TabAfterViewChange(bool advancedOn, bool settingsOpen, int currentTab, Func<int, bool> tabHidden, int fallbackTab)
            => !advancedOn && settingsOpen && tabHidden != null && tabHidden(currentTab) ? fallbackTab : (int?)null;

        /// <summary>
        /// 기본 카드 안 "고급" 소제목이 상황으로 보일지(C2 검토 후속 M2) — 뒤따르는 고급 줄 가운데 하나라도 상황으로 보이면 true(단계로 숨는 것은 소제목 자신의
        /// 단계 표지가 따로 맡는다). 뒤 줄이 없거나 모두 숨으면 false — 머리만 남은 "고급"을 보이지 않는다.
        /// </summary>
        public static bool HeaderVisible(IReadOnlyList<bool> tailContextVisible)
        {
            if (tailContextVisible == null) return false;
            for (int i = 0; i < tailContextVisible.Count; i++)
                if (tailContextVisible[i]) return true;
            return false;
        }

        /// <summary>
        /// 그래픽 탭 기본 보기의 '직접 설정' 안내 줄("세부 값은 고급 설정에서 바꿀 수 있어요" [보기] — 스펙 §3-2)이 보일지 — 고급을 끈 보기에서 화면 품질이
        /// '직접 설정'일 때만(세부 값이 쓰이는데 그 칸들이 고급이라 숨어 있다).
        /// </summary>
        public static bool CustomDetailsHintVisible(bool advanced, bool custom) => !advanced && custom;

        /// <summary>
        /// 그래픽 탭 고급 보기의 안내 줄("세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요…" [직접 설정으로 바꾸기] — 스펙 §3-2)이 보일지 — 고급을 켠 보기에서
        /// 화면 품질이 '직접 설정'이 아닐 때만(세부 칸이 흐려진 까닭을 알린다).
        /// </summary>
        public static bool CustomOnlyNoteVisible(bool advanced, bool custom) => advanced && !custom;

        /// <summary>
        /// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(스펙 §3-4 — 캐릭터 앱 C4b): 파일이 없으면 어느 보기에서나(받기 줄 — 음성 인식에 필요하다), 있으면
        /// 고급 보기에서만('있음' 줄). 기본 보기에서 파일이 있을 때 머리만 남은 빈 카드를 보이지 않는다.
        /// </summary>
        public static bool VoiceDetectionCardVisible(bool fileExists, bool advanced) => !fileExists || advanced;

        /// <summary>
        /// 그 카드의 받기 진행 칸(진행 막대·퍼센트·남은 시간 자리의 실패·취소 글)을 페이지를 다시 열 때 보일지(캐릭터 앱 C9 — C4b 검토 후속 M1: 전에는 탭을 다시 열면
        /// 받기 실패 이유가 사라졌다). 받는 중이면 null — 진행 칸은 받기가 맡는다(부르는 쪽이 건드리지 않는다). 파일이 있으면 보인다(옛 OnTabVoice와 같다 — 기본 보기에서는
        /// 카드째 숨는다), 없으면 지난 받기가 남긴 실패·취소 글이 있을 때만(처음에는 [받기]를 누르기 전까지 숨김).
        /// </summary>
        public static bool? VoiceDetectionStatusVisible(bool fileExists, bool downloading, bool hasResultLine)
            => downloading ? (bool?)null : fileExists || hasResultLine;
    }
}
