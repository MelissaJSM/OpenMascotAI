// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsTabNames.cs
// 설정 창 탭을 이름으로 찾는 순수 규칙(스펙 2026-10-16 character-app-ui §2-4) — 자비스 'mascot open_tab'과 무인 촬영 인자 -settingstab이 함께 쓴다.
// 탭 이름은 GUI/UISettingEnums.TabsEnum의 이름(값 = 메뉴 자리)이고, 부르는 쪽(Assembly-CSharp)이 Enum.GetNames로 넘긴다 — 이 어셈블리는 GUI를 모른다.
// 옛 이름 별칭(Sound→Voice, Password→Lock, Reset→Etc)은 그 이름이 지금 탭 목록에 없을 때만 쓴다 — 탭을 합치는 단계(C2)가 TabsEnum에서
// Sound·Password·Reset을 빼면 그때부터 별칭이 동작하고, 그 전에는 같은 이름의 탭이 그대로 열린다. 숫자는 지금 값(메뉴 자리)이다.
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
//     when the name is not a current tab (they become active once the tab merge removes Sound/Password/Reset from TabsEnum).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Settings
{
    /// <summary>-settingstab 항목의 스크롤 지시 — 그대로·맨 아래·가운데.</summary>
    public enum SettingsTabScroll { None, Bottom, Middle }

    /// <summary>설정 창 탭 이름·옛 이름 별칭·숫자를 탭 자리로 바꾸는 순수 규칙(EditMode SettingsTabNamesTests).</summary>
    public static class SettingsTabNames
    {
        /// <summary>옛 탭 이름 → 합친 뒤의 탭 이름(스펙 §2-2·§2-4). 지금 탭 목록에 옛 이름이 있으면 쓰지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sound"] = "Voice",
            ["Password"] = "Lock",
            ["Reset"] = "Etc",
        };

        /// <summary>
        /// 항목(탭 이름·옛 이름·숫자, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자. 못 읽으면 false(index -1).
        /// </summary>
        public static bool TryResolve(string entry, IReadOnlyList<string> tabNames, out int index)
        {
            index = -1;
            var v = (entry ?? "").Trim();
            if (v.Length == 0 || tabNames == null) return false;
            int found = IndexOfName(tabNames, v);
            if (found < 0 && Aliases.TryGetValue(v, out var target)) found = IndexOfName(tabNames, target);
            if (found < 0 && int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n < tabNames.Count) found = n;
            index = found;
            return found >= 0;
        }

        /// <summary>
        /// -settingstab 항목 하나 — 탭(TryResolve) 뒤에 b(맨 아래로)·m(가운데로)를 붙일 수 있다("6b"·"Etcb"). 항목 그대로 탭으로 읽히면
        /// 끝 글자를 지시로 보지 않는다(이름이 b·m으로 끝나는 탭이 생겨도 깨지지 않게). 못 읽으면 false.
        /// </summary>
        public static bool TryParseWalkEntry(string raw, IReadOnlyList<string> tabNames, out int index, out SettingsTabScroll scroll)
        {
            scroll = SettingsTabScroll.None;
            var v = (raw ?? "").Trim();
            if (TryResolve(v, tabNames, out index)) return true;
            if (v.Length < 2) return false;
            char last = char.ToLowerInvariant(v[v.Length - 1]);
            var want = last == 'b' ? SettingsTabScroll.Bottom : last == 'm' ? SettingsTabScroll.Middle : SettingsTabScroll.None;
            if (want == SettingsTabScroll.None || !TryResolve(v.Substring(0, v.Length - 1), tabNames, out index)) return false;
            scroll = want;
            return true;
        }

        /// <summary>대소문자를 무시하고 같은 이름의 자리. 없으면 -1.</summary>
        static int IndexOfName(IReadOnlyList<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++)
                if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
