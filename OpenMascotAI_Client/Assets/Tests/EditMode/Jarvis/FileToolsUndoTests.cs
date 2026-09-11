using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>파일 도구 역연산 — 스펙 2026-09-11 §3.3. 임시 폴더에서 실행 → undo → 원상태.</summary>
    public class FileToolsUndoTests
    {
        string _dir; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-undo-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _tools = FileTools.Create(JarvisPaths.Default()).ToDictionary(t => t.Name);
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => Task.Run(() => _tools[name].RunAsync(a, null, CancellationToken.None)).GetAwaiter().GetResult();
        static ToolOutcome Undo(ToolOutcome r) => Task.Run(r.Undo).GetAwaiter().GetResult();
        string P(string name) => Path.Combine(_dir, name);

        [Test]
        public void Rename_Undo_RestoresName_AndStaleWhenMovedAway()
        {
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("rename", Args("path", P("a.txt"), "new_name", "b.txt"));
            Assert.IsTrue(r.Ok, r.Output); Assert.IsNotNull(r.Undo); StringAssert.Contains("a.txt → b.txt", r.UndoDescription);
            Assert.IsTrue(Undo(r).Ok);
            Assert.IsTrue(File.Exists(P("a.txt"))); Assert.IsFalse(File.Exists(P("b.txt")));

            var r2 = Run("rename", Args("path", P("a.txt"), "new_name", "c.txt"));
            File.Move(P("c.txt"), P("elsewhere.txt"));
            var u = Undo(r2);
            Assert.IsFalse(u.Ok); Assert.AreEqual("undo_stale", u.Error);
        }

        [Test]
        public void Move_Undo_MovesBack_DescriptionNotesOverwrite()
        {
            Directory.CreateDirectory(P("sub"));
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("move", Args("src", P("a.txt"), "dst", P("sub\\a.txt")));
            Assert.IsTrue(r.Ok, r.Output); StringAssert.DoesNotContain("복구 불가", r.UndoDescription);
            Assert.IsTrue(Undo(r).Ok); Assert.IsTrue(File.Exists(P("a.txt")));

            File.WriteAllText(P("sub\\a.txt"), "old");
            var r2 = Run("move", Args("src", P("a.txt"), "dst", P("sub\\a.txt")));
            Assert.IsTrue(r2.Ok, r2.Output); StringAssert.Contains("복구 불가", r2.UndoDescription);
        }

        [Test]
        public void Copy_Undo_OnlyWhenNew()
        {
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("copy", Args("src", P("a.txt"), "dst", P("b.txt")));
            Assert.IsNotNull(r.Undo);
            Assert.IsTrue(Undo(r).Ok);
            Assert.IsFalse(File.Exists(P("b.txt")), "복사본은 휴지통으로");
            Assert.IsTrue(File.Exists(P("a.txt")));

            File.WriteAllText(P("b.txt"), "old");
            var r2 = Run("copy", Args("src", P("a.txt"), "dst", P("b.txt")));
            Assert.IsTrue(r2.Ok); Assert.IsNull(r2.Undo, "덮어쓴 복사는 되돌릴 수 없다");
        }

        [Test]
        public void CreateFolder_Undo_OnlyWhenEmpty()
        {
            var r = Run("create_folder", Args("path", P("new")));
            Assert.IsNotNull(r.Undo);
            File.WriteAllText(P("new\\x.txt"), "1");
            var u = Undo(r);
            Assert.IsFalse(u.Ok); Assert.AreEqual("undo_stale", u.Error);
            File.Delete(P("new\\x.txt"));
            var r2 = Run("create_folder", Args("path", P("new2")));
            Assert.IsTrue(Undo(r2).Ok); Assert.IsFalse(Directory.Exists(P("new2")));
            var r3 = Run("create_folder", Args("path", P("new")));
            Assert.IsNull(r3.Undo, "이미 있던 폴더는 되돌릴 게 없다");
        }

        [Test]
        public void WriteTextFile_Undo_New_Overwrite_Append()
        {
            var r1 = Run("write_text_file", Args("path", P("n.txt"), "text", "hello"));
            Assert.IsNotNull(r1.Undo); Assert.IsTrue(Undo(r1).Ok); Assert.IsFalse(File.Exists(P("n.txt")));

            File.WriteAllText(P("o.txt"), "원래");
            var r2 = Run("write_text_file", Args("path", P("o.txt"), "text", "새것"));
            Assert.IsTrue(Undo(r2).Ok); Assert.AreEqual("원래", File.ReadAllText(P("o.txt")));

            File.WriteAllText(P("p.txt"), "ab");
            var r3 = Run("write_text_file", Args("path", P("p.txt"), "text", "cd", "append", true));
            Assert.AreEqual("abcd", File.ReadAllText(P("p.txt")));
            Assert.IsTrue(Undo(r3).Ok); Assert.AreEqual("ab", File.ReadAllText(P("p.txt")));
        }

        [Test]
        public void Zip_And_Unzip_Undo_WhenNew()
        {
            File.WriteAllText(P("a.txt"), "1");
            var z = Run("zip", Args("paths", new List<object> { P("a.txt") }, "dst", P("out.zip")));
            Assert.IsTrue(z.Ok, z.Output); Assert.IsNotNull(z.Undo);
            var u = Run("unzip", Args("src", P("out.zip"), "dst", P("unz")));
            Assert.IsTrue(u.Ok, u.Output); Assert.IsNotNull(u.Undo);
            Assert.IsTrue(Undo(u).Ok); Assert.IsFalse(Directory.Exists(P("unz")));
            Assert.IsTrue(Undo(z).Ok); Assert.IsFalse(File.Exists(P("out.zip")));
        }

        [Test]
        public void MoveToRecycleBin_HasUndo_WithRestoreDescription()
        {
            File.WriteAllText(P("r.txt"), "1");
            var r = Run("move_to_recycle_bin", Args("path", P("r.txt")));
            Assert.IsTrue(r.Ok, r.Output); Assert.IsNotNull(r.Undo); StringAssert.Contains("휴지통", r.UndoDescription);
            var u = Undo(r);   // 실제 휴지통 복원 — 임시 폴더 파일도 $Recycle.Bin에 들어가므로 되돌아와야 한다
            Assert.IsTrue(u.Ok, u.Output); Assert.IsTrue(File.Exists(P("r.txt")));
        }
    }
}
