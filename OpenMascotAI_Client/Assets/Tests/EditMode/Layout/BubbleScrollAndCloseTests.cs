using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>말풍선 따라 내려가기·닫기 보류(C7). 따라 내려가기 판정은 로그창 선례(LogController.Live)와 같은 규칙을 쓴다.</summary>
    public class BubbleScrollAndCloseTests
    {
        [Test]
        public void AtBottom_FollowsNewSentences()
        {
            Assert.IsTrue(ScrollFollowRule.IsAtBottom(0f));
            Assert.IsTrue(ScrollFollowRule.IsAtBottom(ScrollFollowRule.BottomThreshold));
            Assert.IsTrue(ScrollFollowRule.IsAtBottom(-0.01f), "Clamped 바깥 튐(음수)도 바닥");
        }

        [Test]
        public void ScrolledUp_StaysWhereTheUserIs()
        {
            Assert.IsFalse(ScrollFollowRule.IsAtBottom(0.2f));
            Assert.IsFalse(ScrollFollowRule.IsAtBottom(1f));
        }

        [Test]
        public void Threshold_MatchesLogWindowPrecedent()
            => Assert.AreEqual(0.05f, ScrollFollowRule.BottomThreshold, 1e-6f);

        [Test]
        public void NotHovered_ClosesAtOnce()
            => Assert.IsTrue(new BubbleCloseGate().CanClose(false, 10f));

        [Test]
        public void Hovered_HoldsOpen()
        {
            var g = new BubbleCloseGate();
            Assert.IsFalse(g.CanClose(true, 10f));
            Assert.IsFalse(g.CanClose(true, 100f), "마우스가 말풍선 위에 있는 동안은 계속 연다");
        }

        [Test]
        public void AfterLeaving_ClosesTwoSecondsLater()
        {
            var g = new BubbleCloseGate();
            g.CanClose(true, 10f);
            Assert.IsFalse(g.CanClose(false, 11f));
            Assert.IsFalse(g.CanClose(false, 11f + BubbleCloseGate.AfterLeaveSec - 0.01f));
            Assert.IsTrue(g.CanClose(false, 11f + BubbleCloseGate.AfterLeaveSec));
            Assert.AreEqual(2f, BubbleCloseGate.AfterLeaveSec, 1e-6f);
        }

        [Test]
        public void ComingBack_RestartsTheTwoSeconds()
        {
            var g = new BubbleCloseGate();
            g.CanClose(true, 0f);
            g.CanClose(false, 1f);
            Assert.IsFalse(g.CanClose(true, 2.5f), "다시 올라오면 보류");
            Assert.IsFalse(g.CanClose(false, 3f));
            Assert.IsFalse(g.CanClose(false, 4.5f), "떠난 시각은 3초 — 2초가 아직 안 지났다");
            Assert.IsTrue(g.CanClose(false, 5f));
        }

        // ── 턴 끝 정리 계획 — 보류 중엔 감정 카드도 말풍선과 함께 남긴다(2026-10-06 실빌드 실측 결함) ──

        [Test]
        public void TurnEnd_NotHovered_ClosesBubbleAndCardAtOnce()
        {
            var a = TurnEndRule.AtEnd(hovered: false);
            Assert.IsTrue(a.CloseBubble);
            Assert.IsTrue(a.ClearCard);
        }

        [Test]
        public void TurnEnd_Hovered_KeepsBubbleAndCardTogether()
        {
            // 카드가 먼저 사라지면 위성 스택이 카드 높이만큼 올라가 말풍선이 커서 밑에서 빠져나갔다(실측 160px) — 둘 다 남긴다
            var a = TurnEndRule.AtEnd(hovered: true);
            Assert.IsFalse(a.CloseBubble);
            Assert.IsFalse(a.ClearCard);
        }

        [Test]
        public void HoldEnd_Closed_ClearsCardWithBubble()
        {
            var a = TurnEndRule.AfterHold(takenOver: false);
            Assert.IsTrue(a.CloseBubble);
            Assert.IsTrue(a.ClearCard);
        }

        [Test]
        public void HoldEnd_TakenOver_LeavesBothToTheNewOwner()
        {
            var a = TurnEndRule.AfterHold(takenOver: true);
            Assert.IsFalse(a.CloseBubble);
            Assert.IsFalse(a.ClearCard);
        }
    }
}
