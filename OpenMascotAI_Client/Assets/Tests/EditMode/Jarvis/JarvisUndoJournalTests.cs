using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>세션 되돌리기 저널 — 스펙 2026-09-11 §3.1.</summary>
    public class JarvisUndoJournalTests
    {
        static UndoEntry E(string d) => new UndoEntry { Tool = "t", Description = d, Revert = () => Task.FromResult(ToolOutcome.Success(d)) };

        [Test]
        public void Push_NewestFirst_TakeRemovesInOrder()
        {
            var j = new JarvisUndoJournal(20);
            j.Push(E("a")); j.Push(E("b")); j.Push(E("c"));
            CollectionAssert.AreEqual(new[] { "c", "b", "a" }, j.Entries.Select(e => e.Description));
            var taken = j.Take(2);
            CollectionAssert.AreEqual(new[] { "c", "b" }, taken.Select(e => e.Description));
            Assert.AreEqual(1, j.Count);
            Assert.AreEqual(1, j.Take(5).Count, "남은 1건만 나온다");
            Assert.AreEqual(0, j.Count);
        }

        [Test]
        public void Cap_DropsOldest_AndNullRevertIgnored()
        {
            var j = new JarvisUndoJournal(2);
            j.Push(E("a")); j.Push(E("b")); j.Push(E("c"));
            CollectionAssert.AreEqual(new[] { "c", "b" }, j.Entries.Select(e => e.Description));
            j.Push(new UndoEntry { Description = "no-revert" });
            Assert.AreEqual(2, j.Count);
            Assert.AreNotEqual(default(DateTime), j.Entries[0].At, "At은 push 때 채워진다");
        }

        [Test]
        public void Concurrent_PushAndTake_DoesNotThrow()
        {
            var j = new JarvisUndoJournal(20);
            var writers = Enumerable.Range(0, 4).Select(n => Task.Run(() => { for (int i = 0; i < 200; i++) j.Push(E("x")); }));
            var readers = Enumerable.Range(0, 2).Select(n => Task.Run(() => { for (int i = 0; i < 200; i++) { j.Take(1); var snapshot = j.Entries; } }));
            Task.WaitAll(writers.Concat(readers).ToArray());
            Assert.LessOrEqual(j.Count, 20);
        }
    }
}
