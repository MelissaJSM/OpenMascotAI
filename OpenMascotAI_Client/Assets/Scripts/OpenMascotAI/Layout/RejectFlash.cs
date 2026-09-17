// ──────────────────────────────────────────────────────────────────────────────
// Layout/RejectFlash.cs
// 타인 음성 거부 표시등의 점등 시각 계산(순수). AudioBridge/StreamingSampleMic.Pipeline이 거부 시 UntilFrom으로 종료 시각을 적고,
// VadLightRule/StatusLights가 IsActive로 지금 켜져 있는지 묻는다.
// EN: Pure timer math for the "rejected speaker" flash — the mic pipeline stamps an end time with UntilFrom,
//     VadLightRule/StatusLights ask IsActive each frame.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 타인 음성 거부 표시 타이머(순수). 상태 소유자는 RuntimeState.SpeakerRejectUntil(초, realtimeSinceStartup 기준)이고
    /// 여기는 "언제까지 켜둘지"와 "지금 켜져 있는지"만 계산한다 — StatusLights가 매 프레임 묻는다.
    /// </summary>
    public static class RejectFlash
    {
        /// <summary>거부 표시가 켜져 있는 기본 시간(초).</summary>
        public const float DurationSeconds = 1.5f;

        /// <summary>지금(now)부터 duration 뒤의 종료 시각 — RuntimeState.SpeakerRejectUntil에 넣는다.</summary>
        public static float UntilFrom(float now, float duration = DurationSeconds) => now + duration;

        /// <summary>until이 설정돼 있고(0 초과) 아직 지나지 않았으면 true.</summary>
        public static bool IsActive(float until, float now) => until > 0f && now < until;
    }
}
