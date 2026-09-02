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
        static bool Call(bool realTalk = true, bool chatting = false, bool uiBusy = false, bool answering = false,
                         bool processing = false, float since = 10f, float min = 5f, double idle = 0, float idleStop = 300f,
                         int[] idleCalls = null)
        {
            return ObserveSendPolicy.ShouldCapture(realTalk, chatting, uiBusy, answering, processing, since, min,
                () => { if (idleCalls != null) idleCalls[0]++; return idle; }, idleStop);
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
            Assert.IsTrue(ObserveSendPolicy.ShouldCapture(true, false, false, false, false, 10f, 5f, null, 300f));
        }
    }
}
