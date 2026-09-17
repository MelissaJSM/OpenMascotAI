// ──────────────────────────────────────────────────────────────────────────────
// Server/SpeakerStatusCache.cs
// GET /asr/status 응답(AsrStatusResponse)의 화자 등록 상태를 RuntimeState에 캐시하는 정적 헬퍼.
// StreamingSampleMic(마이크 시작 게이트)과 VoiceTabController(음성 탭 카드)가 RequestAsrStatus 콜백에서 부른다. 메인 스레드.
// EN: Copies the speaker fields of an /asr/status reply into RuntimeState; called from the mic start gate and the
//     voice tab after RequestAsrStatus. Main thread.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Settings;

namespace OpenMascotAI.Server
{
    /// <summary>/asr/status 응답의 화자 필드를 RuntimeState에 옮긴다 — 마이크 시작 게이트와 음성 탭 카드가 같이 쓴다.</summary>
    public static class SpeakerStatusCache
    {
        /// <summary>등록·stale·ready 세 플래그를 RuntimeState에 쓰고, 응답을 받았으니 SpeakerError를 푼다. null이면 아무것도 안 한다.</summary>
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
