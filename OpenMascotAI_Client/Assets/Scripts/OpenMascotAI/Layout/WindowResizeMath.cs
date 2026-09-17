// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowResizeMath.cs
// 창 리사이즈 계산 — 크기 클램프·그립 드래그 → 크기·좌상단 고정 위치 보정. 순수 함수(스크린 픽셀).
// GUI/Window/WindowResizeGrip(드래그)·DraggableWindow(복원·클램프)가 쓴다.
// EN: Pure resize math — size clamping, drag delta → size, and the position that keeps the top-left corner
//     fixed for any pivot. Used by WindowResizeGrip and DraggableWindow.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>창 리사이즈 크기 계산 (스크린 픽셀).</summary>
    public static class WindowResizeMath
    {
        /// <summary>화면 클램프 시 우측/하단에 남길 여백(px) — 그립·DraggableWindow 공용 상수.</summary>
        public const float ScreenEdgeMargin = 40f;

        /// <summary>크기를 [min, 화면 - margin]으로 자른다. NaN·0 이하는 min으로.</summary>
        public static Vector2 Clamp(Vector2 size, Vector2 min, Vector2 screen, float margin)
        {
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0f || size.y <= 0f)
                return min;
            return new Vector2(
                Mathf.Clamp(size.x, min.x, Mathf.Max(min.x, screen.x - margin)),
                Mathf.Clamp(size.y, min.y, Mathf.Max(min.y, screen.y - margin)));
        }

        /// <summary>우하단 그립 기준: 우측(+x)·아래(-y) 드래그가 확대.</summary>
        public static Vector2 SizeFromDrag(Vector2 startSize, Vector2 pointerDelta)
        {
            return new Vector2(startSize.x + pointerDelta.x, startSize.y - pointerDelta.y);
        }

        /// <summary>리사이즈 시 좌상단 모서리가 고정되도록 하는 새 position (임의 pivot 대응).
        /// topLeft.x = pos.x - pivot.x*w, top.y = pos.y + (1-pivot.y)*h 불변 유지.</summary>
        public static Vector2 PositionForFixedTopLeft(Vector2 startPos, Vector2 pivot,
            Vector2 startSize, Vector2 newSize)
        {
            return new Vector2(
                startPos.x + pivot.x * (newSize.x - startSize.x),
                startPos.y - (1f - pivot.y) * (newSize.y - startSize.y));
        }
    }
}
