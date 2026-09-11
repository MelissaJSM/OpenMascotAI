using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 브라우저 도구(get_browser_url) — 활성(없으면 첫) 브라우저 창의 주소·제목. 스펙 2026-09-11 3차 §3.
    /// 주소는 UI Automation으로 읽는다. COM vtable을 클라에 통째로 선언하는 대신 PowerShell(UIAutomationClient)을
    /// 경유한다(테마·밝기와 같은 선례) — 1~2초 지연을 감수하고 위험을 줄였다.
    /// </summary>
    public static class BrowserTools
    {
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "chrome", "msedge", "firefox", "brave", "whale", "opera", "vivaldi", "chromium" };

        static readonly string[] InternalSchemes = { "about:", "chrome://", "edge://", "brave://", "vivaldi://", "opera://", "whale://", "file://", "view-source:" };

        public static bool IsBrowserProcess(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            var n = processName.Trim();
            if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return Browsers.Contains(n);
        }

        /// <summary>
        /// 주소창 값 정규화 — 크롬은 "example.com/path"처럼 스킴을 감춘다. 빈 값·공백 포함(검색어 입력 중)은 null,
        /// 내부 페이지(about:·chrome:// 등)는 그대로, 스킴이 없으면 https://를 붙인다.
        /// </summary>
        public static string NormalizeUrl(string raw)
        {
            var s = (raw ?? "").Trim();
            if (s.Length == 0) return null;
            if (s.IndexOf(' ') >= 0 || s.IndexOf('\t') >= 0) return null;
            foreach (var p in InternalSchemes) if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return s;
            if (s.IndexOf("://", StringComparison.Ordinal) < 0) return "https://" + s;
            return s;
        }

        /// <summary>
        /// UIAutomationClient로 창(hwnd)의 주소창 Edit 값을 찍는 PowerShell. 이름에 주소/address/url/search가 든 Edit을
        /// 우선하고, 없으면 첫 Edit(크롬·엣지·파이어폭스 모두 툴바의 주소창이 첫 Edit이다). 못 찾으면 종료 코드 3.
        /// </summary>
        public static string UiaScript(long hwnd)
        {
            return "Add-Type -AssemblyName UIAutomationClient; Add-Type -AssemblyName UIAutomationTypes; "
                 + "$ae = [System.Windows.Automation.AutomationElement]; "
                 + "$el = $ae::FromHandle([IntPtr]" + hwnd.ToString(CultureInfo.InvariantCulture) + "); "
                 + "$cond = New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit); "
                 + "$edits = $el.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond); "
                 + "if ($edits.Count -eq 0) { exit 3 }; "
                 + "$pick = $null; foreach ($e in $edits) { $n = $e.Current.Name; if ($n -match '주소|address|url|search') { $pick = $e; break } }; "
                 + "if ($pick -eq $null) { $pick = $edits.Item(0) }; "
                 + "$vp = $pick.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern); "
                 + "Write-Output $vp.Current.Value";
        }

        /// <summary>PowerShell 출력의 첫 비어 있지 않은 줄(없으면 null).</summary>
        public static string ParseOutput(string stdout)
        {
            foreach (var line in (stdout ?? "").Split('\n'))
            {
                var t = line.Trim('\r', ' ', '\t');
                if (t.Length > 0) return t;
            }
            return null;
        }

        /// <summary>포그라운드가 브라우저면 그것, 아니면 z-order상 첫 브라우저 창. 없으면 null.</summary>
        public static Win32.WindowInfo PickBrowserWindow(List<Win32.WindowInfo> live, IntPtr foreground)
        {
            if (live == null) return null;
            var fg = live.Find(w => w.Handle == foreground);
            if (fg != null && IsBrowserProcess(fg.Process)) return fg;
            return live.Find(w => IsBrowserProcess(w.Process) && !w.Minimized) ?? live.Find(w => IsBrowserProcess(w.Process));
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("get_browser_url", JarvisCategories.Web, (a, h, ct) => Task.Run(() =>
            {
                Win32.WindowInfo win;
                try { win = PickBrowserWindow(WindowQuery.Live(), Win32.GetForegroundWindow()); }
                catch (Exception e) { return ToolOutcome.Failure("window_query_failed", e.Message); }
                if (win == null) return ToolOutcome.Failure("not_found", "열려 있는 브라우저 창이 없어요");
                var r = PsRunner.Run(UiaScript(win.Handle.ToInt64()), 15, ct);
                if (r.Canceled) return ToolOutcome.Failure("cancelled");
                var url = r.ExitCode == 0 ? NormalizeUrl(ParseOutput(r.Stdout)) : null;
                if (url == null)
                    return ToolOutcome.Failure("not_found", "브라우저 주소를 읽지 못했어요 — 주소창이 편집 중이거나 창이 가려져 있을 수 있어요"
                                                            + (r.Stderr.Length > 0 ? " (" + Trim(r.Stderr, 120) + ")" : ""));
                return ToolOutcome.Success($"url: {url}\ntitle: {win.Title}\nbrowser: {win.Process}");
            }, ct));
        }

        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");
    }
}
