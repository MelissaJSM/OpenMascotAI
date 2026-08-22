using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class NetworkToolsTests
    {
        [Test]
        public void ParseNetsh_FromOutput()
        {
            var sample = "    Name : Wi-Fi\r\n    State : connected\r\n    SSID : MyHome5G\r\n    Signal : 88%\r\n";
            Assert.AreEqual("MyHome5G", NetworkTools.ParseNetsh(sample, "SSID"));
            Assert.AreEqual("88%", NetworkTools.ParseNetsh(sample, "Signal"));
            Assert.IsNull(NetworkTools.ParseNetsh(sample, "Nope"));
        }

        [Test]
        public void ParseNetsh_DoesNotMatchLongerKeyOnAnotherLine()
        {
            // "BSSID : aa"가 먼저 나와도 SSID 줄을 정확히 집어야 한다(줄 시작 앵커 + 키 완전 일치).
            Assert.AreEqual("x", NetworkTools.ParseNetsh("    BSSID : aa\r\n    SSID : x", "SSID"));
            Assert.AreEqual("aa", NetworkTools.ParseNetsh("    BSSID : aa\r\n    SSID : x", "BSSID"));
            Assert.IsNull(NetworkTools.ParseNetsh("", "SSID"));
            Assert.IsNull(NetworkTools.ParseNetsh("SSID : x", ""));
        }

        [Test]
        public void Status_ReturnsSomething()
        {
            // 외부 패킷도, netsh 프로세스도 띄우지 않는다 — 테스트가 기계 상태·속도에 매달리면 안 된다.
            var s = NetworkTools.StatusText(probeInternet: false, probeWifi: false);
            StringAssert.Contains("network:", s);
        }

        [Test]
        public void Create_RegistersTools()
        {
            var scr = new List<IJarvisTool>(ScreenTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "capture_screen", "save_screenshot", "ocr_active_window" }, scr.ConvertAll(t => t.Name));
            var self = new List<IJarvisTool>(SelfTools.Create());
            CollectionAssert.AreEquivalent(new[] { "mascot", "mascot_status" }, self.ConvertAll(t => t.Name));
            var net = new List<IJarvisTool>(NetworkTools.Create());
            CollectionAssert.AreEquivalent(new[] { "get_network_status", "toggle_wifi", "toggle_bluetooth", "ping", "speed_test_open" }, net.ConvertAll(t => t.Name));
            Assert.AreEqual("power", net.Find(t => t.Name == "toggle_wifi").RiskGroup(new ToolArgs(null)));
        }
    }
}
