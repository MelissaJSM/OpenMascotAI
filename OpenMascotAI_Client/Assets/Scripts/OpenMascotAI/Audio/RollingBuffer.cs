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
        private int _count;

        public RollingBuffer(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new float[capacity];
        }

        public int Count => _count;
        public int Capacity => _buffer.Length;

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

        public void Clear()
        {
            _head = 0;
            _count = 0;
        }
    }
}
