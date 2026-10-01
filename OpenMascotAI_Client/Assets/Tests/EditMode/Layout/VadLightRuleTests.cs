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

        // ── 마이크 장치 고장(D30) — 인자 순서: vadExists, micRunning, micFault, speakerError, rejectUntil, now ──

        [Test]
        public void MicFault_WhileStopped_IsError()
        {
            // 헤드셋을 뽑아 녹음을 멈췄거나 마이크를 열지 못했다 — 꺼짐(회색)이 아니라 고장(빨강)으로 보여야 "듣는 중"으로 오해하지 않는다.
            Assert.AreEqual(StatusLightState.Error, VadLightRule.Decide(true, false, true, false, 0f, 10f));
        }

        [Test]
        public void MicFault_Ignored_WhenRunningAgain()
        {
            // 다시 켜는 데 성공하면 호출부가 고장 표식을 지운다 — 그래도 남아 있으면 켜짐이 이긴다(실제로 듣고 있다).
            Assert.AreEqual(StatusLightState.On, VadLightRule.Decide(true, true, true, false, 0f, 10f));
        }

        [Test]
        public void NoModel_StillBeatsMicFault()
            => Assert.AreEqual(StatusLightState.Error, VadLightRule.Decide(false, false, true, false, 0f, 10f));

        // ── 사유(C6 툴팁 라벨) — Decide와 같은 우선순위, 색은 사유에서 나온다 ──

        [Test]
        public void Reason_FollowsDecidePriority()
        {
            Assert.AreEqual(VadLightReason.NoModel, VadLightRule.Reason(false, true, false, false, 0f, 10f));
            Assert.AreEqual(VadLightReason.MicFault, VadLightRule.Reason(true, false, true, false, 0f, 10f));
            Assert.AreEqual(VadLightReason.Off, VadLightRule.Reason(true, false, false, true, 0f, 10f));
            Assert.AreEqual(VadLightReason.SpeakerError, VadLightRule.Reason(true, true, false, true, 0f, 10f));
            Assert.AreEqual(VadLightReason.Rejected, VadLightRule.Reason(true, true, false, false, RejectFlash.UntilFrom(10f), 10.5f));
            Assert.AreEqual(VadLightReason.Listening, VadLightRule.Reason(true, true, false, false, 0f, 10f));
        }

        [Test]
        public void Decide_IsTheLightOfReason()
        {
            Assert.AreEqual(StatusLightState.Error, VadLightRule.Light(VadLightReason.NoModel));
            Assert.AreEqual(StatusLightState.Error, VadLightRule.Light(VadLightReason.MicFault));
            Assert.AreEqual(StatusLightState.Off, VadLightRule.Light(VadLightReason.Off));
            Assert.AreEqual(StatusLightState.Error, VadLightRule.Light(VadLightReason.SpeakerError));
            Assert.AreEqual(StatusLightState.Rejected, VadLightRule.Light(VadLightReason.Rejected));
            Assert.AreEqual(StatusLightState.On, VadLightRule.Light(VadLightReason.Listening));
        }

        [Test]
        public void NoFault_MatchesOldOverload()
        {
            Assert.AreEqual(VadLightRule.Decide(true, false, false, 0f, 10f), VadLightRule.Decide(true, false, false, false, 0f, 10f));
            Assert.AreEqual(VadLightRule.Decide(true, true, true, 0f, 10f), VadLightRule.Decide(true, true, false, true, 0f, 10f));
        }
    }
}
