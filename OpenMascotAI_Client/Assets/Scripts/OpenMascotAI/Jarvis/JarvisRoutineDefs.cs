// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisRoutineDefs.cs
// 예약 루틴 정의(보고서 F20 클라 몫) — 저장된 루틴 전부를 chat 페이로드 jarvis.routine_defs 모양([{name, steps:[{tool, args_json}], needs_confirm}])으로
// 만든다. 서버 Core/jarvis/routine_schedule이 알람·리마인더의 routine 인자를 이 정의로 판정한다(서버 risk_for OR 클라 needs_confirm — 하나라도 확인이면
// 예약 거부). needs_confirm은 루틴마다 호출자가 넘긴 판정(JarvisHost: RoutineTools.NeedsConfirm — 실행 경로와 같은 사전 판정)이고, 판정이 던지면 확인이
// 필요한 것으로 본다. 손으로 고친 routines.json이 커도 페이로드가 끝없이 자라지 않게 루틴 MaxRoutines개·단계 MaxSteps개까지만 싣고 로그를 남긴다
// (판정은 자르기 전 전체 단계로 — 잘린 단계에 확인 단계가 숨지 않게). ServerClient.SendChatPacket이 JarvisHost.RoutineDefs로 부른다. 순수·EditMode 테스트 대상.
// EN: Builds the chat payload's jarvis.routine_defs from the saved routines: name, steps (tool + args JSON) and the client's per-routine
//     needs_confirm verdict (a throwing verdict counts as "needs confirm"). Caps routines/steps for the wire and logs when it cuts.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis
{
    /// <summary>저장 루틴 → routine_defs(와이어) 변환.</summary>
    public static class JarvisRoutineDefs
    {
        /// <summary>싣는 루틴 수 상한(저장소 상한 RoutineStore.MaxRoutines 30보다 넉넉하다 — 손으로 고친 파일 대비).</summary>
        public const int MaxRoutines = 50;
        /// <summary>루틴 하나에 싣는 단계 수 상한(서버 ROUTINE_MAX_STEPS 10보다 넉넉하다 — 넘는 루틴은 서버가 판정 불가로 예약을 거부한다).</summary>
        public const int MaxSteps = 20;

        /// <summary>
        /// 루틴 목록 → 정의 배열(저장 순서). needsConfirm은 루틴마다 한 번 부른다(전체 단계를 본다). routines가 null·빈 목록이면 빈 배열.
        /// log는 자를 때 남길 한 줄(선택 — 화면에 보이지 않는 진단 로그).
        /// </summary>
        public static RoutineDefWire[] Build(IReadOnlyList<Routine> routines, Func<Routine, bool> needsConfirm, Action<string> log = null)
        {
            if (routines == null || routines.Count == 0) return new RoutineDefWire[0];
            var list = new List<RoutineDefWire>(Math.Min(routines.Count, MaxRoutines));
            int valid = 0;
            foreach (var r in routines)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.Name)) continue;
                valid++;
                if (list.Count >= MaxRoutines) continue;   // 셈만 하고 싣지 않는다(로그용)
                var steps = r.Steps ?? new List<RoutineStep>();
                if (steps.Count > MaxSteps)
                    Log(log, $"[JARVIS] 루틴 정의 상한 — '{r.Name}' 단계 {steps.Count}개 중 {MaxSteps}개만 보냄(판정은 전체 단계로)");   // loc-ignore 진단 로그
                var wire = new RoutineStepWire[Math.Min(steps.Count, MaxSteps)];
                for (int i = 0; i < wire.Length; i++)
                    wire[i] = new RoutineStepWire { tool = steps[i]?.Tool ?? "", args_json = ArgsJson(steps[i]?.Args) };
                list.Add(new RoutineDefWire { name = r.Name, steps = wire, needs_confirm = Verdict(needsConfirm, r) });
            }
            if (valid > MaxRoutines)
                Log(log, $"[JARVIS] 루틴 정의 상한 — 루틴 {valid}개 중 {MaxRoutines}개만 보냄");   // loc-ignore 진단 로그
            return list.ToArray();
        }

        /// <summary>판정 호출 — 판정이 없거나 던지면 확인이 필요한 것으로(서버가 예약을 거부한다 — 묻는 쪽으로 기운다).</summary>
        static bool Verdict(Func<Routine, bool> needsConfirm, Routine r)
        {
            if (needsConfirm == null) return true;
            try { return needsConfirm(r); }
            catch (Exception) { return true; }
        }

        /// <summary>
        /// 단계 인자 → JSON 객체 문자열. 비었으면 "{}". 직렬화 실패(깊이 초과 등)는 일부러 JSON이 아닌 글("?")을 보낸다 — 서버가 인자를 읽지 못해
        /// 그 루틴을 판정 불가(routine_unverifiable)로 예약 거부한다("{}"로 보내면 빈 인자로 판정돼 통과할 수 있다).
        /// </summary>
        static string ArgsJson(Dictionary<string, object> args)
        {
            if (args == null || args.Count == 0) return "{}";
            try { return JarvisJson.Write(args); }
            catch (Exception) { return UnreadableArgs; }
        }

        /// <summary>서버 json.loads가 읽지 못하는 인자 표식(판정 불가 → 예약 거부).</summary>
        const string UnreadableArgs = "?";

        /// <summary>로그 콜백 호출(던져도 무시).</summary>
        static void Log(Action<string> log, string line)
        {
            if (log == null) return;
            try { log(line); } catch (Exception) { }
        }
    }
}
