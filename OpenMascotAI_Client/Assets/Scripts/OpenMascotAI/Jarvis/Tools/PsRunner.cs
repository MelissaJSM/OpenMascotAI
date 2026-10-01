// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/PsRunner.cs
// 자비스 내부용 PowerShell/cmd 동기 실행기 — 숨김 창·UTF-8·타임아웃·취소 시 프로세스 트리 종료.
// ShellTools(run_powershell·run_command)뿐 아니라 SystemTools(테마·shutdown /a)·DisplayTools(밝기)·MediaTools·NetworkTools·BrowserTools가 쓴다.
// 도구가 아니라 헬퍼라 확인창·카테고리 검사는 없다(그건 부르는 도구와 디스패처 몫). 호출 스레드를 막으므로 스레드풀에서 부른다.
// IL2CPP: BCL Process는 UseShellExecute=false + 표준 출력 리다이렉트 경로만 동작한다(UseShellExecute=true는 ShellLaunch가 ShellExecuteW로 우회).
// Process.Kill(entireProcessTree) 오버로드가 없어 taskkill /T로 자식까지 정리한다.
// EN: Synchronous hidden-window PowerShell/cmd runner shared by the shell, system, display, media, network and
//     browser tools. Blocks the calling thread (use from the thread pool); kills the whole process tree on
//     timeout/cancel via taskkill because Unity's .NET profile lacks Process.Kill(entireProcessTree).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>실행 결과. ExitCode -1 = 타임아웃/취소로 죽임, -2 = 시작 자체 실패(Stderr에 예외 메시지). Combined = stdout + stderr(빈 쪽 생략, Trim).</summary>
    public sealed class PsResult { public int ExitCode; public string Stdout = ""; public string Stderr = ""; public bool TimedOut; public bool Canceled; public string Combined => (Stdout + (Stderr.Length > 0 ? "\n" + Stderr : "")).Trim(); }

    /// <summary>내부용 PowerShell/cmd 실행기(숨김 창, 타임아웃, UTF-8). 사용자용 run_powershell 도구도 이걸 쓰지만 확인은 디스패처가 한다.</summary>
    public static class PsRunner
    {
        /// <summary>취소 감시 간격 — 이 단위로 프로세스 종료를 확인한다.</summary>
        const int PollMs = 100;
        /// <summary>프로세스가 끝난 뒤 출력 스트림이 닫히길 기다리는 최대 시간.</summary>
        const int DrainMs = 2000;

        /// <summary>
        /// PowerShell 스크립트 실행(동기). 출력은 UTF-8, 진행 표시줄 억제, -EncodedCommand로 전달. timeoutSec 초과·ct 취소면 프로세스 트리를 죽이고 TimedOut/Canceled로 돌려준다.
        /// env를 주면 자식 프로세스 환경 변수로 넣는다 — 모델이 준 값(탭 제목 등)을 스크립트 문자열에 끼우지 않고 `$env:NAME`으로 읽게 해 스크립트 조립 틈을 없앤다(부록 S5).
        /// </summary>
        public static PsResult Run(string script, int timeoutSec, CancellationToken ct = default, IReadOnlyDictionary<string, string> env = null)
        {
            // UTF-8 출력 강제 + 스크립트는 Base64(-EncodedCommand)로 넘겨 따옴표 문제를 없앤다
            string pre = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; ";
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(pre + script));
            return Exec("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {enc}", timeoutSec, ct, env);
        }

        /// <summary>cmd.exe 한 줄 실행(동기). 코드 페이지를 65001(UTF-8)로 바꾼 뒤 명령을 붙이고, /d로 AutoRun 레지스트리 스크립트를 건너뛴다.</summary>
        public static PsResult RunCmd(string cmd, int timeoutSec, CancellationToken ct = default)
            => Exec("cmd.exe", "/d /c chcp 65001>nul & " + cmd, timeoutSec, ct);

        /// <summary>
        /// 공통 실행 본체 — 숨김 창으로 띄우고 stdout/stderr를 비동기로 읽으며 종료를 기다린다.
        /// 시작 실패는 예외를 삼켜 ExitCode -2로, 시간 초과·취소는 KillTree 뒤 -1로 돌려준다(예외를 밖으로 내지 않는다).
        /// </summary>
        static PsResult Exec(string file, string args, int timeoutSec, CancellationToken ct, IReadOnlyDictionary<string, string> env = null)
        {
            var r = new PsResult();
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                // 자식 환경 변수 주입(부록 S5) — 모델이 준 값을 스크립트에 끼우지 않고 $env:로 읽게 한다. UseShellExecute=false라야 유효하다.
                if (env != null) foreach (var kv in env) psi.EnvironmentVariables[kv.Key] = kv.Value ?? "";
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
