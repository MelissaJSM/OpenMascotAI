using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>바쁜 동안 쌓았다가 한가해지면 꺼내는 대기 모델의 공통 기반(K8 선톡 미루기 + K9 놓친 알림 모으기) — 상한·나이·한가 여유·꺼내기.</summary>
    public class IdleDeferralTests
    {
        [Test]
        public void Push_OverCapacity_DropsOldest_AndReportsThem()
        {
            var q = new IdleDeferral<string>(capacity: 2, maxAgeSec: 100f, idleGraceSec: 1f);
            var dropped = new List<string>();
            Assert.That(q.Push("a", 0f, dropped), Is.EqualTo(0));
            q.Push("b", 1f, dropped);
            Assert.That(q.Push("c", 2f, dropped), Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { "a" }, dropped, "넘쳐 버린 항목을 알려 준다(파일 정리용)");
            Assert.That(q.Count, Is.EqualTo(2));
            Assert.That(q[0], Is.EqualTo("b"), "오래된 순");
            Assert.That(q[1], Is.EqualTo("c"));
        }

        [Test]
        public void TryTakeOldest_ExpiresStaleFirst()
        {
            var q = new IdleDeferral<string>(4, maxAgeSec: 10f, idleGraceSec: 1f);
            q.Push("old", 0f);
            q.Push("fresh", 8f);
            var expired = new List<string>();
            Assert.That(q.TryTakeOldest(11f, out var item, expired), Is.True);
            Assert.That(item, Is.EqualTo("fresh"));
            CollectionAssert.AreEqual(new[] { "old" }, expired);
            Assert.That(q.TryTakeOldest(11f, out _), Is.False);
        }

        [Test]
        public void TakeAll_ReturnsOldestFirst_AndEmpties()
        {
            var q = new IdleDeferral<string>(4, 100f, 1f);
            q.Push("a", 0f);
            q.Push("b", 1f);
            CollectionAssert.AreEqual(new[] { "a", "b" }, q.TakeAll(2f));
            Assert.That(q.Count, Is.EqualTo(0));
        }

        [Test]
        public void ShouldFlush_NeedsItemsAndIdleGrace_ResetWhenBusy()
        {
            var q = new IdleDeferral<string>(4, 100f, idleGraceSec: 2f);
            Assert.That(q.ShouldFlush(true, 0f), Is.False, "비어 있으면 꺼낼 것이 없다");
            q.Push("a", 0f);
            Assert.That(q.ShouldFlush(false, 0.5f), Is.False, "바쁘면 꺼내지 않는다");
            Assert.That(q.ShouldFlush(true, 1f), Is.False, "한가해진 순간부터 잰다");
            Assert.That(q.ShouldFlush(true, 2.9f), Is.False);
            Assert.That(q.ShouldFlush(true, 3f), Is.True);
            Assert.That(q.ShouldFlush(false, 3.5f), Is.False, "바빠지면 잰 시간을 지운다");
            Assert.That(q.ShouldFlush(true, 4f), Is.False);
            Assert.That(q.ShouldFlush(true, 6f), Is.True);
        }

        [Test]
        public void Taking_RestartsTheIdleClock()
        {
            var q = new IdleDeferral<string>(4, 100f, idleGraceSec: 1f);
            q.Push("a", 0f);
            q.Push("b", 0f);
            q.ShouldFlush(true, 0f);
            Assert.That(q.ShouldFlush(true, 1f), Is.True);
            q.TryTakeOldest(1f, out _);
            Assert.That(q.ShouldFlush(true, 1.5f), Is.False, "꺼낸 말이 재생되는 동안은 다시 여유를 둔다");
            Assert.That(q.ShouldFlush(true, 2.5f), Is.True);
        }

        [Test]
        public void Remove_TakesOutThatItemOnly()
        {
            var q = new IdleDeferral<string>(4, 100f, 1f);
            q.Push("a", 0f);
            q.Push("b", 0f);
            Assert.That(q[1], Is.EqualTo("b"));
            Assert.That(q.Remove("a"), Is.True);
            Assert.That(q.Remove("zzz"), Is.False);
            Assert.That(q.Count, Is.EqualTo(1));
            Assert.That(q[0], Is.EqualTo("b"), "남은 것은 순서를 지킨다");
        }

        [Test]
        public void Clear_ReportsRemoved()
        {
            var q = new IdleDeferral<string>(4, 100f, 1f);
            q.Push("a", 0f);
            var removed = new List<string>();
            q.Clear(removed);
            CollectionAssert.AreEqual(new[] { "a" }, removed);
            Assert.That(q.Count, Is.EqualTo(0));
        }
    }
}
