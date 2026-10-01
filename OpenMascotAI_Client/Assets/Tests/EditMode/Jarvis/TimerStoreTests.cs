using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class TimerStoreTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-timers-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown()
        {
            if (File.Exists(_file)) File.Delete(_file);
            // 손상 파일 시험이 남긴 옆 사본(.corrupt-시각.bak, D25)도 치운다 — TEMP에 쌓이지 않게.
            foreach (var bak in Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".*.bak")) File.Delete(bak);
        }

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

        /// <summary>
        /// 호스트는 메인스레드에서 PopDue를, 도구는 스레드풀에서 추가·조회를 부른다 — 같은 List를 동시에
        /// 만져도 깨지지 않아야 한다(락 없이는 InvalidOperationException·항목 유실이 난다).
        /// </summary>
        [Test]
        public void Concurrent_AddAndPop_IsSafe()
        {
            var store = new TimerStore(_file);
            var now = new DateTime(2026, 8, 22, 10, 0, 0);
            Exception failure = null;
            var reader = Task.Run(() =>
            {
                try
                {
                    for (int i = 0; i < 200; i++)
                    {
                        store.PopDue(now.AddMinutes(-5));   // 아직 만료된 게 없다 — 목록만 훑는다
                        store.Format(now);
                        var _ = store.Entries.Count;
                    }
                }
                catch (Exception e) { failure = e; }
            });
            Assert.DoesNotThrow(() => Parallel.For(0, 200, i => store.AddTimer(60, "t" + i, now)));
            reader.Wait(30000);
            Assert.IsNull(failure, "동시 읽기 중 예외: " + failure);
            Assert.AreEqual(200, store.Entries.Count);
        }

        /// <summary>숫자 id는 라벨 부분 일치로 새면 안 된다 — "1"이 "회의 1차"를 지우면 엉뚱한 예약이 사라진다.</summary>
        [Test]
        public void Cancel_NumericId_DoesNotMatchLabel()
        {
            var store = new TimerStore(_file);
            var now = new DateTime(2026, 8, 22, 10, 0, 0);
            var first = store.AddTimer(60, "a", now);
            store.AddTimer(120, "회의 1차", now);
            Assert.AreEqual("1", first.Id);
            Assert.IsTrue(store.Cancel("1"));
            var left = store.Entries;
            Assert.AreEqual(1, left.Count);
            Assert.AreEqual("회의 1차", left[0].Label);
            Assert.IsFalse(store.Cancel("3"));   // 없는 id가 라벨 부분 일치로 새지 않는다
        }

        // ── 만료 통보 문구 ──────────────────────────────────────────────────
        // 서버 알림 프롬프트에는 이 문자열 하나만 전달된다 — 길이가 빠지면 모델이 지어낸다
        // (2026-08-26 실측: 30초 타이머를 "1분짜리 타이머 끝났어요"라고 말했다).

        [Test]
        public void DueAnnouncement_Timer_CarriesDuration()
        {
            var now = new DateTime(2026, 8, 26, 9, 17, 0);
            var s = new TimerStore(_file);
            var e = s.AddTimer(30, "멜리사님 타이머", now);
            Assert.AreEqual("'멜리사님 타이머' 시간이 됐어요 (30초 타이머)", TimerStore.DueAnnouncement(e));
        }

        [Test]
        public void DueAnnouncement_Alarm_And_Reminder_CarryDueTime()
        {
            var now = new DateTime(2026, 8, 26, 9, 17, 0);
            var s = new TimerStore(_file);
            var alarm = s.AddAlarm("07:30", "기상", now);
            var rem = s.AddReminder("2026-08-27 14:05", "약 먹기", now);
            Assert.AreEqual("'기상' 시간이 됐어요 (07:30 알람)", TimerStore.DueAnnouncement(alarm));
            Assert.AreEqual("'약 먹기' 시간이 됐어요 (14:05 알림)", TimerStore.DueAnnouncement(rem));
        }

        [Test]
        public void DueAnnouncement_EmptyLabel_FallsBackToKindName()
        {
            var now = new DateTime(2026, 8, 26, 9, 17, 0);
            var s = new TimerStore(_file);
            var e = s.AddTimer(90, null, now);
            // 라벨이 비면 AddTimer가 "타이머"를 채운다 — 문구가 라벨 없이 깨지지 않는지만 본다.
            Assert.AreEqual("'타이머' 시간이 됐어요 (1분 30초 타이머)", TimerStore.DueAnnouncement(e));
        }

        [Test]
        public void DueAnnouncement_LegacyEntryWithoutCreated_OmitsDuration()
        {
            // created 필드가 없던 시절의 timers.json — 길이를 모르니 종류만 말한다(빈 괄호·엉뚱한 숫자 금지).
            File.WriteAllText(_file,
                "[{\"id\":\"1\",\"kind\":\"timer\",\"label\":\"구버전\",\"due\":\"2026-08-26T09:20:00.0000000\"}]");
            var s = new TimerStore(_file);
            Assert.AreEqual(1, s.Entries.Count);
            Assert.AreEqual("'구버전' 시간이 됐어요 (타이머)", TimerStore.DueAnnouncement(s.Entries[0]));
        }

        [Test]
        public void Created_SurvivesSaveAndLoad()
        {
            var now = new DateTime(2026, 8, 26, 9, 17, 0, DateTimeKind.Local);
            new TimerStore(_file).AddTimer(45, "왕복", now);
            var reloaded = new TimerStore(_file);
            Assert.AreEqual("'왕복' 시간이 됐어요 (45초 타이머)", TimerStore.DueAnnouncement(reloaded.Entries[0]));
        }

        [Test]
        public void DueAnnouncement_NullEntry_IsEmpty()
        {
            Assert.AreEqual("", TimerStore.DueAnnouncement(null));
        }

        [Test]
        public void CorruptFile_StartsEmpty_KeepsCorruptBak_AndNextSaveWritesFreshFile()
        {
            // 쓰는 도중 끊긴 timers.json — 빈 목록으로 시작하되 원본은 .corrupt-시각.bak으로 남아야 한다(D25).
            File.WriteAllText(_file, "[{\"id\":\"1\",\"kind\":\"alarm\",\"due\":\"2026-");
            var s = new TimerStore(_file);
            Assert.AreEqual(0, s.Entries.Count);
            var baks = Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".corrupt-*.bak");
            Assert.AreEqual(1, baks.Length);
            s.AddTimer(60, "새", new DateTime(2026, 10, 1, 9, 0, 0));
            Assert.AreEqual(1, new TimerStore(_file).Entries.Count);
            Assert.IsFalse(File.Exists(_file + ".tmp"), "임시 파일이 남으면 안 된다");
        }

        [Test]
        public void LockedFileAtLoad_ReReadBeforeFirstAdd_KeepsOldTimers()
        {
            // 기동 순간 잠겨 못 읽은 timers.json — 첫 추가 전에 다시 읽어 옛 예약 위에 더한다(검토 사소 5).
            var now = new DateTime(2026, 10, 1, 9, 0, 0);
            new TimerStore(_file).AddAlarm("10:00", "회의", null, now);
            TimerStore s;
            using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                s = new TimerStore(_file);
            Assert.AreEqual(0, s.Entries.Count);
            s.AddTimer(60, "라면", now);
            Assert.AreEqual(2, s.Entries.Count);
            Assert.AreEqual(2, new TimerStore(_file).Entries.Count);
            Assert.AreEqual(0, Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".unreadable-*.bak").Length);
        }

        [TestCase(0, "0초")]
        [TestCase(45, "45초")]
        [TestCase(60, "1분")]
        [TestCase(90, "1분 30초")]
        [TestCase(3600, "1시간")]
        [TestCase(3900, "1시간 5분")]
        [TestCase(86400, "1일")]
        [TestCase(90000, "1일 1시간")]
        public void Duration_DropsZeroUnits(int seconds, string expected)
        {
            // Remaining과 달리 "1분 0초"처럼 0인 자리를 남기지 않는다.
            Assert.AreEqual(expected, TimerStore.Duration(TimeSpan.FromSeconds(seconds)));
        }
    }
}
