using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class SystemToolsTests
    {
        [TestCase("display", "ms-settings:display")]
        [TestCase("디스플레이", "ms-settings:display")]
        [TestCase("sound", "ms-settings:sound")]
        [TestCase("bluetooth", "ms-settings:bluetooth")]
        [TestCase("network", "ms-settings:network")]
        [TestCase("update", "ms-settings:windowsupdate")]
        [TestCase("apps", "ms-settings:appsfeatures")]
        [TestCase("privacy", "ms-settings:privacy")]
        [TestCase("night_light", "ms-settings:nightlight")]
        [TestCase("ms-settings:personalization", "ms-settings:personalization")]
        [TestCase("nope", null)]
        public void SettingsUri(string page, string expected) => Assert.AreEqual(expected, SystemTools.SettingsUri(page));

        [TestCase("shutdown", 0, "/s /t 0")]
        [TestCase("restart", 30, "/r /t 30")]
        [TestCase("sign_out", 0, "/l")]
        [TestCase("lock", 0, null)]
        public void ShutdownArgs(string action, int delay, string expected) => Assert.AreEqual(expected, SystemTools.ShutdownArgs(action, delay));

        [Test]
        public void FormatBytes() { Assert.AreEqual("1.5 GB", SystemTools.Gb(1610612736L)); }

        [Test]
        public void Create_RegistersTools_WithRisk()
        {
            var sys = new List<IJarvisTool>(SystemTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "set_volume", "get_volume", "set_mute", "set_app_volume", "set_audio_output", "power", "cancel_shutdown", "get_system_info", "get_battery", "empty_recycle_bin", "open_settings_page", "toggle_dark_mode", "set_wallpaper" }, sys.ConvertAll(t => t.Name));
            Assert.IsTrue(sys.TrueForAll(t => t.Category == "system"));
            var power = sys.Find(t => t.Name == "power");
            // 잠금 무확인 예외 제거(2026-08-28) — 잠금 포함 전 동작 power 확인
            Assert.AreEqual("power", power.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["action"] = "lock" })));
            Assert.AreEqual("power", power.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["action"] = "shutdown" })));
            Assert.AreEqual("recycle", sys.Find(t => t.Name == "empty_recycle_bin").RiskGroup(new ToolArgs(null)));
            var disp = new List<IJarvisTool>(DisplayTools.Create());
            CollectionAssert.AreEquivalent(new[] { "set_brightness", "turn_off_display", "set_night_light", "list_monitors" }, disp.ConvertAll(t => t.Name));
            Assert.IsTrue(disp.TrueForAll(t => t.Category == "display"));
        }

        [Test]
        public void ListMonitors_ReturnsText()
        {
            var tool = new List<IJarvisTool>(DisplayTools.Create()).Find(t => t.Name == "list_monitors");
            var r = System.Threading.Tasks.Task.Run(() => tool.RunAsync(new ToolArgs(null), null, System.Threading.CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsTrue(r.Ok); StringAssert.Contains("1.", r.Output);
        }
    }
}
