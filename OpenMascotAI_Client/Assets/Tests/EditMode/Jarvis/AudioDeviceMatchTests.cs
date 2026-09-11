using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>set_audio_output의 장치 이름 매칭(3차 스펙 §4). 실제 전환은 수동 실측.</summary>
    public class AudioDeviceMatchTests
    {
        static readonly List<string> Names = new List<string>
        {
            "스피커 (Realtek(R) Audio)", "헤드셋 (Logitech G PRO X)", "헤드폰 (WH-1000XM5)", "Realtek Digital Output (Realtek(R) Audio)",
        };

        [Test]
        public void Exact_Wins_CaseInsensitive()
        {
            Assert.AreEqual(1, AudioDeviceMatch.Pick(Names, "헤드셋 (logitech g pro x)", out var c));
            Assert.AreEqual(0, c.Count);
        }

        [Test]
        public void Partial_Unique()
        {
            Assert.AreEqual(1, AudioDeviceMatch.Pick(Names, "logitech", out _));
            Assert.AreEqual(2, AudioDeviceMatch.Pick(Names, " 헤드폰 ", out _));
        }

        [Test]
        public void Partial_Ambiguous_ReturnsCandidates()
        {
            Assert.AreEqual(-1, AudioDeviceMatch.Pick(Names, "realtek", out var c));
            CollectionAssert.AreEqual(new[] { "스피커 (Realtek(R) Audio)", "Realtek Digital Output (Realtek(R) Audio)" }, c);
            Assert.AreEqual(-1, AudioDeviceMatch.Pick(Names, "헤드", out var c2));
            Assert.AreEqual(2, c2.Count);
        }

        [Test]
        public void NotFound_Empty_Null()
        {
            Assert.AreEqual(-1, AudioDeviceMatch.Pick(Names, "블루투스", out var c)); Assert.AreEqual(0, c.Count);
            Assert.AreEqual(-1, AudioDeviceMatch.Pick(Names, "", out _));
            Assert.AreEqual(-1, AudioDeviceMatch.Pick(null, "x", out _));
        }
    }
}
