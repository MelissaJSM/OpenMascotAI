using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class IdleRenderRulesTests
    {
        [Test] public void BaseFps_VsyncOn_UsesRefreshDividedByVsync()
        {
            Assert.AreEqual(60.0, IdleRenderRules.BaseFps(1, 60.0, 300), 1e-9);
            Assert.AreEqual(72.0, IdleRenderRules.BaseFps(2, 144.0, 300), 1e-9);
        }

        [Test] public void BaseFps_VsyncOff_UsesTargetFrameRate()
            => Assert.AreEqual(120.0, IdleRenderRules.BaseFps(0, 60.0, 120), 1e-9);

        [Test] public void BaseFps_VsyncOff_NoTarget_FallsBackToRefresh()
        {
            Assert.AreEqual(60.0, IdleRenderRules.BaseFps(0, 60.0, -1), 1e-9);
            Assert.AreEqual(60.0, IdleRenderRules.BaseFps(0, 60.0, 0), 1e-9);
        }

        [Test] public void ShouldThrottle_Busy_Never()
        {
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(true, 300.0));
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(true, 60.0));
        }

        [TestCase(300.0, true)]
        [TestCase(144.0, true)]
        [TestCase(60.0, true)]
        [TestCase(59.94, true)]
        [TestCase(31.5, true)]     // 30+1 초과
        [TestCase(30.5, false)]    // 허용오차 안 — 이미 30 근처면 손대지 않는다
        [TestCase(30.0, false)]
        [TestCase(24.0, false)]    // 이미 30 미만이면 더 줄이지 않는다
        public void ShouldThrottle_Idle_OnlyWhenClearlyAboveIdleFps(double baseFps, bool expected)
            => Assert.AreEqual(expected, IdleRenderRules.ShouldThrottle(false, baseFps));

        [Test] public void ShouldThrottle_InvalidBaseFps_False()
        {
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(false, 0.0));
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(false, -5.0));
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(false, double.NaN));
            Assert.IsFalse(IdleRenderRules.ShouldThrottle(false, double.PositiveInfinity));
        }

        [Test] public void IsBusy_AnySignal()
        {
            Assert.IsFalse(IdleRenderRules.IsBusy(programFocus: false, anyPanelOpen: false, answering: false));
            Assert.IsTrue(IdleRenderRules.IsBusy(true, false, false));
            Assert.IsTrue(IdleRenderRules.IsBusy(false, true, false));
            Assert.IsTrue(IdleRenderRules.IsBusy(false, false, true));
        }

        [Test] public void Describe_Formats()
        {
            Assert.AreEqual("렌더 매 프레임", IdleRenderRules.Describe(false));
            Assert.AreEqual("렌더 30fps(유휴)", IdleRenderRules.Describe(true));
        }
    }
}
