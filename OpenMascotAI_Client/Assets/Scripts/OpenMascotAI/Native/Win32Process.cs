using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpenMascotAI.Native
{
    /// <summary>
    /// 프로세스 계층의 Win32 직접 호출(kernel32 Toolhelp·OpenProcess·TerminateProcess·GetExitCodeProcess·ExitProcess
    /// + user32 EnumWindows).
    /// System.Diagnostics.Process는 Unity 런타임에서 MainWindowHandle이 항상 0이고 CloseMainWindow()가 못 닫아도 true를
    /// 돌려주며(프로브 2026-09-11), IL2CPP 빌드에서는 32비트 앱 이름 조회가 빠질 수 있다 — "잘 껐다"고 하는데 안 꺼지고
    /// "이미 꺼져 있다"고 하는데 켜져 있던 원인. 여기서는 스냅샷으로 프로세스를 세고, 창은 pid로 직접 열거해 WM_CLOSE를 보내고,
    /// 결과는 프로세스·창이 실제로 사라졌는지로 확인한다.
    /// (2026-09-17: 예전에 OpenMascotAI.Windows에 있던 별개 Win32Process 래퍼 — 종료 대기(WaitForExit)·즉시 종료(ExitNow)·
    /// 프로세스명 단건 조회(NameOf)·CurrentPid — 를 여기로 합쳤다. 9개 P/Invoke 중 5개가 겹쳐 있었다.)
    /// </summary>
    public static class Win32Process
    {
        public sealed class ProcessInfo
        {
            public int Pid;
            /// <summary>확장자 없는 실행 파일 이름("KakaoTalk", "EXCEL").</summary>
            public string Name;
            public int ParentPid;
        }

        const uint TH32CS_SNAPPROCESS = 0x00000002;
        const uint PROCESS_TERMINATE = 0x0001;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const uint STILL_ACTIVE = 259;
        const int ERROR_INVALID_PARAMETER = 87;
        static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);
        [DllImport("kernel32.dll")] public static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);
        [DllImport("kernel32.dll")] static extern void ExitProcess(uint uExitCode);

        /// <summary>현재 프로세스 pid.</summary>
        public static int CurrentPid => GetCurrentProcessId();

        /// <summary>즉시 종료 — 돌아오지 않는다. 로그는 호출 전에 flush돼 있어야 한다(File.AppendAllText는 매번 닫으므로 OK).</summary>
        public static void ExitNow(int code) => ExitProcess((uint)code);

        /// <summary>"KakaoTalk.exe" → "KakaoTalk". Path.GetFileNameWithoutExtension은 이상한 문자에 예외를 던질 수 있어 직접 자른다.</summary>
        static string StripExe(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return "";
            int slash = Math.Max(exe.LastIndexOf('\\'), exe.LastIndexOf('/'));
            if (slash >= 0) exe = exe.Substring(slash + 1);
            int dot = exe.LastIndexOf('.');
            return dot > 0 ? exe.Substring(0, dot) : exe;
        }

        /// <summary>실행 중 프로세스 전부(스냅샷). 실패하면 빈 목록. 항목 하나가 이상해도 나머지는 계속 읽는다(부분 목록 = 거짓 "안 켜짐").</summary>
        public static List<ProcessInfo> ListProcesses()
        {
            var result = new List<ProcessInfo>();
            var snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == IntPtr.Zero || snap == INVALID_HANDLE_VALUE) return result;
            try
            {
                var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W)) };
                if (!Process32FirstW(snap, ref entry)) return result;
                do
                {
                    try
                    {
                        var name = StripExe(entry.szExeFile);
                        result.Add(new ProcessInfo { Pid = (int)entry.th32ProcessID, Name = name, ParentPid = (int)entry.th32ParentProcessID });
                    }
                    catch (Exception) { }
                } while (Process32NextW(snap, ref entry));
            }
            catch (Exception) { }
            finally { CloseHandle(snap); }
            return result;
        }

        /// <summary>pid → 이름 표(창 목록에 프로세스 이름을 붙일 때). 실패하면 빈 표.</summary>
        public static Dictionary<int, string> ProcessNameMap()
        {
            var map = new Dictionary<int, string>();
            foreach (var p in ListProcesses()) map[p.Pid] = p.Name;
            return map;
        }

        /// <summary>현재 살아 있는 pid 집합 — 여러 pid를 한 스냅샷으로 확인할 때(닫기 대기 루프).</summary>
        public static HashSet<int> PidSet()
        {
            var set = new HashSet<int>();
            foreach (var p in ListProcesses()) set.Add(p.Pid);
            return set;
        }

        public static bool ProcessExists(int pid) => PidSet().Contains(pid);

        /// <summary>강제 종료. 열지 못하거나(권한) 이미 없으면 false.</summary>
        public static bool Terminate(int pid)
        {
            var h = OpenProcess(PROCESS_TERMINATE, false, pid);
            if (h == IntPtr.Zero) return false;
            try { return TerminateProcess(h, 1); }
            finally { CloseHandle(h); }
        }

        /// <summary>
        /// 이름을 다시 확인하고 강제 종료 — pid는 재사용되므로 찾을 때의 이름과 지금의 이름이 다르면 손대지 않는다(false).
        /// expectedName이 비어 있으면 이름 확인 없이 종료한다.
        /// </summary>
        public static bool Terminate(int pid, string expectedName)
        {
            if (!string.IsNullOrEmpty(expectedName))
            {
                string now = null;
                foreach (var p in ListProcesses()) if (p.Pid == pid) { now = p.Name; break; }
                if (now == null || !string.Equals(now, expectedName, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return Terminate(pid);
        }

        static string QueryImagePath(IntPtr h)
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString(0, size) : null;
        }

        /// <summary>실행 파일 전체 경로(restart_app용). 못 읽으면 null.</summary>
        public static string ImagePath(int pid)
        {
            var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try { return QueryImagePath(h); }
            catch (Exception) { return null; }
            finally { CloseHandle(h); }
        }

        /// <summary>
        /// pid의 실행 파일 이름(확장자 없음, "KakaoTalk") — BCL Process.GetProcessById(pid).ProcessName 대체.
        /// BCL은 IL2CPP에서 32비트 앱 이름을 놓칠 수 있다(자비스 close_app 오보 원인, 2026-09-11). 먼저 QUERY_LIMITED 핸들로 이미지 이름을 읽고,
        /// 그마저 막힌 프로세스(보호 프로세스 등)는 Toolhelp 스냅샷(ListProcesses)에서 찾는다. 못 찾으면 "".
        /// </summary>
        public static string NameOf(int pid)
        {
            if (pid <= 0) return "";
            try
            {
                var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h != IntPtr.Zero)
                {
                    try { var full = QueryImagePath(h); if (!string.IsNullOrEmpty(full)) return StripExe(full); }
                    finally { CloseHandle(h); }
                }
                foreach (var p in ListProcesses()) if (p.Pid == pid) return p.Name;
                return "";
            }
            catch (Exception) { return ""; }
        }

        /// <summary>
        /// pid 프로세스가 timeout 안에 끝났는가. 핸들 대기(SYNCHRONIZE)가 아니라 존재 폴링 — 관리자 권한 구 앱도 QUERY_LIMITED로 조회된다.
        /// 같은 pid가 다른 이미지(우리 exe 이름이 아님)에 재사용됐으면 '종료'로 본다. 접근 거부 등 조회 불가는 '아직 살아 있음'으로
        /// 보고 계속 기다린다(타임아웃이 보호).
        /// </summary>
        public static bool WaitForExit(int pid, TimeSpan timeout, string expectedExeNamePrefix)
        {
            var deadline = DateTime.UtcNow + timeout;
            do
            {
                var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h == IntPtr.Zero)
                {
                    if (Marshal.GetLastWin32Error() == ERROR_INVALID_PARAMETER) return true;   // 없는 프로세스
                }
                else
                {
                    try
                    {
                        if (GetExitCodeProcess(h, out uint code) && code != STILL_ACTIVE) return true;
                        var full = QueryImagePath(h);
                        var name = string.IsNullOrEmpty(full) ? null : StripExe(full);
                        if (name != null && !name.StartsWith(expectedExeNamePrefix, StringComparison.OrdinalIgnoreCase)) return true;   // pid 재사용
                    }
                    finally { CloseHandle(h); }
                }
                Thread.Sleep(200);
            } while (DateTime.UtcNow < deadline);
            return false;
        }

        // ── pid의 최상위 창 열거 ─────────────────────────────────────────────
        sealed class WinEntry { public IntPtr Handle; public int Pid; public bool Visible; public bool Owned; }
        sealed class PidWindowsState { public HashSet<int> Pids; public bool IncludeHidden; public List<WinEntry> Result; }
        static readonly Win32.EnumWindowsProc PidEnumCallback = EnumPidWindowsCallback;

        /// <summary>
        /// 주어진 pid들의 최상위 창. 보이는 창은 Win32.ListWindows와 같은 기준(제목 있음·툴 창 아님·클록 아님);
        /// includeHidden이면 제목 있는 숨은 창도(트레이로 내려간 카카오톡 등). 소유자가 있는 창(저장 확인 대화상자 등)은 Owned로 표시.
        /// </summary>
        static List<WinEntry> Enumerate(HashSet<int> pids, bool includeHidden)
        {
            var state = new PidWindowsState { Pids = pids, IncludeHidden = includeHidden, Result = new List<WinEntry>() };
            var gch = GCHandle.Alloc(state);
            try { Win32.EnumWindows(PidEnumCallback, GCHandle.ToIntPtr(gch)); }
            catch (Exception) { }
            finally { gch.Free(); }
            return state.Result;
        }

        [AOT.MonoPInvokeCallback(typeof(Win32.EnumWindowsProc))]
        static bool EnumPidWindowsCallback(IntPtr h, IntPtr lParam)
        {
            try
            {
                var state = GCHandle.FromIntPtr(lParam).Target as PidWindowsState;
                if (state == null) return true;
                Win32.GetWindowThreadProcessId(h, out int pid);
                if (!state.Pids.Contains(pid)) return true;
                bool visible = Win32.IsWindowVisible(h);
                if (!visible && !state.IncludeHidden) return true;
                if (string.IsNullOrEmpty(Win32.GetTitle(h))) return true;   // 제목 없는 도우미 창·메시지 전용 창 제외
                if (visible)
                {
                    long ex = (long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE);
                    if ((ex & Win32.WS_EX_TOOLWINDOW) != 0 && (ex & Win32.WS_EX_APPWINDOW) == 0) return true;
                    if (Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                }
                bool owned = Win32.GetWindow(h, Win32.GW_OWNER) != IntPtr.Zero;
                state.Result.Add(new WinEntry { Handle = h, Pid = pid, Visible = visible, Owned = owned });
            }
            catch (Exception) { }
            return true;
        }

        /// <summary>
        /// pid가 가진 최상위 창 핸들. 기본은 보이는 창만; includeHidden이면 제목 있는 숨은 창도.
        /// 소유자 없는 창(앱 본창)을 우선하고, 그런 창이 없을 때만 소유된 창(대화상자)을 돌려준다 —
        /// WM_CLOSE를 저장 확인 대화상자에 보내면 취소로 먹혀 사용자의 저장 질문을 지워 버린다.
        /// 창이 없는 백그라운드 프로세스는 빈 목록.
        /// </summary>
        public static List<IntPtr> TopLevelWindowsOf(int pid, bool includeHidden)
        {
            var all = Enumerate(new HashSet<int> { pid }, includeHidden);
            var main = new List<IntPtr>(); var owned = new List<IntPtr>();
            foreach (var e in all) (e.Owned ? owned : main).Add(e.Handle);
            return main.Count > 0 ? main : owned;
        }

        /// <summary>pid에 보이는 최상위 창(앱 창 기준)이 하나라도 있는가.</summary>
        public static bool HasVisibleWindow(int pid) => VisiblePids(new[] { pid }).Contains(pid);

        /// <summary>주어진 pid 중 보이는 앱 창을 가진 것들 — 창 열거 한 번으로(닫기 대기 루프용).</summary>
        public static HashSet<int> VisiblePids(IEnumerable<int> pids)
        {
            var set = new HashSet<int>(pids);
            var result = new HashSet<int>();
            if (set.Count == 0) return result;
            foreach (var e in Enumerate(set, false)) if (e.Visible) result.Add(e.Pid);
            return result;
        }
    }
}
