using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class AppAliasesTests
    {
        [TestCase("메모장", "notepad.exe")]
        [TestCase("notepad", "notepad.exe")]
        [TestCase("계산기", "calc.exe")]
        [TestCase("그림판", "mspaint.exe")]
        [TestCase("탐색기", "explorer.exe")]
        [TestCase("설정", "ms-settings:")]
        [TestCase("작업 관리자", "taskmgr.exe")]
        [TestCase("작업관리자", "taskmgr.exe")]
        [TestCase("터미널", "wt.exe")]
        [TestCase("크롬", "chrome.exe")]
        [TestCase("엣지", "msedge.exe")]
        [TestCase("브라우저", "https://")]
        [TestCase("카카오톡", "KakaoTalk.exe")]
        [TestCase("디스코드", "Discord.exe")]
        [TestCase("없는앱", null)]
        public void Resolve_Table(string input, string expected) => Assert.AreEqual(expected, AppAliases.Resolve(input));

        [Test]
        public void ProcessNameFor_StripsExeAndPath()
        {
            Assert.AreEqual("notepad", AppAliases.ProcessNameFor(@"C:\Windows\notepad.exe"));
            Assert.AreEqual("KakaoTalk", AppAliases.ProcessNameFor("카카오톡"));
            Assert.AreEqual("chrome", AppAliases.ProcessNameFor("Chrome"));
        }

        [Test]
        public void IsAllowedLaunchTarget()
        {
            Assert.IsTrue(AppAliases.IsAllowedTarget(@"C:\a\b.exe"));
            Assert.IsTrue(AppAliases.IsAllowedTarget(@"C:\a\b.lnk"));
            Assert.IsTrue(AppAliases.IsAllowedTarget("ms-settings:display"));
            Assert.IsTrue(AppAliases.IsAllowedTarget("https://x.y"));
            Assert.IsFalse(AppAliases.IsAllowedTarget(@"C:\a\b.dll"));
            Assert.IsFalse(AppAliases.IsAllowedTarget(@"C:\a\b.txt"));
        }

        [Test]
        public void Create_RegistersSixAppTools_WithCategoryAndRisk()
        {
            var tools = new System.Collections.Generic.List<IJarvisTool>(AppTools.Create(new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null)));
            CollectionAssert.AreEquivalent(new[] { "launch_app", "close_app", "restart_app", "list_processes", "kill_process", "is_running" },
                                           tools.ConvertAll(t => t.Name));
            Assert.IsTrue(tools.TrueForAll(t => t.Category == "app"));
            var close = tools.Find(t => t.Name == "close_app");
            Assert.IsNull(close.RiskGroup(new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["name"] = "x" })));
            Assert.AreEqual("force_kill", close.RiskGroup(new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["name"] = "x", ["force"] = true })));
            Assert.AreEqual("force_kill", tools.Find(t => t.Name == "kill_process").RiskGroup(new ToolArgs(null)));
        }

        // ── 셸/스크립트 대상 판정 ────────────────────────────────────────
        [TestCase("cmd.exe", true)]
        [TestCase(@"C:\Windows\System32\cmd.exe", true)]
        [TestCase("PowerShell.exe", true)]
        [TestCase("pwsh", true)]
        [TestCase("wt.exe", true)]
        [TestCase("wscript.exe", true)]
        [TestCase("cscript.exe", true)]
        [TestCase("mshta.exe", true)]
        [TestCase("rundll32.exe", true)]
        [TestCase("regsvr32.exe", true)]
        [TestCase("msiexec.exe", true)]
        [TestCase("bash.exe", true)]
        [TestCase("wsl.exe", true)]
        [TestCase("explorer.exe", false)]                       // 폴더 열기가 흔하다 — IsExplorer로 따로 본다
        // 시작 메뉴 바로가기 이름은 대상이 안 보인다 — 이름에 셸 낱말이 있으면 셸로 본다.
        [TestCase("Windows PowerShell", true)]
        [TestCase("windows-terminal", true)]
        [TestCase("Windows_Terminal", true)]
        [TestCase("Command Prompt", true)]
        [TestCase("명령 프롬프트", true)]
        [TestCase(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Windows PowerShell.lnk", true)]
        [TestCase("notepad", false)]
        [TestCase("Windows Photo Viewer", false)]
        [TestCase("notepad.exe", false)]
        [TestCase(@"C:\a\b.bat", false)]
        [TestCase("ms-settings:", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsShellHost_Table(string target, bool expected) => Assert.AreEqual(expected, AppAliases.IsShellHost(target));

        [TestCase(@"C:\a\b.lnk", true)]
        [TestCase("Windows PowerShell.LNK", true)]
        [TestCase("b.exe", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsShortcut_Table(string target, bool expected) => Assert.AreEqual(expected, AppAliases.IsShortcut(target));

        [TestCase("explorer", true)]
        [TestCase("explorer.exe", true)]
        [TestCase(@"C:\Windows\explorer.exe", true)]
        [TestCase("탐색기", true)]
        [TestCase("파일 탐색기", true)]
        [TestCase("notepad.exe", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsExplorer_Table(string target, bool expected) => Assert.AreEqual(expected, AppAliases.IsExplorer(target));

        [TestCase(@"C:\a\run.bat", true)]
        [TestCase("run.CMD", true)]
        [TestCase("a.ps1", true)]
        [TestCase("a.vbs", true)]
        [TestCase("a.js", true)]
        [TestCase("a.wsf", true)]
        [TestCase("notepad.exe", false)]
        [TestCase("a.txt", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsScriptFile_Table(string target, bool expected) => Assert.AreEqual(expected, AppAliases.IsScriptFile(target));

        static JarvisPaths Paths() => new JarvisPaths(@"C:\u", @"C:\u\Desktop", _ => null);
        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }
        static IJarvisTool LaunchTool() => AppTools.Create(Paths()).First(t => t.Name == "launch_app");
        static T Run<T>(System.Func<Task<T>> f) => Task.Run(f).GetAwaiter().GetResult();

        /// <summary>셸 호스트에 인자를 붙이면 사실상 임의 명령 실행 — run_powershell과 같은 확인 그룹을 태운다.</summary>
        [Test]
        public void LaunchApp_ShellHostWithArgs_IsPowershellRisk()
        {
            var launch = LaunchTool();
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "cmd", "args", "/c dir")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "cmd")));                       // 콘솔만 열기 = 안전
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "x.bat")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "notepad", "args", "a.txt")));   // 문서 인자 하나 = 안전
            Assert.IsNull(launch.RiskGroup(Args()));
        }

        /// <summary>부록 S4 ① — 일반 앱이라도 인자가 '문서·미디어 파일 하나'가 아니면(플래그·여러 인자·비문서) 확인을 받는다.</summary>
        [Test]
        public void LaunchApp_GeneralAppWithNonDocArgs_IsPowershellRisk()
        {
            var launch = LaunchTool();
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "notepad", "args", "--new-window")));
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "notepad", "args", "a.iso")));
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "chrome", "args", "a.txt b.txt")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "code", "args", "\"C:\\docs\\report.docx\"")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "mpv", "args", "clip.mp4")));
        }

        [TestCase("a.txt", true)]
        [TestCase("song.mp3", true)]
        [TestCase("video.MP4", true)]
        [TestCase("a.exe", false)]
        [TestCase("x.iso", false)]
        [TestCase("logo.svg", false)]   // 스크립트를 품을 수 있어 허용 목록 밖(검토 2)
        [TestCase("", false)]
        public void IsDocOrMedia_Table(string path, bool expected) => Assert.AreEqual(expected, AppAliases.IsDocOrMedia(path));

        [TestCase("x.bat", true)]
        [TestCase("x.exe", true)]
        [TestCase("x.reg", true)]
        [TestCase("x.py", true)]
        [TestCase("a.txt", false)]
        [TestCase("song.mp3", false)]
        [TestCase("", false)]
        public void IsCodeOrExecFile_Table(string path, bool expected) => Assert.AreEqual(expected, AppAliases.IsCodeOrExecFile(path));

        /// <summary>부록 S4 ③ — 열기 확인은 허용 목록(문서·미디어·폴더) 뒤집기: 그 밖은 확인.</summary>
        [TestCase("a.txt", false)]
        [TestCase("song.mp3", false)]
        [TestCase(@"C:\Users\me\Documents", false)]   // 폴더(확장자 없음) = 안전
        [TestCase("disk.iso", true)]
        [TestCase("x.exe", true)]
        [TestCase("x.reg", true)]
        [TestCase("logo.svg", true)]   // 검토 2 — SVG 열기는 확인
        [TestCase("LOGO.SVG", true)]
        public void OpenNeedsConfirm_AllowlistFlip(string path, bool expected) => Assert.AreEqual(expected, AppAliases.OpenNeedsConfirm(path));

        [TestCase("", true)]
        [TestCase("a.txt", true)]
        [TestCase("\"C:\\docs\\report.docx\"", true)]
        [TestCase("clip.mp4", true)]
        [TestCase("--flag", false)]
        [TestCase("/c", false)]
        [TestCase("a.txt b.txt", false)]
        [TestCase("a.exe", false)]
        [TestCase("logo.svg", false)]   // 검토 2
        public void LaunchArgsAllowed_Table(string args, bool expected) => Assert.AreEqual(expected, AppAliases.LaunchArgsAllowed(args));

        /// <summary>
        /// 바로가기(.lnk)는 대상이 무엇인지 알 수 없고, 시작 메뉴 이름("Windows PowerShell")도 셸을 가리킬 수 있다 —
        /// 인자가 붙으면 둘 다 run_powershell과 같은 확인 그룹(색인이 없어도 이름만으로 판정한다).
        /// </summary>
        [Test]
        public void LaunchApp_ShortcutOrStartMenuShellName_WithArgs_IsPowershellRisk()
        {
            var launch = LaunchTool();
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", @"C:\x\ps.lnk", "args", "-c")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", @"C:\x\ps.lnk")));            // 그냥 열기 = 안전
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "Windows PowerShell", "args", "-Command ls")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "Windows PowerShell")));
        }

        /// <summary>
        /// 탐색기로 폴더를 여는 건("바탕화면 열어줘") 가장 흔한 부탁이라 확인을 받지 않는다 —
        /// explorer가 위험한 건 인자가 실행 파일일 때뿐이다(explorer가 그대로 실행해 준다).
        /// </summary>
        [Test]
        public void LaunchApp_Explorer_OnlyRiskyWhenArgIsExecutable()
        {
            var launch = LaunchTool();
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "탐색기", "args", @"C:\Users\me\Desktop")));
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "explorer", "args", @"C:\Users\me\Desktop")));
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "explorer", "args", @"C:\x\evil.exe")));
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "탐색기", "args", @"C:\x\evil.bat")));
            // 셸 카테고리가 꺼져 있어도 폴더 열기는 게이트에 걸리지 않는다(프로세스는 띄우지 않고 판정만 본다).
            Assert.IsFalse(ShellLaunch.IsShellGated("explorer.exe", @"C:\Users\me\Desktop"));
            Assert.IsFalse(ShellLaunch.IsShellGated("explorer.exe", null));
            Assert.IsTrue(ShellLaunch.IsShellGated("explorer.exe", "\"" + @"C:\x\evil.exe" + "\""));
        }

        /// <summary>셸 카테고리가 꺼져 있으면 launch_app으로 우회할 수 없다(프로세스 시작 전에 거부).</summary>
        [Test]
        public void LaunchApp_ShellDisabled_RefusesShellTargets()
        {
            var host = new FakeHost();
            host.Settings.allowShell = false;
            var launch = LaunchTool();

            var r = Run(() => launch.RunAsync(Args("name_or_path", "cmd", "args", "/c dir"), host, CancellationToken.None));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("shell_disabled", r.Error);

            var r2 = Run(() => launch.RunAsync(Args("name_or_path", "x.bat"), host, CancellationToken.None));
            Assert.IsFalse(r2.Ok);
            Assert.AreEqual("shell_disabled", r2.Error);
        }

        /// <summary>
        /// 인자 없는 셸 호스트도 막는다 — 실측(스펙 부록 H.7, 2026-08-29)에서 allow_shell:false인데도
        /// 모델이 launch_app{"powershell"}로 콘솔을 띄워 게이트를 우회했다. 별칭·전체 경로 어느 쪽으로 불러도 같다.
        /// (동작이 의도적으로 바뀐 지점 — 예전에는 인자 없는 셸 호스트가 그대로 실행됐다.)
        /// </summary>
        [TestCase("powershell")]
        [TestCase("cmd")]
        [TestCase("파워셸")]
        [TestCase("터미널")]
        [TestCase(@"C:\Windows\System32\cmd.exe")]
        public void LaunchApp_ShellDisabled_RefusesBareShellHost(string nameOrPath)
        {
            var host = new FakeHost();
            host.Settings.allowShell = false;
            var r = Run(() => LaunchTool().RunAsync(Args("name_or_path", nameOrPath), host, CancellationToken.None));
            Assert.IsFalse(r.Ok, nameOrPath);
            Assert.AreEqual("shell_disabled", r.Error, nameOrPath);
        }

        /// <summary>
        /// 셸이 꺼져 있어도 평범한 앱은 게이트에 걸리지 않는다 — 실제로 실행하면 메모장이 뜨므로
        /// 프로세스를 띄우지 않고 판정만 본다(게이트가 보는 값은 원문과 해석된 경로 둘 다다).
        /// </summary>
        [Test]
        public void LaunchApp_ShellDisabled_LeavesOrdinaryAppsAlone()
        {
            Assert.IsFalse(ShellLaunch.IsShellGated("notepad", null));
            Assert.IsFalse(ShellLaunch.IsShellGated(AppAliases.ResolveTarget("notepad", Paths(), false), null));
            Assert.IsFalse(ShellLaunch.IsShellGated(AppAliases.ResolveTarget("메모장", Paths(), false), null));
            Assert.IsFalse(ShellLaunch.IsShellGated("calc.exe", null));
        }

        /// <summary>
        /// 셸을 켠 사용자에게는 빈 콘솔이 예전처럼 확인 없이 열린다 — 게이트를 조여도 확인 그룹은 그대로 null.
        /// (프로세스를 띄우지 않으려고 실행 대신 게이트·위험 판정으로 나눠 본다.)
        /// </summary>
        [Test]
        public void LaunchApp_ShellEnabled_BareConsoleStaysSafeGrade()
        {
            var launch = LaunchTool();
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "cmd")));                       // 확인 없음
            Assert.IsNull(launch.RiskGroup(Args("name_or_path", "파워셸")));
            Assert.AreEqual("powershell", launch.RiskGroup(Args("name_or_path", "cmd", "args", "/c dir")));
            // 게이트는 걸리지만(allowShell이 꺼졌을 때만 본다) 위험은 아니다 — 이 어긋남이 의도된 설계다.
            Assert.IsTrue(ShellLaunch.IsShellGated("cmd.exe", null));
            Assert.IsFalse(ShellLaunch.IsShellRisky("cmd.exe", null));
        }

        /// <summary>
        /// 위험 판정은 시작 메뉴를 훑지 않는다 — 색인이 준비돼 있을 때만 쓰고, 없으면 이름 그대로 본다.
        /// (디스패처가 메인스레드에서 동기로 부르는 경로라 수천 개 파일 열거가 끼면 안 된다.)
        /// </summary>
        [Test]
        public void StartMenuLookup_CachedVariant_NeverScans_AndAgreesAfterBuild()
        {
            const string missing = "__없는앱_zzz__";
            Assert.IsNull(AppTools.FindStartMenuShortcutCached(missing));
            Assert.IsNull(AppTools.FindStartMenuShortcut(missing));      // 색인을 만든 뒤에도 없는 건 없다
            Assert.IsNull(AppTools.FindStartMenuShortcutCached(missing));

            // 색인 유무와 상관없이 셸 호스트 판정은 같아야 한다(우회 방지).
            Assert.AreEqual("powershell.exe", AppAliases.ResolveTarget("파워셸", Paths(), false));
            Assert.AreEqual("cmd.exe", AppAliases.ResolveTarget("cmd.exe", Paths(), false));
        }

        // ── 별칭 exe 폴백(카카오톡 실측 2026-08-28: App Paths 미등록 앱은 맨 이름으로 못 연다) ──

        /// <summary>PATH에서 찾아지면 기존처럼 맨 이름 그대로 — 시작 메뉴는 보지도 않는다.</summary>
        [Test]
        public void ResolveAliasExe_OnPath_KeepsBareName()
        {
            var r = AppAliases.ResolveAliasExe("notepad.exe", "메모장", _ => true,
                                               _ => throw new System.InvalidOperationException("PATH에 있으면 시작 메뉴를 보면 안 된다"));
            Assert.AreEqual("notepad.exe", r);
        }

        /// <summary>PATH에 없으면 시작 메뉴 바로가기로 폴백 — 입력 원문이 먼저다.</summary>
        [Test]
        public void ResolveAliasExe_OffPath_FallsBackToShortcut_ByOriginalName()
        {
            var r = AppAliases.ResolveAliasExe("KakaoTalk.exe", "카카오톡", _ => false,
                                               key => key == "카카오톡" ? @"C:\SM\카카오톡.lnk" : null);
            Assert.AreEqual(@"C:\SM\카카오톡.lnk", r);
        }

        /// <summary>"카톡"은 바로가기 이름과 부분 일치도 안 된다 — 같은 exe를 가리키는 동의어("카카오톡")로도 찾는다.</summary>
        [Test]
        public void ResolveAliasExe_OffPath_TriesAliasSynonyms()
        {
            var tried = new List<string>();
            var r = AppAliases.ResolveAliasExe("KakaoTalk.exe", "카톡", _ => false,
                                               key => { tried.Add(key); return key == "카카오톡" ? @"C:\SM\카카오톡.lnk" : null; });
            Assert.AreEqual(@"C:\SM\카카오톡.lnk", r);
            CollectionAssert.Contains(tried, "카톡");          // 원문이 먼저
            CollectionAssert.Contains(tried, "카카오톡");
        }

        /// <summary>바로가기까지 없으면 맨 이름 그대로 — App Paths 등록 앱은 ShellExecute가 찾아 준다.</summary>
        [Test]
        public void ResolveAliasExe_NothingFound_ReturnsBareName()
        {
            var r = AppAliases.ResolveAliasExe("WINWORD.EXE", "워드", _ => false, _ => null);
            Assert.AreEqual("WINWORD.EXE", r);
        }

        /// <summary>URI·경로 지정 별칭은 폴백 대상이 아니다 — 환경 조회 없이 그대로.</summary>
        [Test]
        public void ResolveAliasExe_UriOrPath_PassesThrough()
        {
            System.Func<string, bool> noPath = _ => throw new System.InvalidOperationException("조회하면 안 된다");
            System.Func<string, string> noLnk = _ => throw new System.InvalidOperationException("조회하면 안 된다");
            Assert.AreEqual("ms-settings:", AppAliases.ResolveAliasExe("ms-settings:", "설정", noPath, noLnk));
            Assert.AreEqual("https://", AppAliases.ResolveAliasExe("https://", "브라우저", noPath, noLnk));
            Assert.AreEqual(@"C:\x\a.exe", AppAliases.ResolveAliasExe(@"C:\x\a.exe", "a", noPath, noLnk));
        }

        /// <summary>실제 환경 훑기: System32 앱 별칭은 여전히 맨 이름으로 확정된다(SearchPathW 실호출).</summary>
        [Test]
        public void ResolveTarget_SystemApps_StayBareNames()
        {
            Assert.AreEqual("notepad.exe", AppAliases.ResolveTarget("메모장", Paths(), false));
            Assert.AreEqual("calc.exe", AppAliases.ResolveTarget("계산기", Paths(), false));
        }

        /// <summary>자기 자신(마스코트 프로세스)은 종료 대상 목록에 들어가면 안 된다.</summary>
        [Test]
        public void FindProcesses_NeverReturnsSelf()
        {
            var self = Process.GetCurrentProcess();
            var found = AppTools.FindProcs(self.ProcessName);
            CollectionAssert.DoesNotContain(found.Select(p => p.Pid).ToList(), self.Id);
        }

        [Test]
        public void Kill_RefusesOwnPid()
        {
            var r = AppTools.Kill(Process.GetCurrentProcess().Id.ToString());
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("refused", r.Error);
        }
    }
}
