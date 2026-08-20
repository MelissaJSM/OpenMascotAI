namespace ProjectLucia.Notifications
{
    /// <summary>
    /// 알림 설정 드롭다운 값(0=끄기, 1=윈도우만, 2=윈도우+카톡)을 워처별 활성화 여부로 변환한다.
    /// (값 계약: AppSettings.misc.alertNotification = 알림 드롭다운 인덱스 — 0 없음 / 1 윈도우 / 2 전부)
    /// </summary>
    public static class NotificationMode
    {
        public static bool ToastEnabled(int mode)
        {
            return mode >= 1;
        }

        public static bool KakaoEnabled(int mode)
        {
            return mode >= 2;
        }
    }
}
