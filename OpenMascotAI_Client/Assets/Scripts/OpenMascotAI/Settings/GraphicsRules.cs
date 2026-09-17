// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsRules.cs
// 그래픽 설정의 순수 판정 — MSAA 샘플 수·포스트프로세스 AA 모드·프레임 제한·렌더링 경로 정수 변환.
// GraphicsApplier(적용)·GraphicsPanelController/SideBarManager(UI 표시)·UISettingEnums가 쓴다.
// EN: Pure graphics rules — MSAA sample mapping, post-process AA mode, VSync/frame-limit exclusivity and
//     dropdown → RenderingPath conversion. Used by GraphicsApplier and the graphics panel UI.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 그래픽 상호배타 규칙의 순수 판정 — GraphicsApplier(Unity 결합부)가 사용.
    /// MSAA↔포스트프로세스 AA, VSync↔프레임 제한.
    /// </summary>
    public static class GraphicsRules
    {
        public const int AntiModeMsaa = 4;   // 구 AntiListEnum.MSAA
        // msaaQuality 드롭다운 인덱스 → MSAA 샘플 수
        static readonly int[] MsaaSampleMap = { 2, 4, 8 };

        /// <summary>msaaQuality 인덱스 → 샘플 수(2/4/8). 범위 밖은 0(MSAA 없음).</summary>
        public static int MsaaSamples(int msaaQualityIndex)
            => msaaQualityIndex >= 0 && msaaQualityIndex < MsaaSampleMap.Length
                ? MsaaSampleMap[msaaQualityIndex] : 0;

        /// <summary>antiMode가 MSAA인가.</summary>
        public static bool IsMsaa(int antiMode) => antiMode == AntiModeMsaa;

        /// <summary>QualitySettings.antiAliasing에 넣을 값.</summary>
        public static int EngineMsaa(GraphicsConfig c)
            => IsMsaa(c.antiMode) ? MsaaSamples(c.msaaQuality) : 0;

        /// <summary>PostProcessLayer.Antialiasing에 넣을 값 (antiMode 0~3과 동일 배열).</summary>
        public static int PostProcessAaMode(GraphicsConfig c)
            => IsMsaa(c.antiMode) ? 0 : c.antiMode;

        /// <summary>frameLimit 슬라이더 0~1 → 목표 fps 30~300(정수).</summary>
        public static int TargetFps(float t)
            => Mathf.RoundToInt(Mathf.Lerp(30f, 300f, Mathf.Clamp01(t)));

        /// <summary>VSync가 꺼져 있을 때만 프레임 제한이 의미 있다.</summary>
        public static bool FrameLimitActive(int vsync) => vsync == 0;

        /// <summary>
        /// 렌더링 경로 드롭다운(0 버텍스릿 / 1 포워드 / 2 디퍼드) → UnityEngine.RenderingPath 정수값.
        /// RenderingPath는 VertexLit=0, Forward=1, DeferredLighting(구식 라이트 프리패스)=2,
        /// DeferredShading=3 — 구 코드의 (RenderingPath)index 캐스팅은 '디퍼드'를 구식 경로로 보냈다.
        /// 범위 밖은 Forward.
        /// </summary>
        public static int EngineRenderingPath(int dropdownIndex)
        {
            switch (dropdownIndex)
            {
                case 0: return 0;   // VertexLit
                case 1: return 1;   // Forward
                case 2: return 3;   // DeferredShading
                default: return 1;
            }
        }
    }
}
