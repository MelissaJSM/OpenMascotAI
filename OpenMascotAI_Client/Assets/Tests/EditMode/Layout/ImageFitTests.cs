using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>표시 상한 안으로 줄일 크기 계산(가이드 이미지 높이 260·핫키 캡처 긴 변 1920 — P29·P31).</summary>
    public class ImageFitTests
    {
        [Test]
        public void Within_ShrinksByTheTighterAxis_KeepingAspect()
        {
            Assert.IsTrue(ImageFit.Within(2000, 1000, 0, 260, out int w, out int h));
            Assert.AreEqual(520, w); Assert.AreEqual(260, h);
            Assert.IsTrue(ImageFit.Within(3840, 2160, 1920, 1920, out w, out h));
            Assert.AreEqual(1920, w); Assert.AreEqual(1080, h);
            Assert.IsTrue(ImageFit.Within(1000, 4000, 800, 1000, out w, out h), "세로가 더 빡빡하면 세로 기준");
            Assert.AreEqual(250, w); Assert.AreEqual(1000, h);
        }

        [Test]
        public void Within_NeverUpscales_AndReturnsFalseWhenAlreadyInside()
        {
            Assert.IsFalse(ImageFit.Within(300, 200, 0, 260, out int w, out int h));
            Assert.AreEqual(300, w); Assert.AreEqual(200, h);
            Assert.IsFalse(ImageFit.Within(1920, 1080, 1920, 1920, out w, out h), "경계값은 그대로");
        }

        [Test]
        public void Within_NonPositiveLimit_MeansUnbounded()
        {
            Assert.IsFalse(ImageFit.Within(5000, 5000, 0, 0, out int w, out int h));
            Assert.AreEqual(5000, w); Assert.AreEqual(5000, h);
            Assert.IsFalse(ImageFit.Within(5000, 100, -1, 260, out w, out h));
        }

        [Test]
        public void Within_ExtremeAspect_KeepsAtLeastOnePixel()
        {
            Assert.IsTrue(ImageFit.Within(10000, 2, 100, 0, out int w, out int h));
            Assert.AreEqual(100, w); Assert.AreEqual(1, h);
        }

        [Test]
        public void Within_InvalidSource_ReturnsFalseUnchanged()
        {
            Assert.IsFalse(ImageFit.Within(0, 100, 50, 50, out int w, out int h));
            Assert.AreEqual(0, w); Assert.AreEqual(100, h);
        }

        [Test]
        public void LongSide_CapsTheLongerEdge()
        {
            Assert.IsTrue(ImageFit.LongSide(2160, 3840, 1920, out int w, out int h));
            Assert.AreEqual(1080, w); Assert.AreEqual(1920, h);
            Assert.IsFalse(ImageFit.LongSide(1280, 720, 1920, out _, out _));
        }

        [Test]
        public void DisplayPixels_ScalesCanvasUnitsUp_AndTreatsBadScaleAsOne()
        {
            Assert.AreEqual(260, ImageFit.DisplayPixels(260f, 1f));
            Assert.AreEqual(347, ImageFit.DisplayPixels(260f, 1.3333f), "올림");
            Assert.AreEqual(520, ImageFit.DisplayPixels(260f, 2f));
            Assert.AreEqual(260, ImageFit.DisplayPixels(260f, 0f));
            Assert.AreEqual(260, ImageFit.DisplayPixels(260f, float.NaN));
        }
    }
}
