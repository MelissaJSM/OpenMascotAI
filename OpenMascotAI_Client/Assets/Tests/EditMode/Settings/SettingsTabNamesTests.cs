// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsTabNamesTests.cs
// 설정 창 탭 이름 규칙(SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4) — 지금 이름·옛 이름 별칭·숫자·-settingstab의 b/m 지시·옛 탭이 된 카드.
// 탭 목록은 2026-10 탭 재구성 전(14탭)과 뒤(11탭 — 지금 TabsEnum)의 이름을 그대로 적어 두 목록의 동작을 함께 고정한다.
// EN: Settings tab-name resolver — current names, old-name aliases (only once the old tab is gone), numbers, b/m scroll hints and
//     the card an old tab became.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsTabNamesTests
    {
        // 2026-10 탭 재구성 전 TabsEnum(14탭, 값 = 메뉴 자리) — 옛 목록을 넘기면 옛 이름이 그대로 그 탭을 연다
        static readonly string[] Before =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Sound", "Server", "Etc", "Lock", "Password", "Update", "Reset", "Debug", "Guide", "About" };
        // 지금 TabsEnum(C2부터 — GUI/UISettingEnums.cs, 스펙 §2-1: Sound·Password·Reset이 빠지고 값을 다시 매겼다)
        static readonly string[] Merged =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };

        [TestCase("Jarvis", 2)]
        [TestCase("jarvis", 2)]
        [TestCase("  Etc ", 6)]
        [TestCase("Sound", 4)]       // 옛 목록에는 사운드 탭이 따로 있다 — 별칭을 쓰지 않는다
        [TestCase("Password", 8)]
        [TestCase("Reset", 10)]
        [TestCase("13", 13)]
        [TestCase("0", 0)]
        public void Before_NamesAndNumbersOpenTheirOwnTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Before, out var index), Is.True, entry);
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

        [TestCase("일반", 5)]            // 화면 이름(나브 라벨 — 캐릭터 앱 C7, C2 검토 후속)
        [TestCase(" 소리·마이크 ", 3)]
        [TestCase("서버 연결 탭", 4)]      // 끝의 ' 탭'은 뗀다
        [TestCase("개발자 도구", 10)]
        public void Merged_ScreenNamesOpenTheirTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [Test]
        public void ScreenNameOf_IsTheNavLabel_ForEveryTab()
        {
            // 자비스 open_tab 결과 글이 내부 이름('Etc') 대신 화면 이름('일반')을 말한다 — 지금 탭 모두에 이름이 있다
            Assert.That(SettingsTabNames.ScreenNameOf("Etc"), Is.EqualTo(SettingsLayoutSpec.TabGeneral));
            Assert.That(SettingsTabNames.ScreenNameOf("Voice"), Is.EqualTo("소리·마이크"));
            Assert.That(SettingsTabNames.ScreenNameOf("Nope"), Is.EqualTo("Nope"), "모르는 이름은 그대로");
            foreach (var tab in Merged)
                Assert.That(SettingsTabNames.ScreenNames.ContainsKey(tab), Is.True, tab + " — 화면 이름이 없다");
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
            Assert.That(SettingsTabNames.TryResolve(entry, Before, out var index), Is.False, entry ?? "(null)");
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
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Before, out var index, out var got), Is.True, raw);
            Assert.That(index, Is.EqualTo(expected), raw);
            Assert.That(got, Is.EqualTo(scroll), raw);
        }

        [TestCase("b")]
        [TestCase("Nopeb")]
        [TestCase("6x")]
        [TestCase("")]
        public void WalkEntry_RejectsUnknown(string raw)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Before, out _, out var scroll), Is.False, raw);
            Assert.That(scroll, Is.EqualTo(SettingsTabScroll.None));
        }

        // ── 항목 끝의 '@카드' — 그 탭을 연 뒤 그 카드가 보이게(캐릭터 앱 C13 — 설명서 그림: 일반 탭 리얼톡 카드) ──
        [TestCase("Etc@RealTalkCard", "Etc", "RealTalkCard")]
        [TestCase(" Etc @ RealTalkCard ", "Etc", "RealTalkCard")]
        [TestCase("Etcb", "Etcb", null)]          // '@'가 없다 — 항목 그대로
        [TestCase("@RealTalkCard", "@RealTalkCard", null)]   // 탭이 비었다
        [TestCase("Etc@", "Etc@", null)]           // 카드가 비었다
        [TestCase(null, "", null)]
        public void WalkEntry_SplitsTheRevealCard(string raw, string entry, string card)
        {
            Assert.That(SettingsTabNames.SplitRevealCard(raw, out var got), Is.EqualTo(entry), raw);
            Assert.That(got, Is.EqualTo(card), raw);
        }

        // ── 지금 목록(11탭)에서의 -settingstab — 옛 촬영 스크립트의 이름 항목도 별칭으로 열린다 ──
        [TestCase("Etcb", 5, SettingsTabScroll.Bottom)]
        [TestCase("Soundb", 3, SettingsTabScroll.Bottom)]
        [TestCase("Resetb", 5, SettingsTabScroll.Bottom)]
        [TestCase("Debug", 10, SettingsTabScroll.None)]
        public void Merged_WalkEntry_ReadsTabAndScrollHint(string raw, int expected, SettingsTabScroll scroll)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Merged, out var index, out var got), Is.True, raw);
            Assert.That(index, Is.EqualTo(expected), raw);
            Assert.That(got, Is.EqualTo(scroll), raw);
        }

        // ── 옛 탭이 된 카드(스펙 §2-4 — 비밀번호 → 잠금 탭 '비밀번호 바꾸기', 초기화 → 일반 탭 맨 아래 '설정 초기화') ──
        [TestCase("Reset", "ResetCard")]
        [TestCase(" RESET ", "ResetCard")]
        [TestCase("password", "PasswordCard")]
        [TestCase("Sound", null)]        // 소리·마이크 탭 맨 위가 스피커 카드 — 따로 스크롤하지 않는다
        [TestCase("Etc", null)]          // 지금 이름 — 별칭이 아니다
        [TestCase("5", null)]
        [TestCase("Nope", null)]
        public void Merged_AliasesRevealTheCardTheOldTabBecame(string entry, string card)
        {
            Assert.That(SettingsTabNames.RevealCardOf(entry, Merged), Is.EqualTo(card), entry);
        }

        [Test]
        public void Before_OldTabsStillExist_SoNothingIsRevealed()
        {
            Assert.That(SettingsTabNames.RevealCardOf("Reset", Before), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf("Password", Before), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf("Reset", null), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf(null, Merged), Is.Null);
        }

        // ── 별칭 대상이 지금 탭에 있는가(C1 검토 후속 M7 — 기동 자가 점검) ──
        [Test]
        public void AliasTargets_AllExistInTheMergedTabs()
        {
            Assert.That(SettingsTabNames.MissingAliasTargets(Merged), Is.Empty);
            Assert.That(SettingsTabNames.MissingAliasTargets(new[] { "live2d", "VOICE", "lock", "etc" }), Is.Empty, "대소문자 무시");
        }

        [Test]
        public void AliasTargets_MissingOnesAreListedOnce()
        {
            Assert.That(SettingsTabNames.MissingAliasTargets(new[] { "Live2D", "Voice" }), Is.EquivalentTo(new[] { "Lock", "Etc" }));
            Assert.That(SettingsTabNames.MissingAliasTargets(null), Is.EquivalentTo(new[] { "Voice", "Lock", "Etc" }));
        }

        // ── 사용자가 말하는 이름(캐릭터 앱 C9 — C7·C8 검토 후속 M-4: 자비스 모델은 사용자 말을 그대로 넘긴다) ──
        [TestCase("서버", 4)]
        [TestCase("소리", 3)]
        [TestCase("마이크", 3)]
        [TestCase("비밀번호", 6)]
        [TestCase("일반탭", 5)]             // 끝의 '탭' — 띄어 쓰지 않아도
        [TestCase("서버연결", 4)]           // 공백 없이
        [TestCase("소리 마이크", 3)]        // '·' 대신 공백
        [TestCase("설정 초기화", 5)]
        [TestCase("General", 5)]            // 영어 화면 이름 — 한국어 화면(테스트는 한국어 원문)에서도
        [TestCase("general tab", 5)]
        [TestCase("Sound & mic", 3)]
        [TestCase("Developer tools", 10)]
        public void Merged_SpokenAndEnglishNamesOpenTheirTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("비밀번호", "PasswordCard")]
        [TestCase("비밀번호 탭", "PasswordCard")]
        [TestCase("초기화", "ResetCard")]
        [TestCase("서버", null)]
        public void Merged_SpokenOldTabsRevealTheirCard(string entry, string card)
        {
            Assert.That(SettingsTabNames.RevealCardOf(entry, Merged), Is.EqualTo(card), entry);
        }

        [Test]
        public void SpokenNames_AllPointAtCurrentTabs()
        {
            foreach (var kv in SettingsTabNames.SpokenNames)
                Assert.That(System.Array.IndexOf(Merged, kv.Value), Is.GreaterThanOrEqualTo(0), kv.Key + " → " + kv.Value);
            foreach (var tab in Merged)
                Assert.That(SettingsTabNames.EnglishScreenNames.ContainsKey(tab), Is.True, tab + " — 영어 화면 이름이 없다");
        }

        [Test]
        public void EnglishScreenNames_MatchTheTranslationTable()
        {
            // 영어 화면 이름 표는 번역 표(Resources/Localization/en.json)의 나브 라벨 영어와 같아야 한다 — 번역을 고치면 여기도
            var table = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources", "Localization", "en.json"));
            try
            {
                Assert.That(OpenMascotAI.Localization.Loc.Init(OpenMascotAI.Localization.Loc.English, table), Is.True, "영어 번역 표를 읽지 못했다");
                foreach (var kv in SettingsTabNames.ScreenNames)
                    Assert.That(SettingsTabNames.EnglishScreenNames[kv.Key], Is.EqualTo(OpenMascotAI.Localization.Loc.T(kv.Value)), kv.Key);
                Assert.That(SettingsTabNames.TryResolve("General", Merged, out var index) && index == 5, Is.True, "영어 화면에서도 같다");
            }
            finally
            {
                OpenMascotAI.Localization.Loc.ResetForTests();   // 다른 테스트는 한국어 원문을 본다
            }
        }

        [Test]
        public void NotFoundResult_NamesTheValueAndTheTabs()
        {
            Assert.That(SettingsTabNames.TryResolve("볼륨", Merged, out _), Is.False);
            var result = SettingsTabNames.NotFoundResult("볼륨", Merged, developerShown: false);
            StringAssert.StartsWith("'볼륨' 탭을 찾지 못했어요 — 탭 이름: 캐릭터, 그래픽, 자비스, 소리·마이크, 서버 연결, 일반", result);
            StringAssert.DoesNotContain("개발자 도구", result, "숨은 탭은 알려 주지 않는다");
            StringAssert.Contains("개발자 도구", SettingsTabNames.NotFoundResult("볼륨", Merged, developerShown: true));
            StringAssert.StartsWith("탭 이름이 비어 있어요", SettingsTabNames.NotFoundResult(" ", Merged, developerShown: false));
        }
    }
}
