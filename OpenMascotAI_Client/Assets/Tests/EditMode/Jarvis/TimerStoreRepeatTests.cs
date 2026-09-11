using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>반복 알림(daily/weekdays/weekly)·포모도로 — 스펙 2026-09-11 §2.</summary>
    public class TimerStoreRepeatTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-timers-rep-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

        static readonly DateTime Fri = new DateTime(2026, 9, 11, 8, 0, 0);   // 2026-09-11 금요일

        [Test]
        public void Daily_RescheduledAfterPop_AndAnnouncedOnce()
        {
            var s = new TimerStore(_file);
            var e = s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            Assert.AreEqual(TimerStore.RepeatDaily, e.Repeat);
            var due = s.PopDue(Fri.AddHours(1));                   // 09:00 도달
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual(new DateTime(2026, 9, 11, 9, 0, 0), due[0].Due, "통보 복사본은 그 회차 시각");
            Assert.AreEqual(1, s.Entries.Count, "반복 항목은 남는다");
            Assert.AreEqual(new DateTime(2026, 9, 12, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void Daily_MissedSeveralDays_SkipsToFuture_OneAnnouncement()
        {
            var s = new TimerStore(_file);
            s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            var due = s.PopDue(new DateTime(2026, 9, 14, 12, 0, 0));   // 사흘 뒤 정오에 켬
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual(new DateTime(2026, 9, 15, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void Weekdays_FridaySkipsToMonday_AndSaturdayStartMovesToMonday()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "출근", "weekdays", Fri);
            s.PopDue(Fri.AddHours(1));
            Assert.AreEqual(new DateTime(2026, 9, 14, 9, 0, 0), s.Entries[0].Due, "금 → 월");

            var sat = new DateTime(2026, 9, 12, 8, 0, 0);
            var e = s.AddAlarm("10:00", "주간", "weekdays", sat);
            Assert.AreEqual(new DateTime(2026, 9, 14, 10, 0, 0), e.Due, "토요일 시작은 월요일로");
        }

        [Test]
        public void Weekly_PlusSevenDays()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "주간회의", "weekly", Fri);
            s.PopDue(Fri.AddHours(1));
            Assert.AreEqual(new DateTime(2026, 9, 18, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void None_RemovedAsBefore_AndBadRepeatThrows()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "한번", null, Fri);
            Assert.AreEqual(1, s.PopDue(Fri.AddHours(1)).Count);
            Assert.AreEqual(0, s.Entries.Count);
            Assert.Throws<ArgumentException>(() => s.AddAlarm("09:00", "x", "monthly", Fri));
        }

        [Test]
        public void Repeat_PersistsAndLoads_OldFileWithoutKeyIsNone()
        {
            var s = new TimerStore(_file);
            s.AddReminder("2026-09-11 09:00", "물", "weekdays", Fri);
            var s2 = new TimerStore(_file);
            Assert.AreEqual(TimerStore.RepeatWeekdays, s2.Entries[0].Repeat);

            File.WriteAllText(_file, "[{\"id\":\"7\",\"kind\":\"alarm\",\"label\":\"옛날\",\"due\":\"2026-09-11T09:00:00.0000000\"}]");
            var s3 = new TimerStore(_file);
            Assert.AreEqual(TimerStore.RepeatNone, s3.Entries[0].Repeat);
            Assert.IsFalse(s3.Entries[0].IsRepeating);

            File.WriteAllText(_file, "[{\"id\":\"8\",\"kind\":\"alarm\",\"label\":\"손상\",\"due\":\"2026-09-11T09:00:00.0000000\",\"repeat\":\"monthly\"}]");
            var s4 = new TimerStore(_file);
            Assert.AreEqual(TimerStore.RepeatNone, s4.Entries[0].Repeat, "모르는 repeat 값은 일회성으로 읽는다");
        }

        [Test]
        public void Pomodoro_PersistsAndLoads_Phase()
        {
            var s = new TimerStore(_file);
            s.AddPomodoro(25, 5, 4, Fri);
            s.PopDue(Fri.AddMinutes(25));   // 집중 끝 → 휴식 단계
            var s2 = new TimerStore(_file);
            var e = s2.Entries[0];
            Assert.AreEqual(TimerStore.KindPomodoro, e.Kind);
            Assert.AreEqual(25, e.WorkMin); Assert.AreEqual(5, e.BreakMin);
            Assert.AreEqual(4, e.Cycles); Assert.AreEqual(4, e.CyclesLeft);
            Assert.IsTrue(e.InBreak);
            Assert.AreEqual(Fri.AddMinutes(30), e.Due);
        }

        [Test]
        public void Format_And_Announcement_CarryRepeatTag()
        {
            var s = new TimerStore(_file);
            var d = s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            var w = s.AddAlarm("09:00", "주간", "weekly", Fri);
            var text = s.Format(Fri);
            StringAssert.Contains("(매일)", text);
            StringAssert.Contains("(매주 금요일)", text);
            StringAssert.Contains(", 매일)", TimerStore.DueAnnouncement(d));
            StringAssert.Contains(", 매주 금요일)", TimerStore.DueAnnouncement(w));
        }

        [Test]
        public void Pomodoro_WorkBreakCycles_ThenRemoved_OnlyOneAtATime()
        {
            var s = new TimerStore(_file);
            s.AddPomodoro(25, 5, 2, Fri);
            var p = s.AddPomodoro(25, 5, 2, Fri);                  // 두 번 시작해도 하나
            Assert.AreEqual(1, s.Entries.Count);
            Assert.AreEqual(Fri.AddMinutes(25), p.Due);

            var d1 = s.PopDue(Fri.AddMinutes(25));                 // 1번째 집중 끝
            StringAssert.Contains("집중 끝났어요, 5분 쉬세요 (1/2 사이클)", TimerStore.DueAnnouncement(d1[0]));
            Assert.AreEqual(Fri.AddMinutes(30), s.Entries[0].Due);

            var d2 = s.PopDue(Fri.AddMinutes(30));                 // 휴식 끝
            StringAssert.Contains("휴식 끝, 25분 집중 시작이에요 (2/2 사이클)", TimerStore.DueAnnouncement(d2[0]));
            Assert.AreEqual(Fri.AddMinutes(55), s.Entries[0].Due);

            s.PopDue(Fri.AddMinutes(55));                          // 2번째 집중 끝
            var d4 = s.PopDue(Fri.AddMinutes(60));                 // 마지막 휴식 끝 → 종료
            StringAssert.Contains("2사이클 모두 끝났어요", TimerStore.DueAnnouncement(d4[0]));
            Assert.AreEqual(0, s.Entries.Count);
        }

        [Test]
        public void Pomodoro_FormatShowsPhase_AndCancelByLabel()
        {
            var s = new TimerStore(_file);
            s.AddPomodoro(25, 5, 4, Fri);
            StringAssert.Contains("포모도로 — 집중 1/4", s.Format(Fri));
            Assert.IsTrue(s.Cancel("포모도로"));
            Assert.AreEqual(0, s.Entries.Count);
        }
    }
}
