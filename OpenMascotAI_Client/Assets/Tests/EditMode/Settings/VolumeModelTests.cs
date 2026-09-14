using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>사운드 탭 볼륨 — 저장값(슬라이더 0..1) 정화, AudioListener 곡선(v²), % 표시.</summary>
    public class VolumeModelTests
    {
        [Test]
        public void Clamp_NaN_Default_AndRange()
        {
            Assert.That(VolumeModel.Clamp(float.NaN), Is.EqualTo(VolumeModel.Default));
            Assert.That(VolumeModel.Clamp(-0.2f), Is.EqualTo(0f));
            Assert.That(VolumeModel.Clamp(1.7f), Is.EqualTo(1f));
            Assert.That(VolumeModel.Clamp(0.4f), Is.EqualTo(0.4f));
        }

        [Test]
        public void ToListenerVolume_IsSquared()
        {
            Assert.That(VolumeModel.ToListenerVolume(0f), Is.EqualTo(0f));
            Assert.That(VolumeModel.ToListenerVolume(0.5f), Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(VolumeModel.ToListenerVolume(1f), Is.EqualTo(1f));
            Assert.That(VolumeModel.ToListenerVolume(float.NaN), Is.EqualTo(1f));
        }

        [Test]
        public void Percent_AndDisplay()
        {
            Assert.That(VolumeModel.Percent(0.254f), Is.EqualTo(25));
            Assert.That(VolumeModel.Percent(0.256f), Is.EqualTo(26));
            Assert.That(VolumeModel.Percent(1f), Is.EqualTo(100));
            Assert.That(VolumeModel.Percent(0.29f), Is.EqualTo(29));
            Assert.That(VolumeModel.Percent(0.57f), Is.EqualTo(57));
            Assert.That(VolumeModel.Display(0.5f), Is.EqualTo("50%"));
        }
    }
}
