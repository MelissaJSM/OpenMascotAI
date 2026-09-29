// ──────────────────────────────────────────────────────────────────────────────
// Layout/ScrollRevealMath.cs
// 세로 스크롤 목록에서 방금 펼친 항목(확인 카드 등)이 화면에 다 들어오게 하는 최소 스크롤 계산 — 순수 함수.
// GUI/Widgets/InlineConfirmCard.Reveal이 ScrollRect 값으로 바꿔 쓴다.
// EN: Pure math for scrolling a vertical list just enough to reveal an item (e.g. an inline confirm card).
//     Converted to ScrollRect values by GUI/Widgets/InlineConfirmCard.Reveal.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 세로 스크롤 계산. 거리는 전부 **콘텐츠 위 끝에서 잰 값**(아래로 갈수록 커짐)이고,
    /// offset은 지금 보이는 창의 위 끝이 콘텐츠 위 끝에서 떨어진 거리다(0 = 맨 위).
    /// ScrollRect.verticalNormalizedPosition은 1이 맨 위라서 <see cref="ToNormalized"/>/<see cref="FromNormalized"/>로 바꾼다.
    /// </summary>
    public static class ScrollRevealMath
    {
        /// <summary>
        /// 대상 구간 [top, bottom]이 다 보이도록 최소한만 움직인 새 offset. 이미 보이면 그대로,
        /// 아래로 잘리면 아래 끝을 창 아래에 맞추고, 위로 잘리거나 대상이 창보다 크면 위 끝을 창 위에 맞춘다.
        /// 결과는 스크롤 범위 [0, contentHeight − viewHeight] 안으로 자른다.
        /// </summary>
        public static float RevealOffset(float offset, float viewHeight, float contentHeight, float top, float bottom)
        {
            float o = offset;
            if (bottom > o + viewHeight) o = bottom - viewHeight;   // 아래로 잘림 → 아래 끝을 창 아래에
            if (top < o) o = top;                                     // 위로 잘림(또는 창보다 큼) → 위 끝을 창 위에
            return Clamp(o, 0f, ScrollRange(viewHeight, contentHeight));
        }

        /// <summary>offset → ScrollRect.verticalNormalizedPosition(1 = 맨 위). 스크롤할 범위가 없으면 1.</summary>
        public static float ToNormalized(float offset, float viewHeight, float contentHeight)
        {
            float range = ScrollRange(viewHeight, contentHeight);
            return range <= 0f ? 1f : 1f - Clamp(offset / range, 0f, 1f);
        }

        /// <summary>ScrollRect.verticalNormalizedPosition → offset. 스크롤할 범위가 없으면 0.</summary>
        public static float FromNormalized(float normalized, float viewHeight, float contentHeight)
        {
            float range = ScrollRange(viewHeight, contentHeight);
            return range <= 0f ? 0f : (1f - Clamp(normalized, 0f, 1f)) * range;
        }

        /// <summary>움직일 수 있는 거리 = 콘텐츠 높이 − 창 높이(음수면 0).</summary>
        static float ScrollRange(float viewHeight, float contentHeight) => Math.Max(0f, contentHeight - viewHeight);

        /// <summary>v를 [min, max]로 자른다.</summary>
        static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
