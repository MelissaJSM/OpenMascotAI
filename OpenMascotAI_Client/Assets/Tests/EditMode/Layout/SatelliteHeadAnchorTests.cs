using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 말풍선 스택의 머리 기준 배치(2026-10-06) — 입력창만 있으면 입력창 윗변이 머리 윗선, 말풍선이 뜨면 말풍선 윗변이 머리 윗선이고
    /// 입력창은 말풍선 아래로 함께 내려간다(2026-10-08). 감정 카드는 늘 맨 위.
    /// 가로는 스택이 차지하는 높이 구간의 실루엣 바로 옆(실루엣이 없으면 캐릭터 사각형 옆).
    /// </summary>
    public class SatelliteHeadAnchorTests
    {
        const float Spacing = 8f;

        /// <summary>화면 1920×1080 가운데 캐릭터 — 사각형 (860,0)-(1060,500), 머리 윗선 440(그 위 60px은 귀).</summary>
        static LayoutInput Base()
        {
            return new LayoutInput
            {
                ScreenSize = new Vector2(1920f, 1080f),
                CharacterRect = new Rect(860f, 0f, 200f, 500f),
                HasHeadTop = true, HeadTopY = 440f,
                EmotionVisible = false, EmotionSize = new Vector2(160f, 150f),
                BubbleVisible = false, BubbleSize = new Vector2(500f, 300f),
                InputVisible = true, InputSize = new Vector2(400f, 64f),
                IconCount = 0,
                Spacing = Spacing, EdgeMargin = 8f,
            };
        }

        /// <summary>Base()를 200px 올린 배치(머리 윗선 640) — 감정 카드·말풍선·입력창을 다 쌓아도 화면 아래 여백 보정에 걸리지 않는다.</summary>
        static LayoutInput Raised()
        {
            var input = Base();
            input.CharacterRect = new Rect(860f, 200f, 200f, 500f);
            input.HeadTopY = 640f;
            return input;
        }

        static void AddBox(SilhouetteProfile p, float xMin, float yMin, float xMax, float yMax)
        {
            var a = new Vector2(xMin, yMin); var b = new Vector2(xMax, yMin);
            var c = new Vector2(xMax, yMax); var d = new Vector2(xMin, yMax);
            p.AddTriangle(a, b, c);
            p.AddTriangle(a, c, d);
        }

        /// <summary>프로필 단위(1 = 100px)의 사람 모양 — 몸통 ±1.0(y 0~3.6), 머리 ±0.4(y 3.6~4.4), 양쪽 귀(y 4.4~5.0).
        /// 원점을 (960,0)·배율 100으로 두면 Base()의 캐릭터 사각형·머리 윗선과 맞는다.</summary>
        static SilhouetteProfile Figure()
        {
            var p = new SilhouetteProfile(0f, 5f, 100);
            AddBox(p, -1.0f, 0f, 1.0f, 3.6f);
            AddBox(p, -0.4f, 3.6f, 0.4f, 4.4f);
            AddBox(p, -0.4f, 4.4f, -0.3f, 5.0f);
            AddBox(p, 0.3f, 4.4f, 0.4f, 5.0f);
            return p;
        }

        static LayoutInput WithFigure(LayoutInput input, float originX, float originY)
        {
            input.Silhouette = Figure();
            input.SilhouetteOrigin = new Vector2(originX, originY);
            input.SilhouetteScale = 100f;
            return input;
        }

        // ── 세로: 머리 윗선 기준 ─────────────────────────────────────────────

        [Test]
        public void InputAlone_HangsJustBelowTheHeadTopLine()
        {
            var r = SatelliteLayoutSolver.Solve(Base());
            Assert.That(r.InputRect.yMax, Is.EqualTo(440f).Within(0.01f), "입력창 윗변 = 머리 윗선(귀 끝 500이 아니다)");
            Assert.That(r.InputRect.yMin, Is.EqualTo(440f - 64f).Within(0.01f));
        }

        [Test]
        public void Bubble_TopMeetsTheHeadTopLine_AndTheInputMovesDownBelowIt()
        {
            var alone = SatelliteLayoutSolver.Solve(Raised());

            var input = Raised(); input.BubbleVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);

            float bubbleTop = 640f - SatelliteLayoutSolver.BubbleTopBelowLine(Spacing);
            Assert.That(r.BubbleRect.yMax, Is.EqualTo(bubbleTop).Within(0.01f), "말풍선은 머리 윗선 아래 — 얼굴 옆으로 내려온다");
            Assert.That(r.InputRect.yMax, Is.EqualTo(bubbleTop - 300f - Spacing).Within(0.01f), "입력창은 말풍선 바로 아래로 내려간다");
            Assert.That(r.InputRect.yMax, Is.LessThan(alone.InputRect.yMax), "입력창만 있을 때보다 아래");
        }

        [Test]
        public void BubbleGone_TheInputReturnsToTheHeadTopLine()
        {
            var talking = Raised(); talking.BubbleVisible = true;
            SatelliteLayoutSolver.Solve(talking);
            var r = SatelliteLayoutSolver.Solve(Raised());   // 순수 함수 — 말풍선이 사라진 프레임은 처음과 같다
            Assert.That(r.InputRect.yMax, Is.EqualTo(640f).Within(0.01f));
        }

        [Test]
        public void Card_StacksAboveTheBubble()
        {
            var input = Raised(); input.BubbleVisible = true; input.EmotionVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.EmotionRect.yMin, Is.EqualTo(r.BubbleRect.yMax + Spacing).Within(0.01f));
            float tailY = r.EmotionRect.yMin + ThinkBalloonGeometry.TailBottomOffset;
            Assert.That(tailY, Is.EqualTo(640f - SatelliteLayoutSolver.CardTailBelowHeadTop).Within(0.01f), "카드 꼬리가 머리 윗선 아래(머리)를 가리킨다");
            Assert.That(r.InputRect.yMax, Is.EqualTo(r.BubbleRect.yMin - Spacing).Within(0.01f));
        }

        [Test]
        public void CardComingAndGoing_DoesNotMoveTheBubble()
        {
            var noCard = Raised(); noCard.BubbleVisible = true;
            var withCard = noCard; withCard.EmotionVisible = true;
            Assert.That(SatelliteLayoutSolver.Solve(withCard).BubbleRect.yMax,
                Is.EqualTo(SatelliteLayoutSolver.Solve(noCard).BubbleRect.yMax).Within(0.01f));
        }

        [Test]
        public void CardWithoutBubble_SitsRightAboveTheInput()
        {
            var input = Raised(); input.EmotionVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.EmotionRect.yMin, Is.EqualTo(640f + Spacing).Within(0.01f));
            Assert.That(r.InputRect.yMax, Is.EqualTo(640f).Within(0.01f));
        }

        [Test]
        public void WithoutInput_TheBubbleStillHangsFromTheHeadTopLine()
        {
            var input = Base(); input.InputVisible = false; input.BubbleVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.BubbleRect.yMax, Is.EqualTo(440f - SatelliteLayoutSolver.BubbleTopBelowLine(Spacing)).Within(0.01f));
        }

        [Test]
        public void WithoutHeadTop_TheCharacterRectTopIsTheLine()
        {
            var input = Base(); input.HasHeadTop = false;
            Assert.That(SatelliteLayoutSolver.Solve(input).InputRect.yMax, Is.EqualTo(500f).Within(0.01f));
            input.BubbleVisible = true;
            Assert.That(SatelliteLayoutSolver.Solve(input).BubbleRect.yMax, Is.EqualTo(500f - SatelliteLayoutSolver.BubbleTopBelowLine(Spacing)).Within(0.01f));
        }

        [Test]
        public void HeadTopInTheLowerHalfOfTheCharacter_IsNotTrusted()
        {
            // 얼굴 추정이 빗나간 2D 모델이나 눕힌 3D(시야각)에서 머리 윗선이 몸 한가운데보다 아래로 나올 수 있다 —
            // 입력창을 몸 한가운데 높이에 매다느니 캐릭터 사각형 윗변으로 돌아간다.
            var input = Base(); input.HeadTopY = 200f;   // 사각형 0~500의 가운데(250)보다 아래
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.InputRect.yMax, Is.EqualTo(500f).Within(0.01f));
        }

        [Test]
        public void HeadTopJustAboveTheMiddleOfTheCharacter_IsStillTrusted()
        {
            var input = Base(); input.HeadTopY = 260f;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.InputRect.yMax, Is.EqualTo(260f).Within(0.01f));
        }

        // ── 가로: 실루엣 옆 ─────────────────────────────────────────────────

        [Test]
        public void WithoutSilhouette_TheStackSitsBesideTheCharacterRect()
        {
            var r = SatelliteLayoutSolver.Solve(Base());
            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Right));
            Assert.That(r.InputRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
        }

        [Test]
        public void RightSide_InputHugsTheHead_NotTheWideBody()
        {
            var r = SatelliteLayoutSolver.Solve(WithFigure(Base(), 960f, 0f));
            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Right));
            // 머리 오른쪽 끝 = 960 + 0.4×100 = 1000 (몸통 끝은 1060)
            Assert.That(r.InputRect.xMin, Is.EqualTo(1000f + Spacing).Within(0.01f));
        }

        [Test]
        public void RightSide_CardAboveTheInput_KeepsHuggingTheHead()
        {
            var input = WithFigure(Base(), 960f, 0f); input.EmotionVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            // 말풍선이 없으면 스택은 머리 높이와 그 위(귀 ±0.4)뿐이라 머리 옆 그대로다.
            Assert.That(r.InputRect.xMin, Is.EqualTo(1000f + Spacing).Within(0.01f));
            Assert.That(r.EmotionRect.xMin, Is.EqualTo(1000f + Spacing).Within(0.01f));
        }

        [Test]
        public void RightSide_WithABubble_TheWholeStackClearsTheBody_InOneColumn()
        {
            var input = WithFigure(Base(), 960f, 0f); input.BubbleVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            // 말풍선이 얼굴 옆으로 내려와 스택 구간(y 68~440)에 몸통(±1.0)이 걸린다 → 한 열로 몸통 옆에 맞춘다(말풍선·입력창 정렬 유지).
            Assert.That(r.BubbleRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
            Assert.That(r.InputRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
        }

        [Test]
        public void LeftSide_ElementsAlignTheirRightEdgeToTheHead()
        {
            var input = Base();
            input.CharacterRect = new Rect(1500f, 0f, 200f, 500f);   // 오른쪽 공간 220 < 왼쪽 1500 → Left
            input = WithFigure(input, 1600f, 0f);
            input.BubbleVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Left));
            float edge = 1600f - 100f - Spacing;   // 말풍선이 몸통 높이까지 내려와 몸통 왼쪽 끝 1500에서 간격만큼
            Assert.That(r.InputRect.xMax, Is.EqualTo(edge).Within(0.01f));
            Assert.That(r.BubbleRect.xMax, Is.EqualTo(edge).Within(0.01f));
        }

        [Test]
        public void ClampedAtTheScreenTop_TheStackComesDown_AndClearsTheBody()
        {
            // 캐릭터가 화면 위쪽: 머리 윗선 1000 → 말풍선 위의 감정 카드(150)가 화면(1080) 밖으로 나가므로 스택이 내려온다.
            var input = Base();
            input.CharacterRect = new Rect(860f, 560f, 200f, 500f);
            input.HeadTopY = 1000f;
            input = WithFigure(input, 960f, 560f);
            input.BubbleVisible = true; input.EmotionVisible = true;
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.EmotionRect.yMax, Is.EqualTo(1080f - 8f).Within(0.01f), "스택 윗변은 화면 여백에 닿는다");
            Assert.That(r.BubbleRect.yMax, Is.LessThan(1000f), "말풍선이 머리 윗선 아래로 내려왔다");
            // 스택 구간에는 몸통(±1.0)이 걸린다 → 몸통 옆으로 비킨다.
            Assert.That(r.BubbleRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
            Assert.That(r.InputRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
        }

        [Test]
        public void BandWithNoSilhouette_FallsBackToTheCharacterRect()
        {
            // 캐릭터가 화면 아래로 거의 다 나갔다: 스택은 화면 안으로 끌려 올라와 실루엣(화면 밖)과 높이가 겹치지 않는다.
            var input = Base();
            input.CharacterRect = new Rect(860f, -900f, 200f, 500f);
            input.HeadTopY = -460f;
            input = WithFigure(input, 960f, -900f);
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.InputRect.yMin, Is.EqualTo(8f).Within(0.01f), "화면 아래 여백까지 올라온다");
            Assert.That(r.InputRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
        }

        [Test]
        public void SilhouetteWithZeroScale_IsIgnored()
        {
            var input = WithFigure(Base(), 960f, 0f);
            input.SilhouetteScale = 0f;
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.InputRect.xMin, Is.EqualTo(1060f + Spacing).Within(0.01f));
        }
    }
}
