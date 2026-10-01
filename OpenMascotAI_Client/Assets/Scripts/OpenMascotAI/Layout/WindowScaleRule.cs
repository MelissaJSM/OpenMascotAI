// ──────────────────────────────────────────────────────────────────────────────
// Layout/WindowScaleRule.cs
// 창 배율(보고서 C15)의 "배율 1 전제" 계산 — 설정·로그·매핑 창 루트에 배율 s를 곱하면 화면에 그려지는 크기는 로컬 크기 × s다. 순수 함수(화면 픽셀).
// ① 화면에 들어가는 배율(Fit — 최소 창이 화면을 넘으면 들어가는 만큼만, 1 아래로는 줄이지 않는다) ② 저장 크기 클램프(저장은 배율 1 기준 로컬 단위,
// 화면 상한만 ÷ s) ③ 그립 드래그(화면 px → 로컬 ÷ s) ④ 좌상단 고정 위치(로컬 변화 × s) ⑤ 화면 안 클램프(창 rect = 로컬 × s) ⑥ 나란히 놓기(매핑 창 첫 열기)
// ⑦ 등장 팝 스케일(배율에 곱한다) ⑧ 창 안 이미지를 줄여 남길 화면 배율(캔버스 배율 × 창 배율, 가이드 탭).
// 배율 1에서는 예전 계산(WindowResizeMath·DraggableWindow·WindowAnimator)과 같다 — 기존 사용자 변화 없음. GUI/Window의 DraggableWindow·WindowResizeGrip·
// WindowAnimator가 쓴다(컨텍스트 메뉴 카드는 ContextMenuModel.Place/FitScale).
// EN: Pure math behind the window-scale option (C15): the on-screen scale cap, size clamping in unscaled local units, grip drag
//     conversion, the fixed-top-left shift, on-screen clamping of the scaled rect and the pop-in scale multiplied by the base scale.
//     At scale 1 every function reproduces the previous formula.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>창 배율 계산(화면 픽셀).</summary>
    public static class WindowScaleRule
    {
        /// <summary>배율 값 정화 — NaN·0 이하는 1.</summary>
        static float Safe(float scale) => float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f ? 1f : scale;

        /// <summary>
        /// 창에 실제로 쓸 배율 — 요청 배율로 최소 크기(minLocal, 로컬 단위)의 창조차 화면(가장자리 여백 margin을 뺀)에 안 들어가면 들어가는 만큼만 키운다.
        /// 1 아래로는 줄이지 않는다(100%의 동작 — 최소 크기가 화면보다 크면 넘친다 — 은 예전 그대로). 잘못된 요청(NaN·0 이하)은 1.
        /// </summary>
        public static float Fit(float requested, Vector2 minLocal, Vector2 screen, float margin)
        {
            if (float.IsNaN(requested) || float.IsInfinity(requested) || requested <= 1f) return 1f;
            float cap = requested;
            if (minLocal.x > 0f) cap = Mathf.Min(cap, (screen.x - margin) / minLocal.x);
            if (minLocal.y > 0f) cap = Mathf.Min(cap, (screen.y - margin) / minLocal.y);
            return Mathf.Max(1f, cap);
        }

        /// <summary>
        /// 크기(로컬 단위 — 저장값은 배율 1 기준) 클램프 — 하한은 로컬 최소 크기, 상한은 (화면 − 여백) ÷ 배율. 배율 1이면 WindowResizeMath.Clamp와 같다.
        /// NaN·0 이하는 최소 크기.
        /// </summary>
        public static Vector2 ClampLocalSize(Vector2 size, Vector2 min, Vector2 screen, float margin, float scale)
        {
            float s = Safe(scale);
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0f || size.y <= 0f) return min;
            return new Vector2(
                Mathf.Clamp(size.x, min.x, Mathf.Max(min.x, (screen.x - margin) / s)),
                Mathf.Clamp(size.y, min.y, Mathf.Max(min.y, (screen.y - margin) / s)));
        }

        /// <summary>포인터 이동(화면 px) → 로컬 크기 변화 — ÷ 배율(배율 1.5 창에서 30px 끌면 로컬 20). 잘못된 배율은 1.</summary>
        public static Vector2 LocalDelta(Vector2 screenDelta, float scale) => screenDelta / Safe(scale);

        /// <summary>
        /// 리사이즈 때 좌상단 모서리가 화면에서 그대로 있도록 하는 새 position(화면 px, 임의 pivot) — 로컬 크기 변화 × 배율만큼 옮긴다.
        /// 배율 1이면 WindowResizeMath.PositionForFixedTopLeft와 같다.
        /// </summary>
        public static Vector2 PositionForFixedTopLeft(Vector2 startPos, Vector2 pivot, Vector2 startSize, Vector2 newSize, float scale)
        {
            float s = Safe(scale);
            return WindowResizeMath.PositionForFixedTopLeft(startPos, pivot, startSize * s, newSize * s);
        }

        /// <summary>
        /// pivot 지점(pos, 화면 px)을 창 rect 전체(로컬 크기 × 배율)가 화면 안에 들도록 클램프 — 좌하단 변 pos − size·pivot ≥ 0, 우상단 변
        /// pos + size·(1−pivot) ≤ 화면. 화면이 창보다 작으면 좌하단(min)이 이긴다(DraggableWindow의 예전 규칙).
        /// </summary>
        public static Vector2 ClampPivotToScreen(Vector2 pos, Vector2 localSize, Vector2 pivot, float scale, Vector2 screen)
        {
            var size = localSize * Safe(scale);
            var pivotOffset = new Vector2(size.x * pivot.x, size.y * pivot.y);
            var min = pivotOffset;
            var max = screen - (size - pivotOffset);
            return new Vector2(
                Mathf.Clamp(pos.x, min.x, Mathf.Max(min.x, max.x)),
                Mathf.Clamp(pos.y, min.y, Mathf.Max(min.y, max.y)));
        }

        /// <summary>
        /// 중앙 피벗 창 둘을 가로로 나란히 둘 때 오른쪽 창 중심까지의 거리(화면 px) — 화면에 그려지는 반폭(로컬 폭 × 그 창의 배율 ÷ 2)의 합 + 간격.
        /// 매핑 창 첫 열기(설정창 오른쪽 옆, CharacterCardController)가 쓴다. 배율 1이면 예전 식(왼쪽 폭/2 + 오른쪽 폭/2 + 간격)과 같다.
        /// </summary>
        public static float SideBySideOffset(float leftLocalWidth, float leftScale, float rightLocalWidth, float rightScale, float gap)
            => leftLocalWidth * Safe(leftScale) * 0.5f + rightLocalWidth * Safe(rightScale) * 0.5f + gap;

        /// <summary>
        /// 창 안 내용이 화면에 그려지는 배율 — 캔버스 배율 × 창 배율(잘못된 값은 각각 1). 창 안 이미지를 화면 픽셀 크기로 줄여 남길 때
        /// (설정창 가이드 탭 GuideDocument) 쓴다 — 창 배율을 빼면 150%에서 작은 텍스처를 늘려 그려 흐려진다.
        /// </summary>
        public static float ContentScale(float canvasScale, float windowScale) => Safe(canvasScale) * Safe(windowScale);

        /// <summary>등장·퇴장 팝 스케일 — 진행도 k(0 = 숨김, 1 = 표시)의 Lerp(popMin, 1, k)에 창 배율을 곱한다(덮어쓰면 열 때마다 100%로 튄다).</summary>
        public static float PopScale(float k, float popMin, float baseScale) => Mathf.Lerp(popMin, 1f, k) * Safe(baseScale);
    }
}
