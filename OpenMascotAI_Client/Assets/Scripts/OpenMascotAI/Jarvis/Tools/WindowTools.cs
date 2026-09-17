// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/WindowTools.cs
// 자비스 도구 — 창 조작(list_windows·get_active_window·focus_window·arrange_window·close_window·set_always_on_top·show_desktop·snap_layout).
// 전부 확인 없음·스레드풀 실행(Win32 창 API는 어느 스레드에서든 된다). 창 찾기·좌표는 WindowQuery, 실제 호출은 Native.Win32.
// close_window는 WM_CLOSE를 보낸 뒤 최대 3초 실제로 닫혔는지 확인하고, 브라우저 탭 이름으로 잡힌 창은 통째로 닫지 않는다.
// EN: Jarvis window tools — list/focus/arrange/close/pin/show-desktop/snap. No confirm, thread-pool; matching and
//     rectangle math live in WindowQuery, Win32 calls in Native.Win32. close_window posts WM_CLOSE and verifies the
//     window is really gone (a save dialog keeps it alive) and refuses to close a browser window matched by tab title.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>창 도구(list_windows·get_active_window·focus_window·arrange_window·close_window·set_always_on_top·show_desktop·snap_layout).</summary>
    public static class WindowTools
    {
        const byte VK_LWIN = 0x5B, VK_D = 0x44;   // show_desktop이 keybd_event로 누르는 Win+D 가상 키 코드

        /// <summary>창 도구 8종을 만든다 — 모두 확인 없음·스레드풀. 창 지정은 title 인자(제목 부분일치 → 별칭 → 프로세스명, WindowQuery.Match).</summary>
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

            yield return new LambdaTool("close_window", JarvisCategories.Window, (a, h, ct) =>
            {
                var title = a.GetString("title");
                var w = WindowQuery.Match(WindowQuery.Live(), title);
                if (w == null) return Task.FromResult(ToolOutcome.Failure("window_not_found", $"'{title}' 창을 못 찾았어요 — list_windows로 확인"));
                // 브라우저 창을 탭 제목("치지직")으로 잡았으면 통째로 닫지 않는다(4차 스펙 §2.2).
                if (IsBrowserTabQuery(w.Process, title))
                    return Task.FromResult(ToolOutcome.Failure("browser_tab", $"'{title}'은(는) 브라우저 탭이에요 — 탭만 닫으려면 close_browser_tab('{title}'), 창 전체는 close_window('{w.Process}')"));
                try
                {
                    if (!Win32.PostMessage(w.Handle, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero))
                        return Task.FromResult(ToolOutcome.Failure("window_op_failed", $"'{w.Title}' 창에 닫기 요청을 보내지 못했어요"));
                    // 닫혔는지 확인한 뒤에 말한다 — 저장 확인 창이 뜨면 창은 그대로다.
                    for (int waited = 0; waited < 3000 && StillShowing(w) && !ct.IsCancellationRequested; waited += 250) System.Threading.Thread.Sleep(250);
                    if (StillShowing(w))
                        return Task.FromResult(ToolOutcome.Failure("close_failed", $"'{w.Title}' 창에 닫기 요청을 보냈지만 아직 떠 있어요 — 저장 확인 창이 열려 있을 수 있어요"));
                    return Task.FromResult(ToolOutcome.Success("closed: " + w.Title));
                }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("window_op_failed", e.Message)); }
            });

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

        /// <summary>창이 아직 떠 있는가 — 핸들 값은 재사용되므로 같은 프로세스의 창인지까지 본다.</summary>
        static bool StillShowing(Win32.WindowInfo w)
        {
            if (!Win32.IsWindow(w.Handle) || !Win32.IsWindowVisible(w.Handle)) return false;
            Win32.GetWindowThreadProcessId(w.Handle, out int pid);
            return pid == w.Pid;
        }

        /// <summary>창 프로세스가 브라우저인데 질의가 브라우저 이름(별칭·프로세스 이름 포함)이 아니면 탭을 뜻한 것이다(순수 — 테스트 대상).</summary>
        public static bool IsBrowserTabQuery(string windowProcess, string title)
        {
            if (!BrowserTools.IsBrowserProcess(windowProcess) || string.IsNullOrWhiteSpace(title)) return false;
            return !BrowserTools.NamesBrowser(title.Trim(), windowProcess);
        }

        /// <summary>title로 창을 찾아 act를 실행하는 공용 껍데기 — 못 찾으면 window_not_found, 예외는 window_op_failed.</summary>
        static ToolOutcome With(string title, Func<Win32.WindowInfo, string> act)
        {
            var w = WindowQuery.Match(WindowQuery.Live(), title);
            if (w == null) return ToolOutcome.Failure("window_not_found", $"'{title}' 창을 못 찾았어요 — list_windows로 확인");
            try { return ToolOutcome.Success(act(w)); }
            catch (Exception e) { return ToolOutcome.Failure("window_op_failed", e.Message); }
        }
    }
}
