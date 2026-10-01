// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/BrowserTools.cs
// 자비스 브라우저 도구 — get_browser_url(web 카테고리)·close_browser_tab(window 카테고리). JarvisToolSet.CreateAll이 등록.
// 확인창 없음·스레드풀 실행. 주소·탭은 UI Automation을 PowerShell(PsRunner) 경유로 읽는다 — 클라에 UIA COM vtable을
// 선언하지 않기 위한 우회. 브라우저 프로세스 판정(IsBrowserProcess·NamesBrowser)은 AppTools의 탭 가드도 함께 쓴다.
// EN: Browser tools: read the active browser's URL and list/close a single tab. Both drive UI Automation through a
//     PowerShell child process (PsRunner) rather than in-process COM. Also hosts the browser-process predicates that
//     close_app's tab guard relies on. Pure script builders and parsers are unit-tested.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 브라우저 도구(get_browser_url) — 활성(없으면 첫) 브라우저 창의 주소·제목. 스펙 2026-09-11 3차 §3.
    /// 주소는 UI Automation으로 읽는다. COM vtable을 클라에 통째로 선언하는 대신 PowerShell(UIAutomationClient)을
    /// 경유한다(테마·밝기와 같은 선례) — 1~2초 지연을 감수하고 위험을 줄였다.
    /// </summary>
    public static class BrowserTools
    {
        /// <summary>브라우저로 취급하는 프로세스 이름(확장자 없음, 대소문자 무시).</summary>
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "chrome", "msedge", "firefox", "brave", "whale", "opera", "vivaldi", "chromium" };

        /// <summary>질의가 브라우저 자체를 가리키는가 — 별칭·프로세스 이름·"Google Chrome"처럼 프로세스 이름을 품은 표기·발음 유사(리뷰 M4).</summary>
        public static bool NamesBrowser(string query, string browserProcess)
        {
            if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(browserProcess)) return false;
            var q = query.Trim();
            if (IsBrowserProcess(AppAliases.ProcessNameFor(q))) return true;
            foreach (var word in q.Split(' ')) if (word.Length > 0 && IsBrowserProcess(AppAliases.ProcessNameFor(word))) return true;
            if (browserProcess.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (q.IndexOf(browserProcess, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (var b in Browsers) if (q.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return AppNameMatch.IsAutoPick(AppNameMatch.Score(q, browserProcess));
        }

        /// <summary>브라우저 내부 페이지 스킴 — NormalizeUrl이 https://를 덧붙이지 않고 그대로 두는 접두어.</summary>
        static readonly string[] InternalSchemes = { "about:", "chrome://", "edge://", "brave://", "vivaldi://", "opera://", "whale://", "file://", "view-source:" };

        /// <summary>프로세스 이름(".exe" 있어도 됨)이 알려진 브라우저인가.</summary>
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
        /// UIAutomationClient로 창(hwnd)의 페이지 주소를 찍는 PowerShell. ① Document 요소의 ValuePattern —
        /// 크롬·엣지·파이어폭스 모두 문서 요소 값이 스킴까지 든 현재 URL이라 가장 정확하고, 주소창 편집 중에도 흔들리지 않는다.
        /// ② 없으면 첫 Edit(툴바의 주소창) 값. FindAll로 페이지 전체 트리를 끌어오지 않고 FindFirst로 멈춘다(리뷰 I6).
        /// 못 찾으면 종료 코드 3.
        /// </summary>
        public static string UiaScript(long hwnd)
        {
            return "Add-Type -AssemblyName UIAutomationClient; Add-Type -AssemblyName UIAutomationTypes; "
                 + "$ae = [System.Windows.Automation.AutomationElement]; $ts = [System.Windows.Automation.TreeScope]::Descendants; "
                 + "$el = $ae::FromHandle([IntPtr]" + hwnd.ToString(CultureInfo.InvariantCulture) + "); "
                 + "$vpid = [System.Windows.Automation.ValuePattern]::Pattern; "
                 + "$doc = $el.FindFirst($ts, (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, [System.Windows.Automation.ControlType]::Document))); "
                 + "if ($doc -ne $null) { try { $v = $doc.GetCurrentPattern($vpid).Current.Value; if ($v) { Write-Output $v; exit 0 } } catch {} }; "
                 + "$edit = $el.FindFirst($ts, (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit))); "
                 + "if ($edit -eq $null) { exit 3 }; "
                 + "Write-Output $edit.GetCurrentPattern($vpid).Current.Value";
        }

        /// <summary>
        /// 탭 닫기 PowerShell(4차 스펙 §2.1). 창의 첫 Tab(탭 스트립)을 FindFirst로 찾고 그 자식 TabItem만 훑는다(문서 트리 비용 없음).
        /// title이 비면 "tab: 이름" 줄만 출력(종료 0). 제목에 title이 든 첫 탭을 선택(SelectionItemPattern)한 뒤 자식 닫기 Button을
        /// Invoke → "closed: 이름". 탭 스트립 없음=3, 맞는 탭 없음=4(목록 출력), 닫기 버튼 없음=5(선택은 된 상태).
        /// </summary>
        public static string TabScript(long hwnd)
        {
            // 탭 제목(needle)은 스크립트에 끼우지 않고 자식 환경 변수 $env:OMA_TAB_TITLE로 읽는다(부록 S5) —
            // 제목에 어떤 따옴표·특수 문자가 있어도 스크립트가 중간에서 닫히지 않는다.
            return "Add-Type -AssemblyName UIAutomationClient; Add-Type -AssemblyName UIAutomationTypes; "
                 + "$ae = [System.Windows.Automation.AutomationElement]; $ct = [System.Windows.Automation.ControlType]; "
                 + "$el = $ae::FromHandle([IntPtr]" + hwnd.ToString(CultureInfo.InvariantCulture) + "); "
                 + "$strip = $el.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, $ct::Tab))); "
                 + "if ($strip -eq $null) { exit 3 }; "
                 + "$tabs = $strip.FindAll([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, $ct::TabItem))); "
                 + "$needle = [string]$env:OMA_TAB_TITLE; $pick = $null; "
                 + "foreach ($t in $tabs) { $n = [string]$t.Current.Name; if ($needle.Length -gt 0 -and $pick -eq $null -and $n.IndexOf($needle, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $pick = $t }; Write-Output ('tab: ' + $n) }; "
                 + "if ($needle.Length -eq 0) { exit 0 }; if ($pick -eq $null) { exit 4 }; "
                 + "$pick.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 150; "
                 + "$btn = $pick.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($ae::ControlTypeProperty, $ct::Button))); "
                 + "if ($btn -eq $null) { exit 5 }; "
                 + "$btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Write-Output ('closed: ' + $pick.Current.Name)";
        }

        /// <summary>탭 스크립트 출력 파싱 — "tab: …" 줄들과 "closed: …" 한 줄.</summary>
        public static void ParseTabOutput(string stdout, out List<string> tabs, out string closed)
        {
            tabs = new List<string>(); closed = null;
            foreach (var raw in (stdout ?? "").Split('\n'))
            {
                var line = raw.Trim('\r', ' ', '\t');
                if (line.StartsWith("tab: ", StringComparison.Ordinal)) tabs.Add(line.Substring(5));
                else if (line.StartsWith("closed: ", StringComparison.Ordinal)) closed = line.Substring(8);
            }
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

        /// <summary>get_browser_url·close_browser_tab을 만든다. 둘 다 PowerShell 자식 프로세스를 기다리므로 Task.Run으로 감싼다(취소 토큰은 PsRunner까지 전달).</summary>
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

            // 탭 하나만 닫기 — close_app/close_window가 브라우저 통째를 닫는 대신 안내하는 도구(4차 스펙 §2).
            yield return new LambdaTool("close_browser_tab", JarvisCategories.Window,
                (a, h, ct) => Task.Run(() => CloseTab(a.GetString("title"), ct), ct));
        }

        /// <summary>close_browser_tab 본체 — title이 비면 탭 목록만, 있으면 제목에 title이 든 첫 탭을 닫는다. TabScript의 종료 코드를 오류 코드로 바꾼다.</summary>
        static ToolOutcome CloseTab(string title, System.Threading.CancellationToken ct)
        {
            Win32.WindowInfo win;
            try { win = PickBrowserWindow(WindowQuery.Live(), Win32.GetForegroundWindow()); }
            catch (Exception e) { return ToolOutcome.Failure("window_query_failed", e.Message); }
            if (win == null) return ToolOutcome.Failure("not_found", "열려 있는 브라우저 창이 없어요");
            // 탭 제목은 환경 변수로 넘긴다(부록 S5) — 스크립트 문자열 조립을 쓰지 않는다.
            var env = new System.Collections.Generic.Dictionary<string, string> { ["OMA_TAB_TITLE"] = (title ?? "").Trim() };   // loc-ignore 환경 변수 이름
            var r = PsRunner.Run(TabScript(win.Handle.ToInt64()), 15, ct, env);
            if (r.Canceled) return ToolOutcome.Failure("cancelled");
            ParseTabOutput(r.Stdout, out var tabs, out var closed);
            var list = tabs.Count == 0 ? "(없음)" : string.Join("\n", tabs.ConvertAll(t => "- " + t));
            if (string.IsNullOrWhiteSpace(title))
                return r.ExitCode == 0 ? ToolOutcome.Success($"{win.Process} 탭 {tabs.Count}개:\n{list}")
                                       : ToolOutcome.Failure("not_found", "탭 목록을 읽지 못했어요" + (r.Stderr.Length > 0 ? " (" + Trim(r.Stderr, 120) + ")" : ""));
            switch (r.ExitCode)
            {
                case 0 when closed != null: return ToolOutcome.Success($"탭을 닫았어요: {closed} (실수면 Ctrl+Shift+T로 되살릴 수 있어요)");
                case 3: return ToolOutcome.Failure("not_found", $"{win.Process} 창에서 탭 목록을 찾지 못했어요");
                case 4: return ToolOutcome.Failure("tab_not_found", $"'{title}' 탭이 없어요 — 열린 탭:\n{list}");
                case 5: return ToolOutcome.Failure("tab_close_failed", $"'{title}' 탭을 골랐지만 닫기 버튼을 못 찾았어요 — Ctrl+W로 닫아 주세요");
                default: return ToolOutcome.Failure("tab_close_failed", "탭을 닫지 못했어요" + (r.Stderr.Length > 0 ? " (" + Trim(r.Stderr, 120) + ")" : ""));
            }
        }

        /// <summary>stderr를 결과 문구에 붙일 때 n자로 자른다(PowerShell 스택 덤프가 응답을 삼키지 않게).</summary>
        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");
    }
}
