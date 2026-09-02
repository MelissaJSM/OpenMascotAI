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

        readonly float[] _amp;
        readonly bool[] _speaking;
        int _next;    // 다음에 쓸 칸
        int _count;

        public int Capacity { get; }
        public int Count => _count;
        public float LatestRms { get; private set; }
        public bool LatestSpeaking { get; private set; }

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

        public void Clear()
        {
            Array.Clear(_amp, 0, _amp.Length);
            Array.Clear(_speaking, 0, _speaking.Length);
            _next = 0; _count = 0;
            LatestRms = 0f; LatestSpeaking = false;
        }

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

        int Slot(int i)
        {
            if (i < 0 || i >= _count) throw new ArgumentOutOfRangeException(nameof(i));
            int start = _count == Capacity ? _next : 0;   // 가득 차면 다음에 덮어쓸 칸이 곧 가장 오래된 칸
            int s = start + i;
            return s >= Capacity ? s - Capacity : s;
        }
    }
}
