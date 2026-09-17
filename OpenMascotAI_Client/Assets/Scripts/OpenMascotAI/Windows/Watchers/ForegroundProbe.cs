// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/ForegroundProbe.cs
// 리얼톡 캡처의 보조 조회 — 활성 창의 프로세스명·제목(ScreenMeta)과 마지막 입력 후 유휴 초. DesktopObserver가 캡처 직전(Query)과
// 매 프레임 게이트(IdleSeconds, 델리게이트로 ObserveSendPolicy에 전달)에서 부른다. 실패는 전부 빈 값/0으로 흡수한다.
// EN: Helper queries for the real-talk capture loop: foreground window process/title (ScreenMeta) and seconds
//     since last user input. Called by DesktopObserver; every failure degrades to empty/0 so capture never stops.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using System.Text;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Layout;

using OpenMascotAI.Native;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>
    /// 활성 창(프로세스명·제목)과 사용자 유휴 시간 조회(스펙 2026-09-02 §5-1).
    /// 자체 P/Invoke를 둔다(KakaoPopupWatcher와 같은 방식) — 자비스 asmdef의 Win32에 의존하지 않는다.
    /// 프로세스명은 Win32Process.NameOf(pid)(QueryFullProcessImageName → Toolhelp 스냅샷) — BCL Process.GetProcessById는 IL2CPP에서
    /// 32비트 앱(카카오톡) 이름을 놓칠 수 있어 자비스 WindowQuery.Live와 함께 스냅샷 경로로 옮겼다(2026-09-11).
    /// 모든 실패는 빈 값/0으로 흡수한다(캡처를 막지 않는다).
    /// </summary>
    public static class ForegroundProbe
    {
        const int MaxTitleChars = 200;   // 제목 절단 길이 — observe 패킷의 title 상한(스펙 §4-2)

        // 조회 실패 로그는 1회만(스펙 §6) — 프로세스 수명 동안 유지
        static bool s_loggedQueryFailure;

        /// <summary>GetLastInputInfo 출력 — dwTime은 마지막 입력 시각의 32비트 틱(GetTickCount 기준).</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        /// <summary>활성 창 핸들.</summary>
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        /// <summary>창 제목(nMaxCount-1자까지) — observe 메타의 title.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        /// <summary>창의 pid — Win32Process.NameOf로 프로세스명을 얻기 위해.</summary>
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        /// <summary>마지막 키보드·마우스 입력 틱 — 유휴 정지 판정.</summary>
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        /// <summary>부팅 후 밀리초(64비트) — LASTINPUTINFO.dwTime과 하위 32비트끼리 뺀다(Environment.TickCount는 뒤집힘).</summary>
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        /// <summary>활성 창의 프로세스명·제목(제목 200자 절단). 메인 스레드에서 부른다.</summary>
        public static ScreenMeta Query()
        {
            try
            {
                return Describe(GetForegroundWindow());
            }
            catch (Exception e)
            {
                LogQueryFailureOnce(e);
                return ScreenMeta.Empty;
            }
        }

        /// <summary>
        /// 캡처 모니터 필터판(스펙 2026-09-13 realtalk-capture-monitor §4-7) — 활성 창이 올라간 모니터가
        /// <paramref name="captureRegion"/>과 같을 때만 창 정보를 채운다. 다른 모니터이거나 판정 실패면 빈 메타
        /// (화면에 없는 창 이름을 LLM에 보내지 않는다). 메인 스레드에서 부른다.
        /// </summary>
        public static ScreenMeta Query(CaptureMonitorModel.Region captureRegion)
        {
            try
            {
                var h = GetForegroundWindow();
                if (h == IntPtr.Zero) return ScreenMeta.Empty;
                if (!MonitorInterop.TryGetMonitorRects(h, out var mon, out _)) return ScreenMeta.Empty;
                if (!CaptureMonitorModel.Region.FromLtrb(mon.Left, mon.Top, mon.Right, mon.Bottom).Equals(captureRegion))
                    return ScreenMeta.Empty;
                return Describe(h);
            }
            catch (Exception e)
            {
                LogQueryFailureOnce(e);
                return ScreenMeta.Empty;
            }
        }

        /// <summary>창 핸들 → ScreenMeta(프로세스명·제목 200자). 핸들이 Zero면 빈 메타.</summary>
        static ScreenMeta Describe(IntPtr h)
        {
            if (h == IntPtr.Zero) return ScreenMeta.Empty;

            var sb = new StringBuilder(MaxTitleChars + 1);   // GetWindowText는 nMaxCount-1자까지 복사
            GetWindowText(h, sb, MaxTitleChars + 1);

            string proc = "";
            GetWindowThreadProcessId(h, out int pid);
            if (pid > 0) proc = Win32Process.NameOf(pid) ?? "";
            return new ScreenMeta(proc, sb.ToString());
        }

        /// <summary>활성 창 조회 예외를 프로세스당 한 번만 Verbose 로그로 남긴다(매 캡처마다 반복 로그 방지).</summary>
        static void LogQueryFailureOnce(Exception e)
        {
            if (s_loggedQueryFailure) return;
            s_loggedQueryFailure = true;   // 스펙 §6: 빈 메타로 계속 보내되 원인은 1회만 남긴다
            DebugLog.Verbose($"[ForegroundProbe] 활성 창 조회 실패(이후 로그 생략): {e.GetType().Name}: {e.Message}");
        }

        /// <summary>마지막 키보드·마우스 입력 후 경과 초. 실패 시 0(유휴 아님).</summary>
        public static double IdleSeconds()
        {
            try
            {
                var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
                if (!GetLastInputInfo(ref info)) return 0;
                // dwTime은 32비트 틱 — 49.7일 래핑을 하위 32비트끼리의 뺄셈으로 흡수한다
                uint now32 = unchecked((uint)GetTickCount64());
                uint elapsed = unchecked(now32 - info.dwTime);
                if (elapsed > int.MaxValue) return 0;   // dwTime이 앞서는 이상 상태(세션 전환 등)는 '유휴 아님'으로 — 실패는 캡처를 막지 않는다
                return elapsed / 1000.0;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
