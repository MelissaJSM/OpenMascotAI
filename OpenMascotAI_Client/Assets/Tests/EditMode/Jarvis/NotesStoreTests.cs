using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class NotesStoreTests
    {
        string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "jarvis-notes-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        [Test]
        public void Notes_CRUD_And_Search_And_Trash()
        {
            var s = new NotesStore(_dir);
            var n1 = s.AddNote("장보기: 우유, 계란", "장보기");
            var n2 = s.AddNote("회의는 3시", null);
            Assert.AreEqual(2, s.Notes.Count);
            Assert.AreEqual("회의는 3시", n2.Title, "제목 없으면 첫 줄");
            var hits = s.Search("우유", 10); Assert.AreEqual(1, hits.Count); Assert.AreEqual(n1.Id, hits[0].Id);
            Assert.IsTrue(s.DeleteNote(n1.Id));
            Assert.AreEqual(1, s.Notes.Count);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "notes_trash.json")));
            var s2 = new NotesStore(_dir); Assert.AreEqual(1, s2.Notes.Count);
            StringAssert.Contains("회의는 3시", s2.FormatList());
        }

        [Test]
        public void Todos()
        {
            var s = new NotesStore(_dir);
            var t = s.AddTodo("세탁기 돌리기");
            Assert.IsFalse(t.Done);
            Assert.IsTrue(s.CompleteTodo(t.Id));
            Assert.IsTrue(new NotesStore(_dir).Todos[0].Done);
            StringAssert.Contains("[x] 세탁기 돌리기", s.FormatTodos());
        }

        [Test]
        public void Create_RegistersTools()
        {
            TimerTools.Service svc = null;
            var timer = new System.Collections.Generic.List<IJarvisTool>(TimerTools.Create(() => svc));
            CollectionAssert.AreEquivalent(new[] { "set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer", "notify", "get_datetime" }, timer.ConvertAll(t => t.Name));
            Assert.IsTrue(timer.TrueForAll(t => t.Category == "timer"));
            var clip = new System.Collections.Generic.List<IJarvisTool>(ClipboardTools.Create());
            CollectionAssert.AreEquivalent(new[] { "get_clipboard_text", "set_clipboard_text", "clipboard_history" }, clip.ConvertAll(t => t.Name));
            var notes = new System.Collections.Generic.List<IJarvisTool>(NotesTools.Create(() => null));
            CollectionAssert.AreEquivalent(new[] { "take_note", "read_notes", "list_notes", "delete_note", "add_todo", "list_todos", "complete_todo" }, notes.ConvertAll(t => t.Name));
            Assert.AreEqual("recycle", notes.Find(t => t.Name == "delete_note").RiskGroup(new ToolArgs(null)));
        }
    }
}
