// ──────────────────────────────────────────────────────────────────────────────
// Notifications/NotificationMode.cs
// 알림 설정 드롭다운 인덱스 → 워처별 켜짐 여부(순수 로직). Windows/Watchers/NotificationManager가 설정 적용 때 부른다.
// EN: Maps the notification-mode dropdown index (0 off / 1 Windows toasts / 2 toasts + KakaoTalk) to per-watcher
//     enable flags. Pure; used by NotificationManager when applying settings.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Notifications
{
    /// <summary>
    /// 알림 설정 드롭다운 값(0=끄기, 1=윈도우만, 2=윈도우+카톡)을 워처별 활성화 여부로 변환한다.
    /// (값 계약: AppSettings.misc.alertNotification = 알림 드롭다운 인덱스 — 0 없음 / 1 윈도우 / 2 전부)
    /// </summary>
    public static class NotificationMode
    {
        /// <summary>윈도우 토스트 리스너를 켤 모드인가(1 이상).</summary>
        public static bool ToastEnabled(int mode)
        {
            return mode >= 1;
        }

        /// <summary>카카오톡 팝업 워처를 켤 모드인가(2 이상 — 토스트를 포함한다).</summary>
        public static bool KakaoEnabled(int mode)
        {
            return mode >= 2;
        }
    }
}
