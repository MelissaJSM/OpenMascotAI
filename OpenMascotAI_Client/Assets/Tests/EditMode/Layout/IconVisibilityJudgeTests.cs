using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class IconVisibilityJudgeTests
    {
        [Test]
        public void Enter_ShowsImmediately()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            Assert.That(judge.Update(inProximity: true, now: 10f), Is.True);
        }

        [Test]
        public void Leave_StaysVisibleDuringDelay_ThenHides()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            judge.Update(true, 10f);
            Assert.That(judge.Update(false, 10.3f), Is.True);   // 지연 중
            Assert.That(judge.Update(false, 10.69f), Is.True);  // 아직 지연 중
            Assert.That(judge.Update(false, 10.71f), Is.False); // 지연 만료
        }

        [Test]
        public void ReenterDuringDelay_CancelsHide()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            judge.Update(true, 10f);
            judge.Update(false, 10.3f);
            judge.Update(true, 10.5f);                          // 재진입
            Assert.That(judge.Update(false, 11.1f), Is.True);   // 10.5+0.7=11.2 전이므로 표시 유지
            Assert.That(judge.Update(false, 11.3f), Is.False);
        }

        [Test]
        public void InitialState_Hidden()
        {
            var judge = new IconVisibilityJudge(0.7f);
            Assert.That(judge.Update(false, 10f), Is.False);
        }
    }
}
