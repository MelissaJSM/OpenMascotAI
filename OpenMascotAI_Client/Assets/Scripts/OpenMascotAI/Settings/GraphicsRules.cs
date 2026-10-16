// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsRules.cs
// 그래픽 설정의 순수 판정 — MSAA 샘플 수·포스트프로세스 AA 모드·후처리 레이어 필요 여부·프레임 제한(새 설치 기본 60fps)·
// 렌더링 경로 정수 변환. GraphicsApplier(적용)·GraphicsPanelController/SideBarManager(UI 표시)·AppSettings(기본값)·UISettingEnums가 쓴다.
// EN: Pure graphics rules — MSAA sample mapping, post-process AA mode and whether the PostProcessLayer is needed,
//     VSync/frame-limit exclusivity (default 60fps for new installs) and dropdown → RenderingPath conversion.
//     Used by GraphicsApplier, the graphics panel UI and the AppSettings defaults.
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

        /// <summary>
        /// PostProcessLayer를 켜야 하는가 — 후처리 AA(FXAA·SMAA·TAA)를 쓸 때만. 이 앱은 볼륨 효과가 없어 레이어의 일은 AA뿐인데,
        /// 효과가 하나도 없어도 켜져 있으면 매 프레임 전체 화면 복사 2회 + 합성 1회가 돌고 투명 픽셀에 디더 노이즈까지 쓴다
        /// (P24 — 끈 실험 빌드에서 VRAM 15~60MB, MSAA 설정의 프로세스 GPU 사용률 30~50% 감소, 화면 동일: 보고서 부록 A.3).
        /// </summary>
        public static bool PostProcessLayerNeeded(GraphicsConfig c)
            => c != null && PostProcessAaMode(c) != 0;

        /// <summary>프레임 제한 슬라이더 0이 뜻하는 fps.</summary>
        public const float MinFps = 30f;
        /// <summary>프레임 제한 슬라이더 1이 뜻하는 fps.</summary>
        public const float MaxFps = 300f;
        /// <summary>새 설치의 프레임 제한(fps) — 결정 G1(2026-09-29). 구 기본 0.3(=111fps)보다 유휴 CPU 38%→25%(코어 1개, 보고서 §4.2).
        /// 자동으로 낮추는 기능이 아니라 기본값이다 — 기존 settings.json 값은 그대로 읽힌다. 예외는 업데이트 전 저사양 프리셋(VeryLow·Low·Medium)에
        /// 남은 구 기본 0.3을 그 프리셋 값으로 한 번 옮기는 이관뿐이다(FrameLimitMigrationRules, K11 — K4가 그 프리셋의 수직 동기를 꺼서 111fps가 실제 상한이 됐다).</summary>
        public const int DefaultFps = 60;
        /// <summary>DefaultFps의 슬라이더 값((60−30)/270 ≈ 0.111) — AppSettings 기본값·NaN 폴백·레거시 이관 기본값의 단일 출처.</summary>
        public const float DefaultFrameLimit01 = (DefaultFps - MinFps) / (MaxFps - MinFps);

        /// <summary>frameLimit 슬라이더 0~1 → 목표 fps 30~300(정수).</summary>
        public static int TargetFps(float t)
            => Mathf.RoundToInt(Mathf.Lerp(MinFps, MaxFps, Mathf.Clamp01(t)));

        /// <summary>
        /// 그래픽 탭 '최대 프레임' 칸의 값 글 — 목표 fps에 단위를 붙인다("60fps", 스펙 2026-10-16 character-app-ui §3-2·§5-1 숫자에는 단위). 단위는 번역하지 않는다.
        /// GUI/SideBarManager가 쓴다.
        /// </summary>
        public static string FpsLabel(float t)
            => TargetFps(t).ToString(System.Globalization.CultureInfo.InvariantCulture) + "fps";

        /// <summary>fps → 프레임 제한 슬라이더 값(TargetFps의 역함수, 0~1로 자른다).</summary>
        public static float FrameLimitFor(int fps)
            => Mathf.Clamp01((fps - MinFps) / (MaxFps - MinFps));

        /// <summary>
        /// 사용자가 프리셋을 고를 때의 프레임 제한 — 프리셋 권장 fps(GraphicsPresetAsset.suggestedFps)가 0 이하면 지금 값 그대로,
        /// 아니면 그 fps의 슬라이더 값. 저사양 프리셋(VeryLow 30·Low 45·Medium 60)은 수직 동기 대신 이 값으로 프레임을 묶는다(결정 G2, P22).
        /// </summary>
        public static float FrameLimitOnPresetPick(int suggestedFps, float current)
            => suggestedFps > 0 ? FrameLimitFor(suggestedFps) : current;

        /// <summary>
        /// 적용할 목표 fps(Application.targetFrameRate) — 수직 동기 없음이면 슬라이더 fps, 수직 동기가 있으면 null(Unity가 목표 fps를 무시하므로
        /// 건드리지 않는다). 메인 씬(GraphicsApplier.Apply)과 인트로(IntroFlowController — 그래픽 탭 전체 적용이 없다)가 같은 판정을 쓴다(K4 검토).
        /// </summary>
        public static int? TargetFrameRateFor(GraphicsConfig c, float frameLimit01)
            => c != null && FrameLimitActive(c.vsync) ? TargetFps(frameLimit01) : (int?)null;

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
