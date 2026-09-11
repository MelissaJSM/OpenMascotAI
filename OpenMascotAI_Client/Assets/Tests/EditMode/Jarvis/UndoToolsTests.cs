using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>undo_last·list_undo — 스펙 2026-09-11 §3.2.</summary>
    public class UndoToolsTests
    {
        JarvisUndoJournal _j; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _j = new JarvisUndoJournal(20);
            _tools = UndoTools.Create(() => _j).ToDictionary(t => t.Name);
        }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => Task.Run(() => _tools[name].RunAsync(a, null, CancellationToken.None)).GetAwaiter().GetResult();

        UndoEntry E(string d, bool ok = true, List<string> log = null) => new UndoEntry
        {
            Tool = "t", Description = d, At = new DateTime(2026, 9, 11, 14, 2, 0),
            Revert = () => { log?.Add(d); return Task.FromResult(ok ? ToolOutcome.Success("r") : ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: x")); },
        };

        [Test]
        public void Categories_AreSelf_AndNoRisk()
        {
            foreach (var t in _tools.Values) { Assert.AreEqual(JarvisCategories.Self, t.Category); Assert.IsNull(t.RiskGroup(Args())); }
        }

        [Test]
        public void UndoLast_Empty_IsNothingToUndo()
        {
            var r = Run("undo_last", Args());
            Assert.IsFalse(r.Ok); Assert.AreEqual("nothing_to_undo", r.Error);
        }

        [Test]
        public void UndoLast_Steps2_RevertsNewestFirst_AndHasNoUndoItself()
        {
            var log = new List<string>();
            _j.Push(E("a", log: log)); _j.Push(E("b", log: log)); _j.Push(E("c", log: log));
            var r = Run("undo_last", Args("steps", 2.0));
            Assert.IsTrue(r.Ok, r.Output);
            CollectionAssert.AreEqual(new[] { "c", "b" }, log);
            StringAssert.Contains("되돌림: c", r.Output); StringAssert.Contains("되돌림: b", r.Output);
            Assert.AreEqual(1, _j.Count);
            Assert.IsNull(r.Undo, "undo_last 자신은 저널에 들어가면 안 된다");
        }

        [Test]
        public void UndoLast_StopsAtFirstFailure_AndPutsRemainingBack()
        {
            var log = new List<string>();
            _j.Push(E("a", log: log)); _j.Push(E("b", ok: false, log: log)); _j.Push(E("c", log: log));
            var r = Run("undo_last", Args("steps", 3.0));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("undo_failed", r.Error);
            CollectionAssert.AreEqual(new[] { "c", "b" }, log, "b에서 멈춘다");
            StringAssert.Contains("되돌림: c", r.Output); StringAssert.Contains("실패: b", r.Output); StringAssert.Contains("되돌릴 수 없어요", r.Output);
            Assert.AreEqual(1, _j.Count, "a는 저널에 남는다");
            Assert.AreEqual("a", _j.Entries[0].Description);
        }

        [Test]
        public void ListUndo_Format_NewestFirst_OrEmptyNote()
        {
            StringAssert.Contains("되돌릴 작업이 없어요", Run("list_undo", Args()).Output);
            _j.Push(E("이름 변경: a → b")); _j.Push(E("복사: c"));
            var r = Run("list_undo", Args());
            Assert.IsTrue(r.Ok);
            var lines = r.Output.Split('\n');
            Assert.AreEqual("[1] 14:02 복사: c", lines[0]);
            Assert.AreEqual("[2] 14:02 이름 변경: a → b", lines[1]);
        }
    }
}
