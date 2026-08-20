using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class WindowResizeMathTests
    {
        static readonly Vector2 Min = new(720f, 450f);
        static readonly Vector2 Screen = new(1920f, 1080f);

        [Test]
        public void Clamp_WithinRange_Unchanged()
        {
            var r = WindowResizeMath.Clamp(new Vector2(900f, 560f), Min, Screen, margin: 40f);
            Assert.That(r, Is.EqualTo(new Vector2(900f, 560f)));
        }

        [Test]
        public void Clamp_BelowMin_SnapsToMin()
        {
            var r = WindowResizeMath.Clamp(new Vector2(100f, 100f), Min, Screen, 40f);
            Assert.That(r, Is.EqualTo(Min));
        }

        [Test]
        public void Clamp_AboveScreen_SnapsToScreenMinusMargin()
        {
            var r = WindowResizeMath.Clamp(new Vector2(5000f, 5000f), Min, Screen, 40f);
            Assert.That(r, Is.EqualTo(new Vector2(1880f, 1040f)));
        }

        [Test]
        public void Clamp_CorruptValues_FallBackToMin()
        {
            Assert.That(WindowResizeMath.Clamp(new Vector2(float.NaN, 500f), Min, Screen, 40f), Is.EqualTo(Min));
            Assert.That(WindowResizeMath.Clamp(new Vector2(-10f, 0f), Min, Screen, 40f), Is.EqualTo(Min));
        }

        [Test]
        public void SizeFromDrag_GrowsWithPointerDelta()
        {
            // 그립 드래그: 시작 크기 + (포인터 이동량 x, -y) — 우하단 그립이라 아래로 끌면 커짐
            var r = WindowResizeMath.SizeFromDrag(new Vector2(900f, 560f), new Vector2(50f, -30f));
            Assert.That(r, Is.EqualTo(new Vector2(950f, 590f)));
        }

        [Test]
        public void PositionForFixedTopLeft_Pivot11_WidthGrowsMovesX_HeightGrowsKeepsY()
        {
            // pivot(1,1) — 설정/로그창. top(=pos.y, pivot.y=1) 고정 → 높이 변화는 pos.y 무변.
            // 폭 +100이면 pos.x도 +100 (pivot.x=1이라 우측 변=pos.x가 그대로 유지되려면
            // pos.x가 성장분만큼 이동해야 좌측 변이 고정됨).
            var startPos = new Vector2(1000f, 800f);
            var pivot = new Vector2(1f, 1f);
            var r = WindowResizeMath.PositionForFixedTopLeft(startPos, pivot,
                new Vector2(900f, 560f), new Vector2(1000f, 560f));
            Assert.That(r, Is.EqualTo(new Vector2(1100f, 800f)));

            var r2 = WindowResizeMath.PositionForFixedTopLeft(startPos, pivot,
                new Vector2(900f, 560f), new Vector2(900f, 660f));
            Assert.That(r2, Is.EqualTo(new Vector2(1000f, 800f)));
        }

        [Test]
        public void PositionForFixedTopLeft_Pivot00_WidthGrowsKeepsX_HeightGrowsMovesYDown()
        {
            // pivot(0,0) — 검산용 반대 극단. top.y = pos.y + h 불변 → pos.y' = pos.y - Δh.
            var startPos = new Vector2(200f, 300f);
            var pivot = new Vector2(0f, 0f);
            var r = WindowResizeMath.PositionForFixedTopLeft(startPos, pivot,
                new Vector2(900f, 560f), new Vector2(1000f, 560f));
            Assert.That(r, Is.EqualTo(new Vector2(200f, 300f)));

            var r2 = WindowResizeMath.PositionForFixedTopLeft(startPos, pivot,
                new Vector2(900f, 560f), new Vector2(900f, 660f));
            Assert.That(r2, Is.EqualTo(new Vector2(200f, 200f)));
        }
    }
}
