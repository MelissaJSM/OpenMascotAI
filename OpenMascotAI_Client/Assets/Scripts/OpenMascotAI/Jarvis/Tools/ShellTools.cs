// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ShellTools.cs
// 자비스 도구 — 셸 실행(run_powershell·run_command). 항상 확인(powershell 그룹, 스크립트 전문은 디스패처가 패널에 붙인다),
// 스레드풀에서 PsRunner로 돌린다. 카테고리(shell)가 꺼져 있으면 디스패처가 도구 진입 전에 막는다.
// EN: Jarvis shell tools — run_powershell / run_command. Always confirmed (risk group "powershell"), executed on the
//     thread pool through PsRunner with the shorter of the model's timeout and the toolTimeoutSec setting.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>셸 도구(run_powershell·run_command) — 둘 다 위험 그룹 powershell(항상 확인).</summary>
    public static class ShellTools
    {
        /// <summary>run_powershell(script, timeout)·run_command(cmd) — 둘 다 Task.Run으로 스레드풀에서 PsRunner를 부른다.</summary>
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("run_powershell", JarvisCategories.Shell, (a, h, ct) => Task.Run(() =>
            {
                var script = a.GetString("script");
                if (string.IsNullOrWhiteSpace(script)) return ToolOutcome.Failure("missing script");
                var r = PsRunner.Run(script, Timeout(a.GetInt("timeout", 30), h), ct);
                return FromResult(r);
            }, ct), risk: _ => JarvisRiskGroups.Powershell);

            yield return new LambdaTool("run_command", JarvisCategories.Shell, (a, h, ct) => Task.Run(() =>
            {
                var cmd = a.GetString("cmd");
                if (string.IsNullOrWhiteSpace(cmd)) return ToolOutcome.Failure("missing cmd");
                var r = PsRunner.RunCmd(cmd, Timeout(30, h), ct);
                return FromResult(r);
            }, ct), risk: _ => JarvisRiskGroups.Powershell);
        }

        /// <summary>
        /// 실행 시간 상한 — 도구 자체 타임아웃(설정 toolTimeoutSec)을 넘겨 봐야 디스패처가 먼저 포기하고
        /// 프로세스만 남는다. 모델이 보낸 timeout과 설정값 중 짧은 쪽을 쓴다.
        /// </summary>
        static int Timeout(int requested, IJarvisHost host)
        {
            int want = Math.Max(1, Math.Min(300, requested));
            int cap = host?.Settings != null ? Math.Max(1, host.Settings.toolTimeoutSec) : want;
            return Math.Min(want, cap);
        }

        /// <summary>PsResult → ToolOutcome. 취소·타임아웃·0이 아닌 종료 코드는 실패(코드 "canceled"/"timeout"/"exit N"), 빈 출력은 "(no output)".</summary>
        static ToolOutcome FromResult(PsResult r)
        {
            if (r.Canceled) return ToolOutcome.Failure("canceled", r.Stdout);
            if (r.TimedOut) return ToolOutcome.Failure("timeout", r.Stdout);
            if (r.ExitCode != 0) return ToolOutcome.Failure("exit " + r.ExitCode, r.Combined);
            var output = r.Combined;
            return ToolOutcome.Success(string.IsNullOrEmpty(output) ? "(no output)" : output);
        }
    }
}
