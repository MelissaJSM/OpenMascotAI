using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>앱·프로세스 도구(launch_app·close_app·restart_app·list_processes·kill_process·is_running).</summary>
    public static class AppTools
    {
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("launch_app", JarvisCategories.App,
                                        (a, h, ct) => Task.FromResult(Launch(a.GetString("name_or_path"), a.GetString("args"), paths, h?.Settings)),
                                        risk: a =>
                                        {
                                            // 셸 호스트에 인자를 붙이거나 스크립트를 실행하는 건 run_powershell과 같은 위험 —
                                            // 실행 경로와 같은 ResolveTarget으로 판정해 우회를 막는다(인자 없는 cmd는 콘솔만 열리므로 안전).
                                            var t = AppAliases.ResolveTarget(a.GetString("name_or_path"), paths);
                                            if (t == null) return null;
                                            if (AppAliases.IsScriptFile(t)) return JarvisRiskGroups.Powershell;
                                            if (AppAliases.IsShellHost(t) && !string.IsNullOrWhiteSpace(a.GetString("args"))) return JarvisRiskGroups.Powershell;
                                            return null;
                                        });
            yield return new LambdaTool("close_app", JarvisCategories.App, (a, h, ct) => Task.FromResult(Close(a.GetString("name"), a.GetBool("force"))),
                                        risk: a => a.GetBool("force") ? JarvisRiskGroups.ForceKill : null);
            yield return new LambdaTool("restart_app", JarvisCategories.App, async (a, h, ct) =>
            {
                var name = a.GetString("name"); var path = FindProcessPath(name);
                Close(name, false); await Task.Delay(1500, ct).ConfigureAwait(false);
                return Launch(path ?? name, null, paths, h?.Settings);
            });
            yield return new LambdaTool("list_processes", JarvisCategories.App, async (a, h, ct) => await ListProcesses(a.GetString("sort", "cpu"), a.GetInt("top", 10), ct).ConfigureAwait(false));
            yield return new LambdaTool("kill_process", JarvisCategories.App, (a, h, ct) => Task.FromResult(Kill(a.GetString("name_or_pid"))), risk: _ => JarvisRiskGroups.ForceKill);
            yield return new LambdaTool("is_running", JarvisCategories.App, (a, h, ct) => Task.FromResult(ToolOutcome.Success(
                FindProcesses(a.GetString("name")).Any() ? $"running: {a.GetString("name")}" : $"not running: {a.GetString("name")}")));
        }

        public static ToolOutcome Launch(string nameOrPath, string args, JarvisPaths paths, JarvisSettings settings = null)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return ToolOutcome.Failure("missing name_or_path");
            string target = AppAliases.ResolveTarget(nameOrPath, paths);
            if (!AppAliases.IsAllowedTarget(target)) return ToolOutcome.Failure("not_allowed", "실행 파일(.exe/.lnk/.bat/.cmd)·URI만 실행할 수 있어요");
            // 셸 카테고리가 꺼져 있으면 launch_app으로 셸/스크립트를 우회 실행할 수 없다.
            bool shellish = AppAliases.IsScriptFile(target) || (AppAliases.IsShellHost(target) && !string.IsNullOrWhiteSpace(args));
            if (shellish && settings != null && !settings.allowShell)
                return ToolOutcome.Failure("shell_disabled", "셸 실행은 설정에서 '셸' 카테고리를 켜고 run_powershell로 하세요");
            try
            {
                var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
                Process.Start(psi);
                return ToolOutcome.Success($"launched: {target}");
            }
            catch (Exception e) { return ToolOutcome.Failure("launch_failed", e.Message); }
        }

        static readonly string[] StartMenuRoots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        };

        public static string FindStartMenuShortcut(string name)
        {
            var key = name.Trim().ToLowerInvariant();
            foreach (var root in StartMenuRoots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                IEnumerable<string> files;
                try { files = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories); } catch { continue; }
                string best = null; int bestScore = int.MaxValue;
                foreach (var f in files)
                {
                    var fn = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                    int score = fn == key ? 0 : fn.StartsWith(key) ? 1 : fn.Contains(key) ? 2 : -1;
                    if (score >= 0 && score < bestScore) { best = f; bestScore = score; if (score == 0) break; }
                }
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>자기 자신(마스코트 프로세스)의 pid. 조회 실패 시 0(어떤 pid와도 같지 않다).</summary>
        static int SelfPid { get { try { return Process.GetCurrentProcess().Id; } catch { return 0; } } }

        /// <summary>close_app·kill_process가 마스코트 자신을 끄지 못하도록 자기 프로세스는 결과에서 제외한다.</summary>
        public static IEnumerable<Process> FindProcesses(string name)
        {
            var pn = AppAliases.ProcessNameFor(name);
            if (string.IsNullOrEmpty(pn)) return Enumerable.Empty<Process>();
            Process[] all; try { all = Process.GetProcesses(); } catch { return Enumerable.Empty<Process>(); }
            int self = SelfPid;
            var exact = all.Where(p => p.Id != self && string.Equals(p.ProcessName, pn, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count > 0) return exact;
            // 창 제목으로도 찾는다("카카오톡" 창 등)
            var byTitle = new HashSet<int>(Win32.ListWindows(pid => "").Where(w => w.Title.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).Select(w => w.Pid));
            return all.Where(p => p.Id != self && byTitle.Contains(p.Id)).ToList();
        }

        static string FindProcessPath(string name)
        {
            foreach (var p in FindProcesses(name)) { try { return p.MainModule?.FileName; } catch { } }
            return null;
        }

        public static ToolOutcome Close(string name, bool force)
        {
            var procs = FindProcesses(name).ToList();
            if (procs.Count == 0) return ToolOutcome.Failure("not_running", $"'{name}' 실행 중이 아님");
            int n = 0;
            foreach (var p in procs)
            {
                try
                {
                    if (force) { p.Kill(); n++; continue; }
                    if (p.MainWindowHandle != IntPtr.Zero) { Win32.PostMessage(p.MainWindowHandle, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); n++; }
                    else if (p.CloseMainWindow()) n++;
                }
                catch { }
            }
            return n > 0 ? ToolOutcome.Success($"{(force ? "killed" : "closed")}: {name} ({n})") : ToolOutcome.Failure("no_window", "닫을 창이 없어요(백그라운드 프로세스) — force=true로 종료 가능");
        }

        public static ToolOutcome Kill(string nameOrPid)
        {
            try
            {
                if (int.TryParse(nameOrPid, out int pid))
                {
                    if (pid == SelfPid) return ToolOutcome.Failure("refused", "자기 자신은 종료할 수 없어요");
                    Process.GetProcessById(pid).Kill(); return ToolOutcome.Success($"killed pid {pid}");
                }
                return Close(nameOrPid, true);
            }
            catch (Exception e) { return ToolOutcome.Failure("kill_failed", e.Message); }
        }

        static async Task<ToolOutcome> ListProcesses(string sort, int top, CancellationToken ct)
        {
            top = Math.Max(1, Math.Min(50, top));
            var procs = Process.GetProcesses();
            var t0 = new Dictionary<int, TimeSpan>();
            foreach (var p in procs) { try { t0[p.Id] = p.TotalProcessorTime; } catch { } }
            await Task.Delay(500, ct).ConfigureAwait(false);
            var rows = new List<(string name, int pid, double cpu, long mem)>();
            int cores = Environment.ProcessorCount;
            foreach (var p in procs)
            {
                try
                {
                    double cpu = 0;
                    if (t0.TryGetValue(p.Id, out var a)) cpu = (p.TotalProcessorTime - a).TotalMilliseconds / 500.0 / cores * 100.0;
                    rows.Add((p.ProcessName, p.Id, cpu, p.WorkingSet64));
                }
                catch { }
            }
            var sorted = sort == "memory" ? rows.OrderByDescending(r => r.mem) : rows.OrderByDescending(r => r.cpu);
            var sb = new StringBuilder();
            foreach (var r in sorted.Take(top)) sb.AppendLine($"{r.name} (pid {r.pid}) cpu {r.cpu:F1}% mem {r.mem / 1048576} MB");
            return ToolOutcome.Success(sb.ToString().TrimEnd());
        }
    }
}
