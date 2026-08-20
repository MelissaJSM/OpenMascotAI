using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class AudioResamplerTests
    {
        [Test]
        public void ToMono_Stereo_AveragesChannels()
        {
            // L=1.0, R=0.0 인터리브 → 0.5
            var stereo = new float[] { 1f, 0f, 1f, 0f };
            var mono = AudioResampler.ToMono(stereo, 2);
            Assert.That(mono, Is.EqualTo(new float[] { 0.5f, 0.5f }));
        }

        [Test]
        public void ToMono_AlreadyMono_ReturnsSameArray()
        {
            var input = new float[] { 1f, 2f };
            Assert.That(AudioResampler.ToMono(input, 1), Is.SameAs(input));
        }

        [Test]
        public void Resample_SameRate_ReturnsSameArray()
        {
            var input = new float[] { 1f, 2f, 3f };
            Assert.That(AudioResampler.Resample(input, 16000, 16000), Is.SameAs(input));
        }

        [Test]
        public void Resample_48kTo16k_OneThirdLength()
        {
            var input = new float[4800];   // 0.1초 @48kHz
            var output = AudioResampler.Resample(input, 48000, 16000);
            Assert.That(output.Length, Is.EqualTo(1600));
        }

        [Test]
        public void Resample_ConstantSignal_ValuesPreserved()
        {
            var input = new float[441];
            for (int i = 0; i < input.Length; i++) input[i] = 0.7f;
            var output = AudioResampler.Resample(input, 44100, 16000);
            foreach (var v in output)
                Assert.That(v, Is.EqualTo(0.7f).Within(1e-5f));
        }

        [Test]
        public void Resample_Empty_ReturnsEmpty()
        {
            Assert.That(AudioResampler.Resample(new float[0], 44100, 16000), Is.Empty);
        }
    }
}
