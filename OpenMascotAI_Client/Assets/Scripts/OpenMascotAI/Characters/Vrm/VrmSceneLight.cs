// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmSceneLight.cs
// 3D 캐릭터 조명 — 캐릭터마다 Directional Light 1개를 만들고, 씬 앰비언트(RenderSettings)를 참조 카운트로 평면 앰비언트로 바꿨다 되돌린다.
// VrmCharacterLoader.Assemble이 Create, LoadedCharacter.Dispose가 Release를 부른다. 정적 상태라 메인 스레드 전용.
// EN: Lighting for VRM characters: one directional light per character plus a ref-counted flat ambient override on RenderSettings,
//     restored to the 2D default when the last 3D character is disposed. Create from the loader, Release from LoadedCharacter.Dispose.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 3D 캐릭터용 조명(스펙 §3.3): Directional Light(그림자 없음, 카메라 쪽 위에서 비춤) + 평면 앰비언트.
    /// 앰비언트는 참조 카운트 — 캐릭터 교체 순서가 "새 로드 → 옛 Dispose"라서, 마지막 사용자가 나갈 때만 2D 원래 값으로 복원한다.
    /// </summary>
    public static class VrmSceneLight
    {
        /// <summary>3D 캐릭터가 있을 때의 평면 앰비언트 색.</summary>
        public static readonly Color AmbientColor = new Color(0.32f, 0.32f, 0.36f);   // 0.55는 MToon이 전체적으로 떠 보였다(2026-08-18 스모크) — 조명 강도(기본 1)는 2C 슬라이더로 조절
        static bool s_saved; static AmbientMode s_prevMode; static Color s_prevAmbient;   // 첫 Acquire가 저장한 2D 원래 앰비언트
        static int s_users;   // 앰비언트를 쓰는 3D 캐릭터 수(참조 카운트)
        /// <summary>현재 앰비언트를 쓰는 3D 캐릭터 수(테스트·진단용).</summary>
        public static int Users => s_users;

        /// <summary>parent 밑에 "VrmLight" Directional Light를 만들고 앰비언트 사용자를 1 늘린다. intensity는 0.2~2로 클램프.
        /// 반환 GO는 LoadedCharacter.Light가 소유하며, 파괴 시 Release를 짝으로 불러야 한다.</summary>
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
