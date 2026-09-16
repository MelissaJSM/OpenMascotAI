using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 감정 카드 기하(스펙 2026-09-16 §3.1·§3.2). 꼬리는 항상 캐릭터를 향해야 하고,
    /// 테두리 삼각형과 채움 삼각형의 간격이 테두리 두께를 결정한다.
    /// </summary>
    public class ThinkBalloonGeometryTests
    {
        [Test]
        public void ImageArea_IsCardMinusPaddingOnBothSides()
        {
            var expected = new Vector2(ThinkBalloonGeometry.CardSize.x - ThinkBalloonGeometry.Padding * 2f,
                                       ThinkBalloonGeometry.CardSize.y - ThinkBalloonGeometry.Padding * 2f);
            Assert.AreEqual(expected, ThinkBalloonGeometry.ImageSize);
        }

        [Test]
        public void StackOnRightOfCharacter_TailPointsLeft()
        {
            // side = 스택이 캐릭터의 어느 쪽에 있는지. 오른쪽에 있으면 꼬리는 왼쪽(캐릭터 쪽)을 향한다.
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            Assert.That(t.ZRotation, Is.EqualTo(90f).Within(0.001f), "위를 향한 삼각형을 +90°(CCW) 돌리면 왼쪽");
            Assert.That(t.AnchoredPosition.x, Is.LessThan(-ThinkBalloonGeometry.CardSize.x * 0.5f),
                "꼬리가 카드 왼쪽 바깥에 있어야 한다");
        }

        [Test]
        public void StackOnLeftOfCharacter_TailPointsRight()
        {
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Left, border: true);
            Assert.That(t.ZRotation, Is.EqualTo(-90f).Within(0.001f));
            Assert.That(t.AnchoredPosition.x, Is.GreaterThan(ThinkBalloonGeometry.CardSize.x * 0.5f));
        }

        [Test]
        public void TailHeight_IsSameOnBothSides()
        {
            var r = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            var l = ThinkBalloonGeometry.Tail(HorizontalSide.Left, border: true);
            Assert.AreEqual(r.AnchoredPosition.y, l.AnchoredPosition.y, 0.001f);
            Assert.AreEqual(-ThinkBalloonGeometry.CardSize.y * 0.5f + ThinkBalloonGeometry.TailBottomOffset,
                            r.AnchoredPosition.y, 0.001f);
        }

        [Test]
        public void TailBase_SitsOnCardEdge()
        {
            // 삼각형 rect는 밑변이 카드 모서리에 닿아야 이음매가 안 생긴다 →
            // 중심은 모서리에서 높이의 절반만큼 바깥.
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            Assert.AreEqual(-(ThinkBalloonGeometry.CardSize.x * 0.5f + ThinkBalloonGeometry.TailHeight * 0.5f),
                            t.AnchoredPosition.x, 0.001f);
        }

        [Test]
        public void FillTriangle_IsShiftedTowardCardOnBothSides()
        {
            foreach (var side in new[] { HorizontalSide.Left, HorizontalSide.Right })
            {
                var border = ThinkBalloonGeometry.Tail(side, border: true);
                var fill = ThinkBalloonGeometry.Tail(side, border: false);
                Assert.That(Mathf.Abs(fill.AnchoredPosition.x), Is.LessThan(Mathf.Abs(border.AnchoredPosition.x)),
                    $"{side}: 채움 삼각형이 카드 쪽으로 들어가 있어야 한다");
                Assert.AreEqual(ThinkBalloonGeometry.TailFillShift,
                                Mathf.Abs(border.AnchoredPosition.x) - Mathf.Abs(fill.AnchoredPosition.x), 0.001f);
                Assert.AreEqual(border.ZRotation, fill.ZRotation, 0.001f);
                Assert.AreEqual(border.AnchoredPosition.y, fill.AnchoredPosition.y, 0.001f);
            }
        }

        [Test]
        public void TailFillShift_LeavesExactBorderWidthOnTheSlantedEdges()
        {
            // 삼각형을 축 방향으로 s만큼 밀면 빗변에는 s × (밑변/2)/빗변길이 만큼만 남는다.
            // 이 보정을 안 하면 꼬리 테두리가 카드 테두리보다 얇아 보인다.
            float half = ThinkBalloonGeometry.TailBase * 0.5f;
            float hyp = Mathf.Sqrt(ThinkBalloonGeometry.TailHeight * ThinkBalloonGeometry.TailHeight + half * half);
            float perpendicular = ThinkBalloonGeometry.TailFillShift * half / hyp;
            Assert.AreEqual(ThinkBalloonGeometry.TailBorderWidth, perpendicular, 0.001f);
            Assert.That(ThinkBalloonGeometry.TailFillShift, Is.GreaterThan(ThinkBalloonGeometry.TailBorderWidth));
        }

        [Test]
        public void TailHeight_MatchesSatelliteSpacing_SoTheTipReachesTheCharacter()
        {
            // 카드와 캐릭터 사이 간격은 SatelliteLayoutEngine.Spacing(8). 꼬리가 그보다 길면
            // 캐릭터를 파고들고, 짧으면 허공에 뜬다.
            Assert.AreEqual(8f, ThinkBalloonGeometry.TailHeight, 0.001f);
        }
    }
}
