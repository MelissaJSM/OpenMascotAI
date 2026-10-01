using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 자비스 탭 목록(보고서 F15) — 저장소 변경 알림(Changed), 화면의 삭제 버튼이 쓰는 정확 일치 삭제(이름·번호 일부 일치로 엉뚱한 항목을 지우지 않게),
    /// 목록 행 문구(JarvisListModel)와 빈 상태 문구.
    /// </summary>
    public class JarvisListTests
    {
        string _dir;
        static readonly DateTime Now = new DateTime(2026, 10, 2, 10, 0, 0);

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "jarvis-lists-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        TimerStore Timers() => new TimerStore(Path.Combine(_dir, "timers.json"));
        NotesStore Notes() => new NotesStore(Path.Combine(_dir, "Notes"));
        RoutineStore Routines() => new RoutineStore(Path.Combine(_dir, "routines.json"));

        // ── 변경 알림 ──────────────────────────────────────────────────────────

        [Test]
        public void TimerStore_RaisesChanged_OnEveryWrite()
        {
            var s = Timers();
            int n = 0;
            s.Changed += () => n++;
            var t = s.AddTimer(60, "라면", Now);
            Assert.AreEqual(1, n, "추가");
            s.PopDue(Now);
            Assert.AreEqual(1, n, "만료된 것이 없으면 쓰지 않는다");
            s.AddAlarm("09:00", "회의", "daily", Now);
            Assert.AreEqual(2, n);
            s.PopDue(Now.AddMinutes(1));
            Assert.AreEqual(3, n, "만료(일회성 삭제)");
            Assert.IsTrue(s.Cancel("회의"));
            Assert.AreEqual(4, n, "자비스 취소 경로도 알린다");
            Assert.IsFalse(s.Cancel("없음"));
            Assert.AreEqual(4, n, "못 찾으면 알리지 않는다");
            Assert.IsFalse(s.RemoveById(t.Id), "이미 울린 타이머");
        }

        [Test]
        public void TimerStore_RemoveById_IsExact_NoLabelFallback()
        {
            var s = Timers();
            var a = s.AddTimer(60, "1", Now);       // 라벨이 다른 항목의 번호와 같다
            var b = s.AddTimer(120, "계란", Now);
            Assert.AreEqual("1", a.Id);
            Assert.IsFalse(s.RemoveById("3"), "없는 번호는 라벨 '3'을 찾지 않는다");
            Assert.IsFalse(s.RemoveById("계란"), "라벨로는 지우지 않는다");
            Assert.IsTrue(s.RemoveById(b.Id));
            Assert.AreEqual(1, s.Entries.Count);
            Assert.AreEqual(1, Timers().Entries.Count, "같은 저장 경로(timers.json)에 쓴다");
            Assert.IsFalse(s.RemoveById(null));
            Assert.IsFalse(s.RemoveById(""));
        }

        [Test]
        public void NotesStore_DeleteById_TrashesNotes_AndRemovesTodos()
        {
            var s = Notes();
            int n = 0;
            s.Changed += () => n++;
            var note = s.AddNote("본문", "회의록");
            var other = s.AddNote("x", note.Id);     // 제목이 다른 메모의 번호와 같다
            var todo = s.AddTodo("우유 사기");
            s.AddTodo("빨래");
            Assert.AreEqual(4, n);
            Assert.IsTrue(s.CompleteTodo(todo.Id));
            Assert.AreEqual(5, n, "자비스 완료 표시도 알린다");

            Assert.IsFalse(s.DeleteNoteById("99"), "없는 번호는 제목으로 찾지 않는다");
            Assert.IsTrue(s.DeleteNoteById(note.Id));
            Assert.AreEqual(1, s.Notes.Count);
            Assert.AreEqual(other.Id, s.Notes[0].Id, "번호가 같은 제목의 다른 메모는 남는다");
            Assert.AreEqual(6, n);
            StringAssert.Contains("회의록", File.ReadAllText(Path.Combine(_dir, "Notes", "notes_trash.json")), "지운 메모는 휴지통 파일로(되찾을 수 있게)");

            Assert.IsTrue(s.DeleteTodoById(todo.Id));
            Assert.IsFalse(s.DeleteTodoById(todo.Id));
            Assert.AreEqual(1, s.Todos.Count);
            Assert.AreEqual(1, Notes().Todos.Count, "같은 저장 경로(todos.json)에 쓴다");
            Assert.AreEqual(7, n);
        }

        [Test]
        public void RoutineStore_RemoveByName_IsExact()
        {
            var s = Routines();
            int n = 0;
            s.Changed += () => n++;
            s.Save("출근 모드", new[] { new RoutineStep { Tool = "show_desktop" } }, Now);
            s.Save("출근", new[] { new RoutineStep { Tool = "show_desktop" } }, Now);
            Assert.AreEqual(2, n);
            Assert.IsFalse(s.RemoveByName("출근 모"), "부분 일치로는 지우지 않는다");
            Assert.IsTrue(s.RemoveByName("출근"));
            Assert.AreEqual(1, s.Count);
            Assert.AreEqual("출근 모드", s.All[0].Name);
            Assert.IsTrue(s.RemoveByName("출근 모드".ToUpperInvariant()), "대소문자는 무시");
            Assert.AreEqual(0, Routines().Count);
            Assert.AreEqual(4, n);
        }

        // ── 목록 행 ───────────────────────────────────────────────────────────

        [Test]
        public void TimerRows_DescribeKindLabelTimeAndRepeat()
        {
            var s = Timers();
            s.AddTimer(600, "라면", Now);
            s.AddAlarm("09:30", "회의", "weekdays", Now);
            s.AddReminder("2026-10-05 08:00", "약", Now);
            s.AddTimer(30, null, Now);   // 라벨이 없으면 기본 이름("타이머")이 들어간다
            var rows = JarvisListModel.TimerRows(s.Entries);
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual(JarvisListKind.Timer, rows[0].Kind);
            Assert.AreEqual("타이머 · 10-02 10:00", rows[0].Text, "기본 이름 라벨은 종류만(영어 화면에서 한국어 라벨이 남지 않게)");
            Assert.AreEqual("타이머 '라면' · 10-02 10:10", rows[1].Text);
            Assert.AreEqual("리마인더 '약' · 10-05 08:00", rows[2].Text, "울릴 시각 순(저장소 순서 그대로)");
            Assert.AreEqual("알람 '회의' · 10-05 09:30 · 평일", rows[3].Text, "토요일(10-03)은 평일이 아니라 월요일로 민다");
            foreach (var r in rows) Assert.IsFalse(string.IsNullOrEmpty(r.Id));
        }

        /// <summary>예약 루틴(F20) — 루틴이 붙은 알람·리마인더 줄 끝에 루틴 이름을 붙인다(무엇이 돌지 목록에서 보인다).</summary>
        [Test]
        public void TimerRows_ShowTheScheduledRoutine()
        {
            var s = Timers();
            s.AddAlarm("09:30", "출근", "daily", Now, "출근 모드");
            s.AddReminder("2026-10-05 08:00", "약", null, Now);
            var rows = JarvisListModel.TimerRows(s.Entries);
            Assert.AreEqual("알람 '출근' · 10-03 09:30 · 매일 · 루틴 '출근 모드'", rows[0].Text, "오늘 09:30은 지났으니 내일");
            StringAssert.DoesNotContain("루틴", rows[1].Text, "루틴이 없으면 예전 줄 그대로");
        }

        /// <summary>S9에서 뺀 도구(clipboard_history·ocr_active_window·set_night_light)가 든 저장 루틴은 '지원 중단'을 표시한다(서버가 그 루틴의 예약을 거부한다).</summary>
        [Test]
        public void RoutineRows_MarkRetiredTools()
        {
            var r = Routines();
            r.Save("옛 루틴", new[] { new RoutineStep { Tool = "launch_app" }, new RoutineStep { Tool = "set_night_light" } }, Now);
            r.Save("새 루틴", new[] { new RoutineStep { Tool = "launch_app" } }, Now);
            var rows = JarvisListModel.RoutineRows(r.All);
            Assert.AreEqual("옛 루틴 · 2단계 · 지원 중단된 도구 포함", rows[0].Text);
            Assert.AreEqual("새 루틴 · 1단계", rows[1].Text);
        }

        [Test]
        public void TimerRows_Pomodoro_ShowsPhaseAndCycle()
        {
            var s = Timers();
            s.AddPomodoro(25, 5, 4, Now);
            var row = JarvisListModel.TimerRows(s.Entries)[0];
            Assert.AreEqual("포모도로 1/4 · 집중 중 · 10:25까지", row.Text);
        }

        [Test]
        public void NoteTodoRoutineRows()
        {
            var n = Notes();
            n.AddNote("본문", "회의록");
            var t = n.AddTodo("우유 사기");
            n.AddTodo("빨래");
            n.CompleteTodo(t.Id);
            var noteRows = JarvisListModel.NoteRows(n.Notes);
            Assert.AreEqual(1, noteRows.Count);
            StringAssert.StartsWith("회의록 · ", noteRows[0].Text);
            var todoRows = JarvisListModel.TodoRows(n.Todos);
            Assert.AreEqual("빨래", todoRows[0].Text, "최근 것이 앞");
            Assert.AreEqual("우유 사기 · 완료", todoRows[1].Text);

            var r = Routines();
            r.Save("출근 모드", new[] { new RoutineStep { Tool = "a" }, new RoutineStep { Tool = "b" } }, Now);
            var routineRows = JarvisListModel.RoutineRows(r.All);
            Assert.AreEqual("출근 모드 · 2단계", routineRows[0].Text);
            Assert.AreEqual("출근 모드", routineRows[0].Id, "루틴은 이름이 열쇠");
        }

        [Test]
        public void Rows_NullOrEmpty_AreEmpty_AndEveryKindHasTitleAndEmptyText()
        {
            Assert.AreEqual(0, JarvisListModel.TimerRows(null).Count);
            Assert.AreEqual(0, JarvisListModel.TodoRows(new List<Todo>()).Count);
            foreach (JarvisListKind k in Enum.GetValues(typeof(JarvisListKind)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(JarvisListModel.Title(k)), k.ToString());
                Assert.IsFalse(string.IsNullOrEmpty(JarvisListModel.EmptyText(k)), k.ToString());
            }
            Assert.AreEqual("예약된 타이머·알람이 없어요", JarvisListModel.EmptyText(JarvisListKind.Timer));
        }

        [Test]
        public void Delete_GoesToTheSameStore()
        {
            var t = Timers(); var n = Notes(); var r = Routines();
            var timer = t.AddTimer(60, "라면", Now);
            var note = n.AddNote("본문", "메모1");
            var todo = n.AddTodo("할 일");
            r.Save("루틴", new[] { new RoutineStep { Tool = "a" } }, Now);
            Assert.IsTrue(JarvisListModel.Delete(JarvisListKind.Timer, timer.Id, t, n, r));
            Assert.IsTrue(JarvisListModel.Delete(JarvisListKind.Note, note.Id, t, n, r));
            Assert.IsTrue(JarvisListModel.Delete(JarvisListKind.Todo, todo.Id, t, n, r));
            Assert.IsTrue(JarvisListModel.Delete(JarvisListKind.Routine, "루틴", t, n, r));
            Assert.AreEqual(0, t.Entries.Count + n.Notes.Count + n.Todos.Count + r.Count);
            Assert.IsFalse(JarvisListModel.Delete(JarvisListKind.Timer, timer.Id, t, n, r), "이미 없는 항목(자비스가 먼저 지움)은 false — 화면만 다시 그린다");
            Assert.IsFalse(JarvisListModel.Delete(JarvisListKind.Timer, "1", null, n, r), "저장소가 없으면 false");
        }
    }
}
