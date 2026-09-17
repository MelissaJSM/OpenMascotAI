// ──────────────────────────────────────────────────────────────────────────────
// Audio/RollingBuffer.cs
// 고정 용량 float 링버퍼. VoicePipeline이 발화 시작 직전 오디오(프리롤)를 붙이려고 최근 N샘플을 담아 둔다.
// EN: Fixed-capacity float ring buffer used by VoicePipeline as the pre-roll (audio just before speech onset).
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 고정 용량 float 링버퍼. 가득 차면 가장 오래된 샘플부터 덮어쓴다.
    /// 발화 시작 감지 지연을 보상하는 프리롤 버퍼로 사용된다.
    /// </summary>
    public sealed class RollingBuffer
    {
        private readonly float[] _buffer;
        private int _head;   // 다음 쓰기 위치
        private int _count;  // 유효 샘플 수(용량까지만 자란다)

        /// <summary>capacity 샘플짜리 버퍼를 만든다(0 이하는 예외).</summary>
        public RollingBuffer(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new float[capacity];
        }

        /// <summary>현재 담긴 샘플 수(최대 Capacity).</summary>
        public int Count => _count;
        /// <summary>최대 샘플 수.</summary>
        public int Capacity => _buffer.Length;

        /// <summary>samples[offset..offset+count)를 덧붙인다. 용량을 넘으면 오래된 것부터 덮어쓴다.</summary>
        public void Append(float[] samples, int offset, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _buffer[_head] = samples[offset + i];
                _head = (_head + 1) % _buffer.Length;
            }
            _count = Math.Min(_buffer.Length, _count + count);
        }

        /// <summary>오래된 샘플부터 순서대로 담은 복사본을 반환한다.</summary>
        public float[] ToArray()
        {
            var result = new float[_count];
            int start = (_head - _count + _buffer.Length) % _buffer.Length;
            for (int i = 0; i < _count; i++)
                result[i] = _buffer[(start + i) % _buffer.Length];
            return result;
        }

        /// <summary>비운다(배열은 그대로 두고 인덱스만 초기화).</summary>
        public void Clear()
        {
            _head = 0;
            _count = 0;
        }
    }
}
