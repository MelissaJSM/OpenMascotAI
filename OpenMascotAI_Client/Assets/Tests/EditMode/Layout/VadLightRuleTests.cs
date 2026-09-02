using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>음성 감지 표시등 판정 규칙 — StatusLights에서 떼어낸 순수 분기.</summary>
    public class VadLightRuleTests
    {
        // 거부 창은 now=10 기준 10~11.5초. 인자 순서: vadExists, micRunning, speakerError, rejectUntil, now
        [Test]
        public void NoModel_IsError()
            => Assert.AreEqual(StatusLightState.Error,
                VadLightRule.Decide(false, true, false, 0f, 10f));

        [Test]
        public void MicStopped_IsOff()
            => Assert.AreEqual(StatusLightState.Off,
                VadLightRule.Decide(true, false, false, 0f, 10f));

        [Test]
        public void SpeakerError_IsError()
            => Assert.AreEqual(StatusLightState.Error,
                VadLightRule.Decide(true, true, true, 0f, 10f));

        [Test]
        public void InsideRejectWindow_IsRejected()
            => Assert.AreEqual(StatusLightState.Rejected,
                VadLightRule.Decide(true, true, false, RejectFlash.UntilFrom(10f), 11.4f));

        [Test]
        public void RunningWithoutVerdict_IsOn()
        {
            Assert.AreEqual(StatusLightState.On, VadLightRule.Decide(true, true, false, 0f, 10f));
            // 거부 창이 지나면 다시 켜짐으로 돌아온다
            Assert.AreEqual(StatusLightState.On,
                VadLightRule.Decide(true, true, false, RejectFlash.UntilFrom(10f), 11.5f));
        }

        [Test]
        public void MicStopped_BeatsSpeakerError()
        {
            // 마이크가 꺼져 있으면 지난 화자 오류·거부는 표시하지 않는다 — 꺼진 기능의 오류는 읽히지 않는다.
            Assert.AreEqual(StatusLightState.Off,
                VadLightRule.Decide(true, false, true, RejectFlash.UntilFrom(10f), 10.5f));
        }
    }
}
