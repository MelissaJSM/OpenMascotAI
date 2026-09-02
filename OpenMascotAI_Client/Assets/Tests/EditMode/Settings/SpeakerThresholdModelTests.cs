using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>화자 엄격도 — 저장값(0.30~0.80) ↔ 슬라이더(0..1) 환산과 구간 라벨.</summary>
    public class SpeakerThresholdModelTests
    {
        [Test]
        public void DefaultIsInsideRange()
        {
            Assert.That(new AppSettings().voice.speakerThreshold, Is.EqualTo(SpeakerThresholdModel.Default));
            Assert.That(SpeakerThresholdModel.Default, Is.InRange(SpeakerThresholdModel.Min, SpeakerThresholdModel.Max));
        }

        [TestCase(0.30f, 0f)]
        [TestCase(0.80f, 1f)]
        [TestCase(0.55f, 0.5f)]
        public void SliderRoundTrip(float threshold, float slider)
        {
            Assert.That(SpeakerThresholdModel.ToSlider(threshold), Is.EqualTo(slider).Within(1e-4f));
            Assert.That(SpeakerThresholdModel.FromSlider(slider), Is.EqualTo(threshold).Within(1e-4f));
        }

        [Test]
        public void ClampsOutOfRange()
        {
            Assert.That(SpeakerThresholdModel.Clamp(0.1f), Is.EqualTo(0.30f));
            Assert.That(SpeakerThresholdModel.Clamp(0.95f), Is.EqualTo(0.80f));
            Assert.That(SpeakerThresholdModel.ToSlider(2f), Is.EqualTo(1f));
            Assert.That(SpeakerThresholdModel.FromSlider(-1f), Is.EqualTo(0.30f));
        }

        [Test]
        public void FromSliderRoundsToTwoDecimals()
        {
            Assert.That(SpeakerThresholdModel.FromSlider(0.333333f), Is.EqualTo(0.47f).Within(1e-6f));
        }

        [TestCase(0.30f, "낮음")]
        [TestCase(0.44f, "낮음")]
        [TestCase(0.45f, "보통")]
        [TestCase(0.64f, "보통")]
        [TestCase(0.65f, "높음")]
        [TestCase(0.80f, "높음")]
        public void LabelBands(float threshold, string label)
        {
            Assert.That(SpeakerThresholdModel.Label(threshold), Is.EqualTo(label));
            Assert.That(SpeakerThresholdModel.Display(threshold), Does.EndWith(label).And.StartWith(threshold.ToString("0.00")));
        }
    }
}
