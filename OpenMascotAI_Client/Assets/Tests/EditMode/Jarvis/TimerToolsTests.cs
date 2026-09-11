using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>타이머 도구 — repeat 전달·start_pomodoro(스펙 2026-09-11 §2.3).</summary>
    public class TimerToolsTests
    {
        string _dir; TimerTools.Service _svc; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-timertools-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new TimerTools.Service(_dir);
            _tools = TimerTools.Create(() => _svc).ToDictionary(t => t.Name);
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => _tools[name].RunAsync(a, null, CancellationToken.None).GetAwaiter().GetResult();

        [Test]
        public void AddReminder_PassesRepeat_AndMentionsItInOutput()
        {
            var when = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd HH:mm");
            var r = Run("add_reminder", Args("datetime", when, "text", "물", "repeat", "daily"));
            Assert.IsTrue(r.Ok, r.Output);
            StringAssert.Contains("(매일)", r.Output);
            Assert.AreEqual(TimerStore.RepeatDaily, _svc.Store.Entries[0].Repeat);
        }

        [Test]
        public void SetAlarm_BadRepeat_IsBadArg()
        {
            var r = Run("set_alarm", Args("time", "09:00", "repeat", "monthly"));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("bad_arg", r.Error);
        }

        [Test]
        public void StartPomodoro_ClampsAndCreatesEntry()
        {
            var r = Run("start_pomodoro", Args("work_min", 999.0, "break_min", 0.0, "cycles", 3.0));
            Assert.IsTrue(r.Ok, r.Output);
            var e = _svc.Store.Entries[0];
            Assert.AreEqual(TimerStore.KindPomodoro, e.Kind);
            Assert.AreEqual(180, e.WorkMin); Assert.AreEqual(1, e.BreakMin); Assert.AreEqual(3, e.Cycles);
            StringAssert.Contains("180분 집중 / 1분 휴식 × 3", r.Output);
        }

        [Test]
        public void StartPomodoro_Defaults_25_5_4()
        {
            Run("start_pomodoro", Args());
            var e = _svc.Store.Entries[0];
            Assert.AreEqual(25, e.WorkMin); Assert.AreEqual(5, e.BreakMin); Assert.AreEqual(4, e.Cycles);
        }
    }
}
