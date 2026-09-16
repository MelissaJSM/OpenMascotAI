using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using OpenMascotAI.Layout;

using OpenMascotAI.Native;
namespace OpenMascotAI.Windows.Display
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
        struct MONITORINFO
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
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

        /// <summary>창이 속한 모니터의 전체/작업 rect. 실패 시 false(호출자가 폴백).</summary>
        public static bool TryGetMonitorRects(IntPtr hWnd, out Rect32 monitor, out Rect32 work)
        {
            monitor = default; work = default;
            if (hWnd == IntPtr.Zero) return false;
            IntPtr hMon = MonitorFromWindow(hWnd, MonitorDefaultToNearest);
            if (hMon == IntPtr.Zero) return false;
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(hMon, ref info)) return false;
            monitor = info.Monitor;
            work = info.Work;
            return true;
        }

        /// <summary>창이 속한 모니터의 HMONITOR (이동 성공 판정용). 실패 시 IntPtr.Zero.</summary>
        public static IntPtr MonitorHandleOf(IntPtr hWnd)
            => hWnd == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(hWnd, MonitorDefaultToNearest);

        // ── 모니터 열거 (리얼톡 캡처 디스플레이, 스펙 2026-09-13 realtalk-capture-monitor §4-3) ──

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX
        {
            public int Size;
            public Rect32 Monitor;
            public Rect32 Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Device;
        }

        const uint MonitorInfoFlagPrimary = 1;

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect32 monitorRect, IntPtr data);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetMonitorInfoEx(IntPtr hMonitor, ref MONITORINFOEX info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        // IL2CPP는 클로저/인스턴스 델리게이트를 네이티브로 마샬할 수 없다 — static + MonoPInvokeCallback, 상태는 GCHandle로.
        static readonly MonitorEnumProc s_monitorEnumProc = OnEnumMonitor;

        sealed class MonitorEnumState
        {
            public readonly List<(Rect32 Bounds, bool Primary, string Device)> Items = new();
        }

        /// <summary>
        /// 연결된 모니터 목록(가상 데스크톱 좌표, 친숙 이름) — CaptureMonitorModel.Sort 순서(주 모니터 먼저, 왼쪽→오른쪽).
        /// 실패는 빈 목록.
        /// </summary>
        public static List<CaptureMonitorModel.Monitor> ListMonitors()
        {
            var state = new MonitorEnumState();
            var gch = GCHandle.Alloc(state);
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, s_monitorEnumProc, GCHandle.ToIntPtr(gch)); }
            finally { gch.Free(); }

            var names = state.Items.Count > 0 ? DisplayConfigNames.GdiToFriendly() : null;
            var result = new List<CaptureMonitorModel.Monitor>(state.Items.Count);
            foreach (var item in state.Items)
            {
                string name = null;
                if (names != null && item.Device != null) names.TryGetValue(item.Device, out name);
                var bounds = CaptureMonitorModel.Region.FromLtrb(item.Bounds.Left, item.Bounds.Top, item.Bounds.Right, item.Bounds.Bottom);
                result.Add(new CaptureMonitorModel.Monitor(name, bounds, item.Primary));
            }
            return CaptureMonitorModel.Sort(result);
        }

        [AOT.MonoPInvokeCallback(typeof(MonitorEnumProc))]
        static bool OnEnumMonitor(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect32 monitorRect, IntPtr data)
        {
            try
            {
                if (!(GCHandle.FromIntPtr(data).Target is MonitorEnumState state)) return true;
                var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
                if (GetMonitorInfoEx(hMonitor, ref info))
                    state.Items.Add((info.Monitor, (info.Flags & MonitorInfoFlagPrimary) != 0, info.Device));
            }
            catch (Exception)
            {
                // 한 모니터 실패가 열거 전체를 끊지 않게
            }
            return true;
        }
    }
}
