// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/AboutTextTests.cs
// 정보 탭 런타임 글(Layout/AboutText — 캐릭터 앱 C4d, 스펙 2026-10-16 character-app-ui §3-8·§14-16): 이름과 버전, 링크 넷의 차례·주소(사용설명서는 언어별),
// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '문의' 링크 안에만), 소개 한 줄은 해요체, 링크 사이는 가운뎃점 앞뒤 두 칸(캐릭터 앱 C9),
// 펼친 라이브러리 링크 줄의 씬 색(순수 파랑)은 강조색으로(캐릭터 앱 C9).
// EN: About tab runtime copy — title, the four links (manual URL per language), the visible text and the intro line.
// ──────────────────────────────────────────────────────────────────────────────
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class AboutTextTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        /// <summary>TMP가 그리는 글 — 태그를 걷는다(화면 글 검사도 GetParsedText로 태그 없는 글을 본다).</summary>
        static string Visible(string rich) => Regex.Replace(rich, "<[^>]+>", "");

        [Test]
        public void Title_AppNameAndVersion()
        {
            Assert.That(AboutText.Title("v1.2.3"), Is.EqualTo("OpenMascotAI v1.2.3"));
            Assert.That(AboutText.Title(""), Is.EqualTo("OpenMascotAI"));
            Assert.That(AboutText.Title(null), Is.EqualTo("OpenMascotAI"));
        }

        [Test]
        public void LinksLine_FourLinksInThePanelOrder()
        {
            var line = AboutText.LinksLine("ko");
            Assert.That(Visible(line), Is.EqualTo("사용설명서  ·  GitHub  ·  새 버전 받기  ·  문의"));
            var urls = Regex.Matches(line, "<link=\"([^\"]+)\">");
            Assert.That(urls.Count, Is.EqualTo(4));
            Assert.That(urls[0].Groups[1].Value, Is.EqualTo(GuideSource.SiteUrlFor("ko")));
            Assert.That(urls[1].Groups[1].Value, Is.EqualTo("https://github.com/MelissaJSM/OpenMascotAI"));
            Assert.That(urls[2].Groups[1].Value, Is.EqualTo("https://github.com/MelissaJSM/OpenMascotAI/releases"));
            Assert.That(urls[3].Groups[1].Value, Does.StartWith("mailto:"), "개인 연락처는 '문의' 링크 안에만");
            StringAssert.DoesNotContain("@", Visible(line), "보이는 글에 주소가 없다");
        }

        [Test]
        public void LinksLine_ManualFollowsTheLanguage()
        {
            var en = AboutText.LinksLine("en");
            StringAssert.Contains("<link=\"" + GuideSource.SiteUrlFor("en") + "\">", en);
            Assert.That(GuideSource.SiteUrlFor("en"), Does.EndWith("/en"));
        }

        [Test]
        public void LinksLine_LabelsAreTranslated()
        {
            const string table = "{\"entries\":[{\"ko\":\"사용설명서\",\"en\":\"Manual\",\"ctx\":\"\"},{\"ko\":\"새 버전 받기\",\"en\":\"Get the new version\",\"ctx\":\"\"},"
                                 + "{\"ko\":\"문의\",\"en\":\"Contact\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init("en", table), Is.True);
            Assert.That(Visible(AboutText.LinksLine("en")), Is.EqualTo("Manual  ·  GitHub  ·  Get the new version  ·  Contact"));
        }

        [Test]
        public void LinksLine_GapKeepsTheFourLinksTogether()
        {
            // 앞뒤 네 칸이던 때는 링크 넷이 줄 전체 폭으로 벌어졌다(C4cd 계획 확인 — 캐릭터 앱 C9) — 가운뎃점 앞뒤 두 칸
            Assert.That(AboutText.Gap, Is.EqualTo("  ·  "));
            Assert.That(Regex.Matches(Visible(AboutText.LinksLine("ko")), Regex.Escape(AboutText.Gap)).Count, Is.EqualTo(3));
        }

        [Test]
        public void AccentLinkColor_RepaintsTheBakedLibraryLink()
        {
            // 씬 글 그대로(MainScene 정보 카드 UniVRM 줄) — TMP 이름 색 blue는 어두운 카드에서 읽기 어렵다(C9 계획 확인)
            const string baked = "- <link=\"https://github.com/vrm-c/UniVRM\"><color=blue><u>UniVRM </u></color></link>(MIT)";
            var line = AboutText.AccentLinkColor(baked, "4DA3FF");
            Assert.That(line, Is.EqualTo("- <link=\"https://github.com/vrm-c/UniVRM\"><color=#4DA3FF><u>UniVRM </u></color></link>(MIT)"));
            Assert.That(Visible(line), Is.EqualTo(Visible(baked)), "보이는 글은 그대로");
            Assert.That(AboutText.AccentLinkColor(line, "4DA3FF"), Is.EqualTo(line), "여러 번 불러도 같다(배치는 멱등)");
            Assert.That(AboutText.AccentLinkColor("<color=#0000EE>x</color>", "4DA3FF"), Is.EqualTo("<color=#4DA3FF>x</color>"), "16진 색도");
            Assert.That(AboutText.AccentLinkColor("- ONNX (MIT)", "4DA3FF"), Is.EqualTo("- ONNX (MIT)"), "색 태그가 없으면 그대로");
            Assert.That(AboutText.AccentLinkColor(null, "4DA3FF"), Is.Null);
        }

        [Test]
        public void Intro_IsOneHaeyoLine_WithoutTechWords()
        {
            Assert.That(AboutText.Intro, Is.EqualTo("바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요."));
            foreach (var word in new[] { "니다", "GPU", "클라이언트", "LLM" })
                StringAssert.DoesNotContain(word, AboutText.Intro);
            Assert.That(AboutText.LibrariesLabel, Is.EqualTo("사용한 라이브러리"));
        }
    }
}
