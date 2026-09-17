// ──────────────────────────────────────────────────────────────────────────────
// Layout/CameraRig.cs
// 메인 카메라 리그 상수의 단일 출처(거리·클립·FOV·구 세계 환산 배율)와 가시 높이 계산.
// Editor/CameraRigBaker가 씬에 굽고, SaveController·AppSettings.UpgradeSchema가 좌표 환산에 읽는다.
// EN: Single source of truth for the main camera rig (distance, clip planes, FOV, legacy scale) plus the
//     visible-height formula. Baked into the scene by CameraRigBaker; read by position conversions.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 메인 카메라 리그의 단일 출처(스펙 2026-08-17 §2). 세계 단위 = 미터.
    /// 씬 값은 CameraRigBaker가 이 상수로 굽고, 코드에서 깊이가 필요한 곳은 여기서 읽는다.
    /// 구 세계(z=-2000·FOV 60, Live2D 루트 스케일 1000)와 z=0 평면의 화면 픽셀 결과가 같도록 가시 높이(2.3094m)를 유지 — 거리/FOV는 3D 원근 완화용으로 6.5488m/20°(2026-08-18).
    /// </summary>
    public static class CameraRig
    {
        /// <summary>카메라 → 캐릭터 평면(z=0) 거리(m). 카메라 position.z = -Distance. 2026-08-18: FOV 60/2m → 20/6.5488m — 3D 캐릭터의 원근 왜곡(화면 끝에서 옆면 노출) 완화. 가시 높이(2·d·tan(fov/2)=2.3094m)는 그대로라 z=0 평면의 Live2D는 픽셀 동일.</summary>
        public const float Distance = 6.5488f;
        /// <summary>근접 클립(m) — z=0 평면 앞의 3D 캐릭터 파츠가 잘리지 않을 만큼 작게.</summary>
        public const float NearClip = 0.01f;
        /// <summary>원거리 클립(m).</summary>
        public const float FarClip = 100f;
        /// <summary>세로 FOV(도). Distance와 함께 가시 높이 2.3094m를 만든다.</summary>
        public const float FieldOfView = 20f;

        /// <summary>구 씬(카메라 z=-2000·FOV 60·Live2D 루트 스케일 1000). settings v2 이하의 저장 위치는 이 세계 기준.</summary>
        public const float LegacyDistance = 2000f;
        /// <summary>구 씬의 FOV(도) — LegacyPositionScale 근거.</summary>
        public const float LegacyFieldOfView = 60f;
        /// <summary>v2 이하 저장 위치 → v3(m) 배율 = 가시 높이 비 = VisibleWorldHeight(Distance,FOV)/VisibleWorldHeight(LegacyDistance,LegacyFOV) = 0.001(카메라 거리 비가 아니다 — z=0 평면 위 좌표는 가시 높이로 정해진다).</summary>
        public const float LegacyPositionScale = 0.001f;

        /// <summary>원근 카메라가 거리 d의 평면에서 보는 세로 길이 = 2·d·tan(fov/2).</summary>
        public static float VisibleWorldHeight(float distance, float fovDeg)
            => 2f * distance * (float)Math.Tan(fovDeg * 0.5 * Math.PI / 180.0);
    }
}
