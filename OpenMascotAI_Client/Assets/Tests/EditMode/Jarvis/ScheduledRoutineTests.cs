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
    /// <summary>
    /// 예약 루틴(보고서 F20 클라 몫) — 알람·리마인더의 routine 인자(서버가 판정해 저장된 이름으로 바꿔 보낸다)를 예약과 함께 저장하고,
    /// 만료 때 그 이름으로 루틴을 RoutineTools.Run 경로로 돌린다(조정자 결정 G20). 실행 직전에 확인이 필요한 단계를 다시 보고, 있으면 돌리지 않는다.
    /// FakeHost·FakeTool은 JarvisDispatcherTests와 공유.
    /// </summary>
    public class ScheduledRoutineTests
    {
        string _dir;
        static readonly DateTime Fri = new DateTime(2026, 10, 2, 8, 0, 0);   // 2026-10-02 금요일

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "jarvis-sched-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        string TimersFile => Path.Combine(_dir, "timers.json");

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        // ── 저장소 ──────────────────────────────────────────────────────────

        [Test]
        public void Alarm_And_Reminder_KeepTheRoutineName_AcrossReload()
        {
            var s = new TimerStore(TimersFile);
            var a = s.AddAlarm("09:00", "출근", "weekdays", Fri, " 출근 모드 ");
            var r = s.AddReminder("2026-10-03 21:00", "정리", null, Fri, "저녁 정리");
            Assert.AreEqual("출근 모드", a.Routine, "앞뒤 공백은 지운다");
            Assert.AreEqual("저녁 정리", r.Routine);
            var reloaded = new TimerStore(TimersFile).Entries;
            Assert.AreEqual("출근 모드", reloaded.Single(e => e.Kind == TimerStore.KindAlarm).Routine, "timers.json에 남는다(재시작 뒤에도 돈다)");
            Assert.AreEqual("저녁 정리", reloaded.Single(e => e.Kind == TimerStore.KindReminder).Routine);
        }

        [Test]
        public void WithoutRoutine_IsNull_AndOldFilesWithoutTheKeyStillLoad()
        {
            var s = new TimerStore(TimersFile);
            Assert.IsNull(s.AddAlarm("09:00", "알람", null, Fri).Routine);
            Assert.IsNull(s.AddAlarm("10:00", "알람", null, Fri, "  ").Routine, "빈 이름은 루틴 없음");
            // K10 이전 파일(routine 키 없음)
            File.WriteAllText(TimersFile, "[{\"id\":\"1\",\"kind\":\"alarm\",\"label\":\"회의\",\"due\":\"2026-10-02T09:00:00\",\"repeat\":\"none\"}]");
            var old = new TimerStore(TimersFile).Entries;
            Assert.AreEqual(1, old.Count);
            Assert.IsNull(old[0].Routine);
        }

        [Test]
        public void RepeatingAlarm_DueCopy_CarriesTheRoutine_AndListMentionsIt()
        {
            var s = new TimerStore(TimersFile);
            s.AddAlarm("09:00", "출근", "daily", Fri, "출근 모드");
            StringAssert.Contains("루틴 '출근 모드'", s.Format(Fri), "list_timers가 모델에게 루틴을 알려 준다");
            var due = s.PopDue(Fri.AddHours(1));
            Assert.AreEqual("출근 모드", due.Single().Routine);
            Assert.AreEqual("출근 모드", s.Entries.Single().Routine, "다음 회차에도 남는다");
        }

        // ── 도구 ────────────────────────────────────────────────────────────

        [Test]
        public void SetAlarm_And_AddReminder_PassTheRoutine_AndSayItInTheResult()
        {
            var svc = new TimerTools.Service(_dir);
            var tools = TimerTools.Create(() => svc).ToDictionary(t => t.Name);
            var r1 = tools["set_alarm"].RunAsync(Args("time", "09:00", "routine", "출근 모드"), null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsTrue(r1.Ok, r1.Output);
            StringAssert.Contains("루틴 '출근 모드'", r1.Output);
            var when = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            var r2 = tools["add_reminder"].RunAsync(Args("datetime", when, "text", "정리", "routine", "저녁 정리"), null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsTrue(r2.Ok, r2.Output);
            CollectionAssert.AreEquivalent(new[] { "출근 모드", "저녁 정리" }, svc.Store.Entries.Select(e => e.Routine).ToArray());
            var plain = tools["set_alarm"].RunAsync(Args("time", "10:00"), null, CancellationToken.None).GetAwaiter().GetResult();
            StringAssert.DoesNotContain("루틴", plain.Output, "루틴이 없으면 결과 문장도 예전 그대로");
        }

        /// <summary>만료 감시(Service.Tick)는 루틴이 붙은 예약만 RoutineDue로 알린다 — 토스트·캐릭터 통보는 예전 그대로.</summary>
        [Test]
        public void ServiceTick_RaisesRoutineDue_OnlyForEntriesWithARoutine()
        {
            var svc = new TimerTools.Service(_dir);
            var now = DateTime.Now;
            svc.Store.AddTimer(1, "라면", now.AddSeconds(-5));                                        // 이미 지난 타이머(루틴 없음)
            svc.Store.AddReminder(now.AddMinutes(-1).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), "출근", null, now.AddMinutes(-2), "출근 모드");
            var fired = new List<string>();
            svc.RoutineDue += name => fired.Add(name);
            var host = new FakeHost();
            svc.Tick(1.5f, host);
            CollectionAssert.AreEqual(new[] { "출근 모드" }, fired);
        }

        // ── 실행(RoutineTools.RunScheduledAsync) ───────────────────────────

        sealed class Rig
        {
            public FakeHost Host = new FakeHost();
            public JarvisToolRegistry Reg = new JarvisToolRegistry();
            public JarvisDispatcher D;
            public RoutineStore Store;
            public List<string> Ran = new List<string>();

            public Rig(string dir)
            {
                Store = new RoutineStore(Path.Combine(dir, "routines-" + Guid.NewGuid().ToString("N") + ".json"));
                D = new JarvisDispatcher(Reg, Host, new JarvisExecutionLog(20));
                Reg.Register(new FakeTool { Name = "open", Category = "app", Run = a => { Ran.Add("open:" + a.GetString("x", "")); return ToolOutcome.Success("opened"); } });
                Reg.Register(new FakeTool { Name = "danger", Category = "app", Group = JarvisRiskGroups.Power, Run = a => { Ran.Add("danger"); return ToolOutcome.Success("done"); } });
                Reg.Register(new FakeTool { Name = "get_clipboard_text", Category = "clipboard", Run = a => { Ran.Add("read"); return ToolOutcome.Success("secret"); } });
                Reg.Register(new FakeTool { Name = "open_url", Category = "web", Run = a => { Ran.Add("url"); return ToolOutcome.Success("opened url"); } });
                Reg.Register(new FakeTool { Name = "shellish", Category = "shell", Group = JarvisRiskGroups.Powershell, Run = a => { Ran.Add("shell"); return ToolOutcome.Success("ran"); } });
            }

            public void Save(string name, params string[] tools)
                => Store.Save(name, tools.Select(t => new RoutineStep { Tool = t, Args = new Dictionary<string, object> { ["x"] = t } }).ToList(), DateTime.Now);

            public ScheduledRoutineResult Run(string name)
                => Task.Run(() => RoutineTools.RunScheduledAsync(name, Host, CancellationToken.None, Store, D, Reg)).GetAwaiter().GetResult();
        }

        [Test]
        public void SafeRoutine_Runs_WithoutAnyConfirmPanel()
        {
            var rig = new Rig(_dir);
            rig.Save("출근 모드", "open", "open");
            var r = rig.Run("출근 모드");
            Assert.AreEqual(ScheduledRoutineKind.Ran, r.Kind, r.Report);
            Assert.AreEqual("출근 모드", r.Name);
            CollectionAssert.AreEqual(new[] { "open:open", "open:open" }, rig.Ran);
            Assert.AreEqual(0, rig.Host.Confirms.Count, "예약 실행은 사람이 없을 수 있어 패널을 띄우지 않는다");
            StringAssert.Contains("2단계 중 2 성공", r.Report);
        }

        /// <summary>실행 직전 다시 판정 — 예약 뒤 확인이 필요한 단계가 생겼으면(설정 변경 등) 하나도 돌리지 않고 NeedsConfirm으로 알린다.</summary>
        [Test]
        public void RoutineThatNowNeedsConfirm_IsNotRun()
        {
            var rig = new Rig(_dir);
            rig.Save("정리", "open", "danger");
            var r = rig.Run("정리");
            Assert.AreEqual(ScheduledRoutineKind.NeedsConfirm, r.Kind);
            Assert.AreEqual(0, rig.Ran.Count, "확인이 필요한 단계가 하나라도 있으면 앞 단계도 돌리지 않는다");
            Assert.AreEqual(0, rig.Host.Confirms.Count);
        }

        /// <summary>꺼진 카테고리 단계는 실행 때 건너뛰므로 판정에서 뺀다(서버 routine_schedule·RoutineTools.Run과 같다). 켜지면 다시 확인 대상이 된다.</summary>
        [Test]
        public void DisabledCategoryStep_IsSkippedByTheVerdict_UntilEnabled()
        {
            var rig = new Rig(_dir);
            rig.Save("셸 포함", "open", "shellish");
            rig.Host.Settings = new JarvisSettings { enabled = true, allowShell = false };
            var off = rig.Run("셸 포함");
            Assert.AreEqual(ScheduledRoutineKind.Ran, off.Kind, off.Report);
            CollectionAssert.AreEqual(new[] { "open:open" }, rig.Ran, "꺼진 셸 단계는 돌지 않는다");
            rig.Ran.Clear();
            rig.Host.Settings = new JarvisSettings { enabled = true, allowShell = true };
            Assert.AreEqual(ScheduledRoutineKind.NeedsConfirm, rig.Run("셸 포함").Kind, "켜지면 확인 대상 — 자동 실행하지 않는다");
            Assert.AreEqual(0, rig.Ran.Count);
        }

        /// <summary>
        /// "같은 턴의 읽기 뒤 반출" 표식(부록 S13)은 그 대화 턴의 일이다 — 예약 실행은 턴 밖이라 지난 턴의 표식으로 막지 않는다.
        /// 사용자 앞에서 직접 돌리는 routine run은 예전처럼 확인을 받는다.
        /// </summary>
        [Test]
        public void TurnReadMarker_DoesNotBlockScheduledRuns_ButStillGuardsInteractiveRuns()
        {
            var rig = new Rig(_dir);
            rig.Save("메일", "open_url");
            var read = Task.Run(() => rig.D.HandleAsync(new ToolRequestMsg { call_id = "1", name = "get_clipboard_text", args_json = "{}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsTrue(read.ok);
            var step = rig.Reg.Find("open_url");
            Assert.IsTrue(rig.D.StepNeedsConfirm(step, new ToolArgs(null)), "같은 턴(직접 실행)은 읽기 뒤 반출을 묻는다");
            Assert.IsFalse(rig.D.StepNeedsConfirm(step, new ToolArgs(null), includeTurnRead: false), "턴 밖 판정은 표식을 보지 않는다");
            var r = rig.Run("메일");
            Assert.AreEqual(ScheduledRoutineKind.Ran, r.Kind, r.Report);
            CollectionAssert.AreEqual(new[] { "read", "url" }, rig.Ran);
        }

        [Test]
        public void MissingRoutine_IsNotFound_AndJarvisOff_IsDisabled()
        {
            var rig = new Rig(_dir);
            Assert.AreEqual(ScheduledRoutineKind.NotFound, rig.Run("없는 루틴").Kind);
            rig.Save("출근 모드", "open");
            rig.Host.Settings = new JarvisSettings { enabled = false };
            var off = rig.Run("출근 모드");
            Assert.AreEqual(ScheduledRoutineKind.Disabled, off.Kind, "자비스를 끄면 예약 루틴도 돌리지 않는다(클라 설정이 최종)");
            Assert.AreEqual(0, rig.Ran.Count);
            var notReady = Task.Run(() => RoutineTools.RunScheduledAsync("출근 모드", rig.Host, CancellationToken.None, null, rig.D, rig.Reg)).GetAwaiter().GetResult();
            Assert.AreEqual(ScheduledRoutineKind.NotReady, notReady.Kind);
        }

        /// <summary>chat 페이로드의 needs_confirm(서버 예약 판정에 OR된다) — 실행 경로와 같은 사전 판정을 쓴다.</summary>
        [Test]
        public void NeedsConfirm_UsesTheSameVerdictAsTheRunner()
        {
            var rig = new Rig(_dir);
            rig.Save("안전", "open");
            rig.Save("위험", "open", "danger");
            Assert.IsFalse(RoutineTools.NeedsConfirm(rig.Store.Find("안전"), rig.Host, rig.D, rig.Reg));
            Assert.IsTrue(RoutineTools.NeedsConfirm(rig.Store.Find("위험"), rig.Host, rig.D, rig.Reg));
            Assert.IsTrue(RoutineTools.NeedsConfirm(rig.Store.Find("위험"), rig.Host, null, rig.Reg), "판정기가 없으면 묻는 쪽으로");
        }

        /// <summary>
        /// 예약 실행 결과 → 안내 말풍선(사람 이름 없는 시스템 안내) — 확인이 필요해 건너뛰었거나·루틴이 없거나·자비스가 꺼졌거나·한 단계도 성공하지 못했을 때만.
        /// 잘 돌았으면 말풍선 없이 로그만(루틴이 한 일이 화면에 보인다).
        /// </summary>
        [Test]
        public void ScheduledNotice_OnlyWhenTheRoutineDidNotRun()
        {
            ScheduledRoutineResult R(ScheduledRoutineKind k, int ok = 0, int steps = 2) => new ScheduledRoutineResult { Kind = k, Name = "출근 모드", OkCount = ok, StepCount = steps };
            Assert.AreEqual("'출근 모드' 루틴은 확인이 필요한 단계가 있어 자동 실행하지 않았어요", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.NeedsConfirm)));
            StringAssert.Contains("'출근 모드'", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.NotFound)));
            StringAssert.Contains("찾지 못해", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.NotFound)));
            StringAssert.Contains("자비스 모드가 꺼져", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.Disabled)));
            StringAssert.Contains("성공한 단계가 없어요", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.Ran, ok: 0)));
            Assert.IsNull(RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.Ran, ok: 1)), "잘 돌았으면 말풍선 없음");
            Assert.IsNull(RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.NotReady)), "준비 전(부팅 중)은 로그만");
            Assert.AreEqual("앱이 꺼져 있던 동안 지난 알람이라 '출근 모드' 루틴은 실행하지 않았어요", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.Missed)));
            Assert.AreEqual("대화나 다른 작업이 길어져 '출근 모드' 루틴을 실행하지 않았어요", RoutineTools.ScheduledNotice(R(ScheduledRoutineKind.Expired)));
            Assert.IsNull(RoutineTools.ScheduledNotice(null));
        }

        [Test]
        public void ScheduledRun_ReportsStepCount()
        {
            var rig = new Rig(_dir);
            rig.Save("세트", "open", "open", "open");
            var r = rig.Run("세트");
            Assert.AreEqual(3, r.StepCount);
            Assert.AreEqual(3, r.OkCount);
        }

        /// <summary>S9에서 뺀 도구가 든 저장 루틴 — 그 단계는 돌지 않고 지원 중단이라고 알린다(나머지 단계는 그대로).</summary>
        [Test]
        public void RetiredToolStep_ReportsDeprecation_OthersStillRun()
        {
            var rig = new Rig(_dir);
            rig.Save("옛 루틴", "open", "clipboard_history");
            var r = rig.Run("옛 루틴");
            Assert.AreEqual(ScheduledRoutineKind.Ran, r.Kind, r.Report);
            CollectionAssert.AreEqual(new[] { "open:open" }, rig.Ran);
            StringAssert.Contains("지원이 중단된 도구", r.Report);
        }

        // ── 시작 조건·대기열(JarvisHost.Routines가 쓴다, K10 검토 1) ─────────

        /// <summary>
        /// 대화 턴 도중(응답을 기다리거나 말하는 중)에는 시작하지 않는다 — 도구 호출 사이에 끼어 돌면 그 턴의 tool_request가 루틴 뒤에 쌓여 서버가 timeout으로
        /// 넘어간다. 서버 연결이 없으면 막지 않는다(대화가 있을 수 없다). 도구 요청이 도는 중·확인 패널이 떠 있음·실행기 준비 전도 기다린다.
        /// </summary>
        [Test]
        public void CanStart_WaitsForTheConversationTurn_ButNotWithoutAConnection()
        {
            Assert.IsFalse(ScheduledRoutineQueue.CanStart(ready: true, toolBusy: false, confirmOpen: false, serverConnected: true, serverSpeakingOrWaiting: true), "대화 중");
            Assert.IsTrue(ScheduledRoutineQueue.CanStart(ready: true, toolBusy: false, confirmOpen: false, serverConnected: false, serverSpeakingOrWaiting: true), "연결 없음 — 막지 않는다");
            Assert.IsTrue(ScheduledRoutineQueue.CanStart(ready: true, toolBusy: false, confirmOpen: false, serverConnected: true, serverSpeakingOrWaiting: false));
            Assert.IsFalse(ScheduledRoutineQueue.CanStart(ready: true, toolBusy: true, confirmOpen: false, serverConnected: true, serverSpeakingOrWaiting: false), "도구 요청이 도는 중");
            Assert.IsFalse(ScheduledRoutineQueue.CanStart(ready: true, toolBusy: false, confirmOpen: true, serverConnected: true, serverSpeakingOrWaiting: false), "확인 패널");
            Assert.IsFalse(ScheduledRoutineQueue.CanStart(ready: false, toolBusy: false, confirmOpen: false, serverConnected: false, serverSpeakingOrWaiting: false), "실행기 준비 전");
        }

        /// <summary>시작할 수 없는 동안은 기다리고(대화가 끝나면 시작), 5분을 넘기면 실행하지 않고 꺼내 안내한다(Expired).</summary>
        [Test]
        public void Queue_WaitsWhileItCannotStart_ThenStarts_OrGivesUpAfterFiveMinutes()
        {
            Assert.AreEqual(300f, ScheduledRoutineQueue.WaitSec);
            var q = new ScheduledRoutineQueue();
            q.Add(" 출근 모드 ", 0f);
            Assert.AreEqual(ScheduledPickKind.None, q.Next(10f, canStart: false).Kind, "대화 중이면 기다린다");
            Assert.AreEqual(1, q.Count);
            var start = q.Next(20f, canStart: true);
            Assert.AreEqual(ScheduledPickKind.Start, start.Kind);
            Assert.AreEqual("출근 모드", start.Name, "앞뒤 공백은 지운다");
            Assert.AreEqual(0, q.Count);

            q.Add("저녁 정리", 100f);
            Assert.AreEqual(ScheduledPickKind.None, q.Next(100f + 300f, canStart: false).Kind, "딱 5분까지는 기다린다");
            var expired = q.Next(100f + 300.5f, canStart: false);
            Assert.AreEqual(ScheduledPickKind.Expired, expired.Kind);
            Assert.AreEqual("저녁 정리", expired.Name);
            Assert.AreEqual(0, q.Count);
            Assert.AreEqual(ScheduledPickKind.None, q.Next(1000f, canStart: true).Kind, "빈 대기열");
        }

        [Test]
        public void Queue_IgnoresBlankNames_AndClearEmptiesIt()
        {
            var q = new ScheduledRoutineQueue();
            q.Add(null, 0f); q.Add("  ", 0f);
            Assert.AreEqual(0, q.Count);
            q.Add("a", 0f); q.Add("b", 0f);
            Assert.AreEqual(2, q.Count);
            Assert.AreEqual("a", q.Next(1f, canStart: true).Name, "들어온 순서대로");
            q.Clear();
            Assert.AreEqual(0, q.Count);
        }

        // ── 앱이 꺼져 있던 동안 지난 알람(G21) ─────────────────────────────

        [Test]
        public void RoutineMissed_IsMoreThanTenMinutesLate()
        {
            Assert.AreEqual(TimeSpan.FromMinutes(10), TimerStore.RoutineLateLimit);
            var e = new TimerEntry { Kind = TimerStore.KindAlarm, Label = "출근", Due = Fri, Routine = "출근 모드" };
            Assert.IsFalse(TimerStore.IsRoutineMissed(e, Fri.AddMinutes(10)), "딱 10분은 돌린다");
            Assert.IsTrue(TimerStore.IsRoutineMissed(e, Fri.AddMinutes(10).AddSeconds(1)));
            Assert.IsFalse(TimerStore.IsRoutineMissed(e, Fri.AddSeconds(1)));
            Assert.IsFalse(TimerStore.IsRoutineMissed(new TimerEntry { Kind = TimerStore.KindAlarm, Due = Fri }, Fri.AddHours(5)), "루틴 없는 예약은 해당 없음");
            Assert.IsFalse(TimerStore.IsRoutineMissed(null, Fri));
        }

        /// <summary>
        /// 앱이 꺼져 있던 동안 지난 알람 — 켜진 뒤 첫 만료 감시에서 토스트·캐릭터 통보는 그대로 하되, 만료 뒤 10분이 넘은 예약의 루틴은 돌리지 않고
        /// RoutineMissed로 알린다(호스트가 안내 말풍선). 10분 안이면 예전처럼 RoutineDue.
        /// </summary>
        [Test]
        public void ServiceTick_LateAlarm_ReportsMissedInsteadOfRunningTheRoutine()
        {
            var svc = new TimerTools.Service(_dir);
            var now = DateTime.Now;
            string F(DateTime t) => t.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            svc.Store.AddReminder(F(now.AddMinutes(-30)), "출근", null, now.AddMinutes(-31), "출근 모드");   // 30분 지남(앱이 꺼져 있었다)
            svc.Store.AddReminder(F(now.AddMinutes(-5)), "정리", null, now.AddMinutes(-6), "저녁 정리");     // 5분 지남
            var due = new List<string>();
            var missed = new List<string>();
            svc.RoutineDue += n => due.Add(n);
            svc.RoutineMissed += n => missed.Add(n);
            var host = new FakeHost();
            svc.Tick(1.5f, host);
            CollectionAssert.AreEqual(new[] { "저녁 정리" }, due);
            CollectionAssert.AreEqual(new[] { "출근 모드" }, missed);
            Assert.AreEqual(2, host.Toasts.Count, "알람 알림은 둘 다 그대로");
        }
    }
}
