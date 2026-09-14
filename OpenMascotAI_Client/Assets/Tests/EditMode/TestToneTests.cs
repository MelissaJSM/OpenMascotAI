using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class TestToneTests
    {
        const int Rate = 48000;

        [Test]
        public void Generate_Length_IsSumOfBothTones()
        {
            int n1 = (int)(TestTone.FirstSec * Rate), n2 = (int)(TestTone.SecondSec * Rate);
            Assert.That(TestTone.Generate(Rate).Length, Is.EqualTo(n1 + n2));
        }

        [Test]
        public void Generate_PeakIsBounded_AndReached()
        {
            float max = 0f;
            foreach (var x in TestTone.Generate(Rate)) max = Math.Max(max, Math.Abs(x));
            Assert.That(max, Is.LessThanOrEqualTo(TestTone.Peak + 1e-6f));
            Assert.That(max, Is.GreaterThan(TestTone.Peak * 0.9f));
        }

        [Test]
        public void Generate_FadesToZeroAtEdgesAndJoin()
        {
            var data = TestTone.Generate(Rate);
            int n1 = (int)(TestTone.FirstSec * Rate);
            Assert.That(data[0], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[n1 - 1], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[n1], Is.EqualTo(0f).Within(1e-6f));
            Assert.That(data[data.Length - 1], Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void Generate_InvalidRate_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TestTone.Generate(0));
        }
    }
}
