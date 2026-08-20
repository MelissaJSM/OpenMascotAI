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
