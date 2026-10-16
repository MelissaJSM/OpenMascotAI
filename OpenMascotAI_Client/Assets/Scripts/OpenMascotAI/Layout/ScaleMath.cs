// ──────────────────────────────────────────────────────────────────────────────
// Layout/ScaleMath.cs
// 캐릭터 배율(factor) 계산 — 슬라이더 환산·휠 곱셈·구 저장값 이관·발밑 고정 피벗 보정·크기 칸 값 글(실제 배율 %). 순수 함수.
// Live2D/CharacterScaleController(휠·발밑 보정)·SideBarManager/UiRuntimeBootstrap.Windows(슬라이더)가 쓴다.
// EN: Pure scale-factor math for the character — slider ↔ factor, multiplicative wheel steps, legacy
//     migration and foot-anchored pivot correction. Used by CharacterScaleController and the settings slider.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>캐릭터 스케일 계산. 곱셈식 factor 기반 (구 가산식 대체).</summary>
    public static class ScaleMath
    {
        /// <summary>배율 하한(무단위, 1 = 모델 원본 크기).</summary>
        public const float MinFactor = 0.3f;
        /// <summary>배율 상한.</summary>
        public const float MaxFactor = 3.0f;

        /// <summary>휠 1스텝당 배율.</summary>
        public const float WheelStepRatio = 1.1f;

        /// <summary>슬라이더 0..1 → 배율(선형).</summary>
        public static float SliderToFactor(float slider01)
        {
            return Mathf.Lerp(MinFactor, MaxFactor, Mathf.Clamp01(slider01));
        }

        /// <summary>배율 → 슬라이더 0..1(역변환).</summary>
        public static float FactorToSlider(float factor)
        {
            return Mathf.InverseLerp(MinFactor, MaxFactor, factor);
        }

        /// <summary>factor를 [MinFactor, MaxFactor]로 클램프.</summary>
        public static float ClampFactor(float f) => Mathf.Clamp(f, MinFactor, MaxFactor);

        /// <summary>
        /// 설정 창 크기 칸의 값 글(스펙 2026-10-16 character-app-ui §3-1) — 슬라이더 자리(0~100%)가 아니라 실제 배율의 백분율. 배율을 [MinFactor, MaxFactor]로
        /// 자르고 반올림한 정수 + "%"(모델 원본 크기 1 = "100%", NaN은 1로 본다). GUI/SideBarManager가 슬라이더·Ctrl+휠 두 길에서 같은 글을 쓴다.
        /// </summary>
        public static string PercentLabel(float factor)
        {
            if (float.IsNaN(factor)) factor = 1f;
            return Mathf.RoundToInt(ClampFactor(factor) * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// 휠 델타를 곱셈식으로 적용. 휠 이벤트마다 해당 이벤트의 델타로 호출하고
        /// 반환값을 저장할 것 (누적 델타를 넘기면 이중 적용된다).
        /// </summary>
        public static float ApplyWheel(float factor, float wheelSteps)
        {
            return Mathf.Clamp(factor * Mathf.Pow(WheelStepRatio, wheelSteps),
                MinFactor, MaxFactor);
        }

        /// <summary>
        /// 구 저장값(live2dSizeValue, 구식 scale = originalScale + size*150)을
        /// 신 factor로 변환. originalScale은 부팅 시 캡처한 모델 원본 localScale.x.
        /// </summary>
        public static float MigrateLegacy(float legacySizeValue, float originalScale)
        {
            if (originalScale <= 0f) return 1f;
            float legacyScale = originalScale + legacySizeValue * 150f;
            return Mathf.Clamp(legacyScale / originalScale, MinFactor, MaxFactor);
        }

        /// <summary>
        /// 스케일 변경 후에도 발밑 월드 좌표가 고정되도록 피벗 위치를 보정.
        /// footWorld = pivot + footOffsetAtUnit * scale 이 불변이 되게 한다.
        /// </summary>
        public static Vector3 PreserveFoot(Vector3 pivotPos, Vector3 footOffsetAtUnitScale,
            float oldScale, float newScale)
        {
            return pivotPos + footOffsetAtUnitScale * (oldScale - newScale);
        }
    }
}
