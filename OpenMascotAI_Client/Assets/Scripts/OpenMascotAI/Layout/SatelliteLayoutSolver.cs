// ──────────────────────────────────────────────────────────────────────────────
// Layout/SatelliteLayoutSolver.cs
// 위성 UI(감정 카드·말풍선·입력창 스택, 아이콘 열, 상태등) 배치 계산 — 상태 없는 순수 함수.
// GUI/Satellite/SatelliteLayoutEngine이 LayoutInput이 바뀐 프레임에 Solve를 부른다. 타입은 LayoutTypes.cs.
// EN: Stateless solver placing the satellite UI around the character (speech stack on one side, icon
//     column on the other, status lights) with hysteresis against flicker. Called by SatelliteLayoutEngine
//     whenever LayoutInput changes; EditMode-tested.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>위성 UI 배치 계산. 상태 없는 순수 함수 집합.</summary>
    public static class SatelliteLayoutSolver
    {
        /// <summary>위성 사이 기본 간격(px, uiScale 적용 전). SatelliteLayoutEngine.Spacing의 초기값이자
        /// 감정 카드 꼬리 높이(ThinkBalloonGeometry.TailHeight)의 근거 — 리터럴은 여기 하나뿐이다.</summary>
        public const float DefaultSpacing = 8f;

        /// <summary>
        /// 감정 카드 꼬리가 머리 윗선보다 이만큼 아래를 가리키게 스택을 내린다(px) — 꼬리가 머리 위 허공이 아니라 머리를 가리키게(2026-10-08).
        /// 머리 높이는 이 화면에서 80px 이상이라 24px이면 어느 캐릭터든 머리 안쪽이다.
        /// </summary>
        public const float CardTailBelowHeadTop = 24f;

        /// <summary>
        /// 말풍선이 뜰 때 말풍선 윗변이 기준선보다 내려가는 거리 — 그 위에 감정 카드를 올리면 카드 꼬리(카드 아랫변 + TailBottomOffset)가
        /// 기준선 - <see cref="CardTailBelowHeadTop"/>에 온다. 카드가 없을 때도 같은 자리라 카드가 뜨고 져도 말풍선은 움직이지 않는다.
        /// </summary>
        public static float BubbleTopBelowLine(float spacing) => ThinkBalloonGeometry.TailBottomOffset + spacing + CardTailBelowHeadTop;

        /// <summary>직전 방향을 뒤집으려면 반대쪽 공간이 이 배율 이상 넓어야 한다.</summary>
        public const float HysteresisRatio = 1.5f;

        /// <summary>말풍선 스택을 놓을 쪽. 첫 프레임은 넓은 쪽, 이후엔 반대쪽이 HysteresisRatio배 넓어져야 뒤집는다(경계에서 떨림 방지).</summary>
        public static HorizontalSide DecideSpeechSide(in LayoutInput input)
        {
            float leftSpace = Mathf.Max(0f, input.CharacterRect.xMin);
            float rightSpace = Mathf.Max(0f, input.ScreenSize.x - input.CharacterRect.xMax);

            if (!input.HasPreviousSide)
                return rightSpace >= leftSpace ? HorizontalSide.Right : HorizontalSide.Left;

            if (input.PreviousSpeechSide == HorizontalSide.Right)
                return leftSpace > rightSpace * HysteresisRatio
                    ? HorizontalSide.Left : HorizontalSide.Right;

            return rightSpace > leftSpace * HysteresisRatio
                ? HorizontalSide.Right : HorizontalSide.Left;
        }

        /// <summary>버퍼 없이 배치(아이콘 배열을 새로 할당).</summary>
        public static LayoutResult Solve(in LayoutInput input)
        {
            return Solve(input, null);
        }

        /// <summary>iconBuffer 길이가 IconCount와 일치하면 재사용(무할당). 아니면 새로 할당.</summary>
        public static LayoutResult Solve(in LayoutInput input, Rect[] iconBuffer)
        {
            var side = DecideSpeechSide(input);
            var result = new LayoutResult { SpeechSide = side };
            PlaceSpeechCluster(input, side, ref result);
            PlaceIcons(input, side, iconBuffer, ref result);
            return result;
        }

        /// <summary>
        /// 말풍선 스택(위에서부터 감정 카드 → 말풍선 → 입력창) 배치 — 머리 기준(2026-10-06), 말풍선 따라 내려가는 입력창(2026-10-08).
        /// 세로: 기준선 = 머리 윗선(없거나 믿기 어려우면 캐릭터 사각형 윗변).
        ///   - 말풍선이 없으면 입력창 윗변을 기준선에 맞추고 감정 카드는 그 위에 둔다(입력창만 있을 때는 머리 옆 위쪽).
        ///   - 말풍선이 뜨면 말풍선을 얼굴 옆으로 내리고(윗변 = 기준선 - BubbleTopBelowLine — 위에 얹힌 감정 카드의 꼬리가 머리를 가리키는 높이),
        ///     입력창은 말풍선 아래로 함께 내려간다(카드는 말풍선 위).
        ///     입력창 윗변을 기준선에 고정하고 말풍선을 그 위로 쌓던 때는 말풍선이 머리보다 위에 떠서 캐릭터 대각선 위로 보였다(2026-10-08 제보).
        ///   화면 밖으로 나가면 스택을 통째로 안으로 민다.
        /// 가로: 스택이 차지하는 높이 구간의 실루엣 바로 옆 — 캐릭터 전체 사각형 옆에 두면 트윈테일·망토처럼 아래가 넓은 캐릭터에서
        /// 머리 옆 UI가 그 폭만큼 멀어진다. 실루엣이 없거나 그 구간에 걸치는 부분이 없으면 캐릭터 사각형 옆.
        /// 가시성 false인 요소의 Rect는 기본값(무효)으로 남는다 — 소비자는 배치 결과를 쓰기 전에
        /// 해당 가시성 플래그(EmotionVisible/BubbleVisible/InputVisible)를 먼저 확인해야 한다.
        /// </summary>
        static void PlaceSpeechCluster(in LayoutInput input, HorizontalSide side, ref LayoutResult result)
        {
            float stackWidth = 0f;
            float stackHeight = 0f;
            if (input.EmotionVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.EmotionSize.x);
                stackHeight += input.EmotionSize.y + input.Spacing;
            }
            if (input.BubbleVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.BubbleSize.x);
                stackHeight += input.BubbleSize.y + input.Spacing;
            }
            if (input.InputVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.InputSize.x);
                stackHeight += input.InputSize.y + input.Spacing;
            }
            if (stackHeight > 0f) stackHeight -= input.Spacing;

            // 기준선에 말풍선 윗변(말풍선이 있을 때) 또는 입력창 윗변이 오도록 스택 윗변을 정한다.
            // 머리 윗선이 캐릭터 사각형의 아래 절반에 있으면 믿지 않는다 — 얼굴 추정이 빗나간 2D 모델이나 눕힌 3D(시야각)에서
            // 입력창이 몸 한가운데 높이에 매달리느니 사각형 윗변이 낫다.
            bool headTopUsable = input.HasHeadTop && input.HeadTopY >= input.CharacterRect.center.y;
            float line = headTopUsable ? input.HeadTopY : input.CharacterRect.yMax;
            float wantedTop = input.BubbleVisible
                ? line - BubbleTopBelowLine(input.Spacing) + (input.EmotionVisible ? input.EmotionSize.y + input.Spacing : 0f)   // 카드 꼬리가 머리를 가리키는 높이
                : line - (input.InputVisible ? input.InputSize.y : 0f) + stackHeight;       // 입력창 윗변 = 기준선(없으면 맨 아래 요소의 아랫변)
            // 스택이 화면보다 클 때도 "스택 상단 가시 우선"으로 결정론화.
            float top = Mathf.Min(
                Mathf.Max(wantedTop, input.EdgeMargin + stackHeight),
                input.ScreenSize.y - input.EdgeMargin);

            // 캐릭터에 붙는 면: 스택 높이 구간 [top - stackHeight, top]의 실루엣 끝(화면 밖으로 밀려 내려온 뒤의 구간으로 잰다).
            float nearLeft = input.CharacterRect.xMin, nearRight = input.CharacterRect.xMax;
            if (input.Silhouette != null && input.SilhouetteScale > 0f
                && input.Silhouette.TryExtent(
                    (top - stackHeight - input.SilhouetteOrigin.y) / input.SilhouetteScale,
                    (top - input.SilhouetteOrigin.y) / input.SilhouetteScale,
                    out float profileMin, out float profileMax))
            {
                nearLeft = input.SilhouetteOrigin.x + profileMin * input.SilhouetteScale;
                nearRight = input.SilhouetteOrigin.x + profileMax * input.SilhouetteScale;
            }

            float x = side == HorizontalSide.Right
                ? nearRight + input.Spacing
                : nearLeft - input.Spacing - stackWidth;
            x = Mathf.Clamp(x, input.EdgeMargin,
                Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - stackWidth));

            // Right면 스택 xMin 정렬(캐릭터에서 먼 면), Left면 캐릭터 인접면(우측 끝) 정렬.
            float ElemX(float elementWidth) =>
                side == HorizontalSide.Right ? x : x + stackWidth - elementWidth;

            float y = top;
            if (input.EmotionVisible)
            {
                y -= input.EmotionSize.y;
                result.EmotionRect = new Rect(ElemX(input.EmotionSize.x), y, input.EmotionSize.x, input.EmotionSize.y);
                y -= input.Spacing;
            }
            if (input.BubbleVisible)
            {
                y -= input.BubbleSize.y;
                result.BubbleRect = new Rect(ElemX(input.BubbleSize.x), y, input.BubbleSize.x, input.BubbleSize.y);
                y -= input.Spacing;
            }
            if (input.InputVisible)
            {
                y -= input.InputSize.y;
                result.InputRect = new Rect(ElemX(input.InputSize.x), y, input.InputSize.x, input.InputSize.y);
            }
        }

        /// <summary>아이콘 열과 상태등 배치. 말풍선 반대쪽에 세로 스택이 기본이고, 그쪽 옆 공간이 한 칸도 안 되면
        /// 캐릭터(∪ 말풍선 스택) 위/아래 가로 일렬로 전환한다(복귀는 +20px 여유로 히스테리시스). 상태등은 스택 위/행 옆에 붙는다.</summary>
        static void PlaceIcons(in LayoutInput input, HorizontalSide speechSide,
            Rect[] iconBuffer, ref LayoutResult result)
        {
            int n = Mathf.Max(0, input.IconCount);
            result.IconRects = iconBuffer != null && iconBuffer.Length == n
                ? iconBuffer : new Rect[n];
            if (n == 0)
            {
                // 아이콘 없음 — 상태등만 좌하단 플레이스홀더 (현재 호출 경로 없음)
                result.StatusRect = new Rect(input.EdgeMargin, input.EdgeMargin,
                    input.StatusSize.x, input.StatusSize.y);
                return;
            }

            float cellW = input.IconCellSize.x;
            float cellH = input.IconCellSize.y;
            var iconSide = speechSide == HorizontalSide.Right
                ? HorizontalSide.Left : HorizontalSide.Right;

            float sideSpace = iconSide == HorizontalSide.Left
                ? input.CharacterRect.xMin
                : input.ScreenSize.x - input.CharacterRect.xMax;
            // 세로 스택에 필요한 최소 옆 공간 = 아이콘 한 칸 + 간격 + 가장자리 여백
            float threshold = cellW + input.Spacing + input.EdgeMargin;
            bool horizontal;
            if (input.HasPreviousIconsHorizontal && input.PreviousIconsHorizontal)
                horizontal = sideSpace < threshold + 20f; // 복귀는 +20px 여유 필요
            else
                horizontal = sideSpace < threshold;
            result.IconsHorizontal = horizontal;

            if (!horizontal)
            {
                float stackHeight = input.StatusSize.y + input.Spacing
                    + n * cellH + (n - 1) * input.Spacing;
                float x = iconSide == HorizontalSide.Left
                    ? input.CharacterRect.xMin - input.Spacing - cellW
                    : input.CharacterRect.xMax + input.Spacing;
                x = Mathf.Clamp(x, input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - cellW));
                float top = Mathf.Min(
                    Mathf.Max(input.CharacterRect.yMax, input.EdgeMargin + stackHeight),
                    input.ScreenSize.y - input.EdgeMargin);

                float statusX = Mathf.Clamp(x, input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - input.StatusSize.x));
                result.StatusRect = new Rect(statusX, top - input.StatusSize.y,
                    input.StatusSize.x, input.StatusSize.y);

                float y = top - input.StatusSize.y - input.Spacing;
                for (int i = 0; i < n; i++)
                {
                    y -= cellH;
                    result.IconRects[i] = new Rect(x, y, cellW, cellH);
                    y -= input.Spacing;
                }
            }
            else
            {
                // 행 앵커는 캐릭터가 아니라 "캐릭터 ∪ 가시 SPEECH 요소"의 상/하단 — 겹침 방지.
                float clusterTop = input.CharacterRect.yMax;
                float clusterBottom = input.CharacterRect.yMin;
                if (input.EmotionVisible)
                {
                    clusterTop = Mathf.Max(clusterTop, result.EmotionRect.yMax);
                    clusterBottom = Mathf.Min(clusterBottom, result.EmotionRect.yMin);
                }
                if (input.BubbleVisible)
                {
                    clusterTop = Mathf.Max(clusterTop, result.BubbleRect.yMax);
                    clusterBottom = Mathf.Min(clusterBottom, result.BubbleRect.yMin);
                }
                if (input.InputVisible)
                {
                    clusterTop = Mathf.Max(clusterTop, result.InputRect.yMax);
                    clusterBottom = Mathf.Min(clusterBottom, result.InputRect.yMin);
                }

                float rowWidth = n * cellW + (n - 1) * input.Spacing;
                float x0 = Mathf.Clamp(input.CharacterRect.center.x - rowWidth / 2f,
                    input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - rowWidth));

                // 위쪽에 아이콘 행 + 상태등이 들어갈 자리가 있으면 위, 아니면 아래
                bool above = input.ScreenSize.y - clusterTop
                    >= cellH + input.StatusSize.y + 2f * input.Spacing + input.EdgeMargin;
                float rowY = above
                    ? Mathf.Min(clusterTop + input.Spacing,
                        input.ScreenSize.y - input.EdgeMargin - cellH)
                    : Mathf.Max(clusterBottom - input.Spacing - cellH, input.EdgeMargin);
                rowY = Mathf.Clamp(rowY, input.EdgeMargin,
                    input.ScreenSize.y - input.EdgeMargin - cellH);

                for (int i = 0; i < n; i++)
                    result.IconRects[i] = new Rect(x0 + i * (cellW + input.Spacing), rowY, cellW, cellH);

                float statusY = above
                    ? rowY + cellH + input.Spacing
                    : rowY - input.Spacing - input.StatusSize.y;
                statusY = Mathf.Clamp(statusY, input.EdgeMargin,
                    input.ScreenSize.y - input.EdgeMargin - input.StatusSize.y);
                float statusX2 = Mathf.Clamp(x0, input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - input.StatusSize.x));
                result.StatusRect = new Rect(statusX2, statusY, input.StatusSize.x, input.StatusSize.y);
            }
        }
    }
}
