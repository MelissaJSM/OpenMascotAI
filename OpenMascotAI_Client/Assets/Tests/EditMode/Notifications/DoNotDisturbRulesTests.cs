using System;
using NUnit.Framework;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Notifications.Tests
{
    /// <summary>방해 금지(보고서 F13) — 시간대(자정 넘김)·앞 창 프로그램 목록(대소문자·확장자 무시)·일시 방해 금지(만료)와 판정 우선순위·시각 입력 해석.</summary>
    public class DoNotDisturbRulesTests
    {
        static readonly long Now = new DateTime(2026, 10, 2, 3, 0, 0, DateTimeKind.Utc).Ticks;

        static DndInput Input(bool scheduleOn = false, int start = 23 * 60, int end = 7 * 60, int nowMinute = 12 * 60,
                              string apps = "", long snoozeUntil = 0)
            => new DndInput(scheduleOn, start, end, nowMinute, apps, snoozeUntil, Now);

        // ── 시간대 ───────────────────────────────────────────────────────────

        [TestCase(9 * 60, 18 * 60, 9 * 60, true)]
        [TestCase(9 * 60, 18 * 60, 17 * 60 + 59, true)]
        [TestCase(9 * 60, 18 * 60, 18 * 60, false)]
        [TestCase(9 * 60, 18 * 60, 8 * 60, false)]
        [TestCase(23 * 60, 7 * 60, 23 * 60 + 30, true)]
        [TestCase(23 * 60, 7 * 60, 0, true)]
        [TestCase(23 * 60, 7 * 60, 6 * 60 + 59, true)]
        [TestCase(23 * 60, 7 * 60, 7 * 60, false)]
        [TestCase(23 * 60, 7 * 60, 12 * 60, false)]
        [TestCase(8 * 60, 8 * 60, 8 * 60, false)]
        public void InQuietHours(int start, int end, int now, bool expected)
            => Assert.AreEqual(expected, DoNotDisturbRules.InQuietHours(start, end, now));

        [Test]
        public void MinuteOfDay_FromLocalTime() => Assert.AreEqual(23 * 60 + 5, DoNotDisturbRules.MinuteOfDay(new DateTime(2026, 10, 1, 23, 5, 59)));

        // ── 프로그램 목록 ───────────────────────────────────────────────────────

        [Test]
        public void AppMatches_IgnoresCaseExtensionAndSpaces()
        {
            Assert.IsTrue(DoNotDisturbRules.AppMatches("  Game.exe , obs64", "game"));
            Assert.IsTrue(DoNotDisturbRules.AppMatches("game", "GAME.EXE"));
            Assert.IsTrue(DoNotDisturbRules.AppMatches("PowerPnt.EXE;zoom", "Zoom"), "쉼표 말고 세미콜론도 구분자로");
            Assert.IsFalse(DoNotDisturbRules.AppMatches("game", "gamebar"), "프로그램 이름은 통째로 같아야 한다");
            Assert.IsFalse(DoNotDisturbRules.AppMatches("", "game"), "빈 목록");
            Assert.IsFalse(DoNotDisturbRules.AppMatches(" , ,", "game"), "빈 항목만");
            Assert.IsFalse(DoNotDisturbRules.AppMatches(null, "game"));
            Assert.IsFalse(DoNotDisturbRules.AppMatches("game", ""), "앞 창을 모르면 막지 않는다");
            Assert.IsFalse(DoNotDisturbRules.AppMatches("game", null));
        }

        [Test]
        public void ParseList_NormalizesAndDedupes()
            => CollectionAssert.AreEqual(new[] { "game", "obs64" }, DoNotDisturbRules.ParseList(" Game.exe, obs64 ,GAME, "));

        // ── 일시 방해 금지 ───────────────────────────────────────────────────────

        [Test]
        public void Snooze_ActiveUntilExpiry_RemainingRoundsUp()
        {
            long until = Now + TimeSpan.FromMinutes(29.5).Ticks;
            Assert.IsTrue(DoNotDisturbRules.SnoozeActive(until, Now));
            Assert.AreEqual(30, DoNotDisturbRules.SnoozeRemainingMinutes(until, Now), "남은 시간은 올림(29분 30초 → 30분)");
            Assert.IsFalse(DoNotDisturbRules.SnoozeActive(until, until), "끝 시각이 되면 풀린다");
            Assert.AreEqual(0, DoNotDisturbRules.SnoozeRemainingMinutes(until, until + 1));
            Assert.IsFalse(DoNotDisturbRules.SnoozeActive(0, Now), "0 = 없음");
        }

        [Test]
        public void SnoozeUntil_AddsMinutesToNow()
            => Assert.AreEqual(Now + TimeSpan.FromMinutes(60).Ticks, DoNotDisturbRules.SnoozeUntil(Now, 60));

        [Test]
        public void ToggleSnooze_SameLengthTurnsOff_OtherLengthRestarts()
        {
            long until = 0; int minutes = 0;
            Assert.IsTrue(DoNotDisturbRules.ToggleSnooze(ref until, ref minutes, 30, Now), "꺼진 상태에서 켠다");
            Assert.AreEqual(Now + TimeSpan.FromMinutes(30).Ticks, until);
            Assert.AreEqual(30, minutes);
            Assert.AreEqual(30, DoNotDisturbRules.SnoozeRemainingFor(until, minutes, 30, Now));
            Assert.AreEqual(0, DoNotDisturbRules.SnoozeRemainingFor(until, minutes, 60, Now), "다른 길이 항목은 체크하지 않는다");

            long later = Now + TimeSpan.FromMinutes(5).Ticks;
            Assert.IsTrue(DoNotDisturbRules.ToggleSnooze(ref until, ref minutes, 60, later), "다른 길이를 누르면 그 길이로 다시 시작");
            Assert.AreEqual(later + TimeSpan.FromMinutes(60).Ticks, until);
            Assert.AreEqual(60, minutes);

            Assert.IsFalse(DoNotDisturbRules.ToggleSnooze(ref until, ref minutes, 60, later), "같은 길이를 다시 누르면 끈다");
            Assert.AreEqual(0L, until);
            Assert.AreEqual(0, minutes);
        }

        [Test]
        public void ToggleSnooze_ExpiredSameLength_StartsAgain()
        {
            long until = Now - 1; int minutes = 30;   // 30분이 이미 지났다(체크도 꺼져 보인다)
            Assert.IsTrue(DoNotDisturbRules.ToggleSnooze(ref until, ref minutes, 30, Now));
            Assert.AreEqual(Now + TimeSpan.FromMinutes(30).Ticks, until);
        }

        // ── 판정 ─────────────────────────────────────────────────────────────

        [Test]
        public void Judge_NothingSet_IsNone_AndDoesNotAskForegroundApp()
        {
            bool asked = false;
            var r = DoNotDisturbRules.Judge(Input(), () => { asked = true; return "game"; });
            Assert.AreEqual(DndReason.None, r);
            Assert.IsFalse(asked, "목록이 비면 앞 창을 조회하지 않는다(P/Invoke 생략)");
        }

        [Test]
        public void Judge_Priority_SnoozeThenScheduleThenApp()
        {
            long until = Now + TimeSpan.FromMinutes(10).Ticks;
            Assert.AreEqual(DndReason.Snoozed, DoNotDisturbRules.Judge(Input(true, 23 * 60, 7 * 60, 0, "game", until), () => "game"));
            Assert.AreEqual(DndReason.QuietHours, DoNotDisturbRules.Judge(Input(true, 23 * 60, 7 * 60, 0, "game"), () => "game"));
            Assert.AreEqual(DndReason.BusyApp, DoNotDisturbRules.Judge(Input(true, 23 * 60, 7 * 60, 12 * 60, "game"), () => "Game.exe"));
        }

        [Test]
        public void Judge_ScheduleOff_IgnoresHours()
            => Assert.AreEqual(DndReason.None, DoNotDisturbRules.Judge(Input(false, 23 * 60, 7 * 60, 0), () => ""));

        [Test]
        public void Judge_ExpiredSnooze_IsNone()
            => Assert.AreEqual(DndReason.None, DoNotDisturbRules.Judge(Input(snoozeUntil: Now - 1), () => ""));

        [Test]
        public void Judge_AppNotInForeground_IsNone()
            => Assert.AreEqual(DndReason.None, DoNotDisturbRules.Judge(Input(apps: "game"), () => "chrome"));

        [Test]
        public void Judge_NullProbe_TreatsForegroundAsUnknown()
            => Assert.AreEqual(DndReason.None, DoNotDisturbRules.Judge(Input(apps: "game"), null));

        // ── 시각 입력 ─────────────────────────────────────────────────────────

        [TestCase("23:00", 23 * 60)]
        [TestCase("7:30", 7 * 60 + 30)]
        [TestCase(" 07:05 ", 7 * 60 + 5)]
        [TestCase("0730", 7 * 60 + 30)]
        [TestCase("7", 7 * 60)]
        [TestCase("00:00", 0)]
        [TestCase("24:00", 0)]
        public void TryParseTime_Accepts(string text, int minute)
        {
            Assert.IsTrue(DoNotDisturbRules.TryParseTime(text, out int m), text);
            Assert.AreEqual(minute, m);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("25:00")]
        [TestCase("7:60")]
        [TestCase("abc")]
        [TestCase("12345")]
        [TestCase("-1")]
        public void TryParseTime_Rejects(string text) => Assert.IsFalse(DoNotDisturbRules.TryParseTime(text, out _), text ?? "(null)");

        [TestCase(0, "00:00")]
        [TestCase(7 * 60 + 5, "07:05")]
        [TestCase(23 * 60 + 59, "23:59")]
        public void FormatTime(int minute, string expected) => Assert.AreEqual(expected, DoNotDisturbRules.FormatTime(minute));
    }
}
