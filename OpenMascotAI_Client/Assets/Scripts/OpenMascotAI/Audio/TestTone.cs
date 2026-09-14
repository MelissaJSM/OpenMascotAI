using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 설정창 사운드 탭 '소리 테스트' 파형 — 짧은 두 음(660 Hz → 880 Hz), 각 음 앞뒤 10 ms 선형 페이드
    /// (스펙 2026-09-14 sound-settings §4-2). 모노 float[]만 만든다 — AudioClip 생성은 호출자(Unity 쪽).
    /// </summary>
    public static class TestTone
    {
        public const float Peak = 0.5f;
        public const float FirstHz = 660f, SecondHz = 880f;
        public const float FirstSec = 0.15f, SecondSec = 0.2f;
        const float FadeSec = 0.01f;

        public static float[] Generate(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            int n1 = (int)(FirstSec * sampleRate), n2 = (int)(SecondSec * sampleRate);
            var data = new float[n1 + n2];
            WriteTone(data, 0, n1, FirstHz, sampleRate);
            WriteTone(data, n1, n2, SecondHz, sampleRate);
            return data;
        }

        static void WriteTone(float[] dst, int offset, int count, float hz, int sampleRate)
        {
            int fade = Math.Max(1, (int)(FadeSec * sampleRate));
            for (int i = 0; i < count; i++)
            {
                float env = 1f;
                if (i < fade) env = (float)i / fade;
                else if (i >= count - fade) env = (float)(count - 1 - i) / fade;
                dst[offset + i] = (float)(Math.Sin(2.0 * Math.PI * hz * i / sampleRate) * Peak * env);
            }
        }
    }
}
