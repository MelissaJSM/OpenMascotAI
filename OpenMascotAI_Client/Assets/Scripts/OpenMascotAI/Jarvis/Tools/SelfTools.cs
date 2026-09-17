// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/SelfTools.cs
// 자비스 도구 — 마스코트 자기 제어(mascot·mascot_status). 둘 다 메인스레드 도구(Unity UI를 만진다).
// mascot은 action별로 확인 그룹이 달라진다(종료·재시작·모드 전환은 확인, 표는 JarvisMascotActions). JarvisToolSet이 Create()를 모은다.
// EN: Jarvis "self" tools — mascot (window/toggle/character actions, confirm group per action) and mascot_status.
//     Both run on the main thread; the real work is delegated to IJarvisHost.MascotCommand / MascotStatus.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 마스코트 자기 제어 도구(mascot·mascot_status).
    /// 창·토글·캐릭터 전환은 전부 Unity UI라 호스트(JarvisHost.MascotCommand)가 메인스레드에서 처리한다 —
    /// 여기서는 action을 그대로 넘기고, 호스트가 모르는 동작이면(null) NotSupported로 바꾼다.
    /// </summary>
    public static class SelfTools
    {
        /// <summary>mascot(mainThread, 위험 그룹은 action별)·mascot_status(mainThread, 확인 없음) 두 도구를 만든다.</summary>
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("mascot", JarvisCategories.Self, (a, h, ct) =>
            {
                if (h == null) return Task.FromResult(ToolOutcome.Failure("not_ready"));
                var action = (a.GetString("action") ?? "").Trim().ToLowerInvariant();
                if (action.Length == 0) return Task.FromResult(ToolOutcome.Failure("unknown_action", "action이 비어 있어요"));
                var result = h.MascotCommand(action, a.GetString("value"));
                return Task.FromResult(result == null
                    ? ToolOutcome.NotSupported($"'{action}'은(는) 제가 할 수 없는 동작이에요")
                    : ToolOutcome.Success(result));
            }, mainThread: true,
            // action별 위험 그룹(quit/restart=app_exit, 캐릭터·생각·관찰 모드=mascot_mode) — 표는 JarvisMascotActions 한 곳.
            risk: a => JarvisMascotActions.RiskGroup(a.GetString("action")));

            yield return new LambdaTool("mascot_status", JarvisCategories.Self, (a, h, ct) =>
            {
                if (h == null) return Task.FromResult(ToolOutcome.Failure("not_ready"));
                var status = h.MascotStatus();
                return Task.FromResult(string.IsNullOrEmpty(status)
                    ? ToolOutcome.Failure("not_ready", "상태를 읽지 못했어요")
                    : ToolOutcome.Success(status));
            }, mainThread: true);
        }
    }
}
