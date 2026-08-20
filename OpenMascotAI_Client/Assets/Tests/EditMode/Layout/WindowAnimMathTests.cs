using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class WindowAnimMathTests
    {
        const float ShowDuration = UiTheme.WindowShowDuration; // 0.15초

        [Test]
        public void LongFrame_DoesNotFinishAnimationInOneStep()
        {
            // 이 테스트가 이번 버그 자체다 — 창을 여는 프레임이 길다고 등장이 한 번에
            // 끝나 버리면 사용자에겐 애니메이션이 없는 것으로 보인다.
            float t = WindowAnimMath.Advance(0f, 0.5f);
            Assert.That(WindowAnimMath.Progress(t, ShowDuration), Is.LessThan(1f).And.GreaterThan(0f));
        }

        [Test]
        public void LongFrames_StillTakeSeveralFramesToFinish()
        {
            float t = 0f;
            int frames = 0;
            while (WindowAnimMath.Progress(t, ShowDuration) < 1f && frames < 100)
            {
                t = WindowAnimMath.Advance(t, 0.5f); // 매 프레임이 0.5초로 느린 상황
                frames++;
            }
            Assert.That(frames, Is.GreaterThanOrEqualTo(4),
                "느린 상황에서도 여러 프레임에 걸쳐 그려져야 눈에 보인다");
            Assert.That(frames, Is.LessThan(100), "언젠가는 끝나야 한다");
        }

        [Test]
        public void NormalFrames_FinishAtAboutTheDuration()
        {
            const float frame = 1f / 60f;
            float t = 0f;
            int frames = 0;
            while (WindowAnimMath.Progress(t, ShowDuration) < 1f && frames < 1000) { t = WindowAnimMath.Advance(t, frame); frames++; }
            Assert.That(t, Is.EqualTo(ShowDuration).Within(frame),
                "평상시에는 상한이 걸리지 않아 지정한 시간대로 끝난다");
        }

        [Test]
        public void Progress_IsMonotonic_AndBounded()
        {
            float prev = -1f;
            for (float t = 0f; t <= ShowDuration * 1.5f; t += 0.01f)
            {
                float p = WindowAnimMath.Progress(t, ShowDuration);
                Assert.That(p, Is.InRange(0f, 1f));
                Assert.That(p, Is.GreaterThanOrEqualTo(prev), "진행도는 되돌아가지 않는다");
                prev = p;
            }
        }

        [Test]
        public void Progress_StartsAtZero_EndsAtOne()
        {
            Assert.That(WindowAnimMath.Progress(0f, ShowDuration), Is.EqualTo(0f));
            Assert.That(WindowAnimMath.Progress(ShowDuration, ShowDuration), Is.EqualTo(1f));
        }

        [Test]
        public void ZeroDuration_IsImmediatelyDone()
        {
            Assert.That(WindowAnimMath.Progress(0f, 0f), Is.EqualTo(1f), "0초는 즉시 완료 — 무한 루프 방지");
        }

        [Test]
        public void NegativeDelta_DoesNotRewind()
        {
            Assert.That(WindowAnimMath.Advance(0.05f, -1f), Is.EqualTo(0.05f));
        }
    }
}
