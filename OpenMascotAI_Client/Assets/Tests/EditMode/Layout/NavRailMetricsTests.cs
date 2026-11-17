// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/NavRailMetricsTests.cs
// 설정 창 왼쪽 메뉴 세로 예산(NavRailMetrics, 스펙 2026-10-16 character-app-ui §2-3) — 14탭은 메뉴만으로 최소 창 레일(창 최소 높이 560 − 위 40 = 520)을
// 거의 채워 스위치 줄이 들어가지 않고, 11탭은 스위치 줄까지 들어간다. 씬 값(최소 창 560·레일 위 여백 40)은 Editor/SettingTabOrderBaker SelfCheck가 씬에서 읽는다.
// 2026-11-18 구분선 9 → 17px(묶음 사이 여백 — 사용자 요청) 뒤에도 11탭 + 스위치 줄이 들어가는지, 구분선을 어디까지 키울 수 있는지를 고정한다.
// EN: Nav rail vertical budget — 14 tabs left no room for the switch row on the minimum window; 11 tabs fit it,
//     also with the taller 17px group dividers (2026-11-18).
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
            // 구분선 9px 때(스펙 §2-3의 507·515)도 스위치 줄이 들어가지 않았고, 지금 구분선(17px)이면 메뉴만으로 레일을 넘는다
            Assert.That(NavRailMetrics.ButtonsHeight(14, 4), Is.EqualTo(539f), "14 × 30 + 4 × 17 + 17 × 3");
            Assert.That(NavRailMetrics.TopInset + NavRailMetrics.ButtonsHeight(14, 4), Is.GreaterThan(RailAtMinWindow));
            Assert.That(NavRailMetrics.RequiredRailHeight(14, 4), Is.GreaterThan(RailAtMinWindow));
        }

        [Test]
        public void ElevenTabs_LeaveRoomForTheSwitchRow()
        {
            Assert.That(NavRailMetrics.ButtonsHeight(11, 4), Is.EqualTo(440f), "11 × 30 + 4 × 17 + 14 × 3");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.EqualTo(512f), "8 + 440 + 8 + 44 + 12");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.LessThanOrEqualTo(RailAtMinWindow));
        }

        [Test]
        public void GroupGap_IsClearlyWiderThanTheTabGap_AndStillFits()
        {
            // 묶음 사이(간격 + 구분선 + 간격 = 23px)는 탭 사이(간격 3px)의 일곱 배 넘게 — 묶음이 한눈에 갈린다(2026-11-18 사용자 요청, 예전 15px)
            float groupGap = NavRailMetrics.Spacing + NavRailMetrics.DividerHeight + NavRailMetrics.Spacing;
            Assert.That(groupGap, Is.EqualTo(23f));
            Assert.That(groupGap / NavRailMetrics.Spacing, Is.GreaterThan(7f));
            // 구분선을 더 키울 수 있는 상한 — 구분선 넷이 2px씩 더 늘면(19px) 레일을 꽉 채운다
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4) + 4 * 2f, Is.LessThanOrEqualTo(RailAtMinWindow));
        }

        [TestCase(0, 0, 0f)]
        [TestCase(1, 0, 30f)]
        [TestCase(2, 1, 83f)]
        [TestCase(-1, -2, 0f)]
        public void ButtonsHeight_CountsGapsBetweenChildrenOnly(int tabs, int dividers, float expected)
        {
            Assert.That(NavRailMetrics.ButtonsHeight(tabs, dividers), Is.EqualTo(expected));
        }
    }
}
