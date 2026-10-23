// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisConfirmPreview.cs
// 자비스 확인 창 미리보기의 요청(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 실제 디스패처가 전원 동작 sleep을
// 물을 때와 같은 제목·문장·위험 그룹·[네, 다시 묻지 않기] 여부(JarvisDispatcher.BuildConfirmMessage·JarvisConfirmAllow.CanRememberGroup)로 만든다.
// 도구를 부르지 않는다 — 띄우고 닫는 것은 JarvisHost.ShowConfirmPreview·HideConfirmPreview(부르는 곳: GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs).
// EN: Builds the confirm request shown by the -jarvisconfirmpreview screenshot flag — the same request the dispatcher builds for power "sleep".
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>자비스 확인 창 미리보기의 요청 — 전원 동작 sleep(실제 확인과 같은 글).</summary>
    public static class JarvisConfirmPreview
    {
        /// <summary>미리보기가 묻는 도구와 동작 — 전원 동작 '절전'(미리보기는 실행하지 않는다).</summary>
        public const string PowerTool = "power", SleepAction = "sleep";

        /// <summary>
        /// 실제 디스패처와 같은 꼴의 확인 요청 — 제목 '정말 할까요?', 문장 BuildConfirmMessage("power", action=sleep), 위험 그룹 Power, 대기 시간은 받은 값(설정값),
        /// [네, 다시 묻지 않기]는 설정이 켜져 있고 그 그룹을 기억할 수 있을 때만(전원 동작은 기억하지 않는다 — 늘 두 버튼).
        /// </summary>
        public static ConfirmRequest PowerSleep(int waitSec, bool confirmRemember)
        {
            var args = new ToolArgs(new Dictionary<string, object> { ["action"] = SleepAction });
            string group = JarvisRiskGroups.Power;
            return new ConfirmRequest
            {
                ToolName = PowerTool,
                Title = Loc.T("정말 할까요?"),
                Message = JarvisDispatcher.BuildConfirmMessage(PowerTool, args, group),
                Group = group,
                WaitSec = waitSec,
                CanRemember = confirmRemember && JarvisConfirmAllow.CanRememberGroup(group),
            };
        }
    }
}
