// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/TimedLeaseTests.cs
// 시한부 잠금(Intro/Model/TimedLease — 캐릭터 앱 C3 검토 후속 I1) — 처음엔 풀려 있고, 잡으면 정한 때까지 잡혀 있다가 저절로 풀리며(버려진 잠금),
// 놓으면 바로 풀리고, 다시 잡으면 끝이 늘어난다.
// EN: Time-boxed lock — free by default, held until its deadline, released at once, extended by holding again.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class TimedLeaseTests
    {
        [Test]
        public void NewLease_IsFree()
        {
            var lease = new TimedLease();
            Assert.That(lease.IsHeld(0), Is.False);
            Assert.That(lease.IsHeld(1000), Is.False);
        }

        [Test]
        public void Hold_LastsUntilTheDeadline_ThenFreesItself()
        {
            var lease = new TimedLease();
            lease.Hold(10, 7);
            Assert.That(lease.IsHeld(10), Is.True);
            Assert.That(lease.IsHeld(16.9), Is.True);
            Assert.That(lease.IsHeld(17), Is.False, "놓지 못하고 버려진 잠금도 때가 지나면 풀린다");
        }

        [Test]
        public void Release_FreesAtOnce_AndHoldingAgainExtends()
        {
            var lease = new TimedLease();
            lease.Hold(10, 7);
            lease.Release();
            Assert.That(lease.IsHeld(10), Is.False);
            lease.Hold(20, 7);
            lease.Hold(25, 7);
            Assert.That(lease.IsHeld(31), Is.True, "다시 잡으면 끝이 늘어난다");
            Assert.That(lease.IsHeld(32), Is.False);
        }
    }
}
