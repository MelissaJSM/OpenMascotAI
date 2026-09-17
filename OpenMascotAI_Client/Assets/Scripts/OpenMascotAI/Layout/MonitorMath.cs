// ──────────────────────────────────────────────────────────────────────────────
// Layout/MonitorMath.cs
// Win32 모니터/작업 영역 좌표(가상 데스크톱, y 아래로) → Unity 창 로컬 Rect(y 위로) 변환 — 순수 계산.
// Windows/Display/WorkAreaProvider가 GetMonitorInfo 결과를 넘겨 상태등 도킹용 작업 영역을 얻는다.
// EN: Pure conversion of Win32 monitor/work-area rects (virtual-desktop, y-down) into Unity window-local
//     rects (y-up). Used by WorkAreaProvider to dock the status lights above the taskbar.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// Win32 모니터 좌표(가상 데스크톱, 원점 좌상단·y 아래로) → Unity 창 로컬 좌표
    /// (원점 좌하단·y 위로) 변환 — 순수 로직.
    ///
    /// 앱 창은 대상 모니터를 통째로 덮는 전체화면 창이므로 "창 로컬" = "모니터 로컬"이다.
    /// 보조 모니터는 가상 좌표가 음수일 수 있어 반드시 rcMonitor 원점 기준 상대화가 필요하다
    /// (SPI_GETWORKAREA는 주 모니터 전용이라 여기로 대체).
    /// </summary>
    public static class MonitorMath
    {
        /// <summary>rcMonitor/rcWork(가상 데스크톱 픽셀) → 작업 영역 Rect(모니터 로컬, 원점 좌하단).</summary>
        public static Rect WorkAreaToUnity(
            int monLeft, int monTop, int monRight, int monBottom,
            int workLeft, int workTop, int workRight, int workBottom)
        {
            // 모니터 원점 기준으로 상대화한 뒤 y축을 뒤집는다(Win32 top → Unity height - top).
            int height = monBottom - monTop;
            float left = workLeft - monLeft;
            float right = workRight - monLeft;
            float top = workTop - monTop;
            float bottom = workBottom - monTop;
            return Rect.MinMaxRect(left, height - bottom, right, height - top);
        }
    }
}
