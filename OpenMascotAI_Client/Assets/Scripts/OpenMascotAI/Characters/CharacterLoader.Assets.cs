using System;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Core;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>CharacterLoader의 파일 읽기·moc3 검사·경로 정규화 부분(partial).</summary>
    public static partial class CharacterLoader
    {
        static object LoadAsset(Type type, string path, Dictionary<string, Texture2D> textures, string mocFull, byte[] mocBytes)
        {
            var full = SafeFullPath(path);
            // 예외는 바깥 try/catch가 "모델 생성 실패"로 바꾼다.
            if (type == typeof(string)) return File.Exists(full) ? File.ReadAllText(full) : null;
            if (type == typeof(byte[]))
            {
                // moc3는 형식 검사 때 이미 읽었다 — 다시 읽지 않는다.
                if (string.Equals(full, mocFull, StringComparison.OrdinalIgnoreCase)) return mocBytes;
                return File.Exists(full) ? File.ReadAllBytes(full) : null;
            }
            if (type == typeof(Texture2D)) return textures.TryGetValue(full, out var t) ? t : null;
            return null;
        }

        /// <summary>파일 읽기 — 잠김·권한·경로 문제를 전부 실패 사유 문자열로 바꾼다.</summary>
        static bool TryReadAllBytes(string path, out byte[] bytes, out string error)
        {
            bytes = null; error = "";
            try { bytes = File.ReadAllBytes(path); return true; }
            catch (Exception e) { error = e.Message; return false; }
        }

        /// <summary>moc3 형식 검사(손상·미지원 버전). 네이티브 호출이므로 예외까지 실패로 처리한다.</summary>
        static bool HasMocConsistency(byte[] moc)
        {
            if (moc == null || moc.Length < 64) return false;   // moc3 헤더보다 짧으면 볼 것도 없다
            try { return CubismMoc.HasMocConsistency(moc); }
            catch (Exception) { return false; }
        }

        /// <summary>Path.GetFullPath는 비정상 경로에서 던진다 — 실패 시 원본을 그대로 쓴다.</summary>
        static string SafeFullPath(string path)
        {
            try { return Path.GetFullPath(path); }
            catch (Exception) { return path; }
        }
    }
}
