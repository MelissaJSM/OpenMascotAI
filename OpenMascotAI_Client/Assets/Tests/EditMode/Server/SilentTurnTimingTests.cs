using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 목소리 없는 턴의 시간 규칙(점검 2026-11-17 K-3) — 말풍선을 읽을 시간은 그대로, '턴 진행 중'(마이크·터치·리얼톡·알림 막힘)은 짧은 여유 뒤에 푼다.
    /// ServerClient는 MonoBehaviour라 판정식만 떼어 검증한다.
    /// </summary>
    public class SilentTurnTimingTests
    {
        [Test]
        public void ReadingSec_KeepsTheOldFormula()
        {
            // 글자 수×0.3+2초, 최소 3초 — 말풍선 표시 시간은 바꾸지 않는다.
            Assert.AreEqual(3f, SilentTurnTiming.ReadingSec(null), 1e-4);
            Assert.AreEqual(3f, SilentTurnTiming.ReadingSec(""), 1e-4);
            Assert.AreEqual(3f, SilentTurnTiming.ReadingSec("가"), 1e-4, "짧은 글은 최소 3초");
            Assert.AreEqual(5f, SilentTurnTiming.ReadingSec(new string('가', 10)), 1e-4);
            Assert.AreEqual(62f, SilentTurnTiming.ReadingSec(new string('가', 200)), 1e-3, "200자면 62초");
        }

        [Test]
        public void Release_IsShortNoMatterHowLongTheText()
        {
            // 200자 답이어도 턴은 여유(약 1~2초) 뒤에 끝난다 — 전에는 62초 동안 마이크·터치·리얼톡·알림이 막혔다.
            foreach (int chars in new[] { 0, 1, 10, 200, 2000 })
            {
                float reading = SilentTurnTiming.ReadingSec(new string('가', chars));
                float release = SilentTurnTiming.ReleaseAfterSec(reading);
                Assert.AreEqual(SilentTurnTiming.ReleaseGraceSec, release, 1e-4, chars + "자");
            }
            Assert.GreaterOrEqual(SilentTurnTiming.ReleaseGraceSec, 1f);
            Assert.LessOrEqual(SilentTurnTiming.ReleaseGraceSec, 2f);
        }

        [Test]
        public void ReleasePlusLinger_EqualsReadingTime()
        {
            // 말풍선이 떠 있는 시간(여유 + 남기는 시간)은 읽을 시간 그대로다.
            foreach (float reading in new[] { 3f, 5f, 62f, 602f })
                Assert.AreEqual(reading, SilentTurnTiming.ReleaseAfterSec(reading) + SilentTurnTiming.LingerSec(reading), 1e-3);
        }

        [Test]
        public void ShortOrOddReadingTimes_NeverGoNegative()
        {
            Assert.AreEqual(0.5f, SilentTurnTiming.ReleaseAfterSec(0.5f), 1e-4, "읽을 시간이 여유보다 짧으면 그만큼만");
            Assert.AreEqual(0f, SilentTurnTiming.LingerSec(0.5f), 1e-4);
            Assert.AreEqual(0f, SilentTurnTiming.ReleaseAfterSec(-1f), 1e-4);
            Assert.AreEqual(0f, SilentTurnTiming.LingerSec(-1f), 1e-4);
        }

        [Test]
        public void LingeringBubble_ClosesOnlyWhenStillOursAndIdle()
        {
            Assert.IsTrue(SilentTurnTiming.ShouldCloseLingering(7, 7, speakingOrWaiting: false));
            // 다음 말(사용자 입력의 "생각 중…"·선톡·안내)이 말풍선을 인수했다 — 새 주인에게 맡긴다.
            Assert.IsFalse(SilentTurnTiming.ShouldCloseLingering(7, 8, speakingOrWaiting: false));
            // 말풍선 표시를 꺼 둔 설정은 세대가 그대로다 — 새 턴이 진행 중이면 그 턴의 감정 카드를 내리지 않는다.
            Assert.IsFalse(SilentTurnTiming.ShouldCloseLingering(7, 7, speakingOrWaiting: true));
            Assert.IsFalse(SilentTurnTiming.ShouldCloseLingering(7, 8, speakingOrWaiting: true));
        }
    }
}
