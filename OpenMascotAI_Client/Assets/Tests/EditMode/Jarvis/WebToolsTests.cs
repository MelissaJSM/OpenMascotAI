using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class WebToolsTests
    {
        [TestCase("google", "rtx 5090", "https://www.google.com/search?q=rtx%205090")]
        [TestCase("naver", "날씨", "https://search.naver.com/search.naver?query=%EB%82%A0%EC%94%A8")]
        [TestCase("youtube", "lofi", "https://www.youtube.com/results?search_query=lofi")]
        [TestCase("bing", "x", "https://www.bing.com/search?q=x")]
        [TestCase("duckduckgo", "x", "https://duckduckgo.com/?q=x")]
        [TestCase(null, "x", "https://www.google.com/search?q=x")]
        public void SearchUrl(string engine, string q, string expected) => Assert.AreEqual(expected, WebTools.SearchUrl(engine, q));

        [TestCase("youtube", "https://www.youtube.com/")]
        [TestCase("유튜브", "https://www.youtube.com/")]
        [TestCase("gmail", "https://mail.google.com/")]
        [TestCase("깃허브", "https://github.com/")]
        [TestCase("네이버", "https://www.naver.com/")]
        [TestCase("chatgpt", "https://chatgpt.com/")]
        // 별칭표 확장(2026-08-28) — 치지직은 사용자 필수 요청
        [TestCase("치지직", "https://chzzk.naver.com/")]
        [TestCase("chzzk", "https://chzzk.naver.com/")]
        [TestCase("숲", "https://www.sooplive.co.kr/")]
        [TestCase("아프리카tv", "https://www.sooplive.co.kr/")]
        [TestCase("디시인사이드", "https://www.dcinside.com/")]
        [TestCase("에펨코리아", "https://www.fmkorea.com/")]
        [TestCase("나무위키", "https://namu.wiki/")]
        [TestCase("멜론", "https://www.melon.com/")]
        [TestCase("없는사이트", null)]
        public void SiteUrl(string alias, string expected) => Assert.AreEqual(expected, WebTools.SiteUrl(alias));

        [Test]
        public void SiteOrSearchUrl_KnownAlias_ReturnsSiteUrl()
        {
            Assert.AreEqual("https://www.youtube.com/", WebTools.SiteOrSearchUrl("유튜브", out bool fallback));
            Assert.IsFalse(fallback);
        }

        [Test]
        public void SiteOrSearchUrl_UnknownAlias_FallsBackToGoogleSearch()
        {
            // 별칭표에 없는 사이트는 실패 대신 구글 검색 결과를 연다(2026-08-28 사용자 요청).
            // 별칭표가 커져도 깨지지 않게, 등록될 리 없는 이름 + SearchUrl 기준 비교를 쓴다
            // (처음엔 "디시인사이드"였는데 별칭표 확장으로 등록되며 전제가 깨졌다).
            const string alias = "등록될리없는사이트9x";
            Assert.AreEqual(WebTools.SearchUrl("google", alias),
                WebTools.SiteOrSearchUrl(alias, out bool fallback));
            Assert.IsTrue(fallback);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("  ")]
        public void SiteOrSearchUrl_EmptyAlias_ReturnsNull(string alias)
        {
            Assert.IsNull(WebTools.SiteOrSearchUrl(alias, out bool fallback));
            Assert.IsFalse(fallback);
        }

        [TestCase("naver.com", "https://naver.com")]
        [TestCase("https://x.y/z", "https://x.y/z")]
        [TestCase("http://x.y/z", "http://x.y/z")]
        [TestCase("HTTPS://x.y", "HTTPS://x.y")]
        [TestCase("file:///C:/a", null)]
        [TestCase("javascript:alert(1)", null)]
        [TestCase("mailto:a@b.c", null)]
        [TestCase("ftp://x.y", null)]
        // 포트가 붙은 주소는 스킴이 아니다 — "localhost:8080"의 앞부분은 호스트다(로컬 서버 열기).
        [TestCase("localhost:8080/x", "https://localhost:8080/x")]
        [TestCase("127.0.0.1:5000", "https://127.0.0.1:5000")]
        [TestCase("localhost", "https://localhost")]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void NormalizeUrl(string input, string expected) => Assert.AreEqual(expected, WebTools.NormalizeUrl(input));

        [Test]
        public void Create_RegistersCategoriesAndRisks()
        {
            var web = new System.Collections.Generic.List<IJarvisTool>(WebTools.Create());
            CollectionAssert.AreEquivalent(new[] { "open_url", "web_search_open", "open_site", "register_alias" }, web.ConvertAll(t => t.Name));
            var shell = new System.Collections.Generic.List<IJarvisTool>(ShellTools.Create());
            CollectionAssert.AreEquivalent(new[] { "run_powershell", "run_command" }, shell.ConvertAll(t => t.Name));
            Assert.IsTrue(shell.TrueForAll(t => t.Category == "shell" && t.RiskGroup(new ToolArgs(null)) == "powershell"));
            var media = new System.Collections.Generic.List<IJarvisTool>(MediaTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "media_control", "get_now_playing", "play_file", "open_camera", "open_sound_mixer" }, media.ConvertAll(t => t.Name));
            var input = new System.Collections.Generic.List<IJarvisTool>(InputTools.Create());
            CollectionAssert.AreEquivalent(new[] { "type_text", "send_hotkey", "press_key" }, input.ConvertAll(t => t.Name));
            Assert.IsTrue(input.TrueForAll(t => t.Category == "input" && t.RiskGroup(new ToolArgs(null)) == "input"));
        }
    }
}
