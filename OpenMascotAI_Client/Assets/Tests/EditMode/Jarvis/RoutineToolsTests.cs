using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>routine(save/run/list/delete) 러너 — 루틴 스펙 §4. FakeHost·FakeTool은 JarvisDispatcherTests와 공유.</summary>
    public class RoutineToolsTests
    {
        string _file; FakeHost _host; JarvisToolRegistry _reg; JarvisUndoJournal _undo; JarvisRecentCalls _recent;
        JarvisDispatcher _d; RoutineStore _store; IJarvisTool _routine;
        readonly List<string> _ran = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _file = Path.Combine(Path.GetTempPath(), "jarvis-routinetools-" + Guid.NewGuid().ToString("N") + ".json");
            _host = new FakeHost(); _reg = new JarvisToolRegistry(); _undo = new JarvisUndoJournal(20); _recent = new JarvisRecentCalls(20);
            _d = new JarvisDispatcher(_reg, _host, new JarvisExecutionLog(20), _undo, _recent);
            _store = new RoutineStore(_file);
            _ran.Clear();
            _reg.Register(new FakeTool { Name = "open", Category = "app", Run = a => { _ran.Add("open:" + a.GetString("x", "")); return ToolOutcome.Success("opened").WithUndo("닫기", () => Task.FromResult(ToolOutcome.Success("closed"))); } });
            _reg.Register(new FakeTool { Name = "danger", Category = "app", Group = JarvisRiskGroups.Power, Run = a => { _ran.Add("danger"); return ToolOutcome.Success("done"); } });
            _reg.Register(new FakeTool { Name = "fail", Category = "app", Run = a => { _ran.Add("fail"); return ToolOutcome.Failure("boom", "터졌어요"); } });
            _reg.Register(new FakeTool { Name = "shot", Category = "screen" });
            _reg.Register(new FakeTool { Name = "me", Category = "self" });
            _routine = RoutineTools.Create(() => _store, () => _recent, () => _d, () => _reg).Single();
            _reg.Register(_routine);
        }

        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }
        static object Step(string tool, string k = null, string v = null)
        {
            var o = new Dictionary<string, object> { ["tool"] = tool };
            if (k != null) o["args"] = new Dictionary<string, object> { [k] = v };
            return o;
        }
        ToolOutcome Run(ToolArgs a) => Task.Run(() => _routine.RunAsync(a, _host, CancellationToken.None)).GetAwaiter().GetResult();
        void SaveDirect(string name, params (string tool, string x)[] steps)
            => _store.Save(name, steps.Select(s => new RoutineStep { Tool = s.tool, Args = s.x == null ? new Dictionary<string, object>() : new Dictionary<string, object> { ["x"] = s.x } }).ToList(), DateTime.Now);

        // ── risk / timeout / detail ──
        [Test]
        public void RiskGroup_SaveDelete_AliasRegister_RunList_None()
        {
            Assert.AreEqual(JarvisRiskGroups.AliasRegister, _routine.RiskGroup(Args("action", "save")));
            Assert.AreEqual(JarvisRiskGroups.AliasRegister, _routine.RiskGroup(Args("action", " Delete")));
            Assert.IsNull(_routine.RiskGroup(Args("action", "run")));
            Assert.IsNull(_routine.RiskGroup(Args("action", "list")));
            Assert.IsNull(_routine.RiskGroup(Args()));
        }

        [Test]
        public void TimeoutSteps_IsStepCountForRun_AndConfirmDetailListsSteps()
        {
            SaveDirect("세트", ("open", "a"), ("open", "b"), ("open", "c"));
            var tb = (ToolBase)_routine;
            Assert.AreEqual(3, tb.TimeoutSteps(Args("action", "run", "name", "세트")));
            Assert.AreEqual(1, tb.TimeoutSteps(Args("action", "run", "name", "없음")));
            Assert.AreEqual(1, tb.TimeoutSteps(Args("action", "list")));
            var detail = tb.ConfirmDetail(Args("action", "save", "name", "n", "steps", new List<object> { Step("open", "x", "a"), Step("open", "x", "b") }));
            StringAssert.Contains("1. open(x=a)", detail); StringAssert.Contains("2. open(x=b)", detail);
            Assert.IsNull(tb.ConfirmDetail(Args("action", "run", "name", "세트")));
        }

        // ── save ──
        [Test]
        public void Save_FromSteps_ThenList()
        {
            var r = Run(Args("action", "save", "name", "세트", "steps", new List<object> { Step("open", "x", "chrome"), Step("open", "x", "slack") }));
            Assert.IsTrue(r.Ok, r.Output);
            StringAssert.Contains("'세트' 저장 — 2단계: open(chrome), open(slack)", r.Output);
            var l = Run(Args("action", "list"));
            StringAssert.Contains("- 세트 (2단계): open(chrome), open(slack)", l.Output);
        }

        [Test]
        public void Save_FromLastN_UsesRecentInExecutionOrder()
        {
            Task.Run(() => _d.HandleAsync(new ToolRequestMsg { call_id = "1", name = "open", args_json = "{\"x\":\"first\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Task.Run(() => _d.HandleAsync(new ToolRequestMsg { call_id = "2", name = "open", args_json = "{\"x\":\"second\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            var r = Run(Args("action", "save", "name", "방금", "last_n", 2.0));
            Assert.IsTrue(r.Ok, r.Output);
            var steps = _store.Find("방금").Steps;
            Assert.AreEqual("first", steps[0].Args["x"]); Assert.AreEqual("second", steps[1].Args["x"]);
        }

        [Test]
        public void Save_Rejects_Forbidden_Unknown_Missing()
        {
            Assert.AreEqual("bad_arg", Run(Args("action", "save", "name", "n", "steps", new List<object> { Step("shot") })).Error);
            StringAssert.Contains("루틴에 넣을 수 없어요", Run(Args("action", "save", "name", "n", "steps", new List<object> { Step("me") })).Output);
            StringAssert.Contains("없는 도구", Run(Args("action", "save", "name", "n", "steps", new List<object> { Step("nope") })).Output);
            StringAssert.Contains("steps", Run(Args("action", "save", "name", "n")).Output);
            StringAssert.Contains("최근 작업이 없어요", Run(Args("action", "save", "name", "n", "last_n", 3.0)).Output);
            StringAssert.Contains("2번째", Run(Args("action", "save", "name", "n", "steps", new List<object> { Step("open"), new Dictionary<string, object>() })).Output);
            Assert.AreEqual(0, _store.Count);
        }

        // ── run ──
        [Test]
        public void Run_NoRisk_NoConfirm_RunsAll_StepsNotRecorded_UndoPushed()
        {
            SaveDirect("세트", ("open", "a"), ("open", "b"));
            var r = Run(Args("action", "run", "name", "세트"));
            Assert.IsTrue(r.Ok, r.Output);
            Assert.AreEqual(0, _host.Confirms.Count);
            CollectionAssert.AreEqual(new[] { "open:a", "open:b" }, _ran);
            StringAssert.Contains("'세트' 2단계 중 2 성공", r.Output);
            StringAssert.Contains("1. open(x=a) → ok", r.Output);
            Assert.AreEqual(0, _recent.Count, "루틴 단계는 최근 기록에 남지 않는다");
            Assert.AreEqual(2, _undo.Count, "단계의 되돌리기는 저널에 쌓인다");
            Assert.IsTrue(_host.Logs.Any(l => l.Contains("├ 1. open(x=a) → ok")));
        }

        [Test]
        public void Run_WithRiskyStep_ConfirmsOnce_WithMarkedDetail()
        {
            SaveDirect("위험", ("open", "a"), ("danger", null), ("open", "b"));
            var r = Run(Args("action", "run", "name", "위험"));
            Assert.IsTrue(r.Ok, r.Output);
            Assert.AreEqual(1, _host.Confirms.Count);
            var c = _host.Confirms[0];
            StringAssert.Contains("'위험' 루틴 3단계 중 1단계가 확인이 필요해요", c.Message);
            StringAssert.Contains("1. open(x=a)", c.Detail);
            StringAssert.Contains("⚠ 2. danger()", c.Detail);
            StringAssert.DoesNotContain("⚠ 1.", c.Detail);
            CollectionAssert.AreEqual(new[] { "open:a", "danger", "open:b" }, _ran);
        }

        /// <summary>
        /// 검토(최종) 4 — 루틴 확인은 단계 중 가장 엄한 위험 그룹을 Group에 싣는다. 전원·강제 종료·PowerShell 단계가 든 루틴은
        /// 화자 등록 없이 음성 "응"으로 승인되지 않는다(직접 호출과 같은 제한).
        /// </summary>
        [Test]
        public void Run_RiskyRoutine_ConfirmCarriesMostSevereGroup()
        {
            _reg.Register(new FakeTool { Name = "bin", Category = "app", Group = JarvisRiskGroups.Recycle });
            SaveDirect("섞임", ("bin", null), ("danger", null));
            Run(Args("action", "run", "name", "섞임"));
            Assert.AreEqual(1, _host.Confirms.Count);
            Assert.AreEqual(JarvisRiskGroups.Power, _host.Confirms[0].Group);
            Assert.IsFalse(JarvisRiskPolicy.VoiceAnswerAllowed(_host.Confirms[0].Group, false), "전원 단계가 든 루틴은 화자 등록 없으면 음성 승인 불가");

            SaveDirect("가벼움", ("bin", null));
            Run(Args("action", "run", "name", "가벼움"));
            Assert.AreEqual(JarvisRiskGroups.Recycle, _host.Confirms[1].Group, "고위험 단계가 없으면 그 단계의 그룹");
        }

        [Test]
        public void Run_Denied_RunsNothing_TimeoutIsDistinct()
        {
            SaveDirect("위험", ("open", "a"), ("danger", null));
            _host.ConfirmAnswer = false;
            var r = Run(Args("action", "run", "name", "위험"));
            Assert.IsFalse(r.Ok); Assert.AreEqual("denied_by_user", r.Error);
            Assert.AreEqual(0, _ran.Count);
            _host.ConfirmTimeout = true;
            Assert.AreEqual("confirm_timeout", Run(Args("action", "run", "name", "위험")).Error);
            Assert.AreEqual(0, _ran.Count);
        }

        [Test]
        public void Run_ContinuesAfterFailure_AllFailIsRoutineFailed()
        {
            SaveDirect("반", ("fail", null), ("open", "b"));
            var r = Run(Args("action", "run", "name", "반"));
            Assert.IsTrue(r.Ok, "하나라도 성공하면 Success");
            StringAssert.Contains("2단계 중 1 성공", r.Output);
            StringAssert.Contains("1. fail() → 실패: 터졌어요", r.Output);
            CollectionAssert.AreEqual(new[] { "fail", "open:b" }, _ran);

            SaveDirect("전멸", ("fail", null), ("nope", null));
            var f = Run(Args("action", "run", "name", "전멸"));
            Assert.IsFalse(f.Ok); Assert.AreEqual("routine_failed", f.Error);
            StringAssert.Contains("없는 도구예요", f.Output, "실행 시에도 없는 도구는 금지 검사에서 걸린다");
        }

        /// <summary>루틴은 실행 도중 스스로 패널을 띄운다 — 사용자가 패널을 읽는 시간이 도구 타임아웃을 잡아먹으면 안 된다(리뷰 #1).</summary>
        [Test]
        public void Run_ConfirmWait_DoesNotEatToolTimeout()
        {
            _reg.Register(_routine);
            SaveDirect("위험", ("danger", null));
            _d.TimeoutOverrideMs = 100;                 // 단계 1 × 100ms
            _host.Settings.confirmWaitSec = 1;          // + (1 + 5)s 여유
            _host.ConfirmDelayMs = 400;                 // 패널이 400ms 열려 있음 — 예산 100ms만이면 timeout
            var r = Task.Run(() => _d.HandleAsync(new ToolRequestMsg { call_id = "r", name = "routine", args_json = "{\"action\":\"run\",\"name\":\"위험\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsTrue(r.ok, r.error + " " + r.output);
            CollectionAssert.AreEqual(new[] { "danger" }, _ran);
        }

        /// <summary>새 채팅 인터럽트로 취소되면 남은 단계는 돌지 않고, 이미 끝난 단계의 undo만 저널에 남는다.</summary>
        [Test]
        public void Run_Cancelled_MidRoutine_StopsAndKeepsDoneUndo()
        {
            var cts = new CancellationTokenSource();
            _reg.Register(new FakeTool { Name = "cancel", Category = "app", Run = a => { _ran.Add("cancel"); cts.Cancel(); return ToolOutcome.Success("x"); } });
            SaveDirect("중단", ("open", "a"), ("cancel", null), ("open", "c"));
            Assert.Throws<OperationCanceledException>(() =>
            {
                try { Task.Run(() => _routine.RunAsync(Args("action", "run", "name", "중단"), _host, cts.Token)).GetAwaiter().GetResult(); }
                catch (AggregateException e) { throw e.InnerException; }
            });
            CollectionAssert.AreEqual(new[] { "open:a", "cancel" }, _ran, "3단계는 돌지 않는다");
            Assert.AreEqual(1, _undo.Count, "끝난 open의 undo만");
        }

        /// <summary>꺼진 카테고리·금지 도구 단계는 확인 대상에서 빠지고 "(꺼짐)"으로 표시되며, 실행 단계에서 실패로 보고된다(리뷰 #4·#5).</summary>
        [Test]
        public void Run_DisabledCategory_And_ForbiddenStep_NotConfirmed_ReportedFailed()
        {
            _reg.Register(new FakeTool { Name = "sh", Category = "shell", Group = JarvisRiskGroups.Powershell });
            _store.Save("혼합", new List<RoutineStep>
            {
                new RoutineStep { Tool = "open", Args = new Dictionary<string, object> { ["x"] = "a" } },
                new RoutineStep { Tool = "sh" },        // allowShell=false
                new RoutineStep { Tool = "me" },        // self — 손으로 고친 파일에서만 나올 수 있는 단계
            }, DateTime.Now);
            var r = Run(Args("action", "run", "name", "혼합"));
            Assert.AreEqual(0, _host.Confirms.Count, "꺼진 셸 단계 때문에 패널을 띄우지 않는다");
            Assert.IsTrue(r.Ok, r.Output);
            StringAssert.Contains("3단계 중 1 성공", r.Output);
            StringAssert.Contains("2. sh() → 실패:", r.Output);
            StringAssert.Contains("루틴에 넣을 수 없어요", r.Output);
            CollectionAssert.AreEqual(new[] { "open:a" }, _ran);
        }

        /// <summary>
        /// 지원 중단 도구(S9) — 저장은 거부하고(건너뛴다는 말을 섞지 않는다), 손으로 고친 routines.json의 실행은 그 단계만 건너뛰었다고 알리며 다시 저장하라고 한다.
        /// </summary>
        [Test]
        public void RetiredTool_SaveRefuses_RunSkips_WithSeparateWords()
        {
            var save = Run(Args("action", "save", "name", "n", "steps", new List<object> { Step("open", "x", "a"), Step("clipboard_history") }));
            Assert.IsFalse(save.Ok);
            StringAssert.Contains("지원이 중단된 도구라 루틴에 넣을 수 없어요", save.Output);
            StringAssert.DoesNotContain("건너뛰", save.Output, "저장은 통째로 거부 — 건너뛴다는 말은 틀리다");
            Assert.IsNull(_store.FindExact("n"));

            SaveDirect("옛 루틴", ("open", "a"), ("clipboard_history", null));
            var run = Run(Args("action", "run", "name", "옛 루틴"));
            StringAssert.Contains("지원이 중단된 도구라 이 단계는 건너뛰었어요", run.Output);
            StringAssert.Contains("다시 저장해 주세요", run.Output);
            CollectionAssert.AreEqual(new[] { "open:a" }, _ran);
        }

        /// <summary>셸 단계가 확인 대상이면 Detail에 스크립트 전문이 붙는다(리뷰 #3).</summary>
        [Test]
        public void Run_ShellStep_ShowsFullScriptInDetail()
        {
            _host.Settings.allowShell = true;
            _reg.Register(new FakeTool { Name = "run_powershell", Category = "shell", Group = JarvisRiskGroups.Powershell, Run = a => { _ran.Add("ps"); return ToolOutcome.Success("x"); } });
            var script = "Get-ChildItem C:\\Users\\me\\Docs -Recurse | Where-Object Length -gt 100MB | Remove-Item -WhatIf";
            _store.Save("셸", new List<RoutineStep> { new RoutineStep { Tool = "run_powershell", Args = new Dictionary<string, object> { ["script"] = script } } }, DateTime.Now);
            var r = Run(Args("action", "run", "name", "셸"));
            Assert.IsTrue(r.Ok, r.Output);
            Assert.AreEqual(1, _host.Confirms.Count);
            StringAssert.Contains("⚠ 1. run_powershell(", _host.Confirms[0].Detail);
            StringAssert.Contains("--- 1. run_powershell ---\n" + script, _host.Confirms[0].Detail);
        }

        [Test]
        public void Run_NotFound_Ambiguous_Delete()
        {
            Assert.AreEqual("not_found", Run(Args("action", "run", "name", "없음")).Error);
            SaveDirect("작업 시작", ("open", "a")); SaveDirect("작업 끝", ("open", "b"));
            var amb = Run(Args("action", "run", "name", "작업"));
            Assert.AreEqual("ambiguous", amb.Error); StringAssert.Contains("작업 시작", amb.Output); StringAssert.Contains("작업 끝", amb.Output);
            Assert.AreEqual(0, _ran.Count);
            var del = Run(Args("action", "delete", "name", "작업 끝"));
            Assert.IsTrue(del.Ok, del.Output); StringAssert.Contains("'작업 끝' 루틴을 지웠어요", del.Output);
            Assert.AreEqual(1, _store.Count);
            Assert.AreEqual("bad_arg", Run(Args("action", "explode")).Error);
            Assert.AreEqual("bad_arg", Run(Args()).Error);
        }
    }
}
