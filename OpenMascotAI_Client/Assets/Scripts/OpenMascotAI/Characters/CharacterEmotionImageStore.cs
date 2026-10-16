// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterEmotionImageStore.cs
// 캐릭터 폴더 emotion/<slot>.<ext>에 감정 이미지 파일을 복사(지정)·삭제(초기화)하는 순수 파일 IO.
// 설정창 감정 이미지 카드(EmotionImageCardController)가 부르고, 결과 relPath는 CharacterManifest.SetEmotionImage에 기록된다.
// EN: File store for per-character emotion images under emotion/<slot>.<ext> — copy on assign, delete on reset.
//     Pure IO with bool+error results; driven by the settings window's emotion-image card.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 감정 이미지 파일 저장소(스펙 2026-08-16 §3.3) — 캐릭터 폴더의 emotion/&lt;slot&gt;.&lt;ext&gt; 복사·정리·삭제.
    /// 순수 IO(Unity 오브젝트 무관). 실패는 bool + error로 돌려주고 예외를 UI로 흘리지 않는다.
    /// </summary>
    public static class CharacterEmotionImageStore
    {
        /// <summary>캐릭터 폴더 아래 감정 이미지 하위 폴더 이름.</summary>
        public const string DirName = "emotion";
        /// <summary>지정 가능한 확장자(소문자) — Reset도 이 목록의 파일만 지운다.</summary>
        public static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg" };

        /// <summary>경로의 확장자가 AllowedExtensions에 있는가(대소문자 무관).</summary>
        public static bool IsAllowedExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return Array.IndexOf(AllowedExtensions, ext) >= 0;
        }

        /// <summary>
        /// srcPath를 characterDir/emotion/&lt;slot&gt;&lt;ext&gt;로 복사(덮어쓰기)하고 같은 슬롯의 다른 확장자 잔재를 지운다.
        /// 원본이 이미 대상 자체면 복사를 건너뛴다. relPath = "emotion/&lt;slot&gt;&lt;ext&gt;"('/' 구분자).
        /// </summary>
        public static bool Assign(string characterDir, string slot, string srcPath, out string relPath, out string error)
        {
            relPath = ""; error = "";
            if (!EmotionImageSlots.IsValid(slot)) { error = Loc.F("알 수 없는 감정 칸이에요: {0}", slot); return false; }
            if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath)) { error = Loc.F("파일을 찾을 수 없어요: {0}", srcPath); return false; }
            if (!IsAllowedExtension(srcPath)) { error = Loc.F("PNG/JPG 파일만 쓸 수 있어요: {0}", Path.GetFileName(srcPath)); return false; }

            var ext = Path.GetExtension(srcPath).ToLowerInvariant();
            var dir = Path.Combine(characterDir, DirName);
            var dst = Path.Combine(dir, slot + ext);
            bool same;
            try { same = string.Equals(Path.GetFullPath(srcPath), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { same = false; }
            try
            {
                Directory.CreateDirectory(dir);
                if (!same) File.Copy(srcPath, dst, true);
            }
            catch (Exception e)
            {
                error = Loc.F("복사 실패: {0}", e.Message);
                if (!same) { try { if (File.Exists(dst)) File.Delete(dst); } catch (Exception) { /* 부분 산출물 정리 실패 무시 */ } }
                return false;
            }
            // 같은 슬롯의 다른 확장자 잔재 — 실패해도 지정 자체는 성공(경고만).
            foreach (var other in AllowedExtensions)
            {
                if (other == ext) continue;
                var stale = Path.Combine(dir, slot + other);
                try { if (File.Exists(stale)) File.Delete(stale); }
                catch (Exception e) { Debug.LogWarning($"[EmotionImageStore] 잔재 삭제 실패({stale}): {e.Message}"); }
            }
            relPath = DirName + "/" + slot + ext;
            return true;
        }

        /// <summary>
        /// 저장소가 관리하는 파일(emotion/&lt;slot&gt;.&lt;허용확장자&gt;)만 삭제한다 — 손으로 매핑한 다른 경로·다른 슬롯 파일은 건드리지 않는다.
        /// 실제로 파일을 지웠을 때만 true.
        /// </summary>
        public static bool Reset(string characterDir, string slot, string relPath)
        {
            if (string.IsNullOrEmpty(relPath) || !EmotionImageSlots.IsValid(slot)) return false;
            var norm = CharacterPaths.NormalizeRelative(relPath);
            if (!norm.StartsWith(DirName + "/" + slot + ".", StringComparison.OrdinalIgnoreCase)) return false;
            if (!IsAllowedExtension(norm)) return false;
            if (norm.IndexOf('/', DirName.Length + 1) >= 0) return false;   // emotion/ 바로 아래 파일만
            var emotionDir = Path.Combine(characterDir, DirName);
            var full = Path.Combine(characterDir, norm.Replace('/', Path.DirectorySeparatorChar));
            if (!CharacterPaths.IsInside(emotionDir, full)) return false;
            try
            {
                if (!File.Exists(full)) return false;
                File.Delete(full);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EmotionImageStore] 삭제 실패({full}): {e.Message}");
                return false;
            }
        }
    }
}
