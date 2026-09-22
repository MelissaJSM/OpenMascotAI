// ──────────────────────────────────────────────────────────────────────────────
// Settings/AppInfo.cs
// 사용자에게 보이는 앱 표시 이름 상수. UiRuntimeBootstrap.Tray(툴팁)·Jarvis/Tools/TimerTools(풍선 알림)가 읽는다.
// EN: The user-facing app display name, shared by the tray tooltip and Jarvis balloon notifications.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>사용자에게 보이는 앱 이름 한 곳 — 트레이 툴팁과 트레이 풍선 알림(자비스 notify·타이머)이 같은 이름을 써야 한다.</summary>
    public static class AppInfo
    {
        /// <summary>트레이 툴팁·풍선 알림 제목에 쓰는 이름.</summary>
        public const string DisplayName = "OpenMascotAI";
    }
}
