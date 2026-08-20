using System;
using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class WavEncoderTests
    {
        [Test]
        public void Encode_Header_44Bytes_RiffWaveFmt()
        {
            byte[] wav = WavEncoder.Encode(new float[16000], 16000);
            Assert.AreEqual(44 + 16000 * 2, wav.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            Assert.AreEqual("fmt ", System.Text.Encoding.ASCII.GetString(wav, 12, 4));
            Assert.AreEqual("data", System.Text.Encoding.ASCII.GetString(wav, 36, 4));
            Assert.AreEqual(16000, BitConverter.ToInt32(wav, 24));   // sampleRate
            Assert.AreEqual(1, BitConverter.ToInt16(wav, 22));       // channels
            Assert.AreEqual(16, BitConverter.ToInt16(wav, 34));      // bits
        }

        [Test]
        public void Encode_SampleConversion_And_Clamp()
        {
            byte[] wav = WavEncoder.Encode(new[] { 0f, 1f, -1f, 2f, -2f }, 16000);
            Assert.AreEqual(0, BitConverter.ToInt16(wav, 44));
            Assert.AreEqual(short.MaxValue, BitConverter.ToInt16(wav, 46));
            Assert.AreEqual(-short.MaxValue, BitConverter.ToInt16(wav, 48));
            Assert.AreEqual(short.MaxValue, BitConverter.ToInt16(wav, 50));   // 클램프
            Assert.AreEqual(-short.MaxValue, BitConverter.ToInt16(wav, 52));  // 클램프
        }
    }
}
