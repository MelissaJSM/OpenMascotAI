using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 화자 검증 엄격도(코사인 유사도 임계값) — 저장값 0.30~0.80을 슬라이더 0..1로 환산하고 구간 라벨을 준다.
    /// 범위·기본값은 서버 Core/ai/speaker.py의 THRESHOLD_MIN/MAX/DEFAULT와 같아야 한다(스펙 §1 표).
    /// </summary>
    public static class SpeakerThresholdModel
    {
        // 1차 실측(2026-09-02): 주인 짧은 발화 0.51~0.66, 타인 0.06~0.10 — 0.55는 주인 오탈락 위험이 있어 0.45로 하향.
        public const float Min = 0.30f, Max = 0.80f, Default = 0.45f;

        /// <summary>범위 밖은 잘라내고 NaN은 기본값으로 — 손상된 settings.json 값이 /asr 요청까지 흘러가면 안 된다.</summary>
        public static float Clamp(float t) => float.IsNaN(t) ? Default : (t < Min ? Min : (t > Max ? Max : t));

        public static float ToSlider(float threshold) => (Clamp(threshold) - Min) / (Max - Min);

        public static float FromSlider(float v)
        {
            if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
            return (float)Math.Round(Min + v * (Max - Min), 2);
        }

        /// <summary>0.30~0.45 낮음 · 0.45~0.65 보통 · 0.65~0.80 높음.</summary>
        public static string Label(float threshold)
        {
            float t = Clamp(threshold);
            return t < 0.45f ? Loc.T("낮음") : (t < 0.65f ? Loc.T("보통") : Loc.T("높음"));
        }

        public static string Display(float threshold) => $"{Clamp(threshold):0.00} · {Label(threshold)}";
    }
}
