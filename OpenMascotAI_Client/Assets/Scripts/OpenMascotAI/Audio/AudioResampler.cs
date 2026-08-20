using System;

namespace OpenMascotAI.Audio
{
    /// <summary>간단한 오디오 변환 유틸 (모노 믹스다운, 선형 보간 리샘플링).</summary>
    public static class AudioResampler
    {
        /// <summary>인터리브 멀티채널 → 채널 평균 모노. 이미 모노면 원본 배열 반환.</summary>
        public static float[] ToMono(float[] interleaved, int channels)
        {
            if (channels <= 1) return interleaved;
            int monoLen = interleaved.Length / channels;
            var mono = new float[monoLen];
            for (int i = 0; i < monoLen; i++)
            {
                float sum = 0f;
                int baseIdx = i * channels;
                for (int ch = 0; ch < channels; ch++) sum += interleaved[baseIdx + ch];
                mono[i] = sum / channels;
            }
            return mono;
        }

        /// <summary>선형 보간 리샘플링. 같은 레이트면 원본 배열 반환.</summary>
        public static float[] Resample(float[] mono, int fromRate, int toRate)
        {
            if (fromRate == toRate || mono.Length == 0) return mono;

            int outLen = (int)((long)mono.Length * toRate / fromRate);
            if (outLen <= 0) return Array.Empty<float>();

            var result = new float[outLen];
            double step = (double)fromRate / toRate;
            for (int i = 0; i < outLen; i++)
            {
                double srcPos = i * step;
                int i0 = (int)srcPos;
                int i1 = Math.Min(i0 + 1, mono.Length - 1);
                float t = (float)(srcPos - i0);
                result[i] = mono[i0] * (1f - t) + mono[i1] * t;
            }
            return result;
        }
    }
}
