using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class TimerStoreTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-timers-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

        [Test]
        public void Add_Persist_Load_Due_Cancel()
        {
            var now = new DateTime(2026, 8, 22, 10, 0, 0);
            var s = new TimerStore(_file);
            var t1 = s.AddTimer(600, "라면", now);
            var t2 = s.AddAlarm("09:30", "회의", now);       // 오늘 09:30은 지났으니 내일
            var t3 = s.AddReminder("2026-08-23 08:00", "약", now);
            Assert.AreEqual(now.AddMinutes(10), t1.Due);
            Assert.AreEqual(new DateTime(2026, 8, 23, 9, 30, 0), t2.Due);
            Assert.AreEqual(3, s.Entries.Count);
            Assert.AreEqual(0, s.PopDue(now.AddMinutes(9)).Count);
            var due = s.PopDue(now.AddMinutes(10));
            Assert.AreEqual(1, due.Count); Assert.AreEqual("라면", due[0].Label);
            Assert.AreEqual(2, s.Entries.Count);

            var s2 = new TimerStore(_file);   // 디스크에서 복원
            Assert.AreEqual(2, s2.Entries.Count);
            Assert.IsTrue(s2.Cancel("회의")); Assert.IsFalse(s2.Cancel("없음"));
            Assert.IsTrue(s2.Cancel(t3.Id));
            Assert.AreEqual(0, s2.Entries.Count);
        }

        [Test]
        public void Alarm_BadTime_Throws() => Assert.Throws<ArgumentException>(() => new TimerStore(_file).AddAlarm("25:99", "x", DateTime.Now));

        [Test]
        public void Format_List()
        {
            var s = new TimerStore(_file); var now = new DateTime(2026, 8, 22, 10, 0, 0);
            s.AddTimer(90, "계란", now);
            StringAssert.Contains("계란", s.Format(now)); StringAssert.Contains("1분 30초", s.Format(now));
        }
    }
}
