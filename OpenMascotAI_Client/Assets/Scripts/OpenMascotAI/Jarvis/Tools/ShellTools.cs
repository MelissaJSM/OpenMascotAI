using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>셸 도구(run_powershell·run_command) — 둘 다 위험 그룹 powershell(항상 확인).</summary>
    public static class ShellTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("run_powershell", JarvisCategories.Shell, (a, h, ct) => Task.Run(() =>
            {
                var script = a.GetString("script");
                if (string.IsNullOrWhiteSpace(script)) return ToolOutcome.Failure("missing script");
                int timeout = Math.Max(1, Math.Min(300, a.GetInt("timeout", 30)));
                var r = PsRunner.Run(script, timeout);
                return FromResult(r);
            }, ct), risk: _ => JarvisRiskGroups.Powershell);

            yield return new LambdaTool("run_command", JarvisCategories.Shell, (a, h, ct) => Task.Run(() =>
            {
                var cmd = a.GetString("cmd");
                if (string.IsNullOrWhiteSpace(cmd)) return ToolOutcome.Failure("missing cmd");
                var r = PsRunner.RunCmd(cmd, 30);
                return FromResult(r);
            }, ct), risk: _ => JarvisRiskGroups.Powershell);
        }

        static ToolOutcome FromResult(PsResult r)
        {
            if (r.TimedOut) return ToolOutcome.Failure("timeout", r.Stdout);
            if (r.ExitCode != 0) return ToolOutcome.Failure("exit " + r.ExitCode, r.Combined);
            var output = r.Combined;
            return ToolOutcome.Success(string.IsNullOrEmpty(output) ? "(no output)" : output);
        }
    }
}
