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
