using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>
    /// 감정 카드 테두리 색(스펙 2026-09-16 §4.2). 색 값은 갖지 않고 UiTheme 토큰만 고른다 —
    /// 디자인 토큰 단일 출처 유지. 미지 슬롯은 평상(Idle)으로 떨어진다.
    /// </summary>
    public static class EmotionCardPalette
    {
        public static Color BorderFor(string slot)
        {
            switch (slot)
            {
                case EmotionImageSlots.Happy:   return UiTheme.EmotionHappy;
                case EmotionImageSlots.Sad:     return UiTheme.EmotionSad;
                case EmotionImageSlots.Angry:   return UiTheme.EmotionAngry;
                case EmotionImageSlots.Loading: return UiTheme.EmotionLoading;
                default:                        return UiTheme.EmotionIdle;   // Idle · 빈 값 · 미지 슬롯
            }
        }
    }
}
