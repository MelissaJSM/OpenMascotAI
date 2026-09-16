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
            // 유도식을 되풀이하지 않고 삼각형 꼭짓점에서 직접 잰다 — TailFillShift의 유도가 틀리면
            // 여기서 깨져야 한다. 위를 향한 삼각형: 밑변 두 끝 (±base/2, 0), 꼭짓점 (0, height).
            // 채움 삼각형은 축(-y) 방향으로 TailFillShift만큼 내려간 같은 삼각형이다.
            float half = ThinkBalloonGeometry.TailBase * 0.5f;
            float height = ThinkBalloonGeometry.TailHeight;
            var baseLeft = new Vector2(-half, 0f);
            var apex = new Vector2(0f, height);
            var shift = new Vector2(0f, -ThinkBalloonGeometry.TailFillShift);

            // 왼쪽 빗변(baseLeft→apex) 위의 두 점을 shift만큼 옮긴 직선까지의 수직 거리 =
            // |외적(변 방향, 옮긴 점 - 변 위의 점)| / |변 방향|.
            Vector2 edge = apex - baseLeft;
            Vector2 toShifted = (baseLeft + shift) - baseLeft;
            float perpendicular = Mathf.Abs(edge.x * toShifted.y - edge.y * toShifted.x) / edge.magnitude;

            Assert.AreEqual(ThinkBalloonGeometry.TailBorderWidth, perpendicular, 0.001f,
                "축 방향으로 민 거리가 빗변에 수직 테두리 두께를 남기지 않는다 — 꼬리 테두리가 카드보다 얇거나 두꺼워진다");
            Assert.That(ThinkBalloonGeometry.TailFillShift, Is.GreaterThan(ThinkBalloonGeometry.TailBorderWidth),
                "빗변이 기울어져 있으므로 축 방향 이동량은 테두리 두께보다 커야 한다");
        }

        [Test]
        public void TailHeight_MatchesSatelliteSpacing_SoTheTipReachesTheCharacter()
        {
            // 카드와 캐릭터 사이 간격(SatelliteLayoutSolver.DefaultSpacing)보다 꼬리가 길면 캐릭터를
            // 파고들고, 짧으면 허공에 뜬다. 어느 한쪽만 바꾸면 여기서 깨진다.
            Assert.AreEqual(SatelliteLayoutSolver.DefaultSpacing, ThinkBalloonGeometry.TailHeight, 0.001f);
        }
    }
}
