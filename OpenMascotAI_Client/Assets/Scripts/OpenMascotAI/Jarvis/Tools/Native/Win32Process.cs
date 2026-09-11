using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools.Native
{
    /// <summary>
    /// 프로세스 계층의 Win32 직접 호출(kernel32 Toolhelp·OpenProcess·TerminateProcess + user32 EnumWindows).
    /// System.Diagnostics.Process는 Unity 런타임에서 MainWindowHandle이 항상 0이고 CloseMainWindow()가 못 닫아도 true를
    /// 돌려주며(프로브 2026-09-11), IL2CPP 빌드에서는 32비트 앱 이름 조회가 빠질 수 있다 — "잘 껐다"고 하는데 안 꺼지고
    /// "이미 꺼져 있다"고 하는데 켜져 있던 원인. 여기서는 스냅샷으로 프로세스를 세고, 창은 pid로 직접 열거해 WM_CLOSE를 보내고,
    /// 결과는 프로세스·창이 실제로 사라졌는지로 확인한다.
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

        /// <summary>실행 중 프로세스 전부(스냅샷). 실패하면 빈 목록.</summary>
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
                    var exe = entry.szExeFile ?? "";
                    var name = Path.GetFileNameWithoutExtension(exe);
                    if (string.IsNullOrEmpty(name)) name = exe;
                    result.Add(new ProcessInfo { Pid = (int)entry.th32ProcessID, Name = name, ParentPid = (int)entry.th32ParentProcessID });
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

        public static bool ProcessExists(int pid)
        {
            foreach (var p in ListProcesses()) if (p.Pid == pid) return true;
            return false;
        }

        /// <summary>강제 종료. 열지 못하거나(권한) 이미 없으면 false.</summary>
        public static bool Terminate(int pid)
        {
            var h = OpenProcess(PROCESS_TERMINATE, false, pid);
            if (h == IntPtr.Zero) return false;
            try { return TerminateProcess(h, 1); }
            finally { CloseHandle(h); }
        }

        /// <summary>실행 파일 전체 경로(restart_app용). 못 읽으면 null.</summary>
        public static string ImagePath(int pid)
        {
            var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString(0, size) : null;
            }
            catch (Exception) { return null; }
            finally { CloseHandle(h); }
        }

        // ── pid의 최상위 창 열거 ─────────────────────────────────────────────
        sealed class PidWindowsState { public int Pid; public bool IncludeHidden; public List<IntPtr> Result; }
        static readonly Win32.EnumWindowsProc PidEnumCallback = EnumPidWindowsCallback;

        /// <summary>
        /// pid가 가진 최상위 창 핸들. 기본은 보이는 창만; includeHidden이면 제목이 있는 숨은 창도(트레이로 내려간 카카오톡 등).
        /// 창이 없는 백그라운드 프로세스는 빈 목록.
        /// </summary>
        public static List<IntPtr> TopLevelWindowsOf(int pid, bool includeHidden)
        {
            var state = new PidWindowsState { Pid = pid, IncludeHidden = includeHidden, Result = new List<IntPtr>() };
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
                if (pid != state.Pid) return true;
                bool visible = Win32.IsWindowVisible(h);
                if (!visible && !state.IncludeHidden) return true;
                if (!visible && string.IsNullOrEmpty(Win32.GetTitle(h))) return true;   // 숨은 창은 제목 있는 것만(메시지 전용 창 제외)
                state.Result.Add(h);
            }
            catch (Exception) { }
            return true;
        }

        /// <summary>pid에 보이는 최상위 창이 하나라도 있는가.</summary>
        public static bool HasVisibleWindow(int pid) => TopLevelWindowsOf(pid, false).Count > 0;
    }
}
