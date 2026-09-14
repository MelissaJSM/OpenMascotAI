using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Jarvis.Tools.Native;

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

        static List<CoreAudio.RenderDevice> Devices() => new List<CoreAudio.RenderDevice>
        {
            new CoreAudio.RenderDevice { Id = "a", Name = "스피커", IsDefault = false },
            new CoreAudio.RenderDevice { Id = "b", Name = "헤드셋", IsDefault = true },
        };

        [Test]
        public void DescribeOutputs_NotRouted_MarksDefault()
        {
            Assert.AreEqual("현재: 헤드셋\n- 스피커\n- 헤드셋 (현재)", SystemTools.DescribeOutputs(Devices(), routed: false));
        }

        [Test]
        public void DescribeOutputs_Routed_NoCurrentMark()
        {
            // 앱별 출력 지정 중엔 IsDefault가 캐릭터 출력 장치로 가상화돼 있다 — "(현재)"를 붙이지 않는다(스펙 sound-settings §7).
            Assert.AreEqual("현재: (캐릭터 목소리는 사운드 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)\n- 스피커\n- 헤드셋",
                SystemTools.DescribeOutputs(Devices(), routed: true));
        }
    }
}
