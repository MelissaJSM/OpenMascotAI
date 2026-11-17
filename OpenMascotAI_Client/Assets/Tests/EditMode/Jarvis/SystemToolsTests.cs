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

        // ── 전원 도구의 실패 보고(D29) — API 반환값·shutdown.exe 종료 코드로 판정한다(전에는 결과를 보지 않고 성공이라 했다) ──

        /// <summary>가짜 전원 창구 — 호출을 기록하고 정해 둔 결과를 돌려준다.</summary>
        static PowerPort FakePower(bool lockOk = true, bool suspendOk = true, int shutdownExit = 0, List<string> log = null)
            => new PowerPort
            {
                Lock = () => { log?.Add("lock"); return lockOk; },
                Suspend = hibernate => { log?.Add(hibernate ? "hibernate" : "sleep"); return suspendOk; },
                RunShutdown = args => { log?.Add("shutdown " + args); return shutdownExit; },
            };

        [Test]
        public void Power_Lock_ApiFailure_IsReportedAsFailure()
        {
            var r = SystemTools.Power("lock", 0, FakePower(lockOk: false));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("lock_failed", r.Error);
        }

        [Test]
        public void Power_Lock_Success()
        {
            var log = new List<string>();
            var r = SystemTools.Power("lock", 0, FakePower(log: log));
            Assert.IsTrue(r.Ok);
            CollectionAssert.AreEqual(new[] { "lock" }, log);
        }

        [TestCase("sleep")]
        [TestCase("hibernate")]
        public void Power_Suspend_ApiFailure_IsReportedAsFailure(string action)
        {
            // 최대 절전이 꺼진 PC 등 — 들어가지 못했는데 들어간다고 하면 안 된다.
            var log = new List<string>();
            var r = SystemTools.Power(action, 0, FakePower(suspendOk: false, log: log));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("sleep_failed", r.Error);
            CollectionAssert.AreEqual(new[] { action }, log);
        }

        [Test]
        public void Power_Shutdown_NonZeroExit_IsReportedWithCode()
        {
            // 1190 = 이미 예약된 종료가 있음 — 명령이 받아들여지지 않았다.
            var r = SystemTools.Power("shutdown", 30, FakePower(shutdownExit: 1190));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("shutdown_failed", r.Error);
            StringAssert.Contains("1190", r.Output);
        }

        [Test]
        public void Power_Shutdown_StartFailure_IsReported()
        {
            var r = SystemTools.Power("restart", 0, FakePower(shutdownExit: -1));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("shutdown_failed", r.Error);
        }

        [Test]
        public void Power_Shutdown_Success_PassesArgs()
        {
            // 지연 예약은 명령이 곧바로 0으로 끝난다 — 명령 실행 성공까지만 본다.
            var log = new List<string>();
            var r = SystemTools.Power("restart", 30, FakePower(log: log));
            Assert.IsTrue(r.Ok);
            CollectionAssert.AreEqual(new[] { "shutdown /r /t 30" }, log);
        }

        /// <summary>
        /// 점검 2026-11-17 T1 — 예약 종료의 결과 글은 초가 아니라 사람 단위 시간이다. 모델이 "2시간 뒤"를 720초로 넣고도 "2시간 뒤에 꺼져요"라고
        /// 말했다 — 결과가 "12분 뒤"이면 마무리 말이 실제 예약을 따라간다.
        /// </summary>
        [TestCase(720, "12분 뒤(")]
        [TestCase(7200, "2시간 뒤(")]
        [TestCase(5400, "1시간 30분 뒤(")]
        [TestCase(30, "30초 뒤(")]
        public void Power_DelayedShutdown_ReportsHumanDuration(int delaySec, string expected)
        {
            var log = new List<string>();
            var r = SystemTools.Power("shutdown", delaySec, FakePower(log: log));
            Assert.IsTrue(r.Ok);
            CollectionAssert.AreEqual(new[] { "shutdown /s /t " + delaySec }, log);
            StringAssert.Contains(expected, r.Output);
            StringAssert.Contains("쯤) 종료할게요", r.Output);
            StringAssert.DoesNotContain(delaySec + "초", delaySec >= 60 ? r.Output : "");
        }

        [Test]
        public void Create_RegistersTools_WithRisk()
        {
            var sys = new List<IJarvisTool>(SystemTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "set_volume", "get_volume", "set_mute", "set_mic_mute", "set_app_volume", "set_audio_output", "power", "cancel_shutdown", "get_system_info", "get_battery", "empty_recycle_bin", "open_settings_page", "toggle_dark_mode", "set_wallpaper" }, sys.ConvertAll(t => t.Name));
            Assert.IsTrue(sys.TrueForAll(t => t.Category == "system"));
            var power = sys.Find(t => t.Name == "power");
            // 잠금 무확인 예외 제거(2026-08-28) — 잠금 포함 전 동작 power 확인
            Assert.AreEqual("power", power.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["action"] = "lock" })));
            Assert.AreEqual("power", power.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["action"] = "shutdown" })));
            Assert.AreEqual("recycle", sys.Find(t => t.Name == "empty_recycle_bin").RiskGroup(new ToolArgs(null)));
            var disp = new List<IJarvisTool>(DisplayTools.Create());
            CollectionAssert.AreEquivalent(new[] { "set_brightness", "turn_off_display", "list_monitors" }, disp.ConvertAll(t => t.Name));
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
