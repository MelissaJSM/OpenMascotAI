using OpenMascotAI.Settings;

namespace OpenMascotAI.Server
{
    /// <summary>/asr/status 응답의 화자 필드를 RuntimeState에 옮긴다 — 마이크 시작 게이트와 음성 탭 카드가 같이 쓴다.</summary>
    public static class SpeakerStatusCache
    {
        public static void Apply(AsrStatusResponse s)
        {
            if (s == null) return;
            RuntimeState.SpeakerEnrolled = s.speaker_enrolled;
            RuntimeState.SpeakerStale = s.speaker_stale;
            RuntimeState.SpeakerReady = s.speaker_ready;
            // 상태를 새로 받았다는 건 서버와 다시 말이 통한다는 뜻 — 지난 세션의 닫힘 표시를 여기서 푼다(마이크 시작 경로).
            RuntimeState.SpeakerError = false;
        }
    }
}
