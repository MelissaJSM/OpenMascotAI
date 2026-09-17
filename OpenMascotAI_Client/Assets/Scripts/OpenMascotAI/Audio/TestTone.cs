// ──────────────────────────────────────────────────────────────────────────────
// Audio/TestTone.cs
// 사운드 탭 "소리 테스트" 버튼이 재생할 두 음(660→880 Hz) 파형을 만드는 순수 생성기. SoundTabController가 Generate로 받아 AudioClip에 넣는다.
// EN: Pure generator for the Sound tab's test tone (two short sine notes with 10 ms fades); the tab wraps it in an AudioClip.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 설정창 사운드 탭 '소리 테스트' 파형 — 짧은 두 음(660 Hz → 880 Hz), 각 음 앞뒤 10 ms 선형 페이드
    /// (스펙 2026-09-14 sound-settings §4-2). 모노 float[]만 만든다 — AudioClip 생성은 호출자(Unity 쪽).
    /// </summary>
    public static class TestTone
    {
        /// <summary>최대 진폭(0~1) — 0.5로 잡아 볼륨 100%에서도 귀를 찌르지 않게.</summary>
        public const float Peak = 0.5f;
        /// <summary>첫 음·둘째 음 주파수(Hz).</summary>
        public const float FirstHz = 660f, SecondHz = 880f;
        /// <summary>첫 음·둘째 음 길이(초).</summary>
        public const float FirstSec = 0.15f, SecondSec = 0.2f;
        const float FadeSec = 0.01f;   // 각 음 앞뒤 선형 페이드(초) — 클릭 잡음 방지

        /// <summary>sampleRate에 맞춘 모노 float[] 파형(두 음 연속). sampleRate가 0 이하면 예외.</summary>
        public static float[] Generate(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            int n1 = (int)(FirstSec * sampleRate), n2 = (int)(SecondSec * sampleRate);
            var data = new float[n1 + n2];
            WriteTone(data, 0, n1, FirstHz, sampleRate);
            WriteTone(data, n1, n2, SecondHz, sampleRate);
            return data;
        }

        /// <summary>dst[offset..offset+count)에 hz 사인파를 쓴다(앞뒤 FadeSec 선형 페이드 포함).</summary>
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
