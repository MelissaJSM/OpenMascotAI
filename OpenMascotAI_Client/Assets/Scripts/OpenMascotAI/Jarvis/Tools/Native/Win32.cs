using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools.Native
{
    /// <summary>
    /// Win32 P/Invoke 묶음(user32/dwmapi/powrprof/kernel32/shell32) — 창·모니터·입력·전원·휴지통.
    /// 플랜 ③ 도구들(WindowTools·DisplayTools·InputTools·SystemTools·FileTools 등)의 공통 기반.
    /// </summary>
    public static class Win32
    {
        // ── 구조체 ────────────────────────────────────────────────────────
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int W => Right - Left;
            public int H => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        // type(4) + 정렬용 4바이트 + KEYBDINPUT(24) + pad(8, MOUSEINPUT과 같은 union 크기 32바이트를 맞춤) = 40바이트(x64).
        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public KEYBDINPUT ki;
            public long pad;
        }

        // ── 상수 ──────────────────────────────────────────────────────────
        public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_MAXIMIZE = 3, SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const uint WM_CLOSE = 0x0010, WM_SYSCOMMAND = 0x0112;
        public const int SC_MONITORPOWER = 0xF170;
        /// <summary>SendMessageTimeout 플래그 — 받는 창이 멈춰 있으면 기다리지 않고 곧바로 돌아온다.</summary>
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_TOOLWINDOW = 0x00000080L, WS_EX_APPWINDOW = 0x00040000L;
        public const int DWMWA_CLOAKED = 14;
        public const uint GW_OWNER = 4;
        public const uint FO_DELETE = 0x0003;
        public const ushort FOF_ALLOWUNDO = 0x0040, FOF_NOCONFIRMATION = 0x0010, FOF_SILENT = 0x0004;
        public const uint SPI_SETDESKWALLPAPER = 0x0014;
        public const uint SPI_GETDESKWALLPAPER = 0x0073;
        public const uint SPIF_UPDATEINIFILE = 0x01, SPIF_SENDWININICHANGE = 0x02;
        public const uint KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004;
        public const uint INPUT_KEYBOARD = 1;
        public const int VK_MENU = 0x12;
        public const int VK_VOLUME_MUTE = 0xAD, VK_VOLUME_DOWN = 0xAE, VK_VOLUME_UP = 0xAF;
        public const int VK_MEDIA_NEXT_TRACK = 0xB0, VK_MEDIA_PREV_TRACK = 0xB1, VK_MEDIA_STOP = 0xB2, VK_MEDIA_PLAY_PAUSE = 0xB3;
        const uint MONITOR_DEFAULTTONEAREST = 2;
        const uint MONITORINFOF_PRIMARY = 0x00000001;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        // ── user32 ────────────────────────────────────────────────────────
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        // HWND_BROADCAST로 SendMessage를 쓰면 응답 없는 창 하나 때문에 무한정 멈춘다 — 브로드캐스트는 Timeout 판을 쓴다.
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        // GetWindowLongPtrW는 64비트 user32에만 있는 export다(32비트에는 GetWindowLong뿐).
        // 이 프로젝트는 x64 전용 빌드이므로 분기 없이 W 진입점을 직접 부른다.
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);
        [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, IntPtr dwExtraInfo);
        [DllImport("user32.dll")] public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] public static extern void LockWorkStation();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

        /// <summary>현재 배경화면 파일 경로(없거나 실패면 null) — set_wallpaper 되돌리기용.</summary>
        public static string GetWallpaperPath()
        {
            try
            {
                var sb = new StringBuilder(1024);
                if (!SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0)) return null;
                var s = sb.ToString();
                return s.Length == 0 ? null : s;
            }
            catch { return null; }
        }

        // ── dwmapi ────────────────────────────────────────────────────────
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        // ── powrprof / kernel32 ─────────────────────────────────────────
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
        // Environment.TickCount64는 Unity의 netstandard 프로파일에 없고 TickCount는 24.8일마다 뒤집힌다 — 부팅 후 밀리초는 여기서 직접 받는다.
        [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int SearchPathW(string lpPath, string lpFileName, string lpExtension, int nBufferLength, StringBuilder lpBuffer, IntPtr lpFilePart);

        /// <summary>
        /// System32·현재 PATH에서 실행 파일이 찾아지는가 — ShellExecute가 맨 exe 이름으로 실행할 수 있는지의 근사.
        /// (ShellExecute는 App Paths 레지스트리도 보지만, 거긴 못 찾아도 마지막 폴백이 어차피 맨 이름이라 무해하다.)
        /// </summary>
        public static bool FindOnPath(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return false;
            try
            {
                var sb = new StringBuilder(520);
                return SearchPathW(null, fileName.Trim(), null, sb.Capacity, sb, IntPtr.Zero) > 0;
            }
            catch (Exception) { return false; }
        }

        // ── shell32 ──────────────────────────────────────────────────────
        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode, SetLastError = true)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
        [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        // ── 헬퍼: 창 ─────────────────────────────────────────────────────
        public static string GetTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public sealed class WindowInfo
        {
            public IntPtr Handle; public string Title; public int Pid; public string Process; public RECT Rect; public int Monitor; public bool Minimized;
        }

        /// <summary>EnumWindows 콜백이 lParam(GCHandle)으로 받는 상태 — 클로저를 쓰지 않기 위한 그릇.</summary>
        sealed class WindowEnumState
        {
            public List<WindowInfo> Result;
            public List<MonitorInfo> Monitors;
            public Func<int, string> ProcessName;
        }

        // 델리게이트를 정적 필드로 고정한다(호출마다 임시 델리게이트를 만들어 GC 대상이 되는 것을 막는다).
        static readonly EnumWindowsProc WindowEnumCallback = EnumWindowsCallback;
        static readonly MonitorEnumProc MonitorEnumCallback = EnumMonitorsCallback;

        /// <summary>보이고 제목이 있는 창만. 앱 창이 아닌 툴 창·클록된(가상 데스크톱 등) 창은 제외. 모니터는 1부터(주 모니터 우선 목록 기준).</summary>
        public static List<WindowInfo> ListWindows(Func<int, string> processName)
        {
            var state = new WindowEnumState { Result = new List<WindowInfo>(), Monitors = ListMonitors(), ProcessName = processName };
            var gch = GCHandle.Alloc(state);
            try { EnumWindows(WindowEnumCallback, GCHandle.ToIntPtr(gch)); }
            finally { gch.Free(); }
            return state.Result;
        }

        /// <summary>
        /// IL2CPP는 클로저·인스턴스 델리게이트를 네이티브 콜백으로 마샬하지 못한다 —
        /// 정적 메서드 + [AOT.MonoPInvokeCallback], 상태는 lParam의 GCHandle로 넘긴다(KakaoPopupWatcher와 같은 방식).
        /// </summary>
        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        static bool EnumWindowsCallback(IntPtr h, IntPtr lParam)
        {
            try
            {
                var state = GCHandle.FromIntPtr(lParam).Target as WindowEnumState;
                if (state == null) return true;

                if (!IsWindowVisible(h)) return true;
                string title = GetTitle(h);
                if (string.IsNullOrEmpty(title)) return true;
                long ex = (long)GetWindowLongPtr(h, GWL_EXSTYLE);
                bool isToolWindowOnly = (ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0;
                if (isToolWindowOnly) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

                GetWindowRect(h, out var rect);
                GetWindowThreadProcessId(h, out int pid);
                string proc;
                try { proc = state.ProcessName?.Invoke(pid) ?? ""; } catch { proc = ""; }

                var mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
                int monIndex = 1;
                var monitors = state.Monitors;
                for (int i = 0; i < monitors.Count; i++)
                    if (monitors[i].Handle == mon) { monIndex = i + 1; break; }

                state.Result.Add(new WindowInfo { Handle = h, Title = title, Pid = pid, Process = proc, Rect = rect, Monitor = monIndex, Minimized = IsIconic(h) });
            }
            catch { /* 개별 창 조회 실패는 건너뛴다 */ }
            return true;
        }

        /// <summary>창을 앞으로. 최소화면 복원 후, Alt 탭으로 포그라운드 전환 제약을 우회한다.</summary>
        public static void Focus(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            keybd_event((byte)VK_MENU, 0, 0, IntPtr.Zero);
            keybd_event((byte)VK_MENU, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
            SetForegroundWindow(h);
        }

        public static void Place(IntPtr h, RECT r)
            => SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.W, r.H, SWP_NOZORDER | SWP_NOACTIVATE);

        public static void Tap(int vk)
        {
            keybd_event((byte)vk, 0, 0, IntPtr.Zero);
            keybd_event((byte)vk, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
        }

        /// <summary>SendInput(KEYEVENTF_UNICODE)로 문자 단위 입력 — 가상 키가 없는 한글 등도 그대로 타이핑된다.</summary>
        public static void TypeUnicode(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (var ch in text)
            {
                var down = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = 0, wScan = ch, dwFlags = KEYEVENTF_UNICODE, time = 0, dwExtraInfo = IntPtr.Zero } };
                var up = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = 0, wScan = ch, dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP, time = 0, dwExtraInfo = IntPtr.Zero } };
                SendInput(1, new[] { down }, Marshal.SizeOf(typeof(INPUT)));
                SendInput(1, new[] { up }, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        // ── 헬퍼: 모니터 ──────────────────────────────────────────────────
        public sealed class MonitorInfo
        {
            public IntPtr Handle; public RECT Bounds; public RECT Work; public bool Primary; public string Device;
        }

        /// <summary>주 모니터를 목록 맨 앞에 둔다(1번 = 주 모니터).</summary>
        public static List<MonitorInfo> ListMonitors()
        {
            var list = new List<MonitorInfo>();
            var gch = GCHandle.Alloc(list);
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, MonitorEnumCallback, GCHandle.ToIntPtr(gch)); }
            finally { gch.Free(); }
            list.Sort((a, b) => (b.Primary ? 1 : 0) - (a.Primary ? 1 : 0));
            return list;
        }

        /// <summary>ListWindows의 콜백과 같은 이유로 정적 — 목록은 dwData의 GCHandle로 받는다.</summary>
        [AOT.MonoPInvokeCallback(typeof(MonitorEnumProc))]
        static bool EnumMonitorsCallback(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr dwData)
        {
            try
            {
                var list = GCHandle.FromIntPtr(dwData).Target as List<MonitorInfo>;
                if (list == null) return true;
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    list.Add(new MonitorInfo
                    {
                        Handle = hMonitor,
                        Bounds = mi.rcMonitor,
                        Work = mi.rcWork,
                        Primary = (mi.dwFlags & MONITORINFOF_PRIMARY) != 0,
                        Device = mi.szDevice,
                    });
                }
            }
            catch { /* 개별 모니터 조회 실패는 건너뛴다 */ }
            return true;
        }

        // ── 헬퍼: 긴 경로 ────────────────────────────────────────────────
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetLongPathNameW")]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        /// <summary>
        /// 8.3 짧은 이름(C:\Users\RPIO_D~1\…)을 긴 이름으로. GetLongPathName은 존재하는 경로만 받으므로,
        /// 지워진 파일은 존재하는 부모까지 올라가 긴 이름을 얻고 파일 이름을 다시 붙인다. 실패하면 입력 그대로.
        /// </summary>
        public static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            try
            {
                var sb = new StringBuilder(1024);
                uint n = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                if (n > 0 && n < sb.Capacity) return sb.ToString();
                var parent = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(parent) || parent == path) return path;
                return Path.Combine(LongPath(parent), Path.GetFileName(path));
            }
            catch { return path; }
        }

        // ── 헬퍼: 휴지통 ──────────────────────────────────────────────────
        /// <summary>SHFileOperation(FO_DELETE, ALLOWUNDO|NOCONFIRMATION|SILENT)로 휴지통 이동. 성공 여부만 반환.</summary>
        public static bool MoveToRecycleBin(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var op = new SHFILEOPSTRUCT
            {
                wFunc = FO_DELETE,
                pFrom = path + "\0\0",
                fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT),
            };
            int rc = SHFileOperation(ref op);
            return rc == 0 && !op.fAnyOperationsAborted;
        }
    }
}
