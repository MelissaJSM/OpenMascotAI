using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class AppAliasesTests
    {
        [TestCase("메모장", "notepad.exe")]
        [TestCase("notepad", "notepad.exe")]
        [TestCase("계산기", "calc.exe")]
        [TestCase("그림판", "mspaint.exe")]
        [TestCase("탐색기", "explorer.exe")]
        [TestCase("설정", "ms-settings:")]
        [TestCase("작업 관리자", "taskmgr.exe")]
        [TestCase("작업관리자", "taskmgr.exe")]
        [TestCase("터미널", "wt.exe")]
        [TestCase("크롬", "chrome.exe")]
        [TestCase("엣지", "msedge.exe")]
        [TestCase("브라우저", "https://")]
        [TestCase("카카오톡", "KakaoTalk.exe")]
        [TestCase("디스코드", "Discord.exe")]
        [TestCase("없는앱", null)]
        public void Resolve_Table(string input, string expected) => Assert.AreEqual(expected, AppAliases.Resolve(input));

        [Test]
        public void ProcessNameFor_StripsExeAndPath()
        {
            Assert.AreEqual("notepad", AppAliases.ProcessNameFor(@"C:\Windows\notepad.exe"));
            Assert.AreEqual("KakaoTalk", AppAliases.ProcessNameFor("카카오톡"));
            Assert.AreEqual("chrome", AppAliases.ProcessNameFor("Chrome"));
        }

        [Test]
        public void IsAllowedLaunchTarget()
        {
            Assert.IsTrue(AppAliases.IsAllowedTarget(@"C:\a\b.exe"));
            Assert.IsTrue(AppAliases.IsAllowedTarget(@"C:\a\b.lnk"));
            Assert.IsTrue(AppAliases.IsAllowedTarget("ms-settings:display"));
            Assert.IsTrue(AppAliases.IsAllowedTarget("https://x.y"));
            Assert.IsFalse(AppAliases.IsAllowedTarget(@"C:\a\b.dll"));
            Assert.IsFalse(AppAliases.IsAllowedTarget(@"C:\a\b.txt"));
        }

        [Test]
        public void Create_RegistersSixAppTools_WithCategoryAndRisk()
        {
            var tools = new System.Collections.Generic.List<IJarvisTool>(AppTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "launch_app", "close_app", "restart_app", "list_processes", "kill_process", "is_running" },
                                           tools.ConvertAll(t => t.Name));
            Assert.IsTrue(tools.TrueForAll(t => t.Category == "app"));
            var close = tools.Find(t => t.Name == "close_app");
            Assert.IsNull(close.RiskGroup(new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["name"] = "x" })));
            Assert.AreEqual("force_kill", close.RiskGroup(new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["name"] = "x", ["force"] = true })));
            Assert.AreEqual("force_kill", tools.Find(t => t.Name == "kill_process").RiskGroup(new ToolArgs(null)));
        }
    }
}
