using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>MicRingBlocks — MicrophoneRecord.Update의 "(lastPos, micPos, clipSamples, blockSamples) → 블록 오프셋들·새 lastPos" 산술 고정.</summary>
    public class MicRingBlocksTests
    {
        const int Clip = 1600;   // 링 길이(샘플) — 160의 배수(실제: 60s×16kHz)
        const int Block = 160;

        [Test]
        public void PlanBlocks_WrapAround_OffsetsCrossRingEnd()
        {
            var offsets = new int[Clip / Block];
            int n = MicRingBlocks.PlanBlocks(lastPos: 1520, micPos: 240, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(2));
            Assert.That(offsets[0], Is.EqualTo(1520));
            Assert.That(offsets[1], Is.EqualTo(80));   // 1520+160 = 1680 % 1600
            Assert.That(newLast, Is.EqualTo(240));
        }

        [Test]
        public void PlanBlocks_Remainder_CarriesToNextCall()
        {
            var offsets = new int[Clip / Block];
            int n = MicRingBlocks.PlanBlocks(0, 250, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(1));
            Assert.That(offsets[0], Is.EqualTo(0));
            Assert.That(newLast, Is.EqualTo(160));
            Assert.That(MicRingBlocks.AvailableSamples(newLast, 250, Clip), Is.EqualTo(90)); // 90 샘플 잔여 → 다음 호출
        }

        [Test]
        public void PlanBlocks_LessThanOneBlock_ZeroBlocks_LastPosUnchanged()
        {
            var offsets = new int[Clip / Block];
            int n = MicRingBlocks.PlanBlocks(100, 200, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(0));
            Assert.That(newLast, Is.EqualTo(100));
        }

        [Test]
        public void PlanBlocks_ExactMultiple_AllBlocks_NoRemainder()
        {
            var offsets = new int[Clip / Block];
            int n = MicRingBlocks.PlanBlocks(0, 480, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(3));
            Assert.That(offsets[0], Is.EqualTo(0));
            Assert.That(offsets[1], Is.EqualTo(160));
            Assert.That(offsets[2], Is.EqualTo(320));
            Assert.That(newLast, Is.EqualTo(480));
            Assert.That(MicRingBlocks.AvailableSamples(newLast, 480, Clip), Is.EqualTo(0));
        }

        [Test]
        public void PlanBlocks_MicPosEqualsLastPos_Zero()
        {
            var offsets = new int[Clip / Block];
            Assert.That(MicRingBlocks.AvailableSamples(640, 640, Clip), Is.EqualTo(0));
            int n = MicRingBlocks.PlanBlocks(640, 640, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(0));
            Assert.That(newLast, Is.EqualTo(640));
        }

        [Test]
        public void PlanBlocks_OffsetsCapacity_LimitsBlocksAndCarries()
        {
            var offsets = new int[1];
            int n = MicRingBlocks.PlanBlocks(0, 480, Clip, Block, offsets, out int newLast);
            Assert.That(n, Is.EqualTo(1));
            Assert.That(newLast, Is.EqualTo(160));
        }

        /// <summary>구 MicrophoneRecord.Update 인라인 계산(GetMicPosDist + while avail ≥ Block 루프)과 같은 블록 시퀀스를 내는지 —
        /// 랩어라운드를 여러 번 넘는 의사난수 micPos 진행으로 비교.</summary>
        [Test]
        public void PlanBlocks_MatchesLegacyInlineLoop_OverManyFrames()
        {
            var offsets = new int[Clip / Block];
            int lastA = 0, lastB = 0, mic = 0;
            uint seed = 12345;
            for (int frame = 0; frame < 500; frame++)
            {
                seed = seed * 1664525u + 1013904223u;
                mic = (mic + (int)(seed % 400)) % Clip;   // 프레임당 0~399 샘플 도착

                // 기준: 구 인라인
                var expected = new System.Collections.Generic.List<int>();
                int avail = mic >= lastA ? mic - lastA : Clip - lastA + mic;
                while (avail >= Block)
                {
                    expected.Add(lastA);
                    lastA = (lastA + Block) % Clip;
                    avail -= Block;
                }

                // 헬퍼
                int n = MicRingBlocks.PlanBlocks(lastB, mic, Clip, Block, offsets, out int newLast);
                Assert.That(n, Is.EqualTo(expected.Count), $"frame {frame} block count");
                for (int i = 0; i < n; i++) Assert.That(offsets[i], Is.EqualTo(expected[i]), $"frame {frame} offset {i}");
                lastB = newLast;
                Assert.That(lastB, Is.EqualTo(lastA), $"frame {frame} lastPos");
            }
        }
    }
}
