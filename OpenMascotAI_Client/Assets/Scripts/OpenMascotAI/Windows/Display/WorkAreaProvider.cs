// ──────────────────────────────────────────────────────────────────────────────
// Windows/Display/WorkAreaProvider.cs
// 작업표시줄을 뺀 작업 영역을 Unity 스크린 좌표(좌하단 원점)로 돌려준다 — 창이 속한 모니터 기준(MonitorInterop), 핸들 없으면 SPI_GETWORKAREA.
// StatusDock(상태등 도킹)이 부른다. 좌표 변환은 Layout.MonitorMath.WorkAreaToUnity(순수, 테스트 대상).
// EN: Returns the taskbar-free work area in Unity screen coordinates, based on the monitor under the app window
//     (SPI_GETWORKAREA fallback when there is no handle). Used by StatusDock; the math lives in MonitorMath.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using UnityEngine;

using OpenMascotAI.Native;
namespace OpenMascotAI.Windows.Display
{
    /// <summary>
    /// 작업표시줄을 뺀 화면 영역(작업 영역)을 Unity 스크린 좌표로 알려준다.
    ///
    /// 왜 필요한가: 앱 창은 화면 전체를 덮는 투명 창이라 Screen.height가 작업표시줄까지
    /// 포함한다. 그래서 화면 바닥을 기준으로 UI를 붙이면 작업표시줄 위에 겹쳐 그려진다
    /// (실측 — 상태등이 시계·트레이 아이콘과 뒤엉켜 오히려 안 보였다).
    ///
    /// 윈도우가 아니거나 값을 신뢰할 수 없으면 화면 전체를 돌려준다 — 겹쳐 보일지언정
    /// 엉뚱한 곳으로 사라지지는 않게 한다.
    ///
    /// 창이 속한 모니터 기준으로 계산한다(보조 모니터 지원) — 핸들이 없으면 주 모니터 SPI 폴백.
    /// </summary>
    public static class WorkAreaProvider
    {
        /// <summary>작업 영역이 화면의 이 비율보다 작으면 값을 의심하고 버린다.</summary>
        const float MinPlausibleRatio = 0.5f;

        /// <summary>
        /// 작업 영역 — 원점 좌하단, 픽셀. 실패하면 (0,0,width,height).
        /// 화면 크기는 호출자가 넘긴다(Screen.width/height는 메인 스레드 전용이라 테스트 곤란).
        /// </summary>
        public static Rect Get(int screenWidth, int screenHeight)
        {
            var full = new Rect(0f, 0f, screenWidth, screenHeight);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                Rect area;
                // 창이 속한 모니터 기준(보조 모니터 지원). SPI_GETWORKAREA는 주 모니터 전용이라
                // 핸들을 못 얻은 경우에만 폴백으로 쓴다.
                if (MonitorInterop.TryGetMonitorRects(TransparentApp.MainWindowHandle,
                        out var mon, out var work))
                {
                    area = OpenMascotAI.Layout.MonitorMath.WorkAreaToUnity(
                        mon.Left, mon.Top, mon.Right, mon.Bottom,
                        work.Left, work.Top, work.Right, work.Bottom);
                }
                else if (SystemParametersInfo(SpiGetWorkArea, 0, out var wa, 0))
                {
                    // Win32 RECT는 원점이 좌상단이고 y가 아래로 자란다 — Unity와 y가 뒤집혀 있다.
                    float left = wa.Left;
                    float right = screenWidth - wa.Right;
                    float bottom = screenHeight - wa.Bottom;   // 작업표시줄이 아래에 있을 때의 높이
                    float top = wa.Top;
                    area = Rect.MinMaxRect(left, bottom, screenWidth - right, screenHeight - top);
                }
                else return full;

                if (area.width < screenWidth * MinPlausibleRatio ||
                    area.height < screenHeight * MinPlausibleRatio)
                {
                    Debug.LogWarning($"[WorkArea] 값이 이상해 무시한다 — {area} / 화면 {screenWidth}x{screenHeight}");
                    return full;
                }
                return area;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WorkArea] 조회 실패 — 화면 전체를 쓴다: " + e.Message);
                return full;
            }
#else
            // 에디터에서는 게임 뷰가 화면을 덮지 않으므로 작업표시줄을 뺄 이유가 없다.
            return full;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        const uint SpiGetWorkArea = 0x0030;   // SPI_GETWORKAREA — 주 모니터 작업 영역

        /// <summary>시스템 매개변수 조회(RECT 출력판) — 주 모니터 작업 영역 폴백.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfo(uint action, uint param, out MonitorInterop.Rect32 result, uint winIni);
#endif
    }
}
