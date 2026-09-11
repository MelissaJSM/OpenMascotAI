using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>앱 이름 한↔영 발음 유사 매칭 — 4차 스펙 §3.</summary>
    public class AppNameMatchTests
    {
        [TestCase("워드", "word")] [TestCase("위드", "word")] [TestCase("디스코드", "discord")] [TestCase("노션", "notion")]
        [TestCase("노숀", "notion")] [TestCase("슬랙", "slack")] [TestCase("발로란트", "valorant")] [TestCase("한글", "hangul")]
        [TestCase("카카오톡", "kakao talk")] [TestCase("피그마", "figma")] [TestCase("크롬", "chrome")] [TestCase("포토샵", "photoshop")]
        [TestCase("옵시디언", "obsidian")] [TestCase("줌", "zoom")] [TestCase("아웃룩", "outlook")] [TestCase("파워셀", "powershell")]
        [TestCase("스팀", "steam")] [TestCase("스포티파이", "spotify")] [TestCase("텔레그램", "telegram")] [TestCase("블렌더", "blender")]
        [TestCase("유니티", "unity")] [TestCase("파이어폭스", "firefox")] [TestCase("웨일", "whale")] [TestCase("엣지", "edge")]
        [TestCase("알집", "alzip")] [TestCase("오버워치", "overwatch")] [TestCase("마인크래프트", "minecraft")] [TestCase("파이참", "pycharm")]
        [TestCase("커서", "cursor")] [TestCase("도커", "docker")] [TestCase("팀즈", "teams")] [TestCase("반디집", "bandizip")]
        [TestCase("엑셀", "excel")] [TestCase("파워포인트", "powerpoint")]
        public void Skeleton_KoreanAndEnglish_Agree(string ko, string en)
            => Assert.AreEqual(AppNameMatch.Skeleton(en), AppNameMatch.Skeleton(ko), $"{ko} vs {en}");

        [Test]
        public void Romanize_Basic()
        {
            Assert.AreEqual("wodeu", AppNameMatch.Romanize("워드"));
            Assert.AreEqual("hangeul 2022", AppNameMatch.Romanize("한글 2022"));
            Assert.AreEqual("abc", AppNameMatch.Romanize("abc"));
            Assert.AreEqual("", AppNameMatch.Romanize(null));
        }

        [Test]
        public void Skeleton_IgnoresSpacesDigitsSymbols()
        {
            Assert.AreEqual(AppNameMatch.Skeleton("Word"), AppNameMatch.Skeleton("Word 2021"));
            Assert.AreEqual(AppNameMatch.Skeleton("notepad"), AppNameMatch.Skeleton("Notepad++"));
            Assert.AreEqual("", AppNameMatch.Skeleton("2021"));
            Assert.AreEqual("", AppNameMatch.Skeleton(""));
        }

        [TestCase("엣지", "Idle")] [TestCase("줌", "Zoom It")] [TestCase("커서", "Access")] [TestCase("노트", "unity")] [TestCase("디스크", "task manager")]
        public void Skeleton_MustNotCollide_OrOnlyWeakly(string a, string b)
            => Assert.AreNotEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score(a, b), $"{a} vs {b}");

        [Test]
        public void ShortSkeleton_NeedsVowelAgreement()
        {
            Assert.AreEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score("위드", "워드"), "ieu vs oeu = 1");
            Assert.AreEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score("코드", "code"));
            Assert.AreEqual(AppNameMatch.Near, AppNameMatch.Score("노트", "유니티"), "뼈대 nt는 같지만 모음열이 멀다 → 제안만");
            Assert.AreEqual(AppNameMatch.Near, AppNameMatch.Score("닥", "docker"));
        }

        [Test]
        public void Score_Levels()
        {
            Assert.AreEqual(AppNameMatch.Exact, AppNameMatch.Score("word", "Word"));
            Assert.AreEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score("Word", "Word 2021"), "첫 단어 정확 일치는 강한 후보(정확은 아님)");
            Assert.AreEqual(AppNameMatch.Near, AppNameMatch.Score("디스크", "task manager"), "첫 단어 뼈대 일치는 제안만(리뷰 I2)");
            Assert.AreEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score("위드", "Word"));
            Assert.AreEqual(AppNameMatch.SkeletonEqual, AppNameMatch.Score("hangul", "한글 2022"));
            Assert.AreEqual(AppNameMatch.Near, AppNameMatch.Score("디스코", "Discord"), "뼈대 편집 거리 1 = 제안만");
            Assert.AreEqual(AppNameMatch.None, AppNameMatch.Score("코드", "Xcode"));
            Assert.AreEqual(AppNameMatch.None, AppNameMatch.Score("", "x"));
            Assert.IsTrue(AppNameMatch.IsAutoPick(AppNameMatch.SkeletonEqual));
            Assert.IsFalse(AppNameMatch.IsAutoPick(AppNameMatch.Near));
        }

        [Test]
        public void BestGrouped_SameAppKoEn_IsOneCandidate()
        {
            var pairs = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("노션", "Notion.exe"), new KeyValuePair<string, string>("notion", "Notion.exe"),
                new KeyValuePair<string, string>("슬랙", "slack.exe"), new KeyValuePair<string, string>("slack", "slack.exe"),
            };
            Assert.AreEqual("노션", AppNameMatch.BestGrouped("노숀", pairs, out int s, out var sug), "같은 exe의 두 표기는 한 후보(리뷰 I1)");
            Assert.AreEqual(1, s); Assert.AreEqual(0, sug.Count);
            pairs.Add(new KeyValuePair<string, string>("nothing", "nothing.exe"));
            Assert.IsNull(AppNameMatch.BestGrouped("노숀", pairs, out _, out var sug2), "다른 앱과 동점이면 되묻는다");
            CollectionAssert.AreEquivalent(new[] { "노션", "nothing" }, sug2);
        }

        [Test]
        public void Best_UniqueSkeleton_AutoPicks_TiesAndNearOnlySuggest()
        {
            var apps = new List<string> { "Word", "Excel", "Discord", "Notion", "Wide", "Xcode", "Code" };
            Assert.AreEqual("Discord", AppNameMatch.Best("디스코드", apps, out int s1, out var sug1)); Assert.AreEqual(1, s1); Assert.AreEqual(0, sug1.Count);
            Assert.AreEqual("Notion", AppNameMatch.Best("노숀", apps, out _, out _));
            Assert.IsNull(AppNameMatch.Best("위드", apps, out int s2, out var sug2), "Word·Wide가 같은 뼈대·모음열 — 되묻는다");
            Assert.AreEqual(1, s2); CollectionAssert.AreEquivalent(new[] { "Word", "Wide" }, sug2);
            Assert.AreEqual("Word", AppNameMatch.Best("위드", new[] { "Word", "Wide Angle" }, out _, out _), "첫 단어 일치는 제안까지라 Word가 유일한 강한 후보");
            Assert.IsNull(AppNameMatch.Best("디스코", apps, out int s3, out var sug3), "편집 거리 1은 제안만");
            Assert.AreEqual(2, s3); CollectionAssert.AreEqual(new[] { "Discord" }, sug3);
            Assert.AreEqual("Code", AppNameMatch.Best("코드", apps, out int s4, out _)); Assert.AreEqual(1, s4);
            Assert.AreEqual("Excel", AppNameMatch.Best("excel", apps, out int s5, out _), "정확 일치가 최우선"); Assert.AreEqual(0, s5);
            Assert.IsNull(AppNameMatch.Best("google", new[] { "Google Chrome", "Google Drive" }, out int s7, out var sug7), "첫 단어 정확 일치가 여럿이면 되묻는다(리뷰 I3)");
            Assert.AreEqual(1, s7); Assert.AreEqual(2, sug7.Count);
            Assert.AreEqual("Google Chrome", AppNameMatch.Best("google", new[] { "Google Chrome", "Notepad" }, out _, out _));
            Assert.IsNull(AppNameMatch.Best("디스크", new[] { "task manager", "Notepad" }, out int s8, out var sug8), "'디스크'로 작업 관리자를 켜지 않는다");
            Assert.AreEqual(2, s8); CollectionAssert.AreEqual(new[] { "task manager" }, sug8);
            Assert.IsNull(AppNameMatch.Best("블루투스", apps, out int s6, out var sug6)); Assert.AreEqual(-1, s6); Assert.AreEqual(0, sug6.Count);
            Assert.IsNull(AppNameMatch.Best("x", null, out _, out _));
        }
    }
}
