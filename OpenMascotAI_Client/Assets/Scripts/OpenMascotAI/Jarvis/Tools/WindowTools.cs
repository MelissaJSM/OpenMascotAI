using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>창 도구(list_windows·get_active_window·focus_window·arrange_window·close_window·set_always_on_top·show_desktop·snap_layout).</summary>
    public static class WindowTools
    {
        const byte VK_LWIN = 0x5B, VK_D = 0x44;

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("list_windows", JarvisCategories.Window,
                (a, h, ct) => Task.FromResult(ToolOutcome.Success(WindowQuery.Format(WindowQuery.Live()))));

            yield return new LambdaTool("get_active_window", JarvisCategories.Window, (a, h, ct) =>
            {
                var fg = Win32.GetForegroundWindow();
                var w = WindowQuery.Live().Find(x => x.Handle == fg);
                return Task.FromResult(ToolOutcome.Success(w == null ? "(none)" : $"{w.Title} [{w.Process}]"));
            });

            yield return new LambdaTool("focus_window", JarvisCategories.Window,
                (a, h, ct) => Task.FromResult(With(a.GetString("title"), w => { Win32.Focus(w.Handle); return "focused: " + w.Title; })));

            yield return new LambdaTool("arrange_window", JarvisCategories.Window, (a, h, ct) => Task.FromResult(With(a.GetString("title"), w =>
            {
                var action = a.GetString("action", "restore");
                switch (action)
                {
                    case "minimize": Win32.ShowWindow(w.Handle, Win32.SW_MINIMIZE); break;
                    case "maximize": Win32.ShowWindow(w.Handle, Win32.SW_MAXIMIZE); break;
                    case "restore": case "fullscreen_off": Win32.ShowWindow(w.Handle, Win32.SW_RESTORE); break;
                    default: Win32.Place(w.Handle, WindowQuery.ArrangeRect(WindowQuery.WorkAreaOf(w.Handle, a.GetInt("monitor", 0)), action)); break;
                }
                return $"{action}: {w.Title}";
            })));

            yield return new LambdaTool("close_window", JarvisCategories.Window,
                (a, h, ct) => Task.FromResult(With(a.GetString("title"), w => { Win32.PostMessage(w.Handle, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); return "closed: " + w.Title; })));

            yield return new LambdaTool("set_always_on_top", JarvisCategories.Window, (a, h, ct) => Task.FromResult(With(a.GetString("title"), w =>
            {
                bool on = a.GetBool("on", true);
                Win32.SetWindowPos(w.Handle, on ? Win32.HWND_TOPMOST : Win32.HWND_NOTOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE);
                return (on ? "pinned: " : "unpinned: ") + w.Title;
            })));

            yield return new LambdaTool("show_desktop", JarvisCategories.Window, (a, h, ct) =>
            {
                // Win+D — 바탕화면 보기/복원 토글
                Win32.keybd_event(VK_LWIN, 0, 0, IntPtr.Zero);
                Win32.keybd_event(VK_D, 0, 0, IntPtr.Zero);
                Win32.keybd_event(VK_D, 0, Win32.KEYEVENTF_KEYUP, IntPtr.Zero);
                Win32.keybd_event(VK_LWIN, 0, Win32.KEYEVENTF_KEYUP, IntPtr.Zero);
                return Task.FromResult(ToolOutcome.Success("desktop shown"));
            });

            yield return new LambdaTool("snap_layout", JarvisCategories.Window, (a, h, ct) =>
            {
                var titles = a.GetStringList("titles");
                if (titles.Count == 0) return Task.FromResult(ToolOutcome.Failure("missing titles"));
                var live = WindowQuery.Live();
                var first = WindowQuery.Match(live, titles[0]);
                if (first == null) return Task.FromResult(ToolOutcome.Failure("window_not_found", titles[0]));
                var rects = WindowQuery.SnapRects(WindowQuery.WorkAreaOf(first.Handle, 0), a.GetString("layout", "two_side_by_side"), titles.Count);
                int placed = 0;
                for (int i = 0; i < rects.Count; i++)
                {
                    var w = WindowQuery.Match(live, titles[i]);
                    if (w != null) { Win32.Place(w.Handle, rects[i]); placed++; }
                }
                return Task.FromResult(ToolOutcome.Success($"placed {placed}/{titles.Count}"));
            });
        }

        static ToolOutcome With(string title, Func<Win32.WindowInfo, string> act)
        {
            var w = WindowQuery.Match(WindowQuery.Live(), title);
            if (w == null) return ToolOutcome.Failure("window_not_found", $"'{title}' 창을 못 찾았어요 — list_windows로 확인");
            try { return ToolOutcome.Success(act(w)); }
            catch (Exception e) { return ToolOutcome.Failure("window_op_failed", e.Message); }
        }
    }
}
