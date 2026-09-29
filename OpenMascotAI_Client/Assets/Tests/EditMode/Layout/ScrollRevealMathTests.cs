using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>펼친 확인 카드가 스크롤 창 안에 다 보이게 하는 최소 스크롤 계산.</summary>
    public class ScrollRevealMathTests
    {
        const float View = 400f, Content = 1000f;   // 스크롤 범위 0~600

        [Test]
        public void AlreadyVisible_KeepsOffset()
            => Assert.That(ScrollRevealMath.RevealOffset(100f, View, Content, 150f, 300f), Is.EqualTo(100f));

        [Test]
        public void CutOffBelow_ScrollsDownUntilBottomIsVisible()
            => Assert.That(ScrollRevealMath.RevealOffset(0f, View, Content, 350f, 490f), Is.EqualTo(90f));

        [Test]
        public void CutOffAbove_ScrollsUpToTop()
            => Assert.That(ScrollRevealMath.RevealOffset(300f, View, Content, 100f, 200f), Is.EqualTo(100f));

        [Test]
        public void TallerThanView_AlignsTop()
            => Assert.That(ScrollRevealMath.RevealOffset(0f, View, Content, 200f, 800f), Is.EqualTo(200f));

        [Test]
        public void ResultIsClampedToScrollRange()
        {
            Assert.That(ScrollRevealMath.RevealOffset(0f, View, Content, 900f, 1100f), Is.EqualTo(600f));
            Assert.That(ScrollRevealMath.RevealOffset(0f, View, Content, -50f, 10f), Is.EqualTo(0f));
        }

        [Test]
        public void ContentShorterThanView_NeverScrolls()
            => Assert.That(ScrollRevealMath.RevealOffset(0f, View, 300f, 200f, 290f), Is.EqualTo(0f));

        [Test]
        public void NormalizedConversions_AreInverse_AndTopIsOne()
        {
            Assert.That(ScrollRevealMath.ToNormalized(0f, View, Content), Is.EqualTo(1f));
            Assert.That(ScrollRevealMath.ToNormalized(600f, View, Content), Is.EqualTo(0f));
            Assert.That(ScrollRevealMath.ToNormalized(150f, View, Content), Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(ScrollRevealMath.FromNormalized(1f, View, Content), Is.EqualTo(0f));
            Assert.That(ScrollRevealMath.FromNormalized(0f, View, Content), Is.EqualTo(600f));
            Assert.That(ScrollRevealMath.FromNormalized(0.75f, View, Content), Is.EqualTo(150f).Within(1e-3f));
        }

        [Test]
        public void NoScrollRange_NormalizedIsTopAndOffsetIsZero()
        {
            Assert.That(ScrollRevealMath.ToNormalized(0f, View, 300f), Is.EqualTo(1f));
            Assert.That(ScrollRevealMath.FromNormalized(0.3f, View, 300f), Is.EqualTo(0f));
        }
    }
}
