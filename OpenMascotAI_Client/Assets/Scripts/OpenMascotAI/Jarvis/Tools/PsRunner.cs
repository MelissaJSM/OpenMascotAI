using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    public sealed class PsResult { public int ExitCode; public string Stdout = ""; public string Stderr = ""; public bool TimedOut; public bool Canceled; public string Combined => (Stdout + (Stderr.Length > 0 ? "\n" + Stderr : "")).Trim(); }

    /// <summary>내부용 PowerShell/cmd 실행기(숨김 창, 타임아웃, UTF-8). 사용자용 run_powershell 도구도 이걸 쓰지만 확인은 디스패처가 한다.</summary>
    public static class PsRunner
    {
        /// <summary>취소 감시 간격 — 이 단위로 프로세스 종료를 확인한다.</summary>
        const int PollMs = 100;
        /// <summary>프로세스가 끝난 뒤 출력 스트림이 닫히길 기다리는 최대 시간.</summary>
        const int DrainMs = 2000;

        public static string Q(string s) => (s ?? "").Replace("'", "''");   // PowerShell 단일따옴표 이스케이프

        public static PsResult Run(string script, int timeoutSec, CancellationToken ct = default)
        {
            // UTF-8 출력 강제 + 스크립트는 Base64(-EncodedCommand)로 넘겨 따옴표 문제를 없앤다
            string pre = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; ";
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(pre + script));
            return Exec("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {enc}", timeoutSec, ct);
        }

        public static PsResult RunCmd(string cmd, int timeoutSec, CancellationToken ct = default)
            => Exec("cmd.exe", "/d /c chcp 65001>nul & " + cmd, timeoutSec, ct);

        static PsResult Exec(string file, string args, int timeoutSec, CancellationToken ct)
        {
            var r = new PsResult();
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                using var p = Process.Start(psi);
                var so = p.StandardOutput.ReadToEndAsync(); var se = p.StandardError.ReadToEndAsync();
                int timeoutMs = Math.Max(1, timeoutSec) * 1000;
                if (!WaitForExit(p, timeoutMs, ct))
                {
                    // 취소(새 채팅 인터럽트)·타임아웃이면 자식까지 통째로 죽인다 — cmd /c가 띄운 손자가 남으면 안 된다.
                    bool canceled = ct.IsCancellationRequested;
                    KillTree(p);
                    r.TimedOut = !canceled; r.Canceled = canceled;
                    r.ExitCode = -1; r.Stderr = canceled ? "canceled" : "timeout";
                    // 버리고 가는 읽기 태스크의 예외는 여기서 관찰한다 — 안 그러면 파이프가 끊기며 난 예외가
                    // GC 뒤 TaskScheduler.UnobservedTaskException으로 올라와 엉뚱한 곳에 로그를 남긴다.
                    _ = so.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    _ = se.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    return r;
                }
                r.ExitCode = p.ExitCode;
                // WaitForExit(ms)는 출력 스트림이 다 읽혔음을 보장하지 않는다 — 잠깐 더 기다리고,
                // 그래도 안 닫히면(파이프를 물고 있는 손자 프로세스 등) 가진 만큼만 쓴다.
                bool drained = so.Wait(DrainMs) & se.Wait(DrainMs);
                r.Stdout = so.IsCompleted ? so.Result : "";
                r.Stderr = se.IsCompleted ? se.Result : "";
                if (!drained) r.TimedOut = true;
            }
            catch (Exception e) { r.ExitCode = -2; r.Stderr = e.Message; }
            return r;
        }

        /// <summary>
        /// 프로세스 트리 종료. Unity의 .NET 프로필에는 Process.Kill(entireProcessTree)가 없어
        /// taskkill /T /F로 자식까지 정리하고, 그래도 남으면 본체만 Kill한다.
        /// </summary>
        static void KillTree(Process p)
        {
            try
            {
                var psi = new ProcessStartInfo("taskkill.exe", $"/PID {p.Id} /T /F") { UseShellExecute = false, CreateNoWindow = true };
                using var t = Process.Start(psi);
                t?.WaitForExit(2000);
            }
            catch (Exception) { }
            try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
        }

        /// <summary>타임아웃까지 기다리되 취소 요청이 오면 곧바로 false — 취소와 타임아웃은 호출자가 ct로 구분한다.</summary>
        static bool WaitForExit(Process p, int timeoutMs, CancellationToken ct)
        {
            if (!ct.CanBeCanceled) return p.WaitForExit(timeoutMs);
            int waited = 0;
            while (waited < timeoutMs)
            {
                if (ct.IsCancellationRequested) return false;
                int slice = Math.Min(PollMs, timeoutMs - waited);
                if (p.WaitForExit(slice)) return true;
                waited += slice;
            }
            return false;
        }
    }
}
