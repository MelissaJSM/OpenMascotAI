using System;
using System.Diagnostics;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    public sealed class PsResult { public int ExitCode; public string Stdout = ""; public string Stderr = ""; public bool TimedOut; public string Combined => (Stdout + (Stderr.Length > 0 ? "\n" + Stderr : "")).Trim(); }

    /// <summary>내부용 PowerShell/cmd 실행기(숨김 창, 타임아웃, UTF-8). 사용자용 run_powershell 도구도 이걸 쓰지만 확인은 디스패처가 한다.</summary>
    public static class PsRunner
    {
        public static string Q(string s) => (s ?? "").Replace("'", "''");   // PowerShell 단일따옴표 이스케이프

        public static PsResult Run(string script, int timeoutSec)
        {
            // UTF-8 출력 강제 + 스크립트는 Base64(-EncodedCommand)로 넘겨 따옴표 문제를 없앤다
            string pre = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; ";
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(pre + script));
            return Exec("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {enc}", timeoutSec);
        }

        public static PsResult RunCmd(string cmd, int timeoutSec)
            => Exec("cmd.exe", "/d /c chcp 65001>nul & " + cmd, timeoutSec);

        static PsResult Exec(string file, string args, int timeoutSec)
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
                if (!p.WaitForExit(Math.Max(1, timeoutSec) * 1000))
                {
                    r.TimedOut = true;
                    try { p.Kill(); } catch { }
                    r.ExitCode = -1; r.Stderr = "timeout";
                    return r;
                }
                r.ExitCode = p.ExitCode; r.Stdout = so.Result; r.Stderr = se.Result;
            }
            catch (Exception e) { r.ExitCode = -2; r.Stderr = e.Message; }
            return r;
        }
    }
}
