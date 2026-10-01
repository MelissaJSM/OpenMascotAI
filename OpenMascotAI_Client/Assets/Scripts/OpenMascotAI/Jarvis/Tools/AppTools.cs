// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/AppTools.cs
// 자비스 app 카테고리 도구(launch_app·close_app·restart_app·list_processes·kill_process·is_running). JarvisToolSet.CreateAll이 등록.
// 확인창: launch_app은 셸 호스트+인자·스크립트·바로가기면 powershell 그룹, close_app(force)·kill_process는 force_kill 그룹. 전부 스레드풀 실행.
// IL2CPP 우회: 프로세스 찾기·종료는 BCL Process 대신 Win32 스냅샷(Native.Win32Process — 32비트 앱 누락·pid 재사용 문제 회피),
// 실행은 ShellLaunch(ShellExecuteW). BCL Process는 list_processes의 CPU·메모리 표본에만 남아 있다.
// 시작 메뉴 바로가기 색인은 위험 판정(메인스레드 동기)에서 절대 새로 훑지 않는다.
// EN: App/process tools. Finding and killing processes use a Win32 snapshot (Win32Process) instead of BCL
//     Process because of IL2CPP gaps; launching goes through ShellLaunch. launch_app's RiskGroup reuses
//     AppAliases.ResolveTarget(scanStartMenu:false) so risk and execution reach the same verdict.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>앱·프로세스 도구(launch_app·close_app·restart_app·list_processes·kill_process·is_running).</summary>
    public static class AppTools
    {
        /// <summary>앱·프로세스 도구 6종을 만든다. paths는 launch_app이 경로 인자를 정규화하는 데 쓴다.</summary>
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("launch_app", JarvisCategories.App,
                                        (a, h, ct) => Task.FromResult(Launch(a.GetString("name_or_path"), a.GetString("args"), paths, h?.Settings)),
                                        risk: a =>
                                        {
                                            // 셸 호스트에 인자를 붙이거나 스크립트를 실행하는 건 run_powershell과 같은 위험 —
                                            // 실행 경로와 같은 ResolveTarget으로 판정해 우회를 막는다(인자 없는 cmd는 콘솔만 열리므로 안전).
                                            var raw = a.GetString("name_or_path");
                                            var t = AppAliases.ResolveTarget(raw, paths, false);
                                            if (t == null) return null;
                                            if (AppAliases.IsScriptFile(t)) return JarvisRiskGroups.Powershell;
                                            var args = a.GetString("args");
                                            if (string.IsNullOrWhiteSpace(args)) return null;
                                            // 탐색기는 폴더 열기가 흔하므로 인자가 실행 파일·스크립트일 때만 확인을 받는다(ShellLaunch.IsShellRisky와 같은 규칙).
                                            if (AppAliases.IsExplorer(t) || AppAliases.IsExplorer(raw))
                                                return AppAliases.IsExecutableFile(args) ? JarvisRiskGroups.Powershell : null;
                                            // 이름("Windows PowerShell")·바로가기(.lnk) 둘 다 본다 — 시작 메뉴 색인이 없어도 같은 결론이어야 한다.
                                            if (AppAliases.IsShellHost(t) || AppAliases.IsShellHost(raw)
                                                || AppAliases.IsShortcut(t) || AppAliases.IsShortcut(raw))
                                                return JarvisRiskGroups.Powershell;
                                            // 일반 앱이라도 인자가 '문서·미디어 파일 하나'가 아니면(플래그·여러 인자·비문서) 임의 실행에 가까워 확인을 받는다(부록 S4 ①).
                                            return AppAliases.LaunchArgsAllowed(args) ? null : JarvisRiskGroups.Powershell;
                                        });
            yield return new LambdaTool("close_app", JarvisCategories.App, (a, h, ct) => Task.FromResult(Close(a.GetString("name"), a.GetBool("force"), ct)),
                                        risk: a => a.GetBool("force") ? JarvisRiskGroups.ForceKill : null);
            yield return new LambdaTool("restart_app", JarvisCategories.App, async (a, h, ct) =>
            {
                var name = a.GetString("name"); var path = FindProcessPath(name);
                Close(name, false, ct); await Task.Delay(1500, ct).ConfigureAwait(false);
                return Launch(path ?? name, null, paths, h?.Settings);
            });
            yield return new LambdaTool("list_processes", JarvisCategories.App, async (a, h, ct) => await ListProcesses(a.GetString("sort", "cpu"), a.GetInt("top", 10), ct).ConfigureAwait(false));
            yield return new LambdaTool("kill_process", JarvisCategories.App, (a, h, ct) => Task.FromResult(Kill(a.GetString("name_or_pid"), ct)), risk: _ => JarvisRiskGroups.ForceKill);
            yield return new LambdaTool("is_running", JarvisCategories.App, (a, h, ct) =>
            {
                var name = a.GetString("name");
                var procs = FindProcs(name, out _, out var picked);
                var note = picked != null ? $" ('{name}'을(를) {picked}(으)로 알아들었어요)" : "";
                return Task.FromResult(ToolOutcome.Success(procs.Count > 0 ? $"running: {name} (pid {string.Join(",", procs.Select(p => p.Pid))}){note}" : $"not running: {name}"));
            });
        }

        /// <summary>
        /// launch_app 본체 — 이름을 ResolveTargetEx로 확정하고 ShellLaunch.OpenResolved로 실행한다.
        /// 유사 매칭이 여럿이거나 약하면 ambiguous_app으로 되묻고, 자동 채택했으면 결과 문구에 그 이름을 적는다.
        /// </summary>
        public static ToolOutcome Launch(string nameOrPath, string args, JarvisPaths paths, JarvisSettings settings = null)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return ToolOutcome.Failure("missing name_or_path");
            string target = AppAliases.ResolveTargetEx(nameOrPath, paths, true, out var picked, out var suggestions);
            // 유사 후보가 여럿이거나 약하면 실행하지 않고 되묻는다(4차 스펙 §3.3) — "코드"가 Code인지 Xcode인지 모델이 확인한다.
            if (picked == null && suggestions.Count > 0)
                return ToolOutcome.Failure("ambiguous_app", $"'{nameOrPath}'은(는) 없어요. 혹시: {string.Join(", ", suggestions)}?");
            // 허용 대상 검사 + 셸/스크립트 게이트는 ShellLaunch 한 곳에 있다(open_with·open_path와 같은 규칙).
            // 원문 이름도 함께 넘긴다 — "파워셸"·"Windows PowerShell"은 색인 유무에 따라 해석 결과가 달라질 수 있어
            // 해석된 경로만 보면 게이트에 구멍이 남는다(위험 판정도 raw·resolved를 둘 다 본다).
            var ok = $"launched: {target}" + (picked != null ? $" ('{nameOrPath}'을(를) {picked}(으)로 알아들었어요)" : "");
            return ShellLaunch.OpenResolved(target, nameOrPath, args, settings, ok);   // 게이트는 원문 이름을 본다(raw·resolved 둘 다)
        }

        /// <summary>바로가기를 찾을 시작 메뉴 루트 — 공용(모든 사용자) 먼저, 그다음 현재 사용자.</summary>
        static readonly string[] StartMenuRoots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        };

        // ── 시작 메뉴 바로가기 색인(캐시) ──────────────────────────────────
        // 시작 메뉴 전체를 훑는 건 수천 개 파일 열거라 수백 ms가 걸린다. 위험 판정(RiskGroup)은
        // 디스패처가 메인스레드에서 동기로 부르므로 절대 훑으면 안 된다 — 색인이 준비돼 있을 때만 쓴다.
        /// <summary>색인 유효 시간 — 지나면 실행 경로에서는 다시 훑고, 위험 판정 경로에서는 옛 색인을 쓰며 백그라운드 갱신.</summary>
        const int CacheMinutes = 5;
        /// <summary>_index·_indexBuilt·_indexBuilding 보호. Rebuild의 파일 열거는 락 밖에서 한다.</summary>
        static readonly object CacheLock = new object();
        /// <summary>루트별 (소문자 파일이름, 전체 경로) 목록 — 루트 순서(공용 → 사용자)가 우선순위다.</summary>
        static List<KeyValuePair<string, string>>[] _index;
        /// <summary>_index를 마지막으로 만든 시각(UTC).</summary>
        static DateTime _indexBuilt;
        /// <summary>백그라운드 갱신이 진행 중인가 — 위험 판정이 연달아 와도 Rebuild를 겹쳐 띄우지 않는다.</summary>
        static bool _indexBuilding;

        /// <summary>시작 메뉴에서 바로가기 찾기 — 색인이 없으면 여기서 만든다(느릴 수 있으니 실행 경로에서만).</summary>
        public static string FindStartMenuShortcut(string name)
            => Lookup(name, EnsureIndex(true));

        /// <summary>시작 메뉴 바로가기 표시 이름 목록(유사 매칭 후보). build=false면 준비된 색인만(위험 판정 경로).</summary>
        public static List<string> StartMenuNames(bool build)
        {
            var index = EnsureIndex(build);
            var names = new List<string>();
            if (index == null) return names;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var list in index)
                foreach (var kv in list)
                {
                    var display = Path.GetFileNameWithoutExtension(kv.Value);
                    if (!string.IsNullOrEmpty(display) && seen.Add(display)) names.Add(display);
                }
            return names;
        }

        /// <summary>이미 만들어 둔 색인으로만 찾는다 — 없으면 백그라운드 준비만 시키고 null(위험 판정 전용).</summary>
        public static string FindStartMenuShortcutCached(string name)
            => Lookup(name, EnsureIndex(false));

        /// <summary>
        /// 색인을 돌려준다. 신선하면 그대로. build=true(실행 경로)면 이 스레드에서 동기 재구축,
        /// build=false(위험 판정 경로)면 오래된 색인이라도 즉시 돌려주고(없으면 null) 갱신은 백그라운드 Task에 맡긴다.
        /// </summary>
        static List<KeyValuePair<string, string>>[] EnsureIndex(bool build)
        {
            lock (CacheLock)
            {
                bool fresh = _index != null && (DateTime.UtcNow - _indexBuilt).TotalMinutes < CacheMinutes;
                if (fresh) return _index;
                if (!build)
                {
                    // 오래됐어도 있는 색인은 그대로 쓰고(없으면 null), 갱신은 백그라운드에 맡긴다.
                    if (!_indexBuilding)
                    {
                        _indexBuilding = true;
                        Task.Run(() => { try { Rebuild(); } catch (Exception) { } finally { lock (CacheLock) _indexBuilding = false; } });
                    }
                    return _index;
                }
            }
            Rebuild();
            lock (CacheLock) return _index;
        }

        /// <summary>시작 메뉴 두 루트의 *.lnk를 전부 열거해 새 색인으로 교체한다(수백 ms). 루트 하나가 막혀도 나머지는 만든다.</summary>
        static void Rebuild()
        {
            var built = new List<KeyValuePair<string, string>>[StartMenuRoots.Length];
            for (int i = 0; i < StartMenuRoots.Length; i++)
            {
                var list = new List<KeyValuePair<string, string>>();
                built[i] = list;
                var root = StartMenuRoots[i];
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                        list.Add(new KeyValuePair<string, string>(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), f));
                }
                catch (Exception) { }
            }
            lock (CacheLock) { _index = built; _indexBuilt = DateTime.UtcNow; }
        }

        /// <summary>완전 일치 → 접두 일치 → 부분 일치 순, 앞 루트(공용 프로그램)가 우선.</summary>
        static string Lookup(string name, List<KeyValuePair<string, string>>[] index)
        {
            if (index == null || string.IsNullOrWhiteSpace(name)) return null;
            var key = name.Trim().ToLowerInvariant();
            foreach (var list in index)
            {
                string best = null; int bestScore = int.MaxValue;
                foreach (var kv in list)
                {
                    var fn = kv.Key;
                    int score = fn == key ? 0 : fn.StartsWith(key, StringComparison.Ordinal) ? 1 : fn.Contains(key) ? 2 : -1;
                    if (score >= 0 && score < bestScore) { best = kv.Value; bestScore = score; if (score == 0) break; }
                }
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>자기 자신(마스코트 프로세스)의 pid. 조회 실패 시 0(어떤 pid와도 같지 않다).</summary>
        static int SelfPid { get { try { return Win32Process.GetCurrentProcessId(); } catch { return 0; } } }

        /// <summary>이름으로 고른 실행 중 프로세스(pid·이름). BCL Process 대신 Win32 스냅샷(Win32Process) — 설명은 그 파일 머리.</summary>
        public sealed class ProcHit { public int Pid; public string Name; }

        /// <summary>close_app·kill_process가 마스코트 자신을 끄지 못하도록 자기 프로세스는 결과에서 제외한다.</summary>
        public static List<ProcHit> FindProcs(string name) => FindProcs(name, out _, out _);

        /// <summary>실환경 버전 — Win32 프로세스 스냅샷과 지연 창 목록(WindowQuery.Live)을 SelectProcs에 넣는다. byTitle·picked 뜻은 SelectProcs 참조.</summary>
        public static List<ProcHit> FindProcs(string name, out bool byTitle, out string picked)
            => SelectProcs(name, Win32Process.ListProcesses(), WindowQuery.Live, SelfPid, out byTitle, out picked);

        /// <summary>
        /// 이름 → 프로세스(순수 — 스냅샷·창 목록을 주입받아 테스트한다): 정확한 프로세스 이름 → 별칭 유사("위드"→워드→WINWORD)
        /// → 창 제목 포함(byTitle=true) → 실행 중 프로세스 이름에 유사 매칭(picked에 채택 이름).
        /// 창 제목 폴백은 "카카오톡" 창처럼 프로세스 이름이 다른 앱을 잡지만, 브라우저는 탭 제목까지 잡히므로 Close가 따로 가드한다.
        /// </summary>
        public static List<ProcHit> SelectProcs(string name, List<Win32Process.ProcessInfo> procs, List<Win32.WindowInfo> windows, int selfPid,
                                                out bool byTitle, out string picked)
            => SelectProcs(name, procs, () => windows, selfPid, out byTitle, out picked);

        /// <summary>창 목록은 앞 두 단계가 빗나갔을 때만 열거한다(EnumWindows + 모니터 조회는 스냅샷보다 비싸다).</summary>
        public static List<ProcHit> SelectProcs(string name, List<Win32Process.ProcessInfo> procs, Func<List<Win32.WindowInfo>> windowsLazy, int selfPid,
                                                out bool byTitle, out string picked)
        {
            byTitle = false; picked = null;
            var pn = AppAliases.ProcessNameFor(name);
            if (string.IsNullOrEmpty(pn) || procs == null) return new List<ProcHit>();
            var others = procs.Where(p => p.Pid != selfPid && !string.IsNullOrEmpty(p.Name)).ToList();
            List<ProcHit> ByName(string n) => others.Where(p => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase))
                                                    .Select(p => new ProcHit { Pid = p.Pid, Name = p.Name }).ToList();
            var exact = ByName(pn);
            if (exact.Count > 0) return exact;
            var aliasPick = AppAliases.FuzzyAliasName(name, out _);
            if (aliasPick != null)
            {
                var viaAlias = ByName(AppAliases.ProcessNameFor(aliasPick));
                if (viaAlias.Count > 0) { picked = aliasPick; return viaAlias; }
            }
            List<Win32.WindowInfo> windows = null;
            try { windows = windowsLazy?.Invoke(); } catch { }
            if (windows != null)
            {
                var titled = new HashSet<int>(windows.Where(w => (w.Title ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).Select(w => w.Pid));
                var hits = others.Where(p => titled.Contains(p.Pid)).Select(p => new ProcHit { Pid = p.Pid, Name = p.Name }).ToList();
                if (hits.Count > 0) { byTitle = true; return hits; }
            }
            var names = others.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var chosen = PickProcessName(name, names);
            if (chosen != null) { picked = chosen; return ByName(chosen); }
            return new List<ProcHit>();
        }

        /// <summary>실행 중 프로세스 이름 중 질의와 발음 뼈대가 같은 유일 후보(순수 — 테스트 대상).</summary>
        public static string PickProcessName(string query, IEnumerable<string> processNames)
        {
            var winner = AppNameMatch.Best(query, processNames, out int score, out _);
            if (winner != null && AppNameMatch.IsAutoPick(score) && !AppAliases.IsShellHost(winner)) return winner;
            return null;
        }

        /// <summary>
        /// close_app이 창 제목 폴백으로 브라우저를 잡았고 입력이 브라우저 이름이 아니면(예: "치지직") 탭을 의미한 것이다 —
        /// 통째로 닫지 않고 탭 도구를 안내한다(4차 스펙 §2.2). 안내 문구를 돌려주고, 해당 없으면 null(순수 — 테스트 대상).
        /// </summary>
        public static string BrowserTabGuard(string name, bool byTitle, IEnumerable<string> processNames)
        {
            if (!byTitle || processNames == null) return null;
            var browser = processNames.FirstOrDefault(BrowserTools.IsBrowserProcess);
            // 브라우저가 하나라도 섞여 있으면 막는다 — 메모장 "치지직.txt"와 크롬 "치지직 - 방송"이 같이 잡혀도 브라우저를 닫으면 안 된다(리뷰 I4).
            if (browser == null) return null;
            if (BrowserTools.NamesBrowser(name, browser)) return null;
            return $"'{name}'은(는) 브라우저 탭이에요 — 탭만 닫으려면 close_browser_tab('{name}'), 브라우저 전체를 닫으려면 close_app('{browser}')";
        }

        /// <summary>restart_app용 — 실행 중 프로세스의 실제 exe 경로(첫 번째로 읽히는 것). 못 읽으면 null이라 이름으로 다시 켠다.</summary>
        static string FindProcessPath(string name)
        {
            foreach (var p in FindProcs(name))
            {
                var path = Win32Process.ImagePath(p.Pid);
                if (!string.IsNullOrEmpty(path)) return path;
            }
            return null;
        }

        /// <summary>닫기 뒤 실제로 사라졌는지 기다리는 상한·주기 — "잘 껐다"는 확인된 뒤에만 말한다.</summary>
        const int CloseWaitMs = 3000, CloseWaitStepMs = 250;

        /// <summary>close_app 본체 — 이름으로 pid를 모으고(FindProcs), 브라우저 탭 가드를 거친 뒤 ClosePids에 넘긴다.</summary>
        public static ToolOutcome Close(string name, bool force, CancellationToken ct = default)
        {
            var procs = FindProcs(name, out bool byTitle, out string picked);
            if (procs.Count == 0) return ToolOutcome.Failure("not_running", $"'{name}' 실행 중이 아님");
            var guard = BrowserTabGuard(name, byTitle, procs.Select(p => p.Name));
            if (guard != null) return ToolOutcome.Failure("browser_tab", guard);
            var pids = procs.Select(p => p.Pid).Distinct().ToList();
            var pickedNote = picked != null ? $" ('{name}'을(를) {picked}(으)로 알아들었어요)" : "";
            return ClosePids(pids, name, force, pickedNote, ct);
        }

        /// <summary>
        /// pid 목록을 닫거나(WM_CLOSE) 강제 종료하고, 실제로 사라졌는지 확인한 뒤 보고한다. 테스트는 자기가 띄운 pid만 넘긴다.
        /// 결과: closed(프로세스 소멸) / closed window(창만 닫히고 트레이 잔류) / already_background(원래 창이 없었음 — 아무것도 안 함) /
        /// close_failed(창이 그대로 — 저장 확인 등) / no_window / kill_failed. 강제 종료는 찾을 때의 이름을 다시 확인해 pid 재사용에 안전.
        /// </summary>
        public static ToolOutcome ClosePids(List<int> pids, string name, bool force, string pickedNote, CancellationToken ct = default)
        {
            int self = SelfPid;
            pids = (pids ?? new List<int>()).Where(p => p > 0 && p != self).Distinct().ToList();
            if (pids.Count == 0) return ToolOutcome.Failure("not_running", $"'{name}' 실행 중이 아님");
            var names = Win32Process.ProcessNameMap();   // 종료 직전 이름 재확인용(pid 재사용 방어)
            if (force)
            {
                int killed = 0;
                foreach (var pid in pids)
                    if (names.TryGetValue(pid, out var expected) && Win32Process.Terminate(pid, expected)) killed++;
                if (killed == 0)
                {
                    var live = Win32Process.PidSet();
                    return pids.All(p => !live.Contains(p))
                        ? ToolOutcome.Success($"killed: {name} (이미 종료됨){pickedNote}")
                        : ToolOutcome.Failure("kill_failed", $"'{name}'을(를) 종료하지 못했어요(권한 부족일 수 있어요)");
                }
                WaitUntil(() => { var live = Win32Process.PidSet(); return pids.All(p => !live.Contains(p)); }, ct);
                int left = pids.Count(Win32Process.PidSet().Contains);
                return left == 0
                    ? ToolOutcome.Success($"killed: {name} ({killed}){pickedNote}")
                    : ToolOutcome.Failure("kill_failed", $"'{name}' 프로세스 {left}개가 아직 남아 있어요");
            }

            // 보이는 앱 창(소유자 없는 본창 우선)에 WM_CLOSE. 보이는 창이 없으면(트레이) 제목 있는 숨은 창에 보내 본다 — 앱이 창을 감춘 채 살아 있을 수 있다.
            var hadVisible = Win32Process.VisiblePids(pids);
            int posted = 0;
            foreach (var pid in pids)
            {
                var wins = Win32Process.TopLevelWindowsOf(pid, !hadVisible.Contains(pid));
                foreach (var h in wins) { try { if (Win32.PostMessage(h, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) posted++; } catch { } }
            }
            if (posted == 0) return ToolOutcome.Failure("no_window", "닫을 창이 없어요(백그라운드 프로세스) — force=true로 종료 가능");

            // 확인은 프로세스 소멸 기준으로 끝까지 기다린다 — 창이 먼저 사라지고 프로세스가 잠시 뒤 끝나는 앱(오피스·크롬)을
            // "트레이에 남았다"로 오판해 강제 종료를 유도하지 않도록. 창 상태는 시간이 다 지난 뒤에만 본다.
            WaitUntil(() => { var live = Win32Process.PidSet(); return pids.All(p => !live.Contains(p)); }, ct);
            var alive = Win32Process.PidSet();
            if (pids.All(p => !alive.Contains(p))) return ToolOutcome.Success($"closed: {name}{pickedNote}");
            if (hadVisible.Count == 0)
                return ToolOutcome.Failure("already_background", $"'{name}'은(는) 이미 트레이/백그라운드에 있어요(닫을 창이 없었어요) — 완전히 끄려면 force=true");
            var visibleNow = Win32Process.VisiblePids(pids.Where(alive.Contains));
            if (visibleNow.Count == 0)
                return ToolOutcome.Success($"closed window: {name}{pickedNote} — 창은 닫혔지만 프로세스는 트레이/백그라운드에 남아 있어요. 완전히 끄려면 force=true");
            return ToolOutcome.Failure("close_failed", $"'{name}'에 닫기 요청을 보냈지만 아직 떠 있어요 — 저장 확인 창이 열려 있을 수 있어요. 강제로 끄려면 force=true");
        }

        /// <summary>조건이 참이 될 때까지 최대 CloseWaitMs. 취소되면 바로 돌아온다(스레드 풀에서 도는 도구라 UI는 안 멈추지만 취소된 턴이 3초를 태우지 않게).</summary>
        static void WaitUntil(Func<bool> done, CancellationToken ct)
        {
            for (int waited = 0; waited < CloseWaitMs; waited += CloseWaitStepMs)
            {
                try { if (done()) return; } catch { return; }
                if (ct.IsCancellationRequested) return;
                try { if (ct.WaitHandle.WaitOne(CloseWaitStepMs)) return; } catch { Thread.Sleep(CloseWaitStepMs); }
            }
        }

        /// <summary>kill_process 본체 — 숫자면 pid로 직접 종료(자기 자신은 거부), 아니면 이름으로 Close(force:true).</summary>
        public static ToolOutcome Kill(string nameOrPid, CancellationToken ct = default)
        {
            try
            {
                if (int.TryParse(nameOrPid, out int pid))
                {
                    if (pid == SelfPid) return ToolOutcome.Failure("refused", "자기 자신은 종료할 수 없어요");
                    if (!Win32Process.ProcessExists(pid)) return ToolOutcome.Failure("not_running", $"pid {pid}는 실행 중이 아니에요");
                    if (!Win32Process.Terminate(pid)) return ToolOutcome.Failure("kill_failed", $"pid {pid}를 종료하지 못했어요(권한 부족일 수 있어요)");
                    WaitUntil(() => !Win32Process.ProcessExists(pid), ct);
                    return Win32Process.ProcessExists(pid) ? ToolOutcome.Failure("kill_failed", $"pid {pid}가 아직 남아 있어요") : ToolOutcome.Success($"killed pid {pid}");
                }
                return Close(nameOrPid, true, ct);
            }
            catch (Exception e) { return ToolOutcome.Failure("kill_failed", e.Message); }
        }

        /// <summary>list_processes 본체 — 500ms 간격 두 번의 CPU 시간 차로 사용률을 내고 cpu 또는 memory 순으로 top개(최대 50).</summary>
        static async Task<ToolOutcome> ListProcesses(string sort, int top, CancellationToken ct)
        {
            top = Math.Max(1, Math.Min(50, top));
            // 행은 Win32 스냅샷에서(IL2CPP에서 BCL이 빠뜨리는 32비트 앱도 나오게), CPU·메모리 표본만 BCL Process로 채운다.
            var snapshot = Win32Process.ListProcesses();
            var procs = Process.GetProcesses();
            var rows = new List<(string name, int pid, double cpu, long mem)>();
            try
            {
                var byPid = new Dictionary<int, Process>();
                foreach (var p in procs) { try { byPid[p.Id] = p; } catch { } }
                var t0 = new Dictionary<int, TimeSpan>();
                foreach (var p in procs) { try { t0[p.Id] = p.TotalProcessorTime; } catch { } }
                await Task.Delay(500, ct).ConfigureAwait(false);
                int cores = Environment.ProcessorCount;
                foreach (var s in snapshot)
                {
                    double cpu = 0; long mem = 0;
                    if (byPid.TryGetValue(s.Pid, out var p))
                    {
                        try
                        {
                            if (t0.TryGetValue(s.Pid, out var a)) cpu = (p.TotalProcessorTime - a).TotalMilliseconds / 500.0 / cores * 100.0;
                            mem = p.WorkingSet64;
                        }
                        catch { }
                    }
                    rows.Add((s.Name, s.Pid, cpu, mem));
                }
            }
            finally { foreach (var p in procs) { try { p.Dispose(); } catch { } } }   // GetProcesses()가 연 핸들은 전부 닫는다
            var sorted = sort == "memory" ? rows.OrderByDescending(r => r.mem) : rows.OrderByDescending(r => r.cpu);
            var sb = new StringBuilder();
            foreach (var r in sorted.Take(top)) sb.AppendLine($"{r.name} (pid {r.pid}) cpu {r.cpu:F1}% mem {r.mem / 1048576} MB");
            return ToolOutcome.Success(sb.ToString().TrimEnd());
        }
    }
}
