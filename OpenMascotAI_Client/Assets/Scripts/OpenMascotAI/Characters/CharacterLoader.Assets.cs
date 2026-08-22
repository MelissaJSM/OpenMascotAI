using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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

        // ── 파일 프리패치(워커 병렬 읽기) ──────────────────────────────────────────
        // moc3·텍스처 PNG는 메인 스레드에서 한 장씩 ReadAllBytes 하던 것을, 경로를 먼저 모아 워커(Task.Run)에서
        // 동시에 읽어 두고 메인은 형식 검사·디코드만 한다. 동기 경로(TryLoadSync, 기동)는 Take에서 블로킹 대기,
        // 코루틴 경로(LoadAsync)는 IsPrefetchReady로 프레임을 넘기며 기다린다. dict에 없으면 직접 읽기로 폴백.

        /// <summary>경로 목록 → 경로별 읽기 Task(중복 경로는 한 번만). 예외는 Task에 담겨 TryTakePrefetched에서 사유 문자열이 된다.</summary>
        static Dictionary<string, Task<byte[]>> BeginPrefetch(IEnumerable<string> fullPaths)
        {
            var d = new Dictionary<string, Task<byte[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in fullPaths)
            {
                if (string.IsNullOrEmpty(p) || d.ContainsKey(p)) continue;
                var path = p;
                d[path] = Task.Run(() => File.ReadAllBytes(path));
            }
            return d;
        }

        /// <summary>코루틴 경로용 — 이 경로의 읽기가 끝났는가(프리패치에 없으면 곧바로 true: 폴백 직접 읽기).</summary>
        static bool IsPrefetchReady(Dictionary<string, Task<byte[]>> prefetch, string fullPath)
            => prefetch == null || !prefetch.TryGetValue(fullPath, out var t) || t.IsCompleted;

        /// <summary>프리패치 결과를 꺼낸다(아직이면 블로킹 대기, dict에서 제거해 바이트 수명을 소비자에게 넘긴다).
        /// 없으면 TryReadAllBytes 폴백. 실패 사유는 TryReadAllBytes와 같은 예외 메시지.</summary>
        static bool TryTakePrefetched(Dictionary<string, Task<byte[]>> prefetch, string fullPath, out byte[] bytes, out string error)
        {
            if (prefetch == null || !prefetch.TryGetValue(fullPath, out var task))
                return TryReadAllBytes(fullPath, out bytes, out error);
            prefetch.Remove(fullPath);
            bytes = null; error = "";
            try { bytes = task.GetAwaiter().GetResult(); return true; }   // AggregateException 없이 원 예외 그대로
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
