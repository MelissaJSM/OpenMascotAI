// ──────────────────────────────────────────────────────────────────────────────
// Settings/VolumeModel.cs
// 사운드 탭 볼륨 슬라이더 값의 정화·AudioListener 볼륨 곡선(v²)·퍼센트 표시 — 순수.
// AudioBridge/SoundOutputApplier(적용)·SoundTabController(표시)·SoundSettings(기본값·정화)가 쓴다.
// EN: Pure volume math — clamp, perceptual v² curve for AudioListener.volume, percent label. Used by
//     SoundOutputApplier and SoundTabController.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 사운드 탭 볼륨(스펙 2026-09-14 sound-settings §4-2). 저장값은 슬라이더 값 0..1 그대로이고,
    /// 실제 AudioListener.volume에는 체감 곡선 v²를 적용한다(선형 진폭은 위쪽 절반이 거의 같게 들린다).
    /// AudioSource.volume을 쓰지 않는 이유: 립싱크(GetOutputData) 입력까지 작아진다.
    /// </summary>
    public static class VolumeModel
    {
        /// <summary>기본 슬라이더 값(최대).</summary>
        public const float Default = 1f;

        /// <summary>NaN은 기본값, 그 밖은 0..1로.</summary>
        public static float Clamp(float v) => float.IsNaN(v) ? Default : (v < 0f ? 0f : (v > 1f ? 1f : v));

        /// <summary>슬라이더 → AudioListener.volume(v²).</summary>
        public static float ToListenerVolume(float slider)
        {
            float v = Clamp(slider);
            return v * v;
        }

        /// <summary>슬라이더 → 0~100 정수(사사오입).</summary>
        public static int Percent(float slider) => (int)Math.Round((double)Clamp(slider) * 100.0, MidpointRounding.AwayFromZero);

        /// <summary>"85%" 표시 문구.</summary>
        public static string Display(float slider) => Percent(slider) + "%";
    }
}
