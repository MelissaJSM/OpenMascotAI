// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.Assets.cs — CharacterLoader의 파일 읽기 조각(partial).
// SDK CubismModel3Json 로더 콜백(LoadAsset)·워커 프리패치(FilePrefetchQueue 래핑)·moc3 형식 검사·안전한 전체 경로.
// CharacterLoader.LoadSteps만 부른다.
// EN: CharacterLoader partial for file access — the asset callback handed to CubismModel3Json, the worker-thread
//     prefetch wrappers around FilePrefetchQueue, moc3 consistency check and safe full-path helper.
//     Used only from CharacterLoader.LoadSteps.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>
        /// CubismModel3Json.LoadAtPath/ToModel에 넘기는 에셋 콜백 — SDK가 요청하는 타입별로 문자열(json 텍스트)·byte[](moc3, 이미 읽은 바이트 재사용)·
        /// Texture2D(LoadSteps가 미리 디코드한 사전)를 돌려준다. 그 외 타입·없는 파일은 null.
        /// </summary>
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

        // ── 파일 프리패치(워커 읽기, 슬라이딩 윈도) ─────────────────────────────────
        // moc3·텍스처 PNG는 메인 스레드에서 한 장씩 ReadAllBytes 하던 것을, 경로를 먼저 모아 워커(Task.Run)에서
        // 읽어 두고 메인은 형식 검사·디코드만 한다. 동기 경로(TryLoadSync, 기동)는 Take에서 블로킹 대기,
        // 코루틴 경로(LoadAsync)는 IsPrefetchReady로 프레임을 넘기며 기다린다. 큐에 없는 경로는 직접 읽기로 폴백.
        // 동시 발주는 FilePrefetchQueue.Window(3)개 — moc3 + 첫 텍스처 2장만 선행 발주하고, 앞 파일을 take할 때 다음 하나를 발주한다.
        // 이유: 기동 동기 로드(TryLoadSync)는 take 사이에 프레임을 넘기지 않아, 전 파일을 한꺼번에 발주하면 텍스처 PNG 전부가
        // 동시에 관리 힙(LOH)에 상주해 피크가 올라간다. 윈도로 피크 바이트를 최대 3파일분으로 묶는다.

        /// <summary>경로 목록 → 프리패치 큐(중복 경로는 한 번만). 예외는 Task에 담겨 TryTakePrefetched에서 사유 문자열이 된다.</summary>
        static FilePrefetchQueue BeginPrefetch(IEnumerable<string> fullPaths) => new FilePrefetchQueue(fullPaths, File.ReadAllBytes);

        /// <summary>코루틴 경로용 — 이 경로의 읽기가 끝났는가(큐에 없으면 곧바로 true: 폴백 직접 읽기). 아직 발주 전이면 지금 발주한다.</summary>
        static bool IsPrefetchReady(FilePrefetchQueue prefetch, string fullPath)
            => prefetch == null || prefetch.IsReady(fullPath);

        /// <summary>프리패치 결과를 꺼낸다(아직이면 블로킹 대기, 큐에서 제거해 바이트 수명을 소비자에게 넘기고 다음 파일을 발주한다).
        /// 큐에 없으면 TryReadAllBytes 폴백. 실패 사유는 TryReadAllBytes와 같은 예외 메시지.</summary>
        static bool TryTakePrefetched(FilePrefetchQueue prefetch, string fullPath, out byte[] bytes, out string error)
        {
            if (prefetch == null || !prefetch.Contains(fullPath))
                return TryReadAllBytes(fullPath, out bytes, out error);
            return prefetch.TryTake(fullPath, out bytes, out error);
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
