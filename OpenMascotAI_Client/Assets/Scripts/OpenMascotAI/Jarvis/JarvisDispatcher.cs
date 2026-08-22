using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// tool_request 1건 처리: 카테고리 허용 → 도구 조회 → 위험 판정 → (확인) → 실행(메인/스레드풀, 타임아웃) → 출력 절단 → tool_result.
    /// 동시 실행은 호출자(JarvisHost)가 막는다(턴당 순차). 스펙 §5·§7.1.
    /// </summary>
    public sealed class JarvisDispatcher
    {
        readonly JarvisToolRegistry _registry;
        readonly IJarvisHost _host;
        readonly JarvisExecutionLog _log;
        /// <summary>테스트용 — 설정의 toolTimeoutSec 대신 쓸 ms(0이면 설정값).</summary>
        public int TimeoutOverrideMs;

        public JarvisDispatcher(JarvisToolRegistry registry, IJarvisHost host, JarvisExecutionLog log)
        { _registry = registry; _host = host; _log = log; }

        public async Task<ToolResultPayload> HandleAsync(ToolRequestMsg req, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var args = req.ParseArgs();
            var summary = Summarize(args);
            ToolResultPayload result;
            try
            {
                // ConfigureAwait(false): 이 어셈블리는 순수 로직이라 원 컨텍스트로 돌아올 필요가 없다.
                // Unity EditMode 테스트는 메인스레드에 SynchronizationContext를 깔아두므로, 여기서 캡처한 채
                // 테스트가 .Result/.Wait()로 메인스레드를 막으면 컨티뉴에이션이 못 돌아와 교착된다.
                result = await HandleCore(req, args, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                result = ToolResultPayload.Failure(req.call_id, "superseded");
            }
            catch (Exception e)
            {
                result = ToolResultPayload.Failure(req.call_id, "exception: " + e.Message);
            }
            sw.Stop();
            _log?.Add(new JarvisExecutionEntry { Tool = req.name, Summary = summary, Ok = result.ok, Error = result.error, ElapsedMs = sw.ElapsedMilliseconds });
            _host?.Log($"[JARVIS] {req.name}({summary}) → {(result.ok ? "ok" : "err:" + result.error)} ({sw.ElapsedMilliseconds}ms)");
            return result;
        }

        async Task<ToolResultPayload> HandleCore(ToolRequestMsg req, ToolArgs args, CancellationToken ct)
        {
            var settings = _host.Settings;
            var tool = _registry.Find(req.name);
            if (tool == null) return ToolResultPayload.Failure(req.call_id, "not_implemented");
            if (settings == null || !settings.IsCategoryAllowed(tool.Category)) return ToolResultPayload.Failure(req.call_id, "category_disabled");

            string group = null;
            try { group = tool.RiskGroup(args); } catch { group = null; }
            if (JarvisRiskPolicy.ShouldConfirm(req.risk, group, settings))
            {
                var creq = new ConfirmRequest
                {
                    ToolName = tool.Name,
                    Title = "정말 할까요?",
                    Message = BuildConfirmMessage(tool.Name, args),
                    Detail = tool.Category == JarvisCategories.Shell ? (args.GetString("script") ?? args.GetString("cmd") ?? "") : null,
                    WaitSec = settings.confirmWaitSec,
                };
                bool yes = await _host.ConfirmAsync(creq, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (!yes) return ToolResultPayload.Failure(req.call_id, "denied_by_user");
            }

            int timeoutMs = TimeoutOverrideMs > 0 ? TimeoutOverrideMs : Math.Max(1, settings.toolTimeoutSec) * 1000;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task<ToolOutcome> run = tool.NeedsMainThread
                ? _host.RunOnMainAsync(() => tool.RunAsync(args, _host, linked.Token)).Unwrap()
                : Task.Run(() => tool.RunAsync(args, _host, linked.Token), linked.Token);
            var finished = await Task.WhenAny(run, Task.Delay(timeoutMs, linked.Token)).ConfigureAwait(false);
            if (finished != run)
            {
                ct.ThrowIfCancellationRequested();
                linked.Cancel();
                run.ContinueWith(_ => { }, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                return ToolResultPayload.Failure(req.call_id, "timeout");
            }
            var outcome = await run.ConfigureAwait(false);   // 예외는 HandleAsync에서 처리
            return outcome.Ok
                ? ToolResultPayload.Success(req.call_id, outcome.Output)
                : ToolResultPayload.Failure(req.call_id, outcome.Error, outcome.Output);
        }

        static string BuildConfirmMessage(string tool, ToolArgs args)
        {
            switch (tool)
            {
                case "power": return $"전원 동작 '{args.GetString("action")}'을(를) 실행할까요?";
                case "move_to_recycle_bin": return $"'{args.GetString("path")}'을(를) 휴지통으로 보낼까요?";
                case "empty_recycle_bin": return "휴지통을 비울까요?";
                case "kill_process": return $"'{args.GetString("name_or_pid")}' 프로세스를 강제 종료할까요?";
                case "close_app": return $"'{args.GetString("name")}'을(를) 강제 종료할까요?";
                case "write_text_file": return $"'{args.GetString("path")}' 파일을 덮어쓸까요?";
                case "copy": case "move": return $"'{args.GetString("dst")}'에 이미 파일이 있어요. 덮어쓸까요?";
                case "run_powershell": return "아래 PowerShell 스크립트를 실행할까요?";
                case "run_command": return "아래 명령을 실행할까요?";
                case "type_text": return $"활성 창에 텍스트를 입력할까요? \"{Trim(args.GetString("text"), 60)}\"";
                case "send_hotkey": return $"단축키 '{args.GetString("keys")}'를 보낼까요?";
                case "press_key": return $"키 '{args.GetString("key")}'를 누를까요?";
                case "toggle_wifi": return $"Wi-Fi를 {(args.GetBool("on") ? "켤" : "끌")}까요?";
                case "toggle_bluetooth": return $"블루투스를 {(args.GetBool("on") ? "켤" : "끌")}까요?";
                case "delete_note": return "메모를 삭제할까요?";
                default: return $"'{tool}'을(를) 실행할까요? ({Summarize(args)})";
            }
        }

        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");

        public static string Summarize(ToolArgs args)
        {
            var sb = new StringBuilder();
            foreach (var k in args.Keys)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(k).Append('=').Append(Trim(args.GetString(k, ""), 40));
                if (sb.Length > 120) { sb.Append("…"); break; }
            }
            return sb.ToString();
        }
    }
}
