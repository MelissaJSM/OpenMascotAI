using NUnit.Framework;
using OpenMascotAI.Capture.Sampling;

namespace OpenMascotAI.Capture.Sampling.Tests
{
    /// <summary>
    /// 캡처 이미지 종횡비 — AspectRatioFitter.aspectRatio에 넣을 값.
    /// 0이나 음수를 넣으면 Fitter가 NaN/Infinity로 레이아웃을 망가뜨리므로
    /// 비정상 크기는 정사각(1)으로 떨어뜨린다.
    /// </summary>
    public class ImageAspectTests
    {
        [Test]
        public void WidescreenCaptureKeepsItsRatio()
        {
            Assert.AreEqual(1920f / 1080f, ImageAspect.Of(1920, 1080), 1e-5f);
        }

        [Test]
        public void PortraitCaptureIsLessThanOne()
        {
            Assert.AreEqual(1080f / 1920f, ImageAspect.Of(1080, 1920), 1e-5f);
            Assert.Less(ImageAspect.Of(1080, 1920), 1f);
        }

        [Test]
        public void SquareCaptureIsOne()
        {
            Assert.AreEqual(1f, ImageAspect.Of(512, 512), 1e-5f);
        }

        [Test]
        public void ThinStripKeepsItsRatio()
        {
            // 스니핑으로 가늘고 긴 영역을 잡는 경우 — 눌리지 않고 그대로 유지돼야 한다.
            Assert.AreEqual(20f, ImageAspect.Of(1000, 50), 1e-5f);
        }

        [Test]
        public void ZeroOrNegativeFallsBackToSquare()
        {
            Assert.AreEqual(1f, ImageAspect.Of(100, 0), 1e-5f);
            Assert.AreEqual(1f, ImageAspect.Of(0, 100), 1e-5f);
            Assert.AreEqual(1f, ImageAspect.Of(0, 0), 1e-5f);
            Assert.AreEqual(1f, ImageAspect.Of(-10, 100), 1e-5f);
            Assert.AreEqual(1f, ImageAspect.Of(100, -10), 1e-5f);
        }

        [Test]
        public void ResultIsAlwaysFiniteAndPositive()
        {
            foreach (var (w, h) in new[] { (1, 1), (1, 10000), (10000, 1), (0, 0), (-1, -1) })
            {
                var a = ImageAspect.Of(w, h);
                Assert.IsFalse(float.IsNaN(a), $"{w}x{h} → NaN");
                Assert.IsFalse(float.IsInfinity(a), $"{w}x{h} → Infinity");
                Assert.Greater(a, 0f, $"{w}x{h} → 0 이하");
            }
        }
    }
}
