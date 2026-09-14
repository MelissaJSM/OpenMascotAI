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
        public const float Default = 1f;

        public static float Clamp(float v) => float.IsNaN(v) ? Default : (v < 0f ? 0f : (v > 1f ? 1f : v));

        public static float ToListenerVolume(float slider)
        {
            float v = Clamp(slider);
            return v * v;
        }

        public static int Percent(float slider) => (int)Math.Round((double)Clamp(slider) * 100.0, MidpointRounding.AwayFromZero);

        public static string Display(float slider) => Percent(slider) + "%";
    }
}
