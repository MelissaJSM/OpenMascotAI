using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>녹음 파형 링버퍼 — 오래된 칸부터 밀림, 값 클램프, RMS·dB 변환, 초기화.</summary>
    public class WaveformStripTests
    {
        [Test]
        public void PushBeyondCapacityDropsOldest()
        {
            var s = new WaveformStrip(3);
            s.Push(0.1f, false); s.Push(0.2f, true); s.Push(0.3f, false); s.Push(0.4f, true);
            Assert.That(s.Capacity, Is.EqualTo(3));
            Assert.That(s.Count, Is.EqualTo(3));
            // 0.1은 밀려났다 — 이제 0번(가장 오래된 칸)이 두 번째로 넣은 값이다
            Assert.That(s.Amplitude(0), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(s.Speaking(0), Is.True);
            Assert.That(s.Amplitude(2), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(s.LatestRms, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(s.LatestSpeaking, Is.True);
        }

        [Test]
        public void PushClampsInvalidValues()
        {
            var s = new WaveformStrip(4);
            s.Push(float.NaN, false); s.Push(-0.5f, false); s.Push(2f, false);
            Assert.That(s.Amplitude(0), Is.EqualTo(0f));
            Assert.That(s.Amplitude(1), Is.EqualTo(0f));
            Assert.That(s.Amplitude(2), Is.EqualTo(1f));
            Assert.That(s.LatestRms, Is.EqualTo(1f));
        }

        [Test]
        public void RmsOfSineIsAmplitudeOverRootTwo()
        {
            var buf = new float[1600];
            for (int i = 0; i < buf.Length; i++) buf[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * i / 100.0);
            Assert.That(WaveformStrip.Rms(buf, buf.Length), Is.EqualTo(0.3536f).Within(0.005f));
            Assert.That(WaveformStrip.Rms(buf, 0), Is.EqualTo(0f));
            Assert.That(WaveformStrip.Rms(null, 10), Is.EqualTo(0f));
        }

        [Test]
        public void ToDbMapsKnownPoints()
        {
            Assert.That(WaveformStrip.ToDb(1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(WaveformStrip.ToDb(0f), Is.EqualTo(WaveformStrip.MinDb));
            Assert.That(WaveformStrip.ToDb(-1f), Is.EqualTo(WaveformStrip.MinDb));
            Assert.That(WaveformStrip.ToDb(0.01f), Is.EqualTo(-40f).Within(1e-3f));
            Assert.That(WaveformStrip.ToDb(0.0000001f), Is.EqualTo(WaveformStrip.MinDb));   // 하한에서 잘린다
        }

        [Test]
        public void ClearResetsCountAndLatest()
        {
            var s = new WaveformStrip(3);
            s.Push(0.7f, true);
            s.Clear();
            Assert.That(s.Count, Is.EqualTo(0));
            Assert.That(s.LatestRms, Is.EqualTo(0f));
            Assert.That(s.LatestSpeaking, Is.False);
            Assert.That(s.LatestDb, Is.EqualTo(WaveformStrip.MinDb));
            // 비운 뒤에도 링은 처음부터 다시 쌓인다
            s.Push(0.25f, false);
            Assert.That(s.Count, Is.EqualTo(1));
            Assert.That(s.Amplitude(0), Is.EqualTo(0.25f).Within(1e-5f));
        }

        [Test]
        public void InvalidCapacityThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveformStrip(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveformStrip(-1));
        }

        [Test]
        public void IndexOutOfRangeThrows()
        {
            var s = new WaveformStrip(4);
            s.Push(0.5f, true);
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Amplitude(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Amplitude(1));    // Count는 1이라 1번 칸은 없다
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Speaking(1));
        }

        [Test]
        public void DefaultCapacityIsThreeSecondsOfBlocks()
        {
            var s = new WaveformStrip();
            Assert.That(s.Capacity, Is.EqualTo(300));   // 10ms 블록 × 300 = 3초
            Assert.That(s.Count, Is.EqualTo(0));
        }
    }
}
