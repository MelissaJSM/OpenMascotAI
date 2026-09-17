// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisDispatcher.cs
// 자비스 도구 디스패처 — 서버 tool_request 1건을 허용 검사·위험 판정·확인·실행·기록으로 처리해 tool_result를 만든다.
// JarvisHost.RunOne(큐에서 하나씩)이 HandleAsync를, 루틴 러너(Tools/RoutineTools)가 RunStepAsync/StepNeedsConfirm을 부른다.
// EN: Executes one server tool_request end to end (category gate → risk group → confirm → run with timeout →
//     truncate → tool_result) and records undo/recent-call entries. Driven by JarvisHost's per-turn queue.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;
using OpenMascotAI.Localization;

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
        /// <summary>세션 되돌리기 저널 — 성공한 결과의 Undo를 쌓는다(null이면 기록하지 않는다).</summary>
        readonly JarvisUndoJournal _undo;
        /// <summary>세션 최근 실행 기록 — 루틴 저장(last_n)의 원천(null이면 기록하지 않는다).</summary>
        readonly JarvisRecentCalls _recent;
        /// <summary>"다시 묻지 않기"로 기억한 허용 — (도구, 대상) 단위로 확인을 건너뛴다(null이면 기능 없음).</summary>
        readonly JarvisConfirmAllow _allow;
        /// <summary>테스트용 — 설정의 toolTimeoutSec 대신 쓸 ms(0이면 설정값).</summary>
        public int TimeoutOverrideMs;

        /// <summary>협력자를 주입한다. undo·recent·allow는 선택(테스트에서는 생략) — null이면 해당 기능을 건너뛴다.</summary>
        public JarvisDispatcher(JarvisToolRegistry registry, IJarvisHost host, JarvisExecutionLog log, JarvisUndoJournal undo = null,
                                JarvisRecentCalls recent = null, JarvisConfirmAllow allow = null)
        { _registry = registry; _host = host; _log = log; _undo = undo; _recent = recent; _allow = allow; }

        /// <summary>
        /// tool_request 1건의 진입점. 어떤 예외도 밖으로 내지 않고 tool_result로 바꾼다 —
        /// ct 취소는 "superseded", 그 밖의 예외는 "exception: …". 끝나면 실행 로그·로그창 한 줄을 메인스레드에서 남긴다.
        /// 어느 스레드에서 불러도 되며, 결과 컨티뉴에이션은 원 컨텍스트로 돌아오지 않는다(ConfigureAwait(false)).
        /// </summary>
        public async Task<ToolResultPayload> HandleAsync(ToolRequestMsg req, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            ToolResultPayload result;
            string summary = "";
            try
            {
                // req.ParseArgs()/Summarize도 try 안에서 — 잘못된 args_json 등은 tool_result의
                // exception: 결과로 이어져야지, HandleAsync 자체를 죽여선 안 된다.
                var args = req.ParseArgs();
                summary = Summarize(args);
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

            var entry = new JarvisExecutionEntry { Tool = req.name, Summary = summary, Ok = result.ok, Error = result.error, ElapsedMs = sw.ElapsedMilliseconds };
            // 실패 시 상세(output)도 함께 — 코드만 남기면 원인 조사가 서버 로그·재현에 의존하게 된다
            // (실측 2026-08-28: launch_failed의 실제 예외 문구가 어디에도 안 남아 IL2CPP 원인 추적이 늦어졌다).
            var detail = !result.ok && !string.IsNullOrEmpty(result.output) ? " — " + result.output : "";
            var line = $"[JARVIS] {req.name}({summary}) → {(result.ok ? "ok" : "err:" + result.error + detail)} ({sw.ElapsedMilliseconds}ms)";
            var settings = _host?.Settings;
            if (_host != null)
            {
                // JarvisExecutionLog와 IJarvisHost.Log는 메인스레드 전용 계약이다(UI 바인딩). 도구가
                // 스레드풀에서 끝났더라도 로그 꼬리는 반드시 메인스레드로 되돌려 남긴다.
                // 종료 중이면 RunOnMainAsync가 취소된 태스크를 준다 — 로그 한 줄 때문에 이미 끝난
                // 결과가 exception으로 뒤바뀌면 안 되므로 여기서 삼킨다(로그만 포기).
                try
                {
                    await _host.RunOnMainAsync(() =>
                    {
                        _log?.Add(entry);
                        if (settings?.showInLog != false) _host.Log(line);
                        return 0;
                    }).ConfigureAwait(false);
                }
                catch (Exception) { }   // 로그는 메인스레드 전용이라 여기서 대신 남길 수도 없다
            }
            else
            {
                _log?.Add(entry);
            }
            return result;
        }

        /// <summary>
        /// 처리 본체(예외는 HandleAsync가 받는다): 도구 조회 → 자비스 ON·카테고리 허용 → RiskGroup(실패는 "unknown"=확인)
        /// → 확인 필요 시 기억한 허용 검사 또는 확인 패널 → ExecuteAsync → tool_result 변환.
        /// </summary>
        async Task<ToolResultPayload> HandleCore(ToolRequestMsg req, ToolArgs args, CancellationToken ct)
        {
            var settings = _host.Settings;
            var tool = _registry.Find(req.name);
            if (tool == null) return ToolResultPayload.Failure(req.call_id, "not_implemented");
            // 클라 설정이 최종이다(스펙 §5) — 서버가 자비스를 켠 채로 요청을 보내도, 여기서 꺼져 있으면 아무것도 하지 않는다.
            if (settings == null || !settings.enabled) return ToolResultPayload.Failure(req.call_id, "jarvis_disabled", "자비스 모드가 꺼져 있어요");   // loc-ignore
            if (!settings.IsCategoryAllowed(tool.Category)) return ToolResultPayload.Failure(req.call_id, "category_disabled");

            string group;
            try { group = tool.RiskGroup(args); }
            catch (Exception e)
            {
                // Fail-closed: 위험 그룹 판정이 죽으면 "안전"이 아니라 "모름"으로 취급해 한 번 더 묻는다.
                group = "unknown";
                _host?.Log($"[JARVIS] {req.name} RiskGroup 실패 — 확인으로 처리: {e.Message}");   // loc-ignore
            }
            if (JarvisRiskPolicy.ShouldConfirm(req.risk, group, settings))
            {
                // "다시 묻지 않기"로 기억한 (도구, 대상) — 그룹 토글과 달리 이 대상만 건너뛴다(3차 스펙 §2.3).
                // 설정이 꺼져 있으면 기억도 적용하지 않고, 기억할 수 없는 그룹(app_exit·unknown)은 애초에 보지 않는다(fail-closed).
                if (_allow != null && settings.confirmRemember && JarvisConfirmAllow.CanRememberGroup(group) && _allow.IsAllowed(tool.Name, args))
                {
                    await LogOnMainAsync($"[JARVIS] 기억한 허용으로 확인 생략: {tool.Name}({JarvisConfirmAllow.TargetOf(tool.Name, args)})").ConfigureAwait(false);   // loc-ignore
                }
                else
                {
                    string detail = tool.Category == JarvisCategories.Shell ? (args.GetString("script") ?? args.GetString("cmd") ?? "") : null;
                    if (detail == null) { try { detail = (tool as Tools.ToolBase)?.ConfirmDetail(args); } catch (Exception) { detail = null; } }
                    var creq = new ConfirmRequest
                    {
                        ToolName = tool.Name,
                        Title = Loc.T("정말 할까요?"),
                        Message = BuildConfirmMessage(tool.Name, args),
                        Detail = detail,
                        WaitSec = settings.confirmWaitSec,
                        CanRemember = _allow != null && settings.confirmRemember && JarvisConfirmAllow.CanRememberGroup(group),
                    };
                    bool yes = await _host.ConfirmAsync(creq, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    // 거부와 시간 초과는 서버가 다르게 이어 말해야 한다("싫으시면 말고" vs "대답이 없어서 안 했어요").
                    if (!yes) return ToolResultPayload.Failure(req.call_id, creq.TimedOut ? "confirm_timeout" : "denied_by_user");
                    if (creq.Remember && creq.CanRemember)
                    {
                        _allow.Add(tool.Name, args, group);
                        await LogOnMainAsync($"[JARVIS] 다음부터 묻지 않음: {tool.Name}({JarvisConfirmAllow.TargetOf(tool.Name, args)})").ConfigureAwait(false);   // loc-ignore
                    }
                }
            }

            var outcome = await ExecuteAsync(tool, args, ct, record: true).ConfigureAwait(false);
            return outcome.Ok
                ? ToolResultPayload.Success(req.call_id, outcome.Output)
                : ToolResultPayload.Failure(req.call_id, outcome.Error, outcome.Output);
        }

        /// <summary>
        /// 루틴 단계 실행 — 카테고리 허용만 검사하고 확인은 하지 않는다(러너가 단계 위험을 모아 이미 한 번 물었다).
        /// 최근 실행 기록에는 넣지 않는다(루틴이 루틴으로 다시 저장되는 순환 방지).
        /// </summary>
        public async Task<ToolOutcome> RunStepAsync(string toolName, ToolArgs args, CancellationToken ct)
        {
            var tool = _registry.Find(toolName);
            if (tool == null) return ToolOutcome.Failure("not_implemented", $"'{toolName}' 도구가 없어요");   // loc-ignore
            var settings = _host?.Settings;
            if (settings == null || !settings.enabled) return ToolOutcome.Failure("jarvis_disabled", "자비스 모드가 꺼져 있어요");   // loc-ignore
            if (!settings.IsCategoryAllowed(tool.Category)) return ToolOutcome.Failure("category_disabled", $"'{tool.Category}' 종류는 설정에서 꺼져 있어요");   // loc-ignore
            return await ExecuteAsync(tool, args, ct, record: false).ConfigureAwait(false);
        }

        /// <summary>루틴 단계가 확인 대상인지 — 클라 RiskGroup(판정 실패는 "unknown"=확인)·설정·기억한 허용을 본다.</summary>
        public bool StepNeedsConfirm(IJarvisTool tool, ToolArgs args)
        {
            string group;
            try { group = tool.RiskGroup(args); } catch (Exception) { group = "unknown"; }
            var settings = _host?.Settings;
            if (!JarvisRiskPolicy.ShouldConfirm("safe", group, settings)) return false;
            return !(_allow != null && settings != null && settings.confirmRemember && JarvisConfirmAllow.CanRememberGroup(group) && _allow.IsAllowed(tool.Name, args));
        }

        /// <summary>IJarvisHost.Log는 메인스레드 전용 계약 — ConfigureAwait(false) 뒤라 스레드풀일 수 있어 되돌려 남긴다(종료 중이면 포기).</summary>
        async Task LogOnMainAsync(string line)
        {
            if (_host == null) return;
            try { await _host.RunOnMainAsync(() => { _host.Log(line); return 0; }).ConfigureAwait(false); }
            catch (Exception) { }
        }

        /// <summary>
        /// 실행 본체: 메인스레드/스레드풀, 타임아웃(× TimeoutSteps), 성공 시 undo 저널·최근 기록.
        /// 타임아웃은 Failure("timeout"), 상위 취소(ct)는 OperationCanceledException으로 나간다.
        /// </summary>
        async Task<ToolOutcome> ExecuteAsync(IJarvisTool tool, ToolArgs args, CancellationToken ct, bool record)
        {
            var settings = _host?.Settings;
            int steps = 1;
            try { steps = Math.Max(1, (tool as Tools.ToolBase)?.TimeoutSteps(args) ?? 1); } catch (Exception) { steps = 1; }
            int baseMs = TimeoutOverrideMs > 0 ? TimeoutOverrideMs : Math.Max(1, settings?.toolTimeoutSec ?? 30) * 1000;
            long budget = (long)baseMs * steps;
            // 직접 호출은 확인이 이 시계 밖(HandleCore)에서 끝나지만, 스스로 패널을 띄우는 도구(routine run)는
            // 사용자가 읽는 시간이 예산 안에 든다 — 서버 대기(chat._client_tool_wait)와 같이 확인 시간 + 여유를 더한다.
            bool confirmsInside = false;
            try { confirmsInside = (tool as Tools.ToolBase)?.ConfirmsInside(args) ?? false; } catch (Exception) { confirmsInside = false; }
            if (confirmsInside) budget += ((long)Math.Max(0, settings?.confirmWaitSec ?? 30) + 5) * 1000;
            int timeoutMs = (int)Math.Min(int.MaxValue, budget);
            var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task<ToolOutcome> run = tool.NeedsMainThread
                ? _host.RunOnMainAsync(() => tool.RunAsync(args, _host, linked.Token)).Unwrap()
                : Task.Run(() => tool.RunAsync(args, _host, linked.Token), linked.Token);

            using var delayCts = CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
            var delay = Task.Delay(timeoutMs, delayCts.Token);
            var finished = await Task.WhenAny(run, delay).ConfigureAwait(false);
            if (finished == run)
            {
                delayCts.Cancel();
                try
                {
                    var outcome = await run.ConfigureAwait(false);   // 예외는 HandleAsync에서 처리
                    if (outcome != null && outcome.Ok)
                    {
                        if (outcome.Undo != null)
                            _undo?.Push(new UndoEntry { Tool = tool.Name, Description = outcome.UndoDescription ?? tool.Name, Revert = outcome.Undo });
                        if (record && IsRecordable(tool)) _recent?.Record(tool.Name, args.ToDictionary());
                    }
                    return outcome ?? ToolOutcome.Failure("exception: null outcome");
                }
                finally
                {
                    linked.Dispose();
                }
            }

            // 타임아웃 또는 상위 취소(ct)로 포기 — run이 아직 linked.Token을 참조 중일 수 있으니,
            // run이 실제로 끝난 뒤에(컨티뉴에이션) linked를 정리한다(더 이상 관찰하지 않는 예외는 흡수).
            linked.Cancel();
            run.ContinueWith(t => { _ = t.Exception; linked.Dispose(); }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            ct.ThrowIfCancellationRequested();
            return ToolOutcome.Failure("timeout");
        }

        /// <summary>최근 실행 기록·루틴 단계로 쓸 수 있는 도구 — 마스코트 자신(self)과 화면 캡처(screen)는 제외.</summary>
        static bool IsRecordable(IJarvisTool tool)
            => tool.Category != JarvisCategories.Self && tool.Category != JarvisCategories.Screen;

        /// <summary>확인 패널 첫 줄 — 도구별로 사람이 읽을 문장을 만든다(테스트가 문구 분기를 지킨다).</summary>
        public static string BuildConfirmMessage(string tool, ToolArgs args)
        {
            switch (tool)
            {
                case "power": return Loc.F("전원 동작 '{0}'을(를) 실행할까요?", args.GetString("action"));
                case "move_to_recycle_bin": return Loc.F("'{0}'을(를) 휴지통으로 보낼까요?", args.GetString("path"));
                case "empty_recycle_bin": return Loc.T("휴지통을 비울까요?");
                case "kill_process": return Loc.F("'{0}' 프로세스를 강제 종료할까요?", args.GetString("name_or_pid"));
                case "close_app": return Loc.F("'{0}'을(를) 강제 종료할까요?", args.GetString("name"));
                case "write_text_file": return Loc.F("'{0}' 파일을 덮어쓸까요?", args.GetString("path"));
                case "copy": case "move": return Loc.F("'{0}'에 이미 파일이 있어요. 덮어쓸까요?", args.GetString("dst"));
                case "run_powershell": return Loc.T("아래 PowerShell 스크립트를 실행할까요?");
                case "run_command": return Loc.T("아래 명령을 실행할까요?");
                case "type_text": return Loc.F("활성 창에 텍스트를 입력할까요? \"{0}\"", Trim(args.GetString("text"), 60));
                case "send_hotkey": return Loc.F("단축키 '{0}'를 보낼까요?", args.GetString("keys"));
                case "press_key": return Loc.F("키 '{0}'를 누를까요?", args.GetString("key"));
                case "toggle_wifi": return args.GetBool("on") ? Loc.T("Wi-Fi를 켤까요?") : Loc.T("Wi-Fi를 끌까요?");
                case "toggle_bluetooth": return args.GetBool("on") ? Loc.T("블루투스를 켤까요?") : Loc.T("블루투스를 끌까요?");
                case "delete_note": return Loc.T("메모를 삭제할까요?");
                // routine — save/delete만 여기 온다(run은 러너가 단계를 모아 스스로 묻는다).
                case "routine":
                {
                    var act = (args.GetString("action") ?? "").Trim().ToLowerInvariant();
                    if (act == "save") return Loc.F("'{0}' 루틴을 저장할까요?", args.GetString("name"));
                    if (act == "delete") return Loc.F("'{0}' 루틴을 지울까요?", args.GetString("name"));
                    break;
                }
                // app_exit — 앱이 죽으면 되돌릴 방법이 없다. 종료와 재시작은 되돌림 비용이 달라 문장을 나눈다.
                case "mascot":
                {
                    var kind = JarvisShutdownSchedule.Parse(args.GetString("action"));
                    if (kind == JarvisShutdownKind.Quit) return Loc.T("지금 마스코트를 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.");
                    if (kind == JarvisShutdownKind.Restart) return Loc.T("마스코트를 다시 시작할까요?");
                    // mascot_mode — 되돌릴 수 있지만 대화의 인상이 통째로 바뀐다. 무엇이 바뀌는지 함께 말한다.
                    var act = JarvisMascotActions.Normalize(args.GetString("action"));
                    if (act == JarvisMascotActions.SetCharacter)
                        return Loc.F("캐릭터를 '{0}'(으)로 바꿀까요? 지금 대화 말투와 목소리가 바뀌어요.", args.GetString("value"));
                    if (act == JarvisMascotActions.ToggleThink && JarvisMascotActions.TryParseOnOff(args.GetString("value"), out bool on))
                        return on ? Loc.T("생각 모드를 켤까요? 켜면 답이 느려지는 대신 더 오래 생각해요.") : Loc.T("생각 모드를 끌까요? 켜면 답이 느려지는 대신 더 오래 생각해요.");
                    if (act == JarvisMascotActions.ToggleObserve && JarvisMascotActions.TryParseOnOff(args.GetString("value"), out bool obs))
                        return obs ? Loc.T("관찰 모드를 켤까요? 켜면 화면을 지켜보다가 먼저 말을 걸어요.") : Loc.T("관찰 모드를 끌까요? 켜면 화면을 지켜보다가 먼저 말을 걸어요.");
                    break;   // 그 밖의 mascot 동작(값 없는 toggle_think·toggle_observe 포함)은 아래 기본 문장
                }
            }
            return Loc.F("'{0}'을(를) 실행할까요? ({1})", tool, Summarize(args));
        }

        /// <summary>n자 초과분을 "…"로 접는다(로그·확인 문구용).</summary>
        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");

        /// <summary>인자를 "k=v, k=v" 한 줄(≤120자)로 — 실행 로그·기본 확인 문장에 쓴다. 키·값은 각 40자에서 접는다.</summary>
        public static string Summarize(ToolArgs args)
        {
            var sb = new StringBuilder();
            foreach (var k in args.Keys)
            {
                if (sb.Length > 120) break;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(Trim(k, 40)).Append('=').Append(Trim(args.GetString(k, ""), 40));
            }
            return Trim(sb.ToString(), 120);
        }
    }
}
