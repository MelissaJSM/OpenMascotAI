// ──────────────────────────────────────────────────────────────────────────────
// Layout/HoverHintPlacement.cs
// 풍선 도움말 자리(순수, 스펙 2026-10-16 character-app-ui §5-1) — 대상 바로 아래(자리가 없으면 위)에, 판(풍선을 그리는 창) 안에 머물게 둔다.
// 좌표는 판의 로컬 좌표(y가 위로 커지는 UI 좌표)의 사각형이다. 화면 부품은 GUI/Widgets/HoverHint, 지연은 Layout/HoverDelay(상태등 풍선과 같다).
// EN: Pure placement for the hover hint: below the target (above when there is no room), clamped inside the layer rect.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>풍선 도움말 자리 계산(순수, EditMode HoverHintPlacementTests).</summary>
    public static class HoverHintPlacement
    {
        /// <summary>대상과 풍선 사이 간격(px).</summary>
        public const float Gap = 6f;

        /// <summary>
        /// 풍선의 왼쪽 아래 모서리(판 로컬 좌표). target·layer는 같은 좌표계의 사각형(y 위가 큼), tipSize는 풍선 크기.
        /// 왼쪽 끝은 대상 왼쪽에 맞추고 판 오른쪽을 넘으면 왼쪽으로 민다. 세로는 대상 아래 → 자리가 없으면 대상 위 → 그래도 넘치면 판 안으로 자른다.
        /// 풍선이 판보다 크면 판의 왼쪽·아래에 붙인다.
        /// </summary>
        public static Vector2 Place(Rect target, Vector2 tipSize, Rect layer, float gap = Gap)
        {
            float x = target.xMin;
            if (x + tipSize.x > layer.xMax) x = layer.xMax - tipSize.x;
            if (x < layer.xMin) x = layer.xMin;
            float below = target.yMin - gap - tipSize.y;
            float y = below >= layer.yMin ? below : target.yMax + gap;
            if (y + tipSize.y > layer.yMax) y = layer.yMax - tipSize.y;
            if (y < layer.yMin) y = layer.yMin;
            return new Vector2(x, y);
        }
    }
}
