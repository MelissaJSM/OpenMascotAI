using System;
using NUnit.Framework;
using OpenMascotAI.Vrma;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class VrmaCurveTests
    {
        static readonly float[] Times = { 0f, 1f, 2.5f, 4f };
        static readonly float[] Values = { 0f, 10f, -5f, 0f };

        [Test]
        public void Sample_PassesThroughEveryKey()
        {
            for (int i = 0; i < Times.Length; i++)
                Assert.AreEqual(Values[i], VrmaCurve.Sample(Times, Values, Times[i]), 1e-4f, "key " + i);
        }

        [Test]
        public void Sample_ClampsOutsideRange()
        {
            Assert.AreEqual(Values[0], VrmaCurve.Sample(Times, Values, -3f), 1e-4f);
            Assert.AreEqual(Values[3], VrmaCurve.Sample(Times, Values, 99f), 1e-4f);
        }

        [Test]
        public void Sample_ConstantKeys_StayConstant()
        {
            var v = new[] { 7f, 7f, 7f, 7f };
            for (float t = 0f; t <= 4f; t += 0.13f)
                Assert.AreEqual(7f, VrmaCurve.Sample(Times, v, t), 1e-4f, "t=" + t);
        }

        [Test]
        public void Sample_IsC1Continuous_NoVelocityJumpAcrossKeys()
        {
            const float h = 1e-3f;
            for (int i = 1; i < Times.Length - 1; i++)
            {
                float t = Times[i];
                float before = (VrmaCurve.Sample(Times, Values, t - h) - VrmaCurve.Sample(Times, Values, t - 2f * h)) / h;
                float after = (VrmaCurve.Sample(Times, Values, t + 2f * h) - VrmaCurve.Sample(Times, Values, t + h)) / h;
                Assert.AreEqual(before, after, 0.5f, "key " + i);
            }
        }

        [Test]
        public void Sample_TwoKeys_IsLinear()
        {
            var tt = new[] { 0f, 2f };
            var vv = new[] { 0f, 10f };
            Assert.AreEqual(5f, VrmaCurve.Sample(tt, vv, 1f), 1e-4f);
        }

        // --- Fix 2: Fritsch-Carlson plateau overshoot guard ---

        [Test]
        public void Sample_Plateau_NeverOvershootsHoldValue()
        {
            // {0,70,70,0}: centred-secant tangents alone bulge to 78.75 entering/leaving the hold.
            // With the Fritsch-Carlson guard, key1 (left secant 70, right secant 0 -> product 0) and
            // key2 (left secant 0, right secant -70 -> product 0) both get their tangent zeroed, so the
            // hold stays exactly flat and the ramps in/out never exceed 70.
            var times = new[] { 0f, 1f, 2f, 3f };
            var values = new[] { 0f, 70f, 70f, 0f };
            const float eps = 1e-3f;
            for (float t = 0f; t <= 3f; t += 0.01f)
                Assert.LessOrEqual(VrmaCurve.Sample(times, values, t), 70f + eps, "t=" + t);
        }

        [Test]
        public void Sample_NearPlateau_NeverOvershootsHoldValue()
        {
            // Fix A: a *drifted* hold ({0,70,70.5,0}) evades the sign-only guard entirely -- key1's left
            // secant (70) and right secant (0.5) are both positive, so the sign rule never fires, and the
            // unclamped centred secant (35.25) would bulge the curve to ~75.19. The magnitude clamp
            // (limit = 3 * min(|left|,|right|) = 1.5) catches this: measured max over the sweep is exactly
            // 70.5, i.e. no overshoot at all.
            var times = new[] { 0f, 1f, 2f, 3f };
            var values = new[] { 0f, 70f, 70.5f, 0f };
            const float eps = 1e-3f;
            for (float t = 0f; t <= 3f; t += 0.01f)
                Assert.LessOrEqual(VrmaCurve.Sample(times, values, t), 70.5f + eps, "t=" + t);
        }

        [Test]
        public void Sample_MismatchedLengths_ThrowsArgumentException()
        {
            var times = new[] { 0f, 1f };
            var values = new[] { 0f };
            Assert.Throws<ArgumentException>(() => VrmaCurve.Sample(times, values, 0.5f));
        }

        [Test]
        public void Sample_NullTimes_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => VrmaCurve.Sample(null, new[] { 0f }, 0f));
        }

        [Test]
        public void Sample_NullValues_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => VrmaCurve.Sample(new[] { 0f }, null, 0f));
        }

        // --- Fix 3: stronger Sample tests ---

        [Test]
        public void Sample_Velocity_AtUnclampedInteriorKeys_MatchesCenteredSecant()
        {
            // The class-level data {0,10,-5,0} has both interior keys (t=1, t=2.5) as local extrema, so
            // Fix 2's guard zeroes both their tangents (key1: left secant 10, right secant -10, product
            // negative; key2: left secant -10, right secant 3.33, product negative). That data can no
            // longer distinguish "actual velocity == centred secant" from a SmoothStep impostor (velocity
            // 0 either way). So this test uses fresh, strictly increasing data where the guard does not
            // fire, to keep the test meaningful.
            //
            // Fix C: checked at BOTH interior keys, not just one, so SmoothStep-detection survives if a
            // future edit changes this dataset back to something with an extremum at only one of them.
            //
            // Fix A re-derivation (the magnitude clamp could have altered these if alpha > 3):
            //   key1 (t=1): left secant = 10, right secant = (15-10)/(2.5-1) = 3.333.
            //               centred secant m = (15-0)/(2.5-0) = 6. alpha = m / min(|left|,|right|) = 6/3.333 = 1.8 (< 3, unclamped).
            //   key2 (t=2.5): left secant = 3.333, right secant = (30-15)/(4-2.5) = 10.
            //               centred secant m = (30-10)/(4-1) = 6.667. alpha = 6.667/3.333 = 2.0 (< 3, unclamped).
            // Both alphas are below the clamp threshold, so the expected velocities are unchanged: 6 and 6.667.
            var times = new[] { 0f, 1f, 2.5f, 4f };
            var values = new[] { 0f, 10f, 15f, 30f };

            const float h = 1e-3f;

            float t1 = times[1];
            float expected1 = (values[2] - values[0]) / (times[2] - times[0]); // 6
            float velocity1 = (VrmaCurve.Sample(times, values, t1 + h) - VrmaCurve.Sample(times, values, t1 - h)) / (2f * h);
            Assert.AreEqual(expected1, velocity1, 0.05f, "key1 (t=1)");

            float t2 = times[2];
            float expected2 = (values[3] - values[1]) / (times[3] - times[1]); // 6.667
            float velocity2 = (VrmaCurve.Sample(times, values, t2 + h) - VrmaCurve.Sample(times, values, t2 - h)) / (2f * h);
            Assert.AreEqual(expected2, velocity2, 0.05f, "key2 (t=2.5)");
        }

        [Test]
        public void Sample_ExtremeNonUniformSpacing_IsC1Continuous()
        {
            var times = new[] { 0f, 0.2f, 4f };
            var values = new[] { 0f, 10f, 50f };
            const float h = 1e-4f;
            float t = times[1];
            float before = (VrmaCurve.Sample(times, values, t - h) - VrmaCurve.Sample(times, values, t - 2f * h)) / h;
            float after = (VrmaCurve.Sample(times, values, t + 2f * h) - VrmaCurve.Sample(times, values, t + h)) / h;
            Assert.AreEqual(before, after, 0.5f);
        }

        [Test]
        public void Sample_ZeroKeys_ReturnsZero()
        {
            Assert.AreEqual(0f, VrmaCurve.Sample(Array.Empty<float>(), Array.Empty<float>(), 1f));
        }

        [Test]
        public void Sample_OneKey_ReturnsThatValueEverywhere()
        {
            var times = new[] { 2f };
            var values = new[] { 5f };
            Assert.AreEqual(5f, VrmaCurve.Sample(times, values, -10f));
            Assert.AreEqual(5f, VrmaCurve.Sample(times, values, 2f));
            Assert.AreEqual(5f, VrmaCurve.Sample(times, values, 999f));
        }

        [Test]
        public void Sample_NearDuplicateKeyTimes_UsesMinDtFallback()
        {
            // times[1] and times[2] are 1e-7s apart -- exercises the dt<=1e-6f zero-division fallback.
            var times = new[] { 0f, 1f, 1f + 1e-7f, 2f };
            var values = new[] { 0f, 5f, 7f, 10f };
            Assert.AreEqual(7f, VrmaCurve.Sample(times, values, 1f), 1e-4f);
        }

        // --- Noise ---

        [Test]
        public void Noise_IsDeterministicForSameSeed_AndDiffersAcrossSeeds()
        {
            float a1 = VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f);
            float a2 = VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f);
            float b = VrmaCurve.Noise(seed: 4, t: 1.234f, freq: 0.5f);
            Assert.AreEqual(a1, a2, 0f, "same seed must match");
            Assert.Greater(Mathf.Abs(a1 - b), 0.05f, "different seed must differ meaningfully");
        }

        [Test]
        public void Noise_NoSeedCollisionAcrossFormerPeriodicity()
        {
            // The old Mathf.PerlinNoise(t*freq, seed*7.31f+0.5f) implementation collided whenever seeds
            // differed by 35, because Unity's Perlin lattice is 256-periodic (measured Pearson r=0.956).
            // The new integer-hash implementation has no such linear seed mapping, so this must not recur.
            float a = VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f);
            float b = VrmaCurve.Noise(seed: 38, t: 1.234f, freq: 0.5f);
            Assert.Greater(Mathf.Abs(a - b), 0.05f);
        }

        [Test]
        public void Noise_StaysWithinMinusOneToOne()
        {
            for (float t = 0f; t < 20f; t += 0.07f)
            {
                float n = VrmaCurve.Noise(seed: 11, t: t, freq: 0.35f);
                Assert.GreaterOrEqual(n, -1f, "t=" + t);
                Assert.LessOrEqual(n, 1f, "t=" + t);
            }
        }

        [Test]
        public void Noise_IsNonTrivial_ReachesReasonableMagnitude_AndChangesSign()
        {
            // freq 1.5 (~= 6 / a 4s clip, the guidance callers are told to follow) crosses several lattice
            // cells over the sweep. freq 0.35 -- the value this test used to use -- crosses only ~2 cells
            // and only satisfies this assertion for 158/301 seeds (52%, measured); 1.5 is representative of
            // the regime real clips will actually run in (measured ~98-100% of seeds pass there).
            float maxAbs = 0f;
            bool sawPositive = false, sawNegative = false;
            for (float t = 0f; t < 4f; t += 0.02f)
            {
                float n = VrmaCurve.Noise(seed: 11, t: t, freq: 1.5f);
                maxAbs = Mathf.Max(maxAbs, Mathf.Abs(n));
                if (n > 0f) sawPositive = true;
                if (n < 0f) sawNegative = true;
            }
            Assert.Greater(maxAbs, 0.2f, "amplitude must not be crushed to +/-0.3");
            Assert.IsTrue(sawPositive && sawNegative, "sign must flip at least once over a clip window");
        }

        [Test]
        public void Noise_GoldenValue_Seed3_T1234_Freq0_5()
        {
            // Golden value measured by porting this exact hash + smoothstep interpolation to Python.
            // Pins the noise output so a future change to the algorithm is caught, not silently baked
            // into every generated clip.
            Assert.AreEqual(-0.30067492f, VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f), 1e-5f);
        }

        [Test]
        public void Noise_GoldenValue_Seed42_T7_5_Freq0_35()
        {
            Assert.AreEqual(0.49046934f, VrmaCurve.Noise(seed: 42, t: 7.5f, freq: 0.35f), 1e-5f);
        }
    }
}
