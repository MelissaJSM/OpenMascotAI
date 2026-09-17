// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterEmotionImageLoader.cs
// 감정 이미지(말풍선·채팅 프로필) 파일 1장을 Texture2D + Sprite로 디코드한다. 알파 팽창·품질 옵션 없음(UI 전용 소형 이미지).
// CharacterLoader.Emotion(로드·슬롯 재로드)과 감정 이미지 카드(EmotionImageCardController 미리보기)가 부른다.
// EN: Decodes one emotion-image file (balloon/chat profile) into a Texture2D + Sprite. No alpha dilation or
//     quality policy — UI-only. Used by CharacterLoader.Emotion and the emotion-image settings card.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 감정 이미지 파일 → Texture2D → Sprite(스펙 2026-08-16 §3.4). 알파 팽창은 하지 않는다 —
    /// UI Image는 Cubism 셰이더가 아니라 흰 테두리 함정과 무관. TextureQuality 옵션도 적용하지 않는다(소형·UI 전용).
    /// </summary>
    public static class CharacterEmotionImageLoader
    {
        /// <summary>한 변이 이 값을 넘으면 로드는 하되 진단 경고 1줄.</summary>
        public const int WarnSize = 4096;

        /// <summary>
        /// 파일을 읽어 Texture2D(RGBA32, 밉 없음, Clamp/Bilinear)와 그 전체를 덮는 Sprite(피벗 중앙, 100ppu)를 만든다.
        /// 실패하면 false + diag(사유), 텍스처는 남기지 않는다. 성공해도 한 변이 WarnSize를 넘으면 diag에 경고 1줄. 소유권은 호출자(LoadedCharacter.Owned).
        /// </summary>
        public static bool TryLoad(string fullPath, string slot, out Texture2D texture, out Sprite sprite, out string diag)
        {
            texture = null; sprite = null; diag = "";
            byte[] bytes;
            try { bytes = File.ReadAllBytes(fullPath); }
            catch (Exception e) { diag = Loc.F("감정 이미지 읽기 실패({0}): {1}", slot, e.Message); return false; }
            if (bytes == null || bytes.Length == 0) { diag = Loc.F("감정 이미지가 비어 있음({0}): {1}", slot, Path.GetFileName(fullPath)); return false; }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok;
            try { ok = tex.LoadImage(bytes, true); }
            catch (Exception) { ok = false; }
            if (!ok)
            {
                LoadedCharacter.SafeDestroy(tex);
                diag = Loc.F("감정 이미지 디코드 실패({0}): {1}", slot, Path.GetFileName(fullPath));
                return false;
            }
            tex.name = "EmotionImage_" + slot;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = tex.name;
            texture = tex; sprite = sp;
            if (tex.width > WarnSize || tex.height > WarnSize)
                diag = Loc.F("감정 이미지가 큼({0}): {1}x{2} — {3} 이하 권장", slot, tex.width, tex.height, WarnSize);
            return true;
        }
    }
}
