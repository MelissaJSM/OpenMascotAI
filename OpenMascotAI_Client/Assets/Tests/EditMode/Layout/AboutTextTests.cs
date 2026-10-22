// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/AboutTextTests.cs
// 정보 탭 런타임 글(Layout/AboutText — 캐릭터 앱 C4d, 스펙 2026-10-16 character-app-ui §3-8·§14-16): 이름과 버전, 링크 넷의 차례·주소(사용설명서는 언어별),
// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '문의' 링크 안에만), 소개 한 줄은 해요체.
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
            Assert.That(Visible(line), Is.EqualTo("사용설명서    ·    GitHub    ·    새 버전 받기    ·    문의"));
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
            Assert.That(Visible(AboutText.LinksLine("en")), Is.EqualTo("Manual    ·    GitHub    ·    Get the new version    ·    Contact"));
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
