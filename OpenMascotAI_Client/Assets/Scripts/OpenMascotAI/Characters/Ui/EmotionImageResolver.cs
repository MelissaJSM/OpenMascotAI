// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/EmotionImageResolver.cs
// 감정 슬롯에 보여줄 스프라이트 결정(순수): 캐릭터 폴더의 슬롯 이미지가 있으면 그것, 없으면 앱 내장 스프라이트 폴백.
// 말풍선(EmotialController.Card)·채팅 프로필(LogController.Rows)·설정 카드 썸네일(EmotionImageCardController)이 부른다.
// EN: Resolves the sprite for an emotion slot — the character's own slot image if present, else the built-in fallback list.
//     Single source used by the think balloon, chat log rows, and the settings card thumbnails.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>
    /// 감정 이미지 결정(스펙 2026-08-16 §4.1): 현재 캐릭터의 슬롯 이미지 → 없으면 내장 리스트(LogController.emotionSprite,
    /// EmotionImageSlots.All 순서)의 같은 슬롯. 말풍선·채팅 프로필·설정 카드 썸네일이 전부 이것 하나를 쓴다.
    /// </summary>
    public static class EmotionImageResolver
    {
        /// <summary>슬롯의 스프라이트 — 캐릭터 이미지(살아 있는 것만) → 내장 목록(EmotionImageSlots.BuiltInIndex 순번) → null(빈 슬롯·범위 밖).</summary>
        public static Sprite Resolve(LoadedCharacter character, IReadOnlyList<Sprite> builtIn, string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            // 파괴된 스프라이트는 Unity의 == 오버로드가 null로 본다 → 폴백.
            if (character != null && character.EmotionImages.TryGetValue(slot, out var custom) && custom != null) return custom;
            int i = EmotionImageSlots.BuiltInIndex(slot);
            if (builtIn == null || i < 0 || i >= builtIn.Count) return null;
            return builtIn[i];
        }
    }
}
