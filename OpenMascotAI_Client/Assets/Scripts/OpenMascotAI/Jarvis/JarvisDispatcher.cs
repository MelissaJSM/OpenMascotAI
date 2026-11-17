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

        /// <summary>이번 턴에 읽기 계열(클립보드·파일·화면·브라우저 주소)이 실행됐는가 — 뒤따르는 반출 계열에 확인을 강제한다(부록 S13).</summary>
        bool _readThisTurn;

        /// <summary>
        /// 내용을 읽어 들이는 도구(반출 표식을 세운다) — 클립보드·파일 본문·화면·그림 파일(view_file, S9)·브라우저 주소. list_dir·find_files 같은
        /// 이름/메타 조회는 제외(본문이 아니다). 서버 실행 도구(read_webpage)는 범위 밖(S3가 대상 주소를 막았다).
        /// 서버 _EXTERNAL_READ_TOOLS(같은 턴의 remember_fact 거부)와 같은 취지 — S9에서 뺀 clipboard_history·ocr_active_window는 목록에서도 뺐다.
        /// </summary>
        static readonly System.Collections.Generic.HashSet<string> ReadTools = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal)
        { "get_clipboard_text", "read_text_file", "search_in_files", "capture_screen", "view_file", "get_browser_url" };

        /// <summary>
        /// 읽은 것을 밖으로 내보낼 수 있는 도구(반출) — 외부 주소 열기·브라우저로 URL 열기·네트워크 요청.
        /// 같은 턴에 읽기가 먼저 있었으면 확인을 거친다(부록 S13). 로컬 상태 조회(get_network_status)는 반출이 아니다.
        /// </summary>
        static readonly System.Collections.Generic.HashSet<string> ExportTools = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal)
        { "open_url", "web_search_open", "open_site", "ping", "speed_test_open" };

        /// <summary>도구가 읽기 계열인가(반출 표식 설정 대상).</summary>
        public static bool IsReadTool(string name) => name != null && ReadTools.Contains(name);
        /// <summary>도구가 반출 계열인가(읽기 뒤 확인 대상).</summary>
        public static bool IsExportTool(string name) => name != null && ExportTools.Contains(name);

        /// <summary>새 채팅·취소 때 턴 단위 표식을 초기화한다(부록 S13·검토 3) — JarvisHost.CancelPending이 부른다.</summary>
        public void ResetTurnGuards() { _readThisTurn = false; _remoteDeniedThisTurn = false; }

        /// <summary>
        /// 다른 기기 서버 동의가 필요하면 그 서버 주소(표시용)를, 필요 없으면 null을 돌려준다(검토 3) — JarvisHost가 주입한다
        /// (서버 주소가 비루프백 + 이 세션에 같은 주소 동의 없음). null이면(주입 안 함·루프백) 확인 없이 기존대로 진행한다.
        /// 판정이 예외를 던지면 묻는 쪽으로 기운다(fail-closed).
        /// </summary>
        public Func<string> RemoteConsentHost;
        /// <summary>원격 서버 동의를 받았을 때 호출 — JarvisHost가 세션 동의(저장 안 함)를 기록한다.</summary>
        public Action<string> RemoteConsentGranted;
        /// <summary>이번 턴에 원격 서버 동의를 거부했는가 — 같은 턴의 다음 도구는 다시 묻지 않고 거부한다(새 채팅·취소 때 초기화).</summary>
        bool _remoteDeniedThisTurn;

        /// <summary>동의가 필요한 원격 서버 주소(필요 없으면 null). 판정 예외는 "?"(묻는 쪽)로.</summary>
        string RemoteConsentNeeded()
        {
            try { return RemoteConsentHost?.Invoke(); }
            catch (Exception) { return "?"; }
        }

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

            // 검토 3 — 서버가 다른 기기에 있고 이 세션에 그 주소 동의가 없으면, 도구를 실행하기 전에 한 번 동의를 받는다.
            // 켤 때(설정 탭)만 묻던 것을 보강: 켜 둔 채 재시작했거나 켠 채 서버 주소를 원격으로 바꾼 경우도 여기서 막힌다.
            var remoteHost = RemoteConsentNeeded();
            if (remoteHost != null)
            {
                if (_remoteDeniedThisTurn)
                    return ToolResultPayload.Failure(req.call_id, "denied_by_user", "다른 기기 서버의 도구 실행을 이번에 허용하지 않았어요");   // loc-ignore 도구 결과(LLM 전용)
                var consent = new ConfirmRequest
                {
                    ToolName = tool.Name,
                    Title = Loc.T("정말 할까요?"),
                    Message = Loc.F("자비스 서버가 다른 기기({0})에 있어요. 그 서버의 요청으로 이 PC에서 도구를 실행해도 될까요? 허용하면 앱을 끌 때까지 이 서버에는 다시 묻지 않아요.", remoteHost),
                    Group = JarvisRiskPolicy.RemoteConsentGroup,   // 고위험 — 화자 등록 없으면 음성 승인 불가
                    WaitSec = settings.confirmWaitSec,
                    CanRemember = false,
                };
                bool allowed = await _host.ConfirmAsync(consent, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (!allowed)
                {
                    _remoteDeniedThisTurn = true;   // 같은 턴에서 되묻지 않는다
                    await LogOnMainAsync($"[JARVIS] 다른 기기 서버({remoteHost}) 도구 실행 거부: {tool.Name}").ConfigureAwait(false);   // loc-ignore
                    return ToolResultPayload.Failure(req.call_id, consent.TimedOut ? "confirm_timeout" : "denied_by_user",
                                                     "다른 기기 서버의 도구 실행을 허용하지 않아 실행하지 않았어요");   // loc-ignore 도구 결과(LLM 전용)
                }
                try { RemoteConsentGranted?.Invoke(remoteHost); } catch (Exception) { }
                await LogOnMainAsync($"[JARVIS] 다른 기기 서버({remoteHost}) 도구 실행 동의 — 이번 실행 동안 유지").ConfigureAwait(false);   // loc-ignore
            }

            string group;
            try { group = tool.RiskGroup(args); }
            catch (Exception e)
            {
                // Fail-closed: 위험 그룹 판정이 죽으면 "안전"이 아니라 "모름"으로 취급해 한 번 더 묻는다.
                group = "unknown";
                _host?.Log($"[JARVIS] {req.name} RiskGroup 실패 — 확인으로 처리: {e.Message}");   // loc-ignore
            }
            // 부록 S13 — 같은 턴에서 읽기(클립보드·파일·화면·브라우저 주소)가 먼저 있었다면 반출 도구는 그룹과 무관하게 확인을 받는다.
            bool exportAfterRead = IsExportTool(tool.Name) && _readThisTurn;
            bool normalConfirm = JarvisRiskPolicy.ShouldConfirm(req.risk, group, settings);
            if (normalConfirm || exportAfterRead)
            {
                // "다시 묻지 않기"로 기억한 (도구, 대상) — 그룹 토글과 달리 이 대상만 건너뛴다(3차 스펙 §2.3).
                // 설정이 꺼져 있으면 기억도 적용하지 않고, 기억할 수 없는 그룹(app_exit·unknown)은 애초에 보지 않는다(fail-closed).
                // 읽기 뒤 반출(exportAfterRead)은 기억한 허용으로도 건너뛰지 않는다 — 읽은 내용이 샐 수 있어 매번 묻는다.
                if (!exportAfterRead && _allow != null && settings.confirmRemember && JarvisConfirmAllow.CanRememberGroup(group) && _allow.IsAllowed(tool.Name, args))
                {
                    await LogOnMainAsync($"[JARVIS] 기억한 허용으로 확인 생략: {tool.Name}({JarvisConfirmAllow.TargetOf(tool.Name, args)})").ConfigureAwait(false);   // loc-ignore
                }
                else
                {
                    string detail = tool.Category == JarvisCategories.Shell ? (args.GetString("script") ?? args.GetString("cmd") ?? "") : null;
                    if (detail == null) { try { detail = (tool as Tools.ToolBase)?.ConfirmDetail(args); } catch (Exception) { detail = null; } }
                    // 반출 전용 확인(원래 그룹 확인이 아님)이면 "방금 읽은 내용이 나갈 수 있다"를 문장 앞에 알린다.
                    var message = (exportAfterRead && !normalConfirm)
                        ? Loc.T("방금 읽은 내용이 밖으로 나갈 수 있어요. ") + BuildConfirmMessage(tool.Name, args, group)
                        : BuildConfirmMessage(tool.Name, args, group);
                    var creq = new ConfirmRequest
                    {
                        ToolName = tool.Name,
                        Title = Loc.T("정말 할까요?"),
                        Message = message,
                        Detail = detail,
                        Group = group,
                        WaitSec = settings.confirmWaitSec,
                        // 반출 전용 확인은 기억 대상이 아니다(그룹이 없다) — 기존 그룹 확인일 때만 기억 버튼을 보인다.
                        CanRemember = !exportAfterRead && _allow != null && settings.confirmRemember && JarvisConfirmAllow.CanRememberGroup(group),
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
            // 검토 3 — 원격 서버 동의 전에는 루틴 단계를 실행하지 않는다(루틴 실행 호출 자체가 HandleCore에서 동의를 거치므로 보통은 통과한다).
            if (RemoteConsentNeeded() != null)
                return ToolOutcome.Failure("denied_by_user", "다른 기기 서버 동의 전에는 루틴 단계를 실행하지 않아요");   // loc-ignore 도구 결과(LLM 전용)
            return await ExecuteAsync(tool, args, ct, record: false).ConfigureAwait(false);
        }

        /// <summary>
        /// 루틴 단계가 확인 대상인지 — 클라 RiskGroup(판정 실패는 "unknown"=확인)·설정·기억한 허용을 본다.
        /// includeTurnRead=false는 대화 턴 밖의 판정(예약 루틴 실행, F20) — "같은 턴의 읽기 뒤 반출" 표식(부록 S13)은 그 대화 턴의 일이라
        /// 지난 턴에 남은 표식으로 예약 실행을 막지 않는다(새 채팅 전까지 표식이 남아 있다). 그 밖의 판정은 같다.
        /// </summary>
        public bool StepNeedsConfirm(IJarvisTool tool, ToolArgs args, bool includeTurnRead = true)
        {
            // 부록 S13 — 같은 턴(루틴 포함)에 읽기가 있었으면 반출 단계는 기억한 허용으로도 건너뛰지 않고 확인한다.
            if (includeTurnRead && IsExportTool(tool.Name) && _readThisTurn) return true;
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
                        // 읽기가 성공했으면 이번 턴의 반출 표식을 세운다(부록 S13) — 직접 호출·루틴 단계 모두 같은 표식을 탄다.
                        if (IsReadTool(tool.Name)) _readThisTurn = true;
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

        /// <summary>
        /// 최근 실행 기록·루틴 단계로 쓸 수 있는 도구 — 마스코트 자신(self)·화면 캡처(screen)와 그림 첨부(view_file)는 제외.
        /// 그림 첨부는 결과가 다음 LLM 호출에 붙는 그림이라 되풀이할 동작이 아니다(루틴으로 돌리면 아무도 보지 않는 그림만 서버에 올라간다).
        /// </summary>
        static bool IsRecordable(IJarvisTool tool)
            => tool.Category != JarvisCategories.Self && tool.Category != JarvisCategories.Screen && !IsAttachTool(tool.Name);

        /// <summary>결과가 서버에 올린 그림(image_id)인 첨부 도구인가 — capture_screen은 screen 카테고리라 따로, view_file은 file 카테고리라 이름으로 본다.</summary>
        public static bool IsAttachTool(string name) => name == "view_file";

        /// <summary>확인 패널 첫 줄 — 도구별로 사람이 읽을 문장을 만든다(테스트가 문구 분기를 지킨다).</summary>
        /// <param name="group">이 확인의 위험 그룹(디스패처가 넘긴다) — 쓰기 계열은 그룹으로 확인 사유(새 실행 파일·보호 위치·덮어쓰기·새 파일)를 가른다.</param>
        public static string BuildConfirmMessage(string tool, ToolArgs args, string group = null)
        {
            switch (tool)
            {
                case "power": return PowerConfirmMessage(args.GetString("action"), args.GetInt("delay_sec", 0));
                case "move_to_recycle_bin": return Loc.F("'{0}'을(를) 휴지통으로 보낼까요?", args.GetString("path"));
                // view_file(S9) — 서버 risk safe라 K5 규칙(ShouldConfirm)으로는 묻지 않지만, 서버가 확인을 요청하면 무엇을 보여 주는지 말한다.
                case "view_file": return Loc.F("'{0}'을(를) 보여 줄까요?", args.GetString("path"));
                case "empty_recycle_bin": return Loc.T("휴지통을 비울까요?");
                case "kill_process": return Loc.F("'{0}' 프로세스를 강제 종료할까요?", args.GetString("name_or_pid"));
                case "close_app": return Loc.F("'{0}'을(를) 강제 종료할까요?", args.GetString("name"));
                // 쓰기 계열(검토 최종 2) — 왜 묻는지(새 실행 파일 / 보호 위치 / 기존 파일 덮어쓰기 / 새 파일)를 문장에 싣는다.
                case "write_text_file": return WriteConfirmMessage(args.GetString("path"), group);
                case "copy": case "move": return DestConfirmMessage(tool == "copy", args.GetString("dst"), group);
                case "rename": return RenameConfirmMessage(args.GetString("path"), args.GetString("new_name"), group);
                case "unzip": return UnzipConfirmMessage(args.GetString("dst") ?? args.GetString("src"), group);
                case "run_powershell": return Loc.T("아래 PowerShell 스크립트를 실행할까요?");
                case "run_command": return Loc.T("아래 명령을 실행할까요?");
                case "type_text":
                {
                    // C17 — window 인자가 있으면 "활성 창"이 아니라 대상 창 이름을 보이고, 60자 넘는 내용은 상세 영역(전문)으로 간다.
                    var win = args.GetString("window");
                    return string.IsNullOrWhiteSpace(win)
                        ? Loc.F("활성 창에 텍스트를 입력할까요? \"{0}\"", Trim(args.GetString("text"), 60))
                        : Loc.F("'{0}' 창에 텍스트를 입력할까요? \"{1}\"", win, Trim(args.GetString("text"), 60));
                }
                case "send_hotkey":
                {
                    // C17(검토 최종 5) — window 인자가 있으면 어느 창에 보내는지 함께 보인다. 키 이름(alt+tab·enter…)은 받침을 알 수 없어 '을(를)'
                    // (같은 파일의 다른 확인 글과 같다 — C4cd 검토 후속, 캐릭터 앱 C9: 전에는 "'alt+tab'를"처럼 조사가 틀렸다).
                    var win = args.GetString("window");
                    return string.IsNullOrWhiteSpace(win)
                        ? Loc.F("단축키 '{0}'을(를) 보낼까요?", args.GetString("keys"))
                        : Loc.F("'{0}' 창에 단축키 '{1}'을(를) 보낼까요?", win, args.GetString("keys"));
                }
                case "press_key": return Loc.F("키 '{0}'을(를) 누를까요?", args.GetString("key"));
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
                // app_exit — 앱이 죽으면 되돌릴 방법이 없다. 종료와 재시작은 되돌림 비용이 달라 문장을 나눈다. 화면 이름은 용어 사전의 '캐릭터 앱'(옛 '마스코트' —
                // 캐릭터 앱 C10, C9 검토 후속). 도구 이름(mascot)은 서버 계약이라 그대로.
                case "mascot":
                {
                    var kind = JarvisShutdownSchedule.Parse(args.GetString("action"));
                    if (kind == JarvisShutdownKind.Quit) return Loc.T("지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.");
                    if (kind == JarvisShutdownKind.Restart) return Loc.T("캐릭터 앱을 다시 시작할까요?");
                    // mascot_mode — 되돌릴 수 있지만 대화의 인상이 통째로 바뀐다. 무엇이 바뀌는지 함께 말한다.
                    var act = JarvisMascotActions.Normalize(args.GetString("action"));
                    if (act == JarvisMascotActions.SetCharacter)
                        return Loc.F("캐릭터를 '{0}'(으)로 바꿀까요? 지금 대화 말투와 목소리가 바뀌어요.", args.GetString("value"));
                    if (act == JarvisMascotActions.ToggleThink && JarvisMascotActions.TryParseOnOff(args.GetString("value"), out bool on))
                        return on ? Loc.T("생각 모드를 켤까요? 켜면 답이 느려지는 대신 더 오래 생각해요.") : Loc.T("생각 모드를 끌까요? 켜면 답이 느려지는 대신 더 오래 생각해요.");
                    // 화면 이름은 트레이·기타 탭과 같은 '리얼톡'(C16 표기 통일) — 도구 쪽 이름(toggle_observe)은 서버 계약이라 그대로.
                    if (act == JarvisMascotActions.ToggleObserve && JarvisMascotActions.TryParseOnOff(args.GetString("value"), out bool obs))
                        return obs ? Loc.T("리얼톡을 켤까요? 켜면 화면을 지켜보다가 먼저 말을 걸어요.") : Loc.T("리얼톡을 끌까요? 켜면 화면을 지켜보다가 먼저 말을 걸어요.");
                    break;   // 그 밖의 mascot 동작(값 없는 toggle_think·toggle_observe 포함)은 아래 기본 문장
                }
            }
            return Loc.F("'{0}'을(를) 실행할까요? ({1})", tool, Summarize(args));
        }

        /// <summary>
        /// 전원 동작을 사람 말 문장으로(C8·결정 G5) — 확인 패널에 원시 값('sleep')이 그대로 노출되지 않게 한다.
        /// 서버 power enum(lock/sleep/hibernate/shutdown/restart/sign_out)과 1:1. 모르는 값은 뜻을 단정하지 않는 기본 문장.
        /// </summary>
        static string PowerConfirmMessage(string action, int delaySec = 0)
        {
            var act = (action ?? "").Trim().ToLowerInvariant();
            // 예약 종료·재시작(delay_sec > 0)은 언제 꺼지는지를 문장에 싣는다(점검 2026-11-17 T1) — "컴퓨터를 끌까요?"만으로는 모델이 넣은 시간이
            // 보이지 않아, "2시간 뒤"라고 말하고 12분 뒤로 예약한 것을 확인 창이 걸러 주지 못했다.
            if (delaySec > 0 && (act == "shutdown" || act == "restart"))
            {
                string after = DelayText(delaySec);
                return act == "shutdown" ? Loc.F("{0} 뒤에 컴퓨터를 끌까요?", after) : Loc.F("{0} 뒤에 컴퓨터를 다시 시작할까요?", after);
            }
            switch (act)
            {
                case "sleep": return Loc.T("컴퓨터를 절전 모드로 바꿀까요?");
                case "hibernate": return Loc.T("컴퓨터를 최대 절전 모드로 바꿀까요?");
                case "shutdown": return Loc.T("컴퓨터를 끌까요?");
                case "restart": return Loc.T("컴퓨터를 다시 시작할까요?");
                case "lock": return Loc.T("컴퓨터를 잠글까요?");
                case "sign_out": return Loc.T("로그아웃할까요?");
                default: return Loc.T("전원 동작을 실행할까요?");
            }
        }

        /// <summary>초를 화면에 보일 시간 글로(번역) — "2시간", "1시간 30분", "12분", "1분 30초", "45초". 0인 자리는 뺀다. 음수는 0초.</summary>
        public static string DelayText(int seconds)
        {
            int s = Math.Max(0, seconds);
            int h = s / 3600, m = (s % 3600) / 60, sec = s % 60;
            if (h > 0) return m > 0 ? Loc.F("{0}시간 {1}분", h, m) : Loc.F("{0}시간", h);
            if (m > 0) return sec > 0 ? Loc.F("{0}분 {1}초", m, sec) : Loc.F("{0}분", m);
            return Loc.F("{0}초", sec);
        }

        /// <summary>
        /// 쓰기 계열이 powershell 그룹으로 확인을 받을 때 그 사유가 "실행·스크립트 파일"인가(아니면 보호 위치) — 위험 판정(FileTools.SensitiveOrCode)과
        /// 같은 확장자 목록을 본다. 끝의 점·공백은 정규화 경로와 같게 떼고 본다.
        /// </summary>
        static bool IsCodeTarget(string path) => Tools.AppAliases.IsCodeOrExecFile((path ?? "").TrimEnd('.', ' '));

        /// <summary>write_text_file 확인 문장 — 사유별: 실행·스크립트 파일 / 보호 위치 / 기존 파일 덮어쓰기 / 새 파일(서버만 확인을 요청한 경우).</summary>
        static string WriteConfirmMessage(string path, string group)
        {
            if (group == JarvisRiskGroups.Powershell)
                return IsCodeTarget(path)
                    ? Loc.F("실행·스크립트 파일 '{0}'을(를) 만들거나 고칠까요? 이런 파일은 열면 실행될 수 있어요.", path)
                    : Loc.F("'{0}'은(는) 시작프로그램·앱 데이터 같은 보호 위치예요. 여기에 쓸까요?", path);
            if (group == JarvisRiskGroups.FileOverwrite) return Loc.F("'{0}' 파일을 덮어쓸까요?", path);
            if (string.IsNullOrEmpty(group)) return Loc.F("새 파일 '{0}'을(를) 만들까요?", path);
            return Loc.F("'{0}'에 쓸까요?", path);
        }

        /// <summary>copy·move 확인 문장 — 사유별: 실행·스크립트 파일 생성 / 보호 위치로 복사·이동 / 기존 파일 덮어쓰기.</summary>
        static string DestConfirmMessage(bool isCopy, string dst, string group)
        {
            if (group == JarvisRiskGroups.Powershell)
            {
                if (IsCodeTarget(dst)) return Loc.F("실행·스크립트 파일 '{0}'을(를) 만들까요? 이런 파일은 열면 실행될 수 있어요.", dst);
                return isCopy
                    ? Loc.F("'{0}'은(는) 시작프로그램·앱 데이터 같은 보호 위치예요. 여기로 복사할까요?", dst)
                    : Loc.F("'{0}'은(는) 시작프로그램·앱 데이터 같은 보호 위치예요. 여기로 옮길까요?", dst);
            }
            return Loc.F("'{0}'에 이미 파일이 있어요. 덮어쓸까요?", dst);
        }

        /// <summary>rename 확인 문장 — 사유별: 실행·스크립트 파일 이름으로 바꾸기 / 보호 위치의 파일 이름 바꾸기.</summary>
        static string RenameConfirmMessage(string path, string newName, string group)
        {
            if (group == JarvisRiskGroups.Powershell)
                return IsCodeTarget(newName)
                    ? Loc.F("'{0}'의 이름을 실행·스크립트 파일 '{1}'(으)로 바꿀까요? 이런 파일은 열면 실행될 수 있어요.", path, newName)
                    : Loc.F("보호 위치(시작프로그램·앱 데이터)에 있는 '{0}'의 이름을 '{1}'(으)로 바꿀까요?", path, newName);
            return Loc.F("'{0}'의 이름을 '{1}'(으)로 바꿀까요?", path, newName);
        }

        /// <summary>unzip 확인 문장 — 사유별: 보호 위치에 풀기 / 이미 파일이 있는 폴더에 덮어쓰며 풀기.</summary>
        static string UnzipConfirmMessage(string dst, string group)
        {
            if (group == JarvisRiskGroups.Powershell) return Loc.F("'{0}'은(는) 시작프로그램·앱 데이터 같은 보호 위치예요. 여기에 압축을 풀까요?", dst);
            if (group == JarvisRiskGroups.FileOverwrite) return Loc.F("'{0}' 폴더에 이미 파일이 있어요. 덮어쓰며 압축을 풀까요?", dst);
            return Loc.F("'{0}'에 압축을 풀까요?", dst);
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
