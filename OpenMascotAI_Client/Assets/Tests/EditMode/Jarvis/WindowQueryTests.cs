using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tests
{
    public class WindowQueryTests
    {
        static List<Win32.WindowInfo> Sample() => new List<Win32.WindowInfo>
        {
            new Win32.WindowInfo { Title = "제목 없음 - Windows 메모장", Process = "notepad", Pid = 1 },
            new Win32.WindowInfo { Title = "OpenMascotAI - Google Chrome", Process = "chrome", Pid = 2 },
            new Win32.WindowInfo { Title = "문서1 - Word", Process = "WINWORD", Pid = 3 },
        };

        [Test]
        public void Match_TitleSubstring_CaseInsensitive_ThenProcess()
        {
            Assert.AreEqual(1, WindowQuery.Match(Sample(), "메모장").Pid);
            Assert.AreEqual(2, WindowQuery.Match(Sample(), "chrome").Pid);
            Assert.AreEqual(2, WindowQuery.Match(Sample(), "크롬").Pid, "별칭표 경유(크롬→chrome)");
            Assert.AreEqual(3, WindowQuery.Match(Sample(), "word").Pid);
            Assert.IsNull(WindowQuery.Match(Sample(), "없음없음"));
        }

        [Test]
        public void Format_List()
        {
            var s = WindowQuery.Format(Sample());
            StringAssert.Contains("1. 제목 없음 - Windows 메모장 [notepad]", s);
            StringAssert.Contains("3. 문서1 - Word [WINWORD]", s);
        }

        [Test]
        public void SnapRects_TwoSideBySide_AndThreeColumns()
        {
            var work = new Win32.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
            var two = WindowQuery.SnapRects(work, "two_side_by_side", 2);
            Assert.AreEqual(2, two.Count); Assert.AreEqual(960, two[0].W); Assert.AreEqual(960, two[1].Left);
            var three = WindowQuery.SnapRects(work, "three_columns", 3);
            Assert.AreEqual(3, three.Count); Assert.AreEqual(640, three[2].W); Assert.AreEqual(1280, three[2].Left);
        }

        [Test]
        public void ArrangeRect_LeftRightCenter()
        {
            var work = new Win32.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
            Assert.AreEqual(960, WindowQuery.ArrangeRect(work, "left").W);
            Assert.AreEqual(960, WindowQuery.ArrangeRect(work, "right").Left);
            var c = WindowQuery.ArrangeRect(work, "center");
            Assert.AreEqual(1152, c.W); Assert.AreEqual(384, c.Left);
        }

        [Test]
        public void Live_ExcludesOwnProcess()
        {
            // 마스코트 자신의 창이 목록에 있으면 "그 창 닫아"가 자기 자신에게 떨어진다.
            int self = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var w in WindowQuery.Live())
                Assert.AreNotEqual(self, w.Pid, "자기 프로세스 창이 목록에 남아 있다: " + w.Title);
        }

        [Test]
        public void Create_RegistersEightWindowTools()
        {
            var names = new List<string>();
            foreach (var t in WindowTools.Create()) { names.Add(t.Name); Assert.AreEqual("window", t.Category); }
            CollectionAssert.AreEquivalent(new[] { "list_windows", "get_active_window", "focus_window", "arrange_window", "close_window", "set_always_on_top", "show_desktop", "snap_layout" }, names);
        }
    }
}
