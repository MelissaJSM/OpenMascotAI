using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class StatusDockMathTests
    {
        static readonly Vector2 Screen = new(1920f, 1080f);
        static readonly Vector2 Cell = new(30f, 30f);

        [Test]
        public void Right_AnchorsToRightEdge_StacksUpward()
        {
            var r = StatusDockMath.Solve(4, Cell, Screen, left: false, margin: 12f, spacing: 6f);
            Assert.That(r.Length, Is.EqualTo(4));
            Assert.That(r[0].xMax, Is.EqualTo(Screen.x - 12f).Within(0.01f));
            Assert.That(r[0].yMin, Is.EqualTo(12f).Within(0.01f));
            for (int i = 1; i < 4; i++)
                Assert.That(r[i].yMin, Is.EqualTo(r[i - 1].yMax + 6f).Within(0.01f));
        }

        [Test]
        public void Left_AnchorsToLeftEdge()
        {
            var r = StatusDockMath.Solve(4, Cell, Screen, left: true, margin: 12f, spacing: 6f);
            Assert.That(r[0].xMin, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void ZeroCount_ReturnsEmpty()
        {
            Assert.That(StatusDockMath.Solve(0, Cell, Screen, false, 12f, 6f), Is.Empty);
        }

        [Test]
        public void Horizontal_Right_AnchorsToBottomEdge_StacksLeftward()
        {
            var r = StatusDockMath.SolveHorizontal(4, Cell, Screen, left: false, margin: 12f, spacing: 6f);
            Assert.That(r.Length, Is.EqualTo(4));
            Assert.That(r[0].xMax, Is.EqualTo(Screen.x - 12f).Within(0.01f));
            Assert.That(r[0].yMin, Is.EqualTo(12f).Within(0.01f));
            for (int i = 1; i < 4; i++)
            {
                Assert.That(r[i].xMax, Is.EqualTo(r[i - 1].xMin - 6f).Within(0.01f));
                Assert.That(r[i].yMin, Is.EqualTo(12f).Within(0.01f));
            }
        }

        [Test]
        public void Horizontal_Left_AnchorsToBottomEdge_StacksRightward()
        {
            var r = StatusDockMath.SolveHorizontal(4, Cell, Screen, left: true, margin: 12f, spacing: 6f);
            Assert.That(r[0].xMin, Is.EqualTo(12f).Within(0.01f));
            Assert.That(r[0].yMin, Is.EqualTo(12f).Within(0.01f));
            for (int i = 1; i < 4; i++)
                Assert.That(r[i].xMin, Is.EqualTo(r[i - 1].xMax + 6f).Within(0.01f));
        }

        [Test]
        public void Horizontal_ZeroCount_ReturnsEmpty()
        {
            Assert.That(StatusDockMath.SolveHorizontal(0, Cell, Screen, false, 12f, 6f), Is.Empty);
        }

        // ── 작업 영역(작업표시줄을 뺀 화면) 기준 배치 ──────────────────────────────
        //
        // 창이 화면 전체를 덮기 때문에 화면 바닥에 붙이면 상태등이 작업표시줄 위에
        // 겹쳐 그려진다(실측). 작업표시줄을 뺀 영역 안쪽에 배치해야 한다.

        /// <summary>작업표시줄 48px이 아래에 있는 화면 — 가용 영역은 y 48부터.</summary>
        static Rect BottomTaskbar => new(0f, 48f, 1920f, 1032f);

        [Test]
        public void Horizontal_Area_SitsAboveBottomInset()
        {
            var r = StatusDockMath.SolveHorizontal(4, Cell, BottomTaskbar, left: false, margin: 12f, spacing: 6f);
            Assert.That(r[0].yMin, Is.EqualTo(48f + 12f).Within(0.01f),
                "작업표시줄 위로 여백만큼 띄워야 한다");
            Assert.That(r[3].yMin, Is.EqualTo(60f).Within(0.01f), "모든 칸이 같은 높이");
        }

        [Test]
        public void Horizontal_Area_Right_AnchorsToAreaRightEdge()
        {
            // 작업표시줄이 오른쪽에 붙은 배치 — 오른쪽 도킹이 그 위로 넘어가면 안 된다.
            var side = new Rect(0f, 0f, 1860f, 1080f);
            var r = StatusDockMath.SolveHorizontal(4, Cell, side, left: false, margin: 12f, spacing: 6f);
            Assert.That(r[0].xMax, Is.EqualTo(1860f - 12f).Within(0.01f));
        }

        [Test]
        public void Horizontal_Area_Left_StartsAtAreaLeftEdge()
        {
            var side = new Rect(60f, 48f, 1860f, 1032f);
            var r = StatusDockMath.SolveHorizontal(4, Cell, side, left: true, margin: 12f, spacing: 6f);
            Assert.That(r[0].xMin, Is.EqualTo(60f + 12f).Within(0.01f));
            Assert.That(r[0].yMin, Is.EqualTo(48f + 12f).Within(0.01f));
        }

        [Test]
        public void Horizontal_Area_FullScreen_MatchesOldBehaviour()
        {
            // 작업표시줄 정보를 못 얻으면 화면 전체를 영역으로 넘긴다 — 기존과 같아야 한다.
            var a = StatusDockMath.SolveHorizontal(4, Cell, new Rect(0f, 0f, 1920f, 1080f), false, 12f, 6f);
            var b = StatusDockMath.SolveHorizontal(4, Cell, Screen, false, 12f, 6f);
            for (int i = 0; i < 4; i++) Assert.That(a[i], Is.EqualTo(b[i]));
        }
    }
}
