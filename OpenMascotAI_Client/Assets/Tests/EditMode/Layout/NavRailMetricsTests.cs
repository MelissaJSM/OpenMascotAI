// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/NavRailMetricsTests.cs
// 설정 창 왼쪽 메뉴 세로 예산(NavRailMetrics, 스펙 2026-10-16 character-app-ui §2-3) — 14탭은 메뉴만으로 최소 창 레일(창 최소 높이 560 − 위 40 = 520)을
// 거의 채워 스위치 줄이 들어가지 않고, 11탭은 스위치 줄까지 들어간다. 씬 값(최소 창 560·레일 위 여백 40)은 Editor/SettingTabOrderBaker SelfCheck가 씬에서 읽는다.
// EN: Nav rail vertical budget — 14 tabs left no room for the switch row on the minimum window; 11 tabs fit it.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class NavRailMetricsTests
    {
        /// <summary>최소 창(높이 560)의 레일 높이 — NavRail은 창 위 40px(제목 줄) 아래부터 창 바닥까지(씬 sizeDelta.y = −40).</summary>
        const float RailAtMinWindow = 520f;

        [Test]
        public void FourteenTabs_FilledTheRail_SoTheSwitchDidNotFit()
        {
            Assert.That(NavRailMetrics.ButtonsHeight(14, 4), Is.EqualTo(507f), "지금 씬 NavButtons 높이(14 × 30 + 4 × 9 + 17 × 3)");
            Assert.That(NavRailMetrics.TopInset + NavRailMetrics.ButtonsHeight(14, 4), Is.EqualTo(515f), "옛 SelfCheck 주석의 '필요 515'");
            Assert.That(NavRailMetrics.RequiredRailHeight(14, 4), Is.GreaterThan(RailAtMinWindow));
        }

        [Test]
        public void ElevenTabs_LeaveRoomForTheSwitchRow()
        {
            Assert.That(NavRailMetrics.ButtonsHeight(11, 4), Is.EqualTo(408f), "11 × 30 + 4 × 9 + 14 × 3");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.EqualTo(480f), "8 + 408 + 8 + 44 + 12");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.LessThanOrEqualTo(RailAtMinWindow));
        }

        [TestCase(0, 0, 0f)]
        [TestCase(1, 0, 30f)]
        [TestCase(2, 1, 75f)]
        [TestCase(-1, -2, 0f)]
        public void ButtonsHeight_CountsGapsBetweenChildrenOnly(int tabs, int dividers, float expected)
        {
            Assert.That(NavRailMetrics.ButtonsHeight(tabs, dividers), Is.EqualTo(expected));
        }
    }
}
