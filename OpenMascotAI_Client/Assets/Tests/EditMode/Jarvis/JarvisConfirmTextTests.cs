using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisConfirmTextTests
    {
        [Test]
        public void ClampDetail_KeepsEverythingBelowCap()
        {
            // 확인 패널이 스크롤 박스라 전문을 보여준다 — 예전 1200자 절단은 없어야 한다.
            var script = new string('x', 5000);
            Assert.AreEqual(script, JarvisConfirmText.ClampDetail(script));
        }

        [Test]
        public void ClampDetail_CutsOnlyBeyondHardCap()
        {
            var huge = new string('y', JarvisConfirmText.MaxDetailChars + 50);
            var clamped = JarvisConfirmText.ClampDetail(huge);
            Assert.AreEqual(JarvisConfirmText.MaxDetailChars + JarvisConfirmText.EllipsisMark.Length, clamped.Length);
            StringAssert.EndsWith(JarvisConfirmText.EllipsisMark, clamped);
        }

        [Test]
        public void ClampDetail_NullOrEmpty_PassesThrough()
        {
            Assert.IsNull(JarvisConfirmText.ClampDetail(null));
            Assert.AreEqual("", JarvisConfirmText.ClampDetail(""));
        }
    }
}
