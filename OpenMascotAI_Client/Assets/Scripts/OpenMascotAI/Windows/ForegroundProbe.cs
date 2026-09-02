using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 활성 창(프로세스명·제목)과 사용자 유휴 시간 조회(스펙 2026-09-02 §5-1).
    /// 자체 P/Invoke를 둔다(KakaoPopupWatcher와 같은 방식) — 자비스 asmdef의 Win32에 의존하지 않는다.
    /// 프로세스명은 Process.GetProcessById(pid).ProcessName — 자비스 WindowQuery.Live와 같은 경로로 실빌드(IL2CPP)에서 확인된 방식.
    /// 모든 실패는 빈 값/0으로 흡수한다(캡처를 막지 않는다).
    /// </summary>
    public static class ForegroundProbe
    {
        const int MaxTitleChars = 200;

        // 조회 실패 로그는 1회만(스펙 §6) — 프로세스 수명 동안 유지
        static bool s_loggedQueryFailure;

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        /// <summary>활성 창의 프로세스명·제목(제목 200자 절단). 메인 스레드에서 부른다.</summary>
        public static ScreenMeta Query()
        {
            try
            {
                var h = GetForegroundWindow();
                if (h == IntPtr.Zero) return ScreenMeta.Empty;

                var sb = new StringBuilder(MaxTitleChars + 1);   // GetWindowText는 nMaxCount-1자까지 복사
                GetWindowText(h, sb, MaxTitleChars + 1);

                string proc = "";
                GetWindowThreadProcessId(h, out int pid);
                if (pid > 0)
                {
                    try { using var p = Process.GetProcessById(pid); proc = p.ProcessName ?? ""; }
                    catch (Exception) { proc = ""; }
                }
                return new ScreenMeta(proc, sb.ToString());
            }
            catch (Exception e)
            {
                if (!s_loggedQueryFailure)
                {
                    s_loggedQueryFailure = true;   // 스펙 §6: 빈 메타로 계속 보내되 원인은 1회만 남긴다
                    DebugLog.Verbose($"[ForegroundProbe] 활성 창 조회 실패(이후 로그 생략): {e.GetType().Name}: {e.Message}");
                }
                return ScreenMeta.Empty;
            }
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
