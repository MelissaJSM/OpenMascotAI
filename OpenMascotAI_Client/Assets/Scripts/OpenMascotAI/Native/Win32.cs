// ──────────────────────────────────────────────────────────────────────────────
// Native/Win32.cs
// 창·모니터·입력·전원·휴지통용 Win32 P/Invoke 묶음과 얇은 헬퍼(창 열거·포커스·유니코드 타이핑·긴 경로·실제 경로·휴지통).
// 자비스 도구(Jarvis/Tools의 WindowTools·DisplayTools·InputTools·SystemTools·FileTools·WindowQuery)와
// JarvisHost.Tools가 부른다. 프로세스 계층은 짝 파일 Win32Process.cs, 오디오는 CoreAudio.cs.
// EN: Win32 P/Invoke bundle (user32/dwmapi/powrprof/kernel32/shell32) plus small helpers for window
//     enumeration, focus, unicode typing, long paths and the recycle bin. Used by the Jarvis tool set;
//     process-level calls live in Win32Process.cs. Callbacks are static + MonoPInvokeCallback for IL2CPP.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;

namespace OpenMascotAI.Native
{
    /// <summary>
    /// Win32 P/Invoke 묶음(user32/dwmapi/powrprof/kernel32/shell32) — 창·모니터·입력·전원·휴지통.
    /// 플랜 ③ 도구들(WindowTools·DisplayTools·InputTools·SystemTools·FileTools 등)의 공통 기반.
    /// </summary>
    public static class Win32
    {
        // ── 구조체 ────────────────────────────────────────────────────────
        /// <summary>Win32 RECT — 좌상단 원점, 픽셀. Right/Bottom은 배타적 경계.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            /// <summary>너비(Right - Left).</summary>
            public int W => Right - Left;
            /// <summary>높이(Bottom - Top).</summary>
            public int H => Bottom - Top;
        }

        /// <summary>GetMonitorInfo(W) 출력 — 모니터 전체 rect·작업 영역·주 모니터 플래그·GDI 장치 이름(\\.\DISPLAYn).</summary>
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

        /// <summary>GetSystemPowerStatus 출력 — 전원 연결 여부·배터리 잔량(%)·남은 시간(초, 모르면 -1). 자비스 get_battery 도구용.</summary>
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

        /// <summary>SHFileOperation 입력 — 휴지통 이동(FO_DELETE + FOF_ALLOWUNDO)에만 쓴다. pFrom은 이중 널 종료 문자열.</summary>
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

        /// <summary>SendInput의 키보드 항목 — TypeUnicode에서는 wVk=0, wScan=문자, KEYEVENTF_UNICODE로 쓴다.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        /// <summary>SendInput 입력 항목(키보드 전용 레이아웃). 크기가 네이티브 INPUT과 정확히 같아야 SendInput이 항목을 받아들인다.</summary>
        // type(4) + 정렬용 4바이트 + KEYBDINPUT(24) + pad(8, MOUSEINPUT과 같은 union 크기 32바이트를 맞춤) = 40바이트(x64).
        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public KEYBDINPUT ki;
            public long pad;
        }

        // ── 상수 ──────────────────────────────────────────────────────────
        /// <summary>ShowWindow 명령 — 숨김·보통·최대화·표시·최소화·복원.</summary>
        public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_MAXIMIZE = 3, SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
        /// <summary>창 메시지 — WM_CLOSE(앱 창 닫기 요청), WM_SYSCOMMAND(SC_MONITORPOWER 등 시스템 명령).</summary>
        public const uint WM_CLOSE = 0x0010, WM_SYSCOMMAND = 0x0112;
        /// <summary>WM_SYSCOMMAND wParam — 모니터 전원(lParam 2 = 끄기, -1 = 켜기).</summary>
        public const int SC_MONITORPOWER = 0xF170;
        /// <summary>SendMessageTimeout 플래그 — 받는 창이 멈춰 있으면 기다리지 않고 곧바로 돌아온다.</summary>
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        /// <summary>SetWindowPos 플래그 — 크기 유지·위치 유지·Z순서 유지·활성화 안 함·표시.</summary>
        public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
        /// <summary>SetWindowPos hWndInsertAfter — 항상 위.</summary>
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        /// <summary>SetWindowPos hWndInsertAfter — 항상 위 해제.</summary>
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        /// <summary>모든 최상위 창에 메시지 브로드캐스트(배경화면 변경 통지 등) — SendMessageTimeout과 함께 쓴다.</summary>
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        /// <summary>GetWindowLongPtr 인덱스 — 확장 스타일.</summary>
        public const int GWL_EXSTYLE = -20;
        /// <summary>확장 스타일 — 툴 창(작업표시줄에 없음)·앱 창(작업표시줄에 강제 표시). 앱 창 판정에 함께 본다.</summary>
        public const long WS_EX_TOOLWINDOW = 0x00000080L, WS_EX_APPWINDOW = 0x00040000L;
        /// <summary>DwmGetWindowAttribute 속성 — 창이 클록(다른 가상 데스크톱·UWP 대기 상태)됐는지.</summary>
        public const int DWMWA_CLOAKED = 14;
        /// <summary>GetWindow 명령 — 소유자 창.</summary>
        public const uint GW_OWNER = 4;
        /// <summary>SHFileOperation 동작 — 삭제(FOF_ALLOWUNDO와 함께면 휴지통 이동).</summary>
        public const uint FO_DELETE = 0x0003;
        /// <summary>SHFileOperation 플래그 — 휴지통(되돌리기 허용)·확인 없음·진행 UI 없음.</summary>
        public const ushort FOF_ALLOWUNDO = 0x0040, FOF_NOCONFIRMATION = 0x0010, FOF_SILENT = 0x0004;
        /// <summary>SystemParametersInfo 동작 — 배경화면 설정.</summary>
        public const uint SPI_SETDESKWALLPAPER = 0x0014;
        /// <summary>SystemParametersInfo 동작 — 현재 배경화면 경로 조회.</summary>
        public const uint SPI_GETDESKWALLPAPER = 0x0073;
        /// <summary>SystemParametersInfo fWinIni — 프로필에 기록·변경 통지 브로드캐스트.</summary>
        public const uint SPIF_UPDATEINIFILE = 0x01, SPIF_SENDWININICHANGE = 0x02;
        /// <summary>keybd_event/KEYBDINPUT 플래그 — 키 뗌·유니코드 문자 입력.</summary>
        public const uint KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004;
        /// <summary>INPUT.type — 키보드 입력.</summary>
        public const uint INPUT_KEYBOARD = 1;
        /// <summary>가상 키 — Alt. Focus가 포그라운드 전환 제약을 풀 때 한 번 누른다.</summary>
        public const int VK_MENU = 0x12;
        /// <summary>가상 키 — 볼륨 음소거·내림·올림. 현재 호출처 없음 — 볼륨은 CoreAudio(절대값 지정 가능)가 맡는다.</summary>
        public const int VK_VOLUME_MUTE = 0xAD, VK_VOLUME_DOWN = 0xAE, VK_VOLUME_UP = 0xAF;
        /// <summary>가상 키 — 미디어 다음·이전·정지·재생/일시정지(MediaTools.media_control이 Tap으로 누른다).</summary>
        public const int VK_MEDIA_NEXT_TRACK = 0xB0, VK_MEDIA_PREV_TRACK = 0xB1, VK_MEDIA_STOP = 0xB2, VK_MEDIA_PLAY_PAUSE = 0xB3;
        const uint MONITOR_DEFAULTTONEAREST = 2;
        const uint MONITORINFOF_PRIMARY = 0x00000001;

        /// <summary>EnumWindows 콜백 서명. IL2CPP에서는 정적 메서드 + [AOT.MonoPInvokeCallback]만 넘길 수 있다.</summary>
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        /// <summary>EnumDisplayMonitors 콜백 서명(정적 메서드 제약은 EnumWindowsProc과 같다).</summary>
        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        // ── user32 ────────────────────────────────────────────────────────
        /// <summary>최상위 창 전부 열거 — ListWindows·Win32Process.Enumerate의 기반.</summary>
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        /// <summary>창이 보이는가(WS_VISIBLE) — 숨은 도우미 창 제외용.</summary>
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        /// <summary>핸들이 아직 유효한 창인가 — 닫기 뒤 소멸 확인.</summary>
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        /// <summary>최소화 상태인가 — Focus가 복원 여부를 정할 때.</summary>
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        /// <summary>창 제목 길이 — GetTitle의 버퍼 크기 산정.</summary>
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
        /// <summary>창 제목 읽기(nMaxCount-1자까지 복사).</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        /// <summary>창을 만든 프로세스 pid — 창에 프로세스 이름을 붙이거나 pid로 창을 고를 때.</summary>
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        /// <summary>창 관계 조회(GW_OWNER 등) — 대화상자(소유된 창) 판별.</summary>
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        /// <summary>현재 포그라운드 창.</summary>
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        /// <summary>창을 포그라운드로. 호출 프로세스가 입력 소유자가 아니면 거부될 수 있어 Focus가 Alt 탭으로 우회한다.</summary>
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetForegroundWindow(IntPtr hWnd);
        /// <summary>창 표시 상태 변경(SW_*) — 최소화·복원·최대화 도구.</summary>
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        /// <summary>창 위치·크기·Z순서 변경 — Place(창 배치 도구).</summary>
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        /// <summary>창의 화면 rect(가상 데스크톱 좌표).</summary>
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        /// <summary>메시지를 큐에 넣고 바로 돌아온다 — WM_CLOSE 보내기(응답을 기다리지 않아 멈춘 창에도 안전).</summary>
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        /// <summary>메시지를 동기로 보낸다 — 단일 창 대상(모니터 전원 등). 브로드캐스트에는 쓰지 말 것(아래 참조).</summary>
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        /// <summary>시간 제한이 있는 동기 메시지 — HWND_BROADCAST 통지(배경화면 변경 등)에 쓴다.</summary>
        // HWND_BROADCAST로 SendMessage를 쓰면 응답 없는 창 하나 때문에 무한정 멈춘다 — 브로드캐스트는 Timeout 판을 쓴다.
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        /// <summary>창 스타일 값 읽기(GWL_EXSTYLE) — 툴 창/앱 창 판정.</summary>
        // GetWindowLongPtrW는 64비트 user32에만 있는 export다(32비트에는 GetWindowLong뿐).
        // 이 프로젝트는 x64 전용 빌드이므로 분기 없이 W 진입점을 직접 부른다.
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        /// <summary>창이 올라간 모니터 핸들(MONITOR_DEFAULTTONEAREST) — 창 목록의 모니터 번호 매기기.</summary>
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        /// <summary>모니터 rect·작업 영역·장치 이름(MONITORINFOEX) 조회. cbSize를 먼저 채워야 한다.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);
        /// <summary>모니터 전부 열거 — ListMonitors의 기반.</summary>
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);
        /// <summary>가상 키 누름/뗌 합성(구식 API) — Tap과 Focus의 Alt 탭.</summary>
        [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, IntPtr dwExtraInfo);
        /// <summary>입력 항목 배열 주입 — TypeUnicode의 문자 단위 타이핑. cbSize는 Marshal.SizeOf(INPUT)와 같아야 한다.</summary>
        [DllImport("user32.dll")] public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        /// <summary>
        /// 가상 키의 지금 눌림 상태(최상위 비트 0x8000 = 눌려 있음) — 포커스·IME와 무관하게 실제 키 상태를 본다. 설정창 단축키 행의 키 입력받기
        /// (GUI/SettingsUi/HotkeyRowsController, 보고서 F8/C9)가 새로 눌린 키를 찾을 때 쓴다(한글 입력 중에도 'A'는 0x41로 보인다).
        /// </summary>
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        /// <summary>워크스테이션 잠금(Win+L과 같음) — 자비스 lock 도구. 잠금 요청이 받아들여지지 않으면 false(D29: 반환값으로 성공을 판정한다).</summary>
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool LockWorkStation();
        /// <summary>시스템 매개변수 설정(문자열 입력판) — 배경화면 설정(SPI_SETDESKWALLPAPER).</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);
        /// <summary>시스템 매개변수 조회(버퍼 출력판) — 배경화면 경로 읽기(SPI_GETDESKWALLPAPER).</summary>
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
        /// <summary>DWM 창 속성 조회 — DWMWA_CLOAKED로 다른 가상 데스크톱의 창을 목록에서 뺀다(IsWindowVisible만으로는 못 거른다).</summary>
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        // ── powrprof / kernel32 ─────────────────────────────────────────
        /// <summary>절전(hibernate=false)·최대 절전(true) 진입 — 자비스 sleep 도구.</summary>
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);
        /// <summary>전원·배터리 상태 조회 — 자비스 get_battery 도구.</summary>
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
        /// <summary>부팅 후 경과 밀리초(64비트, 뒤집히지 않음) — 가동 시간·유휴 시간 계산.</summary>
        // Environment.TickCount64는 Unity의 netstandard 프로파일에 없고 TickCount는 24.8일마다 뒤집힌다 — 부팅 후 밀리초는 여기서 직접 받는다.
        [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
        /// <summary>PATH·System32에서 파일 검색 — FindOnPath 전용.</summary>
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
        /// <summary>셸 파일 작업 — 휴지통 이동(MoveToRecycleBin). File.Delete는 휴지통을 거치지 않아 되돌릴 수 없다.</summary>
        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode, SetLastError = true)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
        /// <summary>휴지통 비우기 — 자비스 empty_recycle_bin 도구. pszRootPath null이면 모든 드라이브.</summary>
        [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);
        /// <summary>알려진 폴더(문서·다운로드 등)의 실제 경로 — 결과 버퍼는 CoTaskMemFree로 풀어야 한다(KnownFolderPath가 처리).</summary>
        [DllImport("shell32.dll", ExactSpelling = true)]
        static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

        /// <summary>FOLDERID_Documents — 문서(OneDrive 백업·위치 이동을 따라간다).</summary>
        public static readonly Guid FolderDocuments = new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7");
        /// <summary>FOLDERID_Downloads — 다운로드.</summary>
        public static readonly Guid FolderDownloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        /// <summary>FOLDERID_Pictures — 사진.</summary>
        public static readonly Guid FolderPictures = new Guid("33E28130-4E1E-4676-835A-98395C3BC3BB");
        /// <summary>FOLDERID_Music — 음악.</summary>
        public static readonly Guid FolderMusic = new Guid("4BD8D571-6D19-48D3-BE97-422220080E43");
        /// <summary>FOLDERID_Videos — 동영상.</summary>
        public static readonly Guid FolderVideos = new Guid("18989B1D-99B5-455B-841C-AB7C74E4DDFC");
        /// <summary>FOLDERID_Startup — 사용자 로그온 시 자동 실행 폴더(여기에 쓰면 다음 로그인부터 실행되므로 자비스 쓰기는 확인을 받는다, 부록 S4).</summary>
        public static readonly Guid FolderStartup = new Guid("B97D20BB-F46A-4C97-BA10-5E3608430854");

        /// <summary>
        /// 알려진 폴더의 실제 경로(SHGetKnownFolderPath). OneDrive 폴더 백업이나 사용자가 폴더 위치를 옮긴 PC에서도 맞는 곳을 준다 —
        /// 홈 아래 "Documents" 같은 고정 이름은 그런 PC에서 다른 곳을 가리킨다(D31). 실패하면 null(호출부가 고정 이름으로 폴백).
        /// </summary>
        public static string KnownFolderPath(Guid folderId)
        {
            IntPtr p = IntPtr.Zero;
            try
            {
                var id = folderId;
                if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return null;
                var s = Marshal.PtrToStringUni(p);
                return string.IsNullOrWhiteSpace(s) ? null : s;
            }
            catch (Exception) { return null; }
            finally { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); }
        }

        // ── kernel32: 파일 특성 ──────────────────────────────────────────
        /// <summary>파일 특성 비트(FILE_ATTRIBUTE_*) — 실패하면 INVALID_FILE_ATTRIBUTES(0xFFFFFFFF).</summary>
        [DllImport("kernel32.dll", EntryPoint = "GetFileAttributesW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFileAttributesW(string lpFileName);
        /// <summary>GetFileAttributes 실패 값.</summary>
        public const uint InvalidFileAttributes = 0xFFFFFFFF;

        /// <summary>파일 특성 비트를 그대로 읽는다(클라우드 전용 파일 판별용 — BCL FileAttributes에 없는 RECALL_* 비트까지). 실패하면 InvalidFileAttributes.</summary>
        public static uint FileAttributesOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return InvalidFileAttributes;
            try { return GetFileAttributesW(path); }
            catch (Exception) { return InvalidFileAttributes; }
        }

        // ── kernel32: 실제 경로(링크·정션을 따라간 끝) ────────────────────
        /// <summary>파일·폴더 핸들 열기 — FinalPath 전용(접근 0 = 속성 조회만, 공유 전부 허용, 폴더도 열리게 백업 의미).</summary>
        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
                                         uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);
        /// <summary>핸들이 가리키는 실제 경로(VOLUME_NAME_DOS — "\\?\C:\…" 또는 "\\?\UNC\서버\공유\…").</summary>
        [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandleW(IntPtr hFile, StringBuilder lpszFilePath, uint cchFilePath, uint dwFlags);
        /// <summary>FinalPath가 연 핸들을 닫는다.</summary>
        [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)]
        static extern bool CloseFileHandle(IntPtr hObject);

        const uint FileShareAll = 0x1 | 0x2 | 0x4;           // FILE_SHARE_READ | WRITE | DELETE
        const uint OpenExistingFile = 3;                     // OPEN_EXISTING
        const uint FileFlagBackupSemantics = 0x02000000;     // FILE_FLAG_BACKUP_SEMANTICS(폴더 핸들 허용)

        /// <summary>
        /// 경로의 실제 위치 — 심볼릭 링크·정션·네트워크 드라이브(Z: → \\서버\공유)를 따라간 끝을 DOS 경로로 돌려준다("\\?\" 접두는 뗀다:
        /// 로컬은 "C:\…", 네트워크는 "\\서버\공유\…"). 없는 파일·조회 실패·드라이브 문자 없는 볼륨은 null.
        /// 자비스 view_file이 "이름만 그림인 링크"나 네트워크를 가리키는 링크를 거르는 데 쓴다(서버 file_view의 realpath와 같은 몫).
        /// 주의: 링크가 네트워크를 가리키면 핸들을 여는 순간 그 접속이 일어난다 — 그래서 호출자는 먼저 글자로 UNC·장치 경로를 거른다.
        /// </summary>
        public static string FinalPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            IntPtr h = IntPtr.Zero;
            try
            {
                h = CreateFileW(path, 0, FileShareAll, IntPtr.Zero, OpenExistingFile, FileFlagBackupSemantics, IntPtr.Zero);
                if (h == IntPtr.Zero || h == new IntPtr(-1)) { h = IntPtr.Zero; return null; }
                var sb = new StringBuilder(512);
                uint n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                if (n >= sb.Capacity)
                {
                    sb = new StringBuilder((int)n + 1);
                    n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                }
                if (n == 0 || n >= sb.Capacity) return null;
                var p = FromExtendedPath(sb.ToString(0, (int)n));
                return Path.IsPathRooted(p) ? p : null;
            }
            catch (Exception) { return null; }
            finally { if (h != IntPtr.Zero) { try { CloseFileHandle(h); } catch (Exception) { } } }
        }

        /// <summary>"\\?\UNC\서버\공유\a" → "\\서버\공유\a", "\\?\C:\a" → "C:\a", 그 밖은 그대로(순수 — 테스트 대상).</summary>
        public static string FromExtendedPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            if (p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + p.Substring(8);
            if (p.StartsWith(@"\\?\", StringComparison.Ordinal) && p.Length > 6 && p[5] == ':') return p.Substring(4);
            return p;
        }

        // ── 헬퍼: 창 ─────────────────────────────────────────────────────
        /// <summary>창 제목. 제목이 없거나 조회 실패면 "".</summary>
        public static string GetTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>ListWindows 항목 — 핸들·제목·pid·프로세스 이름·화면 rect·모니터 번호(1부터)·최소화 여부.</summary>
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

        /// <summary>창을 rect 위치·크기로 옮긴다(Z순서·포커스는 건드리지 않음) — 창 배치 도구.</summary>
        public static void Place(IntPtr h, RECT r)
            => SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.W, r.H, SWP_NOZORDER | SWP_NOACTIVATE);

        /// <summary>가상 키 한 번 누르기(누름+뗌) — 미디어 키(MediaTools)·단축키 입력(InputTools).</summary>
        public static void Tap(int vk)
        {
            keybd_event((byte)vk, 0, 0, IntPtr.Zero);
            keybd_event((byte)vk, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
        }

        /// <summary>
        /// SendInput(KEYEVENTF_UNICODE)로 문자 단위 입력 — 가상 키가 없는 한글 등도 그대로 타이핑된다.
        /// 모든 입력이 들어갔으면 true. SendInput이 0을 돌려주면(대상이 관리자 권한 창이라 UIPI가 막는 등) 그 글자에서 멈추고 false(D29).
        /// </summary>
        public static bool TypeUnicode(string text)
        {
            int size = Marshal.SizeOf(typeof(INPUT));
            return TypeUnicode(text, (ch, keyUp) => SendInput(1, new[] { UnicodeKey(ch, keyUp) }, size) != 0);
        }

        /// <summary>
        /// TypeUnicode의 누름·뗌 순서(전송 함수를 바꿔 끼우는 테스트 창구). send(글자, 뗌인가)가 false면 그 전송이 실패한 것이다.
        /// 글자마다 누름 뒤 뗌을 보내고, 누름이 실패해도 뗌은 보낸다 — 키가 눌린 채로 남지 않게(K3 검토). 실패가 있었으면 그 글자에서 멈추고 false.
        /// </summary>
        public static bool TypeUnicode(string text, Func<char, bool, bool> send)
        {
            if (send == null) throw new ArgumentNullException(nameof(send));
            if (string.IsNullOrEmpty(text)) return true;
            foreach (var ch in text)
            {
                bool down = send(ch, false);
                bool up = send(ch, true);   // 누름 결과와 관계없이 보낸다
                if (!down || !up) return false;
            }
            return true;
        }

        /// <summary>KEYEVENTF_UNICODE 키 입력 항목 하나(누름 또는 뗌) — wVk=0, wScan=글자.</summary>
        static INPUT UnicodeKey(char ch, bool keyUp) => new INPUT
        {
            type = INPUT_KEYBOARD,
            ki = new KEYBDINPUT
            {
                wVk = 0, wScan = ch, time = 0, dwExtraInfo = IntPtr.Zero,
                dwFlags = keyUp ? KEYEVENTF_UNICODE | KEYEVENTF_KEYUP : KEYEVENTF_UNICODE,
            },
        };

        // ── 헬퍼: 모니터 ──────────────────────────────────────────────────
        /// <summary>ListMonitors 항목 — HMONITOR·전체 rect·작업 영역·주 모니터 여부·GDI 장치 이름.</summary>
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
        /// <summary>8.3 짧은 경로 → 긴 경로 변환 — LongPath 전용. 존재하는 경로만 받는다.</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetLongPathNameW")]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        /// <summary>
        /// 8.3 짧은 이름(C:\Users\USERNA~1\…)을 긴 이름으로. GetLongPathName은 존재하는 경로만 받으므로,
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
