using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>상태등 호버 라벨의 지연 표시(C6) — 지나가는 커서에 라벨이 깜빡이지 않게, 머물면 띄우고 벗어나면 바로 숨긴다.</summary>
    public class HoverDelayTests
    {
        [Test]
        public void NothingHovered_ShowsNothing()
            => Assert.AreEqual(-1, new HoverDelay().Update(-1, 0f));

        [Test]
        public void ShowsOnlyAfterDelay()
        {
            var h = new HoverDelay();
            Assert.AreEqual(-1, h.Update(2, 10f));
            Assert.AreEqual(-1, h.Update(2, 10f + HoverDelay.ShowDelaySec * 0.5f));
            Assert.AreEqual(2, h.Update(2, 10f + HoverDelay.ShowDelaySec + 0.001f));
        }

        [Test]
        public void LeavingHidesImmediately_AndLaterReturnRestartsDelay()
        {
            var h = new HoverDelay();
            h.Update(1, 0f);
            Assert.AreEqual(1, h.Update(1, 1f));
            Assert.AreEqual(-1, h.Update(-1, 1.01f), "벗어나면 바로 숨긴다");
            float later = 1.01f + HoverDelay.SwitchGraceSec + 0.1f;
            Assert.AreEqual(-1, h.Update(1, later), "한참 뒤에 다시 올라오면 지연부터");
            Assert.AreEqual(1, h.Update(1, later + HoverDelay.ShowDelaySec + 0.001f));
        }

        [Test]
        public void MovingToNeighbour_WhileShown_SwitchesAtOnce()
        {
            var h = new HoverDelay();
            h.Update(0, 0f);
            Assert.AreEqual(0, h.Update(0, 1f));
            Assert.AreEqual(3, h.Update(3, 1.05f));
        }

        [Test]
        public void CrossingTheGapBetweenLights_KeepsLabelsFlowing()
        {
            // 등 사이 간격(6px)을 지나는 잠깐은 라벨이 숨지만, 곧바로 옆 등에 닿으면 지연 없이 그 등의 라벨을 띄운다.
            var h = new HoverDelay();
            h.Update(0, 0f);
            Assert.AreEqual(0, h.Update(0, 1f));
            Assert.AreEqual(-1, h.Update(-1, 1.02f));
            Assert.AreEqual(1, h.Update(1, 1.02f + HoverDelay.SwitchGraceSec * 0.5f));
        }

        [Test]
        public void MovingToNeighbour_BeforeShown_RestartsDelay()
        {
            var h = new HoverDelay();
            h.Update(0, 0f);
            Assert.AreEqual(-1, h.Update(1, HoverDelay.ShowDelaySec * 0.9f));
            Assert.AreEqual(-1, h.Update(1, HoverDelay.ShowDelaySec * 1.5f));
            Assert.AreEqual(1, h.Update(1, HoverDelay.ShowDelaySec * 1.95f));
        }

        [Test]
        public void Delays_AreShort()
        {
            Assert.Greater(HoverDelay.ShowDelaySec, 0.1f);
            Assert.LessOrEqual(HoverDelay.ShowDelaySec, 0.6f);
            Assert.Greater(HoverDelay.SwitchGraceSec, 0f);
            Assert.Less(HoverDelay.SwitchGraceSec, HoverDelay.ShowDelaySec);
        }
    }
}
