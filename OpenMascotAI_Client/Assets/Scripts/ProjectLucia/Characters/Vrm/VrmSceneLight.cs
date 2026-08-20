using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// 3D 캐릭터용 조명(스펙 §3.3): Directional Light(그림자 없음, 카메라 쪽 위에서 비춤) + 평면 앰비언트.
    /// 앰비언트는 참조 카운트 — 캐릭터 교체 순서가 "새 로드 → 옛 Dispose"라서, 마지막 사용자가 나갈 때만 2D 원래 값으로 복원한다.
    /// </summary>
    public static class VrmSceneLight
    {
        public static readonly Color AmbientColor = new Color(0.32f, 0.32f, 0.36f);   // 0.55는 MToon이 전체적으로 떠 보였다(2026-08-18 스모크) — 조명 강도(기본 1)는 2C 슬라이더로 조절
        static bool s_saved; static AmbientMode s_prevMode; static Color s_prevAmbient;
        static int s_users;
        public static int Users => s_users;

        public static GameObject Create(Transform parent, float intensity)
        {
            var go = new GameObject("VrmLight");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(30f, 20f, 0f);   // 빛이 +Z(캐릭터 정면→뒤)로 진행, 약간 위·옆에서
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.shadows = LightShadows.None; l.intensity = Mathf.Clamp(intensity, 0.2f, 2f); l.color = Color.white;
            Acquire();
            return go;
        }

        /// <summary>3D 캐릭터 1개가 앰비언트를 쓰기 시작 — 첫 사용자가 원래 값을 저장하고 평면 앰비언트를 켠다.</summary>
        public static void Acquire()
        {
            if (s_users == 0 && !s_saved) { s_prevMode = RenderSettings.ambientMode; s_prevAmbient = RenderSettings.ambientLight; s_saved = true; }
            s_users++;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientColor;
        }

        /// <summary>3D 캐릭터 1개 종료 — 마지막 사용자가 나갈 때만 원래 앰비언트로 복원(교체 순서 "새 로드 → 옛 Dispose"에서 새 캐릭터가 앰비언트를 잃지 않게).</summary>
        public static void Release()
        {
            if (s_users > 0) s_users--;
            if (s_users == 0) RestoreAmbient();
        }

        /// <summary>강제 복원(테스트 정리·비상). 사용자 수도 0으로.</summary>
        public static void RestoreAmbient()
        {
            s_users = 0;
            if (!s_saved) return;
            RenderSettings.ambientMode = s_prevMode; RenderSettings.ambientLight = s_prevAmbient; s_saved = false;
        }
    }
}
