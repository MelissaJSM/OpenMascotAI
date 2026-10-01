using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>답변 재생 중 도착한 외부 트리거·하루 첫 인사를 버리지 않고 미루는 대기열(S7 검토 (a)) — 상한·나이·종결 오류·한가 여유.</summary>
    public class DeferredSpeechQueueTests
    {
        static List<string> Take(DeferredSpeechQueue<string> q, float now)
        {
            Assert.That(q.TryTake(now, out var frames), Is.True);
            return frames;
        }

        [Test]
        public void StreamedTurn_CollectsFramesInOrder_UntilTaken()
        {
            var q = new DeferredSpeechQueue<string>();
            Assert.That(q.BeginTurn("T1", "s0", 0f), Is.EqualTo(0));
            Assert.That(q.Owns("T1"), Is.True);
            Assert.That(q.Append("T1", "s1"), Is.True);
            Assert.That(q.Complete("T1", "end", failed: false), Is.True);
            Assert.That(q.Count, Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { "s0", "s1", "end" }, Take(q, 1f));
            Assert.That(q.Count, Is.EqualTo(0));
            Assert.That(q.Owns("T1"), Is.False, "꺼낸 턴의 나머지 프레임은 평소 경로로 간다");
        }

        [Test]
        public void BeginTurn_ForOwnedTurn_AppendsInsteadOfDuplicating()
        {
            var q = new DeferredSpeechQueue<string>();
            q.BeginTurn("T1", "s0", 0f);
            q.BeginTurn("T1", "s1", 0.1f);
            Assert.That(q.Count, Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { "s0", "s1" }, Take(q, 1f));
        }

        [Test]
        public void IncompleteTurn_CanBeTaken_SoLiveFramesContinueNormally()
        {
            var q = new DeferredSpeechQueue<string>();
            q.BeginTurn("T1", "s0", 0f);
            CollectionAssert.AreEqual(new[] { "s0" }, Take(q, 2f));
            Assert.That(q.Append("T1", "s1"), Is.False, "꺼낸 뒤에는 모으지 않는다");
            Assert.That(q.Complete("T1", "end", false), Is.False);
        }

        [Test]
        public void FailedTurn_IsDropped()
        {
            var q = new DeferredSpeechQueue<string>();
            q.BeginTurn("T1", "s0", 0f);
            Assert.That(q.Complete("T1", "end-error", failed: true), Is.True);
            Assert.That(q.Count, Is.EqualTo(0), "끝까지 전달되지 않은 말은 미뤄 말하지 않는다");
            Assert.That(q.TryTake(1f, out _), Is.False);
        }

        [Test]
        public void UnknownTurn_IsRejected()
        {
            var q = new DeferredSpeechQueue<string>();
            Assert.That(q.Append("X", "s"), Is.False);
            Assert.That(q.Complete("X", "e", false), Is.False);
            Assert.That(q.Owns(null), Is.False);
            Assert.That(q.Owns(""), Is.False);
        }

        [Test]
        public void SingleShot_IsCompleteEntry_FifoWithTurns()
        {
            var q = new DeferredSpeechQueue<string>();
            q.AddComplete("result-A", 0f);
            q.BeginTurn("T1", "s0", 0.5f);
            CollectionAssert.AreEqual(new[] { "result-A" }, Take(q, 1f), "먼저 온 것이 먼저");
            CollectionAssert.AreEqual(new[] { "s0" }, Take(q, 1f));
        }

        [Test]
        public void Overflow_DropsOldest()
        {
            var q = new DeferredSpeechQueue<string>();
            Assert.That(DeferredSpeechQueue<string>.Capacity, Is.EqualTo(2));
            q.AddComplete("A", 0f);
            q.AddComplete("B", 1f);
            Assert.That(q.BeginTurn("T3", "C", 2f), Is.EqualTo(1), "세 번째가 오면 가장 오래된 것을 버린다");
            Assert.That(q.Count, Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { "B" }, Take(q, 3f));
            CollectionAssert.AreEqual(new[] { "C" }, Take(q, 3f));
        }

        [Test]
        public void Overflow_CanDropAnOwnedTurn_ThenItsFramesAreRejected()
        {
            var q = new DeferredSpeechQueue<string>();
            q.BeginTurn("T1", "a0", 0f);
            q.AddComplete("B", 1f);
            q.AddComplete("C", 2f);
            Assert.That(q.Owns("T1"), Is.False);
            Assert.That(q.Append("T1", "a1"), Is.False);
        }

        [Test]
        public void StaleEntries_AreDroppedWhenTaking()
        {
            var q = new DeferredSpeechQueue<string>();
            q.AddComplete("old", 0f);
            q.AddComplete("fresh", 200f);
            float now = DeferredSpeechQueue<string>.MaxAgeSec + 1f;
            CollectionAssert.AreEqual(new[] { "fresh" }, Take(q, now), "몇 분 지난 말은 뒤늦게 하지 않는다");
            Assert.That(q.TryTake(now + 1000f, out _), Is.False);
        }

        [Test]
        public void ShouldFlush_WaitsForIdleGrace()
        {
            var q = new DeferredSpeechQueue<string>();
            Assert.That(q.ShouldFlush(true, 0f), Is.False, "비어 있으면 꺼낼 것이 없다");
            q.AddComplete("A", 0f);
            Assert.That(q.ShouldFlush(false, 1f), Is.False, "재생 중");
            Assert.That(q.ShouldFlush(true, 2f), Is.False, "한가해진 바로 그 순간은 아니다");
            Assert.That(q.ShouldFlush(true, 2.5f), Is.False);
            Assert.That(q.ShouldFlush(true, 2f + DeferredSpeechQueue<string>.IdleGraceSec), Is.True);
            Assert.That(q.ShouldFlush(false, 3.5f), Is.False, "다시 바빠지면 잰 시간을 지운다");
            Assert.That(q.ShouldFlush(true, 4f), Is.False);
            Assert.That(q.ShouldFlush(true, 5f), Is.True);
        }

        [Test]
        public void Clear_DropsEverything()
        {
            var q = new DeferredSpeechQueue<string>();
            q.BeginTurn("T1", "s0", 0f);
            q.AddComplete("A", 0f);
            q.Clear();
            Assert.That(q.Count, Is.EqualTo(0));
            Assert.That(q.Owns("T1"), Is.False);
        }

        [Test]
        public void DeferrableSources_AreNotifyAndGreetingOnly()
        {
            Assert.That(ChatTurnLedger.IsDeferrable("notify"), Is.True);
            Assert.That(ChatTurnLedger.IsDeferrable("greeting"), Is.True);
            Assert.That(ChatTurnLedger.IsDeferrable("observe"), Is.False, "관찰 선톡은 기존 규칙(버림)");
            Assert.That(ChatTurnLedger.IsDeferrable("notification"), Is.False);
            Assert.That(ChatTurnLedger.IsDeferrable("chat"), Is.False);
            Assert.That(ChatTurnLedger.IsDeferrable(null), Is.False);
        }
    }
}
