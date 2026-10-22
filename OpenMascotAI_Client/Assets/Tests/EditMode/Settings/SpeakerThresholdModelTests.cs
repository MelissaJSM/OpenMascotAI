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
        public void ClampNaNFallsBackToDefault()
        {
            // 손상된 settings.json의 NaN이 그대로 서버에 실리면 /asr가 닫힘으로 판정한다 — 기본값으로 되돌린다.
            Assert.That(SpeakerThresholdModel.Clamp(float.NaN), Is.EqualTo(SpeakerThresholdModel.Default));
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

        [Test]
        public void Display_SimpleViewShowsTheWordOnly_AdvancedAddsTheNumber()
        {
            // 소리·마이크 탭 엄격도 칸(스펙 2026-10-16 character-app-ui §3-4, 캐릭터 앱 C4b) — 숫자는 고급 보기에서만
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: false), Is.EqualTo("보통"));
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: true), Is.EqualTo("0.45 · 보통"));
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: true), Is.EqualTo(SpeakerThresholdModel.Display(0.45f)));
            Assert.That(SpeakerThresholdModel.Display(float.NaN, showNumber: false), Is.EqualTo("보통"), "손상된 값은 기본값(0.45)의 낱말");
        }
    }
}
