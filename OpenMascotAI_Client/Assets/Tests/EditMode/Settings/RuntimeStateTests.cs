using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>세션 상태 — 화자 검증 캐시의 재시작 리셋.</summary>
    public class RuntimeStateTests
    {
        [Test]
        public void ResetSpeakerSession_ClearsCacheAndBumpsVersion()
        {
            RuntimeState.SpeakerEnrolled = true;
            RuntimeState.SpeakerStale = true;
            RuntimeState.SpeakerReady = true;
            RuntimeState.SpeakerError = true;
            RuntimeState.SpeakerRejectUntil = 123f;
            RuntimeState.LastSpeakerSimilarity = 0.9f;
            RuntimeState.LastSpeakerAccepted = true;
            int before = RuntimeState.SpeakerVerdictVersion;

            RuntimeState.ResetSpeakerSession();

            Assert.IsFalse(RuntimeState.SpeakerEnrolled);
            Assert.IsFalse(RuntimeState.SpeakerStale);
            Assert.IsFalse(RuntimeState.SpeakerReady);
            Assert.IsFalse(RuntimeState.SpeakerError);
            Assert.AreEqual(0f, RuntimeState.SpeakerRejectUntil);
            Assert.AreEqual(-2f, RuntimeState.LastSpeakerSimilarity);   // 판정 없음 센티널(SpeakerVerdict.NotJudged)
            Assert.IsFalse(RuntimeState.LastSpeakerAccepted);
            Assert.AreEqual(before + 1, RuntimeState.SpeakerVerdictVersion,
                "판정 버전이 올라가야 카드가 지워진 값을 다시 그린다");
        }
    }
}
