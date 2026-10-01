// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/RoutineTools.cs
// 자비스 도구 — 루틴 `routine(action=save|run|list|delete)`. self 카테고리, 스레드풀 실행.
// 확인: save/delete는 alias_register 그룹(디스패처가 묻고 save는 단계 목록을 상세로), run은 도구 안에서 위험 단계를 모아 한 번만 묻는다(ConfirmsInside).
// run의 각 단계는 JarvisDispatcher.RunStepAsync로 되돌려 보내 카테고리 검사·타임아웃·undo 저널을 그대로 태운다. 저장소는 RoutineStore.
// 예약 루틴(보고서 F20 — 알람·리마인더 만료 때, 조정자 결정 G20)은 RunScheduledAsync가 같은 사전 판정·같은 실행 경로로 돌린다 — 사람이 없을 수 있어
// 패널을 띄우지 않고, 실행 직전 다시 판정해 확인이 필요한 단계가 하나라도 있으면 하나도 돌리지 않는다. chat 페이로드의 needs_confirm(서버 예약 판정에
// OR)도 같은 판정(NeedsConfirm)이다. S9에서 뺀 도구(지원 중단)와 그림 첨부(view_file)는 루틴 단계로 쓸 수 없다.
// EN: The `routine` tool — save (from explicit steps or the last N calls), run, list, delete. save/delete confirm via
//     the dispatcher; run pre-scans its steps and shows a single confirm panel itself, then executes each step through
//     JarvisDispatcher.RunStepAsync so category checks, timeouts and the undo journal apply per step. Scheduled runs (alarm/
//     reminder expiry) reuse the same pre-scan and executor but never open a panel: any step that needs confirmation stops the run.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>예약 루틴 실행 결과의 종류(F20) — 호스트가 이걸로 로그·안내 말풍선을 가른다.</summary>
    public enum ScheduledRoutineKind
    {
        /// <summary>돌렸다(단계별 성공·실패는 Report).</summary>
        Ran,
        /// <summary>확인이 필요한 단계가 있어 하나도 돌리지 않았다(사람이 없을 수 있어 패널을 띄우지 않는다).</summary>
        NeedsConfirm,
        /// <summary>그 이름의 루틴이 없다(예약 뒤 지웠거나 이름을 바꿨다).</summary>
        NotFound,
        /// <summary>자비스 모드가 꺼져 있어 돌리지 않았다(클라 설정이 최종).</summary>
        Disabled,
        /// <summary>저장소·실행기가 아직 없다.</summary>
        NotReady,
        /// <summary>앱이 꺼져 있던 동안 지난 알람(만료 뒤 10분 넘음, G21)이라 돌리지 않았다.</summary>
        Missed,
        /// <summary>대화·다른 작업이 끝나지 않아 5분(ScheduledRoutineQueue.WaitSec)을 기다리다 돌리지 않았다.</summary>
        Expired,
    }

    /// <summary>예약 루틴 실행 결과 — 종류, 루틴 이름(저장된 이름, 못 찾았으면 받은 이름), 보고(LLM·로그용 한국어), 성공한 단계 수.</summary>
    public sealed class ScheduledRoutineResult
    {
        /// <summary>결과 종류.</summary>
        public ScheduledRoutineKind Kind;
        /// <summary>루틴 이름.</summary>
        public string Name;
        /// <summary>보고 문장(로그용).</summary>
        public string Report;
        /// <summary>성공한 단계 수(Ran일 때만 의미가 있다).</summary>
        public int OkCount;
        /// <summary>루틴의 단계 수(찾았을 때).</summary>
        public int StepCount;
    }

    /// <summary>
    /// 사용자 정의 루틴 도구 `routine(action=save|run|list|delete)` — 스펙 2026-09-11 루틴 §2·§4.
    /// save/delete는 별칭 등록과 같은 확인 그룹(디스패처가 묻는다). run은 러너가 단계별 위험을 모아
    /// **한 번** 묻고, 단계는 디스패처의 실행 경로(RunStepAsync: 카테고리 검사·타임아웃·undo 저널)로 돌린다.
    /// 한 단계가 실패해도 계속 간다 — 루틴은 "여러 개를 한꺼번에"가 본질이라 멈추면 나머지를 손으로 해야 한다.
    /// </summary>
    public static class RoutineTools
    {
        /// <summary>
        /// 예약 루틴 실행(F20) — 알람·리마인더 만료 때 호스트가 부른다. 이름이 통째로 같은 저장 루틴만 찾고(부분 일치로 다른 루틴을 돌리지 않는다),
        /// 자비스가 꺼져 있으면 돌리지 않는다. 실행 직전 사전 판정(Run과 같은 Scan, 대화 턴의 읽기 표식은 보지 않는다)에서 확인이 필요한 단계가
        /// 하나라도 있으면 아무것도 돌리지 않고 NeedsConfirm. 아니면 Run과 같은 실행 경로(RunStepAsync)로 단계를 차례로 돌린다(확인 패널 없음).
        /// </summary>
        public static async Task<ScheduledRoutineResult> RunScheduledAsync(string name, IJarvisHost h, CancellationToken ct, RoutineStore store,
                                                                          JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            var label = (name ?? "").Trim();
            if (store == null || dispatcher == null || registry == null)
                return Scheduled(ScheduledRoutineKind.NotReady, label, "루틴 실행기가 아직 준비되지 않았어요");   // loc-ignore 로그 전용
            var settings = h?.Settings;
            if (settings == null || !settings.enabled)
                return Scheduled(ScheduledRoutineKind.Disabled, label, "자비스 모드가 꺼져 있어 실행하지 않았어요");   // loc-ignore 로그 전용
            var r = store.FindExact(label);
            if (r == null) return Scheduled(ScheduledRoutineKind.NotFound, label, $"'{label}' 루틴이 없어요");   // loc-ignore 로그 전용

            var scan = Scan(r, settings, dispatcher, registry, includeTurnRead: false);
            if (scan.Risky > 0)
            {
                var skipped = Scheduled(ScheduledRoutineKind.NeedsConfirm, r.Name,
                    $"'{r.Name}' 루틴 {r.Steps.Count}단계 중 {scan.Risky}단계({string.Join(", ", scan.RiskyTools)})가 확인이 필요해 자동 실행하지 않았어요");   // loc-ignore 로그 전용
                skipped.StepCount = r.Steps.Count;
                return skipped;
            }

            var (okCount, lines) = await ExecuteSteps(r, scan.Args, h, ct, dispatcher, registry).ConfigureAwait(false);
            var result = Scheduled(ScheduledRoutineKind.Ran, r.Name, $"'{r.Name}' {r.Steps.Count}단계 중 {okCount} 성공" + lines);   // loc-ignore 로그 전용
            result.OkCount = okCount;
            result.StepCount = r.Steps.Count;
            return result;
        }

        /// <summary>
        /// 루틴에 확인이 필요한 단계가 있는가 — chat 페이로드 routine_defs의 needs_confirm(서버가 예약 판정에 OR한다). 실행 경로와 같은 사전 판정(Scan):
        /// 실행 때 건너뛰는 단계(꺼진 카테고리·루틴 금지·없는 도구)는 빼고 단계마다 JarvisDispatcher.StepNeedsConfirm. 판정기가 없으면 확인 필요(묻는 쪽).
        /// </summary>
        public static bool NeedsConfirm(Routine r, IJarvisHost h, JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            if (r == null || dispatcher == null || registry == null) return true;
            return Scan(r, h?.Settings, dispatcher, registry, includeTurnRead: true).Risky > 0;
        }

        /// <summary>
        /// 예약 실행 결과 → 안내 말풍선 문구(번역, 사람 이름 없는 시스템 안내) — 돌리지 못했을 때만: 확인이 필요한 단계가 있어 건너뜀·루틴이 없음·
        /// 자비스가 꺼져 있음·한 단계도 성공하지 못함·앱이 꺼져 있던 동안 지난 알람(Missed)·5분을 기다리다 포기(Expired).
        /// 잘 돌았거나(루틴이 한 일이 화면에 보인다) 준비 전(부팅 중)이면 null(로그만).
        /// </summary>
        public static string ScheduledNotice(ScheduledRoutineResult r)
        {
            if (r == null) return null;
            switch (r.Kind)
            {
                case ScheduledRoutineKind.NeedsConfirm: return Loc.F("'{0}' 루틴은 확인이 필요한 단계가 있어 자동 실행하지 않았어요", r.Name);
                case ScheduledRoutineKind.NotFound: return Loc.F("'{0}' 루틴을 찾지 못해 예약 실행을 하지 못했어요", r.Name);
                case ScheduledRoutineKind.Disabled: return Loc.F("자비스 모드가 꺼져 있어 '{0}' 루틴을 실행하지 않았어요", r.Name);
                case ScheduledRoutineKind.Missed: return Loc.F("앱이 꺼져 있던 동안 지난 알람이라 '{0}' 루틴은 실행하지 않았어요", r.Name);
                case ScheduledRoutineKind.Expired: return Loc.F("대화나 다른 작업이 길어져 '{0}' 루틴을 실행하지 않았어요", r.Name);
                case ScheduledRoutineKind.Ran: return r.OkCount == 0 && r.StepCount > 0 ? Loc.F("'{0}' 루틴을 실행했지만 성공한 단계가 없어요", r.Name) : null;
                default: return null;
            }
        }

        /// <summary>예약 실행 결과 하나.</summary>
        static ScheduledRoutineResult Scheduled(ScheduledRoutineKind kind, string name, string report)
            => new ScheduledRoutineResult { Kind = kind, Name = name, Report = report };

        /// <summary>
        /// routine 도구 하나를 만든다. 네 인자는 전부 지연 getter — 호스트가 저장소·디스패처를 나중에 만들어도 등록은 먼저 할 수 있고,
        /// 디스패처↔도구의 순환 참조를 피한다. 위험 그룹·타임아웃 배수·확인 상세·내부 확인 여부는 action에 따라 달라진다.
        /// </summary>
        public static IEnumerable<IJarvisTool> Create(Func<RoutineStore> store, Func<JarvisRecentCalls> recent,
                                                      Func<JarvisDispatcher> dispatcher, Func<JarvisToolRegistry> registry)
        {
            yield return new LambdaTool("routine", JarvisCategories.Self,
                (a, h, ct) => RunAsync(a, h, ct, Get(store), Get(recent), Get(dispatcher), Get(registry)),
                risk: a => { var act = ActionOf(a); return act == "save" || act == "delete" ? JarvisRiskGroups.AliasRegister : null; },
                // run은 단계 수만큼 시간이 걸린다 — 디스패처 타임아웃을 단계 수 배로.
                timeoutSteps: a => ActionOf(a) == "run" ? Math.Max(1, Get(store)?.Find(a.GetString("name"))?.Steps.Count ?? 1) : 1,
                confirmDetail: a => ActionOf(a) == "save" ? DescribeForConfirm(a, Get(recent)) : null,
                // run은 위험 단계가 있으면 실행 도중 스스로 패널을 띄운다 — 디스패처가 확인 대기 시간을 예산에 더한다(리뷰 #1).
                confirmsInside: a => ActionOf(a) == "run");
        }

        /// <summary>지연 getter를 안전하게 호출 — 없거나 예외면 null(도구가 not_ready로 답한다).</summary>
        static T Get<T>(Func<T> f) where T : class
        {
            try { return f?.Invoke(); } catch (Exception) { return null; }
        }

        /// <summary>action 인자 정규화(소문자·Trim, 없으면 빈 문자열).</summary>
        static string ActionOf(ToolArgs a) => (a.GetString("action") ?? "").Trim().ToLowerInvariant();

        /// <summary>action별 분기 진입점 — 저장소가 없으면 not_ready, 모르는 action은 bad_arg.</summary>
        static async Task<ToolOutcome> RunAsync(ToolArgs a, IJarvisHost h, CancellationToken ct, RoutineStore store,
                                               JarvisRecentCalls recent, JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            if (store == null) return ToolOutcome.Failure("not_ready", "루틴 저장소가 아직 준비되지 않았어요");   // loc-ignore
            var act = ActionOf(a);
            switch (act)
            {
                case "save": return Save(a, store, recent, registry);
                case "run": return await Run(a, h, ct, store, dispatcher, registry).ConfigureAwait(false);
                case "list": return List(store);
                case "delete": return Delete(a, store);
                case "": return ToolOutcome.Failure("bad_arg", "action이 비어 있어요 (save / run / list / delete)");   // loc-ignore
                default: return ToolOutcome.Failure("bad_arg", $"모르는 action이에요: {act}");   // loc-ignore
            }
        }

        // ── save ────────────────────────────────────────────────────────────
        /// <summary>단계를 정하고(steps 또는 last_n) 금지 도구를 걸러 저장 — 검증 실패는 전부 bad_arg(사용자 실수).</summary>
        static ToolOutcome Save(ToolArgs a, RoutineStore store, JarvisRecentCalls recent, JarvisToolRegistry registry)
        {
            if (!TryResolveSteps(a, recent, out var steps, out var err)) return ToolOutcome.Failure("bad_arg", err);
            foreach (var s in steps)
            {
                var why = Forbidden(s.Tool, registry, atRun: false);
                if (why != null) return ToolOutcome.Failure("bad_arg", why);
            }
            try
            {
                var r = store.Save(a.GetString("name"), steps, DateTime.Now);
                return ToolOutcome.Success($"'{r.Name}' 저장 — {r.Steps.Count}단계: {Brief(r.Steps)}");   // loc-ignore
            }
            catch (ArgumentException e) { return ToolOutcome.Failure("bad_arg", e.Message); }
        }

        /// <summary>steps가 있으면 그것, 없고 last_n이 있으면 최근 기록에서, 둘 다 없으면 실패.</summary>
        static bool TryResolveSteps(ToolArgs a, JarvisRecentCalls recent, out List<RoutineStep> steps, out string error)
        {
            steps = null; error = null;
            if (a.Has("steps"))
            {
                steps = ParseSteps(a.Raw("steps"), out error);
                return steps != null;
            }
            if (a.Has("last_n"))
            {
                if (recent == null) { error = "최근 실행 기록이 아직 준비되지 않았어요"; return false; }   // loc-ignore
                int n = Math.Max(1, Math.Min(RoutineStore.MaxSteps, a.GetInt("last_n", 1)));
                var calls = recent.Last(n);
                if (calls.Count == 0) { error = "이번 세션에 저장할 만한 최근 작업이 없어요"; return false; }   // loc-ignore
                steps = calls.ConvertAll(c => new RoutineStep { Tool = c.Tool, Args = c.Args });
                return true;
            }
            error = "단계 목록(steps)이나 최근 작업 수(last_n)가 필요해요";   // loc-ignore
            return false;
        }

        /// <summary>모델이 준 steps 인자 — [{tool, args}] 배열. 형식이 틀리면 몇 번째가 문제인지 말한다.</summary>
        public static List<RoutineStep> ParseSteps(object raw, out string error)
        {
            error = null;
            if (!(raw is List<object> items) || items.Count == 0) { error = "steps는 [{tool, args}] 배열이어야 해요"; return null; }   // loc-ignore
            var list = new List<RoutineStep>();
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is Dictionary<string, object> o) || !(o.TryGetValue("tool", out var tv) && tv is string tool) || tool.Trim().Length == 0)
                { error = $"{i + 1}번째 단계에 tool 이름이 없어요"; return null; }   // loc-ignore
                var step = new RoutineStep { Tool = tool.Trim() };
                if (o.TryGetValue("args", out var av) && av is Dictionary<string, object> args) step.Args = new Dictionary<string, object>(args);
                list.Add(step);
            }
            return list;
        }

        /// <summary>
        /// 루틴에 넣을 수 없는 도구 — 마스코트 자신(self: routine·undo·mascot)·화면 캡처(screen)·그림 첨부(view_file), 지원 중단 도구(S9), 그리고 없는 도구.
        /// 저장 때(atRun=false)는 거부 사유가 되고, 손으로 고친 routines.json에 들어 있으면 실행 때(atRun=true) 그 단계만 건너뛴다.
        /// 지원 중단 도구는 두 경우의 문구가 다르다 — 저장은 통째로 거부하므로 "건너뛴다"는 말을 섞지 않는다(K10 검토).
        /// </summary>
        static string Forbidden(string tool, JarvisToolRegistry registry, bool atRun = true)
        {
            if (JarvisToolSet.IsRetired(tool))
                return atRun
                    ? $"'{tool}'은(는) 지원이 중단된 도구라 이 단계는 건너뛰었어요. 이 단계를 빼고 루틴을 다시 저장해 주세요"   // loc-ignore 도구 결과(LLM 전용)
                    : $"'{tool}'은(는) 지원이 중단된 도구라 루틴에 넣을 수 없어요";   // loc-ignore 도구 결과(LLM 전용)
            var t = registry?.Find(tool);
            if (t == null) return $"'{tool}'은(는) 없는 도구예요";   // loc-ignore
            if (t.Category == JarvisCategories.Self || t.Category == JarvisCategories.Screen || JarvisDispatcher.IsAttachTool(tool))
                return $"'{tool}'은(는) 루틴에 넣을 수 없어요 (마스코트 제어·화면 캡처·그림 보여 주기)";   // loc-ignore
            return null;
        }

        /// <summary>save 확인 패널 Detail — 저장될 단계 목록. 단계를 못 정하면 null(패널은 첫 줄만 보여 준다).</summary>
        static string DescribeForConfirm(ToolArgs a, JarvisRecentCalls recent)
        {
            try
            {
                if (!TryResolveSteps(a, recent, out var steps, out _)) return null;
                var sb = new StringBuilder();
                for (int i = 0; i < steps.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append(i + 1).Append(". ").Append(steps[i].Tool).Append('(').Append(JarvisDispatcher.Summarize(new ToolArgs(steps[i].Args))).Append(')');
                }
                return sb.ToString();
            }
            catch (Exception) { return null; }
        }

        // ── run ─────────────────────────────────────────────────────────────
        /// <summary>
        /// 루틴 실행 — ① 단계마다 확인 필요 여부를 미리 판정해 하나라도 있으면 패널 한 번(거부·시간 초과면 아무 것도 안 함),
        /// ② 단계를 순서대로 dispatcher.RunStepAsync로 실행(실패해도 계속, ct 취소만 중단), ③ 성공 수를 요약. 하나도 성공 못 하면 routine_failed.
        /// </summary>
        static async Task<ToolOutcome> Run(ToolArgs a, IJarvisHost h, CancellationToken ct, RoutineStore store,
                                          JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            if (dispatcher == null || registry == null) return ToolOutcome.Failure("not_ready", "실행기가 아직 준비되지 않았어요");   // loc-ignore
            var q = a.GetString("name");
            var r = store.Find(q);
            if (r == null) return NotFound(q, store);

            // 사전 위험 판정 — 단계 하나라도 확인 대상이면 패널 한 번에 전체 단계를 보여 준다(⚠ = 확인 대상).
            // 설정에서 꺼진 카테고리·금지 도구는 어차피 실행 단계에서 실패하므로 확인 대상에서 빼고 "(꺼짐)"으로 표시한다.
            var scan = Scan(r, h?.Settings, dispatcher, registry, includeTurnRead: true);
            if (scan.Risky > 0)
            {
                if (h == null) return ToolOutcome.Failure("denied_by_user", "확인을 받을 수 없어요");   // loc-ignore
                var lines = new List<string>(scan.Lines);
                if (scan.Scripts.Count > 0) lines.Add(string.Join("\n", scan.Scripts));
                var creq = new ConfirmRequest
                {
                    ToolName = "routine", Title = Loc.T("정말 할까요?"),
                    Message = Loc.F("'{0}' 루틴 {1}단계 중 {2}단계가 확인이 필요해요. 전부 실행할까요?", r.Name, r.Steps.Count, scan.Risky),
                    Detail = string.Join("\n", lines),
                    // 단계 중 가장 엄한 그룹 — PowerShell·전원·강제 종료 단계가 있으면 화자 등록 없이 음성 승인되지 않는다(직접 호출과 같은 제한).
                    Group = JarvisRiskPolicy.MostSevereGroup(scan.RiskyGroups),
                    WaitSec = h.Settings?.confirmWaitSec ?? 30,
                };
                bool yes = await h.ConfirmAsync(creq, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (!yes) return ToolOutcome.Failure(creq.TimedOut ? "confirm_timeout" : "denied_by_user", "루틴을 실행하지 않았어요");   // loc-ignore
            }

            var (okCount, stepLines) = await ExecuteSteps(r, scan.Args, h, ct, dispatcher, registry).ConfigureAwait(false);
            var report = $"'{r.Name}' {r.Steps.Count}단계 중 {okCount} 성공" + stepLines;   // loc-ignore
            return okCount > 0 ? ToolOutcome.Success(report) : ToolOutcome.Failure("routine_failed", report);
        }

        /// <summary>사전 판정 결과 — 단계별 실행 인자(사본), 확인 대상 수·그룹·도구 이름, 패널에 보일 줄과 셸 스크립트 전문.</summary>
        sealed class StepScan
        {
            public readonly List<ToolArgs> Args = new List<ToolArgs>();
            public readonly List<string> Lines = new List<string>();
            public readonly List<string> Scripts = new List<string>();
            public readonly List<string> RiskyGroups = new List<string>();   // 확인 대상 단계들의 위험 그룹 — 가장 엄한 것을 확인 Group에 싣는다(검토 최종 4)
            public readonly List<string> RiskyTools = new List<string>();
            public int Risky;
        }

        /// <summary>
        /// 루틴 사전 판정 — 직접 실행(run)·예약 실행·페이로드 판정이 모두 이것을 쓴다. 실행 때 건너뛰는 단계(없는 도구·루틴 금지·꺼진 카테고리)는
        /// 확인 대상에서 빼고, 나머지는 JarvisDispatcher.StepNeedsConfirm(includeTurnRead — 대화 턴 밖 판정이면 false)으로 본다. settings가 null이면
        /// 카테고리를 모두 허용으로 본다(예전 동작).
        /// </summary>
        static StepScan Scan(Routine r, JarvisSettings settings, JarvisDispatcher dispatcher, JarvisToolRegistry registry, bool includeTurnRead)
        {
            var scan = new StepScan();
            for (int i = 0; i < r.Steps.Count; i++)
            {
                var s = r.Steps[i];
                var args = new ToolArgs(new Dictionary<string, object>(s?.Args ?? new Dictionary<string, object>()));
                scan.Args.Add(args);
                var toolName = s?.Tool;
                var tool = registry.Find(toolName);
                bool runnable = tool != null && Forbidden(toolName, registry) == null
                                && (settings == null || settings.IsCategoryAllowed(tool.Category));
                bool needs = runnable && dispatcher.StepNeedsConfirm(tool, args, includeTurnRead);
                if (needs)
                {
                    scan.Risky++;
                    scan.RiskyTools.Add(toolName);
                    string g;
                    try { g = tool.RiskGroup(args); } catch (Exception) { g = "unknown"; }
                    scan.RiskyGroups.Add(g);
                }
                scan.Lines.Add($"{(needs ? "⚠ " : "")}{i + 1}. {toolName}({JarvisDispatcher.Summarize(args)}){(tool != null && !runnable ? " " + Loc.T("(꺼짐)") : "")}");
                // 셸 단계는 요약 40자로는 무엇을 실행하는지 알 수 없다 — 직접 호출과 같이 스크립트 전문을 아래에 붙인다(리뷰 #3).
                if (needs && tool.Category == JarvisCategories.Shell)
                {
                    var script = args.GetString("script") ?? args.GetString("cmd");
                    if (!string.IsNullOrEmpty(script)) scan.Scripts.Add($"--- {i + 1}. {toolName} ---\n{script}");
                }
            }
            return scan;
        }

        /// <summary>
        /// 단계를 순서대로 dispatcher.RunStepAsync로 실행한다(실패해도 계속, ct 취소만 중단) — 성공 수와 단계별 보고 줄("\n1. …")을 돌려준다.
        /// 손으로 고친 routines.json에 금지·지원 중단 단계가 있어도 돌리지 않는다. showInLog면 단계마다 로그창에 한 줄.
        /// </summary>
        static async Task<(int okCount, string lines)> ExecuteSteps(Routine r, List<ToolArgs> stepArgs, IJarvisHost h, CancellationToken ct,
                                                                    JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            var sb = new StringBuilder();
            int okCount = 0;
            bool showInLog = h?.Settings?.showInLog != false;
            for (int i = 0; i < r.Steps.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var s = r.Steps[i];
                var toolName = s?.Tool;
                ToolOutcome res;
                // 손으로 고친 routines.json에 self(routine·undo·mascot)·screen 단계가 들어 있어도 돌리지 않는다 — 루틴 재귀 방지(리뷰 #4).
                var forbidden = Forbidden(toolName, registry);
                if (forbidden != null) res = ToolOutcome.Failure("bad_arg", forbidden);
                else
                {
                    try { res = await dispatcher.RunStepAsync(toolName, stepArgs[i], ct).ConfigureAwait(false); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception e) { res = ToolOutcome.Failure("exception", e.Message); }
                }
                if (res != null && res.Ok) okCount++;
                var line = $"{i + 1}. {toolName}({JarvisDispatcher.Summarize(stepArgs[i])}) → {(res != null && res.Ok ? "ok" : "실패: " + (res?.Output ?? res?.Error ?? "?"))}";   // loc-ignore
                sb.Append('\n').Append(line);
                if (showInLog) await LogAsync(h, "[JARVIS]   ├ " + line).ConfigureAwait(false);
            }
            return (okCount, sb.ToString());
        }

        /// <summary>IJarvisHost.Log는 메인스레드 전용 계약 — 러너는 스레드풀에서 돌므로 되돌려 남긴다(종료 중이면 포기).</summary>
        static async Task LogAsync(IJarvisHost h, string line)
        {
            if (h == null) return;
            try { await h.RunOnMainAsync(() => { h.Log(line); return 0; }).ConfigureAwait(false); }
            catch (Exception) { }
        }

        // ── list / delete ───────────────────────────────────────────────────
        /// <summary>저장된 루틴을 "- 이름 (N단계): 요약" 줄로 나열.</summary>
        static ToolOutcome List(RoutineStore store)
        {
            var all = store.All;
            if (all.Count == 0) return ToolOutcome.Success("(저장된 루틴이 없어요)");   // loc-ignore
            var sb = new StringBuilder();
            foreach (var r in all)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("- ").Append(r.Name).Append(" (").Append(r.Steps.Count).Append("단계): ").Append(Brief(r.Steps));   // loc-ignore
            }
            return ToolOutcome.Success(sb.ToString());
        }

        /// <summary>name으로 하나를 찾아 지운다 — 모호하면 후보를 되묻는다(NotFound).</summary>
        static ToolOutcome Delete(ToolArgs a, RoutineStore store)
        {
            var q = a.GetString("name");
            var r = store.Find(q);
            if (r == null) return NotFound(q, store);
            return store.Delete(r.Name) ? ToolOutcome.Success($"'{r.Name}' 루틴을 지웠어요") : ToolOutcome.Failure("not_found", $"'{q}' 루틴이 없어요");   // loc-ignore
        }

        /// <summary>찾기 실패 응답 — 부분 일치 후보가 둘 이상이면 ambiguous(후보 나열), 아니면 not_found.</summary>
        static ToolOutcome NotFound(string q, RoutineStore store)
        {
            var cands = store.Candidates(q);
            return cands.Count > 1
                ? ToolOutcome.Failure("ambiguous", $"'{q}'에 맞는 루틴이 여럿이에요: {string.Join(", ", cands)} — 어느 것인가요?")   // loc-ignore
                : ToolOutcome.Failure("not_found", $"'{q}' 루틴이 없어요");   // loc-ignore
        }

        /// <summary>"launch_app(chrome), snap_layout(two_side_by_side)" — 단계마다 첫 문자열 인자 하나만 힌트로.</summary>
        static string Brief(List<RoutineStep> steps)
        {
            var parts = new List<string>(steps.Count);
            foreach (var s in steps) parts.Add(s.Tool + ArgHint(s));
            return string.Join(", ", parts);
        }

        /// <summary>단계의 첫 문자열 인자를 "(값)"으로, 20자 넘으면 말줄임. 문자열 인자가 없으면 빈 문자열.</summary>
        static string ArgHint(RoutineStep s)
        {
            if (s.Args == null) return "";
            foreach (var kv in s.Args)
                if (kv.Value is string v && v.Length > 0) return "(" + (v.Length > 20 ? v.Substring(0, 20) + "…" : v) + ")";
            return "";
        }
    }
}
