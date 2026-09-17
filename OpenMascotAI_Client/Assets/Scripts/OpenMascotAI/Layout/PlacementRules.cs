// ──────────────────────────────────────────────────────────────────────────────
// Layout/PlacementRules.cs
// 캐릭터가 화면 밖인지·해상도 전환이 반영됐는지 판정하는 순수 규칙.
// SaveController(저장 위치 복원)·Windows/Display/TransparentApp(표시 모니터 전환 뒤 재검사)이 쓴다.
// EN: Pure placement checks — is the character's anchor off-screen, has Screen.SetResolution taken effect.
//     Shared by SaveController (restore) and TransparentApp (monitor-switch re-check).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 캐릭터 배치 판정(순수) — 저장 위치 복원·표시 모니터 전환 뒤 재검사가 같은 규칙을 쓴다
    /// (스펙 2026-09-14 monitor-switch-recenter §4-1).
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>
        /// 기준점의 스크린 좌표가 화면(0..W, 0..H) 밖인가. 경계 위는 안으로 본다.
        /// NaN은 밖 — 비교가 전부 false라 그대로 두면 "화면 안"으로 통과한다.
        /// </summary>
        public static bool IsOffScreen(float screenX, float screenY, int screenWidth, int screenHeight)
        {
            if (float.IsNaN(screenX) || float.IsNaN(screenY)) return true;
            return screenX < 0f || screenX > screenWidth || screenY < 0f || screenY > screenHeight;
        }

        /// <summary>
        /// 현재 화면 크기가 목표 모니터 크기에 반영됐는가 — <c>Screen.SetResolution</c>은 프레임 지연 반영이라
        /// 반영 전에 판정하면 이전 해상도 기준으로 통과해 버린다.
        /// </summary>
        public static bool ResolutionApplied(int screenWidth, int screenHeight, int targetWidth, int targetHeight)
            => screenWidth == targetWidth && screenHeight == targetHeight;
    }
}
