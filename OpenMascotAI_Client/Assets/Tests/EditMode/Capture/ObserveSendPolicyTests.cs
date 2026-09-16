using System;
using NUnit.Framework;
using OpenMascotAI.Capture.Sampling;

namespace OpenMascotAI.Capture.Sampling.Tests
{
    /// <summary>
    /// 리얼톡 캡처 여부 판정(스펙 2026-09-02 §5-2). 싼 조건이 먼저 걸리면 유휴 초 조회(P/Invoke)를
    /// 부르지 않아야 한다 — Update마다 호출되므로.
    /// </summary>
    public class ObserveSendPolicyTests
    {
        // policy를 안 넘기면 호출마다 새 인스턴스라 스로틀 상태가 안 남는다(기존 무상태 테스트와 동일하게 동작).
        static bool Call(bool realTalk = true, bool chatting = false, bool uiBusy = false, bool answering = false,
                         bool processing = false, float since = 10f, float min = 5f, double idle = 0, float idleStop = 300f,
                         float now = 0f, ObserveSendPolicy policy = null, int[] idleCalls = null)
        {
            var p = policy ?? new ObserveSendPolicy();
            return p.ShouldCapture(realTalk, chatting, uiBusy, answering, processing, since, min,
                () => { if (idleCalls != null) idleCalls[0]++; return idle; }, idleStop, now);
        }

        [Test] public void AllClearCaptures() => Assert.IsTrue(Call());
        [Test] public void RealTalkOffBlocks() => Assert.IsFalse(Call(realTalk: false));
        [Test] public void ChattingBlocks() => Assert.IsFalse(Call(chatting: true));
        [Test] public void UiBusyBlocks() => Assert.IsFalse(Call(uiBusy: true));
        [Test] public void AnsweringBlocks() => Assert.IsFalse(Call(answering: true));
        [Test] public void ProcessingBlocks() => Assert.IsFalse(Call(processing: true));
        [Test] public void IntervalNotElapsedBlocks() => Assert.IsFalse(Call(since: 4.9f, min: 5f));
        [Test] public void IntervalExactlyElapsedCaptures() => Assert.IsTrue(Call(since: 5f, min: 5f));

        [Test]
        public void IdleAtOrBeyondStopBlocks()
        {
            Assert.IsFalse(Call(idle: 300, idleStop: 300f));
            Assert.IsFalse(Call(idle: 1800, idleStop: 300f));
        }

        [Test] public void IdleBelowStopCaptures() => Assert.IsTrue(Call(idle: 299.9, idleStop: 300f));

        [Test]
        public void IdleStopZeroDisablesIdleCheck()
        {
            Assert.IsTrue(Call(idle: 99999, idleStop: 0f));
        }

        [Test]
        public void IdleProviderNotCalledWhenCheapConditionsBlock()
        {
            var calls = new[] { 0 };
            Call(realTalk: false, idleCalls: calls);
            Call(since: 1f, idleCalls: calls);
            Call(processing: true, idleCalls: calls);
            Assert.AreEqual(0, calls[0]);
        }

        [Test]
        public void IdleProviderCalledOnceWhenCheapConditionsPass()
        {
            var calls = new[] { 0 };
            Call(idleCalls: calls);
            Assert.AreEqual(1, calls[0]);
        }

        [Test]
        public void IdleProviderNotCalledWhenIdleStopDisabled()
        {
            var calls = new[] { 0 };
            Call(idleStop: 0f, idleCalls: calls);
            Assert.AreEqual(0, calls[0]);
        }

        [Test]
        public void NullIdleProviderIsTreatedAsNotIdle()
        {
            Assert.IsTrue(new ObserveSendPolicy().ShouldCapture(true, false, false, false, false, 10f, 5f, null, 300f, 0f));
        }

        // ── 유휴 재확인 스로틀(A3) — 유휴 거절 뒤 1초 안에는 idleSeconds를 다시 부르지 않는다 ──────────

        [Test]
        public void IdleRejection_ThrottlesProbeFor1Second_ThenCallsAgain()
        {
            var policy = new ObserveSendPolicy();
            var calls = new[] { 0 };

            // t=0: 유휴 300초 이상 → 거절, 프로브 1회 호출
            Assert.IsFalse(Call(idle: 500, idleStop: 300f, now: 0f, policy: policy, idleCalls: calls));
            Assert.AreEqual(1, calls[0]);

            // t=0.5: 스로틀 창 안 — 프로브 재호출 없이 그대로 거절
            Assert.IsFalse(Call(idle: 500, idleStop: 300f, now: 0.5f, policy: policy, idleCalls: calls));
            Assert.AreEqual(1, calls[0]);

            // t=1.0: 스로틀 창 종료 — 프로브 재호출
            Assert.IsFalse(Call(idle: 500, idleStop: 300f, now: 1.0f, policy: policy, idleCalls: calls));
            Assert.AreEqual(2, calls[0]);
        }

        [Test]
        public void ActiveNotIdle_ProbeCalledOnEveryEligibleCall_NoThrottle()
        {
            // idle=0(계속 활동 중)이면 거절 스로틀이 걸릴 일이 없다 — 자격 있는 호출마다 프로브가 매번 불린다(리뷰 M2).
            var policy = new ObserveSendPolicy();
            var calls = new[] { 0 };
            Func<double> probe = () => { calls[0]++; return 0; };

            Assert.IsTrue(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 0f));
            Assert.AreEqual(1, calls[0]);
            Assert.IsTrue(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 0.1f));
            Assert.AreEqual(2, calls[0]);
            Assert.IsTrue(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 0.2f));
            Assert.AreEqual(3, calls[0]);
        }

        [Test]
        public void NonIdleResultResumesCaptureAfterThrottleWindow()
        {
            var policy = new ObserveSendPolicy();
            double idle = 500;
            var calls = new[] { 0 };
            Func<double> probe = () => { calls[0]++; return idle; };

            Assert.IsFalse(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 0f));
            Assert.AreEqual(1, calls[0]);

            idle = 0; // 사용자가 다시 움직임
            // 스로틀 창 안에서는 아직 재조회하지 않아 계속 거절
            Assert.IsFalse(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 0.9f));
            Assert.AreEqual(1, calls[0]);

            // 스로틀 창을 넘기면 재조회하고, 더는 유휴가 아니므로 정상 캡처로 복귀
            Assert.IsTrue(policy.ShouldCapture(true, false, false, false, false, 10f, 5f, probe, 300f, 1.0f));
            Assert.AreEqual(2, calls[0]);
        }
    }
}
