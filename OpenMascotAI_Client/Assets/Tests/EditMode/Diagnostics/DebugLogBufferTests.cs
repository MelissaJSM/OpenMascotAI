using System;
using System.Threading;
using NUnit.Framework;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Diagnostics.Tests
{
    public class DebugLogBufferTests
    {
        static readonly DateTime T0 = new DateTime(2026, 8, 21, 12, 0, 0);

        [Test]
        public void Add_ThenSnapshot_OldestFirst()
        {
            var b = new DebugLogBuffer(10);
            b.Add(DebugLogLevel.Log, "a", T0);
            b.Add(DebugLogLevel.Warning, "b", T0.AddSeconds(1));
            var s = b.Snapshot();
            Assert.AreEqual(2, s.Count);
            Assert.AreEqual("a", s[0].Message);
            Assert.AreEqual(DebugLogLevel.Warning, s[1].Level);
            Assert.AreEqual(T0.AddSeconds(1), s[1].Time);
        }

        [Test]
        public void Overflow_DropsOldest_KeepsCapacity()
        {
            var b = new DebugLogBuffer(3);
            for (int i = 1; i <= 5; i++) b.Add(DebugLogLevel.Log, i.ToString(), T0);
            var s = b.Snapshot();
            Assert.AreEqual(3, b.Count);
            CollectionAssert.AreEqual(new[] { "3", "4", "5" }, s.ConvertAll(e => e.Message));
        }

        [Test]
        public void Snapshot_FiltersByLevelMask()
        {
            var b = new DebugLogBuffer(10);
            b.Add(DebugLogLevel.Verbose, "v", T0);
            b.Add(DebugLogLevel.Log, "l", T0);
            b.Add(DebugLogLevel.Warning, "w", T0);
            b.Add(DebugLogLevel.Error, "e", T0);
            var s = b.Snapshot(DebugLogLevel.Warning | DebugLogLevel.Error);
            CollectionAssert.AreEqual(new[] { "w", "e" }, s.ConvertAll(x => x.Message));
            Assert.AreEqual(0, b.Snapshot(DebugLogLevel.None).Count);
        }

        [Test]
        public void Version_BumpsOnAddAndClear_ClearEmpties()
        {
            var b = new DebugLogBuffer(4);
            long v0 = b.Version;
            b.Add(DebugLogLevel.Log, "x", T0);
            Assert.AreEqual(v0 + 1, b.Version);
            b.Clear();
            Assert.AreEqual(v0 + 2, b.Version);
            Assert.AreEqual(0, b.Count);
            Assert.AreEqual(0, b.Snapshot().Count);
        }

        [Test]
        public void ConcurrentAdd_LosesNothing()
        {
            var b = new DebugLogBuffer(10000);
            var threads = new Thread[4];
            for (int t = 0; t < threads.Length; t++)
            {
                int id = t;
                threads[t] = new Thread(() => { for (int i = 0; i < 1000; i++) b.Add(DebugLogLevel.Verbose, id + ":" + i, T0); });
                threads[t].Start();
            }
            foreach (var th in threads) th.Join();
            Assert.AreEqual(4000, b.Count);
            Assert.AreEqual(4000, b.Snapshot().Count);
        }

        [Test]
        public void Capacity_MustBePositive()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DebugLogBuffer(0));
        }

        [Test]
        public void NullMessage_BecomesEmptyString()
        {
            var b = new DebugLogBuffer(2);
            b.Add(DebugLogLevel.Log, null, T0);
            Assert.AreEqual("", b.Snapshot()[0].Message);
        }

        [Test]
        public void ClearAfterWrap_ThenAdd_RestartsCleanly()
        {
            var b = new DebugLogBuffer(3);
            for (int i = 1; i <= 5; i++) b.Add(DebugLogLevel.Log, i.ToString(), T0);   // 한 바퀴 넘김
            b.Clear();
            b.Add(DebugLogLevel.Log, "x", T0);
            b.Add(DebugLogLevel.Log, "y", T0);
            CollectionAssert.AreEqual(new[] { "x", "y" }, b.Snapshot().ConvertAll(e => e.Message));
            Assert.AreEqual(2, b.Count);
        }

        [Test]
        public void ConcurrentAddWithReader_AllDistinctMessagesSurvive()
        {
            var b = new DebugLogBuffer(10000);
            bool done = false;
            System.Exception readerError = null;
            var reader = new Thread(() =>
            {
                try
                {
                    while (!System.Threading.Volatile.Read(ref done)) { var s = b.Snapshot(); _ = b.Version; }
                }
                catch (System.Exception e) { readerError = e; }
            });
            reader.Start();
            var writers = new Thread[4];
            for (int t = 0; t < writers.Length; t++)
            {
                int id = t;
                writers[t] = new Thread(() => { for (int i = 0; i < 1000; i++) b.Add(DebugLogLevel.Verbose, id + ":" + i, T0); });
                writers[t].Start();
            }
            foreach (var th in writers) th.Join();
            System.Threading.Volatile.Write(ref done, true);
            reader.Join();
            Assert.IsNull(readerError, "reader thread threw: " + readerError);
            var msgs = new System.Collections.Generic.HashSet<string>(b.Snapshot().ConvertAll(e => e.Message));
            Assert.AreEqual(4000, msgs.Count);
        }
    }
}
