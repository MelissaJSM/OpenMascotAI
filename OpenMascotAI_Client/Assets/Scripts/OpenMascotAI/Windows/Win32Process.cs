using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 프로세스 조회·종료의 Win32 직접 호출.
    ///
    /// 왜 System.Diagnostics.Process를 안 쓰는가: IL2CPP 플레이어에서 Process는 반쪽이다 — E2E 실측(2026-08-21)에서
    /// `Process.Start(UseShellExecute=false)`는 "Native error= Success"로 실패했고(AppRelauncher가 ShellExecute로 폴백),
    /// `Process.GetCurrentProcess().Kill()`과 `Environment.Exit`는 적용 모드의 stage 프로세스를 끝내지 못해 유령
    /// batchmode 프로세스가 남았다. 여기 함수들은 kernel32 P/Invoke라 IL2CPP에서도 그대로 동작한다.
    /// </summary>
    public static class Win32Process
    {
        const uint ProcessQueryLimitedInformation = 0x1000;
        const uint StillActive = 259;
        const int ErrorInvalidParameter = 87;
        const uint Th32csSnapProcess = 0x00000002;
        static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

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

        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern void ExitProcess(uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder exeName, ref uint size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        public static int CurrentPid => (int)GetCurrentProcessId();

        /// <summary>즉시 종료 — 돌아오지 않는다. 로그는 호출 전에 flush돼 있어야 한다(File.AppendAllText는 매번 닫으므로 OK).</summary>
        public static void ExitNow(int code) => ExitProcess((uint)code);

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
                var h = OpenProcess(ProcessQueryLimitedInformation, false, (uint)pid);
                if (h == IntPtr.Zero)
                {
                    if (Marshal.GetLastWin32Error() == ErrorInvalidParameter) return true;   // 없는 프로세스
                }
                else
                {
                    try
                    {
                        if (GetExitCodeProcess(h, out uint code) && code != StillActive) return true;
                        var name = ImageName(h);
                        if (name != null && !name.StartsWith(expectedExeNamePrefix, StringComparison.OrdinalIgnoreCase)) return true;   // pid 재사용
                    }
                    finally { CloseHandle(h); }
                }
                Thread.Sleep(200);
            } while (DateTime.UtcNow < deadline);
            return false;
        }

        /// <summary>
        /// pid의 실행 파일 이름(확장자 없음, "KakaoTalk") — BCL Process.GetProcessById(pid).ProcessName 대체.
        /// BCL은 IL2CPP에서 32비트 앱 이름을 놓칠 수 있다(자비스 close_app 오보 원인, 2026-09-11). 먼저 QUERY_LIMITED 핸들로 이미지 이름을 읽고,
        /// 그마저 막힌 프로세스(보호 프로세스 등)는 Toolhelp 스냅샷에서 찾는다. 못 찾으면 "".
        /// </summary>
        public static string NameOf(int pid)
        {
            if (pid <= 0) return "";
            try
            {
                var h = OpenProcess(ProcessQueryLimitedInformation, false, (uint)pid);
                if (h != IntPtr.Zero)
                {
                    try { var n = ImageName(h); if (!string.IsNullOrEmpty(n)) return StripExtension(n); }
                    finally { CloseHandle(h); }
                }
                return SnapshotName(pid);
            }
            catch (Exception) { return ""; }
        }

        /// <summary>"KakaoTalk.exe" → "KakaoTalk"(순수).</summary>
        public static string StripExtension(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return "";
            int dot = exeName.LastIndexOf('.');
            return dot > 0 ? exeName.Substring(0, dot) : exeName;
        }

        static string SnapshotName(int pid)
        {
            var snap = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
            if (snap == IntPtr.Zero || snap == InvalidHandleValue) return "";
            try
            {
                var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W)) };
                if (!Process32FirstW(snap, ref entry)) return "";
                do
                {
                    if ((int)entry.th32ProcessID == pid) return StripExtension(entry.szExeFile);
                } while (Process32NextW(snap, ref entry));
                return "";
            }
            finally { CloseHandle(snap); }
        }

        static string ImageName(IntPtr h)
        {
            var sb = new StringBuilder(1024); uint size = (uint)sb.Capacity;
            if (!QueryFullProcessImageName(h, 0, sb, ref size)) return null;
            var full = sb.ToString(0, (int)size);
            int cut = full.LastIndexOfAny(new[] { '\\', '/' });
            return cut >= 0 ? full.Substring(cut + 1) : full;
        }
    }
}
