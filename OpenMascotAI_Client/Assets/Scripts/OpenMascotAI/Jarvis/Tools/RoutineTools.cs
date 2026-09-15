using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 사용자 정의 루틴 도구 `routine(action=save|run|list|delete)` — 스펙 2026-09-11 루틴 §2·§4.
    /// save/delete는 별칭 등록과 같은 확인 그룹(디스패처가 묻는다). run은 러너가 단계별 위험을 모아
    /// **한 번** 묻고, 단계는 디스패처의 실행 경로(RunStepAsync: 카테고리 검사·타임아웃·undo 저널)로 돌린다.
    /// 한 단계가 실패해도 계속 간다 — 루틴은 "여러 개를 한꺼번에"가 본질이라 멈추면 나머지를 손으로 해야 한다.
    /// </summary>
    public static class RoutineTools
    {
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

        static T Get<T>(Func<T> f) where T : class
        {
            try { return f?.Invoke(); } catch (Exception) { return null; }
        }

        static string ActionOf(ToolArgs a) => (a.GetString("action") ?? "").Trim().ToLowerInvariant();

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
        static ToolOutcome Save(ToolArgs a, RoutineStore store, JarvisRecentCalls recent, JarvisToolRegistry registry)
        {
            if (!TryResolveSteps(a, recent, out var steps, out var err)) return ToolOutcome.Failure("bad_arg", err);
            foreach (var s in steps)
            {
                var why = Forbidden(s.Tool, registry);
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

        /// <summary>루틴에 넣을 수 없는 도구 — 마스코트 자신(self: routine·undo·mascot)과 화면 캡처(screen), 그리고 없는 도구.</summary>
        static string Forbidden(string tool, JarvisToolRegistry registry)
        {
            var t = registry?.Find(tool);
            if (t == null) return $"'{tool}'은(는) 없는 도구예요";   // loc-ignore
            if (t.Category == JarvisCategories.Self || t.Category == JarvisCategories.Screen)
                return $"'{tool}'은(는) 루틴에 넣을 수 없어요 (마스코트 제어·화면 캡처)";   // loc-ignore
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
        static async Task<ToolOutcome> Run(ToolArgs a, IJarvisHost h, CancellationToken ct, RoutineStore store,
                                          JarvisDispatcher dispatcher, JarvisToolRegistry registry)
        {
            if (dispatcher == null || registry == null) return ToolOutcome.Failure("not_ready", "실행기가 아직 준비되지 않았어요");   // loc-ignore
            var q = a.GetString("name");
            var r = store.Find(q);
            if (r == null) return NotFound(q, store);

            // 사전 위험 판정 — 단계 하나라도 확인 대상이면 패널 한 번에 전체 단계를 보여 준다(⚠ = 확인 대상).
            // 설정에서 꺼진 카테고리·금지 도구는 어차피 실행 단계에서 실패하므로 확인 대상에서 빼고 "(꺼짐)"으로 표시한다.
            var stepArgs = new List<ToolArgs>(r.Steps.Count);
            var lines = new List<string>(r.Steps.Count);
            var scripts = new List<string>();
            int risky = 0;
            var settings = h?.Settings;
            for (int i = 0; i < r.Steps.Count; i++)
            {
                var s = r.Steps[i];
                var args = new ToolArgs(new Dictionary<string, object>(s.Args ?? new Dictionary<string, object>()));
                stepArgs.Add(args);
                var tool = registry.Find(s.Tool);
                bool runnable = tool != null && Forbidden(s.Tool, registry) == null
                                && (settings == null || settings.IsCategoryAllowed(tool.Category));
                bool needs = runnable && dispatcher.StepNeedsConfirm(tool, args);
                if (needs) risky++;
                lines.Add($"{(needs ? "⚠ " : "")}{i + 1}. {s.Tool}({JarvisDispatcher.Summarize(args)}){(tool != null && !runnable ? " " + Loc.T("(꺼짐)") : "")}");
                // 셸 단계는 요약 40자로는 무엇을 실행하는지 알 수 없다 — 직접 호출과 같이 스크립트 전문을 아래에 붙인다(리뷰 #3).
                if (needs && tool.Category == JarvisCategories.Shell)
                {
                    var script = args.GetString("script") ?? args.GetString("cmd");
                    if (!string.IsNullOrEmpty(script)) scripts.Add($"--- {i + 1}. {s.Tool} ---\n{script}");
                }
            }
            if (scripts.Count > 0) lines.Add(string.Join("\n", scripts));
            if (risky > 0)
            {
                if (h == null) return ToolOutcome.Failure("denied_by_user", "확인을 받을 수 없어요");   // loc-ignore
                var creq = new ConfirmRequest
                {
                    ToolName = "routine", Title = Loc.T("정말 할까요?"),
                    Message = Loc.F("'{0}' 루틴 {1}단계 중 {2}단계가 확인이 필요해요. 전부 실행할까요?", r.Name, r.Steps.Count, risky),
                    Detail = string.Join("\n", lines),
                    WaitSec = h.Settings?.confirmWaitSec ?? 30,
                };
                bool yes = await h.ConfirmAsync(creq, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (!yes) return ToolOutcome.Failure(creq.TimedOut ? "confirm_timeout" : "denied_by_user", "루틴을 실행하지 않았어요");   // loc-ignore
            }

            var sb = new StringBuilder();
            int okCount = 0;
            bool showInLog = settings?.showInLog != false;
            for (int i = 0; i < r.Steps.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var s = r.Steps[i];
                ToolOutcome res;
                // 손으로 고친 routines.json에 self(routine·undo·mascot)·screen 단계가 들어 있어도 돌리지 않는다 — 루틴 재귀 방지(리뷰 #4).
                var forbidden = Forbidden(s.Tool, registry);
                if (forbidden != null) res = ToolOutcome.Failure("bad_arg", forbidden);
                else
                {
                    try { res = await dispatcher.RunStepAsync(s.Tool, stepArgs[i], ct).ConfigureAwait(false); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception e) { res = ToolOutcome.Failure("exception", e.Message); }
                }
                if (res != null && res.Ok) okCount++;
                var line = $"{i + 1}. {s.Tool}({JarvisDispatcher.Summarize(stepArgs[i])}) → {(res != null && res.Ok ? "ok" : "실패: " + (res?.Output ?? res?.Error ?? "?"))}";   // loc-ignore
                sb.Append('\n').Append(line);
                if (showInLog) await LogAsync(h, "[JARVIS]   ├ " + line).ConfigureAwait(false);
            }
            var report = $"'{r.Name}' {r.Steps.Count}단계 중 {okCount} 성공" + sb;   // loc-ignore
            return okCount > 0 ? ToolOutcome.Success(report) : ToolOutcome.Failure("routine_failed", report);
        }

        /// <summary>IJarvisHost.Log는 메인스레드 전용 계약 — 러너는 스레드풀에서 돌므로 되돌려 남긴다(종료 중이면 포기).</summary>
        static async Task LogAsync(IJarvisHost h, string line)
        {
            if (h == null) return;
            try { await h.RunOnMainAsync(() => { h.Log(line); return 0; }).ConfigureAwait(false); }
            catch (Exception) { }
        }

        // ── list / delete ───────────────────────────────────────────────────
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

        static ToolOutcome Delete(ToolArgs a, RoutineStore store)
        {
            var q = a.GetString("name");
            var r = store.Find(q);
            if (r == null) return NotFound(q, store);
            return store.Delete(r.Name) ? ToolOutcome.Success($"'{r.Name}' 루틴을 지웠어요") : ToolOutcome.Failure("not_found", $"'{q}' 루틴이 없어요");   // loc-ignore
        }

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

        static string ArgHint(RoutineStep s)
        {
            if (s.Args == null) return "";
            foreach (var kv in s.Args)
                if (kv.Value is string v && v.Length > 0) return "(" + (v.Length > 20 ? v.Substring(0, 20) + "…" : v) + ")";
            return "";
        }
    }
}
