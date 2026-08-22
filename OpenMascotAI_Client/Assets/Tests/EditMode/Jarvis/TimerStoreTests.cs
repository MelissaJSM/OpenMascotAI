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
    }
}
