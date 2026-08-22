using System.Collections.Generic;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>FilePrefetchQueue — 동시 발주 Window(3) 슬라이딩, take 시 다음 발주, 미발주 경로 즉시 발주, 중복·폴백 계약.</summary>
    public class FilePrefetchQueueTests
    {
        static List<string> Paths(int n) { var l = new List<string>(); for (int i = 0; i < n; i++) l.Add("f" + i); return l; }

        [Test]
        public void Window_IssuesAtMostThree_ThenSlidesOnTake()
        {
            var started = new List<string>();
            var q = new FilePrefetchQueue(Paths(6), p => { lock (started) started.Add(p); return new byte[] { (byte)p[1] }; });
            Assert.That(q.InFlightCount, Is.EqualTo(FilePrefetchQueue.Window));   // 발주 상태는 동기(워커 시작 시점과 무관)
            Assert.That(q.WaitingCount, Is.EqualTo(3));

            Assert.IsTrue(q.TryTake("f0", out var b0, out var e0), e0);
            Assert.That(b0, Is.EqualTo(new byte[] { (byte)'0' }));
            Assert.That(q.InFlightCount, Is.EqualTo(3), "take 후 다음 하나(f3) 발주");
            Assert.That(q.WaitingCount, Is.EqualTo(2));

            Assert.IsTrue(q.TryTake("f1", out _, out _));
            Assert.IsTrue(q.TryTake("f2", out _, out _));
            Assert.IsTrue(q.TryTake("f3", out _, out _));
            Assert.IsTrue(q.TryTake("f4", out _, out _));
            Assert.IsTrue(q.TryTake("f5", out var b5, out _));
            Assert.That(b5, Is.EqualTo(new byte[] { (byte)'5' }));
            Assert.That(q.InFlightCount, Is.EqualTo(0));
            Assert.That(q.WaitingCount, Is.EqualTo(0));
            lock (started) Assert.That(started, Is.EquivalentTo(Paths(6)));   // 각 경로 정확히 1회
        }

        [Test]
        public void IsReady_NotYetIssued_IssuesNow_AndCompletes()
        {
            var q = new FilePrefetchQueue(Paths(5), p => new byte[1]);
            Assert.That(q.InFlightCount, Is.EqualTo(3));
            // f4는 아직 대기 — IsReady가 발주한다(이후 완료되면 true)
            q.IsReady("f4");
            Assert.That(q.WaitingCount, Is.EqualTo(1), "f3만 대기에 남는다");
            Assert.IsTrue(q.Contains("f4"));
            Assert.IsTrue(q.TryTake("f4", out var b, out var err), err);
            Assert.That(b.Length, Is.EqualTo(1));
            Assert.IsTrue(q.IsReady("unknown"), "큐에 없는 경로는 곧바로 true(폴백)");
            Assert.IsFalse(q.TryTake("unknown", out _, out _));
        }

        [Test]
        public void Duplicates_OnlyOnce_AndReadErrorBecomesMessage()
        {
            int reads = 0;
            var q = new FilePrefetchQueue(new[] { "a", "A", "b", "b" }, p => { System.Threading.Interlocked.Increment(ref reads); if (p == "b") throw new System.IO.IOException("boom"); return new byte[2]; });
            Assert.IsTrue(q.TryTake("a", out _, out _));
            Assert.IsFalse(q.TryTake("b", out var bytes, out var err));
            Assert.IsNull(bytes);
            Assert.That(err, Is.EqualTo("boom"));
            Assert.That(reads, Is.EqualTo(2));
            Assert.IsFalse(q.Contains("a"), "take한 경로는 큐에서 빠진다");
        }
    }
}
