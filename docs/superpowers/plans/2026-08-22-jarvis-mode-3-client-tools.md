# 자비스 모드 ③ 클라이언트 도구 구현 플랜 (15개 카테고리 · 네이티브/PowerShell 헬퍼 · 영속 저장소 · 호스트 확장)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 플랜 ②의 골격 위에 서버 카탈로그(플랜 ① `Core/ai/jarvis_tools.py`)의 도구 약 70개를 실제로 실행하는 `IJarvisTool` 구현을 채운다. 실행 불가한 항목은 빌드를 깨지 않고 `not_supported`로 정직하게 돌려준다.

**Architecture:** 도구 구현은 전부 `OpenMascotAI.Jarvis` asmdef(`Assets/Scripts/OpenMascotAI/Jarvis/Tools/`)에 두고 Win32는 `Tools/Native/Win32.cs` P/Invoke, WMI·WinRT·관리 기능은 내부 `PsRunner`(숨김 PowerShell, 고정 스크립트 — 사용자용 `run_powershell`과 별개)로 처리한다. Unity API·씬이 필요한 것(캡처·업로드·트레이 풍선·마스코트 제어·클립보드)은 `IJarvisHost`로 호스트(`JarvisHost`, Assembly-CSharp)에 위임한다. 순수 부분(별칭표·창 매칭·URL 생성·단축키 파서·타이머/메모 저장소·출력 포맷·파일 연산)은 EditMode 테스트.

**Tech Stack:** Unity 6000.3.x C#, P/Invoke(user32/shell32/kernel32/powrprof/dwmapi), CoreAudio COM, PowerShell 5.1, System.Diagnostics.Process, System.IO.Compression, NUnit EditMode.

**스펙:** §4 도구 카탈로그(각 도구의 인자·risk), §5, §7.1. 서버 카탈로그의 인자 이름과 **글자 단위로 같아야** 한다.

---

## 파일 구조 (`Assets/Scripts/OpenMascotAI/Jarvis/Tools/` 이하, 네임스페이스 `OpenMascotAI.Jarvis.Tools`)

| 파일 | 역할 |
|---|---|
| `Native/Win32.cs` | P/Invoke 선언 + 창/모니터/전원/입력/셸 래퍼 |
| `Native/CoreAudio.cs` | IMMDeviceEnumerator/IAudioEndpointVolume/IAudioSessionManager2 COM |
| `PsRunner.cs` | 내부 PowerShell/cmd 실행(숨김·타임아웃·UTF-8) |
| `ToolBase.cs` | `IJarvisTool` 기본 구현(Name/Category/RiskGroup 기본값) |
| `JarvisToolSet.cs` | `CreateAll(JarvisPaths)` — 전체 도구 생성 |
| `AppAliases.cs`·`AppTools.cs` | 앱·프로세스 |
| `WindowQuery.cs`·`WindowTools.cs` | 창 |
| `SystemTools.cs`·`DisplayTools.cs` | 시스템·디스플레이 |
| `FileTools.cs` | 파일·폴더 |
| `WebTools.cs`·`ShellTools.cs`·`MediaTools.cs`·`HotkeyParser.cs`·`InputTools.cs` | 웹·셸·미디어·입력 |
| `TimerStore.cs`·`TimerTools.cs`·`ClipboardTools.cs`·`NotesStore.cs`·`NotesTools.cs` | 타이머·클립보드·메모 |
| `ScreenTools.cs`·`SelfTools.cs`·`NetworkTools.cs` | 화면·마스코트·네트워크 |
| Modify `Jarvis/IJarvisHost.cs` | `CaptureScreenJpegAsync`·`ClipboardGet/Set` 추가 |
| Modify `JarvisHost/JarvisHost.cs` | 도구 등록·캡처/업로드·풍선·마스코트·클립보드·타이머 틱 |
| Modify `Server/ServerClient.Jarvis.cs` | `UploadImage(byte[], Action<string>)` 코루틴 |
| Modify `Windows/TrayIconService.cs` | `ShowBalloon(title, text)` |
| Tests `Assets/Tests/EditMode/Jarvis/*` | 순수 부분 |

각 Task 끝의 검증은 플랜 ②와 같다: 배치 컴파일 `error CS` 0 + EditMode 테스트 + 커밋.

---

### Task 1: 공통 기반 — `ToolBase`·`Win32`·`PsRunner`·`JarvisToolSet`·호스트 등록

**Files:** Create `Tools/ToolBase.cs`, `Tools/Native/Win32.cs`, `Tools/PsRunner.cs`, `Tools/JarvisToolSet.cs`; Modify `JarvisHost/JarvisHost.cs` (`Bind`에서 등록); Test `Assets/Tests/EditMode/Jarvis/PsRunnerTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/PsRunnerTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class PsRunnerTests
    {
        [Test]
        public void Run_ReturnsStdoutUtf8()
        {
            var r = PsRunner.Run("Write-Output '한글 OK'", 10);
            Assert.AreEqual(0, r.ExitCode, r.Stderr);
            StringAssert.Contains("한글 OK", r.Stdout);
        }

        [Test]
        public void Run_TimesOut()
        {
            var r = PsRunner.Run("Start-Sleep -Seconds 5", 1);
            Assert.IsTrue(r.TimedOut);
        }

        [Test]
        public void Run_Cmd()
        {
            var r = PsRunner.RunCmd("echo hi", 10);
            StringAssert.Contains("hi", r.Stdout);
        }

        [Test]
        public void Escape_SingleQuotes()
        {
            Assert.AreEqual("it''s", PsRunner.Q("it's"));
        }
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/ToolBase.cs
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>IJarvisTool 공통 기본값 — 이름/카테고리는 생성자, 위험 그룹 없음, 스레드풀 실행.</summary>
    public abstract class ToolBase : IJarvisTool
    {
        protected ToolBase(string name, string category) { Name = name; Category = category; }
        public string Name { get; }
        public string Category { get; }
        public virtual string RiskGroup(ToolArgs args) => null;
        public virtual bool NeedsMainThread => false;
        public abstract Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct);

        protected static Task<ToolOutcome> Ok(string output) => Task.FromResult(ToolOutcome.Success(output));
        protected static Task<ToolOutcome> Fail(string error, string output = null) => Task.FromResult(ToolOutcome.Failure(error, output));
        protected static Task<ToolOutcome> NotSupported(string why) => Task.FromResult(ToolOutcome.NotSupported(why));
    }

    /// <summary>람다로 만드는 간단 도구 — 한 파일에 여러 도구를 선언할 때.</summary>
    public sealed class LambdaTool : ToolBase
    {
        readonly System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> _run;
        readonly System.Func<ToolArgs, string> _risk; readonly bool _main;
        public LambdaTool(string name, string category, System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> run,
                          System.Func<ToolArgs, string> risk = null, bool mainThread = false) : base(name, category)
        { _run = run; _risk = risk; _main = mainThread; }
        public override string RiskGroup(ToolArgs args) => _risk?.Invoke(args);
        public override bool NeedsMainThread => _main;
        public override Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct) => _run(args, host, ct);
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/PsRunner.cs
using System;
using System.Diagnostics;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    public sealed class PsResult { public int ExitCode; public string Stdout = ""; public string Stderr = ""; public bool TimedOut; public string Combined => (Stdout + (Stderr.Length > 0 ? "\n" + Stderr : "")).Trim(); }

    /// <summary>내부용 PowerShell/cmd 실행기(숨김 창, 타임아웃, UTF-8). 사용자용 run_powershell 도구도 이걸 쓰지만 확인은 디스패처가 한다.</summary>
    public static class PsRunner
    {
        public static string Q(string s) => (s ?? "").Replace("'", "''");   // PowerShell 단일따옴표 이스케이프

        public static PsResult Run(string script, int timeoutSec)
        {
            // UTF-8 출력 강제 + 스크립트는 Base64(-EncodedCommand)로 넘겨 따옴표 문제를 없앤다
            string pre = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; ";
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(pre + script));
            return Exec("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {enc}", timeoutSec);
        }

        public static PsResult RunCmd(string cmd, int timeoutSec)
            => Exec("cmd.exe", "/d /c chcp 65001>nul & " + cmd, timeoutSec);

        static PsResult Exec(string file, string args, int timeoutSec)
        {
            var r = new PsResult();
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                using var p = Process.Start(psi);
                var so = p.StandardOutput.ReadToEndAsync(); var se = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(Math.Max(1, timeoutSec) * 1000))
                {
                    r.TimedOut = true;
                    try { p.Kill(); } catch { }
                    r.ExitCode = -1; r.Stderr = "timeout";
                    return r;
                }
                r.ExitCode = p.ExitCode; r.Stdout = so.Result; r.Stderr = se.Result;
            }
            catch (Exception e) { r.ExitCode = -2; r.Stderr = e.Message; }
            return r;
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/Native/Win32.cs
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools.Native
{
    /// <summary>자비스 도구가 쓰는 Win32 P/Invoke 묶음. 호출은 어느 스레드든 가능(UI 스레드 불필요).</summary>
    public static class Win32
    {
        // ── 창 ──
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFOEX mi);
        public delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint action, uint p, string v, uint win);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern short VkKeyScanW(char ch);
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        [DllImport("shell32.dll")] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public int W => Right - Left; public int H => Bottom - Top; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
        [StructLayout(LayoutKind.Sequential)] public struct SYSTEM_POWER_STATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public KEYBDINPUT ki; long pad1; long pad2; }   // MOUSEINPUT 크기(32B)에 맞춘 패딩
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_SHOWMINIMIZED = 2, SW_SHOWMAXIMIZED = 3, SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const uint WM_CLOSE = 0x0010, WM_SYSCOMMAND = 0x0112;
        public const int SC_MONITORPOWER = 0xF170;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_SHOWWINDOW = 0x40;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2), HWND_BROADCAST = new IntPtr(0xffff);
        public const int GWL_EXSTYLE = -20; public const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
        public const int DWMWA_CLOAKED = 14;
        public const uint FO_DELETE = 3; public const ushort FOF_ALLOWUNDO = 0x40, FOF_NOCONFIRMATION = 0x10, FOF_SILENT = 4;
        public const uint SPI_SETDESKWALLPAPER = 20, SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;
        public const uint KEYEVENTF_KEYUP = 2, KEYEVENTF_UNICODE = 4; public const uint INPUT_KEYBOARD = 1;
        public const byte VK_MEDIA_NEXT = 0xB0, VK_MEDIA_PREV = 0xB1, VK_MEDIA_STOP = 0xB2, VK_MEDIA_PLAY_PAUSE = 0xB3;

        public sealed class WindowInfo { public IntPtr Handle; public string Title; public int Pid; public string Process; public RECT Rect; public int Monitor; public bool Minimized; }

        public static string GetTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h); if (len <= 0) return "";
            var sb = new StringBuilder(len + 1); GetWindowText(h, sb, sb.Capacity); return sb.ToString();
        }

        /// <summary>보이는 최상위 앱 창(툴윈도우·클록드 UWP 제외).</summary>
        public static List<WindowInfo> ListWindows(Func<int, string> processName)
        {
            var list = new List<WindowInfo>();
            var monitors = ListMonitors();
            EnumWindows((h, _) =>
            {
                if (!IsWindowVisible(h)) return true;
                var title = GetTitle(h); if (title.Length == 0) return true;
                long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(h, out uint pid);
                GetWindowRect(h, out var rc);
                var mon = MonitorFromWindow(h, 2);
                int monIdx = 1; for (int i = 0; i < monitors.Count; i++) if (monitors[i].Handle == mon) monIdx = i + 1;
                list.Add(new WindowInfo { Handle = h, Title = title, Pid = (int)pid, Process = processName((int)pid), Rect = rc, Monitor = monIdx, Minimized = IsIconic(h) });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public sealed class MonitorInfo { public IntPtr Handle; public RECT Bounds; public RECT Work; public bool Primary; public string Device; }

        public static List<MonitorInfo> ListMonitors()
        {
            var list = new List<MonitorInfo>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr d) =>
            {
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                if (GetMonitorInfo(hMon, ref mi))
                    list.Add(new MonitorInfo { Handle = hMon, Bounds = mi.rcMonitor, Work = mi.rcWork, Primary = (mi.dwFlags & 1) != 0, Device = mi.szDevice });
                return true;
            }, IntPtr.Zero);
            // 주모니터를 1번으로
            list.Sort((a, b) => b.Primary.CompareTo(a.Primary));
            return list;
        }

        public static bool Focus(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            // 포그라운드 잠금 우회: Alt 키 탭 후 SetForegroundWindow (관례)
            keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0x12, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            return SetForegroundWindow(h);
        }

        public static void Place(IntPtr h, RECT r)
        {
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            ShowWindow(h, SW_SHOWNORMAL);
            SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.W, r.H, SWP_NOZORDER | SWP_SHOWWINDOW);
        }

        public static void Tap(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero); }

        public static void TypeUnicode(string text)
        {
            foreach (char c in text)
            {
                var down = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE } };
                var up = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP } };
                SendInput(2, new[] { down, up }, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        public static bool MoveToRecycleBin(string path)
        {
            var op = new SHFILEOPSTRUCT { wFunc = FO_DELETE, pFrom = path + "\0\0", fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT) };
            return SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted;
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/JarvisToolSet.cs
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>전체 도구 생성 — 각 Task가 여기에 한 줄씩 추가한다. 호스트(JarvisHost.Bind)가 RegisterAll한다.</summary>
    public static class JarvisToolSet
    {
        public static IEnumerable<IJarvisTool> CreateAll(JarvisPaths paths)
        {
            var list = new List<IJarvisTool>();
            // Task 2~8에서 추가: list.AddRange(AppTools.Create(paths)); ...
            return list;
        }
    }
}
```

`JarvisHost.Bind` 끝에:
```csharp
            Registry.RegisterAll(OpenMascotAI.Jarvis.Tools.JarvisToolSet.CreateAll(JarvisPaths.Default()));
            Debug.Log($"[JarvisHost] 도구 {Registry.Count}개 등록");
```

- [ ] **Step 3: 컴파일 + 테스트(PsRunnerTests 4건) + 커밋** `feat(client): 자비스 도구 기반 — ToolBase·Win32·PsRunner·JarvisToolSet`

---

### Task 2: 앱·프로세스 (`AppAliases`·`AppTools`)

**Files:** Create `Tools/AppAliases.cs`, `Tools/AppTools.cs`; Test `AppAliasesTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/AppAliasesTests.cs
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
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/AppAliases.cs
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>앱 별칭표(한/영) + 실행 대상 규칙. 별칭 → 실행 파일명/URI.</summary>
    public static class AppAliases
    {
        static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["메모장"] = "notepad.exe", ["notepad"] = "notepad.exe",
            ["계산기"] = "calc.exe", ["calc"] = "calc.exe", ["calculator"] = "calc.exe",
            ["그림판"] = "mspaint.exe", ["paint"] = "mspaint.exe",
            ["탐색기"] = "explorer.exe", ["파일 탐색기"] = "explorer.exe", ["explorer"] = "explorer.exe",
            ["설정"] = "ms-settings:", ["settings"] = "ms-settings:",
            ["작업 관리자"] = "taskmgr.exe", ["작업관리자"] = "taskmgr.exe", ["taskmgr"] = "taskmgr.exe", ["task manager"] = "taskmgr.exe",
            ["터미널"] = "wt.exe", ["terminal"] = "wt.exe", ["윈도우 터미널"] = "wt.exe",
            ["cmd"] = "cmd.exe", ["명령 프롬프트"] = "cmd.exe", ["powershell"] = "powershell.exe", ["파워셸"] = "powershell.exe",
            ["크롬"] = "chrome.exe", ["chrome"] = "chrome.exe", ["구글 크롬"] = "chrome.exe",
            ["엣지"] = "msedge.exe", ["edge"] = "msedge.exe", ["브라우저"] = "https://", ["browser"] = "https://",
            ["카카오톡"] = "KakaoTalk.exe", ["카톡"] = "KakaoTalk.exe", ["kakaotalk"] = "KakaoTalk.exe",
            ["디스코드"] = "Discord.exe", ["discord"] = "Discord.exe",
            ["스팀"] = "steam.exe", ["steam"] = "steam.exe",
            ["스포티파이"] = "Spotify.exe", ["spotify"] = "Spotify.exe",
            ["vscode"] = "Code.exe", ["비주얼 스튜디오 코드"] = "Code.exe", ["코드"] = "Code.exe",
            ["워드"] = "WINWORD.EXE", ["엑셀"] = "EXCEL.EXE", ["파워포인트"] = "POWERPNT.EXE",
            ["제어판"] = "control.exe", ["control panel"] = "control.exe",
            ["스니핑"] = "ms-screenclip:", ["캡처 도구"] = "ms-screenclip:",
            ["카메라"] = "microsoft.windows.camera:", ["camera"] = "microsoft.windows.camera:",
        };

        public static string Resolve(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return null;
            return Map.TryGetValue(nameOrPath.Trim(), out var v) ? v : null;
        }

        /// <summary>프로세스 이름(확장자·경로 제거). 별칭이면 별칭의 exe 기준.</summary>
        public static string ProcessNameFor(string nameOrPath)
        {
            var r = Resolve(nameOrPath) ?? nameOrPath ?? "";
            var n = Path.GetFileNameWithoutExtension(r.Trim());
            return string.IsNullOrEmpty(n) ? r.Trim() : n;
        }

        public static bool IsAllowedTarget(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            var t = target.Trim();
            if (t.Contains(":") && !Path.IsPathRooted(t)) return true;  // URI 스킴(ms-settings:, https:, steam: …)
            var ext = Path.GetExtension(t).ToLowerInvariant();
            return ext == ".exe" || ext == ".lnk" || ext == ".bat" || ext == ".cmd" || ext == ".msc" || ext == "";
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/AppTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class AppTools
    {
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("launch_app", "app", (a, h, ct) => Task.FromResult(Launch(a.GetString("name_or_path"), a.GetString("args"), paths)));
            yield return new LambdaTool("close_app", "app", (a, h, ct) => Task.FromResult(Close(a.GetString("name"), a.GetBool("force"))),
                                        risk: a => a.GetBool("force") ? "force_kill" : null);
            yield return new LambdaTool("restart_app", "app", async (a, h, ct) =>
            {
                var name = a.GetString("name"); var path = FindProcessPath(name);
                var c = Close(name, false); await Task.Delay(1500, ct);
                return Launch(path ?? name, null, paths);
            });
            yield return new LambdaTool("list_processes", "app", async (a, h, ct) => await ListProcesses(a.GetString("sort", "cpu"), a.GetInt("top", 10), ct));
            yield return new LambdaTool("kill_process", "app", (a, h, ct) => Task.FromResult(Kill(a.GetString("name_or_pid"))), risk: _ => "force_kill");
            yield return new LambdaTool("is_running", "app", (a, h, ct) => Task.FromResult(ToolOutcome.Success(
                FindProcesses(a.GetString("name")).Any() ? $"running: {a.GetString("name")}" : $"not running: {a.GetString("name")}")));
        }

        public static ToolOutcome Launch(string nameOrPath, string args, JarvisPaths paths)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return ToolOutcome.Failure("missing name_or_path");
            string target = AppAliases.Resolve(nameOrPath);
            if (target == null)
            {
                var norm = paths.Normalize(nameOrPath);
                if (norm != null && (File.Exists(norm) || Directory.Exists(norm))) target = norm;
                else target = FindStartMenuShortcut(nameOrPath) ?? nameOrPath;   // 없으면 PATH/ShellExecute에 맡긴다
            }
            if (!AppAliases.IsAllowedTarget(target)) return ToolOutcome.Failure("not_allowed", "실행 파일(.exe/.lnk/.bat/.cmd)·URI만 실행할 수 있어요");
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
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs)),
        };

        public static string FindStartMenuShortcut(string name)
        {
            var key = name.Trim().ToLowerInvariant();
            foreach (var root in StartMenuRoots)
            {
                if (!Directory.Exists(root)) continue;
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

        public static IEnumerable<Process> FindProcesses(string name)
        {
            var pn = AppAliases.ProcessNameFor(name);
            if (string.IsNullOrEmpty(pn)) return Enumerable.Empty<Process>();
            Process[] all; try { all = Process.GetProcesses(); } catch { return Enumerable.Empty<Process>(); }
            var exact = all.Where(p => string.Equals(p.ProcessName, pn, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count > 0) return exact;
            // 창 제목으로도 찾는다("카카오톡" 창 등)
            var byTitle = Win32.ListWindows(pid => "").Where(w => w.Title.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).Select(w => w.Pid).Distinct().ToHashSet();
            return all.Where(p => byTitle.Contains(p.Id)).ToList();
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
                if (int.TryParse(nameOrPid, out int pid)) { Process.GetProcessById(pid).Kill(); return ToolOutcome.Success($"killed pid {pid}"); }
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
            await Task.Delay(500, ct);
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
```

`JarvisToolSet.CreateAll`: `list.AddRange(AppTools.Create(paths));`

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 앱·프로세스 도구`

---

### Task 3: 창 (`WindowQuery`·`WindowTools`)

**Files:** Create `Tools/WindowQuery.cs`, `Tools/WindowTools.cs`; Test `WindowQueryTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/WindowQueryTests.cs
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
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/WindowQuery.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class WindowQuery
    {
        public static List<Win32.WindowInfo> Live() => Win32.ListWindows(pid => { try { return Process.GetProcessById(pid).ProcessName; } catch { return ""; } });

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

        public static Win32.RECT ArrangeRect(Win32.RECT work, string action)
        {
            int w = work.W, h = work.H;
            switch (action)
            {
                case "left": return new Win32.RECT { Left = work.Left, Top = work.Top, Right = work.Left + w / 2, Bottom = work.Bottom };
                case "right": return new Win32.RECT { Left = work.Left + w / 2, Top = work.Top, Right = work.Right, Bottom = work.Bottom };
                case "center": { int cw = (int)(w * 0.6), ch = (int)(h * 0.7); int l = work.Left + (w - cw) / 2, t = work.Top + (h - ch) / 2; return new Win32.RECT { Left = l, Top = t, Right = l + cw, Bottom = t + ch }; }
                default: return work;
            }
        }

        public static List<Win32.RECT> SnapRects(Win32.RECT work, string layout, int count)
        {
            int cols = layout == "three_columns" ? 3 : 2;
            var list = new List<Win32.RECT>();
            int cw = work.W / cols;
            for (int i = 0; i < Math.Min(count, cols); i++)
                list.Add(new Win32.RECT { Left = work.Left + cw * i, Top = work.Top, Right = work.Left + cw * (i + 1), Bottom = work.Bottom });
            return list;
        }

        public static Win32.RECT WorkAreaOf(IntPtr hwnd, int monitorIndex)
        {
            var mons = Win32.ListMonitors();
            if (monitorIndex >= 1 && monitorIndex <= mons.Count) return mons[monitorIndex - 1].Work;
            var hm = Win32.MonitorFromWindow(hwnd, 2);
            foreach (var m in mons) if (m.Handle == hm) return m.Work;
            return mons.Count > 0 ? mons[0].Work : new Win32.RECT { Right = 1920, Bottom = 1040 };
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/WindowTools.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class WindowTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("list_windows", "window", (a, h, ct) => Task.FromResult(ToolOutcome.Success(WindowQuery.Format(WindowQuery.Live()))));
            yield return new LambdaTool("get_active_window", "window", (a, h, ct) =>
            {
                var fg = Win32.GetForegroundWindow();
                var w = WindowQuery.Live().Find(x => x.Handle == fg);
                return Task.FromResult(ToolOutcome.Success(w == null ? "(none)" : $"{w.Title} [{w.Process}]"));
            });
            yield return new LambdaTool("focus_window", "window", (a, h, ct) => Task.FromResult(With(a.GetString("title"), w => { Win32.Focus(w.Handle); return "focused: " + w.Title; })));
            yield return new LambdaTool("arrange_window", "window", (a, h, ct) => Task.FromResult(With(a.GetString("title"), w =>
            {
                var action = a.GetString("action", "restore");
                switch (action)
                {
                    case "minimize": Win32.ShowWindow(w.Handle, Win32.SW_MINIMIZE); break;
                    case "maximize": Win32.ShowWindow(w.Handle, Win32.SW_SHOWMAXIMIZED); break;
                    case "restore": case "fullscreen_off": Win32.ShowWindow(w.Handle, Win32.SW_RESTORE); break;
                    default: Win32.Place(w.Handle, WindowQuery.ArrangeRect(WindowQuery.WorkAreaOf(w.Handle, a.GetInt("monitor", 0)), action)); break;
                }
                return $"{action}: {w.Title}";
            })));
            yield return new LambdaTool("close_window", "window", (a, h, ct) => Task.FromResult(With(a.GetString("title"), w => { Win32.PostMessage(w.Handle, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); return "closed: " + w.Title; })));
            yield return new LambdaTool("set_always_on_top", "window", (a, h, ct) => Task.FromResult(With(a.GetString("title"), w =>
            {
                bool on = a.GetBool("on", true);
                Win32.SetWindowPos(w.Handle, on ? Win32.HWND_TOPMOST : Win32.HWND_NOTOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE);
                return (on ? "pinned: " : "unpinned: ") + w.Title;
            })));
            yield return new LambdaTool("show_desktop", "window", (a, h, ct) =>
            {
                // Win+D
                Win32.keybd_event(0x5B, 0, 0, UIntPtr.Zero); Win32.keybd_event(0x44, 0, 0, UIntPtr.Zero);
                Win32.keybd_event(0x44, 0, Win32.KEYEVENTF_KEYUP, UIntPtr.Zero); Win32.keybd_event(0x5B, 0, Win32.KEYEVENTF_KEYUP, UIntPtr.Zero);
                return Task.FromResult(ToolOutcome.Success("desktop shown"));
            });
            yield return new LambdaTool("snap_layout", "window", (a, h, ct) =>
            {
                var titles = a.GetStringList("titles"); var live = WindowQuery.Live();
                if (titles.Count == 0) return Task.FromResult(ToolOutcome.Failure("missing titles"));
                var first = WindowQuery.Match(live, titles[0]); if (first == null) return Task.FromResult(ToolOutcome.Failure("window_not_found", titles[0]));
                var rects = WindowQuery.SnapRects(WindowQuery.WorkAreaOf(first.Handle, 0), a.GetString("layout", "two_side_by_side"), titles.Count);
                int placed = 0;
                for (int i = 0; i < rects.Count; i++) { var w = WindowQuery.Match(live, titles[i]); if (w != null) { Win32.Place(w.Handle, rects[i]); placed++; } }
                return Task.FromResult(ToolOutcome.Success($"placed {placed}/{titles.Count}"));
            });
        }

        static ToolOutcome With(string title, Func<Win32.WindowInfo, string> act)
        {
            var w = WindowQuery.Match(WindowQuery.Live(), title);
            if (w == null) return ToolOutcome.Failure("window_not_found", $"'{title}' 창을 못 찾았어요 — list_windows로 확인");
            try { return ToolOutcome.Success(act(w)); } catch (Exception e) { return ToolOutcome.Failure("window_op_failed", e.Message); }
        }
    }
}
```

`JarvisToolSet`: `list.AddRange(WindowTools.Create());`

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 창 도구`

---

### Task 4: 시스템·디스플레이 (`CoreAudio`·`SystemTools`·`DisplayTools`)

**Files:** Create `Tools/Native/CoreAudio.cs`, `Tools/SystemTools.cs`, `Tools/DisplayTools.cs`; Test `SystemToolsTests.cs`(순수: 설정 페이지 별칭·전원 인자)

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/SystemToolsTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class SystemToolsTests
    {
        [TestCase("display", "ms-settings:display")]
        [TestCase("디스플레이", "ms-settings:display")]
        [TestCase("sound", "ms-settings:sound")]
        [TestCase("bluetooth", "ms-settings:bluetooth")]
        [TestCase("network", "ms-settings:network")]
        [TestCase("update", "ms-settings:windowsupdate")]
        [TestCase("apps", "ms-settings:appsfeatures")]
        [TestCase("privacy", "ms-settings:privacy")]
        [TestCase("night_light", "ms-settings:nightlight")]
        [TestCase("ms-settings:personalization", "ms-settings:personalization")]
        [TestCase("nope", null)]
        public void SettingsUri(string page, string expected) => Assert.AreEqual(expected, SystemTools.SettingsUri(page));

        [TestCase("shutdown", 0, "/s /t 0")]
        [TestCase("restart", 30, "/r /t 30")]
        [TestCase("sign_out", 0, "/l")]
        public void ShutdownArgs(string action, int delay, string expected) => Assert.AreEqual(expected, SystemTools.ShutdownArgs(action, delay));

        [Test]
        public void FormatBytes() { Assert.AreEqual("1.5 GB", SystemTools.Gb(1610612736L)); }
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/Native/CoreAudio.cs
using System;
using System.Runtime.InteropServices;

namespace OpenMascotAI.Jarvis.Tools.Native
{
    /// <summary>CoreAudio 최소 COM 인터롭 — 마스터 볼륨/음소거, 앱별 세션 볼륨.</summary>
    public static class CoreAudio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { int EnumAudioEndpoints(int f, int s, out IntPtr c); int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p); int GetChannelCount(out int n);
            int SetMasterVolumeLevel(float db, ref Guid ctx); int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
            int GetMasterVolumeLevel(out float db); int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(uint c, float db, ref Guid ctx); int SetChannelVolumeLevelScalar(uint c, float l, ref Guid ctx);
            int GetChannelVolumeLevel(uint c, out float db); int GetChannelVolumeLevelScalar(uint c, out float l);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }
        [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            int GetAudioSessionControl(IntPtr g, uint f, out IntPtr c); int GetSimpleAudioVolume(IntPtr g, uint f, out IntPtr v);
            int GetSessionEnumerator(out IAudioSessionEnumerator e);
        }
        [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator { int GetCount(out int n); int GetSession(int i, out IAudioSessionControl2 s); }
        [Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            int GetState(out int s); int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n); int SetDisplayName(string n, ref Guid c);
            int GetIconPath(out IntPtr p); int SetIconPath(string p, ref Guid c); int GetGroupingParam(out Guid g); int SetGroupingParam(ref Guid g, ref Guid c);
            int RegisterAudioSessionNotification(IntPtr n); int UnregisterAudioSessionNotification(IntPtr n);
            int GetSessionIdentifier(out IntPtr s); int GetSessionInstanceIdentifier(out IntPtr s); int GetProcessId(out uint pid);
            int IsSystemSoundsSession(); int SetDuckingPreference(bool o);
        }
        [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume { int SetMasterVolume(float l, ref Guid c); int GetMasterVolume(out float l); int SetMute(bool m, ref Guid c); int GetMute(out bool m); }

        static Guid IID_IAudioEndpointVolume = typeof(IAudioEndpointVolume).GUID;
        static Guid IID_IAudioSessionManager2 = typeof(IAudioSessionManager2).GUID;

        static IAudioEndpointVolume Endpoint()
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            en.GetDefaultAudioEndpoint(0, 1, out var dev);
            dev.Activate(ref IID_IAudioEndpointVolume, 23, IntPtr.Zero, out var o);
            return (IAudioEndpointVolume)o;
        }

        public static int GetMasterVolume() { Endpoint().GetMasterVolumeLevelScalar(out float l); return (int)Math.Round(l * 100); }
        public static bool GetMute() { Endpoint().GetMute(out bool m); return m; }
        public static void SetMasterVolume(int level) { var g = Guid.Empty; Endpoint().SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, level)) / 100f, ref g); }
        public static void SetMute(bool on) { var g = Guid.Empty; Endpoint().SetMute(on, ref g); }

        /// <summary>프로세스 이름(확장자 없음)으로 세션 볼륨 설정. 맞는 세션 수 반환.</summary>
        public static int SetAppVolume(string processName, int level, Func<int, string> pidToName)
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            en.GetDefaultAudioEndpoint(0, 1, out var dev);
            dev.Activate(ref IID_IAudioSessionManager2, 23, IntPtr.Zero, out var o);
            var mgr = (IAudioSessionManager2)o;
            mgr.GetSessionEnumerator(out var e); e.GetCount(out int n);
            int hit = 0; var g = Guid.Empty;
            for (int i = 0; i < n; i++)
            {
                e.GetSession(i, out var s); s.GetProcessId(out uint pid);
                if (pid == 0) continue;
                if (!string.Equals(pidToName((int)pid), processName, StringComparison.OrdinalIgnoreCase)) continue;
                var vol = (ISimpleAudioVolume)s;
                vol.SetMasterVolume(Math.Max(0, Math.Min(100, level)) / 100f, ref g); hit++;
            }
            return hit;
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class SystemTools
    {
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("set_volume", "system", (a, h, ct) => Try(() => { CoreAudio.SetMasterVolume(a.GetInt("level")); return $"volume {CoreAudio.GetMasterVolume()}"; }));
            yield return new LambdaTool("get_volume", "system", (a, h, ct) => Try(() => $"volume {CoreAudio.GetMasterVolume()}{(CoreAudio.GetMute() ? " (muted)" : "")}"));
            yield return new LambdaTool("set_mute", "system", (a, h, ct) => Try(() => { CoreAudio.SetMute(a.GetBool("on", true)); return a.GetBool("on", true) ? "muted" : "unmuted"; }));
            yield return new LambdaTool("set_app_volume", "system", (a, h, ct) => Try(() =>
            {
                int n = CoreAudio.SetAppVolume(AppAliases.ProcessNameFor(a.GetString("app")), a.GetInt("level"), pid => { try { return Process.GetProcessById(pid).ProcessName; } catch { return ""; } });
                return n > 0 ? $"set {n} session(s) of {a.GetString("app")} to {a.GetInt("level")}" : throw new InvalidOperationException($"'{a.GetString("app")}' 오디오 세션 없음(소리를 내고 있는 앱만 가능)");
            }));
            yield return new LambdaTool("power", "system", (a, h, ct) => Task.FromResult(Power(a.GetString("action"), a.GetInt("delay_sec", 0))),
                                        risk: a => a.GetString("action") == "lock" ? null : "power");
            yield return new LambdaTool("cancel_shutdown", "system", (a, h, ct) => Try(() => { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { CreateNoWindow = true, UseShellExecute = false }).WaitForExit(3000); return "shutdown cancelled"; }));
            yield return new LambdaTool("get_system_info", "system", (a, h, ct) => Task.FromResult(ToolOutcome.Success(SystemInfoText())), mainThread: true);
            yield return new LambdaTool("get_battery", "system", (a, h, ct) => Try(Battery));
            yield return new LambdaTool("empty_recycle_bin", "system", (a, h, ct) => Try(() => { int r = Win32.SHEmptyRecycleBin(IntPtr.Zero, null, 1 | 2 | 4); return r == 0 ? "recycle bin emptied" : "already empty or failed (hr " + r + ")"; }), risk: _ => "recycle");
            yield return new LambdaTool("open_settings_page", "system", (a, h, ct) =>
            {
                var uri = SettingsUri(a.GetString("page"));
                if (uri == null) return Task.FromResult(ToolOutcome.Failure("unknown_page", "display/sound/bluetooth/network/update/apps/privacy/night_light/… 또는 ms-settings: URI"));
                return Try(() => { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); return "opened " + uri; });
            });
            yield return new LambdaTool("toggle_dark_mode", "system", (a, h, ct) => Task.Run(() =>
            {
                int v = a.GetBool("on", true) ? 0 : 1;
                var r = PsRunner.Run($"$k='HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize'; Set-ItemProperty $k AppsUseLightTheme {v}; Set-ItemProperty $k SystemUsesLightTheme {v}", 15);
                return r.ExitCode == 0 ? ToolOutcome.Success(a.GetBool("on", true) ? "dark mode on" : "light mode on") : ToolOutcome.Failure("failed", r.Combined);
            }));
            yield return new LambdaTool("set_wallpaper", "system", (a, h, ct) =>
            {
                var p = paths.Normalize(a.GetString("path"));
                if (p == null || !File.Exists(p)) return Task.FromResult(ToolOutcome.Failure("file_not_found", a.GetString("path")));
                return Try(() => Win32.SystemParametersInfo(Win32.SPI_SETDESKWALLPAPER, 0, p, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE) ? "wallpaper set: " + p : throw new InvalidOperationException("SystemParametersInfo failed"));
            });
        }

        static Task<ToolOutcome> Try(Func<string> f)
        {
            try { return Task.FromResult(ToolOutcome.Success(f())); }
            catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); }
        }

        public static string SettingsUri(string page)
        {
            if (string.IsNullOrWhiteSpace(page)) return null;
            var p = page.Trim().ToLowerInvariant();
            if (p.StartsWith("ms-settings:")) return p;
            switch (p)
            {
                case "display": case "디스플레이": case "화면": return "ms-settings:display";
                case "sound": case "소리": case "사운드": return "ms-settings:sound";
                case "bluetooth": case "블루투스": return "ms-settings:bluetooth";
                case "network": case "네트워크": case "wifi": case "와이파이": return "ms-settings:network";
                case "update": case "업데이트": case "windows update": return "ms-settings:windowsupdate";
                case "apps": case "앱": return "ms-settings:appsfeatures";
                case "privacy": case "개인정보": return "ms-settings:privacy";
                case "night_light": case "야간 모드": case "nightlight": return "ms-settings:nightlight";
                case "personalization": case "개인 설정": case "배경": return "ms-settings:personalization";
                case "power": case "전원": case "절전": return "ms-settings:powersleep";
                case "storage": case "저장소": return "ms-settings:storagesense";
                case "notifications": case "알림": return "ms-settings:notifications";
                case "mouse": case "마우스": return "ms-settings:mousetouchpad";
                case "keyboard": case "키보드": return "ms-settings:typing";
                case "language": case "언어": return "ms-settings:regionlanguage";
                case "datetime": case "시간": case "날짜": return "ms-settings:dateandtime";
                case "about": case "정보": return "ms-settings:about";
                case "home": case "홈": return "ms-settings:";
                default: return null;
            }
        }

        public static string ShutdownArgs(string action, int delay)
        {
            switch (action) { case "shutdown": return $"/s /t {Math.Max(0, delay)}"; case "restart": return $"/r /t {Math.Max(0, delay)}"; case "sign_out": return "/l"; default: return null; }
        }

        static ToolOutcome Power(string action, int delay)
        {
            try
            {
                switch (action)
                {
                    case "lock": Win32.LockWorkStation(); return ToolOutcome.Success("locked");
                    case "sleep": Win32.SetSuspendState(false, false, false); return ToolOutcome.Success("sleeping");
                    case "hibernate": Win32.SetSuspendState(true, false, false); return ToolOutcome.Success("hibernating");
                    case "shutdown": case "restart": case "sign_out":
                        Process.Start(new ProcessStartInfo("shutdown.exe", ShutdownArgs(action, delay)) { CreateNoWindow = true, UseShellExecute = false });
                        return ToolOutcome.Success($"{action} in {delay}s (cancel_shutdown로 취소 가능)");
                    default: return ToolOutcome.Failure("unknown_action", action);
                }
            }
            catch (Exception e) { return ToolOutcome.Failure("failed", e.Message); }
        }

        public static string Gb(long bytes) => (bytes / 1073741824.0).ToString("0.#") + " GB";

        static string SystemInfoText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"CPU: {UnityEngine.SystemInfo.processorType} ({UnityEngine.SystemInfo.processorCount} threads)");
            sb.AppendLine($"RAM: {UnityEngine.SystemInfo.systemMemorySize} MB");
            sb.AppendLine($"GPU: {UnityEngine.SystemInfo.graphicsDeviceName} ({UnityEngine.SystemInfo.graphicsMemorySize} MB VRAM)");
            foreach (var d in DriveInfo.GetDrives()) { try { if (d.IsReady && d.DriveType == DriveType.Fixed) sb.AppendLine($"Disk {d.Name} {Gb(d.TotalFreeSpace)} free / {Gb(d.TotalSize)}"); } catch { } }
            sb.AppendLine($"Uptime: {TimeSpan.FromMilliseconds(Environment.TickCount64):d\\.hh\\:mm}");
            try { sb.AppendLine(Battery()); } catch { }
            sb.AppendLine($"OS: {UnityEngine.SystemInfo.operatingSystem}");
            return sb.ToString().TrimEnd();
        }

        static string Battery()
        {
            if (!Win32.GetSystemPowerStatus(out var s)) throw new InvalidOperationException("GetSystemPowerStatus failed");
            if (s.BatteryFlag == 128 || s.BatteryLifePercent == 255) return "Battery: none (desktop)";
            string ac = s.ACLineStatus == 1 ? "charging/AC" : "on battery";
            string left = s.BatteryLifeTime > 0 ? $", ~{s.BatteryLifeTime / 60} min left" : "";
            return $"Battery: {s.BatteryLifePercent}% ({ac}{left})";
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/DisplayTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class DisplayTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("set_brightness", "display", (a, h, ct) => Task.Run(() =>
            {
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                var r = PsRunner.Run($"(Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightnessMethods).WmiSetBrightness(1,{level})", 15);
                return r.ExitCode == 0 && !r.Combined.Contains("Exception") ? ToolOutcome.Success($"brightness {level}") : ToolOutcome.NotSupported("이 모니터는 밝기 제어를 지원하지 않아요(노트북/지원 모니터만)");
            }));
            yield return new LambdaTool("turn_off_display", "display", (a, h, ct) =>
            {
                Win32.SendMessage(Win32.HWND_BROADCAST, Win32.WM_SYSCOMMAND, new IntPtr(Win32.SC_MONITORPOWER), new IntPtr(2));
                return Task.FromResult(ToolOutcome.Success("display off"));
            });
            yield return new LambdaTool("set_night_light", "display", (a, h, ct) =>
            {
                // 야간 모드 상태는 레지스트리 blob이라 안전한 토글이 없다 — 설정 페이지를 열어 준다(스펙 §4.4)
                try { Process.Start(new ProcessStartInfo("ms-settings:nightlight") { UseShellExecute = true }); } catch { }
                return Task.FromResult(ToolOutcome.NotSupported("야간 모드는 직접 토글할 수 없어 설정 페이지를 열었어요"));
            });
            yield return new LambdaTool("list_monitors", "display", (a, h, ct) =>
            {
                var sb = new StringBuilder(); int i = 1;
                foreach (var m in Win32.ListMonitors()) sb.AppendLine($"{i++}. {m.Device.TrimStart('\\', '.')} {m.Bounds.W}x{m.Bounds.H}{(m.Primary ? " (primary)" : "")}");
                return Task.FromResult(ToolOutcome.Success(sb.ToString().TrimEnd()));
            });
        }
    }
}
```

`JarvisToolSet`: `list.AddRange(SystemTools.Create(paths)); list.AddRange(DisplayTools.Create());`

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 시스템·디스플레이 도구(CoreAudio·전원·설정 페이지·밝기)`

---

### Task 5: 파일·폴더 (`FileTools`) — 임시 폴더 실측 테스트

**Files:** Create `Tools/FileTools.cs`; Test `FileToolsTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/FileToolsTests.cs
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class FileToolsTests
    {
        string _dir; JarvisPaths _paths; Dictionary<string, IJarvisTool> _tools;
        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-ft-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);   // 바탕화면 = 임시 폴더 → 상대경로가 여기로 온다
            _tools = new Dictionary<string, IJarvisTool>(); foreach (var t in FileTools.Create(_paths)) _tools[t.Name] = t;
        }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }
        ToolOutcome Run(string name, string json) => _tools[name].RunAsync(new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json)), null, CancellationToken.None).Result;

        [Test]
        public void Write_Read_Append_Info_Rename_Copy_Move_Zip_Unzip_List_Find()
        {
            Assert.IsTrue(Run("write_text_file", "{\"path\":\"a.txt\",\"text\":\"hello\"}").Ok);
            Assert.AreEqual("hello", Run("read_text_file", "{\"path\":\"a.txt\"}").Output);
            Assert.IsTrue(Run("write_text_file", "{\"path\":\"a.txt\",\"text\":\" world\",\"append\":true}").Ok);
            Assert.AreEqual("hello world", Run("read_text_file", "{\"path\":\"a.txt\"}").Output);
            StringAssert.Contains("11 B", Run("get_file_info", "{\"path\":\"a.txt\"}").Output);
            Assert.IsTrue(Run("create_folder", "{\"path\":\"sub\"}").Ok);
            Assert.IsTrue(Run("rename", "{\"path\":\"a.txt\",\"new_name\":\"b.txt\"}").Ok);
            Assert.IsTrue(Run("copy", "{\"src\":\"b.txt\",\"dst\":\"sub\\\\c.txt\"}").Ok);
            Assert.IsTrue(Run("move", "{\"src\":\"b.txt\",\"dst\":\"sub\\\\d.txt\"}").Ok);
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "b.txt")));
            Assert.IsTrue(Run("zip", "{\"paths\":[\"sub\"],\"dst\":\"sub.zip\"}").Ok);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "sub.zip")));
            Assert.IsTrue(Run("unzip", "{\"src\":\"sub.zip\",\"dst\":\"out\"}").Ok);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "out", "c.txt")));
            var ls = Run("list_dir", "{\"path\":\"sub\"}").Output;
            StringAssert.Contains("c.txt", ls); StringAssert.Contains("d.txt", ls);
            var f = Run("find_files", "{\"pattern\":\"*.txt\",\"root\":\"" + _dir.Replace("\\", "\\\\") + "\"}").Output;
            StringAssert.Contains("c.txt", f);
        }

        [Test]
        public void Overwrite_RiskGroup_OnlyWhenTargetExists()
        {
            var w = _tools["write_text_file"];
            Assert.IsNull(w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "new.txt", ["text"] = "x" })));
            File.WriteAllText(Path.Combine(_dir, "ex.txt"), "x");
            Assert.AreEqual("file_overwrite", w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "ex.txt", ["text"] = "y" })));
            Assert.IsNull(w.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["path"] = "ex.txt", ["text"] = "y", ["append"] = true })));
            var cp = _tools["copy"];
            Assert.AreEqual("file_overwrite", cp.RiskGroup(new ToolArgs(new Dictionary<string, object> { ["src"] = "ex.txt", ["dst"] = "ex.txt" })));
            Assert.AreEqual("recycle", _tools["move_to_recycle_bin"].RiskGroup(new ToolArgs(new Dictionary<string, object>())));
        }

        [Test]
        public void ReadText_RejectsBinaryAndLimits()
        {
            File.WriteAllBytes(Path.Combine(_dir, "bin.exe"), new byte[] { 1, 2, 3 });
            Assert.IsFalse(Run("read_text_file", "{\"path\":\"bin.exe\"}").Ok);
            File.WriteAllText(Path.Combine(_dir, "big.txt"), new string('x', 10000));
            Assert.AreEqual(4000, Run("read_text_file", "{\"path\":\"big.txt\"}").Output.Length);
            Assert.AreEqual(100, Run("read_text_file", "{\"path\":\"big.txt\",\"max_chars\":100}").Output.Length);
        }

        [Test]
        public void MissingPath_Fails()
        {
            Assert.AreEqual("file_not_found", Run("read_text_file", "{\"path\":\"nope.txt\"}").Error);
            Assert.AreEqual("not_found", Run("open_path", "{\"path\":\"nope\"}").Error);
        }
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/FileTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class FileTools
    {
        static readonly string[] TextExt = { ".txt", ".md", ".json", ".csv", ".log", ".xml", ".yaml", ".yml", ".ini", ".cfg", ".py", ".cs", ".js", ".ts", ".html", ".css", ".bat", ".ps1", ".sql" };

        public static IEnumerable<IJarvisTool> Create(JarvisPaths P)
        {
            yield return new LambdaTool("open_path", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); return ToolOutcome.Success("opened " + p);
            }));
            yield return new LambdaTool("open_with", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var app = AppAliases.Resolve(a.GetString("app")) ?? a.GetString("app");
                Process.Start(new ProcessStartInfo(app, "\"" + p + "\"") { UseShellExecute = true }); return ToolOutcome.Success($"opened {p} with {app}");
            }));
            yield return new LambdaTool("list_dir", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                var pat = a.GetString("pattern", "*"); var sb = new StringBuilder(); int n = 0;
                foreach (var d in Directory.EnumerateDirectories(p)) { sb.AppendLine("[dir] " + Path.GetFileName(d)); if (++n >= 200) break; }
                foreach (var f in Directory.EnumerateFiles(p, pat)) { var fi = new FileInfo(f); sb.AppendLine($"{fi.Name} ({Size(fi.Length)}, {fi.LastWriteTime:yyyy-MM-dd})"); if (++n >= 200) break; }
                return ToolOutcome.Success(sb.Length == 0 ? "(empty)" : sb.ToString().TrimEnd());
            }));
            yield return new LambdaTool("find_files", "file", (a, h, ct) => Do(() =>
            {
                var pat = a.GetString("pattern"); if (string.IsNullOrWhiteSpace(pat)) return ToolOutcome.Failure("missing pattern");
                if (!pat.Contains("*") && !pat.Contains("?")) pat = "*" + pat + "*";
                int max = Math.Max(1, Math.Min(50, a.GetInt("max", 50)));
                var roots = a.Has("root") ? new[] { P.Normalize(a.GetString("root")) } : new[] { P.KnownFolder("desktop"), P.KnownFolder("documents"), P.KnownFolder("downloads") };
                var sb = new StringBuilder(); int n = 0;
                foreach (var root in roots)
                {
                    if (root == null || !Directory.Exists(root)) continue;
                    foreach (var f in SafeEnumerate(root, pat)) { sb.AppendLine(f); if (++n >= max) break; }
                    if (n >= max) break;
                }
                return ToolOutcome.Success(n == 0 ? "(no match)" : sb.ToString().TrimEnd());
            }));
            yield return new LambdaTool("get_file_info", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                if (File.Exists(p)) { var fi = new FileInfo(p); return ToolOutcome.Success($"{fi.Name}: {Size(fi.Length)}, modified {fi.LastWriteTime:yyyy-MM-dd HH:mm}, created {fi.CreationTime:yyyy-MM-dd}, type {fi.Extension}"); }
                if (Directory.Exists(p)) { var di = new DirectoryInfo(p); return ToolOutcome.Success($"{di.Name}: folder, {di.GetFiles().Length} files, {di.GetDirectories().Length} folders, modified {di.LastWriteTime:yyyy-MM-dd}"); }
                return ToolOutcome.Failure("not_found", p);
            }));
            yield return new LambdaTool("read_text_file", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p)) return ToolOutcome.Failure("file_not_found", p);
                if (!TextExt.Contains(Path.GetExtension(p).ToLowerInvariant())) return ToolOutcome.Failure("not_text", "텍스트 파일만 읽을 수 있어요");
                int max = Math.Max(1, Math.Min(4000, a.GetInt("max_chars", 4000)));
                var s = File.ReadAllText(p); return ToolOutcome.Success(s.Length <= max ? s : s.Substring(0, max));
            }));
            yield return new LambdaTool("write_text_file", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); Directory.CreateDirectory(Path.GetDirectoryName(p) ?? P.Desktop);
                if (a.GetBool("append")) File.AppendAllText(p, a.GetString("text", "")); else File.WriteAllText(p, a.GetString("text", ""));
                return ToolOutcome.Success("written " + p);
            }), risk: a => !a.GetBool("append") && Exists(P, a.GetString("path")) ? "file_overwrite" : null);
            yield return new LambdaTool("create_folder", "file", (a, h, ct) => Do(() => { var p = Need(P, a, "path"); Directory.CreateDirectory(p); return ToolOutcome.Success("created " + p); }));
            yield return new LambdaTool("rename", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var dst = Path.Combine(Path.GetDirectoryName(p), a.GetString("new_name"));
                if (File.Exists(p)) File.Move(p, dst); else if (Directory.Exists(p)) Directory.Move(p, dst); else return ToolOutcome.Failure("not_found", p);
                return ToolOutcome.Success($"renamed to {dst}");
            }));
            yield return new LambdaTool("copy", "file", (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); File.Copy(s, d, true); }
                else if (Directory.Exists(s)) CopyDir(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"copied to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? "file_overwrite" : null);
            yield return new LambdaTool("move", "file", (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); if (File.Exists(d)) File.Delete(d); File.Move(s, d); }
                else if (Directory.Exists(s)) Directory.Move(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"moved to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? "file_overwrite" : null);
            yield return new LambdaTool("move_to_recycle_bin", "file", (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                return Win32.MoveToRecycleBin(p) ? ToolOutcome.Success("recycled " + p) : ToolOutcome.Failure("recycle_failed", p);
            }), risk: _ => "recycle");
            yield return new LambdaTool("zip", "file", (a, h, ct) => Do(() =>
            {
                var dst = Need(P, a, "dst"); if (!dst.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) dst += ".zip";
                if (File.Exists(dst)) File.Delete(dst);
                using var z = ZipFile.Open(dst, ZipArchiveMode.Create); int n = 0;
                foreach (var raw in a.GetStringList("paths"))
                {
                    var p = P.Normalize(raw);
                    if (File.Exists(p)) { z.CreateEntryFromFile(p, Path.GetFileName(p)); n++; }
                    else if (Directory.Exists(p)) foreach (var f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories)) { z.CreateEntryFromFile(f, Path.GetRelativePath(Path.GetDirectoryName(p), f)); n++; }
                }
                return ToolOutcome.Success($"zipped {n} files → {dst}");
            }));
            yield return new LambdaTool("unzip", "file", (a, h, ct) => Do(() =>
            {
                var src = Need(P, a, "src"); if (!File.Exists(src)) return ToolOutcome.Failure("not_found", src);
                var dst = a.Has("dst") ? P.Normalize(a.GetString("dst")) : Path.Combine(Path.GetDirectoryName(src), Path.GetFileNameWithoutExtension(src));
                ZipFile.ExtractToDirectory(src, dst, true); return ToolOutcome.Success("extracted to " + dst);
            }));
            yield return new LambdaTool("recent_files", "file", (a, h, ct) => Do(() =>
            {
                var recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                var items = new DirectoryInfo(recent).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(Math.Max(1, Math.Min(50, a.GetInt("max", 20))));
                return ToolOutcome.Success(string.Join("\n", items.Select(f => $"{Path.GetFileNameWithoutExtension(f.Name)} ({f.LastWriteTime:MM-dd HH:mm})")));
            }));
        }

        static ToolOutcome Outcome(Func<ToolOutcome> f) { try { return f(); } catch (Exception e) { return ToolOutcome.Failure("io_error", e.Message); } }
        static Task<ToolOutcome> Do(Func<ToolOutcome> f) => Task.FromResult(Outcome(f));
        static string Need(JarvisPaths P, ToolArgs a, string key) => P.Normalize(a.GetString(key)) ?? throw new ArgumentException("missing " + key);
        static bool Exists(JarvisPaths P, string raw) { var p = P.Normalize(raw); return p != null && (File.Exists(p) || Directory.Exists(p)); }
        public static string Size(long b) => b < 1024 ? b + " B" : b < 1048576 ? (b / 1024.0).ToString("0.#") + " KB" : b < 1073741824 ? (b / 1048576.0).ToString("0.#") + " MB" : (b / 1073741824.0).ToString("0.##") + " GB";
        static IEnumerable<string> SafeEnumerate(string root, string pat)
        {
            var stack = new Stack<string>(); stack.Push(root);
            while (stack.Count > 0)
            {
                var d = stack.Pop(); IEnumerable<string> files = Array.Empty<string>(), dirs = Array.Empty<string>();
                try { files = Directory.EnumerateFiles(d, pat); dirs = Directory.EnumerateDirectories(d); } catch { }
                foreach (var f in files) yield return f;
                foreach (var s in dirs) stack.Push(s);
            }
        }
        static void CopyDir(string s, string d)
        {
            Directory.CreateDirectory(d);
            foreach (var f in Directory.GetFiles(s)) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), true);
            foreach (var sub in Directory.GetDirectories(s)) CopyDir(sub, Path.Combine(d, Path.GetFileName(sub)));
        }
    }
}
```

`JarvisToolSet`: `list.AddRange(FileTools.Create(paths));`

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 파일·폴더 도구`

---

### Task 6: 웹·셸·미디어·입력 (`WebTools`·`ShellTools`·`MediaTools`·`HotkeyParser`·`InputTools`)

**Files:** Create `Tools/WebTools.cs`, `Tools/ShellTools.cs`, `Tools/MediaTools.cs`, `Tools/HotkeyParser.cs`, `Tools/InputTools.cs`; Test `WebToolsTests.cs`, `HotkeyParserTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/WebToolsTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class WebToolsTests
    {
        [TestCase("google", "rtx 5090", "https://www.google.com/search?q=rtx%205090")]
        [TestCase("naver", "날씨", "https://search.naver.com/search.naver?query=%EB%82%A0%EC%94%A8")]
        [TestCase("youtube", "lofi", "https://www.youtube.com/results?search_query=lofi")]
        [TestCase("bing", "x", "https://www.bing.com/search?q=x")]
        [TestCase("duckduckgo", "x", "https://duckduckgo.com/?q=x")]
        [TestCase(null, "x", "https://www.google.com/search?q=x")]
        public void SearchUrl(string engine, string q, string expected) => Assert.AreEqual(expected, WebTools.SearchUrl(engine, q));

        [TestCase("youtube", "https://www.youtube.com/")]
        [TestCase("유튜브", "https://www.youtube.com/")]
        [TestCase("gmail", "https://mail.google.com/")]
        [TestCase("깃허브", "https://github.com/")]
        [TestCase("네이버", "https://www.naver.com/")]
        [TestCase("chatgpt", "https://chatgpt.com/")]
        [TestCase("없는사이트", null)]
        public void SiteUrl(string alias, string expected) => Assert.AreEqual(expected, WebTools.SiteUrl(alias));

        [TestCase("naver.com", "https://naver.com")]
        [TestCase("https://x.y/z", "https://x.y/z")]
        [TestCase("file:///C:/a", null)]
        [TestCase("javascript:alert(1)", null)]
        public void NormalizeUrl(string input, string expected) => Assert.AreEqual(expected, WebTools.NormalizeUrl(input));
    }
}
```

```csharp
// Assets/Tests/EditMode/Jarvis/HotkeyParserTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class HotkeyParserTests
    {
        [Test]
        public void Parse_Combos()
        {
            CollectionAssert.AreEqual(new byte[] { 0x11, 0x10, 0x53 }, HotkeyParser.Parse("ctrl+shift+s"));
            CollectionAssert.AreEqual(new byte[] { 0x12, 0x73 }, HotkeyParser.Parse("alt+f4"));
            CollectionAssert.AreEqual(new byte[] { 0x5B, 0x44 }, HotkeyParser.Parse("win+d"));
            CollectionAssert.AreEqual(new byte[] { 0x0D }, HotkeyParser.Parse("enter"));
            CollectionAssert.AreEqual(new byte[] { 0x1B }, HotkeyParser.Parse("esc"));
            CollectionAssert.AreEqual(new byte[] { 0x11, 0x56 }, HotkeyParser.Parse("Ctrl + V"));
            CollectionAssert.AreEqual(new byte[] { 0x2E }, HotkeyParser.Parse("delete"));
        }

        [Test]
        public void Parse_Unknown_ReturnsNull()
        {
            Assert.IsNull(HotkeyParser.Parse("ctrl+뭐시기"));
            Assert.IsNull(HotkeyParser.Parse(""));
        }
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/WebTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class WebTools
    {
        static readonly Dictionary<string, string> Sites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["youtube"] = "https://www.youtube.com/", ["유튜브"] = "https://www.youtube.com/",
            ["netflix"] = "https://www.netflix.com/", ["넷플릭스"] = "https://www.netflix.com/",
            ["gmail"] = "https://mail.google.com/", ["지메일"] = "https://mail.google.com/",
            ["github"] = "https://github.com/", ["깃허브"] = "https://github.com/",
            ["naver"] = "https://www.naver.com/", ["네이버"] = "https://www.naver.com/",
            ["google"] = "https://www.google.com/", ["구글"] = "https://www.google.com/",
            ["chatgpt"] = "https://chatgpt.com/", ["챗gpt"] = "https://chatgpt.com/",
            ["claude"] = "https://claude.ai/", ["클로드"] = "https://claude.ai/",
            ["twitch"] = "https://www.twitch.tv/", ["트위치"] = "https://www.twitch.tv/",
            ["reddit"] = "https://www.reddit.com/", ["x"] = "https://x.com/", ["트위터"] = "https://x.com/", ["twitter"] = "https://x.com/",
            ["instagram"] = "https://www.instagram.com/", ["인스타"] = "https://www.instagram.com/", ["인스타그램"] = "https://www.instagram.com/",
            ["steam"] = "https://store.steampowered.com/", ["스팀"] = "https://store.steampowered.com/",
            ["wikipedia"] = "https://ko.wikipedia.org/", ["위키"] = "https://ko.wikipedia.org/", ["위키백과"] = "https://ko.wikipedia.org/",
            ["maps"] = "https://map.naver.com/", ["지도"] = "https://map.naver.com/", ["google maps"] = "https://maps.google.com/",
            ["papago"] = "https://papago.naver.com/", ["파파고"] = "https://papago.naver.com/", ["translate"] = "https://translate.google.com/", ["번역"] = "https://translate.google.com/",
            ["coupang"] = "https://www.coupang.com/", ["쿠팡"] = "https://www.coupang.com/",
        };

        public static string SiteUrl(string alias) => alias != null && Sites.TryGetValue(alias.Trim(), out var u) ? u : null;

        public static string SearchUrl(string engine, string query)
        {
            var q = Uri.EscapeDataString(query ?? "");
            switch ((engine ?? "google").ToLowerInvariant())
            {
                case "naver": return "https://search.naver.com/search.naver?query=" + q;
                case "youtube": return "https://www.youtube.com/results?search_query=" + q;
                case "bing": return "https://www.bing.com/search?q=" + q;
                case "duckduckgo": return "https://duckduckgo.com/?q=" + q;
                default: return "https://www.google.com/search?q=" + q;
            }
        }

        public static string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            var u = url.Trim();
            if (!u.Contains("://")) u = "https://" + u;
            if (!(u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))) return null;
            return Uri.TryCreate(u, UriKind.Absolute, out _) ? u : null;
        }

        static Task<ToolOutcome> Open(string url)
        {
            if (url == null) return Task.FromResult(ToolOutcome.Failure("bad_url"));
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); return Task.FromResult(ToolOutcome.Success("opened " + url)); }
            catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("open_failed", e.Message)); }
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("open_url", "web", (a, h, ct) => Open(NormalizeUrl(a.GetString("url"))));
            yield return new LambdaTool("web_search_open", "web", (a, h, ct) => Open(SearchUrl(a.GetString("engine"), a.GetString("query"))));
            yield return new LambdaTool("open_site", "web", (a, h, ct) => { var u = SiteUrl(a.GetString("alias")); return u == null ? Task.FromResult(ToolOutcome.Failure("unknown_site", "open_url로 주소를 직접 여세요")) : Open(u); });
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/ShellTools.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class ShellTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("run_powershell", "shell", (a, h, ct) => Task.Run(() =>
            {
                var r = PsRunner.Run(a.GetString("script", ""), Math.Max(1, Math.Min(300, a.GetInt("timeout", 30))));
                if (r.TimedOut) return ToolOutcome.Failure("timeout", r.Stdout);
                return r.ExitCode == 0 ? ToolOutcome.Success(r.Combined.Length == 0 ? "(no output)" : r.Combined) : ToolOutcome.Failure("exit " + r.ExitCode, r.Combined);
            }), risk: _ => "powershell");
            yield return new LambdaTool("run_command", "shell", (a, h, ct) => Task.Run(() =>
            {
                var r = PsRunner.RunCmd(a.GetString("cmd", ""), 30);
                if (r.TimedOut) return ToolOutcome.Failure("timeout", r.Stdout);
                return r.ExitCode == 0 ? ToolOutcome.Success(r.Combined.Length == 0 ? "(no output)" : r.Combined) : ToolOutcome.Failure("exit " + r.ExitCode, r.Combined);
            }), risk: _ => "powershell");
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/MediaTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class MediaTools
    {
        const string NowPlayingScript = @"
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | ? { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
Function Await($WinRtTask, $ResultType) { $asTask = $asTaskGeneric.MakeGenericMethod($ResultType); $netTask = $asTask.Invoke($null, @($WinRtTask)); $netTask.Wait(-1) | Out-Null; $netTask.Result }
[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType = WindowsRuntime] | Out-Null
$mgr = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
$s = $mgr.GetCurrentSession(); if ($s -eq $null) { 'NONE'; exit }
$p = Await ($s.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
'{0} | {1} | {2} | {3}' -f $p.Title, $p.Artist, $s.SourceAppUserModelId, $s.GetPlaybackInfo().PlaybackStatus";

        public static IEnumerable<IJarvisTool> Create(JarvisPaths P)
        {
            yield return new LambdaTool("media_control", "media", (a, h, ct) =>
            {
                byte vk; switch (a.GetString("action")) { case "next": vk = Win32.VK_MEDIA_NEXT; break; case "prev": vk = Win32.VK_MEDIA_PREV; break; case "stop": vk = Win32.VK_MEDIA_STOP; break; default: vk = Win32.VK_MEDIA_PLAY_PAUSE; break; }
                Win32.Tap(vk); return Task.FromResult(ToolOutcome.Success("sent " + a.GetString("action", "play_pause")));
            });
            yield return new LambdaTool("get_now_playing", "media", (a, h, ct) => Task.Run(() =>
            {
                var r = PsRunner.Run(NowPlayingScript, 20);
                var o = r.Stdout.Trim();
                if (r.ExitCode != 0 || o.Length == 0) return ToolOutcome.NotSupported("재생 정보를 읽지 못했어요");
                return o == "NONE" ? ToolOutcome.Success("nothing playing") : ToolOutcome.Success(o);
            }));
            yield return new LambdaTool("play_file", "media", (a, h, ct) =>
            {
                var p = P.Normalize(a.GetString("path"));
                if (p == null || !System.IO.File.Exists(p)) return Task.FromResult(ToolOutcome.Failure("file_not_found", a.GetString("path")));
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); return Task.FromResult(ToolOutcome.Success("playing " + p)); }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); }
            });
            yield return new LambdaTool("open_camera", "media", (a, h, ct) => Launch("microsoft.windows.camera:"));
            yield return new LambdaTool("open_sound_mixer", "media", (a, h, ct) => Launch("ms-settings:apps-volume"));
        }

        static Task<ToolOutcome> Launch(string uri)
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); return Task.FromResult(ToolOutcome.Success("opened " + uri)); }
            catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); }
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/HotkeyParser.cs
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>"ctrl+shift+s" → VK 배열(누르는 순서). 모르는 키가 있으면 null.</summary>
    public static class HotkeyParser
    {
        static readonly Dictionary<string, byte> Named = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
        {
            ["ctrl"] = 0x11, ["control"] = 0x11, ["shift"] = 0x10, ["alt"] = 0x12, ["win"] = 0x5B, ["windows"] = 0x5B, ["cmd"] = 0x5B,
            ["enter"] = 0x0D, ["return"] = 0x0D, ["esc"] = 0x1B, ["escape"] = 0x1B, ["tab"] = 0x09, ["space"] = 0x20, ["backspace"] = 0x08,
            ["delete"] = 0x2E, ["del"] = 0x2E, ["insert"] = 0x2D, ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["pagedown"] = 0x22,
            ["up"] = 0x26, ["down"] = 0x28, ["left"] = 0x25, ["right"] = 0x27, ["printscreen"] = 0x2C, ["capslock"] = 0x14,
            ["volumeup"] = 0xAF, ["volumedown"] = 0xAE, ["mute"] = 0xAD, ["playpause"] = 0xB3,
        };

        public static byte[] Parse(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return null;
            var list = new List<byte>();
            foreach (var raw in combo.Split('+'))
            {
                var k = raw.Trim().ToLowerInvariant();
                if (k.Length == 0) return null;
                if (Named.TryGetValue(k, out var vk)) { list.Add(vk); continue; }
                if (k.Length >= 2 && k[0] == 'f' && int.TryParse(k.Substring(1), out int fn) && fn >= 1 && fn <= 24) { list.Add((byte)(0x6F + fn)); continue; }
                if (k.Length == 1) { char c = char.ToUpperInvariant(k[0]); if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) { list.Add((byte)c); continue; } }
                return null;
            }
            return list.Count == 0 ? null : list.ToArray();
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/InputTools.cs
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class InputTools
    {
        static bool FocusIfNamed(string window)
        {
            if (string.IsNullOrWhiteSpace(window)) return true;
            var w = WindowQuery.Match(WindowQuery.Live(), window); if (w == null) return false;
            Win32.Focus(w.Handle); Thread.Sleep(150); return true;
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("type_text", "input", (a, h, ct) => Task.Run(() =>
            {
                if (!FocusIfNamed(a.GetString("window"))) return ToolOutcome.Failure("window_not_found", a.GetString("window"));
                Win32.TypeUnicode(a.GetString("text", "")); return ToolOutcome.Success($"typed {a.GetString("text", "").Length} chars");
            }), risk: _ => "input");
            yield return new LambdaTool("send_hotkey", "input", (a, h, ct) => Task.Run(() =>
            {
                var keys = HotkeyParser.Parse(a.GetString("keys")); if (keys == null) return ToolOutcome.Failure("bad_keys", "예: ctrl+s, alt+f4, win+d");
                if (!FocusIfNamed(a.GetString("window"))) return ToolOutcome.Failure("window_not_found", a.GetString("window"));
                foreach (var k in keys) Win32.keybd_event(k, 0, 0, UIntPtr.Zero);
                for (int i = keys.Length - 1; i >= 0; i--) Win32.keybd_event(keys[i], 0, Win32.KEYEVENTF_KEYUP, UIntPtr.Zero);
                return ToolOutcome.Success("sent " + a.GetString("keys"));
            }), risk: _ => "input");
            yield return new LambdaTool("press_key", "input", (a, h, ct) => Task.Run(() =>
            {
                var keys = HotkeyParser.Parse(a.GetString("key")); if (keys == null || keys.Length != 1) return ToolOutcome.Failure("bad_key");
                Win32.Tap(keys[0]); return ToolOutcome.Success("pressed " + a.GetString("key"));
            }), risk: _ => "input");
        }
    }
}
```

`JarvisToolSet`: `list.AddRange(WebTools.Create()); list.AddRange(ShellTools.Create()); list.AddRange(MediaTools.Create(paths)); list.AddRange(InputTools.Create());`

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 웹·셸·미디어·입력 도구`

---

### Task 7: 타이머·클립보드·메모 (`TimerStore`·`TimerTools`·`ClipboardTools`·`NotesStore`·`NotesTools`) + `IJarvisHost` 클립보드

**Files:** Create `Tools/TimerStore.cs`, `Tools/TimerTools.cs`, `Tools/ClipboardTools.cs`, `Tools/NotesStore.cs`, `Tools/NotesTools.cs`; Modify `Jarvis/IJarvisHost.cs`(+`string ClipboardGet(); void ClipboardSet(string)`), `JarvisHost/JarvisHost.cs`(구현 + 타이머 틱), 테스트 `FakeHost` 갱신; Test `TimerStoreTests.cs`, `NotesStoreTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/TimerStoreTests.cs
using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class TimerStoreTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-timers-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

        [Test]
        public void Add_Persist_Load_Due_Cancel()
        {
            var now = new DateTime(2026, 8, 22, 10, 0, 0);
            var s = new TimerStore(_file);
            var t1 = s.AddTimer(600, "라면", now);
            var t2 = s.AddAlarm("09:30", "회의", now);       // 오늘 09:30은 지났으니 내일
            var t3 = s.AddReminder("2026-08-23 08:00", "약", now);
            Assert.AreEqual(now.AddMinutes(10), t1.Due);
            Assert.AreEqual(new DateTime(2026, 8, 23, 9, 30, 0), t2.Due);
            Assert.AreEqual(3, s.Entries.Count);
            Assert.AreEqual(0, s.PopDue(now.AddMinutes(9)).Count);
            var due = s.PopDue(now.AddMinutes(10));
            Assert.AreEqual(1, due.Count); Assert.AreEqual("라면", due[0].Label);
            Assert.AreEqual(2, s.Entries.Count);

            var s2 = new TimerStore(_file);   // 디스크에서 복원
            Assert.AreEqual(2, s2.Entries.Count);
            Assert.IsTrue(s2.Cancel("회의")); Assert.IsFalse(s2.Cancel("없음"));
            Assert.IsTrue(s2.Cancel(t3.Id));
            Assert.AreEqual(0, s2.Entries.Count);
        }

        [Test]
        public void Alarm_BadTime_Throws() => Assert.Throws<ArgumentException>(() => new TimerStore(_file).AddAlarm("25:99", "x", DateTime.Now));

        [Test]
        public void Format_List()
        {
            var s = new TimerStore(_file); var now = new DateTime(2026, 8, 22, 10, 0, 0);
            s.AddTimer(90, "계란", now);
            StringAssert.Contains("계란", s.Format(now)); StringAssert.Contains("1분 30초", s.Format(now));
        }
    }
}
```

```csharp
// Assets/Tests/EditMode/Jarvis/NotesStoreTests.cs
using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class NotesStoreTests
    {
        string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "jarvis-notes-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        [Test]
        public void Notes_CRUD_And_Search_And_Trash()
        {
            var s = new NotesStore(_dir);
            var n1 = s.AddNote("장보기: 우유, 계란", "장보기");
            var n2 = s.AddNote("회의는 3시", null);
            Assert.AreEqual(2, s.Notes.Count);
            Assert.AreEqual("회의는 3시", n2.Title, "제목 없으면 첫 줄");
            var hits = s.Search("우유", 10); Assert.AreEqual(1, hits.Count); Assert.AreEqual(n1.Id, hits[0].Id);
            Assert.IsTrue(s.DeleteNote(n1.Id));
            Assert.AreEqual(1, s.Notes.Count);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "notes_trash.json")));
            var s2 = new NotesStore(_dir); Assert.AreEqual(1, s2.Notes.Count);
            StringAssert.Contains("회의는 3시", s2.FormatList());
        }

        [Test]
        public void Todos()
        {
            var s = new NotesStore(_dir);
            var t = s.AddTodo("세탁기 돌리기");
            Assert.IsFalse(t.Done);
            Assert.IsTrue(s.CompleteTodo(t.Id));
            Assert.IsTrue(new NotesStore(_dir).Todos[0].Done);
            StringAssert.Contains("[x] 세탁기 돌리기", s.FormatTodos());
        }
    }
}
```

- [ ] **Step 2: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/TimerStore.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    public sealed class TimerEntry { public string Id; public string Kind; public string Label; public DateTime Due; }

    /// <summary>타이머·알람·리마인더 영속 저장(JSON, JarvisJson). 만료 판정은 호스트 틱(PopDue)이 한다.</summary>
    public sealed class TimerStore
    {
        readonly string _file; readonly List<TimerEntry> _entries = new List<TimerEntry>();
        public IReadOnlyList<TimerEntry> Entries => _entries;
        public TimerStore(string file) { _file = file; Load(); }

        public TimerEntry AddTimer(int seconds, string label, DateTime now) => Add("timer", string.IsNullOrWhiteSpace(label) ? "타이머" : label, now.AddSeconds(Math.Max(1, seconds)));
        public TimerEntry AddAlarm(string hhmm, string label, DateTime now)
        {
            if (!DateTime.TryParseExact((hhmm ?? "").Trim(), new[] { "HH:mm", "H:mm", "HHmm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) throw new ArgumentException("time must be HH:MM");
            var due = new DateTime(now.Year, now.Month, now.Day, t.Hour, t.Minute, 0); if (due <= now) due = due.AddDays(1);
            return Add("alarm", string.IsNullOrWhiteSpace(label) ? "알람" : label, due);
        }
        public TimerEntry AddReminder(string datetime, string text, DateTime now)
        {
            if (!DateTime.TryParseExact((datetime ?? "").Trim(), new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-ddTHH:mm", "MM-dd HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var due)) throw new ArgumentException("datetime must be YYYY-MM-DD HH:MM");
            if (due.Year == 1) due = new DateTime(now.Year, due.Month, due.Day, due.Hour, due.Minute, 0);
            return Add("reminder", string.IsNullOrWhiteSpace(text) ? "리마인더" : text, due);
        }
        TimerEntry Add(string kind, string label, DateTime due)
        {
            var e = new TimerEntry { Id = Guid.NewGuid().ToString("N").Substring(0, 6), Kind = kind, Label = label, Due = due };
            _entries.Add(e); Save(); return e;
        }
        public List<TimerEntry> PopDue(DateTime now)
        {
            var due = _entries.FindAll(e => e.Due <= now);
            if (due.Count > 0) { _entries.RemoveAll(e => e.Due <= now); Save(); }
            return due;
        }
        public bool Cancel(string idOrLabel)
        {
            int n = _entries.RemoveAll(e => e.Id == idOrLabel || string.Equals(e.Label, idOrLabel, StringComparison.OrdinalIgnoreCase));
            if (n > 0) Save(); return n > 0;
        }
        public string Format(DateTime now)
        {
            if (_entries.Count == 0) return "(no timers)";
            var sb = new StringBuilder();
            foreach (var e in _entries) sb.AppendLine($"[{e.Id}] {e.Kind} '{e.Label}' — {Remaining(e.Due - now)} 남음 ({e.Due:MM-dd HH:mm})");
            return sb.ToString().TrimEnd();
        }
        public static string Remaining(TimeSpan t)
        {
            if (t.TotalSeconds < 0) t = TimeSpan.Zero;
            if (t.TotalHours >= 24) return $"{(int)t.TotalDays}일 {t.Hours}시간";
            if (t.TotalMinutes >= 60) return $"{(int)t.TotalHours}시간 {t.Minutes}분";
            if (t.TotalSeconds >= 60) return $"{(int)t.TotalMinutes}분 {t.Seconds}초";
            return $"{(int)t.TotalSeconds}초";
        }
        void Save()
        {
            var list = new List<object>();
            foreach (var e in _entries) list.Add(new Dictionary<string, object> { ["id"] = e.Id, ["kind"] = e.Kind, ["label"] = e.Label, ["due"] = e.Due.ToString("o") });
            try { Directory.CreateDirectory(Path.GetDirectoryName(_file)); File.WriteAllText(_file, JarvisJson.Write(list)); } catch { }
        }
        void Load()
        {
            try
            {
                if (!File.Exists(_file)) return;
                if (!(JarvisJson.Parse(File.ReadAllText(_file)) is List<object> list)) return;
                foreach (var o in list)
                    if (o is Dictionary<string, object> d && DateTime.TryParse(d["due"] as string, null, DateTimeStyles.RoundtripKind, out var due))
                        _entries.Add(new TimerEntry { Id = d["id"] as string, Kind = d["kind"] as string, Label = d["label"] as string, Due = due });
            }
            catch { }
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/TimerTools.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class TimerTools
    {
        /// <summary>호스트가 매 프레임 Tick을 부른다(JarvisHost.Update, 내부에서 1초 간격). 만료 항목은 토스트 + 캐릭터 발화.</summary>
        public sealed class Service
        {
            public readonly TimerStore Store; float _acc;
            public Service(string dataDir) { Store = new TimerStore(Path.Combine(dataDir, "timers.json")); }
            public void Tick(float dt, IJarvisHost host)
            {
                _acc += dt; if (_acc < 1f) return; _acc = 0;
                foreach (var e in Store.PopDue(DateTime.Now)) { host.ShowToast("OpenMascotAI", $"{e.Label} 시간이에요"); host.AnnounceTimer(e.Label); }
            }
        }

        public static IEnumerable<IJarvisTool> Create(Func<Service> svc)
        {
            yield return new LambdaTool("set_timer", "timer", (a, h, ct) => Do(() => { var e = svc().Store.AddTimer(a.GetInt("seconds", 60), a.GetString("label"), DateTime.Now); return $"timer [{e.Id}] '{e.Label}' at {e.Due:HH:mm:ss}"; }));
            yield return new LambdaTool("set_alarm", "timer", (a, h, ct) => Do(() => { var e = svc().Store.AddAlarm(a.GetString("time"), a.GetString("label"), DateTime.Now); return $"alarm [{e.Id}] '{e.Label}' at {e.Due:MM-dd HH:mm}"; }));
            yield return new LambdaTool("add_reminder", "timer", (a, h, ct) => Do(() => { var e = svc().Store.AddReminder(a.GetString("datetime"), a.GetString("text"), DateTime.Now); return $"reminder [{e.Id}] '{e.Label}' at {e.Due:yyyy-MM-dd HH:mm}"; }));
            yield return new LambdaTool("list_timers", "timer", (a, h, ct) => Do(() => svc().Store.Format(DateTime.Now)));
            yield return new LambdaTool("cancel_timer", "timer", (a, h, ct) => Do(() => svc().Store.Cancel(a.GetString("id_or_label")) ? "cancelled" : throw new ArgumentException("not found")));
            yield return new LambdaTool("notify", "timer", (a, h, ct) => { h.ShowToast(a.GetString("title", "OpenMascotAI"), a.GetString("text", "")); return Task.FromResult(ToolOutcome.Success("notified")); }, mainThread: true);
            yield return new LambdaTool("get_datetime", "timer", (a, h, ct) => Do(() => DateTime.Now.ToString("yyyy-MM-dd (ddd) HH:mm:ss", new System.Globalization.CultureInfo("ko-KR"))));
        }
        static Task<ToolOutcome> Do(Func<string> f) { try { return Task.FromResult(ToolOutcome.Success(f())); } catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); } }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/ClipboardTools.cs
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class ClipboardTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("get_clipboard_text", "clipboard", (a, h, ct) => { var s = h.ClipboardGet(); return Task.FromResult(ToolOutcome.Success(string.IsNullOrEmpty(s) ? "(empty or non-text)" : s)); }, mainThread: true);
            yield return new LambdaTool("set_clipboard_text", "clipboard", (a, h, ct) => { h.ClipboardSet(a.GetString("text", "")); return Task.FromResult(ToolOutcome.Success("copied " + a.GetString("text", "").Length + " chars")); }, mainThread: true);
            yield return new LambdaTool("clipboard_history", "clipboard", (a, h, ct) => Task.FromResult(ToolOutcome.NotSupported("클립보드 기록(Win+V)은 아직 읽을 수 없어요")));
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/NotesStore.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    public sealed class Note { public string Id; public string Title; public string Text; public DateTime Created; }
    public sealed class Todo { public string Id; public string Text; public bool Done; public DateTime Created; }

    /// <summary>메모/할 일 영속(notes.json·todos.json·notes_trash.json, JarvisJson).</summary>
    public sealed class NotesStore
    {
        readonly string _dir; readonly List<Note> _notes = new List<Note>(); readonly List<Todo> _todos = new List<Todo>();
        public IReadOnlyList<Note> Notes => _notes; public IReadOnlyList<Todo> Todos => _todos;
        public NotesStore(string dir) { _dir = dir; Directory.CreateDirectory(dir); Load(); }

        public Note AddNote(string text, string title)
        {
            var t = string.IsNullOrWhiteSpace(title) ? FirstLine(text) : title.Trim();
            var n = new Note { Id = NewId(), Title = t, Text = text ?? "", Created = DateTime.Now }; _notes.Insert(0, n); SaveNotes(); return n;
        }
        public List<Note> Search(string query, int max)
        {
            var r = new List<Note>(); foreach (var n in _notes) { if (string.IsNullOrWhiteSpace(query) || n.Text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || n.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) { r.Add(n); if (r.Count >= max) break; } }
            return r;
        }
        public bool DeleteNote(string id)
        {
            var n = _notes.Find(x => x.Id == id); if (n == null) return false;
            _notes.Remove(n); SaveNotes();
            var trashFile = Path.Combine(_dir, "notes_trash.json"); var trash = LoadList(trashFile); trash.Insert(0, NoteToDict(n)); WriteList(trashFile, trash);
            return true;
        }
        public Todo AddTodo(string text) { var t = new Todo { Id = NewId(), Text = text ?? "", Created = DateTime.Now }; _todos.Add(t); SaveTodos(); return t; }
        public bool CompleteTodo(string id) { var t = _todos.Find(x => x.Id == id); if (t == null) return false; t.Done = true; SaveTodos(); return true; }
        public string FormatList() { if (_notes.Count == 0) return "(no notes)"; var sb = new StringBuilder(); foreach (var n in _notes) sb.AppendLine($"[{n.Id}] {n.Title} ({n.Created:MM-dd HH:mm})"); return sb.ToString().TrimEnd(); }
        public string FormatNotes(List<Note> list) { if (list.Count == 0) return "(no match)"; var sb = new StringBuilder(); foreach (var n in list) sb.AppendLine($"[{n.Id}] {n.Title}\n{n.Text}\n"); return sb.ToString().TrimEnd(); }
        public string FormatTodos() { if (_todos.Count == 0) return "(no todos)"; var sb = new StringBuilder(); foreach (var t in _todos) sb.AppendLine($"[{t.Id}] [{(t.Done ? "x" : " ")}] {t.Text}"); return sb.ToString().TrimEnd(); }

        static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 6);
        static string FirstLine(string text) { var l = (text ?? "").Split('\n')[0].Trim(); return l.Length > 40 ? l.Substring(0, 40) : (l.Length == 0 ? "메모" : l); }
        static Dictionary<string, object> NoteToDict(Note n) => new Dictionary<string, object> { ["id"] = n.Id, ["title"] = n.Title, ["text"] = n.Text, ["created"] = n.Created.ToString("o") };
        void SaveNotes() { var l = new List<object>(); foreach (var n in _notes) l.Add(NoteToDict(n)); WriteList(Path.Combine(_dir, "notes.json"), l); }
        void SaveTodos() { var l = new List<object>(); foreach (var t in _todos) l.Add(new Dictionary<string, object> { ["id"] = t.Id, ["text"] = t.Text, ["done"] = t.Done, ["created"] = t.Created.ToString("o") }); WriteList(Path.Combine(_dir, "todos.json"), l); }
        static void WriteList(string file, List<object> l) { try { File.WriteAllText(file, JarvisJson.Write(l)); } catch { } }
        static List<object> LoadList(string file) { try { if (File.Exists(file) && JarvisJson.Parse(File.ReadAllText(file)) is List<object> l) return l; } catch { } return new List<object>(); }
        void Load()
        {
            foreach (var o in LoadList(Path.Combine(_dir, "notes.json"))) if (o is Dictionary<string, object> d) _notes.Add(new Note { Id = d["id"] as string, Title = d["title"] as string, Text = d["text"] as string, Created = DateTime.TryParse(d["created"] as string, out var c) ? c : DateTime.Now });
            foreach (var o in LoadList(Path.Combine(_dir, "todos.json"))) if (o is Dictionary<string, object> d) _todos.Add(new Todo { Id = d["id"] as string, Text = d["text"] as string, Done = d["done"] is bool b && b, Created = DateTime.TryParse(d["created"] as string, out var c) ? c : DateTime.Now });
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/NotesTools.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class NotesTools
    {
        public static IEnumerable<IJarvisTool> Create(Func<NotesStore> store)
        {
            yield return new LambdaTool("take_note", "notes", (a, h, ct) => Do(() => { var n = store().AddNote(a.GetString("text", ""), a.GetString("title")); return $"saved note [{n.Id}] {n.Title}"; }));
            yield return new LambdaTool("read_notes", "notes", (a, h, ct) => Do(() => store().FormatNotes(store().Search(a.GetString("query"), Math.Max(1, Math.Min(20, a.GetInt("max", 5)))))));
            yield return new LambdaTool("list_notes", "notes", (a, h, ct) => Do(() => store().FormatList()));
            yield return new LambdaTool("delete_note", "notes", (a, h, ct) => Do(() => store().DeleteNote(a.GetString("id")) ? "deleted (moved to trash)" : throw new ArgumentException("note not found")), risk: _ => "recycle");
            yield return new LambdaTool("add_todo", "notes", (a, h, ct) => Do(() => { var t = store().AddTodo(a.GetString("text", "")); return $"added todo [{t.Id}] {t.Text}"; }));
            yield return new LambdaTool("list_todos", "notes", (a, h, ct) => Do(() => store().FormatTodos()));
            yield return new LambdaTool("complete_todo", "notes", (a, h, ct) => Do(() => store().CompleteTodo(a.GetString("id")) ? "done" : throw new ArgumentException("todo not found")));
        }
        static Task<ToolOutcome> Do(Func<string> f) { try { return Task.FromResult(ToolOutcome.Success(f())); } catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); } }
    }
}
```

`IJarvisHost`에 추가:
```csharp
        /// <summary>클립보드 텍스트(메인스레드 — GUIUtility.systemCopyBuffer).</summary>
        string ClipboardGet();
        void ClipboardSet(string text);
```
`JarvisHost`: `public string ClipboardGet() => GUIUtility.systemCopyBuffer; public void ClipboardSet(string t) => GUIUtility.systemCopyBuffer = t ?? "";` + 필드 `Tools.TimerTools.Service _timers; Tools.NotesStore _notes;` + `Bind`에서 `_timers = new Tools.TimerTools.Service(_dataDir); _notes = new Tools.NotesStore(Path.Combine(_dataDir, "Notes"));` + `Update`에서 `_timers?.Tick(Time.unscaledDeltaTime, this);` + `JarvisToolSet.CreateAll` 시그니처 확장 `CreateAll(JarvisPaths paths, Func<TimerTools.Service> timers, Func<NotesStore> notes)` → `list.AddRange(TimerTools.Create(timers)); list.AddRange(ClipboardTools.Create()); list.AddRange(NotesTools.Create(notes));` (호스트는 `CreateAll(JarvisPaths.Default(), () => _timers, () => _notes)`). 테스트의 `FakeHost`에 `public string Clip = ""; public string ClipboardGet() => Clip; public void ClipboardSet(string t) => Clip = t;` 추가.

- [ ] **Step 3: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 타이머·클립보드·메모 도구(영속 저장소·호스트 틱)`

---

### Task 8: 화면·마스코트·네트워크 (`ScreenTools`·`SelfTools`·`NetworkTools`) + 호스트 확장(캡처 업로드·풍선·마스코트 제어)

**Files:** Create `Tools/ScreenTools.cs`, `Tools/SelfTools.cs`, `Tools/NetworkTools.cs`; Modify `Jarvis/IJarvisHost.cs`(+`Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct)`), `JarvisHost/JarvisHost.cs`, `Server/ServerClient.Jarvis.cs`(+`UploadImage`), `Windows/TrayIconService.cs`(+`ShowBalloon`); Test `NetworkToolsTests.cs`(순수 포맷), `FakeHost` 갱신

- [ ] **Step 1: 실패하는 테스트**

```csharp
// Assets/Tests/EditMode/Jarvis/NetworkToolsTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class NetworkToolsTests
    {
        [Test]
        public void ParseSsid_FromNetshOutput()
        {
            var sample = "    Name : Wi-Fi\r\n    State : connected\r\n    SSID : MyHome5G\r\n    Signal : 88%\r\n";
            Assert.AreEqual("MyHome5G", NetworkTools.ParseNetsh(sample, "SSID"));
            Assert.AreEqual("88%", NetworkTools.ParseNetsh(sample, "Signal"));
            Assert.IsNull(NetworkTools.ParseNetsh(sample, "Nope"));
        }

        [Test]
        public void Status_ReturnsSomething()
        {
            var s = NetworkTools.StatusText();
            StringAssert.Contains("internet:", s);
        }
    }
}
```

- [ ] **Step 2: 도구 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/ScreenTools.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class ScreenTools
    {
        public static IEnumerable<IJarvisTool> Create(JarvisPaths P)
        {
            // 결과 output = image_id — 서버가 다음 LLM 호출에 첨부한다(플랜 ① chat.py)
            yield return new LambdaTool("capture_screen", "screen", async (a, h, ct) =>
            {
                var id = await h.CaptureScreenToImageIdAsync(a.GetInt("monitor", 0), a.GetString("window"), ct);
                return id == null ? ToolOutcome.Failure("capture_failed", "화면을 캡처/업로드하지 못했어요") : ToolOutcome.Success(id);
            });
            yield return new LambdaTool("save_screenshot", "screen", async (a, h, ct) =>
            {
                var jpeg = await h.CaptureScreenJpegAsync(0, null, ct);
                if (jpeg == null) return ToolOutcome.Failure("capture_failed");
                var path = a.Has("path") ? P.Normalize(a.GetString("path"))
                    : Path.Combine(P.KnownFolder("pictures") ?? P.Desktop, "Screenshots", $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.jpg");
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, jpeg);
                return ToolOutcome.Success("saved " + path);
            });
            yield return new LambdaTool("ocr_active_window", "screen", (a, h, ct) => Task.FromResult(ToolOutcome.NotSupported("OCR은 아직 지원하지 않아요 — capture_screen으로 화면을 보고 설명할 수 있어요")));
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/SelfTools.cs
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class SelfTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("mascot", "self", (a, h, ct) =>
            {
                var r = h.MascotCommand(a.GetString("action"), a.GetString("value"));
                return Task.FromResult(r == null ? ToolOutcome.NotSupported($"'{a.GetString("action")}'은 아직 못 해요") : ToolOutcome.Success(r));
            }, mainThread: true);
            yield return new LambdaTool("mascot_status", "self", (a, h, ct) => Task.FromResult(ToolOutcome.Success(h.MascotStatus())), mainThread: true);
        }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/Tools/NetworkTools.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public static class NetworkTools
    {
        public static string ParseNetsh(string output, string key)
        {
            var m = Regex.Match(output ?? "", @"^\s*" + Regex.Escape(key) + @"\s*:\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        public static string StatusText()
        {
            var sb = new StringBuilder();
            bool up = NetworkInterface.GetIsNetworkAvailable();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                string ip = "";
                foreach (var a in ni.GetIPProperties().UnicastAddresses) if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) ip = a.Address.ToString();
                sb.AppendLine($"{ni.Name} ({ni.NetworkInterfaceType}) {ip}");
            }
            try { var r = PsRunner.RunCmd("netsh wlan show interfaces", 8); var ssid = ParseNetsh(r.Stdout, "SSID"); if (ssid != null) sb.AppendLine($"Wi-Fi SSID: {ssid} signal {ParseNetsh(r.Stdout, "Signal")}"); } catch { }
            bool internet = false;
            try { using var p = new Ping(); internet = p.Send("1.1.1.1", 1500).Status == IPStatus.Success; } catch { }
            sb.AppendLine($"network: {(up ? "up" : "down")}, internet: {(internet ? "reachable" : "unreachable")}");
            return sb.ToString().TrimEnd();
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("get_network_status", "network", (a, h, ct) => Task.Run(() => ToolOutcome.Success(StatusText())));
            yield return new LambdaTool("toggle_wifi", "network", (a, h, ct) => Task.Run(() =>
            {
                bool on = a.GetBool("on", true);
                var r = PsRunner.RunCmd($"netsh interface set interface \"Wi-Fi\" admin={(on ? "enable" : "disable")}", 15);
                return r.ExitCode == 0 ? ToolOutcome.Success("wifi " + (on ? "on" : "off")) : ToolOutcome.Failure("failed", "관리자 권한이 필요할 수 있어요: " + r.Combined);
            }), risk: _ => "power");
            yield return new LambdaTool("toggle_bluetooth", "network", (a, h, ct) => Task.Run(() =>
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
                return ToolOutcome.NotSupported("블루투스는 직접 토글할 수 없어 설정 페이지를 열었어요");
            }), risk: _ => "power");
            yield return new LambdaTool("ping", "network", (a, h, ct) => Task.Run(() =>
            {
                var host = a.GetString("host", "1.1.1.1"); long sum = 0; int ok = 0;
                try { using var p = new Ping(); for (int i = 0; i < 4; i++) { var r = p.Send(host, 2000); if (r.Status == IPStatus.Success) { ok++; sum += r.RoundtripTime; } } }
                catch (Exception e) { return ToolOutcome.Failure("ping_failed", e.Message); }
                return ToolOutcome.Success(ok == 0 ? $"{host}: no reply" : $"{host}: {ok}/4 replies, avg {sum / ok} ms");
            }));
            yield return new LambdaTool("speed_test_open", "network", (a, h, ct) =>
            {
                try { Process.Start(new ProcessStartInfo("https://fast.com/") { UseShellExecute = true }); return Task.FromResult(ToolOutcome.Success("opened fast.com")); }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("failed", e.Message)); }
            });
        }
    }
}
```

`JarvisToolSet`: `list.AddRange(ScreenTools.Create(paths)); list.AddRange(SelfTools.Create()); list.AddRange(NetworkTools.Create());`

- [ ] **Step 3: `IJarvisHost` 확장 + 호스트 구현**

`IJarvisHost`에 추가: `Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct);` (FakeHost: `Task.FromResult<byte[]>(null)`).

`TrayIconService`에 추가(NOTIFYICONDATA의 szInfo/szInfoTitle 사용, NIF_INFO=0x10, NIIF_INFO=1):
```csharp
        /// <summary>트레이 풍선 알림(자비스 notify/타이머). 미설치(에디터)면 로그만.</summary>
        public void ShowBalloon(string title, string text)
        {
            if (!Installed) { Debug.Log($"[Tray] balloon: {title} — {text}"); return; }
            var d = _data;
            d.uFlags |= 0x10; d.szInfoTitle = (title ?? "").Length > 63 ? title.Substring(0, 63) : title ?? "";
            d.szInfo = (text ?? "").Length > 255 ? text.Substring(0, 255) : text ?? ""; d.dwInfoFlags = 1;
            Shell_NotifyIcon(NimModify, ref d);
        }
```

`ServerClient.Jarvis.cs`에 추가:
```csharp
        /// <summary>JPEG 바이트를 /upload/image에 올리고 image_id(실패 시 null)를 콜백 — 자비스 capture_screen.</summary>
        public void UploadImage(byte[] jpeg, System.Action<string> done) => StartCoroutine(CoUploadImage(jpeg, done));

        private System.Collections.IEnumerator CoUploadImage(byte[] jpeg, System.Action<string> done)
        {
            var form = new UnityEngine.WWWForm();
            form.AddBinaryData("file", jpeg, "jarvis.jpg", "image/jpeg");
            using var www = UnityEngine.Networking.UnityWebRequest.Post(uploadImageUrl, form);
            www.timeout = requestTimeout;
            yield return www.SendWebRequest();
            string id = null;
            if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                var res = UnityEngine.JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                if (res is { ok: true }) id = res.image_id;
            }
            done?.Invoke(id);
        }
```

`JarvisHost`에 구현 교체/추가:
```csharp
        public Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct)
            => RunOnMainAsync(() =>
            {
                Texture2D tex = null;
                try
                {
                    if (!string.IsNullOrEmpty(windowTitle))
                    {
                        var w = OpenMascotAI.Jarvis.Tools.WindowQuery.Match(OpenMascotAI.Jarvis.Tools.WindowQuery.Live(), windowTitle);
                        if (w != null) tex = OpenMascotAI.Capture.DesktopCapture.CaptureRegion(w.Rect.Left, w.Rect.Top, w.Rect.W, w.Rect.H);
                    }
                    else if (monitor >= 2)
                    {
                        var mons = OpenMascotAI.Jarvis.Tools.Native.Win32.ListMonitors();
                        if (monitor <= mons.Count) { var b = mons[monitor - 1].Bounds; tex = OpenMascotAI.Capture.DesktopCapture.CaptureRegion(b.Left, b.Top, b.W, b.H); }
                    }
                    if (tex == null) tex = OpenMascotAI.Capture.DesktopCapture.CaptureFullPrimaryDisplay();
                    if (tex == null) return null;
                    // 업로드/LLM 입력용 축소(긴 변 1280) — 관찰 경로와 같은 정신(토큰·전송 절약)
                    var scaled = Downscale(tex, 1280);
                    var jpeg = scaled.EncodeToJPG(80);
                    if (scaled != tex) Destroy(scaled);
                    return jpeg;
                }
                finally { if (tex != null) Destroy(tex); }
            });

        static Texture2D Downscale(Texture2D src, int maxSide)
        {
            int w = src.width, h = src.height; if (Mathf.Max(w, h) <= maxSide) return src;
            float k = (float)maxSide / Mathf.Max(w, h); int nw = Mathf.RoundToInt(w * k), nh = Mathf.RoundToInt(h * k);
            var rt = RenderTexture.GetTemporary(nw, nh); Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var dst = new Texture2D(nw, nh, TextureFormat.RGB24, false); dst.ReadPixels(new Rect(0, 0, nw, nh), 0, 0); dst.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); return dst;
        }

        public async Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            var jpeg = await CaptureScreenJpegAsync(monitor, windowTitle, ct);
            if (jpeg == null || _server == null) return null;
            var tcs = new TaskCompletionSource<string>();
            _main.Enqueue(() => _server.UploadImage(jpeg, id => tcs.TrySetResult(id)));
            return await tcs.Task;
        }

        public void ShowToast(string title, string text)
        {
            var tray = GetComponent<OpenMascotAI.Windows.TrayIconService>() ?? FindFirstObjectByType<OpenMascotAI.Windows.TrayIconService>();
            if (tray != null) tray.ShowBalloon(title, text); else Debug.Log($"[JarvisHost] toast: {title} — {text}");
        }

        public string MascotCommand(string action, string value)
        {
            var gm = GameManager.Instance; if (gm == null) return null;
            switch (action)
            {
                case "open_settings": gm.SettingController?.OnSettings(); return "settings opened";
                case "open_tab":
                    if (System.Enum.TryParse<UISettingEnums.TabsEnum>(value ?? "", true, out var tab)) { gm.SettingController?.OpenAtTab((int)tab); return "opened tab " + tab; }
                    return "unknown tab: " + value + " (Live2D/Graphic/Server/Voice/Etc/Lock/Password/Guide/About/Reset/Update/Debug/Jarvis)";
                case "open_log": gm.LogController?.OnLogs(); return "log opened";
                case "toggle_observe":
                    { bool want = (value ?? "").ToLowerInvariant() is "on" or "true"; if (RuntimeState.IsRealTalk != want) gm.SettingController?.OnClickRealTalk(); return "observe " + (RuntimeState.IsRealTalk ? "on" : "off"); }
                case "toggle_think":
                    { bool want = (value ?? "").ToLowerInvariant() is "on" or "true"; if (RuntimeState.IsThink != want) gm.ToggleManager?.IsThink(); return "think " + (RuntimeState.IsThink ? "on" : "off"); }
                case "hide": if (gm.TransparentApp != null) OpenMascotAI.Jarvis.Tools.Native.Win32.ShowWindow(gm.TransparentApp.HWnd, OpenMascotAI.Jarvis.Tools.Native.Win32.SW_HIDE); return "hidden (트레이 '설정'으로 다시 보이기)";
                case "show": if (gm.TransparentApp != null) OpenMascotAI.Jarvis.Tools.Native.Win32.ShowWindow(gm.TransparentApp.HWnd, OpenMascotAI.Jarvis.Tools.Native.Win32.SW_SHOW); return "shown";
                case "set_character":
                    {
                        var host = gm.CharacterHost; if (host == null || host.Library == null) return "no character host";
                        foreach (var e in host.Library.Scan())
                            if (string.Equals(e.Id, value, System.StringComparison.OrdinalIgnoreCase) || string.Equals(e.DisplayName, value, System.StringComparison.OrdinalIgnoreCase))
                            { host.SwitchTo(e.Id, (ok, err) => Log($"[JARVIS] set_character {e.Id} → {(ok ? "ok" : err)}")); return "switching to " + e.DisplayName; }
                        return "character not found: " + value;
                    }
                default: return null;   // move_to·set_tts_volume 등 — 미지원
            }
        }

        public string MascotStatus()
        {
            var gm = GameManager.Instance;
            return $"observe(realtalk): {(RuntimeState.IsRealTalk ? "on" : "off")}, think: {(RuntimeState.IsThink ? "on" : "off")}, " +
                   $"character: {gm?.CharacterHost?.Current?.Id ?? "?"}, server: {(_server != null && _server.IsOpen ? "connected" : "disconnected")}, " +
                   $"jarvis tools: {Registry.Count}";
        }
```
(`UISettingEnums`·`RuntimeState`·`GameManager` using 추가: `using OpenMascotAI.GUI; using OpenMascotAI.Settings;`. `mascot` 도구의 서버 카탈로그 enum에 `toggle_think`가 없고 `toggle_tts`/`set_tts_volume`이 있다 — **플랜 ① Task 1의 `mascot` enum을 `["open_settings","open_tab","toggle_observe","toggle_think","hide","show","move_to","set_character","open_log"]`로 맞춘다**(서버 `tests/ai/test_jarvis_tools.py`에는 영향 없음).)

- [ ] **Step 4: 컴파일 + 테스트 + 커밋** `feat(client): 자비스 화면·마스코트·네트워크 도구 + 호스트(캡처 업로드·풍선·마스코트 제어)`

---

### Task 9: 빌드 · PlayMode 체크리스트 · 모델 실측

- [ ] **Step 1: 전체 검증**
  - 배치 컴파일 0 에러, EditMode 전체(신규 ≈ 80건 포함) PASS, `PlayerBuild.Win64` 성공.
  - 서버 `venv\Scripts\python -m pytest tests -q` PASS(플랜 ① mascot enum 수정 포함).

- [ ] **Step 2: PlayMode 체크리스트(사용자 실측, 자비스 ON)**
  1. "메모장 켜줘" → 메모장 실행, 캐릭터 보고. "메모장 닫아" → 닫힘.
  2. "크롬 창 왼쪽으로 붙여" → 배치. "지금 열린 창 뭐 있어?" → 목록 발화.
  3. "볼륨 30으로" → 볼륨 바 확인. "음소거" / "음소거 해제".
  4. "바탕화면에 test.txt 만들고 안녕이라고 써줘" → 파일 생성. 같은 요청 반복 → 덮어쓰기 확인 패널.
  5. "test.txt 휴지통으로" → 확인 → 휴지통 이동.
  6. "유튜브 열어줘", "네이버에서 날씨 검색 띄워줘".
  7. "10초 타이머" → 10초 뒤 풍선 + 캐릭터 발화(대화 중이면 끝난 뒤).
  8. "지금 화면에 뭐 떠 있어?" → capture_screen → 설명(비전 모델 필요).
  9. "클립보드 내용 메모해 둬" → 메모 저장; "메모 보여줘".
  10. "컴퓨터 잠가" → 확인 → 잠금.
  11. 셸 OFF 상태에서 "powershell로 프로세스 목록 뽑아줘" → 도구 없음(모델이 다른 도구나 거절). 셸 ON → 확인창에 스크립트 전문 → 실행.
  12. 설정 탭에서 "파일" 허용 OFF → "파일 찾아줘"에 도구를 시도하지 않음.
  13. 로그창 `[JARVIS]` 라인·설정 탭 기록 확인. 앱 재시작 후 타이머/메모가 남아 있음.

- [ ] **Step 3: 모델 실측(스펙 §8)** — Qwen3 27B·Gemma4 27B 각각 도구 발화 20·일반 대화 20·애매한 10으로 오호출/미호출/인자 오류/툴콜 마크업 절단 여부를 표로 기록 → `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md` 부록에 추가하고, 필요하면 `JARVIS_SYSTEM_ADDENDUM`·도구 설명 문구를 조정(서버 플랜 ① 테스트 유지).

---

## 이 플랜에서 `not_supported`로 두는 것(정직한 범위)
`ocr_active_window`(WinRT OCR) · `clipboard_history`(Win+V) · `set_night_light` 직접 토글 · `toggle_bluetooth` 직접 토글 · `mascot move_to`/`set_tts_volume`/`toggle_tts`(서버측 TTS) — 각각 설정 페이지 열기/안내 문구로 대체하며, 2단계(GUI 에이전트) 또는 후속에서 채운다.
