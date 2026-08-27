using System;
using System.Runtime.InteropServices;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 창이 올라간 모니터의 rcMonitor(전체)·rcWork(작업표시줄 제외)를 가상 데스크톱
    /// 좌표로 알려주는 Win32 래퍼 — TransparentApp(캡처 좌표)·WorkAreaProvider(작업 영역) 공용.
    /// </summary>
    public static class MonitorInterop
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect32 { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo
        {
            public int Size;
            public Rect32 Monitor;
            public Rect32 Work;
            public uint Flags;
        }

        const uint MonitorDefaultToNearest = 2;

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

        /// <summary>창이 속한 모니터의 전체/작업 rect. 실패 시 false(호출자가 폴백).</summary>
        public static bool TryGetMonitorRects(IntPtr hWnd, out Rect32 monitor, out Rect32 work)
        {
            monitor = default; work = default;
            if (hWnd == IntPtr.Zero) return false;
            IntPtr hMon = MonitorFromWindow(hWnd, MonitorDefaultToNearest);
            if (hMon == IntPtr.Zero) return false;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(hMon, ref info)) return false;
            monitor = info.Monitor;
            work = info.Work;
            return true;
        }

        /// <summary>창이 속한 모니터의 HMONITOR (이동 성공 판정용). 실패 시 IntPtr.Zero.</summary>
        public static IntPtr MonitorHandleOf(IntPtr hWnd)
            => hWnd == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(hWnd, MonitorDefaultToNearest);
    }
}
