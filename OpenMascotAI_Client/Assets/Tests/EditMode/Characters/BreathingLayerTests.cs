using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class BreathingLayerTests
    {
        [Test]
        public void BreathCurve_IsContinuousAcrossThePeriod()
        {
            const float h = 1e-4f;
            for (float p = h; p < 1f; p += 0.01f)
                Assert.AreEqual(BreathingLayer.BreathCurve(p - h), BreathingLayer.BreathCurve(p + h), 0.02f, "p=" + p);
            Assert.AreEqual(BreathingLayer.BreathCurve(1f - h), BreathingLayer.BreathCurve(0f + h), 0.02f, "주기 경계");
        }

        [Test]
        public void BreathCurve_SpansMinusOneToOne()
        {
            float min = 1f, max = -1f;
            for (float p = 0f; p < 1f; p += 0.001f)
            {
                float v = BreathingLayer.BreathCurve(p);
                if (v < min) min = v;
                if (v > max) max = v;
            }
            Assert.AreEqual(-1f, min, 0.01f);
            Assert.AreEqual(1f, max, 0.01f);
        }

        [Test]
        public void BreathCurve_InhaleIsFasterThanExhale()
        {
            float peak = 0f, best = -2f;
            for (float p = 0f; p < 1f; p += 0.001f)
            {
                float v = BreathingLayer.BreathCurve(p);
                if (v > best) { best = v; peak = p; }
            }
            Assert.Less(peak, 0.5f, "정점이 주기 전반부에 있어야 들숨이 빠른 것");
            Assert.AreEqual(BreathingLayer.InhaleRatio, peak, 0.02f);
        }

        [Test]
        public void Sample_UsesBreathCurve_ForChestSpineAndShoulders()
        {
            var layer = new BreathingLayer();
            float t = 1.0f;
            float phase = (t * BreathingLayer.BreathHz) % 1f;
            var s = layer.Sample(t);
            float br = BreathingLayer.BreathCurve(phase);
            Assert.AreEqual(BreathingLayer.ChestAmpDeg * br, s.ChestPitchDeg, 1e-4f);
            Assert.AreEqual(BreathingLayer.SpineAmpDeg * br, s.SpinePitchDeg, 1e-4f);
            Assert.AreEqual(BreathingLayer.ShoulderLiftAmpDeg * br, s.ShoulderLiftDeg, 1e-4f);
        }

        [Test]
        public void Amplitudes_AreVisibleOnRealModels_AndNeverMoveTheRoot()
        {
            // ±1°는 과거 실측에서 "거의 안 보인다"는 피드백을 받은 규모다.
            Assert.GreaterOrEqual(BreathingLayer.ChestAmpDeg, 2.5f);
            Assert.Greater(BreathingLayer.SpineAmpDeg, 0f);
            Assert.Greater(BreathingLayer.ShoulderLiftAmpDeg, 0f);
            // 발 고정(2026-08-22): 샘플에는 힙 위치/회전 성분이 없어야 한다 — 힙을 옮기면 발이 떠서 부유하는 것처럼 보인다.
            CollectionAssert.AreEquivalent(new[] { "ChestPitchDeg", "SpinePitchDeg", "ShoulderLiftDeg", "SwayYawDeg", "SwayRollDeg" },
                System.Array.ConvertAll(typeof(BreathingLayer.Sampled).GetFields(), f => f.Name));
        }

        [Test]
        public void MotionDamp_ReducesBreathingWhileMotionPlays()
        {
            Assert.AreEqual(1f, BreathingLayer.ScaleForMotionWeight(0f), 1e-4f, "모션 없으면 그대로");
            Assert.AreEqual(BreathingLayer.MotionDamp, BreathingLayer.ScaleForMotionWeight(1f), 1e-4f, "모션 전개 시 감쇠");
            Assert.Less(BreathingLayer.ScaleForMotionWeight(0.5f), 1f);
            Assert.Greater(BreathingLayer.ScaleForMotionWeight(0.5f), BreathingLayer.MotionDamp);
        }
    }
}
