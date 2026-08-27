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
        [TestCase("없는사이트", null)]
        public void SiteUrl(string alias, string expected) => Assert.AreEqual(expected, WebTools.SiteUrl(alias));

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
            CollectionAssert.AreEquivalent(new[] { "open_url", "web_search_open", "open_site" }, web.ConvertAll(t => t.Name));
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
