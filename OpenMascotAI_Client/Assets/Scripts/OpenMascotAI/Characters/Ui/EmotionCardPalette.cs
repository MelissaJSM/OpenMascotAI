// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/EmotionCardPalette.cs
// 감정 이미지 카드(말풍선 옆 감정 카드)의 테두리 색을 감정 슬롯 → UiTheme 토큰으로 고르는 순수 대응표. ThinkBalloonView가 카드를 칠할 때 부른다.
// EN: Maps an emotion slot to the UiTheme border color token for the emotion card; called by ThinkBalloonView. Pure lookup, no color literals.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>감정 슬롯(EmotionImageSlots.*) → 테두리 색. null·빈 값·미지 슬롯은 평상색.</summary>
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
