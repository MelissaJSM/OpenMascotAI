using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class WindowStackMathTests
    {
        /// <summary>SetSiblingIndex 흉내 — 제거 후 최종 인덱스가 target이 되게 삽입한다.</summary>
        static List<string> Move(List<string> order, string item, int target)
        {
            var copy = new List<string>(order);
            copy.Remove(item);
            copy.Insert(target, item);
            return copy;
        }

        static List<string> Panels() =>
            new() { "StatusPanel", "ThinkPanel", "TextInput", "SettingPanel", "LogPanel", "TalkingPanel", "Dimmers" };

        [Test]
        public void RaisedWindow_LandsDirectlyBelowBoundary()
        {
            var order = Panels();
            int boundary = order.IndexOf("Dimmers");
            int cur = order.IndexOf("SettingPanel");

            var after = Move(order, "SettingPanel", WindowStackMath.IndexBelowBoundary(cur, boundary));

            Assert.That(after.IndexOf("SettingPanel"), Is.EqualTo(after.IndexOf("Dimmers") - 1),
                "창은 경계 바로 아래에 앉아야 한다 — 팝업·잠금을 덮으면 안 된다");
            Assert.That(after.IndexOf("SettingPanel"), Is.GreaterThan(after.IndexOf("TalkingPanel")),
                "말풍선보다 위로 올라와야 가려지지 않는다");
        }

        [Test]
        public void RaisingTwice_IsStable()
        {
            var order = Panels();
            int boundary = order.IndexOf("Dimmers");
            var once = Move(order, "SettingPanel", WindowStackMath.IndexBelowBoundary(order.IndexOf("SettingPanel"), boundary));
            var twice = Move(once, "SettingPanel", WindowStackMath.IndexBelowBoundary(once.IndexOf("SettingPanel"), boundary));
            Assert.That(twice, Is.EqualTo(once), "이미 맨 위면 순서가 그대로여야 한다");
        }

        [Test]
        public void SecondWindow_RaisesAboveTheFirst()
        {
            var order = Panels();
            int b = order.IndexOf("Dimmers");
            var a1 = Move(order, "SettingPanel", WindowStackMath.IndexBelowBoundary(order.IndexOf("SettingPanel"), b));
            var a2 = Move(a1, "LogPanel", WindowStackMath.IndexBelowBoundary(a1.IndexOf("LogPanel"), b));
            Assert.That(a2.IndexOf("LogPanel"), Is.GreaterThan(a2.IndexOf("SettingPanel")),
                "나중에 연 창이 위에 온다");
        }

        [Test]
        public void WindowAboveBoundary_IsPulledBackUnderIt()
        {
            // 비정상 상태(창이 이미 경계 위) — 다음 올리기에서 제자리를 찾아야 한다.
            var order = new List<string> { "TalkingPanel", "Dimmers", "SettingPanel" };
            var after = Move(order, "SettingPanel",
                WindowStackMath.IndexBelowBoundary(order.IndexOf("SettingPanel"), order.IndexOf("Dimmers")));
            Assert.That(after.IndexOf("SettingPanel"), Is.EqualTo(after.IndexOf("Dimmers") - 1));
        }
    }
}
