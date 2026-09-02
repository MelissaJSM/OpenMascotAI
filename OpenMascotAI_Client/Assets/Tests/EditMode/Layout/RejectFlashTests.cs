using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>타인 음성 거부 표시 — 트리거 시각부터 1.5초만 켜진다.</summary>
    public class RejectFlashTests
    {
        [Test]
        public void ActiveOnlyWithinDuration()
        {
            float until = RejectFlash.UntilFrom(now: 10f);
            Assert.That(until, Is.EqualTo(10f + RejectFlash.DurationSeconds));
            Assert.That(RejectFlash.IsActive(until, now: 10f), Is.True);
            Assert.That(RejectFlash.IsActive(until, now: 11.4f), Is.True);
            Assert.That(RejectFlash.IsActive(until, now: 11.5f), Is.False);
        }

        [Test]
        public void NeverTriggeredIsInactive()
        {
            Assert.That(RejectFlash.IsActive(0f, now: 0f), Is.False);
            Assert.That(RejectFlash.IsActive(0f, now: 100f), Is.False);
        }

        [Test]
        public void RetriggerExtends()
        {
            float first = RejectFlash.UntilFrom(10f);
            float second = RejectFlash.UntilFrom(11f);
            Assert.That(second, Is.GreaterThan(first));
            Assert.That(RejectFlash.IsActive(second, 12.4f), Is.True);
        }
    }
}
