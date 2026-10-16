using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class ScaleMathTests
    {
        [Test]
        public void SliderRoundTrip_IsIdentity()
        {
            foreach (var s in new[] { 0f, 0.25f, 0.5f, 1f })
                Assert.That(ScaleMath.FactorToSlider(ScaleMath.SliderToFactor(s)),
                    Is.EqualTo(s).Within(1e-4f));
        }

        [Test]
        public void SliderToFactor_CoversRange()
        {
            Assert.That(ScaleMath.SliderToFactor(0f), Is.EqualTo(ScaleMath.MinFactor));
            Assert.That(ScaleMath.SliderToFactor(1f), Is.EqualTo(ScaleMath.MaxFactor));
        }

        [Test]
        public void ApplyWheel_UpIncreases_DownDecreases_Clamped()
        {
            Assert.That(ScaleMath.ApplyWheel(1f, 1f), Is.GreaterThan(1f));
            Assert.That(ScaleMath.ApplyWheel(1f, -1f), Is.LessThan(1f));
            Assert.That(ScaleMath.ApplyWheel(ScaleMath.MaxFactor, 10f),
                Is.EqualTo(ScaleMath.MaxFactor));
            Assert.That(ScaleMath.ApplyWheel(ScaleMath.MinFactor, -10f),
                Is.EqualTo(ScaleMath.MinFactor));
        }

        [Test]
        public void MigrateLegacy_ZeroSize_IsFactorOne()
        {
            // 구식: scale = original + size*150. size=0 → 원본 크기 = factor 1
            Assert.That(ScaleMath.MigrateLegacy(0f, 1000f), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void MigrateLegacy_MatchesLegacyFormula_AndClamps()
        {
            // original=1000, size=4 → (1000 + 4*150)/1000 = 1.6
            Assert.That(ScaleMath.MigrateLegacy(4f, 1000f), Is.EqualTo(1.6f).Within(1e-4f));
            // 극단값은 [Min, Max]로 클램프
            Assert.That(ScaleMath.MigrateLegacy(100f, 1000f), Is.EqualTo(ScaleMath.MaxFactor));
        }

        [Test]
        public void MigrateLegacy_NegativeSize_ClampsToMin()
        {
            Assert.That(ScaleMath.MigrateLegacy(-10f, 1000f), Is.EqualTo(ScaleMath.MinFactor));
            Assert.That(ScaleMath.MigrateLegacy(5f, 0f), Is.EqualTo(1f)); // originalScale<=0 가드
        }

        [Test]
        public void ClampFactor_ClampsOutOfRange()
        {
            Assert.That(ScaleMath.ClampFactor(5f), Is.EqualTo(ScaleMath.MaxFactor));
            Assert.That(ScaleMath.ClampFactor(0.1f), Is.EqualTo(ScaleMath.MinFactor));
            Assert.That(ScaleMath.ClampFactor(1.2f), Is.EqualTo(1.2f).Within(1e-5f));
        }

        [Test]
        public void PercentLabel_ShowsTheRealFactor_NotTheSliderPosition()
        {
            // 스펙 2026-10-16 character-app-ui §3-1 — 모델 원본 크기(배율 1)는 슬라이더 자리(약 26%)가 아니라 "100%"
            Assert.That(ScaleMath.PercentLabel(1f), Is.EqualTo("100%"));
            Assert.That(ScaleMath.PercentLabel(ScaleMath.SliderToFactor(ScaleMath.FactorToSlider(1f))), Is.EqualTo("100%"), "슬라이더를 거쳐도 같다");
            Assert.That(ScaleMath.PercentLabel(ScaleMath.MinFactor), Is.EqualTo("30%"));
            Assert.That(ScaleMath.PercentLabel(ScaleMath.MaxFactor), Is.EqualTo("300%"));
            Assert.That(ScaleMath.PercentLabel(1.234f), Is.EqualTo("123%"), "반올림한 정수");
        }

        [Test]
        public void PercentLabel_ClampsOutOfRange_AndTreatsNaNAsOriginalSize()
        {
            Assert.That(ScaleMath.PercentLabel(5f), Is.EqualTo("300%"));
            Assert.That(ScaleMath.PercentLabel(0.05f), Is.EqualTo("30%"));
            Assert.That(ScaleMath.PercentLabel(float.NaN), Is.EqualTo("100%"));
        }

        [Test]
        public void PreserveFoot_KeepsFootWorldPositionFixed()
        {
            var pivot = new Vector3(3f, 7f, 0f);
            var footOffsetAtUnit = new Vector3(0f, -2.5f, 0f);
            float oldScale = 1.0f, newScale = 1.8f;

            var newPivot = ScaleMath.PreserveFoot(pivot, footOffsetAtUnit, oldScale, newScale);

            var footBefore = pivot + footOffsetAtUnit * oldScale;
            var footAfter = newPivot + footOffsetAtUnit * newScale;
            Assert.That(Vector3.Distance(footBefore, footAfter), Is.LessThan(1e-4f));
        }
    }
}
