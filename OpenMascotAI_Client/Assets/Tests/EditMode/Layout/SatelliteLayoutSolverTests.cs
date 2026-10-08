using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class SatelliteLayoutSolverTests
    {
        static LayoutInput BaseInput()
        {
            return new LayoutInput
            {
                ScreenSize = new Vector2(1920f, 1080f),
                CharacterRect = new Rect(860f, 300f, 200f, 480f), // 중앙 부근
                EmotionVisible = true, EmotionSize = new Vector2(64f, 64f),
                BubbleVisible = true, BubbleSize = new Vector2(400f, 220f),
                InputVisible = true, InputSize = new Vector2(400f, 60f),
                IconCount = 5, IconCellSize = new Vector2(50f, 50f),
                StatusSize = new Vector2(121f, 30f),
                Spacing = 8f, EdgeMargin = 8f,
            };
        }

        [Test]
        public void DecideSide_Centered_PrefersRight()
        {
            var input = BaseInput();
            // left=860, right=860 정확 동률 — 동률은 Right
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Right));
        }

        [Test]
        public void DecideSide_CharacterAtRightEdge_FlipsLeft()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1700f, 300f, 200f, 480f);
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Left));
        }

        [Test]
        public void DecideSide_Hysteresis_HoldsPreviousSideNearCenter()
        {
            var input = BaseInput();
            // 왼쪽 공간이 근소하게 넓지만(비율 ≈ 1.32 < 1.5) 직전 방향이 Right면 유지
            input.CharacterRect = new Rect(980f, 300f, 200f, 480f); // left=980, right=740
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Right));
        }

        [Test]
        public void DecideSide_Hysteresis_FlipsWhenClearlyWider()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1500f, 300f, 200f, 480f); // left=1500, right=220
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Left));
        }

        [Test]
        public void DecideSide_Hysteresis_HoldsPreviousSideNearCenter_Left()
        {
            var input = BaseInput();
            // 오른쪽 공간이 근소하게 넓지만(비율 ≈ 1.32 < 1.5) 직전 방향이 Left면 유지
            input.CharacterRect = new Rect(740f, 300f, 200f, 480f); // left=740, right=980
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Left;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Left));
        }

        [Test]
        public void DecideSide_Hysteresis_FlipsWhenClearlyWider_Left()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(220f, 300f, 200f, 480f); // left=220, right=1500
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Left;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Right));
        }

        static void AssertInsideScreen(Rect r, Vector2 screen, string label)
        {
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(0f), label + " xMin");
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(0f), label + " yMin");
            Assert.That(r.xMax, Is.LessThanOrEqualTo(screen.x), label + " xMax");
            Assert.That(r.yMax, Is.LessThanOrEqualTo(screen.y), label + " yMax");
        }

        [Test]
        public void Speech_Centered_StacksRightOfCharacter_BubbleAtTopLine()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(860f, 100f, 200f, 480f);   // 위로 쌓을 자리가 넉넉한 높이
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Right));
            // 스택 x = 캐릭터 오른쪽 + spacing
            Assert.That(r.EmotionRect.xMin, Is.EqualTo(input.CharacterRect.xMax + input.Spacing).Within(0.01f));
            Assert.That(r.BubbleRect.xMin, Is.EqualTo(r.EmotionRect.xMin).Within(0.01f));
            Assert.That(r.InputRect.xMin, Is.EqualTo(r.EmotionRect.xMin).Within(0.01f));
            // 위에서부터 Emotion → Bubble → Input 순서
            Assert.That(r.EmotionRect.yMin, Is.GreaterThan(r.BubbleRect.yMax - 0.01f));
            Assert.That(r.BubbleRect.yMin, Is.GreaterThan(r.InputRect.yMax - 0.01f));
            // 말풍선이 있으면 기준선(머리 윗선이 없으면 캐릭터 상단) = 말풍선 윗변, 입력창은 그 아래(머리 기준 배치 — SatelliteHeadAnchorTests)
            float bubbleTop = input.CharacterRect.yMax - SatelliteLayoutSolver.BubbleTopBelowLine(input.Spacing);
            Assert.That(r.BubbleRect.yMax, Is.EqualTo(bubbleTop).Within(0.01f));
            Assert.That(r.InputRect.yMax, Is.EqualTo(bubbleTop - input.BubbleSize.y - input.Spacing).Within(0.01f));
        }

        [Test]
        public void Speech_BottomRightCorner_FullyOnScreen()
        {
            var input = BaseInput();
            // 캐릭터가 우측 하단 밖으로 반쯤 나간 상태 ("가슴까지만 보이게")
            input.CharacterRect = new Rect(1800f, -240f, 200f, 480f);
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Left));
            AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion");
            AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble");
            AssertInsideScreen(r.InputRect, input.ScreenSize, "input");
        }

        [Test]
        public void Speech_TopEdge_ClampedDown()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(860f, 900f, 200f, 480f); // 상단 이탈
            var r = SatelliteLayoutSolver.Solve(input);
            AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion");
            AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble");
            AssertInsideScreen(r.InputRect, input.ScreenSize, "input");
        }

        [Test]
        public void Speech_HiddenElements_AreSkippedInStack()
        {
            var input = BaseInput();
            input.EmotionVisible = false;
            var r = SatelliteLayoutSolver.Solve(input);
            // 이모지가 없으면 말풍선이 스택 최상단 — 윗변이 기준선이고 입력창은 바로 아래
            Assert.That(r.BubbleRect.yMax, Is.EqualTo(input.CharacterRect.yMax - SatelliteLayoutSolver.BubbleTopBelowLine(input.Spacing)).Within(0.01f));
            Assert.That(r.InputRect.yMax, Is.EqualTo(r.BubbleRect.yMin - input.Spacing).Within(0.01f));
        }

        [Test]
        public void Speech_LeftSide_ElementsAlignToCharacterEdge()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1400f, 300f, 200f, 480f); // right space 320 < left 1400 → Left
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Left));
            float charEdge = input.CharacterRect.xMin - input.Spacing;
            Assert.That(r.BubbleRect.xMax, Is.EqualTo(charEdge).Within(0.01f));
            Assert.That(r.EmotionRect.xMax, Is.EqualTo(charEdge).Within(0.01f)); // 인접면 정렬
            Assert.That(r.InputRect.xMax, Is.EqualTo(charEdge).Within(0.01f));
        }

        [Test]
        public void Speech_LeftSide_XLowerClamp()
        {
            var input = BaseInput();
            input.ScreenSize = new Vector2(800f, 1080f);
            input.CharacterRect = new Rect(300f, 300f, 300f, 480f); // left=300, right=200 → Left, 스택이 안 들어감
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Left));
            AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble");
            Assert.That(Mathf.Min(r.BubbleRect.xMin, Mathf.Min(r.EmotionRect.xMin, r.InputRect.xMin)),
                Is.GreaterThanOrEqualTo(input.EdgeMargin - 0.01f)); // 하한 클램프 발동
        }

        [Test]
        public void Icons_OppositeSideOfSpeech_VerticalStack()
        {
            var input = BaseInput();
            var r = SatelliteLayoutSolver.Solve(input); // speech=Right → icons=Left
            Assert.That(r.IconsHorizontal, Is.False);
            Assert.That(r.IconRects.Length, Is.EqualTo(5));
            // 캐릭터 왼쪽에 세로 스택
            Assert.That(r.IconRects[0].xMax,
                Is.EqualTo(input.CharacterRect.xMin - input.Spacing).Within(0.01f));
            for (int i = 1; i < r.IconRects.Length; i++)
                Assert.That(r.IconRects[i].yMax, Is.LessThan(r.IconRects[i - 1].yMin + 0.01f));
            // STATUS는 아이콘 스택 위
            Assert.That(r.StatusRect.yMin, Is.GreaterThan(r.IconRects[0].yMax - 0.01f));
            Assert.That(r.IconRects[0].yMax, Is.EqualTo(r.StatusRect.yMin - input.Spacing).Within(0.01f));
        }

        [Test]
        public void Icons_SpeechLeft_IconsRightVerticalStack()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1400f, 300f, 200f, 480f); // speech=Left → icons=Right
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.IconsHorizontal, Is.False);
            Assert.That(r.IconRects[0].xMin,
                Is.EqualTo(input.CharacterRect.xMax + input.Spacing).Within(0.01f));
        }

        [Test]
        public void Icons_NoSideSpace_SwitchesHorizontal()
        {
            var input = BaseInput();
            // 캐릭터가 왼쪽 벽에 붙음 → speech=Right, icons=Left인데 왼쪽 공간 없음
            input.CharacterRect = new Rect(0f, 300f, 200f, 480f);
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.IconsHorizontal, Is.True);
            for (int i = 0; i < r.IconRects.Length; i++)
                AssertInsideScreen(r.IconRects[i], input.ScreenSize, "icon" + i);
            AssertInsideScreen(r.StatusRect, input.ScreenSize, "status");
        }

        [Test]
        public void Icons_AllRectsInsideScreen_AtEveryCorner()
        {
            var corners = new[]
            {
                new Rect(-100f, -240f, 200f, 480f),
                new Rect(1820f, -240f, 200f, 480f),
                new Rect(-100f, 840f, 200f, 480f),
                new Rect(1820f, 840f, 200f, 480f),
            };
            foreach (var c in corners)
            {
                var input = BaseInput();
                input.CharacterRect = c;
                var r = SatelliteLayoutSolver.Solve(input);
                for (int i = 0; i < r.IconRects.Length; i++)
                    AssertInsideScreen(r.IconRects[i], input.ScreenSize, "icon" + i + " at " + c);
                AssertInsideScreen(r.StatusRect, input.ScreenSize, "status at " + c);
                AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble at " + c);
                AssertInsideScreen(r.InputRect, input.ScreenSize, "input at " + c);
                AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion at " + c);

                var speechRects = new[] { r.BubbleRect, r.InputRect, r.EmotionRect };
                for (int i = 0; i < r.IconRects.Length; i++)
                    foreach (var s in speechRects)
                        Assert.That(r.IconRects[i].Overlaps(s), Is.False,
                            "icon" + i + " overlaps speech at " + c);
            }
        }

        [Test]
        public void Solve_WithIconBuffer_ReusesArray()
        {
            var input = BaseInput();
            var buffer = new Rect[5];
            var r = SatelliteLayoutSolver.Solve(input, buffer);
            Assert.That(ReferenceEquals(r.IconRects, buffer), Is.True);
            // 버퍼 길이가 다르면 새로 할당
            var wrong = new Rect[3];
            var r2 = SatelliteLayoutSolver.Solve(input, wrong);
            Assert.That(ReferenceEquals(r2.IconRects, wrong), Is.False);
            Assert.That(r2.IconRects.Length, Is.EqualTo(5));
        }
    }
}
