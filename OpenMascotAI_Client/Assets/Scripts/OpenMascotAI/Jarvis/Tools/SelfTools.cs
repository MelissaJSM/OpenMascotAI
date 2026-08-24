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
            // quit/restart는 앱 자신을 끄는 동작이라 되돌릴 수 없다 — 전용 등급(app_exit)으로 항상 확인을 거친다.
            risk: a => JarvisShutdownSchedule.Parse(a.GetString("action")) != JarvisShutdownKind.None ? JarvisRiskGroups.AppExit : null);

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
