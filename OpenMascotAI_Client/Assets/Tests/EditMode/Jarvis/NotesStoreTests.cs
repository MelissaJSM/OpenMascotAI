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

        // ── D25: 원자적 쓰기·깨진 파일 격리 ─────────────────────────────────────

        [Test]
        public void CorruptNotesFile_StartsEmpty_AndKeepsOriginalAsCorruptBak()
        {
            var notes = Path.Combine(_dir, "notes.json");
            File.WriteAllText(notes, "[{\"id\":\"1\",\"title\":\"잘림");   // 쓰는 도중 끊긴 모양
            var s = new NotesStore(_dir);
            Assert.AreEqual(0, s.Notes.Count, "손상 파일은 빈 목록으로 시작");
            var baks = Directory.GetFiles(_dir, "notes.json.corrupt-*.bak");
            Assert.AreEqual(1, baks.Length, "원본은 .corrupt-시각.bak으로 남는다");

            s.AddNote("새 메모", null);
            Assert.AreEqual(1, new NotesStore(_dir).Notes.Count, "새 파일로 다시 쓴다");
            Assert.IsTrue(File.Exists(baks[0]), "사본은 덮이지 않는다");
            Assert.AreEqual(0, Directory.GetFiles(_dir, "*.tmp").Length, "임시 파일이 남으면 안 된다");
        }

        [Test]
        public void LockedNotesFileAtLoad_ReReadBeforeFirstWrite_KeepsOldNotes()
        {
            // 기동 순간 백신·동기화 도구가 잠깐 잡아 못 읽었어도, 첫 쓰기 전에 한 번 다시 읽어 그 내용 위에 쓴다(검토 사소 5).
            var first = new NotesStore(_dir);
            first.AddNote("지키고 싶은 메모", null);
            var notes = Path.Combine(_dir, "notes.json");
            NotesStore s;
            using (new FileStream(notes, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                s = new NotesStore(_dir);   // 백신·동기화 도구가 잠깐 잡은 순간 기동
            Assert.AreEqual(0, s.Notes.Count);

            var added = s.AddNote("다음 메모", null);
            Assert.AreEqual(2, s.Notes.Count, "옛 메모 위에 더했다");
            Assert.AreEqual("2", added.Id, "번호도 이어진다");
            Assert.AreEqual(2, new NotesStore(_dir).Notes.Count, "파일에도 둘 다");
            Assert.AreEqual(0, Directory.GetFiles(_dir, "notes.json.unreadable-*.bak").Length, "다시 읽었으니 옮길 필요가 없다");
        }

        [Test]
        public void LockedNotesFile_StillLockedAtFirstWrite_IsSetAsideBeforeLaterWrite()
        {
            // 첫 쓰기 때도 여전히 잠겨 있으면 그 쓰기는 건너뛰고(메모리에만), 다음 쓰기에서 원본을 옆으로 옮긴 뒤 쓴다 — 덮어 잃지 않는다.
            var first = new NotesStore(_dir);
            first.AddNote("지키고 싶은 메모", null);
            var notes = Path.Combine(_dir, "notes.json");
            NotesStore s;
            using (new FileStream(notes, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                s = new NotesStore(_dir);
                s.AddNote("잠긴 동안 메모", null);
            }
            s.AddNote("풀린 뒤 메모", null);
            var baks = Directory.GetFiles(_dir, "notes.json.unreadable-*.bak");
            Assert.AreEqual(1, baks.Length, "못 읽은 원본은 덮기 전에 옮겨 둔다");
            StringAssert.Contains("지키고 싶은 메모", File.ReadAllText(baks[0]));
            Assert.AreEqual(2, new NotesStore(_dir).Notes.Count, "이 세션에 쓴 메모 둘");
        }

        [Test]
        public void LockedTodosFileAtLoad_ReReadBeforeFirstWrite_KeepsOldTodos()
        {
            var first = new NotesStore(_dir);
            first.AddTodo("빨래");
            var todos = Path.Combine(_dir, "todos.json");
            NotesStore s;
            using (new FileStream(todos, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                s = new NotesStore(_dir);
            Assert.IsTrue(s.CompleteTodo("빨래"), "다시 읽어 찾는다");
            Assert.IsTrue(new NotesStore(_dir).Todos[0].Done);
        }

        [Test]
        public void CorruptTrashFile_IsSetAside_AndDeleteStillLandsInNewTrash()
        {
            var trash = Path.Combine(_dir, "notes_trash.json");
            File.WriteAllText(trash, "{broken");
            var s = new NotesStore(_dir);
            var n = s.AddNote("지울 메모", null);
            Assert.IsTrue(s.DeleteNote(n.Id));
            Assert.AreEqual(1, Directory.GetFiles(_dir, "notes_trash.json.corrupt-*.bak").Length);
            StringAssert.Contains("지울 메모", File.ReadAllText(trash), "이번 삭제분은 새 휴지통에 남는다");
        }
    }
}
