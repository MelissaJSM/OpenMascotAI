// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsTabNames.cs
// 설정 창 탭을 이름으로 찾는 순수 규칙(스펙 2026-10-16 character-app-ui §2-4) — 자비스 'mascot open_tab'과 무인 촬영 인자 -settingstab이 함께 쓴다.
// 탭 이름은 GUI/UISettingEnums.TabsEnum의 이름(값 = 메뉴 자리)이고, 부르는 쪽(Assembly-CSharp)이 Enum.GetNames로 넘긴다 — 이 어셈블리는 GUI를 모른다.
// 옛 이름 별칭(Sound→Voice, Password→Lock, Reset→Etc)은 그 이름이 지금 탭 목록에 없을 때만 쓴다 — 2026-10 탭 재구성(C2)이 TabsEnum에서
// Sound·Password·Reset을 빼서 지금은 별칭이 동작한다(옛 14탭 목록을 넘기면 같은 이름의 탭이 그대로 열린다). 숫자는 지금 값(메뉴 자리)이다.
// 옛 탭이 합친 탭의 한 카드가 된 경우(비밀번호 → 잠금 탭 '비밀번호 바꾸기', 초기화 → 일반 탭 맨 아래 '설정 초기화')는 RevealCardOf가 그 카드를 알려
// 준다 — 부르는 쪽이 탭을 연 뒤 그 카드가 보이게 스크롤한다(SettingController.OpenAtTabRevealing). 화면에 보이는 탭 이름(ScreenNames — 나브 라벨, 캐릭터 앱 C7)도
// 받고(모델이 '일반'·'소리·마이크'를 넘겨도 그 탭), 자비스 결과 글은 그 이름으로 말한다(ScreenNameOf — 'Etc'가 아니라 '일반').
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
//     when the name is not a current tab (active since the tab merge removed Sound/Password/Reset); RevealCardOf names the card an
//     old tab became inside the merged tab.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Localization;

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

        /// <summary>옛 탭 이름 → 합친 탭 안에서 그 탭이 된 카드(스펙 §2-2·§2-4). Sound는 소리·마이크 탭 맨 위(스피커 카드)라 따로 스크롤하지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, string> AliasRevealCards = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Password"] = SettingsLayoutSpec.PasswordCardId,
            ["Reset"] = SettingsLayoutSpec.ResetCardId,
        };

        /// <summary>
        /// TabsEnum 이름 → 화면에 보이는 탭 이름(SettingsLayoutSpec.Tab* — 나브 라벨의 한국어 원문, 캐릭터 앱 C7 — C2 검토 후속). 자비스 open_tab 결과 글이 내부 이름('Etc') 대신
        /// 이 이름('일반')을 말하고(모델이 그대로 옮겨 말한다), 모델이 화면 이름을 넘겨도 그 탭을 연다(TryResolve). 탭을 더하면 여기에도 — EditMode가 지금 탭 모두를 본다.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> ScreenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Live2D"] = SettingsLayoutSpec.TabCharacter,
            ["Graphic"] = SettingsLayoutSpec.TabGraphic,
            ["Jarvis"] = SettingsLayoutSpec.TabJarvis,
            ["Voice"] = SettingsLayoutSpec.TabSoundMic,
            ["Server"] = SettingsLayoutSpec.TabServer,
            ["Etc"] = SettingsLayoutSpec.TabGeneral,
            ["Lock"] = SettingsLayoutSpec.TabLock,
            ["Update"] = SettingsLayoutSpec.TabUpdate,
            ["Guide"] = SettingsLayoutSpec.TabHelp,
            ["About"] = SettingsLayoutSpec.TabAbout,
            ["Debug"] = SettingsLayoutSpec.TabDeveloper,
        };

        /// <summary>TabsEnum 이름의 화면 이름(ScreenNames — 한국어 원문). 모르는 이름이면 그대로.</summary>
        public static string ScreenNameOf(string tabName)
            => tabName != null && ScreenNames.TryGetValue(tabName, out var screen) ? screen : tabName;

        /// <summary>
        /// 항목(탭 이름·옛 이름·숫자·화면 이름, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자, 그다음 화면 이름(ScreenNames — 한국어 원문이나 지금 언어의
        /// 번역, 끝의 ' 탭'·' tab'은 뗀다 — 캐릭터 앱 C7). 못 읽으면 false(index -1).
        /// </summary>
        public static bool TryResolve(string entry, IReadOnlyList<string> tabNames, out int index)
        {
            index = -1;
            var v = (entry ?? "").Trim();
            if (v.Length == 0 || tabNames == null) return false;
            int found = IndexOfName(tabNames, v);
            if (found < 0 && Aliases.TryGetValue(v, out var target)) found = IndexOfName(tabNames, target);
            if (found < 0 && int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n < tabNames.Count) found = n;
            if (found < 0) found = IndexOfScreenName(tabNames, v);
            index = found;
            return found >= 0;
        }

        /// <summary>화면 이름(한국어 원문 또는 지금 언어의 번역 — 끝의 ' 탭'·' tab'은 뗀다)으로 찾은 탭 자리. 없으면 -1.</summary>
        static int IndexOfScreenName(IReadOnlyList<string> tabNames, string v)
        {
            var name = StripTabWord(v);
            foreach (var kv in ScreenNames)
                if (string.Equals(name, kv.Value, StringComparison.OrdinalIgnoreCase) || string.Equals(name, Loc.T(kv.Value), StringComparison.OrdinalIgnoreCase))
                    return IndexOfName(tabNames, kv.Key);
            return -1;
        }

        /// <summary>끝의 ' 탭'(한국어)·' tab'(영어, 대소문자 무시)을 뗀다 — "일반 탭"·"General tab".</summary>
        static string StripTabWord(string v)
        {
            if (v.EndsWith(" 탭", StringComparison.Ordinal)) return v.Substring(0, v.Length - 2).TrimEnd();   // loc-ignore — 입력 값 매칭
            if (v.EndsWith(" tab", StringComparison.OrdinalIgnoreCase)) return v.Substring(0, v.Length - 4).TrimEnd();
            return v;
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

        /// <summary>
        /// 항목이 옛 이름 별칭으로 탭을 찾았을 때, 그 탭에서 보이게 스크롤할 카드 이름(AliasRevealCards). 지금 탭 이름·숫자로 찾았거나(별칭을 쓰지 않음),
        /// 옮긴 카드가 없는 별칭(Sound)이거나, 못 찾으면 null. -settingstab의 끝 b·m 지시는 보지 않는다.
        /// </summary>
        public static string RevealCardOf(string entry, IReadOnlyList<string> tabNames)
        {
            var v = (entry ?? "").Trim();
            if (v.Length == 0 || tabNames == null || IndexOfName(tabNames, v) >= 0) return null;
            if (!Aliases.TryGetValue(v, out var target) || IndexOfName(tabNames, target) < 0) return null;
            return AliasRevealCards.TryGetValue(v, out var card) ? card : null;
        }

        /// <summary>
        /// 별칭이 가리키는 탭 이름 가운데 지금 탭 목록(tabNames — TabsEnum 이름)에 없는 것(C1 검토 후속 M7 — 기동 자가 점검 GUI/SettingsUi/SettingsLayoutCheck가 부른다).
        /// TabsEnum 이름을 바꾸고 별칭을 그대로 두면 옛 이름이 아무 탭도 열지 못한다. 목록이 없으면 별칭 대상 모두.
        /// </summary>
        public static List<string> MissingAliasTargets(IReadOnlyList<string> tabNames)
        {
            var missing = new List<string>();
            foreach (var target in Aliases.Values)
                if ((tabNames == null || IndexOfName(tabNames, target) < 0) && !missing.Contains(target)) missing.Add(target);
            return missing;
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
