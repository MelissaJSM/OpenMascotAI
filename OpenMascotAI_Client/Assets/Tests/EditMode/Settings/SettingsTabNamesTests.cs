// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsTabNamesTests.cs
// 설정 창 탭 이름 규칙(SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4) — 지금 이름·옛 이름 별칭·숫자·-settingstab의 b/m 지시.
// 탭 목록은 지금(14탭)과 합친 뒤(11탭)의 TabsEnum 이름을 그대로 적어 두 시점의 동작을 함께 고정한다.
// EN: Settings tab-name resolver — current names, old-name aliases (only once the old tab is gone), numbers, and b/m scroll hints.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsTabNamesTests
    {
        // 지금 TabsEnum(값 = 메뉴 자리) — GUI/UISettingEnums.cs
        static readonly string[] Now =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Sound", "Server", "Etc", "Lock", "Password", "Update", "Reset", "Debug", "Guide", "About" };
        // 탭을 합친 뒤(스펙 §2-1 — Sound·Password·Reset이 빠지고 값을 다시 매긴다)
        static readonly string[] Merged =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };

        [TestCase("Jarvis", 2)]
        [TestCase("jarvis", 2)]
        [TestCase("  Etc ", 6)]
        [TestCase("Sound", 4)]       // 지금은 사운드 탭이 따로 있다 — 별칭을 쓰지 않는다
        [TestCase("Password", 8)]
        [TestCase("Reset", 10)]
        [TestCase("13", 13)]
        [TestCase("0", 0)]
        public void Now_NamesAndNumbersOpenTheirOwnTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Now, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("Sound", 3)]       // → Voice(소리·마이크)
        [TestCase("password", 6)]    // → Lock
        [TestCase("RESET", 5)]       // → Etc(일반 탭 맨 아래 '설정 초기화')
        [TestCase("Debug", 10)]
        [TestCase("4", 4)]
        public void Merged_OldNamesFollowTheAliases(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("Nope")]
        [TestCase("14")]
        [TestCase("-1")]
        [TestCase("+3")]
        [TestCase("Live2D, Graphic")]
        public void Unknown_IsRejected(string entry)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Now, out var index), Is.False, entry ?? "(null)");
            Assert.That(index, Is.EqualTo(-1));
        }

        [Test]
        public void NullTabList_IsRejected()
        {
            Assert.That(SettingsTabNames.TryResolve("Jarvis", null, out _), Is.False);
        }

        [TestCase("6", 6, SettingsTabScroll.None)]
        [TestCase("6b", 6, SettingsTabScroll.Bottom)]
        [TestCase("6M", 6, SettingsTabScroll.Middle)]
        [TestCase("Etcb", 6, SettingsTabScroll.Bottom)]
        [TestCase("Jarvism", 2, SettingsTabScroll.Middle)]
        [TestCase("Debug", 11, SettingsTabScroll.None)]
        [TestCase(" Soundb ", 4, SettingsTabScroll.Bottom)]
        public void WalkEntry_ReadsTabAndScrollHint(string raw, int expected, SettingsTabScroll scroll)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out var index, out var got), Is.True, raw);
            Assert.That(index, Is.EqualTo(expected), raw);
            Assert.That(got, Is.EqualTo(scroll), raw);
        }

        [TestCase("b")]
        [TestCase("Nopeb")]
        [TestCase("6x")]
        [TestCase("")]
        public void WalkEntry_RejectsUnknown(string raw)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out _, out var scroll), Is.False, raw);
            Assert.That(scroll, Is.EqualTo(SettingsTabScroll.None));
        }
    }
}
