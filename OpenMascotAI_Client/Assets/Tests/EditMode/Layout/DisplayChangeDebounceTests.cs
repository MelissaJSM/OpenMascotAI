using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 디스플레이 변경(WM_DISPLAYCHANGE) 디바운스(D37) — 모니터를 꽂고 뺄 때 메시지가 몰려 와도 마지막 메시지 1초 뒤에 한 번만 다시 배치한다.
    /// </summary>
    public class DisplayChangeDebounceTests
    {
        [Test]
        public void NothingNoted_NeverFires()
        {
            var d = new DisplayChangeDebounce();
            Assert.IsFalse(d.TakeDue(0.0));
            Assert.IsFalse(d.TakeDue(100.0));
            Assert.IsFalse(d.Pending);
        }

        [Test]
        public void FiresOnce_AfterQuietPeriod()
        {
            var d = new DisplayChangeDebounce();
            d.Note(10.0);
            Assert.IsTrue(d.Pending);
            Assert.IsFalse(d.TakeDue(10.5), "1초가 안 됐다");
            Assert.IsTrue(d.TakeDue(10.0 + DisplayChangeDebounce.QuietSec));
            Assert.IsFalse(d.TakeDue(12.0), "한 번만");
            Assert.IsFalse(d.Pending);
        }

        [Test]
        public void BurstOfMessages_WaitsForTheLastOne()
        {
            // 해상도 변경 하나에도 메시지가 여러 번 온다 — 그때마다 다시 배치하면 이동 코루틴이 서로를 끊는다.
            var d = new DisplayChangeDebounce();
            d.Note(0.0);
            d.Note(0.4);
            d.Note(0.8);
            Assert.IsFalse(d.TakeDue(1.2), "마지막 메시지(0.8) 뒤 1초가 안 됐다");
            Assert.IsTrue(d.TakeDue(1.8));
        }

        [Test]
        public void NewChangeAfterFiring_FiresAgain()
        {
            var d = new DisplayChangeDebounce();
            d.Note(0.0);
            Assert.IsTrue(d.TakeDue(1.0));
            d.Note(5.0);
            Assert.IsTrue(d.TakeDue(6.0));
        }
    }
}
