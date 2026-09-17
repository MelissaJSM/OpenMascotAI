// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/WindowQuery.cs
// 창 목록·검색·배치 좌표 계산 — WindowTools(창 도구)와 JarvisHost.Tools(캡처 대상 창 찾기)가 쓴다. 도구가 아니라 헬퍼(확인창·스레드 조건 없음).
// 프로세스 이름은 BCL Process 대신 Win32Process(Toolhelp 스냅샷)로 얻는다 — IL2CPP에서 32비트 앱 이름 누락 방지.
// EN: Window enumeration, title/process matching and tiling-rectangle math for the window tools and JarvisHost capture.
//     Excludes the mascot's own windows and reads process names from a Toolhelp snapshot instead of BCL Process (IL2CPP).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>창 목록 조회·검색·배치 계산 — 순수 로직(창 API 호출은 Win32 쪽). WindowTools가 이 위에서 실제 동작을 수행한다.</summary>
    public static class WindowQuery
    {
        /// <summary>
        /// 현재 살아있는 창 목록(프로세스 이름 포함). **자기 프로세스(마스코트) 창은 뺀다** —
        /// 목록·검색에 남아 있으면 "창 닫아"·"최소화해" 같은 지시가 마스코트 자신에게 떨어진다
        /// (자기 제어는 self 카테고리 전용).
        /// </summary>
        public static List<Win32.WindowInfo> Live()
        {
            int self = 0;
            try { self = Win32Process.GetCurrentProcessId(); } catch { }
            // 프로세스 이름은 Toolhelp 스냅샷에서 — BCL Process.GetProcessById는 IL2CPP 빌드에서 32비트 앱 이름을 놓칠 수 있다.
            var names = Win32Process.ProcessNameMap();
            var list = Win32.ListWindows(pid => names.TryGetValue(pid, out var n) ? n : "");
            if (self != 0) list.RemoveAll(w => w.Pid == self);
            return list;
        }

        /// <summary>제목 부분일치(대소문자 무시) → 별칭표 경유 프로세스명 일치 → 프로세스명 부분일치 순으로 찾는다.</summary>
        public static Win32.WindowInfo Match(List<Win32.WindowInfo> list, string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            var key = title.Trim();
            foreach (var w in list) if (w.Title.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return w;
            var pn = AppAliases.ProcessNameFor(key);
            foreach (var w in list) if (string.Equals(w.Process, pn, StringComparison.OrdinalIgnoreCase)) return w;
            foreach (var w in list) if (w.Process.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return w;
            return null;
        }

        /// <summary>list_windows 출력 — "N. 제목 [프로세스] monM (min)" 한 줄씩. 비어 있으면 "(no windows)".</summary>
        public static string Format(List<Win32.WindowInfo> list)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i];
                sb.AppendLine($"{i + 1}. {w.Title} [{w.Process}]{(w.Monitor > 1 ? " mon" + w.Monitor : "")}{(w.Minimized ? " (min)" : "")}");
            }
            return sb.Length == 0 ? "(no windows)" : sb.ToString().TrimEnd();
        }

        /// <summary>left/right/center — 그 외(minimize/maximize/restore/fullscreen_off 등)는 ShowWindow로 처리하므로 원본 영역을 그대로 돌려준다.</summary>
        public static Win32.RECT ArrangeRect(Win32.RECT work, string action)
        {
            int w = work.W, h = work.H;
            switch (action)
            {
                case "left": return new Win32.RECT { Left = work.Left, Top = work.Top, Right = work.Left + w / 2, Bottom = work.Bottom };
                case "right": return new Win32.RECT { Left = work.Left + w / 2, Top = work.Top, Right = work.Right, Bottom = work.Bottom };
                case "center":
                {
                    int cw = (int)(w * 0.6), ch = (int)(h * 0.7);
                    int l = work.Left + (w - cw) / 2, t = work.Top + (h - ch) / 2;
                    return new Win32.RECT { Left = l, Top = t, Right = l + cw, Bottom = t + ch };
                }
                default: return work;
            }
        }

        /// <summary>작업 영역을 layout(2분할/3분할)에 맞춰 나눈다. count가 열 수보다 적으면 그만큼만.</summary>
        public static List<Win32.RECT> SnapRects(Win32.RECT work, string layout, int count)
        {
            int cols = layout == "three_columns" ? 3 : 2;
            var list = new List<Win32.RECT>();
            int cw = work.W / cols;
            for (int i = 0; i < Math.Min(count, cols); i++)
                list.Add(new Win32.RECT { Left = work.Left + cw * i, Top = work.Top, Right = work.Left + cw * (i + 1), Bottom = work.Bottom });
            return list;
        }

        /// <summary>monitorIndex(1-based, ListWindows의 Monitor와 같은 기준)가 유효하면 그 모니터, 아니면 창이 있는 모니터의 작업 영역.</summary>
        public static Win32.RECT WorkAreaOf(IntPtr hwnd, int monitorIndex)
        {
            var mons = Win32.ListMonitors();
            if (monitorIndex >= 1 && monitorIndex <= mons.Count) return mons[monitorIndex - 1].Work;
            var hm = Win32.MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
            foreach (var m in mons) if (m.Handle == hm) return m.Work;
            return mons.Count > 0 ? mons[0].Work : new Win32.RECT { Right = 1920, Bottom = 1040 };
        }
    }
}
