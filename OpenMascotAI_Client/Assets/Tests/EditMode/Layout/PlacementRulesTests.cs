using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class PlacementRulesTests
    {
        [Test]
        public void IsOffScreen_InsideLandscape_False()
            => Assert.That(PlacementRules.IsOffScreen(960f, 540f, 1920, 1080), Is.False);

        [Test]
        public void IsOffScreen_PortraitScreen_XBeyondWidth_True()
            // 가로 모니터에서 오른쪽에 두었던 캐릭터가 세로 모니터(1080×1920)로 옮겨진 상황
            => Assert.That(PlacementRules.IsOffScreen(1500f, 960f, 1080, 1920), Is.True);

        [TestCase(-0.5f, 100f)]
        [TestCase(100f, -0.5f)]
        [TestCase(1920.5f, 100f)]
        [TestCase(100f, 1080.5f)]
        public void IsOffScreen_EachEdgeExceeded_True(float x, float y)
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.True);

        [TestCase(0f, 0f)]
        [TestCase(1920f, 1080f)]
        public void IsOffScreen_ExactlyOnEdge_False(float x, float y)
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.False);

        [TestCase(float.NaN, 100f)]
        [TestCase(100f, float.NaN)]
        public void IsOffScreen_NaN_True(float x, float y)
            // NaN은 비교가 전부 false라 그대로 두면 "화면 안"으로 통과한다
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.True);

        [Test]
        public void ResolutionApplied_Match_True()
            => Assert.That(PlacementRules.ResolutionApplied(1080, 1920, 1080, 1920), Is.True);

        [TestCase(1920, 1080)]
        [TestCase(1080, 1080)]
        [TestCase(1920, 1920)]
        public void ResolutionApplied_Mismatch_False(int w, int h)
            => Assert.That(PlacementRules.ResolutionApplied(w, h, 1080, 1920), Is.False);
    }
}
