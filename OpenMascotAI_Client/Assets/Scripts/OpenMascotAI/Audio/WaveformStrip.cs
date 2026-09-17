// ──────────────────────────────────────────────────────────────────────────────
// Audio/WaveformStrip.cs
// 음성 탭 녹음 파형(최근 3초)의 순수 데이터 모델 — 10ms 블록마다 RMS·발화 여부를 링에 쌓고 dB 변환·RMS 계산 유틸을 제공한다.
// UtteranceSampler.LevelSampled → VoiceTabController.Waveform이 Push/Amplitude로 그린다. EditMode 테스트 대상.
// EN: Pure ring model for the Voice tab waveform (per-10 ms RMS + speaking flag), plus RMS/dB helpers;
//     rendered by VoiceTabController.Waveform.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 녹음 파형 표시용 링버퍼 — 블록(10ms)마다 RMS와 발화 여부를 쌓고 최근 N칸을 오래된 순으로 읽는다.
    /// 렌더는 호출자(VoiceTabController)가 한다 — 여기는 순수 로직이라 UnityEngine을 쓰지 않는다.
    /// 기본 용량 300 = 10ms × 300 = 최근 3초.
    /// </summary>
    public sealed class WaveformStrip
    {
        /// <summary>표시 하한 dB — 무음(0)과 아주 작은 소리를 같은 바닥에 붙인다.</summary>
        public const float MinDb = -60f;

        readonly float[] _amp;        // 칸별 RMS(0~1)
        readonly bool[] _speaking;    // 칸별 VAD 발화 여부(색 구분용)
        int _next;    // 다음에 쓸 칸
        int _count;   // 채운 칸 수(최대 Capacity)

        /// <summary>칸 수(= 표시 구간 / 10ms).</summary>
        public int Capacity { get; }
        /// <summary>채운 칸 수. 가득 차기 전엔 Capacity보다 작다.</summary>
        public int Count => _count;
        /// <summary>마지막으로 Push된 RMS.</summary>
        public float LatestRms { get; private set; }
        /// <summary>마지막으로 Push된 발화 여부.</summary>
        public bool LatestSpeaking { get; private set; }

        /// <summary>capacity 칸짜리 스트립(기본 300 = 3초). 0 이하는 예외.</summary>
        public WaveformStrip(int capacity = 300)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
            _amp = new float[capacity];
            _speaking = new bool[capacity];
        }

        /// <summary>블록 하나를 쌓는다. rms는 0~1로 클램프(NaN·음수는 0).</summary>
        public void Push(float rms, bool speaking)
        {
            if (float.IsNaN(rms) || rms < 0f) rms = 0f;
            else if (rms > 1f) rms = 1f;
            _amp[_next] = rms;
            _speaking[_next] = speaking;
            _next = _next + 1 == Capacity ? 0 : _next + 1;
            if (_count < Capacity) _count++;
            LatestRms = rms;
            LatestSpeaking = speaking;
        }

        /// <summary>i=0이 가장 오래된 칸, Count-1이 최신.</summary>
        public float Amplitude(int i) => _amp[Slot(i)];

        /// <summary>i=0이 가장 오래된 칸, Count-1이 최신.</summary>
        public bool Speaking(int i) => _speaking[Slot(i)];

        /// <summary>전부 비운다(새 녹음 시작 시).</summary>
        public void Clear()
        {
            Array.Clear(_amp, 0, _amp.Length);
            Array.Clear(_speaking, 0, _speaking.Length);
            _next = 0; _count = 0;
            LatestRms = 0f; LatestSpeaking = false;
        }

        /// <summary>최신 RMS의 dBFS(레벨 표시용).</summary>
        public float LatestDb => ToDb(LatestRms);

        /// <summary>RMS(0~1) → dBFS, [MinDb, 0]으로 자른다.</summary>
        public static float ToDb(float rms)
            => rms <= 0f ? MinDb : Math.Max(MinDb, Math.Min(0f, 20f * (float)Math.Log10(rms)));

        /// <summary>버퍼 앞 count개의 RMS. 버퍼는 재사용되므로 여기서 계산만 하고 보관하지 않는다.</summary>
        public static float Rms(float[] buf, int count)
        {
            if (buf == null || count <= 0) return 0f;
            if (count > buf.Length) count = buf.Length;
            double sum = 0.0;
            for (int i = 0; i < count; i++) sum += (double)buf[i] * buf[i];
            return (float)Math.Sqrt(sum / count);
        }

        /// <summary>논리 인덱스(0 = 가장 오래됨)를 링 배열 칸으로 바꾼다. 범위 밖은 예외.</summary>
        int Slot(int i)
        {
            if (i < 0 || i >= _count) throw new ArgumentOutOfRangeException(nameof(i));
            int start = _count == Capacity ? _next : 0;   // 가득 차면 다음에 덮어쓸 칸이 곧 가장 오래된 칸
            int s = start + i;
            return s >= Capacity ? s - Capacity : s;
        }
    }
}
