using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 채팅 첨부 업로드 상한(K2 검토 후속) — 30초 고정은 원격 서버·느린 회선에서 큰 캡처가 잘렸다. 기본 30초 + MB당 10초, 최대 120초.
    /// </summary>
    public class UploadTimeoutsTests
    {
        const long Mb = 1024 * 1024;

        [TestCase(0L, 30)]
        [TestCase(1L, 31)]              // 1바이트라도 비례분을 올림 — 0초를 더하지 않는다
        [TestCase(Mb / 2, 35)]
        [TestCase(Mb, 40)]
        [TestCase(Mb * 5 / 2, 55)]
        [TestCase(Mb * 9, 120)]
        [TestCase(Mb * 50, 120)]
        public void ForAttachment(long bytes, int expectedSec) => Assert.AreEqual(expectedSec, UploadTimeouts.ForAttachment(bytes));

        [Test] public void NegativeSize_IsBase() => Assert.AreEqual(UploadTimeouts.BaseSec, UploadTimeouts.ForAttachment(-5));

        [Test] public void Constants()
        {
            Assert.AreEqual(30, UploadTimeouts.BaseSec);
            Assert.AreEqual(10, UploadTimeouts.PerMbSec);
            Assert.AreEqual(120, UploadTimeouts.MaxSec);
        }
    }
}
