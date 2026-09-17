// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/DisplayTools.cs
// 자비스 display 카테고리 도구(set_brightness·turn_off_display·set_night_light·list_monitors). JarvisToolSet.CreateAll이 등록.
// 확인창 없음·스레드풀 실행. 밝기는 WMI를 PowerShell(PsRunner) 경유로 호출하고(클라에 WMI COM 바인딩을 두지 않으려고),
// 화면 끄기는 Win32 SendMessageTimeout 브로드캐스트, 모니터 목록은 Native.Win32.ListMonitors.
// EN: Display tools. Brightness goes through WMI via PowerShell (laptop panels only) and registers an undo;
//     display-off broadcasts SC_MONITORPOWER with a timeout; night light only opens the Settings page.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 디스플레이 도구(set_brightness·turn_off_display·set_night_light·list_monitors).
    /// 밝기는 WMI(WmiMonitorBrightnessMethods) — 노트북 내장 패널만 지원한다(외장 모니터는 DDC/CI라 안 먹힘).
    /// 야간 모드는 공개 API가 없어(레지스트리 blob) 설정 페이지를 열어주는 것까지만 한다.
    /// </summary>
    public static class DisplayTools
    {
        /// <summary>디스플레이 도구 4종을 만든다. set_brightness는 이전 밝기를 읽을 수 있었을 때만 되돌리기(undo)를 단다.</summary>
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("set_brightness", JarvisCategories.Display, (a, h, ct) =>
            {
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                // 이전 값 — 못 읽으면 되돌리기를 등록하지 않는다.
                int? prev = null;
                try
                {
                    var read = PsRunner.Run("Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightness | Select-Object -First 1 -ExpandProperty CurrentBrightness", 15);
                    if (read.ExitCode == 0 && read.Stderr.Length == 0) prev = SystemTools.ParseFirstInt(read.Stdout);
                }
                catch (Exception) { prev = null; }
                var r = ApplyBrightness(level);
                if (!r.Ok || prev == null || prev.Value == level) return Task.FromResult(r);
                int p = prev.Value;
                return Task.FromResult(r.WithUndo($"밝기: {level}%", () => Task.FromResult(ApplyBrightness(p))));
            });

            yield return new LambdaTool("turn_off_display", JarvisCategories.Display, (a, h, ct) =>
            {
                try
                {
                    // SC_MONITORPOWER lParam 2 = 전원 끔(1=절전, -1=켬)
                    // 브로드캐스트에 SendMessage를 쓰면 응답 없는 창 하나 때문에 메인스레드가 통째로 멈춘다 — 1초 타임아웃.
                    Win32.SendMessageTimeout(Win32.HWND_BROADCAST, Win32.WM_SYSCOMMAND, (IntPtr)Win32.SC_MONITORPOWER, (IntPtr)2,
                                             Win32.SMTO_ABORTIFHUNG, 1000, out _);
                    return Task.FromResult(ToolOutcome.Success("화면을 껐어요 — 마우스나 키보드를 누르면 다시 켜져요"));
                }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("display_off_failed", e.Message)); }
            });

            yield return new LambdaTool("set_night_light", JarvisCategories.Display, (a, h, ct) =>
            {
                bool on = a.GetBool("on", true);
                ShellLaunch.OpenUrl("ms-settings:nightlight");
                return Task.FromResult(ToolOutcome.NotSupported(
                    $"야간 모드는 윈도우가 자동 전환 API를 열어두지 않아 제가 직접 {(on ? "켤" : "끌")} 수 없어요 — 설정 창을 열어뒀으니 스위치만 눌러주세요"));
            });

            yield return new LambdaTool("list_monitors", JarvisCategories.Display,
                (a, h, ct) => Task.FromResult(ToolOutcome.Success(Format(Win32.ListMonitors()))));
        }

        /// <summary>WMI로 밝기를 level(0~100)로 맞춘다. WMI 오류·미지원 패널은 실패가 아니라 NotSupported로 돌려준다(모델이 재시도하지 않게).</summary>
        static ToolOutcome ApplyBrightness(int level)
        {
            try
            {
                // 인스턴스가 없으면 (…) 는 $null이 되고 .WmiSetBrightness 호출이 조용히 죽는다(패널이 여럿일 때도 첫 개만).
                // ForEach-Object로 돌리면 0개일 때는 아무 일도 없고, 여러 개면 전부 적용된다.
                var r = PsRunner.Run($"Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightnessMethods | ForEach-Object {{ $_.WmiSetBrightness(1,{level}) }}", 15);
                if (r.ExitCode != 0 || r.Stderr.Length > 0)
                    return ToolOutcome.NotSupported("이 모니터는 밝기 조절을 지원하지 않아요 — 노트북 내장 화면만 됩니다");
                return ToolOutcome.Success($"brightness: {level}%");
            }
            catch (Exception e) { return ToolOutcome.NotSupported("밝기 조절을 못 했어요: " + e.Message); }
        }

        /// <summary>"1. DISPLAY1 1920x1080 (primary)" — 주 모니터가 1번(Win32.ListMonitors 정렬 기준).</summary>
        public static string Format(List<Win32.MonitorInfo> monitors)
        {
            if (monitors == null || monitors.Count == 0) return "(no monitors)";
            var sb = new StringBuilder();
            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                var name = (m.Device ?? "").Trim();
                if (name.StartsWith(@"\\.\")) name = name.Substring(4);
                if (name.Length == 0) name = "display";
                sb.Append(i + 1).Append(". ").Append(name).Append(' ')
                  .Append(m.Bounds.W).Append('x').Append(m.Bounds.H);
                if (m.Primary) sb.Append(" (primary)");
                if (i < monitors.Count - 1) sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
