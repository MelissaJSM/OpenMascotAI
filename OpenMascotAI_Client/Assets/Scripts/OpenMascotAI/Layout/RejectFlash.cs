namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 타인 음성 거부 표시 타이머(순수). 상태 소유자는 RuntimeState.SpeakerRejectUntil(초, realtimeSinceStartup 기준)이고
    /// 여기는 "언제까지 켜둘지"와 "지금 켜져 있는지"만 계산한다 — StatusLights가 매 프레임 묻는다.
    /// </summary>
    public static class RejectFlash
    {
        public const float DurationSeconds = 1.5f;

        public static float UntilFrom(float now, float duration = DurationSeconds) => now + duration;

        public static bool IsActive(float until, float now) => until > 0f && now < until;
    }
}
