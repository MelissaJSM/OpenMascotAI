// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterBoundsUtil.cs
// 캐릭터 루트 밑 렌더러 합집합으로 월드 바운드·기준점을 구하는 정적 유틸. SaveController.LoadLive2DLocation(화면 밖 위치 복구)이 부른다.
// 매 프레임용은 아니다 — 프레임 캐시가 필요한 소비자는 CharacterScreenBoundsProvider를 쓴다.
// EN: One-shot world-bounds helper (union of enabled renderers under the character root) used by SaveController's
//     off-screen position recovery; per-frame consumers use CharacterScreenBoundsProvider instead.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 캐릭터(2D/3D) 바운드 계산 유틸 — 구 Live2DButtonPosition에서 이관 (5차 공사).
    /// SaveController.LoadLive2DLocation의 화면 밖 복구가 사용한다.
    /// </summary>
    public static class CharacterBoundsUtil
    {
        /// <summary>루트 밑 켜진 렌더러 전부의 월드 바운드 합집합. 렌더러가 없으면 크기 0 바운드.</summary>
        public static Bounds CalculateWorldBounds(GameObject characterRoot)
        {
            // 2D(CubismDrawable의 MeshRenderer)·3D(SkinnedMeshRenderer) 공통 — 렌더러 합집합.
            var renderers = characterRoot.GetComponentsInChildren<Renderer>();
            bool has = false; var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!has) DebugLog.Verbose("No enabled Renderer found under character root.");
            return bounds;
        }

        /// <summary>바운드 중심에서 위로 1/4 높이 이동한 지점 (화면 밖 복구 기준점).</summary>
        public static Vector3 CalculateBoundsCenter(GameObject characterRoot)
        {
            Bounds bounds = CalculateWorldBounds(characterRoot);
            return bounds.center + Vector3.up * (bounds.size.y * 0.25f);
        }
    }
}
