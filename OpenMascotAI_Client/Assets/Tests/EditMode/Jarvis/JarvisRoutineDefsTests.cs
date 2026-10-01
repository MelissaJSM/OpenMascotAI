using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 예약 루틴 정의(보고서 F20 클라 몫) — chat 페이로드 jarvis.routine_defs. 저장 루틴 전부를 [{name, steps:[{tool, args_json}], needs_confirm}]로,
    /// needs_confirm은 루틴마다 클라 판정(단계 중 하나라도 확인이 필요한가)을 그대로 싣고, 너무 많으면 잘라 보낸 뒤 로그를 남긴다.
    /// </summary>
    public class JarvisRoutineDefsTests
    {
        static Routine R(string name, params (string tool, Dictionary<string, object> args)[] steps)
        {
            var r = new Routine { Name = name, Created = new DateTime(2026, 10, 2) };
            foreach (var s in steps) r.Steps.Add(new RoutineStep { Tool = s.tool, Args = s.args ?? new Dictionary<string, object>() });
            return r;
        }

        static Dictionary<string, object> A(string k, object v) => new Dictionary<string, object> { [k] = v };

        [Test]
        public void Build_CarriesNameStepsAndPerRoutineVerdict()
        {
            var routines = new List<Routine>
            {
                R("출근 모드", ("launch_app", A("name_or_path", "chrome")), ("set_volume", A("level", 30.0))),
                R("정리", ("move_to_recycle_bin", A("path", "a.txt"))),
            };
            var defs = JarvisRoutineDefs.Build(routines, r => r.Name == "정리");
            Assert.AreEqual(2, defs.Length);
            Assert.AreEqual("출근 모드", defs[0].name);
            Assert.IsFalse(defs[0].needs_confirm);
            Assert.AreEqual(2, defs[0].steps.Length);
            Assert.AreEqual("launch_app", defs[0].steps[0].tool);
            Assert.AreEqual("{\"name_or_path\":\"chrome\"}", defs[0].steps[0].args_json, "인자는 서버가 json.loads로 읽는 문자열");
            Assert.AreEqual("set_volume", defs[0].steps[1].tool);
            Assert.IsTrue(defs[1].needs_confirm, "판정 콜백 결과를 루틴마다 싣는다");
        }

        [Test]
        public void Build_EmptyArgs_AreEmptyObject_AndNullRoutinesAreEmpty()
        {
            var defs = JarvisRoutineDefs.Build(new List<Routine> { R("a", ("list_monitors", null)) }, _ => false);
            Assert.AreEqual("{}", defs[0].steps[0].args_json);
            Assert.AreEqual(0, JarvisRoutineDefs.Build(null, _ => false).Length);
            Assert.AreEqual(0, JarvisRoutineDefs.Build(new List<Routine>(), _ => false).Length);
        }

        /// <summary>판정 콜백이 던지면 그 루틴은 확인이 필요한 것으로(서버가 예약을 거부한다 — 묻는 쪽으로 기운다).</summary>
        [Test]
        public void Build_VerdictThatThrows_CountsAsNeedsConfirm()
        {
            var defs = JarvisRoutineDefs.Build(new List<Routine> { R("a", ("launch_app", A("name_or_path", "x"))) }, _ => throw new InvalidOperationException("boom"));
            Assert.IsTrue(defs[0].needs_confirm);
        }

        /// <summary>
        /// 상한(루틴 50개·단계 20개) — 손으로 고친 routines.json이 커도 페이로드가 끝없이 자라지 않게 잘라 보내고 로그를 남긴다.
        /// 판정은 잘리기 전 전체 단계로 한다(잘린 단계에 확인 단계가 숨지 않게).
        /// </summary>
        [Test]
        public void Build_TruncatesRoutinesAndSteps_AndLogs_VerdictSeesAllSteps()
        {
            var routines = new List<Routine>();
            for (int i = 0; i < 55; i++) routines.Add(R("r" + i, ("launch_app", A("name_or_path", "x"))));
            var longOne = R("long");
            for (int i = 0; i < 25; i++) longOne.Steps.Add(new RoutineStep { Tool = i == 24 ? "power" : "launch_app", Args = A("name_or_path", "x") });
            routines.Insert(0, longOne);
            var logs = new List<string>();
            int seenSteps = -1;
            var defs = JarvisRoutineDefs.Build(routines, r => { if (r.Name == "long") seenSteps = r.Steps.Count; return r.Steps.Any(s => s.Tool == "power"); }, logs.Add);
            Assert.AreEqual(JarvisRoutineDefs.MaxRoutines, defs.Length);
            Assert.AreEqual(50, JarvisRoutineDefs.MaxRoutines);
            Assert.AreEqual(20, JarvisRoutineDefs.MaxSteps);
            Assert.AreEqual(20, defs[0].steps.Length, "단계는 20개까지만 싣는다");
            Assert.AreEqual(25, seenSteps, "판정은 전체 단계로");
            Assert.IsTrue(defs[0].needs_confirm, "잘린 뒤쪽 단계(power)의 확인 필요가 사라지지 않는다");
            Assert.IsTrue(logs.Any(l => l.Contains("56") && l.Contains("50")), "루틴 수 자름 로그: " + string.Join(" | ", logs));
            Assert.IsTrue(logs.Any(l => l.Contains("long") && l.Contains("25")), "단계 자름 로그: " + string.Join(" | ", logs));
        }
    }
}
