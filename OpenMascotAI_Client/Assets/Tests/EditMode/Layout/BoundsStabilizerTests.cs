using NUnit.Framework;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Layout.Tests
{
    public class BoundsStabilizerTests
    {
        [Test]
        public void FirstApply_AdoptsRawImmediately()
        {
            var s = new BoundsStabilizer();
            var raw = new Rect(10f, 20f, 100f, 50f);

            var result = s.Apply(raw);

            Assert.That(result, Is.EqualTo(raw));
        }

        [Test]
        public void WithinDeadband_JitterIgnored()
        {
            var s = new BoundsStabilizer();
            var raw = new Rect(0f, 0f, 100f, 100f);
            var first = s.Apply(raw);

            // 3회 연속 미세 진동(데드밴드 미만: 중심 이동 < 4px, 크기 변화 < 6px)
            var r1 = s.Apply(new Rect(1f, 0f, 101f, 100f));
            var r2 = s.Apply(new Rect(-1f, 1f, 99f, 102f));
            var r3 = s.Apply(new Rect(0f, -1f, 100f, 98f));

            Assert.That(r1, Is.EqualTo(first));
            Assert.That(r2, Is.EqualTo(first));
            Assert.That(r3, Is.EqualTo(first));
        }

        [Test]
        public void LargeMovement_ConvergesBySmoothFactor()
        {
            var s = new BoundsStabilizer();
            var raw = new Rect(0f, 0f, 100f, 100f);
            s.Apply(raw);

            var target = new Rect(200f, 0f, 100f, 100f); // 중심 200px 이동 (데드밴드 4px 초과)
            var afterOne = s.Apply(target);

            // 첫 스텝은 SmoothFactor(0.35) 비율만큼만 접근 — 즉시 도달하지 않음
            // (중심 기준: raw center 50 → target center 250, 그 사이를 0.35만큼 이동)
            var expectedFirstStep = Mathf.Lerp(raw.center.x, target.center.x, BoundsStabilizer.SmoothFactor);
            Assert.That(afterOne.center.x, Is.EqualTo(expectedFirstStep).Within(0.01f));
            Assert.That(afterOne.center.x, Is.Not.EqualTo(target.center.x).Within(0.01f));

            // 반복 적용 시 목표로 수렴 — 단, 잔여 거리가 CenterDeadband 미만으로 좁혀지면
            // Apply가 더 이상 갱신하지 않으므로(데드밴드 설계) 정확히 0으로는 안 모임.
            // 데드밴드 폭 이내로 충분히 접근했는지, 첫 스텝보다 확실히 가까워졌는지 확인.
            Rect last = afterOne;
            for (int i = 0; i < 30; i++)
                last = s.Apply(target);

            var finalDistance = Mathf.Abs(last.center.x - target.center.x);
            var firstStepDistance = Mathf.Abs(afterOne.center.x - target.center.x);
            Assert.That(finalDistance, Is.LessThan(BoundsStabilizer.CenterDeadband));
            Assert.That(finalDistance, Is.LessThan(firstStepDistance));
        }

        [Test]
        public void Reset_ReadoptsNextRawImmediately()
        {
            var s = new BoundsStabilizer();
            s.Apply(new Rect(0f, 0f, 100f, 100f));
            s.Apply(new Rect(200f, 0f, 100f, 100f)); // 스무딩 중 (아직 미수렴)

            s.Reset();
            var raw = new Rect(500f, 500f, 40f, 40f);
            var result = s.Apply(raw);

            Assert.That(result, Is.EqualTo(raw));
        }
    }
}
