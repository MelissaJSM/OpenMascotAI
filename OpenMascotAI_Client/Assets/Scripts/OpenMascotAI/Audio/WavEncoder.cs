// ──────────────────────────────────────────────────────────────────────────────
// Audio/WavEncoder.cs
// float 샘플을 16-bit PCM 모노 WAV 바이트로 만드는 순수 인코더. StreamingSampleMic(/asr 전사)·VoiceTabController.Flow(화자 등록 업로드)가 쓴다.
// EN: Pure float → 16-bit PCM mono WAV encoder for server uploads (ASR transcription, speaker enrollment).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;

namespace OpenMascotAI.Audio
{
    /// <summary>float[-1,1] 샘플을 16-bit PCM 모노 WAV 바이트로 인코딩한다 (서버 /asr 업로드용).</summary>
    public static class WavEncoder
    {
        /// <summary>44바이트 RIFF 헤더 + 샘플(클램프 후 short)로 완성된 WAV 파일 바이트를 돌려준다.</summary>
        public static byte[] Encode(float[] samples, int sampleRate)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            int dataSize = samples.Length * 2;

            using var ms = new MemoryStream(44 + dataSize);
            using var w = new BinaryWriter(ms);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + dataSize);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);                    // fmt 청크 크기
            w.Write((short)1);              // PCM
            w.Write((short)1);              // 모노
            w.Write(sampleRate);
            w.Write(sampleRate * 2);        // byte rate
            w.Write((short)2);              // block align
            w.Write((short)16);             // bits
            w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            w.Write(dataSize);
            foreach (float s in samples)
            {
                float c = s < -1f ? -1f : (s > 1f ? 1f : s);
                w.Write((short)(c * short.MaxValue));
            }
            return ms.ToArray();
        }
    }
}
