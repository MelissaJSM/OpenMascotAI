using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 한 번만 띄우는 안내 말풍선 대기열 — 앱 폴더 쓰기 불가·서버/클라 버전 불일치처럼 "기동 때 한 번" 알릴 문구가
    /// 캐릭터가 말하는 중이라 생략되면 조금 뒤 다시 시도하고, 띄운 문구는 같은 실행 동안 다시 띄우지 않는다.
    /// </summary>
    public class NoticeQueueTests
    {
        [Test]
        public void Shown_IsRemovedFromQueue()
        {
            var q = new NoticeQueue();
            Assert.IsTrue(q.Enqueue("A"));
            var shown = new List<string>();
            Assert.IsTrue(q.TryShowNext(0f, t => { shown.Add(t); return true; }));
            CollectionAssert.AreEqual(new[] { "A" }, shown);
            Assert.IsFalse(q.HasPending);
        }

        [Test]
        public void Suppressed_StaysPending_AndRetriesAfterInterval()
        {
            var q = new NoticeQueue();
            q.Enqueue("A");
            int calls = 0;
            Assert.IsFalse(q.TryShowNext(0f, _ => { calls++; return false; }), "말하는 중이라 생략됨");
            Assert.IsTrue(q.HasPending);
            Assert.IsFalse(q.TryShowNext(1f, _ => { calls++; return true; }), "재시도 간격 전에는 다시 묻지 않는다");
            Assert.AreEqual(1, calls);
            Assert.IsTrue(q.TryShowNext(NoticeQueue.RetrySec, _ => { calls++; return true; }));
            Assert.AreEqual(2, calls);
            Assert.IsFalse(q.HasPending);
        }

        [Test]
        public void Repeatable_CanBeShownAgainLater_ButNotQueuedTwice()
        {
            // 새 대화 시작 결과처럼 사용자가 다시 할 수 있는 동작의 안내는 실행 중 여러 번 띄운다 — 대기 중인 같은 문구만 거른다.
            var q = new NoticeQueue();
            Assert.IsTrue(q.EnqueueRepeatable("R"));
            Assert.IsFalse(q.EnqueueRepeatable("R"), "이미 대기 중");
            Assert.IsTrue(q.TryShowNext(0f, _ => true));
            Assert.IsTrue(q.EnqueueRepeatable("R"), "띄운 뒤에는 다시 넣을 수 있다");
            Assert.IsTrue(q.TryShowNext(NoticeQueue.RetrySec, _ => true));
            Assert.IsFalse(q.EnqueueRepeatable(""), "빈 문구");
            Assert.IsFalse(q.EnqueueRepeatable(null));
        }

        [Test]
        public void Repeatable_DoesNotBlockOnceOnlyNotices()
        {
            var q = new NoticeQueue();
            Assert.IsTrue(q.EnqueueRepeatable("X"));
            Assert.IsTrue(q.TryShowNext(0f, _ => true));
            Assert.IsTrue(q.Enqueue("X"), "한 번만 안내 기록과 섞이지 않는다");
        }

        [Test]
        public void SameText_IsShownOncePerRun()
        {
            var q = new NoticeQueue();
            Assert.IsTrue(q.Enqueue("A"));
            Assert.IsFalse(q.Enqueue("A"), "대기 중인 같은 문구는 다시 넣지 않는다");
            q.TryShowNext(0f, _ => true);
            Assert.IsFalse(q.Enqueue("A"), "이미 띄운 문구도 다시 넣지 않는다(재접속마다 반복 금지)");
            Assert.IsFalse(q.HasPending);
        }

        [Test]
        public void EmptyText_IsIgnored()
        {
            var q = new NoticeQueue();
            Assert.IsFalse(q.Enqueue(null));
            Assert.IsFalse(q.Enqueue("  "));
            Assert.IsFalse(q.HasPending);
            Assert.IsFalse(q.TryShowNext(0f, _ => true));
        }

        [Test]
        public void Fifo_OnePerTry()
        {
            var q = new NoticeQueue();
            q.Enqueue("A");
            q.Enqueue("B");
            var shown = new List<string>();
            q.TryShowNext(0f, t => { shown.Add(t); return true; });
            q.TryShowNext(0.1f, t => { shown.Add(t); return true; });
            Assert.AreEqual(1, shown.Count, "한 번 띄운 뒤에는 간격을 두고 다음 것을 띄운다(앞 말풍선을 바로 덮지 않게)");
            q.TryShowNext(NoticeQueue.RetrySec, t => { shown.Add(t); return true; });
            CollectionAssert.AreEqual(new[] { "A", "B" }, shown);
        }

        [Test]
        public void OnShown_RunsOnceWhenActuallyShown_NotWhenSuppressed()
        {
            // 첫 실행 안내(C14)처럼 "띄웠다"는 사실을 기록해야 하는 안내 — 생략된 시도에서는 기록하지 않는다.
            var q = new NoticeQueue();
            int shownCalls = 0;
            Assert.IsTrue(q.Enqueue("A", () => shownCalls++));
            q.TryShowNext(0f, _ => false);
            Assert.AreEqual(0, shownCalls, "말하는 중이라 생략 — 아직 띄우지 않았다");
            q.TryShowNext(NoticeQueue.RetrySec, _ => true);
            Assert.AreEqual(1, shownCalls);
            q.TryShowNext(NoticeQueue.RetrySec * 2, _ => true);
            Assert.AreEqual(1, shownCalls, "한 번만");
        }

        [Test]
        public void OnShown_DuplicateEnqueue_DoesNotReplaceOrRunTheCallback()
        {
            var q = new NoticeQueue();
            int first = 0, second = 0;
            q.Enqueue("A", () => first++);
            Assert.IsFalse(q.Enqueue("A", () => second++));
            q.TryShowNext(0f, _ => true);
            Assert.AreEqual(1, first);
            Assert.AreEqual(0, second);
        }
    }
}
