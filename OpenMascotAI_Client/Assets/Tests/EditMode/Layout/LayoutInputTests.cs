using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>LayoutInput 값 동등성 — SatelliteLayoutEngine의 "입력 불변 프레임 Solve 생략" 판정 근거.</summary>
    public class LayoutInputTests
    {
        static LayoutInput Sample()
        {
            return new LayoutInput
            {
                ScreenSize = new Vector2(1920f, 1080f),
                CharacterRect = new Rect(860f, 300f, 200f, 480f),
                EmotionVisible = true, EmotionSize = new Vector2(64f, 64f),
                BubbleVisible = true, BubbleSize = new Vector2(400f, 220f),
                InputVisible = true, InputSize = new Vector2(400f, 60f),
                IconCount = 5, IconCellSize = new Vector2(50f, 50f),
                StatusSize = new Vector2(121f, 30f),
                HasPreviousSide = true, PreviousSpeechSide = HorizontalSide.Left,
                HasPreviousIconsHorizontal = true, PreviousIconsHorizontal = false,
                Spacing = 8f, EdgeMargin = 8f,
            };
        }

        [Test]
        public void Equals_SameValues_True()
        {
            Assert.That(Sample().Equals(Sample()), Is.True);
            Assert.That(Sample().GetHashCode(), Is.EqualTo(Sample().GetHashCode()));
        }

        [Test]
        public void Equals_OneFieldChanged_False()
        {
            var a = Sample();

            var b = Sample(); b.CharacterRect = new Rect(861f, 300f, 200f, 480f);
            Assert.That(a.Equals(b), Is.False, "CharacterRect");

            b = Sample(); b.ScreenSize = new Vector2(1921f, 1080f);
            Assert.That(a.Equals(b), Is.False, "ScreenSize");

            b = Sample(); b.InputVisible = false;
            Assert.That(a.Equals(b), Is.False, "InputVisible");

            b = Sample(); b.BubbleSize = new Vector2(400f, 221f);
            Assert.That(a.Equals(b), Is.False, "BubbleSize");

            b = Sample(); b.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(a.Equals(b), Is.False, "PreviousSpeechSide");

            b = Sample(); b.Spacing = 9f;
            Assert.That(a.Equals(b), Is.False, "Spacing");
        }
    }
}
