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

        // ── 점검 2026-11-17 T3 — 요일 목록·주말·되풀이 타이머 ─────────────────────────────────────

        /// <summary>"월수금 아침 7시"가 평일 전부로 예약됐다(실측 5/5) — 요일 목록은 그 요일에만 울린다.</summary>
        [Test]
        public void DayList_FiresOnlyOnThoseDays()
        {
            var s = new TimerStore(_file);
            var e = s.AddAlarm("07:00", "운동", "mon,wed,fri", Fri);      // 금 08:00에 예약 — 오늘 07:00은 지났다
            Assert.AreEqual("mon,wed,fri", e.Repeat);
            Assert.AreEqual(new DateTime(2026, 9, 14, 7, 0, 0), e.Due, "토·일을 건너 월요일");
            Assert.AreEqual(" (매주 월·수·금요일)", TimerStore.RepeatTag(e));
            s.PopDue(new DateTime(2026, 9, 14, 7, 0, 0));
            Assert.AreEqual(new DateTime(2026, 9, 16, 7, 0, 0), s.Entries[0].Due, "월 다음은 수");
            s.PopDue(new DateTime(2026, 9, 16, 7, 0, 0));
            Assert.AreEqual(new DateTime(2026, 9, 18, 7, 0, 0), s.Entries[0].Due, "수 다음은 금");
            s.PopDue(new DateTime(2026, 9, 18, 7, 0, 0));
            Assert.AreEqual(new DateTime(2026, 9, 21, 7, 0, 0), s.Entries[0].Due, "금 다음은 다음 주 월");
        }

        /// <summary>"주말마다"가 토요일만 울렸다(실측 5/5) — weekends는 토·일 둘 다.</summary>
        [Test]
        public void Weekends_FiresSaturdayAndSunday()
        {
            var s = new TimerStore(_file);
            var e = s.AddAlarm("10:00", "청소", "weekends", Fri);
            Assert.AreEqual(TimerStore.RepeatWeekends, e.Repeat);
            Assert.AreEqual(new DateTime(2026, 9, 12, 10, 0, 0), e.Due, "토요일");
            Assert.AreEqual(" (주말)", TimerStore.RepeatTag(e));
            s.PopDue(new DateTime(2026, 9, 12, 10, 0, 0));
            Assert.AreEqual(new DateTime(2026, 9, 13, 10, 0, 0), s.Entries[0].Due, "일요일");
            s.PopDue(new DateTime(2026, 9, 13, 10, 0, 0));
            Assert.AreEqual(new DateTime(2026, 9, 19, 10, 0, 0), s.Entries[0].Due, "다음 토요일");
        }

        [TestCase("mon,wed,fri", "mon,wed,fri")]
        [TestCase("Fri, Mon,WED", "mon,wed,fri")]              // 순서·대소문자·공백
        [TestCase("tuesday thursday", "tue,thu")]
        [TestCase("화,목", "tue,thu")]
        [TestCase("월수금", "mon,wed,fri")]
        [TestCase("화요일·목요일", "tue,thu")]
        [TestCase("sat,sun", "weekends")]
        [TestCase("weekend", "weekends")]
        [TestCase("mon,tue,wed,thu,fri", "weekdays")]
        [TestCase("mon,tue,wed,thu,fri,sat,sun", "daily")]
        [TestCase("fri", "fri")]
        [TestCase("every:1800", "every:1800")]
        [TestCase("", "none")]
        public void NormalizeRepeat_Canonical(string raw, string expected) => Assert.AreEqual(expected, TimerStore.NormalizeRepeat(raw));

        [TestCase("monthly")]
        [TestCase("mon,funday")]
        [TestCase("every:0")]
        [TestCase("every:abc")]
        [TestCase("월수금금요")]
        public void NormalizeRepeat_UnknownThrows(string raw) => Assert.Throws<ArgumentException>(() => TimerStore.NormalizeRepeat(raw));

        /// <summary>요일 목록은 저장 파일을 거쳐도 남는다.</summary>
        [Test]
        public void DayList_SurvivesSaveAndLoad()
        {
            new TimerStore(_file).AddReminder("2026-09-15 20:00", "영어", "tue,thu", Fri);
            var e = new TimerStore(_file).Entries[0];
            Assert.AreEqual("tue,thu", e.Repeat);
            Assert.AreEqual(new DayOfWeek[] { DayOfWeek.Tuesday, DayOfWeek.Thursday }, TimerStore.RepeatDays(e.Repeat));
            StringAssert.Contains("매주 화·목요일", TimerStore.DueAnnouncement(e));
        }

        /// <summary>"30분마다"가 한 번짜리로 예약됐다 — 되풀이 타이머는 만료 뒤 남아 같은 간격으로 밀린다.</summary>
        [Test]
        public void RepeatingTimer_StaysAndAdvancesByInterval()
        {
            var s = new TimerStore(_file);
            var e = s.AddTimer(1800, "스트레칭", Fri, true);
            Assert.AreEqual("every:1800", e.Repeat);
            Assert.AreEqual(" (30분마다)", TimerStore.RepeatTag(e));
            var due = s.PopDue(Fri.AddMinutes(30));
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual("'스트레칭' 시간이 됐어요 (30분 타이머, 30분마다)", TimerStore.DueAnnouncement(due[0]));
            Assert.AreEqual(1, s.Entries.Count, "되풀이 타이머는 남는다");
            Assert.AreEqual(Fri.AddMinutes(60), s.Entries[0].Due);
            // 앱이 꺼져 있던 동안 여러 회차를 놓쳤어도 한 번만 통보하고 다음 회차로
            var late = s.PopDue(Fri.AddMinutes(60 + 95));
            Assert.AreEqual(1, late.Count);
            Assert.AreEqual(Fri.AddMinutes(180), s.Entries[0].Due);
            Assert.IsTrue(s.Cancel("스트레칭"));
            Assert.AreEqual(0, s.Entries.Count);
        }

        [Test]
        public void RepeatingTimer_NeedsAtLeastOneMinute_AndPlainTimerIsUnchanged()
        {
            var s = new TimerStore(_file);
            Assert.Throws<ArgumentException>(() => s.AddTimer(30, "x", Fri, true));
            var once = s.AddTimer(30, "라면", Fri);
            Assert.AreEqual(TimerStore.RepeatNone, once.Repeat);
            Assert.AreEqual(1, s.PopDue(Fri.AddSeconds(30)).Count);
            Assert.AreEqual(0, s.Entries.Count);
            Assert.AreEqual(1800, TimerStore.IntervalSeconds("every:1800"));
            Assert.AreEqual(0, TimerStore.IntervalSeconds("daily"));
        }
    }
}
