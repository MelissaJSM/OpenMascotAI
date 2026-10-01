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
    }
}
