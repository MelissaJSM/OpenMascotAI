// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.Emotion.cs — CharacterLoader의 감정 이미지 슬롯 조각(partial).
// 매니페스트 emotionImages 슬롯을 Sprite로 실어 LoadedCharacter.EmotionImages에 넣는다 — "새 것 성공 후 교체".
// 로드 말미(LoadSteps)가 5슬롯을 돌고, 설정 카드가 ReloadEmotionImage로 한 슬롯만 다시 읽는다.
// EN: CharacterLoader partial for emotion-image slots (balloon/chat profile): loads each manifest slot into
//     LoadedCharacter.EmotionImages with replace-only-on-success semantics. Run for all slots at the end of
//     LoadSteps; ReloadEmotionImage refreshes a single slot from the settings card.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>CharacterLoader의 감정 이미지(말풍선·채팅 프로필) 슬롯 로드/교체 부분(partial).</summary>
    public static partial class CharacterLoader
    {
        /// <summary>슬롯의 기존 스프라이트·텍스처를 파괴하고 Owned/사전에서 제거한다(없으면 무시).</summary>
        static void DestroyEmotionImage(LoadedCharacter c, string slot)
        {
            if (!c.EmotionImages.TryGetValue(slot, out var old)) return;
            c.EmotionImages.Remove(slot);
            if (old == null) return;
            var oldTex = old.texture;
            c.Owned.Remove(old); LoadedCharacter.SafeDestroy(old);
            if (oldTex != null) { c.Owned.Remove(oldTex); LoadedCharacter.SafeDestroy(oldTex); }
        }

        /// <summary>
        /// 슬롯 1개 로드 — "새 것 성공 후 교체". 빈 슬롯이면 기존 항목 파괴·제거 후 true(비움은 의도된 제거).
        /// 파일이 있으면 경로 검사·디코드를 먼저 하고, 실패하면 기존 항목을 건드리지 않고 false + diag 1줄.
        /// 성공했을 때만 기존 항목을 파괴하고 새 것으로 바꾼다. 경로 탈출(캐릭터 폴더 밖)은 거부한다(스펙 §3.2).
        /// </summary>
        static bool LoadEmotionImage(LoadedCharacter c, string dir, CharacterManifest m, string slot, List<string> diag)
        {
            var file = m.EmotionImageFor(slot);
            if (string.IsNullOrEmpty(file)) { DestroyEmotionImage(c, slot); return true; }
            var full = SafeFullPath(Path.Combine(dir, file));
            if (!CharacterPaths.IsInside(dir, full)) { diag?.Add(Loc.F("감정 이미지 경로가 캐릭터 폴더 밖({0}): {1}", slot, file)); return false; }
            if (!File.Exists(full)) { diag?.Add(Loc.F("감정 이미지 파일 없음({0}): {1}", slot, file)); return false; }
            if (!CharacterEmotionImageLoader.TryLoad(full, slot, out var tex, out var sprite, out var d)) { diag?.Add(d); return false; }
            DestroyEmotionImage(c, slot);
            c.Owned.Add(tex); c.Owned.Add(sprite);
            c.EmotionImages[slot] = sprite;
            if (!string.IsNullOrEmpty(d)) diag?.Add(d);
            return true;
        }

        /// <summary>
        /// 설정 카드에서 슬롯 변경/비움 시 — 모델 재로드 없이 그 슬롯만 다시 읽는다. 진단은 c.Diagnostics에 쌓지 않고
        /// 반환값으로만 돌려준다(카드가 상태줄에 표시). 빈 슬롯은 항목 제거 후 true.
        /// 새 파일 로드가 실패하면 기존 이미지를 유지한다(비움은 제거).
        /// </summary>
        public static bool ReloadEmotionImage(LoadedCharacter c, string slot, out string diag)
        {
            diag = "";
            if (c == null || c.Entry == null || c.Manifest == null || !EmotionImageSlots.IsValid(slot)) return false;
            var list = new List<string>();
            bool ok = LoadEmotionImage(c, c.Entry.Dir, c.Manifest, slot, list);
            diag = list.Count > 0 ? string.Join(" | ", list) : "";
            return ok;
        }
    }
}
